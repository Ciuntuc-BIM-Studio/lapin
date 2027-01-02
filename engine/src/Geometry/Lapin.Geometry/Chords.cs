namespace Lapin.Geometry;

/// <summary>
/// How finely a curve is made into straight pieces (docs/plan-display-precision.md):
/// by how far a chord strays from the arc, not by a fixed angle, so a 10 m curved
/// wall is as true as a 50 mm pipe and the pipe is not cut into 64 sides. A step
/// turns at most <see cref="MaxStep"/> (under <see cref="Tessellator.CreaseDeg"/>,
/// so a round surface draws no line between its facets) and at least
/// <see cref="MinStep"/> (a road's 500 m radius stops there). The model's
/// geometry, its drawings, exports and quantities all use this one rule; the
/// screen's coarser levels are made from it afterwards (<see cref="MeshSimplify"/>).
/// <para>
/// A small body is held to a tighter rule: inside <see cref="ForBody"/> a chord strays at most
/// min(<see cref="Tolerance"/>, 1/100 of the body's smallest extent) (<see cref="ToleranceFor"/>, never under
/// <see cref="Floor"/>), so a leaf 8 mm thick is not flattened by a 1 mm sag. The tolerance in force is
/// <see cref="Current"/>, held per flow of work (async-local), so parallel builds never see each other's; a body whose
/// smallest extent is 100 mm or more keeps exactly <see cref="Tolerance"/>, its points bit for bit as before.
/// <see cref="MaxStep"/> and <see cref="MinStep"/> hold whatever the tolerance, so a round part (a circle of a radius
/// up to half its body is already at <see cref="MaxStep"/>) gains nothing and a flat curve at most <see cref="MinStep"/> pieces.
/// </para>
/// </summary>
public static class Chords
{
    /// <summary>The most a chord strays from its arc (m); a small body's is tighter (<see cref="ForBody"/>).</summary>
    public const double Tolerance = 0.001;

    /// <summary>The least a chord may stray inside <see cref="ForBody"/> (m): a degenerate body cannot make its curves endless.</summary>
    public const double Floor = 1e-5;

    /// <summary>The smallest extent from which a body keeps <see cref="Tolerance"/> (100 mm).</summary>
    public const double LargeBody = 0.1;

    /// <summary>A body's own share of its smallest extent (1/100).</summary>
    public const double BodyShare = 0.01;

    static readonly AsyncLocal<double> s_body = new();

    // What a body laid now is drawn at (<see cref="Placed"/>): the most its placement stretches a length (a chord's sag grows by
    // it) and the least (its smallest side shrinks by no more); 0 is 1.
    static readonly AsyncLocal<double> s_most = new(), s_least = new();
    static double Most => s_most.Value is > 0 and var m ? m : 1;
    static double Least => s_least.Value is > 0 and var l ? l : 1;

    /// <summary>The most a chord strays from its arc now (m): <see cref="Tolerance"/>, or a small body's inside <see cref="ForBody"/>.</summary>
    public static double Current => s_body.Value is > 0 and var t ? t : Tolerance;

    /// <summary>
    /// The tolerance of a body whose smallest extent is <paramref name="smallestExtent"/> (m): min(<see cref="Tolerance"/>,
    /// extent/100), at least <see cref="Floor"/>; exactly <see cref="Tolerance"/> from 100 mm up (or for an extent not known).
    /// </summary>
    public static double ToleranceFor(double smallestExtent) =>
        !(smallestExtent < LargeBody) ? Tolerance : Math.Max(Floor, smallestExtent * BodyShare);

    /// <summary>
    /// Lays the curves of a body whose smallest extent is <paramref name="smallestExtent"/> (m) by <see cref="ToleranceFor"/>
    /// until disposed (<c>using (Chords.ForBody(e)) …</c>); it never loosens a tighter tolerance already in force.
    /// Inside <see cref="Placed"/> the extent is the body's own, in the units it is laid in, and the rule is held at its placed size.
    /// </summary>
    public static Scope ForBody(double smallestExtent)
    {
        var scope = new Scope(s_body.Value, s_most.Value, s_least.Value);
        var t = ToleranceFor(smallestExtent * Least) / Most;
        if (t < Current) s_body.Value = t;
        return scope;
    }

