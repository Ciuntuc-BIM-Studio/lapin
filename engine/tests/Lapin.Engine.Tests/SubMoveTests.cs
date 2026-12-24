using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// A solid's edges and vertices moved, its faces following (docs/plan-studio-move-edges.md S1, decisions 4427–4438): a face kept flat
/// where the move keeps it flat, folded minimally where not, a line across a face imprinted and moved, and what would break the solid
/// refused with a reason. The box is x 0–2, y 0–1, z 0–1 m (2 m³, 6 faces).
/// </summary>
public class SubMoveTests
{
    static Solid Box() => Prism.Box(new Vec3(1, 0.5, 0.5), 2, 1, 1)!;

    static void Sound(Solid s)
    {
        Assert.Equal(0, Measure.OpenEdges(s));
        for (var i = 0; i < s.Faces.Length; i++) Assert.True(Measure.FacePlanarity(s, i) < 1e-9, $"face {i} is not flat");
        Assert.True(Measure.SignedVolume(s) > 0);
    }

    static int Facing(Solid s, Vec3 n) => s.Faces.Count(f => Vec3.Dot(f.Normal, n) > 1 - 1e-9);

    [Fact]
    public void The_top_edge_raised_keeps_every_face_flat()
    {
        var r = SubMove.Apply(Box(), [new(0, 0, 1), new(2, 0, 1)], new Vec3(0, 0, 0.5));
        Assert.Null(r.Refused);
        var s = r.Solid!;
        Sound(s);
        Assert.Equal(6, s.Faces.Length);
        Assert.Equal(2.5, Measure.Volume(s), 9);
        Assert.Equal(0, r.Folded);
    }

    [Fact]
    public void A_corner_raised_folds_the_top_at_its_ear_or_the_other_way()
    {
        var auto = SubMove.Apply(Box(), [new(2, 1, 1)], new Vec3(0, 0, 0.5));
        Assert.Null(auto.Refused);
        Sound(auto.Solid!);
        Assert.Equal(7, auto.Solid!.Faces.Length);
        Assert.Equal(2 + 1.0 / 6, Measure.Volume(auto.Solid), 9);
        Assert.Equal(1, auto.Folded);
        // The corner moved within the right side's plane and the back's: each stays one face.
        Assert.Equal(1, Facing(auto.Solid, new Vec3(1, 0, 0)));
        Assert.Equal(1, Facing(auto.Solid, new Vec3(0, 1, 0)));

        var other = SubMove.Apply(Box(), [new(2, 1, 1)], new Vec3(0, 0, 0.5), SubMove.Fold.Other);
        Assert.Null(other.Refused);
        Sound(other.Solid!);
        Assert.Equal(7, other.Solid!.Faces.Length);
        Assert.Equal(2 + 1.0 / 3, Measure.Volume(other.Solid), 9);
    }

    [Fact]
    public void A_line_across_the_top_raised_makes_a_gable()
    {
        Vec3 a = new(1, 0, 1), b = new(1, 1, 1);
        var r = SubMove.Apply(Box(), [a, b], new Vec3(0, 0, 0.5), imprint: [[a, b]]);
        Assert.Null(r.Refused);
        var s = r.Solid!;
        Sound(s);
        Assert.Equal(7, s.Faces.Length);
        Assert.Equal(2.5, Measure.Volume(s), 9);
        // The two gable ends are pentagons, the ridge at 1.5 m.
        Assert.Equal(2, s.Faces.Count(f => f.Outer.Length == 5));
        Assert.Equal(1.5, s.Vertices.Max(v => v.Z), 9);
    }

    [Fact]
    public void A_line_imprinted_and_not_moved_splits_the_face_in_two()
    {
        var (s, why) = SubMove.Imprint(Box(), [[new(1, 0, 1), new(1, 1, 1)]]);
        Assert.Null(why);
        Assert.Equal(7, s!.Faces.Length);
        Assert.Equal(0, Measure.OpenEdges(s));
        Assert.Equal(2, Measure.Volume(s), 9);
        Assert.Equal(2, Facing(s, Vec3.UnitZ));
    }

    [Fact]
    public void A_corner_slid_along_the_top_and_back_folds_only_the_side_it_leaves()
    {
        var r = SubMove.Apply(Box(), [new(2, 1, 1)], new Vec3(0.3, 0, 0));
        Assert.Null(r.Refused);
        var s = r.Solid!;
        Sound(s);
        Assert.Equal(7, s.Faces.Length);
        Assert.Equal(2.05, Measure.Volume(s), 9);
        Assert.Equal(1, Facing(s, Vec3.UnitZ));
        Assert.Equal(1, Facing(s, new Vec3(0, 1, 0)));
    }

