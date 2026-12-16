using Lapin.Geometry;

namespace Lapin.Mep;

/// <summary>The bodies of runs: tubes along a centreline, its corners rounded.</summary>
public static class Pipes
{
    /// <summary>A tube from a to b: a regular polygon of <paramref name="sides"/> (by the chord rule when 0) swept along the segment; null when too short.</summary>
    public static Solid? Tube(Vec3 a, Vec3 b, double radius, int sides = 0, string? tag = null)
    {
        var d = b - a;
        if (d.Length < 1e-6 || radius < 1e-6) return null;
        var (u, v) = VecMath.PlaneBasis(d);
        var ring = sides > 0
            ? Enumerable.Range(0, sides).Select(i => { var t = 2 * Math.PI * i / sides; return new Vec2(radius * Math.Cos(t), radius * Math.Sin(t)); }).ToList()
            : Chords.Ring(new Vec2(0, 0), radius);
        return Prism.Extrude([.. ring.Select(p => a + u * p.X + v * p.Y)], null, d, tag);
    }

    /// <summary>A box of a rectangular duct from a to b, <paramref name="width"/> across and <paramref name="height"/> up.</summary>
    public static Solid? Box(Vec3 a, Vec3 b, double width, double height, string? tag = null)
    {
        var d = b - a;
        if (d.Length < 1e-6) return null;
        return Prism.Extrude(Rectangle(a, d, width, height), null, d, tag);
    }

    /// <summary>A ring round a tube from a to b (its insulation): <paramref name="outer"/> out, hollow to <paramref name="inner"/>; null when too short or thin.</summary>
    public static Solid? Sleeve(Vec3 a, Vec3 b, double inner, double outer, string? tag = null)
    {
        var d = b - a;
        if (d.Length < 1e-6 || inner < 1e-6 || outer - inner < 1e-6) return null;
        var (u, v) = VecMath.PlaneBasis(d);
        List<Vec3> Ring(double r) => [.. Chords.Ring(new Vec2(0, 0), r).Select(p => a + u * p.X + v * p.Y)];
        return Prism.Extrude(Ring(outer), [Ring(inner)], d, tag);
    }

    /// <summary>A rectangular duct's box grown by <paramref name="thickness"/> on every side, hollow to the duct (its insulation).</summary>
    public static Solid? HollowBox(Vec3 a, Vec3 b, double width, double height, double thickness, string? tag = null)
    {
        var d = b - a;
        if (d.Length < 1e-6 || thickness < 1e-6) return null;
        return Prism.Extrude(Rectangle(a, d, width + 2 * thickness, height + 2 * thickness), [Rectangle(a, d, width, height)], d, tag);
    }

    /// <summary>A duct's section at a, square to d: <paramref name="width"/> across (level), <paramref name="height"/> up.</summary>
    static Vec3[] Rectangle(Vec3 a, Vec3 d, double width, double height)
    {
        var flat = new Vec3(d.X, d.Y, 0);
        var across = flat.Length > 1e-9 ? Vec3.Cross(Vec3.UnitZ, flat).Normalized() : new Vec3(1, 0, 0);
        var up = Vec3.Cross(d.Normalized(), across).Normalized();
        if (up.Z < 0) up = -up;
        return [a - across * (width / 2) - up * (height / 2), a + across * (width / 2) - up * (height / 2), a + across * (width / 2) + up * (height / 2), a - across * (width / 2) + up * (height / 2)];
    }

