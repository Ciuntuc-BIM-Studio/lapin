using Lapin.Geometry;

namespace Lapin.Ifc;

/// <summary>
/// A curved advanced face meshed on its surface by the chord rule (<see cref="Chords"/>), closing with its neighbours: its loops are
/// the points its edges were sampled at (each edge once, the same for both faces it bounds), mapped to the surface's two parameters
/// and triangulated there; no point is ever added on a loop, so the face beside meets it point for point. Then an inner edge is cut
/// in two, its new point on the surface itself, while its middle strays more than <see cref="Chords.Tolerance"/> from the surface
/// or the surface turns more than <see cref="Chords.MaxStep"/> along it (at least <see cref="Chords.MinStep"/>): the rule every
/// curve follows, on a surface. A loop going all round a cylinder or a cone (a band, or a cap at an apex or a pole) is cut open
/// along the surface first, its cut sampled by the rule and shared by both its sides.
/// </summary>
public sealed partial class IfcModel
{
    /// <summary>A surface by its two parameters: where a pair is, the pair of a point on it, its periods and its poles.</summary>
    abstract class Surface
    {
        /// <summary>The period of each parameter (0: none).</summary>
        public double PeriodU, PeriodV;
        /// <summary>Metres one unit of each parameter covers, about: so the parameters' plane is drawn near to scale.</summary>
        public double ScaleU = 1, ScaleV = 1;
        /// <summary>Its parameters go the other way round its normal (u × v points in).</summary>
        public bool Mirror;
        public abstract Vec3 At(double u, double v);
        /// <summary>The parameters of a point on it (or nearest it), <paramref name="near"/> those of a point just before on the same loop.</summary>
        public abstract (double U, double V) Param(Vec3 p, (double U, double V)? near);
        /// <summary>The v of a pole (where u has no meaning) on the side <paramref name="side"/> (+1, −1) of <paramref name="v0"/>, or null.</summary>
        public virtual double? Pole(int side, double v0) => null;
        /// <summary>The u of a pole where v has no meaning (a B-spline closed to a point at one of its u ends), or null.</summary>
        public virtual double? PoleU(int side, double u0) => null;

        /// <summary>The unit normal (u × v) at (u, v), or null where it has none (a pole).</summary>
        public Vec3? Normal(double u, double v)
        {
            double hu = 1e-6 / ScaleU, hv = 1e-6 / ScaleV;
            var su = At(u + hu, v) - At(u - hu, v);
            var sv = At(u, v + hv) - At(u, v - hv);
            var n = Vec3.Cross(su, sv);
            var l = n.Length;
            return l > 1e-6 * su.Length * sv.Length && l > 0 ? n * (1 / l) : null;
        }

        /// <summary>Whether u has no meaning at (u, v): a pole, an apex.</summary>
        public bool FreeU(double u, double v)
        {
            var h = 1e-5 / ScaleU;
            return (At(u + h, v) - At(u - h, v)).Length < 1e-9;
        }
    }

    /// <summary>A cylinder (slope 0) or a cone: its radius r0 + slope·v at height v along its axis, u the angle round it.</summary>
    sealed class Turned : Surface
    {
        readonly Xf _f; readonly double _r0, _slope;
        public Turned(Xf f, double r0, double slope, double scale) { (_f, _r0, _slope) = (f, r0, slope); PeriodU = 2 * Math.PI; ScaleU = Math.Max(scale, 1e-9); }
        public override Vec3 At(double u, double v) => _f.O + _f.Z * v + (_f.X * Math.Cos(u) + _f.Y * Math.Sin(u)) * (_r0 + _slope * v);
        public override (double U, double V) Param(Vec3 p, (double U, double V)? near)
        {
            var d = p - _f.O;
            return (Math.Atan2(Vec3.Dot(d, _f.Y), Vec3.Dot(d, _f.X)), Vec3.Dot(d, _f.Z));
        }
        public override double? Pole(int side, double v0)
        {
            if (Math.Abs(_slope) < 1e-12) return null;
            var apex = -_r0 / _slope;
            return (apex - v0) * side > 0 ? apex : null;
        }
    }

    /// <summary>A sphere (u round its axis, v its latitude) or a torus (v round its tube).</summary>
    sealed class Round : Surface
    {
        readonly Xf _f; readonly double _major, _minor; readonly bool _sphere;
        public Round(Xf f, double major, double minor, bool sphere)
        {
            (_f, _major, _minor, _sphere) = (f, major, minor, sphere);
            PeriodU = 2 * Math.PI;
            if (!sphere) PeriodV = 2 * Math.PI;
            ScaleU = sphere ? major : major + minor;
            ScaleV = minor;
        }
        public override Vec3 At(double u, double v)
        {
            var r = _sphere ? _major * Math.Cos(v) : _major + _minor * Math.Cos(v);
            return _f.O + (_f.X * Math.Cos(u) + _f.Y * Math.Sin(u)) * r + _f.Z * (_minor * Math.Sin(v));
        }
        public override (double U, double V) Param(Vec3 p, (double U, double V)? near)
        {
            var d = p - _f.O;
            var z = Vec3.Dot(d, _f.Z);
            var rho = (d - _f.Z * z).Length;
            return (Math.Atan2(Vec3.Dot(d, _f.Y), Vec3.Dot(d, _f.X)), _sphere ? Math.Atan2(z, rho) : Math.Atan2(z, rho - _major));
        }
        public override double? Pole(int side, double v0) => _sphere ? side * Math.PI / 2 : null;
    }

    /// <summary>A surface with its parameters swapped (so a pole or a wrap in v is handled as one in u).</summary>
    sealed class Swapped : Surface
    {
        readonly Surface _s;
        public Swapped(Surface s) { _s = s; (PeriodU, PeriodV, ScaleU, ScaleV, Mirror) = (s.PeriodV, s.PeriodU, s.ScaleV, s.ScaleU, !s.Mirror); }
        public override Vec3 At(double u, double v) => _s.At(v, u);
        public override (double U, double V) Param(Vec3 p, (double U, double V)? near)
        {
            var (a, b) = _s.Param(p, near is { } n ? (n.V, n.U) : null);
            return (b, a);
        }
        public override double? Pole(int side, double v0) => _s.PoleU(side, v0);
        public override double? PoleU(int side, double u0) => _s.Pole(side, u0);
    }

    /// <summary>A NURBS surface over its domain; a point's parameters found by Newton's method from the point before, else from a grid.</summary>
    sealed class Spline : Surface
    {
        readonly int _pu, _pv, _nu, _nv;
        readonly List<List<Vec3>> _rows;
        readonly double[] _U, _V;
        readonly List<List<double>>? _w;
        readonly double _u0, _u1, _v0, _v1;
        (double U, double V, Vec3 X)[]? _grid;

