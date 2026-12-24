using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// A flat slab's virtual frames and column strips (GitHub #120): the column grid read from a slab, each line of columns with half
/// the panels either side, Guía CE §5.5.2's total and strip moments (Figure 5.5.2.a, Table 5.5.2.a), Anejo 19 / EN 1992-1-1
/// Annex I's column strip of half the shorter span (Figure A19.I.1) and the 9.4.2(1) limit of what an edge column takes.
/// </summary>
public class FlatSlabFramesTests
{
    static readonly ConcreteValues Spanish = new(25e6, Cover: 0.020) { Ndp = ConcreteNdp.Of("es") };

    /// <summary>
    /// Columns of 400 mm on lines 6 m apart along x and 5 m along y, the slab's edge 200 mm past the outer columns' centres (their
    /// outer faces), so two bays each way.
    /// </summary>
    static (List<FlatSlabColumn> Columns, List<Vec2> Outline) Grid(double overhang = 0.2)
    {
        var columns = (from x in new[] { 0.0, 6, 12 } from y in new[] { 0.0, 5, 10 } select new FlatSlabColumn(new Vec2(x, y), 0.4, 0.4)).ToList();
        List<Vec2> outline = [new(-overhang, -0.2), new(12.2, -0.2), new(12.2, 10.2), new(-overhang, 10.2)];
        return (columns, outline);
    }

    static FlatSlabResult Frames(double p, List<FlatSlabColumn> columns, List<Vec2> outline) =>
        FlatSlab.Frames(columns, outline, new Vec2(1, 0), p, 0.2, 0.2, Spanish);

    static FlatSlabSection At(FlatSlabFrame f, FrameMoment kind, int support) => f.Sections.Single(s => s.Kind == kind && s.Support == support);

    [Fact]
    public void Each_line_of_columns_is_a_frame_of_half_the_panels_either_side_split_into_its_two_strips()
    {
        var (columns, outline) = Grid();
        var result = Frames(10, columns, outline);
        Assert.Null(result.Reason);
        Assert.Equal(["x 1/3", "x 2/3", "x 3/3", "y 1/3", "y 2/3", "y 3/3"], result.Frames.Select(f => $"{f.Axis} {f.Line}/{f.Lines}"));
        Assert.False(result.UnevenSpans);

        // The edge frame along x: 0.2 m of slab past the columns and half of the 5 m bay, a = 2.7 m; M_iso = 10 × 2.7 × 6²/8 =
        // 121.5 kN·m. Two bays, so both are end spans over edge columns: 0.30, 0.52 and 0.70 of it. The column strip is the 0.2 m
        // past the columns and a quarter of the shorter span, 5 m: 1.45 m, the middle strip 1.25 m.
        var edge = result.Frames[0];
        Assert.Equal(2.7, edge.Width, 9);
        Assert.Equal([6.0, 6], edge.Spans);
        var (outer, span, inner) = (At(edge, FrameMoment.ExteriorSupport, 1), At(edge, FrameMoment.Span, 1), At(edge, FrameMoment.InteriorSupport, 2));
        Assert.Equal(36.45, outer.Total, 9);
        Assert.Equal(63.18, span.Total, 9);
        Assert.Equal(85.05, inner.Total, 9);
        Assert.Equal(1.45, inner.Column.Width, 9);
        Assert.Equal(1.25, inner.Middle.Width, 9);
        // Spain's shares: the interior support 75/25, the exterior one 100/20, the span 60/40.
        Assert.Equal(36.45 / 1.45, outer.Column.M, 9);
        Assert.Equal(36.45 * 0.20 / 1.25, outer.Middle.M, 9);
        Assert.Equal(63.18 * 0.60 / 1.45, span.Column.M, 9);
        Assert.Equal(85.05 * 0.75 / 1.45, inner.Column.M, 9);
        Assert.Equal(85.05 * 0.25 / 1.25, inner.Middle.M, 9);
        // At d = 200 mm, C25 and B500: ω = 1 − √(1 − 2 M/(b d² fcd)), As = ω b d fcd/fyd: 43.99 kN·m/m asks 5.24 cm²/m and
        // 17.01 kN·m/m only 1.98, under the least 0.26 fctm/fyk b d = 2.67 cm²/m.
        Assert.Equal(5.24, inner.Column.As * 1e4, 2);
        Assert.Equal(2.67, inner.Middle.As * 1e4, 2);
        // 9.4.1(2): half of 1.45 × 5.24 + 1.25 × 2.67 cm² within 0.125 × 5 m of the column, on the inner side only: 8.74 cm²/m.
        Assert.Equal(0.625, inner.ConcentratedHalf!.Value, 9);
        Assert.Equal(8.74, inner.Concentrated!.Value * 1e4, 2);
        // 36.45 kN·m at the corner column is under what the slab passes to it, so nothing is cut.
        Assert.Null(outer.Limit);

        // The interior frame along x: a = 5 m, M_iso = 225; its strips are 2.5 m each.
        var mid = result.Frames[1];
        Assert.Equal(157.5, At(mid, FrameMoment.InteriorSupport, 2).Total, 9);
        Assert.Equal(2.5, At(mid, FrameMoment.Span, 1).Column.Width, 9);
        Assert.Equal(2.5, At(mid, FrameMoment.Span, 1).Middle.Width, 9);
        // Along y the edge frame is 0.2 + 3 = 3.2 m wide and its spans 5 m.
        Assert.Equal(3.2, result.Frames[3].Width, 9);
        Assert.Equal([5.0, 5], result.Frames[3].Spans);
    }

