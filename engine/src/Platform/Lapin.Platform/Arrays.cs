using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A path in plan an array lays its copies along: its length (measured along it), the point and the unit tangent at a
/// distance from its start, and its line as drawn (by the chord rule), which is also what tells a path edited from one
/// left alone. <see cref="Closed"/>: it ends where it starts (a circle, a closed polyline), so a count is shared out
/// round it rather than putting one copy on top of another.
/// </summary>
public sealed record ArrayPath(double Length, Func<double, (Vec2 Point, Vec2 Tangent)> At, IReadOnlyList<Vec2> Drawn, bool Closed = false)
{
    /// <summary>
    /// The path's height at a distance from its start (a model height), where it has one: a feature line's, a hardscape's top edge,
    /// a road's red line (docs/plan-site-grading.md, T6). An array laid on its line (<c>level: line</c>) puts each copy there.
    /// </summary>
    public Func<double, double?>? Height { get; init; }

    /// <summary>A polyline with heights at its points (null: none there), straight between them; closed: round to its first again.</summary>
    public static ArrayPath Polyline(IReadOnlyList<Vec2> points, IReadOnlyList<double?> z, bool closed)
    {
        var (pts, zs) = (points.ToList(), z.ToList());
        if (closed && pts.Count > 2 && (pts[0] - pts[^1]).Length > 1e-9) { pts.Add(pts[0]); zs.Add(zs[0]); }
        // Repeated points out, their heights with them.
        var (cp, cz) = (new List<Vec2>(), new List<double?>());
        for (var i = 0; i < pts.Count; i++) if (cp.Count == 0 || (pts[i] - cp[^1]).Length > 1e-9) { cp.Add(pts[i]); cz.Add(zs[i]); }
        var path = Polyline(cp);
        var at = new double[cp.Count];
        for (var i = 1; i < cp.Count; i++) at[i] = at[i - 1] + (cp[i] - cp[i - 1]).Length;
        double? H(double s)
        {
            for (var i = 1; i < cp.Count; i++)
                if (s <= at[i] + 1e-9 || i == cp.Count - 1)
                {
                    if (cz[i - 1] is not { } a || cz[i] is not { } b) return null;
                    var span = at[i] - at[i - 1];
                    return span < 1e-12 ? b : a + (b - a) * Math.Clamp((s - at[i - 1]) / span, 0, 1);
                }
            return cz.FirstOrDefault();
        }
        return path with { Height = cz.Any(x => x != null) ? H : null };
    }

    /// <summary>A polyline: straight between its points, its tangent the piece's (at a corner, the piece after it).</summary>
    public static ArrayPath Polyline(IReadOnlyList<Vec2> points)
    {
        var pts = SectionPaths.Clean(points);
        if (pts.Count < 2) throw new CommandException("A path needs two different points.");
        var at = new double[pts.Count];
        for (var i = 1; i < pts.Count; i++) at[i] = at[i - 1] + (pts[i] - pts[i - 1]).Length;
        var length = at[^1];
        (Vec2, Vec2) At(double s)
        {
            var i = 0;
            while (i < pts.Count - 2 && s >= at[i + 1] - 1e-9) i++;
            var d = (pts[i + 1] - pts[i]).Normalized();
            return (pts[i] + d * Math.Clamp(s - at[i], 0, at[i + 1] - at[i]), d);
        }
        return new ArrayPath(length, At, pts, (pts[0] - pts[^1]).Length < 1e-6);
    }

    /// <summary>A straight or arched axis (<see cref="PathCurve"/>), exact: a wall's, a beam's.</summary>
    public static ArrayPath Curve(PathCurve c) =>
        new(c.Length, s => (c.PointAt(s), c.TangentAt(s)), c.IsArc ? c.Line(0, c.Length, 0) : [c.Start, c.End]);

    /// <summary>
    /// The distance along the path of the point of it nearest <paramref name="p"/> (measured on its drawn line, so on an arc within
    /// the chord rule): where a grip dragged near the path puts the array's start or end (forum topic 381, decision 1176).
    /// </summary>
    public double Station(Vec2 p)
    {
        var (best, at, run) = (double.MaxValue, 0.0, 0.0);
        for (var i = 0; i + 1 < Drawn.Count; i++)
        {
            var (a, b) = (Drawn[i], Drawn[i + 1]);
            var d = b - a;
            var l = d.Length;
            if (l < 1e-12) continue;
            var t = Math.Clamp(Vec2.Dot(p - a, d) / (l * l), 0, 1);
            var dist = (a + d * t - p).Length;
            if (dist < best - 1e-12) { best = dist; at = run + l * t; }
            run += l;
        }
        return run < 1e-12 ? 0 : Math.Clamp(at * Length / run, 0, Length);
    }

    /// <summary>What tells this path from the same path edited: its drawn line to a tenth of a millimetre.</summary>
    public string Key => KeyText ?? string.Join(";", Drawn.Select(p => $"{Math.Round(p.X, 4)},{Math.Round(p.Y, 4)}"));

    /// <summary>The key of the path this one was made from (run the other way, it is still that path).</summary>
    public string? KeyText { get; init; }

    /// <summary>
    /// The same path run from its end (decision 1183): what an array follows after a mirror that ran its path the other way
    /// (a drafted arc mirrored still runs anticlockwise), so each copy keeps its place on it.
    /// </summary>
    public ArrayPath Reversed() => new(Length, s => { var (p, t) = At(Length - s); return (p, t * -1); }, Drawn.Reverse().ToList(), Closed)
    {
        Height = Height is { } h ? s => h(Length - s) : null,
        KeyText = Key,
    };

    /// <summary>The points of a <see cref="Key"/>.</summary>
    public static List<Vec2> PointsOfKey(string key) =>
        key.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(','))
            .Select(xy => new Vec2(double.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture))).ToList();
}

/// <summary>
/// A module's elements an array can follow (a road's axis exactly along its curves, a drafted arc): the element's path,
/// or null when it has none. Without one, an element is followed as a section follows it (<see cref="SectionPaths"/>):
/// a path element's axis exactly, anything else by its line.
/// </summary>
public interface IArrayPaths
{
    ArrayPath? PathOf(IModelView m, Entity e);
}

/// <summary>
/// An array that keeps its arrangement (decision 481): Modify → Array in a row, in a grid (columns × rows × levels, forum 90),
/// round a centre or along a path makes a <c>LapinArray</c> beside its copies, holding the rule (the count, the step or the extent filled, the angle and its
/// centre, the path with its offset, its ends and the copies' turn) and its items (the original first, then each copy:
/// the ids it is and where the rule put it). Changing the rule (array.update) places the items again: those that stay
/// are moved by the difference, keeping their ids (and whatever was done to one of them since, a copy moved by hand
/// keeping its offset); those added are copied from the original; those past the count are deleted. A path element
/// edited by any command moves the items along it in the same undo step. Every copy is made as element.transform makes
/// one, so what a module drives is copied its own way. Exploded (array.explode, or the array deleted), the copies stay,
/// plain. A Lapin resource: never exported to IFC, and the elements carry nothing of it.
/// </summary>
public static partial class Arrays
{
    public const string Class = "LapinArray";
    public const int Most = 1000;

