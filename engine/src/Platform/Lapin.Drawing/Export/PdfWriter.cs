using System.Globalization;
using System.IO.Compression;
using System.Text;
using Lapin.Geometry;
using Lapin.Drawing.Views;

namespace Lapin.Drawing.Export;

/// <summary>
/// Pages as a PDF (after BubbleBIM Pro's writer): vectors, no library.
/// Fills even-odd, lines with their colour, paper width and dashes, texts in
/// an embedded sans (a serif for a text whose font is "times", a document's)
/// with Helvetica's and Times' metrics, in WinAnsi, the Romanian and Greek
/// letters WinAnsi lacks through the same font by glyph id
/// (<see cref="PdfEmbeddedFont"/>): no font the reader must have;
/// pictures (an orthophoto) as image XObjects laid by their corners, clipped
/// to their pen's box, as transparent as they are drawn.
/// </summary>
public static class PdfWriter
{
    const double Pt = 72 / 25.4;

    /// <summary>
    /// The pages; <paramref name="image"/> gives a picture's file (PNG or JPEG) by its id, and a picture without one is left out;
    /// <paramref name="info"/>, the document's title and author in its Info and its bookmarks (a document's headings), none when null;
    /// <paramref name="svg"/> gives a picture's SVG by its id (decision 3875): one it can draw is printed as vectors
    /// instead of its raster (<see cref="Svg.SvgPens"/>).
    /// </summary>
    public static byte[] Write(IReadOnlyList<PaperPage> pages, Func<string, byte[]?>? image = null, PdfInfo? info = null, Func<string, string?>? svg = null)
    {
        var drawn = new HashSet<string>();
        if (svg != null)
        {
            pages = [.. pages.Select(p => { var (e, d) = Svg.SvgPens.Expand(p, svg); drawn.UnionWith(d); return e; })];
            if (drawn.Count > 0 && image != null) { var raster = image; image = id => drawn.Contains(id) ? null : raster(id); }
        }
        var pictures = new List<Raster>();
        var index = new Dictionary<string, int>();
        var alphas = new List<double>();
        // Pictures that carry their own bytes (a point cloud's slice) are read from them.
        var inline = new Dictionary<string, byte[]>();
        // A greyed SVG picture (forum topic 611) drawn as vectors carries its grey raster too: left out, as any SVG drawn so.
        foreach (var img in pages.SelectMany(p => p.Pens).SelectMany(pen => pen.Images)) if (img.Data != null && !drawn.Contains(img.ImageId)) inline.TryAdd(img.ImageId, img.Data);
        int? Picture(string id)
        {
            if (!index.TryGetValue(id, out var k))
            {
                var r = inline.TryGetValue(id, out var own) ? Raster.Read(own) : image?.Invoke(id) is { } bytes ? Raster.Read(bytes) : null;
                k = r != null ? pictures.Count : -1;
                if (r != null) pictures.Add(r);
                index[id] = k;
            }
            return k >= 0 ? k : null;
        }
        int Alpha(double a)
        {
            var k = alphas.FindIndex(x => Math.Abs(x - a) < 1e-3);
            if (k < 0) { alphas.Add(a); k = alphas.Count - 1; }
            return k;
        }
        var own = new PdfOwnFonts();
        var streams = pages.Select(p => Deflate(Encoding.Latin1.GetBytes(Content(p, Picture, Alpha, own)))).ToList();
        // The faces the texts use, each embedded once: Lapin's, for the texts in Lapin's fonts and for the letters an installed
        // font a text is written in lacks (decision 1601).
        var faces = pages.SelectMany(p => p.Pens).SelectMany(pen => pen.Texts)
            .Where(t => Fonts.InstalledFonts.Resolve(t.Font, t.Bold, t.Italic) is not { } f || t.Text.Any(ch => f.Glyph(ch) == 0))
            .Select(t => PdfEmbeddedFont.Face(t.Font == "times", t.Bold)).Distinct().Order().ToList();
        return File(pages, streams, pictures, alphas, info, faces, own);
    }