        Spline(int pu, int pv, List<List<Vec3>> rows, double[] U, double[] V, List<List<double>>? w)
        {
            (_pu, _pv, _rows, _U, _V, _w) = (pu, pv, rows, U, V, w);
            (_nu, _nv) = (rows.Count, rows[0].Count);
            (_u0, _u1, _v0, _v1) = (U[pu], U[_nu], V[pv], V[_nv]);
            bool Same(Vec3 a, Vec3 b) => (a - b).Length < 1e-7;
            bool closedU = true, closedV = true;
            for (var k = 0; k <= 4; k++)
            {
                double fu = _u0 + (_u1 - _u0) * k / 4, fv = _v0 + (_v1 - _v0) * k / 4;
                closedU &= Same(Eval(_u0, fv), Eval(_u1, fv));
                closedV &= Same(Eval(fu, _v0), Eval(fu, _v1));
            }
            if (closedU) PeriodU = _u1 - _u0;
            if (closedV) PeriodV = _v1 - _v0;
            double Length(bool alongU)
            {
                var (sum, n) = (0.0, 0);
                for (var k = 0; k <= 2; k++)
                {
                    double l = 0;
                    var prev = alongU ? Eval(_u0, _v0 + (_v1 - _v0) * k / 2) : Eval(_u0 + (_u1 - _u0) * k / 2, _v0);
                    for (var i = 1; i <= 16; i++)
                    {
                        var p = alongU ? Eval(_u0 + (_u1 - _u0) * i / 16, _v0 + (_v1 - _v0) * k / 2) : Eval(_u0 + (_u1 - _u0) * k / 2, _v0 + (_v1 - _v0) * i / 16);
                        l += (p - prev).Length; prev = p;
                    }
                    if (l > 1e-9) { sum += l; n++; }
                }
                return n > 0 ? sum / n : 1e-3;
            }
            ScaleU = Math.Max(1e-9, Length(true) / Math.Max(1e-12, _u1 - _u0));
            ScaleV = Math.Max(1e-9, Length(false) / Math.Max(1e-12, _v1 - _v0));
        }

        public static Spline? Of(IfcModel m, StepEntity s)
        {
            int pu = (int)Num(s[0]), pv = (int)Num(s[1]);
            var rows = s[2] is List<object?> l ? l.OfType<List<object?>>().Select(r => r.OfType<StepRef>().Select(x => m.Point(x)).ToList()).ToList() : [];
            if (pu < 1 || pv < 1 || rows.Count <= pu || rows[0].Count <= pv || rows.Any(r => r.Count != rows[0].Count)) return null;
            double[] U = KnotVector(s[9], s[7]), V = KnotVector(s[10], s[8]);
            var w = s.Type.StartsWith("IFCRATIONAL", StringComparison.Ordinal) && s[12] is List<object?> wl
                ? wl.OfType<List<object?>>().Select(r => r.Select(Num).ToList()).ToList() : null;
            if (U.Length != rows.Count + pu + 1 || V.Length != rows[0].Count + pv + 1) return null;
            if (w != null && (w.Count != rows.Count || w.Any(r => r.Count != rows[0].Count))) return null;
            if (!(U[rows.Count] > U[pu]) || !(V[rows[0].Count] > V[pv])) return null;
            return new Spline(pu, pv, rows, U, V, w);
        }

        Vec3 Eval(double u, double v)
        {
            var (fu, Nu) = Basis(_U, _pu, _nu, Math.Clamp(u, _u0, _u1));
            var (fv, Nv) = Basis(_V, _pv, _nv, Math.Clamp(v, _v0, _v1));
            Vec3 p = Vec3.Zero; double sw = 0;
            for (var a = 0; a <= _pu; a++)
                for (var b = 0; b <= _pv; b++)
                {
                    var wt = Nu[a] * Nv[b] * (_w?[fu + a][fv + b] ?? 1);
                    p += _rows[fu + a][fv + b] * wt; sw += wt;
                }
            return sw > 0 ? p * (1 / sw) : p;
        }

        double Wrap(double x, double lo, double period)
        {
            if (period <= 0) return x;
            x = lo + ((x - lo) % period + period) % period;
            return x;
        }

        public override Vec3 At(double u, double v) => Eval(Wrap(u, _u0, PeriodU), Wrap(v, _v0, PeriodV));

        public override (double U, double V) Param(Vec3 p, (double U, double V)? near)
        {
            (double U, double V, double D) best = (0, 0, double.MaxValue);
            if (near is { } n) best = Newton(p, n.U, n.V);
            if (best.D > 1e-6)
            {
                _grid ??= Grid();
                var g = _grid.MinBy(x => (x.X - p).Length);
                var r = Newton(p, g.U, g.V);
                if (r.D < best.D) best = r;
            }
            // A point on the domain's border (a seam, an edge the patch ends at) put on it exactly: near a pole the surface hardly
            // moves with u, so Newton's method alone may leave such a point anywhere along the pole's row.
            var (bu, bv, bd) = (best.U, best.V, double.MaxValue);
            foreach (var (atU, at) in new[] { (true, _u0), (true, _u1), (false, _v0), (false, _v1) })
            {
                if (Collapsed(atU, at)) continue;
                var r = Along(p, atU, at, atU ? best.V : best.U);
                if (r.D < bd) (bu, bv, bd) = r;
            }
            if (bd <= Math.Max(1e-7, best.D * 2)) return (bu, bv);
            return (best.U, best.V);
        }

        /// <summary>The nearest point to <paramref name="p"/> on the border u = <paramref name="at"/> (or v = at), from <paramref name="t"/> along it.</summary>
        (double U, double V, double D) Along(Vec3 p, bool atU, double at, double t)
        {
            double lo = atU ? _v0 : _u0, hi = atU ? _v1 : _u1, h = (hi - lo) * 1e-7;
            Vec3 S(double x) => atU ? Eval(at, x) : Eval(x, at);
            t = Math.Clamp(t, lo, hi);
            for (var it = 0; it < 40; it++)
            {
                var d = (S(t + h) - S(t - h)) * (1 / (2 * h));
                var dd = Vec3.Dot(d, d);
                if (!(dd > 0)) break;
                var step = Math.Clamp(Vec3.Dot(p - S(t), d) / dd, -(hi - lo) / 4, (hi - lo) / 4);
                var nt = Math.Clamp(t + step, lo, hi);
                if (Math.Abs(nt - t) < (hi - lo) * 1e-13) { t = nt; break; }
                t = nt;
            }
            return atU ? (at, t, (S(t) - p).Length) : (t, at, (S(t) - p).Length);
        }

