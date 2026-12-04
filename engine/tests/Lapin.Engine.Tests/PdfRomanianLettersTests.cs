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
        Assert.Matches(@"/BaseFont /[A-Z]{6}\+LapinRoSans\b", raw);
        // The other letters stay in the standard Helvetica.
        Assert.Contains("/BaseFont /Helvetica /Encoding /WinAnsiEncoding", raw);
    }

    [Fact]
    public void Each_face_is_embedded_only_when_used_and_a_pdf_without_the_letters_embeds_none()
    {
        var plain = Encoding.Latin1.GetString(Sheet("sans", text: "Situatia inaltimea ÂÎâî"));
        Assert.DoesNotContain("/FontFile2", plain);
        var sans = Encoding.Latin1.GetString(Sheet("sans"));
        Assert.Single(Regex.Matches(sans, "/FontFile2"));
        Assert.DoesNotContain("LapinRoSerif", sans);
        var times = Encoding.Latin1.GetString(Sheet("times", true));
        Assert.Contains("+LapinRoSerif-Bold", times);
        Assert.DoesNotContain("+LapinRoSans", times);
    }

    [Fact]
    public void The_embedded_letters_advance_as_the_text_was_measured()
    {
        // /W gives each glyph the width the layout measured (Adobe's AFM of the base letter), so nothing moves.
        foreach (var (font, bold, face) in new[] { ("sans", false, "LapinRoSans"), ("sans", true, "LapinRoSans-Bold"), ("times", false, "LapinRoSerif"), ("times", true, "LapinRoSerif-Bold") })
        {
            var raw = Encoding.Latin1.GetString(Sheet(font, bold, "ăĂșȘțȚ"));
            var w = Regex.Match(raw, @"/W \[((?:\s*\d+ \[\d+\])+)\s*\]").Groups[1].Value;
            var widths = Regex.Matches(w, @"\[(\d+)\]").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            var expected = "ăĂșȘțȚ".Select(ch => font == "times" ? TimesMetrics.Width(ch, bold) : HelveticaMetrics.Width(ch, bold)).Order().ToList();
            Assert.Equal(expected, widths.Order().ToList());
            Assert.Matches($@"\+{Regex.Escape(face)}[ /]", raw);
        }
        Assert.Equal(TextMeasure.Width("t", 5), TextMeasure.Width("ț", 5));
    }

    [Fact]
    public void Letters_typed_with_a_cedilla_print_and_copy_as_the_comma_below_ones()
    {
        Assert.Equal("Situația ȘȚ", Text(Sheet("sans", text: "Situaţia ŞŢ")).Trim());
    }

    [Fact]
    public void Greek_and_Romanian_runs_mix_in_one_text()
    {
        // λ is the Symbol font's (its copy is the reader's business); the Romanian run after it is the embedded font's.
        var pdf = Sheet("sans", text: "λ = 0,04 țiglă");
        Assert.EndsWith(" = 0,04 țiglă", Text(pdf).Trim());
        Assert.Matches(@"BT /F5 [\d.]+ Tf [-\d. ]+ Tm \(l\) Tj /F1 [\d.]+ Tf \( = 0,04 \) Tj /F6 [\d.]+ Tf <[0-9A-F]{4}> Tj /F1 [\d.]+ Tf \(igl\) Tj /F6 [\d.]+ Tf <[0-9A-F]{4}> Tj", Streams(pdf)[0]);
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
}
