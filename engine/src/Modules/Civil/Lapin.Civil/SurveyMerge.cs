using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// A survey laid over a terrain that was there before it (issue #293, step 4): a terrain of its own that wins inside its outline.
/// It names the terrains it wins over (<see cref="OverKey"/>) and how wide a band round it they bend in to meet it
/// (<see cref="BandKey"/>). The older terrain keeps every point, line and triangle it has: it only holds, derived, the outlines
/// of the surveys over it (<see cref="Derived"/>), and its surface is built without the ground inside them, its heights in the
/// band carried to the survey's edge and faded out across it. The survey deleted, or its tie undone, the old ground is whole again.
/// It is ground better measured, not earthwork: the older terrain's existing surface is cut alike, so no cut or fill comes of it.
/// </summary>
public static class SurveyMerge
{
    /// <summary>On the survey: the ids of the terrains it wins over.</summary>
    public const string OverKey = "surveyOver";
    /// <summary>On the survey: how far outside its outline the older ground bends to meet it (m).</summary>
    public const string BandKey = "surveyBand";
    /// <summary>On the older terrain, derived: [{id, band, rings: [[[x, y, z]…]…]}], z in its own surveyed heights.</summary>
    public const string Derived = "surveys";

    public const double DefaultBand = 5, MinBand = 0.5, MaxBand = 500;

    /// <summary>The terrains a survey wins over, as it names them (one deleted since may be among them).</summary>
    public static List<string> OverOf(Entity e) => [.. (e.Attrs[OverKey] as JsonArray)?.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>() ?? []];

    public static double BandOf(Entity e) => Math.Clamp(e.NumOrNull(BandKey) ?? DefaultBand, MinBand, MaxBand);

    /// <summary>The surveys that win over a terrain.</summary>
    public static IEnumerable<Entity> Surveys(IModelView m, string terrainId) => Terrains.All(m).Where(t => t.Id != terrainId && OverOf(t).Contains(terrainId));

    public sealed record Patch(string Id, double Band, List<List<Vec3>> Rings);

