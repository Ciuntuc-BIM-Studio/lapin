using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Lapin.Drawing;
using Lapin.Drawing.Documents;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Platform.Cde.PdfRemarks;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Romanian letters in a PDF (decision 1066): ă Ă ș Ș ț Ț are not in WinAnsi, and a standard font's glyph names for them
/// are read through Unicode by most viewers, so tcommaaccent (U+0163 in Adobe's glyph list) printed and copied as ţ, and the
/// standard Times of pdf.js and Chrome had none of them. They are drawn by an embedded font and copied through its ToUnicode.
/// </summary>
public class PdfRomanianLettersTests
{
    const string Phrase = "Situația înălțimea ȘȚĂÂÎ";

    static FilledDocument Doc(string? pdfFont, bool bold = false) =>
        new("Test", DocPage.A4 with { Header = [], Footer = [], Style = new DocStyle(PdfFont: pdfFont) }, [new DocParagraph([new DocRun(Phrase, bold)])], new DocMeta());

    static byte[] Sheet(string font, bool bold = false, string text = Phrase)
    {
        var pen = new Pen("TEXT", "#000000", 0.18, null, null);
        pen.Texts.Add(new PenText(new Vec2(20, 20), text, 5, Anchor: "start", Bold: bold, Font: font));
        return PdfWriter.Write([new PaperPage(210, 297, [pen])]);
    }

