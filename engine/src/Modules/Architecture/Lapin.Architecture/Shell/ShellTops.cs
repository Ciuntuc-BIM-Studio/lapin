using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Model;

namespace Lapin.Architecture.Shell;

/// <summary>A cell's clear height under the body (stage 7): the lowest and highest, and its area by band.</summary>
public sealed record CellHeight(double Min, double Max, double Full, double Reduced, double Low);

/// <summary>
/// The body's sloped tops (docs/plan-shell-volume.md §2.7, decision 3674; stage 7). An attic storey keeps its footprint; each
/// cell's clear height is read from the body above it (the body's top over each point, up to the storey's own top), and its
/// area is counted in bands: at least <c>high</c> (2.20 m) in full, between <c>low</c> (1.80 m) and <c>high</c> apart, under
/// <c>low</c> apart again. The limits are Lapin's indicative values, the user's to change (the spec's <c>attic: {low, high}</c>),
/// never a norm. The body's sloped faces above the top storey propose the roof (its kind by how many ways they face, its pitch).
/// </summary>
public static class ShellTops
{
    public const double Low = 1.80, High = 2.20;

    /// <summary>The limits a shell counts with: its own, else Lapin's indicative ones.</summary>
    public static (double Low, double High) Limits(JsonObject spec) =>
        (Json.Number(spec["attic"]?["low"]) ?? Low, Json.Number(spec["attic"]?["high"]) ?? High);

    /// <summary>
    /// Whether the body's top may leave a storey less than its full height: an upward face that slopes, or a flat one inside the
    /// storey's band, reaching into it. When none does, the storey's cells are not sampled at all (reads stay fast).
    /// </summary>
    public static bool MayCut(IReadOnlyList<Solid> bodies, double level, double height)
    {
        foreach (var s in bodies)
            foreach (var f in s.Faces)
            {
                if (f.Normal.Z < 1e-6) continue;
                var zs = f.Outer.Select(i => s.Vertices[i].Z).ToList();
                if (zs.Max() <= level + 1e-6 || zs.Min() >= level + height - 1e-6) continue;
                return true;
            }
        return false;
    }

    /// <summary>The body's top over a point: the highest upward face above it (NaN when the body is not over it).</summary>
    public static double Top(IReadOnlyList<Solid> bodies, Vec2 p)
    {
        var best = double.NaN;
        foreach (var s in bodies)
            foreach (var f in s.Faces)
            {
                if (f.Normal.Z < 1e-6) continue;
                var loop = f.Outer.Select(i => new Vec2(s.Vertices[i].X, s.Vertices[i].Y)).ToArray();
                var loops = new List<Vec2[]> { loop };
                loops.AddRange(f.Holes.Select(h => h.Select(i => new Vec2(s.Vertices[i].X, s.Vertices[i].Y)).ToArray()));
                if (!Polygon2.Inside(loops, p)) continue;
                var v = s.Vertices[f.Outer[0]];
                var z = v.Z - (f.Normal.X * (p.X - v.X) + f.Normal.Y * (p.Y - v.Y)) / f.Normal.Z;
                if (double.IsNaN(best) || z > best) best = z;
            }
        return best;
    }

    /// <summary>
    /// A cell's clear heights from the storey's level (<paramref name="level"/>) under the body, capped at the storey's height,
    /// sampled on a grid (10 cm, coarser for a big cell: some ten thousand points); null when the body leaves the whole cell its full height.
    /// </summary>
    public static CellHeight? Of(IReadOnlyList<Solid> bodies, ShellCell cell, double level, double height, (double Low, double High) limits)
    {
        var pts = cell.Rings is { } rs ? rs[0] : cell.Rects.SelectMany(r => new[] { new Vec2(r.X1, r.Y1), new Vec2(r.X2, r.Y2) }).ToList();
        var (x0, x1, y0, y1) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
        var step = Math.Max(0.1, Math.Sqrt((x1 - x0) * (y1 - y0) / 10000));
        var hs = new List<double>();
        for (var x = x0 + step / 2; x < x1; x += step)
            for (var y = y0 + step / 2; y < y1; y += step)
            {
                var p = new Vec2(x, y);
                if (!cell.Contains(p)) continue;
                var top = Top(bodies, p);
                hs.Add(double.IsNaN(top) ? 0 : Math.Clamp(top - level, 0, height));
            }
        if (hs.Count == 0 || hs.All(h => h >= height - 1e-3)) return null;
        double Share(Func<double, bool> band) => Math.Round(cell.Area * hs.Count(band) / hs.Count, 3);
        return new CellHeight(Math.Round(hs.Min(), 3), Math.Round(hs.Max(), 3),
            Share(h => h >= limits.High - 1e-9), Share(h => h >= limits.Low - 1e-9 && h < limits.High - 1e-9), Share(h => h < limits.Low - 1e-9));
    }

    /// <summary>
    /// The roof the body's sloped faces propose over its top storey (<paramref name="from"/>: that storey's level): a shed for one
    /// way, a gable for two, hipped for more; the pitch their mean. Null when the body's top is flat.
    /// </summary>
    public static JsonObject? Roof(IReadOnlyList<Solid> bodies, double from)
    {
        var sloped = new List<(double Azimuth, double Pitch, double Area)>();
        foreach (var s in bodies)
            foreach (var f in s.Faces)
            {
                var n = f.Normal;
                if (n.Z < 0.05 || n.Z > 0.995) continue;
                var pts = f.Outer.Select(i => s.Vertices[i]).ToList();
                if (pts.Max(p => p.Z) < from + 1e-3) continue;
                var area = Math.Abs(Polygon2.SignedArea(pts.Select(p => new Vec2(p.X, p.Y)).ToList())) / Math.Max(n.Z, 1e-6);
                sloped.Add((Math.Round(Math.Atan2(n.Y, n.X) * 180 / Math.PI / 15) * 15, Math.Atan2(Math.Sqrt(n.X * n.X + n.Y * n.Y), n.Z) * 180 / Math.PI, area));
            }
        if (sloped.Count == 0) return null;
        var ways = sloped.Select(x => ((x.Azimuth % 360) + 360) % 360).Distinct().Count();
        var pitch = sloped.Sum(x => x.Pitch * x.Area) / sloped.Sum(x => x.Area);
        return new JsonObject
        {
            ["kind"] = ways == 1 ? "shed" : ways == 2 ? "gable" : "hipped",
            ["pitch"] = Math.Round(pitch, 1),
            ["faces"] = sloped.Count,
            ["why"] = $"{sloped.Count} sloped face{(sloped.Count == 1 ? "" : "s")} of the body facing {ways} way{(ways == 1 ? "" : "s")}, {pitch.ToString("0.#", CultureInfo.InvariantCulture)}° on average",
        };
    }
}
