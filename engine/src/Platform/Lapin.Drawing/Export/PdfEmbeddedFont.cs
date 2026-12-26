using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Lapin.Drawing.Export;

/// <summary>
/// The fonts a PDF prints its texts in, embedded (decisions 1066 and 1571): a PDF that only named the standard Helvetica
/// and Times left the reader to find them, and Windows readers said the fonts were missing (report 243). Each face is cut
/// out of Liberation Sans or Serif (SIL OFL 1.1, metric-compatible with Helvetica/Arial and Times, renamed as the OFL asks;
/// built by scripts/build-pdf-fonts.py, registered in Fonts/pdf-fonts.json) and printed two ways from one font file:
/// WinAnsi's letters through a simple TrueType font (the content streams' text as before, its widths Adobe's AFM, which the
/// layout measured), and the letters WinAnsi lacks, ă Ă ș Ș ț Ț (a standard font's glyph names for them are read through
/// Unicode by most viewers: tcommaaccent is ţ) and the Greek letters drawings write (λ μ ρ…), through a Type0 font with
/// Identity-H codes (the glyph ids), its own ToUnicode for copying, and the widths the layout measured. The Type0 font also
/// prints Latin Extended-A (Polish, Czech, Hungarian, Turkish, Baltic…), the rest of Greek and Cyrillic (forum topic 209: Polish
/// letters printed as '?'), measured by the face's own advances (<see cref="ExtendedWidth"/>), Liberation's being Arial's and Times'.
/// </summary>
internal sealed class PdfEmbeddedFont
{
    /// <summary>A Romanian letter the Type0 font prints, as itself; the ones typed with a cedilla (ş ţ Ş Ţ) as the comma-below ones.</summary>
    public static char? Letter(char ch) => ch switch
    {
        'ă' or 'Ă' or 'ș' or 'Ș' or 'ț' or 'Ț' => ch,
        'ş' => 'ș', 'Ş' => 'Ș', 'ţ' => 'ț', 'Ţ' => 'Ț',
        _ => Extended.Contains(ch) ? ch : null,
    };

    /// <summary>
    /// The letters past WinAnsi, the Romanian ones and the Symbol font's Greek that every face carries (scripts/build-pdf-fonts.py
    /// cuts them all with the same letters): Latin Extended-A, Greek, Cyrillic. Measured by the face's own advance.
    /// </summary>
    internal static HashSet<char> Extended => ExtendedSet.Value;

    // Lazy: read after the class's other statics (WinAnsiHigh) are set.
    static readonly Lazy<HashSet<char>> ExtendedSet = new(ExtendedLetters);

    /// <summary>The Greek letters measured by the Symbol font's widths (<see cref="PdfWriter"/>'s; written out here, as PdfWriter's statics may be starting).</summary>
    const string SymbolGreek = "αβγδεηθλμνπρστφψωΔΣΦΩ";

    static HashSet<char> ExtendedLetters()
    {
        using var s = typeof(PdfEmbeddedFont).Assembly.GetManifestResourceStream("Lapin.Drawing.Export.Fonts.LapinSans.ttf")!;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        var f = ms.ToArray();
        // Past Latin-1 and the signs PdfWriter writes by their WinAnsi codes (its Extra); š ž Œ ƒ… were "?" too, and come here.
        return [.. Cmap(f, Tables(f)["cmap"]).Where(kv => kv.Value > 0 && kv.Key >= 0x100 && "„”“’‘–—…•€−·×".IndexOf(kv.Key) < 0
            && "ăĂșȘțȚşŞţŢ".IndexOf(kv.Key) < 0 && SymbolGreek.IndexOf(kv.Key) < 0).Select(kv => kv.Key)];
    }

    /// <summary>An extended letter's advance (1/1000 em) in the face the text prints in; null for any other letter.</summary>
    internal static int? ExtendedWidth(char ch, bool times, bool bold) =>
        Extended.Contains(ch) && Get(Face(times, bold))._advance.TryGetValue(ch, out var w) ? w : null;

    /// <summary>The four faces, by the text's font: Sans (Helvetica's metrics) or Serif (Times'), upright or bold.</summary>
    public static readonly string[] Names = ["LapinSans", "LapinSans-Bold", "LapinSerif", "LapinSerif-Bold"];

    /// <summary>The objects a face writes (<see cref="Objects"/>): its simple font, its Type0 font, the CIDFont, the descriptor, the file, the ToUnicode.</summary>
    public const int ObjectCount = 6;

    public static int Face(bool times, bool bold) => (times ? 2 : 0) + (bold ? 1 : 0);

    static readonly PdfEmbeddedFont?[] Loaded = new PdfEmbeddedFont?[4];

    public static PdfEmbeddedFont Get(int face)
    {
        lock (Loaded) return Loaded[face] ??= new PdfEmbeddedFont(face);
    }

    readonly byte[] _file;
    readonly Dictionary<char, int> _glyph = [];
    readonly Dictionary<char, int> _advance = [];
    readonly int[] _bbox = new int[4];
    readonly int _ascent, _descent, _capHeight;

