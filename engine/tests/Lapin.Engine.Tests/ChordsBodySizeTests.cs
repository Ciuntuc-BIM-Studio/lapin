using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// The chord rule scaled to a body's size (<see cref="Chords.ForBody"/>): a chord strays at most min(1 mm, 1/100 of the body's
/// smallest extent), never under <see cref="Chords.Floor"/>; a body of 100 mm or more keeps the 1 mm rule bit for bit; the
/// tolerance in force is the flow's own, so parallel builds never see each other's.
/// </summary>
public class ChordsBodySizeTests
{
    [Theory]
    [InlineData(10.0, 0.001)]
    [InlineData(0.1, 0.001)]
    [InlineData(double.PositiveInfinity, 0.001)]
    [InlineData(double.NaN, 0.001)]
    [InlineData(0.05, 0.0005)]
    [InlineData(0.008, 0.00008)]
    [InlineData(0.002, 0.00002)]
    [InlineData(0.0005, 0.00001)]
    [InlineData(0.0, 0.00001)]
    public void A_body_strays_a_hundredth_of_its_smallest_side_at_most(double extent, double tolerance) =>
        Assert.Equal(tolerance, Chords.ToleranceFor(extent), 12);

    [Fact]
    public void A_scope_tightens_and_puts_back_and_never_loosens()
    {
        Assert.Equal(Chords.Tolerance, Chords.Current);
        using (Chords.ForBody(0.01))
        {
            Assert.Equal(1e-4, Chords.Current, 15);
            using (Chords.ForBody(1.0)) Assert.Equal(1e-4, Chords.Current, 15);
            using (Chords.ForBody(0.002)) Assert.Equal(2e-5, Chords.Current, 15);
            Assert.Equal(1e-4, Chords.Current, 15);
        }
        Assert.Equal(Chords.Tolerance, Chords.Current);
    }

    [Fact]
    public async Task Parallel_bodies_keep_their_own_tolerance()
    {
        var wrong = 0;
        Parallel.For(0, 256, i =>
        {
            if (i % 2 == 0) { if (Chords.Current != Chords.Tolerance) Interlocked.Increment(ref wrong); return; }
            using (Chords.ForBody(0.01))
            {
                Thread.SpinWait(200);
                if (Math.Abs(Chords.Current - 1e-4) > 1e-15) Interlocked.Increment(ref wrong);
            }
        });
        Assert.Equal(0, wrong);
        using (Chords.ForBody(0.01))
        {
            // Work started inside the scope inherits it.
            var inner = await Task.Run(() => Chords.Current);
            Assert.Equal(1e-4, inner, 15);
        }
        Assert.Equal(Chords.Tolerance, await Task.Run(() => Chords.Current));
    }

    [Fact]
    public void A_body_of_100_mm_or_more_is_laid_bit_for_bit_as_before()
    {
        Vec3 Ellipse(double t) => new(3 * Math.Cos(t), 0.4 * Math.Sin(t), 0);
        var before = Chords.Along(Ellipse, 0, Math.PI, 256);
        var steps = new[] { 0.0005, 0.05, 2.0, 500.0 }.Select(r => Chords.Step(r)).ToArray();
        foreach (var extent in new[] { 0.1, 0.25, 40.0 })
            using (Chords.ForBody(extent))
            {
                Assert.Equal(before, Chords.Along(Ellipse, 0, Math.PI, 256));
                Assert.Equal(steps, new[] { 0.0005, 0.05, 2.0, 500.0 }.Select(r => Chords.Step(r)).ToArray());
            }
    }

    /// <summary>
    /// SolidCraft's leaf in section: half an ellipse 124 × 8 mm. By the 1 mm rule its flat top is cut into few chords that keep 84 % of
    /// its area; laid for its 8 mm, more than 98 %. A round part gains nothing: a circle of a radius up to half its body is already
    /// at the 15° step, so a 2 mm pin keeps its 24 sides.
    /// </summary>
    [Fact]
    public void A_thin_leaf_keeps_its_area_and_a_pin_its_sides()
    {
        const double a = 0.062, b = 0.004;
        Vec3 At(double t) => new(a * Math.Cos(t), b * Math.Sin(t), 0);
        double Kept(List<double> ts)
        {
            var area = 0.0;
            for (var k = 0; k + 1 < ts.Count; k++) { Vec3 p = At(ts[k]), q = At(ts[k + 1]); area += p.X * q.Y - q.X * p.Y; }
            return area / 2 / (Math.PI * a * b / 2);
        }
        var coarse = Kept(Chords.Along(At, 0, Math.PI, 64, 2));
        double fine;
        int pinSides;
        using (Chords.ForBody(2 * b)) { fine = Kept(Chords.Along(At, 0, Math.PI, 64, 2)); }
        using (Chords.ForBody(0.002)) pinSides = Chords.Circle(0.001);
        Assert.InRange(coarse, 0.80, 0.90);
        Assert.InRange(fine, 0.98, 1.0);
        Assert.Equal(Chords.Circle(0.001), pinSides);
        Assert.Equal(24, pinSides);
    }
}