    [Fact]
    public void A_concave_face_is_fanned_from_its_inner_corner()
    {
        // An L in plan, 3 m², 1 m high; its inner corner on the top raised 0.5: the ear there lies outside the L, so the top is fanned.
        var l = Prism.ExtrudeFootprint([new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2)], 0, 1)!;
        var r = SubMove.Apply(l, [new(1, 1, 1)], new Vec3(0, 0, 0.5));
        Assert.Null(r.Refused);
        Sound(r.Solid!);
        Assert.Equal(3.5, Measure.Volume(r.Solid!), 9);
    }

    [Fact]
    public void A_cylinders_top_circle_moved_sideways_keeps_its_chords_and_flat_facets()
    {
        var ring = Chords.Ring(new Vec2(0, 0), 0.5);
        var c = Prism.ExtrudeFootprint(ring, 0, 1)!;
        var top = c.Vertices.Where(v => v.Z > 0.5).ToList();
        var r = SubMove.Apply(c, top, new Vec3(0.3, 0, 0));
        Assert.Null(r.Refused);
        var s = r.Solid!;
        Sound(s);
        Assert.Equal(c.Faces.Length, s.Faces.Length);
        Assert.Equal(c.Vertices.Length, s.Vertices.Length);
        Assert.Equal(Measure.Volume(c), Measure.Volume(s), 9);
        Assert.Equal(0, r.Folded);
    }

    [Fact]
    public void Moves_that_would_break_the_solid_are_refused_with_a_reason()
    {
        var box = Box();
        // The top edge lowered onto the bottom: the front face closes up.
        var flat = SubMove.Apply(box, [new(0, 0, 1), new(2, 0, 1)], new Vec3(0, 0, -1));
        // A corner through the bottom.
        var through = SubMove.Apply(box, [new(2, 1, 1)], new Vec3(0, 0, -1.5));
        // A corner dropped on another.
        var onto = SubMove.Apply(box, [new(2, 1, 1)], new Vec3(0, -1, 0));
        // A corner pushed out through the far side.
        var out_ = SubMove.Apply(box, [new(2, 1, 1)], new Vec3(-2.5, -0.5, -0.5));
        foreach (var r in new[] { flat, through, onto, out_ })
        {
            Assert.Null(r.Solid);
            Assert.False(string.IsNullOrWhiteSpace(r.Refused));
        }
        Assert.Contains("corner", onto.Refused);
        Assert.Equal(2, Measure.Volume(box), 9);
    }

    [Fact]
    public void A_point_that_is_no_corner_and_a_line_short_of_the_edges_are_refused()
    {
        var none = SubMove.Apply(Box(), [new(1, 0.5, 1)], new Vec3(0, 0, 0.5));
        Assert.Null(none.Solid);
        Assert.NotNull(none.Refused);

        var (s, why) = SubMove.Imprint(Box(), [[new(1, 0, 1), new(1, 0.5, 1)]]);
        Assert.Null(s);
        Assert.Contains("edge", why);
    }

    [Fact]
    public void A_zero_move_gives_the_solid_back_as_it_was()
    {
        var r = SubMove.Apply(Box(), [new(2, 1, 1)], Vec3.Zero);
        Assert.Null(r.Refused);
        Assert.Equal(6, r.Solid!.Faces.Length);
        Assert.Equal(2, Measure.Volume(r.Solid), 9);
    }
    // S4 (docs/plan-studio-move-edges.md §9): several picks moved together, a hip ridge from lines imprinted, a loop raised as a plateau.

    [Fact]
    public void Two_opposite_top_edges_raised_together_make_a_higher_box()
    {
        var r = SubMove.Apply(Box(), [new(0, 0, 1), new(2, 0, 1), new(0, 1, 1), new(2, 1, 1)], new Vec3(0, 0, 0.5));
        Assert.Null(r.Refused);
        var s = r.Solid!;
        Sound(s);
        Assert.Equal(6, s.Faces.Length);
        Assert.Equal(3, Measure.Volume(s), 9);
        Assert.Equal(0, r.Folded);
        Assert.Equal(1, Facing(s, Vec3.UnitZ));
    }

    [Fact]
    public void A_hip_ridge_from_lines_drawn_one_by_one_raises_two_points_and_every_slope_stays_flat()
    {
        // The ridge (0.5, 0.5)–(1.5, 0.5) and four hips to the top's corners, five lines given in no useful order: the ridge
        // reaches no edge, each hip only one; imprinted as the paths they make from edge to edge.
        Vec3 r1 = new(0.5, 0.5, 1), r2 = new(1.5, 0.5, 1);
        IReadOnlyList<IReadOnlyList<Vec3>> lines = [[r1, r2], [new(0, 1, 1), r1], [r2, new(2, 0, 1)], [new(0, 0, 1), r1], [new(2, 1, 1), r2]];
        var r = SubMove.Apply(Box(), [r1, r2], new Vec3(0, 0, 0.5), imprint: lines);
        Assert.Null(r.Refused);
        var s = r.Solid!;
        Sound(s);
        // The bottom, four sides, two trapezoid slopes and two hip ends.
        Assert.Equal(9, s.Faces.Length);
        Assert.Equal(0, r.Folded);
        // 2 m³ and the hip roof on 2 × 1, 0.5 high with a 1 m ridge: (1 · 0.5 / 6)(2 · 2 + 1).
        Assert.Equal(2 + 2.5 / 6, Measure.Volume(s), 9);
        Assert.Equal(1.5, s.Vertices.Max(v => v.Z), 9);
    }

    [Fact]
    public void A_circle_on_the_top_raised_is_a_cylinder_standing_on_it_and_lowered_a_pocket()
    {
        var ring = Chords.Ring(new Vec2(1, 0.5), 0.3);
        var loop = ring.Select(p => new Vec3(p.X, p.Y, 1)).ToList();
        var area = Math.Abs(Polygon2.SignedArea(ring));
        var up = SubMove.Apply(Box(), [], new Vec3(0, 0, 0.4), loops: [loop]);
        Assert.Null(up.Refused);
        var s = up.Solid!;
        Sound(s);
        // The box's six faces (its top with the circle as a hole), the disc on top and one flat side per chord of the drawn circle.
        Assert.Equal(6 + 1 + ring.Count, s.Faces.Length);
        Assert.Equal(2 + area * 0.4, Measure.Volume(s), 9);
        Assert.Equal(1.4, s.Vertices.Max(v => v.Z), 9);
        Assert.Single(s.Faces, f => f.Holes.Length == 1);

        var down = SubMove.Apply(Box(), [], new Vec3(0, 0, -0.4), loops: [loop]);
        Assert.Null(down.Refused);
        Sound(down.Solid!);
        Assert.Equal(2 - area * 0.4, Measure.Volume(down.Solid!), 9);

        // Leaning: the sides are parallelograms, still flat; the volume is the disc's area times the height.
        var lean = SubMove.Apply(Box(), [], new Vec3(0.2, 0, 0.4), loops: [loop]);
        Assert.Null(lean.Refused);
        Sound(lean.Solid!);
        Assert.Equal(2 + area * 0.4, Measure.Volume(lean.Solid!), 9);

        // Through the bottom, or a loop that is not inside a face: refused.
        Assert.NotNull(SubMove.Apply(Box(), [], new Vec3(0, 0, -1.5), loops: [loop]).Refused);
        var outside = SubMove.Apply(Box(), [], new Vec3(0, 0, 0.4), loops: [[new(1.5, 0.5, 1), new(2.5, 0.5, 1), new(2.5, 0.8, 1)]]);
        Assert.Null(outside.Solid);
        Assert.Contains("inside", outside.Refused);
    }

    /// <summary>A slab x −5…5, y −5…15, z 0…1 whose top has a hole [−0.5, 0.5]² (a plateau raised there: the top keeps the loop as a hole).</summary>
    static Solid Holed()
    {
        var slab = Prism.Box(new Vec3(0, 5, 0.5), 10, 20, 1)!;
        var r = SubMove.Apply(slab, [], new Vec3(0, 0, 0.3), loops: [[new(-0.5, -0.5, 1), new(0.5, -0.5, 1), new(0.5, 0.5, 1), new(-0.5, 0.5, 1)]]);
        Assert.Null(r.Refused);
        return r.Solid!;
    }

    [Fact]
    public void A_loop_whose_side_runs_through_a_hole_is_refused()
    {
        // Audit E12, scenario A: every corner and side middle of the loop lies outside the hole, the hole's first corner outside
        // the loop, yet its side x = 0 runs through the hole.
        var r = SubMove.Apply(Holed(), [], new Vec3(0, 0, 0.2), loops: [[new(0, -3, 1), new(3, -3, 1), new(3, 10, 1), new(0, 10, 1)]]);
        Assert.NotNull(r.Refused);
        // Clear of the hole, it is raised.
        Assert.Null(SubMove.Apply(Holed(), [], new Vec3(0, 0, 0.2), loops: [[new(1, -3, 1), new(3, -3, 1), new(3, 10, 1), new(1, 10, 1)]]).Refused);
    }

    [Fact]
    public void A_line_across_a_face_through_a_hole_off_its_middle_is_refused()
    {
        // Audit E12, scenario B: edge to edge, its middle (0.7, 5) clear of the hole, but it crosses the hole near y = 0.
        var (s, why) = SubMove.Imprint(Holed(), [[new(-0.8, -5, 1), new(2.2, 15, 1)]]);
        Assert.Null(s);
        Assert.Contains("hole", why);
        // Clear of it, the face is split and the hole goes whole to one half.
        var (ok, none) = SubMove.Imprint(Holed(), [[new(2, -5, 1), new(4, 15, 1)]]);
        Assert.Null(none);
        Sound(ok!);
    }
}
