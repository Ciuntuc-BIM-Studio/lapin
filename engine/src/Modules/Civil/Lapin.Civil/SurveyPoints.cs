using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// The points a terrain was surveyed by (issue #293, step 3): each with its name, code, precision and the place it was shot at, kept
/// beside the surface's own points, so that one can be turned off and on again. Whether a point is on is not stored: it is when the
/// surface has a point where it was shot, so an edit of the terrain by any other tool never leaves the two telling different things.
/// Turned on, a point comes back as surveyed.
/// </summary>
public static class SurveyPoints
{
    /// <summary>On a terrain: [{name, at: [x, y, elevation], code, sigmaH?, sigmaZ?, float?, line?}], the elevations as the terrain's points have them.</summary>
    public const string Key = "surveyPoints";
    /// <summary>On a terrain: how high the geoid is over the ellipsoid (m), as typed at the import and taken off its heights.</summary>
    public const string Undulation = "undulation";
    /// <summary>Two points at one place (m).</summary>
    const double Same = 1e-3;

    /// <summary>A surveyed point; <see cref="Line"/>: the line of codes it was shot on, which held the surface at the import (<see cref="Holding"/>: still does).</summary>
    public sealed record Row(string Name, Vec3 At, string Code, double? SigmaH, double? SigmaZ, bool Float, string? Line)
    {
        public JsonObject ToJson()
        {
            var o = new JsonObject { ["name"] = Name, ["at"] = new JsonArray(Math.Round(At.X, 6), Math.Round(At.Y, 6), Math.Round(At.Z, 6)), ["code"] = Code };
            if (SigmaH is { } h) o["sigmaH"] = h;
            if (SigmaZ is { } z) o["sigmaZ"] = z;
            if (Float) o["float"] = true;
            if (Line != null) o["line"] = Line;
            return o;
        }
    }

    public static List<Row> Of(Entity terrain) =>
        [.. (terrain.Attrs[Key] as JsonArray ?? []).OfType<JsonObject>().Where(o => o["at"] is JsonArray { Count: 3 } at && at.All(v => Json.Number(v) != null)).Select(o =>
        {
            var at = (JsonArray)o["at"]!;
            return new Row((string?)o["name"] ?? "", new Vec3(Json.Number(at[0])!.Value, Json.Number(at[1])!.Value, Json.Number(at[2])!.Value), (string?)o["code"] ?? "",
                Json.Number(o["sigmaH"]), Json.Number(o["sigmaZ"]), o["float"] is JsonValue f && f.TryGetValue<bool>(out var b) && b, (string?)o["line"]);
        })];

    public static void Write(JsonObject attrs, IReadOnlyCollection<Row> rows)
    {
        if (rows.Count > 0) attrs[Key] = new JsonArray([.. rows.Select(r => (JsonNode)r.ToJson())]); else attrs.Remove(Key);
    }

    /// <summary>The terrain's points by place, to the millimetre; asked with the cells round one too, so a rounding never parts two.</summary>
    sealed class Places
    {
        readonly Dictionary<(long, long), List<int>> _at = [];
        readonly IReadOnlyList<Vec3> _pts;
        static long K(double v) => (long)Math.Floor(v / Same);
        public Places(IReadOnlyList<Vec3> pts)
        {
            _pts = pts;
            for (var i = 0; i < pts.Count; i++)
                (_at.TryGetValue((K(pts[i].X), K(pts[i].Y)), out var l) ? l : _at[(K(pts[i].X), K(pts[i].Y))] = []).Add(i);
        }
        public IEnumerable<int> Near(Vec3 p)
        {
            for (var x = K(p.X) - 1; x <= K(p.X) + 1; x++)
                for (var y = K(p.Y) - 1; y <= K(p.Y) + 1; y++)
                    if (_at.TryGetValue((x, y), out var l))
                        foreach (var i in l)
                            if (Math.Abs(_pts[i].X - p.X) <= Same && Math.Abs(_pts[i].Y - p.Y) <= Same) yield return i;
        }
    }

