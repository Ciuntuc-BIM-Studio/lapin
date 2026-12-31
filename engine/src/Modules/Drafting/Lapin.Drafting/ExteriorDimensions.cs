using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// A building's exterior dimensions on a plan, made at once (forum topic 78), beside the rooms' (decision 249). The plan's
/// cut finds the facades: a face of a wall is outside when, a hair in front of it, a ray escapes the building (the
/// openings' boxes close the walls' gaps, so a ray never leaves a room through a window); the outside faces in line one
/// after another, their gaps an opening's, are one facade. Each facade gets parallel strings outside it, in the order the
/// user's rules give (<see cref="DimensionRules"/>), from the wall outward:
/// <list type="bullet">
/// <item>details: the facade's corners and every opening's jambs;</item>
/// <item>openings: from the facade's start to each opening's centre, to its end (the object spacing);</item>
/// <item>axes: from the start to every grid axis that crosses the facade, to the end;</item>
/// <item>rooms: the thicknesses of the walls that meet the facade from inside and the distances between them;</item>
/// <item>overall: the whole facade.</item>
/// </list>
/// Every point holds on what it measures (a wall's face or axis, an opening's place in its wall, a grid axis), so the
/// strings follow the model as any dimension does. A facade dimensioned again has its strings made anew; the user's own
/// dimensions stay.
/// </summary>
public static class ExteriorDimensions
{
    /// <summary>The attribute that says which string of a facade a dimension is (<see cref="DimensionRules.ExteriorKinds"/>).</summary>
    public const string Key = "exteriorString";
    /// <summary>The attribute listing the walls of the facade a string dimensions.</summary>
    public const string WallsKey = "facadeWalls";

    /// <summary>The shortest face (m) a facade is made of; the shortest facade dimensioned.</summary>
    const double MinEdge = 0.05, MinRun = 0.5;
    /// <summary>Points this close (m) along a string are one.</summary>
    const double Same = 1e-3;

    /// <summary>One facade: its line (points <c>O + U·s</c>, outside towards <c>N</c>), from <c>S0</c> to <c>S1</c>, its walls and how deep they are.</summary>
    public sealed record Facade(Vec2 O, Vec2 U, Vec2 N, double S0, double S1, HashSet<string> Walls, double Depth)
    {
        /// <summary>The facade's walls that run across it, an end of theirs one of its faces (forum topic 584): met from inside as any wall is.</summary>
        public HashSet<string> Across { get; init; } = [];
        public Vec2 At(double s) => O + U * s;
        public double C => Vec2.Dot(O, N);
    }

    sealed record Seg(Vec2 A, Vec2 B, string Element, string? Key, object Loop);

    static bool Blocks(string cls) => cls is IfcClass.Wall or IfcClass.Column;

    /// <summary>
    /// Whether a part of an element's cut makes its faces: any part, or measured to the core its core's (an element drawn
    /// without its core, or with no layers: every part).
    /// </summary>
    static bool Measures(IModelView m, ViewDrawing d, DPolygon p, string measureTo, Dictionary<string, string?> cores)
    {
        if (measureTo != "core") return true;
        if (!cores.TryGetValue(p.Element, out var key))
        {
            key = LayerSets.BandsOf(m, p.Element)?.Where(b => b.Core).Select(b => $"layer:{b.Index}").FirstOrDefault();
            if (key != null && !d.Cuts.Any(q => q.Element == p.Element && q.Key == key)) key = null;
            cores[p.Element] = key;
        }
        return key == null || p.Key == key;
    }

    /// <summary>Whether a part of an element's cut is its core (or the element has no core drawn): what "measure to the core" measures.</summary>
    internal static bool MeasuresCore(IModelView m, ViewDrawing d, DPolygon p, Dictionary<string, string?> cores) => Measures(m, d, p, "core", cores);

