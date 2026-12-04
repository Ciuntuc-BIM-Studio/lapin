using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Drafting.Cad;

/// <summary>
/// A drafted shape, in a view's coordinates (metres): a line, a polyline (a
/// rectangle is a closed one; its sides straight or arcs, by a bulge a vertex), a circle, or an arc running counter-clockwise
/// from <c>Start</c> to <c>End</c> (radians).
/// </summary>
public abstract record Shape
{
    public static Shape? From(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        static Vec2? P(JsonNode? x) => x is JsonArray a && a.Count >= 2 && Json.Number(a[0]) is { } px && Json.Number(a[1]) is { } py ? new Vec2(px, py) : null;
        return (string?)o["type"] switch
        {
            "line" when P(o["a"]) is { } a && P(o["b"]) is { } b => new Line(a, b),
            "polyline" when o["pts"] is JsonArray pts && pts.Select(P).ToList() is var l && l.All(p => p != null) && l.Count >= 2
                => new Polyline(l.Select(p => p!.Value).ToList(), o["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c,
                    o["bulges"] is JsonArray bs ? bs.Select(b => Json.Number(b) is { } x && double.IsFinite(x) ? x : 0).ToList() : null),
            "circle" when P(o["c"]) is { } c && Json.Number(o["r"]) is { } r && r > 0 => new Circle(c, r),
            "arc" when P(o["c"]) is { } c && Json.Number(o["r"]) is { } r && r > 0 => new Arc(c, r, Json.Number(o["start"]) ?? 0, Json.Number(o["end"]) ?? 0),
            "ellipse" when P(o["c"]) is { } c && P(o["m"]) is { } m && m.Length > 1e-12 && Json.Number(o["ratio"]) is { } q && q is > 1e-9 and < 1e9
                => new Ellipse(c, m, q, Json.Number(o["start"]) ?? 0, Json.Number(o["end"]) ?? 0),
            "spline" when o["pts"] is JsonArray pts && pts.Select(P).ToList() is var l && l.All(p => p != null) && l.Count >= 2
                => new Spline(l.Select(p => p!.Value).ToList(), l.Count >= 3 && o["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c),
            _ => null,
        };
    }

    public abstract JsonObject ToJson();
    protected static JsonArray J(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));
}

public sealed record Line(Vec2 A, Vec2 B) : Shape
{
    public override JsonObject ToJson() => new() { ["type"] = "line", ["a"] = J(A), ["b"] = J(B) };
}

/// <summary>
/// A polyline: its vertices, whether it closes back to the first, and its sides' bulges (forum topic 344, decision 998), as DXF's
/// LWPOLYLINE has them: <c>Bulges[i]</c> bends the side from vertex i to the next into an arc, tan(¼ of the angle it turns),
/// positive anticlockwise (0: straight; 1: a half circle); a closed one's last is the side back to the first. Null when every
/// side is straight, as every polyline was before (its JSON then has no <c>bulges</c>, so a project saved before reads the same).
/// The arcs stay exact; they are laid in chords only to be drawn, by the one rule (<see cref="Chords"/>).
/// </summary>
public sealed record Polyline : Shape
{
    public Polyline(IReadOnlyList<Vec2> pts, bool closed, IReadOnlyList<double>? bulges = null)
    {
        Pts = pts;
        Closed = closed;
        Bulges = bulges != null && bulges.Take(Sides(pts.Count, closed)).Any(b => Math.Abs(b) > Bulge.Straight)
            ? [.. Enumerable.Range(0, pts.Count).Select(i => i < bulges.Count && i < Sides(pts.Count, closed) && Math.Abs(bulges[i]) > Bulge.Straight ? bulges[i] : 0)]
            : null;
    }

    public IReadOnlyList<Vec2> Pts { get; init; }
    public bool Closed { get; init; }
    /// <summary>One a vertex (the side from it to the next), or null: all straight.</summary>
    public IReadOnlyList<double>? Bulges { get; init; }

    static int Sides(int n, bool closed) => closed ? n : Math.Max(0, n - 1);
    /// <summary>How many sides it has (a closed one one more, back to its first vertex).</summary>
    public int SideCount => Sides(Pts.Count, Closed);
    /// <summary>The bulge of side i (from vertex i to the next): 0 when straight.</summary>
    public double BulgeOf(int i) => Bulges != null && i >= 0 && i < Bulges.Count ? Bulges[i] : 0;
    /// <summary>Whether any side is an arc.</summary>
    public bool HasArcs => Bulges != null;
    /// <summary>Side i's ends.</summary>
    public (Vec2 A, Vec2 B) Side(int i) => (Pts[i], Pts[(i + 1) % Pts.Count]);

    /// <summary>The same outline all straight: its arcs laid in chords by the one rule (itself when it has none).</summary>
    public Polyline Flat()
    {
        if (!HasArcs) return this;
        var pts = new List<Vec2> { Pts[0] };
        for (var i = 0; i < SideCount; i++)
        {
            var (a, b) = Side(i);
            var run = Bulge.Points(a, b, BulgeOf(i));
            for (var k = 1; k < run.Count; k++) pts.Add(run[k]);
        }
        if (Closed && pts.Count > 1) pts.RemoveAt(pts.Count - 1);
        return new Polyline(pts, Closed);
    }

    /// <summary>
    /// <see cref="Flat"/>'s points, each with a height (decision 998, stage 4): <paramref name="zs"/> one a vertex (a drafted
    /// polyline's <c>heights</c>), an arc side's chords between its ends' heights by the length along the arc.
    /// </summary>
    public (List<Vec2> Pts, List<double> Zs) FlatWith(IReadOnlyList<double> zs) =>
        Lapin.Platform.ItemArcs.ChordedWithHeights(Pts, [.. Enumerable.Range(0, Pts.Count).Select(BulgeOf)], Closed, zs);

    public override JsonObject ToJson()
    {
        var o = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(Pts.Select(p => (JsonNode)J(p)).ToArray()), ["closed"] = Closed };
        if (Bulges != null) o["bulges"] = new JsonArray(Bulges.Select(b => (JsonNode)Math.Round(b, 12)).ToArray());
        return o;
    }
    public bool Equals(Polyline? o) => o != null && Closed == o.Closed && Pts.SequenceEqual(o.Pts)
        && (Bulges == null ? o.Bulges == null : o.Bulges != null && Bulges.SequenceEqual(o.Bulges));
    public override int GetHashCode() => HashCode.Combine(Closed, Pts.Count, Bulges?.Count ?? 0);
}

/// <summary>
/// A polyline's side bent by a bulge (DXF's group 42): tan(θ/4), θ the angle the arc turns from the side's start to its end,
/// anticlockwise when positive. Its centre, radius and angles, its points (by the one rule, <see cref="Chords"/>), its length and
/// the area it adds to the polygon of the vertices.
/// </summary>
public static class Bulge
{
    /// <summary>A bulge this small is a straight side.</summary>
    public const double Straight = 1e-12;