    /// <summary>
    /// The surface's points each row stands for (none: it is off). Of several shot at one place each has its own, told by its height;
    /// one whose height was changed since has the point there all the same, and several raised together keep their order.
    /// </summary>
    static List<List<int>> On(List<Row> rows, IReadOnlyList<Vec3> pts)
    {
        var places = new Places(pts);
        var o = rows.Select(_ => new List<int>()).ToList();
        var taken = new HashSet<int>();
        // At its own height: one each while there are enough; where the surface holds one for several, it is all theirs.
        List<int> Exact(int k) => [.. places.Near(rows[k].At).Where(i => Math.Abs(pts[i].Z - rows[k].At.Z) <= Same)];
        for (var k = 0; k < rows.Count; k++)
            if (Exact(k) is { Count: > 0 } there) o[k].Add(there.Where(i => taken.Add(i)).Cast<int?>().FirstOrDefault() ?? there[0]);
        // The others by the points left at their place.
        var left = Enumerable.Range(0, rows.Count).Where(k => o[k].Count == 0).ToList();
        foreach (var at in left.GroupBy(k => places.Near(rows[k].At).Where(i => !taken.Contains(i)).Order().Cast<int?>().FirstOrDefault()).Where(g => g.Key != null).ToList())
        {
            var mine = at.OrderBy(k => rows[k].At.Z).ToList();
            var free = places.Near(rows[mine[0]].At).Where(i => !taken.Contains(i)).OrderBy(i => pts[i].Z).ToList();
            if (free.Count >= mine.Count)
                for (var n = 0; n < mine.Count; n++) { o[mine[n]].Add(free[n]); taken.Add(free[n]); }
            else
                foreach (var i in free)
                {
                    var k = mine.Where(k => o[k].Count == 0).MinBy(k => Math.Abs(rows[k].At.Z - pts[i].Z));
                    o[k].Add(i);
                    taken.Add(i);
                }
        }
        return o;
    }

    /// <summary>
    /// The lines of codes that hold the surface now: one whose breakline was removed since no longer does, and its points are free.
    /// </summary>
    static HashSet<string> Holding(Entity terrain, List<Row> rows)
    {
        if (rows.All(r => r.Line == null)) return [];
        var corners = new Places([.. Terrains.Breaklines(terrain).SelectMany(l => l)]);
        return [.. rows.Where(r => r.Line != null && corners.Near(r.At).Any()).Select(r => r.Line!)];
    }

