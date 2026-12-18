using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Lapin.Geometry;

namespace Lapin.Drawing.Svg;

/// <summary>One subpath of an SVG shape in its viewport's pixels: where it starts and its pieces as cubic Béziers (a line: its ends as control points).</summary>
public sealed record SvgSubpath(Vec2 Start, IReadOnlyList<(Vec2 C1, Vec2 C2, Vec2 P)> Cubics, bool Closed);

/// <summary>A shape drawn: its subpaths (viewport pixels), its fill and stroke (#rrggbb or #rrggbbaa; null: none) and its stroke's width (viewport pixels).</summary>
public sealed record SvgShape(IReadOnlyList<SvgSubpath> Subpaths, string? Fill, string? Stroke, double StrokeWidth);

/// <summary>An SVG as vectors: its viewport (CSS pixels, as <see cref="SvgSafe.Size"/>) and its shapes in it, in drawing order.</summary>
public sealed record SvgDrawing(double W, double H, IReadOnlyList<SvgShape> Shapes);

/// <summary>
/// An SVG read as vectors for the PDF and the DXF (forum topic 562, decision PLACEHOLDER-SVG), after the SVG 1.1 specification,
/// with no library: the shapes (path, rect, circle, ellipse, line, polyline, polygon), groups and their transforms, <c>use</c> of
/// the file's own elements, flat fills and strokes with their opacities, from presentation attributes, <c>style</c> and simple
/// style sheets (<c>tag</c>, <c>.class</c>, <c>#id</c>). What it cannot draw faithfully (text, gradients, patterns, pictures,
/// clipping, masks, filters, markers, dashes, a style sheet's other selectors) makes <see cref="Read"/> return null, and the
/// picture rasterised from the SVG is drawn instead. Fills are even-odd, as the PDF and DXF writers fill.
/// </summary>
public static partial class SvgVectors
{
    /// <summary>The most shapes drawn (a <c>use</c> repeats its element's), beyond which the picture is drawn instead.</summary>
    public const int MaxShapes = 20000;
    const int MaxUseDepth = 8;

    sealed class Unsupported(string why) : Exception(why);

    /// <summary>The SVG (made safe) as vectors; null when it holds anything drawn otherwise than flat fills and strokes, or is not an SVG.</summary>
    public static SvgDrawing? Read(string svg) => Read(svg, out _);

    /// <summary>As <see cref="Read(string)"/>, with why it falls back to the picture (null when it does not).</summary>
    public static SvgDrawing? Read(string svg, out string? why)
    {
        why = null;
        XElement root;
        try { root = XElement.Parse(svg); }
        catch (XmlException e) { why = e.Message; return null; }
        if (root.Name.LocalName != "svg") { why = "not an SVG"; return null; }
        try
        {
            var r = new Reader(root);
            var (w, h) = SvgSafe.Size(svg);
            var vb = SvgSafe.ViewBox(root) ?? (0, 0, w, h);
            // The viewBox into the viewport: centred and fitted whole (xMidYMid meet), or stretched (none).
            var par = ((string?)root.Attribute("preserveAspectRatio") ?? "").Trim();
            double sx = w / vb.W, sy = h / vb.H;
            Affine m;
            if (par.StartsWith("none", StringComparison.Ordinal)) m = new Affine(sx, 0, 0, sy, -vb.X * sx, -vb.Y * sy);
            else
            {
                if (par.Length > 0 && !par.StartsWith("xMidYMid", StringComparison.Ordinal)) throw new Unsupported($"preserveAspectRatio {par}");
                var s = par.EndsWith("slice", StringComparison.Ordinal) ? Math.Max(sx, sy) : Math.Min(sx, sy);
                m = new Affine(s, 0, 0, s, (w - vb.W * s) / 2 - vb.X * s, (h - vb.H * s) / 2 - vb.Y * s);
            }
            r.Children(root, m, Style.Initial, 0);
            return new SvgDrawing(w, h, r.Shapes);
        }
        catch (Unsupported u) { why = u.Message; return null; }
    }

    // ------------------------------------------------------------ transforms

