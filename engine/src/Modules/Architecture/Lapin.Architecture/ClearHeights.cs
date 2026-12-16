using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A room's floor under a sloped top, by clear height, worked out exactly (docs/plan-shell-volume.md §2.7, decision 3755): the top is
/// the highest of some planar faces seen in plan (each a region with its plane, z = a·x + b·y + c); the floor is clipped by each face's
/// region where no other face is higher (the line two planes meet on splits them), then by the lines where the face is at the two
/// limits over the floor's level. What no face covers has no height. The areas are exact (polygons, no sampling).
/// <para>On a room (<see cref="Key"/>), written by the build that made it (a shell over a sloped body): <c>{level, height, low, high,
/// count: {low, reduced}, indicative, faces: [{loops, plane: [a, b, c]}]}</c>. <c>count</c> is the share of each band its net floor
/// area counts (the low band out, the reduced band in: Lapin's indicative rule, the user's to change), and the room's net area, its
/// stamp, its schedule and its IFC quantities read the counted area.</para>
/// </summary>
public static class ClearHeights
{
    /// <summary>The attribute a room under a sloped top carries.</summary>
    public const string Key = "clearHeights";

    /// <summary>A planar face of the top in plan: its region (outline and holes) and its plane z = A·x + B·y + C.</summary>
    public sealed record Face(IReadOnlyList<IReadOnlyList<Vec2>> Loops, double A, double B, double C)
    {
        public double Z(Vec2 p) => A * p.X + B * p.Y + C;
    }

    /// <summary>A floor's areas by clear height: at least <c>high</c>, between the limits, under <c>low</c>; its lowest and highest clear height.</summary>
    public sealed record Bands(double Full, double Reduced, double Low, double Min, double Max)
    {
        public double Total => Full + Reduced + Low;
    }

    const double Big = 1e3;

    static List<RegionBooleans.Seg> Segs(IEnumerable<RegionBooleans.Region> rs, int operand)
    {
        var o = new List<RegionBooleans.Seg>();
        foreach (var r in rs)
            foreach (var ring in new[] { r.Outer }.Concat(r.Holes))
                for (var i = 0; i < ring.Pts.Count; i++) o.Add(new(ring.Pts[i], ring.Pts[(i + 1) % ring.Pts.Count], 0, operand));
        return o;
    }

    static List<RegionBooleans.Region> Of(IReadOnlyList<IReadOnlyList<Vec2>> loops)
    {
        var segs = new List<RegionBooleans.Seg>();
        foreach (var l in loops) for (var i = 0; i < l.Count; i++) segs.Add(new(l[i], l[(i + 1) % l.Count], 0, 0));
        return segs.Count == 0 ? [] : RegionBooleans.Apply(segs, 1, RegionBooleans.Op.Union);
    }

    static List<RegionBooleans.Region> Op(List<RegionBooleans.Region> a, List<RegionBooleans.Region> b, RegionBooleans.Op op)
    {
        if (a.Count == 0) return [];
        if (b.Count == 0) return op == RegionBooleans.Op.Intersect ? [] : a;
        var segs = Segs(a, 0);
        segs.AddRange(Segs(b, 1));
        return [.. RegionBooleans.Apply(segs, 2, op).Where(r => Area(r) > 1e-9)];
    }

