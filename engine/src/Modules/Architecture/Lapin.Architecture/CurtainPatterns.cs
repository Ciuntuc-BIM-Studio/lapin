using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Curtain wall non-orthogonal patterns (forum topic 542, Amânate #47, docs/plan-curtain-systems.md U7):
/// generates Diagrid and Hexagonal panel &amp; mullion grids on a 2D (u, v) curtain wall surface.
/// </summary>
public static class CurtainPatterns
{
    public sealed record PatternGrid(List<(Vec2 A, Vec2 B)> Mullions, List<Vec2[]> Panels);

    public static PatternGrid Diagrid(double width, double height, int cols, int rows)
    {
        cols = Math.Max(1, cols);
        rows = Math.Max(1, rows);
        var du = width / cols;
        var dv = height / rows;
        var mullions = new List<(Vec2, Vec2)>();
        var panels = new List<Vec2[]>();

        for (var r = 0; r < rows; r++)
        {
            var v0 = r * dv;
            var v1 = (r + 1) * dv;
            var vm = 0.5 * (v0 + v1);
            for (var c = 0; c < cols; c++)
            {
                var u0 = c * du;
                var u1 = (c + 1) * du;
                var um = 0.5 * (u0 + u1);
                var pB = new Vec2(um, v0);
                var pR = new Vec2(u1, vm);
                var pT = new Vec2(um, v1);
                var pL = new Vec2(u0, vm);
                mullions.Add((pB, pR));
                mullions.Add((pR, pT));
                mullions.Add((pT, pL));
                mullions.Add((pL, pB));
                panels.Add([pB, pR, pT, pL]);
            }
        }
        return new PatternGrid(mullions, panels);
    }

    public static PatternGrid HexGrid(double width, double height, double radius)
    {
        radius = Math.Max(0.1, radius);
        var dx = 1.5 * radius;
        var dy = Math.Sqrt(3.0) * radius;
        var mullions = new List<(Vec2, Vec2)>();
        var panels = new List<Vec2[]>();
        var seen = new HashSet<(long, long, long, long)>();

        static (long, long, long, long) EdgeKey(Vec2 a, Vec2 b)
        {
            long ax = (long)Math.Round(a.X * 10000), ay = (long)Math.Round(a.Y * 10000);
            long bx = (long)Math.Round(b.X * 10000), by = (long)Math.Round(b.Y * 10000);
            return (ax < bx || (ax == bx && ay <= by)) ? (ax, ay, bx, by) : (bx, by, ax, ay);
        }

        var cols = (int)Math.Ceiling(width / dx) + 1;
        var rows = (int)Math.Ceiling(height / dy) + 1;
        for (var c = 0; c < cols; c++)
        {
            var cx = c * dx + radius;
            for (var r = 0; r < rows; r++)
            {
                var cy = r * dy + ((c & 1) == 1 ? 0.5 * dy : 0.0) + 0.5 * dy;
                if (cx - radius > width + 1e-6 || cy - 0.5 * dy > height + 1e-6) continue;
                var poly = new Vec2[6];
                for (var k = 0; k < 6; k++)
                {
                    var ang = k * Math.PI / 3.0;
                    poly[k] = new Vec2(
                        Math.Clamp(cx + radius * Math.Cos(ang), 0, width),
                        Math.Clamp(cy + radius * Math.Sin(ang), 0, height));
                }
                panels.Add(poly);
                for (var k = 0; k < 6; k++)
                {
                    var a = poly[k];
                    var b = poly[(k + 1) % 6];
                    if ((b - a).Length < 1e-5) continue;
                    if (seen.Add(EdgeKey(a, b))) mullions.Add((a, b));
                }
            }
        }
        return new PatternGrid(mullions, panels);
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("architecture.curtainPattern", (_, a) =>
        {
            var kind = ((string?)a["kind"] ?? "diagrid").ToLowerInvariant();
            var width = Json.Number(a["width"]) ?? 6.0;
            var height = Json.Number(a["height"]) ?? 3.0;
            if (!(width > 0 && height > 0)) throw new CommandException("Curtain pattern needs positive width and height.");

            var grid = kind switch
            {
                "hex" => HexGrid(width, height, Json.Number(a["radius"]) ?? 0.6),
                _ => Diagrid(width, height, (int)(Json.Number(a["cols"]) ?? 4), (int)(Json.Number(a["rows"]) ?? 2)),
            };

            var mullions = new JsonArray();
            foreach (var (p0, p1) in grid.Mullions)
                mullions.Add((JsonNode)new JsonArray(
                    new JsonArray(Math.Round(p0.X, 4), Math.Round(p0.Y, 4)),
                    new JsonArray(Math.Round(p1.X, 4), Math.Round(p1.Y, 4))));

            var panels = new JsonArray();
            foreach (var poly in grid.Panels)
                panels.Add((JsonNode)new JsonArray(poly.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 4), Math.Round(p.Y, 4))).ToArray()));

            return new JsonObject { ["kind"] = kind, ["mullions"] = mullions, ["panels"] = panels };
        });
    }
}
