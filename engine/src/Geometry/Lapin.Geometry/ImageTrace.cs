namespace Lapin.Geometry;

/// <summary>
/// 2D image-to-sketch auto-tracer (docs/plan-parts-sculptural.md S8):
/// Marching Squares contour extraction + segment chaining + Douglas–Peucker simplification.
/// Turns a high-contrast reference image or heightmap into closed editable sketch outlines in metres.
/// </summary>
public static class ImageTrace
{
    /// <summary>
    /// Trace closed 2D contours from a normalized [0..1] grayscale grid <paramref name="image"/>[y, x]
    /// mapped to [<paramref name="width"/> × <paramref name="height"/>] metres.
    /// </summary>
    public static List<Vec2[]> TraceContours(
        double[,] image,
        double width,
        double height,
        double threshold = 0.5,
        double simplifyTolerance = 0.001,
        bool invert = false)
    {
        var ny = image.GetLength(0);
        var nx = image.GetLength(1);
        if (nx < 2 || ny < 2 || width <= 1e-6 || height <= 1e-6) return [];

        double Sample(int x, int y)
        {
            if (x < 0 || y < 0 || x >= nx || y >= ny) return 0; // padded 0 outside border so border contours close cleanly!
            var v = image[y, x];
            return invert ? 1.0 - v : v;
        }

        // Pad by 1 pixel on all sides so shapes touching the image edge still form closed loops.
        var dx = width / (nx - 1);
        var dy = height / (ny - 1);
        var segs = new List<(Vec2 A, Vec2 B)>();

        Vec2 Interp(double x0, double y0, double v0, double x1, double y1, double v1)
        {
            var denom = v1 - v0;
            var t = Math.Abs(denom) > 1e-9 ? Math.Clamp((threshold - v0) / denom, 0, 1) : 0.5;
            return new Vec2(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t);
        }

        for (var j = -1; j < ny; j++)
        for (var i = -1; i < nx; i++)
        {
            var v00 = Sample(i, j);
            var v10 = Sample(i + 1, j);
            var v11 = Sample(i + 1, j + 1);
            var v01 = Sample(i, j + 1);

            var mask = (v00 >= threshold ? 1 : 0)
                     | (v10 >= threshold ? 2 : 0)
                     | (v11 >= threshold ? 4 : 0)
                     | (v01 >= threshold ? 8 : 0);
            if (mask == 0 || mask == 15) continue;

            // Flip Y so image row 0 is at top (+height) and row ny-1 is at bottom (0)
            var x0 = Math.Clamp(i, 0, nx - 1) * dx;
            var x1 = Math.Clamp(i + 1, 0, nx - 1) * dx;
            var y0 = height - Math.Clamp(j, 0, ny - 1) * dy;
            var y1 = height - Math.Clamp(j + 1, 0, ny - 1) * dy;

            var eBottom = Interp(x0, y0, v00, x1, y0, v10);
            var eRight  = Interp(x1, y0, v10, x1, y1, v11);
            var eTop    = Interp(x0, y1, v01, x1, y1, v11);
            var eLeft   = Interp(x0, y0, v00, x0, y1, v01);

            void Add(Vec2 a, Vec2 b)
            {
                if ((a - b).Length > 1e-8) segs.Add((a, b));
            }

            switch (mask)
            {
                case 1 or 14: Add(eLeft, eBottom); break;
                case 2 or 13: Add(eBottom, eRight); break;
                case 3 or 12: Add(eLeft, eRight); break;
                case 4 or 11: Add(eRight, eTop); break;
                case 5: Add(eLeft, eTop); Add(eBottom, eRight); break;
                case 6 or 9: Add(eBottom, eTop); break;
                case 7 or 8: Add(eLeft, eTop); break;
                case 10: Add(eLeft, eBottom); Add(eRight, eTop); break;
            }
        }

        var rawLoops = CncSplit.ChainSegments(segs, Math.Max(1e-5, Math.Min(dx, dy) * 0.25));
        var result = new List<Vec2[]>(rawLoops.Count);
        foreach (var loop in rawLoops)
        {
            var simp = SimplifyClosed(loop, Math.Max(0, simplifyTolerance));
            if (simp.Length >= 3 && Math.Abs(Polygon2.SignedArea(simp)) > 1e-8)
                result.Add(simp);
        }
        return result;
    }

    /// <summary>Douglas–Peucker simplification on a closed 2D ring.</summary>
    public static Vec2[] SimplifyClosed(IReadOnlyList<Vec2> ring, double tol)
    {
        if (ring.Count <= 3 || tol <= 1e-9) return [.. ring];
        // Find two farthest points to split cleanly
        var split = 0;
        double maxD = -1;
        for (var i = 1; i < ring.Count; i++)
        {
            var d = Vec2.Dot(ring[i] - ring[0], ring[i] - ring[0]);
            if (d > maxD) { maxD = d; split = i; }
        }
        var part1 = SimplifyOpen(ring.Take(split + 1).ToList(), tol);
        var part2List = new List<Vec2>();
        for (var i = split; i < ring.Count; i++) part2List.Add(ring[i]);
        part2List.Add(ring[0]);
        var part2 = SimplifyOpen(part2List, tol);

        var combined = new List<Vec2>(part1.Count + part2.Count);
        combined.AddRange(part1.Take(part1.Count - 1));
        combined.AddRange(part2.Take(part2.Count - 1));
        return [.. combined];
    }

    static List<Vec2> SimplifyOpen(List<Vec2> pts, double tol)
    {
        if (pts.Count <= 2) return pts;
        var a = pts[0];
        var b = pts[^1];
        var ab = b - a;
        var len2 = Vec2.Dot(ab, ab);
        var maxDist = -1.0;
        var idx = -1;

        for (var i = 1; i < pts.Count - 1; i++)
        {
            double dist;
            if (len2 < 1e-12) dist = (pts[i] - a).Length;
            else
            {
                var t = Math.Clamp(Vec2.Dot(pts[i] - a, ab) / len2, 0, 1);
                var proj = a + ab * t;
                dist = (pts[i] - proj).Length;
            }
            if (dist > maxDist) { maxDist = dist; idx = i; }
        }

        if (maxDist > tol && idx > 0)
        {
            var left = SimplifyOpen(pts.GetRange(0, idx + 1), tol);
            var right = SimplifyOpen(pts.GetRange(idx, pts.Count - idx), tol);
            left.RemoveAt(left.Count - 1);
            left.AddRange(right);
            return left;
        }
        return [a, b];
    }
}