    /// <summary>
    /// Lays curves that will be drawn stretched by between <paramref name="least"/> and <paramref name="most"/> times (a type's map
    /// placed by a scaling operator: a body in millimetres scaled by 0.001, a symbol enlarged), so that once placed they keep the rule
    /// at their placed size: the tolerance in force divided by the most stretch (a chord's sag grows with it), and a body's smallest
    /// side (<see cref="ForBody"/>) read times the least. Nested scopes multiply; a stretch of 1 (or none readable) changes nothing.
    /// Audit 02.01.2027, P8: a scaled map was laid at its own size.
    /// </summary>
    public static Scope Placed(double most, double least)
    {
        var scope = new Scope(s_body.Value, s_most.Value, s_least.Value);
        if (!(most > 0) || !(least > 0) || !double.IsFinite(most) || !double.IsFinite(least) || (Math.Abs(most - 1) < 1e-12 && Math.Abs(least - 1) < 1e-12)) return scope;
        s_body.Value = Current / most;
        s_most.Value = Most * most;
        s_least.Value = Least * least;
        return scope;
    }

    /// <summary>The tolerance <see cref="ForBody"/> or <see cref="Placed"/> set, put back as it was when disposed.</summary>
    public readonly struct Scope(double prev, double most, double least) : IDisposable
    {
        public void Dispose()
        {
            if (s_body.Value != prev) s_body.Value = prev;
            if (s_most.Value != most) s_most.Value = most;
            if (s_least.Value != least) s_least.Value = least;
        }
    }

    /// <summary>The largest step (15°: a whole circle has at least 24 sides).</summary>
    public const double MaxStep = Math.PI / 12;

    /// <summary>The smallest step (0.5°: reached past a radius of about 105 m).</summary>
    public const double MinStep = Math.PI / 360;

    /// <summary>The angle one piece of an arc of <paramref name="radius"/> may turn through (radians).</summary>
    public static double Step(double radius, double maxStep = MaxStep) => Step(radius, maxStep, Current);

    static double Step(double radius, double maxStep, double tolerance)
    {
        if (!(radius > tolerance * 2)) return maxStep;
        return Math.Clamp(2 * Math.Acos(1 - tolerance / radius), MinStep, maxStep);
    }

    /// <summary>
    /// The pieces an arc of <paramref name="radius"/> turning <paramref name="sweep"/> radians is made of (at least
    /// <paramref name="min"/>); <paramref name="maxStep"/> larger than <see cref="MaxStep"/> lets thin bars stay light.
    /// </summary>
    public static int Count(double radius, double sweep, int min = 1, double maxStep = MaxStep) =>
        Math.Max(min, (int)Math.Ceiling(Math.Abs(sweep) / Step(radius, maxStep) - 1e-9));

    /// <summary>The sides of a whole circle of <paramref name="radius"/> (at least 24).</summary>
    public static int Circle(double radius) => Count(radius, 2 * Math.PI, 3);

    /// <summary>
    /// A whole circle about <paramref name="centre"/> as a counter-clockwise ring of <see cref="Circle"/> sides, its first
    /// corner on +x. Inscribed (corners on the circle), or <paramref name="circumscribed"/>: sides tangent to it, so the ring
    /// holds the whole circle (an opening that must clear a round pipe or duct).
    /// </summary>
    public static List<Vec2> Ring(Vec2 centre, double radius, bool circumscribed = false)
    {
        var n = Circle(radius);
        var r = circumscribed ? radius / Math.Cos(Math.PI / n) : radius;
        var o = new List<Vec2>(n);
        for (var k = 0; k < n; k++)
        {
            var a = 2 * Math.PI * k / n;
            o.Add(new Vec2(centre.X + r * Math.Cos(a), centre.Y + r * Math.Sin(a)));
        }
        return o;
    }

