using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Studio;

/// <summary>
/// Where a part's step was picked, kept by the corners of the bodies' outlines (docs/plan-parts-editor.md §2): a point is a corner, or
/// lies between two or among three of them, so when a parameter moves the corners the picked edge or face is found where they went.
/// A point no corners hold keeps its place in the body's box.
/// </summary>
internal static class PartAnchors
{
    /// <summary>A corner of a body's outline: which piece and loop of it, its place among <c>Count</c> corners, at the body's start (0) or end (1).</summary>
    internal sealed record Corner(string Body, int Piece, int Loop, int Index, int Count, int End, Vec3 At);

    const double Near = 1e-5;

    static JsonObject Json1(Corner c, double w) => new()
    {
        ["body"] = c.Body, ["piece"] = c.Piece, ["loop"] = c.Loop, ["i"] = c.Index, ["n"] = c.Count, ["end"] = c.End, ["w"] = Math.Round(w, 12),
    };

    static JsonArray Weighted(params (Corner C, double W)[] cs) => new([.. cs.Select(x => (JsonNode)Json1(x.C, x.W))]);

    /// <summary>A point's anchor; with <paramref name="normal"/>, the face it lies on faces that way and three corners of it are sought.</summary>
    static JsonNode Of(Vec3 p, List<Corner> corners, (Vec3 Min, Vec3 Max) box, Vec3? normal = null)
    {
        if (normal is { } n)
        {
            var on = corners.Where(c => Math.Abs(Vec3.Dot(c.At - p, n)) < Near).ToList();
            if (on.Count is >= 3 and <= 48)
            {
                (Corner, Corner, Corner, double, double, double)? best = null;
                var least = double.MaxValue;
                for (var i = 0; i < on.Count; i++)
                    for (var j = i + 1; j < on.Count; j++)
                        for (var k = j + 1; k < on.Count; k++)
                        {
                            var (a, b, c) = (on[i], on[j], on[k]);
                            var area = Vec3.Dot(Vec3.Cross(b.At - a.At, c.At - a.At), n);
                            if (Math.Abs(area) < 1e-9 || Math.Abs(area) >= least) continue;
                            if (area < 0) { (b, c) = (c, b); area = -area; }
                            var wa = Vec3.Dot(Vec3.Cross(b.At - p, c.At - p), n) / area;
                            var wb = Vec3.Dot(Vec3.Cross(c.At - p, a.At - p), n) / area;
                            if (wa < -1e-9 || wb < -1e-9 || wa + wb > 1 + 1e-9) continue;
                            least = area;
                            best = (a, b, c, wa, wb, 1 - wa - wb);
                        }
                if (best is var (x, y, z, wx, wy, wz)) return Weighted((x, wx), (y, wy), (z, wz));
            }
        }
        if (corners.Where(c => (c.At - p).Length < Near).OrderBy(c => (c.At - p).Length).FirstOrDefault() is { } at) return Weighted((at, 1));
        if (corners.Count <= 300)
        {
            (Corner A, Corner B, double T)? between = null;
            var shortest = double.MaxValue;
            for (var i = 0; i < corners.Count; i++)
                for (var j = i + 1; j < corners.Count; j++)
                {
                    var d = corners[j].At - corners[i].At;
                    var len = d.Length;
                    if (len < Near || len >= shortest) continue;
                    var t = Vec3.Dot(p - corners[i].At, d) / (len * len);
                    if (t <= 0 || t >= 1 || (corners[i].At + d * t - p).Length > Near) continue;
                    shortest = len;
                    between = (corners[i], corners[j], t);
                }
            if (between is var (a, b, w)) return Weighted((a, 1 - w), (b, w));
        }
        static double F(double v, double lo, double hi) => hi - lo < 1e-9 ? 0 : Math.Round((v - lo) / (hi - lo), 9);
        return new JsonObject { ["box"] = new JsonArray(F(p.X, box.Min.X, box.Max.X), F(p.Y, box.Min.Y, box.Max.Y), F(p.Z, box.Min.Z, box.Max.Z)) };
    }

