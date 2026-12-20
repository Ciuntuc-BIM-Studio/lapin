using Lapin.Geometry;
using System.Globalization;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// A requirement checked (✓/✗): the line it comes from (<see cref="Need"/> as the text writes it, or what the programme or the
/// plan asks), whether the layout meets it, why, and the spaces and storeys it is about (lit in the drawing). <see cref="Level"/>:
/// <c>need</c> (a <c>need …</c> line), <c>target</c> (a programme's target net area), <c>stair</c> (the stair in one place
/// through the floors), <c>brief</c> (what a <c>brief …</c> line asks a storey to hold), <c>indicative</c> (Lapin's indicative minimum for a function: a warning, never a norm).
/// </summary>
public sealed record LayoutCheck(string Need, string Kind, bool Ok, string Why, IReadOnlyList<string> Spaces, IReadOnlyList<string> Storeys, int Line, string Level)
{
    public bool Indicative => Level == LayoutChecks.LevelIndicative;
}

/// <summary>
/// The requirements of a layout checked against it (docs/plan-space-layout.md §1.7, decision 3587, stage 4): the graph read
/// from the plan becomes a list of checks, never an input. Who shares a side (and through which role) comes from the boundary
/// pieces; a façade from the pieces toward the outside or an outdoor space, turned by the project's true north (north is +y
/// unless it says otherwise); stacking from the storeys in the text's order (the first is the lowest); widths and areas net,
/// inside the walls, each role's wall taking half its thickness from the space (the walls' axis on the layout's line).
/// Lapin's own code (MIT); pure: no model.
/// </summary>
public static class LayoutChecks
{
    public const string LevelNeed = "need", LevelTarget = "target", LevelStair = "stair", LevelIndicative = "indicative", LevelBrief = "brief";

    /// <summary>How far a space's net area may be from the area the brief states and still meet it: 15 % (a brief is rougher than a programme's target).</summary>
    public const double BriefTolerance = 0.15;

    /// <summary>A side a door (or a window toward a façade) fits in: 0.90 m (indicative: a 0.80 m leaf and its frame).</summary>
    public const double MinOpening = 0.90;

    /// <summary>How far a space's net area may be from its target and still meet it: 10 %.</summary>
    public const double TargetTolerance = 0.10;

    /// <summary>The thickness of a glazed side (a curtain wall or shop front) when the walls given name none (m).</summary>
    public const double GlazedThickness = 0.10;

    /// <summary>
    /// Lapin's indicative minimum net width (m) and area (m²) per function: only warnings, marked indicative, never a norm (the
    /// user's own norms and a <c>need</c> line replace them).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (double Width, double Area)> IndicativeMinimum = new Dictionary<string, (double, double)>(StringComparer.OrdinalIgnoreCase)
    {
        ["Living"] = (3.00, 16), ["Bedroom"] = (2.40, 8), ["Kitchen"] = (1.80, 5), ["Dining"] = (2.40, 8), ["Bath"] = (1.50, 3.5),
        ["WC"] = (0.90, 1.2), ["Circulation"] = (1.00, 0), ["Office"] = (2.20, 6), ["Storage"] = (0.80, 0), ["Technical"] = (1.20, 2),
    };

    /// <summary>
    /// Every check of the layout: the brief's (<c>brief …</c> lines: the storeys, each storey's spaces by function and count,
    /// nothing else on it, the stair on every storey), its <c>need</c> lines in order, then the programme's targets, the stair, and the indicative
    /// minimums a space misses. <paramref name="northAngle"/>: the project's true north (degrees, anticlockwise from +y, as the
    /// base point's); <paramref name="walls"/>: each role's wall thickness (m), else the build's defaults.
    /// </summary>
    public static IReadOnlyList<LayoutCheck> Of(LayoutPlan plan, double northAngle = 0, IReadOnlyDictionary<string, double>? walls = null)
    {
        if (!plan.Ok) return [];
        var c = new Checker(plan, northAngle, walls);
        var o = new List<LayoutCheck>(c.Brief());
        foreach (var n in plan.Layout.Needs) o.Add(c.Need(n));
        o.AddRange(c.Targets());
        o.AddRange(c.Stairs());
        o.AddRange(c.Minimums());
        return o;
    }

    /// <summary>The spaces a requirement's name stands for (programme indices): an id, <c>outside</c> (-1), else every space of that function (bedroom, bath, wc).</summary>
    public static List<int> Resolve(Layout l, string name)
    {
        if (name == LayoutText.Outside) return [-1];
        for (var k = 0; k < l.Programme.Count; k++) if (l.Programme[k].Id == name) return [k];
        var function = LayoutText.Guess(name, 0, l.Words) is { Kind: SpaceKinds.Room, Function: { } f } ? f : name;
        var o = new List<int>();
        for (var k = 0; k < l.Programme.Count; k++)
        {
            var p = l.Programme[k];
            if (string.Equals(p.Function, name, StringComparison.OrdinalIgnoreCase) || string.Equals(p.Function, function, StringComparison.OrdinalIgnoreCase)
                || (p.Kind == SpaceKinds.Stair && name.Equals("stair", StringComparison.OrdinalIgnoreCase)))
                o.Add(k);
        }
        return o;
    }