    /// <summary>The facades on <paramref name="d"/> (a plan): of <paramref name="wallIds"/>' faces, or every wall's.</summary>
    public static List<Facade> Facades(IModelView m, ViewDrawing d, IReadOnlyList<WallOpening> openings, string measureTo, IReadOnlyCollection<string>? wallIds)
    {
        var cores = new Dictionary<string, string?>();
        bool Measured(DPolygon p) => Measures(m, d, p, measureTo, cores);

        var segs = new List<Seg>();
        foreach (var poly in d.Cuts.Where(p => Blocks(p.Class)))
            foreach (var l in poly.Loops)
                for (var i = 0; i < l.Length; i++) segs.Add(new Seg(l[i], l[(i + 1) % l.Length], poly.Element, poly.Key, l));
        // The openings' boxes in plan, closing the walls' gaps.
        var boxes = openings.Select(o => (O: o, Box: Box(o))).Where(b => b.Box.Count == 4).ToList();
        foreach (var (o, box) in boxes)
            for (var i = 0; i < 4; i++) segs.Add(new Seg(box[i], box[(i + 1) % 4], o.OpeningId, null, box));

        bool Escapes(Vec2 p, Vec2 dir, Seg self)
        {
            foreach (var s in segs)
            {
                if (ReferenceEquals(s.Loop, self.Loop)) continue;
                // Measured to the core: the wall's own finishes do not hide it.
                if (measureTo == "core" && s.Element == self.Element && s.Key != self.Key) continue;
                if (Ray(p, dir, s.A, s.B)) return false;
            }
            return true;
        }

        var outside = new List<(Seg S, Vec2 N)>();
        foreach (var poly in d.Cuts.Where(p => p.Class == IfcClass.Wall && (wallIds == null || wallIds.Contains(p.Element)) && Measured(p)))
            foreach (var l in poly.Loops)
            {
                var ccw = Polygon2.SignedArea(l) > 0;
                for (var i = 0; i < l.Length; i++)
                {
                    var (a, b) = (l[i], l[(i + 1) % l.Length]);
                    var e = b - a;
                    if (e.Length < MinEdge) continue;
                    var u = e.Normalized();
                    var n = ccw ? new Vec2(u.Y, -u.X) : new Vec2(-u.Y, u.X);
                    var self = new Seg(a, b, poly.Element, poly.Key, l);
                    var votes = 0;
                    foreach (var t in new[] { 0.25, 0.5, 0.75 })
                    {
                        var p = a + e * t + n * 1e-4;
                        if (new[] { 0.0, 35, -35, 70, -70 }.Any(deg => Escapes(p, Turn(n, deg), self))) votes++;
                    }
                    if (votes >= 2) outside.Add((self, n));
                }
            }

        // Faces in line, outside the same way, one after another (a gap an opening's): one facade.
        var o2 = new List<Facade>();
        var groups = new List<List<(Seg S, Vec2 N)>>();
        foreach (var f in outside)
        {
            var g = groups.FirstOrDefault(g => Vec2.Dot(g[0].N, f.N) > 0.9999 && Math.Abs(Vec2.Dot(f.S.A - g[0].S.A, g[0].N)) < 0.002);
            if (g == null) groups.Add([f]); else g.Add(f);
        }
        foreach (var g in groups)
        {
            var n = g[0].N;
            var u = new Vec2(-n.Y, n.X);
            var c = Vec2.Dot(g[0].S.A, n);
            var spans = g.Select(f => { var (sa, sb) = (Vec2.Dot(f.S.A, u), Vec2.Dot(f.S.B, u)); return (Lo: Math.Min(sa, sb), Hi: Math.Max(sa, sb), f.S.Element); }).OrderBy(x => x.Lo).ToList();
            bool Bridged(double lo, double hi) => boxes.Any(b =>
            {
                var ss = b.Box.Select(q => Vec2.Dot(q, u)).ToList();
                var ns = b.Box.Select(q => Vec2.Dot(q, n)).ToList();
                return ss.Min() <= lo + 0.05 && ss.Max() >= hi - 0.05 && ns.Max() >= c - 0.05 && ns.Min() <= c + 0.05;
            });
            var runs = new List<(double Lo, double Hi, HashSet<string> Walls)>();
            foreach (var sp in spans)
            {
                if (runs.Count > 0 && (sp.Lo <= runs[^1].Hi + 0.002 || Bridged(runs[^1].Hi, sp.Lo)))
                {
                    runs[^1] = (runs[^1].Lo, Math.Max(runs[^1].Hi, sp.Hi), runs[^1].Walls);
                    runs[^1].Walls.Add(sp.Element);
                }
                else runs.Add((sp.Lo, sp.Hi, [sp.Element]));
            }
            foreach (var (lo, hi, walls) in runs)
            {
                if (hi - lo < MinRun) continue;
                // How deep the facade's walls are: the farthest face of theirs along it, inside. A wall running across the facade
                // (its end one of the facade's faces: a garage's front wall through to the side wall's outer face, forum topic 584)
                // is as deep as it is long, so it is left out: the facade is as deep as its walls along it, and the walls across
                // are read behind it as walls meeting it (Crossers).
                var across = walls.Where(w => Across(m, w, u)).ToHashSet();
                var deep = across.Count < walls.Count ? walls.Where(w => !across.Contains(w)).ToHashSet() : walls;
                if (deep == walls) across.Clear();
                var depth = 0.0;
                foreach (var poly in d.Cuts.Where(p => deep.Contains(p.Element) && Measured(p)))
                    foreach (var l in poly.Loops)
                        for (var i = 0; i < l.Length; i++)
                        {
                            var (a, b) = (l[i], l[(i + 1) % l.Length]);
                            if ((b - a).Length < 0.1 || Math.Abs(Vec2.Cross((b - a).Normalized(), u)) > 0.01) continue;
                            depth = Math.Max(depth, c - Vec2.Dot(a, n));
                        }
                o2.Add(new Facade(n * c, u, n, lo, hi, walls, depth) { Across = across });
            }
        }
        return o2;
    }