    /// <summary>The angle a side of this bulge turns (radians, anticlockwise when positive).</summary>
    public static double Turn(double bulge) => 4 * Math.Atan(bulge);

    /// <summary>The bulge of an arc turning <paramref name="sweep"/> (radians, anticlockwise when positive).</summary>
    public static double Of(double sweep) => Math.Tan(sweep / 4);

    /// <summary>The arc of a bent side: its centre, radius, the angle at its start and the signed angle it turns to its end.</summary>
    public static (Vec2 C, double R, double From, double Sweep) Arc(Vec2 a, Vec2 b, double bulge)
    {
        var theta = Turn(bulge);
        var chord = (b - a).Length;
        var r = chord / (2 * Math.Sin(Math.Abs(theta) / 2));
        var left = chord > 0 ? ((b - a) * (1 / chord)).Perp : new Vec2(0, 0);
        var c = (a + b) * 0.5 + left * (chord / 2 / Math.Tan(theta / 2));
        return (c, r, Math.Atan2(a.Y - c.Y, a.X - c.X), theta);
    }

    /// <summary>A bent side as Lapin's anticlockwise arc (its ends swapped when the side runs clockwise).</summary>
    public static Arc ArcShape(Vec2 a, Vec2 b, double bulge)
    {
        var (c, r, from, sweep) = Arc(a, b, bulge);
        var to = from + sweep;
        return sweep >= 0 ? new Arc(c, r, Geo.NormAngle(from), Geo.NormAngle(to)) : new Arc(c, r, Geo.NormAngle(to), Geo.NormAngle(from));
    }

    /// <summary>The point halfway along a side (on its arc when it is bent).</summary>
    public static Vec2 Middle(Vec2 a, Vec2 b, double bulge)
    {
        if (Math.Abs(bulge) <= Straight || (b - a).Length < 1e-15) return (a + b) * 0.5;
        var (c, r, from, sweep) = Arc(a, b, bulge);
        return c + new Vec2(Math.Cos(from + sweep / 2), Math.Sin(from + sweep / 2)) * r;
    }

    /// <summary>A side's points from its start to its end, both included: its two ends when straight, else its arc by the one rule.</summary>
    public static List<Vec2> Points(Vec2 a, Vec2 b, double bulge)
    {
        if (Math.Abs(bulge) <= Straight || (b - a).Length < 1e-15) return [a, b];
        var (c, r, from, sweep) = Arc(a, b, bulge);
        var pts = Chords.Arc(c, r, from, sweep, 2);
        pts[0] = a; pts[^1] = b;
        return pts;
    }