    /// <summary>An SVG matrix (a b c d e f): x' = a x + c y + e, y' = b x + d y + f.</summary>
    readonly record struct Affine(double A, double B, double C, double D, double E, double F)
    {
        public static readonly Affine Identity = new(1, 0, 0, 1, 0, 0);
        public Vec2 Apply(Vec2 p) => new(A * p.X + C * p.Y + E, B * p.X + D * p.Y + F);
        /// <summary>This after <paramref name="inner"/>: inner applied first.</summary>
        public Affine Times(Affine inner) => new(
            A * inner.A + C * inner.B, B * inner.A + D * inner.B,
            A * inner.C + C * inner.D, B * inner.C + D * inner.D,
            A * inner.E + C * inner.F + E, B * inner.E + D * inner.F + F);
        public double Scale => Math.Sqrt(Math.Abs(A * D - B * C));
    }

    [GeneratedRegex(@"(matrix|translate|scale|rotate|skewX|skewY)\s*\(([^)]*)\)")]
    private static partial Regex TransformRe();

    static Affine Transform(string? s)
    {
        var m = Affine.Identity;
        if (string.IsNullOrWhiteSpace(s)) return m;
        var rest = TransformRe().Replace(s, "");
        if (rest.Trim(' ', ',', '\t', '\n', '\r').Length > 0) throw new Unsupported($"transform {s}");
        foreach (Match t in TransformRe().Matches(s))
        {
            var n = Numbers(t.Groups[2].Value);
            double N(int i, double d = 0) => i < n.Count ? n[i] : d;
            var k = t.Groups[1].Value switch
            {
                "matrix" when n.Count == 6 => new Affine(n[0], n[1], n[2], n[3], n[4], n[5]),
                "translate" when n.Count is 1 or 2 => new Affine(1, 0, 0, 1, N(0), N(1)),
                "scale" when n.Count is 1 or 2 => new Affine(N(0), 0, 0, N(1, N(0)), 0, 0),
                "rotate" when n.Count is 1 or 3 => Rotate(N(0), N(1), N(2)),
                "skewX" when n.Count == 1 => new Affine(1, 0, Math.Tan(N(0) * Math.PI / 180), 1, 0, 0),
                "skewY" when n.Count == 1 => new Affine(1, Math.Tan(N(0) * Math.PI / 180), 0, 1, 0, 0),
                _ => throw new Unsupported($"transform {t.Value}"),
            };
            m = m.Times(k);
        }
        return m;
    }

    static Affine Rotate(double deg, double cx, double cy)
    {
        var r = deg * Math.PI / 180;
        var (c, s) = (Math.Cos(r), Math.Sin(r));
        return new Affine(1, 0, 0, 1, cx, cy).Times(new Affine(c, s, -s, c, 0, 0)).Times(new Affine(1, 0, 0, 1, -cx, -cy));
    }

    [GeneratedRegex(@"[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?")]
    private static partial Regex NumberRe();