    /// <summary>Whether a wall's axis runs across a facade along <paramref name="u"/> (more than 45° off it); a wall with no axis does not.</summary>
    static bool Across(IModelView m, string wall, Vec2 u) =>
        m.Get(wall) is { } e && e.Attrs["end"] is JsonArray && Dimensions.Frame(e) is { } fr && Math.Abs(Vec2.Cross(fr.U, u)) > Math.Sqrt(0.5);

    static Vec2 Turn(Vec2 v, double deg)
    {
        var r = deg * Math.PI / 180;
        return new Vec2(v.X * Math.Cos(r) - v.Y * Math.Sin(r), v.X * Math.Sin(r) + v.Y * Math.Cos(r));
    }

    /// <summary>Whether a ray from <paramref name="p"/> along <paramref name="dir"/> meets the segment.</summary>
    static bool Ray(Vec2 p, Vec2 dir, Vec2 a, Vec2 b)
    {
        var e = b - a;
        var den = Vec2.Cross(dir, e);
        if (Math.Abs(den) < 1e-12) return false;
        var t = Vec2.Cross(a - p, e) / den;
        var s = Vec2.Cross(a - p, dir) / den;
        return t > 1e-9 && s >= -1e-9 && s <= 1 + 1e-9;
    }

    /// <summary>An opening's box in plan: its width along the wall by the wall's thickness (empty when it has none).</summary>
    static List<Vec2> Box(WallOpening o)
    {
        var w = new Vec2(o.Right.X - o.Left.X, o.Right.Y - o.Left.Y);
        if (w.Length < 1e-6 || o.Corners.Count == 0) return [];
        var u = w.Normalized();
        var n = u.Perp;
        var pts = o.Corners.Select(q => new Vec2(q.X, q.Y)).ToList();
        var (t0, t1) = (pts.Min(q => Vec2.Dot(q, u)), pts.Max(q => Vec2.Dot(q, u)));
        var (n0, n1) = (pts.Min(q => Vec2.Dot(q, n)), pts.Max(q => Vec2.Dot(q, n)));
        if (n1 - n0 < 1e-6) return [];
        return [u * t0 + n * n0, u * t1 + n * n0, u * t1 + n * n1, u * t0 + n * n1];
    }

