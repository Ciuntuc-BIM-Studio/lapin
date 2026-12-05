using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// Arcs found back in an outline made of chords (GitHub issue #189, decision 1134): a floor, a ceiling or a drawn outline taken
/// from the region the walls close round a point is the free space between the walls' bodies, cut in a plane, so the face of a
/// curved wall comes in as its chords (laid by the one rule, <see cref="Chords"/>). Where a run of two chords or more lies on a
/// circle about the centre of one of the curved elements that bound it (the two ends of each chord within twice <see cref="Tolerance"/> of one
/// radius, each chord turning no more than the rule's step for that radius, every corner within the element's sweep and the
/// run turning one way), the run becomes one edge of the outline, an arc with its rise (left of its way positive, as
/// <see cref="ArcOutline"/> keeps it). A run turning past a half circle is cut into halves so no rise stands past its chord.
/// What lies on no such circle stays as it was.
/// </summary>
public static class ArcFit
{
    /// <summary>How far a corner may stand off the circle and still be on it (m).</summary>
    public const double Tolerance = 0.001;

    /// <summary>A curved element's axis circle: its centre, the angle at its start and the signed angle it turns (anticlockwise positive).</summary>
    public readonly record struct Curve(Vec2 Centre, double From, double Sweep)
    {
        /// <summary>The circle of a curved path element (its axis; its faces are concentric with it).</summary>
        public static Curve? Of(PathCurve c)
        {
            if (!c.IsArc) return null;
            var centre = c.Centre;
            var from = Math.Atan2(c.Start.Y - centre.Y, c.Start.X - centre.X);
            var mid = c.PointAt(c.Length / 2);
            var turn = Math.Sign(Vec2.Cross(c.Start - centre, mid - centre));
            return new Curve(centre, from, (turn == 0 ? 1 : turn) * c.Sweep);
        }

        /// <summary>Whether a point lies within its sweep seen from its centre, give or take an angle that is about a metre of a face.</summary>
        public bool Spans(Vec2 p, double radius)
        {
            var margin = Math.Min(Math.PI / 4, 1.0 / Math.Max(radius, 1e-3));
            var a = Math.Atan2(p.Y - Centre.Y, p.X - Centre.X);
            var u = Math.Sign(Sweep) * (a - From) + margin;
            u -= 2 * Math.PI * Math.Floor(u / (2 * Math.PI));
            return u - margin <= Math.Abs(Sweep) + margin;
        }
    }

    /// <summary>
    /// The outline <paramref name="loop"/> with its runs of chords along the <paramref name="curves"/> made arcs: its corners and,
    /// when any arc was found, each edge's rise (null when none was, the corners then being the loop's own).
    /// </summary>
    public static (List<Vec2> Corners, double[]? Rises) Fit(IReadOnlyList<Vec2> loop, IReadOnlyList<Curve> curves)
    {
        var n = loop.Count;
        if (n < 3 || curves.Count == 0) return (loop.ToList(), null);
        // Each edge's circle: which curve, its radius and the way it turns round the centre; -1 when on none.
        var on = new int[n];
        var radius = new double[n];
        var turn = new int[n];
        for (var i = 0; i < n; i++)
        {
            on[i] = -1;
            var a = loop[i];
            var b = loop[(i + 1) % n];
            for (var k = 0; k < curves.Count; k++)
            {
                var c = curves[k];
                var ra = (a - c.Centre).Length;
                var rb = (b - c.Centre).Length;
                if (ra < 1e-3 || Math.Abs(ra - rb) > 2 * Tolerance) continue;
                var r = (ra + rb) / 2;
                var cross = Vec2.Cross(a - c.Centre, b - c.Centre);
                var step = Math.Atan2(Math.Abs(cross), Vec2.Dot(a - c.Centre, b - c.Centre));
                if (step < 1e-9 || step > Chords.Step(r) * (1 + 1e-6) + 1e-9) continue;
                if (!c.Spans(a, r) || !c.Spans(b, r)) continue;
                on[i] = k;
                radius[i] = r;
                turn[i] = Math.Sign(cross);
                break;
            }
        }
        bool Joined(int i, int j) => on[i] >= 0 && on[i] == on[j] && turn[i] == turn[j] && Math.Abs(radius[i] - radius[j]) <= Tolerance;
        // Runs of edges on one circle, from the first edge that does not carry on from the one before it.
        var start = -1;
        for (var i = 0; i < n; i++)
            if (!Joined((i - 1 + n) % n, i)) { start = i; break; }
        var runs = new List<(int From, int Edges)>();
        if (start < 0)
        {
            // The whole outline on one circle (a round room): three arcs.
            if (on[0] < 0) return (loop.ToList(), null);
            runs.Add((0, n / 3));
            runs.Add((n / 3, n / 3));
            runs.Add((2 * (n / 3), n - 2 * (n / 3)));
        }
        else
        {
            for (var i = 0; i < n;)
            {
                var e = (start + i) % n;
                var len = 1;
                while (i + len < n && Joined((start + i + len - 1) % n, (start + i + len) % n)) len++;
                runs.Add((e, len));
                i += len;
            }
        }
        var corners = new List<Vec2>();
        var rises = new List<double>();
        var any = false;
        foreach (var (from, edges) in runs)
        {
            if (on[from] < 0 || edges < 2)
            {
                for (var j = 0; j < edges; j++) { corners.Add(loop[(from + j) % n]); rises.Add(0); }
                continue;
            }
            // How far the run turns; cut into pieces of at most a half circle (each at least two chords when it can be).
            var centre = curves[on[from]].Centre;
            var sweep = 0.0;
            for (var j = 0; j < edges; j++)
            {
                var a = loop[(from + j) % n] - centre;
                var b = loop[(from + j + 1) % n] - centre;
                sweep += Math.Atan2(Math.Abs(Vec2.Cross(a, b)), Vec2.Dot(a, b));
            }
            var pieces = Math.Max(1, Math.Min(edges / 2, (int)Math.Ceiling(sweep / (Math.PI * 0.95))));
            for (var p = 0; p < pieces; p++)
            {
                var s = edges * p / pieces;
                var t = edges * (p + 1) / pieces;
                var a = loop[(from + s) % n];
                var b = loop[(from + t) % n];
                if (t - s < 2) { for (var j = s; j < t; j++) { corners.Add(loop[(from + j) % n]); rises.Add(0); } continue; }
                // Through the arc's own middle, on the circle: its radius an inner corner's (the run's ends may be where a join cut a
                // chord, within the rule's tolerance inside the circle; the corners between are on it).
                var r = (loop[(from + (s + t) / 2) % n] - centre).Length;
                var ma = (a - centre).Normalized();
                var mb = (b - centre).Normalized();
                var mid = (ma + mb).Length > 1e-9 ? (ma + mb).Normalized() : new Vec2(-ma.Y, ma.X) * turn[from];
                var rise = PathCurve.RiseThrough(a, b, centre + mid * r);
                corners.Add(a);
                rises.Add(rise);
                any |= Math.Abs(rise) > 1e-6;
            }
        }
        return any ? (corners, rises.ToArray()) : (loop.ToList(), null);
    }
}
