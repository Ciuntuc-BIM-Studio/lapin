using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Walls whose thickness varies along their length (forum topic 336, historic buildings; docs/plan-tapered-walls.md, stage L3,
/// decision 1480): a straight wall's <c>thicknessEnd</c> makes it thinner or thicker from its start to its end, Archicad's
/// trapezoid wall. The face that stays as drawn is <c>plumbFace</c> (<c>first</c>, <c>last</c> or <c>centre</c>; by default the
/// side the wall's kept reference line is on), the core (or <c>taperLayer</c>) takes the change and the finishes keep theirs. Its
/// faces stay vertical, its joins follow their real lines. A wall without <c>thicknessEnd</c> is built exactly as before.
/// </summary>
public sealed class WallWedgeTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-wall-wedge").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const double Length = 5, Height = 3;

    static void Set(Fixture f, string id, JsonObject attrs) =>
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = attrs });

    static void Wedge(Fixture f, string id, double? end) => Set(f, id, new JsonObject { [WallWedge.Key] = end });

    static List<GeometryPart> Parts(Fixture f, string id) => f.Session.Geometry(id)!.Parts.ToList();
    static double Volume(Fixture f, string id) => Parts(f, id).Sum(p => Measure.Volume(p.Solid));
    static List<Vec3> Vertices(Fixture f, string id) => Parts(f, id).SelectMany(p => p.Solid.Vertices).ToList();
    static List<Vec3> Bottom(IEnumerable<Vec3> v) => v.Where(p => Math.Abs(p.Z) < 1e-9).ToList();
    static double Q(Fixture f, string id, string set, string name, string? part = null) =>
        f.Session.Quantities(id).First(q => q.Name == set && (part == null || q.Part == part)).Quantities.Single(x => x.Name == name).Value;
    static string Problem(Fixture f, string id) => string.Join(" ", f.Session.Geometry(id)!.Diagnostics ?? []);
    static ISolidBooleans Booleans(Fixture f) => f.Session.Catalog.Get<ISolidBooleans>()!;

    static string Print(Fixture f, string id) =>
        string.Join(";", Parts(f, id).Select(p => p.Key + ":" + string.Join(",", p.Solid.Vertices.Select(v => $"{v.X:R} {v.Y:R} {v.Z:R}")) + "|" + p.Solid.Faces.Length));

    /// <summary>The y of the bottom vertices of a part at x (within 1e-6).</summary>
    static List<double> YsAt(IEnumerable<Vec3> v, double x) => [.. Bottom(v).Where(p => Math.Abs(p.X - x) < 1e-6).Select(p => p.Y).OrderBy(y => y)];

    static void Same(double[] expected, List<double> actual)
    {
        var distinct = actual.Aggregate(new List<double>(), (l, y) => { if (l.Count == 0 || Math.Abs(l[^1] - y) > 1e-9) l.Add(y); return l; });
        Assert.Equal(expected.Length, distinct.Count);
        for (var i = 0; i < expected.Length; i++) Assert.Equal(expected[i], distinct[i], 9);
    }

    [Fact]
    public void A_wall_without_a_thickness_at_its_end_is_built_exactly_as_before()
    {
        var f = new Fixture();
        var type = f.Type("Plastered brick", ("Plaster", 0.015, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var a = f.Wall(0, 0, Length, 0, type, height: Height);
        var b = f.Wall(Length, 0, Length, 4, type, height: Height);
        var c = f.Wall(2, 0, 2, 3, type, height: Height);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = a, ["along"] = 3.5 });
        var (pa, pb, pc) = (Print(f, a), Print(f, b), Print(f, c));
        // Its own thickness at its end is no taper; a tapered wall elsewhere, joined to none, changes nothing of theirs.
        Wedge(f, a, 0.28);
        var d = f.Wall(20, 0, 25, 0, type, height: Height);
        Wedge(f, d, 0.4);
        Assert.Equal(pa, Print(f, a));
        Assert.Equal(pb, Print(f, b));
        Assert.Equal(pc, Print(f, c));
        Wedge(f, a, null);
        Assert.Equal(pa, Print(f, a));
        Assert.Null(f.Session.Geometry(a)!.Diagnostics);
    }

    [Fact]
    public void A_wall_tapers_along_its_length_with_its_first_layers_face_as_drawn()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, Length, 0, f.Type("Stone 600", ("Stone", 0.6, true)), height: Height);
        Wedge(f, w, 0.4);
        var v = Vertices(f, w);
        // The right face (the first layer's, y = −0.3) straight; the left one from 0.3 at the start to 0.1 at the end.
        Same([-0.3, 0.3], YsAt(v, 0));
        Same([-0.3, 0.1], YsAt(v, Length));
        Assert.All(v, p => Assert.True(p.Z is > -1e-9 and < Height + 1e-9));
        Assert.Equal(Length * Height * 0.5, Volume(f, w), 9);
        Assert.Null(f.Session.Geometry(w)!.Diagnostics);
        // Its width its mean thickness; its thickness at each end.
        Assert.Equal(0.5, Q(f, w, "Qto_WallBaseQuantities", "Width"), 9);
        Assert.Equal(Length * Height * 0.5, Q(f, w, "Qto_WallBaseQuantities", "NetVolume"), 9);
        Assert.Equal(0.6, Q(f, w, "Lapin_WallQuantities", "ThicknessStart"), 9);
        Assert.Equal(0.4, Q(f, w, "Lapin_WallQuantities", "ThicknessEnd"), 9);
        // The last layer's face as drawn: the right face comes in.
        Set(f, w, new JsonObject { [WallTaper.FaceKey] = WallTaper.Last });
        Same([-0.1, 0.3], YsAt(Vertices(f, w), Length));
        // Both faces by half, the axis on the core's middle all along.
        Set(f, w, new JsonObject { [WallTaper.FaceKey] = WallWedge.Centre });
        Same([-0.2, 0.2], YsAt(Vertices(f, w), Length));
        Same([-0.3, 0.3], YsAt(Vertices(f, w), 0));
        // Thicker at the end works the same way.
        Wedge(f, w, 0.9);
        Same([-0.45, 0.45], YsAt(Vertices(f, w), Length));
        Assert.Equal(Length * Height * 0.75, Volume(f, w), 9);
    }

    [Fact]
    public void The_face_that_stays_follows_the_kept_reference_line()
    {
        var f = new Fixture();
        var type = f.Type("Plastered stone", ("Plaster", 0.02, false), ("Stone", 0.5, true), ("Plaster", 0.02, false));
        var w = f.Wall(0, 0, Length, 0, type, height: Height);
        var e = f.Model.Get(w)!;
        Assert.Equal(WallTaper.First, WallWedge.FaceOf(f.Model, e));
        foreach (var (kind, face) in new[] { ("exteriorFace", WallTaper.First), ("coreExterior", WallTaper.First), ("interiorFace", WallTaper.Last), ("coreInterior", WallTaper.Last), ("coreCentre", WallWedge.Centre) })
        {
            f.Session.Edit("set", e => { var x = e.Model.Get(w)!; var at = x.CloneAttrs(); at[WallReference.Key] = new JsonObject { ["kind"] = kind }; e.Replace(x.With(attrs: at)); });
            Assert.Equal(face, WallWedge.FaceOf(f.Model, f.Model.Get(w)!));
        }
        // Its own face wins.
        Set(f, w, new JsonObject { [WallTaper.FaceKey] = WallTaper.First });
        Assert.Equal(WallTaper.First, WallWedge.FaceOf(f.Model, f.Model.Get(w)!));
    }

    [Fact]
    public void The_core_takes_the_change_and_the_finishes_keep_their_thickness()
    {
        var f = new Fixture();
        var type = f.Type("Plastered stone", ("Plaster", 0.02, false), ("Stone", 0.5, true), ("Plaster", 0.02, false));
        var w = f.Wall(0, 0, Length, 0, type, height: Height);
        Wedge(f, w, 0.34);
        var parts = Parts(f, w);
        List<double> Ys(string key, double x) => YsAt(parts.Single(p => p.Key == key).Solid.Vertices, x);
        var k = -0.2 / Length;
        var cos = 1 / Math.Sqrt(1 + k * k);
        // The straight face's plaster: straight, its thickness.
        Same([-0.27, -0.25], Ys("layer:0", 0));
        Same([-0.27, -0.25], Ys("layer:0", Length));
        // The slanted face's plaster: its thickness normal to its face, on the face at both ends.
        var w2 = 0.02 / cos;
        Same([0.27 - w2, 0.27], Ys("layer:2", 0));
        Same([0.07 - w2, 0.07], Ys("layer:2", Length));
        Assert.Equal(Length * Height * 0.02 / cos, Measure.Volume(parts.Single(p => p.Key == "layer:2").Solid), 9);
        // The core between them takes the whole change.
        Same([-0.25, 0.27 - w2], Ys("layer:1", 0));
        Same([-0.25, 0.07 - w2], Ys("layer:1", Length));
        Assert.Equal(Length * Height * (0.54 + 0.34) / 2, Volume(f, w), 9);
        // Quantities: each finish its own thickness, the core its mean.
        Assert.Equal(0.02, Q(f, w, "Lapin_WallLayerQuantities", "Width", "layer:0"), 9);
        Assert.Equal(0.02, Q(f, w, "Lapin_WallLayerQuantities", "Width", "layer:2"), 9);
        Assert.Equal(0.52 - w2 - 0.1, Q(f, w, "Lapin_WallLayerQuantities", "Width", "layer:1"), 9);
        Assert.Equal(0.44, Q(f, w, "Qto_WallBaseQuantities", "Width"), 9);
        // Another layer may take it: the core then keeps its thickness.
        Set(f, w, new JsonObject { [WallWedge.Key] = 0.53, [WallTaper.LayerKey] = 2 });
        parts = Parts(f, w);
        Assert.Equal(Length * Height * 0.5, Measure.Volume(parts.Single(p => p.Key == "layer:1").Solid), 9);
        Assert.Equal(Length * Height * 0.015, Measure.Volume(parts.Single(p => p.Key == "layer:2").Solid), 9);
        Assert.Null(f.Session.Geometry(w)!.Diagnostics);
        // Not when it leaves that layer under 10 mm: the wall keeps its thickness and says why.
        Wedge(f, w, 0.5);
        Assert.Contains("less than 10 mm", Problem(f, w));
        Assert.Equal(Length * Height * 0.54, Volume(f, w), 9);
    }

    [Fact]
    public void What_stage_L3_cannot_build_keeps_its_thickness_and_says_why()
    {
        var f = new Fixture();
        var type = f.Type("Brick 300", ("Brick", 0.3, true));
        var thin = f.Wall(0, 0, Length, 0, type, height: Height);
        // 5 mm is under the least a layer keeps: refused by the command.
        Assert.ThrowsAny<Exception>(() => Wedge(f, thin, 0.005));
        Assert.Null(f.Model.Get(thin)!.Attrs[WallWedge.Key]);
        var both = f.Wall(0, 10, Length, 10, type, height: Height);
        var plain = Print(f, both);
        Set(f, both, new JsonObject { [WallWedge.Key] = 0.2, [WallTaper.Key] = 0.2 });
        Assert.Contains("tapered over its height", Problem(f, both));
        var arc = f.Wall(0, 20, Length, 20, type, height: Height);
        f.Session.Edit("set", e => { var x = e.Model.Get(arc)!; var at = x.CloneAttrs(); at[PathCurve.Key] = 0.8; e.Replace(x.With(attrs: at)); });
        Wedge(f, arc, 0.2);
        Assert.Contains("curved wall", Problem(f, arc));
        Assert.Null(WallWedge.Of(f.Model, f.Model.Get(arc)!));
    }

    [Fact]
    public void Setting_the_thickness_at_the_end_is_one_undo_step()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, Length, 0, f.Type("Brick 300", ("Brick", 0.3, true)), height: Height);
        var before = Print(f, w);
        Wedge(f, w, 0.5);
        Assert.NotEqual(before, Print(f, w));
        f.Session.Undo();
        Assert.Null(f.Model.Get(w)!.Attrs[WallWedge.Key]);
        Assert.Equal(before, Print(f, w));
    }

    [Fact]
    public void An_L_corner_of_a_tapered_wall_and_a_plain_one_meets_on_the_slanted_face()
    {
        var f = new Fixture();
        var type = f.Type("Stone 600", ("Stone", 0.6, true));
        var thin = f.Type("Brick 300", ("Brick", 0.3, true));
        var a = f.Wall(0, 0, Length, 0, type, height: Height);
        var b = f.Wall(Length, 0, Length, 4, thin, height: Height);
        Wedge(f, a, 0.4);
        // The slanted face: y = 0.3 − 0.04·x. B's inner face x = 4.85, its outer x = 5.15.
        double Face(double x) => 0.3 - 0.04 * x;
        // Whichever runs through, the corner on B's inner face lies on A's slanted face, shared by both walls.
        Assert.Contains(Bottom(Vertices(f, a)), p => Math.Abs(p.X - 4.85) < 1e-9 && Math.Abs(p.Y - Face(4.85)) < 1e-9);
        Assert.Contains(Bottom(Vertices(f, b)), p => Math.Abs(p.X - 4.85) < 1e-9 && Math.Abs(p.Y - Face(4.85)) < 1e-9);
        // No gap, no overlap: the union is the sum, and the plan area what the two outlines enclose.
        var union = Booleans(f).Union([.. Parts(f, a).Concat(Parts(f, b)).Select(p => p.Solid)], "union")!;
        Assert.Equal(Volume(f, a) + Volume(f, b), Measure.Volume(union), 6);
    }

    [Fact]
    public void A_wall_ending_on_a_slanted_face_stops_on_it()
    {
        var f = new Fixture();
        var type = f.Type("Stone 600", ("Stone", 0.6, true));
        var thin = f.Type("Brick 300", ("Brick", 0.3, true));
        var a = f.Wall(0, 0, Length, 0, type, height: Height);
        var b = f.Wall(2.5, 3, 2.5, 0, thin, height: Height);
        Wedge(f, a, 0.4);
        // B ends on A's left face: y = 0.3 − 0.04·x, at x = 2.35 and 2.65.
        var bottom = Bottom(Vertices(f, b));
        Assert.Contains(bottom, p => Math.Abs(p.X - 2.35) < 1e-9 && Math.Abs(p.Y - (0.3 - 0.04 * 2.35)) < 1e-9);
        Assert.Contains(bottom, p => Math.Abs(p.X - 2.65) < 1e-9 && Math.Abs(p.Y - (0.3 - 0.04 * 2.65)) < 1e-9);
        var union = Booleans(f).Union([.. Parts(f, a).Concat(Parts(f, b)).Select(p => p.Solid)], "union")!;
        Assert.Equal(Volume(f, a) + Volume(f, b), Measure.Volume(union), 6);
    }

    [Fact]
    public void An_opening_goes_right_through_a_tapered_wall()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, Length, 0, f.Type("Stone 600", ("Stone", 0.6, true)), height: Height);
        f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = w, ["along"] = 3.5, ["width"] = 1.2, ["height"] = 1.2, ["sill"] = 0.9 });
        Assert.Equal(Length * Height * 0.6 - 1.44 * 0.6, Volume(f, w), 6);
        Wedge(f, w, 0.3);
        // The hole takes out the trapezoid prism the wall has between 2.9 and 4.1 over the window's height.
        double Thick(double x) => 0.6 - 0.06 * x;
        var hole = 1.2 * 1.2 * (Thick(2.9) + Thick(4.1)) / 2;
        Assert.Equal(Length * Height * 0.45 - hole, Volume(f, w), 6);
    }

    [Fact]
    public void IFC_writes_a_tapered_wall_with_its_layer_set_and_no_usage_and_reads_it_back_as_the_same_wall()
    {
        var f = new Fixture();
        var type = f.Type("Plastered stone", ("Plaster", 0.02, false), ("Stone", 0.5, true), ("Plaster", 0.02, false));
        var w = f.Wall(0, 0, Length, 0, type, height: Height);
        var plain = f.Wall(0, 5, Length, 5, type, height: Height);
        Set(f, w, new JsonObject { [WallWedge.Key] = 0.34, [WallTaper.FaceKey] = WallWedge.Centre });
        var volume = Volume(f, w);
        var path = Path.Combine(_dir, "wedge.ifc");
        IfcExport.Write(f.Session, path, null);
        var lines = File.ReadAllText(path).Split('\n');
        // The intent in Lapin_Intent.
        Assert.Contains(lines, l => l.Contains("'thicknessEnd'"));
        // IFC 4.3: a wall whose thickness changes along its path has no IfcMaterialLayerSetUsage; its layer set is associated itself.
        // The plain wall keeps its usage: one in the file.
        Assert.Single(lines, l => l.Contains("IFCMATERIALLAYERSETUSAGE("));
        var setRef = lines.Single(l => l.Contains("IFCMATERIALLAYERSET(")).Split('=')[0];
        Assert.Contains(lines, l => l.Contains("IFCRELASSOCIATESMATERIAL(") && l.TrimEnd().EndsWith(setRef + ");"));
        Assert.DoesNotContain(lines, l => l.Contains("IFCMATERIALLAYERWITHOFFSETS"));
        var g = new Fixture();
        IfcImport.Run(g.Session, path, null, out _);
        var back = g.Model.Get(w)!;
        Assert.Equal(0.34, back.Num(WallWedge.Key), 9);
        Assert.Equal(WallWedge.Centre, WallWedge.FaceOf(g.Model, back));
        Assert.False(StoredBodies.Has(back));
        Assert.Equal(volume, Volume(g, w), 6);
        Assert.NotNull(g.Model.Get(plain));
    }

    [Fact]
    public void A_room_against_a_tapered_wall_has_its_true_outline()
    {
        var f = new Fixture();
        var t = f.Type("Brick 200", ("Brick", 0.2, true));
        var a = f.Wall(0, 0, 10, 0, t); f.Wall(10, 0, 10, 6, t); f.Wall(10, 6, 0, 6, t); f.Wall(0, 6, 0, 0, t);
        // Its outer (right) face stays; its inner face from y = 0.1 at x = 0 to 0.5 at x = 10.
        Wedge(f, a, 0.6);
        var o = f.Session.Query("architecture.outlineInside", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 5, ["y"] = 3 })!;
        var pts = o["points"]!.AsArray().Select(p => new Vec2((double)p![0]!, (double)p[1]!)).ToList();
        var area = Math.Abs(Polygon2.SignedArea(pts));
        Assert.Equal(9.8 * 5.8 - 0.04 * (9.9 * 9.9 - 0.1 * 0.1) / 2, area, 6);
    }

    [Fact]
    public void Layered_walls_meet_a_tapered_one_layer_by_layer_with_no_gap_or_overlap()
    {
        var f = new Fixture();
        var type = f.Type("Plastered stone", ("Plaster", 0.02, false), ("Stone", 0.5, true), ("Plaster", 0.02, false));
        var a = f.Wall(0, 0, Length, 0, type, height: Height);
        var b = f.Wall(Length, 0, Length, 4, type, height: Height);
        var c = f.Wall(2.5, 4, 2.5, 0, type, height: Height);
        Wedge(f, a, 0.34);
        var parts = new[] { a, b, c }.SelectMany(id => Parts(f, id)).Select(p => p.Solid).ToList();
        var union = Booleans(f).Union(parts, "union")!;
        Assert.Equal(parts.Sum(Measure.Volume), Measure.Volume(union), 6);
        // C's plaster ends on A's slanted face (its plaster on the face's line, its core through A's plaster to A's core).
        double Face(double x) => 0.27 - 0.04 * x;
        Assert.Null(f.Session.Geometry(a)!.Diagnostics);
        Assert.Contains(Bottom(Parts(f, c).SelectMany(p => p.Solid.Vertices)), v => Math.Abs(v.Y - Face(v.X)) < 1e-9);
    }
}
