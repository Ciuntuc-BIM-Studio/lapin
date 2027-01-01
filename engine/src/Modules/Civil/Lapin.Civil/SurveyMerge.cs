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
        readonly List<(List<Vec3> Delta, double Band, Vec2 Min, Vec2 Max)> _shifts = [];

        /// <summary>The surveys' edges where they lie on the older ground, at the surveys' heights.</summary>
        public List<List<Vec3>> Edges { get; } = [];

        /// <param name="patches">The surveys over the terrain.</param>
        /// <param name="ground">The older ground as it is without them, in model heights (z − <paramref name="datum"/>).</param>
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
                        var step = Math.Clamp(patch.Band / 4, 0.25, 2);
                        var delta = new List<Vec3>();
                        foreach (var p in Dense(piece, step, _ => true))
                            if (At(ground, p.Xy) is { } g) delta.Add(new Vec3(p.X, p.Y, p.Z - datum - g));
                        if (delta.Count < 2) continue;
                        _shifts.Add((delta, patch.Band, new Vec2(delta.Min(p => p.X) - patch.Band, delta.Min(p => p.Y) - patch.Band), new Vec2(delta.Max(p => p.X) + patch.Band, delta.Max(p => p.Y) + patch.Band)));
                    }
            }
        }

        /// <summary>The ground's height at a point, or a hair beside it: an end on the ground's own edge may fall just off it.</summary>
        static double? At(Terrain g, Vec2 p)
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

        /// <summary>The nearest edge within its band: how far, its band, and how much the ground rises there; null outside every band.</summary>
        (double Distance, double Band, double Rise)? Nearest(Vec2 p)
        {
            (double Distance, double Band, double Rise)? best = null;
            foreach (var (delta, band, lo, hi) in _shifts)
            {
                if (!In(p, lo, hi)) continue;
                var (d, v) = FeatureLines.Nearest(delta, p);
                if (d < band && (best == null || d < best.Value.Distance)) best = (d, band, v);
            }
            return best;
        }

        /// <summary>How much the older ground rises at a point to meet the nearest survey: all of it at its edge, none at the band's end.</summary>
        public double RiseAt(Vec2 p) => Nearest(p) is { } n ? n.Rise * FeatureLines.Shepard(n.Distance, n.Band) : 0;

        /// <summary>Lines the older ground holds, ended at the surveys and bent with the ground beside them; the seam gets a corner where one meets it.</summary>
        public List<IReadOnlyList<Vec3>> Cut(List<IReadOnlyList<Vec3>> lines)
        {
            if (lines.Count == 0) return lines;
            var step = _shifts.Count > 0 ? Math.Clamp(_shifts.Min(s => s.Band) / 4, 0.25, 2) : 1;
            var bent = lines.Select(l => Dense(l, step, p => Nearest(p) != null).Select(p => p with { Z = p.Z + RiseAt(p.Xy) }).ToList());
            var n = Edges.Count;
            var split = FeatureLines.Split([.. Edges, .. bent], out int _);
            Edges.Clear();
            Edges.AddRange(split.Take(n));
            var o = new List<IReadOnlyList<Vec3>>();
            foreach (var l in split.Skip(n))
            {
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
            foreach (var (delta, band, lo, hi) in _shifts)
            {
                if (Math.Max(a.X, b.X) < lo.X || Math.Min(a.X, b.X) > hi.X || Math.Max(a.Y, b.Y) < lo.Y || Math.Min(a.Y, b.Y) > hi.Y) continue;
                if (FeatureLines.Nearest(delta, a).Distance < band || FeatureLines.Nearest(delta, b).Distance < band) return false;
                for (var i = 0; i < delta.Count; i++) if (Polyline2.SegmentDistance(delta[i].Xy, a, b) < band) return false;
            }
            return !Inside(a) && !Inside(b);
        }

        /// <summary>Points the older ground gets in the bands, so that it bends smoothly where it has few of its own (a sixth of the band apart).</summary>
        public List<Vec3> Band(Terrain ground, double datum, IReadOnlyList<Vec3> kept)
        {
            var o = new List<Vec3>();
            foreach (var (delta, band, lo, hi) in _shifts)
            {
                var h = Math.Clamp(band / 6, 0.25, 2);
                var near = kept.Where(p => In(p.Xy, lo, hi)).Concat(o).Select(p => ((long)Math.Floor(p.X / (h / 2)), (long)Math.Floor(p.Y / (h / 2)))).ToHashSet();
                for (var x = Math.Floor(lo.X / h) * h; x <= hi.X; x += h)
                    for (var y = Math.Floor(lo.Y / h) * h; y <= hi.Y; y += h)
                    {
                        if (o.Count > 40000) return o;
                        var p = new Vec2(x, y);
                        if (Nearest(p) is not { } n || n.Distance <= h / 4 || near.Contains(((long)Math.Floor(x / (h / 2)), (long)Math.Floor(y / (h / 2)))) || Inside(p)) continue;
                        if (ground.ElevationAt(x, y) is not { } g) continue;
                        o.Add(new Vec3(x, y, g + datum + RiseAt(p)));
                        near.Add(((long)Math.Floor(x / (h / 2)), (long)Math.Floor(y / (h / 2))));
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
                if (Below(m, t.Id).Contains(survey.Id)) throw new CommandException($"„{t.Name}” already wins over „{survey.Name}”: undo that first.");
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

    /// <summary>The terrains a survey wins over, and those they win over in turn.</summary>
    static HashSet<string> Below(IModelView m, string id)
    {
        var o = new HashSet<string>();
        var next = new Stack<string>([id]);
        while (next.TryPop(out var x))
            foreach (var y in m.Get(x) is { } e ? OverOf(e) : []) if (o.Add(y)) next.Push(y);
        return o;
    }

    /// <summary>A terrain given another's place (its other half after a split, the one it was merged into): the surveys over it follow.</summary>
    public static void Follow(ICommandContext ctx, string was, string now, bool keep)
    {
        foreach (var s in Surveys(ctx.Model, was).ToList())
        {
            var over = OverOf(s).SelectMany(x => x != was ? [x] : keep ? new[] { was, now } : [now]).Where(x => x != s.Id).Distinct().ToList();
            var attrs = s.CloneAttrs();
            if (over.Count > 0) attrs[OverKey] = new JsonArray([.. over.Select(x => (JsonNode)x)]); else { attrs.Remove(OverKey); attrs.Remove(BandKey); }
            ctx.Replace(s.With(attrs: attrs));
        }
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
            // A survey cut by a later one shows the ones under it a changed edge: on until nothing changes (no two win over each other).
            var queue = new Queue<string>(next.Distinct());
            for (var n = 0; n < 1000 && queue.TryDequeue(out var id); n++)
                if (ctx.Model.Get(id) is { } t && Terrains.IsTerrain(t) && Refresh(ctx, t))
                    foreach (var x in OverOf(t)) if (!queue.Contains(x)) queue.Enqueue(x);
            return result;
        }
    }
}
