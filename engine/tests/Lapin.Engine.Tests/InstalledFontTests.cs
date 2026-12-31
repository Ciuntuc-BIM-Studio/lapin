using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing;
using Lapin.Drawing.Documents;
using Lapin.Drawing.Export;
using Lapin.Drawing.Fonts;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Platform.Cde.PdfRemarks;

namespace Lapin.Engine.Tests;

/// <summary>
/// Installed fonts in text styles (decision 1601; GitHub issue #195, in-app report #247): a style names a font by its family;
/// the engine finds it among the installed fonts, measures texts by its advances, embeds the glyphs a PDF uses (its licence
/// permitting) and names it in DXF; a font missing here, or one whose licence forbids embedding, prints in Lapin Sans with
/// Helvetica's widths, as before. The fonts here are Lapin Sans (Liberation Sans, OFL) copied into a folder of the test's own.
/// </summary>
[Collection(Fonts)]
public sealed class InstalledFontTests : IDisposable
{
    /// <summary>The tests that change which fonts the engine finds (its folders, the user's library): one at a time.</summary>
    public const string Fonts = "Fonts";

    readonly string _dir = Directory.CreateTempSubdirectory("lapin-fonts-").FullName;
    readonly byte[] _sans;
    readonly string _family;

    public InstalledFontTests()
    {
        using var s = typeof(PdfWriter).Assembly.GetManifestResourceStream("Lapin.Drawing.Export.Fonts.LapinSans.ttf")!;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        _sans = ms.ToArray();
        File.WriteAllBytes(Path.Combine(_dir, "TestSans.ttf"), _sans);
        InstalledFonts.UseDirectories([_dir]);
        _family = InstalledFonts.Faces.Single().Family;
    }

