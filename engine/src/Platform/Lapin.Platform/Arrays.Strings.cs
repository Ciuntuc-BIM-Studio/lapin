using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A module's elements whose line runs in space (a 3D path): what a string array (<c>kind: "string"</c>) follows, heights and all.
/// Null when the element has no such line; the array then follows its plan line (<see cref="Arrays.Follow"/>) at its own height.
/// </summary>
public interface IArrayLines3D
{
    IReadOnlyList<Vec3>? LineOf(IModelView m, Entity e);
}

/// <summary>
/// An array strung along a line in space (the Christmas model's gap 3): a light string's bulbs, Modify → Light string. Its rule,
/// besides an array along a path's count, spacing, start and end:
/// <list type="bullet">
/// <item><c>points</c>: [[x, y, z]…] (a point in plan only at <c>z</c>), <c>closed</c> round to the first again; or <c>along</c> an
/// element (a 3D path's line, or a plan line at <c>z</c>, heights where it has them); or <c>spiral</c>: {center [x, y], z, height,
/// turns, radius, radiusTop?, startAngle? (degrees), clockwise?}, turns round an upright axis from its radius at the bottom to its top
/// one (a cone; the same: a cylinder), a tree's garland.</item>
/// <item><c>sag</c>: the depth the string hangs at mid-span between its supports (its points, or hooks every <c>sagEvery</c> along
/// each straight piece), a catenary (<c>sagShape</c>, the default) or a parabola, measured down from the straight line between them.</item>
/// <item><c>cycle</c> and <c>phase</c>: the array takes every cycle-th place from the phase-th, so several parts alternate along one
/// string (one array each, the same rule).</item>
/// </list>
/// Each copy is placed by a move and its z (never turned), so copies of a part stay instances of its one shared body; the line is
/// made by the chord rule (<see cref="Chords"/>), and the copies are laid along it by length in space.
/// </summary>
public static partial class Arrays
{
    public const string StringKind = "string";

    /// <summary>A spiral round an upright axis.</summary>
    public sealed record Spiral(Vec2 Center, double Z, double Height, double Turns, double Radius, double RadiusTop, double StartAngle, bool Clockwise)
    {
        public static Spiral? Of(JsonNode? n)
        {
            if (n is not JsonObject o) return null;
            var c = Args.TryPoint(o["center"]) ?? throw new CommandException("A spiral needs its centre [x, y].");
            var s = new Spiral(c, Json.Number(o["z"]) ?? 0, Json.Number(o["height"]) ?? 0, Json.Number(o["turns"]) ?? 0, Json.Number(o["radius"]) ?? 0,
                Json.Number(o["radiusTop"]) ?? Json.Number(o["radius"]) ?? 0, Json.Number(o["startAngle"]) ?? 0, o["clockwise"] is JsonValue v && v.TryGetValue<bool>(out var b) && b);
            if (!(s.Turns > 0) || !double.IsFinite(s.Turns)) throw new CommandException("A spiral turns more than nothing (turns).");
            if (!(s.Radius >= 0) || !(s.RadiusTop >= 0) || s.Radius + s.RadiusTop < 1e-6) throw new CommandException("A spiral needs a radius at its bottom, at its top, or both.");
            if (!double.IsFinite(s.Height + s.Z + s.StartAngle)) throw new CommandException("A spiral's height, z and start angle are numbers.");
            return s;
        }

        /// <summary>Its line: each turn in as many pieces as the chord rule asks at its larger radius.</summary>
        public List<Vec3> Line()
        {
            var per = Chords.Circle(Math.Max(Radius, RadiusTop));
            var n = Math.Max(2, (int)Math.Ceiling(Turns * per));
            var o = new List<Vec3>(n + 1);
            var sign = Clockwise ? -1 : 1;
            for (var i = 0; i <= n; i++)
            {
                var u = (double)i / n;
                var a = StartAngle * Math.PI / 180 + sign * 2 * Math.PI * Turns * u;
                var r = Radius + (RadiusTop - Radius) * u;
                o.Add(new Vec3(Center.X + r * Math.Cos(a), Center.Y + r * Math.Sin(a), Z + Height * u));
            }
            return o;
        }
    }

    /// <summary>The depth a span hangs at a share t (0…1) of it: a parabola, or a catenary of the same span and sag.</summary>
    static Func<double, double> Droop(double length, double sag, bool catenary)
    {
        if (!catenary || length < 1e-9) return t => 4 * sag * t * (1 - t);
        var a = CatenaryParameter(length, sag);
        var top = a * Math.Cosh(length / (2 * a));
        return t => top - a * Math.Cosh((t - 0.5) * length / a);
    }

