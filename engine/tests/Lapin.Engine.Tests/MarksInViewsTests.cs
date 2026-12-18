using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 552 (decision PLACEHOLDER-MARKS): in a section or an elevation, another section's mark moved clear of the
/// grids, per view (its line longer or shorter, its head off its end; the section cuts the same); grid axes and level marks
/// drawn in part per view (a bubble or a marker at one end, both or none, the line or not). Nothing set: drawn as before.
/// </summary>
public sealed class MarksInViewsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static JsonObject? Mark(JsonObject d, string id) => ((JsonArray)d["marks"]!).Select(m => (JsonObject)m!).FirstOrDefault(m => (string?)m["id"] == id);
    static List<(double X0, double Y0, double X1, double Y1)> Segs(JsonObject mark)
    {
        var s = ((JsonArray)mark["segments"]!).Select(x => (double)x!).ToArray();
        return Enumerable.Range(0, s.Length / 4).Select(k => (s[4 * k], s[4 * k + 1], s[4 * k + 2], s[4 * k + 3])).ToList();
    }
    static List<string> Texts(JsonObject d) => ((JsonArray)d["pens"]!).SelectMany(p => (JsonArray?)p!["texts"] ?? []).Select(t => (string?)t!["text"] ?? "").ToList();
    static string Section(Fixture f, string name, double x0, double y0, double x1, double y1) =>
        (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["name"] = name, ["start"] = new JsonArray(x0, y0), ["end"] = new JsonArray(x1, y1) })!["id"]!;

    static (string A, string B) House(Fixture f)
    {
        f.Wall(0, 0, 10, 0); f.Wall(10, 0, 10, 8); f.Wall(10, 8, 0, 8); f.Wall(0, 8, 0, 0);
        return (Section(f, "A-A", 6, -2, 6, 10), Section(f, "B-B", -2, 5, 14, 5));
    }

    static (double Bottom, double Top) Trace(JsonObject mark)
    {
        var v = Segs(mark).Where(s => Math.Abs(s.X0 - 8) < 1e-6 && Math.Abs(s.X1 - 8) < 1e-6).OrderByDescending(s => Math.Abs(s.Y1 - s.Y0)).First();
        return (Math.Min(v.Y0, v.Y1), Math.Max(v.Y0, v.Y1));
    }

    [Fact]
    public void A_sections_mark_in_another_section_is_lengthened_shortened_and_its_head_moved_in_that_view_only()
    {
        var f = F();
        var (a, b) = House(f);
        var section = f.Model.Get(a)!.CloneAttrs().ToJsonString();
        var before = Mark(Drawing(f, b), a)!;
        var (y0, y1) = Trace(before);
        var data = (JsonArray)before["data"]!["traces"]!;
        Assert.Single(data);
        Assert.Equal(y1, (double)data[0]!["top"]![1]!, 5);
        // One step: the top 1 m longer, the bottom 0.5 m shorter, the head 2 m to the left.
        f.Run("view.moveTraceMark", new JsonObject { ["viewId"] = b, ["sectionId"] = a, ["top"] = 1.0, ["bottom"] = -0.5, ["head"] = new JsonArray(-2.0, 0.0) });
        var after = Mark(Drawing(f, b), a)!;
        var (z0, z1) = Trace(after);
        Assert.Equal(y1 + 1, z1, 5);
        Assert.Equal(y0 + 0.5, z0, 5);
        // A fine leader from the top end out to the head.
        Assert.Contains(Segs(after), s => Math.Abs(s.Y0 - z1) < 1e-6 && Math.Abs(s.Y1 - z1) < 1e-6 && Math.Abs(s.X0 - 8) < 1e-6 && Math.Abs(s.X1 - 6) < 1e-6);
        var t = (JsonObject)((JsonArray)after["data"]!["traces"]!)[0]!;
        Assert.Equal(1.0, (double)t["topBy"]!, 6);
        Assert.Equal(-0.5, (double)t["bottomBy"]!, 6);
        // The section cuts the same: nothing of it changed; another view draws its mark as before.
        Assert.Equal(section, f.Model.Get(a)!.CloneAttrs().ToJsonString());
        var elevation = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        Assert.Null(f.Model.Get(elevation)!.Attrs[SectionMarkers.HeadsKey]);
        // Shortened past its length, it keeps a tenth of the scale.
        f.Run("view.moveTraceMark", new JsonObject { ["viewId"] = b, ["sectionId"] = a, ["top"] = -100.0, ["bottom"] = null });
        var (w0, w1) = Trace(Mark(Drawing(f, b), a)!);
        Assert.True(w1 - w0 > 0.05 && w1 - w0 < 1.5);
        // Each change one undo step; back as drawn with nulls.
        f.Session.Undo();
        Assert.Equal(y1 + 1, Trace(Mark(Drawing(f, b), a)!).Top, 5);
        f.Run("view.moveTraceMark", new JsonObject { ["viewId"] = b, ["sectionId"] = a, ["top"] = null, ["bottom"] = null, ["head"] = null });
        Assert.Null(f.Model.Get(b)!.Attrs[SectionMarkers.HeadsKey]);
        Assert.Equal((y0, y1), Trace(Mark(Drawing(f, b), a)!));
        // Only in a section or an elevation, and of another section.
        Assert.Throws<CommandException>(() => f.Run("view.moveTraceMark", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["sectionId"] = a, ["top"] = 1.0 }));
        Assert.Throws<CommandException>(() => f.Run("view.moveTraceMark", new JsonObject { ["viewId"] = b, ["sectionId"] = b, ["top"] = 1.0 }));
    }

    static string Grid(Fixture f) => f.Model.OfClass(IfcClass.Grid).Single().Id;

    static int Bubbles(JsonObject mark) => Segs(mark).Count(s => Math.Abs(s.X0 - s.X1) > 1e-6 && Math.Abs(s.Y0 - s.Y1) > 1e-6);
    static bool LongVertical(JsonObject mark) => Segs(mark).Any(s => Math.Abs(s.X0 - s.X1) < 1e-6 && Math.Abs(s.Y1 - s.Y0) > 2);

    [Fact]
    public void A_grid_axis_shows_its_bubble_at_one_end_both_or_none_and_its_line_or_not_per_view()
    {
        var f = F();
        var (_, b) = House(f);
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 4, ["y1"] = -1, ["x2"] = 4, ["y2"] = 9, ["tag"] = "1" });
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 7, ["y1"] = -1, ["x2"] = 7, ["y2"] = 9, ["tag"] = "2" });
        var one = Grids.AxisId(Grid(f), "1");
        var two = Grids.AxisId(Grid(f), "2");
        var before = Drawing(f, b);
        var top = Bubbles(Mark(before, one)!);
        Assert.True(top > 4);
        Assert.True(LongVertical(Mark(before, one)!));
        // Axis 1 with its bubbles at both ends in B-B: twice as many; axis 2 as before.
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["ids"] = new JsonArray(one), ["ends"] = "both" });
        var both = Drawing(f, b);
        Assert.Equal(2 * top, Bubbles(Mark(both, one)!));
        Assert.Equal(top, Bubbles(Mark(both, two)!));
        Assert.Equal(2, Texts(both).Count(x => x == "1"));
        // Every axis of the view without its line: the bubbles stay.
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["category"] = MarkDisplay.Grids, ["line"] = false });
        var bare = Drawing(f, b);
        Assert.False(LongVertical(Mark(bare, one)!));
        Assert.False(LongVertical(Mark(bare, two)!));
        Assert.Equal(top, Bubbles(Mark(bare, two)!));
        // Nothing drawn at all is refused.
        Assert.Throws<CommandException>(() => f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["ids"] = new JsonArray(two), ["ends"] = "none" }));
        // The plan draws as before; the view's own grip on one axis reset; one undo step each.
        var plan = Drawing(f, "plan:" + f.Storey);
        Assert.True(Segs(Mark(plan, one)!).Count > 2);
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["ids"] = new JsonArray(one), ["reset"] = true });
        Assert.Equal(top, Bubbles(Mark(Drawing(f, b), one)!));
        f.Session.Undo();
        f.Session.Undo();
        Assert.True(LongVertical(Mark(Drawing(f, b), two)!));
        f.Session.Undo();
        Assert.Null(f.Model.Get(b)!.Attrs[MarkDisplay.Key]);
    }

    [Fact]
    public void A_plan_draws_an_axis_with_one_bubble_and_is_kept_as_the_levels_plan()
    {
        var f = F();
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10, ["tag"] = "A" });
        var axis = Grids.AxisId(Grid(f), "A");
        var level = "plan:" + f.Storey;
        var r = f.Run("view.markDisplay", new JsonObject { ["viewId"] = level, ["ids"] = new JsonArray(axis), ["ends"] = "both" })!;
        var own = (string)r["id"]!;
        Assert.Equal("plan", f.Model.Get(own)!.Str("kind"));
        var both = Bubbles(Mark(Drawing(f, own), axis)!);
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = own, ["ids"] = new JsonArray(axis), ["ends"] = "start" });
        Assert.Equal(both / 2, Bubbles(Mark(Drawing(f, own), axis)!));
        // Levels are marked in sections and elevations only.
        Assert.Throws<CommandException>(() => f.Run("view.markDisplay", new JsonObject { ["viewId"] = own, ["category"] = MarkDisplay.Levels, ["line"] = false }));
    }

    [Fact]
    public void A_level_shows_its_marker_on_the_left_both_sides_or_alone_without_its_line_per_view()
    {
        var f = F();
        var (a, b) = House(f);
        var storey = f.Storey;
        var name = f.Model.Get(storey)!.Name;
        static bool Across(JsonObject mark) => Segs(mark).Any(s => Math.Abs(s.Y0 - s.Y1) < 1e-6 && Math.Abs(s.X1 - s.X0) > 5);
        var before = Drawing(f, b);
        Assert.True(Across(Mark(before, storey)!));
        Assert.Single(Texts(before), x => x.StartsWith(name + " "));
        var right = Segs(Mark(before, storey)!).Max(s => Math.Max(s.X0, s.X1));
        // Its marker on both sides in B-B.
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["ids"] = new JsonArray(storey), ["ends"] = "both" });
        Assert.Equal(2, Texts(Drawing(f, b)).Count(x => x.StartsWith(name + " ")));
        // Only the triangle and its text on the left, no line.
        f.Run("view.markDisplay", new JsonObject { ["viewId"] = b, ["ids"] = new JsonArray(storey), ["ends"] = "start", ["line"] = false });
        var left = Mark(Drawing(f, b), storey)!;
        Assert.False(Across(left));
        Assert.True(Segs(left).Max(s => Math.Max(s.X0, s.X1)) < right - 5);
        // A-A draws it as before.
        Assert.True(Across(Mark(Drawing(f, a), storey)!));
    }
}
