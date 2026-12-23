using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// A board's cells read as a cell complex: the outline (sides only one cell has), the partitions (sides two cells share), who
/// touches whom and along how much, and where cells overlap. Cells sketched by hand rarely meet exactly, so:
/// <list type="bullet">
/// <item>corners closer than <see cref="Tol"/> (1 mm) are one corner (each taken to the millimetre);</item>
/// <item>a corner lying on another cell's side, within the same 1 mm, splits that side there (a T-junction: an 8 × 4 cell under
/// a 4 × 4 one shares 4 m with it, and the rest of its side is outline).</item>
/// </list>
/// The pieces are what a wall or a façade would follow; worked out on every ask, never stored. An arc side (decisions 4380–4389)
/// is read in its chords by the one rule (<see cref="Chords"/>), each a piece marked <see cref="Piece.Curved"/>: two cells whose
/// sides are the same arc have the same chords, so they touch along it; a cell's area is its outline's, exactly.
/// </summary>
public sealed class CellComplex
{
    /// <summary>How close two corners, or a corner and a side, are to count as touching (m).</summary>
    public const double Tol = 0.001;

    public sealed record Cell(Entity Entity, List<Vec2> Points, double Area);
    public sealed record Piece(Vec2 A, Vec2 B, List<int> Owners)
    {
        /// <summary>A chord of an arc side (of one of its owners).</summary>
        public bool Curved { get; init; }
        public double Length => (B - A).Length;
    }

    public List<Cell> Cells { get; } = [];
    public List<Piece> Outline { get; } = [];
    public List<Piece> Partitions { get; } = [];
    /// <summary>Two cells' indices and the length they share.</summary>
    public List<(int A, int B, double Length)> Adjacencies { get; } = [];
    public List<(int A, int B, double Area)> Overlaps { get; } = [];

    public double TotalArea => Cells.Sum(c => c.Area);

    public static CellComplex Of(IModelView m, string boardId) => Of(Ideations.Items(m, boardId, Ideations.CellClass));

    public static CellComplex Of(IEnumerable<Entity> cells)
    {
        var o = new CellComplex();
        var reps = new List<Vec2>();
        int Rep(Vec2 p)
        {
            for (var i = 0; i < reps.Count; i++) if ((reps[i] - p).Length <= Tol + 1e-9) return i;
            reps.Add(new Vec2(Math.Round(p.X, 3), Math.Round(p.Y, 3)));
            return reps.Count - 1;
        }
        var rings = new List<List<int>>();
        var bent = new List<List<bool>>();
        foreach (var e in cells)
        {
            var shape = Ideations.Shape(e);
            var edgeOf = new List<int>();
            var raw = ArcOutline.Points(shape.Corners, shape.Rises, edgeOf);
            var ring = new List<int>();
            var curved = new List<bool>();
            for (var k = 0; k < raw.Count; k++)
            {
                var r = Rep(raw[k]);
                var arc = Math.Abs(shape.Rises[edgeOf[k]]) > 1e-9;
                if (ring.Count == 0 || ring[^1] != r) { ring.Add(r); curved.Add(arc); }
                else curved[^1] = arc;
            }
            while (ring.Count > 1 && ring[0] == ring[^1]) { ring.RemoveAt(ring.Count - 1); curved.RemoveAt(curved.Count - 1); }
            if (ring.Count < 3) continue;
            var pts = ring.Select(i => reps[i]).ToList();
            var area = shape.Area;
            if (area < 1e-6) continue;
            o.Cells.Add(new Cell(e, pts, area));
            rings.Add(ring);
            bent.Add(curved);
        }

        // Each side split at every corner lying on it (the T-junctions), then the pieces by the cells that have them.
        var owners = new Dictionary<(int, int), List<int>>();
        var arcs = new HashSet<(int, int)>();
        var order = new List<(int, int)>();
        for (var c = 0; c < rings.Count; c++)
        {
            var ring = rings[c];
            for (var i = 0; i < ring.Count; i++)
            {
                var (u, v) = (ring[i], ring[(i + 1) % ring.Count]);
                var (a, b) = (reps[u], reps[v]);
                var d = b - a;
                var len = d.Length;
                if (len <= Tol) continue;
                var dir = d * (1 / len);
                var on = new List<(double T, int W)>();
                for (var w = 0; w < reps.Count; w++)
                {
                    if (w == u || w == v) continue;
                    var ap = reps[w] - a;
                    var t = ap.X * dir.X + ap.Y * dir.Y;
                    if (t <= Tol || t >= len - Tol) continue;
                    var off = Math.Abs(ap.X * dir.Y - ap.Y * dir.X);
                    if (off <= Tol + 1e-9) on.Add((t, w));
                }
                var chain = new List<int> { u };
                chain.AddRange(on.OrderBy(x => x.T).Select(x => x.W));
                chain.Add(v);
                for (var k = 0; k + 1 < chain.Count; k++)
                {
                    var key = chain[k] < chain[k + 1] ? (chain[k], chain[k + 1]) : (chain[k + 1], chain[k]);
                    if (key.Item1 == key.Item2) continue;
                    if (!owners.TryGetValue(key, out var list)) { owners[key] = list = []; order.Add(key); }
                    if (!list.Contains(c)) list.Add(c);
                    if (bent[c][i]) arcs.Add(key);
                }
            }
        }
        var shared = new Dictionary<(int, int), double>();
        foreach (var key in order)
        {
            var list = owners[key];
            var piece = new Piece(reps[key.Item1], reps[key.Item2], list) { Curved = arcs.Contains(key) };
            if (list.Count == 1) { o.Outline.Add(piece); continue; }
            o.Partitions.Add(piece);
            for (var i = 0; i < list.Count; i++)
                for (var j = i + 1; j < list.Count; j++)
                {
                    var pair = list[i] < list[j] ? (list[i], list[j]) : (list[j], list[i]);
                    shared[pair] = shared.GetValueOrDefault(pair) + piece.Length;
                }
        }
        foreach (var ((a, b), len) in shared) o.Adjacencies.Add((a, b, len));

        // Overlaps: two cells covering the same ground (more than 0.01 m²), said so the user can draw them apart.
        for (var i = 0; i < o.Cells.Count; i++)
            for (var j = i + 1; j < o.Cells.Count; j++)
            {
                if (!BoxesMeet(o.Cells[i].Points, o.Cells[j].Points)) continue;
                var area = OverlapArea(o.Cells[i].Points, o.Cells[j].Points);
                if (area > 0.01) o.Overlaps.Add((i, j, area));
            }
        return o;
    }

