using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// The framing where a wing meets a main roof (the user's request of 22.12.2026, decisions 4310–4316). Under a wing the main
/// roof keeps its structure whole (decision 4301), so the wing is framed over it the way a wing is built on a finished main roof
/// (a laid-on, or "California", valley): along each valley a valley board lies flat on the main roof's structure, the wing's
/// rafters over the main roof become jack rafters whose feet are cut to sit on it (a seat in the board's top, a plumb cut on the
/// valley line), and its ridge beam ends on the main roof, cut to its slope. A truss's bottom chord, its webs and a couple's
/// collar tie that would pass through the main roof's structure go: its top chords stay, as jack rafters on the boards. A
/// valley flashing (a metal valley) lies on the two coverings along each valley. All derived on every ask from the two roofs,
/// never stored, so an older project needs no upgrade.
/// </summary>
public static partial class RoofJunctions
{
    /// <summary>The keys of the junction's own parts: the valley boards (timber members) and the valley flashings.</summary>
    public const string ValleyBoardKey = "timber:valleyBoard:", FlashingKey = "valley-flashing:";

    /// <summary>The roof joined by hand to its main roof (Join roofs, decision 4314): the main roof's id; absent, the main one is picked as before.</summary>
    public const string JoinKey = "joinTo";

    /// <summary>
    /// The roof's valley settings (decisions 4311, 4312): the valley boards' least width and their thickness, whether its valleys
    /// get a metal flashing (<c>valleyFlashing</c>: metal, the default, or none) and how wide it is, across, measured along the slopes. The defaults: 24 × 4 cm boards, a 50 cm flashing.
    /// </summary>
    public sealed record ValleySpec(double BoardWidth, double BoardThickness, bool Flashing, double FlashingWidth)
    {
        public const string BoardWidthKey = "valleyBoardWidth", BoardThicknessKey = "valleyBoardThickness", FlashingOnKey = "valleyFlashing", FlashingWidthKey = "valleyFlashingWidth";
        public const double DefaultBoardWidth = 0.24, DefaultBoardThickness = 0.04, DefaultFlashingWidth = 0.5;

        public static ValleySpec Of(Entity roof) => new(
            Math.Clamp(roof.NumOrNull(BoardWidthKey) ?? DefaultBoardWidth, 0.1, 1.0),
            Math.Clamp(roof.NumOrNull(BoardThicknessKey) ?? DefaultBoardThickness, 0.018, 0.1),
            roof.Str(FlashingOnKey) is not ("none" or "false") && !(roof.Attrs[FlashingOnKey] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<bool>(out var b) && !b),
            Math.Clamp(roof.NumOrNull(FlashingWidthKey) ?? DefaultFlashingWidth, 0.2, 1.2));
    }

    /// <summary>
    /// What a trimmed roof sits on over a main roof's plane (decision 4310): over <see cref="Ring"/> (convex, counter-clockwise, a
    /// part of its plan left over the main roof's top), the plane z = A x + B y + C its framing is cut to: the main roof's structure
    /// top, raised by the valley board's thickness.
    /// </summary>
    public sealed record Seat(Vec2[] Ring, double A, double B, double C)
    {
        public double At(Vec2 p) => A * p.X + B * p.Y + C;
        /// <summary>The ring its tool stands on, a little proud of it, as the cuts' tools are.</summary>
        public Vec2[] Tool => Polygon2.Offset(Ring, Ring.Select(_ => Proud).ToArray());
    }

