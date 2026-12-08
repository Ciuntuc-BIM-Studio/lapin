using System.Globalization;
using System.IO.Compression;
using System.Text;
using Lapin.Drawing.Fonts;

namespace Lapin.Drawing.Export;

/// <summary>
/// The installed fonts a PDF's texts are written in (decision 1601), each embedded once as a Type0 font with Identity-H codes
/// (its glyph ids): only the glyphs the document uses when the font's licence allows a subset (TrueType outlines), else the
/// face whole (a CFF face as an OpenType FontFile3); its widths the font's own advances, which the layout measured
/// (<see cref="TextMeasure"/>), and a ToUnicode for copying and searching.
/// </summary>
internal sealed class PdfOwnFonts
{
    /// <summary>The objects a font writes: its Type0 font, the CIDFont, the descriptor, the file, the ToUnicode.</summary>
    public const int ObjectCount = 5;

    readonly Dictionary<OpenTypeFont, int> _index = new(ReferenceEqualityComparer.Instance);
    public readonly List<(OpenTypeFont Font, SortedDictionary<int, char> Glyphs)> Used = [];

    public bool Any => Used.Count > 0;

    /// <summary>Whether any font is embedded whole as OpenType (a FontFile3 of subtype OpenType needs PDF 1.6).</summary>
    public bool NeedsPdf16 => Used.Any(u => u.Font.Cff);

    /// <summary>A run of letters the font draws, as its resource's name and a hex string of their glyph ids; the glyphs noted.</summary>
    public (string Resource, string Hex) Encode(OpenTypeFont font, string run)
    {
        if (!_index.TryGetValue(font, out var k))
        {
            k = Used.Count;
            _index[font] = k;
            Used.Add((font, []));
        }
        var glyphs = Used[k].Glyphs;
        var b = new StringBuilder("<");
        foreach (var ch in run)
        {
            var g = font.Glyph(ch);
            glyphs.TryAdd(g, ch);
            b.Append(g.ToString("X4", CultureInfo.InvariantCulture));
        }
        return ($"C{k}", b.Append('>').ToString());
    }

    /// <summary>The page resources' font entries, the first font's objects numbered from <paramref name="first"/>.</summary>
    public string Resources(int first) => string.Concat(Used.Select((_, k) => $" /C{k} {first + ObjectCount * k} 0 R"));

    /// <summary>Every font's <see cref="ObjectCount"/> objects in turn, numbered from <paramref name="first"/>.</summary>
    public IEnumerable<byte[]> Objects(int first)
    {
        for (var k = 0; k < Used.Count; k++)
            foreach (var o in Objects(Used[k].Font, Used[k].Glyphs, first + ObjectCount * k, "LAPOW" + (char)('A' + k % 26)))
                yield return o;
    }

    static IEnumerable<byte[]> Objects(OpenTypeFont font, SortedDictionary<int, char> glyphs, int first, string tag)
    {
        var name = new string([.. (font.Face.Family + "-" + font.Face.Style).Where(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-')]);
        if (name.Length == 0) name = "Font";
        var baseFont = $"{tag}+{name}";
        var cff = font.Cff;
        yield return Ascii($"<< /Type /Font /Subtype /Type0 /BaseFont /{baseFont} /Encoding /Identity-H /DescendantFonts [{first + 1} 0 R] /ToUnicode {first + 4} 0 R >>");
        var widths = string.Join(' ', glyphs.Keys.Select(g => $"{g} [{font.Advance(g)}]"));
        yield return Ascii($"<< /Type /Font /Subtype /{(cff ? "CIDFontType0" : "CIDFontType2")} /BaseFont /{baseFont} /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor {first + 2} 0 R{(cff ? "" : " /CIDToGIDMap /Identity")} /DW 1000 /W [{widths}] >>");
        // Flags: nonsymbolic (32), italic (64).
        var flags = 32 | (font.Face.Italic ? 64 : 0);
        yield return Ascii($"<< /Type /FontDescriptor /FontName /{baseFont} /Flags {flags} /FontBBox [{string.Join(' ', font.BBox)}] /ItalicAngle {font.ItalicAngle.ToString("0.###", CultureInfo.InvariantCulture)} /Ascent {font.Ascent} /Descent {font.Descent} /CapHeight {font.CapHeight} /StemV {(font.Face.Weight >= 600 ? 140 : 80)} /{(cff ? "FontFile3" : "FontFile2")} {first + 3} 0 R >>");
        var file = font.Embedded(glyphs.Keys);
        var packed = Deflate(file);
        var dict = cff ? $"<< /Subtype /OpenType /Length {packed.Length} /Filter /FlateDecode >>" : $"<< /Length {packed.Length} /Length1 {file.Length} /Filter /FlateDecode >>";
        yield return [.. Ascii(dict + "\nstream\n"), .. packed, .. Ascii("\nendstream")];
        var map = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
        // At most 100 entries a block, as the CMap format asks.
        foreach (var chunk in glyphs.Chunk(100))
        {
            map.Append(chunk.Length).Append(" beginbfchar\n");
            foreach (var (g, ch) in chunk) map.Append($"<{g:X4}> <{(int)ch:X4}>\n");
            map.Append("endbfchar\n");
        }
        map.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend");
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
}
