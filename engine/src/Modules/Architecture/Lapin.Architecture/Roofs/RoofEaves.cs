using Lapin.Geometry;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// The boards that close a framed roof's overhangs (forum topic 482): a fascia along every eave, a soffit under the overhangs
/// and a bargeboard along every verge, each off unless the roof asks for it (<c>fascia</c>, <c>soffit</c>, <c>bargeboards</c>),
/// derived from the solved shape as the framing is.
/// </summary>
public static partial class RoofParts
{
    /// <summary>
    /// What the roof asks for (forum topic 482): a fascia <see cref="T"/> thick and <see cref="H"/> high (bargeboards the same), a
    /// soffit (<c>none</c>, <c>horizontal</c> or <c>sloped</c>) <see cref="SoffitT"/> thick. Only a framed roof takes them.
    /// </summary>
    public sealed record EavesSpec(bool Fascia, double T, double H, string Soffit, double SoffitT, bool Barge)
    {
        public const double Thickness = 0.025, Height = 0.20, SoffitThickness = 0.02;
        public static readonly string[] Soffits = ["none", "horizontal", "sloped"];
        public bool Any => Fascia || Barge || Soffit != "none";
        /// <summary>How far the rafters' eave ends stop short of the eave line: a fascia's thickness, its outer face on the line.</summary>
        public double Trim => Fascia ? T : 0;

        public static EavesSpec Of(Roof.Resolved r)
        {
            static double Num(double? v, double d, double lo, double hi) => v is { } x && double.IsFinite(x) ? Math.Clamp(x, lo, hi) : d;
            var framed = r.Framed;
            var soffit = r.Roof.Str("soffit") is "horizontal" or "sloped" ? r.Roof.Str("soffit")! : "none";
            return new EavesSpec(framed && r.Roof.Bool("fascia"), Num(r.Roof.NumOrNull("fasciaThickness"), Thickness, 0.005, 0.2),
                Num(r.Roof.NumOrNull("fasciaHeight"), Height, 0.02, 1), framed ? soffit : "none",
                Num(r.Roof.NumOrNull("soffitThickness"), SoffitThickness, 0.005, 0.2), framed && r.Roof.Bool("bargeboards"));
        }
    }

    /// <summary>A line of the roof's edge (an eave or a verge) with its plane and the way out from it, level.</summary>
    sealed record EdgeLine(Vec3 A, Vec3 B, Vec2 Out, RoofPlane Plane);

    /// <summary>The roof's eave lines (level) or verge lines (sloped), each with the plane it bounds and its outward side.</summary>
    static List<EdgeLine> EdgeLines(RoofShape s, LineKind kind)
    {
        var o = new List<EdgeLine>();
        foreach (var l in s.Lines.Where(l => l.Kind == kind))
        {
            var plane = s.Planes.FirstOrDefault(p => p.Points.Any(q => (q - l.A).Length < 1e-6) && p.Points.Any(q => (q - l.B).Length < 1e-6));
            if (plane == null || (l.B - l.A).Xy.Length < 1e-6) continue;
            var d = (l.B - l.A).Xy.Normalized();
            var mid = ((l.A + l.B) * 0.5).Xy;
            var far = plane.Points.Select(q => Vec2.Dot(q.Xy - mid, d.Perp)).MaxBy(Math.Abs);
            o.Add(new EdgeLine(l.A, l.B, far > 0 ? -d.Perp : d.Perp, plane));
        }
        return o;
    }

    /// <summary>A fascia along an eave line: its outer face on the line (A to B), its inner face a thickness in, mitred where it meets another at their shared corner.</summary>
    public sealed record FasciaRun(Vec2 A, Vec2 B, Vec2 InA, Vec2 InB, double Top, double Bottom)
    {
        public double Length => (B - A).Length;
        public IReadOnlyList<Vec2> Footprint => [A, B, InB, InA];
    }