    /// <summary>
    /// A valley where a trimmed roof's plane meets a main roof's (decision 4310): in plan from <see cref="A"/> (its low end) to
    /// <see cref="B"/>, on the line where the two coverings' tops meet; <see cref="Into"/> the unit across it, level, towards the
    /// trimmed roof's side (where it lies over the main roof).
    /// </summary>
    public sealed record Valley(string MainId, int Plane, int MainPlane, Vec2 A, Vec2 B, Vec2 Into)
    {
        internal Lin WingTop { get; init; }
        internal Lin WingBottom { get; init; }
        internal Lin MainTop { get; init; }
        /// <summary>The main roof's structure's top (what stays under the wing, decision 4301).</summary>
        internal Lin MainKept { get; init; }
        internal double MainCos { get; init; } = 1;
        internal Vec2[] WingPlan { get; init; } = [];
        internal Vec2[] MainPlan { get; init; } = [];
        /// <summary>Its ends on the coverings' top.</summary>
        public Vec3 TopA => A.At(WingTop.At(A));
        public Vec3 TopB => B.At(WingTop.At(B));
        /// <summary>Its length along the valley, on the coverings' top.</summary>
        public double Length => (TopB - TopA).Length;
        /// <summary>The main roof's structure top over a plan point (where the valley board lies).</summary>
        public double StructureTopAt(Vec2 p) => MainKept.At(p);
        /// <summary>The main roof's covering top over a plan point.</summary>
        public double MainTopAt(Vec2 p) => MainTop.At(p);
    }

    /// <summary>
    /// Everything roof <c>r</c> takes from the roofs it meets, worked out once: what is taken away from it (<see cref="Cuts"/>),
    /// what of it a roof trimmed to it covers (<see cref="Covered"/>), and where it is trimmed to a main roof on one storey, what its
    /// framing sits on (<see cref="Seats"/>) and its valleys (<see cref="Valleys"/>).
    /// </summary>
    public sealed record Junction(IReadOnlyList<Cut> Cuts, IReadOnlyList<Cut> Covered, IReadOnlyList<Seat> Seats, IReadOnlyList<Valley> Valleys)
    {
        public static readonly Junction None = new([], [], [], []);
        public bool Any => Cuts.Count + Covered.Count + Seats.Count + Valleys.Count > 0;

        /// <summary>
        /// Its roof windows, dormers and cut-outs less those a roof trimmed to it covers wholly (decision 4316): there they would open
        /// onto the wing's attic, so they are left out of the body (the roof keeps them, and says so in <paramref name="diags"/>); one
        /// partly under the wing is built whole, and said too.
        /// </summary>
        public IReadOnlyList<RoofOpenings.Placed> Built(IReadOnlyList<RoofOpenings.Placed> openings, List<string>? diags = null)
        {
            if (Covered.Count == 0 || openings.Count == 0) return openings;
            var rings = Covered.Select(c => c.Region).ToList();
            var o = new List<RoofOpenings.Placed>();
            foreach (var p in openings)
            {
                var plan = p.Outline?.ToList() ?? p.Hole.Select(q => q.Xy).ToList();
                var share = AreaShareOutside(rings, plan);
                if (share < 1e-3) { Say(diags, "A roof window, dormer or cut-out under a roof joined to this one is left out of the roof (the roof keeps it)."); continue; }
                if (share < 1 - 1e-3) Say(diags, "A roof window, dormer or cut-out partly under a roof joined to this one is built whole.");
                o.Add(p);
            }
            return o;
        }

        internal static void Say(List<string>? diags, string text) { if (diags != null && !diags.Contains(text)) diags.Add(text); }
    }

    /// <summary>Whether two roofs overlap in plan, so they meet (Join roofs, decision 4314).</summary>
    public static bool Meet(Entity a, Entity b, IModelView m)
    {
        if (Roof.Resolve(a, m) is not { } ra || Roof.Resolve(b, m) is not { } rb) return false;
        if (BodyOf(ra, ra.Flat ? null : Roof.Solve(ra).Shape) is not { } me) return false;
        return Overlap(me, Roof.EaveOutline(rb));
    }