    [Fact]
    public void An_edge_column_takes_no_more_than_the_slab_passes_to_it_and_the_end_span_takes_the_rest()
    {
        // The interior frame along x under 30 kN/m²: M_iso = 30 × 5 × 36/8 = 675 kN·m, 202.5 at the edge column. The column is
        // flush with the edge, so be = c2 + y = 0.4 + 0.4 = 0.8 m and Mt = 0.17 × 0.8 × 0.2² × 25 000 = 136 kN·m: the edge support
        // takes 136 and the end span 0.52 × 675 + (202.5 − 136)/2 = 384.25.
        var (columns, outline) = Grid();
        var frame = Frames(30, columns, outline).Frames[1];
        var outer = At(frame, FrameMoment.ExteriorSupport, 1);
        Assert.Equal(136.0, outer.Total, 9);
        Assert.Equal(136.0, outer.Limit!.Value, 9);
        Assert.Equal(384.25, At(frame, FrameMoment.Span, 1).Total, 9);

        // With edge beams into the columns, which may carry the torsion, nothing is cut.
        var beamed = Frames(30, columns.Select(c => c with { Beam = true }).ToList(), outline).Frames[1];
        Assert.Equal(202.5, At(beamed, FrameMoment.ExteriorSupport, 1).Total, 9);
    }

    [Fact]
    public void A_slab_past_the_end_columns_is_a_cantilever_on_them()
    {
        // 2 m past the first columns along x: p a o²/2 = 10 × 5 × 4/2 = 100 kN·m, more than the end span's 0.30 × 225 = 67.5.
        var (columns, outline) = Grid(overhang: 2);
        var frame = Frames(10, columns, outline).Frames[1];
        Assert.Equal(100.0, At(frame, FrameMoment.ExteriorSupport, 1).Total, 9);
        Assert.Equal(67.5, At(frame, FrameMoment.ExteriorSupport, 3).Total, 9);
    }

    [Fact]
    public void Columns_off_a_rectangular_grid_make_no_frames_and_say_why()
    {
        var (columns, outline) = Grid();
        columns.RemoveAt(4); // the middle column
        var result = Frames(10, columns, outline);
        Assert.Equal(FlatSlabResult.NotAGrid, result.Reason);
        Assert.Empty(result.Frames);
    }

    [Fact]
    public void A_flat_slab_on_columns_answers_its_virtual_frames_beside_its_checks()
    {
        // AnalysisRunTests' 6 × 4 m, 200 mm floor on its corner columns and edge beams, with a column at the middle of each edge
        // and one inside: a 3 × 3 grid, spans of 3 and 2 m. 5 kN/m² of imposed load over the whole slab, concrete of 2500 kg/m³:
        // p = 1.35 × 0.2 × 2500 × 9.81/1000 + 1.5 × 5 = 14.12 kN/m².
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        foreach (var (x, y) in new[] { (3.0, 0.0), (3.0, 4.0), (0.0, 2.0), (6.0, 2.0), (3.0, 2.0) })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x, ["y"] = y, ["typeId"] = type });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x, ["y"] = y });
        }
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(-0.15, -0.15, 6.15, 4.15), ["value"] = 5 });

        var surface = f.Session.Query("analysis.check", new JsonObject { ["id"] = t.Slab })!["surfaces"]!.AsArray()[0]!;
        var frames = surface["frames"]!;
        Assert.Equal(14.12, (double)frames["p"]!, 2);
        Assert.False((bool)frames["spanish"]!);
        Assert.Null((string?)frames["reason"]);
        var list = frames["frames"]!.AsArray();
        Assert.Equal(["x 1/3", "x 2/3", "x 3/3", "y 1/3", "y 2/3", "y 3/3"], list.Select(x => $"{x!["axis"]} {x["line"]}/{x["lines"]}"));
        // The middle frame along x, 2 m wide over two 3 m spans: M_iso = 14.12 × 2 × 9/8 = 31.77, its interior support 0.70 of it.
        var inside = list[1]!["sections"]!.AsArray().Single(s => (string?)s!["kind"] == "interior")!;
        Assert.Equal(22.24, (double)inside["total"]!, 1);
        // Outside Spain the column strip takes 70 % of a support moment, on the middle of Table I.1's range.
        Assert.Equal(22.24 * 0.70 / (double)inside["column"]!["width"]!, (double)inside["column"]!["m"]!, 1);
    }

    [Fact]
    public void A_slab_on_four_columns_with_beams_round_it_is_no_flat_slab()
    {
        var t = AnalysisRunTests.Frame6x4();
        t.F.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var surface = t.F.Session.Query("analysis.check", new JsonObject { ["id"] = t.Slab })!["surfaces"]!.AsArray()[0]!;
        Assert.Null(surface["frames"]);
    }
}