    static string F(double v) => double.IsFinite(v) ? v.ToString("0.###", CultureInfo.InvariantCulture) : "0";

    static (double R, double G, double B) Rgb(string? css) => HexColor.Unit(css);

    static string Content(PaperPage page, Func<string, int?> picture, Func<double, int> alpha, PdfOwnFonts own)
    {
        // Paper y runs down; PDF's runs up.
        string X(double mm) => F(mm * Pt);
        string Y(double mm) => F((page.H - mm) * Pt);
        // Round caps and joins, or projecting square caps with mitred joins.
        var c = new StringBuilder(page.LineCap == "square" ? "2 J 0 j\n" : "1 J 1 j\n");
        foreach (var pen in page.Pens)
        {
            if (pen.Images.Count > 0)
            {
                c.Append("q\n");
                if (pen.Clip is { } box) c.Append(X(box.X0)).Append(' ').Append(Y(box.Y1)).Append(' ').Append(F((box.X1 - box.X0) * Pt)).Append(' ').Append(F((box.Y1 - box.Y0) * Pt)).Append(" re W n\n");
                foreach (var img in pen.Images)
                {
                    if (img.Corners.Length != 4 || picture(img.ImageId) is not { } k) continue;
                    // The image's unit square: (0, 0) its bottom left, (1, 0) its bottom right, (0, 1) its top left.
                    var (tl, br, bl) = (img.Corners[0], img.Corners[2], img.Corners[3]);
                    c.Append("q ");
                    if (img.Opacity < 0.999) c.Append("/GS").Append(alpha(img.Opacity)).Append(" gs ");
                    c.Append(F((br.X - bl.X) * Pt)).Append(' ').Append(F(-(br.Y - bl.Y) * Pt)).Append(' ').Append(F((tl.X - bl.X) * Pt)).Append(' ').Append(F(-(tl.Y - bl.Y) * Pt)).Append(' ')
                     .Append(X(bl.X)).Append(' ').Append(Y(bl.Y)).Append(" cm /Im").Append(k).Append(" Do");
                    // A JPEG on a sheet printing grey (forum topic 611), which the engine does not decode: a grey square over it in
                    // the Saturation blend mode keeps each pixel's luminosity and takes the square's saturation, none.
                    if (PrintColours.GreyAsDrawn(img)) c.Append(" /GSgrey gs 0.5 g 0 0 1 1 re f");
                    c.Append(" Q\n");
                }
                c.Append("Q\n");
            }
            if (pen.Fill != null && pen.Loops.Count > 0)
            {
                var (r, g, b) = Rgb(pen.Fill);
                // A fill with an opacity (#rrggbbaa, a room colour's, forum #79): through a graphics state of that alpha.
                var see = HexColor.Alpha(pen.Fill);
                if (see < 0.999) c.Append("q /GS").Append(alpha(see)).Append(" gs\n");
                c.Append(F(r)).Append(' ').Append(F(g)).Append(' ').Append(F(b)).Append(" rg\n");
                foreach (var loop in pen.Loops)
                {
                    if (loop.Count < 3) continue;
                    c.Append(X(loop[0].X)).Append(' ').Append(Y(loop[0].Y)).Append(" m\n");
                    foreach (var p in loop.Skip(1)) c.Append(X(p.X)).Append(' ').Append(Y(p.Y)).Append(" l\n");
                    c.Append("h\n");
                }
                c.Append(see < 0.999 ? "f* Q\n" : "f*\n");
            }
            if (pen.Stroke != null && pen.Segments.Count > 0)
            {
                var (r, g, b) = Rgb(pen.Stroke);
                var dash = pen.Dash is { Length: > 0 } d ? string.Join(' ', d.Select(v => F(v * Pt))) : "";
                // A stroke with an opacity (#rrggbbaa, a symbol layer's, forum #120): through a graphics state of that alpha.
                var seeStroke = HexColor.Alpha(pen.Stroke);
                if (seeStroke < 0.999) c.Append("q /GS").Append(alpha(seeStroke)).Append(" gs\n");
                c.Append(F(Math.Max(pen.Width, 0.05) * Pt)).Append(" w ").Append(F(r)).Append(' ').Append(F(g)).Append(' ').Append(F(b)).Append(" RG [").Append(dash).Append("] 0 d\n");
                foreach (var (a, e) in pen.Segments)
                {
                    // A dot: a short stroke, its round caps make it round.
                    var q = (e - a).Length < 1e-9 ? e + new Vec2(0.01, 0) : e;
                    c.Append(X(a.X)).Append(' ').Append(Y(a.Y)).Append(" m ").Append(X(q.X)).Append(' ').Append(Y(q.Y)).Append(" l S\n");
                }
                if (seeStroke < 0.999) c.Append("Q\n");
            }
            if (pen.Texts.Count > 0)
            {
                var (r, g, b) = Rgb(pen.Stroke);
                var seeText = HexColor.Alpha(pen.Stroke);
                if (seeText < 0.999) c.Append("q /GS").Append(alpha(seeText)).Append(" gs\n");
                c.Append("[] 0 d ").Append(F(r)).Append(' ').Append(F(g)).Append(' ').Append(F(b)).Append(" rg\n");
                foreach (var t in pen.Texts) Text(c, t, X, Y, own);
                if (seeText < 0.999) c.Append("Q\n");
            }
        }
        return c.ToString();
    }