    /// <summary>The roof's junction with the other roofs of the model (<see cref="Junction"/>); none for a roof recognised from a file.</summary>
    public static Junction Of(Roof.Resolved r, RoofShape? shape, IModelView m)
    {
        if (r.Roof.Attrs["imported"] != null || BodyOf(r, shape) is not { } me) return Junction.None;
        var (cuts, covered, seats, valleys) = (new List<Cut>(), new List<Cut>(), new List<Seat>(), new List<Valley>());
        var meets = Meets(r.Roof);
        var board = r.Framed ? ValleySpec.Of(r.Roof).BoardThickness : 0;
        var segments = new List<(string Main, int Plane, int MainPlane, Vec2 P, Vec2 Q, Piece A, Piece B, Body It, Roof.Resolved Or)>();
        foreach (var (or, it) in Others(r, me, m))
        {
            if (meets && Main(it, me))
            {
                var over = Over(or, r, m);
                var t = Trim(me, it, over);
                cuts.AddRange(t.Cuts);
                if (over) continue;
                var kept = KeptDepth(or);
                foreach (var (a, b, ring) in t.Seats)
                {
                    var p = b.Bottom.Plus((kept + board) / b.Cos);
                    seats.Add(new Seat(ring, p.A, p.B, p.C));
                    // Its valley edges: where its top comes down to the main roof's (the line the clip left, Tol over it).
                    var gap = a.Top - b.Top;
                    for (var e = 0; e < ring.Length; e++)
                    {
                        var (pa, pb) = (ring[e], ring[(e + 1) % ring.Length]);
                        if ((pb - pa).Length > 1e-6 && Math.Abs(gap.At(pa) - Tol) < 1e-6 && Math.Abs(gap.At(pb) - Tol) < 1e-6)
                            segments.Add((or.Roof.Id, a.Plane, b.Plane, pa, pb, a, b, it, or));
                    }
                }
            }
            if (or.Roof.Attrs["imported"] == null && Meets(or.Roof) && Main(me, it))
                covered.AddRange(Trim(it, me, Over(r, or, m)).Over);
        }
        // The edges along one line (a valley over several pieces of the two planes) as one valley.
        foreach (var g in segments.GroupBy(x => (x.Main, x.Plane, x.MainPlane)))
        {
            var first = g.First();
            var u = (first.Q - first.P).Normalized();
            var o = first.P;
            var spans = g.Select(x => (S0: Math.Min(Vec2.Dot(x.P - o, u), Vec2.Dot(x.Q - o, u)), S1: Math.Max(Vec2.Dot(x.P - o, u), Vec2.Dot(x.Q - o, u)))).OrderBy(x => x.S0).ToList();
            var merged = new List<(double S0, double S1)>();
            foreach (var s in spans)
                if (merged.Count > 0 && s.S0 <= merged[^1].S1 + 1e-5) merged[^1] = (merged[^1].S0, Math.Max(merged[^1].S1, s.S1));
                else merged.Add(s);
            var (a, b, it, or) = (first.A, first.B, first.It, first.Or);
            var gap = a.Top - b.Top;
            var across = u.Perp;
            if (gap.A * across.X + gap.B * across.Y < 0) across = -across;
            var keptTop = b.Bottom.Plus(KeptDepth(or) / b.Cos);
            foreach (var (s0, s1) in merged.Where(x => x.S1 - x.S0 > Joint))
            {
                var (pa, pb) = (o + u * s0, o + u * s1);
                if (a.Top.At(pa) > a.Top.At(pb)) (pa, pb) = (pb, pa);
                valleys.Add(new Valley(first.Main, first.Plane, first.MainPlane, pa, pb, across)
                {
                    WingTop = a.Top, WingBottom = a.Bottom, MainTop = b.Top, MainKept = keptTop, MainCos = b.Cos,
                    WingPlan = me.Planes.GetValueOrDefault(first.Plane, []), MainPlan = it.Planes.GetValueOrDefault(first.MainPlane, []),
                });
            }
        }
        return new Junction(cuts, covered, seats, valleys);
    }

