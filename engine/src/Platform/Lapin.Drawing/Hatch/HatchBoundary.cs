using Lapin.Geometry;

namespace Lapin.Drawing.Hatch;

/// <summary>
/// Whether a loop can bound a DXF HATCH (forum topic 361, decision 1511): at least three distinct points, an area, and no side
/// crossing another (sides that only share their corner are fine). A loop that fails keeps its hatch as lines, never a broken file.
/// </summary>
public static class HatchBoundary
{
    /// <summary>Loops longer than this are taken as they are (checking every pair of sides would cost more than the export).</summary>
    public const int MaxChecked = 4000;

    public static bool Valid(IReadOnlyList<Vec2> loop)
    {
        var pts = new List<Vec2>(loop.Count);
        foreach (var p in loop)
            if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length <= 1e-9) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3) return false;
        double area = 0;
        for (var i = 0; i < pts.Count; i++) area += Vec2.Cross(pts[i], pts[(i + 1) % pts.Count]);
        var size = pts.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y))) + 1e-12;
        if (Math.Abs(area) / 2 < 1e-12 * size * size) return false;
        if (pts.Count > MaxChecked) return true;
        var n = pts.Count;
        for (var i = 0; i < n; i++)
        {
            var (a, b) = (pts[i], pts[(i + 1) % n]);
            for (var j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue; // the closing side touches the first at its corner
                if (Cross(a, b, pts[j], pts[(j + 1) % n])) return false;
            }
        }
        return true;
    }

    /// <summary>Whether two sides that are not neighbours meet (touching counts: a loop that comes back to one of its own points is not simple).</summary>
    static bool Cross(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double O(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
        var eps = 1e-12 * Math.Max(1, Math.Max((b - a).Length, (d - c).Length));
        var (d1, d2, d3, d4) = (O(a, b, c), O(a, b, d), O(c, d, a), O(c, d, b));
        if (((d1 > eps && d2 < -eps) || (d1 < -eps && d2 > eps)) && ((d3 > eps && d4 < -eps) || (d3 < -eps && d4 > eps))) return true;
        bool On(Vec2 p, Vec2 q, Vec2 r, double o) => Math.Abs(o) <= eps && Math.Min(p.X, q.X) - 1e-12 <= r.X && r.X <= Math.Max(p.X, q.X) + 1e-12
            && Math.Min(p.Y, q.Y) - 1e-12 <= r.Y && r.Y <= Math.Max(p.Y, q.Y) + 1e-12;
        return On(a, b, c, d1) || On(a, b, d, d2) || On(c, d, a, d3) || On(c, d, b, d4);
    }
}
