using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Lapin.Drawing.Export;

/// <summary>
/// The Romanian letters a PDF standard font cannot print reliably (decision 1066): ă Ă ș Ș ț Ț are not in WinAnsi, and a
/// standard font's glyph names for them are read through Unicode by most viewers (Adobe's glyph list has tcommaaccent as
/// U+0163, ţ with a cedilla: poppler and pdf.js drew and copied ţ; pdf.js's and Chrome's Times have none of the six). They are
/// printed in a small embedded TrueType font cut out of Liberation Sans or Serif (SIL OFL 1.1, renamed as the OFL asks; built
/// by scripts/build-pdf-fonts.py, registered in Fonts/pdf-fonts.json), as a Type0 font with Identity-H codes (the glyph ids),
/// its own ToUnicode for copying, and the widths the layout measured (Adobe's AFM of the base letter, as Liberation's are).
/// </summary>
internal sealed class PdfRomanianFont
{
    /// <summary>A letter this font prints, as itself; the ones typed with a cedilla (ş ţ Ş Ţ) as the comma-below ones.</summary>
    public static char? Letter(char ch) => ch switch
    {
        'ă' or 'Ă' or 'ș' or 'Ș' or 'ț' or 'Ț' => ch,
        'ş' => 'ș', 'Ş' => 'Ș', 'ţ' => 'ț', 'Ţ' => 'Ț',
        _ => null,
    };

    /// <summary>The four faces, by the text's font: Sans (Helvetica's) or Serif (Times'), upright or bold.</summary>
    public static readonly string[] Names = ["LapinRoSans", "LapinRoSans-Bold", "LapinRoSerif", "LapinRoSerif-Bold"];

    public static int Face(bool times, bool bold) => (times ? 2 : 0) + (bold ? 1 : 0);

    static readonly PdfRomanianFont?[] Loaded = new PdfRomanianFont?[4];

    public static PdfRomanianFont Get(int face)
    {
        lock (Loaded) return Loaded[face] ??= new PdfRomanianFont(face);
    }

    readonly byte[] _file;
    readonly Dictionary<char, int> _glyph = [];
    readonly int[] _bbox = new int[4];
    readonly int _ascent, _descent, _capHeight;

    public string Name { get; }
    bool Times => Name.Contains("Serif");
    bool Bold => Name.EndsWith("-Bold");

    PdfRomanianFont(int face)
    {
        Name = Names[face];
        using (var s = typeof(PdfRomanianFont).Assembly.GetManifestResourceStream($"Lapin.Drawing.Export.Fonts.{Name}.ttf")
            ?? throw new InvalidOperationException($"{Name}.ttf is not embedded"))
        using (var ms = new MemoryStream()) { s.CopyTo(ms); _file = ms.ToArray(); }
        var tables = Tables(_file);
        var head = tables["head"];
        double upm = U16(_file, head + 18);
        int Em(int v) => (int)Math.Round(v * 1000 / upm);
        for (var i = 0; i < 4; i++) _bbox[i] = Em(I16(_file, head + 36 + 2 * i));
        var hhea = tables["hhea"];
        _ascent = Em(I16(_file, hhea + 4));
        _descent = Em(I16(_file, hhea + 6));
        _capHeight = tables.TryGetValue("OS/2", out var os2) && U16(_file, os2) >= 2 ? Em(I16(_file, os2 + 88)) : _ascent;
        var cmap = Cmap(_file, tables["cmap"]);
        foreach (var ch in "ăĂșȘțȚ")
            if (cmap.TryGetValue(ch, out var gid) && gid > 0) _glyph[ch] = gid;
            else throw new InvalidOperationException($"{Name} has no glyph for {ch}");
    }

    /// <summary>The run as a hex string of its glyph ids (two bytes each, Identity-H).</summary>
    public string Encode(string run)
    {
        var b = new StringBuilder("<");
        foreach (var ch in run) b.Append(_glyph[Letter(ch) ?? ch].ToString("X4", CultureInfo.InvariantCulture));
        return b.Append('>').ToString();
    }