    /// <summary>
    /// How deep a main roof's structure is over its planes (decision 4301: what stays under a wing): its rafters and the purlins
    /// over them; its build-up's structure layer and those under it; without framing, its deck (or its lowest layer).
    /// </summary>
    public static double KeptDepth(Roof.Resolved r)
    {
        if (r.HasLayers)
        {
            var d = r.BaseLayerOffset;
            for (var i = 0; i <= StructureLayer(r) && i < r.Layers.Count; i++) d += r.Layers[i].Thickness;
            return d;
        }
        return r.Framed ? r.Rafter.D + (r.PurlinsOver ? r.PurlinSection.D : 0) : r.StructureDepth;
    }

    /// <summary>
    /// The roof's timber members as its parts are built from them (decisions 229, 4310): each with its part's key (numbered over
    /// all its members, as alone, so every part keeps its GlobalId) and its body as framed alone, the junction's cuts not yet made.
    /// Where the roof is trimmed to a main roof: a member left wholly in what is taken away goes; a truss's bottom chord, its webs
    /// and a collar tie that would pass under the seat (through the main roof's structure) go; a rafter or top chord cut by the seat
    /// is a jack rafter; each member's length is what is left of it (its longest point); and the valley boards come last.
    /// </summary>
    public static List<(RoofParts.Member Member, string Key, Solid Body)> Framing(Roof.Resolved r, RoofShape s, IModelView m, IReadOnlyList<RoofOpenings.Placed>? openings, Junction? j = null)
    {
        j ??= Of(r, s, m);
        var o = new List<(RoofParts.Member, string, Solid)>();
        if (!r.Framed) return o;
        if (openings != null) openings = j.Built(openings);
        var counts = new Dictionary<string, int>();
        var cutRings = Rings(j.Cuts);
        var seatTools = j.Seats.Select(x => (Seat: x, Tool: x.Tool)).ToList();
        foreach (var mb in RoofParts.Framing(r, s, openings))
        {
            if (mb.Body(mb.Role) is not { } body) continue;
            var group = mb.Truss >= 0 ? $"truss:{mb.Truss + 1}:{mb.Role}" : $"timber:{mb.Role}";
            var i = counts[group] = counts.GetValueOrDefault(group) + 1;
            var key = $"{group}:{i}";
            if (cutRings.Count == 0 && seatTools.Count == 0) { o.Add((mb, key, body)); continue; }
            var (t0, t1, seated) = Kept(mb, cutRings, seatTools);
            if (t1 - t0 < 1e-3) continue;
            if (seated && mb.Role is "web" or "bottomChord" or "collar") continue;
            var cut = mb.Path == null && (t0 > 1e-6 || t1 < 1 - 1e-6) ? mb with { A = mb.A + (mb.B - mb.A) * t0, B = mb.A + (mb.B - mb.A) * t1 } : mb;
            if (seated && mb.Role is "rafter" or "topChord") cut = cut with { Jack = true };
            o.Add((cut, key, body));
        }
        var spec = ValleySpec.Of(r.Roof);
        for (var k = 0; k < j.Valleys.Count; k++)
            if (Board(j.Valleys[k], spec) is { } board && board.Body("valleyBoard") is { } bb)
                o.Add((board, $"{ValleyBoardKey}{k + 1}", bb));
        return o;
    }