    static double Area(RegionBooleans.Region r) => Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts)));
    static double Area(IEnumerable<RegionBooleans.Region> rs) => rs.Sum(Area);

    /// <summary>The half-plane a·x + b·y + c ≥ 0 near <paramref name="near"/> (a square a kilometre wide); null when a and b are 0 (all or nothing).</summary>
    static List<RegionBooleans.Region>? Half(double a, double b, double c, Vec2 near)
    {
        var len = Math.Sqrt(a * a + b * b);
        if (len < 1e-12) return null;
        var n = new Vec2(a / len, b / len);
        var p0 = near - n * ((a * near.X + b * near.Y + c) / len);
        var d = new Vec2(-n.Y, n.X);
        // Counter-clockwise: along the line, then out on the side the normal points to.
        var quad = new List<Vec2> { p0 + d * Big, p0 - d * Big, p0 - d * Big + n * Big, p0 + d * Big + n * Big };
        if (Polygon2.SignedArea(quad) < 0) quad.Reverse();
        return Of([quad]);
    }

    /// <summary>Where a·x + b·y + c ≥ 0 within <paramref name="r"/> (<paramref name="keep"/>) or below it (not keep).</summary>
    static List<RegionBooleans.Region> Clip(List<RegionBooleans.Region> r, double a, double b, double c, bool keep, Vec2 near)
    {
        var h = Half(a, b, c, near);
        if (h == null) return c >= 0 == keep ? r : [];
        return Op(r, h, keep ? RegionBooleans.Op.Intersect : RegionBooleans.Op.Subtract);
    }

    /// <summary>
    /// A floor's areas by clear height (<paramref name="loops"/>: its outline then its holes) under <paramref name="faces"/>, from
    /// <paramref name="level"/>, capped at <paramref name="height"/>; null when the whole floor has its full height.
    /// </summary>
    public static Bands? Of(IReadOnlyList<IReadOnlyList<Vec2>> loops, IReadOnlyList<Face> faces, double level, double height, double low, double high)
    {
        var floor = Of(loops);
        var total = Area(floor);
        if (total < 1e-9) return null;
        var pts = loops[0];
        var near = new Vec2(pts.Average(p => p.X), pts.Average(p => p.Y));
        var (x0, x1, y0, y1) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
        var over = faces.Where(f => f.Loops.Count > 0 && f.Loops[0].Count >= 3 && f.Loops[0].Max(p => p.X) > x0 && f.Loops[0].Min(p => p.X) < x1 && f.Loops[0].Max(p => p.Y) > y0 && f.Loops[0].Min(p => p.Y) < y1).ToList();
        double full = 0, reduced = 0, lowA = 0, covered = 0;
        double min = double.MaxValue, max = double.MinValue;
        for (var i = 0; i < over.Count; i++)
        {
            var f = over[i];
            var part = Op(floor, Of(f.Loops), RegionBooleans.Op.Intersect);
            if (part.Count == 0) continue;
            // Where another face is higher, it is that face's (a tie goes to the face listed first).
            for (var j = 0; j < over.Count && part.Count > 0; j++)
            {
                if (j == i) continue;
                var g = over[j];
                var (da, db, dc) = (g.A - f.A, g.B - f.B, g.C - f.C);
                var gi = Op(part, Of(g.Loops), RegionBooleans.Op.Intersect);
                if (gi.Count == 0) continue;
                // g is higher where da·x + db·y + dc > 0 (a tie: j before i).
                List<RegionBooleans.Region> higher;
                if (Math.Sqrt(da * da + db * db) < 1e-12) higher = dc > 1e-9 || (Math.Abs(dc) <= 1e-9 && j < i) ? gi : [];
                else higher = Clip(gi, da, db, dc, keep: true, near);
                if (higher.Count > 0) part = Op(part, higher, RegionBooleans.Op.Subtract);
            }
            if (part.Count == 0) continue;
            covered += Area(part);
            // The bands: the face's height over the level at the two limits (capped at the storey's height).
            var fullAt = Math.Min(high, height);
            var top = Clip(part, f.A, f.B, f.C - level - fullAt, keep: true, near);
            var rest = Clip(part, f.A, f.B, f.C - level - fullAt, keep: false, near);
            var mid = Clip(rest, f.A, f.B, f.C - level - low, keep: true, near);
            var under = Clip(rest, f.A, f.B, f.C - level - low, keep: false, near);
            // Full needs the storey's height reached too when the storey is lower than the higher limit.
            if (high <= height) full += Area(top); else if (low <= height) reduced += Area(top); else lowA += Area(top);
            reduced += Area(mid);
            lowA += Area(under);
            foreach (var r in part)
                foreach (var q in r.Outer.Pts)
                {
                    var h = Math.Clamp(f.Z(q) - level, 0, height);
                    min = Math.Min(min, h);
                    max = Math.Max(max, h);
                }
        }
        var bare = Math.Max(0, total - covered);
        if (bare > 1e-6) { lowA += bare; min = 0; max = Math.Max(max, 0); }
        if (min == double.MaxValue) { min = 0; max = 0; }
        if (min >= height - 1e-3) return null;
        return new Bands(Math.Round(full, 6), Math.Round(reduced, 6), Math.Round(lowA, 6), Math.Round(min, 6), Math.Round(max, 6));
    }

    /// <summary>The upward faces of solids, in plan with their planes (the faces a body's top is made of).</summary>
    public static List<Face> FacesOf(IEnumerable<Solid> bodies)
    {
        var o = new List<Face>();
        foreach (var s in bodies)
            foreach (var f in s.Faces)
            {
                if (f.Normal.Z < 1e-6) continue;
                var loops = new List<IReadOnlyList<Vec2>> { f.Outer.Select(i => new Vec2(s.Vertices[i].X, s.Vertices[i].Y)).ToList() };
                loops.AddRange(f.Holes.Select(h => (IReadOnlyList<Vec2>)h.Select(i => new Vec2(s.Vertices[i].X, s.Vertices[i].Y)).ToList()));
                if (Math.Abs(Polygon2.SignedArea(loops[0])) < 1e-9) continue;
                var v = s.Vertices[f.Outer[0]];
                var (a, b) = (-f.Normal.X / f.Normal.Z, -f.Normal.Y / f.Normal.Z);
                o.Add(new Face(loops, a, b, v.Z - a * v.X - b * v.Y));
            }
        return o;
    }

    // ─── On a room ───────────────────────────────────────────────────────

    /// <summary>The faces as a room keeps them.</summary>
    public static JsonArray ToJson(IEnumerable<Face> faces) => new([.. faces.Select(f => (JsonNode)new JsonObject
    {
        ["loops"] = new JsonArray([.. f.Loops.Select(l => (JsonNode)new JsonArray([.. l.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]))]),
        ["plane"] = new JsonArray(Math.Round(f.A, 9), Math.Round(f.B, 9), Math.Round(f.C, 9)),
    })]);

    /// <summary>The faces a room keeps, read back.</summary>
    public static List<Face> Read(JsonNode? n) =>
        [.. (n as JsonArray ?? []).OfType<JsonObject>().Where(f => f["plane"] is JsonArray { Count: 3 }).Select(f => new Face(
            [.. (f["loops"] as JsonArray ?? []).OfType<JsonArray>().Select(l => (IReadOnlyList<Vec2>)l.Select(Args.PointOf).ToList())],
            Lapin.Model.Json.Number(f["plane"]![0]) ?? 0, Lapin.Model.Json.Number(f["plane"]![1]) ?? 0, Lapin.Model.Json.Number(f["plane"]![2]) ?? 0))];

    /// <summary>
    /// A room's floor (its net outline) by clear height and the area its net area leaves out, as its <see cref="Key"/> says; null
    /// when it has none.
    /// </summary>
    /// <summary>
    /// The top a room drawn by hand is measured under (decision 3763): the sloped top a shell's last build recorded for the room's
    /// storey (<c>built.clearHeights[storeyId]</c>), when the room's outline lies under the body (a point inside it is under one of
    /// the top's faces); null otherwise. Read on every ask, so a room drawn after the build, or moved, counts at once.
    /// </summary>
    public static JsonNode? UnderShell(Lapin.Model.IModelView m, Lapin.Model.Entity room, Rooms.Outline o)
    {
        if (o.Outer.Count < 3) return null;
        Lapin.Model.Entity? storey = null;
        foreach (var shell in m.OfClass(Shell.ShellModel.Class))
        {
            if (shell.Attrs["built"]?[Key] is not JsonObject tops || tops.Count == 0) continue;
            storey ??= Spatial.StoreyOf(m, room.Id);
            if (storey == null || tops[storey.Id] is not JsonObject top) continue;
            var inside = Polygon2.InteriorPoint(o.Outer);
            if (Read(top["faces"]).Any(f => f.Loops.Count > 0 && Polygon2.Contains(f.Loops[0], inside))) return top;
        }
        return null;
    }

    public static (Bands Bands, double Excluded)? OfRoom(JsonNode? attr, Rooms.Outline net)
    {
        if (attr is not JsonObject o) return null;
        var faces = Read(o["faces"]);
        if (faces.Count == 0) return null;
        var level = Lapin.Model.Json.Number(o["level"]) ?? 0;
        var height = Lapin.Model.Json.Number(o["height"]) ?? 3;
        var low = Lapin.Model.Json.Number(o["low"]) ?? 1.8;
        var high = Lapin.Model.Json.Number(o["high"]) ?? 2.2;
        if (Of([net.Outer, .. net.Islands], faces, level, height, low, high) is not { } b) return null;
        var (cl, cr) = Counts(o["count"]);
        return (b, b.Low * (1 - cl) + b.Reduced * (1 - cr));
    }

    /// <summary>The share of the low and the reduced band a net area counts: Lapin's indicative 0 and 1 unless given.</summary>
    public static (double Low, double Reduced) Counts(JsonNode? n) =>
        (Math.Clamp(Lapin.Model.Json.Number(n?["low"]) ?? 0, 0, 1), Math.Clamp(Lapin.Model.Json.Number(n?["reduced"]) ?? 1, 0, 1));
}