    /// <summary>A wall (or column) the facade's inside meets: its faces along the facade (with their directions), its axis there.</summary>
    sealed record Crosser(string Element, double Lo, Vec2 LoDir, double Hi, Vec2 HiDir, double? Axis);

    /// <summary>What meets the facade from inside: crossing a line just inside its walls' inner faces, in order along it.</summary>
    static List<Crosser> Crossers(IModelView m, ViewDrawing d, Facade f, string measureTo)
    {
        var probe = f.C - f.Depth - 0.02;
        var hits = new Dictionary<string, List<(double S, Vec2 Dir)>>();
        var cores = new Dictionary<string, string?>();
        foreach (var poly in d.Cuts.Where(p => Blocks(p.Class) && (!f.Walls.Contains(p.Element) || f.Across.Contains(p.Element))))
        {
            if (!Measures(m, d, poly, measureTo, cores)) continue;
            foreach (var l in poly.Loops)
                for (var i = 0; i < l.Length; i++)
                {
                    var (a, b) = (l[i], l[(i + 1) % l.Length]);
                    var (da, db) = (Vec2.Dot(a, f.N) - probe, Vec2.Dot(b, f.N) - probe);
                    if (da * db > 0 || Math.Abs(da - db) < 1e-12) continue;
                    var x = a + (b - a) * (da / (da - db));
                    (hits.TryGetValue(poly.Element, out var h) ? h : hits[poly.Element] = []).Add((Vec2.Dot(x, f.U), (b - a).Normalized()));
                }
        }
        var o = new List<Crosser>();
        foreach (var (el, h) in hits)
        {
            var (lo, hi) = (h.MinBy(x => x.S), h.MaxBy(x => x.S));
            if (hi.S < f.S0 - 0.01 || lo.S > f.S1 + 0.01 || hi.S - lo.S < 1e-3) continue;
            double? axis = null;
            if (m.Get(el) is { } e && Dimensions.Frame(e) is { } fr && e.Attrs["end"] is JsonArray)
            {
                var den = Vec2.Dot(fr.U, f.N);
                if (Math.Abs(den) > 0.1) axis = Vec2.Dot(fr.O + fr.U * ((f.C - Vec2.Dot(fr.O, f.N)) / den), f.U);
            }
            o.Add(new Crosser(el, lo.S, lo.Dir, hi.S, hi.Dir, axis));
        }
        return o.OrderBy(c => c.Lo).ToList();
    }

    /// <summary>A string's points as they are gathered: where along the facade, the point, what it holds on, and which wins when two fall together (lower first).</summary>
    sealed class Points(Facade f)
    {
        readonly List<(double S, Vec2 P, DimEndRef? Ref, int Rank)> pts = [];
        public void Add(double s, Vec2 p, DimEndRef? r, int rank = 1)
        {
            if (s < f.S0 - Same || s > f.S1 + Same) return;
            pts.Add((s, p, r, rank));
        }
        public List<(Vec2 P, DimEndRef? Ref)> Done()
        {
            var o = new List<(double S, Vec2 P, DimEndRef? Ref, int Rank)>();
            foreach (var x in pts.OrderBy(x => x.S).ThenBy(x => x.Rank))
            {
                if (o.Count > 0 && x.S - o[^1].S < Same) { if (x.Rank < o[^1].Rank) o[^1] = x; continue; }
                o.Add(x);
            }
            return o.Select(x => (x.P, x.Ref)).ToList();
        }
    }

    /// <summary>Facades facing the same way within this (cos 0.5°) are one building side (forum topic 415).</summary>
    const double SideParallel = 0.99996192306;

    /// <summary>The building sides: the facades facing the same way (within 0.5°), each side's in order along it.</summary>
    public static List<List<Facade>> Sides(IReadOnlyList<Facade> facades)
    {
        var o = new List<List<Facade>>();
        foreach (var f in facades)
        {
            var g = o.FirstOrDefault(g => Vec2.Dot(g[0].N, f.N) >= SideParallel);
            if (g == null) o.Add([f]); else g.Add(f);
        }
        foreach (var g in o) g.Sort((a, b) => Vec2.Dot(a.At(a.S0), g[0].U).CompareTo(Vec2.Dot(b.At(b.S0), g[0].U)));
        return o;
    }