    /// <summary>
    /// The share of a member's centre line [0, 1] left by the cuts and the seats, as the longest piece of what is left of its
    /// four long edges together (so its longest point counts), and whether a seat took any of it.
    /// </summary>
    static (double T0, double T1, bool Seated) Kept(RoofParts.Member mb, List<Vec2[]> cutRings, List<(Seat Seat, Vec2[] Tool)> seats)
    {
        if (mb.Path != null) return (0, 1, false);
        var d = mb.B - mb.A;
        if (d.Length < 1e-9) return (0, 1, false);
        var dir = d.Normalized();
        var flat = new Vec2(d.X, d.Y).Length;
        var side = new Vec2(-dir.Y, dir.X) is var h && h.Length > 1e-6 ? h.Normalized().At(0) : new Vec3(1, 0, 0);
        var up = Vec3.Cross(side, dir) is var n && n.Z < 0 ? -n : n;
        var seated = false;
        var kept = new List<(double A, double B)>();
        foreach (var (sw, sd) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            // A sloped member's section stands in its vertical plane (its ends plumb): its edges over its centre line in plan, its
            // depth measured plumb; a steep one (a web, a post) by its section square to it.
            var off = side * (sw * mb.Width / 2) + (flat > 0.3 * d.Length ? new Vec3(0, 0, sd * mb.Depth / 2 * d.Length / flat) : up.Normalized() * (sd * mb.Depth / 2));
            var (p0, p1) = (mb.A + off, mb.B + off);
            var removed = new List<(double A, double B)>();
            foreach (var ring in cutRings) Polygon2.InsideIntervals([ring], p0.Xy, p1.Xy, 0, 1, removed);
            foreach (var (seat, tool) in seats)
            {
                var inside = new List<(double, double)>();
                Polygon2.InsideIntervals([tool], p0.Xy, p1.Xy, 0, 1, inside);
                foreach (var (s0, s1) in inside)
                {
                    double F(double t) { var q = p0 + (p1 - p0) * t; return q.Z - seat.At(q.Xy); }
                    var (f0, f1) = (F(s0), F(s1));
                    // Where the edge is under the seat's plane (linear along it).
                    double u0 = s0, u1 = s1;
                    if (f0 >= -1e-6 && f1 >= -1e-6) continue;
                    if (f0 < -1e-6 && f1 < -1e-6) { }
                    else if (f0 < -1e-6) u1 = s0 + (s1 - s0) * f0 / (f0 - f1);
                    else u0 = s0 + (s1 - s0) * f0 / (f0 - f1);
                    if (u1 - u0 > 1e-9) { removed.Add((u0, u1)); seated = true; }
                }
            }
            kept.AddRange(Polygon2.Outside(removed).Where(x => x.B - x.A > 1e-9));
        }
        // What is left of its edges taken together, in pieces: the longest is the member (a stub left apart from it, under a main
        // roof's eave, is not counted in its length).
        kept.Sort((x, y) => x.A.CompareTo(y.A));
        var pieces = new List<(double A, double B)>();
        foreach (var x in kept)
            if (pieces.Count > 0 && x.A <= pieces[^1].B + 1e-9) pieces[^1] = (pieces[^1].A, Math.Max(pieces[^1].B, x.B));
            else pieces.Add(x);
        return pieces.Count == 0 ? (0, 0, seated) : pieces.MaxBy(x => x.B - x.A) is var (lo, hi) ? (lo, hi, seated) : (0, 0, seated);
    }

    /// <summary>
    /// A valley's board (decision 4311): laid flat on the main roof's structure along the valley, from the valley line in towards
    /// the trimmed roof, as wide as the roof says and wider where the jack rafters' seats need it (their heels on it, 2 cm in, to
    /// the next centimetre); ending where the main roof's plane and the trimmed roof's plane end (the main eave, the wing's ridge).
    /// </summary>
    static RoofParts.Member? Board(Valley v, ValleySpec spec)
    {
        var t = spec.BoardThickness;
        var top = v.MainKept.Plus(t / v.MainCos);
        // The jacks' heels: where the wing's rafters' underside comes down to the board's top, a line along the valley.
        var g = v.WingBottom - top;
        var rise = g.A * v.Into.X + g.B * v.Into.Y;
        var heel = rise > 1e-9 ? -g.At(v.A) / rise : 0;
        var width = Math.Min(1.0, Math.Max(spec.BoardWidth, Math.Ceiling((heel + 0.02) * 100 - 1e-6) / 100));
        var u = (v.B - v.A).Normalized();
        var ring = Ccw([v.A - u * 2, v.B + u * 2, v.B + u * 2 + v.Into * width, v.A - u * 2 + v.Into * width]);
        foreach (var plan in new[] { v.WingPlan, v.MainPlan })
            if (plan.Length >= 3 && IsConvex(plan)) ring = [.. Convex(ring, plan)];
        if (ring.Length < 3 || Math.Abs(Polygon2.SignedArea(ring)) < 1e-4) return null;
        // Its ends along the valley on its centre line, from its outline's extent along it (its longest point).
        var (s0, s1) = (ring.Min(p => Vec2.Dot(p - v.A, u)), ring.Max(p => Vec2.Dot(p - v.A, u)));
        var mid = v.Into * (width / 2);
        Vec3 On(double s) { var p = v.A + u * s + mid; return p.At(v.MainKept.At(p) + t / v.MainCos / 2); }
        return new RoofParts.Member("valleyBoard", On(s0), On(s1), width, t)
        {
            Profile = [.. ring.Select(p => p.At(v.MainKept.At(p)))],
            Side = new Vec3(0, 0, t / v.MainCos),
        };
    }