    static void Text(StringBuilder c, PenText t, Func<double, string> X, Func<double, string> Y, PdfOwnFonts ownFonts)
    {
        if (Fonts.InstalledFonts.Resolve(t.Font, t.Bold, t.Italic) is { } own) { OwnText(c, t, X, Y, own, ownFonts); return; }
        // The cap height is the text's height (paper mm): Helvetica's is 0.718 em.
        var size = t.Height / TextMeasure.CapHeight;
        var times = t.Font == "times";
        // Greek letters (λ, μ, ρ of a build-up tag) are the Symbol font's: the text in runs, each in its font.
        var runs = Runs(t.Text);
        // Centred and end-anchored texts placed by the one measure every box, column and wrap uses (Lapin.Drawing.TextMeasure).
        var width = TextMeasure.Width(t.Text, t.Height, t.Font, t.Bold, t.Italic);
        var rad = t.Angle * Math.PI / 180;   // counter-clockwise on paper
        double cos = Math.Cos(rad), sin = Math.Sin(rad);
        var ox = t.Anchor switch { "middle" => -width / 2, "end" => -width, _ => 0 };
        var oy = t.Baseline == "middle" ? -t.Height / 2 : 0;
        // Along the text and up from its baseline; paper y down, so "up" is −y.
        var x = t.At.X + ox * cos - oy * sin;
        var y = t.At.Y - (ox * sin + oy * cos);
        // Italic: the text slanted 12° along its baseline (Helvetica-Oblique's lean), the same font's shapes.
        var k = t.Italic ? Math.Tan(12 * Math.PI / 180) : 0;
        var face = PdfEmbeddedFont.Face(times, t.Bold);
        var font = $"F{1 + face}";
        string FontOf(Script s) => s == Script.Extra ? $"F{6 + face}" : font;
        c.Append("BT /").Append(runs.Count > 0 ? FontOf(runs[0].Script) : font).Append(' ').Append(F(size * Pt)).Append(" Tf ")
         .Append(F(cos)).Append(' ').Append(F(sin)).Append(' ').Append(F(k * cos - sin)).Append(' ').Append(F(k * sin + cos)).Append(' ')
         .Append(X(x)).Append(' ').Append(Y(y)).Append(" Tm");
        for (var i = 0; i < runs.Count; i++)
        {
            if (i > 0) c.Append(" /").Append(FontOf(runs[i].Script)).Append(' ').Append(F(size * Pt)).Append(" Tf");
            c.Append(' ').Append(runs[i].Script == Script.Extra ? PdfEmbeddedFont.Get(face).Encode(runs[i].Text) : "(" + Encode(runs[i].Text) + ")").Append(" Tj");
        }
        c.Append(" ET\n");
    }

