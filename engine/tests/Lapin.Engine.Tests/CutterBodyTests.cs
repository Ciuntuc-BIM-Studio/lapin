using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Protocol;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Cutter bodies (decision 1233, docs/plan-cutter-bodies.md): a cutter takes its volume from the other parts of its assembly that it
/// reaches, worked out on every ask: it follows the assembly when it moves and the carcass's sizes when they change, a removed cutter
/// gives the panel back, each command is one undo step, the cut parts keep their ids, quantities read the cut bodies and never the
/// cutters, and IFC voids the cut parts with openings.
/// </summary>
public sealed class CutterBodyTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static double Volume(Fixture f, string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value;

    // The carcass's defaults: W 0.6, D 0.56, H 0.72, T 0.018, B 0.008.
    static double Panels(double w = 0.6, double d = 0.56, double h = 0.72, double t = 0.018, double b = 0.008) =>
        2 * d * h * t + 2 * (w - 2 * t) * (d - b) * t + (w - 2 * t) * (h - 2 * t) * b;

    /// <summary>A hole 5 mm across, 12 mm deep, as its chords make it (a little less than the circle's).</summary>
    const double Hole = Math.PI * 0.0025 * 0.0025 * 0.012;

    static List<string> Builtins(Fixture f, params string[] keys) =>
        [.. f.Run("studio.addBuiltinPart", O(("keys", J([.. keys.Select(k => (JsonNode)k)]))))!["ids"]!.AsArray().Select(x => (string)x!)];

    /// <summary>A carcass at <paramref name="x"/>, with the parts given inserted into it in the same step.</summary>
    static (string Carcass, List<string> With) Cabinet(Fixture f, string carcassType, double x = 0, params string[] with)
    {
        var r = f.Run("studio.placePart", O(("typeId", carcassType), ("storeyId", f.Storey), ("at", J(x, 0)),
            ("with", J([.. with.Select(t => (JsonNode)O(("typeId", t)))]))))!;
        return ((string)r["id"]!, [.. (r["with"]?.AsArray() ?? []).Select(n => (string)n!)]);
    }

    static int HolesIn(double h) => (int)Math.Floor((h - 0.2) / 0.032 + 0.0001) + 1;

    [Fact]
    public void Pin_holes_are_drilled_into_both_sides_of_their_carcass_only()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "shelf-pin-holes");
        var (carcass, with) = Cabinet(f, ids[0], 0, ids[1]);
        var holes = with.Single();
        // 17 holes a row, two rows a side, two sides.
        var taken = Panels() - Volume(f, carcass);
        Assert.InRange(taken, 0.95 * 4 * HolesIn(0.72) * Hole, 4 * HolesIn(0.72) * Hole * 1.0001);
        // Only the sides: the bottom, the top and the back stay whole.
        var parts = f.Session.Geometry(carcass)!.Parts.ToDictionary(p => p.Name, p => Measure.Volume(p.Solid));
        Assert.Equal((0.6 - 0.036) * 0.552 * 0.018, parts["Bottom"], 9);
        Assert.Equal((0.6 - 0.036) * (0.72 - 0.036) * 0.008, parts["Back"], 9);
        Assert.True(parts["Left side"] < 0.56 * 0.72 * 0.018 - 30 * Hole);
        // Another carcass standing in the same place but not in the assembly is not cut.
        var (alone, _) = Cabinet(f, ids[0], 0);
        Assert.Equal(Panels(), Volume(f, alone), 9);
        // The cutter is a ghost: no body, no quantities, its edges drawn in its colour.
        var g = f.Session.Geometry(holes)!;
        Assert.Empty(g.Parts);
        Assert.NotEmpty(g.Lines!);
        Assert.Equal(Cutters.Color, g.LineColor);
        // Its lines go to the views as a ghost (drawn through the panels, hidden with View → Cutters); the carcass's have none.
        Assert.True(g.GhostLines);
        var render = f.Session.Snapshot().Render;
        Assert.True(render.Single(r => r.NodeId == holes).GhostLines);
        // A cutter's ghost is no reference: lit, it takes the selection's colour as other lines do.
        Assert.Null(render.Single(r => r.NodeId == holes).GhostReference);
        Assert.Null(render.Single(r => r.NodeId == carcass).GhostLines);
        Assert.Empty(f.Session.Quantities(holes));
        var cutters = f.Session.Query("studio.cutters", O(("id", holes)))!.AsObject();
        Assert.True((bool)cutters["cutter"]!);
        Assert.Equal(carcass, (string)cutters["cuts"]!.AsArray().Single()!["id"]!);
        Assert.Equal(holes, (string)f.Session.Query("studio.cutters", O(("id", carcass)))!["cutBy"]!.AsArray().Single()!["id"]!);
    }

    [Fact]
    public void The_holes_follow_the_carcass_height_and_thickness()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "shelf-pin-holes");
        var (carcass, with) = Cabinet(f, ids[0], 0, ids[1]);
        var holes = with.Single();
        f.Run("studio.setPartValues", O(("ids", J(carcass)), ("values", O(("H", 0.9), ("T", 0.025)))));
        var taken = Panels(h: 0.9, t: 0.025) - Volume(f, carcass);
        Assert.InRange(taken, 0.95 * 4 * HolesIn(0.9) * Hole, 4 * HolesIn(0.9) * Hole * 1.0001);
        // The holes start at the thicker side's inner face, 12 mm deep, and run up to the new top.
        var body = f.Session.Query("studio.partPreview", O(("id", holes)))!["bodies"]!.AsArray().Single()!;
        Assert.True((bool)body["cutter"]!);
        var xs = body["edges"]!.AsArray().SelectMany(e => new[] { (double)e![0]!, (double)e[3]! }).ToList();
        Assert.Equal(0.025 - 0.012, xs.Min(), 6);
        Assert.Equal(0.6 - 0.025 + 0.012, xs.Max(), 6);
        var zs = body["edges"]!.AsArray().SelectMany(e => new[] { (double)e![2]!, (double)e[5]! }).ToList();
        Assert.Equal(0.1 + 0.032 * (HolesIn(0.9) - 1) + 0.0025, zs.Max(), 4);
        // What it follows, said.
        var follows = f.Session.Query("studio.cutters", O(("id", holes)))!["follows"]!.AsArray();
        Assert.Equal(0.9, (double)follows.Single(x => (string?)x!["key"] == "H")!["value"]!, 9);
    }

    [Fact]
    public void The_cut_moves_with_the_assembly_and_the_panels_keep_their_ids()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "shelf-pin-holes");
        var (carcass, with) = Cabinet(f, ids[0], 0, ids[1]);
        var before = Volume(f, carcass);
        var group = Groups.Of(f.Model, carcass)!.Id;
        Assert.Equal(group, Groups.Of(f.Model, with[0])!.Id);
        f.Run("element.transform", O(("ids", J(group)), ("op", "move"), ("by", J(3, 2))));
        Assert.Equal(before, Volume(f, carcass), 9);
        Assert.NotNull(f.Model.Get(carcass));
        Assert.True(Measure.Bounds(f.Session.Geometry(carcass)!.Parts[0].Solid)!.Value.Min.X > 2.9);
        // Turned too: still cut the same.
        f.Run("element.transform", O(("ids", J(group)), ("op", "rotate"), ("center", J(3, 2)), ("angle", 90)));
        Assert.Equal(before, Volume(f, carcass), 8);
        // Only the cutter moved away from it: nothing left to take.
        f.Run("element.transform", O(("ids", J(with[0])), ("op", "move"), ("by", J(10, 0))));
        Assert.Equal(Panels(), Volume(f, carcass), 9);
    }

    [Fact]
    public void A_removed_cutter_gives_the_panels_back_and_each_command_is_one_undo_step()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "shelf-pin-holes");
        var (carcass, with) = Cabinet(f, ids[0], 0, ids[1]);
        var cut = Volume(f, carcass);
        f.Run("element.delete", O(("ids", J(with[0]))));
        Assert.Equal(Panels(), Volume(f, carcass), 9);
        f.Session.Undo();
        Assert.Equal(cut, Volume(f, carcass), 9);
        // The placing with its insert was one step.
        f.Session.Undo();
        Assert.Null(f.Model.Get(carcass));
        Assert.Null(f.Model.Get(with[0]));
        f.Session.Redo();
        Assert.Equal(cut, Volume(f, carcass), 9);
        // Not a cutter any more (an attribute on the placed part takes nothing away while its part's bodies are cutters).
        f.Run("group.remove", O(("ids", J(with[0]))));
        Assert.Equal(Panels(), Volume(f, carcass), 9);
        f.Session.Undo();
        Assert.Equal(cut, Volume(f, carcass), 9);
    }

    [Fact]
    public void An_adjustable_shelf_clicked_into_a_carcass_drills_its_pins_and_sits_on_them()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "adjustable-shelf");
        var (carcass, _) = Cabinet(f, ids[0], 2);
        f.Run("studio.setPartValues", O(("ids", J(carcass)), ("values", O(("W", 0.8)))));
        // A click inside the carcass's footprint, anywhere: the shelf takes the carcass's place and sizes.
        var r = f.Run("studio.placePart", O(("typeId", ids[1]), ("storeyId", f.Storey), ("at", J(2.3, 0.2)), ("into", "auto")))!;
        var shelf = (string)r["id"]!;
        Assert.Equal(carcass, (string)r["hostId"]!);
        Assert.Equal(J(2, 0).ToJsonString(), f.Model.Get(shelf)!.Attrs["at"]!.ToJsonString());
        // On the full 32 mm rows: the shelf sits on the hole nearest 360 mm (100 + 32 × 8 = 356), 0.8 wide less the sides and gaps.
        var g = f.Session.Geometry(shelf)!;
        var board = g.Parts.Single();
        var box = Measure.Bounds(board.Solid)!.Value;
        Assert.Equal(0.356 + 0.0025, box.Min.Z, 6);
        Assert.Equal(0.8 - 2 * 0.018 - 0.002, box.Max.X - box.Min.X, 6);
        Assert.Equal(0.8 - 2 * 0.018 - 0.002, f.Session.Quantities(shelf).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value / (0.018 * (0.56 - 0.008 - 0.004)), 6);
        var full = Panels(w: 0.8) - Volume(f, carcass);
        Assert.InRange(full, 0.95 * 4 * HolesIn(0.72) * Hole, 4 * HolesIn(0.72) * Hole * 1.0001);
        // Only its own four pins.
        f.Run("studio.setPartValues", O(("ids", J(shelf)), ("values", O(("System", 0), ("ShelfZ", 0.4)))));
        Assert.InRange(Panels(w: 0.8) - Volume(f, carcass), 0.95 * 4 * Hole, 4 * Hole * 1.0001);
        Assert.Equal(0.4, Measure.Bounds(f.Session.Geometry(shelf)!.Parts.Single().Solid)!.Value.Min.Z, 6);
        // A click outside every carcass places it alone.
        var lone = f.Run("studio.placePart", O(("typeId", ids[1]), ("storeyId", f.Storey), ("at", J(9, 9)), ("into", "auto")))!;
        Assert.Null(lone["hostId"]);
        Assert.Null(Groups.Of(f.Model, (string)lone["id"]!));
    }

    [Fact]
    public void Any_solid_marked_a_cutter_cuts_its_group_narrowed_by_its_filter()
    {
        var f = F();
        string Box(double x, double w, string name) => (string)f.Run("studio.primitive", O(("shape", "box"), ("storeyId", f.Storey), ("at", J(x, 0)), ("width", w), ("length", 1), ("height", 1), ("name", name)))!["id"]!;
        var a = Box(0, 1, "Panel A");
        var b = Box(2, 1, "Panel B");
        var tool = Box(1.0, 2, "Drill");
        double V(string id) => Volume(f, id);
        var (va, vb) = (V(a), V(b));
        f.Run("group.create", O(("ids", J(a, b, tool))));
        Assert.Equal(va, V(a), 9);
        f.Run("studio.setCutter", O(("ids", J(tool)), ("cutter", true)));
        Assert.True(V(a) < va - 0.1);
        Assert.True(V(b) < vb - 0.1);
        Assert.Empty(f.Session.Quantities(tool));
        // Only what is named so.
        f.Run("studio.setCutter", O(("ids", J(tool)), ("cutFilter", "panel b")));
        Assert.Equal(va, V(a), 9);
        Assert.True(V(b) < vb - 0.1);
        // Only the ones chosen.
        f.Run("studio.setCutter", O(("ids", J(tool)), ("cutFilter", null), ("cutOnly", J(a))));
        Assert.True(V(a) < va - 0.1);
        Assert.Equal(vb, V(b), 9);
        f.Run("studio.setCutter", O(("ids", J(tool)), ("cutter", false)));
        Assert.Equal(va, V(a), 9);
        Assert.NotEmpty(f.Session.Quantities(tool));
    }

    static string Export(Fixture f)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "cabinet.ifc", new IfcExportOptions());
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    [Fact]
    public void IFC_voids_each_cut_side_with_an_opening_and_leaves_the_cutter_out()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "adjustable-shelf");
        var (carcass, with) = Cabinet(f, ids[0], 0, ids[1]);
        var ifc = Export(f);
        // One opening a side (the cutter's body of holes), each voiding the carcass, under ids the same at every export.
        Assert.Equal(2, Regex.Matches(ifc, @"IFCOPENINGELEMENT\(").Count);
        Assert.Equal(2, Regex.Matches(ifc, @"IFCRELVOIDSELEMENT\(").Count);
        Assert.Contains("Cut by Adjustable shelf", ifc);
        Assert.Equal(Regex.Matches(ifc, @"IFCOPENINGELEMENT\('([^']+)'").Select(m => m.Groups[1].Value), Regex.Matches(Export(f), @"IFCOPENINGELEMENT\('([^']+)'").Select(m => m.Groups[1].Value));
        // The shelf is written with its board only; the carcass whole, the holes being its openings.
        Assert.Contains("'Adjustable shelf'", ifc);
        Assert.Contains("'Cabinet carcass'", ifc);
        Assert.NotNull(f.Model.Get(with[0]));
    }

    [Fact]
    public void A_project_with_cutters_saves_and_opens_the_same()
    {
        var f = F();
        var ids = Builtins(f, "cabinet-carcass", "shelf-pin-holes");
        var (carcass, _) = Cabinet(f, ids[0], 0, ids[1]);
        var cut = Volume(f, carcass);
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = LapinPackage.Read(ms);
        var g = F();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        Assert.Equal(cut, Volume(g, carcass), 9);
        // Adding Lapin's part again gives the one in the project.
        Assert.Equal(ids, Builtins(g, "cabinet-carcass", "shelf-pin-holes"));
    }
}