    /// <summary>
    /// The trimmed roof's framing parts less what lies under its seats (decision 4310): its jack rafters' feet cut to sit on the
    /// valley boards, its ridge beam's end to sit on the main roof, and what is left of its trusses over the main roof's structure.
    /// The valley boards themselves are laid on the seats, not cut by them.
    /// </summary>
    public static List<GeometryPart> Seated(IReadOnlyList<GeometryPart> parts, IReadOnlyList<Seat> seats, ISolidBooleans booleans, List<string> diags)
    {
        static bool Framed(GeometryPart p) => PlanRoofs.Framing(p.Key) && p.Key?.StartsWith(ValleyBoardKey) != true;
        if (seats.Count == 0 || !parts.Any(Framed)) return parts.ToList();
        var framing = parts.Where(Framed).ToList();
        var bounds = framing.Select(p => Measure.Bounds(p.Solid)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
        if (bounds.Count == 0) return parts.ToList();
        var z0 = bounds.Min(b => b.Min.Z) - 0.1;
        var tools = new List<Solid>();
        foreach (var seat in seats)
        {
            var ring = seat.Tool;
            var top = ring.Select(p => p.At(seat.At(p))).ToList();
            var depth = top.Max(p => p.Z) - z0 + 0.1;
            if (depth > 0 && Prism.ExtrudeOriented(top, new Vec3(0, 0, -depth), "roof-seat") is { } tool) tools.Add(tool);
        }
        var cut = Less(framing, tools, booleans, diags, "where it sits on another roof").ToDictionary(p => p.Key!);
        return [.. parts.Where(p => !Framed(p) || cut.ContainsKey(p.Key!)).Select(p => Framed(p) ? cut[p.Key!] : p)];
    }

    /// <summary>Its sheet's thickness, and how far over the coverings' top it lies (m).</summary>
    const double FlashingThickness = 0.001, FlashingLift = 0.002;

    /// <summary>
    /// A valley's flashing (decision 4312): a metal valley folded along it, lying on the two coverings' top, half its width up each
    /// slope (measured along the slope, square to the valley), each half ending where its plane does.
    /// </summary>
    public static List<Solid> Flashing(Valley v, ValleySpec spec, string tag)
    {
        var o = new List<Solid>();
        var u = (v.B - v.A).Normalized();
        foreach (var (top, plans, into) in new[] { (v.WingTop, new[] { v.WingPlan, v.MainPlan }, v.Into), (v.MainTop.Plus(Tol), new[] { v.MainPlan }, -v.Into) })
        {
            var fall = top.A * into.X + top.B * into.Y;
            var across = spec.FlashingWidth / 2 / Math.Sqrt(1 + fall * fall);
            var ring = Ccw([v.A, v.B, v.B + into * across, v.A + into * across]);
            foreach (var plan in plans)
                if (plan.Length >= 3 && IsConvex(plan)) ring = [.. Convex(ring, plan)];
            if (ring.Length < 3 || Math.Abs(Polygon2.SignedArea(ring)) < 1e-5) continue;
            if (Prism.ExtrudeOriented([.. ring.Select(p => p.At(top.At(p) + FlashingLift))], new Vec3(0, 0, FlashingThickness), tag) is { } s) o.Add(s);
        }
        return o;
    }

    /// <summary>
    /// The roof's automatic downpipes less those whose gutter a roof trimmed to it took away (decision 4315): each such one moved to
    /// the nearest end of what is left of its gutter (0.3 m in), unless that part already has one or is under 0.6 m; else left out.
    /// </summary>
    public static List<(int Gutter, double Station, Entity? Element)> Drained(List<(int Gutter, double Station, Entity? Element)> outlets, IReadOnlyList<RoofParts.Gutter> gutters, IReadOnlyList<Cut> covered, List<string>? diags = null)
    {
        if (covered.Count == 0 || outlets.Count == 0) return outlets;
        var gone = Rings(covered);
        // What is left of each gutter (stations along it), and whether an outlet is under the wing.
        var left = new Dictionary<int, List<(double A, double B)>>();
        List<(double A, double B)> Left(int gi)
        {
            if (left.TryGetValue(gi, out var known)) return known;
            var g = gutters[gi];
            var inside = new List<(double A, double B)>();
            foreach (var ring in gone) Polygon2.InsideIntervals([ring], g.A.Xy, g.B.Xy, 0, 1, inside);
            return left[gi] = [.. Polygon2.Outside(inside).Select(x => (x.A * g.Length, x.B * g.Length))];
        }
        bool Under(int gi, double s) => gutters[gi].Length > 1e-9 && Left(gi).All(x => s < x.A - 1e-6 || s > x.B + 1e-6);
        var under = outlets.Select(x => Under(x.Gutter, x.Station)).ToArray();
        var o = new List<(int Gutter, double Station, Entity? Element)>();
        for (var k = 0; k < outlets.Count; k++)
        {
            var x = outlets[k];
            if (!under[k]) { o.Add(x); continue; }
            // One placed as an element stays where it was placed: the roof says its gutter is gone there.
            if (x.Element != null)
            {
                Junction.Say(diags, "A downpipe's gutter is under a roof joined to this one, and gone there: move the downpipe along its gutter.");
                o.Add(x);
                continue;
            }
            bool Drains((double A, double B) part, (int Gutter, double Station, Entity? Element) y) => y.Gutter == x.Gutter && y.Station >= part.A - 1e-6 && y.Station <= part.B + 1e-6;
            var near = Left(x.Gutter).Where(p => p.B - p.A >= 0.6).OrderBy(p => Math.Min(Math.Abs(p.A - x.Station), Math.Abs(p.B - x.Station))).Cast<(double A, double B)?>().FirstOrDefault();
            if (near is not { } part || o.Any(y => Drains(part, y)) || outlets.Where((_, i) => !under[i]).Any(y => Drains(part, y)))
            {
                Junction.Say(diags, "A downpipe whose gutter is under a roof joined to this one is left out.");
                continue;
            }
            o.Add((x.Gutter, Math.Abs(part.A - x.Station) < Math.Abs(part.B - x.Station) ? part.A + 0.3 : part.B - 0.3, null));
        }
        return o;
    }

    /// <summary>A ring counter-clockwise.</summary>
    static Vec2[] Ccw(IReadOnlyList<Vec2> ring)
    {
        var pts = ring.ToList();
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
        return Polygon2.SignedArea(pts) < 0 ? [.. Enumerable.Reverse(pts)] : [.. pts];
    }

    /// <summary>Whether a counter-clockwise ring is convex (collinear corners allowed).</summary>
    static bool IsConvex(IReadOnlyList<Vec2> ring)
    {
        for (var i = 0; i < ring.Count; i++)
            if (Vec2.Cross(ring[(i + 1) % ring.Count] - ring[i], ring[(i + 2) % ring.Count] - ring[(i + 1) % ring.Count]) < -1e-9) return false;
        return true;
    }
}
