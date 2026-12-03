using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A reference cutting the native elements it overlaps as its body stands (decision 1008, <see cref="StoredBodies.CutsKey"/>): a
/// source that settles its intersections itself (Archicad) gives bodies that never overlap, so what one shares with a native
/// element is what the source took off it. Only a marked reference cuts, only with a closed body, its parts (a stored body's per
/// material) taken together.
/// </summary>
public class ReferenceBodyCutTests
{
    /// <summary>A box's corners and its faces as triangles wound outwards, split in two parts (its sides, its top and bottom) as a stored body keeps a part per material.</summary>
    static JsonObject Box(Vec3 a, Vec3 b, bool open = false)
    {
        var v = new List<Vec3> { new(a.X, a.Y, a.Z), new(b.X, a.Y, a.Z), new(b.X, b.Y, a.Z), new(a.X, b.Y, a.Z), new(a.X, a.Y, b.Z), new(b.X, a.Y, b.Z), new(b.X, b.Y, b.Z), new(a.X, b.Y, b.Z) };
        var caps = new List<(int, int, int)> { (0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7) };
        var sides = new List<(int, int, int)> { (0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 0, 4), (3, 4, 7) };
        if (open) sides.RemoveRange(0, 2);
        return StoredBodies.Write([("Concrete", "#999999", v, caps), ("Paint", "#cccccc", v, sides)]);
    }

    static double Volume(Fixture d, string id) => d.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static string Reference(Fixture d, JsonObject body, bool cuts)
    {
        var id = "";
        d.Session.Edit("A reference", edit =>
        {
            var attrs = new JsonObject { [StoredBodies.Key] = body };
            if (cuts) attrs[StoredBodies.CutsKey] = true;
            // As a translator marks it: the cut order says the project has references cutting so.
            if (cuts) CutOrder.MarkBodiesCut(edit);
            var e = new Entity(edit.NewId(), IfcClass.Slab, "Received slab", attrs);
            edit.Add(e);
            Spatial.Contain(edit, d.Storey, e.Id);
            id = e.Id;
        });
        return id;
    }

    [Fact]
    public void A_marked_reference_cuts_the_wall_it_overlaps_as_its_body_stands()
    {
        var d = new Fixture(new ArchitectureModule());
        var wall = d.Wall(0, 0, 4, 0, d.Type("Wall 300", ("Brick", 0.3, true)), height: 3);
        var whole = Volume(d, wall);
        Assert.Equal(4 * 0.3 * 3, whole, 6);
        // A slab's body 0.2 m thick through the wall's top, 1 m along it: the wall gives up 1 × 0.3 × 0.2 m.
        var slab = Reference(d, Box(new Vec3(1, -1, 2.8), new Vec3(2, 1, 3.2)), cuts: true);
        Assert.Equal(whole - 1 * 0.3 * 0.2, Volume(d, wall), 6);
        // Unmarked, it cuts nothing, as a reference always did.
        d.Session.Edit("Unmark", edit => { var e = edit.Model.Get(slab)!; var a = e.CloneAttrs(); a.Remove(StoredBodies.CutsKey); edit.Replace(e.With(attrs: a)); });
        Assert.Equal(whole, Volume(d, wall), 6);
    }

    [Fact]
    public void A_marked_reference_cuts_nothing_in_a_project_whose_cut_order_does_not_say_it_has_some()
    {
        // The cut order's mark is what makes the cutters look for them (a project without any never scans its elements); taken off,
        // the walls are built again without them.
        var d = new Fixture(new ArchitectureModule());
        var wall = d.Wall(0, 0, 4, 0, d.Type("Wall 300", ("Brick", 0.3, true)), height: 3);
        Reference(d, Box(new Vec3(1, -1, 2.8), new Vec3(2, 1, 3.2)), cuts: true);
        Assert.Equal(4 * 0.3 * 3 - 0.3 * 0.2, Volume(d, wall), 6);
        d.Session.Edit("Unmark the cut order", edit => { var c = edit.Model.OfClass(CutOrder.Class).Single(); var a = c.CloneAttrs(); a.Remove(StoredBodies.CutsKey); edit.Replace(c.With(attrs: a)); });
        Assert.Equal(4 * 0.3 * 3, Volume(d, wall), 6);
    }

    [Fact]
    public void An_open_body_cuts_nothing_and_a_face_set_a_hair_inside_the_wall_leaves_no_sliver()
    {
        var d = new Fixture(new ArchitectureModule());
        var wall = d.Wall(0, 0, 4, 0, d.Type("Wall 300", ("Brick", 0.3, true)), height: 3);
        var whole = Volume(d, wall);
        // Two of its sides missing: the boolean would refuse the whole cut; it is left out, the wall whole and without a problem.
        Reference(d, Box(new Vec3(1, -1, 2.8), new Vec3(2, 1, 3.2), open: true), cuts: true);
        Assert.Equal(whole, Volume(d, wall), 6);
        Assert.Empty(d.Session.Geometry(wall)!.Diagnostics ?? []);
        // A footing through the wall's foot whose side stops 37 µm short of the wall's face, its corners given to 0.1 mm (Archicad's,
        // Hillside House): that side is the face, no sliver of the wall left along it.
        var d2 = new Fixture(new ArchitectureModule());
        // Where Hillside's walls stand, some 30 m out: the boolean's own tolerance there does not take the sliver off.
        var w2 = d2.Wall(26.582891146, 2.692336731, 32.6524993, 2.692336731, d2.Type("Wall 300", ("Brick", 0.3, true)), height: 3);
        Reference(d2, Box(new Vec3(27, 1, -0.5), new Vec3(28, 2.842299, 1)), cuts: true);
        var g = d2.Session.Geometry(w2)!;
        var faces = g.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        var length = 32.6524993 - 26.582891146;
        Assert.Equal(length * 0.3 * 3 - 1 * 0.3 * 1, g.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
        Assert.DoesNotContain(faces, v => v.X > 27 + 1e-9 && v.X < 28 - 1e-9 && v.Z < 1 - 1e-9);
    }

    [Fact]
    public void The_gate_measures_the_box_of_what_the_triangles_span_not_of_corners_no_face_uses()
    {
        // A solid cut by a boolean keeps the corners it lost (decision 1010: a partition cut back 50 mm by a reference's body
        // measured 50 mm long): the same box with a corner no triangle uses 50 mm out passes.
        static Lapin.Ifc.MeshBuilder Cube(bool stray)
        {
            var m = new Lapin.Ifc.MeshBuilder();
            foreach (var v in new Vec3[] { new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1) }) m.V.Add(v);
            m.T.AddRange([(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 0, 4), (3, 4, 7)]);
            if (stray) m.V.Add(new Vec3(-0.05, 0, 0));
            return m;
        }
        var c = Lapin.Ifc.RecognitionFidelity.Check("x", IfcClass.Wall, IfcClass.Wall, "W", [Cube(false)], [Cube(true)], Lapin.Ifc.FidelityOptions.Default);
        Assert.True(c.Pass, c.Reason);
        Assert.Equal(0, c.BoxMm ?? 0, 6);
    }
}
