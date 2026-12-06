using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 400: a dimension whose style centres its values on the line breaks the line around each of them, the style's
/// text gap clear on either side, so the line never runs through the digits; in the engine's drawing, so the plan, sheets and
/// the PDF match. A value moved off the line leaves it whole beneath; a style that sets values above or below it draws one
/// line as before. At 1:100 a paper mm is 0.1 m.
/// </summary>
public class DimensionCentredTextTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;

    static string Styled(Fixture f, string? style, double at, params double[] xs)
    {
        var a = new JsonObject
        {
            ["viewId"] = Plan(f), ["pts"] = new JsonArray(xs.Select(x => (JsonNode)new JsonArray(x, 0)).ToArray()),
            ["at"] = new JsonArray(0, at), ["dir"] = new JsonArray(1, 0),
        };
        if (style != null) a["dimStyle"] = style;
        return (string)f.Run("drafting.addDimension", a)!["id"]!;
    }

    static void Centred(Fixture f) =>
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "centred", ["name"] = "Centred", ["placement"] = "centered" } });

    static ViewMark Mark(Fixture f, string dim) => Views.Render(f.Session.Reader, Views.Find(f.Model, Plan(f))!, false).Marks.Single(m => m.Owner == dim);

    /// <summary>The pieces of the dimension line: the lines along x on its row, left to right.</summary>
    static List<(double From, double To)> Pieces(ViewMark m, double at) =>
        m.Lines.Where(l => Math.Abs(l.A.Y - at) < 1e-9 && Math.Abs(l.B.Y - at) < 1e-9 && Math.Abs(l.A.X - l.B.X) > 1e-6)
            .Select(l => (Math.Min(l.A.X, l.B.X), Math.Max(l.A.X, l.B.X))).OrderBy(p => p.Item1).ToList();

    [Fact]
    public void A_centred_value_breaks_the_line_around_it_with_the_text_gap_either_side()
    {
        var f = F();
        Centred(f);
        var dim = Styled(f, "centred", 2, 0, 7.34);
        var m = Mark(f, dim);
        var t = Assert.Single(m.Texts).Text;
        Assert.Equal(2, t.At.Y, 6);
        var half = BuildupText.Measure(t.Text, t.Height, t.Bold) * 0.1 / 2;
        var p = Pieces(m, 2);
        Assert.Equal(2, p.Count);
        Assert.Equal(0, p[0].From, 6);
        Assert.Equal(7.34, p[1].To, 6);
        // The gap: the value's width and the style's 0.8 mm (0.08 m) each side.
        Assert.Equal(t.At.X - half - 0.08, p[0].To, 6);
        Assert.Equal(t.At.X + half + 0.08, p[1].From, 6);
    }

    [Fact]
    public void A_string_breaks_under_each_value_and_a_value_moved_off_the_line_leaves_it_whole()
    {
        var f = F();
        Centred(f);
        var dim = Styled(f, "centred", 2, 0, 3, 8);
        Assert.Equal(3, Pieces(Mark(f, dim), 2).Count);
        // The first value moved well above the line: only the second breaks it.
        f.Run("drafting.moveDimensionText", new JsonObject { ["id"] = dim, ["segment"] = 0, ["by"] = new JsonArray(0, 0.6) });
        var p = Pieces(Mark(f, dim), 2);
        Assert.Equal(2, p.Count);
        Assert.Equal(0, p[0].From, 6);
        Assert.True(p[0].To > 3, "the line runs whole under the moved value");
    }

    [Fact]
    public void Values_above_or_below_the_line_leave_it_one_line()
    {
        var f = F();
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "under", ["name"] = "Under", ["placement"] = "below" } });
        Assert.Equal([(0.0, 8.0)], Pieces(Mark(f, Styled(f, null, 2, 0, 3, 8)), 2));
        Assert.Equal([(0.0, 8.0)], Pieces(Mark(f, Styled(f, "under", 4, 0, 3, 8)), 4));
    }

    [Fact]
    public void Line_pieces_leave_out_the_gaps_in_order()
    {
        Assert.Equal([(0.0, 1.0), (2.0, 3.0), (4.0, 5.0)], Dimensions.LinePieces(0, 5, [(3, 4), (1, 2)]));
        Assert.Equal([(1.0, 5.0)], Dimensions.LinePieces(0, 5, [(-1, 1)]));
        Assert.Empty(Dimensions.LinePieces(0, 5, [(-1, 6)]));
    }
}