        (double U, double V, Vec3 X)[] Grid()
        {
            int gu = Math.Clamp(_nu * 3, 8, 64), gv = Math.Clamp(_nv * 3, 8, 64);
            var o = new (double, double, Vec3)[(gu + 1) * (gv + 1)];
            for (var i = 0; i <= gu; i++)
                for (var j = 0; j <= gv; j++)
                {
                    double u = _u0 + (_u1 - _u0) * i / gu, v = _v0 + (_v1 - _v0) * j / gv;
                    o[i * (gv + 1) + j] = (u, v, Eval(u, v));
                }
            return o;
        }

        (double U, double V, double D) Newton(Vec3 p, double u, double v)
        {
            double hu = (_u1 - _u0) * 1e-7, hv = (_v1 - _v0) * 1e-7;
            u = PeriodU > 0 ? Wrap(u, _u0, PeriodU) : Math.Clamp(u, _u0, _u1);
            v = PeriodV > 0 ? Wrap(v, _v0, PeriodV) : Math.Clamp(v, _v0, _v1);
            for (var it = 0; it < 40; it++)
            {
                var s = Eval(u, v);
                var su = (Eval(u + hu, v) - Eval(u - hu, v)) * (1 / (2 * hu));
                var sv = (Eval(u, v + hv) - Eval(u, v - hv)) * (1 / (2 * hv));
                var r = p - s;
                double a = Vec3.Dot(su, su), b = Vec3.Dot(su, sv), c = Vec3.Dot(sv, sv), ru = Vec3.Dot(su, r), rv = Vec3.Dot(sv, r);
                var det = a * c - b * b;
                double du, dv;
                if (Math.Abs(det) > 1e-30 * Math.Max(1, a * c)) { du = (c * ru - b * rv) / det; dv = (a * rv - b * ru) / det; }
                else if (a > c && a > 0) { du = ru / a; dv = 0; }   // at a pole: along the parameter that still moves
                else if (c > 0) { du = 0; dv = rv / c; }
                else break;
                // No step longer than a quarter of the domain: Newton's method far from its root may jump about.
                du = Math.Clamp(du, -(_u1 - _u0) / 4, (_u1 - _u0) / 4);
                dv = Math.Clamp(dv, -(_v1 - _v0) / 4, (_v1 - _v0) / 4);
                var (nu, nv) = (u + du, v + dv);
                nu = PeriodU > 0 ? Wrap(nu, _u0, PeriodU) : Math.Clamp(nu, _u0, _u1);
                nv = PeriodV > 0 ? Wrap(nv, _v0, PeriodV) : Math.Clamp(nv, _v0, _v1);
                var moved = Math.Abs(nu - u) * ScaleU + Math.Abs(nv - v) * ScaleV;
                (u, v) = (nu, nv);
                if (moved < 1e-12) break;
            }
            return (u, v, (Eval(u, v) - p).Length);
        }

        bool Collapsed(bool atU, double at)
        {
            var first = atU ? Eval(at, _v0) : Eval(_u0, at);
            for (var k = 1; k <= 6; k++)
                if (((atU ? Eval(at, _v0 + (_v1 - _v0) * k / 6) : Eval(_u0 + (_u1 - _u0) * k / 6, at)) - first).Length > 1e-7) return false;
            return true;
        }

        public (double U0, double U1, double V0, double V1) Domain => (_u0, _u1, _v0, _v1);
        public bool CollapsedAt(bool atU, double at) => Collapsed(atU, at);

        public override double? Pole(int side, double v0) { var v = side > 0 ? _v1 : _v0; return PeriodV == 0 && Collapsed(false, v) ? v : null; }
        public override double? PoleU(int side, double u0) { var u = side > 0 ? _u1 : _u0; return PeriodU == 0 && Collapsed(true, u) ? u : null; }
        /// <summary>Whether it closes to a point only at a u end (so it is read swapped, its pole in v).</summary>
        public bool PolesInU => (PoleU(-1, 0) != null || PoleU(1, 0) != null) && Pole(-1, 0) == null && Pole(1, 0) == null;
    }

    readonly record struct Node(double U, double V, Vec3 X);

