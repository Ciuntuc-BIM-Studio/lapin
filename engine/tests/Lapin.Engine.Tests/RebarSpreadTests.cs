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
/// A bar drawn laid at a step by the cover across its drawing, the count worked out from its host every time (GitHub #335,
/// decision 4752), and spread along a line in its drawing's plane by the covers at the line's ends, a count at a step, or a step
/// it does not exceed (GitHub #341, decision 4753). The schedule, the label and 3D count every copy.
/// </summary>
public class RebarSpreadTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static JsonArray Pens(JsonObject d) => (JsonArray)d["pens"]!;
    static int Lines(JsonObject d) => Pens(d).Where(p => (string?)p!["layer"] == RebarShapes.LongitudinalLayer && (double)p["width"]! > 0.2).Sum(p => ((p!["segments"] as JsonArray)?.Count ?? 0) / 4);
    static List<string?> Texts(JsonObject d) => Pens(d).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"]) ?? []).ToList();
    static int Scheduled(Fixture f, string bar) => RebarSchedule.Entries(f.Model, f.Session.Geometry).Single(x => x.Mark == Rebars.Mark(f.Model.Get(bar)!)).Count;
    static List<Vec3[]> Bars(Fixture f, string bar) => Rebar3D.Bars(f.Model, null, f.Session.Geometry, f.Model.Get(bar)!, RebarSettings.Of(f.Model));

    [Theory]
    [InlineData(0.15, 2.938, 21)]
    [InlineData(0.2, 2.938, 16)]
    [InlineData(3.0, 2.938, 2)]
    public void The_count_at_a_step_by_the_cover_is_the_span_over_the_step_rounded_up_and_one(double step, double span, int n)
    {
        Assert.Equal(n, Rebar3D.FillCount(span, step));
        Assert.True(span / (n - 1) <= step + 1e-12, "the step laid is never more than the step typed");
        Assert.Equal(1, Rebar3D.FillCount(0, step));
    }

    [Fact]
    public void A_bar_in_a_wall_s_plan_at_a_step_by_the_cover_follows_the_wall_s_height()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var plan = "plan:" + f.Storey;
        var bar = Id(f.Run("rebar.add", new JsonObject { ["viewId"] = plan, ["shape"] = "straight", ["at"] = new JsonArray(2, 0), ["params"] = new JsonObject { ["length"] = 0.5 } }));
        Assert.Equal(wall, f.Model.Get(bar)!.Str("host"));
        // 150 mm by the cover: the wall's 3 m less the cover and half a bar each end, 2.938 m, take 21 bars 146.9 mm apart.
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["across"] = new JsonObject { ["mode"] = "fill", ["step"] = 0.15 } });
        Assert.Equal(21, Scheduled(f, bar));
        Assert.Equal(21, (int)f.Model.Get(bar)!.Attrs["across"]!["count"]!);
        var zs = Bars(f, bar).Select(b => b[0].Z).Order().ToList();
        Assert.Equal(21, zs.Count);
        Assert.Equal(0.031, zs[0], 6);
        Assert.Equal(2.938 / 20, zs[1] - zs[0], 6);
        Assert.Contains("21Ø12 L=500", Texts(Drawing(f, plan)));
        var described = (JsonObject)f.Session.Query("rebar.describe", new JsonObject { ["id"] = bar })!;
        Assert.Equal(21, (int)described["pieces"]!);
        Assert.Equal("fill", (string?)described["across"]!["mode"]);
        // The wall made lower: the count follows with no command on the bar (it is worked out, not kept).
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["height"] = 2.4 });
        Assert.Equal(17, Scheduled(f, bar));
        // Without a host there is nothing to measure: refused, the count at a step still had.
        var loose = Id(f.Run("rebar.add", new JsonObject { ["viewId"] = plan, ["shape"] = "straight", ["at"] = new JsonArray(2, 3), ["params"] = new JsonObject { ["length"] = 0.5 } }));
        Assert.Null(f.Model.Get(loose)!.Str("host"));
        Assert.Throws<CommandException>(() => f.Run("rebar.update", new JsonObject { ["id"] = loose, ["across"] = new JsonObject { ["mode"] = "fill", ["step"] = 0.15 } }));
        Assert.Throws<CommandException>(() => f.Run("rebar.update", new JsonObject { ["id"] = bar, ["across"] = new JsonObject { ["mode"] = "spread", ["step"] = 0.15 } }));
    }

    [Fact]
    public void A_bar_is_spread_along_a_line_in_its_drawing_by_the_covers_at_a_step_or_at_a_step_by_the_covers()
    {
        var f = F();
        var view = Id(f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(8, 0), ["scale"] = 50 }));
        // A bar standing up at x = 0.5, spread along a 2 m line from x = 0 (no host: the settings' 25 mm cover).
        var bar = Id(f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(0.5, 1), ["rotation"] = 90, ["params"] = new JsonObject { ["length"] = 0.3 }, ["diameter"] = 0.012 }));
        Assert.Null(f.Model.Get(bar)!.Str("host"));
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["spread"] = new JsonObject { ["start"] = new JsonArray(0, 1), ["end"] = new JsonArray(2, 1), ["mode"] = "cover", ["count"] = 3 } });
        // By the covers: the first and the last copy 25 mm and half a bar in from the line's ends.
        Assert.Equal(new[] { 0.031, 1.0, 1.969 }, Bars(f, bar).Select(b => Math.Round(b[0].X, 6)).Order());
        Assert.Equal(3, Scheduled(f, bar));
        var d = Drawing(f, view);
        Assert.Equal(3, Lines(d));
        Assert.Contains("3Ø12 L=300", Texts(d));
        // At a step they do not exceed: 1.938 m at 500 mm, five copies 484.5 mm apart; the count kept for readers that cannot work it out.
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["spread"] = new JsonObject { ["mode"] = "fill", ["step"] = 0.5 } });
        var xs = Bars(f, bar).Select(b => b[0].X).Order().ToList();
        Assert.Equal(5, xs.Count);
        Assert.Equal(0.4845, xs[1] - xs[0], 6);
        Assert.Equal(5, (int)f.Model.Get(bar)!.Attrs["spread"]!["count"]!);
        var described = (JsonObject)f.Session.Query("rebar.describe", new JsonObject { ["id"] = bar })!;
        Assert.Equal(5, (int)described["spread"]!["count"]!);
        Assert.Equal(0.4845, (double)described["spread"]!["step"]!, 6);
        // A count at a step from the bar as drawn, the way the line runs; along a slanted line (a wall's slanted edge), turned with it.
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["spread"] = new JsonObject { ["start"] = new JsonArray(0.5, 1), ["end"] = new JsonArray(1.5, 2), ["mode"] = "step", ["count"] = 4, ["step"] = 0.2 } });
        var copies = Bars(f, bar).Select(b => (X: Math.Round(b[0].X, 6), Z: Math.Round(b[0].Z, 6))).Order().ToList();
        var k = 0.2 / Math.Sqrt(2);
        Assert.Equal(Enumerable.Range(0, 4).Select(i => (Math.Round(0.5 + i * k, 6), Math.Round(1 + i * k, 6))), copies);
        // With two across the drawing as well: every copy of each.
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["across"] = new JsonObject { ["count"] = 2, ["mode"] = "step", ["step"] = 0.1 } });
        Assert.Equal(8, Scheduled(f, bar));
        Assert.Equal(8, Bars(f, bar).Count);
        // Moved, the line goes with the bar; taken away, one bar again; one undo step each.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(bar), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal("[1.5,1]", f.Model.Get(bar)!.Attrs["spread"]!["start"]!.ToJsonString());
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["spread"] = null });
        Assert.Equal(2, Scheduled(f, bar));
        f.Session.Undo();
        Assert.Equal(8, Scheduled(f, bar));
        Assert.Throws<CommandException>(() => f.Run("rebar.update", new JsonObject { ["id"] = bar, ["spread"] = new JsonObject { ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(0.001, 0) } }));
    }
}
