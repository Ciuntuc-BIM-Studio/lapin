using System.Globalization;
using System.Security.Cryptography;
using Lapin.Drawing.Documents;
using Lapin.Drawing.Views;
using Lapin.Geometry;

namespace Lapin.Drawing.Export;

/// <summary>
/// How a sheet prints its colours (forum topic 611, decisions 4360–4369), as Revit's print setting (Color, Grayscale, Black
/// lines) and Archicad's: <see cref="Colour"/> as drawn (the default, the page untouched); <see cref="Greyscale"/> every colour
/// turned to its grey by luminance (ITU-R BT.601's weights, Y = 0.299 R + 0.587 G + 0.114 B: pure red is #4c4c4c, 76);
/// <see cref="BlackLines"/> every coloured line and text black and every fill grey by luminance (so a solid fill is no black
/// blob), a grey line (a halftone, a line drawn grey) its grey, white kept white.
/// </summary>
public enum PrintColour { Colour, Greyscale, BlackLines }

/// <summary>
/// A page's pens in a <see cref="PrintColour"/>: one pass over what the engine composed, so the sheet on screen, Print, the
/// PDF and the DXF all show the same. Lines, fills, hatches (their pen's), texts and a formatted text's runs, pictures
/// (a PNG decoded and written back grey; a JPEG, which the engine does not decode, greyed by the PDF and the screen as they
/// draw it) and an SVG logo's vectors (as the PDF and the DXF expand it). The conversion is idempotent: a grey page stays as it is.
/// </summary>
public static class PrintColours
{
    /// <summary>The names a mode is kept and given by: <c>colour</c>, <c>greyscale</c>, <c>blackLines</c>.</summary>
    public const string ColourName = "colour", GreyscaleName = "greyscale", BlackLinesName = "blackLines";
    public static readonly string[] Names = [ColourName, GreyscaleName, BlackLinesName];

    /// <summary>A mode by its name (null for anything else; "color" and "grayscale" read too).</summary>
    public static PrintColour? Parse(string? s) => s switch
    {
        ColourName or "color" => PrintColour.Colour,
        GreyscaleName or "grayscale" => PrintColour.Greyscale,
        BlackLinesName => PrintColour.BlackLines,
        _ => null,
    };

    public static string NameOf(PrintColour m) => m switch { PrintColour.Greyscale => GreyscaleName, PrintColour.BlackLines => BlackLinesName, _ => ColourName };

    /// <summary>The luminance of a colour, 0–255 (ITU-R BT.601), rounded.</summary>
    public static int Luma(int r, int g, int b) => (int)Math.Round(0.299 * r + 0.587 * g + 0.114 * b, MidpointRounding.AwayFromZero);

    /// <summary>
    /// How far apart its components may be for a colour to count as a grey in Black lines (kept its grey, not made black):
    /// the halftone greys (#9ca3af and the project's lighter or darker ones) are a little blue, 19 apart.
    /// </summary>
    public const int GreyChroma = 24;

    static string Hex(int v, double alpha)
    {
        var s = string.Create(CultureInfo.InvariantCulture, $"#{v:x2}{v:x2}{v:x2}");
        return alpha < 1 ? HexColor.WithAlpha(s, alpha) : s;
    }

    static bool Parse(string? css, out int r, out int g, out int b, out double alpha)
    {
        alpha = 1;
        if (!HexColor.TryParseCss(css, out r, out g, out b)) return false;
        alpha = HexColor.Alpha(css);
        return true;
    }

    /// <summary>A colour as its grey (its opacity kept); anything that is not a colour as it is.</summary>
    public static string? Grey(string? css) => Parse(css, out var r, out var g, out var b, out var a) ? Hex(Luma(r, g, b), a) : css;

