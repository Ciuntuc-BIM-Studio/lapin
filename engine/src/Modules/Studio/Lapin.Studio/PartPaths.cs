using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// What a part's body is swept along (decision 1104): the line of a sketch (<c>path: {sketch, shape?}</c>), carried on through the
/// lines of others where they meet, on any plane (<c>more: [sketch ids]</c>), or points in the part's space, numbers or formulas
/// (<c>path: {points: [[x, y, z]…], smooth? | radius?}</c>): straight between them, their corners rounded, or one smooth curve.
/// </summary>
internal static class PartPaths
{
    const double Join = 1e-5;

    /// <summary>The sketches a path is drawn on.</summary>
    internal static IEnumerable<string?> Sketches(JsonObject path) =>
        (path["points"] == null ? new[] { (string?)path["sketch"] } : []).Concat((path["more"] as JsonArray ?? []).Select(x => (string?)x));

    static bool Flag(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>The path in the part's frame, and the way a raised one rises: square to its sketch (upright for points).</summary>
    internal static (List<Vec3> Line, Vec3 Up) Of(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, Vec3 own)
    {
        var path = b["path"] as JsonObject ?? throw new CommandException($"{name} needs a path: a sketch with an open line.");
        if (path["points"] is JsonArray given)
        {
            var pts = given.OfType<JsonArray>().Where(p => p.Count == 3).Select(p => own + Parts.Offset(p, values, $"{name}'s path")).ToList();
            if (pts.Count < 2) throw new CommandException($"{name}'s path needs two points at least.");
            for (var i = pts.Count - 1; i > 0; i--) if ((pts[i] - pts[i - 1]).Length < 1e-9) pts.RemoveAt(i);
            if (Flag(path["smooth"]) && pts.Count > 2) return (BSplineCurve.Interpolate(pts, Math.Min(3, pts.Count - 1)).Polyline(), Vec3.UnitZ);
            var r = path["radius"] == null ? 0 : Parts.Eval(path["radius"], values, $"{name}'s corner radius");
            return (r > 0 ? Rounded(pts, r, name) : pts, Vec3.UnitZ);
        }
        var up = Vec3.UnitZ;
        List<Vec3> Line(string? id, string? shape, bool first)
        {
            var ps = PartSketches.Find(def, id) ?? throw new CommandException($"{name}'s path is gone.");
            var (pu, pv, pn) = Parts.Frame((string?)ps["plane"] ?? "xy");
            if (first) up = pn;
            var po = own + Parts.Offset(ps["offset"], values, name);
            var line = PartSketches.Path(PartSketches.Solved(ps, values), shape) ?? throw new CommandException($"{name}'s path has no line in its sketch.");
            return [.. line.Select(p => po + pu * p.X + pv * p.Y)];
        }
        var whole = Line((string?)path["sketch"], (string?)path["shape"], true);
        foreach (var id in (path["more"] as JsonArray ?? []).Select(x => (string?)x))
        {
            var next = Line(id, null, false);
            bool Near(Vec3 p, Vec3 q) => (p - q).Length < Join;
            if (Near(next[0], whole[^1])) whole.AddRange(next.Skip(1));
            else if (Near(next[^1], whole[^1])) whole.AddRange(Enumerable.Reverse(next).Skip(1));
            else if (Near(next[^1], whole[0])) whole.InsertRange(0, next.SkipLast(1));
            else if (Near(next[0], whole[0])) whole.InsertRange(0, Enumerable.Reverse(next).SkipLast(1));
            else throw new CommandException($"{name}: the line of „{(string?)PartSketches.Find(def, id)!["name"]}” does not meet an end of its path.");
        }
        return (whole, up);
    }

    /// <summary>The corners of a path rounded by a radius, by the one rule for curves.</summary>
    static List<Vec3> Rounded(List<Vec3> pts, double r, string name)
    {
        var closed = pts.Count >= 4 && (pts[0] - pts[^1]).Length < 1e-9;
        var n = pts.Count - (closed ? 1 : 0);
        var takes = new double[n];
        Vec3 P(int i) => pts[(i + n) % n];
        double Turn(int i) { var (a, b) = ((P(i) - P(i - 1)).Normalized(), (P(i + 1) - P(i)).Normalized()); return Math.Atan2(Vec3.Cross(a, b).Length, Vec3.Dot(a, b)); }
        for (var i = closed ? 0 : 1; i < (closed ? n : n - 1); i++) takes[i] = Turn(i) is > 1e-6 and var t ? r * Math.Tan(t / 2) : 0;
        for (var i = 0; i < (closed ? n : n - 1); i++)
            if (takes[i] + takes[(i + 1) % n] > (P(i + 1) - P(i)).Length + 1e-9) throw new CommandException($"{name}: side {i + 1} of its path is too short for corners of that radius.");
        var o = new List<Vec3>();
        for (var i = 0; i < n; i++)
        {
            if (takes[i] <= 0) { o.Add(P(i)); continue; }
            var (a, b) = ((P(i) - P(i - 1)).Normalized(), (P(i + 1) - P(i)).Normalized());
            var axis = Vec3.Cross(a, b).Normalized();
            var turn = Turn(i);
            var from = P(i) - a * takes[i];
            var centre = from + Vec3.Cross(axis, a) * r;
            var steps = Chords.Count(r, turn);
            for (var k = 0; k <= steps; k++) o.Add(Features.Turn(from, centre, axis, turn * k / steps));
        }
        if (closed) o.Add(o[0]);
        return o;
    }
}