    /// <summary>
    /// The facades' strings on the plan; how many facades and strings. The strings this made before for those walls go first.
    /// Each facade's strings (in sides mode, each side's) are one group (forum topic 415, D3); <paramref name="sides"/>: only the
    /// facades facing those ways (a live run, D4); <paramref name="keepPlace"/>: the groups made again stand where the old ones
    /// stood from their walls; <paramref name="settings"/>: the run's own rules, kept on the strings.
    /// </summary>
    public static (int Facades, int Strings) Add(ICommandContext ctx, Entity view, IReadOnlyCollection<string>? wallIds, DimensionRules rules, ViewDrawing? drawing, double tolerance,
        IReadOnlyList<Vec2>? sides = null, bool keepPlace = false, JsonNode? settings = null, PlanRegions.Scope? scope = null)
    {
        var m = ctx.Model;
        bool Facing(Vec2 n) => sides == null || sides.Any(s => Vec2.Dot(s, n) >= 0.99985);
        // Kept to a plan region (decision 4783): only the strings a run in that region made; a run of some walls of the whole plan
        // leaves a region's strings to the region (a whole run, every string of the plan, takes them too).
        bool Mine(Entity a) => scope != null ? a.Str(PlanRegions.ScopeKey) == scope.Region.Id : wallIds == null && sides == null || a.Str(PlanRegions.ScopeKey) == null;
        var olds = m.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && a.Str("viewId") == view.Id && a.Str(Key) != null && Mine(a)
                     && (wallIds == null || (a.Attrs[WallsKey] as JsonArray ?? []).Any(w => wallIds.Contains((string?)w ?? "")))
                     && (sides == null || DimensionGroups.LieOf(a.Attrs) is { } lie && Facing(lie.N))).ToList();
        // What the user set on the old strings' segments (hidden, a text, a value moved, arrows: forum topic 415) goes to the
        // segments made again that hold on the same two things; what they did to the groups, to the groups made again.
        var kept = DimensionSegments.Collect(olds);
        var regen = DimensionGroups.Regen.Of(olds, "exterior", keepPlace, settings);
        foreach (var old in olds) ctx.Remove(old.Id);
        if (drawing == null) return (0, 0);
        var storey = view.Str("storeyId");
        // The openings of the plan's storey, and of the storeys its regions show (decision 4731).
        var storeys = PlanRegions.Of(m, view.Id).Select(r => PlanRegions.OtherStorey(m, view, r)?.Id).OfType<string>().Append(storey).ToHashSet();
        var openings = ctx.Services.All<IWallOpenings>().SelectMany(s => s.Openings(m)).Where(o => storey == null || o.StoreyId == null || storeys.Contains(o.StoreyId)).ToList();
        // In a region showing another storey, its facades are that storey's as the region draws it: the plan round it is another floor.
        var from = scope is { OtherStorey: true } ? PlanRegions.Clip(drawing, [scope.Loop], inside: true) : drawing;
        var facades = Facades(m, from, openings, rules.MeasureTo, wallIds).Where(f => Facing(f.N)).ToList();
        if (scope != null) facades = Within(facades, scope);
        var scale = view.NumOrNull("scale") ?? 100;
        var grids = m.OfClass(IfcClass.Grid).SelectMany(g => Grids.Axes(g).Select(ax => (Grid: g.Id, Ax: ax))).ToList();
        var (made, count) = (0, 0);
        var mm = scale / 1000;