    /// <summary>A line's or a text's colour in the mode: Black lines makes a coloured one black, a grey one its grey.</summary>
    public static string? Line(string? css, PrintColour mode)
    {
        if (mode == PrintColour.Colour || !Parse(css, out var r, out var g, out var b, out var a)) return css;
        if (mode == PrintColour.Greyscale) return Hex(Luma(r, g, b), a);
        return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) <= GreyChroma ? Hex(Luma(r, g, b), a) : Hex(0, a);
    }

    /// <summary>A fill's colour in the mode: its grey in Greyscale and in Black lines alike.</summary>
    public static string? Fill(string? css, PrintColour mode) => mode == PrintColour.Colour ? css : Grey(css);

    /// <summary>The page in one mode.</summary>
    public static PaperPage Apply(PaperPage page, PrintColour mode, Func<string, byte[]?>? image = null) =>
        mode == PrintColour.Colour ? page : Apply(page, _ => mode, image);

    /// <summary>
    /// The page with each pen in its own mode (<paramref name="modeOf"/>: a viewport's own, else the sheet's), its pictures
    /// read through <paramref name="image"/> (a LapinImage's file by id) when they carry no bytes of their own. A page in colour
    /// throughout is returned as it is.
    /// </summary>
    public static PaperPage Apply(PaperPage page, Func<Pen, PrintColour> modeOf, Func<string, byte[]?>? image = null)
    {
        var modes = page.Pens.Select(modeOf).ToList();
        if (modes.All(m => m == PrintColour.Colour)) return page;
        var texts = new Dictionary<MText, MText>(ReferenceEqualityComparer.Instance);
        var pens = new List<Pen>(page.Pens.Count);
        for (var i = 0; i < page.Pens.Count; i++) pens.Add(Recolour(page.Pens[i], modes[i], image, texts));
        return page with { Pens = pens };
    }

    /// <summary>One pen in the mode (the pen itself in colour): a copy with its colours, texts' runs and pictures converted.</summary>
    public static Pen Recolour(Pen p, PrintColour mode, Func<string, byte[]?>? image = null, Dictionary<MText, MText>? texts = null)
    {
        if (mode == PrintColour.Colour) return p;
        texts ??= new Dictionary<MText, MText>(ReferenceEqualityComparer.Instance);
        var o = new Pen(p.Layer, Line(p.Stroke, mode), p.Width, Fill(p.Fill, mode), p.Dash) { Viewport = p.Viewport, Block = p.Block, Clip = p.Clip, Source = p.Source };
        o.Segments.AddRange(p.Segments);
        o.Loops.AddRange(p.Loops);
        o.Curves.AddRange(p.Curves);
        o.Paths.AddRange(p.Paths);
        o.Hatches.AddRange(p.Hatches);
        o.Dimensions.AddRange(p.Dimensions);
        o.Texts.AddRange(p.Texts.Select(t => t.Paragraph?.Rich == null && t.PartOf?.Rich == null ? t
            : t with { Paragraph = t.Paragraph is { } m ? Runs(m, mode, texts) : null, PartOf = t.PartOf is { } part ? Runs(part, mode, texts) : null }));
        o.Images.AddRange(p.Images.Select(img => Picture(img, mode, image)));
        return o;
    }

    /// <summary>A formatted text's runs in the mode, one copy for every line that names it (DXF finds its lines by it).</summary>
    static MText Runs(MText m, PrintColour mode, Dictionary<MText, MText> done)
    {
        if (m.Rich == null) return m;
        if (done.TryGetValue(m, out var made)) return made;
        var rich = m.Rich.Select(para => para with { Runs = [.. para.Runs.Select(r => r with { Color = Line(r.Color, mode) })] }).ToList();
        return done[m] = new MText(m.Lines, m.WidthInHeights, m.Bold, m.Italic) { Rich = rich, BaseHeight = m.BaseHeight };
    }

    // ------------------------------------------------------------ pictures

    /// <summary>The mark a greyed picture's id carries after its own (a LapinImage's id, or a slice's), with its mode's name.</summary>
    const string Mark = "#print:";

    /// <summary>A greyed picture's id: its own and the mode, so a sheet's colour view and its grey one never share one picture.</summary>
    public static string GreyId(string id, PrintColour mode) => id + Mark + NameOf(mode);

    /// <summary>A picture id's own part and the mode it was greyed in (Colour when it was not).</summary>
    public static (string Id, PrintColour Mode) OfId(string id)
    {
        var k = id.LastIndexOf(Mark, StringComparison.Ordinal);
        return k < 0 ? (id, PrintColour.Colour) : (id[..k], Parse(id[(k + Mark.Length)..]) ?? PrintColour.Colour);
    }

    /// <summary>Whether a picture is a JPEG left in colour, for the writer to grey as it draws it (the PDF, the screen).</summary>
    public static bool GreyAsDrawn(PenImage img) => OfId(img.ImageId).Mode != PrintColour.Colour && img.Data is { Length: > 3 } d && d[0] == 0xFF && d[1] == 0xD8;

    static PenImage Picture(PenImage img, PrintColour mode, Func<string, byte[]?>? image)
    {
        if (OfId(img.ImageId).Mode != PrintColour.Colour) return img;
        var bytes = img.Data ?? image?.Invoke(img.ImageId);
        var grey = bytes != null ? GreyPicture(bytes) : null;
        // A picture the engine cannot read (none, or of no format it knows) stays as it is.
        if (grey == null) return img;
        return img with { ImageId = GreyId(img.ImageId, mode), Data = grey.Value.Bytes, Mime = grey.Value.Mime };
    }

    // A sheet asks again on every change: a picture greyed once is kept, by its bytes' hash (a few, the last ones asked).
    static readonly Dictionary<string, (byte[] Bytes, string Mime)?> Greyed = [];
    static readonly Queue<string> GreyedOrder = new();
    static readonly Lock GreyedLock = new();

    /// <summary>
    /// A picture's file grey: a PNG decoded, each pixel its luminance, written back (with its alpha); a JPEG as it is, the writers
    /// grey it as they draw it; null for anything else.
    /// </summary>
    public static (byte[] Bytes, string Mime)? GreyPicture(byte[] bytes)
    {
        var key = Convert.ToHexString(SHA256.HashData(bytes));
        lock (GreyedLock) if (Greyed.TryGetValue(key, out var kept)) return kept;
        (byte[] Bytes, string Mime)? made = null;
        if (Raster.Read(bytes) is { } r)
        {
            if (r.Jpeg) made = (bytes, "image/jpeg");
            else
            {
                var n = r.W * r.H;
                var colour = r.ColorSpace == "DeviceRGB";
                var px = new byte[n * (r.Alpha != null ? 4 : 3)];
                var step = r.Alpha != null ? 4 : 3;
                for (var i = 0; i < n; i++)
                {
                    var y = (byte)(colour ? Luma(r.Data[3 * i], r.Data[3 * i + 1], r.Data[3 * i + 2]) : r.Data[i]);
                    px[step * i] = px[step * i + 1] = px[step * i + 2] = y;
                    if (r.Alpha != null) px[step * i + 3] = r.Alpha[i];
                }
                made = (r.Alpha != null ? DocPng.EncodeRgba(r.W, r.H, px) : DocPng.Encode(r.W, r.H, px), "image/png");
            }
        }
        lock (GreyedLock)
        {
            if (Greyed.TryAdd(key, made)) GreyedOrder.Enqueue(key);
            while (GreyedOrder.Count > 16) Greyed.Remove(GreyedOrder.Dequeue());
        }
        return made;
    }
}