    static List<double> Numbers(string s) =>
        [.. NumberRe().Matches(s).Select(m => double.Parse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture))];

    // ------------------------------------------------------------ styles

    /// <summary>What a shape is drawn with, as inherited and set: paints as given (#rrggbb, none, currentColor), opacities, the stroke's width.</summary>
    sealed record Style(string Fill, string Stroke, double StrokeWidth, double FillOpacity, double StrokeOpacity, double Opacity, string Color, bool Hidden)
    {
        public static readonly Style Initial = new("#000000", "none", 1, 1, 1, 1, "#000000", false);
    }

    /// <summary>The properties read; any other is left alone (it does not change how a flat shape draws), but these fall back to the picture when set to something.</summary>
    static readonly HashSet<string> Refused = ["clip-path", "mask", "filter", "marker", "marker-start", "marker-mid", "marker-end", "stroke-dasharray"];

    sealed partial class Reader
    {
        public readonly List<SvgShape> Shapes = [];
        readonly Dictionary<string, XElement> _ids = [];
        readonly List<(string Kind, string Name, int Specificity, int Order, Dictionary<string, string> Decls)> _rules = [];

        public Reader(XElement root)
        {
            foreach (var e in root.DescendantsAndSelf())
            {
                if ((string?)e.Attribute("id") is { Length: > 0 } id) _ids.TryAdd(id, e);
                if (e.Name.LocalName == "style") Sheet(e.Value);
            }
        }

        [GeneratedRegex(@"/\*[\s\S]*?\*/")]
        private static partial Regex Comment();

        void Sheet(string css)
        {
            css = Comment().Replace(css, "");
            if (css.Contains('@')) throw new Unsupported("an at-rule in a style sheet");
            foreach (var block in css.Split('}'))
            {
                var brace = block.IndexOf('{');
                if (brace < 0) { if (block.Trim().Length > 0) throw new Unsupported("a style sheet"); continue; }
                var decls = Declarations(block[(brace + 1)..]);
                foreach (var raw in block[..brace].Split(','))
                {
                    var sel = raw.Trim();
                    if (sel.Length == 0) continue;
                    if (sel.StartsWith('.') && IsName(sel[1..])) _rules.Add(("class", sel[1..], 10, _rules.Count, decls));
                    else if (sel.StartsWith('#') && IsName(sel[1..])) _rules.Add(("id", sel[1..], 100, _rules.Count, decls));
                    else if (IsName(sel)) _rules.Add(("tag", sel, 1, _rules.Count, decls));
                    else if (sel == "*") _rules.Add(("tag", "*", 0, _rules.Count, decls));
                    else throw new Unsupported($"the selector {sel}");
                }
            }
        }

        static bool IsName(string s) => s.Length > 0 && s.All(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_');

        static Dictionary<string, string> Declarations(string s)
        {
            var d = new Dictionary<string, string>();
            foreach (var part in s.Split(';'))
            {
                var colon = part.IndexOf(':');
                if (colon <= 0) continue;
                d[part[..colon].Trim().ToLowerInvariant()] = part[(colon + 1)..].Replace("!important", "").Trim();
            }
            return d;
        }

        /// <summary>An element's own properties: its presentation attributes, then the style sheet's rules by specificity, then its style attribute.</summary>
        Dictionary<string, string> Own(XElement e)
        {
            var d = new Dictionary<string, string>();
            foreach (var a in e.Attributes()) if (a.Name.NamespaceName.Length == 0) d[a.Name.LocalName] = a.Value.Trim();
            d.Remove("style"); d.Remove("transform"); d.Remove("class"); d.Remove("id");
            var classes = ((string?)e.Attribute("class") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var id = (string?)e.Attribute("id");
            foreach (var r in _rules.Where(r => r.Kind switch
                     {
                         "class" => classes.Contains(r.Name),
                         "id" => r.Name == id,
                         _ => r.Name == "*" || r.Name == e.Name.LocalName,
                     }).OrderBy(r => r.Specificity).ThenBy(r => r.Order))
                foreach (var (k, v) in r.Decls) d[k] = v;
            if ((string?)e.Attribute("style") is { } style) foreach (var (k, v) in Declarations(style)) d[k] = v;
            if (d.ContainsKey("transform") && e.Attribute("transform") == null) throw new Unsupported("a transform in a style");
            return d;
        }

        Style Cascade(XElement e, Style parent)
        {
            var d = Own(e);
            foreach (var k in Refused)
                if (d.TryGetValue(k, out var v) && v is not ("none" or "")) throw new Unsupported($"{k}: {v}");
            string Get(string k, string inherited) => d.TryGetValue(k, out var v) && v is not ("inherit" or "") ? v : inherited;
            double Num(string k, double inherited) => d.TryGetValue(k, out var v) && Opacity(v) is { } x ? x : inherited;
            var width = d.TryGetValue("stroke-width", out var sw) ? SvgSafe.Length(sw) ?? throw new Unsupported($"stroke-width {sw}") : parent.StrokeWidth;
            var hidden = parent.Hidden || Get("visibility", "visible") is "hidden" or "collapse";
            return new Style(Get("fill", parent.Fill), Get("stroke", parent.Stroke), width, Num("fill-opacity", parent.FillOpacity), Num("stroke-opacity", parent.StrokeOpacity),
                // Opacity does not inherit; a group's multiplies its children's (exact where they do not overlap).
                parent.Opacity * (d.TryGetValue("opacity", out var o) && Opacity(o) is { } op ? op : 1), Get("color", parent.Color), hidden);
        }

        static double? Opacity(string v)
        {
            v = v.Trim();
            var pct = v.EndsWith('%');
            if (!double.TryParse(pct ? v[..^1] : v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) return null;
            return Math.Clamp(pct ? x / 100 : x, 0, 1);
        }

        static bool Displayed(XElement e, Dictionary<string, string>? own) => !(own ?? []).TryGetValue("display", out var d) || d != "none";

        public void Children(XElement parent, Affine m, Style style, int useDepth)
        {
            foreach (var e in parent.Elements()) Element(e, m, style, useDepth);
        }

        void Element(XElement e, Affine m, Style parent, int useDepth)
        {
            var name = e.Name.LocalName;
            switch (name)
            {
                case "title" or "desc" or "metadata" or "style" or "defs" or "symbol" or "linearGradient" or "radialGradient" or "clipPath":
                    return;
                case "text" or "tspan" or "textPath" or "image" or "pattern" or "mask" or "marker" or "switch" or "foreignObject":
                    throw new Unsupported(name);
            }
            var own = Own(e);
            if (!Displayed(e, own)) return;
            var style = Cascade(e, parent);
            var at = m.Times(Transform((string?)e.Attribute("transform")));
            double A(string k) => Attr(e, k);
            switch (name)
            {
                case "svg" when e.Parent != null: throw new Unsupported("a nested svg");
                case "svg" or "g": Children(e, at, style, useDepth); return;
                case "use":
                {
                    var href = ((string?)e.Attribute("href") ?? (string?)e.Attribute(XName.Get("href", "http://www.w3.org/1999/xlink")) ?? "").TrimStart('#');
                    if (useDepth >= MaxUseDepth || !_ids.TryGetValue(href, out var target)) throw new Unsupported("use");
                    var moved = at.Times(new Affine(1, 0, 0, 1, A("x"), A("y")));
                    if (target.Name.LocalName == "symbol")
                    {
                        if (target.Attribute("viewBox") != null) throw new Unsupported("a symbol with a viewBox");
                        Children(target, moved, Cascade(target, style), useDepth + 1);
                    }
                    else Element(target, moved, style, useDepth + 1);
                    return;
                }
            }
            var subs = name switch
            {
                "path" => Path((string?)e.Attribute("d") ?? ""),
                "rect" => Rect(A("x"), A("y"), A("width"), A("height"), e.Attribute("rx") != null ? A("rx") : null, e.Attribute("ry") != null ? A("ry") : null),
                "circle" => Ellipse(A("cx"), A("cy"), A("r"), A("r")),
                "ellipse" => Ellipse(A("cx"), A("cy"), A("rx"), A("ry")),
                "line" => [Line([new(A("x1"), A("y1")), new(A("x2"), A("y2"))], false)],
                "polyline" or "polygon" => Points((string?)e.Attribute("points") ?? "", name == "polygon"),
                _ => throw new Unsupported(name),
            };
            if (style.Hidden || subs.Count == 0) return;
            var fill = Paint(style.Fill, style.Color, style.FillOpacity * style.Opacity);
            var stroke = Paint(style.Stroke, style.Color, style.StrokeOpacity * style.Opacity);
            if (stroke != null && !(style.StrokeWidth > 0)) stroke = null;
            // A line or an open polyline fills nothing.
            if (name is "line" or "polyline" && fill != null) fill = null;
            if (fill == null && stroke == null) return;
            if (Shapes.Count >= MaxShapes) throw new Unsupported($"more than {MaxShapes} shapes");
            var mapped = subs.Select(s => new SvgSubpath(at.Apply(s.Start), [.. s.Cubics.Select(c => (at.Apply(c.C1), at.Apply(c.C2), at.Apply(c.P)))], s.Closed)).ToList();
            Shapes.Add(new SvgShape(mapped, fill, stroke, style.StrokeWidth * at.Scale));
        }

        static double Attr(XElement e, string k)
        {
            if ((string?)e.Attribute(k) is not { } s) return 0;
            return SvgSafe.Length(s) ?? throw new Unsupported($"{k}=\"{s}\"");
        }
    }

    // ------------------------------------------------------------ paints

    static string? Paint(string paint, string color, double alpha)
    {
        paint = paint.Trim();
        if (paint is "none" or "transparent" || alpha <= 0) return null;
        if (paint.Equals("currentColor", StringComparison.OrdinalIgnoreCase)) paint = color;
        var rgb = Rgb(paint) ?? throw new Unsupported($"the paint {paint}");
        alpha *= HexColor.Alpha(rgb);
        if (alpha <= 0) return null;
        return HexColor.WithAlpha(rgb, alpha);
    }

    [GeneratedRegex(@"^rgba?\(\s*([^,\s]+)\s*,?\s*([^,\s]+)\s*,?\s*([^,\s)/]+)\s*(?:[,/]\s*([^)\s]+)\s*)?\)$", RegexOptions.IgnoreCase)]
    private static partial Regex RgbRe();

    /// <summary>A CSS colour as #rrggbb (#rrggbbaa when it has an alpha); null for one not read (a url(), a system colour).</summary>
    internal static string? Rgb(string s)
    {
        s = s.Trim();
        if (s.StartsWith('#'))
        {
            var h = s[1..];
            if (!h.All(Uri.IsHexDigit)) return null;
            if (h.Length is 3 or 4) h = string.Concat(h.Select(ch => $"{ch}{ch}"));
            return h.Length switch { 6 => "#" + h.ToLowerInvariant(), 8 => h[6..] == "ff" ? "#" + h[..6].ToLowerInvariant() : "#" + h.ToLowerInvariant(), _ => null };
        }
        if (RgbRe().Match(s) is { Success: true } m)
        {
            int C(string v) => v.EndsWith('%')
                ? (int)Math.Round(Math.Clamp(double.Parse(v[..^1], CultureInfo.InvariantCulture), 0, 100) * 2.55)
                : (int)Math.Round(Math.Clamp(double.Parse(v, CultureInfo.InvariantCulture), 0, 255));
            try
            {
                var hex = $"#{C(m.Groups[1].Value):x2}{C(m.Groups[2].Value):x2}{C(m.Groups[3].Value):x2}";
                if (m.Groups[4].Success)
                {
                    var a = m.Groups[4].Value;
                    var alpha = a.EndsWith('%') ? double.Parse(a[..^1], CultureInfo.InvariantCulture) / 100 : double.Parse(a, CultureInfo.InvariantCulture);
                    if (alpha < 0.999) hex = HexColor.WithAlpha(hex, Math.Clamp(alpha, 0, 1));
                }
                return hex;
            }
            catch (FormatException) { return null; }
        }
        return Named.TryGetValue(s.ToLowerInvariant(), out var named) ? named : null;
    }

    /// <summary>The CSS named colours a logo is likely to use; any other name falls back to the picture.</summary>
    static readonly Dictionary<string, string> Named = new()
    {
        ["black"] = "#000000", ["white"] = "#ffffff", ["red"] = "#ff0000", ["green"] = "#008000", ["blue"] = "#0000ff", ["yellow"] = "#ffff00",
        ["cyan"] = "#00ffff", ["aqua"] = "#00ffff", ["magenta"] = "#ff00ff", ["fuchsia"] = "#ff00ff", ["gray"] = "#808080", ["grey"] = "#808080",
        ["silver"] = "#c0c0c0", ["maroon"] = "#800000", ["olive"] = "#808000", ["lime"] = "#00ff00", ["navy"] = "#000080", ["purple"] = "#800080",
        ["teal"] = "#008080", ["orange"] = "#ffa500", ["darkgray"] = "#a9a9a9", ["darkgrey"] = "#a9a9a9", ["lightgray"] = "#d3d3d3", ["lightgrey"] = "#d3d3d3",
        ["darkred"] = "#8b0000", ["darkgreen"] = "#006400", ["darkblue"] = "#00008b", ["brown"] = "#a52a2a", ["gold"] = "#ffd700", ["pink"] = "#ffc0cb",
        ["dimgray"] = "#696969", ["dimgrey"] = "#696969", ["whitesmoke"] = "#f5f5f5", ["gainsboro"] = "#dcdcdc", ["crimson"] = "#dc143c", ["indigo"] = "#4b0082",
    };

    // ------------------------------------------------------------ geometry

    static (Vec2, Vec2, Vec2) LineCubic(Vec2 a, Vec2 b) => (a, b, b);

    static SvgSubpath Line(IReadOnlyList<Vec2> pts, bool closed)
    {
        var cubics = new List<(Vec2, Vec2, Vec2)>();
        for (var i = 1; i < pts.Count; i++) cubics.Add(LineCubic(pts[i - 1], pts[i]));
        return new SvgSubpath(pts[0], cubics, closed);
    }

    static List<SvgSubpath> Points(string s, bool closed)
    {
        var n = Numbers(s);
        var pts = new List<Vec2>();
        for (var i = 0; i + 1 < n.Count; i += 2) pts.Add(new Vec2(n[i], n[i + 1]));
        return pts.Count >= 2 ? [Line(pts, closed)] : [];
    }

    /// <summary>Kappa: a quarter circle's cubic control distance (radius 1).</summary>
    const double K = 0.5522847498307936;

    static List<SvgSubpath> Ellipse(double cx, double cy, double rx, double ry)
    {
        if (!(rx > 0) || !(ry > 0)) return [];
        var c = new Vec2(cx, cy);
        Vec2 P(double x, double y) => c + new Vec2(x * rx, y * ry);
        return [new SvgSubpath(P(1, 0),
        [
            (P(1, K), P(K, 1), P(0, 1)), (P(-K, 1), P(-1, K), P(-1, 0)),
            (P(-1, -K), P(-K, -1), P(0, -1)), (P(K, -1), P(1, -K), P(1, 0)),
        ], true)];
    }

    static List<SvgSubpath> Rect(double x, double y, double w, double h, double? rx0, double? ry0)
    {
        if (!(w > 0) || !(h > 0)) return [];
        var rx = Math.Min(rx0 ?? ry0 ?? 0, w / 2);
        var ry = Math.Min(ry0 ?? rx0 ?? 0, h / 2);
        if (!(rx > 0) || !(ry > 0)) return [Line([new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h)], true)];
        Vec2 P(double px, double py) => new(px, py);
        var (kx, ky) = (rx * (1 - K), ry * (1 - K));
        return [new SvgSubpath(P(x + rx, y),
        [
            LineCubic(P(x + rx, y), P(x + w - rx, y)), (P(x + w - kx, y), P(x + w, y + ky), P(x + w, y + ry)),
            LineCubic(P(x + w, y + ry), P(x + w, y + h - ry)), (P(x + w, y + h - ky), P(x + w - kx, y + h), P(x + w - rx, y + h)),
            LineCubic(P(x + w - rx, y + h), P(x + rx, y + h)), (P(x + kx, y + h), P(x, y + h - ky), P(x, y + h - ry)),
            LineCubic(P(x, y + h - ry), P(x, y + ry)), (P(x, y + ky), P(x + kx, y), P(x + rx, y)),
        ], true)];
    }

    /// <summary>A path's data (SVG 1.1 §8.3): every command, absolute and relative, arcs made cubics.</summary>
    internal static List<SvgSubpath> Path(string d)
    {
        var subs = new List<SvgSubpath>();
        var i = 0;
        char cmd = ' ';
        Vec2 cur = default, start = default, lastCtrl = default;
        char last = ' ';
        List<(Vec2, Vec2, Vec2)>? cubics = null;
        void Flush(bool closed)
        {
            if (cubics is { Count: > 0 }) subs.Add(new SvgSubpath(start, cubics, closed));
            cubics = null;
        }
        void Skip() { while (i < d.Length && (char.IsWhiteSpace(d[i]) || d[i] == ',')) i++; }
        double Num()
        {
            Skip();
            var m = NumberRe().Match(d, i);
            if (!m.Success || m.Index != i) throw new Unsupported("path data");
            i += m.Length;
            return double.Parse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        bool Flag()
        {
            Skip();
            if (i < d.Length && d[i] is '0' or '1') return d[i++] == '1';
            throw new Unsupported("an arc's flag");
        }
        bool MoreNumbers() { Skip(); return i < d.Length && (char.IsDigit(d[i]) || d[i] is '-' or '+' or '.'); }
        void Add(Vec2 c1, Vec2 c2, Vec2 p) { (cubics ??= []).Add((c1, c2, p)); cur = p; }
        while (true)
        {
            Skip();
            if (i >= d.Length) break;
            if (char.IsLetter(d[i])) cmd = d[i++];
            else if (cmd == ' ') throw new Unsupported("path data");
            else if (cmd is 'M') cmd = 'L';
            else if (cmd is 'm') cmd = 'l';
            var rel = char.IsLower(cmd);
            var o = rel ? cur : default;
            switch (char.ToUpperInvariant(cmd))
            {
                case 'M':
                    Flush(false);
                    cur = start = o + new Vec2(Num(), Num());
                    cubics = [];
                    break;
                case 'L': { var p = o + new Vec2(Num(), Num()); Add(cur, p, p); break; }
                case 'H': { var p = new Vec2((rel ? cur.X : 0) + Num(), cur.Y); Add(cur, p, p); break; }
                case 'V': { var p = new Vec2(cur.X, (rel ? cur.Y : 0) + Num()); Add(cur, p, p); break; }
                case 'C':
                {
                    var (c1, c2, p) = (o + new Vec2(Num(), Num()), o + new Vec2(Num(), Num()), o + new Vec2(Num(), Num()));
                    Add(c1, c2, p); lastCtrl = c2; break;
                }
                case 'S':
                {
                    var c1 = char.ToUpperInvariant(last) is 'C' or 'S' ? cur * 2 - lastCtrl : cur;
                    var (c2, p) = (o + new Vec2(Num(), Num()), o + new Vec2(Num(), Num()));
                    Add(c1, c2, p); lastCtrl = c2; break;
                }
                case 'Q':
                {
                    var (q, p) = (o + new Vec2(Num(), Num()), o + new Vec2(Num(), Num()));
                    Add(cur + (q - cur) * (2.0 / 3), p + (q - p) * (2.0 / 3), p); lastCtrl = q; break;
                }
                case 'T':
                {
                    var q = char.ToUpperInvariant(last) is 'Q' or 'T' ? cur * 2 - lastCtrl : cur;
                    var p = o + new Vec2(Num(), Num());
                    Add(cur + (q - cur) * (2.0 / 3), p + (q - p) * (2.0 / 3), p); lastCtrl = q; break;
                }
                case 'A':
                {
                    double rx = Num(), ry = Num(), rot = Num();
                    bool large = Flag(), sweep = Flag();
                    var p = o + new Vec2(Num(), Num());
                    foreach (var (c1, c2, e) in Arc(cur, p, rx, ry, rot, large, sweep)) Add(c1, c2, e);
                    cur = p;
                    break;
                }
                case 'Z':
                    if (cubics != null && (cur - start).Length > 1e-12) Add(cur, start, start);
                    cur = start;
                    Flush(true);
                    cubics = [];
                    break;
                default: throw new Unsupported($"the path command {cmd}");
            }
            last = cmd;
            if (char.ToUpperInvariant(cmd) == 'Z' && MoreNumbers()) throw new Unsupported("path data");
        }
        Flush(false);
        return subs;
    }

    /// <summary>An elliptical arc (SVG 1.1 §F.6.5: endpoint to centre) as cubics of at most a quarter turn each.</summary>
    static IEnumerable<(Vec2, Vec2, Vec2)> Arc(Vec2 p0, Vec2 p1, double rx, double ry, double rotDeg, bool large, bool sweep)
    {
        if ((p1 - p0).Length < 1e-12) yield break;
        rx = Math.Abs(rx); ry = Math.Abs(ry);
        if (rx < 1e-12 || ry < 1e-12) { yield return (p0, p1, p1); yield break; }
        var phi = rotDeg * Math.PI / 180;
        var (cp, sp) = (Math.Cos(phi), Math.Sin(phi));
        var (dx, dy) = ((p0.X - p1.X) / 2, (p0.Y - p1.Y) / 2);
        var x1 = cp * dx + sp * dy;
        var y1 = -sp * dx + cp * dy;
        var lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
        if (lambda > 1) { var s = Math.Sqrt(lambda); rx *= s; ry *= s; }
        var num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        var den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
        var co = Math.Sqrt(Math.Max(0, num / den)) * (large == sweep ? -1 : 1);
        var (cx1, cy1) = (co * rx * y1 / ry, -co * ry * x1 / rx);
        var c = new Vec2(cp * cx1 - sp * cy1 + (p0.X + p1.X) / 2, sp * cx1 + cp * cy1 + (p0.Y + p1.Y) / 2);
        static double Angle(double ux, double uy, double vx, double vy) => Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
        var t1 = Angle(1, 0, (x1 - cx1) / rx, (y1 - cy1) / ry);
        var dt = Angle((x1 - cx1) / rx, (y1 - cy1) / ry, (-x1 - cx1) / rx, (-y1 - cy1) / ry);
        if (!sweep && dt > 0) dt -= 2 * Math.PI;
        else if (sweep && dt < 0) dt += 2 * Math.PI;
        var n = Math.Max(1, (int)Math.Ceiling(Math.Abs(dt) / (Math.PI / 2) - 1e-9));
        var step = dt / n;
        var k = 4.0 / 3 * Math.Tan(step / 4);
        Vec2 At(double t) => c + new Vec2(cp * rx * Math.Cos(t) - sp * ry * Math.Sin(t), sp * rx * Math.Cos(t) + cp * ry * Math.Sin(t));
        Vec2 Tangent(double t) => new(-cp * rx * Math.Sin(t) - sp * ry * Math.Cos(t), -sp * rx * Math.Sin(t) + cp * ry * Math.Cos(t));
        for (var j = 0; j < n; j++)
        {
            var (a, b) = (t1 + j * step, t1 + (j + 1) * step);
            var end = j == n - 1 ? p1 : At(b);
            yield return (At(a) + Tangent(a) * k, end - Tangent(b) * k, end);
        }
    }

    /// <summary>
    /// A subpath through a map to the page, as points: lines as their ends, curves cut until no chord strays more than
    /// <paramref name="tolerance"/> (the page's units) from the curve.
    /// </summary>
    public static List<Vec2> Flatten(SvgSubpath s, Func<Vec2, Vec2> map, double tolerance)
    {
        var pts = new List<Vec2> { map(s.Start) };
        var p0 = s.Start;
        foreach (var (c1, c2, p) in s.Cubics)
        {
            var (a, b, c, d) = (map(p0), map(c1), map(c2), map(p));
            Cubic(pts, a, b, c, d, tolerance, 0);
            p0 = p;
        }
        return pts;
    }

    static void Cubic(List<Vec2> pts, Vec2 a, Vec2 b, Vec2 c, Vec2 d, double tol, int depth)
    {
        // How far the control points stray from the chord bounds how far the curve does.
        var flat = Math.Max(Distance(b, a, d), Distance(c, a, d));
        if (flat <= tol || depth >= 12) { pts.Add(d); return; }
        var (ab, bc, cd) = ((a + b) * 0.5, (b + c) * 0.5, (c + d) * 0.5);
        var (abc, bcd) = ((ab + bc) * 0.5, (bc + cd) * 0.5);
        var m = (abc + bcd) * 0.5;
        Cubic(pts, a, ab, abc, m, tol, depth + 1);
        Cubic(pts, m, bcd, cd, d, tol, depth + 1);
    }

    static double Distance(Vec2 p, Vec2 a, Vec2 b)
    {
        var ab = b - a;
        var len = ab.Length;
        if (len < 1e-12) return (p - a).Length;
        return Math.Abs(Vec2.Cross(ab, p - a)) / len;
    }
}
