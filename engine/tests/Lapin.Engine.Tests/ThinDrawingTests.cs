using Lapin.Geometry;
using Lapin.Rebar;

namespace Lapin.Engine.Tests;

/// <summary>
/// Bars in drawings (decision 3463): a bar's faces hide nothing (<see cref="HiddenLines.Draw"/>'s thin), so a bridge's 14,000 bars are
/// drawn against the concrete only and its plan takes seconds, not more than 13 minutes; the concrete still hides a bar, and a body
/// moved draws as the same body drawn where it stands (its edges' analysis is its faces', made once).
/// </summary>
public class ThinDrawingTests
{
    /// <summary>A plan's view down from z = 2.</summary>
    static readonly ViewFrame Down = new(new Vec3(0, 0, 2), new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, -1));

    const double R = 0.008;

    /// <summary>How much of the lines along x at y = ±R (a bar's outlines along x) lies between x0 and x1.</summary>
    static double Along(IEnumerable<Seg2> lines, double x0, double x1) =>
        lines.Where(s => Math.Abs(s.A.Y - s.B.Y) < 1e-6 && Math.Abs(Math.Abs(s.A.Y) - R) < 1e-6)
            .Sum(s => Math.Max(0, Math.Min(Math.Max(s.A.X, s.B.X), x1) - Math.Max(Math.Min(s.A.X, s.B.X), x0)));

    [Fact]
    public void A_bar_over_another_hides_nothing_of_it_and_the_concrete_over_both_hides_both()
    {
        var lower = FreeBars.Tube([new Vec3(-2, 0, 0.5), new Vec3(2, 0, 0.5)], R)!;
        var upper = FreeBars.Tube([new Vec3(0, -1, 0.8), new Vec3(0, 1, 0.8)], R)!;
        var slab = Prism.Box(new Vec3(1.5, 0, 1.0), 1, 3, 0.1)!;
        List<(Solid, int)> solids = [(lower, 0), (upper, 1), (slab, 2)];
        // As before: the upper bar hides the lower's outlines where it crosses them.
        var (solid, _, _) = HiddenLines.Draw(solids, Down, chords: true);
        Assert.True(Along(solid, -0.05, 0.05) < 2 * 0.1 - 2 * 2 * R + 1e-6, $"{Along(solid, -0.05, 0.05)} {Along(solid, -2, 2)} lines {solid.Count}");
        // Thin: both outlines run through the crossing.
        var (thin, _, _) = HiddenLines.Draw(solids, Down, chords: true, thin: [true, true, false]);
        Assert.Equal(2 * 0.1, Along(thin, -0.05, 0.05), 6);
        // The slab over x 1…2 hides the bar there, thin or not.
        Assert.Equal(0, Along(thin, 1.01, 2), 6);
        Assert.Equal(2 * 0.9, Along(thin, 0.05, 0.95), 6);
    }

    [Fact]
    public void A_moved_bar_draws_as_the_bar_built_where_it_stands()
    {
        List<Vec3> chain = [new(0, 0, 0.5), new(1, 0, 0.5), new(1, 0.6, 0.5), new(1, 0.6, 1.1)];
        var d = new Vec3(3.25, -1.5, 0.125);
        var first = FreeBars.Tube(chain, R)!;
        var moved = SolidBuilder.Translate(first, d);
        var built = FreeBars.Tube([.. chain.Select(p => p + d)], R)!;
        Assert.Same(first.Faces, moved.Faces);
        // The first drawn first (its faces' analysis made), then its copy; and a body of its own built in place.
        HiddenLines.Draw([(first, 0)], Down, chords: true, thin: [true]);
        var (a, _, _) = HiddenLines.Draw([(moved, 0)], Down, chords: true, thin: [true]);
        var (b, _, _) = HiddenLines.Draw([(built, 0)], Down, chords: true, thin: [true]);
        static string Key(IEnumerable<Seg2> l) => string.Join(";", l.Select(s => $"{s.A.X:0.0000},{s.A.Y:0.0000},{s.B.X:0.0000},{s.B.Y:0.0000}").Order());
        Assert.NotEmpty(a);
        Assert.Equal(Key(b), Key(a));
    }
}
