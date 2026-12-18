using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 565: a section's heads at the start, the end, both or none, each end with a symbol of its own if wanted, its
/// cut line drawn whole, as short heavy segments at its ends (paper mm) or not at all; set per section, as the project's
/// default in Drafting standards, and per view. Nothing set: drawn exactly as before. With the ends only and one head, GB/T
/// 50001-2017 fig. 7.2.2's one-sided detail mark: one short cut segment and the head, moved off with its leader.
/// </summary>
public sealed class SectionEndsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string PlanOf(Fixture f) => "plan:" + f.Storey;

    /// <summary>A section along x = 6 from y = −2 to y = 10 (12 m) and one across it along y = 5, round a 10 × 8 house.</summary>
    static (string A, string B) House(Fixture f)
    {
        f.Wall(0, 0, 10, 0); f.Wall(10, 0, 10, 8); f.Wall(10, 8, 0, 8); f.Wall(0, 8, 0, 0);
        string S(string name, double x0, double y0, double x1, double y1) =>
            (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["name"] = name, ["start"] = J(x0, y0), ["end"] = J(x1, y1) })!["id"]!;
        return (S("A-A", 6, -2, 6, 10), S("B-B", -2, 5, 14, 5));
    }

    static ViewMark Mark(Fixture f, string view, string section) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, view)!).Marks.Single(m => m.Owner == section && m.Lines.Count > 0);
    static ViewMark? MarkOrNull(Fixture f, string view, string section) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, view)!).Marks.SingleOrDefault(m => m.Owner == section && m.Lines.Count > 0);

    static string Signature(ViewMark mk)
    {
        var sb = new StringBuilder();
        foreach (var l in mk.Lines) sb.Append($"L{l.A.X:0.######},{l.A.Y:0.######},{l.B.X:0.######},{l.B.Y:0.######},{l.Width},{l.Dash?.Length};");
        foreach (var (t, _) in mk.Texts) sb.Append($"T{t.Text}@{t.At.X:0.######},{t.At.Y:0.######};");
        return sb.ToString() + mk.Data?.ToJsonString();
    }

    /// <summary>The lines along A-A's own line (x = 6) in plan, as (bottom, top, width, dashed).</summary>
    static List<(double Y0, double Y1, double Width, bool Dashed)> Along(ViewMark mk) => mk.Lines
        .Where(l => Math.Abs(l.A.X - 6) < 1e-6 && Math.Abs(l.B.X - 6) < 1e-6)
        .Select(l => (Math.Min(l.A.Y, l.B.Y), Math.Max(l.A.Y, l.B.Y), l.Width, l.Dash != null)).OrderBy(x => x.Item1).ToList();

    static List<string> Heads(ViewMark mk) => ((JsonArray)mk.Data!["heads"]!).Select(h => (string)h!["end"]!).ToList();

    [Fact]
    public void Nothing_set_a_section_is_marked_as_before_and_the_defaults_spelled_out_draw_the_same()
    {
        var f = F();
        var (a, b) = House(f);
        var plan = Signature(Mark(f, PlanOf(f), a));
        var trace = Signature(Mark(f, b, a));
        var along = Along(Mark(f, PlanOf(f), a));
        // The whole chain line, and a heavy stroke at either end; both heads.
        Assert.Contains(along, l => l.Dashed && Math.Abs(l.Y0 + 2) < 1e-6 && Math.Abs(l.Y1 - 10) < 1e-6);
        Assert.Equal(2, along.Count(l => !l.Dashed && Math.Abs(l.Width - Pens.Default.Cut) < 1e-9));
        Assert.Equal(["a", "b"], Heads(Mark(f, PlanOf(f), a)));
        // Spelled out on the section, on the project and in the views: the same drawing.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "both", ["line"] = "whole" });
        f.Run("standards.options", new JsonObject { ["sectionHeads"] = "both", ["sectionLine"] = "whole", ["sectionLineEnds"] = 10 });
        Assert.Equal(plan, Signature(Mark(f, PlanOf(f), a)));
        Assert.Equal(trace, Signature(Mark(f, b, a)));
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = null, ["line"] = null });
        f.Run("standards.options", new JsonObject { ["sectionHeads"] = null, ["sectionLine"] = null, ["sectionLineEnds"] = null });
        Assert.Null(f.Model.Get(a)!.Attrs[SectionEnds.EndsKey]);
        Assert.Equal(plan, Signature(Mark(f, PlanOf(f), a)));
        Assert.Equal(trace, Signature(Mark(f, b, a)));
    }

    [Fact]
    public void A_section_s_heads_at_the_start_the_end_or_none_each_one_undo_step()
    {
        var f = F();
        var (a, _) = House(f);
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "end" });
        var end = Mark(f, PlanOf(f), a);
        Assert.Equal(["b"], Heads(end));
        Assert.Single(end.Texts, t => t.Text.Text == "A-A");
        // The head left is at the end (y = 10): its name beside it.
        Assert.True(end.Texts.Single().Text.At.Y > 9);
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "start" });
        Assert.Equal(["a"], Heads(Mark(f, PlanOf(f), a)));
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "none" });
        var none = Mark(f, PlanOf(f), a);
        Assert.Empty(Heads(none));
        Assert.Empty(none.Texts);
        // The line stays whole.
        Assert.Contains(Along(none), l => l.Dashed && l.Y1 - l.Y0 > 11);
        f.Session.Undo();
        Assert.Equal(["a"], Heads(Mark(f, PlanOf(f), a)));
        Assert.Throws<CommandException>(() => f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "left" }));
        Assert.Throws<CommandException>(() => f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(f.Storey), ["ends"] = "end" }));
    }

    [Fact]
    public void A_section_s_cut_line_whole_as_short_heavy_ends_of_a_paper_length_or_none()
    {
        var f = F();
        var (a, _) = House(f);
        // At 1:100, 10 paper mm are 1 m: a heavy segment at each end, no chain line.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["line"] = "ends" });
        var ends = Along(Mark(f, PlanOf(f), a));
        Assert.DoesNotContain(ends, l => l.Dashed);
        Assert.Equal(2, ends.Count);
        Assert.All(ends, l => Assert.Equal(Pens.Default.Cut, l.Width, 9));
        Assert.Equal((-2.0, -1.0), (ends[0].Y0, ends[0].Y1));
        Assert.Equal((9.0, 10.0), (Math.Round(ends[1].Y0, 6), ends[1].Y1));
        // 6 mm long.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["length"] = 6 });
        Assert.All(Along(Mark(f, PlanOf(f), a)), l => Assert.Equal(0.6, l.Y1 - l.Y0, 6));
        // One head only: its end keeps its segment, the other drops it (GB/T 50001 fig. 7.2.2).
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "end" });
        var one = Along(Mark(f, PlanOf(f), a));
        Assert.Single(one);
        Assert.Equal(10, one[0].Y1, 6);
        // No line at all: the heads only.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["line"] = "none", ["ends"] = "both" });
        var bare = Mark(f, PlanOf(f), a);
        Assert.Empty(Along(bare));
        Assert.Equal(["a", "b"], Heads(bare));
        // No head and no line is refused, so is a length off paper.
        Assert.Throws<CommandException>(() => f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "none" }));
        Assert.Throws<CommandException>(() => f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["length"] = 500 }));
        // A short line whose ends would overlap is drawn heavy once, whole.
        Assert.Single(SectionEnds.Segments([new Vec2(0, 0), new Vec2(1.5, 0)], 1, true, true));
        Assert.Equal(2, SectionEnds.Segments([new Vec2(0, 0), new Vec2(2, 0), new Vec2(2, 3)], 1, true, true).Count);
        var bent = SectionEnds.Segments([new Vec2(0, 0), new Vec2(0.5, 0), new Vec2(0.5, 3)], 1, true, false).Single();
        Assert.Equal([new Vec2(0, 0), new Vec2(0.5, 0), new Vec2(0.5, 0.5)], bent);
    }

    [Fact]
    public void Each_end_takes_a_symbol_of_its_own_over_the_section_s_head_and_the_project_s()
    {
        var f = F();
        var (a, _) = House(f);
        string Symbol(string name, string text) => (string)f.Run("symbols.create", new JsonObject
        {
            ["name"] = name,
            ["def"] = new JsonObject { ["scale"] = "annotation", ["items"] = new JsonArray(new JsonObject { ["type"] = "text", ["at"] = J(0, 3), ["text"] = text, ["h"] = 2.5 }) },
        })!["id"]!;
        var both = Symbol("Both", "B{mark.name}");
        var start = Symbol("Start", "S{mark.name}");
        f.Run("symbols.setSlot", new JsonObject { ["slot"] = "sectionHead", ["symbolId"] = both, ["ownerIds"] = new JsonArray(a) });
        f.Run("symbols.setSlot", new JsonObject { ["slot"] = SymbolSlots.SectionHeadStart, ["symbolId"] = start, ["ownerIds"] = new JsonArray(a) });
        var texts = Mark(f, PlanOf(f), a).Texts.Select(t => t.Text).ToList();
        // The start's head (y = −2) its own symbol, the end's the section's.
        Assert.Equal("SA-A", texts.OrderBy(t => t.At.Y).First().Text);
        Assert.Equal("BA-A", texts.OrderBy(t => t.At.Y).Last().Text);
        // Without the section's own head, the end takes the project's for the end, else the project's head.
        f.Run("symbols.setSlot", new JsonObject { ["slot"] = "sectionHead", ["symbolId"] = null, ["ownerIds"] = new JsonArray(a) });
        Assert.Single(Mark(f, PlanOf(f), a).Texts, t => t.Text.Text == "A-A");
        f.Run("symbols.setSlot", new JsonObject { ["slot"] = SymbolSlots.SectionHeadEnd, ["symbolId"] = both });
        Assert.Contains(Mark(f, PlanOf(f), a).Texts, t => t.Text.Text == "BA-A");
        Assert.Equal(start, SymbolSlots.SectionHeadFor(f.Model, f.Model.Get(a)!, "a"));
        Assert.Equal(both, SymbolSlots.SectionHeadFor(f.Model, f.Model.Get(a)!, "b"));
    }

    [Fact]
    public void The_project_s_default_and_a_view_s_own_go_over_it_and_the_section_s_own_over_the_project_s()
    {
        var f = F();
        var (a, b) = House(f);
        f.Run("standards.options", new JsonObject { ["sectionHeads"] = "end", ["sectionLine"] = "ends", ["sectionLineEnds"] = 8 });
        Assert.Equal("end", DraftingResources.Book(f.Model).SectionHeads);
        var plan = Mark(f, PlanOf(f), a);
        Assert.Equal(["b"], Heads(plan));
        Assert.Equal(0.8, Along(plan).Single().Y1 - Along(plan).Single().Y0, 6);
        // The section's own goes first.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "both", ["line"] = "whole" });
        Assert.Equal(["a", "b"], Heads(Mark(f, PlanOf(f), a)));
        // The plan's own for this section, then for every section of the plan.
        // A level's default plan is kept as a plan of its own the first time (Views.OwnView).
        var p = (string)f.Run("view.markDisplay", new JsonObject { ["viewId"] = PlanOf(f), ["ids"] = new JsonArray(a), ["ends"] = "start", ["cut"] = "none" })!["id"]!;
        var own = Mark(f, p, a);
        Assert.Equal(["a"], Heads(own));
        Assert.Empty(Along(own));
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = p, ["category"] = MarkDisplay.Sections, ["ends"] = "none" });
        Assert.Equal(["a"], Heads(Mark(f, p, a)));
        Assert.Empty(Heads(Mark(f, p, b)));
        // Nothing drawn at all is refused; reset brings the section's own back.
        Assert.Throws<CommandException>(() => f.Run("view.markDisplay", new JsonObject { ["viewId"] = p, ["ids"] = new JsonArray(a), ["ends"] = "none" }));
        Assert.Throws<CommandException>(() => f.Run("view.markDisplay", new JsonObject { ["viewId"] = p, ["category"] = MarkDisplay.Grids, ["cut"] = "ends" }));
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = p, ["ids"] = new JsonArray(a), ["reset"] = true });
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = p, ["category"] = MarkDisplay.Sections, ["reset"] = true });
        Assert.Equal(["a", "b"], Heads(Mark(f, p, a)));
        // The project's refuses no head and no line too.
        Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["sectionHeads"] = "none", ["sectionLine"] = "none" }));
    }

    [Fact]
    public void In_a_section_it_crosses_its_mark_keeps_its_head_at_the_top_unless_it_has_none_and_the_view_may_say_otherwise()
    {
        var f = F();
        var (a, b) = House(f);
        static int Arrows(ViewMark mk) => mk.Texts.Count;
        Assert.Equal(1, Arrows(Mark(f, b, a)));
        // A section with one head, or a short cut line in plan: its trace as before.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "start", ["line"] = "ends" });
        Assert.Equal(1, Arrows(Mark(f, b, a)));
        var data = (JsonObject)((JsonArray)Mark(f, b, a).Data!["traces"]!)[0]!;
        Assert.True((bool)data["topHead"]!);
        // A section with no head: none on its trace, the dashed line alone.
        f.Run("view.sectionMarkLook", new JsonObject { ["ids"] = new JsonArray(a), ["ends"] = "none", ["line"] = "whole" });
        var bare = Mark(f, b, a);
        Assert.Equal(0, Arrows(bare));
        Assert.Contains(bare.Lines, l => l.Dash != null);
        // The view's own: heads at the bottom and the top, the trace as its ends.
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["ids"] = new JsonArray(a), ["ends"] = "both", ["cut"] = "ends" });
        var both = Mark(f, b, a);
        Assert.Equal(2, Arrows(both));
        Assert.DoesNotContain(both.Lines, l => l.Dash != null);
        // The plan is not touched by the section's view.
        Assert.Empty(Heads(Mark(f, PlanOf(f), a)));
        Assert.NotNull(MarkOrNull(f, PlanOf(f), a));
    }
}
