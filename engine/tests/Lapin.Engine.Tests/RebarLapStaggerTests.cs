using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The bridge script's rebar mail of 29.11.2026 (decision 3407): a drawn bar laid across its drawing at an offset (<c>across.offset</c>),
/// laps given in diameters (the project's and a set's own) or as a set's own length, and staggered splices in sets. Defaults unchanged.
/// </summary>
public class RebarLapStaggerTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static string Id(JsonNode? r) => (string)r!["id"]!;

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    [Fact]
    public void A_long_run_is_split_at_the_stock_and_a_staggered_one_first_shorter_by_its_shift()
    {
        // 30 m over a 12 m stock, lapped 0.6 m: 0–12, 11.4–23.4, 22.8–30.
        Assert.Equal([(0, 12, false, false), (11.4, 23.4, false, false), (22.8, 30, false, false)], RebarSets.Splits(0, 30, 0, 12, 0.6).Select(R));
        // Staggered by 1.3 laps (0.78 m): its first piece 11.22 m, the next ones 12 m.
        Assert.Equal([(0, 11.22, false, false), (10.62, 22.62, false, false), (22.02, 30, false, false)], RebarSets.Splits(0, 30, 0, 12, 0.6, 0.78).Select(R));
        // A shift that would leave the first piece no longer than the lap and half a metre is not made.
        Assert.Equal(RebarSets.Splits(0, 30, 0, 12, 0.6).Select(R), RebarSets.Splits(0, 30, 0, 12, 0.6, 11).Select(R));
        static (double, double, bool, bool) R((double A, double B, bool LegA, bool LegB) x) => (Math.Round(x.A, 9), Math.Round(x.B, 9), x.LegA, x.LegB);
    }

    [Fact]
    public void A_sets_lap_in_diameters_and_its_staggered_splices()
    {
        var f = F();
        var slab = Id(f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 15, 2) }));
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "B1" }));
        List<double> Lengths(int position) => [.. RebarSets.Lay(f.Model, f.Session.Geometry, f.Model.Get(set)!, RebarSettings.Of(f.Model))!.Pieces.Where(p => p.Position == position).Select(p => Math.Round(p.Length, 3))];
        // As before: 14.95 m lapped 50Ø = 0.6 m: 12 m and 3.55 m, every bar alike.
        Assert.Equal([12.0, 3.55], Lengths(0));
        Assert.Equal([12.0, 3.55], Lengths(1));
        // The set's own lap of 40Ø = 0.48 m: the second piece 14.975 − 11.545 = 3.43 m.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["lapDiameters"] = 40 });
        Assert.Equal([12.0, 3.43], Lengths(0));
        // Staggered: every other bar's first piece 1.3 laps (0.624 m) shorter, 11.376 m, its second 14.975 − 10.921 = 4.054 m.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["stagger"] = true });
        Assert.Equal([12.0, 3.43], Lengths(0));
        Assert.Equal([11.376, 4.054], Lengths(1));
        Assert.Equal([12.0, 3.43], Lengths(2));
        // A stagger of its own (2 m), a lap of its own (0.7 m, before the diameters): 14.975 − 11.325 = 3.65 m; staggered 10 m and 14.975 − 9.325 = 5.65 m.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["stagger"] = 2, ["lap"] = 0.7 });
        Assert.Equal([12.0, 3.65], Lengths(0));
        Assert.Equal([10.0, 5.65], Lengths(1));
        // Taken off: back to side by side at the settings' lap.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["stagger"] = false, ["lap"] = null, ["lapDiameters"] = null });
        Assert.Equal([12.0, 3.55], Lengths(1));
        Assert.Throws<CommandException>(() => f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["lapDiameters"] = 5 }));
    }

    [Fact]
    public void The_projects_lap_in_diameters_stands_where_it_names_no_length()
    {
        var f = F();
        Assert.Equal(0.6, RebarSettings.Of(f.Model).LapOf(0.012), 9);
        f.Run("rebar.setSettings", new JsonObject { ["lapDiameters"] = 40 });
        Assert.Equal(0.48, RebarSettings.Of(f.Model).LapOf(0.012), 9);
        Assert.Equal(0.64, RebarSettings.Of(f.Model).LapOf(0.016), 9);
        // A length named stands before it.
        f.Run("rebar.setSettings", new JsonObject { ["lapLength"] = 0.9 });
        Assert.Equal(0.9, RebarSettings.Of(f.Model).LapOf(0.012), 9);
        f.Run("rebar.setSettings", new JsonObject { ["lapLength"] = null, ["lapDiameters"] = null });
        Assert.Equal(0.6, RebarSettings.Of(f.Model).LapOf(0.012), 9);
        Assert.Throws<CommandException>(() => f.Run("rebar.setSettings", new JsonObject { ["lapDiameters"] = 300 }));
    }

    [Fact]
    public void A_bar_is_laid_across_its_drawing_at_an_offset()
    {
        var f = F();
        var beam = Id(f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 }));
        var top = Beams.Top(f.Model, f.Model.Get(beam)!);
        var along = Id(f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(6, 0), ["scale"] = 50 }));
        string Bar(JsonObject across) => Id(f.Run("rebar.add", new JsonObject { ["viewId"] = along, ["shape"] = "straight", ["at"] = new JsonArray(1, top - 0.2), ["params"] = new JsonObject { ["length"] = 4 }, ["diameter"] = 0.016, ["across"] = across }));
        List<double> Ys(string bar) => [.. Rebar3D.Bars(f.Model, null, id => f.Session.Geometry(id), f.Model.Get(bar)!, RebarSettings.Of(f.Model)).Select(b => Math.Round(b[0].Y, 6)).Order()];
        // At a step of 100 mm, three bars about the plane, then 50 mm off it.
        var centred = Ys(Bar(new JsonObject { ["count"] = 3, ["mode"] = "step", ["step"] = 0.1 }));
        Assert.Equal([-0.1, 0, 0.1], centred);
        var offBar = Bar(new JsonObject { ["count"] = 3, ["mode"] = "step", ["step"] = 0.1, ["offset"] = 0.05 });
        Assert.Equal(0.05, Rebar3D.Across.Of(f.Model.Get(offBar)!)!.Offset, 9);
        var off = Ys(offBar);
        Assert.Equal(0.2, off[2] - off[0], 6);
        Assert.Equal(0.05, Math.Abs(off[1]), 6);
        // By the cover in its host, the spread moved by 20 mm.
        var cover = Ys(Bar(new JsonObject { ["count"] = 2, ["mode"] = "cover" }));
        var moved = Ys(Bar(new JsonObject { ["count"] = 2, ["mode"] = "cover", ["offset"] = 0.02 }));
        Assert.Equal(0.02, Math.Abs(moved[0] - cover[0]), 6);
        Assert.Equal(moved[0] - cover[0], moved[1] - cover[1], 9);
    }
}