    /// <summary>The rows of a terrain for the table: each with its place on the map (or in the project, when it has none) and whether the surface has it.</summary>
    public static JsonObject ToJson(IModelView m, Entity terrain)
    {
        var rows = Of(terrain);
        var pts = Terrains.Points(terrain);
        var on = On(rows, pts);
        var holding = Holding(terrain, rows);
        var mapped = GeoRef.Georeferenced(m);
        var list = new JsonArray();
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var (e, n) = mapped ? GeoRef.ToMap(m, r.At.Xy) : (r.At.X, r.At.Y);
            var o = r.ToJson();
            o.Remove("at");
            if (r.Line != null && !holding.Contains(r.Line)) o.Remove("line");
            o["index"] = i;
            (o["e"], o["n"], o["z"]) = (Math.Round(e, 4), Math.Round(n, 4), Math.Round(r.At.Z, 4));
            o["on"] = on[i].Count > 0;
            // Its height in the surface is another than the one surveyed: somebody edited it.
            if (on[i].Count > 0 && on[i].All(k => Math.Abs(pts[k].Z - r.At.Z) > Same)) o["edited"] = Math.Round(pts[on[i][0]].Z, 4);
            list.Add((JsonNode)o);
        }
        var result = new JsonObject { ["points"] = list, ["map"] = mapped };
        if (terrain.NumOrNull(Undulation) is { } u) result["undulation"] = u;
        return result;
    }

    /// <summary>
    /// Points turned off and on (by their index in the table), and every point less precise in height than a limit turned off. The
    /// points of a line hold a breakline and are left as they are: those of the limit are counted, one asked for by itself is refused.
    /// </summary>
    static JsonObject Set(ICommandContext ctx, Entity t, List<int> off, List<int> on, double? maxSigmaZ)
    {
        if (Terrains.FacesOf(t).Count > 0) throw new CommandException("This terrain keeps the triangles of the file it came from: its points cannot be turned off.");
        var rows = Of(t);
        if (off.Concat(on).FirstOrDefault(i => i < 0 || i >= rows.Count, -1) is var bad && off.Concat(on).Any(i => i < 0 || i >= rows.Count)) throw new CommandException($"The survey has no point {bad}.");
        if (off.Intersect(on).Any()) throw new CommandException("A point is turned on or off, not both.");
        var holding = Holding(t, rows);
        bool Held(int i) => rows[i].Line is { } l && holding.Contains(l);
        if (off.Concat(on).Where(Held).Select(i => rows[i]).FirstOrDefault() is { } held)
            throw new CommandException($"Point {held.Name} is on the line {held.Line}, which holds the surface: change the line instead.");
        var byLimit = maxSigmaZ is { } lim ? Enumerable.Range(0, rows.Count).Where(i => rows[i].SigmaZ > lim).ToList() : [];
        var kept = byLimit.Count(Held);
        var go = off.Concat(byLimit.Where(i => !Held(i))).Except(on).ToHashSet();
        var pts = Terrains.Points(t);
        var at = On(rows, pts);
        var drop = go.SelectMany(i => at[i]).ToHashSet();
        var back = on.Distinct().Where(i => at[i].Count == 0).ToList();
        var next = pts.Where((_, i) => !drop.Contains(i)).Concat(back.Select(i => rows[i].At)).ToList();
        if (!Tin.Spans(next)) throw new CommandException("The terrain needs at least three points that are not in a line.");
        if (drop.Count > 0 || back.Count > 0)
        {
            var attrs = t.CloneAttrs();
            attrs["points"] = Terrains.PointsJson(next);
            Cage.Prune(attrs, next);
            ctx.Replace(t.With(attrs: attrs));
        }
        return new JsonObject { ["off"] = go.Count(i => at[i].Count > 0), ["on"] = back.Count, ["held"] = kept, ["points"] = next.Count };
    }

    static List<int> Indices(JsonNode? n, string what) => n switch
    {
        null => [],
        JsonArray a => [.. a.Select(x => Json.Number(x) is { } v && v == Math.Floor(v) ? (int)v : throw new CommandException($"The points to turn {what} are their numbers in the table."))],
        _ => throw new CommandException($"The points to turn {what} are a list of their numbers in the table."),
    };

    public static void Register(IModuleRegistry r)
    {
        // The survey a terrain was made from, a row a point: {id}.
        r.Query("surveyPoints", (q, a) => ToJson(q.Model, Terrains.Require(q.Model, (string?)a["id"])));

        // catalogue description: Points of a terrain's survey turned off (out of the surface, kept in the table) or on again as surveyed: {id, off?, on?: [index in civil.surveyPoints], maxSigmaZ?: m (every point less precise in height turned off)}.
        r.Command("setSurveyPoints", "Survey points", (ctx, a) =>
        {
            var t = Terrains.Require(ctx.Model, (string?)a["id"]);
            var limit = a["maxSigmaZ"] is null ? (double?)null
                : Json.Number(a["maxSigmaZ"]) is { } ms && ms > 0 ? ms : throw new CommandException("The precision limit (maxSigmaZ) is a length above 0 m.");
            return Set(ctx, t, Indices(a["off"], "off"), Indices(a["on"], "on"), limit);
        });
    }
}