    /// <summary>
    /// The fascias (none unless asked for): one along every eave line, its top at the rafters' top over the line (a rafter's depth
    /// square to the slope over the planes, which are the rafters' underside), as high as said down from there; two that share a
    /// corner at one height meet in a mitre.
    /// </summary>
    public static List<FasciaRun> Fascias(Roof.Resolved r, RoofShape s, EavesSpec e)
    {
        if (!e.Fascia) return [];
        var lines = EdgeLines(s, LineKind.Eave);
        var rd = r.Rafter.D;
        var inA = lines.Select(l => l.A.Xy - l.Out * e.T).ToArray();
        var inB = lines.Select(l => l.B.Xy - l.Out * e.T).ToArray();
        for (var i = 0; i < lines.Count; i++)
            for (var j = 0; j < lines.Count; j++)
            {
                if (i == j) continue;
                // Line i's end B meets line j's start or end at one point, one height: their inner faces meet.
                foreach (var (pi, endI) in new[] { (lines[i].A, 0), (lines[i].B, 1) })
                    foreach (var (pj, _) in new[] { (lines[j].A, 0), (lines[j].B, 1) })
                    {
                        if ((pi - pj).Length > 1e-4) continue;
                        var (di, dj) = ((lines[i].B - lines[i].A).Xy.Normalized(), (lines[j].B - lines[j].A).Xy.Normalized());
                        var den = Vec2.Cross(di, dj);
                        if (Math.Abs(den) < 1e-6) continue;
                        var (qi, qj) = (lines[i].A.Xy - lines[i].Out * e.T, lines[j].A.Xy - lines[j].Out * e.T);
                        var meet = qi + di * (Vec2.Cross(qj - qi, dj) / den);
                        // A corner sharper than about 14° keeps its square end.
                        if ((meet - pi.Xy).Length > e.T * 8) continue;
                        if (endI == 0) inA[i] = meet; else inB[i] = meet;
                    }
            }
        return [.. lines.Select((l, i) =>
        {
            var top = l.A.Z + rd / Math.Cos(l.Plane.Pitch * Math.PI / 180);
            return new FasciaRun(l.A.Xy, l.B.Xy, inA[i], inB[i], top, top - e.H);
        })];
    }

    /// <summary>
    /// A board closing the overhangs (forum topic 482): its role (<c>fascia</c>, <c>soffit</c>, <c>barge</c>), its body, its plan
    /// footprint with its underside and top over it (for the configurator's section), and its length (a fascia's or a
    /// bargeboard's, along its outer face) or area (a soffit's, its true area).
    /// </summary>
    public sealed record Board(string Role, Solid? Body, IReadOnlyList<Vec2> Footprint, Func<Vec2, double> Bottom, Func<Vec2, double> Top, double Length, double Area);

    /// <summary>The roof's fascias, soffits and bargeboards, in that order (none unless asked for, nor on a roof without framing).</summary>
    public static List<Board> EavesBoards(Roof.Resolved r, RoofShape s, IReadOnlyList<RoofOpenings.Placed>? openings = null)
    {
        var e = EavesSpec.Of(r);
        var o = new List<Board>();
        if (!e.Any) return o;
        foreach (var f in Fascias(r, s, e))
        {
            var (top, bottom) = (f.Top, f.Bottom);
            o.Add(new Board("fascia", Prism.ExtrudeFootprint(f.Footprint, bottom, top - bottom, "fascia"), f.Footprint, _ => bottom, _ => top, f.Length, 0));
        }
        if (e.Soffit != "none") o.AddRange(Soffits(r, s, e));
        if (e.Barge)
        {
            var rd = r.Rafter.D;
            foreach (var l in EdgeLines(s, LineKind.Verge))
            {
                var cos = Math.Cos(l.Plane.Pitch * Math.PI / 180);
                if (cos < 1e-3) continue;
                var (up, h) = (rd / cos, e.H / cos);
                Vec3 Top(Vec3 p) => p with { Z = p.Z + up };
                var profile = new[] { Top(l.A), Top(l.B), Top(l.B) with { Z = Top(l.B).Z - h }, Top(l.A) with { Z = Top(l.A).Z - h } };
                var outV = new Vec3(l.Out.X, l.Out.Y, 0) * e.T;
                var foot = new[] { l.A.Xy, l.B.Xy, l.B.Xy + l.Out * e.T, l.A.Xy + l.Out * e.T };
                var (za, zb, run) = (l.A.Z + up, l.B.Z + up, (l.B - l.A).Xy);
                double TopAt(Vec2 q) => za + (zb - za) * Math.Clamp(Vec2.Dot(q - l.A.Xy, run) / Vec2.Dot(run, run), 0, 1);
                o.Add(new Board("barge", Prism.Extrude(profile, null, outV, "barge"), foot, q => TopAt(q) - h, TopAt, (l.B - l.A).Length, 0));
            }
        }
        return o;
    }

