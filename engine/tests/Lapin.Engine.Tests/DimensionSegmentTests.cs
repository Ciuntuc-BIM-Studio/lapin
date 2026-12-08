using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 415 (Leo9idas), decision 1780: a string's segments drawn each its own way while the string stays one
/// associative object: a segment left out (no value, no line, no ticks or extension lines no other segment needs), half of a
/// segment's dimension line left out with its value kept, a text with the measure in it (a prefix or a suffix), arrows
/// outside the extension lines (asked, or by the style when the value does not fit), and what the user set kept on a
/// generated string made again. At 1:100 a paper mm is 0.1 m.
/// </summary>
public class DimensionSegmentTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;

    static string String(Fixture f, double at, params double[] xs) =>
        (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = Plan(f), ["pts"] = new JsonArray(xs.Select(x => (JsonNode)new JsonArray(x, 0)).ToArray()),
            ["at"] = new JsonArray(0, at), ["dir"] = new JsonArray(1, 0),
        })!["id"]!;

    static ViewMark Mark(Fixture f, string dim) => Views.Render(f.Session.Reader, Views.Find(f.Model, Plan(f))!, false).Marks.Single(m => m.Owner == dim);

    static List<string> Values(ViewMark m) => m.Texts.Select(t => t.Text.Text).ToList();

    /// <summary>The pieces of the dimension line on its row, left to right.</summary>
    static List<(double From, double To)> Pieces(ViewMark m, double at) =>
        m.Lines.Where(l => Math.Abs(l.A.Y - at) < 1e-9 && Math.Abs(l.B.Y - at) < 1e-9 && Math.Abs(l.A.X - l.B.X) > 0.2)
            .Select(l => (Math.Round(Math.Min(l.A.X, l.B.X), 6), Math.Round(Math.Max(l.A.X, l.B.X), 6))).OrderBy(p => p.Item1).ToList();

    /// <summary>The extension lines: the lines across the dimension line (along y), by their x.</summary>
    static List<double> Extensions(ViewMark m) =>
        m.Lines.Where(l => Math.Abs(l.A.X - l.B.X) < 1e-9 && Math.Abs(l.A.Y - l.B.Y) > 0.2).Select(l => Math.Round(l.A.X, 6)).Distinct().Order().ToList();

    /// <summary>The ticks: short lines leaning 45°, by the x of their middle.</summary>
    static List<double> Ticks(ViewMark m) =>
        m.Lines.Where(l => Math.Abs(Math.Abs(l.B.X - l.A.X) - Math.Abs(l.B.Y - l.A.Y)) < 1e-9 && (l.B - l.A).Length > 1e-6)
            .Select(l => Math.Round((l.A.X + l.B.X) / 2, 6)).Distinct().Order().ToList();

    static void Seg(Fixture f, string id, int segment, JsonObject set)
    {
        set["id"] = id;
        set["segment"] = segment;
        f.Run("drafting.setDimensionSegment", set);
    }

    [Fact]
    public void A_segment_left_out_takes_its_value_line_ticks_and_lone_extension_lines_with_it()
    {
        var f = F();
        var id = String(f, 2, 0, 3, 5, 9);
        Assert.Equal(["3000", "2000", "4000"], Values(Mark(f, id)));
        Seg(f, id, 2, new JsonObject { ["hide"] = true });
        var m = Mark(f, id);
        Assert.Equal(["3000", "2000"], Values(m));
        Assert.Equal([(0.0, 5.0)], Pieces(m, 2));
        // The last point's extension line and tick go; the point between the drawn and the hidden segment keeps them.
        Assert.Equal([0.0, 3.0, 5.0], Extensions(m));
        Assert.Equal([0.0, 3.0, 5.0], Ticks(m));
        // A hidden segment in the middle: a gap in the line, both ends' extension lines kept for their neighbours.
        Seg(f, id, 2, new JsonObject { ["hide"] = false });
        Seg(f, id, 1, new JsonObject { ["hide"] = true });
        m = Mark(f, id);
        Assert.Equal(["3000", "4000"], Values(m));
        Assert.Equal([(0.0, 3.0), (5.0, 9.0)], Pieces(m, 2));
        Assert.Equal([0.0, 3.0, 5.0, 9.0], Extensions(m));
        // Still one string, its points still measured: the query gives every segment.
        Assert.Equal(3, (int)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = id })!["segments"]!);
        // One undo step each; a string keeps one segment drawn.
        f.Session.Undo();
        Assert.Equal(["3000", "2000", "4000"], Values(Mark(f, id)));
        var two = String(f, 4, 0, 1, 2);
        Seg(f, two, 0, new JsonObject { ["hide"] = true });
        Assert.Throws<CommandException>(() => Seg(f, two, 1, new JsonObject { ["hide"] = true }));
    }

    [Fact]
    public void Half_a_segment_s_line_is_left_out_and_its_value_stays()
    {
        var f = F();
        var id = String(f, 2, 0, 4, 10);
        Seg(f, id, 1, new JsonObject { ["line"] = "second" });
        var m = Mark(f, id);
        Assert.Equal(["4000", "6000"], Values(m));
        Assert.Equal([(0.0, 7.0)], Pieces(m, 2));
        // No tick where no line reaches; the extension line stays (the value still measures to it).
        Assert.Equal([0.0, 4.0], Ticks(m));
        Assert.Equal([0.0, 4.0, 10.0], Extensions(m));
        Seg(f, id, 1, new JsonObject { ["line"] = "both" });
        Assert.Equal([(0.0, 4.0)], Pieces(Mark(f, id), 2));
        Assert.Equal(["4000", "6000"], Values(Mark(f, id)));
        Seg(f, id, 1, new JsonObject { ["line"] = "" });
        Assert.Equal([(0.0, 10.0)], Pieces(Mark(f, id), 2));
        Assert.Null(f.Model.Get(id)!.Attrs[DimensionSegments.Attr]);
        Assert.Throws<CommandException>(() => Seg(f, id, 1, new JsonObject { ["line"] = "middle" }));
    }

    [Fact]
    public void A_text_with_the_measure_in_it_stays_live()
    {
        var f = F();
        var wall = f.Wall(3, -2, 3, 2);
        var id = String(f, 2, 0, 3);
        f.Run("drafting.setDimensionText", new JsonObject { ["id"] = id, ["text"] = "<> typ." });
        Assert.Equal(["3000 typ."], Values(Mark(f, id)));
        f.Run("drafting.setDimensionText", new JsonObject { ["id"] = id, ["text"] = "≈{value}" });
        Assert.Equal(["≈3000"], Values(Mark(f, id)));
        // The point holds on the wall's axis: the wall moved, the value written follows; a plain text does not.
        Assert.NotNull(Dimensions.Stations(f.Model.Get(id)!)[1].Ref);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0.5, 0) });
        Assert.Equal(["≈3500"], Values(Mark(f, id)));
        Assert.Equal("<> typ.", DimensionSegments.Shown("<> typ.", "<>"));
        Assert.Equal("2.40 m", DimensionSegments.Shown("{value} m", "2.40"));
        Assert.Equal("fixed", DimensionSegments.Shown("fixed", "2.40"));
    }

    static void Arrows(Fixture f, string fit) =>
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "arrows", ["name"] = "Arrows", ["arrow"] = "arrow", ["arrowSize"] = 3, ["arrowFit"] = fit } });

    static string Arrowed(Fixture f, double at, params double[] xs)
    {
        var id = String(f, at, xs);
        f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["dimStyle"] = "arrows" } });
        return id;
    }

    /// <summary>The arrows' barbs at <paramref name="x"/>: the side (−1 left, +1 right) they run back to.</summary>
    static List<int> BarbsAt(ViewMark m, double x) =>
        m.Lines.Where(l => (Math.Abs(l.A.X - x) < 1e-9) && Math.Abs(l.B.Y - l.A.Y) > 1e-6 && Math.Abs(l.B.X - l.A.X) > 1e-6 && Math.Abs(Math.Abs(l.B.X - l.A.X) - Math.Abs(l.B.Y - l.A.Y)) > 1e-6)
            .Select(l => Math.Sign(l.B.X - l.A.X)).Distinct().Order().ToList();

    [Fact]
    public void Arrows_go_outside_when_the_value_does_not_fit_with_the_style_s_arrow_fit_auto()
    {
        var f = F();
        Arrows(f, "inside");
        // A 0.4 m segment at 1:100 is 4 mm on paper: no room for two 3 mm arrows and a value.
        var id = Arrowed(f, 2, 0, 0.4, 5);
        var m = Mark(f, id);
        Assert.Equal([1], BarbsAt(m, 0));
        Assert.Equal([-1, 1], BarbsAt(m, 0.4));
        Arrows(f, "auto");
        m = Mark(f, id);
        // Outside: the barbs run away from the short segment, a short piece of line beyond its first point; at its second
        // point its arrow and its neighbour's point the same way.
        Assert.Equal([-1], BarbsAt(m, 0));
        Assert.Equal([1], BarbsAt(m, 0.4));
        Assert.Contains(m.Lines, l => Math.Abs(l.A.Y - 2) < 1e-9 && Math.Abs(l.B.Y - 2) < 1e-9 && Math.Min(l.A.X, l.B.X) < -0.5);
        // The long segment keeps its arrows inside; a segment may say inside whatever the style says.
        Assert.Equal([-1], BarbsAt(m, 5));
        Seg(f, id, 0, new JsonObject { ["arrows"] = "inside" });
        Assert.Equal([1], BarbsAt(Mark(f, id), 0));
        Seg(f, id, 1, new JsonObject { ["arrows"] = "outside" });
        Assert.Equal([1], BarbsAt(Mark(f, id), 5));
    }

    [Fact]
    public void Points_put_in_and_taken_out_keep_the_segments_looks_in_step()
    {
        var f = F();
        var id = String(f, 2, 0, 3, 5, 9);
        Seg(f, id, 2, new JsonObject { ["hide"] = true });
        f.Run("drafting.insertDimensionPoint", new JsonObject { ["id"] = id, ["point"] = new JsonArray(1, 0) });
        Assert.Equal(["1000", "2000", "2000"], Values(Mark(f, id)));
        // The hidden segment split in two: both halves hidden.
        f.Run("drafting.insertDimensionPoint", new JsonObject { ["id"] = id, ["point"] = new JsonArray(7, 0) });
        Assert.Equal(["1000", "2000", "2000"], Values(Mark(f, id)));
        // Its middle point taken out: the two halves one segment again, drawn.
        f.Run("drafting.removeDimensionPoint", new JsonObject { ["id"] = id, ["index"] = 4 });
        Assert.Equal(["1000", "2000", "2000", "4000"], Values(Mark(f, id)));
        // Split and joined back, a look goes with its segment; a hidden segment on its own is drawn.
        Seg(f, id, 0, new JsonObject { ["line"] = "first" });
        Seg(f, id, 3, new JsonObject { ["hide"] = true });
        var ids = f.Run("drafting.splitDimension", new JsonObject { ["id"] = id })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal("first", (string?)f.Model.Get(ids[0])!.Attrs[DimensionSegments.Attr]![0]!["line"]);
        Assert.Null(f.Model.Get(ids[3])!.Attrs[DimensionSegments.Attr]);
        var joined = (string)f.Run("drafting.joinDimensions", new JsonObject { ["ids"] = new JsonArray(ids[2], ids[0], ids[1]) })!["id"]!;
        var looks = DimensionSegments.Of(f.Model.Get(joined)!.Attrs, 3);
        Assert.Equal("first", looks[0]?.Line);
    }

    [Fact]
    public void An_exterior_string_made_again_keeps_a_hidden_segment_and_a_text_while_its_references_stay()
    {
        var f = F();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        string[] walls = [f.Wall(0, 0, 10, 0, type), f.Wall(10, 0, 10, 8, type), f.Wall(10, 8, 0, 8, type), f.Wall(0, 8, 0, 0, type)];
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 5 })!["id"]!;
        Run(f);
        var (id, segs) = South(f);
        // The facade's corners and the window's centre.
        Assert.Equal(2, segs);
        Seg(f, id, 0, new JsonObject { ["hide"] = true });
        f.Run("drafting.setDimensionText", new JsonObject { ["id"] = id, ["segment"] = 1, ["text"] = "<> (A)" });
        var before = Values(Mark(f, id));
        Run(f);
        var (again, segs2) = South(f);
        Assert.NotEqual(id, again);
        Assert.Equal(segs, segs2);
        Assert.Equal(before, Values(Mark(f, again)));
        Assert.True(DimensionSegments.Of(f.Model.Get(again)!.Attrs, segs2)[0]?.Hide);
        // The window slid along its wall: the segments still hold on the same things, so they keep what was set.
        f.Run("architecture.moveOpening", new JsonObject { ["id"] = window, ["along"] = 4 });
        Run(f);
        var (third, _) = South(f);
        Assert.True(DimensionSegments.Of(f.Model.Get(third)!.Attrs, segs2)[0]?.Hide);
        Assert.EndsWith(" (A)", Values(Mark(f, third)).Last());

        static void Run(Fixture f) => f.Run("drafting.exteriorDimensions", new JsonObject
        {
            ["viewId"] = Plan(f),
            ["settings"] = new JsonObject { ["order"] = new JsonArray(new JsonObject { ["kind"] = "openings", ["on"] = true }) },
        });

        // The south facade's openings string: its id and segments.
        static (string Id, int Segments) South(Fixture f)
        {
            var d = f.Model.OfClass(IfcClass.Annotation).Single(x => x.Str(ExteriorDimensions.Key) == "openings" && Args.PointOf(x.Attrs["at"]).Y < -0.5);
            return (d.Id, Dimensions.Stations(d).Count - 1);
        }
    }

    [Fact]
    public void A_segment_s_key_is_what_its_two_points_hold_on_either_way_round()
    {
        var a = new DimEndRef("grid", "g", default, default, Tag: "A");
        var b = new DimEndRef("edge", "w", new Vec2(0.1, 0.2), new Vec2(0, 1), new Vec2(2, 0.15), new Vec2(1, 0), FrameRev: 2);
        Assert.Equal(DimensionSegments.Key(a, b), DimensionSegments.Key(b, a));
        Assert.Null(DimensionSegments.Key(a, null));
        // The other face of the same wall is another key; a point further along the same face is the same.
        Assert.NotEqual(DimensionSegments.RefKey(b), DimensionSegments.RefKey(b with { Local = new Vec2(2, -0.15) }));
        Assert.Equal(DimensionSegments.RefKey(b), DimensionSegments.RefKey(b with { Local = new Vec2(3, 0.15) }));
    }
}