    /// <summary>
    /// A text in an installed font (decision 1601): the letters the font draws by their glyph ids in it, the others in Lapin
    /// Sans as any text (their widths Helvetica's, as the layout measured them); slanted for italic only when the face found
    /// is upright.
    /// </summary>
    static void OwnText(StringBuilder c, PenText t, Func<double, string> X, Func<double, string> Y, Fonts.OpenTypeFont own, PdfOwnFonts ownFonts)
    {
        var size = F(t.Height / TextMeasure.CapHeight * Pt);
        var width = TextMeasure.Width(t.Text, t.Height, t.Font, t.Bold, t.Italic);
        var rad = t.Angle * Math.PI / 180;
        double cos = Math.Cos(rad), sin = Math.Sin(rad);
        var ox = t.Anchor switch { "middle" => -width / 2, "end" => -width, _ => 0 };
        var oy = t.Baseline == "middle" ? -t.Height / 2 : 0;
        var x = t.At.X + ox * cos - oy * sin;
        var y = t.At.Y - (ox * sin + oy * cos);
        var k = t.Italic && !own.Face.Italic ? Math.Tan(12 * Math.PI / 180) : 0;
        c.Append("BT ").Append(F(cos)).Append(' ').Append(F(sin)).Append(' ').Append(F(k * cos - sin)).Append(' ').Append(F(k * sin + cos)).Append(' ')
         .Append(X(x)).Append(' ').Append(Y(y)).Append(" Tm");
        var face = PdfEmbeddedFont.Face(false, t.Bold);
        var b = new StringBuilder();
        bool? drawn = null;
        void Flush()
        {
            if (b.Length == 0) return;
            if (drawn == true)
            {
                var (res, hex) = ownFonts.Encode(own, b.ToString());
                c.Append(" /").Append(res).Append(' ').Append(size).Append(" Tf ").Append(hex).Append(" Tj");
            }
            else
                foreach (var (run, script) in Runs(b.ToString()))
                    c.Append(" /F").Append(script == Script.Extra ? 6 + face : 1 + face).Append(' ').Append(size).Append(" Tf ")
                     .Append(script == Script.Extra ? PdfEmbeddedFont.Get(face).Encode(run) : "(" + Encode(run) + ")").Append(" Tj");
            b.Clear();
        }
        foreach (var ch in t.Text)
        {
            var has = own.Glyph(ch) > 0;
            if (drawn != has) Flush();
            drawn = has;
            b.Append(ch);
        }
        Flush();
        c.Append(" ET\n");
    }

    /// <summary>
    /// Text in WinAnsi: its typographic signs by their codes. The Romanian letters it lacks are not given its unused codes
    /// under glyph names (tcommaaccent is ţ to most viewers): <see cref="PdfEmbeddedFont"/> prints them by glyph id.
    /// </summary>
    static readonly Dictionary<char, int> Extra = new()
    {
        ['„'] = 0x84, ['”'] = 0x94, ['“'] = 0x93, ['’'] = 0x92, ['‘'] = 0x91, ['–'] = 0x96, ['—'] = 0x97, ['…'] = 0x85, ['•'] = 0x95, ['€'] = 0x80, ['−'] = '-', ['·'] = 0xB7, ['×'] = 0xD7,
    };