        bool Write(string kind, Vec2 at, IEnumerable<string> walls, List<(Vec2 P, DimEndRef? Ref)> pts, Vec2? dir, DimensionGroups.Regen.Target group)
        {
            // A kind the user took out of the group is theirs now; the points they took out stay out.
            if (group.Skips(kind)) return false;
            pts = group.Filter(kind, pts);
            var attrs = new JsonObject
            {
                ["viewId"] = view.Id, ["at"] = new JsonArray(at.X, at.Y), [Key] = kind,
                [WallsKey] = new JsonArray(walls.Distinct().Order(StringComparer.Ordinal).Select(w => (JsonNode)JsonValue.Create(w)!).ToArray()),
            };
            if (dir is { } u) attrs["dir"] = new JsonArray(u.X, u.Y);
            if (rules.DimStyle != null) attrs["dimStyle"] = rules.DimStyle;
            if (scope != null) attrs[PlanRegions.ScopeKey] = scope.Region.Id;
            Dimensions.Write(attrs, pts);
            DimensionSegments.Carry(kept, attrs);
            group.Finish(attrs, kind);
            ctx.Add(new Entity(ctx.NewId(), IfcClass.Annotation, "Exterior dimension", attrs, "DIMENSION"));
            return true;
        }

        // Today's strings, facade by facade, unless the rules ask for building sides (forum topic 415).
        var sideMode = rules.AlignSides || rules.Has("building");
        if (!sideMode)
        {
            foreach (var f in facades)
            {
                var strings = FacadeStrings(m, drawing, f, rules, openings, grids, tolerance, all: false);
                var group = regen.For(ctx, f.N, f.Walls);
                var wrote = 0;
                for (var k = 0; k < strings.Count; k++)
                    if (Write(strings[k].Kind, f.At((f.S0 + f.S1) / 2) + f.N * ((rules.Offset + k * rules.Spacing) * mm), f.Walls, strings[k].Pts, null, group)) wrote++;
                if (wrote > 0) made++;
                count += wrote;
            }
            return (made, count);
        }