    static string M(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The compass point nearest a bearing (degrees clockwise from north).</summary>
    public static string CompassOf(double bearing)
    {
        var b = ((bearing % 360) + 360) % 360;
        return NeedKinds.Compass.MinBy(p => Diff(p.Bearing, b)).Name;
    }

    /// <summary>
    /// The outward bearing (degrees clockwise from true north) of a side of a space: on a vertical line (x) or a horizontal one,
    /// the space west or south of it (<paramref name="spaceIsLow"/>); <paramref name="northAngle"/> as <see cref="Of"/> takes it.
    /// </summary>
    public static double OutwardBearing(bool vertical, bool spaceIsLow, double northAngle) =>
        OutwardBearing(vertical ? new Vec2(spaceIsLow ? 1.0 : -1.0, 0) : new Vec2(0, spaceIsLow ? 1.0 : -1.0), northAngle);

    /// <summary>The compass bearing (degrees from true north, clockwise) of an outward direction in the grid.</summary>
    public static double OutwardBearing(Vec2 outward, double northAngle)
    {
        var (vx, vy) = (outward.X, outward.Y);
        var th = northAngle * Math.PI / 180;
        var (nx, ny) = (-Math.Sin(th), Math.Cos(th));
        var (ex, ey) = (Math.Cos(th), Math.Sin(th));
        var b = Math.Atan2(vx * ex + vy * ey, vx * nx + vy * ny) * 180 / Math.PI;
        return (b + 360) % 360;
    }

    /// <summary>Whether a bearing is within 45° of one of the compass points a <c>facade</c> need names.</summary>
    public static bool Facing(IEnumerable<string> facades, double bearing) =>
        facades.Any(f => Diff(NeedKinds.Compass.First(c => c.Name == f).Bearing, bearing) <= 45 + 1e-6);

    static double Diff(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    sealed class Checker(LayoutPlan plan, double northAngle, IReadOnlyDictionary<string, double>? walls)
    {
        readonly Layout L = plan.Layout;

        double Thickness(string role)
        {
            if (walls != null && walls.TryGetValue(role, out var t)) return t;
            if (LayoutBuild.DefaultThickness.TryGetValue(role, out var d)) return d;
            return role == SegmentRoles.Glazed ? GlazedThickness : 0;
        }

        /// <summary>What a side of this role takes from the space beside it (m): half its wall.</summary>
        double Share(string role) => SegmentRoles.IsWall(role) || role == SegmentRoles.Glazed ? Thickness(role) / 2 : 0;

        int Index(string id)
        {
            for (var k = 0; k < L.Programme.Count; k++) if (L.Programme[k].Id == id) return k;
            return -1;
        }

        string Id(int k) => k < 0 ? LayoutText.Outside : L.Programme[k].Id;

        List<int> Resolve(string name) => LayoutChecks.Resolve(L, name);

        /// <summary>
        /// A side between two spaces as the checks read it, on a grid storey (a piece) or a shaped one (a boundary, leaning or
        /// curved; docs/plan-space-layout.md §1.12): its length (m, an arc's along it) and its normal from <see cref="Side.Low"/>
        /// into <see cref="Side.High"/> (in the grid; an arc's at its middle).
        /// </summary>
        sealed record Side(int Low, int High, string Role, double Length, Vec2 Normal);

        readonly Dictionary<StoreyPlan, List<Side>> _sides = [];

        List<Side> Sides(StoreyPlan s)
        {
            if (_sides.TryGetValue(s, out var have)) return have;
            var list = s.Shape is { } sh
                ? [.. sh.Edges.Select(e =>
                {
                    var c = e.Curve;
                    var t = c.IsArc ? c.TangentAt(c.Length / 2) : (e.B - e.A).Normalized();
                    return new Side(e.Left, e.Right, e.Role, e.Length, new Vec2(t.Y, -t.X));
                })]
                : s.Pieces.Select(p => new Side(p.Low, p.High, p.Role, Mm.M(p.To - p.From), p.Vertical ? new Vec2(1, 0) : new Vec2(0, 1))).ToList();
            _sides[s] = list;
            return list;
        }

        IEnumerable<Side> Between(StoreyPlan s, int a, int b) => Sides(s).Where(p => (p.Low == a && p.High == b) || (p.Low == b && p.High == a));
        static double Len(Side p) => p.Length;
        static SpacePlan? On(StoreyPlan s, int k) => s.Spaces.FirstOrDefault(x => x.Index == k);

        LayoutCheck Check(LayoutNeed n, bool ok, string why, IEnumerable<string> spaces, IEnumerable<string> storeys) =>
            new(LayoutText.NeedText(n), n.Kind, ok, why, [.. spaces.Where(x => x != LayoutText.Outside).Distinct()], [.. storeys.Distinct()], n.Line, LevelNeed);

        public LayoutCheck Need(LayoutNeed n)
        {
            var a = Resolve(n.A);
            if (a.Count == 0 || (a.Count == 1 && a[0] < 0 && n.Kind is not (NeedKinds.Adjacent or NeedKinds.Apart or NeedKinds.Door)))
                return Check(n, false, $"No space „{n.A}” in the layout (an id, or a function: bedroom, bath, wc).", [], []);
            var b = n.B is { } bn ? Resolve(bn) : [];
            if (n.B != null && b.Count == 0)
                return Check(n, false, $"No space „{n.B}” in the layout (an id, a function, or outside).", [], []);
            var placed = a.Where(k => k < 0 || plan.Storeys.Any(s => On(s, k) != null)).ToList();
            if (placed.Count == 0) return Check(n, false, $"„{n.A}” is on no storey.", [], []);
            return n.Kind switch
            {
                NeedKinds.Adjacent => Adjacent(n, placed, b),
                NeedKinds.Apart => Apart(n, placed, b),
                NeedKinds.Door => Door(n, placed, b),
                NeedKinds.Facade => Facade(n, placed),
                NeedKinds.Over => Over(n, placed, b),
                NeedKinds.Width => Width(n, placed),
                NeedKinds.Area => Area(n, placed),
                NeedKinds.Ratio => Ratio(n, placed),
                _ => Check(n, false, $"„{n.Kind}” is not a requirement Lapin checks.", [], []),
            };
        }

        /// <summary>Each of <paramref name="a"/> shares a side with one of <paramref name="b"/> (of the role, when given) on some storey.</summary>
        LayoutCheck Adjacent(LayoutNeed n, List<int> a, List<int> b)
        {
            var whys = new List<string>();
            var spaces = new List<string>();
            var storeys = new List<string>();
            var ok = true;
            foreach (var k in a)
            {
                var touch = plan.Storeys.SelectMany(s => b.Where(m => m != k).SelectMany(m => Between(s, k, m).Select(p => (s, m, p)))).ToList();
                var good = n.Role == null ? touch : touch.Where(t => t.p.Role == n.Role).ToList();
                spaces.Add(Id(k));
                if (good.Count > 0)
                {
                    var first = good.GroupBy(t => (t.s.Name, t.m)).First();
                    spaces.Add(Id(first.Key.m));
                    storeys.Add(first.Key.Name);
                    whys.Add($"{Id(k)} and {Id(first.Key.m)} share {M(first.Sum(t => Len(t.p)))} m{(n.Role != null ? $" ({n.Role})" : $" ({string.Join(", ", first.Select(t => t.p.Role).Distinct())})")} on {first.Key.Name}");
                    continue;
                }
                ok = false;
                spaces.AddRange(b.Where(m => m >= 0).Select(Id));
                if (touch.Count > 0)
                {
                    var t0 = touch.GroupBy(t => (t.s.Name, t.m)).First();
                    storeys.Add(t0.Key.Name);
                    whys.Add($"{Id(k)} and {Id(t0.Key.m)} share {M(t0.Sum(t => Len(t.p)))} m on {t0.Key.Name}, but {string.Join(", ", t0.Select(t => t.p.Role).Distinct())}, not {n.Role} (the line {t0.Key.Name} edge {Id(k)}|{Id(t0.Key.m)}: {n.Role} makes it so)");
                }
                else whys.Add($"{Id(k)} touches no {n.B}{(plan.Storeys.Any(s => On(s, k) != null && b.Any(m => m < 0 || On(s, m) != null)) ? "" : " (never on the same storey)")}");
            }
            return Check(n, ok, Join(whys), spaces, storeys);
        }

        LayoutCheck Apart(LayoutNeed n, List<int> a, List<int> b)
        {
            var whys = new List<string>();
            var spaces = new List<string>();
            var storeys = new List<string>();
            foreach (var k in a)
                foreach (var s in plan.Storeys)
                    foreach (var m in b.Where(m => m != k))
                    {
                        var shared = Between(s, k, m).ToList();
                        if (shared.Count == 0) continue;
                        spaces.Add(Id(k)); spaces.Add(Id(m)); storeys.Add(s.Name);
                        whys.Add($"{Id(k)} and {Id(m)} share {M(shared.Sum(Len))} m on {s.Name}");
                    }
            if (whys.Count > 0) return Check(n, false, Join(whys), spaces, storeys);
            return Check(n, true, $"{string.Join(", ", a.Select(Id))} share{(a.Count == 1 ? "s" : "")} no side with {n.B}", a.Select(Id), []);
        }

        static readonly string[] DoorRoles = [SegmentRoles.Partition, SegmentRoles.Structural, SegmentRoles.Shell, SegmentRoles.Open, SegmentRoles.Glazed];

        LayoutCheck Door(LayoutNeed n, List<int> a, List<int> b)
        {
            var whys = new List<string>();
            var spaces = new List<string>();
            var storeys = new List<string>();
            var ok = true;
            foreach (var k in a)
            {
                var sides = plan.Storeys.SelectMany(s => b.Where(m => m != k).SelectMany(m => Between(s, k, m).Where(p => DoorRoles.Contains(p.Role)).Select(p => (s, m, p)))).ToList();
                spaces.Add(Id(k));
                var best = sides.OrderByDescending(t => Len(t.p)).FirstOrDefault();
                if (best.p != null && Len(best.p) >= MinOpening - 1e-9)
                {
                    spaces.Add(Id(best.m)); storeys.Add(best.s.Name);
                    whys.Add($"{Id(k)} and {Id(best.m)} share {M(Len(best.p))} m of {best.p.Role} on {best.s.Name}");
                    continue;
                }
                ok = false;
                spaces.AddRange(b.Where(m => m >= 0).Select(Id));
                whys.Add(best.p != null
                    ? $"the longest side {Id(k)} shares with {Id(best.m)} is {M(Len(best.p))} m: a door needs {M(MinOpening)} m (indicative)"
                    : $"{Id(k)} shares no wall or open side with {n.B}");
            }
            return Check(n, ok, Join(whys), spaces, storeys);
        }

        /// <summary>The outward bearing (degrees clockwise from true north) of a space's side.</summary>
        double Bearing(Side p, int k) => OutwardBearing(p.Low == k ? p.Normal : -p.Normal, northAngle);

        bool Exterior(int other) => other < 0 || L.Programme[other].Kind == SpaceKinds.Outdoor;

        LayoutCheck Facade(LayoutNeed n, List<int> a)
        {
            var wanted = n.Facades.Select(f => NeedKinds.Compass.First(c => c.Name == f).Bearing).ToList();
            var whys = new List<string>();
            var storeys = new List<string>();
            var ok = true;
            foreach (var k in a)
            {
                var outer = plan.Storeys.SelectMany(s => Sides(s).Where(p => (p.Low == k || p.High == k) && Exterior(p.Low == k ? p.High : p.Low)).Select(p => (s, p, b: Bearing(p, k)))).ToList();
                var on = outer.Where(t => wanted.Any(w => Diff(w, t.b) <= 45 + 1e-6)).ToList();
                var length = on.Sum(t => Len(t.p));
                var has = string.Join(", ", outer.GroupBy(t => CompassOf(t.b)).Select(g => $"{g.Key} {M(g.Sum(t => Len(t.p)))} m"));
                storeys.AddRange((on.Count > 0 ? on : outer).Select(t => t.s.Name));
                if (length >= MinOpening - 1e-9) { whys.Add($"{Id(k)} has {M(length)} m on {string.Join(",", n.Facades)}"); continue; }
                ok = false;
                whys.Add(outer.Count == 0 ? $"{Id(k)} has no outside side (an inner room)" : $"{Id(k)}'s outside sides are {has}{(length > 0 ? $": {M(length)} m on {string.Join(",", n.Facades)} is less than {M(MinOpening)} m (indicative)" : "")}");
            }
            if (Math.Abs(northAngle) > 1e-9) whys.Add($"true north {northAngle.ToString("0.##", CultureInfo.InvariantCulture)}°");
            return Check(n, ok, Join(whys), a.Select(Id), storeys);
        }

        /// <summary>Two spaces' area in common (m²) when either storey is shaped: their regions intersected.</summary>
        static double ShapedOverlap(StoreyPlan sx, SpacePlan x, StoreyPlan sy, SpacePlan y) =>
            LayoutShapes.Intersect(RegionOf(sx, x), RegionOf(sy, y)).Sum(r => r.SignedArea);

        static IReadOnlyList<ShapeRing> RegionOf(StoreyPlan s, SpacePlan sp) => s.Shape is { } sh
            ? sh.Regions[sp.Index]
            : LayoutShapes.Union(sp.Rects.Select(r => (IReadOnlyList<ShapeRing>)[ShapeRing.Rect(Mm.M(r.X1), Mm.M(r.Y1), Mm.M(r.X2), Mm.M(r.Y2))]));

        static double Overlap(SpacePlan x, SpacePlan y)
        {
            double s = 0;
            foreach (var r in x.Rects)
                foreach (var q in y.Rects)
                {
                    var w = Math.Min(r.X2, q.X2) - Math.Max(r.X1, q.X1);
                    var h = Math.Min(r.Y2, q.Y2) - Math.Max(r.Y1, q.Y1);
                    if (w > 0 && h > 0) s += (double)w * h / 1e6;
                }
            return s;
        }

        LayoutCheck Over(LayoutNeed n, List<int> a, List<int> b)
        {
            var whys = new List<string>();
            var spaces = new List<string>();
            var storeys = new List<string>();
            var ok = true;
            var any = false;
            for (var i = 1; i < plan.Storeys.Count; i++)
            {
                var (s, below) = (plan.Storeys[i], plan.Storeys[i - 1]);
                foreach (var k in a)
                {
                    if (On(s, k) is not { } up) continue;
                    any = true;
                    spaces.Add(Id(k)); storeys.Add(s.Name);
                    var under = b.Select(m => On(below, m)).OfType<SpacePlan>().Select(d => (d, area: s.Shape != null || below.Shape != null ? ShapedOverlap(s, up, below, d) : Overlap(up, d))).Where(t => t.area > 1e-6).OrderByDescending(t => t.area).FirstOrDefault();
                    if (under.d != null)
                    {
                        spaces.Add(under.d.Space.Id); storeys.Add(below.Name);
                        whys.Add($"{Id(k)} on {s.Name} is over {under.d.Space.Id} on {below.Name} ({M(under.area)} m² in common)");
                        continue;
                    }
                    ok = false;
                    var there = b.Select(m => On(below, m)).OfType<SpacePlan>().ToList();
                    spaces.AddRange(there.Select(d => d.Space.Id));
                    if (there.Count > 0) storeys.Add(below.Name);
                    whys.Add(there.Count == 0 ? $"no {n.B} on {below.Name}, under {Id(k)} on {s.Name}" : $"{Id(k)} on {s.Name} is not over {string.Join(", ", there.Select(d => d.Space.Id))} on {below.Name}");
                }
            }
            if (!any) return Check(n, false, $"„{n.A}” is on no storey with one below it.", a.Select(Id), []);
            return Check(n, ok, Join(whys), spaces, storeys);
        }

        // ─── Sizes, net: inside the walls ────────────────────────────────

        /// <summary>The share of the space's side on a line through a point (mm): the piece of <paramref name="k"/> there.</summary>
        double ShareAt(StoreyPlan s, int k, bool vertical, long c, double along)
        {
            foreach (var p in s.Pieces)
                if (p.Vertical == vertical && p.C == c && (p.Low == k || p.High == k) && p.From < along && along < p.To) return Share(p.Role);
            return 0;
        }

        /// <summary>The space's net area (m²): on the lines less each side's share, its corners counted once (orthogonal inset).</summary>
        public double NetArea(StoreyPlan s, SpacePlan sp)
        {
            var k = sp.Index;
            // A shaped storey's: each side's share off its length (its corners not counted back: a little under, as net is).
            if (s.Shape != null) return sp.Area - Sides(s).Where(p => p.Low == k || p.High == k).Sum(p => p.Length * Share(p.Role));
            var area = sp.Area - s.Pieces.Where(p => p.Low == k || p.High == k).Sum(p => Mm.M(p.To - p.From) * Share(p.Role));
            foreach (var loop in sp.Outline)
            {
                var pts = loop.Points;
                for (var i = 0; i < pts.Count; i++)
                {
                    var (prev, at, next) = (pts[(i + pts.Count - 1) % pts.Count], pts[i], pts[(i + 1) % pts.Count]);
                    var (d1x, d1y) = (Math.Sign(at.X - prev.X), Math.Sign(at.Y - prev.Y));
                    var (d2x, d2y) = (Math.Sign(next.X - at.X), Math.Sign(next.Y - at.Y));
                    var cross = d1x * d2y - d1y * d2x;
                    if (cross == 0) continue;
                    var s1 = d1x == 0 ? ShareAt(s, k, true, at.X, at.Y - d1y * 0.5) : ShareAt(s, k, false, at.Y, at.X - d1x * 0.5);
                    var s2 = d2x == 0 ? ShareAt(s, k, true, at.X, at.Y + d2y * 0.5) : ShareAt(s, k, false, at.Y, at.X + d2x * 0.5);
                    area += (cross > 0 ? 1 : -1) * s1 * s2;
                }
            }
            return area;
        }

        /// <summary>The space's narrowest net width (m): over its cells, the shorter of the row and the column through each, inside the walls.</summary>
        public double NetWidth(StoreyPlan s, SpacePlan sp)
        {
            var k = sp.Index;
            // A shaped storey's: the widest circle inside the room, less its sides' shares (a rectangle's short side).
            if (s.Shape is { } sh)
            {
                var rings = sh.Regions[k];
                var at = LayoutShapes.WellInside(rings);
                var clear = LayoutShapes.Clearance(rings, at);
                var share = Sides(s).Where(p => p.Low == k || p.High == k).Select(p => Share(p.Role)).DefaultIfEmpty(0).Max();
                return Math.Max(0, 2 * clear - 2 * share);
            }
            var (X, Y, O) = (s.Xs, s.Ys, s.Owner);
            var (nx, ny) = (O.GetLength(0), O.GetLength(1));
            var h = new double[nx, ny];
            var v = new double[nx, ny];
            for (var j = 0; j < ny; j++)
                for (var i = 0; i < nx; i++)
                {
                    if (O[i, j] != k) continue;
                    var i0 = i;
                    while (i < nx && O[i, j] == k) i++;
                    var mid = (Y[j] + Y[j + 1]) / 2.0;
                    var w = Mm.M(X[i] - X[i0]) - ShareAt(s, k, true, X[i0], mid) - ShareAt(s, k, true, X[i], mid);
                    for (var q = i0; q < i; q++) h[q, j] = w;
                    i--;
                }
            for (var i = 0; i < nx; i++)
                for (var j = 0; j < ny; j++)
                {
                    if (O[i, j] != k) continue;
                    var j0 = j;
                    while (j < ny && O[i, j] == k) j++;
                    var mid = (X[i] + X[i + 1]) / 2.0;
                    var w = Mm.M(Y[j] - Y[j0]) - ShareAt(s, k, false, Y[j0], mid) - ShareAt(s, k, false, Y[j], mid);
                    for (var q = j0; q < j; q++) v[i, q] = w;
                    j--;
                }
            var min = double.MaxValue;
            for (var i = 0; i < nx; i++)
                for (var j = 0; j < ny; j++)
                    if (O[i, j] == k) min = Math.Min(min, Math.Min(h[i, j], v[i, j]));
            return min == double.MaxValue ? 0 : min;
        }

        IEnumerable<(StoreyPlan S, SpacePlan Sp)> Placements(List<int> a) =>
            plan.Storeys.SelectMany(s => a.Select(k => On(s, k)).OfType<SpacePlan>().Select(sp => (s, sp)));

        string Where((StoreyPlan S, SpacePlan Sp) x) => plan.Storeys.Count(s => On(s, x.Sp.Index) != null) > 1 ? $"{x.Sp.Space.Id} on {x.S.Name}" : x.Sp.Space.Id;

        LayoutCheck Width(LayoutNeed n, List<int> a)
        {
            var all = Placements(a).Select(x => (x, w: NetWidth(x.S, x.Sp))).ToList();
            var bad = all.Where(t => t.w < n.Min!.Value - 1e-6).ToList();
            var why = Join(all.Select(t => $"{Where(t.x)} is {M(t.w)} m wide at its narrowest (net)"));
            return Check(n, bad.Count == 0, bad.Count == 0 ? why : Join(bad.Select(t => $"{Where(t.x)} is {M(t.w)} m wide at its narrowest (net), less than {M(n.Min!.Value)} m")),
                all.Select(t => t.x.Sp.Space.Id), (bad.Count > 0 ? bad : all).Select(t => t.x.S.Name));
        }

        LayoutCheck Area(LayoutNeed n, List<int> a)
        {
            var all = Placements(a).Select(x => (x, net: NetArea(x.S, x.Sp))).ToList();
            bool Fits(double v) => (n.Min is not { } lo || v >= lo - 1e-6) && (n.Max is not { } hi || v <= hi + 1e-6);
            var bad = all.Where(t => !Fits(t.net)).ToList();
            return Check(n, bad.Count == 0, Join((bad.Count > 0 ? bad : all).Select(t => $"{Where(t.x)} is {M(t.net)} m² net ({M(t.x.Sp.Area)} m² on its lines)")),
                all.Select(t => t.x.Sp.Space.Id), (bad.Count > 0 ? bad : all).Select(t => t.x.S.Name));
        }

        LayoutCheck Ratio(LayoutNeed n, List<int> a)
        {
            var all = Placements(a).Select(x =>
            {
                var (w, h) = (Mm.M(x.Sp.Rects.Max(r => r.X2) - x.Sp.Rects.Min(r => r.X1)), Mm.M(x.Sp.Rects.Max(r => r.Y2) - x.Sp.Rects.Min(r => r.Y1)));
                return (x, r: Math.Max(w, h) / Math.Min(w, h), w, h);
            }).ToList();
            var bad = all.Where(t => t.r > n.Max!.Value + 1e-6).ToList();
            return Check(n, bad.Count == 0, Join((bad.Count > 0 ? bad : all).Select(t => $"{Where(t.x)} is {M(t.w)} × {M(t.h)} m: {t.r.ToString("0.0#", CultureInfo.InvariantCulture)} to 1")),
                all.Select(t => t.x.Sp.Space.Id), (bad.Count > 0 ? bad : all).Select(t => t.x.S.Name));
        }

        // ─── What the brief asks ─────────────────────────────────────────

        static bool Matches(BriefItem i, LayoutSpace s) => i.Kind switch
        {
            SpaceKinds.Stair => s.Kind == SpaceKinds.Stair,
            SpaceKinds.Outdoor => s.Kind == SpaceKinds.Outdoor && (i.Function == null || string.Equals(s.Function, i.Function, StringComparison.OrdinalIgnoreCase)),
            _ => s.Kind == SpaceKinds.Room && string.Equals(s.Function, i.Function, StringComparison.OrdinalIgnoreCase),
        };

        static string Listed(IEnumerable<SpacePlan> sps) => string.Join(", ", sps.Select(x => x.Space.Id));

        /// <summary>
        /// The brief's checks: the storeys it names against the layout's, each item (so many spaces of a function on its storey,
        /// each within <see cref="BriefTolerance"/> of a stated area), nothing on a storey the brief does not ask for (circulation
        /// aside, and the stair when the brief has several storeys), and the stair on every storey of a brief with several.
        /// Each says what the brief asked and what the layout has: the repair round of a prompt is told exactly that.
        /// </summary>
        public IEnumerable<LayoutCheck> Brief()
        {
            var brief = L.Brief;
            if (brief.Count == 0) yield break;
            var asked = brief.Select(b => b.Storey).ToList();
            var have = plan.Storeys.Select(s => s.Name).ToList();
            var missing = asked.Where(a => !have.Contains(a)).ToList();
            var extra = have.Where(h => !asked.Contains(h)).ToList();
            var storeyWhy = missing.Count == 0 && extra.Count == 0
                ? $"the layout has {string.Join(", ", have)}"
                : $"the brief asks for {string.Join(", ", asked)}; the layout has {(have.Count > 0 ? string.Join(", ", have) : "no storey")}{(missing.Count > 0 ? $" ({string.Join(", ", missing)} missing)" : "")}{(extra.Count > 0 ? $" ({string.Join(", ", extra)} not in the brief)" : "")}";
            yield return new LayoutCheck($"brief storeys {string.Join(", ", asked)}", LevelBrief, missing.Count == 0 && extra.Count == 0, storeyWhy, [], [.. missing.Count > 0 || extra.Count > 0 ? extra : have], brief[0].Line, LevelBrief);

            var several = brief.Count > 1;
            foreach (var b in brief)
            {
                var s = plan.Storeys.FirstOrDefault(x => x.Name == b.Storey);
                foreach (var i in b.Items)
                {
                    var need = $"brief {b.Storey}: {LayoutText.BriefItemText(i)}";
                    var fn = i.Kind == SpaceKinds.Room && i.Function is { } f0 && !f0.Equals(i.Word, StringComparison.OrdinalIgnoreCase) ? $" (function {f0})" : "";
                    var asks = $"the brief asks for {i.Count} {i.Word}{fn}{(i.AtLeast ? " (at least)" : "")} on {b.Storey}";
                    var elsewhere = plan.Storeys.Where(x => x.Name != b.Storey).Select(x => (x, sps: x.Spaces.Where(sp => Matches(i, sp.Space)).ToList())).Where(t => t.sps.Count > 0).ToList();
                    var also = elsewhere.Count > 0 ? $"; on {string.Join(", ", elsewhere.Select(t => $"{t.x.Name}: {Listed(t.sps)}"))}" : "";
                    var otherSpaces = elsewhere.SelectMany(t => t.sps.Select(sp => sp.Space.Id)).ToList();
                    if (s == null)
                    {
                        yield return new LayoutCheck(need, LevelBrief, false, $"{asks}; the layout has no storey {b.Storey}{also}", otherSpaces, [.. elsewhere.Select(t => t.x.Name)], b.Line, LevelBrief);
                        continue;
                    }
                    var found = s.Spaces.Where(sp => Matches(i, sp.Space)).ToList();
                    var countOk = i.AtLeast ? found.Count >= i.Count : found.Count == i.Count;
                    var whys = new List<string>();
                    if (!countOk)
                    {
                        // A space on the storey named for the item but given another function (shower = room WC): said, with the line that mends it.
                        var named = found.Count < i.Count && i.Kind == SpaceKinds.Room
                            ? s.Spaces.Where(sp => !Matches(i, sp.Space) && sp.Space.Kind == SpaceKinds.Room && LayoutText.Guess(sp.Space.Id, 0, plan.Layout.Words).Function is { } g
                                && string.Equals(g, i.Function, StringComparison.OrdinalIgnoreCase)).ToList()
                            : [];
                        var mend = named.Count > 0 ? $"; {string.Join(", ", named.Select(sp => $"{sp.Space.Id} is a {sp.Space.Function ?? "room with no function"} (write {sp.Space.Id} = room {i.Function})"))}" : "";
                        whys.Add($"{asks}; the layout has {(found.Count == 0 ? "none" : $"{found.Count} ({Listed(found)})")} there{also}{mend}");
                    }
                    var areaOk = true;
                    if (i.Area is { } target)
                        foreach (var sp in found)
                        {
                            var net = NetArea(s, sp);
                            var off = Math.Abs(net - target) > BriefTolerance * target + 1e-6;
                            areaOk &= !off;
                            if (off) whys.Add($"the brief asks for about {LayoutText.Num(target)} m²; {sp.Space.Id} is {M(net)} m² net ({(net >= target ? "+" : "−")}{Math.Abs((net - target) / target * 100):0} %, more than {BriefTolerance * 100:0} %)");
                        }
                    var ok = countOk && areaOk;
                    var why = ok
                        ? $"{(found.Count == 1 ? found[0].Space.Id : $"{found.Count}: {Listed(found)}")} on {b.Storey}{(i.Area is { } t2 ? $", about {LayoutText.Num(t2)} m² each" : "")}"
                        : string.Join("; ", whys);
                    yield return new LayoutCheck(need, LevelBrief, ok, why, [.. found.Select(sp => sp.Space.Id), .. ok ? [] : otherSpaces],
                        [b.Storey, .. ok ? [] : elsewhere.Select(t => t.x.Name)], b.Line, LevelBrief);
                }
                if (s == null) continue;
                // Nothing on the storey that the brief does not ask for (copied from an example, or made up), circulation aside.
                var unasked = s.Spaces.Where(sp => !b.Items.Any(i => Matches(i, sp.Space))
                    && !(sp.Space.Kind == SpaceKinds.Room && string.Equals(sp.Space.Function, "Circulation", StringComparison.OrdinalIgnoreCase))
                    && !(several && sp.Space.Kind == SpaceKinds.Stair)).ToList();
                yield return new LayoutCheck($"brief {b.Storey}: nothing else", LevelBrief, unasked.Count == 0,
                    unasked.Count == 0 ? $"every space on {b.Storey} is in the brief (halls aside)"
                        : $"not in the brief for {b.Storey}: {string.Join(", ", unasked.Select(sp => $"{sp.Space.Id} ({(sp.Space.Kind == SpaceKinds.Room ? sp.Space.Function ?? "no function" : sp.Space.RoomFunction.ToLowerInvariant())})"))}",
                    [.. unasked.Select(sp => sp.Space.Id)], [b.Storey], b.Line, LevelBrief);
            }
            // A brief of several storeys: a stair on each (the stair "in one place" is the stair check's).
            if (several)
            {
                var on = brief.Select(b => (b.Storey, s: plan.Storeys.FirstOrDefault(x => x.Name == b.Storey))).Where(t => t.s != null).ToList();
                var without = on.Where(t => !t.s!.Spaces.Any(sp => sp.Space.Kind == SpaceKinds.Stair)).Select(t => t.Storey).ToList();
                var stairs = on.SelectMany(t => t.s!.Spaces.Where(sp => sp.Space.Kind == SpaceKinds.Stair).Select(sp => sp.Space.Id)).Distinct().ToList();
                yield return new LayoutCheck("brief stair on every storey", LevelBrief, without.Count == 0,
                    without.Count == 0 ? $"{string.Join(", ", stairs)} on {string.Join(", ", on.Select(t => t.Storey))}"
                        : $"the brief has {brief.Count} storeys, so a stair on each; the layout has no stair on {string.Join(", ", without)}",
                    stairs, without.Count > 0 ? without : [.. on.Select(t => t.Storey)], brief[0].Line, LevelBrief);
            }
        }

        // ─── What the programme and the plan ask ─────────────────────────

        /// <summary>Each space with a target: its net area within <see cref="TargetTolerance"/> of it, on every storey it is on.</summary>
        public IEnumerable<LayoutCheck> Targets()
        {
            foreach (var p in L.Programme.Where(p => p.Target != null))
            {
                var k = Index(p.Id);
                var on = plan.Storeys.Where(s => On(s, k) != null).ToList();
                foreach (var s in on)
                {
                    var net = NetArea(s, On(s, k)!);
                    var t = p.Target!.Value;
                    var ok = Math.Abs(net - t) <= TargetTolerance * t + 1e-6;
                    var need = $"{p.Id} ≈ {LayoutText.Num(t)} m²{(on.Count > 1 ? $" on {s.Name}" : "")}";
                    var why = $"{M(net)} m² net, {(net >= t ? "+" : "−")}{Math.Abs((net - t) / t * 100):0} % of its target{(ok ? "" : $" (more than {TargetTolerance * 100:0} %)")}";
                    yield return new LayoutCheck(need, NeedKinds.Area, ok, why, [p.Id], [s.Name], p.Line, LevelTarget);
                }
            }
        }

        /// <summary>The stair in one place on every storey it is on (decision 3586).</summary>
        public IEnumerable<LayoutCheck> Stairs()
        {
            foreach (var p in L.Programme.Where(p => p.Kind == SpaceKinds.Stair))
            {
                var k = Index(p.Id);
                var on = plan.Storeys.Where(s => On(s, k) != null).ToList();
                if (on.Count < 2) continue;
                var moved = new List<string>();
                for (var i = 1; i < on.Count; i++)
                    if (!On(on[i], k)!.Rects.SequenceEqual(On(on[i - 1], k)!.Rects)) moved.Add($"{on[i - 1].Name} and {on[i].Name}");
                yield return new LayoutCheck($"{p.Id} in the same place on every storey", NeedKinds.Over, moved.Count == 0,
                    moved.Count == 0 ? $"on {string.Join(", ", on.Select(s => s.Name))}" : $"not in the same place on {string.Join("; ", moved)}", [p.Id], [.. on.Select(s => s.Name)], p.Line, LevelStair);
            }
        }

        /// <summary>The indicative minimums a space misses (warnings): only where no need line nor target speaks for it.</summary>
        public IEnumerable<LayoutCheck> Minimums()
        {
            foreach (var s in plan.Storeys)
                foreach (var sp in s.Spaces)
                {
                    var p = sp.Space;
                    if (p.Kind != SpaceKinds.Room || p.Function is not { } f || !IndicativeMinimum.TryGetValue(f, out var min)) continue;
                    bool Said(string kind) => L.Needs.Any(n => n.Kind == kind && Resolve(n.A).Contains(sp.Index));
                    if (min.Width > 0 && !Said(NeedKinds.Width) && NetWidth(s, sp) is var w && w < min.Width - 1e-6)
                        yield return new LayoutCheck($"{p.Id} width {LayoutText.Num(min.Width)}{(plan.Storeys.Count(x => On(x, sp.Index) != null) > 1 ? $" on {s.Name}" : "")}", NeedKinds.Width, false,
                            $"{M(w)} m wide at its narrowest (net): Lapin's indicative minimum for {f.ToLowerInvariant()} is {M(min.Width)} m (not a norm)", [p.Id], [s.Name], p.Line, LevelIndicative);
                    if (min.Area > 0 && p.Target == null && !Said(NeedKinds.Area) && NetArea(s, sp) is var a && a < min.Area - 1e-6)
                        yield return new LayoutCheck($"{p.Id} area {LayoutText.Num(min.Area)}{(plan.Storeys.Count(x => On(x, sp.Index) != null) > 1 ? $" on {s.Name}" : "")}", NeedKinds.Area, false,
                            $"{M(a)} m² net: Lapin's indicative minimum for {f.ToLowerInvariant()} is {LayoutText.Num(min.Area)} m² (not a norm)", [p.Id], [s.Name], p.Line, LevelIndicative);
                }
        }

        static string Join(IEnumerable<string> parts) => string.Join("; ", parts);
    }
}
