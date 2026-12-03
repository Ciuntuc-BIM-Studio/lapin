using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Native walls along a drafted shape (docs/plan-studio-thick.md: Studio's Ring, Box and Wall on a plan): a line or an open
/// polyline makes a chain of walls, a closed polyline a closed loop, an arc curved walls, a circle four quarter walls, each
/// of the wall type given (the project's default without), joined at their corners as one drawn by hand would be. Where
/// the wall lies on the line is its justification: <c>left</c>, <c>right</c> or <c>centre</c> of it as drawn, or
/// <c>inside</c> and <c>outside</c> a closed shape; the type's whole thickness is laid off the line, whatever its core.
/// A closed shape may also take a floor at its bottom and one at its top (the type's default floor, its outline the shape).
/// </summary>
public static class WallsAlong
{
    readonly record struct Seg(Vec2 A, Vec2 B, double Rise);

    static Vec2 P(JsonNode? n) => n is JsonArray { Count: >= 2 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y ? new Vec2(x, y) : throw new CommandException("A shape's point is [x, y].");

    /// <summary>The shape's line as straight or curved pieces, counter-clockwise when closed, moved <paramref name="left"/> to its left; its outline when closed (with its edges' rises when some are arcs).</summary>
    static (List<Seg> Segs, List<Vec2>? Outline, List<double>? Rises) Path(JsonObject shape, Func<bool, bool, double> leftOf)
    {
        // A polyline with arc sides (forum topic 344, decision 998, stage 3): curved walls along them, not their chords.
        if ((string?)shape["type"] == "polyline" && shape["bulges"] is JsonArray bj && bj.Any(b => Math.Abs(Json.Number(b) ?? 0) > 1e-12))
            return Bent(shape, leftOf);
        var (segs, outline) = Plain(shape, leftOf);
        return (segs, outline, null);
    }

    static (List<Seg> Segs, List<Vec2>? Outline) Plain(JsonObject shape, Func<bool, bool, double> leftOf)
    {
        switch ((string?)shape["type"])
        {
            case "line":
            {
                var pts = Offsets.Open([P(shape["a"]), P(shape["b"])], leftOf(false, false));
                return ([new Seg(pts[0], pts[1], 0)], null);
            }
            case "polyline":
            {
                var closed = shape["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c;
                var raw = Offsets.Clean((shape["pts"] as JsonArray ?? []).Select(P).ToList(), closed);
                if (raw.Count < 2 || (closed && raw.Count < 3)) throw new CommandException("The polyline needs more points.");
                if (!closed)
                {
                    var o = Offsets.Open(raw, leftOf(false, false));
                    return (o.Zip(o.Skip(1), (a, b) => new Seg(a, b, 0)).ToList(), null);
                }
                var drawnCw = Polygon2.SignedArea(raw) < 0;
                var ccw = drawnCw ? raw.AsEnumerable().Reverse().ToList() : raw;
                // Left of a counter-clockwise outline is inside it: moved left, the outline shrinks.
                var loop = Offsets.Loop(ccw, -leftOf(true, drawnCw));
                return (loop.Select((p, i) => new Seg(p, loop[(i + 1) % loop.Count], 0)).ToList(), ccw);
            }
            case "circle":
            {
                var (cc, r) = (P(shape["c"]), Json.Number(shape["r"]) ?? 0);
                var rr = r - leftOf(true, false);
                if (!(rr > 1e-3)) throw new CommandException("The walls would meet at the circle's centre: the circle is too small for them.");
                var outline = Enumerable.Range(0, 64).Select(i => cc + new Vec2(Math.Cos(Math.PI * i / 32), Math.Sin(Math.PI * i / 32)) * r).ToList();
                return (Arcs(cc, rr, 0, 2 * Math.PI), outline);
            }
            case "arc":
            {
                var (cc, r) = (P(shape["c"]), Json.Number(shape["r"]) ?? 0);
                var (s0, s1) = (Json.Number(shape["start"]) ?? 0, Json.Number(shape["end"]) ?? 0);
                var sweep = ((s1 - s0) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI);
                if (sweep < 1e-9) sweep = 2 * Math.PI;
                var rr = r - leftOf(false, false);
                if (!(rr > 1e-3)) throw new CommandException("The wall would reach past the arc's centre.");
                return (Arcs(cc, rr, s0, sweep), null);
            }
        }
        throw new CommandException("Walls are laid along a line, a polyline, an arc or a circle.");
    }

    static double Norm(double a) { a %= 2 * Math.PI; return a < 0 ? a + 2 * Math.PI : a; }

    /// <summary>
    /// A drafted polyline with arc sides (its <c>bulges</c>, DXF's tan(θ/4) a vertex) as walls: each straight side one wall, each
    /// arc side curved walls of a quarter turn at most, all moved <paramref name="leftOf"/> to its left (a straight side square to
    /// itself, an arc about its centre); where moved sides no longer meet, they are brought to where their lines or circles cross
    /// nearest the old corner. Counter-clockwise when closed; the outline its corners and each edge's rise.
    /// </summary>
    static (List<Seg> Segs, List<Vec2>? Outline, List<double>? Rises) Bent(JsonObject shape, Func<bool, bool, double> leftOf)
    {
        var closed = shape["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var c0) && c0;
        var rawPts = (shape["pts"] as JsonArray ?? []).Select(P).ToList();
        var rawB = (shape["bulges"] as JsonArray ?? []).Select(b => Json.Number(b) ?? 0).ToList();
        // Points that repeat go, their sides with them.
        var pts = new List<Vec2>();
        var bs = new List<double>();
        for (var i = 0; i < rawPts.Count; i++)
        {
            if (pts.Count > 0 && (rawPts[i] - pts[^1]).Length < 1e-9) { if (i < rawB.Count && Math.Abs(rawB[i]) > 1e-12) bs[^1] = rawB[i]; continue; }
            pts.Add(rawPts[i]); bs.Add(i < rawB.Count ? rawB[i] : 0);
        }
        if (closed && pts.Count > 1 && (pts[0] - pts[^1]).Length < 1e-9) { pts.RemoveAt(pts.Count - 1); bs.RemoveAt(bs.Count - 1); }
        var n = pts.Count;
        if (n < 2) throw new CommandException("The polyline needs more points.");
        var sides = closed ? n : n - 1;
        static (Vec2 C, double R, double Turn) ArcOf(Vec2 a, Vec2 b, double bulge)
        {
            var turn = 4 * Math.Atan(bulge);
            var chord = (b - a).Length;
            var left = ((b - a) * (1 / chord)).Perp;
            return ((a + b) * 0.5 + left * (chord / 2 / Math.Tan(turn / 2)), chord / (2 * Math.Sin(Math.Abs(turn) / 2)), turn);
        }
        var drawnCw = false;
        if (closed)
        {
            // Its area with the arcs: the vertices' polygon and each arc's segment.
            var area = 0.0;
            for (var k = 0; k < n; k++)
            {
                var (a, b) = (pts[k], pts[(k + 1) % n]);
                area += Vec2.Cross(a, b) / 2;
                if (Math.Abs(bs[k]) > 1e-12) { var (_, r, t) = ArcOf(a, b, bs[k]); area += r * r / 2 * (t - Math.Sin(t)); }
            }
            drawnCw = area < 0;
            if (drawnCw)
            {
                // Taken the other way round: side m runs back along side n − 2 − m, its bulge turned round.
                var rp = Enumerable.Range(0, n).Select(m => pts[n - 1 - m]).ToList();
                var rb = Enumerable.Range(0, n).Select(m => -bs[((n - 2 - m) % n + n) % n]).ToList();
                (pts, bs) = (rp, rb);
            }
        }
        var d = leftOf(closed, drawnCw);
        // Each side moved: its ends, its circle (null straight) and the way it turns.
        var moved = new List<(Vec2 A, Vec2 B, Vec2? C, double R, int Sense, PathEdits.Curve Support)>();
        for (var k = 0; k < sides; k++)
        {
            var (a, b) = (pts[k], pts[(k + 1) % n]);
            if (Math.Abs(bs[k]) <= 1e-12)
            {
                var left = (b - a).Normalized().Perp * d;
                moved.Add((a + left, b + left, null, 0, 0, PathEdits.Curve.Line(a + left, b + left)));
                continue;
            }
            var (cc, r, turn) = ArcOf(a, b, bs[k]);
            // Left of an anticlockwise arc is toward its centre.
            var r2 = turn > 0 ? r - d : r + d;
            if (!(r2 > 1e-3)) throw new CommandException("The walls would reach past an arc side's centre: the arc is too tight for them.");
            moved.Add((cc + (a - cc) * (r2 / r), cc + (b - cc) * (r2 / r), cc, r2, Math.Sign(turn), PathEdits.Curve.Round(cc, r2)));
        }
        // The corners met again.
        for (var k = 0; k < (closed ? sides : sides - 1); k++)
        {
            var next = (k + 1) % sides;
            var (x, y) = (moved[k], moved[next]);
            if ((x.B - y.A).Length < 1e-9) continue;
            var corner = pts[(k + 1) % n];
            var hits = PathEdits.Cross(x.Support, y.Support);
            if (hits.Count == 0) throw new CommandException("The walls cannot meet at a corner of the polyline at that justification: lay them centred on it.");
            var at = hits.MinBy(h => (h - corner).Length);
            moved[k] = x with { B = at };
            moved[next] = moved[next] with { A = at };
        }
        var segs = new List<Seg>();
        foreach (var m in moved)
        {
            if (m.C is not { } cc) { segs.Add(new Seg(m.A, m.B, 0)); continue; }
            var (a0, a1) = (Math.Atan2(m.A.Y - cc.Y, m.A.X - cc.X), Math.Atan2(m.B.Y - cc.Y, m.B.X - cc.X));
            var sweep = m.Sense > 0 ? Norm(a1 - a0) : -Norm(a0 - a1);
            if (Math.Abs(sweep) < 1e-12) continue;
            var count = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
            var step = sweep / count;
            var rise = -Math.Sign(sweep) * m.R * (1 - Math.Cos(step / 2));
            Vec2 At(double t) => cc + new Vec2(Math.Cos(t), Math.Sin(t)) * m.R;
            for (var q = 0; q < count; q++) segs.Add(new Seg(q == 0 ? m.A : At(a0 + step * q), q == count - 1 ? m.B : At(a0 + step * (q + 1)), rise));
        }
        if (!closed) return (segs, null, null);
        // The outline as drawn (counter-clockwise): its corners, each edge's rise (to the left of the way it runs when positive).
        var rises = Enumerable.Range(0, n).Select(k => -bs[k] * (pts[(k + 1) % n] - pts[k]).Length / 2).ToList();
        return (segs, pts, rises);
    }

    /// <summary>A counter-clockwise arc as curved walls of a quarter turn at most (their rise to the right of each chord: negative).</summary>
    static List<Seg> Arcs(Vec2 c, double r, double start, double sweep)
    {
        var n = Math.Max(1, (int)Math.Ceiling(sweep / (Math.PI / 2) - 1e-9));
        var step = sweep / n;
        var rise = -r * (1 - Math.Cos(step / 2));
        Vec2 At(double a) => c + new Vec2(Math.Cos(a), Math.Sin(a)) * r;
        return Enumerable.Range(0, n).Select(i => new Seg(At(start + step * i), At(start + step * (i + 1)), rise)).ToList();
    }

    public static JsonObject Add(ICommandContext ctx, JsonObject a, IPathElements paths)
    {
        var shape = a["shape"] as JsonObject ?? throw new CommandException("Which shape do the walls follow?");
        var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        var type = (string?)a["typeId"] is { } typeId ? Spatial.Require(ctx.Model, typeId, IfcClass.WallType) : WallTypes.EnsureDefault(ctx);
        var height = Json.Number(a["height"]) ?? Walls.DefaultHeight;
        var baseOffset = Json.Number(a["baseOffset"]) ?? 0;
        var justify = (string?)a["justify"] ?? "centre";
        if (justify is not ("left" or "right" or "centre" or "inside" or "outside")) throw new CommandException("Walls lie left, right or centred on the line, or inside or outside a closed shape.");
        var style = Args.JoinStyle(a["joinStyle"]) ?? JoinStyle.Mitre;

        // The type's section across its axis, read off a wall of it (its layers lie as the type lays them on a wall).
        var probe = Walls.AddUnjoined(ctx, storeyId, new Vec2(0, 0), new Vec2(1, 0), height, baseOffset, type);
        var bands = Walls.Section(ctx.Model, ctx.Model.Get(probe.Id)!);
        var (lo, hi) = (bands.Min(b => b.From), bands.Max(b => b.To));
        ctx.Remove(probe.Id);
        // How far the axis moves to the left of the line: the wall's right face on it (left), its left face (right), its middle.
        double LeftOf(bool closed, bool drawnCw)
        {
            var j = justify switch
            {
                "inside" => "left",
                "outside" => "right",
                "left" when closed && drawnCw => "right",
                "right" when closed && drawnCw => "left",
                var x => x,
            };
            return j switch { "left" => -lo, "right" => -hi, _ => -(lo + hi) / 2 };
        }
        var (segs, outline, outlineRises) = Path(shape, LeftOf);
        var ids = new JsonArray();
        foreach (var s in segs)
        {
            if ((s.B - s.A).Length < 1e-3) continue;
            var wall = Walls.AddUnjoined(ctx, storeyId, s.A, s.B, height, baseOffset, type);
            if (s.Rise != 0) { var attrs = wall.CloneAttrs(); attrs[PathCurve.Key] = PathCurve.CheckRise(s.Rise, (s.B - s.A).Length); ctx.Replace(wall.With(attrs: attrs)); }
            Joins.Auto(ctx, paths, wall.Id, style);
            ids.Add((JsonNode)wall.Id);
        }
        if (ids.Count == 0) throw new CommandException("The shape is too short for a wall.");
        var slabs = new JsonArray();
        static bool B(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        if ((B(a["bottom"]) || B(a["top"])) && outline == null) throw new CommandException("A bottom or a top needs a closed shape.");
        if (B(a["bottom"])) slabs.Add((JsonNode)Slabs.Add(ctx, storeyId, outline!, baseOffset, null, outlineRises).Id);
        if (B(a["top"])) slabs.Add((JsonNode)Slabs.Add(ctx, storeyId, outline!, baseOffset + height, null, outlineRises).Id);
        return new JsonObject { ["ids"] = ids, ["slabs"] = slabs };
    }
}