    /// <summary>Where the rule puts an item: a turn (radians) about the origin, then a shift, and a rise.</summary>
    public readonly record struct Pose(double X, double Y, double Turn, double Z)
    {
        public static readonly Pose Identity = new(0, 0, 0, 0);

        public static Pose Of(JsonNode? n) => n is JsonArray a && a.Count >= 4
            ? new(Json.Number(a[0]) ?? 0, Json.Number(a[1]) ?? 0, (Json.Number(a[2]) ?? 0) * Math.PI / 180, Json.Number(a[3]) ?? 0) : Identity;

        public JsonArray ToJson() => new(Math.Round(X, 9), Math.Round(Y, 9), Math.Round(Turn * 180 / Math.PI, 9), Math.Round(Z, 9));

        public Vec2 Apply(Vec2 p) => Rot(p, Turn) + new Vec2(X, Y);

        public bool Same(Pose o) => Math.Abs(X - o.X) < 1e-7 && Math.Abs(Y - o.Y) < 1e-7 && Math.Abs(Z - o.Z) < 1e-7 && Math.Abs(Math.IEEERemainder(Turn - o.Turn, 2 * Math.PI)) < 1e-9;

        /// <summary>The plan transformation carrying what stands at <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static Placement2D Between(Pose from, Pose to)
        {
            var d = to.Turn - from.Turn;
            var (f, t) = (new Vec2(from.X, from.Y), new Vec2(to.X, to.Y));
            return new Placement2D(p => Rot(p - f, d) + t, d, false);
        }
    }

    static Vec2 Rot(Vec2 p, double a)
    {
        var (c, s) = (Math.Cos(a), Math.Sin(a));
        return new Vec2(p.X * c - p.Y * s, p.X * s + p.Y * c);
    }

    /// <summary>An item: the ids it is, where the rule put it, and in a grid its cell (column, row, level), which keeps its ids
    /// when the columns, rows or levels change.</summary>
    /// <param name="Overrides">What a copy changed on its own keeps (decision 1183, stage 4): its attributes' names, <c>geometry</c> for
    /// its place or shape, each prefixed by its member's key (<c>key/thickness</c>) in an item of several elements or a group; null on the original.</param>
    public sealed record Item(List<string> Ids, Pose At, int[]? Cell = null, List<string>? Overrides = null);

    public static bool Is(Entity? e) => e?.Class == Class;

    public static IEnumerable<Entity> All(IModelView m) => m.OfClass(Class);