    /// <summary>
    /// The font's objects, numbered from <paramref name="first"/>: the Type0 font (the one a page's resources name), its
    /// CIDFontType2, its descriptor, the font file and its ToUnicode.
    /// </summary>
    public IEnumerable<byte[]> Objects(int first, string tag)
    {
        var baseFont = $"{tag}+{Name}";
        // The width the layout measured each letter with (Lapin.Drawing.TextMeasure).
        var widths = string.Join(' ', _glyph.OrderBy(g => g.Value).Select(g =>
            $"{g.Value} [{(Times ? Documents.TimesMetrics.Width(g.Key, Bold) : Documents.HelveticaMetrics.Width(g.Key, Bold))}]"));
        yield return Ascii($"<< /Type /Font /Subtype /Type0 /BaseFont /{baseFont} /Encoding /Identity-H /DescendantFonts [{first + 1} 0 R] /ToUnicode {first + 4} 0 R >>");
        yield return Ascii($"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{baseFont} /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor {first + 2} 0 R /CIDToGIDMap /Identity /DW 1000 /W [{widths}] >>");
        // Flags: symbolic (4), serif (2).
        yield return Ascii($"<< /Type /FontDescriptor /FontName /{baseFont} /Flags {(Times ? 6 : 4)} /FontBBox [{string.Join(' ', _bbox)}] /ItalicAngle 0 /Ascent {_ascent} /Descent {_descent} /CapHeight {_capHeight} /StemV {(Bold ? 140 : 80)} /FontFile2 {first + 3} 0 R >>");
        var packed = Deflate(_file);
        yield return [.. Ascii($"<< /Length {packed.Length} /Length1 {_file.Length} /Filter /FlateDecode >>\nstream\n"), .. packed, .. Ascii("\nendstream")];
        var map = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n")
            .Append(_glyph.Count).Append(" beginbfchar\n");
        foreach (var (ch, gid) in _glyph.OrderBy(g => g.Value)) map.Append($"<{gid:X4}> <{(int)ch:X4}>\n");
        map.Append("endbfchar\nendcmap\nCMapName currentdict /CMap defineresource pop\nend\nend");
        var cmap = Ascii(map.ToString());
        yield return [.. Ascii($"<< /Length {cmap.Length} >>\nstream\n"), .. cmap, .. Ascii("\nendstream")];
    }

    static byte[] Ascii(string s) => Encoding.ASCII.GetBytes(s);

    static byte[] Deflate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal)) z.Write(data);
        return ms.ToArray();
    }

    static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(at));
    static int I16(byte[] b, int at) => BinaryPrimitives.ReadInt16BigEndian(b.AsSpan(at));
    static int U32(byte[] b, int at) => (int)BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(at));

    /// <summary>The font's tables by tag, each its offset.</summary>
    static Dictionary<string, int> Tables(byte[] f)
    {
        var o = new Dictionary<string, int>();
        for (int i = 0, n = U16(f, 4); i < n; i++)
        {
            var rec = 12 + 16 * i;
            o[Encoding.ASCII.GetString(f, rec, 4)] = U32(f, rec + 8);
        }
        return o;
    }

    /// <summary>The Unicode (3, 1) cmap's format 4 subtable: each letter's glyph id.</summary>
    static Dictionary<char, int> Cmap(byte[] f, int cmap)
    {
        var o = new Dictionary<char, int>();
        for (int i = 0, n = U16(f, cmap + 2); i < n; i++)
        {
            var rec = cmap + 4 + 8 * i;
            if (U16(f, rec) != 3 || U16(f, rec + 2) != 1) continue;
            var t = cmap + U32(f, rec + 4);
            if (U16(f, t) != 4) continue;
            var segs = U16(f, t + 6) / 2;
            int ends = t + 14, starts = ends + 2 * segs + 2, deltas = starts + 2 * segs, ranges = deltas + 2 * segs;
            for (var s = 0; s < segs; s++)
            {
                int end = U16(f, ends + 2 * s), start = U16(f, starts + 2 * s), delta = I16(f, deltas + 2 * s), range = U16(f, ranges + 2 * s);
                if (start == 0xFFFF) continue;
                for (var c = start; c <= end; c++)
                {
                    int gid;
                    if (range == 0) gid = (c + delta) & 0xFFFF;
                    else
                    {
                        gid = U16(f, ranges + 2 * s + range + 2 * (c - start));
                        if (gid != 0) gid = (gid + delta) & 0xFFFF;
                    }
                    o[(char)c] = gid;
                }
            }
        }
        return o;
    }
}