    /// <summary>
    /// The Greek letters a drawing writes (λ, μ, ρ…), by their code in the standard Symbol font they were printed in, and
    /// that font's widths (em), which the layout measures and the embedded font's glyphs advance by.
    /// </summary>
    static readonly Dictionary<char, (char Code, double Width)> Greek = new()
    {
        ['α'] = ('a', 0.631), ['β'] = ('b', 0.549), ['γ'] = ('g', 0.411), ['δ'] = ('d', 0.494), ['ε'] = ('e', 0.439), ['η'] = ('h', 0.603),
        ['θ'] = ('q', 0.521), ['λ'] = ('l', 0.549), ['μ'] = ('m', 0.576), ['ν'] = ('n', 0.521), ['π'] = ('p', 0.549), ['ρ'] = ('r', 0.549),
        ['σ'] = ('s', 0.603), ['τ'] = ('t', 0.439), ['φ'] = ('f', 0.521), ['ψ'] = ('y', 0.686), ['ω'] = ('w', 0.686),
        ['Δ'] = ('D', 0.612), ['Σ'] = ('S', 0.592), ['Φ'] = ('F', 0.763), ['Ω'] = ('W', 0.768),
    };

    /// <summary>A Greek letter's width (em) in the Symbol font the PDF prints it in; null for any other letter.</summary>
    internal static double? GreekWidth(char ch) => Greek.TryGetValue(ch, out var g) ? g.Width : null;

    /// <summary>The Greek letters the embedded fonts carry.</summary>
    internal static IEnumerable<char> GreekLetters => Greek.Keys;

    enum Script { Text, Extra }

    /// <summary>A text in runs: those printed in WinAnsi, and those of the Greek and Romanian letters printed by glyph id.</summary>
    static List<(string Text, Script Script)> Runs(string s)
    {
        var o = new List<(string, Script)>();
        var b = new StringBuilder();
        var script = Script.Text;
        foreach (var ch in s)
        {
            var k = Greek.ContainsKey(ch) || PdfEmbeddedFont.Letter(ch) != null ? Script.Extra : Script.Text;
            if (b.Length > 0 && k != script) { o.Add((b.ToString(), script)); b.Clear(); }
            script = k;
            b.Append(ch);
        }
        if (b.Length > 0) o.Add((b.ToString(), script));
        return o;
    }

    /// <summary>Whether a letter prints as itself (else as '?').</summary>
    public static bool CanEncode(char ch) => ch < 256 || Extra.ContainsKey(ch) || Greek.ContainsKey(ch) || PdfEmbeddedFont.Letter(ch) != null;

    static string Encode(string s)
    {
        var b = new StringBuilder();
        foreach (var ch in s)
        {
            var code = Extra.TryGetValue(ch, out var e) ? e : ch < 256 ? ch : '?';
            if (code is '(' or ')' or '\\') b.Append('\\').Append((char)code);
            else if (code < 32 || code > 126) b.Append('\\').Append(Convert.ToString(code, 8).PadLeft(3, '0'));
            else b.Append((char)code);
        }
        return b.ToString();
    }