    static string Text(byte[] pdf) => PdfPageText.Read(pdf).All;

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

    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData("times", false)]
    [InlineData("times", true)]
    public void A_document_copies_its_Romanian_letters_back_exactly(string? pdfFont, bool bold)
    {
        var text = Text(DocumentPdf.Write(Doc(pdfFont, bold)));
        Assert.Contains(Phrase, text);
        Assert.DoesNotContain("ţ", text);
        Assert.DoesNotContain("Ţ", text);
    }

    [Theory]
    [InlineData("sans", false)]
    [InlineData("sans", true)]
    [InlineData("times", false)]
    [InlineData("times", true)]
    public void A_sheet_copies_its_Romanian_letters_back_exactly(string font, bool bold) =>
        Assert.Equal(Phrase, Text(Sheet(font, bold)).Trim());

    [Fact]
    public void The_letters_are_drawn_by_an_embedded_font_not_by_glyph_names_of_the_standard_fonts()
    {
        var raw = Encoding.Latin1.GetString(Sheet("sans"));
        Assert.DoesNotContain("commaaccent", raw);
        Assert.DoesNotContain("/Differences", raw);
        Assert.Contains("/Subtype /CIDFontType2", raw);
        Assert.Contains("/FontFile2", raw);
        Assert.Contains("/ToUnicode", raw);
        Assert.Matches(@"/Subtype /Type0 /BaseFont /[A-Z]{6}\+LapinSans\b", raw);
        // The other letters are the same embedded font's, in WinAnsi (decision 1571): no standard font is named.
        Assert.Matches(@"/Subtype /TrueType /BaseFont /[A-Z]{6}\+LapinSans /FirstChar 32 /LastChar 255 /Widths \[[\d ]+\] /Encoding /WinAnsiEncoding", raw);
        Assert.DoesNotContain("/Helvetica", raw);
    }

    [Fact]
    public void Each_face_is_embedded_once_and_only_when_used()
    {
        // One font file a face, shared by its WinAnsi and its Type0 font, with or without the letters WinAnsi lacks.
        var plain = Encoding.Latin1.GetString(Sheet("sans", text: "Situatia inaltimea ÂÎâî"));
        Assert.Single(Regex.Matches(plain, "/FontFile2"));
        var sans = Encoding.Latin1.GetString(Sheet("sans"));
        Assert.Single(Regex.Matches(sans, "/FontFile2"));
        Assert.DoesNotContain("LapinSerif", sans);
        var times = Encoding.Latin1.GetString(Sheet("times", true));
        Assert.Contains("+LapinSerif-Bold", times);
        Assert.DoesNotContain("+LapinSans", times);
        // A page with no text names no font.
        var empty = Encoding.Latin1.GetString(PdfWriter.Write([new PaperPage(210, 297, [new Pen("LINE", "#000000", 0.18, null, null)])]));
        Assert.DoesNotContain("/Font", empty);
    }

    [Fact]
    public void The_embedded_letters_advance_as_the_text_was_measured()
    {
        // /W gives each glyph the width the layout measured (Adobe's AFM of the base letter), so nothing moves.
        foreach (var (font, bold, face) in new[] { ("sans", false, "LapinSans"), ("sans", true, "LapinSans-Bold"), ("times", false, "LapinSerif"), ("times", true, "LapinSerif-Bold") })
        {
            var raw = Encoding.Latin1.GetString(Sheet(font, bold, "ăĂșȘțȚ"));
            var w = Regex.Match(raw, @"/W \[((?:\s*\d+ \[\d+\])+)\s*\]").Groups[1].Value;
            var widths = Regex.Matches(w, @"\[(\d+)\]").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            var expected = "ăĂșȘțȚ".Select(ch => font == "times" ? TimesMetrics.Width(ch, bold) : HelveticaMetrics.Width(ch, bold)).Order().ToList();
            // The face's Greek letters follow them in /W (decision 1571), at the Symbol widths the layout measures them by.
            foreach (var e in expected) Assert.True(widths.Remove(e), $"{face}: {e}");
            Assert.Equal(21 + PdfEmbeddedFont.Extended.Count, widths.Count);
            Assert.Matches($@"\+{Regex.Escape(face)}[ /]", raw);
        }
        Assert.Equal(TextMeasure.Width("t", 5), TextMeasure.Width("ț", 5));
    }

    [Theory]
    [InlineData("sans", false)]
    [InlineData("sans", true)]
    [InlineData("times", false)]
    [InlineData("times", true)]
    public void A_sheet_names_no_font_the_reader_must_have(string font, bool bold)
    {
        // Report 243: Windows readers said the standard Helvetica of a sheet's PDF was missing. Every font a page names is
        // embedded (a FontDescriptor with a FontFile2), WinAnsi's letters advance as measured, and the text copies back.
        var text = "Plan parter 1:50 — €, ½ «Ø» ĂăȘș μ";
        var pdf = Sheet(font, bold, text);
        var raw = Encoding.Latin1.GetString(pdf);
        foreach (var standard in new[] { "/Helvetica", "/Times-", "/Symbol", "/Courier", "/Subtype /Type1" }) Assert.DoesNotContain(standard, raw);
        var fonts = Regex.Matches(raw, @"<< /Type /Font /Subtype /(TrueType|Type0|CIDFontType2) ").Count;
        Assert.Equal(3, fonts);
        Assert.Single(Regex.Matches(raw, "/Type /FontDescriptor "));
        Assert.Matches(@"/FontDescriptor (\d+) 0 R", raw);
        foreach (Match m in Regex.Matches(raw, @"/FontDescriptor (\d+) 0 R"))
            Assert.Matches($@"\n{m.Groups[1].Value} 0 obj\n<< /Type /FontDescriptor .*/FontFile2 \d+ 0 R >>", raw);
        var widths = Regex.Match(raw, @"/FirstChar 32 /LastChar 255 /Widths \[([\d ]+)\]").Groups[1].Value.Split(' ').Select(int.Parse).ToList();
        Assert.Equal(224, widths.Count);
        foreach (var ch in "Plan 1:50é½Ø")
            Assert.Equal(font == "times" ? TimesMetrics.Width(ch, bold) : HelveticaMetrics.Width(ch, bold), widths[ch - 32]);
        Assert.Equal(font == "times" ? TimesMetrics.Width('—', bold) : HelveticaMetrics.Width('—', bold), widths[0x97 - 32]);
        Assert.Equal(text, Text(pdf).Trim());
    }

    [Fact]
    public void Letters_typed_with_a_cedilla_print_and_copy_as_the_comma_below_ones()
    {
        Assert.Equal("Situația ȘȚ", Text(Sheet("sans", text: "Situaţia ŞŢ")).Trim());
    }

    [Fact]
    public void Greek_and_Romanian_runs_mix_in_one_text()
    {
        // λ and the Romanian letters are the embedded Type0 font's, by glyph id, and copy back as themselves (decision 1571).
        var pdf = Sheet("sans", text: "λ = 0,04 țiglă");
        Assert.Equal("λ = 0,04 țiglă", Text(pdf).Trim());
        Assert.Matches(@"BT /F6 [\d.]+ Tf [-\d. ]+ Tm <[0-9A-F]{4}> Tj /F1 [\d.]+ Tf \( = 0,04 \) Tj /F6 [\d.]+ Tf <[0-9A-F]{4}> Tj /F1 [\d.]+ Tf \(igl\) Tj /F6 [\d.]+ Tf <[0-9A-F]{4}> Tj", Streams(pdf)[0]);
    }

    [Fact]
    public void Poppler_lists_every_font_as_embedded_when_it_is_installed()
    {
        // pdffonts' "emb" column (report 243): a font not embedded is one the reader has to find on its machine.
        var tool = new[] { "/opt/homebrew/bin/pdffonts", "/usr/local/bin/pdffonts", "/usr/bin/pdffonts" }.FirstOrDefault(File.Exists);
        if (tool == null) return;
        foreach (var font in new[] { "sans", "times" })
        {
            var path = Path.Combine(Path.GetTempPath(), $"lapin-fonts-{Guid.NewGuid():N}.pdf");
            File.WriteAllBytes(path, Sheet(font, text: "Plan parter — λ " + Phrase));
            try
            {
                var p = Process.Start(new ProcessStartInfo(tool, [path]) { RedirectStandardOutput = true, RedirectStandardError = true })!;
                var rows = p.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(2).ToList();
                p.WaitForExit();
                Assert.Equal(0, p.ExitCode);
                Assert.Equal(2, rows.Count);
                // name, type, encoding, emb, sub, uni, object id: the subset tag and "yes" embedded.
                Assert.All(rows, r => Assert.Matches(@"^[A-Z]{6}\+Lapin(Sans|Serif)\s+(TrueType|CID TrueType)\s+\S+\s+yes\s+yes", r));
            }
            finally { File.Delete(path); }
        }
    }

    [Fact]
    public void Poppler_copies_the_letters_back_exactly_when_it_is_installed()
    {
        var tool = new[] { "/opt/homebrew/bin/pdftotext", "/usr/local/bin/pdftotext", "/usr/bin/pdftotext" }.FirstOrDefault(File.Exists);
        if (tool == null) return;   // not on this machine: the reader above is the check
        foreach (var font in new[] { "sans", "times" })
        {
            var path = Path.Combine(Path.GetTempPath(), $"lapin-ro-{Guid.NewGuid():N}.pdf");
            File.WriteAllBytes(path, Sheet(font));
            try
            {
                var p = Process.Start(new ProcessStartInfo(tool, ["-enc", "UTF-8", path, "-"]) { RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 })!;
                var o = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Assert.Equal(Phrase, o.Trim());
            }
            finally { File.Delete(path); }
        }
    }

    /// <summary>Forum topic 209: Polish (Latin Extended-A), Greek and Cyrillic letters printed as '?'; now by the embedded face, copied back exactly.</summary>
    [Theory]
    [InlineData("sans", false)]
    [InlineData("sans", true)]
    [InlineData("times", false)]
    [InlineData("times", true)]
    public void A_sheet_prints_Polish_Czech_Greek_and_Cyrillic_letters(string font, bool bold)
    {
        const string text = "Zażółć gęślą jaźń ĄĘŁŃŚŹŻ Příliš žluťoučký ŐőŰű Ğğİı Ωμέγα Ηλεκτρισμός Сечение ЖЁЇЄҐ";
        Assert.All(text.Where(ch => ch != ' '), ch => Assert.True(PdfWriter.CanEncode(ch), $"{ch}"));
        Assert.Equal(text, Text(Sheet(font, bold, text)).Trim());
        // Measured by the face's own advances (Liberation's, Arial's and Times' twins): never the zero of a letter it lacked.
        Assert.All("łŁśŚżŻęĘЖжω", ch => Assert.True(TextMeasure.Width(ch.ToString(), 5, font, bold) > 0.5, $"{ch}"));
    }
}
