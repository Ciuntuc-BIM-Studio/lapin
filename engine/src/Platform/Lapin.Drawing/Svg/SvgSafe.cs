using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Lapin.Drawing.Svg;

/// <summary>
/// An SVG the user brings in (a vector logo, forum topic 562, decision PLACEHOLDER-SVG), made safe to keep, show and export:
/// SVG is untrusted input, so only a list of drawing elements is kept (shapes, groups, defs, styles, gradients, clip paths,
/// texts), a link only to the file itself (<c>#id</c>) or to a picture inside it (<c>data:image/png|jpeg;base64</c>); scripts,
/// event attributes, animations, foreign objects and anything reaching outside the file go. No DTD is read and no entity
/// expanded; the file, its elements and their depth are capped. What comes out is the SVG as kept in the project, the one the
/// interface rasterises and the PDF and DXF draw as vectors (<see cref="SvgVectors"/>).
/// </summary>
public static partial class SvgSafe
{
    public const string Mime = "image/svg+xml";
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MaxElements = 20000;
    public const int MaxDepth = 64;
    public const string Ns = "http://www.w3.org/2000/svg";
    const string XLink = "http://www.w3.org/1999/xlink";

    /// <summary>The elements kept (their local names); every other one goes with all it holds.</summary>
    static readonly HashSet<string> Kept =
    [
        "svg", "g", "defs", "symbol", "use", "title", "desc", "metadata", "style", "switch",
        "path", "rect", "circle", "ellipse", "line", "polyline", "polygon",
        "text", "tspan", "textPath",
        "linearGradient", "radialGradient", "stop", "pattern", "clipPath", "mask", "marker", "image",
    ];

    /// <summary>Whether bytes look like an SVG: text (a byte-order mark, an XML declaration, comments or a DOCTYPE allowed first) whose first element is <c>svg</c>.</summary>
    public static bool Is(byte[] b)
    {
        if (b.Length < 5) return false;
        var head = Encoding.UTF8.GetString(b, 0, Math.Min(b.Length, 4096)).TrimStart('﻿');
        return SvgStart().IsMatch(head);
    }

    [GeneratedRegex(@"^\s*(<\?xml[^>]*\?>\s*)?((<!--[\s\S]*?-->|<!DOCTYPE[^>\[]*(\[[\s\S]*?\])?\s*>)\s*)*<(\w+:)?svg[\s>/]", RegexOptions.IgnoreCase)]
    private static partial Regex SvgStart();