    static byte[] Deflate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal)) z.Write(data);
        return ms.ToArray();
    }

    /// <summary>A page's object (from 1): the catalog and the page tree come first, then each page and its content.</summary>
    static int PageObject(int page) => 3 + 2 * page;

    static byte[] File(IReadOnlyList<PaperPage> pages, List<byte[]> streams, List<Raster> pictures, List<double> alphas, PdfInfo? info, IReadOnlyList<int> faces, PdfOwnFonts own)
    {
        // 1 catalog, 2 pages, then a page and its content for each, then the pictures (each with its alpha, if any), the
        // Info and the bookmarks, and last the fonts the texts use.
        var objects = new List<byte[]>();
        void Obj(string s) => objects.Add(Encoding.ASCII.GetBytes(s));
        // The Info and the bookmarks come after the pictures: their numbers are known before the catalog is written.
        var afterPictures = PageObject(pages.Count) + pictures.Sum(r => r.Alpha != null ? 2 : 1);
        var outline = info?.Outline?.Where(o => o.Page >= 0 && o.Page < pages.Count).ToList() ?? [];
        var outlineRoot = info != null ? afterPictures + 1 : 0;
        Obj(outline.Count > 0 ? $"<< /Type /Catalog /Pages 2 0 R /Outlines {outlineRoot} 0 R /PageMode /UseOutlines >>" : "<< /Type /Catalog /Pages 2 0 R >>");
        Obj($"<< /Type /Pages /Kids [{string.Join(' ', pages.Select((_, i) => $"{PageObject(i)} 0 R"))}] /Count {pages.Count} >>");
        var first = PageObject(pages.Count);
        var pictureIds = new List<int>();
        for (int k = 0, next = first; k < pictures.Count; k++) { pictureIds.Add(next); next += pictures[k].Alpha != null ? 2 : 1; }
        var xobjects = pictures.Count == 0 ? "" : $" /XObject << {string.Join(' ', pictureIds.Select((id, k) => $"/Im{k} {id} 0 R"))} >>";
        var greyed = pages.SelectMany(p => p.Pens).SelectMany(pen => pen.Images).Any(PrintColours.GreyAsDrawn);
        var states = alphas.Count == 0 && !greyed ? "" : $" /ExtGState << {string.Join(' ', alphas.Select((a, k) => $"/GS{k} << /ca {F(a)} /CA {F(a)} >>"))}{(greyed ? " /GSgrey << /BM /Saturation >>" : "")} >>";
        // The fonts last, after the Info and the bookmarks: each face the texts use, its WinAnsi font /F1-/F4 and its
        // Type0 font for the Romanian and Greek letters /F6-/F9 (/F5 was the standard Symbol's).
        var fontsFirst = afterPictures + (info != null ? 1 + (outline.Count > 0 ? 1 + outline.Count : 0) : 0);
        // The installed fonts' (decision 1601) after Lapin's, /C0, /C1…
        var ownFirst = fontsFirst + PdfEmbeddedFont.ObjectCount * faces.Count;
        var fonts = faces.Count == 0 && !own.Any ? "" : " /Font <<" + string.Concat(faces.Select((face, k) =>
            $" /F{1 + face} {fontsFirst + PdfEmbeddedFont.ObjectCount * k} 0 R /F{6 + face} {fontsFirst + PdfEmbeddedFont.ObjectCount * k + 1} 0 R")) + own.Resources(ownFirst) + " >>";
        byte[] Stream(string dict, byte[] data) => [.. Encoding.ASCII.GetBytes($"<< /Length {data.Length} {dict} >>\nstream\n"), .. data, .. Encoding.ASCII.GetBytes("\nendstream")];
        for (var i = 0; i < pages.Count; i++)
        {
            Obj($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(pages[i].W * Pt)} {F(pages[i].H * Pt)}] /Contents {PageObject(i) + 1} 0 R /Resources <<{fonts}{xobjects}{states} >> >>");
            objects.Add(Stream("/Filter /FlateDecode", streams[i]));
        }
        for (var k = 0; k < pictures.Count; k++)
        {
            var r = pictures[k];
            var image = $"/Type /XObject /Subtype /Image /Width {r.W} /Height {r.H} /ColorSpace /{r.ColorSpace} /BitsPerComponent 8";
            if (r.Jpeg) objects.Add(Stream(image + " /Filter /DCTDecode", r.Data));
            else
            {
                objects.Add(Stream(image + (r.Alpha != null ? $" /SMask {pictureIds[k] + 1} 0 R" : "") + " /Filter /FlateDecode", Deflate(r.Data)));
                if (r.Alpha != null) objects.Add(Stream($"/Type /XObject /Subtype /Image /Width {r.W} /Height {r.H} /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode", Deflate(r.Alpha)));
            }
        }
        if (info != null)
        {
            var dict = new StringBuilder("<< /Producer (Lapin)");
            if (info.Title.Length > 0) dict.Append(" /Title ").Append(TextString(info.Title));
            if (info.Author.Length > 0) dict.Append(" /Author ").Append(TextString(info.Author));
            if (info.Subject.Length > 0) dict.Append(" /Subject ").Append(TextString(info.Subject));
            Obj(dict.Append(" >>").ToString());
            if (outline.Count > 0) Outline(outline, outlineRoot, pages, Obj);
        }
        for (var k = 0; k < faces.Count; k++)
            objects.AddRange(PdfEmbeddedFont.Get(faces[k]).Objects(fontsFirst + PdfEmbeddedFont.ObjectCount * k, "LAPIN" + (char)('A' + faces[k])));
        objects.AddRange(own.Objects(ownFirst));
        using var f = new MemoryStream();
        void W(string s) => f.Write(Encoding.ASCII.GetBytes(s));
        W(own.NeedsPdf16 ? "%PDF-1.6\n" : "%PDF-1.4\n");
        f.Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
        var offsets = new List<long>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(f.Position);
            W($"{i + 1} 0 obj\n");
            f.Write(objects[i]);
            W("\nendobj\n");
        }
        var xref = f.Position;
        W($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) W($"{o:D10} 00000 n \n");
        W($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R{(info != null ? $" /Info {afterPictures} 0 R" : "")} >>\nstartxref\n{xref}\n%%EOF\n");
        return f.ToArray();
    }

    /// <summary>
    /// The bookmarks as PDF's outline tree: the root at <paramref name="root"/>, then one object a bookmark in order, each
    /// under the last one of a lower level before it; each opens its page at its height.
    /// </summary>
    static void Outline(List<PdfOutline> items, int root, IReadOnlyList<PaperPage> pages, Action<string> obj)
    {
        var parent = new int[items.Count];   // -1: the root
        var stack = new List<int>();
        for (var i = 0; i < items.Count; i++)
        {
            while (stack.Count > 0 && items[stack[^1]].Level >= items[i].Level) stack.RemoveAt(stack.Count - 1);
            parent[i] = stack.Count > 0 ? stack[^1] : -1;
            stack.Add(i);
        }
        int Id(int i) => i < 0 ? root : root + 1 + i;
        List<int> Children(int p) => [.. Enumerable.Range(0, items.Count).Where(i => parent[i] == p)];
        int Descendants(int p) => Children(p).Sum(c => 1 + Descendants(c));
        var top = Children(-1);
        obj($"<< /Type /Outlines /First {Id(top[0])} 0 R /Last {Id(top[^1])} 0 R /Count {items.Count} >>");
        for (var i = 0; i < items.Count; i++)
        {
            var siblings = Children(parent[i]);
            var k = siblings.IndexOf(i);
            var kids = Children(i);
            var o = new StringBuilder("<< /Title ").Append(TextString(items[i].Title)).Append(" /Parent ").Append(Id(parent[i])).Append(" 0 R");
            if (k > 0) o.Append(" /Prev ").Append(Id(siblings[k - 1])).Append(" 0 R");
            if (k < siblings.Count - 1) o.Append(" /Next ").Append(Id(siblings[k + 1])).Append(" 0 R");
            if (kids.Count > 0) o.Append(" /First ").Append(Id(kids[0])).Append(" 0 R /Last ").Append(Id(kids[^1])).Append(" 0 R /Count ").Append(Descendants(i));
            var page = pages[items[i].Page];
            o.Append(" /Dest [").Append(PageObject(items[i].Page)).Append(" 0 R /XYZ 0 ").Append(F((page.H - items[i].Y) * Pt)).Append(" null] >>");
            obj(o.ToString());
        }
    }

    /// <summary>A PDF text string in UTF-16BE (any letter, for the Info and the bookmarks).</summary>
    static string TextString(string s) => "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(s)) + ">";
}

/// <summary>A bookmark: its title, the page (from 0), the height it opens at (paper mm from the top), its level (1: top).</summary>
public sealed record PdfOutline(string Title, int Page, double Y, int Level);

/// <summary>A document's Info (title, author, subject) and bookmarks.</summary>
public sealed record PdfInfo(string Title = "", string Author = "", string Subject = "", IReadOnlyList<PdfOutline>? Outline = null);