    /// <summary>
    /// The soffits: under every eave's overhang, from the wall line to the fascia's inner face (the eave line without one),
    /// level at the rafters' lowest underside there or sloped under them; under every gable's overhang (the rake), sloped under
    /// the rafters, from the gable wall to the verge. Where two slopes meet over a corner (a hip), each slope's soffit stops on
    /// the hip line, so the two meet in a mitre.
    /// </summary>
    static IEnumerable<Board> Soffits(Roof.Resolved r, RoofShape s, EavesSpec e)
    {
        var n = s.Outline.Count;
        foreach (var f in Frames(s))
        {
            if (f.Tan < 1e-6 || f.Plan.Count < 3) continue;
            var cos = 1 / Math.Sqrt(1 + f.Tan * f.Tan);
            var a = s.Outline[f.Plane.Edge];
            double S(Vec2 q) => Vec2.Dot(q - a, f.N);
            var s0 = f.Plan.Min(S);
            // Under the eave: out past the wall line, in from the fascia.
            var eave = s0 < -1e-6 && s.Rules[f.Plane.Edge].Kind == EdgeKind.Eave;
            if (eave)
            {
                var region = Polygon2.ClipHalf(Polygon2.ClipHalf(f.Plan, q => -S(q)), q => S(q) - (s0 + e.Trim));
                if (Area(region) > 1e-6)
                {
                    if (e.Soffit == "horizontal")
                    {
                        var zTop = f.Z(a + f.N * (s0 + e.Trim));
                        yield return new Board("soffit", Prism.ExtrudeFootprint(region, zTop - e.SoffitT, e.SoffitT, "soffit"), region, _ => zTop - e.SoffitT, _ => zTop, 0, Area(region));
                    }
                    else yield return Sloped(f, region, e.SoffitT, cos);
                }
            }
            // Under the gables' overhangs (the rakes), sloped; one gable's after another's, never twice over a corner.
            var done = new List<int>();
            for (var g = 0; g < n; g++)
            {
                if (s.Rules[g].Kind != EdgeKind.Gable) continue;
                var (ga, gb) = (s.Outline[g], s.Outline[(g + 1) % n]);
                var gin = (gb - ga).Normalized().Perp;
                var region = Polygon2.ClipHalf(f.Plan, q => -Vec2.Dot(q - ga, gin));
                if (eave) region = Polygon2.ClipHalf(region, S);
                foreach (var k in done)
                {
                    var (ka, kb) = (s.Outline[k], s.Outline[(k + 1) % n]);
                    var kin = (kb - ka).Normalized().Perp;
                    region = Polygon2.ClipHalf(region, q => Vec2.Dot(q - ka, kin));
                }
                if (Area(region) <= 1e-6) continue;
                done.Add(g);
                yield return Sloped(f, region, e.SoffitT, cos);
            }
        }
    }

    /// <summary>A soffit under the rafters: the region on the plane (their underside), as thick as said square to it.</summary>
    static Board Sloped(Frame f, List<Vec2> region, double t, double cos)
    {
        var drop = t / cos;
        var profile = region.Select(q => q.At(f.Z(q) - drop)).ToList();
        return new Board("soffit", Prism.Extrude(profile, null, new Vec3(0, 0, drop), "soffit"), region, q => f.Z(q) - drop, f.Z, 0, Area(region) / cos);
    }

    static double Area(IReadOnlyList<Vec2> ring) => ring.Count < 3 ? 0 : Math.Abs(Polygon2.SignedArea(ring));

    /// <summary>
    /// Where a fascia stops the framing (forum topic 482): a member's end on an eave line of its plane comes in by the fascia's
    /// thickness (<paramref name="scale"/> along the member per unit across the line), so the fascia's outer face is where the
    /// rafters ended. The heights of the plane's eave lines; empty without a fascia.
    /// </summary>
    static (double K0, double K1) Trimmed(double k0, double k1, Func<double, double> z, IReadOnlyList<double> eaves, double t, double scale)
    {
        if (t <= 0 || eaves.Count == 0) return (k0, k1);
        bool On(double k) { var zk = z(k); return eaves.Any(e => Math.Abs(zk - e) < 1e-6); }
        var d = t * scale;
        if (k1 - k0 <= 2 * d + 1e-3) return (k0, k1);
        return (On(k0) ? k0 + d : k0, On(k1) ? k1 - d : k1);
    }
}