        foreach (var side in Sides(facades))
        {
            var (u, n) = (side[0].U, side[0].N);
            var outer = side.Max(f => f.C);
            var walls = side.SelectMany(f => f.Walls).ToList();
            double S(Vec2 p) => Vec2.Dot(p, u);
            var lo = side.MinBy(f => S(f.At(f.S0)))!;
            var hi = side.MaxBy(f => S(f.At(f.S1)))!;
            var mid = (S(lo.At(lo.S0)) + S(hi.At(hi.S1))) / 2;
            var strings = new List<(string Kind, List<(Vec2 P, DimEndRef? Ref)> Pts, Facade? Of)>();
            if (rules.AlignSides)
            {
                // One chain per kind along the whole side: every facade's points, the outer facade's winning where two fall together.
                var per = side.Select(f => (F: f, Strings: FacadeStrings(m, drawing, f, rules, openings, grids, tolerance, all: true))).ToList();
                foreach (var kind in rules.Order.Where(k => k != "building"))
                {
                    // A kind no facade has more of than its ends gives no chain (the steps say the ends).
                    if (kind != "overall" && !per.Any(x => x.Strings.Any(s => s.Kind == kind && s.Pts.Count >= 3))) continue;
                    var all = per.SelectMany(x => x.Strings.Where(s => s.Kind == kind).SelectMany(s => s.Pts.Select(p => (p.P, p.Ref, x.F.C))))
                        .OrderBy(p => S(p.P)).ThenByDescending(p => p.C).ToList();
                    var pts = new List<(Vec2 P, DimEndRef? Ref)>();
                    double? last = null;
                    foreach (var (p, r, _) in all)
                    {
                        if (last is { } l && S(p) - l < Same) continue;
                        pts.Add((p, r));
                        last = S(p);
                    }
                    if (pts.Count >= 2) strings.Add((kind, pts, null));
                }
            }
            else
                foreach (var f in side)
                    strings.AddRange(FacadeStrings(m, drawing, f, rules, openings, grids, tolerance, all: false).Select(s => (s.Kind, s.Pts, (Facade?)f)));

            // The whole side, held on its outermost corners at each end.
            List<(Vec2 P, DimEndRef? Ref)>? building = null;
            if (rules.Has("building"))
            {
                var (a, b) = (lo.At(lo.S0), hi.At(hi.S1));
                building = [(a, Dimensions.Associate(m, "plan", drawing, a, tolerance, u)), (b, Dimensions.Associate(m, "plan", drawing, b, tolerance, u))];
                // The steps of a side with one step say what the building says.
                if (side.Count == 1) strings.RemoveAll(s => s.Kind == "overall");
            }

            // A string whose points are all in a string inside it says nothing more (totals excepted).
            for (var i = strings.Count - 1; i >= 0; i--)
            {
                var (kind, pts, of) = strings[i];
                if (kind == "overall") continue;
                if (strings.Take(i).Any(t => t.Of == of && t.Kind != "overall" && pts.All(p => t.Pts.Any(q => Math.Abs(S(q.P) - S(p.P)) < Same))))
                    strings.RemoveAt(i);
            }

            var line = outer + rules.Offset * mm;
            var wrote = 0;
            // The side's group (on one line), else each facade's; the building string in the group whose last line it follows.
            DimensionGroups.Regen.Target? outermost = null;
            if (rules.AlignSides)
            {
                outermost = regen.For(ctx, n, walls);
                for (var k = 0; k < strings.Count; k++)
                    if (Write(strings[k].Kind, u * mid + n * (outer + (rules.Offset + k * rules.Spacing) * mm), walls, strings[k].Pts, u, outermost)) wrote++;
                if (strings.Count > 0) line = outer + (rules.Offset + strings.Count * rules.Spacing) * mm;
            }
            else
                foreach (var f in side)
                {
                    var mine = strings.Where(s => s.Of == f).ToList();
                    var group = regen.For(ctx, n, f.Walls);
                    for (var k = 0; k < mine.Count; k++)
                    {
                        var c = f.C + (rules.Offset + k * rules.Spacing) * mm;
                        if (Write(mine[k].Kind, u * ((f.S0 + f.S1) / 2) + n * c, f.Walls, mine[k].Pts, null, group)) wrote++;
                        if (c + rules.Spacing * mm > line + 1e-9 || outermost == null) outermost = group;
                        line = Math.Max(line, c + rules.Spacing * mm);
                    }
                }
            if (building != null && Write("building", u * mid + n * line, walls, building, u, outermost ?? regen.For(ctx, n, walls))) wrote++;
            if (wrote > 0) made += side.Count;
            count += wrote;
        }
        return (made, count);
    }

    /// <summary>
    /// The facades cut to a plan region's outline (decision 4783): each the stretches of it inside the outline, read just inside its
    /// walls' face (a region drawn to the walls' outer faces holds them); a stretch shorter than a facade dimensioned is left out.
    /// </summary>
    static List<Facade> Within(List<Facade> facades, PlanRegions.Scope scope)
    {
        var o = new List<Facade>();
        foreach (var f in facades)
        {
            var len = f.S1 - f.S0;
            if (len < MinRun) continue;
            foreach (var (t0, t1) in scope.Inside(f.At(f.S0) - f.N * 0.01, f.At(f.S1) - f.N * 0.01))
                if ((t1 - t0) * len >= MinRun) o.Add(f with { S0 = f.S0 + t0 * len, S1 = f.S0 + t1 * len });
        }
        return o;
    }

    /// <summary>
    /// One facade's strings, in the rules' order (the building's left out: it is the side's): each kind's points. A string that
    /// says no more than the facade's ends is left out (the overall says it), unless <paramref name="all"/> (a side's chain gathers them).
    /// </summary>
    static List<(string Kind, List<(Vec2 P, DimEndRef? Ref)> Pts)> FacadeStrings(IModelView m, ViewDrawing drawing, Facade f, DimensionRules rules,
        IReadOnlyList<WallOpening> openings, List<(string Grid, Axis Ax)> grids, double tolerance, bool all)
    {
        var crossers = rules.Has("rooms") || rules.MeasureTo == "axes" ? Crossers(m, drawing, f, rules.MeasureTo) : [];
        (Vec2 P, DimEndRef? Ref) Corner(double s) { var p = f.At(s); return (p, Dimensions.Associate(m, "plan", drawing, p, tolerance, f.U)); }
        (Vec2 P, DimEndRef? Ref) End(bool first)
        {
            var s = first ? f.S0 : f.S1;
            if (rules.MeasureTo == "axes")
            {
                // The wall closing the facade at that end, by its axis.
                var c = first ? crossers.FirstOrDefault() : crossers.LastOrDefault();
                if (c is { Axis: { } ax } && (first ? c.Lo <= f.S0 + 0.01 : c.Hi >= f.S1 - 0.01) && Dimensions.HoldOnAxis(m, c.Element, f.At(ax)) is { } r) return (f.At(ax), r);
            }
            return Corner(s);
        }
        void Ends(Points pts, bool corners)
        {
            var (a, b) = corners ? (Corner(f.S0), Corner(f.S1)) : (End(true), End(false));
            pts.Add(Vec2.Dot(a.P, f.U), a.P, a.Ref, 0);
            pts.Add(Vec2.Dot(b.P, f.U), b.P, b.Ref, 0);
        }
        var mine = openings.Where(o => f.Walls.Contains(o.WallId) && o.Width >= rules.MinOpening - 1e-9).Select(o =>
        {
            var (l, r) = (new Vec2(o.Left.X, o.Left.Y), new Vec2(o.Right.X, o.Right.Y));
            return (O: o, Sl: Vec2.Dot(l, f.U), Sr: Vec2.Dot(r, f.U));
        }).Where(x => (x.Sl + x.Sr) / 2 > f.S0 && (x.Sl + x.Sr) / 2 < f.S1).ToList();

        var strings = new List<(string Kind, List<(Vec2 P, DimEndRef? Ref)> Pts)>();
        foreach (var kind in rules.Order)
        {
            var pts = new Points(f);
            switch (kind)
            {
                case "details":
                    Ends(pts, true);
                    foreach (var (o, sl, sr) in mine)
                        foreach (var s in new[] { sl, sr })
                            pts.Add(s, f.At(s), Dimensions.HoldOnOpening(m, o.OpeningId, f.At(s), f.N));
                    break;
                case "openings":
                    Ends(pts, false);
                    foreach (var (o, sl, sr) in mine)
                    {
                        var p = f.At((sl + sr) / 2);
                        pts.Add((sl + sr) / 2, p, Dimensions.HoldOnOpening(m, o.OpeningId, p));
                    }
                    break;
                case "axes":
                    Ends(pts, false);
                    foreach (var (grid, ax) in grids)
                    {
                        var den = Vec2.Dot(ax.B - ax.A, f.N);
                        if ((ax.B - ax.A).Length < 1e-9 || Math.Abs(den) / (ax.B - ax.A).Length < 0.1) continue;
                        var p = ax.A + (ax.B - ax.A) * ((f.C - Vec2.Dot(ax.A, f.N)) / den);
                        pts.Add(Vec2.Dot(p, f.U), p, Dimensions.HoldOnGrid(grid, ax, p), 0);
                    }
                    break;
                case "rooms":
                    Ends(pts, false);
                    foreach (var c in crossers)
                    {
                        if (rules.MeasureTo == "axes" && c.Axis is { } ax) { pts.Add(ax, f.At(ax), Dimensions.HoldOnAxis(m, c.Element, f.At(ax))); continue; }
                        pts.Add(c.Lo, f.At(c.Lo), Dimensions.HoldOn(m, "plan", drawing, c.Element, f.At(c.Lo), c.LoDir));
                        pts.Add(c.Hi, f.At(c.Hi), Dimensions.HoldOn(m, "plan", drawing, c.Element, f.At(c.Hi), c.HiDir));
                    }
                    break;
                case "overall":
                    Ends(pts, false);
                    break;
                default:
                    continue;
            }
            var done = pts.Done();
            // A string that says no more than the whole facade is left out (the overall string says it).
            if (done.Count < 2 || (!all && kind != "overall" && done.Count < 3)) continue;
            strings.Add((kind, done));
        }
        return strings;
    }
}
