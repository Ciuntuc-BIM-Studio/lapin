using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Geometry;

namespace Lapin.Drawing.Svg;

/// <summary>
/// Pictures that came as SVG drawn as vectors on a page (forum topic 562, decision 3875): each such picture's shapes
/// laid on its corners as pens, after the pen that holds it, so the PDF prints them sharp at any size and the DXF has them as
/// polylines and solid hatches. A picture whose SVG <see cref="SvgVectors"/> cannot draw keeps its raster picture.
/// </summary>
public static class SvgPens
{
    /// <summary>
    /// The page with its SVG pictures as vectors, and those pictures' ids (the PDF leaves their raster out). <paramref name="svgOf"/>
    /// gives a picture's SVG by its image id (null: a raster only); <paramref name="toMm"/>, paper millimetres per page unit (1 on
    /// a sheet), for the strokes' widths.
    /// </summary>
    public static (PaperPage Page, IReadOnlySet<string> Drawn) Expand(PaperPage page, Func<string, string?> svgOf, double toMm = 1)
    {
        var cache = new Dictionary<string, SvgDrawing?>();
        SvgDrawing? Of(string id)
        {
            if (!cache.TryGetValue(id, out var d)) cache[id] = d = svgOf(id) is { } svg ? SvgVectors.Read(svg) : null;
            return d;
        }
        var drawn = new HashSet<string>();
        var pens = new List<Pen>();
        foreach (var pen in page.Pens)
        {
            pens.Add(pen);
            foreach (var img in pen.Images)
            {
                // A picture greyed for its sheet's print colours (forum topic 611) is drawn from its own SVG, its vectors greyed alike.
                var (own, mode) = PrintColours.OfId(img.ImageId);
                if ((img.Data != null && mode == PrintColour.Colour) || img.Corners.Length != 4 || Of(own) is not { } d) continue;
                drawn.Add(img.ImageId);
                pens.AddRange(Pens(d, img, pen, toMm).Select(p => PrintColours.Recolour(p, mode)));
            }
        }
        return drawn.Count == 0 ? (page, drawn) : (page with { Pens = pens }, drawn);
    }

    /// <summary>
    /// The pens of an SVG laid on a picture's corners (top left, top right, bottom right, bottom left), clipped to its pen's box,
    /// on its pen's layer, viewport and block.
    /// </summary>
    public static IEnumerable<Pen> Pens(SvgDrawing d, PenImage img, Pen holder, double toMm = 1)
    {
        var (tl, tr, bl) = (img.Corners[0], img.Corners[1], img.Corners[3]);
        var (ux, vy) = ((tr - tl) * (1 / d.W), (bl - tl) * (1 / d.H));
        Vec2 Map(Vec2 p) => tl + ux * p.X + vy * p.Y;
        var scale = Math.Sqrt(Math.Abs(Vec2.Cross(ux, vy)));
        // Chords' tolerance, in paper millimetres: finer than any printer draws.
        var tol = Chords.Tolerance / toMm;
        var clip = holder.Clip;
        Pen New(string? stroke, double width, string? fill) =>
            new(holder.Layer, stroke, width, fill, null) { Viewport = holder.Viewport, Block = holder.Block, Source = holder.Source };
        foreach (var shape in d.Shapes)
        {
            var lines = shape.Subpaths.Select(s => (Pts: SvgVectors.Flatten(s, Map, tol), s.Closed)).Where(l => l.Pts.Count >= 2).ToList();
            if (shape.Fill != null)
            {
                var loops = new List<IReadOnlyList<Vec2>>();
                foreach (var (pts, _) in lines)
                {
                    var loop = Open(pts);
                    if (clip is { } c) loop = ClipLoop(loop, c);
                    if (loop.Count >= 3) loops.Add(loop);
                }
                if (loops.Count > 0)
                {
                    var fill = New(null, 0, Faded(shape.Fill, img.Opacity));
                    fill.Loops.AddRange(loops);
                    fill.Hatches.Add(PenHatch.Filled(PenHatch.Straight(loops), loops));
                    yield return fill;
                }
            }
            if (shape.Stroke != null)
            {
                var stroke = New(Faded(shape.Stroke, img.Opacity), Math.Max(shape.StrokeWidth * scale * toMm, 0.05), null);
                foreach (var (pts0, closed) in lines)
                {
                    List<Vec2> pts = closed ? [.. Open(pts0), pts0[0]] : pts0;
                    var segs = new List<(Vec2 A, Vec2 B)>();
                    for (var i = 1; i < pts.Count; i++)
                    {
                        if ((pts[i] - pts[i - 1]).Length <= 1e-12) continue;
                        if ((clip is { } c ? ClipSegment(pts[i - 1], pts[i], c) : (pts[i - 1], pts[i])) is { } seg) segs.Add(seg);
                    }
                    stroke.Segments.AddRange(segs);
                    // Whole (nothing cut), the subpath goes to DXF as one polyline.
                    if (segs.Count > 0 && (clip is not { } box || pts.All(p => Inside(p, box))))
                    {
                        var verts = closed ? pts.Take(pts.Count - 1).ToList() : pts;
                        stroke.Paths.Add(new PenPath(verts, new double[verts.Count], closed, pts));
                    }
                }
                if (stroke.Segments.Count > 0) yield return stroke;
            }
        }
    }