    /// <summary>
    /// The centreline with its corners rounded: at each corner the two legs are
    /// shortened by the tangent length and an arc of <paramref name="arcSteps"/> (by the chord rule when 0)
    /// segments joins them; a corner too tight for the radius keeps the sharp turn.
    /// Returns the legs (straight stretches) and the bends (point chains), in order.
    /// </summary>
    public static (List<(Vec3 A, Vec3 B)> Legs, List<List<Vec3>> Bends) Fillet(IReadOnlyList<Vec3> pts, double radius, int arcSteps = 0)
    {
        var legs = new List<(Vec3, Vec3)>();
        var bends = new List<List<Vec3>>();
        if (pts.Count < 2) return (legs, bends);
        var cur = pts[0];
        for (var i = 1; i < pts.Count - 1; i++)
        {
            Vec3 p = pts[i], a = cur, b = pts[i + 1];
            var d1 = (p - a).Normalized();
            var d2 = (b - p).Normalized();
            var cos = Math.Clamp(Vec3.Dot(d1, d2), -1, 1);
            var angle = Math.Acos(cos); // the turn
            if (angle < 1e-6 || radius < 1e-9) { legs.Add((cur, p)); cur = p; continue; }
            var tangent = radius * Math.Tan(angle / 2);
            var lenIn = (p - a).Length;
            var lenOut = (b - p).Length;
            if (tangent > lenIn - 1e-9 || tangent > lenOut / 2 - 1e-9 || angle > Math.PI - 1e-6) { legs.Add((cur, p)); cur = p; continue; }
            var t1 = p - d1 * tangent;
            var t2 = p + d2 * tangent;
            legs.Add((cur, t1));
            // The arc: a quadratic bezier through the corner is close to a circle for these turns.
            var arc = new List<Vec3> { t1 };
            var steps = arcSteps > 0 ? arcSteps : Chords.Count(radius, angle, 2);
            for (var k = 1; k < steps; k++)
            {
                var s = (double)k / steps;
                arc.Add(t1 * ((1 - s) * (1 - s)) + p * (2 * s * (1 - s)) + t2 * (s * s));
            }
            arc.Add(t2);
            bends.Add(arc);
            cur = t2;
        }
        legs.Add((cur, pts[^1]));
        return (legs, bends);
    }

    /// <summary>The plan polyline shifted sideways by <paramref name="offset"/> (left of the drawn direction positive), corners mitred, a sharp turn's corner kept within five offsets.</summary>
    public static List<Vec2> Offset(IReadOnlyList<Vec2> pts, double offset) => Polyline2.Offset(pts, offset, maxMitre: 5);

    /// <summary>Where the line through a along u meets the line through b along v (null when they run parallel).</summary>
    public static Vec2? Intersect(Vec2 a, Vec2 u, Vec2 b, Vec2 v) => Polyline2.LineIntersection(a, u, b, v);

    /// <summary>Length of a polyline.</summary>
    public static double Length(IReadOnlyList<Vec2> pts) => Polyline2.Length(pts);

    /// <summary>The point at a station along a polyline (clamped), and the leg it is on.</summary>
    public static (Vec2 At, int Leg, Vec2 Dir) AtStation(IReadOnlyList<Vec2> pts, double station)
    {
        var s = Math.Max(0, station);
        for (var i = 1; i < pts.Count; i++)
        {
            var d = pts[i] - pts[i - 1];
            var l = d.Length;
            if (s <= l || i == pts.Count - 1) { var t = l < 1e-12 ? 0 : Math.Min(1, s / l); return (pts[i - 1] + d * t, i - 1, l < 1e-12 ? new Vec2(1, 0) : d * (1 / l)); }
            s -= l;
        }
        return (pts[0], 0, new Vec2(1, 0));
    }

    /// <summary>The station of the point of a polyline nearest to <paramref name="p"/>, and how far it is.</summary>
    public static (double Station, double Distance) Nearest(IReadOnlyList<Vec2> pts, Vec2 p)
    {
        double best = double.PositiveInfinity, at = 0, acc = 0;
        for (var i = 1; i < pts.Count; i++)
        {
            var a = pts[i - 1]; var d = pts[i] - a; var l2 = Vec2.Dot(d, d);
            var t = l2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(p - a, d) / l2, 0, 1);
            var dist = (p - (a + d * t)).Length;
            if (dist < best) { best = dist; at = acc + t * Math.Sqrt(l2); }
            acc += Math.Sqrt(l2);
        }
        return (at, best);
    }
}