    /// <summary>
    /// The SVG made safe (see the class), as text; or why it is refused (not an SVG, too large, too many elements, not well
    /// formed, its own entities).
    /// </summary>
    public static (string? Svg, string? Problem) Clean(byte[] bytes)
    {
        if (bytes.Length == 0) return (null, "The SVG is empty.");
        if (bytes.Length > MaxBytes) return (null, $"An SVG is at most {MaxBytes / 1024 / 1024} MB.");
        if (!Is(bytes)) return (null, "The file is not an SVG.");
        XDocument doc;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersFromEntities = 0,
                MaxCharactersInDocument = MaxBytes * 2L, IgnoreProcessingInstructions = true, IgnoreComments = true,
            };
            using var reader = XmlReader.Create(new MemoryStream(bytes), settings);
            doc = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException e) { return (null, $"The SVG is not well formed: {e.Message}"); }
        if (doc.Root is not { } root || root.Name.LocalName != "svg") return (null, "The file is not an SVG.");
        var count = 0;
        var problem = Walk(root, 0, ref count);
        if (problem != null) return (null, problem);
        // Kept in the SVG namespace, whatever it was written in (an SVG with none draws nowhere as an image).
        foreach (var e in root.DescendantsAndSelf()) if (e.Name.NamespaceName.Length == 0) e.Name = XName.Get(e.Name.LocalName, Ns);
        var clean = new XDocument(root);
        return (clean.Root!.ToString(SaveOptions.DisableFormatting), null);
    }

    /// <summary>The SVG as text, made safe (<see cref="Clean(byte[])"/>).</summary>
    public static (string? Svg, string? Problem) Clean(string text) => Clean(Encoding.UTF8.GetBytes(text));

    static string? Walk(XElement e, int depth, ref int count)
    {
        if (++count > MaxElements) return $"An SVG has at most {MaxElements} elements.";
        if (depth > MaxDepth) return $"An SVG nests at most {MaxDepth} levels deep.";
        foreach (var a in e.Attributes().ToList())
            if (!AttributeKept(e, a)) a.Remove();
        // An element's own text: a style sheet's kept without imports or outside links; a text's as it is.
        if (e.Name.LocalName == "style") e.Value = CleanCss(e.Value);
        foreach (var child in e.Elements().ToList())
        {
            var name = child.Name.LocalName;
            // A link is drawn as a group: what it holds stays, where it went does not.
            if (name == "a") { child.Name = XName.Get("g", child.Name.NamespaceName); name = "g"; }
            var ns = child.Name.NamespaceName;
            if (!Kept.Contains(name) && name != "g" || ns.Length > 0 && ns != Ns) { child.Remove(); continue; }
            if (name == "image" && !RasterData(Href(child))) { child.Remove(); continue; }
            if (Walk(child, depth + 1, ref count) is { } p) return p;
        }
        return null;
    }

    static string? Href(XElement e) => (string?)e.Attribute("href") ?? (string?)e.Attribute(XName.Get("href", XLink));

    static bool RasterData(string? href) =>
        href != null && (href.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) || href.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase));

    static bool AttributeKept(XElement e, XAttribute a)
    {
        if (a.IsNamespaceDeclaration) return a.Value is Ns or XLink or "http://www.w3.org/XML/1998/namespace";
        var name = a.Name.LocalName;
        var ns = a.Name.NamespaceName;
        if (ns.Length > 0 && ns != XLink && ns != "http://www.w3.org/XML/1998/namespace") return false;
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase)) return false;
        if (name == "base") return false;
        if (name == "href")
            return a.Value.StartsWith('#') || e.Name.LocalName == "image" && RasterData(a.Value);
        var v = a.Value;
        if (v.Contains("javascript:", StringComparison.OrdinalIgnoreCase) || v.Contains("expression(", StringComparison.OrdinalIgnoreCase)) return false;
        if (name == "style") { a.Value = CleanCss(v); return true; }
        // A paint or a reference: only to the file itself.
        return !UrlOutside().IsMatch(v);
    }

    /// <summary>A style sheet or a style attribute without its imports and without a url() reaching outside the file.</summary>
    public static string CleanCss(string css)
    {
        css = Import().Replace(css, "");
        return UrlOutside().Replace(css, "none");
    }

    [GeneratedRegex(@"@import[^;]*;?", RegexOptions.IgnoreCase)]
    private static partial Regex Import();

    [GeneratedRegex(@"url\(\s*(?![""']?\s*#)[^)]*\)", RegexOptions.IgnoreCase)]
    private static partial Regex UrlOutside();

    /// <summary>
    /// An SVG's own size, CSS pixels (96 to the inch): its width and height when absolute, else its viewBox's; 300 × 150 (the
    /// web's default) when it says neither.
    /// </summary>
    public static (double W, double H) Size(string svg)
    {
        try
        {
            var root = XElement.Parse(svg);
            var vb = ViewBox(root);
            var w = Length((string?)root.Attribute("width"));
            var h = Length((string?)root.Attribute("height"));
            if (w is > 0 && h is > 0) return (w.Value, h.Value);
            if (vb is { } b)
            {
                if (w is > 0) return (w.Value, w.Value * b.H / b.W);
                if (h is > 0) return (h.Value * b.W / b.H, h.Value);
                return (b.W, b.H);
            }
        }
        catch (XmlException) { }
        return (300, 150);
    }

    /// <summary>The root's viewBox (x, y, width, height), or null when it has none fit to draw by.</summary>
    public static (double X, double Y, double W, double H)? ViewBox(XElement root)
    {
        if ((string?)root.Attribute("viewBox") is not { } s) return null;
        var n = s.Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        if (n.Length != 4) return null;
        var v = n.Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
        return v.All(double.IsFinite) && v[2] > 0 && v[3] > 0 ? (v[0], v[1], v[2], v[3]) : null;
    }

    /// <summary>An absolute length in CSS pixels (px, none, pt, pc, mm, cm, in); null for a percentage, an em or nothing.</summary>
    public static double? Length(string? s)
    {
        if (s == null) return null;
        var m = LengthRe().Match(s.Trim());
        if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return null;
        return m.Groups[2].Value.ToLowerInvariant() switch
        {
            "" or "px" => v, "pt" => v * 96 / 72, "pc" => v * 16, "mm" => v * 96 / 25.4, "cm" => v * 96 / 2.54, "in" => v * 96,
            _ => null,
        };
    }

    [GeneratedRegex(@"^([+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)\s*([a-zA-Z%]*)$")]
    private static partial Regex LengthRe();
}
