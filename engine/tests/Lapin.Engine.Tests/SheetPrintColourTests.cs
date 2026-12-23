using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Documents;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A sheet's print colours (forum topic 611, Jason: "I have views with line details that have color. How do I bring those views
/// onto a sheet and make it greyscale on the sheet"; decisions 4360–4369), as Revit's print setting: Colour (as drawn, the page
/// untouched), Greyscale (every colour its grey by luminance, ITU-R BT.601: pure red #4c4c4c) and Black lines (coloured lines and
/// texts black, fills grey, greys kept grey, white white). Chosen on the sheet (the screen shows it, so what is seen prints), on a
/// view placed on it, as the project's default, and by an export over all of them; one undo step each.
/// </summary>
public class SheetPrintColourTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => new(x, y);

    sealed record Scene(Fixture F, string Sheet, string Detail, string View3d, string DetailVp, string View3dVp);

    /// <summary>
    /// A drafting view with a red line, a blue solid hatch and a green text, and a 3D view in its materials' colours, both on an A3 sheet.
    /// </summary>
    static Scene Make()
    {
        var f = F();
        var type = f.Type("Brick 25", ("Brick", 0.25, true));
        f.Wall(0, 0, 8, 0, type);
        f.Wall(8, 0, 8, 6, type);
        var brick = Materials.Find(f.Model, "Brick")!.Id;
        f.Run("material.update", new JsonObject { ["id"] = brick, ["color"] = "#b5502f" });
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting" })!["id"]!;
        f.Run("drafting.draw", new JsonObject { ["viewId"] = detail, ["color"] = "#ff0000", ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(2, 0) } });
        f.Run("drafting.hatch", new JsonObject { ["viewId"] = detail, ["pts"] = new JsonArray(J(0, 0.5), J(1, 0.5), J(1, 1.5), J(0, 1.5)), ["pattern"] = "SOLID", ["color"] = "#0000ff" });
        // A formatted text in green: its run's colour, which DXF's MTEXT carries too.
        var rich = new JsonArray(new JsonObject { ["runs"] = new JsonArray(new JsonObject { ["t"] = "Detail A", ["color"] = "#00ff00" }) });
        f.Run("drafting.addText", new JsonObject { ["viewId"] = detail, ["at"] = J(0, 2), ["text"] = "Detail A", ["rich"] = rich });
        var cam = new JsonObject { ["azimuth"] = Math.PI / 4, ["pitch"] = -0.5, ["distance"] = 30, ["target"] = new JsonArray(4, 3, 1.5), ["ortho"] = true };
        var v3 = (string)f.Run("view.create", new JsonObject { ["kind"] = "3d", ["camera"] = cam, ["surfaces"] = "colours" })!["id"]!;
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Details", ["paper"] = "A3" })!["id"]!;
        var dvp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = detail, ["x"] = 80, ["y"] = 80 })!["viewportId"]!;
        var tvp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = v3, ["x"] = 260, ["y"] = 120 })!["viewportId"]!;
        return new(f, sheet, detail, v3, dvp, tvp);
    }

    static PaperPage Page(Scene s, PrintColour? colour = null) => Sheets.Compose(s.F.Session.Reader, s.F.Model.Get(s.Sheet)!, colour: colour);

    static bool IsGrey(string? css) => css == null || !HexColor.TryParseCss(css, out var r, out var g, out var b) || (r == g && g == b);

    static IEnumerable<string> Colours(IEnumerable<Pen> pens) => pens.SelectMany(p => new[] { p.Stroke, p.Fill }).OfType<string>();

    [Fact]
    public void The_greys_are_ITU_R_BT_601_luminance_and_converting_twice_changes_nothing()
    {
        Assert.Equal("#4c4c4c", PrintColours.Grey("#ff0000"));   // 0.299 × 255 = 76.2
        Assert.Equal("#969696", PrintColours.Grey("#00ff00"));   // 0.587 × 255 = 149.7
        Assert.Equal("#1d1d1d", PrintColours.Grey("#0000ff"));   // 0.114 × 255 = 29.1
        Assert.Equal("#ffffff", PrintColours.Grey("#fff"));
        Assert.Equal("#4c4c4c80", PrintColours.Grey("#ff000080"));   // its opacity kept
        Assert.Equal("none", PrintColours.Grey("none"));
        // Black lines: a coloured line black, a grey one (the halftone's, a line drawn grey) its grey, white white; fills grey.
        Assert.Equal("#000000", PrintColours.Line("#ff0000", PrintColour.BlackLines));
        Assert.Equal("#000000", PrintColours.Line("#ffee99", PrintColour.BlackLines));
        Assert.Equal("#a2a2a2", PrintColours.Line(Links.Halftone, PrintColour.BlackLines));
        Assert.Equal("#ffffff", PrintColours.Line("#ffffff", PrintColour.BlackLines));
        Assert.Equal("#1d1d1d", PrintColours.Fill("#0000ff", PrintColour.BlackLines));
        Assert.Equal("#ff0000", PrintColours.Line("#ff0000", PrintColour.Colour));
        foreach (var c in new[] { "#ff0000", "#12ab34", "#9ca3af", "#ffffff", "#000000" })
            foreach (var m in new[] { PrintColour.Greyscale, PrintColour.BlackLines })
            {
                var once = PrintColours.Line(c, m);
                Assert.Equal(once, PrintColours.Line(once, m));
            }
    }

    [Fact]
    public void In_colour_the_sheet_is_composed_and_written_exactly_as_before()
    {
        var s = Make();
        var q = s.F.Session.Reader;
        var sheet = s.F.Model.Get(s.Sheet)!;
        Assert.Equal(PrintColour.Colour, Sheets.ColourOf(s.F.Model, sheet));
        var page = Page(s);
        // The colours are there: the red line, the blue fill, the green text and the brick's faces.
        Assert.Contains(page.Pens, p => p.Stroke == "#ff0000" && p.Segments.Count > 0);
        Assert.Contains(page.Pens, p => p.Fill == "#0000ff");
        Assert.Contains(page.Pens, p => p.Stroke == "#00ff00" && p.Texts.Count > 0);
        Assert.Contains(page.Pens, p => p.Viewport == s.View3dVp && p.Layer == View3dDrawings.ColourLayer && !IsGrey(p.Fill));
        // Untouched: the page itself in colour, and the PDF and DXF byte for byte with Colour set on the sheet or asked for.
        Assert.Same(page, PrintColours.Apply(page, PrintColour.Colour));
        var pdf = Sheets.Pdf(q, [sheet]);
        var dxf = Sheets.Dxf(q, sheet);
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "colour" });
        Assert.Equal(Strip(pdf), Strip(Sheets.Pdf(s.F.Session.Reader, [s.F.Model.Get(s.Sheet)!])));
        Assert.Equal(Strip(pdf), Strip(Sheets.Pdf(q, [sheet], colour: PrintColour.Colour)));
        Assert.Equal(Strip(dxf), Strip(Sheets.Dxf(s.F.Session.Reader, s.F.Model.Get(s.Sheet)!)));
    }

    /// <summary>A file without what changes from one second to the next (the PDF's and DXF's dates).</summary>
    static string Strip(byte[] b) => System.Text.RegularExpressions.Regex.Replace(Encoding.Latin1.GetString(b), @"D:\d{14}|\d{4}-\d\d-\d\d[T ]\d\d:\d\d(:\d\d)?|\b2\d{3}\.\d+", "");

    [Fact]
    public void Greyscale_turns_every_colour_of_the_sheet_to_its_grey_lines_fills_texts_and_the_3D_view()
    {
        var s = Make();
        var colour = Page(s);
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "greyscale" });
        var grey = Page(s);
        Assert.Equal(colour.Pens.Count, grey.Pens.Count);
        Assert.All(Colours(grey.Pens), c => Assert.True(IsGrey(c), c));
        // Each pen its own grey, in the same place.
        for (var i = 0; i < colour.Pens.Count; i++)
        {
            Assert.Equal(PrintColours.Grey(colour.Pens[i].Stroke), grey.Pens[i].Stroke);
            Assert.Equal(PrintColours.Grey(colour.Pens[i].Fill), grey.Pens[i].Fill);
            Assert.Equal(colour.Pens[i].Segments.Count, grey.Pens[i].Segments.Count);
            Assert.Equal(colour.Pens[i].Texts.Count, grey.Pens[i].Texts.Count);
        }
        Assert.Contains(grey.Pens, p => p.Stroke == "#4c4c4c" && p.Segments.Count > 0);
        Assert.Contains(grey.Pens, p => p.Fill == "#1d1d1d");
        Assert.Contains(grey.Pens, p => p.Stroke == "#969696" && p.Texts.Count > 0);
        // The screen shows it so (the sheet's drawing, and the mode it says), and its PDF writes no colour: every rg and RG grey.
        var drawing = (JsonObject)s.F.Session.Query("sheet.drawing", new JsonObject { ["id"] = s.Sheet })!;
        Assert.Equal("greyscale", (string?)drawing["colorMode"]);
        Assert.Contains("#4c4c4c", drawing.ToJsonString());
        Assert.DoesNotContain("#ff0000", drawing.ToJsonString());
        var pdf = Encoding.Latin1.GetString(DraftingViewTestsPdf(Sheets.Pdf(s.F.Session.Reader, [s.F.Model.Get(s.Sheet)!])));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(pdf, @"([\d.]+) ([\d.]+) ([\d.]+) (rg|RG)"))
            Assert.True(m.Groups[1].Value == m.Groups[2].Value && m.Groups[2].Value == m.Groups[3].Value, m.Value);
    }

    [Fact]
    public void Black_lines_makes_coloured_lines_and_texts_black_and_fills_grey()
    {
        var s = Make();
        var colour = Page(s);
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "blackLines" });
        var black = Page(s);
        Assert.DoesNotContain(black.Pens, p => p.Stroke == "#ff0000" || p.Stroke == "#00ff00");
        for (var i = 0; i < colour.Pens.Count; i++)
        {
            var (c, b) = (colour.Pens[i], black.Pens[i]);
            if (c.Stroke == "#ff0000" || c.Stroke == "#00ff00") Assert.Equal("#000000", b.Stroke);
            // A fill is grey, never black: the blue hatch #1d1d1d, the brick's faces their own greys.
            if (c.Fill != null) Assert.Equal(PrintColours.Grey(c.Fill), b.Fill);
        }
        Assert.Contains(black.Pens, p => p.Fill == "#1d1d1d");
        Assert.Contains(black.Pens, p => p.Viewport == s.View3dVp && p.Layer == View3dDrawings.ColourLayer && p.Fill != "#000000");
        Assert.All(Colours(black.Pens), c => Assert.True(IsGrey(c), c));
    }

    [Fact]
    public void An_export_s_choice_wins_over_the_sheet_s_and_a_placed_view_may_keep_its_own()
    {
        var s = Make();
        var q = () => s.F.Session.Reader;
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "greyscale" });
        // An export asking for colour prints the colours of a grey sheet; one asking for black lines, black lines.
        Assert.Contains(Page(s, PrintColour.Colour).Pens, p => p.Stroke == "#ff0000");
        Assert.Contains(Page(s, PrintColour.BlackLines).Pens, p => p.Stroke == "#000000" && p.Viewport == s.DetailVp && p.Segments.Count > 0);
        var files = PublishSets.Files(q(), [s.F.Model.Get(s.Sheet)!], [], PublishSets.Formats.Of(new JsonObject { ["pdf"] = true, ["dxf"] = true, ["colorMode"] = "colour" }), "Set");
        Assert.Equal(Strip(Sheets.Pdf(q(), [s.F.Model.Get(s.Sheet)!], colour: PrintColour.Colour)), Strip(files.Single(o => o.Name.EndsWith(".pdf")).Bytes));
        // DXF: the blue fill's true colour (0x0000ff) in colour, its grey's (0x1d1d1d) in greyscale.
        static bool HasTrue(byte[] dxf, int rgb) => System.Text.RegularExpressions.Regex.IsMatch(Encoding.Latin1.GetString(dxf), $@"\n\s*420\r?\n\s*{rgb}\r?\n");
        Assert.True(HasTrue(files.Single(o => o.Name.EndsWith(".dxf")).Bytes, 0x0000ff));
        var greyDxf = Sheets.Dxf(q(), s.F.Model.Get(s.Sheet)!);
        Assert.False(HasTrue(greyDxf, 0x0000ff));
        Assert.True(HasTrue(greyDxf, 0x1d1d1d));
        // "As each sheet": no choice in the formats, and "" reads as none.
        Assert.Null(PublishSets.Formats.Of(new JsonObject { ["pdf"] = true, ["colorMode"] = "" }).Colour);
        Assert.Throws<CommandException>(() => PublishSets.Formats.Of(new JsonObject { ["colorMode"] = "sepia" }));

        // The 3D view kept in colour on the grey sheet; the detail beside it grey.
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["viewportId"] = s.View3dVp, ["colorMode"] = "colour" });
        var page = Page(s);
        Assert.Contains(page.Pens, p => p.Viewport == s.View3dVp && p.Layer == View3dDrawings.ColourLayer && !IsGrey(p.Fill));
        Assert.Contains(page.Pens, p => p.Viewport == s.DetailVp && p.Stroke == "#4c4c4c");
        Assert.Equal("colour", (string?)((JsonArray)s.F.Model.Get(s.Sheet)!.Attrs["viewports"]!).OfType<JsonObject>().Single(v => (string?)v["id"] == s.View3dVp)["colorMode"]);
        // An export's choice wins over the view's too.
        Assert.All(Colours(Page(s, PrintColour.Greyscale).Pens), c => Assert.True(IsGrey(c), c));
    }

    [Fact]
    public void Each_choice_is_one_undo_step_the_project_s_default_reaches_every_sheet_without_its_own_and_the_issue_hash_stays()
    {
        var s = Make();
        var hash = Sheets.DrawingHash(s.F.Session.Reader, s.F.Model.Get(s.Sheet)!);
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "blackLines" });
        Assert.Equal("blackLines", s.F.Model.Get(s.Sheet)!.Str(Sheets.ColourKey));
        // How it prints is not what is drawn: a sheet issued in colour and set to black lines is not changed since.
        Assert.Equal(hash, Sheets.DrawingHash(s.F.Session.Reader, s.F.Model.Get(s.Sheet)!));
        s.F.Session.Undo();
        Assert.Null(s.F.Model.Get(s.Sheet)!.Str(Sheets.ColourKey));
        Assert.Contains(Page(s).Pens, p => p.Stroke == "#ff0000");

        // The project's default: greyscale for every sheet that says none, a new one too; a sheet's own Colour stays colour.
        s.F.Run("sheet.colorMode", new JsonObject { ["project"] = true, ["colorMode"] = "greyscale" });
        Assert.Equal(PrintColour.Greyscale, Sheets.ColourOf(s.F.Model, s.F.Model.Get(s.Sheet)!));
        var other = (string)s.F.Run("sheet.create", new JsonObject { ["name"] = "New", ["paper"] = "A3" })!["id"]!;
        Assert.Equal(PrintColour.Greyscale, Sheets.ColourOf(s.F.Model, s.F.Model.Get(other)!));
        Assert.All(Colours(Page(s).Pens), c => Assert.True(IsGrey(c), c));
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "colour" });
        Assert.Contains(Page(s).Pens, p => p.Stroke == "#ff0000");
        s.F.Session.Undo();
        s.F.Session.Undo();
        s.F.Session.Undo();
        Assert.Null(Spatial.Project(s.F.Model)!.Str(Sheets.ProjectColourKey));
        Assert.Equal(PrintColour.Colour, Sheets.ColourOf(s.F.Model, s.F.Model.Get(s.Sheet)!));
        // The view's own choice undoes alone; anything else refused.
        s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["viewportId"] = s.DetailVp, ["colorMode"] = "greyscale" });
        Assert.Contains(Page(s).Pens, p => p.Viewport == s.DetailVp && p.Stroke == "#4c4c4c");
        s.F.Session.Undo();
        Assert.Contains(Page(s).Pens, p => p.Viewport == s.DetailVp && p.Stroke == "#ff0000");
        Assert.Throws<CommandException>(() => s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["colorMode"] = "sepia" }));
        Assert.Throws<CommandException>(() => s.F.Run("sheet.colorMode", new JsonObject { ["id"] = s.Sheet, ["viewportId"] = "nope", ["colorMode"] = "greyscale" }));
    }

    [Fact]
    public void A_picture_turns_grey_pixel_by_pixel_its_alpha_kept_and_a_JPEG_is_greyed_as_the_PDF_draws_it()
    {
        // 2 × 1: a red pixel and a blue one, the blue half see-through.
        var png = DocPng.EncodeRgba(2, 1, [255, 0, 0, 255, 0, 0, 255, 128]);
        var (bytes, mime) = PrintColours.GreyPicture(png)!.Value;
        Assert.Equal("image/png", mime);
        var r = Raster.Read(bytes)!;
        Assert.Equal(76, r.Data[0]);
        Assert.Equal(76, r.Data[1]);
        Assert.Equal(29, r.Data[3]);
        Assert.Equal([255, 128], r.Alpha!);
        // On a pen: a grey picture of its own id (never shared with the same picture in colour on another view).
        var pen = new Pen("IMAGE", null, 0, null, null);
        pen.Images.Add(new PenImage("img1", [new(0, 0), new(10, 0), new(10, 10), new(0, 10)], Data: png, Mime: "image/png"));
        var grey = PrintColours.Recolour(pen, PrintColour.Greyscale);
        Assert.Equal(PrintColours.GreyId("img1", PrintColour.Greyscale), grey.Images[0].ImageId);
        Assert.Equal(("img1", PrintColour.Greyscale), PrintColours.OfId(grey.Images[0].ImageId));
        // A JPEG (the engine decodes none): kept, marked for the PDF, which lays a Saturation square over it.
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x01, 0x00, 0x01, 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xD9];
        var jp = new Pen("IMAGE", null, 0, null, null);
        jp.Images.Add(new PenImage("photo", [new(0, 0), new(10, 0), new(10, 10), new(0, 10)], Data: jpeg, Mime: "image/jpeg"));
        var gj = PrintColours.Recolour(jp, PrintColour.Greyscale);
        Assert.True(PrintColours.GreyAsDrawn(gj.Images[0]));
        Assert.True((bool)gj.Images[0].ToJson()["grey"]!);
        var pdf = Encoding.Latin1.GetString(DraftingViewTestsPdf(PdfWriter.Write([new PaperPage(20, 20, [gj])])));
        Assert.Contains("/GSgrey gs 0.5 g 0 0 1 1 re f", pdf);
        Assert.Contains("/BM /Saturation", Encoding.Latin1.GetString(PdfWriter.Write([new PaperPage(20, 20, [gj])])));
        Assert.DoesNotContain("Saturation", Encoding.Latin1.GetString(PdfWriter.Write([new PaperPage(20, 20, [jp])])));
    }

    /// <summary>The PDF's page streams inflated after its own bytes (the content operators are deflated).</summary>
    static byte[] DraftingViewTestsPdf(byte[] pdf)
    {
        var raw = Encoding.Latin1.GetString(pdf);
        var sb = new StringBuilder(raw);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(raw, @"/FlateDecode[^>]*>>\s*stream\r?\n"))
        {
            var start = m.Index + m.Length;
            var end = raw.IndexOf("endstream", start, StringComparison.Ordinal);
            if (end < 0) continue;
            try
            {
                using var z = new System.IO.Compression.ZLibStream(new MemoryStream(pdf, start, end - start), System.IO.Compression.CompressionMode.Decompress);
                using var rd = new StreamReader(z, Encoding.Latin1);
                sb.Append('\n').Append(rd.ReadToEnd());
            }
            catch (InvalidDataException) { }
        }
        return Encoding.Latin1.GetBytes(sb.ToString());
    }
}