    /// <summary>
    /// A B-spline face bounded by its patch's own border (a leaf closed round a seam to a point at each end, a corner patch closing to
    /// a point): a grid over the patch, its lines through the border's own points (each edge's, so the faces beside meet it), the
    /// lines a collapsed or free side leaves open laid by the chord rule along the patch. Null when the loop leaves the border, or the
    /// two opposite sides' points do not line up (the general way then meshes it).
    /// </summary>
    static MeshBuilder? NaturalGrid(List<List<Vec3>> loops, Spline sp)
    {
        if (loops.Count != 1 || loops[0].Count < 3) return null;
        var (u0, u1, v0, v1) = sp.Domain;
        double eu = (u1 - u0) * 1e-7, ev = (v1 - v0) * 1e-7;
        var pts = new List<(double U, double V, Vec3 X)>();
        (double U, double V)? near = null;
        foreach (var p in loops[0]) { var q = sp.Param(p, near); near = q; pts.Add((q.U, q.V, p)); }
        bool cU0 = sp.CollapsedAt(true, u0), cU1 = sp.CollapsedAt(true, u1), cV0 = sp.CollapsedAt(false, v0), cV1 = sp.CollapsedAt(false, v1);
        var colU0 = new List<double>(); var colU1 = new List<double>(); var rowV0 = new List<double>(); var rowV1 = new List<double>();
        var poles = new List<Vec3>();
        foreach (var (u, v, x) in pts)
        {
            bool onU0 = Math.Abs(u - u0) < eu, onU1 = Math.Abs(u - u1) < eu, onV0 = Math.Abs(v - v0) < ev, onV1 = Math.Abs(v - v1) < ev;
            if (!(onU0 || onU1 || onV0 || onV1)) return null;
            if (onV0 && cV0 || onV1 && cV1 || onU0 && cU0 || onU1 && cU1) { poles.Add(x); continue; }
            if (onU0) colU0.Add(v);
            if (onU1) colU1.Add(v);
            if (onV0) rowV0.Add(u);
            if (onV1) rowV1.Add(u);
        }
        static List<double>? Lines(List<double> a, List<double> b, bool ca, bool cb, double lo, double hi, double eps)
        {
            static List<double> Clean(IEnumerable<double> x, double lo, double hi, double eps)
            {
                var o = new List<double>();
                foreach (var t in x.Append(lo).Append(hi).OrderBy(t => t)) if (o.Count == 0 || t - o[^1] > eps) o.Add(t);
                return o;
            }
            if (ca && cb) return null;
            var la = Clean(a, lo, hi, eps); var lb = Clean(b, lo, hi, eps);
            if (ca) return lb;
            if (cb) return la;
            if (la.Count != lb.Count || la.Zip(lb).Any(z => Math.Abs(z.First - z.Second) > eps * 100)) return null;
            return la;
        }
        // A patch closed round on itself has one seam for both its sides: its points are both sides' lines.
        if (sp.PeriodU > 0) { colU0.AddRange(colU1); colU1 = [.. colU0]; }
        if (sp.PeriodV > 0) { rowV0.AddRange(rowV1); rowV1 = [.. rowV0]; }
        var vs = Lines(colU0, colU1, cU0, cU1, v0, v1, ev);
        if (vs == null) return null;
        List<double>? us;
        if (cV0 && cV1)
        {
            // Both rows collapse: the lines across laid by the chord rule along the widest row.
            us = null;
            var most = -1;
            foreach (var v in vs)
            {
                var ts = Chords.Along(u => sp.At(u, v), u0, u1, 64, 2);
                if (ts.Count > most) { most = ts.Count; us = ts; }
            }
        }
        else us = Lines(rowV0, rowV1, cV0, cV1, u0, u1, eu);
        if (us == null || us.Count < 2 || vs.Count < 2) return null;
        // A seam is this face's own edge on both its sides: lines across it may be added, so the lines along the patch are laid
        // by the chord rule along its most bent line too, not only where the seam's edge bends.
        static List<double> Merge(List<double> a, List<double> b, double eps)
        {
            var o = new List<double>();
            foreach (var t in a.Concat(b).OrderBy(t => t)) if (o.Count == 0 || t - o[^1] > eps) o.Add(t);
            return o;
        }
        if (sp.PeriodU > 0)
        {
            List<double>? most = null;
            foreach (var u in us) { var ts = Chords.Along(v => sp.At(u, v), v0, v1, 64, 2); if (most == null || ts.Count > most.Count) most = ts; }
            vs = Merge(vs, most!, ev * 1e4);
        }
        if (sp.PeriodV > 0)
        {
            List<double>? most = null;
            foreach (var v in vs) { var ts = Chords.Along(u => sp.At(u, v), u0, u1, 64, 2); if (most == null || ts.Count > most.Count) most = ts; }
            us = Merge(us, most!, eu * 1e4);
        }
        // Every border point must be a grid node (else a point of an edge would be missed).
        var m = new MeshBuilder();
        var grid = new int[us.Count, vs.Count];
        // Each collapsed side's point: the loop's own point there (an edge's vertex), else the patch's.
        Vec3 PoleAt(double u, double v) { var at = sp.At(u, v); return poles.Count > 0 ? poles.MinBy(p => (p - at).Length) : at; }
        Vec3 Given(int i, int j)
        {
            var (u, v) = (us[i], vs[j]);
            if (j == 0 && cV0 || j == vs.Count - 1 && cV1 || i == 0 && cU0 || i == us.Count - 1 && cU1) return PoleAt(u, v);
            var onBorder = i == 0 || j == 0 || i == us.Count - 1 || j == vs.Count - 1;
            if (onBorder)
            {
                var best = pts.MinBy(q => Math.Abs(q.U - u) / (u1 - u0) + Math.Abs(q.V - v) / (v1 - v0));
                if (Math.Abs(best.U - u) < eu * 100 && Math.Abs(best.V - v) < ev * 100) return best.X;
            }
            return sp.At(u, v);
        }
        for (var i = 0; i < us.Count; i++) for (var j = 0; j < vs.Count; j++) grid[i, j] = m.Add(Given(i, j));
        for (var i = 0; i + 1 < us.Count; i++)
            for (var j = 0; j + 1 < vs.Count; j++)
            {
                var (a, b, c, d) = (grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]);
                foreach (var (x, y, z) in new[] { (a, b, c), (a, c, d) })
                    if ((m.V[x] - m.V[y]).Length > 1e-12 && (m.V[y] - m.V[z]).Length > 1e-12 && (m.V[z] - m.V[x]).Length > 1e-12) m.T.Add((x, y, z));
            }
        return m;
    }

    static double Near(double a, double prev, double period)
    {
        if (period <= 0) return a;
        return a + period * Math.Round((prev - a) / period);
    }

    /// <summary>
    /// A loop's points by the surface's parameters, each carried on from the one before; its turns round each period. A pole (where u
    /// means nothing) comes twice, with the u of the point before and of the one after: on a closed surface the loop may cross over
    /// to the seam's other side there, which its way round tells (<paramref name="ccw"/>: it goes counter-clockwise in the parameters'
    /// plane, so along a pole above it goes towards −u, along one below towards +u; a loop back down the same seam has gone a whole
    /// period across).
    /// </summary>
    static List<Node>? ParamLoop(List<Vec3> loop, Surface s, bool ccw, out int turnsU, out int turnsV)
    {
        turnsU = turnsV = 0;
        var n = loop.Count;
        if (n < 2) return null;
        var raw = new (double U, double V)[n];
        (double U, double V)? near = null;
        for (var i = 0; i < n; i++) { raw[i] = s.Param(loop[i], near); near = raw[i]; }
        var free = raw.Select(q => s.FreeU(q.U, q.V)).ToArray();
        var start = Array.FindIndex(free, f => !f);
        if (start < 0) return null;
        var pts = Enumerable.Range(0, n).Select(i => (P: loop[(i + start) % n], Q: raw[(i + start) % n], Free: free[(i + start) % n])).ToList();
        double vmid;
        {
            var vs = pts.Select(x => x.Q.V).ToList();
            vmid = (vs.Min() + vs.Max()) / 2;
        }
        var P = s.PeriodU;
        // Across a pole: the u after it, on the side its way round says.
        double Across(double rawU, double before, double vPole)
        {
            if (P <= 0) return rawU;
            var up = vPole >= vmid;
            var forward = up != ccw; // towards +u
            var a = Near(rawU, before, P);
            if (forward) { while (a <= before + 1e-9) a += P; while (a > before + P + 1e-9) a -= P; }
            else { while (a >= before - 1e-9) a -= P; while (a < before - P - 1e-9) a += P; }
            return a;
        }
        var u = new double[n]; var v = new double[n];
        (u[0], v[0]) = pts[0].Q;
        double lu = u[0], lv = v[0];
        double? pole = null;
        for (var i = 1; i < n; i++)
        {
            v[i] = lv = Near(pts[i].Q.V, lv, s.PeriodV);
            if (pts[i].Free) { u[i] = double.NaN; pole ??= v[i]; continue; }
            u[i] = lu = pole is { } vp ? Across(pts[i].Q.U, lu, vp) : Near(pts[i].Q.U, lu, P);
            pole = null;
        }
        var close = pole is { } vEnd ? Across(u[0], lu, vEnd) : P > 0 ? Near(u[0], lu, P) : u[0];
        if (P > 0) turnsU = (int)Math.Round((close - u[0]) / P);
        if (s.PeriodV > 0) turnsV = (int)Math.Round((Near(v[0], lv, s.PeriodV) - v[0]) / s.PeriodV);
        var o = new List<Node>(n + 4);
        for (var i = 0; i < n; i++)
        {
            if (!pts[i].Free) { o.Add(new Node(u[i], v[i], pts[i].P)); continue; }
            var before = u[LastKnown(u, i)];
            var j = i + 1;
            while (j < n && double.IsNaN(u[j])) j++;
            var after = j < n ? u[j] : close;
            o.Add(new Node(before, v[i], pts[i].P));
            if (Math.Abs(after - before) <= 1e-12) continue;
            // The pole's row between, cut as a ring just off it would be (one point on the surface, apart only in the parameters'
            // plane), so no triangle reaches across the row from one end of it.
            var vNear = v[i] + (vmid - v[i]) * 1e-3;
            var ts = Chords.Along(t => s.At(before + (after - before) * t, vNear), 0, 1, 32, 2);
            foreach (var t in ts.Skip(1).Take(ts.Count - 2)) o.Add(new Node(before + (after - before) * t, v[i], pts[i].P));
            o.Add(new Node(after, v[i], pts[i].P));
        }
        return o;
    }

    static int LastKnown(double[] u, int i) { var k = i - 1; while (k > 0 && double.IsNaN(u[k])) k--; return k; }

    /// <summary>Whether a loop in the parameters' plane crosses itself (a point mapped to the wrong place would make it).</summary>
    static bool Simple(List<Node> l, Surface s)
    {
        var n = l.Count;
        if (n > 3000) return true;
        Vec2 P(int i) => new(l[i % n].U * s.ScaleU, l[i % n].V * s.ScaleV);
        static double Cross(Vec2 o, Vec2 a, Vec2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        for (var i = 0; i < n; i++)
        {
            Vec2 a = P(i), b = P(i + 1);
            for (var j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;
                Vec2 c = P(j), d = P(j + 1);
                double d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
                if ((d1 > 0 && d2 < 0 || d1 < 0 && d2 > 0) && (d3 > 0 && d4 < 0 || d3 < 0 && d4 > 0)) return false;
            }
        }
        return true;
    }

    static double Area(List<Node> l, Surface s)
    {
        double a = 0;
        for (var i = 0; i < l.Count; i++)
        {
            var (p, q) = (l[i], l[(i + 1) % l.Count]);
            a += p.U * s.ScaleU * q.V * s.ScaleV - q.U * s.ScaleU * p.V * s.ScaleV;
        }
        return a / 2;
    }

    /// <summary>The points inside a straight line of the parameters' plane from <paramref name="a"/> to <paramref name="b"/>, by the chord rule on the surface.</summary>
    static List<Node> Cut(Node a, Node b, Surface s)
    {
        Vec3 At(double t) => s.At(a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t);
        var ts = Chords.Along(At, 0, 1, 32);
        return [.. ts.Skip(1).Take(ts.Count - 2).Select(t => new Node(a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t, At(t)))];
    }

    /// <summary>
    /// A face on <paramref name="s"/> from its loops (each its edges' points, the face's own way round), facing the surface's normal; null
    /// when its loops do not map onto the surface plainly (left to the older ways).
    /// </summary>
    static MeshBuilder? Mapped(List<List<Vec3>> loops, Surface s, bool sameSense, bool swapped = false)
    {
        if (loops.Count == 0) return null;
        var mapped = new List<(List<Node> L, int Ku, int Kv)>();
        var faceUp = sameSense != s.Mirror; // the face's region lies left of its loops in the parameters' plane
        for (var li = 0; li < loops.Count; li++)
        {
            var l = loops[li];
            if (l.Count < 2) continue;
            // The outer loop goes round counter-clockwise when the face faces the surface's way, a hole the other way.
            var pl = ParamLoop(l, s, (li == 0) == faceUp, out var ku, out var kv);
            if (pl == null) return null;
            mapped.Add((pl, ku, kv));
        }
        if (mapped.Count == 0) return null;
        // The loops must lie on the surface (a wrong unit or a surface read wrongly would map them anywhere).
        var reach = loops.SelectMany(l => l).Aggregate((Min: new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), Max: new Vec3(double.MinValue, double.MinValue, double.MinValue)),
            (b, p) => (new Vec3(Math.Min(b.Min.X, p.X), Math.Min(b.Min.Y, p.Y), Math.Min(b.Min.Z, p.Z)), new Vec3(Math.Max(b.Max.X, p.X), Math.Max(b.Max.Y, p.Y), Math.Max(b.Max.Z, p.Z))));
        var size = (reach.Max - reach.Min).Length;
        var off = Math.Max(1e-5, 1e-4 * size);
        foreach (var (l, _, _) in mapped)
            foreach (var p in l)
                if ((s.At(p.U, p.V) - p.X).Length > off) return null;
        if (mapped.Any(m => m.Kv != 0))
        {
            if (swapped || mapped.Any(m => m.Ku != 0)) return null;
            return Mapped(loops, new Swapped(s), sameSense, true);
        }
        var wraps = mapped.Where(m => m.Ku != 0).ToList();
        var rest = mapped.Where(m => m.Ku == 0).Select(m => m.L).ToList();
        List<Node> outer;
        if (wraps.Count == 0)
        {
            outer = rest.MaxBy(l => Math.Abs(Area(l, s)))!;
            rest.Remove(outer);
            // On a closed surface a loop's way round tells which side is the face: the other side would be the rest of the surface.
            if ((s.PeriodU > 0 || s.PeriodV > 0) && Area(outer, s) > 0 != faceUp) return null;
        }
        else if (wraps.Count == 2 && Math.Abs(wraps[0].Ku) == 1 && Math.Abs(wraps[1].Ku) == 1)
        {
            // A band: the two loops joined by a cut along the surface, the cut's points the same on both its sides.
            var (A, ka) = (wraps[0].L, wraps[0].Ku);
            var B = wraps[1].L;
            if (wraps[1].Ku == ka) { B = [.. B]; B.Reverse(); }
            var P = s.PeriodU;
            var a0 = A[0];
            var a0s = a0 with { U = a0.U + ka * P };
            double Off(double x) => x - P * Math.Round(x / P);
            var j = Enumerable.Range(0, B.Count).MinBy(i => Math.Abs(Off(B[i].U - a0s.U)));
            var seq = new List<Node>(B.Count);
            var lu = a0s.U + Off(B[j].U - a0s.U);
            for (var k = 0; k < B.Count; k++)
            {
                var b = B[(j + k) % B.Count];
                lu = k == 0 ? lu : Near(b.U, lu, P);
                seq.Add(b with { U = lu });
            }
            var bEnd = seq[0] with { U = seq[0].U - ka * P };
            var cut = Cut(bEnd, a0, s);
            outer = [.. A, a0s, .. cut.AsEnumerable().Reverse().Select(c => c with { U = c.U + ka * P }), .. seq, bEnd, .. cut];
        }
        else if (wraps.Count == 1 && Math.Abs(wraps[0].Ku) == 1)
        {
            // A cap: the loop closed at the apex or pole on the face's side, along a cut down to it.
            var (A, ka) = (wraps[0].L, wraps[0].Ku);
            var side = (ka > 0) == faceUp ? 1 : -1;
            if (s.Pole(side, A.Average(x => x.V)) is not { } vp) return null;
            var P = s.PeriodU;
            var a0 = A[0];
            var a0s = a0 with { U = a0.U + ka * P };
            var top = new Node(a0.U, vp, s.At(a0.U, vp));
            var down = Cut(a0, top, s);
            const int n = 24; // the pole's points are one point on the surface: only the parameters' plane sees them apart
            var pole = Enumerable.Range(0, n + 1).Select(k => { var uu = a0s.U - ka * P * k / n; return new Node(uu, vp, s.At(uu, vp)); }).ToList();
            outer = [.. A, a0s, .. down.Select(c => c with { U = c.U + ka * P }), .. pole, .. down.AsEnumerable().Reverse()];
        }
        else return null;
        // Holes carried round by whole periods to lie inside the outer loop's span.
        if (s.PeriodU > 0)
        {
            var mid = (outer.Min(x => x.U) + outer.Max(x => x.U)) / 2;
            rest = [.. rest.Select(h => { var c = h.Average(x => x.U); var sh = s.PeriodU * Math.Round((mid - c) / s.PeriodU); return sh == 0 ? h : [.. h.Select(x => x with { U = x.U + sh })]; })];
        }

        if (!Simple(outer, s) || rest.Any(h => !Simple(h, s))) return null;
        var (kx, ky) = Steps(s, outer);
        var r = new Refiner(s, kx, ky);
        var outerIdx = outer.Select(x => r.Add(x.U, x.V, x.X)).ToArray();
        var holes = rest.Where(h => h.Count >= 3).Select(h => h.Select(x => r.Add(x.U, x.V, x.X)).ToArray()).ToArray();
        var flat = r.Flat();
        var tris = Triangulator.Face(flat, outerIdx, holes, new Vec3(0, 0, 1));
        if (tris.Count == 0) return null;
        r.Start(tris);
        r.Run();
        var m = new MeshBuilder();
        foreach (var x in r.X) m.Add(x);
        foreach (var (a, b, c) in r.T)
        {
            if ((r.X[a] - r.X[b]).Length < 1e-12 || (r.X[b] - r.X[c]).Length < 1e-12 || (r.X[c] - r.X[a]).Length < 1e-12) continue;
            m.T.Add(s.Mirror ? (a, c, b) : (a, b, c));
        }
        return m;
    }

    /// <summary>
    /// How many of the chord rule's steps one unit of each parameter takes at most over the face (sampled over its span), so the face
    /// is triangulated in a plane where a step is as long one way as the other: a cylinder's rulings stay whole, its turn is cut.
    /// A way the surface does not turn counts by its length, the face's size one step.
    /// </summary>
    static (double X, double Y) Steps(Surface s, List<Node> outer)
    {
        double u0 = outer.Min(x => x.U), u1 = outer.Max(x => x.U), v0 = outer.Min(x => x.V), v1 = outer.Max(x => x.V);
        double du = Math.Max(u1 - u0, 1e-9), dv = Math.Max(v1 - v0, 1e-9);
        var size = Math.Max(1e-9, (s.At(u0, v0) - s.At(u1, v1)).Length + (s.At(u0, v1) - s.At(u1, v0)).Length);
        const int n = 8;
        double ku = 0, kv = 0, mu = 0, mv = 0;
        for (var i = 0; i <= n; i++)
            for (var j = 0; j <= n; j++)
            {
                double u = u0 + du * i / n, v = v0 + dv * j / n, hu = du / n / 4, hv = dv / n / 4;
                var p = s.At(u, v);
                foreach (var (q, r, h, alongU) in new[] { (s.At(u + hu, v), s.At(u + 2 * hu, v), hu, true), (s.At(u, v + hv), s.At(u, v + 2 * hv), hv, false) })
                {
                    Vec3 a = q - p, b = r - q;
                    double la = a.Length, lb = b.Length;
                    if (la < 1e-15 || lb < 1e-15) continue;
                    var turn = Math.Acos(Math.Clamp(Vec3.Dot(a, b) / (la * lb), -1, 1));
                    var steps = turn > 1e-12 ? turn / Chords.Step((la + lb) / 2 / turn) / h : 0;
                    if (alongU) { ku = Math.Max(ku, steps); mu = Math.Max(mu, la / h); }
                    else { kv = Math.Max(kv, steps); mv = Math.Max(mv, la / h); }
                }
            }
        return (Math.Max(ku, Math.Max(mu, 1e-12) / size), Math.Max(kv, Math.Max(mv, 1e-12) / size));
    }

    /// <summary>
    /// A triangulation of a face in its surface's parameters, refined by the chord rule: an inner edge cut in two at its middle (put on
    /// the surface) while it strays or turns too much, a triangle of three loop edges given its centre the same way, kept Delaunay in
    /// the parameters' plane between rounds. Edges on the loops are never cut.
    /// </summary>
    sealed class Refiner(Surface s, double kx, double ky)
    {
        public readonly List<double> U = [], V = [];
        public readonly List<Vec3> X = [];
        /// <summary>Whether a point is a pole (its u means nothing: a piece from it runs at the other end's u).</summary>
        readonly List<bool> _pole = [];
        readonly List<Vec2> _p = [];
        public readonly List<(int A, int B, int C)> T = [];
        readonly Dictionary<long, (int T1, int T2)> _e = [];
        /// <summary>The most triangles one face may come to (far past any real face, short of stalling the import).</summary>
        const int MaxTriangles = 200_000;

        public int Add(double u, double v, Vec3 x)
        {
            U.Add(u); V.Add(v); X.Add(x); _pole.Add(s.FreeU(u, v)); _p.Add(new Vec2(u * kx, v * ky));
            return X.Count - 1;
        }

        public List<Vec3> Flat() => [.. _p.Select(p => new Vec3(p.X, p.Y, 0))];

        public void Start(List<(int A, int B, int C)> tris)
        {
            foreach (var t in tris)
            {
                // Wound counter-clockwise in the parameters' plane (the triangulator's way about +z).
                T.Add(Orient(t.A, t.B, t.C) >= 0 ? t : (t.A, t.C, t.B));
                Link(T.Count - 1);
            }
            foreach (var (k, e) in _e)
                if (e.T2 < 0)
                {
                    int a = (int)(k >> 32), b = (int)(k & 0xffffffff);
                    _loop.Add(Key3(a, b));
                    if (!_pole[a]) _onLoop.Add(a);
                    if (!_pole[b]) _onLoop.Add(b);
                }
        }



        /// <summary>The loops' pieces in space: a piece inside the face lying on one of them (from a loop's point to a pole, which is one
        /// point however many copies the parameters' plane holds) is never cut, or the loop would get a point its neighbour lacks.</summary>
        readonly HashSet<((long, long, long), (long, long, long))> _loop = [];
        readonly HashSet<int> _onLoop = [];
        (long, long, long) K3(int i) => ((long)Math.Round(X[i].X * 1e7), (long)Math.Round(X[i].Y * 1e7), (long)Math.Round(X[i].Z * 1e7));
        ((long, long, long), (long, long, long)) Key3(int a, int b) { var (p, q) = (K3(a), K3(b)); return p.CompareTo(q) < 0 ? (p, q) : (q, p); }

        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        void Link(int t) { var (a, b, c) = T[t]; Link(a, b, t); Link(b, c, t); Link(c, a, t); }
        void Link(int a, int b, int t) { var k = Key(a, b); _e[k] = _e.TryGetValue(k, out var e) && e.T1 != t ? (e.T1, t) : (t, -1); }
        void Unlink(int t)
        {
            var (a, b, c) = T[t];
            foreach (var k in new[] { Key(a, b), Key(b, c), Key(c, a) })
            {
                if (!_e.TryGetValue(k, out var e)) continue;
                if (e.T1 == t) e = (e.T2, -1); else if (e.T2 == t) e = (e.T1, -1); else continue;
                if (e.T1 < 0) _e.Remove(k); else _e[k] = e;
            }
        }

        double Orient(int a, int b, int c) { var (p, q, r) = (_p[a], _p[b], _p[c]); return (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); }

        static bool Has(in (int A, int B, int C) t, int a, int b) => (t.A == a && t.B == b) || (t.B == a && t.C == b) || (t.C == a && t.A == b);
        static int Third(in (int A, int B, int C) t, int a, int b) => t.A != a && t.A != b ? t.A : t.B != a && t.B != b ? t.B : t.C;

        /// <summary>The edge a–b's two triangles as (a, b, c) and (b, a, d), or false when it has one.</summary>
        bool Pair(int a, int b, out int t1, out int t2, out int c, out int d)
        {
            t1 = t2 = c = d = -1;
            if (!_e.TryGetValue(Key(a, b), out var e) || e.T2 < 0) return false;
            (t1, t2) = Has(T[e.T1], a, b) ? (e.T1, e.T2) : (e.T2, e.T1);
            if (!Has(T[t1], a, b) || !Has(T[t2], b, a)) return false;
            c = Third(T[t1], a, b); d = Third(T[t2], a, b);
            return true;
        }

        bool InCircle(int a, int b, int c, int d)
        {
            var (pa, pb, pc, pd) = (_p[a], _p[b], _p[c], _p[d]);
            double adx = pa.X - pd.X, ady = pa.Y - pd.Y, bdx = pb.X - pd.X, bdy = pb.Y - pd.Y, cdx = pc.X - pd.X, cdy = pc.Y - pd.Y;
            var det = (adx * adx + ady * ady) * (bdx * cdy - cdx * bdy) - (bdx * bdx + bdy * bdy) * (adx * cdy - cdx * ady) + (cdx * cdx + cdy * cdy) * (adx * bdy - bdx * ady);
            var scale = (adx * adx + ady * ady + bdx * bdx + bdy * bdy + cdx * cdx + cdy * cdy);
            return det > 1e-12 * scale * scale;
        }

        /// <summary>Edges flipped till every inner one is Delaunay in the parameters' plane (Lawson).</summary>
        void Delaunay()
        {
            var stack = new Stack<long>(_e.Where(kv => kv.Value.T2 >= 0).Select(kv => kv.Key));
            var budget = 20 * (_e.Count + 16);
            while (stack.Count > 0 && budget-- > 0)
            {
                var k = stack.Pop();
                int a = (int)(k >> 32), b = (int)(k & 0xffffffff);
                if (!Pair(a, b, out var t1, out var t2, out var c, out var d)) continue;
                if (!InCircle(a, b, c, d)) continue;
                if (Orient(c, a, d) <= 0 || Orient(d, b, c) <= 0) continue;
                Unlink(t1); Unlink(t2);
                T[t1] = (c, a, d); T[t2] = (d, b, c);
                Link(t1); Link(t2);
                stack.Push(Key(a, c)); stack.Push(Key(c, b)); stack.Push(Key(b, d)); stack.Push(Key(d, a));
            }
        }

        /// <summary>How far <paramref name="p"/> lies from the triangle a b c (Ericson's closest point).</summary>
        static double ToTriangle(Vec3 p, Vec3 a, Vec3 b, Vec3 c)
        {
            Vec3 ab = b - a, ac = c - a, ap = p - a;
            double d1 = Vec3.Dot(ab, ap), d2 = Vec3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return ap.Length;
            var bp = p - b; double d3 = Vec3.Dot(ab, bp), d4 = Vec3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return bp.Length;
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return (p - (a + ab * (d1 / (d1 - d3)))).Length;
            var cp = p - c; double d5 = Vec3.Dot(ab, cp), d6 = Vec3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return cp.Length;
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return (p - (a + ac * (d2 / (d2 - d6)))).Length;
            var va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return (p - (b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6))))).Length;
            var den = 1 / (va + vb + vc);
            return (p - (a + ab * (vb * den) + ac * (vc * den))).Length;
        }

        /// <summary>How far <paramref name="m"/> lies off the line through a and b.</summary>
        static double OffLine(Vec3 a, Vec3 b, Vec3 m)
        {
            var d = b - a;
            var l2 = Vec3.Dot(d, d);
            var t = l2 > 0 ? Vec3.Dot(m - a, d) / l2 : 0;
            return (m - (a + d * t)).Length;
        }

        /// <summary>
        /// Whether a piece <paramref name="length"/> long whose surface strays <paramref name="sag"/> from it breaks the chord rule: it
        /// strays more than <see cref="Chords.Tolerance"/>, or turns more than <see cref="Chords.MaxStep"/>, the turn an arc that strays
        /// as much over as long would make (4·atan(2·sag/length)), no surface normal needed (a pole has none).
        /// </summary>
        static bool Breaks(double sag, double length, double normalTurn = 0)
        {
            if (!(length > 0)) return false;
            var turn = Math.Max(normalTurn, 4 * Math.Atan(2 * sag / length));
            return turn > Chords.MaxStep * (1 + 1e-6) || (sag > Chords.Tolerance && turn > Chords.MinStep);
        }

        readonly Dictionary<int, Vec3?> _normals = [];
        Vec3? Normal(int i)
        {
            if (_pole[i]) return null;
            if (!_normals.TryGetValue(i, out var n)) _normals[i] = n = s.Normal(U[i], V[i]);
            return n;
        }

        /// <summary>How far the surface's normal turns from a to b (0 at a pole, which has none: there its sag tells).</summary>
        double Turn(int a, int b) => Normal(a) is { } x && Normal(b) is { } y ? Math.Acos(Math.Clamp(Vec3.Dot(x, y), -1, 1)) : 0;

        /// <summary>No piece shorter than this is cut (10 µm: ten times the weld that joins the faces, so no point lands on another).</summary>
        const double MinPiece = 1e-5;

        (double U, double V) Mid(int a, int b) { var (ua, ub) = Us(a, b); return ((ua + ub) / 2, (V[a] + V[b]) / 2); }

        /// <summary>
        /// A piece's ends' u: a pole's u means nothing, so a piece from it runs down the other end's meridian; but not when that end is
        /// on a loop, which may come down that very meridian to the pole (the piece would be cut on the loop, folding the face over it):
        /// then the piece runs straight in the parameters' plane, inside the face.
        /// </summary>
        (double A, double B) Us(int a, int b) =>
            _pole[a] && !_pole[b] && !_onLoop.Contains(b) ? (U[b], U[b]) : _pole[b] && !_pole[a] && !_onLoop.Contains(a) ? (U[a], U[a]) : (U[a], U[b]);

        /// <summary>How far the surface strays from the piece a–b: the most of a quarter, the middle and three quarters along it (a rational patch's parameter may run unevenly, its middle near one end).</summary>
        double Sag(int a, int b)
        {
            var (ua, ub) = Us(a, b);
            var most = 0.0;
            foreach (var t in Quarters)
                most = Math.Max(most, OffLine(X[a], X[b], s.At(ua + (ub - ua) * t, V[a] + (V[b] - V[a]) * t)));
            return most;
        }

        static readonly double[] Quarters = [0.25, 0.5, 0.75];

        (double U, double V) Centre(int a, int b, int c)
        {
            var (su, k) = (0.0, 0);
            foreach (var i in new[] { a, b, c }) if (!_pole[i]) { su += U[i]; k++; }
            return (k > 0 ? su / k : (U[a] + U[b] + U[c]) / 3, (V[a] + V[b] + V[c]) / 3);
        }

        public void Run()
        {
            for (var round = 0; round < 64 && T.Count < MaxTriangles; round++)
            {
                Delaunay();
                var edges = new List<(int A, int B, double L)>();
                foreach (var (k, e) in _e)
                {
                    if (e.T2 < 0) continue;
                    int a = (int)(k >> 32), b = (int)(k & 0xffffffff);
                    var len = (X[a] - X[b]).Length;
                    if (len < MinPiece || _loop.Contains(Key3(a, b))) continue;
                    if (Breaks(Sag(a, b), len, Turn(a, b))) edges.Add((a, b, len));
                }
                var centres = new List<int>();
                var cut = edges.SelectMany(e => new[] { e.A, e.B }).ToHashSet();
                for (var t = 0; t < T.Count; t++)
                {
                    var (a, b, c) = T[t];
                    if (cut.Contains(a) && cut.Contains(b) || cut.Contains(b) && cut.Contains(c) || cut.Contains(c) && cut.Contains(a)) continue;
                    var longest = Math.Max((X[a] - X[b]).Length, Math.Max((X[b] - X[c]).Length, (X[c] - X[a]).Length));
                    if (longest < MinPiece) continue;
                    var (cu, cv) = Centre(a, b, c);
                    // The surface at the triangle's middle, against the triangle itself (not only its plane): a triangle reaching across the
                    // parameters' plane further than its corners show in space is caught too.
                    if (Breaks(0.75 * ToTriangle(s.At(cu, cv), X[a], X[b], X[c]), longest)) centres.Add(t); // a sphere bulges at a triangle's middle 4/3 of what it does at its sides
                }
                if (edges.Count == 0 && centres.Count == 0) break;
                foreach (var (a, b, _) in edges.OrderByDescending(x => x.L))
                {
                    if (!Pair(a, b, out var t1, out var t2, out var c, out var d)) continue;
                    var (mu, mv) = Mid(a, b);
                    var m = Add(mu, mv, s.At(mu, mv));
                    Unlink(t1); Unlink(t2);
                    T[t1] = (a, m, c); T[t2] = (b, m, d);
                    T.Add((m, b, c)); var t3 = T.Count - 1;
                    T.Add((m, a, d)); var t4 = T.Count - 1;
                    Link(t1); Link(t2); Link(t3); Link(t4);
                }
                foreach (var t in centres)
                {
                    var (a, b, c) = T[t];
                    var (mu, mv) = Centre(a, b, c);
                    var m = Add(mu, mv, s.At(mu, mv));
                    Unlink(t);
                    T[t] = (a, b, m);
                    T.Add((b, c, m)); Link(T.Count - 1);
                    T.Add((c, a, m)); Link(T.Count - 1);
                    Link(t);
                }
            }
        }
    }
}
