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
/// Reinforcement shown symbolically (docs/plan-rebar-symbolic.md, decisions 3478-3482): which bars of a distribution a view draws
/// (all, the ends, one, some in the middle, a list), for the drawn distributions, the rebar sets and the free bar sets; the copies
/// a free set does not show never reach the drawing (nor its hidden lines), while 3D, the schedule and the quantities keep them all.
/// </summary>
public class RebarSymbolicTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static string Id(JsonNode? r) => (string)r!["id"]!;
    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static List<string> Texts(JsonObject d) => [.. ((JsonArray)d["pens"]!).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"] ?? "") ?? [])];

    // ─── Which bars: the rule ──────────────────────────────────────────────

    [Fact]
    public void The_modes_pick_their_bars_and_the_old_ones_pick_as_before()
    {
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9], new BarDisplay("all").Pick(10));
        // ends: the first, the middle and the last (show: "ends"), all of three or fewer.
        Assert.Equal([0, 5, 9], new BarDisplay("ends").Pick(10));
        Assert.Equal([0, 1, 2], new BarDisplay("ends").Pick(3));
        // one: the middle one (show: "one"), or the one asked for, the last when past the end.
        Assert.Equal([5], new BarDisplay("one").Pick(10));
        Assert.Equal([1], new BarDisplay("one").Pick(2));
        Assert.Equal([0], new BarDisplay("one").Pick(1));
        Assert.Equal([2], new BarDisplay("one", 2).Pick(10));
        Assert.Equal([9], new BarDisplay("one", 40).Pick(10));
        // middle N about the middle, kept within.
        Assert.Equal([4, 5, 6], new BarDisplay("middle", Count: 3).Pick(10));
        Assert.Equal([4, 5], new BarDisplay("middle", Count: 2).Pick(10));
        Assert.Equal([0, 1], new BarDisplay("middle", Count: 5).Pick(2));
        // A list within the distribution, in order; none left: the middle one.
        Assert.Equal([1, 7], new BarDisplay("list", Indices: [7, 1, 7, 12]).Pick(10));
        Assert.Equal([5], new BarDisplay("list", Indices: [12]).Pick(10));
        Assert.Empty(new BarDisplay("one").Pick(0));
        // Read back from what is kept: an object, or an old show.
        Assert.Equal(new BarDisplay("ends"), BarDisplay.From(JsonValue.Create("ends")));
        Assert.Equal([4, 5, 6], BarDisplay.From(new JsonObject { ["mode"] = "middle", ["count"] = 3 })!.Pick(10));
        Assert.Throws<CommandException>(() => BarDisplay.Checked(new JsonObject { ["mode"] = "some" }));
        Assert.Throws<CommandException>(() => BarDisplay.Checked(new JsonObject { ["mode"] = "one", ["index"] = -1 }));
        // Choosing a bar: the one shown; with add, into the list (or out of it), from what is shown now.
        Assert.Equal(new BarDisplay("one", 7), RebarDisplay.Chosen(new BarDisplay("one"), 10, 7, add: false));
        Assert.Equal([5, 7], RebarDisplay.Chosen(new BarDisplay("one"), 10, 7, add: true).Pick(10));
        Assert.Equal([7], RebarDisplay.Chosen(new BarDisplay("list", Indices: [5, 7]), 10, 5, add: true).Pick(10));
    }

    // ─── A distribution drawn on a view ────────────────────────────────────

    [Fact]
    public void A_distribution_draws_the_bars_its_display_picks_and_an_old_show_draws_as_before()
    {
        var f = F();
        var view = Id(f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(6, 0), ["scale"] = 50 }));
        // Eleven stirrups, 0.1 m apart, along 1 m.
        var run = Id(f.Run("rebar.addRun", new JsonObject { ["viewId"] = view, ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(1, 0), ["step"] = 0.1 }));
        var layer = RebarShapes.Def("stirrup").Layer;
        List<double> Drawn()
        {
            var mk = Views.Render(new Q(f), Views.Find(f.Model, view)!).Marks.First(m => m.Owner == run);
            return [.. mk.Lines.Where(l => l.Layer == layer && l.Dash == null).Select(l => Math.Round(l.A.X, 6)).Order()];
        }
        Assert.Equal(11, Drawn().Count);
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["show"] = "ends" });
        Assert.Equal([0, 0.5, 1], Drawn());
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["display"] = new JsonObject { ["mode"] = "middle", ["count"] = 3 } });
        Assert.Equal([0.4, 0.5, 0.6], Drawn());
        Assert.Null(f.Model.Get(run)!.Attrs["show"]);
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["display"] = new JsonObject { ["mode"] = "list", ["indices"] = new JsonArray(0, 10) } });
        Assert.Equal([0, 1], Drawn());
        // Picked by a click near the third bar.
        var r = (JsonObject)f.Run("rebar.showBar", new JsonObject { ["id"] = run, ["viewId"] = view, ["at"] = new JsonArray(0.21, 0.3) })!;
        Assert.Equal(2, (int)r["index"]!);
        Assert.Equal([0.2], Drawn());
        // The project's default for distributions, under the element's own.
        f.Run("rebar.display", new JsonObject { ["id"] = run, ["display"] = null });
        f.Run("rebar.setSettings", new JsonObject { ["display"] = new JsonObject { ["runs"] = "one" } });
        Assert.Equal([0.5], Drawn());
        Assert.Equal("one", (string?)((JsonObject)f.Session.Query("rebar.settings", new JsonObject())!)["display"]!["runs"]!["mode"]);
    }

    // ─── A rebar set ───────────────────────────────────────────────────────

    [Fact]
    public void A_rebar_set_shows_its_middle_bar_by_default_some_in_the_middle_when_asked_and_a_view_may_show_all()
    {
        var f = F();
        var slab = Id(f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)) }));
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "B1" }));
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["discipline"] = "Structure" }));
        int Bars()
        {
            var mk = Views.Render(new Q(f), Views.Find(f.Model, plan)!).Marks.First(m => m.Owner == set);
            return mk.Lines.Count(l => l.Layer == RebarShapes.LongitudinalLayer);
        }
        Assert.Equal(1, Bars());
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["display"] = new JsonObject { ["mode"] = "middle", ["count"] = 3 } });
        Assert.Equal(3, Bars());
        f.Run("rebar.display", new JsonObject { ["id"] = set, ["viewId"] = plan, ["display"] = "all" });
        Assert.Equal(28, Bars());
        Assert.Equal("middle", (string?)((JsonObject)f.Session.Query("rebar.describeSet", new JsonObject { ["id"] = set })!)["display"]!["mode"]);
        f.Run("rebar.display", new JsonObject { ["id"] = set, ["viewId"] = plan, ["display"] = null });
        Assert.Equal(3, Bars());
        Assert.Null(Views.Find(f.Model, plan)!.Attrs[RebarDisplay.ViewKey]);
    }

    // ─── A set of free bars ────────────────────────────────────────────────

    /// <summary>Ten straight Ø12 bars 4 m long along x at z = 0.5, 0.2 m apart along y, on the ground storey; a structural plan at LOD 300.</summary>
    static (Fixture F, string Set, string Plan) FreeSet()
    {
        var f = F();
        var set = Id(f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = new JsonArray(new JsonArray(0.5, 0, 0.5), new JsonArray(4.5, 0, 0.5)), ["diameter"] = 0.012, ["count"] = 10, ["spacing"] = 0.2,
            ["direction"] = new JsonArray(0, 1, 0),
        }));
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["discipline"] = "Structure" }));
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["detail"] = 300 });
        return (f, set, plan);
    }

    /// <summary>The bars of the set a view draws, by the index their lines stand at (y / 0.2).</summary>
    static List<int> DrawnBars(Fixture f, string view, string set)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return [.. d!.Lines.Where(l => l.Element == set).Select(l => (int)Math.Round((l.A.Y + l.B.Y) / 2 / 0.2)).Distinct().Order()];
    }

    [Fact]
    public void A_free_set_drawn_symbolically_leaves_its_other_bars_out_of_the_plan_but_never_out_of_3D_or_the_schedule()
    {
        var (f, set, plan) = FreeSet();
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9], DrawnBars(f, plan, set));
        f.Run("rebar.updateBar", new JsonObject { ["id"] = set, ["display"] = "one" });
        Assert.Equal([5], DrawnBars(f, plan, set));
        f.Run("rebar.updateBar", new JsonObject { ["id"] = set, ["display"] = new JsonObject { ["mode"] = "middle", ["count"] = 3 } });
        Assert.Equal([4, 5, 6], DrawnBars(f, plan, set));
        // 3D, the quantities and the schedule keep every bar.
        Assert.Equal(10, f.Session.Geometry(set)!.Parts.Count);
        var bodies = (JsonObject)f.Session.Query("rebar.describeBar", new JsonObject { ["id"] = set })!;
        Assert.Equal(10, (int)bodies["count"]!);
        Assert.Equal("middle", (string?)bodies["display"]!["mode"]);
        // A click on the eighth bar makes it the one shown; with add, the third joins it.
        f.Run("rebar.showBar", new JsonObject { ["id"] = set, ["viewId"] = plan, ["at"] = new JsonArray(2.5, 1.41) });
        Assert.Equal([7], DrawnBars(f, plan, set));
        f.Run("rebar.showBar", new JsonObject { ["id"] = set, ["viewId"] = plan, ["at"] = new JsonArray(1, 0.39), ["add"] = true });
        Assert.Equal([2, 7], DrawnBars(f, plan, set));
        // The view's own display over the bar's.
        f.Run("rebar.display", new JsonObject { ["id"] = set, ["viewId"] = plan, ["display"] = "all" });
        Assert.Equal(10, DrawnBars(f, plan, set).Count);
        // The project's default for free sets, when the bar has none.
        f.Run("rebar.display", new JsonObject { ["id"] = set, ["viewId"] = plan, ["display"] = null });
        f.Run("rebar.updateBar", new JsonObject { ["id"] = set, ["display"] = null });
        Assert.Equal(10, DrawnBars(f, plan, set).Count);
        f.Run("rebar.setSettings", new JsonObject { ["display"] = new JsonObject { ["freeSets"] = new JsonObject { ["mode"] = "one", ["index"] = 0 } } });
        Assert.Equal([0], DrawnBars(f, plan, set));
    }

    [Fact]
    public void A_section_across_a_symbolic_free_set_still_cuts_every_bar()
    {
        var (f, set, _) = FreeSet();
        f.Run("rebar.updateBar", new JsonObject { ["id"] = set, ["display"] = "one" });
        var across = Id(f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(2.5, -1), ["end"] = new JsonArray(2.5, 3), ["depth"] = 0.5, ["scale"] = 20 }));
        f.Run("view.setStyle", new JsonObject { ["id"] = across, ["detail"] = 300 });
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, across)!);
        Assert.True(d != null, problem);
        Assert.Equal(10, d!.Cuts.Count(c => c.Element == set));
    }

    [Fact]
    public void A_free_set_is_tagged_with_its_step_and_marked_by_a_string_seen_face_on()
    {
        var (f, set, plan) = FreeSet();
        f.Run("rebar.updateBar", new JsonObject { ["id"] = set, ["display"] = "one" });
        var mark = RebarMarks.TextOf(RebarSettings.Of(f.Model), f.Model.Get(set)!);
        var texts = Texts(Drawing(f, plan));
        Assert.Contains("10Ø12/200", texts);
        Assert.Contains(mark, texts);
        // The string's line: from the first bar to the last, across their middles (x = 2.5).
        var mk = Views.Render(new Q(f), Views.Find(f.Model, plan)!).Marks.First(m => m.Owner == $"{set}:model");
        var along = mk.Lines.Where(l => l.Layer == RebarShapes.AnnotationLayer && Math.Abs(l.A.X - 2.5) < 1e-6 && Math.Abs(l.B.X - 2.5) < 1e-6).ToList();
        Assert.Contains(along, l => Math.Abs(Math.Abs(l.B.Y - l.A.Y) - 1.8) < 1e-6);
        // Its own style over the project's: the text alone, beside.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = set, ["label"] = new JsonObject { ["style"] = new JsonObject { ["parts"] = "count diameter length", ["line"] = "none" } } });
        Assert.Contains("10Ø12 L=4000", Texts(Drawing(f, plan)));
    }
}