    /// <summary>The surveys a terrain holds over it.</summary>
    public static List<Patch> Of(Entity terrain)
    {
        var o = new List<Patch>();
        foreach (var item in (terrain.Attrs[Derived] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var rings = (item["rings"] as JsonArray)?.OfType<JsonArray>().Select(r => PointLists.Xyz(r).ToList()).Where(r => r.Count >= 3).ToList() ?? [];
            if (rings.Count > 0) o.Add(new Patch((string?)item["id"] ?? "", Math.Clamp(Json.Number(item["band"]) ?? DefaultBand, MinBand, MaxBand), rings));
        }
        return o;
    }

    /// <summary>
    /// The ground the surveys over a terrain took, in plan: each outline with the holes in it (a ring inside an odd number of the
    /// others is a hole). A platform of the older terrain brings no fill there: the survey's ground is not its to raise.
    /// </summary>
    public static List<(List<Vec2> Outline, List<IReadOnlyList<Vec2>> Holes)> Footprints(Entity terrain)
    {
        var o = new List<(List<Vec2>, List<IReadOnlyList<Vec2>>)>();
        foreach (var patch in Of(terrain))
        {
            var rings = patch.Rings.Select(r => r.Select(p => p.Xy).ToList()).ToList();
            int Depth(int i) => rings.Where((r, j) => j != i && Polygon2.Contains(r, rings[i][0])).Count();
            var outer = Enumerable.Range(0, rings.Count).Where(i => Depth(i) % 2 == 0).ToList();
            foreach (var i in outer)
                o.Add((rings[i], [.. Enumerable.Range(0, rings.Count).Where(j => Depth(j) == Depth(i) + 1 && Polygon2.Contains(rings[i], rings[j][0])).Select(j => (IReadOnlyList<Vec2>)rings[j])]));
        }
        return o;
    }

    static double R(double v) => Math.Round(v, 6);

    /// <summary>The edge of a surface as closed rings (its outline, and round each of its holes).</summary>
    static List<List<Vec3>> Rings(Terrain t)
    {
        var next = new Dictionary<int, List<int>>();
        foreach (var (a, b) in t.Boundary()) (next.TryGetValue(a, out var l) ? l : next[a] = []).Add(b);
        var rings = new List<List<Vec3>>();
        foreach (var start in next.Keys.ToList())
            while (next[start].Count > 0)
            {
                var ring = new List<Vec3>();
                var v = start;
                while (next.TryGetValue(v, out var on) && on.Count > 0)
                {
                    ring.Add(t.Tin.Points[v]);
                    v = on[^1];
                    on.RemoveAt(on.Count - 1);
                }
                if (ring.Count >= 3) rings.Add(ring);
            }
        return rings;
    }

    /// <summary>The <see cref="Derived"/> outlines of a terrain worked out again from the surveys over it; whether they changed.</summary>
    static bool Refresh(ICommandContext ctx, Entity terrain)
    {
        var datum = terrain.Num("datum");
        var list = new JsonArray();
        foreach (var s in Surveys(ctx.Model, terrain.Id))
        {
            // The survey's ground as measured: what is designed on it later is not the older ground's concern.
            var rings = Rings(Terrains.Existing(s));
            if (rings.Count == 0) continue;
            list.Add((JsonNode)new JsonObject
            {
                ["id"] = s.Id, ["band"] = BandOf(s),
                ["rings"] = new JsonArray([.. rings.Select(r => (JsonNode)new JsonArray([.. r.Select(p => (JsonNode)new JsonArray(p.X, p.Y, R(p.Z + datum)))]))]),
            });
        }
        if ((list.Count > 0 ? list.ToJsonString() : null) == terrain.Attrs[Derived]?.ToJsonString()) return false;
        var attrs = terrain.CloneAttrs();
        if (list.Count > 0) attrs[Derived] = list; else attrs.Remove(Derived);
        ctx.Replace(terrain.With(attrs: attrs));
        return true;
    }

    /// <summary>
    /// Where the surveys meet the older ground, to build its surface by: what of it goes (inside them), the seam it ends at, and how
    /// its heights bend to it. Heights are the older terrain's surveyed ones.
    /// </summary>
    public sealed class Seam
    {
        readonly List<(List<List<Vec2>> Rings, Vec2 Min, Vec2 Max)> _inside = [];
        readonly List<Reach> _reaches = [];

        /// <summary>The surveys' edges where they lie on the older ground, at the surveys' heights.</summary>
        public List<List<Vec3>> Edges { get; } = [];

        /// <summary>An edge with its band, in short pieces filed by the plan cells (a band wide) they reach: each end's place and height, and how much the ground rises there.</summary>
        sealed class Reach
        {
            public readonly double Band;
            public readonly Dictionary<(int, int), List<(Vec3 A, Vec3 B, double RiseA, double RiseB)>> Cells = [];
            readonly (int X, int Y) _min, _max;

            public Reach(List<(Vec3 P, double Rise)> line, double band)
            {
                Band = band;
                for (var i = 0; i + 1 < line.Count; i++)
                {
                    var ((a, ra), (b, rb)) = (line[i], line[i + 1]);
                    for (var x = Cell(Math.Min(a.X, b.X) - band); x <= Cell(Math.Max(a.X, b.X) + band); x++)
                        for (var y = Cell(Math.Min(a.Y, b.Y) - band); y <= Cell(Math.Max(a.Y, b.Y) + band); y++)
                            (Cells.TryGetValue((x, y), out var l) ? l : Cells[(x, y)] = []).Add((a, b, ra, rb));
                }
                _min = (Cells.Keys.Min(c => c.Item1), Cells.Keys.Min(c => c.Item2));
                _max = (Cells.Keys.Max(c => c.Item1), Cells.Keys.Max(c => c.Item2));
            }

            public int Cell(double v) => (int)Math.Floor(v / Band);

            /// <summary>The cells a line passes through, of those the edge reaches: a piece of the edge within a band of it is filed in one of them.</summary>
            public IEnumerable<(int, int)> Along(Vec2 a, Vec2 b)
            {
                if (a.X > b.X) (a, b) = (b, a);
                var slope = b.X - a.X < 1e-12 ? 0 : (b.Y - a.Y) / (b.X - a.X);
                for (var x = Math.Max(Cell(a.X), _min.X); x <= Math.Min(Cell(b.X), _max.X); x++)
                {
                    // The part of the line in this column.
                    var (y0, y1) = b.X - a.X < 1e-12 ? (a.Y, b.Y)
                        : (a.Y + slope * (Math.Max(a.X, x * Band) - a.X), a.Y + slope * (Math.Min(b.X, (x + 1) * Band) - a.X));
                    for (var y = Math.Max(Cell(Math.Min(y0, y1) - 1e-9), _min.Y); y <= Math.Min(Cell(Math.Max(y0, y1) + 1e-9), _max.Y); y++) yield return (x, y);
                }
            }
        }

        /// <param name="patches">The surveys over the terrain.</param>
        /// <param name="ground">The older ground as it is without them, worked as the surface built, in model heights (z − <paramref name="datum"/>).</param>
        /// <param name="datum">The older terrain's.</param>
        public Seam(IEnumerable<Patch> patches, Terrain ground, double datum)
        {
            foreach (var patch in patches)
            {
                var all = patch.Rings.SelectMany(r => r).ToList();
                var (lo, hi) = (new Vec2(all.Min(p => p.X), all.Min(p => p.Y)), new Vec2(all.Max(p => p.X), all.Max(p => p.Y)));
                _inside.Add(([.. patch.Rings.Select(r => r.Select(p => p.Xy).ToList())], lo, hi));
                foreach (var ring in patch.Rings)
                    foreach (var piece in FeatureLines.Clip([.. ring, ring[0]], ground))
                    {
                        Edges.Add(piece);
                        // How much the ground must rise to meet the edge, all along it: the older ground is not straight between its corners.
                        var line = new List<(Vec3, double)>();
                        foreach (var p in Dense(piece, Step(patch.Band), _ => true))
                            if (At(ground, p.Xy) is { } g) line.Add((p, p.Z - datum - g));
                        if (line.Count >= 2) _reaches.Add(new Reach(line, patch.Band));
                    }
            }
        }

        static double Step(double band) => Math.Clamp(band / 4, 0.25, 2);

        /// <summary>The ground's height at a point, or a hair beside it: an end on the ground's own edge may fall just off it.</summary>
        internal static double? At(Terrain g, Vec2 p)
        {
            if (g.ElevationAt(p.X, p.Y) is { } z) return z;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
                if (g.ElevationAt(p.X + dx * 1e-6, p.Y + dy * 1e-6) is { } near) return near;
            return null;
        }

        static List<Vec3> Dense(IReadOnlyList<Vec3> line, double step, Func<Vec2, bool> wanted)
        {
            var o = new List<Vec3> { line[0] };
            for (var i = 0; i + 1 < line.Count; i++)
            {
                var (a, b) = (line[i], line[i + 1]);
                var n = Math.Max(1, (int)Math.Ceiling((b.Xy - a.Xy).Length / step));
                // The ones wanted, and the first past them on each side, where the line is as it was.
                var at = Enumerable.Range(0, n + 1).Select(k => a + (b - a) * ((double)k / n)).ToList();
                var on = at.Select(p => wanted(p.Xy)).ToList();
                for (var k = 1; k < n; k++) if (on[k - 1] || on[k] || on[k + 1]) o.Add(at[k]);
                o.Add(b);
            }
            return o;
        }

        static bool In(Vec2 p, Vec2 lo, Vec2 hi) => p.X >= lo.X && p.X <= hi.X && p.Y >= lo.Y && p.Y <= hi.Y;

        /// <summary>Whether a survey has ground at a point (a hole in it has none: the older ground stays there).</summary>
        public bool Inside(Vec2 p) => _inside.Any(s => In(p, s.Min, s.Max) && s.Rings.Count(r => Polygon2.Contains(r, p)) % 2 == 1);

        /// <summary>The nearest edge within its band: how far, its band, the edge's height (surveyed) and how much the ground rises there; null outside every band.</summary>
        (double Distance, double Band, double Edge, double Rise)? Nearest(Vec2 p)
        {
            (double Distance, double Band, double Edge, double Rise)? best = null;
            foreach (var reach in _reaches)
            {
                if (!reach.Cells.TryGetValue((reach.Cell(p.X), reach.Cell(p.Y)), out var near)) continue;
                foreach (var (a, b, ra, rb) in near)
                {
                    var d = b.Xy - a.Xy;
                    var len2 = Vec2.Dot(d, d);
                    var t = len2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(p - a.Xy, d) / len2, 0, 1);
                    var dist = (p - (a.Xy + d * t)).Length;
                    if (dist < reach.Band && (best == null || dist < best.Value.Distance)) best = (dist, reach.Band, a.Z + (b.Z - a.Z) * t, ra + (rb - ra) * t);
                }
            }
            return best;
        }

        /// <summary>A point of the older ground (model heights, as worked) bent to the nearest survey: at its edge the edge's height, from there on less and less, past the band as it was.</summary>
        public Vec3 Bend(Vec3 p, double datum) => Nearest(p.Xy) is not { } n ? p
            : n.Distance < 1e-6 ? p with { Z = n.Edge - datum } : p with { Z = p.Z + n.Rise * FeatureLines.Shepard(n.Distance, n.Band) };

        /// <summary>Lines the older ground holds, ended at the surveys, with corners enough in the bands to bend there; the seam gets a corner where one meets it. Their heights are their own still.</summary>
        public List<IReadOnlyList<Vec3>> Cut(List<IReadOnlyList<Vec3>> lines)
        {
            if (lines.Count == 0) return lines;
            var step = _reaches.Count > 0 ? Step(_reaches.Min(r => r.Band)) : 1;
            var dense = lines.Select(l => Dense(l, step, p => Nearest(p) != null)).ToList();
            var n = Edges.Count;
            var split = FeatureLines.Split([.. Edges, .. dense], out int _);
            Edges.Clear();
            Edges.AddRange(split.Take(n));
            var o = new List<IReadOnlyList<Vec3>>();
            for (var k = n; k < split.Count; k++)
            {
                // A corner made at the edge has the edge's height: its own line's again, bent with the rest later.
                var l = split[k].Select(p => p with { Z = FeatureLines.Nearest(dense[k - n], p.Xy).Value }).ToList();
                List<Vec3>? run = null;
                for (var i = 0; i + 1 < l.Count; i++)
                {
                    if (Inside((l[i].Xy + l[i + 1].Xy) * 0.5)) { run = null; continue; }
                    if (run == null) o.Add(run = [l[i]]);
                    run.Add(l[i + 1]);
                }
            }
            return o;
        }

        /// <summary>Whether a piece of the older ground between two points is out of the surveys' reach, so it stays as it is.</summary>
        public bool Clear(Vec2 a, Vec2 b)
        {
            foreach (var reach in _reaches)
                foreach (var cell in reach.Along(a, b))
                    if (reach.Cells.TryGetValue(cell, out var near) && near.Any(s => Polyline2.SegmentDistance(a, s.A.Xy, s.B.Xy) < reach.Band || Polyline2.SegmentDistance(b, s.A.Xy, s.B.Xy) < reach.Band
                        || Polyline2.SegmentDistance(s.A.Xy, a, b) < reach.Band || Polyline2.SegmentDistance(s.B.Xy, a, b) < reach.Band)) return false;
            return !Inside(a) && !Inside(b);
        }

        /// <summary>Points the older ground gets in the bands (model heights), so that it bends smoothly where it has few of its own (a sixth of the band apart).</summary>
        public List<Vec3> Band(Terrain ground, double datum, IEnumerable<Vec3> kept)
        {
            var o = new List<Vec3>();
            var own = kept.ToList();
            foreach (var reach in _reaches)
            {
                var h = Math.Clamp(reach.Band / 6, 0.25, 2);
                (long, long) Key(double x, double y) => ((long)Math.Floor(x / (h / 2)), (long)Math.Floor(y / (h / 2)));
                var taken = own.Concat(o).Where(p => reach.Cells.ContainsKey((reach.Cell(p.X), reach.Cell(p.Y)))).Select(p => Key(p.X, p.Y)).ToHashSet();
                // Only the cells the edge reaches, never the whole box round a large survey.
                foreach (var (cx, cy) in reach.Cells.Keys.Order())
                    for (var i = (long)Math.Ceiling(cx * reach.Band / h); i * h < (cx + 1) * reach.Band; i++)
                        for (var j = (long)Math.Ceiling(cy * reach.Band / h); j * h < (cy + 1) * reach.Band; j++)
                        {
                            if (o.Count > 40000) return o;
                            var p = new Vec2(i * h, j * h);
                            if (taken.Contains(Key(p.X, p.Y)) || Nearest(p) is not { } n || n.Distance <= h / 4 || Inside(p) || ground.ElevationAt(p.X, p.Y) is not { } g) continue;
                            o.Add(Bend(new Vec3(p.X, p.Y, g), datum));
                            taken.Add(Key(p.X, p.Y));
                        }
            }
            return o;
        }

        /// <summary>A triangulation of the older ground without what lies under the surveys.</summary>
        public Tin Without(Tin tin)
        {
            var kept = tin.Triangles.Where(t =>
            {
                var (a, b, c) = (tin.Points[t.A], tin.Points[t.B], tin.Points[t.C]);
                return !Inside(new Vec2((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3));
            }).ToList();
            return kept.Count == tin.Triangles.Count ? tin : Tin.Compact(tin.Points, kept);
        }
    }

    /// <summary>What a terrain says of the surveys over it: what stands on the ground they replaced is not moved onto them.</summary>
    public static IEnumerable<string> Notes(Entity terrain, IModelView m)
    {
        var patches = Of(terrain);
        if (patches.Count == 0) yield break;
        var names = string.Join(", ", patches.Select(p => m.Get(p.Id)?.Name ?? "a survey"));
        if (Terrains.Of(terrain).Tin.Triangles.Count == 0) { yield return $"The surveys over it ({names}) cover the whole terrain: nothing of it shows."; yield break; }
        var rings = patches.Select(p => p.Rings.Select(r => r.Select(v => v.Xy).ToList()).ToList()).ToList();
        bool Inside(Vec2 p) => rings.Any(s => s.Count(r => Polygon2.Contains(r, p)) % 2 == 1);
        var lost = Terrains.Pads(m, terrain.Id).Count(p => ArcOutline.BuiltOf(p).Any(Inside));
        if (lost > 0) yield return $"{lost} platform(s) of this terrain lie where a survey took its place ({names}): draw them again on the survey.";
    }

    /// <summary>Whether two terrains have ground in the same place.</summary>
    static bool Meet(Terrain a, Terrain b)
    {
        bool Any(Terrain x, Terrain y) => x.Tin.Triangles.Any(t => { var (p, q, r) = (x.Tin.Points[t.A], x.Tin.Points[t.B], x.Tin.Points[t.C]); return y.ElevationAt((p.X + q.X + r.X) / 3, (p.Y + q.Y + r.Y) / 3) != null; });
        return Any(a, b) || Any(b, a) || Rings(a).Any(r => FeatureLines.Clip([.. r, r[0]], b).Count > 0);
    }

    /// <summary>Whether a survey has ground where a terrain has.</summary>
    public static bool Lies(Entity survey, Entity terrain) => Meet(Terrains.Uncut(survey), Terrains.Uncut(terrain));

    /// <summary>
    /// A survey put over terrains, in place of those it was over; with them, the surveys already over each: the last one put wins.
    /// None: it is a terrain like the others again. Refused when it lies over none of a terrain asked, or when that one wins over it.
    /// </summary>
    public static Entity Put(ICommandContext ctx, Entity survey, IReadOnlyList<string> over, double? band)
    {
        var m = ctx.Model;
        var attrs = survey.CloneAttrs();
        if (over.Count == 0) { attrs.Remove(OverKey); attrs.Remove(BandKey); }
        else
        {
            if (band is { } w && !(w >= MinBand && w <= MaxBand)) throw new CommandException($"The blend band is between {MinBand} and {MaxBand} m wide.");
            var was = OverOf(survey);
            var all = new List<string>();
            var ground = Terrains.Uncut(survey);
            foreach (var id in over.Distinct())
            {
                var t = Terrains.Require(m, id);
                if (t.Id == survey.Id) throw new CommandException("A terrain cannot win over itself.");
                if (Below(m, t.Id).Contains(survey.Id)) throw Already(t, survey);
                if (!Lies(survey, t)) throw new CommandException($"„{survey.Name}” does not lie over „{t.Name}”.");
                all.Add(t.Id);
                // A survey put before this one over the same ground gives way to it where they meet.
                if (!was.Contains(t.Id)) all.AddRange(Surveys(m, t.Id).Where(s => s.Id != survey.Id && !Below(m, s.Id).Contains(survey.Id) && Meet(ground, Terrains.Uncut(s))).Select(s => s.Id));
            }
            attrs[OverKey] = new JsonArray([.. all.Distinct().Select(x => (JsonNode)x)]);
            attrs[BandKey] = band ?? survey.NumOrNull(BandKey) ?? DefaultBand;
        }
        var made = survey.With(attrs: attrs);
        ctx.Replace(made);
        return made;
    }

    static CommandException Already(Entity over, Entity under) => new($"„{over.Name}” already wins over „{under.Name}”: undo that first.");

    /// <summary>The terrains a survey wins over, and those they win over in turn.</summary>
    static HashSet<string> Below(IModelView m, string id)
    {
        var o = new HashSet<string>();
        var next = new Stack<string>([id]);
        while (next.TryPop(out var x))
            foreach (var y in m.Get(x) is { } e ? OverOf(e) : []) if (o.Add(y)) next.Push(y);
        return o;
    }

    /// <summary>
    /// A terrain split: the surveys over it are over the halves they lie on, and each half over what it lies on of what the whole one won over.
    /// A half the survey does not lie on is bent by it no more: a split inside the blend band but past the survey's outline leaves that half
    /// as it was, a small step along the split line where the band had bent it (the halves are whole again when merged).
    /// </summary>
    public static void FollowSplit(ICommandContext ctx, string was, string other)
    {
        foreach (var s in Surveys(ctx.Model, was).ToList())
            Write(ctx, s, [.. OverOf(s).Append(other).Where(id => (id != was && id != other) || Lies(s, ctx.Model.Get(id)!))], s.NumOrNull(BandKey));
        foreach (var half in new[] { was, other }.Select(id => ctx.Model.Get(id)!).Where(t => OverOf(t).Count > 0).ToList())
            Write(ctx, half, [.. OverOf(half).Where(id => ctx.Model.Get(id) is { } t && Lies(half, t))], half.NumOrNull(BandKey));
    }

    /// <summary>
    /// Terrains merged into the first: it wins over what any of them won over, and the surveys over any of them win over it. Refused
    /// when a terrain left out of the merge lies between them, over one and under another: it would win over the merged one and give way to it.
    /// </summary>
    public static void FollowMerge(ICommandContext ctx, IReadOnlyList<Entity> merged)
    {
        var ids = merged.Select(t => t.Id).ToHashSet();
        var first = merged[0].Id;
        if (merged.All(t => OverOf(t).Count == 0) && !Terrains.All(ctx.Model).Any(t => OverOf(t).Any(ids.Contains))) return;
        var over = Terrains.All(ctx.Model).Where(t => !ids.Contains(t.Id) && OverOf(t).Any(ids.Contains)).ToList();
        foreach (var s in over)
            Write(ctx, s, OverOf(s).Select(x => ids.Contains(x) ? first : x), s.NumOrNull(BandKey));
        Write(ctx, ctx.Model.Get(first)!, merged.SelectMany(OverOf).Where(x => !ids.Contains(x)), merged.Select(t => t.NumOrNull(BandKey)).FirstOrDefault(w => w != null));
        var below = Below(ctx.Model, first);
        if (over.FirstOrDefault(t => below.Contains(t.Id)) is { } between) throw Already(between, merged.First(t => OverOf(between).Contains(t.Id)));
    }

    static void Write(ICommandContext ctx, Entity survey, IEnumerable<string> over, double? band)
    {
        var all = over.Distinct().ToList();
        var attrs = survey.CloneAttrs();
        if (all.Count > 0) { attrs[OverKey] = new JsonArray([.. all.Select(x => (JsonNode)x)]); attrs[BandKey] = band ?? DefaultBand; }
        else { attrs.Remove(OverKey); attrs.Remove(BandKey); }
        ctx.Replace(survey.With(attrs: attrs));
    }

    public static void Register(IModuleRegistry r)
    {
        // catalogue description: A terrain put over older ones as a better survey: {id, over: [terrain ids] (empty: none, as any terrain again), band (m, how far outside it the older ground bends to meet it; 5)}.
        r.Command("surveyOver", "Survey over terrain", (ctx, a) =>
        {
            var s = Terrains.Require(ctx.Model, (string?)a["id"]);
            var over = a["over"] is JsonArray arr ? arr.Select(x => (string?)x).OfType<string>().ToList() : a["over"] is JsonValue ? [(string)a["over"]!] : OverOf(s).Where(x => ctx.Model.Get(x) != null).ToList();
            var made = Put(ctx, s, over, Json.Number(a["band"]));
            return new JsonObject { ["id"] = made.Id, ["over"] = new JsonArray([.. OverOf(made).Select(x => (JsonNode)x)]) };
        });
        r.Service<ICommandFollowUp>(new FollowUp());
    }

    /// <summary>After every command, in its undo step: a terrain whose surveys came, went or changed gets their outlines again.</summary>
    sealed class FollowUp : ICommandFollowUp
    {
        static readonly string[] Keys = ["points", "faces", "existingPoints", "existingFaces", "breaklines", "datum", Terrains.BoundaryKey, Terrains.BoundaryArcs, OverKey, BandKey, Derived];

        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            List<string>? next = null;
            foreach (var ch in edit.EntityChanges)
            {
                if ((ch.After ?? ch.Before) is not { } t || !Terrains.IsTerrain(t)) continue;
                if (ch.Before is { } b && ch.After is { } n && Keys.All(k => b.Attrs[k]?.ToJsonString() == n.Attrs[k]?.ToJsonString())) continue;
                next ??= [];
                if (ch.After != null) next.Add(t.Id);
                foreach (var x in new[] { ch.Before, ch.After }) if (x != null) next.AddRange(OverOf(x));
            }
            if (next == null) return result;
            // A survey cut by a later one shows the ones under it a changed edge: each terrain once, after those that win over it.
            var changed = next.ToHashSet();
            var all = Terrains.All(ctx.Model).ToDictionary(t => t.Id, t => OverOf(t));
            var above = all.Keys.ToDictionary(x => x, x => all.Count(o => o.Value.Contains(x)));
            var ready = new Queue<string>(above.Where(x => x.Value == 0).Select(x => x.Key));
            var done = 0;
            while (ready.TryDequeue(out var id))
            {
                done++;
                var moved = changed.Contains(id) && Refresh(ctx, ctx.Model.Get(id)!);
                foreach (var x in all[id].Distinct().Where(above.ContainsKey))
                {
                    if (moved) changed.Add(x);
                    if (--above[x] == 0) ready.Enqueue(x);
                }
            }
            // Two that win over each other come of no command here: refused, never left half done.
            if (done < all.Count && above.First(x => x.Value > 0).Key is var stuck)
                throw Already(ctx.Model.Get(all.First(o => above[o.Key] > 0 && o.Value.Contains(stuck)).Key)!, ctx.Model.Get(stuck)!);
            return result;
        }
    }
}