    /// <summary>The catenary's a for a span and its sag: a (cosh(L / 2a) − 1) = sag, by halving.</summary>
    static double CatenaryParameter(double length, double sag)
    {
        double F(double a) => a * (Math.Cosh(length / (2 * a)) - 1) - sag;
        var (lo, hi) = (length / 1000, length * length / (8 * sag) * 2 + length);
        for (var k = 0; k < 200 && hi - lo > 1e-12 * hi; k++)
        {
            var mid = (lo + hi) / 2;
            if (F(mid) > 0) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }

    /// <summary>The line a string rule runs along, in space, sags and all.</summary>
    internal static List<Vec3> StringLine(Rule r)
    {
        if (r.Spiral is { } sp) return sp.Line();
        List<Vec3> supports;
        if (r.Along != null)
        {
            var e = r.ModelView?.Get(r.Along) ?? throw new CommandException("The path the string follows is not in the model.");
            supports = LineOf(r.ModelView!, r.Services, e, r.Z) ?? throw new CommandException($"A string cannot follow „{e.Name}”: it has no line.");
        }
        else supports = [.. r.Points3!];
        if (r.Closed && supports.Count > 2 && (supports[0] - supports[^1]).Length > 1e-9) supports.Add(supports[0]);
        var clean = new List<Vec3>();
        foreach (var p in supports) if (clean.Count == 0 || (p - clean[^1]).Length > 1e-9) clean.Add(p);
        if (clean.Count < 2) throw new CommandException("A string needs two different points.");
        if (r.Sag <= 1e-9) return clean;
        // Hooks every sagEvery along each straight piece (the given points always among them), then each span hung.
        var hooks = new List<Vec3> { clean[0] };
        for (var i = 1; i < clean.Count; i++)
        {
            var (a, b) = (clean[i - 1], clean[i]);
            var k = r.SagEvery > 1e-9 ? Math.Max(1, (int)Math.Round((b - a).Length / r.SagEvery)) : 1;
            for (var j = 1; j <= k; j++) hooks.Add(a + (b - a) * ((double)j / k));
        }
        var line = new List<Vec3> { hooks[0] };
        for (var i = 1; i < hooks.Count; i++)
        {
            var (a, b) = (hooks[i - 1], hooks[i]);
            var L = (b - a).Length;
            var droop = Droop(L, r.Sag, r.SagShape != "parabola");
            // By the chord rule at the bottom of the curve (its tightest), over the turn from one end to the other.
            var bottom = r.SagShape == "parabola" ? L * L / (8 * r.Sag) : CatenaryParameter(L, r.Sag);
            var slope = r.SagShape == "parabola" ? 4 * r.Sag / L : Math.Sinh(L / (2 * bottom));
            var n = Math.Max(2, Chords.Count(bottom, 2 * Math.Atan(slope), 2));
            if (n % 2 == 1) n++; // a point at mid-span, its lowest
            for (var j = 1; j <= n; j++)
            {
                var t = (double)j / n;
                var p = a + (b - a) * t;
                line.Add(p with { Z = p.Z - droop(t) });
            }
        }
        return line;
    }

    /// <summary>An element's line in space: a module's own 3D line, else its plan line at its heights (or at <paramref name="z"/>).</summary>
    public static List<Vec3>? LineOf(IModelView m, IServices? services, Entity e, double z)
    {
        if (services != null)
            foreach (var s in services.All<IArrayLines3D>())
                if (s.LineOf(m, e) is { Count: >= 2 } l) return [.. l];
        if (Follow(m, services, e) is not { } path) return null;
        var drawn = path.Drawn;
        var run = 0.0;
        var total = 0.0;
        for (var i = 1; i < drawn.Count; i++) total += (drawn[i] - drawn[i - 1]).Length;
        var o = new List<Vec3>();
        for (var i = 0; i < drawn.Count; i++)
        {
            if (i > 0) run += (drawn[i] - drawn[i - 1]).Length;
            var h = path.Height?.Invoke(total < 1e-12 ? 0 : run * path.Length / total);
            o.Add(new Vec3(drawn[i].X, drawn[i].Y, h ?? z));
        }
        return o;
    }

    /// <summary>What tells a line in space from the same line changed: its points to a tenth of a millimetre.</summary>
    static string Key3(IEnumerable<Vec3> line) =>
        string.Join(";", line.Select(p => string.Create(CultureInfo.InvariantCulture, $"{Math.Round(p.X, 4)},{Math.Round(p.Y, 4)},{Math.Round(p.Z, 4)}")));

    static List<Vec3> PointsOfKey3(string key) =>
        [.. key.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(',')).Where(x => x.Length >= 3)
            .Select(x => new Vec3(double.Parse(x[0], CultureInfo.InvariantCulture), double.Parse(x[1], CultureInfo.InvariantCulture), double.Parse(x[2], CultureInfo.InvariantCulture)))];