    public void Dispose()
    {
        InstalledFonts.UseDirectories(null);
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    static byte[] Sheet(string font, string text, bool bold = false, bool italic = false)
    {
        var pen = new Pen("TEXT", "#000000", 0.18, null, null);
        pen.Texts.Add(new PenText(new Vec2(20, 20), text, 5, Anchor: "start", Bold: bold, Font: font, Italic: italic));
        return PdfWriter.Write([new PaperPage(210, 297, [pen])]);
    }

    [Fact]
    public void The_fonts_folder_is_read_for_its_families_names_and_licences()
    {
        var face = InstalledFonts.Faces.Single();
        Assert.Equal("Lapin Sans", face.Family);
        Assert.True(face.Embeddable);
        Assert.False(face.Cff);
        Assert.Contains(InstalledFonts.Families(), f => f.Family == "Lapin Sans" && f.Embeddable);
        Assert.Equal("installed", InstalledFonts.Status("lapin sans"));
        Assert.Equal("missing", InstalledFonts.Status("No Such Font"));
        Assert.Equal("builtin", InstalledFonts.Status("sans"));
        // Lapin's own names never look for a font.
        Assert.Null(InstalledFonts.Resolve("sans", false, false));
    }

    [Fact]
    public void A_text_in_an_installed_font_is_measured_by_its_own_advances()
    {
        var f = InstalledFonts.Resolve(_family, false, false)!;
        const string text = "Plan parter 1:50";
        var expected = text.Sum(ch => f.Advance(f.Glyph(ch))) / 1000.0 * 2.5 / TextMeasure.CapHeight;
        Assert.Equal(expected, TextMeasure.Width(text, 2.5, _family), 9);
        // Liberation Sans is Helvetica's metric twin: the same widths as Lapin's own sans.
        Assert.Equal(TextMeasure.Width(text, 2.5, "sans"), TextMeasure.Width(text, 2.5, _family), 2);
        // A font that is not installed measures as Lapin Sans, exactly as before.
        Assert.Equal(TextMeasure.Width(text, 2.5, "sans"), TextMeasure.Width(text, 2.5, "No Such Font"));
    }

    [Fact]
    public void The_PDF_embeds_only_the_glyphs_used_and_copies_the_text_back()
    {
        const string text = "Secțiunea A-A";
        var pdf = Sheet(_family, text);
        var raw = Encoding.Latin1.GetString(pdf);
        Assert.Matches(@"/Subtype /Type0 /BaseFont /LAPOWA\+LapinSans-Regular", raw);
        Assert.Contains("/CIDToGIDMap /Identity", raw);
        Assert.Single(Regex.Matches(raw, "/FontFile2"));
        // Every letter is the installed font's: Lapin's own sans is not embedded beside it.
        Assert.DoesNotContain("/WinAnsiEncoding", raw);
        var length1 = int.Parse(Regex.Match(raw, @"/Length1 (\d+)").Groups[1].Value);
        Assert.True(length1 < _sans.Length, $"subset {length1} of {_sans.Length}");
        Assert.Equal(text, PdfPageText.Read(pdf).All.Trim());
        // The subset is a font a reader can open: the glyphs kept at their ids, the same advances.
        var file = InstalledFonts.Resolve(_family, false, false)!.Embedded([.. text.Select(ch => InstalledFonts.Resolve(_family, false, false)!.Glyph(ch))]);
        var sub = OpenTypeFont.Read(file)!;
        var full = InstalledFonts.Resolve(_family, false, false)!;
        foreach (var ch in text) Assert.Equal(full.Advance(full.Glyph(ch)), sub.Advance(sub.Glyph(ch) is var g && g > 0 ? g : full.Glyph(ch)));
    }

    [Fact]
    public void Letters_the_font_lacks_print_in_Lapin_Sans_beside_it()
    {
        // Lapin Sans' subset has no Armenian: an Ա prints as Lapin's own sans would (its '?'), measured as Helvetica's.
        var f = InstalledFonts.Resolve(_family, false, false)!;
        Assert.Equal(0, f.Glyph('Ա'));
        var raw = Encoding.Latin1.GetString(Sheet(_family, "AԱB"));
        Assert.Contains("/C0", raw);
        Assert.Contains("/WinAnsiEncoding", raw);
    }

    [Fact]
    public void A_font_whose_licence_forbids_embedding_prints_in_Lapin_Sans()
    {
        // fsType 2: restricted licence embedding.
        var restricted = (byte[])_sans.Clone();
        var os2 = Table(restricted, "OS/2");
        BinaryPrimitives.WriteUInt16BigEndian(restricted.AsSpan(os2 + 8), 2);
        var other = Directory.CreateTempSubdirectory("lapin-fonts-r-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(other, "Restricted.ttf"), restricted);
            InstalledFonts.UseDirectories([other]);
            Assert.False(InstalledFonts.Faces.Single().Embeddable);
            Assert.Equal("restricted", InstalledFonts.Status(_family));
            Assert.Null(InstalledFonts.Resolve(_family, false, false));
            var raw = Encoding.Latin1.GetString(Sheet(_family, "Plan"));
            Assert.DoesNotContain("/C0", raw);
            Assert.Matches(@"/BaseFont /[A-Z]{6}\+LapinSans /FirstChar", raw);
            // The screen is told the font it prints in.
            Assert.Equal("sans", (string?)new PenText(new Vec2(0, 0), "Plan", 2.5, Font: _family).ToJson()["font"]);
        }
        finally { Directory.Delete(other, true); }
    }

    [Fact]
    public void A_missing_font_prints_as_before_and_the_screen_gets_sans()
    {
        Assert.Equal(Encoding.Latin1.GetString(Sheet("sans", "Plan parter")), Encoding.Latin1.GetString(Sheet("No Such Font", "Plan parter")));
        Assert.Equal("sans", (string?)new PenText(new Vec2(0, 0), "x", 2.5, Font: "No Such Font").ToJson()["font"]);
        Assert.Equal(_family, (string?)new PenText(new Vec2(0, 0), "x", 2.5, Font: _family).ToJson()["font"]);
    }

    [Fact]
    public void Italic_slants_only_an_upright_face()
    {
        // The only face is upright: italic is it slanted 12°, as Lapin's own fonts are.
        var raw = Streams(Sheet(_family, "Plan", italic: true));
        Assert.Contains(raw, s => s.Contains("0.213 1 ") || s.Contains(" 0.213 1"));
    }

    [Fact]
    public void DXF_names_the_font_in_a_text_style_of_its_own()
    {
        var pen = new Pen("TEXT", "#000000", 0.18, null, null);
        pen.Texts.Add(new PenText(new Vec2(20, 20), "Plan", 5, Anchor: "start", Font: _family));
        pen.Texts.Add(new PenText(new Vec2(20, 40), "Parter", 5, Anchor: "start"));
        var dxf = Encoding.Latin1.GetString(DxfWriter.Page(new PaperPage(210, 297, [pen]), "test"));
        Assert.Contains("AcDbTextStyleTableRecord\n  2\nLapin Sans\n", dxf);
        Assert.Contains("  3\nTestSans.ttf\n", dxf);
        Assert.Contains("1001\nACAD\n1000\nLapin Sans\n", dxf);
        Assert.Contains("STYLE\n  5\n5\n330\n0\n100\nAcDbSymbolTable\n 70\n2\n", dxf);
        Assert.Contains("  1\nPlan\n 50\n0\n  7\nLapin Sans\n", dxf);
        Assert.Contains("  1\nParter\n 50\n0\n  7\nStandard\n", dxf);
        // Lapin's own fonts only: the skeleton's one style, as always.
        var plain = new Pen("TEXT", "#000000", 0.18, null, null);
        plain.Texts.Add(new PenText(new Vec2(20, 20), "Plan", 5));
        Assert.Contains("AcDbSymbolTable\n 70\n1\n  0\nSTYLE", Encoding.Latin1.GetString(DxfWriter.Page(new PaperPage(210, 297, [plain]), "test")));
    }

    [Fact]
    public void A_text_style_keeps_any_font_name_and_Lapins_three_by_default()
    {
        var book = Standards.Read(JsonNode.Parse("""{"textStyles":[{"id":"a","name":"A","height":2.5,"font":"  Lapin Sans "},{"id":"b","name":"B","height":2.5,"font":""},{"id":"c","name":"C","height":2.5,"font":"mono"}]}"""));
        Assert.Equal("Lapin Sans", Standards.TextOf(book, "a").Font);
        Assert.Equal(Standards.DefaultText.Font, Standards.TextOf(book, "b").Font);
        Assert.Equal("mono", Standards.TextOf(book, "c").Font);
        Assert.Equal("x", Standards.FontOf(JsonValue.Create(new string('F', Standards.MaxFontName + 1)), "x"));
    }

    static int Table(byte[] f, string tag)
    {
        for (int i = 0, n = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(4)); i < n; i++)
            if (Encoding.ASCII.GetString(f, 12 + 16 * i, 4) == tag) return (int)BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(12 + 16 * i + 8));
        throw new KeyNotFoundException(tag);
    }

    static List<string> Streams(byte[] pdf)
    {
        var raw = Encoding.Latin1.GetString(pdf);
        var list = new List<string>();
        foreach (Match m in Regex.Matches(raw, @"/Length (\d+) /Filter /FlateDecode >>\nstream\n"))
        {
            using var z = new System.IO.Compression.ZLibStream(new MemoryStream(pdf, m.Index + m.Length, int.Parse(m.Groups[1].Value)), System.IO.Compression.CompressionMode.Decompress);
            list.Add(new StreamReader(z, Encoding.Latin1).ReadToEnd());
        }
        return list;
    }
}