    /// <summary>A side's length: its chord, or its arc's.</summary>
    public static double Length(Vec2 a, Vec2 b, double bulge)
    {
        var chord = (b - a).Length;
        if (Math.Abs(bulge) <= Straight || chord < 1e-15) return chord;
        var (_, r, _, sweep) = Arc(a, b, bulge);
        return r * Math.Abs(sweep);
    }

    /// <summary>
    /// The signed area between a bent side and its chord, added to the polygon of the vertices (anticlockwise positive): a side
    /// bending anticlockwise bulges to its right, out of an anticlockwise ring.
    /// </summary>
    public static double Segment(Vec2 a, Vec2 b, double bulge)
    {
        if (Math.Abs(bulge) <= Straight || (b - a).Length < 1e-15) return 0;
        var (_, r, _, sweep) = Arc(a, b, bulge);
        return r * r / 2 * (sweep - Math.Sin(sweep));
    }
}

public sealed record Circle(Vec2 C, double R) : Shape
{
    public override JsonObject ToJson() => new() { ["type"] = "circle", ["c"] = J(C), ["r"] = R };
}

public sealed record Arc(Vec2 C, double R, double Start, double End) : Shape
{
    public override JsonObject ToJson() => new() { ["type"] = "arc", ["c"] = J(C), ["r"] = R, ["start"] = Start, ["end"] = End };
    public double Sweep => Geo.Sweep(Start, End);
    public Vec2 At(double angle) => C + new Vec2(Math.Cos(angle), Math.Sin(angle)) * R;
}

/// <summary>
/// An ellipse (audit S4): its centre, its major semi-axis <c>M</c> (a vector from the centre to the major axis's end), the ratio of its
/// minor semi-axis to it (0 &lt; ratio ≤ 1, the minor one a quarter turn anticlockwise from M), and, for an elliptical arc, the
/// parameters it runs between anticlockwise (P(t) = C + M cos t + N sin t); start = end: the whole ellipse. As DXF's ELLIPSE.
/// Laid by the one rule for curves (<see cref="Chords.EllipseArc"/>).
/// </summary>
public sealed record Ellipse(Vec2 C, Vec2 M, double Ratio, double Start, double End) : Shape
{
    public override JsonObject ToJson()
    {
        var o = new JsonObject { ["type"] = "ellipse", ["c"] = J(C), ["m"] = J(M), ["ratio"] = Math.Round(Ratio, 12) };
        if (!Whole) { o["start"] = Start; o["end"] = End; }
        return o;
    }
    public bool Whole => Math.Abs(Geo.NormAngle(End - Start)) < 1e-12;
    public Vec2 N => new Vec2(-M.Y, M.X) * Ratio;
    public double A => M.Length;
    public double B => M.Length * Ratio;
    public double Sweep => Whole ? 2 * Math.PI : Geo.Sweep(Start, End);
    public Vec2 At(double t) => C + M * Math.Cos(t) + N * Math.Sin(t);
    /// <summary>Its points by the one rule, both ends included (a whole one closed: its first point again at the end).</summary>
    public List<Vec2> Points() => Chords.EllipseArc(C, M, Ratio, Whole ? 0 : Start, Sweep, Whole ? 4 : 2);
}

/// <summary>
/// A spline (decision 1104): the smooth curve through its points (<see cref="SmoothCurve"/>), closed back to the first or not. Its
/// points are what is drawn, dragged and constrained; the curve between them is worked out, and laid in chords by the one rule.
/// </summary>
public sealed record Spline(IReadOnlyList<Vec2> Pts, bool Closed) : Shape
{
    SmoothCurve? _curve;
    public override JsonObject ToJson()
    {
        var o = new JsonObject { ["type"] = "spline", ["pts"] = new JsonArray(Pts.Select(p => (JsonNode)J(p)).ToArray()) };
        if (Closed) o["closed"] = true;
        return o;
    }
    public SmoothCurve Curve => _curve ??= new SmoothCurve(Pts, Closed);
    /// <summary>Its points by the one rule, both ends included (a closed one's first again at the end).</summary>
    public List<Vec2> Points() => Curve.Points();
    /// <summary>The points of a piece of it, from one parameter to another: its own, three between each two and more by its cut ends (an open spline ends straight), so the curve through them is this one.</summary>
    public List<Vec2> Piece(double from, double to)
    {
        var o = new List<Vec2> { Curve.Point(from) };
        var near = Math.Min(0.05, (to - from) / 8);
        var ts = new SortedSet<double> { from + near, from + 2.5 * near, to - 2.5 * near, to - near };
        for (var k = (int)Math.Floor(from * 4) + 1; k / 4.0 < to; k++) if (k / 4.0 - from > 4 * near && to - k / 4.0 > 4 * near) ts.Add(k / 4.0);
        o.AddRange(ts.Select(Curve.Point));
        o.Add(to >= Curve.Spans && !Closed ? Pts[^1] : Curve.Point(to));
        return o;
    }
    public bool Equals(Spline? other) => other != null && Closed == other.Closed && Pts.SequenceEqual(other.Pts);
    public override int GetHashCode() => HashCode.Combine(Closed, Pts.Count, Pts[0]);
}

/// <summary>A piece of a shape: a segment, or an arc (a whole circle when <c>Full</c>).</summary>
public abstract record Prim;
public sealed record SegP(Vec2 A, Vec2 B) : Prim;
public sealed record ArcP(Vec2 C, double R, double Start, double End, bool Full) : Prim;

/// <summary>Where a shape's key points are, for snapping.</summary>
public sealed record KeyPoints(List<Vec2> Endpoints, List<Vec2> Midpoints, List<Vec2> Centers, List<Vec2> Quadrants);

/// <summary>The geometry of drafted shapes (ported from the old Lapin's drafting: vec, curves, intersect, transform).</summary>
public static class Geo
{
    public const double Eps = 1e-9;
    const double TwoPi = 2 * Math.PI;