    static bool BoxesMeet(List<Vec2> a, List<Vec2> b) =>
        a.Max(p => p.X) > b.Min(p => p.X) + Tol && b.Max(p => p.X) > a.Min(p => p.X) + Tol &&
        a.Max(p => p.Y) > b.Min(p => p.Y) + Tol && b.Max(p => p.Y) > a.Min(p => p.Y) + Tol;

    static double OverlapArea(List<Vec2> a, List<Vec2> b)
    {
        var segs = new List<RegionBooleans.Seg>();
        for (var i = 0; i < a.Count; i++) segs.Add(new(a[i], a[(i + 1) % a.Count], 0, 0));
        for (var i = 0; i < b.Count; i++) segs.Add(new(b[i], b[(i + 1) % b.Count], 0, 1));
        return RegionBooleans.Apply(segs, 2, RegionBooleans.Op.Intersect, 1e-7)
            .Sum(r => Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts))));
    }

    JsonObject Seg(Piece p) => new()
    {
        ["a"] = Ideations.Pt(p.A), ["b"] = Ideations.Pt(p.B), ["length"] = Math.Round(p.Length, 4),
        ["cells"] = new JsonArray([.. p.Owners.Select(i => (JsonNode)Cells[i].Entity.Id)]),
        ["arc"] = p.Curved,
    };

    public JsonObject ToJson() => new()
    {
        ["cellCount"] = Cells.Count,
        ["totalArea"] = Math.Round(TotalArea, 3),
        ["outline"] = new JsonArray([.. Outline.Select(p => (JsonNode)Seg(p))]),
        ["partitions"] = new JsonArray([.. Partitions.Select(p => (JsonNode)Seg(p))]),
        ["adjacencies"] = new JsonArray([.. Adjacencies.Select(x => (JsonNode)new JsonObject
        {
            ["a"] = Cells[x.A].Entity.Id, ["aName"] = Cells[x.A].Entity.Name, ["b"] = Cells[x.B].Entity.Id, ["bName"] = Cells[x.B].Entity.Name,
            ["sharedLength"] = Math.Round(x.Length, 4),
        })]),
        ["overlaps"] = new JsonArray([.. Overlaps.Select(x => (JsonNode)new JsonObject
        {
            ["a"] = Cells[x.A].Entity.Id, ["aName"] = Cells[x.A].Entity.Name, ["b"] = Cells[x.B].Entity.Id, ["bName"] = Cells[x.B].Entity.Name,
            ["area"] = Math.Round(x.Area, 3),
        })]),
        ["rooms"] = new JsonArray([.. Cells.Select(c => (JsonNode)new JsonObject
        {
            ["id"] = c.Entity.Id, ["key"] = c.Entity.Str("key"), ["name"] = c.Entity.Name, ["function"] = c.Entity.Str("function") ?? "Room",
            ["status"] = c.Entity.Str("status") ?? "draft", ["area"] = Math.Round(c.Area, 3), ["centroid"] = Ideations.Pt(Ideations.Centroid(c.Points)),
        })]),
    };
}
