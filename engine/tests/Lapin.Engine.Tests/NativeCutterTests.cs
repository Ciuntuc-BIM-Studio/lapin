using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A Studio cutter cuts a native element (decisions 4190–4194; the Trei Ierarhi example's finding 1: funerary niches in a native
/// wall): a wall, a floor, a roof, a column, a beam, a footing or a pile of the cutter's group that the cutter names
/// (<c>cutOnly</c>) loses the cutter's volume, staying what it is: its layers, its quantities, its plan (the niche in its cut) and,
/// in IFC, an IfcWall voided by an IfcOpeningElement. Unnamed, it stays whole (a cutter by itself cuts Studio parts only); a
/// cutter naming what it cannot cut says so.
/// </summary>
public sealed class NativeCutterTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StructureModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static double Volume(Fixture f, string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).First(q => q.Name == "NetVolume").Value;
    static double Width(Fixture f, string wall) => f.Session.Quantities(wall).SelectMany(q => q.Quantities).First(q => q.Name == "Width").Value;

    /// <summary>A box 1 m along x, <paramref name="deep"/> along y and 1 m high (or <paramref name="height"/>), the middle of its base at (x, y, z).</summary>
    static string Box(Fixture f, double x, double y, double z, double deep, string name = "Niche", double height = 1) =>
        (string)f.Run("studio.primitive", O(("shape", "box"), ("storeyId", f.Storey), ("at", J(x, y, z)), ("width", 1), ("length", deep), ("height", height), ("name", name)))!["id"]!;

    static List<DLine> Plan(Fixture f)
    {
        var (d, _, problem) = Views.Generate(f.Session.Reader, Views.Find(f.Model, "plan:" + f.Storey)!);
        Assert.True(d != null, problem);
        return d!.Lines;
    }

    static string Export(Fixture f)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "niche.ifc", new IfcExportOptions());
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    [Fact]
    public void A_cutter_naming_a_native_wall_cuts_a_through_hole_and_a_blind_niche_into_it()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var (whole, t) = (Volume(f, wall), Width(f, wall));
        var layers = f.Session.Geometry(wall)!.Parts.Count;
        // Its faces (the default type's layers are not the same on both sides of its axis).
        var (y0, y1) = (f.Bounds(wall).Min.Y, f.Bounds(wall).Max.Y);
        Assert.Equal(t, y1 - y0, 9);
        // A hole right through (x 1.5–2.5, z 0.5–1.5) and a niche 0.1 m deep in the face at y1 (x 4–5, z 0.5–1.5).
        var hole = Box(f, 2, 0, 0.5, 1, "Hole");
        var niche = Box(f, 4.5, y1 - 0.1 + 0.4, 0.5, 0.8);
        f.Run("group.create", O(("ids", J(wall, hole, niche))));
        // In the group but not named: a cutter by itself cuts Studio parts only, the wall stays whole.
        f.Run("studio.setCutter", O(("ids", J(hole, niche)), ("cutter", true)));
        Assert.Equal(whole, Volume(f, wall), 9);
        // Named: cut.
        f.Run("studio.setCutter", O(("ids", J(hole, niche)), ("cutOnly", J(wall))));
        Assert.Equal(whole - 1 * t * 1 - 1 * 0.1 * 1, Volume(f, wall), 6);
        // It is still the wall: its class, its id, its layers.
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Class);
        Assert.Equal(layers, f.Session.Geometry(wall)!.Parts.Select(p => p.Key).Distinct().Count());
        Assert.Null(f.Session.Geometry(wall)!.Diagnostics);
        // The plan (cut at 1.2 m) shows both: no face across the hole, the niche's back 0.1 m inside its face.
        var lines = Plan(f);
        // (The plan's default style draws the wall's faces at its structure, not at its finishes: the lines are found by where they run.)
        List<(double Y, double From, double To)> along = [.. lines.Where(l => l.Element == wall && l.Role == LineRole.Cut && Math.Abs(l.A.Y - l.B.Y) < 1e-6)
            .Select(l => (l.A.Y, Math.Min(l.A.X, l.B.X), Math.Max(l.A.X, l.B.X)))];
        List<double> At(double x) => [.. along.Where(l => l.From < x && x < l.To).Select(l => l.Y).Order()];
        Assert.Equal(2, At(1).Count);
        Assert.Empty(At(2));
        var across = At(4.5);
        Assert.Equal(2, across.Count);
        Assert.Equal(At(1)[0], across[0], 6);
        Assert.Equal(y1 - 0.1, across[1], 6);
        Assert.True(across[1] < At(1)[1] - 0.01);
        // The hole's jambs are cut lines across the wall.
        Assert.Contains(lines, l => l.Element == wall && l.Role == LineRole.Cut && Math.Abs(l.A.X - 1.5) < 1e-6 && Math.Abs(l.B.X - 1.5) < 1e-6);
        // What the cutter says of itself, and the wall of what cuts it.
        var says = f.Session.Query("studio.cutters", O(("id", hole)))!;
        Assert.Contains(says["cuts"]!.AsArray(), x => (string?)x!["id"] == wall);
        Assert.Contains(f.Session.Query("studio.cutters", O(("id", wall)))!["cutBy"]!.AsArray(), x => (string?)x!["id"] == niche);

        // One undo step each way, the wall's id kept.
        f.Session.Undo();
        Assert.Equal(whole, Volume(f, wall), 9);
        f.Session.Redo();
        Assert.Equal(whole - t - 0.1, Volume(f, wall), 6);
        // The cut follows the cutter: moved out of the wall, the wall is whole again.
        f.Run("studio.place", O(("id", hole), ("at", J(2, 5, 0.5))));
        Assert.Equal(whole - 0.1, Volume(f, wall), 6);
    }

    [Fact]
    public void IFC_writes_the_wall_an_IfcWall_voided_by_an_opening_for_each_cut()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var before = Export(f);
        Assert.Empty(Regex.Matches(before, @"IFCOPENINGELEMENT\("));
        var hole = Box(f, 2, 0, 0.5, 1, "Hole");
        f.Run("group.create", O(("ids", J(wall, hole))));
        f.Run("studio.setCutter", O(("ids", J(hole)), ("cutter", true), ("cutOnly", J(wall))));
        var ifc = Export(f);
        Assert.Single(Regex.Matches(ifc, @"IFCOPENINGELEMENT\("));
        Assert.Single(Regex.Matches(ifc, @"IFCRELVOIDSELEMENT\("));
        Assert.Contains("Cut by Hole", ifc);
        // The wall is the same IfcWall (its GlobalId kept), the opening's id the same at every export, the cutter not written.
        string WallId(string text) => Regex.Match(text, @"IFCWALL[A-Z]*\('([^']+)'").Groups[1].Value;
        Assert.Equal(WallId(before), WallId(ifc));
        Assert.Equal(Regex.Match(ifc, @"IFCOPENINGELEMENT\('([^']+)'").Groups[1].Value, Regex.Match(Export(f), @"IFCOPENINGELEMENT\('([^']+)'").Groups[1].Value);
        Assert.DoesNotContain("IFCBUILDINGELEMENTPROXY", ifc);
    }

    [Fact]
    public void A_cutter_naming_what_it_cannot_cut_says_so()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var door = (string)f.Run("architecture.addDoor", O(("wallId", wall), ("along", 5)))!["id"]!;
        var hole = Box(f, 2, 0, 0.5, 1, "Hole");
        // A door is not cut by a cutter: refused when named.
        Assert.Throws<CommandException>(() => f.Run("studio.setCutter", O(("ids", J(hole)), ("cutter", true), ("cutOnly", J(door)))));
        // A wall named by a cutter that shares no group with it: the cutter says so, in its diagnostics and in studio.cutters.
        var whole = Volume(f, wall);
        f.Run("studio.setCutter", O(("ids", J(hole)), ("cutter", true), ("cutOnly", J(wall))));
        Assert.Equal(whole, Volume(f, wall), 9);
        Assert.Contains(f.Session.Geometry(hole)!.Diagnostics!, d => d.Contains("group"));
        var uncut = f.Session.Query("studio.cutters", O(("id", hole)))!["uncut"]!.AsArray();
        Assert.Equal(wall, (string?)uncut.Single()!["id"]);
        // Grouped with it, it cuts and says nothing.
        f.Run("group.create", O(("ids", J(wall, hole))));
        Assert.True(Volume(f, wall) < whole - 0.1);
        Assert.Null(f.Session.Geometry(hole)!.Diagnostics);
        Assert.Null(f.Session.Query("studio.cutters", O(("id", hole)))!["uncut"]);
    }

    [Fact]
    public void A_floor_and_a_column_are_cut_the_same_way()
    {
        var f = F();
        var slab = (string)f.Run("architecture.addSlab", O(("storeyId", f.Storey), ("points", J(J(10, 0), J(14, 0), J(14, 4), J(10, 4)))))!["id"]!;
        var column = (string)f.Run("structure.addColumn", O(("storeyId", f.Storey), ("x", 20), ("y", 0)))!["id"]!;
        var (vs, vc) = (Volume(f, slab), Volume(f, column));
        var a = Box(f, 12, 2, -0.5, 1, "Shaft");
        var b = Box(f, 20, 0.5, 1, 1, "Notch");
        f.Run("group.create", O(("ids", J(slab, column, a, b))));
        f.Run("studio.setCutter", O(("ids", J(a)), ("cutter", true), ("cutOnly", J(slab))));
        f.Run("studio.setCutter", O(("ids", J(b)), ("cutter", true), ("cutOnly", J(column))));
        Assert.True(Volume(f, slab) < vs - 0.01, $"slab {vs} → {Volume(f, slab)}");
        Assert.True(Volume(f, column) < vc - 0.001, $"column {vc} → {Volume(f, column)}");
        Assert.Equal(2, Regex.Matches(Export(f), @"IFCOPENINGELEMENT\(").Count);
    }

    [Fact]
    public void A_roof_and_a_beam_are_cut_the_same_way()
    {
        var f = F();
        var roof = (string)f.Run("architecture.addRoof", O(("storeyId", f.Storey), ("points", J(J(30, 0), J(40, 0), J(40, 8), J(30, 8)))))!["id"]!;
        var beam = (string)f.Run("structure.addBeam", O(("storeyId", f.Storey), ("x1", 50), ("y1", 0), ("x2", 56), ("y2", 0)))!["id"]!;
        double Built(string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
        // A box 1 × 1 m in plan through the whole height of each one's bounds (the roof: a quarter of the way in, on one slope).
        string Through(string id, double fx, string name)
        {
            var b = f.Bounds(id);
            return Box(f, b.Min.X + (b.Max.X - b.Min.X) * fx, (b.Min.Y + b.Max.Y) / 2, b.Min.Z - 0.5, 1, name, b.Max.Z - b.Min.Z + 1);
        }
        var (vr, vb) = (Built(roof), Built(beam));
        var (a, b) = (Through(roof, 0.25, "Roof light"), Through(beam, 0.5, "Sleeve"));
        f.Run("group.create", O(("ids", J(roof, beam, a, b))));
        f.Run("studio.setCutter", O(("ids", J(a)), ("cutter", true), ("cutOnly", J(roof))));
        f.Run("studio.setCutter", O(("ids", J(b)), ("cutter", true), ("cutOnly", J(beam))));
        Assert.True(Built(roof) < vr - 0.01, $"roof {vr} → {Built(roof)}");
        Assert.True(Built(beam) < vb - 0.001, $"beam {vb} → {Built(beam)}");
        Assert.Null(f.Session.Geometry(roof)!.Diagnostics);
        Assert.Null(f.Session.Geometry(beam)!.Diagnostics);
    }
}