    /// <summary>A point of a line at a distance along it in space, with the cumulative lengths of its points.</summary>
    static Vec3 PointAlong(IReadOnlyList<Vec3> line, double[] at, double s)
    {
        var i = Array.BinarySearch(at, s);
        if (i >= 0) return line[i];
        i = ~i;
        if (i <= 0) return line[0];
        if (i >= line.Count) return line[^1];
        var span = at[i] - at[i - 1];
        return span < 1e-12 ? line[i] : line[i - 1] + (line[i] - line[i - 1]) * ((s - at[i - 1]) / span);
    }

    /// <summary>The places a string rule puts its copies (all of them, before its cycle picks its own), and its line.</summary>
    internal static (List<Vec3> Places, List<Vec3> Line) StringPlaces(Rule r)
    {
        var line = StringLine(r);
        var at = new double[line.Count];
        for (var i = 1; i < line.Count; i++) at[i] = at[i - 1] + (line[i] - line[i - 1]).Length;
        var length = at[^1];
        var (s0, s1) = (r.Start, length - r.End);
        if (s1 < s0 - 1e-9) throw new CommandException($"The string is {length:0.###} m long: its start and end distances leave nothing to hang the copies on.");
        var span = Math.Max(0, s1 - s0);
        var closed = (line[0] - line[^1]).Length < 1e-6 && r.Start < 1e-9 && r.End < 1e-9;
        var places = new List<double>();
        var most = Most * Math.Max(1, r.Cycle);
        if (r.Spacing is { } sp)
        {
            var n = r.Count >= 2 ? r.Count : (int)Math.Floor(span / sp + 1e-9) + 1;
            if (closed && r.Count < 2 && Math.Abs(span - sp * (n - 1)) < 1e-6 && n > 1) n--; // the last not on the first
            if (n > most) throw new CommandException($"At {sp:0.###} m along {span:0.###} m there would be more than {most} copies.");
            if (sp * (n - 1) > span + 1e-6) throw new CommandException($"{n} copies {sp:0.###} m apart need {sp * (n - 1):0.###} m; the string has {span:0.###} m for them.");
            for (var i = 0; i < n; i++) places.Add(s0 + sp * i);
        }
        else
        {
            if (!(r.Count >= 2 && r.Count <= most)) throw new CommandException($"A string has 2 to {most} copies.");
            for (var i = 0; i < r.Count; i++) places.Add(s0 + span * i / (closed ? r.Count : r.Count - 1));
        }
        return ([.. places.Select(s => PointAlong(line, at, s))], line);
    }