    public static List<Item> Items(Entity array) =>
        (array.Attrs["items"] as JsonArray)?.OfType<JsonObject>()
            .Select(o => new Item((o["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [], Pose.Of(o["at"]),
                o["cell"] is JsonArray { Count: 3 } c ? c.Select(x => (int)Math.Round(Json.Number(x) ?? 0)).ToArray() : null,
                (o["overrides"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList())).ToList() ?? [];

    static JsonArray ItemsJson(IEnumerable<Item> items) =>
        new(items.Select((i, n) =>
        {
            var o = new JsonObject { ["ids"] = new JsonArray(i.Ids.Select(x => (JsonNode)x).ToArray()), ["at"] = i.At.ToJson() };
            if (i.Cell is { } c) o["cell"] = new JsonArray(c.Select(x => (JsonNode)x).ToArray());
            // Every copy says its overrides, none too, so an older project's (without them) is told apart by ItemsUpgrade.
            if (n > 0 || i.Overrides != null) o["overrides"] = new JsonArray((i.Overrides ?? []).Select(x => (JsonNode)x).ToArray());
            return (JsonNode)o;
        }).ToArray());

    /// <summary>The array an element (or group) is an item of, and which item (0 the original); null when it is in none.</summary>
    public static (Entity Array, int Index)? Of(IModelView m, string id)
    {
        foreach (var a in All(m))
        {
            var items = Items(a);
            for (var i = 0; i < items.Count; i++) if (items[i].Ids.Contains(id)) return (a, i);
        }
        return null;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Array", [], "#8a94a6", Kind: "resource", Template: false));
        r.Service<IDrivenElements>(new Watch());
        r.Service<ICommandFollowUp>(new Retype());
        // An older project's arrays: their members' keys and their copies' overrides (decision 1183, stages 3 and 4).
        r.Service<IProjectUpgrade>(new ItemsUpgrade());
        RegisterParametric(r);

        // An array kept as an arrangement (docs: Modify → Array): {ids, count, step} in a row, {kind: "grid", count (columns),
        // step, rows, rowStep, levels, levelStep} in a grid, {kind: "polar", count, angle, center}
        // round a centre, or {kind: "path", along (an element) | points, count | spacing, start, end, offset, orient, flip, base}.
        r.Command("array.update", "Change array", (ctx, a) => Update(ctx, Get(ctx.Model, a), a));

        // The copies left as they are, plain; the arrangement gone.
        r.Command("array.explode", "Explode array", (ctx, a) =>
        {
            var array = Get(ctx.Model, a);
            var ids = Items(array).SelectMany(i => i.Ids).Where(id => ctx.Model.Get(id) != null).ToList();
            ctx.Remove(array.Id);
            return new JsonObject { ["ids"] = new JsonArray(ids.Select(x => (JsonNode)x).ToArray()) };
        });

        // The array an element is in: its rule, its items, which one this is.
        r.Query("array.of", (q, a) =>
        {
            var m = q.Model;
            var id = (string?)a["id"] ?? throw new CommandException("Which element?");
            if (Is(m.Get(id))) return Describe(m.Get(id)!, null);
            return Of(m, id) is var (array, index) ? Describe(array, index) : null;
        });

        // Where an array would put its items, for the tool's ghost (the command's own rule): {places: [{x, y (where the base
        // point goes), angle (the copy's direction: along a path the path's there, degrees)}], path, length}.
        r.Query("array.preview", (q, a) =>
        {
            var m = q.Model;
            JsonObject attrs;
            if ((string?)a["id"] is { } id && m.Get(id) is { Class: Class } array)
            {
                attrs = array.CloneAttrs();
                foreach (var key in RuleKeys) if (a.ContainsKey(key)) { if (a[key] is null) attrs.Remove(key); else attrs[key] = a[key]!.DeepClone(); }
            }
            else attrs = RuleAttrs(a);
            var rule = Rule.Of(m, q.Services, attrs);
            var poses = rule.Poses(m, out var path);
            var o = new JsonObject
            {
                ["count"] = poses.Count,
                ["places"] = new JsonArray(poses.Select(p => (JsonNode)new JsonObject
                {
                    ["x"] = Math.Round(p.Apply(rule.Base).X, 6), ["y"] = Math.Round(p.Apply(rule.Base).Y, 6), ["angle"] = Math.Round((p.Turn + (rule.RefAngle ?? 0)) * 180 / Math.PI, 6),
                }).ToArray()),
            };
            // A string's places and line in space too.
            if (rule.Kind == StringKind && o["places"] is JsonArray placed)
            {
                for (var i = 0; i < poses.Count; i++) ((JsonObject)placed[i]!)["z"] = Math.Round((rule.BaseZ3 ?? 0) + poses[i].Z, 6);
                if (rule.Line3 is { } l3) o["path3d"] = new JsonArray([.. l3.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6), Math.Round(p.Z, 6)))]);
            }
            if (path != null)
            {
                o["path"] = SectionPaths.PointsJson(path.Drawn);
                o["length"] = Math.Round(path.Length, 6);
            }
            return o;
        });
    }

    static Entity Get(IModelView m, JsonObject a) =>
        (string?)a["id"] is { } id && m.Get(id) is var e && e != null
            ? Is(e) ? e : Of(m, id)?.Array ?? throw new CommandException($"„{e.Name}” is not in an array.")
            : throw new CommandException("Which array?");

    static readonly string[] RuleKeys = ["kind", "count", "step", "fit", "angle", "center", "along", "points", "spacing", "start", "end", "offset", "orient", "flip", "base", "refAngle", "rows", "rowStep", "levels", "levelStep", "level", "rise", "baseZ", "reverse", "z", "spiral", "closed", "sag", "sagEvery", "sagShape", "cycle", "phase"];

    /// <summary>
    /// A start or an end given as a point (the array's grips, forum topic 381, decision 1176): along a path, <c>startAt</c> and
    /// <c>endAt</c> are the points the first and the last copy go nearest to on the path (its start and end distances worked out);
    /// in a row made between two points (<c>fit</c>), <c>endAt</c> is where the last copy's base point goes.
    /// </summary>
    static void Grips(IModelView m, IServices? services, JsonObject attrs, JsonObject a)
    {
        var (startAt, endAt) = (Args.TryPoint(a["startAt"]), Args.TryPoint(a["endAt"]));
        if (startAt == null && endAt == null) return;
        var kind = (string?)attrs["kind"] ?? "row";
        if (kind == "path")
        {
            var rule = Rule.Of(m, services, attrs);
            var path = rule.Path()!;
            var (start, end) = (Json.Number(attrs["start"]) ?? 0, Json.Number(attrs["end"]) ?? 0);
            if (startAt is { } s0) start = path.Station(s0);
            if (endAt is { } e0) end = path.Length - path.Station(e0);
            if (path.Length - end < start + 1e-6) throw new CommandException("The start would pass the end: drag it less far along the path.");
            attrs["start"] = Math.Round(start, 9);
            attrs["end"] = Math.Round(end, 9);
            return;
        }
        if (kind != "row" || attrs["fit"] is not JsonArray fit) throw new CommandException("Only an array along a path, or one in a row between two points, has a start and an end to drag.");
        if (endAt is not { } to) return;
        var b = Args.TryPoint(attrs["base"]) ?? throw new CommandException("This array was not made between two points: change its step instead.");
        var z = Json.Number(fit.ElementAtOrDefault(2)) ?? 0;
        if (Math.Abs(to.X - b.X) + Math.Abs(to.Y - b.Y) + Math.Abs(z) < 1e-9) throw new CommandException("The end cannot be on the start.");
        attrs["fit"] = new JsonArray(Math.Round(to.X - b.X, 9), Math.Round(to.Y - b.Y, 9), z);
    }

    static JsonObject RuleAttrs(JsonObject a)
    {
        var o = new JsonObject();
        foreach (var key in RuleKeys) if (a[key] is { } v) o[key] = v.DeepClone();
        o["kind"] ??= "row";
        return o;
    }

    static JsonObject Describe(Entity array, int? index)
    {
        var o = array.CloneAttrs();
        var items = Items(array);
        o["id"] = array.Id;
        o["name"] = array.Name;
        o["items"] = items.Count;
        o["ids"] = new JsonArray(items.SelectMany(i => i.Ids).Select(x => (JsonNode)x).ToArray());
        if (index != null) o["index"] = index;
        return o;
    }

    /// <summary>The rule of an array, read from its attributes and checked.</summary>
    public sealed class Rule
    {
        public string Kind = "row";
        public int Count;
        public Vec3 Step;
        public Vec3? Fit;
        public double Angle = 360;
        public Vec2 Center;
        public string? Along;
        public List<Vec2>? Points;
        public double? Spacing;
        public double Start, End, Offset;
        public bool Tangent = true, Flip;
        /// <summary>The path followed from its end (a mirror ran it the other way, decision 1183).</summary>
        public bool Reverse;
        public Vec2 Base;
        public double? RefAngle;
        public bool HasBase;
        /// <summary>
        /// Along a path, where each copy stands in height (T6): null as the original does (as before); <c>ground</c> on the ground under
        /// it (<see cref="IGround"/>); <c>line</c> on the path's own height (<see cref="ArrayPath.Height"/>), the ground where it has
        /// none. <see cref="Rise"/> over that; <see cref="BaseZ"/> the original's bottom as it stood when the array was made.
        /// </summary>
        public string? Level;
        public double Rise;
        public double? BaseZ;
        /// <summary>A grid: its rows and levels (the columns are <see cref="Count"/>), the steps between them, and each item's cell.</summary>
        public int Rows = 1, Levels = 1;
        public Vec3 RowStep, LevelStep;
        public List<int[]>? Cells;
        /// <summary>A string (<see cref="StringKind"/>): its points in space, its height for points and lines in plan, its spiral, sag and cycle.</summary>
        public List<Vec3>? Points3;
        public double Z;
        public Spiral? Spiral;
        public bool Closed;
        public double Sag, SagEvery;
        public string SagShape = "catenary";
        public int Cycle = 1, Phase;
        /// <summary>A string's base point's height (its base's third number).</summary>
        public double? BaseZ3;
        /// <summary>A string's line as its poses were last worked out.</summary>
        public List<Vec3>? Line3;
        IModelView? _m;
        IServices? _services;
        internal IModelView? ModelView => _m;
        internal IServices? Services => _services;

        public static Rule Of(IModelView m, IServices? services, JsonObject a)
        {
            var r = new Rule { _m = m, _services = services, Kind = (string?)a["kind"] ?? "row" };
            if (r.Kind is not ("row" or "grid" or "polar" or "path" or StringKind)) throw new CommandException($"„{r.Kind}” is not a row, a grid, a polar array, one along a path or a string.");
            r.Count = (int)Math.Round(Json.Number(a["count"]) ?? 0);
            switch (r.Kind)
            {
                case "row":
                {
                    r.Fit = V3(a["fit"]);
                    // Between two points (Revit's "Last"): the count shared out over the extent, or a spacing from the first
                    // as many times as fit within it (forum topic 381, decision 1176).
                    r.Spacing = r.Fit != null && Json.Number(a["spacing"]) is { } rs and > 0 ? rs : null;
                    if (r.Spacing is { } rsp && r.Fit is { } f0)
                    {
                        var extent = Math.Sqrt(f0.X * f0.X + f0.Y * f0.Y + f0.Z * f0.Z);
                        if (extent < 1e-9) throw new CommandException("The start and the end of the array are the same point.");
                        var n = (long)Math.Floor(extent / rsp + 1e-9) + 1;
                        if (n > Most) throw new CommandException($"At {rsp:0.###} m along {extent:0.###} m there would be more than {Most} items.");
                        if (n < 2) throw new CommandException($"At {rsp:0.###} m apart only one fits in {extent:0.###} m.");
                        r.Count = (int)n;
                        r.Step = f0 * (rsp / extent);
                        break;
                    }
                    if (!(r.Count >= 2 && r.Count <= Most)) throw new CommandException($"An array has 2 to {Most} items, the first among them.");
                    r.Step = r.Fit is { } fit ? fit * (1.0 / (r.Count - 1)) : V3(a["step"]) ?? default;
                    if (!double.IsFinite(r.Step.X + r.Step.Y + r.Step.Z) || Math.Abs(r.Step.X) + Math.Abs(r.Step.Y) + Math.Abs(r.Step.Z) < 1e-9)
                        throw new CommandException("An array in a row needs its step (step x, y or z): the distance from one copy to the next. A polar array is kind \"polar\" with its angle and centre (forum 90).");
                    break;
                }
                case "grid":
                {
                    r.Rows = (int)Math.Round(Json.Number(a["rows"]) ?? 1);
                    r.Levels = (int)Math.Round(Json.Number(a["levels"]) ?? 1);
                    if (r.Count < 1 || r.Rows < 1 || r.Levels < 1) throw new CommandException("A grid has at least one column, one row and one level.");
                    var total = (long)r.Count * r.Rows * r.Levels;
                    if (!(total >= 2 && total <= Most)) throw new CommandException($"An array has 2 to {Most} items, the first among them: {r.Count} × {r.Rows} × {r.Levels} is {total}.");
                    r.Step = V3(a["step"]) ?? default;
                    r.RowStep = V3(a["rowStep"]) ?? default;
                    r.LevelStep = V3(a["levelStep"]) ?? default;
                    static bool Nothing(Vec3 v) => !double.IsFinite(v.X + v.Y + v.Z) || Math.Abs(v.X) + Math.Abs(v.Y) + Math.Abs(v.Z) < 1e-9;
                    if (r.Count > 1 && Nothing(r.Step)) throw new CommandException("A grid of more than one column needs its step from one column to the next (step x, y or z).");
                    if (r.Rows > 1 && Nothing(r.RowStep)) throw new CommandException("A grid of more than one row needs its step from one row to the next (row step x or y).");
                    if (r.Levels > 1 && Nothing(r.LevelStep)) throw new CommandException("A grid of more than one level needs its height from one level to the next (level step z).");
                    break;
                }
                case "polar":
                    if (!(r.Count >= 2 && r.Count <= Most)) throw new CommandException($"An array has 2 to {Most} items, the first among them.");
                    r.Angle = Json.Number(a["angle"]) ?? 360;
                    if (!double.IsFinite(r.Angle) || Math.Abs(r.Angle) < 1e-9 || Math.Abs(r.Angle) > 360) throw new CommandException("A polar array's angle filled is up to 360°, not 0 (negative: clockwise).");
                    r.Center = Args.Point(a["center"], "centre");
                    break;
                case StringKind:
                    ReadString(r, a);
                    break;
                default:
                    r.Along = (string?)a["along"] is { Length: > 0 } along ? along : null;
                    r.Points = a["points"] is JsonArray pts ? pts.Select(p => Args.TryPoint(p) ?? throw new CommandException("A path's points are [[x, y], …].")).ToList() : null;
                    if (r.Along == null && r.Points == null) throw new CommandException("An array along a path needs its path: an element to follow, or points.");
                    r.Spacing = Json.Number(a["spacing"]) is { } sp and > 0 ? sp : null;
                    if (a["spacing"] != null && r.Spacing == null) throw new CommandException("The spacing along a path must be more than nothing.");
                    if (r.Spacing == null && (!(r.Count >= 2 && r.Count <= Most))) throw new CommandException($"An array has 2 to {Most} items, the first among them.");
                    if (r.Spacing != null && r.Count != 0 && (!(r.Count >= 2 && r.Count <= Most))) throw new CommandException($"An array has 2 to {Most} items, the first among them.");
                    r.Start = Math.Max(0, Json.Number(a["start"]) ?? 0);
                    r.End = Math.Max(0, Json.Number(a["end"]) ?? 0);
                    r.Offset = Json.Number(a["offset"]) ?? 0;
                    r.Tangent = (string?)a["orient"] != "fixed";
                    r.Flip = a["flip"] is JsonValue fv && fv.TryGetValue<bool>(out var fb) && fb;
                    r.Reverse = a["reverse"] is JsonValue rv && rv.TryGetValue<bool>(out var rb) && rb;
                    r.RefAngle = Json.Number(a["refAngle"]) is { } ra ? ra * Math.PI / 180 : null;
                    if (!double.IsFinite(r.Offset + r.Start + r.End)) throw new CommandException("A path's offset and ends must be numbers.");
                    r.Level = (string?)a["level"] is { } lv && lv != "none" ? lv : null;
                    if (r.Level is not (null or "ground" or "line")) throw new CommandException("Along a path the copies stand as the original does, on the ground (ground) or on the path's line (line).");
                    r.Rise = Json.Number(a["rise"]) ?? 0;
                    r.BaseZ = Json.Number(a["baseZ"]);
                    break;
            }
            if (Args.TryPoint(a["base"]) is { } b) { r.Base = b; r.HasBase = true; }
            return r;
        }

        static Vec3? V3(JsonNode? n) => n is JsonArray s ? new Vec3(Json.Number(s.ElementAtOrDefault(0)) ?? 0, Json.Number(s.ElementAtOrDefault(1)) ?? 0, Json.Number(s.ElementAtOrDefault(2)) ?? 0) : null;

        /// <summary>The path followed, as it is now.</summary>
        public ArrayPath? Path()
        {
            if (Kind != "path") return null;
            if (Along != null)
            {
                var e = _m?.Get(Along) ?? throw new CommandException("The path the array follows is not in the model.");
                var followed = Follow(_m!, _services, e) ?? throw new CommandException($"An array cannot follow „{e.Name}”: it has no line in plan (a road, a wall, a beam, a drafted line, polyline or arc can be followed).");
                return Reverse ? followed.Reversed() : followed;
            }
            return ArrayPath.Polyline(Points!);
        }

        /// <summary>
        /// Where the rule puts each item, the original first. A row and a polar array leave the original where it is; along a
        /// path the original's base point goes to the first place, turned (with the tangent) from the path's direction there.
        /// </summary>
        public List<Pose> Poses(IModelView m, out ArrayPath? path)
        {
            path = null;
            var o = new List<Pose>();
            switch (Kind)
            {
                case "row":
                    for (var i = 0; i < Count; i++) o.Add(new Pose(Step.X * i, Step.Y * i, 0, Step.Z * i));
                    Base = HasBase ? Base : default;
                    return o;
                case "grid":
                    // Column by column along a row, row by row, then level by level: the original the first cell.
                    Cells = [];
                    for (var l = 0; l < Levels; l++)
                        for (var r = 0; r < Rows; r++)
                            for (var c = 0; c < Count; c++)
                            {
                                var d = Step * c + RowStep * r + LevelStep * l;
                                o.Add(new Pose(d.X, d.Y, 0, d.Z));
                                Cells.Add([c, r, l]);
                            }
                    Base = HasBase ? Base : default;
                    return o;
                case "polar":
                {
                    // A full turn shares it out; a part of one puts the last copy at its end.
                    var step = (Math.Abs(Math.Abs(Angle) - 360) < 1e-9 ? Angle / Count : Angle / (Count - 1)) * Math.PI / 180;
                    for (var i = 0; i < Count; i++)
                    {
                        var t = step * i;
                        var shift = Center - Rot(Center, t);
                        o.Add(new Pose(shift.X, shift.Y, t, 0));
                    }
                    Base = HasBase ? Base : Center;
                    return o;
                }
            }
            if (Kind == StringKind)
            {
                var strung = StringPoses(this, out var sPath);
                path = sPath;
                return strung;
            }
            var p = Path()!;
            path = p;
            var (s0, s1) = (Start, p.Length - End);
            if (s1 < s0 - 1e-9) throw new CommandException($"The path is {p.Length:0.###} m long: its start and end distances leave nothing to put the copies along.");
            var span = Math.Max(0, s1 - s0);
            var places = new List<double>();
            if (Spacing is { } sp)
            {
                var n = Count >= 2 ? Count : (int)Math.Floor(span / sp + 1e-9) + 1;
                if (n > Most) throw new CommandException($"At {sp:0.###} m along {span:0.###} m there would be more than {Most} items.");
                if (n < 2) throw new CommandException($"At {sp:0.###} m apart only one fits along {span:0.###} m of the path.");
                if (sp * (n - 1) > span + 1e-6) throw new CommandException($"{n} items {sp:0.###} m apart need {sp * (n - 1):0.###} m; the path has {span:0.###} m for them.");
                for (var i = 0; i < n; i++) places.Add(s0 + sp * i);
            }
            else
            {
                // Round a closed path its whole length, the count shares it out (the last not on the first).
                var shared = p.Closed && Start < 1e-9 && End < 1e-9;
                for (var i = 0; i < Count; i++) places.Add(s0 + span * i / (shared ? Count : Count - 1));
            }
            double Dir(double s) { var t = p.At(s).Tangent; return Math.Atan2(t.Y, t.X); }
            var reference = RefAngle ?? (Tangent ? Dir(places[0]) : 0);
            RefAngle = reference;
            var first = Q(places[0]);
            Vec2 Q(double s) { var (pt, t) = p.At(s); return pt + t.Perp * Offset; }
            if (!HasBase) { Base = first; HasBase = true; }
            var ground = Level != null ? _services?.Get<IGround>() : null;
            foreach (var s in places)
            {
                var turn = (Tangent ? Dir(s) - reference : 0) + (Flip ? Math.PI : 0);
                var shift = Q(s) - Rot(Base, turn);
                // On the ground or the line: the copy's bottom there (and its rise), from where the original's stood.
                var z = 0.0;
                if (Level != null)
                {
                    var q = Q(s);
                    var h = (Level == "line" ? p.Height?.Invoke(s) : null) ?? ground?.ElevationAt(m, q.X, q.Y);
                    if (h is { } hz) z = hz + Rise - (BaseZ ?? 0);
                }
                o.Add(new Pose(shift.X, shift.Y, turn, z));
            }
            return o;
        }

        /// <summary>What the rule is, to keep on the array (the base point and the reference direction fixed when it was made).</summary>
        public void Write(JsonObject attrs)
        {
            if (Kind == StringKind)
            {
                attrs["base"] = new JsonArray(Math.Round(Base.X, 9), Math.Round(Base.Y, 9), Math.Round(BaseZ3 ?? 0, 9));
                return;
            }
            if (Kind == "path")
            {
                attrs["base"] = new JsonArray(Math.Round(Base.X, 9), Math.Round(Base.Y, 9));
                if (RefAngle is { } ra) attrs["refAngle"] = Math.Round(ra * 180 / Math.PI, 9);
            }
        }
    }

    /// <summary>The path of an element, as an array follows it: a module's own, else a path element's axis exactly, else its line as a section follows it.</summary>
    public static ArrayPath? Follow(IModelView m, IServices? services, Entity e)
    {
        if (services != null)
            foreach (var s in services.All<IArrayPaths>())
                if (s.PathOf(m, e) is { } p) return p;
        if (services?.Get<IPathElements>()?.IsPath(e.Class) == true && e.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray)
        {
            var c = PathCurve.Of(e);
            if (c.Length > 1e-9) return ArrayPath.Curve(c);
        }
        return SectionPaths.PathOfElement(m, services, e) is { Points.Count: >= 2 } f && SectionPaths.Clean(f.Points).Count >= 2 ? ArrayPath.Polyline(f.Points) : null;
    }

    // ------------------------------------------------------------ making and placing

    /// <summary>element.array: the copies made and the arrangement kept beside them; returns {ids (the copies), array}.</summary>
    public static JsonObject Make(ICommandContext ctx, JsonObject a)
    {
        var given = Args.Ids(a).Distinct().Where(id => ctx.Model.Get(id) != null).ToList();
        if (given.Count == 0) throw new CommandException("Select what to array.");
        var attrs = RuleAttrs(a);
        var rule = Rule.Of(ctx.Model, ctx.Services, attrs);
        var array = new Entity(ctx.NewId(), Class, NextName(ctx.Model), attrs);
        ctx.Add(array);
        var original = new Item(Roots(ctx.Model, given), Pose.Identity);
        // Several elements or a group: each member keyed, its copies' members taking the same key, so the original's changes
        // reach them member by member (decision 1183, stage 3).
        GiveKeys(ctx, original);
        attrs = array.CloneAttrs();
        attrs["items"] = ItemsJson([original]);
        ctx.Replace(array.With(attrs: attrs));
        var result = Place(ctx, ctx.Model.Get(array.Id)!, attrs, rule);
        var made = new JsonArray(Items(ctx.Model.Get(array.Id)!).Skip(1).SelectMany(i => i.Ids).Select(x => (JsonNode)x).ToArray());
        return new JsonObject { ["ids"] = made, ["array"] = array.Id, ["count"] = result["count"]?.DeepClone() };
    }

    static string NextName(IModelView m)
    {
        var n = All(m).Count() + 1;
        while (All(m).Any(x => x.Name == $"Array {n}")) n++;
        return $"Array {n}";
    }

    /// <summary>
    /// The items placed as the rule says now: those that stay moved by the difference (ids kept), new ones copied from the
    /// original (or the first item still there), those past the count deleted; one undo step with the command.
    /// </summary>
    static JsonObject Place(ICommandContext ctx, Entity array, JsonObject attrs, Rule rule)
    {
        // Laid on the ground or a line the first time: where the original's bottom stood then (its pose's rise taken off), kept.
        if (rule.Level != null && rule.BaseZ == null)
        {
            var first = Items(array).FirstOrDefault();
            rule.BaseZ = first != null ? Bottom(ctx, first.Ids) - first.At.Z : 0;
            attrs["baseZ"] = Math.Round(rule.BaseZ.Value, 9);
        }
        if (rule.Level == null) attrs.Remove("baseZ");
        var poses = rule.Poses(ctx.Model, out var path);
        rule.Write(attrs);
        if (path != null && rule.Along != null) attrs["pathKey"] = path.Key; else attrs.Remove("pathKey");
        // The path's name, said if it is ever deleted (pathLost); a path given again is no longer lost.
        if (rule.Along != null && ctx.Model.Get(rule.Along) is { } followed) { attrs["pathName"] = followed.Name; attrs.Remove("pathLost"); }
        else attrs.Remove("pathName");
        var items = Items(array).Select(i => i with { Ids = i.Ids.Where(id => ctx.Model.Get(id) != null).ToList() }).ToList();
        var (moved, added, removed) = (0, 0, 0);
        var carried = new List<ElementTransform.Result>();
        // Which item stands for each place: in a grid the item of the same cell (so a new column count keeps every row's ids),
        // otherwise the item of the same index; null where a copy is to be made.
        var cells = rule.Cells;
        var slots = new List<Item?>();
        List<Item> surplusItems;
        if (cells != null && items.All(i => i.Cell != null))
        {
            static string K(int[] c) => $"{c[0]},{c[1]},{c[2]}";
            var byCell = new Dictionary<string, Item>();
            var others = new List<Item>();
            foreach (var i in items) if (!byCell.TryAdd(K(i.Cell!), i)) others.Add(i);
            foreach (var c in cells) slots.Add(byCell.Remove(K(c), out var it) ? it : null);
            surplusItems = [.. byCell.Values, .. others];
        }
        else
        {
            slots.AddRange(items.Take(poses.Count));
            while (slots.Count < poses.Count) slots.Add(null);
            surplusItems = items.Skip(poses.Count).ToList();
        }
        // Past the count: deleted (one removed by hand stays a gap).
        var surplus = surplusItems.SelectMany(i => i.Ids).Where(id => ctx.Model.Get(id) != null).ToList();
        if (surplus.Count > 0) { Delete(ctx, surplus); removed = surplus.Count; }
        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i] is not { } item) continue;
            if (item.Ids.Count == 0 || item.At.Same(poses[i])) { slots[i] = item with { At = poses[i] }; continue; }
            // What is pinned stands where it is (decision 449): it keeps its place, and where the rule last put it.
            if (item.Ids.Any(id => Pins.Is(ctx.Model.Get(id)) || Groups.Expand(ctx.Model, [id]).Elements.Any(x => Pins.Is(ctx.Model.Get(x))))) continue;
            Carry(ctx, item.Ids, item.At, poses[i], copy: false, carried);
            slots[i] = item with { At = poses[i] };
            moved++;
        }
        if (slots.Any(x => x == null))
        {
            var source = slots.FirstOrDefault(i => i is { Ids.Count: > 0 }) ?? throw new CommandException("Nothing of the array is left to copy.");
            for (var i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null) continue;
                var made = Carry(ctx, source.Ids, source.At, poses[i], copy: true, carried);
                slots[i] = new Item(made, poses[i]);
                added++;
            }
        }
        items = slots.Select((x, i) => x! with { Cell = cells?[i] }).ToList();
        // Walls, beams and strip footings carried join what they now meet outside the array; its items keep their joins
        // among them as they were, so each stays where the rule puts it, and none joins the path it follows (forum 47, decision 531).
        if (carried.Count > 0)
        {
            var inArray = Groups.Expand(ctx.Model, items.SelectMany(i => i.Ids)).Elements.ToHashSet();
            if (rule.Along != null) inArray.Add(rule.Along);
            foreach (var r in carried) ElementTransform.JoinWhatMeets(ctx, r, inArray);
        }
        attrs["items"] = ItemsJson(items);
        // A count follows from a spacing along a path when none was given: worked out each time, not kept.
        // A grid's count is its columns, kept as given.
        if (!(rule.Kind is "path" or StringKind && rule.Spacing != null && rule.Count < 2) && rule.Kind is not ("grid" or StringKind)) attrs["count"] = poses.Count;
        ctx.Replace(ctx.Model.Get(array.Id)!.With(attrs: attrs));
        return new JsonObject { ["count"] = poses.Count, ["moved"] = moved, ["added"] = added, ["removed"] = removed };
    }

    /// <summary>The lowest point of what an item is (its elements' built bodies, as they were when the command began); 0 when it has none.</summary>
    static double Bottom(ICommandContext ctx, IEnumerable<string> ids)
    {
        double? z = null;
        foreach (var id in Groups.Expand(ctx.Model, ids).Elements)
            foreach (var part in ctx.Query.Geometry(id)?.Parts ?? [])
                if (part.Bounds() is { } b) z = z is { } v ? Math.Min(v, b.Min.Z) : b.Min.Z;
        return z ?? 0;
    }

    /// <summary>The ids that stand for a selection as a whole: a group's members go with their group.</summary>
    static List<string> Roots(IModelView m, IEnumerable<string> ids)
    {
        var all = ids.Distinct().ToList();
        var set = all.ToHashSet();
        return all.Where(id => !(Groups.Of(m, id) is { } g && set.Contains(g.Id))).ToList();
    }

    /// <summary>What stands at <paramref name="from"/> carried, or copied, to <paramref name="to"/>, as element.transform does it (what a module drives, its own way): the copy's ids.</summary>
    static List<string> Carry(ICommandContext ctx, List<string> ids, Pose from, Pose to, bool copy, List<ElementTransform.Result>? carried = null)
    {
        var args = new JsonObject { ["ids"] = new JsonArray(ids.Select(x => (JsonNode)x).ToArray()), ["op"] = copy ? "copy" : "move", ["up"] = to.Z - from.Z };
        ElementTransform.Result r;
        _placing++;
        try { r = ElementTransform.Run(ctx, args, Pose.Between(from, to)); }
        finally { _placing--; }
        carried?.Add(r);
        return copy ? Roots(ctx.Model, r.Made.Select(x => (string?)x).OfType<string>()) : ids;
    }

    /// <summary>Set while the array itself carries its items (not the user moving them).</summary>
    [ThreadStatic] static int _placing;

    // ------------------------------------------------------------ the whole array moved, turned, mirrored or copied

    /// <summary>
    /// After element.transform (a report: an array did not stay parametric, decision 1183). Every item of an array carried
    /// together (Select the array, then Move, Rotate or Mirror) carries its rule with it: a row's and a grid's steps turned, a
    /// polar array's centre, a path's points, its base point and direction, its offset's side when mirrored; along an element
    /// carried in the same step, the array is not placed along it a second time. Its items' poses are carried too, so a count
    /// changed afterwards puts the copies in their places. Moved without the element it follows, the rule stays: each copy
    /// keeps its offset from the path, as one moved by hand does. Copied whole (Copy, Copy to storeys), the copies are an array
    /// of their own, along the path's copy when it was copied too, else along the same path.
    /// </summary>
    /// <param name="t">The plan transformation.</param>
    /// <param name="carried">The element and group ids moved or copied.</param>
    /// <param name="copies">Each copied element's or group's copy; null for a move.</param>
    public static void Carried(ICommandContext ctx, Placement2D t, IReadOnlySet<string> carried, IReadOnlyDictionary<string, string>? copies)
    {
        if (_placing > 0) return;
        foreach (var array in All(ctx.Model).ToList())
        {
            var items = Items(array).Select(i => i with { Ids = i.Ids.Where(id => ctx.Model.Get(id) != null).ToList() }).ToList();
            var alive = items.SelectMany(i => i.Ids).ToList();
            if (alive.Count == 0 || !alive.All(copies != null ? copies.ContainsKey : carried.Contains)) continue;
            var attrs = array.CloneAttrs();
            var along = attrs["along"] is JsonValue av ? (string?)av : null;
            // Along an element not carried with them: the rule stays, the items' offsets from it carried (moved), or a copy
            // following the same path.
            var withPath = along == null || (copies != null ? copies.ContainsKey(along) : carried.Contains(along));
            if (withPath)
            {
                // Mirrored with it, a path that now runs the other way (a drafted arc stays anticlockwise) is followed from its end.
                if (t.Mirrored && along != null && (string?)attrs["pathKey"] is { Length: > 0 } oldKey
                    && ctx.Model.Get(copies != null ? copies[along] : along) is { } pe0 && Follow(ctx.Model, ctx.Services, pe0) is { } np0
                    && ArrayPath.PointsOfKey(oldKey) is { Count: >= 2 } old)
                {
                    var first = t.Point(old[0]);
                    if ((first - np0.Drawn[0]).Length > 1e-3 && (first - np0.Drawn[^1]).Length < 1e-3)
                    {
                        if (attrs["reverse"] is JsonValue rv && rv.TryGetValue<bool>(out var was) && was) attrs.Remove("reverse"); else attrs["reverse"] = true;
                    }
                }
                CarryRule(attrs, t);
                items = items.Select(i => i with { At = Conjugate(i.At, t) }).ToList();
            }
            if (copies == null)
            {
                if (!withPath) continue;
                attrs["items"] = ItemsJson(items);
                if (along != null && ctx.Model.Get(along) is { } e && Follow(ctx.Model, ctx.Services, e) is { } p) attrs["pathKey"] = p.Key;
                ctx.Replace(array.With(attrs: attrs));
                continue;
            }
            if (along != null && withPath) attrs["along"] = copies[along];
            attrs["items"] = ItemsJson(items.Select(i => i with { Ids = i.Ids.Select(id => copies[id]).ToList() }));
            if ((string?)attrs["along"] is { } now && ctx.Model.Get(now) is { } pe && Follow(ctx.Model, ctx.Services, pe) is { } np) attrs["pathKey"] = np.Key;
            ctx.Add(new Entity(ctx.NewId(), Class, NextName(ctx.Model), attrs));
        }
    }

    /// <summary>A pose carried with what it places: <c>t ∘ pose ∘ t⁻¹</c> (a mirror turns it the other way).</summary>
    static Pose Conjugate(Pose p, Placement2D t)
    {
        var turn = t.Mirrored ? -p.Turn : p.Turn;
        var s = t.Point(new Vec2(p.X, p.Y)) - Rot(t.Point(default), turn);
        return new Pose(s.X, s.Y, turn, p.Z);
    }

    /// <summary>The rule carried by <paramref name="t"/>: the vectors turned, the points placed, a mirror's sense reversed.</summary>
    static void CarryRule(JsonObject attrs, Placement2D t)
    {
        var o = t.Point(default);
        Vec2 L(Vec2 v) => t.Point(v) - o;
        JsonArray Pt(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));
        foreach (var key in new[] { "step", "fit", "rowStep", "levelStep" })
            if (attrs[key] is JsonArray v)
            {
                var d = L(new Vec2(Json.Number(v.ElementAtOrDefault(0)) ?? 0, Json.Number(v.ElementAtOrDefault(1)) ?? 0));
                attrs[key] = new JsonArray(Math.Round(d.X, 9), Math.Round(d.Y, 9), Json.Number(v.ElementAtOrDefault(2)) ?? 0);
            }
        // A point's height (a string's points and base) kept.
        JsonArray Pz(JsonNode? x)
        {
            var q = Pt(t.Point(Args.TryPoint(x) ?? default));
            if (x is JsonArray { Count: >= 3 } a3) q.Add((JsonNode)(Json.Number(a3[2]) ?? 0));
            return q;
        }
        foreach (var key in new[] { "center", "base" })
            if (Args.TryPoint(attrs[key]) is { }) attrs[key] = Pz(attrs[key]);
        if (attrs["points"] is JsonArray pts)
            attrs["points"] = new JsonArray(pts.Select(x => (JsonNode)Pz(x)).ToArray());
        if (attrs["spiral"] is JsonObject spiral && Args.TryPoint(spiral["center"]) is { } sc)
        {
            spiral["center"] = Pt(t.Point(sc));
            if (Json.Number(spiral["startAngle"]) is var sa)
            {
                var d0 = L(new Vec2(1, 0));
                var turn = Math.Atan2(d0.Y, d0.X) * 180 / Math.PI;
                spiral["startAngle"] = Math.Round((t.Mirrored ? -(sa ?? 0) : sa ?? 0) + turn, 9);
                if (t.Mirrored) spiral["clockwise"] = !(spiral["clockwise"] is JsonValue cw && cw.TryGetValue<bool>(out var c) && c);
            }
        }
        if (Json.Number(attrs["refAngle"]) is { } ra)
        {
            var d = L(new Vec2(Math.Cos(ra * Math.PI / 180), Math.Sin(ra * Math.PI / 180)));
            attrs["refAngle"] = Math.Round(Math.Atan2(d.Y, d.X) * 180 / Math.PI, 9);
        }
        if (t.Mirrored)
        {
            if (Json.Number(attrs["angle"]) is { } an) attrs["angle"] = -an;
            if (Json.Number(attrs["offset"]) is { } off && off != 0) attrs["offset"] = -off;
        }
    }

    static void Delete(ICommandContext ctx, List<string> ids)
    {
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Nothing can delete here.");
        var delete = catalog.Command("element.delete") ?? throw new CommandException("Nothing can delete here.");
        delete.Handler(ctx, new JsonObject { ["ids"] = new JsonArray(ids.Select(x => (JsonNode)x).ToArray()) });
    }

    // ------------------------------------------------------------ the original's changes reaching the copies

    /// <summary>What an element's attributes say of where it is (carried by a move, a turn or a mirror), or of it alone: never carried to the copies.</summary>
    static readonly HashSet<string> Never = [Pins.Key, Pins.LockedToKey, FaceLocks.ByKey, StoredBodies.Key, StoredBodies.BodyOf, StoredBodies.XfKey, StoredBodies.SolidBodyKey,
        StoredBodies.UncutKey, StoredBodies.OpeningsKey, StoredBodies.CutsKey, Joins.AutoKey, Joins.CaptureKey, "imported", Components.Key, Components.MemberKey, MemberKey, "viewId"];

    /// <summary>
    /// The array as a parametric group (decision 1183, Ionuț's of 05.12.2026): what changed on its original (item 0: one element,
    /// or each member of a group or of several elements, matched to the copies' by <see cref="MemberKey"/>) in this command reaches
    /// every copy that still had what the original had before, so a copy changed on its own keeps its change, key by key (an
    /// override, also kept in its item's <see cref="Item.Overrides"/>). <paramref name="geometry"/> false: what a move does not carry
    /// (its type, its sizes, its properties), a height kept at the rule's rise above the original's; where things are (its ends,
    /// its outline, its points, an arc's rise) is each copy's own, so a join that took the original's end does not take the
    /// copies'. True (array.editSource, the user editing the source in the array's edit mode): only that, carried into each copy's
    /// place by the rule (<see cref="Pose.Between"/>). A layer usage changed with it reaches the copies' usages the same way. In the same undo step.
    /// </summary>
    static void Propagate(ICommandContext ctx, IReadOnlyList<Change<Entity>> changes, Entity array, bool geometry = false)
    {
        var m = ctx.Model;
        var items = Items(array);
        if (items.Count < 2) return;
        var source = items[0];
        List<(Item Item, Dictionary<string, string> Pairs)>? copies = null;
        foreach (var s in Members(m, source.Ids))
        {
            if (m.Get(s) is not { } now || now.Class == Groups.Class) continue;
            var change = changes.FirstOrDefault(c => c.Id == s && c.Before != null && c.After != null);
            var usage = geometry ? null : UsageOf(m, s);
            var usageChange = usage != null ? changes.FirstOrDefault(c => c.Id == usage.Id && c.Before != null && c.After != null) : null;
            if (change == null && usageChange == null) continue;
            List<string> keys = [];
            HashSet<string> placed = [];
            if (change != null)
            {
                placed = Placed(m, ctx.Services, change.Before!);
                placed.UnionWith(Placed(m, ctx.Services, change.After!));
                keys = Changed(change.Before!, change.After!).Where(k => !Never.Contains(k) && placed.Contains(k) == geometry).ToList();
            }
            var rise = ElementRise.KeysOf(now, ctx.Describe(now.Class));
            copies ??= items.Skip(1).Select(i => (i, Pairs(m, source, i).GroupBy(p => p.Source).ToDictionary(g => g.Key, g => g.First().Copy))).ToList();
            foreach (var (item, pairs) in copies)
            {
                if (!pairs.TryGetValue(s, out var id) || m.Get(id) is not { } copy || copy.Class != now.Class) continue;
                if (keys.Count > 0 && !(geometry && Overridden(m, source, item, s, Geometry)))
                {
                    var (was, after) = (new Expect(m, ctx.Services, change!.Before!, source.At, item.At, rise, placed), new Expect(m, ctx.Services, change.After!, source.At, item.At, rise, placed));
                    var attrs = copy.CloneAttrs();
                    var any = false;
                    foreach (var k in keys)
                    {
                        if (Overridden(m, source, item, s, k) || !Near(copy.Attrs[k], was.Of(k))) continue;
                        if (after.Of(k) is { } v) attrs[k] = v.DeepClone(); else attrs.Remove(k);
                        any = true;
                    }
                    if (any) ctx.Replace(copy.With(attrs: attrs));
                }
                if (usageChange is { Before: { } ub, After: { } ua } && UsageOf(m, id) is { } theirs)
                {
                    var attrs = theirs.CloneAttrs();
                    var any = false;
                    foreach (var k in Changed(ub, ua))
                    {
                        if (!JsonNode.DeepEquals(theirs.Attrs[k], ub.Attrs[k])) continue;
                        if (ua.Attrs[k] is { } v) attrs[k] = v.DeepClone(); else attrs.Remove(k);
                        any = true;
                    }
                    if (any) ctx.Replace(theirs.With(attrs: attrs));
                }
            }
        }
    }

    /// <summary>
    /// The original given another type (decision 1183): the copies that had its old type take the new one by the same command
    /// (a wall's layers laid again, a column's section), run on them with the same arguments, in the same undo step. Only a
    /// command that says nothing but the ids and the type is run again; any other leaves the copies their types.
    /// </summary>
    sealed class Retype : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            // A batch's steps each in turn (Match Properties, grips, scripts send their type changes as one): audit 24.12.2026, E9.
            if (command == "edit.batch")
            {
                if (args["steps"] is JsonArray steps)
                    foreach (var step in steps.OfType<JsonObject>())
                        if (step["command"] is JsonValue cv && cv.TryGetValue<string>(out var name) && name != "edit.batch" && step["args"] is JsonObject stepArgs)
                            Copies(ctx, edit.RelationChanges, name, stepArgs);
                return result;
            }
            Copies(ctx, edit.RelationChanges, command, args);
            return result;
        }

        /// <summary>The copies given the type the command gave the original (<paramref name="relationChanges"/>: what the command changed).</summary>
        public static void Copies(ICommandContext ctx, IReadOnlyList<Change<Relation>> relationChanges, string command, JsonObject args)
        {
            if (!args.Select(p => p.Key).All(k => k is "id" or "ids" || k.Contains("type", StringComparison.OrdinalIgnoreCase) || k == "name")) return;
            var asked = Args.Ids(args).ToHashSet();
            if (asked.Count == 0 || ctx.Services is not ModuleCatalog catalog || catalog.Command(command) is not { } run) return;
            var m = ctx.Model;
            foreach (var array in All(m).ToList())
            {
                var items = Items(array);
                if (items.Count < 2) continue;
                var source = items[0];
                var copies = new List<string>();
                foreach (var src in Members(m, source.Ids).Where(asked.Contains))
                {
                    var old = relationChanges.Where(r => r.Before is { Class: IfcClass.RelDefinesByType } b && b.Related.Contains(src)).Select(r => r.Before!.Relating).FirstOrDefault();
                    var now = m.RelatingOf(src, IfcClass.RelDefinesByType)?.Id;
                    if (now == null || old == now || !relationChanges.Any(r => (r.Before ?? r.After) is { Class: IfcClass.RelDefinesByType } x && (x.Related.Contains(src) || r.After?.Related.Contains(src) == true))) continue;
                    // Each copy's member of the same key (one element: the copy itself) that had the original's old type.
                    foreach (var item in items.Skip(1))
                        foreach (var (s, c) in Pairs(m, source, item))
                            if (s == src && !asked.Contains(c) && m.Get(c) != null && m.RelatingOf(c, IfcClass.RelDefinesByType)?.Id == old) copies.Add(c);
                }
                if (copies.Count == 0) continue;
                var again = (JsonObject)args.DeepClone();
                again.Remove("id");
                again["ids"] = new JsonArray(copies.Distinct().Select(x => (JsonNode)x).ToArray());
                run.Handler(ctx, again);
            }
        }
    }

    static Entity? UsageOf(IModelView m, string id) => m.RelatingOf(id, IfcClass.RelAssociatesMaterial) is { Class: IfcClass.MaterialLayerSetUsage } u ? u : null;

    static List<string> Changed(Entity before, Entity after) =>
        before.Attrs.Select(p => p.Key).Union(after.Attrs.Select(p => p.Key)).Where(k => !JsonNode.DeepEquals(before.Attrs[k], after.Attrs[k])).ToList();

    /// <summary>
    /// After every command: an array whose path was edited places its items along it again; one whose path is gone keeps
    /// its last line; ids gone are left out, and an array with nothing left goes. Nothing of the elements is driven.
    /// </summary>
    sealed class Watch : IDrivenElements
    {
        public bool Drives(IModelView m, Entity e) => false;

        public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome) { }

        public void After(ICommandContext ctx, IEdit edit, string command)
        {
            if (command is "array.update" or "array.explode") return;
            // A copy changed on its own (in the array's edit mode or not) keeps what it changed, said in its Array section (stage 4).
            if (command is not "element.array") Record(ctx, edit);
            if (command is not ("element.array" or "element.transform" or "element.align" or "element.delete" or "element.copyToStoreys"))
            {
                var changes = edit.EntityChanges;
                foreach (var array in All(ctx.Model).ToList()) Propagate(ctx, changes, array);
            }
            foreach (var array in All(ctx.Model).ToList())
            {
                var items = Items(array);
                var alive = items.Select(i => i with { Ids = i.Ids.Where(id => ctx.Model.Get(id) != null).ToList() }).ToList();
                if (alive.All(i => i.Ids.Count == 0)) { ctx.Remove(array.Id); continue; }
                var attrs = array.CloneAttrs();
                var changed = alive.Zip(items).Any(p => p.First.Ids.Count != p.Second.Ids.Count);
                if (changed) attrs["items"] = ItemsJson(alive);
                if (array.Str("along") is { } along)
                {
                    if (ctx.Model.Get(along) is not { } e || AlongKey(ctx.Model, ctx.Services, attrs, e) is not { } pathKeyNow)
                    {
                        // The path gone: its last line kept, so the array can still be changed.
                        var last = (string?)attrs["pathKey"];
                        // Said in its Array section: the copies stay where they are, along the line the path last had.
                        attrs["pathLost"] = (string?)attrs["pathName"] is { Length: > 0 } pn ? pn : "";
                        attrs.Remove("along");
                        attrs.Remove("pathKey");
                        attrs.Remove("pathName");
                        if ((string?)attrs["kind"] == StringKind)
                        {
                            // A string keeps its line in space.
                            attrs["points"] = new JsonArray([.. (last is { Length: > 0 } ? PointsOfKey3(last) : []).Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]);
                            ctx.Replace(array.With(attrs: attrs));
                            continue;
                        }
                        var line = last is { Length: > 0 } ? ArrayPath.PointsOfKey(last) : [];
                        // Followed from its end: its line kept the way the array ran along it.
                        if (attrs["reverse"] is JsonValue rv && rv.TryGetValue<bool>(out var rb) && rb) line.Reverse();
                        attrs.Remove("reverse");
                        attrs["points"] = new JsonArray(line.Select(p => (JsonNode)new JsonArray(p.X, p.Y)).ToArray());
                        ctx.Replace(array.With(attrs: attrs));
                        continue;
                    }
                    if (pathKeyNow != (string?)attrs["pathKey"])
                    {
                        ctx.Replace(array.With(attrs: attrs));
                        var now = ctx.Model.Get(array.Id)!;
                        Place(ctx, now, now.CloneAttrs(), Rule.Of(ctx.Model, ctx.Services, now.CloneAttrs()));
                        continue;
                    }
                }
                // Laid on the ground or a line (T6): placed again when what it stands on has moved under it.
                if (array.Str("level") is "ground" or "line" && attrs["baseZ"] != null)
                {
                    try
                    {
                        var rule = Rule.Of(ctx.Model, ctx.Services, attrs);
                        var poses = rule.Poses(ctx.Model, out _);
                        var now = Items(array);
                        if (poses.Count == now.Count && now.Zip(poses).Any(x => x.First.Ids.Count > 0 && Math.Abs(x.First.At.Z - x.Second.Z) > 1e-7))
                        {
                            ctx.Replace(array.With(attrs: attrs));
                            var cur = ctx.Model.Get(array.Id)!;
                            Place(ctx, cur, cur.CloneAttrs(), Rule.Of(ctx.Model, ctx.Services, cur.CloneAttrs()));
                            continue;
                        }
                    }
                    catch (CommandException) { }
                }
                if (changed) ctx.Replace(array.With(attrs: attrs));
            }
        }
    }
}
