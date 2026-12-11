using System.Globalization;
using System.Text.RegularExpressions;
using Lapin.Geometry;

namespace Lapin.Civil;

/// <summary>
/// Contour lines drawn flat (GitHub #208, a CAD survey whose contours lie at z = 0): the elevation each one stands for, read
/// from a line drawn across them (the first it crosses at a start elevation, each next one an interval further) or from the
/// number in its layer's name; and a contour's points thinned within a tolerance (Douglas–Peucker), the user's control over
/// how detailed the terrain is. Plan geometry only: the shapes come in chords already (Lapin.Geometry/Chords).
/// </summary>
public static partial class FlatContours
{
    /// <summary>
    /// Where along a–b (0 at a, 1 at b) the line first meets the contour, its ends and its corners counted; null when it does
    /// not. A contour crossed twice (a ring the line passes right through) counts where the line meets it first.
    /// </summary>
    public static double? FirstCrossing(IReadOnlyList<Vec2> pts, bool closed, Vec2 a, Vec2 b)
    {
        var r = b - a;
        var (minX, maxX, minY, maxY) = (Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y));
        double? best = null;
        var n = pts.Count;
        var segs = closed && n > 2 ? n : n - 1;
        for (var i = 0; i < segs; i++)
        {
            var (c, d) = (pts[i], pts[(i + 1) % n]);
            if (Math.Max(c.X, d.X) < minX || Math.Min(c.X, d.X) > maxX || Math.Max(c.Y, d.Y) < minY || Math.Min(c.Y, d.Y) > maxY) continue;
            var s = d - c;
            var den = Vec2.Cross(r, s);
            if (Math.Abs(den) < 1e-15 * Math.Max(1, r.Length * s.Length)) continue;
            var t = Vec2.Cross(c - a, s) / den;
            var u = Vec2.Cross(c - a, r) / den;
            if (t < -1e-12 || t > 1 + 1e-12 || u < -1e-12 || u > 1 + 1e-12) continue;
            if (best is not { } bt || t < bt) best = t;
        }
        return best;
    }

    /// <summary>
    /// The elevation of each contour from a line a–b drawn across them: the first it crosses at <paramref name="start"/>, each
    /// next one <paramref name="interval"/> further (negative: falling); null for a contour the line does not cross. Contours
    /// the line meets at the same place (touching there) share an elevation.
    /// </summary>
    public static double?[] AlongLine(IReadOnlyList<IReadOnlyList<Vec2>> contours, IReadOnlyList<bool> closed, Vec2 a, Vec2 b, double start, double interval)
    {
        var at = contours.Select((c, i) => (I: i, T: FirstCrossing(c, closed[i], a, b))).Where(x => x.T != null).OrderBy(x => x.T!.Value).ToList();
        var z = new double?[contours.Count];
        var step = -1;
        double? last = null;
        var len = (b - a).Length;
        foreach (var (i, t) in at)
        {
            if (last is not { } l || (t!.Value - l) * len > 1e-6) step++;
            last = t;
            z[i] = start + step * interval;
        }
        return z;
    }

    [GeneratedRegex(@"(?:(?<=^|[\s_])-)?\d+(?:[.,]\d+)?")]
    private static partial Regex Number();

    /// <summary>
    /// The elevation a layer's name gives (CONTOUR_125.5, CURVA-1050, CN_-2,5): its last number, a comma read as a decimal
    /// point; a minus before it counts at the start of the name or after a space or an underscore (a dash between a word and the
    /// number only separates them). Null when the name holds no number.
    /// </summary>
    public static double? LayerElevation(string? layer)
    {
        if (string.IsNullOrWhiteSpace(layer)) return null;
        var m = Number().Matches(layer.Trim());
        return m.Count == 0 ? null : double.Parse(m[^1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A contour thinned within <paramref name="tolerance"/> (Douglas–Peucker, in plan): no point it keeps strays further than
    /// that from the line it had; its ends kept (a closed one's first point, and three points at least). As drawn when the
    /// tolerance is 0 or less.
    /// </summary>
    public static List<Vec2> Simplify(IReadOnlyList<Vec2> pts, bool closed, double tolerance)
    {
        if (tolerance <= 0 || pts.Count <= (closed ? 3 : 2)) return [.. pts];
        // A closed ring: split at its first point and the point furthest from it, each half thinned as an open line.
        if (closed)
        {
            var far = 0;
            for (var i = 1; i < pts.Count; i++) if ((pts[i] - pts[0]).Length > (pts[far] - pts[0]).Length) far = i;
            var first = Open([.. pts.Take(far + 1)], tolerance);
            var second = Open([.. pts.Skip(far).Append(pts[0])], tolerance);
            var ring = first.Concat(second.Skip(1).SkipLast(1)).ToList();
            return ring.Count >= 3 ? ring : [.. pts];
        }
        return Open(pts, tolerance);
    }

    static List<Vec2> Open(IReadOnlyList<Vec2> pts, double tolerance)
    {
        var keep = new bool[pts.Count];
        keep[0] = keep[^1] = true;
        var stack = new Stack<(int, int)>();
        stack.Push((0, pts.Count - 1));
        while (stack.Count > 0)
        {
            var (i, j) = stack.Pop();
            var (worst, at) = (-1.0, -1);
            for (var k = i + 1; k < j; k++)
            {
                var d = Polyline2.SegmentDistance(pts[k], pts[i], pts[j]);
                if (d > worst) (worst, at) = (d, k);
            }
            if (at < 0 || worst <= tolerance) continue;
            keep[at] = true;
            stack.Push((i, at));
            stack.Push((at, j));
        }
        return [.. pts.Where((_, k) => keep[k])];
    }
}