    static string Faded(string colour, double opacity) => opacity >= 0.999 ? colour : HexColor.WithAlpha(colour, HexColor.Alpha(colour) * opacity);

    /// <summary>A closed run's points without the closing one repeated.</summary>
    static List<Vec2> Open(List<Vec2> pts) =>
        pts.Count > 1 && (pts[^1] - pts[0]).Length < 1e-9 ? pts.Take(pts.Count - 1).ToList() : pts;

    static bool Inside(Vec2 p, (double X0, double Y0, double X1, double Y1) c) =>
        p.X >= c.X0 - 1e-9 && p.X <= c.X1 + 1e-9 && p.Y >= c.Y0 - 1e-9 && p.Y <= c.Y1 + 1e-9;

    /// <summary>A loop cut to a box (Sutherland–Hodgman), side by side.</summary>
    static List<Vec2> ClipLoop(List<Vec2> loop, (double X0, double Y0, double X1, double Y1) c)
    {
        if (loop.All(p => Inside(p, c))) return loop;
        var o = loop;
        foreach (var f in new Func<Vec2, double>[] { p => p.X - c.X0, p => c.X1 - p.X, p => p.Y - c.Y0, p => c.Y1 - p.Y })
        {
            if (o.Count == 0) break;
            var n = new List<Vec2>();
            for (var i = 0; i < o.Count; i++)
            {
                var (a, b) = (o[i], o[(i + 1) % o.Count]);
                var (da, db) = (f(a), f(b));
                if (da >= 0) n.Add(a);
                if (da >= 0 != db >= 0) n.Add(a + (b - a) * (da / (da - db)));
            }
            o = n;
        }
        return o;
    }

    /// <summary>A segment cut to a box (Liang–Barsky); null when it lies outside.</summary>
    static (Vec2 A, Vec2 B)? ClipSegment(Vec2 a, Vec2 b, (double X0, double Y0, double X1, double Y1) c)
    {
        var d = b - a;
        double t0 = 0, t1 = 1;
        foreach (var (p, q) in new[] { (-d.X, a.X - c.X0), (d.X, c.X1 - a.X), (-d.Y, a.Y - c.Y0), (d.Y, c.Y1 - a.Y) })
        {
            if (Math.Abs(p) < 1e-15) { if (q < 0) return null; continue; }
            var r = q / p;
            if (p < 0) { if (r > t1) return null; t0 = Math.Max(t0, r); }
            else { if (r < t0) return null; t1 = Math.Min(t1, r); }
        }
        return t0 > t1 ? null : (a + d * t0, a + d * t1);
    }
}