    public string Name { get; }
    bool Times => Name.Contains("Serif");
    bool Bold => Name.EndsWith("-Bold");

    /// <summary>WinAnsi's codes 0x80-0x9F as Unicode (0 where WinAnsi has none).</summary>
    static readonly string WinAnsiHigh = "€\0‚ƒ„…†‡ˆ‰Š‹Œ\0Ž\0\0‘’“”•–—˜™š›œ\0žŸ";

    /// <summary>The letter a WinAnsi code prints.</summary>
    internal static char WinAnsi(int code) => code is >= 0x80 and < 0xA0 ? WinAnsiHigh[code - 0x80] : code is < 32 or 127 ? '\0' : (char)code;

    PdfEmbeddedFont(int face)
    {
        Name = Names[face];
        using (var s = typeof(PdfEmbeddedFont).Assembly.GetManifestResourceStream($"Lapin.Drawing.Export.Fonts.{Name}.ttf")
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
        foreach (var ch in "ăĂșȘțȚ".Concat(PdfWriter.GreekLetters).Concat(Extended))
            if (cmap.TryGetValue(ch, out var gid) && gid > 0) _glyph[ch] = gid;
            else throw new InvalidOperationException($"{Name} has no glyph for {ch}");
        // The extended letters' advances, from hmtx (a glyph past numberOfHMetrics takes the last one's).
        var hmtx = tables["hmtx"];
        var metrics = U16(_file, hhea + 34);
        foreach (var ch in Extended)
            _advance[ch] = Em(U16(_file, hmtx + 4 * Math.Min(_glyph[ch], metrics - 1)));
        for (var code = 32; code < 256; code++)
            if (WinAnsi(code) is var ch && ch != '\0' && !(cmap.TryGetValue(ch, out var gid) && gid > 0))
                throw new InvalidOperationException($"{Name} has no glyph for {ch}");
    }

    /// <summary>A run of Romanian and Greek letters as a hex string of their glyph ids (two bytes each, Identity-H).</summary>
    public string Encode(string run)
    {
        var b = new StringBuilder("<");
        foreach (var ch in run) b.Append(_glyph[Letter(ch) ?? ch].ToString("X4", CultureInfo.InvariantCulture));
        return b.Append('>').ToString();
    }

    /// <summary>A letter's width (1/1000 em) as the layout measured it (Lapin.Drawing.TextMeasure).</summary>
    int Width(char ch) => PdfWriter.GreekWidth(ch) is { } g ? (int)Math.Round(g * 1000)
        : _advance.TryGetValue(ch, out var a) ? a
        : Times ? Documents.TimesMetrics.Width(ch, Bold) : Documents.HelveticaMetrics.Width(ch, Bold);

    /// <summary>
    /// The face's <see cref="ObjectCount"/> objects, numbered from <paramref name="first"/>: the simple TrueType font in
    /// WinAnsi (the one a page's /F1-/F4 name), the Type0 font (/F6-/F9), its CIDFontType2, the descriptor both share, the
    /// font file and the Type0's ToUnicode. <paramref name="tag"/>: six capitals, the subset's prefix.
    /// </summary>
    public IEnumerable<byte[]> Objects(int first, string tag)
    {
        var baseFont = $"{tag}+{Name}";
        // WinAnsi's widths as the layout measured them (Adobe's AFM, Liberation's being the same); codes WinAnsi leaves empty, 0.
        var simple = string.Join(' ', Enumerable.Range(32, 224).Select(c => WinAnsi(c) is var ch && ch != '\0' ? Width(ch) : 0));
        yield return Ascii($"<< /Type /Font /Subtype /TrueType /BaseFont /{baseFont} /FirstChar 32 /LastChar 255 /Widths [{simple}] /Encoding /WinAnsiEncoding /FontDescriptor {first + 3} 0 R >>");
        var widths = string.Join(' ', _glyph.OrderBy(g => g.Value).Select(g => $"{g.Value} [{Width(g.Key)}]"));
        yield return Ascii($"<< /Type /Font /Subtype /Type0 /BaseFont /{baseFont} /Encoding /Identity-H /DescendantFonts [{first + 2} 0 R] /ToUnicode {first + 5} 0 R >>");
        yield return Ascii($"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{baseFont} /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor {first + 3} 0 R /CIDToGIDMap /Identity /DW 1000 /W [{widths}] >>");
        // Flags: nonsymbolic (32), so the simple font's WinAnsi codes find their glyphs through the font's Unicode cmap; serif (2).
        yield return Ascii($"<< /Type /FontDescriptor /FontName /{baseFont} /Flags {(Times ? 34 : 32)} /FontBBox [{string.Join(' ', _bbox)}] /ItalicAngle 0 /Ascent {_ascent} /Descent {_descent} /CapHeight {_capHeight} /StemV {(Bold ? 140 : 80)} /FontFile2 {first + 4} 0 R >>");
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
