using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// Several regions of a sketch picked together (docs/plan-sketch-regions-parts.md §1, stage R1): neighbours merged into one
/// profile (their shared edges dropped), regions apart kept apart, an island a hole unless it is picked too.
/// </summary>
public class SketchRegionMergeTests
{
    static Vec2 P(double x, double y) => new(x, y);
    static List<Vec2> Rect(double x0, double y0, double x1, double y1) => [P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)];
    static SketchRegions.Picked R(List<Vec2> outer, params List<Vec2>[] holes) => new(outer, [.. holes.Select(h => (IReadOnlyList<Vec2>)h)]);
    static double Area(SketchRegions.Profile p) => Math.Abs(Polygon2.SignedArea(p.Outer)) - p.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h)));

    [Fact]
    public void Two_halves_of_a_rectangle_merge_into_one_profile_of_four_corners()
    {
        // The rectangle split by a line at x = 1: the halves as Regions gives them (the split's ends are corners of both).
        var left = R([P(0, 0), P(1, 0), P(1, 2), P(0, 2)]);
        var right = R([P(1, 0), P(4, 0), P(4, 2), P(1, 2)]);
        var merged = SketchRegions.Merge([left, right]);
        var one = Assert.Single(merged);
        Assert.Equal(8, Area(one), 9);
        Assert.Equal(4, one.Outer.Count);
        Assert.Empty(one.Holes);
        Assert.True(Polygon2.SignedArea(one.Outer) > 0);
    }

    [Fact]
    public void Regions_apart_stay_separate_profiles_and_a_corner_touch_does_not_join_them()
    {
        Assert.Equal(2, SketchRegions.Merge([R(Rect(0, 0, 1, 1)), R(Rect(3, 0, 4, 1))]).Count);
        // Touching at one corner only: two profiles, not one figure of eight.
        var touch = SketchRegions.Merge([R(Rect(0, 0, 1, 1)), R(Rect(1, 1, 2, 2))]);
        Assert.Equal(2, touch.Count);
        Assert.All(touch, p => Assert.Equal(1, Area(p), 9));
    }

    [Fact]
    public void An_island_left_out_is_a_hole_and_picked_it_fills()
    {
        var island = Rect(1, 1, 2, 2);
        var round = R(Rect(0, 0, 4, 4), island);
        var holed = Assert.Single(SketchRegions.Merge([round]));
        Assert.Single(holed.Holes);
        Assert.Equal(15, Area(holed), 9);
        // The hole is returned counter-clockwise, as studio.regionAt gives holes.
        Assert.True(Polygon2.SignedArea(holed.Holes[0]) > 0);
        var filled = Assert.Single(SketchRegions.Merge([round, R(island)]));
        Assert.Empty(filled.Holes);
        Assert.Equal(16, Area(filled), 9);
        // The island alone is a profile of its own.
        Assert.Equal(1, Area(Assert.Single(SketchRegions.Merge([R(island)]))), 9);
    }

    [Fact]
    public void The_same_region_picked_twice_counts_once_and_three_in_a_row_merge()
    {
        var a = R(Rect(0, 0, 1, 1));
        Assert.Equal(1, Area(Assert.Single(SketchRegions.Merge([a, a]))), 9);
        var row = SketchRegions.Merge([R(Rect(0, 0, 1, 1)), R(Rect(1, 0, 2, 1)), R(Rect(2, 0, 3, 1))]);
        Assert.Equal(3, Area(Assert.Single(row)), 9);
        Assert.Equal(4, row[0].Outer.Count);
        // An L of three cells: one profile of six corners.
        var l = SketchRegions.Merge([R(Rect(0, 0, 1, 1)), R(Rect(1, 0, 2, 1)), R(Rect(0, 1, 1, 2))]);
        Assert.Equal(6, Assert.Single(l).Outer.Count);
    }

    [Fact]
    public void A_ring_of_cells_round_one_left_out_has_that_cell_as_a_hole()
    {
        // A 3 × 3 grid, all but the middle picked: one profile with a hole.
        var cells = new List<SketchRegions.Picked>();
        for (var i = 0; i < 3; i++) for (var j = 0; j < 3; j++) if (i != 1 || j != 1) cells.Add(R(Rect(i, j, i + 1, j + 1)));
        var ring = Assert.Single(SketchRegions.Merge(cells));
        Assert.Single(ring.Holes);
        Assert.Equal(8, Area(ring), 9);
    }

    [Fact]
    public void Regions_from_a_planar_graph_merge_with_the_graph_s_own_vertices()
    {
        // A rectangle and a line through it, as drawn: Regions gives the two faces, Merge joins them again.
        var segs = new List<(Vec2, Vec2)> { (P(0, 0), P(4, 0)), (P(4, 0), P(4, 2)), (P(4, 2), P(0, 2)), (P(0, 2), P(0, 0)), (P(1, -1), P(1, 3)) };
        var faces = SketchRegions.Regions(segs);
        Assert.Equal(2, faces.Count);
        var merged = SketchRegions.Merge(faces.Select(f => R(f)).ToList());
        Assert.Equal(8, Area(Assert.Single(merged)), 9);
    }
}