    public static double NormAngle(double a) { a %= TwoPi; if (a < 0) a += TwoPi; return a >= TwoPi - 1e-15 ? 0 : a; }

    /// <summary>The counter-clockwise sweep from start to end, in (0, 2π].</summary>
    public static double Sweep(double start, double end) { var s = NormAngle(end - start); return s < 1e-12 ? TwoPi : s; }

    /// <summary>Whether an angle lies on the counter-clockwise sweep from start to end (ends included).</summary>
    public static bool AngleInArc(double a, double start, double end) => NormAngle(a - start) <= NormAngle(end - start) + 1e-9 || NormAngle(a - start) >= TwoPi - 1e-9;

    public static Vec2 Rotate(Vec2 p, Vec2 c, double angle)
    {
        var (s, co) = (Math.Sin(angle), Math.Cos(angle));
        var d = p - c;
        return new Vec2(c.X + d.X * co - d.Y * s, c.Y + d.X * s + d.Y * co);
    }

    public static Vec2 Mirror(Vec2 p, Vec2 a, Vec2 b)
    {
        var d = b - a;
        var l2 = Vec2.Dot(d, d);
        if (l2 < 1e-18) return p;
        var f = a + d * (Vec2.Dot(p - a, d) / l2);
        return f * 2 - p;
    }

    public static Vec2 Norm(Vec2 v) => v.Length < 1e-15 ? new Vec2(0, 0) : v * (1 / v.Length);

    public static List<Prim> Prims(Shape s) => s switch
    {
        Line l => [new SegP(l.A, l.B)],
        // A bent side is an arc of its own (forum topic 344): snaps, picks and crossings meet the true curve.
        Polyline p => Enumerable.Range(0, p.SideCount).Select(i => SidePrim(p, i)).ToList(),
        Circle c => [new ArcP(c.C, c.R, 0, 0, true)],
        Arc a => [new ArcP(a.C, a.R, a.Start, a.End, false)],
        // An ellipse as its chords (within a millimetre): what snaps, picks and intersections meet.
        Ellipse e => e.Points() is var pts ? Enumerable.Range(0, pts.Count - 1).Select(i => (Prim)new SegP(pts[i], pts[i + 1])).ToList() : [],
        Spline e => e.Points() is var pts ? Enumerable.Range(0, pts.Count - 1).Select(i => (Prim)new SegP(pts[i], pts[i + 1])).ToList() : [],
        _ => [],
    };

    /// <summary>A polyline's side i as a piece: a segment, or the arc it bends into.</summary>
    public static Prim SidePrim(Polyline p, int i)
    {
        var (a, b) = p.Side(i);
        if (Math.Abs(p.BulgeOf(i)) <= Bulge.Straight || (b - a).Length < 1e-15) return new SegP(a, b);
        var ar = Bulge.ArcShape(a, b, p.BulgeOf(i));
        return new ArcP(ar.C, ar.R, ar.Start, ar.End, false);
    }

