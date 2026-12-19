using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Planar arrangement cell decomposition for Shell &amp; knife lines (Amânate #53, DP 3831):
/// splits intersecting 2D segments into minimal bounded polygonal cells (rooms) using half-edge traversal.
/// </summary>
public static class ShellCells
{
    public sealed record Cell(Vec2[] Polygon, double Area, Vec2 Centroid);

    public static List<Cell> FindCells(IReadOnlyList<(Vec2 A, Vec2 B)> segments)
    {
        if (segments.Count < 3) return [];

        // 1. Split every segment at all pairwise intersection points.
        var splitParams = segments.Select(_ => new List<double> { 0.0, 1.0 }).ToArray();
        for (var i = 0; i < segments.Count; i++)
        {
            var (a, b) = segments[i];
            var d1 = b - a;
            for (var j = i + 1; j < segments.Count; j++)
            {
                var (c, d) = segments[j];
                var d2 = d - c;
                var denom = d1.X * d2.Y - d1.Y * d2.X;
                if (Math.Abs(denom) < 1e-10) continue;
                var t = ((c.X - a.X) * d2.Y - (c.Y - a.Y) * d2.X) / denom;
                var u = ((c.X - a.X) * d1.Y - (c.Y - a.Y) * d1.X) / denom;
                if (t >= -1e-6 && t <= 1 + 1e-6 && u >= -1e-6 && u <= 1 + 1e-6)
                {
                    if (t > 1e-6 && t < 1 - 1e-6) splitParams[i].Add(t);
                    if (u > 1e-6 && u < 1 - 1e-6) splitParams[j].Add(u);
                }
            }
        }

        // 2. Build merged vertex graph & directed half-edges.
        var verts = new List<Vec2>();
        var vertMap = new Dictionary<(long, long), int>();
        int GetVert(Vec2 p)
        {
            var key = ((long)Math.Round(p.X * 10000), (long)Math.Round(p.Y * 10000));
            if (vertMap.TryGetValue(key, out var idx)) return idx;
            idx = verts.Count;
            verts.Add(p);
            vertMap[key] = idx;
            return idx;
        }

        var edgeSet = new HashSet<(int, int)>();
        var adj = new Dictionary<int, List<int>>();
        void AddUndirected(int u, int v)
        {
            if (u == v) return;
            var key = u < v ? (u, v) : (v, u);
            if (!edgeSet.Add(key)) return;
            if (!adj.TryGetValue(u, out var lu)) adj[u] = lu = [];
            if (!adj.TryGetValue(v, out var lv)) adj[v] = lv = [];
            lu.Add(v);
            lv.Add(u);
        }

        for (var i = 0; i < segments.Count; i++)
        {
            var ts = splitParams[i];
            ts.Sort();
            var (a, b) = segments[i];
            var d = b - a;
            for (var k = 0; k + 1 < ts.Count; k++)
            {
                if (ts[k + 1] - ts[k] < 1e-6) continue;
                var u = GetVert(a + d * ts[k]);
                var v = GetVert(a + d * ts[k + 1]);
                AddUndirected(u, v);
            }
        }

        // 3. Sort outgoing half-edges CCW around each vertex.
        foreach (var (u, list) in adj)
        {
            var pu = verts[u];
            list.Sort((a, b) =>
            {
                var angA = Math.Atan2(verts[a].Y - pu.Y, verts[a].X - pu.X);
                var angB = Math.Atan2(verts[b].Y - pu.Y, verts[b].X - pu.X);
                return angA.CompareTo(angB);
            });
        }

        // 4. Trace minimal CCW faces (keep positive signed area = bounded interior cells).
        var visited = new HashSet<(int, int)>();
        var cells = new List<Cell>();
        foreach (var (u0, neighbors) in adj)
        {
            foreach (var v0 in neighbors)
            {
                if (!visited.Add((u0, v0))) continue;
                var cycle = new List<int> { u0 };
                int prev = u0, cur = v0;
                var closed = false;
                for (var step = 0; step < edgeSet.Count * 2 + 4; step++)
                {
                    cycle.Add(cur);
                    var outs = adj[cur];
                    var backIdx = outs.IndexOf(prev);
                    if (backIdx < 0) break;
                    // Next CCW face turn: previous entry in CCW order (rightmost turn from incoming = minimal interior CCW loop).
                    var nextIdx = (backIdx - 1 + outs.Count) % outs.Count;
                    var nxt = outs[nextIdx];
                    if (cur == u0 && nxt == v0) { closed = true; break; }
                    if (!visited.Add((cur, nxt))) break;
                    prev = cur;
                    cur = nxt;
                }
                if (!closed || cycle.Count < 4) continue;
                cycle.RemoveAt(cycle.Count - 1); // duplicate start

                var poly = cycle.Select(idx => verts[idx]).ToArray();
                double signedArea2 = 0, cx = 0, cy = 0;
                for (var k = 0; k < poly.Length; k++)
                {
                    var p0 = poly[k];
                    var p1 = poly[(k + 1) % poly.Length];
                    var cr = p0.X * p1.Y - p1.X * p0.Y;
                    signedArea2 += cr;
                    cx += (p0.X + p1.X) * cr;
                    cy += (p0.Y + p1.Y) * cr;
                }
                var area = 0.5 * signedArea2;
                if (area > 1e-4)
                {
                    var centroid = new Vec2(cx / (6.0 * area), cy / (6.0 * area));
                    cells.Add(new Cell(poly, area, centroid));
                }
            }
        }
        return cells;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("architecture.shellCells", (_, a) =>
        {
            if (a["segments"] is not JsonArray arr) throw new CommandException("architecture.shellCells needs segments: [[[x1,y1],[x2,y2]], ...].");
            var segs = new List<(Vec2, Vec2)>(arr.Count);
            foreach (var item in arr)
            {
                if (item is JsonArray { Count: 2 } pair && Args.TryPoint(pair[0]) is { } p0 && Args.TryPoint(pair[1]) is { } p1)
                    segs.Add((p0, p1));
            }
            var cells = FindCells(segs);
            var outArr = new JsonArray();
            foreach (var c in cells)
            {
                outArr.Add((JsonNode)new JsonObject
                {
                    ["area"] = Math.Round(c.Area, 4),
                    ["centroid"] = new JsonArray(Math.Round(c.Centroid.X, 4), Math.Round(c.Centroid.Y, 4)),
                    ["polygon"] = new JsonArray(c.Polygon.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 4), Math.Round(p.Y, 4))).ToArray()),
                });
            }
            return new JsonObject { ["cells"] = outArr };
        });

        // Configurable wall auto-join distance (forum topic 213).
        r.Command("architecture.setAutoJoinDistance", "Set wall auto-join distance", (ctx, a) =>
        {
            var dist = Json.Number(a["distance"]) ?? throw new CommandException("architecture.setAutoJoinDistance needs distance (m).");
            if (dist < 0 || dist > 2.0) throw new CommandException("Auto-join distance must be between 0 and 2.0 m.");
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var pa = project.CloneAttrs();
            var wd = pa["wallDefaults"] as JsonObject ?? new JsonObject();
            wd["autoJoinDistance"] = Math.Round(dist, 4);
            pa["wallDefaults"] = wd;
            ctx.Replace(project.With(attrs: pa));
            return new JsonObject { ["distance"] = Math.Round(dist, 4) };
        });
    }
}