    /// <summary>The anchors of a step picked on a body: its edges' ends, or its face's point.</summary>
    internal static JsonObject? Make(JsonObject f, PartBodies.Result r, Solid body)
    {
        if (Measure.Bounds(body) is not { } b) return null;
        var box = (b.Min, b.Max);
        var o = new JsonObject();
        if ((string?)f["op"] is "chamfer" or "fillet")
        {
            if (Features.P(f["a"]) is { } p && Features.P(f["b"]) is { } q) { o["a"] = Of(p, r.Corners, box); o["b"] = Of(q, r.Corners, box); }
            if (f["edges"] is JsonArray edges)
                o["edges"] = new JsonArray([.. edges.OfType<JsonArray>().Select(e => (JsonNode)new JsonArray(Of(Features.P(e[0])!.Value, r.Corners, box), Of(Features.P(e[1])!.Value, r.Corners, box)))]);
        }
        else if ((string?)f["op"] == "pushPull" && Features.P(f["point"]) is { } at && Features.P(f["normal"]) is { } n) o["point"] = Of(at, r.Corners, box, n.Normalized());
        return o.Count == 0 ? null : o;
    }

    /// <summary>Where an anchor is now, and the way its three corners face; null when a corner it needs is gone.</summary>
    static (Vec3 At, Vec3? Normal)? Now(JsonNode? anchor, PartBodies.Result r, (Vec3 Min, Vec3 Max)? box)
    {
        if (anchor is JsonObject o && Features.P(o["box"]) is { } t && box is { } b)
            return (new Vec3(b.Min.X + (b.Max.X - b.Min.X) * t.X, b.Min.Y + (b.Max.Y - b.Min.Y) * t.Y, b.Min.Z + (b.Max.Z - b.Min.Z) * t.Z), null);
        if (anchor is not JsonArray list) return null;
        var at = Vec3.Zero;
        var found = new List<Vec3>();
        foreach (var c in list.OfType<JsonObject>())
        {
            int N(string key) => (int)(Json.Number(c[key]) ?? -1);
            var hit = r.Corners.FirstOrDefault(x => x.Index == N("i") && x.Count == N("n") && x.End == N("end") && x.Loop == N("loop") && x.Piece == N("piece") && x.Body.Equals((string?)c["body"], StringComparison.OrdinalIgnoreCase));
            if (hit == null) return null;
            at += hit.At * (Json.Number(c["w"]) ?? 0);
            found.Add(hit.At);
        }
        if (found.Count == 0) return null;
        var n = found.Count == 3 ? Vec3.Cross(found[1] - found[0], found[2] - found[0]) : Vec3.Zero;
        return (at, n.Length > 1e-9 ? n.Normalized() : null);
    }

    /// <summary>A step's picks put where its anchors are now; a pick whose corner is gone stays as it was stored.</summary>
    internal static void Put(JsonObject f, JsonObject anchors, PartBodies.Result r)
    {
        (Vec3, Vec3)? box = null;
        foreach (var t in r.Of((string?)f["on"])) if (Measure.Bounds(t.Solid) is { } b) { box = (b.Min, b.Max); break; }
        if (Now(anchors["a"], r, box) is { } a && Now(anchors["b"], r, box) is { } b2) { f["a"] = Features.J(a.At); f["b"] = Features.J(b2.At); }
        if (anchors["edges"] is JsonArray edges && f["edges"] is JsonArray stored)
            for (var i = 0; i < edges.Count && i < stored.Count; i++)
                if (edges[i] is JsonArray pair && Now(pair[0], r, box) is { } p && Now(pair[1], r, box) is { } q) stored[i] = new JsonArray(Features.J(p.At), Features.J(q.At));
        if (Now(anchors["point"], r, box) is { } at)
        {
            f["point"] = Features.J(at.At);
            if (at.Normal is { } n) f["normal"] = Features.J(n);
        }
    }

    /// <summary>A body renamed in a step's anchors.</summary>
    internal static void Rename(JsonNode? n, string from, string to)
    {
        if (n is JsonObject o)
        {
            if (((string?)(o["body"] as JsonValue))?.Equals(from, StringComparison.OrdinalIgnoreCase) == true) o["body"] = to;
            foreach (var (_, x) in o.ToList()) if (x is JsonObject or JsonArray) Rename(x, from, to);
        }
        else if (n is JsonArray a) foreach (var x in a) Rename(x, from, to);
    }
}