    public static (Vec2 Min, Vec2 Max) Bounds(Shape s)
    {
        var pts = new List<Vec2>();
        switch (s)
        {
            case Line l: pts.AddRange([l.A, l.B]); break;
            case Polyline p: pts.AddRange(p.Flat().Pts); break;
            case Circle c: pts.AddRange([c.C - new Vec2(c.R, c.R), c.C + new Vec2(c.R, c.R)]); break;
            case Arc a:
                pts.AddRange([a.At(a.Start), a.At(a.End)]);
                for (var k = 0; k < 4; k++) if (AngleInArc(k * Math.PI / 2, a.Start, a.End)) pts.Add(a.At(k * Math.PI / 2));
                break;
            case Ellipse e: pts.AddRange(e.Points()); break;
            case Spline e: pts.AddRange(e.Points()); break;
        }
        return (new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y)));
    }

    public static (Vec2 Point, double Dist) NearestOnSegment(Vec2 p, Vec2 a, Vec2 b)
    {
        var d = b - a;
        var t = Math.Clamp(Vec2.Dot(p - a, d) / Math.Max(Vec2.Dot(d, d), 1e-18), 0, 1);
        var q = a + d * t;
        return (q, (p - q).Length);
    }

    public static (Vec2 Point, double Dist) NearestOnPrim(Prim pr, Vec2 p)
    {
        switch (pr)
        {
            case SegP s: return NearestOnSegment(p, s.A, s.B);
            case ArcP a:
            {
                var ang = Math.Atan2(p.Y - a.C.Y, p.X - a.C.X);
                if (a.Full || AngleInArc(ang, a.Start, a.End))
                {
                    var q = a.C + new Vec2(Math.Cos(ang), Math.Sin(ang)) * a.R;
                    return (q, (p - q).Length);
                }
                var e1 = a.C + new Vec2(Math.Cos(a.Start), Math.Sin(a.Start)) * a.R;
                var e2 = a.C + new Vec2(Math.Cos(a.End), Math.Sin(a.End)) * a.R;
                return (p - e1).Length <= (p - e2).Length ? (e1, (p - e1).Length) : (e2, (p - e2).Length);
            }
        }
        return (p, double.PositiveInfinity);
    }

    public static (Vec2 Point, double Dist) Nearest(Shape s, Vec2 p) =>
        Prims(s).Select(pr => NearestOnPrim(pr, p)).MinBy(x => x.Dist);

    public static KeyPoints Keys(Shape s)
    {
        var k = new KeyPoints([], [], [], []);
        switch (s)
        {
            case Line l: k.Endpoints.AddRange([l.A, l.B]); k.Midpoints.Add((l.A + l.B) * 0.5); break;
            case Polyline p:
                k.Endpoints.AddRange(p.Pts);
                for (var i = 0; i < p.SideCount; i++)
                {
                    var (a, b) = p.Side(i);
                    k.Midpoints.Add(Bulge.Middle(a, b, p.BulgeOf(i)));
                    // A bent side's centre, as an arc's.
                    if (Math.Abs(p.BulgeOf(i)) > Bulge.Straight && (b - a).Length > 1e-15) k.Centers.Add(Bulge.Arc(a, b, p.BulgeOf(i)).C);
                }
                break;
            case Circle c:
                k.Centers.Add(c.C);
                for (var i = 0; i < 4; i++) k.Quadrants.Add(c.C + new Vec2(Math.Cos(i * Math.PI / 2), Math.Sin(i * Math.PI / 2)) * c.R);
                break;
            case Arc a:
                k.Endpoints.AddRange([a.At(a.Start), a.At(a.End)]);
                k.Midpoints.Add(a.At(a.Start + a.Sweep / 2));
                k.Centers.Add(a.C);
                for (var i = 0; i < 4; i++) if (AngleInArc(i * Math.PI / 2, a.Start, a.End)) k.Quadrants.Add(a.At(i * Math.PI / 2));
                break;
            case Spline e:
                k.Endpoints.AddRange(e.Pts);
                for (var i = 0; i < e.Curve.Spans; i++) k.Midpoints.Add(e.Curve.Point(i + 0.5));
                break;
            case Ellipse e:
                // Its centre and its axes' four ends (those on an elliptical arc), and an arc's ends.
                k.Centers.Add(e.C);
                for (var i = 0; i < 4; i++) if (e.Whole || AngleInArc(i * Math.PI / 2, e.Start, e.End)) k.Quadrants.Add(e.At(i * Math.PI / 2));
                if (!e.Whole) { k.Endpoints.AddRange([e.At(e.Start), e.At(e.End)]); k.Midpoints.Add(e.At(e.Start + e.Sweep / 2)); }
                break;
        }
        return k;
    }

    // ------------------------------------------------------------ intersections

    static void AddUnique(List<Vec2> list, Vec2 p) { if (!list.Any(q => (q - p).Length < 1e-9)) list.Add(p); }

    public static List<Vec2> Intersect(Prim p, Prim q)
    {
        var o = new List<Vec2>();
        switch (p, q)
        {
            case (SegP a, SegP b): SegSeg(a, b, o); break;
            case (SegP a, ArcP b): SegArc(a, b, o); break;
            case (ArcP a, SegP b): SegArc(b, a, o); break;
            case (ArcP a, ArcP b): ArcArc(a, b, o); break;
        }
        return o;
    }

    static void SegSeg(SegP s1, SegP s2, List<Vec2> o)
    {
        var (d1, d2) = (s1.B - s1.A, s2.B - s2.A);
        var den = Vec2.Cross(d1, d2);
        var scale = Math.Max(d1.Length * d2.Length, 1e-18);
        if (Math.Abs(den) / scale < 1e-12)
        {
            // Parallel: collinear overlaps give their ends.
            if (Math.Abs(Vec2.Cross(s2.A - s1.A, d1)) / Math.Max(d1.Length, 1e-18) > 1e-9) return;
            foreach (var (p, a, b) in new[] { (s1.A, s2.A, s2.B), (s1.B, s2.A, s2.B), (s2.A, s1.A, s1.B), (s2.B, s1.A, s1.B) })
                if (NearestOnSegment(p, a, b).Dist < 1e-9) AddUnique(o, p);
            return;
        }
        var t = Vec2.Cross(s2.A - s1.A, d2) / den;
        var u = Vec2.Cross(s2.A - s1.A, d1) / den;
        if (t >= -1e-9 && t <= 1 + 1e-9 && u >= -1e-9 && u <= 1 + 1e-9) AddUnique(o, s1.A + d1 * t);
    }

    static void SegArc(SegP s, ArcP a, List<Vec2> o)
    {
        var d = s.B - s.A;
        var f = s.A - a.C;
        var A = Vec2.Dot(d, d);
        if (A < 1e-18) return;
        var B = 2 * Vec2.Dot(f, d);
        var C = Vec2.Dot(f, f) - a.R * a.R;
        var disc = B * B - 4 * A * C;
        var tol = 1e-9 * Math.Max(1, B * B);
        if (disc < -tol) return;
        var ts = Math.Abs(disc) <= tol ? new[] { -B / (2 * A) } : [(-B - Math.Sqrt(disc)) / (2 * A), (-B + Math.Sqrt(disc)) / (2 * A)];
        foreach (var t in ts)
        {
            if (t < -1e-9 || t > 1 + 1e-9) continue;
            var p = s.A + d * t;
            if (a.Full || AngleInArc(Math.Atan2(p.Y - a.C.Y, p.X - a.C.X), a.Start, a.End)) AddUnique(o, p);
        }
    }

    static void ArcArc(ArcP a, ArcP b, List<Vec2> o)
    {
        var dv = b.C - a.C;
        var d = dv.Length;
        if (d < 1e-12) return; // concentric (or the same circle)
        if (d > a.R + b.R + 1e-9 || d < Math.Abs(a.R - b.R) - 1e-9) return;
        var x = (d * d + a.R * a.R - b.R * b.R) / (2 * d);
        var h2 = a.R * a.R - x * x;
        var u = dv * (1 / d);
        var mid = a.C + u * x;
        var pts = h2 <= 1e-12 ? new[] { mid } : [mid + u.Perp * Math.Sqrt(h2), mid - u.Perp * Math.Sqrt(h2)];
        foreach (var p in pts)
        {
            if (!a.Full && !AngleInArc(Math.Atan2(p.Y - a.C.Y, p.X - a.C.X), a.Start, a.End)) continue;
            if (!b.Full && !AngleInArc(Math.Atan2(p.Y - b.C.Y, p.X - b.C.X), b.Start, b.End)) continue;
            AddUnique(o, p);
        }
    }

    /// <summary>A point in an ellipse's own frame: p − C = M·u + N·v (on the ellipse: u² + v² = 1, its parameter atan2(v, u)).</summary>
    public static (double U, double V) EllipseFrame(Ellipse e, Vec2 p)
    {
        var (m, n, d) = (e.M, e.N, p - e.C);
        var det = Vec2.Cross(m, n);
        return (Vec2.Cross(d, n) / det, Vec2.Cross(m, d) / det);
    }

    /// <summary>Whether parameter <paramref name="t"/> lies on an ellipse (an elliptical arc's sweep, ends included).</summary>
    public static bool OnEllipse(Ellipse e, double t) => e.Whole || AngleInArc(t, e.Start, e.End);

    /// <summary>
    /// Where the line through <paramref name="a"/> and <paramref name="b"/> meets an ellipse (the whole of it), exactly: each point, how far
    /// along a→b (0 at a, 1 at b) and its parameter on the ellipse.
    /// </summary>
    public static List<(Vec2 P, double S, double T)> LineEllipse(Vec2 a, Vec2 b, Ellipse e)
    {
        var o = new List<(Vec2, double, double)>();
        if (!(e.A > 1e-12) || !(Math.Abs(e.Ratio) > 1e-12)) return o;
        var (ua, va) = EllipseFrame(e, a);
        var (ub, vb) = EllipseFrame(e, b);
        var (du, dv) = (ub - ua, vb - va);
        var qa = du * du + dv * dv;
        if (qa < 1e-30) return o;
        var qb = 2 * (ua * du + va * dv);
        var qc = ua * ua + va * va - 1;
        var disc = qb * qb - 4 * qa * qc;
        if (disc < -1e-12) return o;
        var root = Math.Sqrt(Math.Max(0, disc));
        foreach (var s in disc <= 1e-12 ? new[] { -qb / (2 * qa) } : new[] { (-qb - root) / (2 * qa), (-qb + root) / (2 * qa) })
        {
            var t = Math.Atan2(va + s * dv, ua + s * du);
            o.Add((e.At(t), s, t));
        }
        return o;
    }

    public static List<Vec2> Intersect(Shape a, Shape b)
    {
        // An ellipse against straight pieces exactly (its chords for arcs and other ellipses, within a millimetre).
        if (a is Ellipse ea && b is not Ellipse) return IntersectEllipse(ea, b);
        if (b is Ellipse eb && a is not Ellipse) return IntersectEllipse(eb, a);
        var o = new List<Vec2>();
        foreach (var p in Prims(a)) foreach (var q in Prims(b)) foreach (var x in Intersect(p, q)) AddUnique(o, x);
        return o;
    }

    static List<Vec2> IntersectEllipse(Ellipse e, Shape other)
    {
        var o = new List<Vec2>();
        var chords = Prims(e);
        foreach (var q in Prims(other))
        {
            if (q is SegP s)
            {
                foreach (var (p, at, t) in LineEllipse(s.A, s.B, e))
                    if (at >= -1e-9 && at <= 1 + 1e-9 && OnEllipse(e, t)) AddUnique(o, p);
                continue;
            }
            foreach (var c in chords) foreach (var x in Intersect(c, q)) AddUnique(o, x);
        }
        return o;
    }

    /// <summary>Where a ray from <paramref name="origin"/> along <paramref name="dir"/> meets a shape, ahead of it, nearest first (t in units of <paramref name="dir"/>).</summary>
    public static List<(Vec2 Point, double T)> Ray(Vec2 origin, Vec2 dir, Shape s)
    {
        var len = dir.Length;
        if (len < 1e-15) return [];
        // An ellipse met exactly.
        if (s is Ellipse el)
            return [.. LineEllipse(origin, origin + dir, el).Where(h => h.S > 1e-9 && OnEllipse(el, h.T)).OrderBy(h => h.S).Select(h => (h.P, h.S))];
        var far = new SegP(origin, origin + dir * (1e6 / len));
        var hits = new List<(Vec2, double)>();
        foreach (var pr in Prims(s))
            foreach (var p in Intersect(far, pr))
            {
                var t = Vec2.Dot(p - origin, dir) / (len * len);
                if (t > 1e-9 && !hits.Any(h => Math.Abs(h.Item2 - t) < 1e-9)) hits.Add((p, t));
            }
        return hits.OrderBy(h => h.Item2).ToList();
    }

    // ------------------------------------------------------------ transforms

    public static Shape Map(Shape s, Func<Vec2, Vec2> f) => s switch
    {
        Line l => new Line(f(l.A), f(l.B)),
        // Its bulges kept: right under a move, a turn or a scale (a mirror turns them round, Mirror).
        Polyline p => p with { Pts = p.Pts.Select(f).ToList() },
        Spline e => new Spline(e.Pts.Select(f).ToList(), e.Closed),
        _ => s,
    };

    public static Shape Translate(Shape s, Vec2 d) => s switch
    {
        Circle c => c with { C = c.C + d },
        Arc a => a with { C = a.C + d },
        Ellipse e => e with { C = e.C + d },
        _ => Map(s, p => p + d),
    };

    public static Shape Rotate(Shape s, Vec2 c, double angle) => s switch
    {
        Circle ci => ci with { C = Rotate(ci.C, c, angle) },
        Arc a => new Arc(Rotate(a.C, c, angle), a.R, NormAngle(a.Start + angle), NormAngle(a.End + angle)),
        // Its parameters are measured from its own major axis, which turns with it.
        Ellipse e => e with { C = Rotate(e.C, c, angle), M = Rotate(e.M, new Vec2(0, 0), angle) },
        _ => Map(s, p => Rotate(p, c, angle)),
    };

    public static Shape Scale(Shape s, Vec2 c, double k) => s switch
    {
        Circle ci => new Circle(c + (ci.C - c) * k, ci.R * Math.Abs(k)),
        Arc a => new Arc(c + (a.C - c) * k, a.R * Math.Abs(k), a.Start, a.End),
        Ellipse e => e with { C = c + (e.C - c) * k, M = e.M * k },
        _ => Map(s, p => c + (p - c) * k),
    };

    /// <summary>Mirrored about the line through a and b; an arc keeps its points (its sweep runs the other way round, so its ends swap).</summary>
    public static Shape Mirror(Shape s, Vec2 a, Vec2 b)
    {
        var th = Math.Atan2(b.Y - a.Y, b.X - a.X);
        return s switch
        {
            Circle ci => ci with { C = Mirror(ci.C, a, b) },
            Arc ar => new Arc(Mirror(ar.C, a, b), ar.R, NormAngle(2 * th - ar.End), NormAngle(2 * th - ar.Start)),
            // The major axis taken the other way round keeps the minor one a quarter turn anticlockwise: t goes to π − t, so the
            // arc runs from π − end to π − start.
            Ellipse e => new Ellipse(Mirror(e.C, a, b), (Mirror(e.C + e.M, a, b) - Mirror(e.C, a, b)) * -1, e.Ratio,
                e.Whole ? 0 : NormAngle(Math.PI - e.End), e.Whole ? 0 : NormAngle(Math.PI - e.Start)),
            // A bent side bends the other way round.
            Polyline p => p with { Pts = p.Pts.Select(q => Mirror(q, a, b)).ToList(), Bulges = p.Bulges?.Select(x => -x).ToList() },
            _ => Map(s, p => Mirror(p, a, b)),
        };
    }

    // ------------------------------------------------------------ measures

    public static double Length(Shape s) => s switch
    {
        Line l => (l.B - l.A).Length,
        Polyline p => Enumerable.Range(0, p.SideCount).Sum(i => Bulge.Length(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], p.BulgeOf(i))),
        Circle c => 2 * Math.PI * c.R,
        Arc a => a.R * a.Sweep,
        Ellipse e => EllipseLength(e),
        Spline e => e.Points() is var pts ? Enumerable.Range(0, pts.Count - 1).Sum(i => (pts[i + 1] - pts[i]).Length) : 0,
        _ => 0,
    };

    /// <summary>An ellipse's (or elliptical arc's) length, by Gauss–Legendre on |P'(t)|.</summary>
    static double EllipseLength(Ellipse e)
    {
        var edge = new Lapin.Platform.EllipseEdge(e.C, e.M, e.Ratio, true);
        if (e.Whole) return edge.Length(e.At(0), e.At(0));
        return edge.Length(e.At(e.Start), e.At(e.End));
    }

    /// <summary>The area a closed shape encloses (null for an open one).</summary>
    public static double? Area(Shape s) => s switch
    {
        // The vertices' polygon and what each bent side adds to it, or takes from it (forum topic 344).
        Polyline { Closed: true } p => Math.Abs(Polygon2.SignedArea(p.Pts) + Enumerable.Range(0, p.SideCount).Sum(i => Bulge.Segment(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], p.BulgeOf(i)))),
        Circle c => Math.PI * c.R * c.R,
        Ellipse { Whole: true } e => Math.PI * e.A * e.B,
        Spline { Closed: true } e => Math.Abs(Polygon2.SignedArea(e.Points().SkipLast(1).ToList())),
        _ => null,
    };

    /// <summary>
    /// A shape as points along it, for drawing and for the solids made on it: arcs by the chord rule
    /// (<see cref="Chords"/>: no chord strays more than a millimetre), or every <paramref name="maxAngle"/> when one is given.
    /// </summary>
    public static List<List<Vec2>> Polylines(Shape s, double maxAngle = 0)
    {
        switch (s)
        {
            case Line l: return [[l.A, l.B]];
            case Polyline { HasArcs: true } bp:
            {
                var flat = bp.Flat();
                return [flat.Closed ? [.. flat.Pts, flat.Pts[0]] : flat.Pts.ToList()];
            }
            case Polyline p: return [p.Closed ? [.. p.Pts, p.Pts[0]] : p.Pts.ToList()];
            case Circle c:
            {
                var n = maxAngle > 0 ? Math.Max(24, (int)Math.Ceiling(2 * Math.PI / maxAngle)) : Chords.Circle(c.R);
                return [Enumerable.Range(0, n + 1).Select(i => c.C + new Vec2(Math.Cos(2 * Math.PI * i / n), Math.Sin(2 * Math.PI * i / n)) * c.R).ToList()];
            }
            case Arc a:
            {
                var n = maxAngle > 0 ? Math.Max(4, (int)Math.Ceiling(a.Sweep / maxAngle)) : Chords.Count(a.R, a.Sweep, 2);
                return [Enumerable.Range(0, n + 1).Select(i => a.At(a.Start + a.Sweep * i / n)).ToList()];
            }
            case Ellipse e: return [e.Points()];
            case Spline e: return [e.Points()];
        }
        return [];
    }
}
