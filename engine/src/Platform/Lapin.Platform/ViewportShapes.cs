using Lapin.Drawing.Views;
using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// A view on a sheet cropped to a polygon of its own (GitHub issue 90, in-app report #160, decision 1311): the viewport's box
/// with nodes moved and added, any simple polygon (an L, a corner cut off, a callout's outline). The view is cropped to its box
/// as before (<see cref="Sheets.ClipToBox"/>), then to the polygon: lines to the parts inside it, fills to their parts inside
/// it (by the polygon's convex pieces, so a concave crop cuts them exactly), texts kept when their point is inside; pictures
/// stay clipped to the box round it (a picture's clip is a rectangle). Drawn by the engine, so the screen, the PDF and the
/// DXF crop alike.
/// </summary>
public static class ViewportShapes
{
    /// <summary>The fewest nodes a shape has, and the smallest it may be across (paper mm), as a box is.</summary>
    public const int MinNodes = 3;
    public const double MinSize = 10;

    /// <summary>
    /// Why <paramref name="pts"/> is not a shape a viewport can take (fewer than three nodes, too small, two sides crossing),
    /// or null when it is one. Nodes repeated one after the other are taken out first (<see cref="Clean"/>).
    /// </summary>
    public static string? Problem(IReadOnlyList<Vec2> pts)
    {
        if (pts.Count < MinNodes) return "A view's shape has three nodes at least.";
        var (x0, y0, x1, y1) = (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
        if (x1 - x0 < MinSize || y1 - y0 < MinSize) return "A view on a sheet is 10 mm across at least.";
        if (Math.Abs(Polygon2.SignedArea(pts)) < MinSize) return "The view's shape has no area.";
        var n = pts.Count;
        for (var i = 0; i < n; i++)
            for (var j = i + 1; j < n; j++)
            {
                // Sides next to each other share a node; any other two must not meet.
                if (j == i + 1 || (i == 0 && j == n - 1)) continue;
                if (Cross(pts[i], pts[(i + 1) % n], pts[j], pts[(j + 1) % n])) return "The view's shape crosses itself: move a node so its sides do not cross.";
            }
        return null;
    }

    /// <summary>The nodes with those repeated one after the other (within a hundredth of a millimetre) and those on a straight run taken out.</summary>
    public static List<Vec2> Clean(IReadOnlyList<Vec2> pts)
    {
        var o = new List<Vec2>();
        foreach (var p in pts) if (o.Count == 0 || (p - o[^1]).Length > 0.01) o.Add(p);
        while (o.Count > 1 && (o[0] - o[^1]).Length <= 0.01) o.RemoveAt(o.Count - 1);
        for (var changed = true; changed && o.Count > 3;)
        {
            changed = false;
            for (var i = 0; i < o.Count && o.Count > 3; i++)
            {
                var (a, b, c) = (o[(i + o.Count - 1) % o.Count], o[i], o[(i + 1) % o.Count]);
                if (Math.Abs(Vec2.Cross(b - a, c - b)) < 1e-6 * Math.Max(1, (c - a).Length) && Vec2.Dot(b - a, c - b) > 0) { o.RemoveAt(i); changed = true; break; }
            }
        }
        return o;
    }

    static bool Cross(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double D(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
        var (d1, d2, d3, d4) = (D(c, d, a), D(c, d, b), D(a, b, c), D(a, b, d));
        if (((d1 > 1e-9 && d2 < -1e-9) || (d1 < -1e-9 && d2 > 1e-9)) && ((d3 > 1e-9 && d4 < -1e-9) || (d3 < -1e-9 && d4 > 1e-9))) return true;
        // Touching: a node on another side.
        bool On(Vec2 p, Vec2 q, Vec2 r) => Math.Abs(D(p, q, r)) <= 1e-9 && Math.Min(p.X, q.X) - 1e-9 <= r.X && r.X <= Math.Max(p.X, q.X) + 1e-9 && Math.Min(p.Y, q.Y) - 1e-9 <= r.Y && r.Y <= Math.Max(p.Y, q.Y) + 1e-9;
        return On(c, d, a) || On(c, d, b) || On(a, b, c) || On(a, b, d);
    }

    /// <summary>
    /// A simple polygon as convex pieces that tile it: its triangles (<see cref="Triangulator"/>), joined across their shared
    /// sides while what they make stays convex (Hertel–Mehlhorn), each counter-clockwise.
    /// </summary>
    public static List<List<Vec2>> ConvexPieces(IReadOnlyList<Vec2> poly)
    {
        var ring = Polygon2.SignedArea(poly) < 0 ? poly.Reverse().ToList() : poly.ToList();
        var pts3 = ring.Select(p => new Vec3(p.X, p.Y, 0)).ToList();
        var tris = Triangulator.Face(pts3, [.. Enumerable.Range(0, ring.Count)], null, Vec3.UnitZ);
        var pieces = tris.Select(t => new List<int> { t.A, t.B, t.C }).Select(l => Polygon2.SignedArea(l.Select(i => ring[i]).ToList()) < 0 ? Enumerable.Reverse(l).ToList() : l).ToList();
        bool Convex(List<int> l)
        {
            for (var i = 0; i < l.Count; i++)
            {
                var (a, b, c) = (ring[l[i]], ring[l[(i + 1) % l.Count]], ring[l[(i + 2) % l.Count]]);
                if (Vec2.Cross(b - a, c - b) < -1e-12) return false;
            }
            return true;
        }
        for (var merged = true; merged;)
        {
            merged = false;
            for (var i = 0; i < pieces.Count && !merged; i++)
                for (var j = i + 1; j < pieces.Count && !merged; j++)
                {
                    var (p, q) = (pieces[i], pieces[j]);
                    // A side of p (u → v) that q has the other way (v → u).
                    for (var s = 0; s < p.Count && !merged; s++)
                    {
                        var (u, v) = (p[s], p[(s + 1) % p.Count]);
                        var t = q.IndexOf(v);
                        if (t < 0 || q[(t + 1) % q.Count] != u) continue;
                        // p's nodes from v round to u, then q's from u round to v (leaving the shared side out).
                        var joined = new List<int>();
                        for (var k = 0; k < p.Count; k++) joined.Add(p[(s + 1 + k) % p.Count]);
                        for (var k = 2; k < q.Count; k++) joined.Add(q[(t + k) % q.Count]);
                        if (!Convex(joined)) continue;
                        pieces[i] = joined;
                        pieces.RemoveAt(j);
                        merged = true;
                    }
                }
        }
        return [.. pieces.Select(l => l.Select(i => ring[i]).ToList())];
    }

    /// <summary>A ring cut to a convex counter-clockwise piece (Sutherland–Hodgman by each of its sides).</summary>
    static List<Vec2> ClipConvex(IReadOnlyList<Vec2> ring, IReadOnlyList<Vec2> piece)
    {
        List<Vec2> o = [.. ring];
        for (var i = 0; i < piece.Count && o.Count > 0; i++)
        {
            var (a, b) = (piece[i], piece[(i + 1) % piece.Count]);
            o = Polygon2.ClipHalf(o, p => Vec2.Cross(b - a, p - a));
        }
        return o;
    }

    /// <summary>
    /// A pen on paper (already cut to the viewport's box) cut to the polygon <paramref name="shape"/> (paper mm), its pieces
    /// given (<see cref="ConvexPieces"/>); null when nothing of it is inside.
    /// </summary>
    public static Pen? Clip(Pen pen, IReadOnlyList<Vec2> shape, IReadOnlyList<List<Vec2>> pieces)
    {
        var o = new Pen(pen.Layer, pen.Stroke, pen.Width, pen.Fill, pen.Dash) { Viewport = pen.Viewport, Block = pen.Block, Clip = pen.Clip, Source = pen.Source };
        Vec2[][] rings = [[.. shape]];
        var spans = new List<(double, double)>();
        foreach (var (a, b) in pen.Segments)
        {
            spans.Clear();
            Polygon2.InsideIntervals(rings, a, b, 0, 1, spans);
            foreach (var (s0, s1) in spans) o.Segments.Add((a + (b - a) * s0, a + (b - a) * s1));
        }
        o.Curves.AddRange(pen.Curves);
        o.Paths.AddRange(pen.Paths);
        o.Hatches.AddRange(pen.Hatches);
        o.Dimensions.AddRange(pen.Dimensions);
        // Each fill loop cut to each convex piece: the pieces tile the polygon without overlapping, so the loops' even-odd
        // reading inside each piece is what it was.
        foreach (var loop in pen.Loops)
            foreach (var piece in pieces)
                if (ClipConvex(loop, piece) is { Count: >= 3 } c && Math.Abs(Polygon2.SignedArea(c)) > 1e-9) o.Loops.Add(c);
        foreach (var t in pen.Texts) if (Polygon2.Contains(shape, t.At)) o.Texts.Add(t);
        o.Images.AddRange(pen.Images);
        return o.Segments.Count + o.Loops.Count + o.Texts.Count + o.Images.Count > 0 ? o : null;
    }
}