    /// <summary>
    /// Where a smooth curve <paramref name="at"/> from <paramref name="t0"/> to <paramref name="t1"/> (no corner between) is cut, by
    /// the same rule as an arc: its bend read from <paramref name="dense"/> even pieces, each bend weighed by the <see cref="Step"/> an
    /// arc of its radius may take, and the cuts put at equal shares of that sum, so every piece turns no more than such an arc's step
    /// would. A circle comes out as <see cref="Count"/> even pieces, a straight curve as one. Both ends included.
    /// </summary>
    public static List<double> Along(Func<double, Vec3> at, double t0, double t1, int dense = 64, int min = 1)
    {
        dense = Math.Max(dense, 2);
        var p = new Vec3[dense + 1];
        for (var k = 0; k <= dense; k++) p[k] = at(t0 + (t1 - t0) * k / dense);
        // Each inner point's bend over the step an arc of its radius may take, shared by the pieces either side (the ends take their neighbour's).
        var m = new double[dense + 1];
        var tol = Current;
        for (var k = 1; k < dense; k++)
        {
            Vec3 a = p[k] - p[k - 1], b = p[k + 1] - p[k];
            double la = a.Length, lb = b.Length;
            if (la < 1e-15 || lb < 1e-15) continue;
            var turn = Math.Acos(Math.Clamp(Vec3.Dot(a, b) / (la * lb), -1, 1));
            if (turn < 1e-12) continue;
            m[k] = turn / Step((la + lb) / 2 / turn, MaxStep, tol);
        }
        if (dense > 1) { m[0] = m[1]; m[dense] = m[dense - 1]; }
        var cum = new double[dense + 1];
        for (var k = 0; k < dense; k++) cum[k + 1] = cum[k] + (m[k] + m[k + 1]) / 2;
        var sum = cum[dense];
        // A whisker of slack, so a circle drawn as a spline comes out with a circle's count, not one more.
        var n = Math.Max(min, (int)Math.Ceiling(sum - 1e-2));
        var o = new List<double>(n + 1) { t0 };
        var j = 0;
        for (var i = 1; i < n; i++)
        {
            if (!(sum > 1e-12)) { o.Add(t0 + (t1 - t0) * i / n); continue; }
            var want = sum * i / n;
            while (j < dense - 1 && cum[j + 1] < want) j++;
            var seg = cum[j + 1] - cum[j];
            var f = seg > 1e-15 ? Math.Clamp((want - cum[j]) / seg, 0, 1) : 0;
            o.Add(t0 + (t1 - t0) * (j + f) / dense);
        }
        o.Add(t1);
        return o;
    }

    /// <summary>
    /// The pieces an ellipse of semi-axes <paramref name="a"/> ≥ <paramref name="b"/> is made of over <paramref name="sweep"/>
    /// radians of its parameter: the step its major circle would take. An ellipse is that circle squeezed across its major axis, which
    /// brings every point nearer its chord, so no chord strays more than <see cref="Current"/> from it either.
    /// </summary>
    public static int Ellipse(double a, double b, double sweep, int min = 1) => Count(Math.Max(Math.Abs(a), Math.Abs(b)), sweep, min);

    /// <summary>
    /// The points of an ellipse about <paramref name="centre"/>, its major semi-axis <paramref name="major"/> (a vector), its minor
    /// one <paramref name="ratio"/> of it a quarter turn anticlockwise, from parameter <paramref name="from"/> turning
    /// <paramref name="sweep"/> (anticlockwise when positive): P(t) = centre + major·cos t + minor·sin t, both ends included.
    /// </summary>
    public static List<Vec2> EllipseArc(Vec2 centre, Vec2 major, double ratio, double from, double sweep, int min = 1)
    {
        var minor = new Vec2(-major.Y, major.X) * ratio;
        var n = Ellipse(major.Length, minor.Length, sweep, min);
        var o = new List<Vec2>(n + 1);
        for (var k = 0; k <= n; k++)
        {
            var t = from + sweep * k / n;
            o.Add(centre + major * Math.Cos(t) + minor * Math.Sin(t));
        }
        return o;
    }

    /// <summary>
    /// The points of an arc about <paramref name="centre"/> from angle <paramref name="from"/> turning <paramref name="sweep"/>
    /// (radians, anticlockwise when positive), both ends included, in <see cref="Count"/> pieces (at least <paramref name="min"/>).
    /// </summary>
    public static List<Vec2> Arc(Vec2 centre, double radius, double from, double sweep, int min = 1)
    {
        var n = Count(radius, sweep, min);
        var o = new List<Vec2>(n + 1);
        for (var k = 0; k <= n; k++)
        {
            var a = from + sweep * k / n;
            o.Add(new Vec2(centre.X + radius * Math.Cos(a), centre.Y + radius * Math.Sin(a)));
        }
        return o;
    }
}