    /// <summary>A string rule's own fields read (<see cref="Rule.Of"/>).</summary>
    static void ReadString(Rule r, JsonObject a)
    {
        r.Z = Json.Number(a["z"]) ?? 0;
        r.Along = (string?)a["along"] is { Length: > 0 } along ? along : null;
        r.Points3 = a["points"] is JsonArray pts
            ? [.. pts.Select(p => Args.TryPoint3(p, needZ: false) is { } v ? (p is JsonArray { Count: >= 3 } ? v : v with { Z = r.Z }) : throw new CommandException("A string's points are [[x, y, z], …]."))]
            : null;
        r.Spiral = Spiral.Of(a["spiral"]);
        if (r.Along == null && r.Points3 == null && r.Spiral == null) throw new CommandException("A string needs its line: points, an element to follow (along) or a spiral.");
        r.Spacing = Json.Number(a["spacing"]) is { } sp and > 0 ? sp : null;
        if (a["spacing"] != null && r.Spacing == null) throw new CommandException("The spacing along a string must be more than nothing.");
        r.Start = Math.Max(0, Json.Number(a["start"]) ?? 0);
        r.End = Math.Max(0, Json.Number(a["end"]) ?? 0);
        r.Closed = a["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var cb) && cb;
        r.Sag = Math.Max(0, Json.Number(a["sag"]) ?? 0);
        r.SagEvery = Math.Max(0, Json.Number(a["sagEvery"]) ?? 0);
        r.SagShape = (string?)a["sagShape"] ?? "catenary";
        if (r.SagShape is not ("catenary" or "parabola")) throw new CommandException("A string hangs as a catenary or a parabola (sagShape).");
        if (r.Sag > 0 && r.Spiral != null) throw new CommandException("A spiral does not sag: give its line points to hang between.");
        r.Cycle = Math.Max(1, (int)Math.Round(Json.Number(a["cycle"]) ?? 1));
        r.Phase = (int)Math.Round(Json.Number(a["phase"]) ?? 0);
        if (r.Phase < 0 || r.Phase >= r.Cycle) throw new CommandException("A string's phase is from 0 to its cycle less one.");
        if (!double.IsFinite(r.Z + r.Start + r.End + r.Sag + r.SagEvery)) throw new CommandException("A string's numbers must be numbers.");
        if (a["base"] is JsonArray { Count: >= 3 } b && Json.Number(b[2]) is { } bz) r.BaseZ3 = bz;
    }

    /// <summary>A string's poses: each of its places (its cycle's share), moved from its base point (the first place unless given).</summary>
    static List<Pose> StringPoses(Rule r, out ArrayPath path)
    {
        var (all, line) = StringPlaces(r);
        var mine = all.Where((_, i) => i % r.Cycle == r.Phase).ToList();
        if (mine.Count == 0) throw new CommandException("The string is too short for every part to have a place on it.");
        if (mine.Count > Most) throw new CommandException($"An array has up to {Most} items: give the string a wider spacing.");
        r.Line3 = line;
        if (!r.HasBase) { r.Base = mine[0].Xy; r.HasBase = true; r.BaseZ3 = mine[0].Z; }
        r.BaseZ3 ??= mine[0].Z;
        var bz = r.BaseZ3.Value;
        var drawn = line.Select(p => p.Xy).ToList();
        var length = 0.0;
        for (var i = 1; i < line.Count; i++) length += (line[i] - line[i - 1]).Length;
        path = new ArrayPath(length, _ => (drawn[0], new Vec2(1, 0)), drawn) { KeyText = Key3(line) };
        return [.. mine.Select(p => new Pose(p.X - r.Base.X, p.Y - r.Base.Y, 0, p.Z - bz))];
    }

    /// <summary>The line of a string array as its rule puts it now, in space (a cable along it, its preview); null for another array.</summary>
    public static List<Vec3>? StringLineOf(IModelView m, IServices? services, Entity array)
    {
        if (array.Str("kind") != StringKind) return null;
        try { return StringLine(Rule.Of(m, services, array.CloneAttrs())); }
        catch (CommandException) { return null; }
    }

    /// <summary>The key of the line an array follows along an element now: a string's in space, another's in plan; null when it can no longer.</summary>
    static string? AlongKey(IModelView m, IServices? services, JsonObject attrs, Entity e)
    {
        if ((string?)attrs["kind"] == StringKind) return LineOf(m, services, e, Json.Number(attrs["z"]) ?? 0) is { } l ? Key3(l) : null;
        return Follow(m, services, e)?.Key;
    }

    /// <summary>
    /// array.update's work, for a module that changes an array its own way (a light string changes its arrays together): the rule's
    /// keys given replace the array's, and its items are placed again (those that stay keep their ids).
    /// </summary>
    public static JsonObject Update(ICommandContext ctx, Entity array, JsonObject a)
    {
        var attrs = array.CloneAttrs();
        foreach (var key in RuleKeys)
            if (a.ContainsKey(key))
            {
                if (a[key] is null) attrs.Remove(key); else attrs[key] = a[key]!.DeepClone();
            }
        // A new path replaces the old (an element, points or a spiral, one of them); the base point and the reference direction stay,
        // so each copy turns from the original as before.
        if (a.ContainsKey("along") || a.ContainsKey("points") || a.ContainsKey("spiral"))
        {
            if (!a.ContainsKey("reverse")) attrs.Remove("reverse");
            var given = new[] { "along", "points", "spiral" }.Where(k => a.ContainsKey(k) && a[k] is not null).ToList();
            if (given.Count == 1) foreach (var k in new[] { "along", "points", "spiral" }) if (k != given[0]) attrs.Remove(k);
        }
        Grips(ctx.Model, ctx.Services, attrs, a);
        var rule = Rule.Of(ctx.Model, ctx.Services, attrs);
        return Place(ctx, array, attrs, rule);
    }
}

public static partial class Arrays
{
    /// <summary>Every place a string rule (its attributes, <c>kind</c> aside) puts a copy, before any cycle picks its share; and its line.</summary>
    public static (List<Vec3> Places, List<Vec3> Line) StringPlacesOf(IModelView m, IServices? services, JsonObject rule)
    {
        var attrs = (JsonObject)rule.DeepClone();
        attrs["kind"] = StringKind;
        attrs.Remove("cycle");
        attrs.Remove("phase");
        return StringPlaces(Rule.Of(m, services, attrs));
    }

    /// <summary>The keys of a string's rule (what a light string passes on to its arrays).</summary>
    public static readonly string[] StringKeys = ["points", "along", "z", "spiral", "spacing", "count", "start", "end", "closed", "sag", "sagEvery", "sagShape"];
}
