using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Svg;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Platform.Cde.PdfRemarks;
using Lapin.Package;
using Lapin.Protocol;
using ViewImages = Lapin.Drafting.Cad.ViewImages;

namespace Lapin.Engine.Tests;

/// <summary>
/// SVG images (a vector logo in a title block, forum topic 562, decision PLACEHOLDER-SVG): an SVG is recognised, made safe
/// (no script, no event attribute, nothing reaching outside the file; capped), kept on its image beside the PNG the interface
/// rasterised from it, saved with the project and carried by an exported title block; one without its picture is refused.
/// </summary>
public class SvgImageTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static byte[] Png() => PdfImport.Png([255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255], 2, 2, 3);
    const string Logo = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 40 20\" width=\"40mm\" height=\"20mm\"><rect x=\"0\" y=\"0\" width=\"20\" height=\"20\" fill=\"#c00\"/><circle cx=\"30\" cy=\"10\" r=\"10\" fill=\"blue\"/></svg>";

    [Fact]
    public void An_svg_is_told_from_a_png_a_jpeg_and_other_text()
    {
        Assert.True(SvgSafe.Is(Encoding.UTF8.GetBytes(Logo)));
        Assert.True(SvgSafe.Is(Encoding.UTF8.GetBytes("﻿<?xml version=\"1.0\"?>\n<!-- made by hand -->\n<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\">\n<svg/>")));
        Assert.False(SvgSafe.Is(Png()));
        Assert.False(SvgSafe.Is(Encoding.UTF8.GetBytes("<html><svg></svg></html>")));
        // Images.Sniff stays the raster sniff: an SVG is neither a PNG nor a JPEG.
        Assert.Null(Images.Sniff(Encoding.UTF8.GetBytes(Logo)));
    }

    [Fact]
    public void An_svg_is_made_safe_scripts_events_and_outside_links_gone()
    {
        const string bad = """
            <?xml version="1.0"?>
            <!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd">
            <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" viewBox="0 0 10 10" onload="alert(1)">
              <script>alert(2)</script>
              <style>@import url(http://evil.example/x.css); .a { fill: url(http://evil.example/p.svg#g); stroke: url(#ok) }</style>
              <g inkscape:label="layer" onclick="alert(3)">
                <rect width="5" height="5" style="fill: url('https://evil.example/f')" />
                <a href="javascript:alert(4)"><circle r="2" /></a>
                <use xlink:href="http://evil.example/sprite.svg#icon" />
                <use href="#keep" />
                <image href="http://evil.example/track.png" width="1" height="1" />
                <image href="data:image/png;base64,iVBORw0KGgo=" width="1" height="1" />
                <foreignObject><div xmlns="http://www.w3.org/1999/xhtml">hi</div></foreignObject>
                <animate attributeName="href" to="javascript:alert(5)" />
              </g>
            </svg>
            """;
        var (svg, problem) = SvgSafe.Clean(Encoding.UTF8.GetBytes(bad));
        Assert.Null(problem);
        Assert.NotNull(svg);
        foreach (var gone in new[] { "script", "alert", "onload", "onclick", "evil.example", "@import", "foreignObject", "animate", "inkscape", "javascript", "DOCTYPE" })
            Assert.DoesNotContain(gone, svg, StringComparison.OrdinalIgnoreCase);
        // What draws stays: the shapes, the link's circle (as a group), the use of its own id, the picture inside it, a url(#…).
        Assert.Contains("<rect", svg);
        Assert.Contains("<circle", svg);
        Assert.Contains("href=\"#keep\"", svg);
        Assert.Contains("data:image/png;base64", svg);
        Assert.Contains("url(#ok)", svg);
        // Made safe twice is the same.
        Assert.Equal(svg, SvgSafe.Clean(svg!).Svg);
    }

    [Fact]
    public void An_svg_is_refused_when_too_large_too_full_not_well_formed_or_with_its_own_entities()
    {
        Assert.NotNull(SvgSafe.Clean(new byte[SvgSafe.MaxBytes + 1]).Problem);
        var full = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\">");
        for (var i = 0; i < SvgSafe.MaxElements + 1; i++) full.Append("<g/>");
        full.Append("</svg>");
        Assert.Contains("elements", SvgSafe.Clean(full.ToString()).Problem);
        var deep = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\">");
        for (var i = 0; i < SvgSafe.MaxDepth + 2; i++) deep.Append("<g>");
        for (var i = 0; i < SvgSafe.MaxDepth + 2; i++) deep.Append("</g>");
        deep.Append("</svg>");
        Assert.Contains("deep", SvgSafe.Clean(deep.ToString()).Problem);
        Assert.Contains("well formed", SvgSafe.Clean("<svg><g></svg>").Problem);
        // The billion laughs: no entity is expanded.
        const string laughs = "<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\">]><svg xmlns=\"http://www.w3.org/2000/svg\"><text>&b;</text></svg>";
        Assert.NotNull(SvgSafe.Clean(laughs).Problem);
        Assert.Equal("The file is not an SVG.", SvgSafe.Clean(Png()).Problem);
    }

    [Fact]
    public void An_svg_knows_its_own_size()
    {
        var (w, h) = SvgSafe.Size(Logo);
        Assert.Equal(40 * 96 / 25.4, w, 6);
        Assert.Equal(20 * 96 / 25.4, h, 6);
        Assert.Equal((200.0, 100.0), SvgSafe.Size("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 200 100\"/>"));
        Assert.Equal((50.0, 25.0), SvgSafe.Size("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"50\" viewBox=\"0 0 200 100\"/>"));
        Assert.Equal((300.0, 150.0), SvgSafe.Size("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\"/>"));
    }

    [Fact]
    public void The_svg_source_query_gives_the_safe_text_and_its_size_and_refuses_anything_else()
    {
        var f = F();
        var r = f.Session.Query("drafting.svgSource", new JsonObject { ["name"] = "logo.svg", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Logo.Replace("<rect", "<rect onclick=\"x()\""))) })!.AsObject();
        Assert.Equal("logo.svg", (string?)r["name"]);
        Assert.DoesNotContain("onclick", (string)r["svg"]!);
        Assert.Equal(151.181, (double)r["width"]!, 3);
        var e = Assert.ThrowsAny<Exception>(() => f.Session.Query("drafting.svgSource", new JsonObject { ["name"] = "x.png", ["data"] = Convert.ToBase64String(Png()) }));
        Assert.Contains("not an SVG", e.Message);
    }

    [Fact]
    public void A_placed_svg_keeps_its_source_beside_its_picture_and_is_saved_with_the_project()
    {
        var f = F();
        var plan = Plan(f);
        var id = (string)f.Run("drafting.placeImage", new JsonObject
        {
            ["viewId"] = plan, ["name"] = "logo.svg", ["data"] = Convert.ToBase64String(Png()), ["svg"] = Logo.Replace("<rect", "<rect onclick=\"x()\""), ["width"] = 0.04, ["opacity"] = 1,
        })!["id"]!;
        var placed = f.Model.Get(id)!;
        var image = f.Model.Get(placed.Str("image")!)!;
        Assert.Equal("logo", image.Name);
        Assert.Equal("image/png", image.Str("mime"));
        Assert.Equal(Convert.ToBase64String(Png()), image.Str("data"));
        var svg = Images.SvgOf(image)!;
        Assert.Contains("<circle", svg);
        Assert.DoesNotContain("onclick", svg);

        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = LapinPackage.Read(ms);
        var g = F();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        Assert.Equal(svg, Images.SvgOf(g.Model.Get(image.Id)!));
    }

    [Fact]
    public void An_svg_without_its_picture_or_with_a_jpeg_for_one_is_refused()
    {
        var f = F();
        var plan = Plan(f);
        var e = Assert.ThrowsAny<Exception>(() => f.Run("drafting.placeImage", new JsonObject { ["viewId"] = plan, ["name"] = "logo.svg", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Logo)), ["width"] = 1 }));
        Assert.Contains("SVG", e.Message);
        Assert.Empty(ViewImages.On(f.Model, plan));
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10 };
        e = Assert.ThrowsAny<Exception>(() => f.Run("drafting.placeImage", new JsonObject { ["viewId"] = plan, ["name"] = "logo.svg", ["data"] = Convert.ToBase64String(jpeg), ["svg"] = Logo, ["width"] = 1 }));
        Assert.Contains("PNG", e.Message);
        e = Assert.ThrowsAny<Exception>(() => f.Run("drafting.placeImage", new JsonObject { ["viewId"] = plan, ["name"] = "logo.svg", ["data"] = Convert.ToBase64String(Png()), ["svg"] = "<html/>", ["width"] = 1 }));
        Assert.Contains("not an SVG", e.Message);
    }

    [Fact]
    public void A_vector_logo_travels_inside_an_exported_title_block()
    {
        var f = F();
        const string png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        var plan = Plan(f);
        var placed = (string)f.Run("drafting.placeImage", new JsonObject { ["viewId"] = plan, ["name"] = "logo.svg", ["data"] = png, ["svg"] = Logo, ["width"] = 0.03, ["opacity"] = 1 })!["id"]!;
        var image = f.Model.Get(placed)!.Str("image")!;
        var tb = (string)f.Run("titleBlock.create", new JsonObject
        {
            ["name"] = "Logo block",
            ["template"] = new JsonObject
            {
                ["w"] = 100, ["h"] = 30, ["anchor"] = "bottomRight",
                ["items"] = new JsonArray(new JsonObject { ["type"] = "image", ["x"] = 2, ["y"] = 2, ["w"] = 26, ["h"] = 13, ["imageId"] = image }),
            },
        })!["id"]!;
        var json = f.Session.Query("titleBlock.export", new JsonObject { ["id"] = tb })!.AsObject();
        var item = json["template"]!["items"]![0]!;
        Assert.Equal(png, (string?)item["data"]);
        Assert.Contains("<circle", (string?)item["svg"]);
        var g = F();
        var back = (string)g.Run("titleBlock.import", new JsonObject { ["json"] = json.DeepClone() })!["id"]!;
        var kept = g.Model.Get((string)TitleBlocks.TemplateById(g.Model, back)!.Items[0]!["imageId"]!)!;
        Assert.Equal(png, kept.Str("data"));
        Assert.Equal(Images.SvgOf(f.Model.Get(image)!), Images.SvgOf(kept));
        Assert.Null(TitleBlocks.TemplateById(g.Model, back)!.Items[0]!["svg"]);
        // A template file whose SVG carries a script is made safe as it comes in.
        var tampered = (JsonObject)json.DeepClone();
        tampered["template"]!["items"]![0]!["svg"] = Logo.Replace("<rect", "<script>x()</script><rect");
        var h = F();
        var again = (string)h.Run("titleBlock.import", new JsonObject { ["json"] = tampered })!["id"]!;
        Assert.DoesNotContain("script", Images.SvgOf(h.Model.Get((string)TitleBlocks.TemplateById(h.Model, again)!.Items[0]!["imageId"]!)!)!);
    }

    // ------------------------------------------------------------ stage 2: vectors in the PDF and the DXF

    [Fact]
    public void An_svg_is_read_as_its_shapes_with_transforms_styles_and_opacities()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 50" width="100" height="50">
              <style>.red { fill: #c00 } #blue { fill: rgb(0, 0, 255) }</style>
              <defs><path id="tri" d="M0 0 L10 0 L5 10 Z" fill="green"/></defs>
              <rect class="red" x="10" y="10" width="20" height="10"/>
              <g transform="translate(50 0) scale(2)" opacity="0.5"><circle id="blue" cx="5" cy="5" r="5"/></g>
              <path d="m 0,40 h 10 v 5 a 5 5 0 0 1 -10 0 z" fill="none" stroke="black" stroke-width="2"/>
              <use href="#tri" x="80" y="30"/>
            </svg>
            """;
        var d = SvgVectors.Read(svg, out var why)!;
        Assert.Null(why);
        Assert.Equal(4, d.Shapes.Count);
        var rect = d.Shapes[0];
        Assert.Equal("#cc0000", rect.Fill);
        Assert.Null(rect.Stroke);
        Assert.Equal(new Vec2(10, 10), rect.Subpaths[0].Start);
        Assert.Equal(new Vec2(30, 20), rect.Subpaths[0].Cubics[1].P);
        // The circle: through the group's transform, half see-through, its id's rule over the default black.
        var circle = d.Shapes[1];
        Assert.Equal("#0000ff80", circle.Fill);
        var ring = SvgVectors.Flatten(circle.Subpaths[0], p => p, 0.01);
        Assert.All(ring, p => Assert.Equal(10, (p - new Vec2(60, 10)).Length, 1));
        // The path: relative commands, an arc, a stroke 2 wide and no fill.
        var path = d.Shapes[2];
        Assert.Null(path.Fill);
        Assert.Equal("#000000", path.Stroke);
        Assert.Equal(2, path.StrokeWidth, 9);
        var pts = SvgVectors.Flatten(path.Subpaths[0], p => p, 0.01);
        Assert.Contains(pts, p => (p - new Vec2(5, 50)).Length < 0.02);
        Assert.True(path.Subpaths[0].Closed);
        // The use: the defined triangle moved to (80, 30), drawn green.
        Assert.Equal("#008000", d.Shapes[3].Fill);
        Assert.Equal(new Vec2(80, 30), d.Shapes[3].Subpaths[0].Start);
    }

    [Fact]
    public void An_svg_with_text_gradients_clipping_or_dashes_falls_back_to_its_picture()
    {
        string With(string inner) => $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\">{inner}</svg>";
        Assert.Null(SvgVectors.Read(With("<text x=\"1\" y=\"5\">Lapin</text>")));
        Assert.Null(SvgVectors.Read(With("<defs><linearGradient id=\"g\"><stop offset=\"0\"/></linearGradient></defs><rect width=\"5\" height=\"5\" fill=\"url(#g)\"/>")));
        Assert.Null(SvgVectors.Read(With("<rect width=\"5\" height=\"5\" clip-path=\"url(#c)\"/>")));
        Assert.Null(SvgVectors.Read(With("<line x2=\"5\" stroke=\"black\" stroke-dasharray=\"1 1\"/>")));
        Assert.Null(SvgVectors.Read(With("<style>g rect { fill: red }</style><g><rect width=\"5\" height=\"5\"/></g>")));
        // An unused gradient in its defs does not.
        Assert.NotNull(SvgVectors.Read(With("<defs><linearGradient id=\"g\"/></defs><rect width=\"5\" height=\"5\"/>")));
    }

    /// <summary>A sheet whose title block holds the logo (an SVG, its picture a PNG), and the logo's image.</summary>
    static (Fixture F, string Sheet, string Image) LogoSheet(string svg)
    {
        var f = F();
        var plan = Plan(f);
        var placed = (string)f.Run("drafting.placeImage", new JsonObject { ["viewId"] = plan, ["name"] = "logo.svg", ["data"] = Convert.ToBase64String(Png()), ["svg"] = svg, ["width"] = 0.04, ["opacity"] = 1 })!["id"]!;
        var image = f.Model.Get(placed)!.Str("image")!;
        var tb = (string)f.Run("titleBlock.create", new JsonObject
        {
            ["name"] = "Logo block",
            ["template"] = new JsonObject
            {
                ["w"] = 100, ["h"] = 30, ["anchor"] = "bottomRight",
                ["items"] = new JsonArray(new JsonObject { ["type"] = "image", ["x"] = 2, ["y"] = 2, ["w"] = 40, ["h"] = 20, ["imageId"] = image }),
            },
        })!["id"]!;
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["paper"] = "A3", ["orientation"] = "landscape" })!["id"]!;
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = tb });
        return (f, s, image);
    }

    [Fact]
    public void A_vector_logo_prints_as_vectors_in_the_pdf_not_as_its_picture()
    {
        var (f, s, image) = LogoSheet(Logo);
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!);
        var pic = page.Pens.SelectMany(p => p.Images).Single(i => i.ImageId == image);
        var (expanded, drawn) = SvgPens.Expand(page, Sheets.SvgOf(f.Session.Reader));
        Assert.Contains(image, drawn);
        // The red square fills the logo's left half (40 × 20 mm on paper, its corners from the top left).
        var red = expanded.Pens.Single(p => p.Fill == "#cc0000");
        var (tl, br) = (pic.Corners[0], pic.Corners[2]);
        var box = red.Loops.SelectMany(l => l).ToList();
        Assert.Equal(tl.X, box.Min(p => p.X), 6);
        Assert.Equal(tl.X + 20, box.Max(p => p.X), 6);
        Assert.Equal(tl.Y, box.Min(p => p.Y), 6);
        Assert.Equal(br.Y, box.Max(p => p.Y), 6);
        Assert.Single(expanded.Pens, p => p.Fill == "#0000ff");

        // The PDF read back: no picture, the shapes' outlines where the logo lies.
        var pdf = Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!]);
        var back = PdfImport.Read(pdf, 0);
        Assert.Empty(back.Pictures);
        var mm = back.Paths.SelectMany(p => p.Points).Select(p => new Vec2(p.X * 25.4 / 72, 297 - p.Y * 25.4 / 72)).ToList();
        Assert.Contains(mm, p => (p - (tl + new Vec2(20, 0))).Length < 0.05);
        Assert.Contains(mm, p => (p - new Vec2(br.X, (tl.Y + br.Y) / 2)).Length < 0.05);
    }

    [Fact]
    public void A_logo_the_vectors_cannot_draw_prints_as_its_picture()
    {
        var (f, s, _) = LogoSheet(Logo.Replace("</svg>", "<text x=\"1\" y=\"5\">Lapin</text></svg>"));
        var back = PdfImport.Read(Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!]), 0);
        Assert.Single(back.Pictures);
    }

    [Fact]
    public void A_vector_logo_goes_to_the_dxf_as_solid_hatches_and_polylines()
    {
        var (f, s, _) = LogoSheet(Logo.Replace("<circle", "<circle stroke=\"#00ff00\" stroke-width=\"1\""));
        var dxf = Encoding.UTF8.GetString(Sheets.Dxf(f.Session.Reader, f.Model.Get(s)!));
        var (plain, ps, _) = LogoSheet(Logo.Replace("<rect", "<text>x</text><rect"));
        var none = Encoding.UTF8.GetString(Sheets.Dxf(plain.Session.Reader, plain.Model.Get(ps)!));
        int Count(string text, string what) => System.Text.RegularExpressions.Regex.Matches(text, @"\n" + what + @"\r?\n").Count;
        Assert.Equal(Count(none, "HATCH") + 2, Count(dxf, "HATCH"));
        Assert.True(Count(dxf, "LWPOLYLINE") > Count(none, "LWPOLYLINE"));
    }
}
