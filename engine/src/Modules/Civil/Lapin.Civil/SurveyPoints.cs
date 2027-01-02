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

    /// <summary>A surveyed point; <see cref="Line"/>: the line of codes it was shot on, which held the surface at the import (<see cref="Holders"/>: still does); <see cref="Now"/>: the height it stands at in the surface when that is another than the surveyed one (<see cref="Follow"/>), so that two at one place are still told apart.</summary>
    public sealed record Row(string Name, Vec3 At, string Code, double? SigmaH, double? SigmaZ, bool Float, string? Line, double? Now = null)
    {
        public JsonObject ToJson()
        {
            var o = new JsonObject { ["name"] = Name, ["at"] = new JsonArray(Math.Round(At.X, 6), Math.Round(At.Y, 6), Math.Round(At.Z, 6)), ["code"] = Code };
            if (SigmaH is { } h) o["sigmaH"] = h;
            if (SigmaZ is { } z) o["sigmaZ"] = z;
            if (Float) o["float"] = true;
            if (Line != null) o["line"] = Line;
            if (Now is { } now) o["now"] = Math.Round(now, 6);
            return o;
        }
    }

    public static List<Row> Of(Entity terrain) =>
        [.. (terrain.Attrs[Key] as JsonArray ?? []).OfType<JsonObject>().Where(o => o["at"] is JsonArray { Count: 3 } at && at.All(v => Json.Number(v) != null)).Select(o =>
        {
            var at = (JsonArray)o["at"]!;
            return new Row((string?)o["name"] ?? "", new Vec3(Json.Number(at[0])!.Value, Json.Number(at[1])!.Value, Json.Number(at[2])!.Value), (string?)o["code"] ?? "",
                Json.Number(o["sigmaH"]), Json.Number(o["sigmaZ"]), o["float"] is JsonValue f && f.TryGetValue<bool>(out var b) && b, (string?)o["line"], Json.Number(o["now"]));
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

    /// <summary>At one place in plan.</summary>
    static bool Here(Vec3 a, Vec3 b) => Math.Abs(a.X - b.X) <= Same && Math.Abs(a.Y - b.Y) <= Same;

    /// <summary>
    /// The surface's points each row stands for (none: it is off). Of several shot at one place each has its own, told by its height;
    /// one whose height was changed since has the point there all the same, and several raised together keep their order.
    /// </summary>
    static List<List<int>> On(List<Row> rows, IReadOnlyList<Vec3> pts)
    {
        var places = new Places(pts);
        var o = rows.Select(_ => new List<int>()).ToList();
        var taken = new HashSet<int>();
        // At the height it was last given: every copy the surface has there, so that a point turned off is gone with all of them.
        for (var k = 0; k < rows.Count; k++)
            if (rows[k].Now is { } now)
            {
                o[k].AddRange(places.Near(rows[k].At).Where(i => !taken.Contains(i) && Math.Abs(pts[i].Z - now) <= Same));
                taken.UnionWith(o[k]);
            }
        // Else at its own, as surveyed.
        for (var k = 0; k < rows.Count; k++)
            if (o[k].Count == 0)
            {
                o[k].AddRange(places.Near(rows[k].At).Where(i => !taken.Contains(i) && Math.Abs(pts[i].Z - rows[k].At.Z) <= Same));
                taken.UnionWith(o[k]);
            }
        // The others by what is left at their place, each height of it one shot's.
        var left = Enumerable.Range(0, rows.Count).Where(k => o[k].Count == 0 && places.Near(rows[k].At).Any(i => !taken.Contains(i))).ToList();
        while (left.Count > 0)
        {
            var mine = left.Where(k => Here(rows[k].At, rows[left[0]].At)).OrderBy(k => rows[k].At.Z).ToList();
            left = [.. left.Except(mine)];
            var heights = new List<List<int>>();
            foreach (var i in mine.SelectMany(k => places.Near(rows[k].At)).Where(i => !taken.Contains(i)).Distinct().OrderBy(i => pts[i].Z))
                if (heights.Count > 0 && Math.Abs(pts[heights[^1][0]].Z - pts[i].Z) <= Same) heights[^1].Add(i); else heights.Add([i]);
            // Never one out of the row's own reach, whatever the order says.
            List<int> Of(int k, List<int> h) => [.. h.Where(i => Here(pts[i], rows[k].At))];
            void Give(int k, List<int> h) { o[k].AddRange(Of(k, h)); taken.UnionWith(o[k]); }
            if (heights.Count >= mine.Count && mine.Select((k, n) => Of(k, heights[n]).Count > 0).All(x => x))
                for (var n = 0; n < mine.Count; n++) Give(mine[n], heights[n]);
            else
                foreach (var (k, h) in mine.SelectMany(k => heights.Where(h => Of(k, h).Count > 0).Select(h => (k, h))).OrderBy(x => Math.Abs(rows[x.k].At.Z - pts[x.h[0]].Z)))
                    if (o[k].Count == 0 && Of(k, h).All(i => !taken.Contains(i))) Give(k, h);
        }
        return o;
    }

    /// <summary>The height a row stands at, kept only when it is another than the surveyed one.</summary>
    static Row Stands(Row w, Vec3? at) => w with { Now = at is { } p && Here(p, w.At) && Math.Abs(p.Z - w.At.Z) > Same ? p.Z : null };

    /// <summary>The heights of a terrain's points edited in place (<paramref name="next"/>, point for point as they were): its survey knows each by the new one.</summary>
    public static void Follow(JsonObject attrs, Entity terrain, IReadOnlyList<Vec3> next)
    {
        if (Of(terrain) is not { Count: > 0 } rows) return;
        var at = On(rows, Terrains.Points(terrain));
        Write(attrs, [.. rows.Select((w, i) => Stands(w, at[i].Count > 0 ? next[at[i][0]] : null))]);
    }

    /// <summary>
    /// The line that holds each point in the surface now, or null: its line of codes while that is a breakline (one removed since holds
    /// nothing), or the breakline it stands on, by its number in Properties: the surface keeps a breakline's corner whatever is said of
    /// the point shot there.
    /// </summary>
    static string?[] Holders(Entity terrain, List<Row> rows)
    {
        var corners = new List<(Vec3 At, int Line)>();
        var n = 0;
        foreach (var l in Terrains.Breaklines(terrain)) { n++; corners.AddRange(l.Select(p => (p, n))); }
        var places = new Places([.. corners.Select(c => c.At)]);
        var on = rows.Select(r => places.Near(r.At).Cast<int?>().FirstOrDefault()).ToList();
        var live = rows.Where((r, i) => r.Line != null && on[i] != null).Select(r => r.Line!).ToHashSet(StringComparer.Ordinal);
        return [.. rows.Select((r, i) => r.Line is { } l && live.Contains(l) ? l : on[i] is { } c ? corners[c].Line.ToString(System.Globalization.CultureInfo.InvariantCulture) : null)];
    }

    /// <summary>The rows of a terrain for the table: each with its place on the map (or in the project, when it has none) and whether the surface has it.</summary>
    public static JsonObject ToJson(IModelView m, Entity terrain)
    {
        var rows = Of(terrain);
        var pts = Terrains.Points(terrain);
        var on = On(rows, pts);
        var holders = Holders(terrain, rows);
        var mapped = GeoRef.Georeferenced(m);
        var list = new JsonArray();
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var (e, n) = mapped ? GeoRef.ToMap(m, r.At.Xy) : (r.At.X, r.At.Y);
            var o = r.ToJson();
            o.Remove("at");
            o.Remove("now");
            if (holders[i] is { } holder) o["line"] = holder; else o.Remove("line");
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
        var holders = Holders(t, rows);
        bool Held(int i) => holders[i] != null;
        if (off.Concat(on).Where(Held).Cast<int?>().FirstOrDefault() is { } held)
            throw new CommandException($"Point {rows[held].Name} is on the line {holders[held]}, which holds the surface: change the line instead.");
        var byLimit = maxSigmaZ is { } lim ? Enumerable.Range(0, rows.Count).Where(i => rows[i].SigmaZ > lim).ToList() : [];
        var go = off.Concat(byLimit.Where(i => !Held(i))).Except(on).ToHashSet();
        var pts = Terrains.Points(t);
        var at = On(rows, pts);
        // Those past the limit that stay in the surface with their line; one that is out of it already is not left in.
        var kept = byLimit.Count(i => Held(i) && at[i].Count > 0);
        var drop = go.SelectMany(i => at[i]).ToHashSet();
        var back = on.Distinct().Where(i => at[i].Count == 0).ToList();
        var next = pts.Where((_, i) => !drop.Contains(i)).Concat(back.Select(i => rows[i].At)).ToList();
        if (!Tin.Spans(next)) throw new CommandException("The terrain needs at least three points that are not in a line.");
        if (drop.Count > 0 || back.Count > 0)
        {
            var attrs = t.CloneAttrs();
            attrs["points"] = Terrains.PointsJson(next);
            Cage.Prune(attrs, next);
            // What the points that stay stand at, for those whose height was changed: with one of two at a place gone, the other is still it.
            Write(attrs, [.. rows.Select((w, i) => Stands(w, !go.Contains(i) && at[i].Count > 0 ? pts[at[i][0]] : null))]);
            ctx.Replace(t.With(attrs: attrs));
        }
        return new JsonObject { ["off"] = go.Count(i => at[i].Count > 0), ["on"] = back.Count, ["held"] = kept, ["points"] = next.Count };
    }

    static List<int> Indices(JsonNode? n) => n switch
    {
        null => [],
        JsonArray a => [.. a.Select(x => Json.Number(x) is { } v && v == Math.Floor(v) ? (int)v : throw new CommandException(NotNumbers))],
        _ => throw new CommandException(NotNumbers),
    };

    const string NotNumbers = "The points to turn off or on are a list of their numbers in the table.";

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
            return Set(ctx, t, Indices(a["off"]), Indices(a["on"]), limit);
        });
    }
}
