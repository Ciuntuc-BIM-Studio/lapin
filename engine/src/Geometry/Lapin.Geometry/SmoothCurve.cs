namespace Lapin.Geometry;

/// <summary>
/// A smooth curve through points (decision 1104): the cubic spline that bends least between them, its curvature continuous at every
/// point, parametrised by the chords' lengths (so near points do not make it loop). An open one ends straight (no curvature at its
/// ends), a closed one comes back to its first point as smooth as anywhere else.
/// </summary>
public sealed class SmoothCurve
{
    readonly Vec2[] _p;
    /// <summary>The second derivative at each point: along a span it runs straight from one to the next.</summary>
    readonly Vec2[] _m;
    /// <summary>Each span's length of parameter: its chord's.</summary>
    readonly double[] _h;
    readonly bool _closed;

    /// <summary>How many spans there are: one between each two points, and the one back to the first when closed.</summary>
    public int Spans { get; }

    public SmoothCurve(IReadOnlyList<Vec2> points, bool closed)
    {
        _p = [.. points];
        var n = _p.Length;
        _closed = closed && n >= 3;
        Spans = Math.Max(0, _closed ? n : n - 1);
        _h = new double[Spans];
        for (var i = 0; i < Spans; i++) _h[i] = Math.Max((At(i + 1) - _p[i]).Length, 1e-9);
        _m = new Vec2[n];
        if (n >= 3) Solve();
    }

    Vec2 At(int i) => _p[i % _p.Length];

    /// <summary>The second derivatives: h₋·M₋ + 2(h₋ + h)·M + h·M₊ = 6·(slope after − slope before), cyclic when closed, M = 0 at open ends.</summary>
    void Solve()
    {
        var n = _p.Length;
        Vec2 Right(int i)
        {
            var (hb, ha) = (_h[(i - 1 + Spans) % Spans], _h[i]);
            return ((At(i + 1) - _p[i]) * (1 / ha) - (_p[i] - _p[(i - 1 + n) % n]) * (1 / hb)) * 6;
        }
        if (!_closed)
        {
            var k = n - 2;
            var (c, d) = (new double[k], new Vec2[k]);
            for (var i = 0; i < k; i++)
            {
                var (a, b, up) = (_h[i], 2 * (_h[i] + _h[i + 1]), _h[i + 1]);
                var w = b - (i > 0 ? a * c[i - 1] : 0);
                c[i] = up / w;
                d[i] = (Right(i + 1) - (i > 0 ? d[i - 1] * a : default)) * (1 / w);
            }
            for (var i = k - 1; i >= 0; i--) _m[i + 1] = d[i] - (i < k - 1 ? _m[i + 2] * c[i] : default);
            return;
        }
        // Cyclic: Sherman–Morrison over the same elimination.
        double A(int i) => _h[(i - 1 + n) % n];
        double B(int i) => 2 * (A(i) + _h[i]);
        var gamma = -B(0);
        var (alpha, beta) = (_h[n - 1], A(0));
        var (cp, x, z) = (new double[n], new Vec2[n], new double[n]);
        for (var i = 0; i < n; i++)
        {
            var b = i == 0 ? B(0) - gamma : i == n - 1 ? B(i) - alpha * beta / gamma : B(i);
            var w = b - (i > 0 ? A(i) * cp[i - 1] : 0);
            cp[i] = _h[i] / w;
            x[i] = (Right(i) - (i > 0 ? x[i - 1] * A(i) : default)) * (1 / w);
            var u = i == 0 ? gamma : i == n - 1 ? alpha : 0;
            z[i] = (u - (i > 0 ? z[i - 1] * A(i) : 0)) / w;
        }
        for (var i = n - 2; i >= 0; i--) { x[i] -= x[i + 1] * cp[i]; z[i] -= z[i + 1] * cp[i]; }
        var f = (x[0] + x[n - 1] * (beta / gamma)) * (1 / (1 + z[0] + z[n - 1] * beta / gamma));
        for (var i = 0; i < n; i++) _m[i] = x[i] - f * z[i];
    }

    /// <summary>The point at <paramref name="t"/>: span i runs from i to i + 1.</summary>
    public Vec2 Point(double t)
    {
        var (i, s) = Span(t);
        var (a, b, h) = (1 - s, s, _h[i]);
        return _p[i] * a + At(i + 1) * b + (M(i) * (a * a * a - a) + M(i + 1) * (b * b * b - b)) * (h * h / 6);
    }

    /// <summary>The way the curve runs at <paramref name="t"/> (per length of parameter).</summary>
    public Vec2 Tangent(double t)
    {
        var (i, s) = Span(t);
        var (a, b, h) = (1 - s, s, _h[i]);
        return (At(i + 1) - _p[i]) * (1 / h) + (M(i + 1) * (3 * b * b - 1) - M(i) * (3 * a * a - 1)) * (h / 6);
    }

    Vec2 M(int i) => _m[i % _m.Length];

    (int I, double S) Span(double t)
    {
        if (_closed) t = (t % Spans + Spans) % Spans;
        var i = Math.Clamp((int)Math.Floor(t), 0, Spans - 1);
        return (i, t - i);
    }

    /// <summary>In how many chords a span is laid, by the one rule: none strays more than a millimetre, none turns more than 15°.</summary>
    public int Pieces(int span)
    {
        var h = _h[span];
        var bend = Math.Max(M(span).Length, M(span + 1).Length);
        var bySag = Math.Sqrt(h * h * bend / (8 * Chords.Tolerance));
        var turn = 0.0;
        var last = Tangent(span);
        for (var k = 1; k <= 8; k++)
        {
            // The span's own end, not the next one's start.
            var next = Tangent(Math.Min(span + k / 8.0, span + 1 - 1e-9));
            turn += Math.Abs(Math.Atan2(Vec2.Cross(last, next), Vec2.Dot(last, next)));
            last = next;
        }
        return Math.Clamp((int)Math.Ceiling(Math.Max(bySag, turn / Chords.MaxStep) - 1e-9), 1, 256);
    }

    /// <summary>The curve in chords from its first point to its last (a closed one's first again at the end), with the parameter of each.</summary>
    public List<(Vec2 P, double T)> Walk()
    {
        var o = new List<(Vec2, double)>();
        if (_p.Length == 0) return o;
        o.Add((_p[0], 0));
        for (var i = 0; i < Spans; i++)
        {
            var n = Pieces(i);
            for (var k = 1; k < n; k++) { var t = i + (double)k / n; o.Add((Point(t), t)); }
            o.Add((At(i + 1), i + 1));
        }
        return o;
    }

    public List<Vec2> Points() => [.. Walk().Select(x => x.P)];
}
