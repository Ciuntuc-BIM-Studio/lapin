using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Drafting views (forum topic 548 post #5, Revit's Drafting View; decision PLACEHOLDER-DRAFTVIEW): a drawing space of its own,
/// apart from every level, for details drawn by hand; placed on a sheet like any view and printed by the engine. References stay
/// drafting views flagged as such, apart from these.
/// </summary>
public class DraftingViewTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static string Create(Fixture f, JsonObject? a = null)
    {
        var args = a ?? new JsonObject();
        args["kind"] = "drafting";
        return (string)f.Run("view.create", args)!["id"]!;
    }

    static JsonArray J(double x, double y) => new(x, y);

    /// <summary>The text of a PDF's page streams, inflated.</summary>
    static string PdfContent(byte[] pdf)
    {
        var raw = Encoding.Latin1.GetString(pdf);
        var sb = new StringBuilder();
        foreach (Match m in Regex.Matches(raw, @"/FlateDecode[^>]*>>\s*stream\r?\n"))
        {
            var start = m.Index + m.Length;
            var end = raw.IndexOf("endstream", start, StringComparison.Ordinal);
            if (end < 0) continue;
            try
            {
                using var z = new ZLibStream(new MemoryStream(pdf, start, end - start), CompressionMode.Decompress);
                using var r = new StreamReader(z, Encoding.Latin1);
                sb.Append(r.ReadToEnd());
            }
            catch (InvalidDataException) { }
        }
        return sb.ToString();
    }

    [Fact]
    public void A_drafting_view_is_made_in_one_step_named_in_turn_and_is_not_a_reference()
    {
        var f = F();
        var id = Create(f);
        var v = f.Model.Get(id)!;
        Assert.Equal(Views.Class, v.Class);
        Assert.Equal("drafting", v.Str("kind"));
        Assert.Equal("Drafting view 1", v.Name);
        Assert.Equal(20, v.Num("scale"));
        Assert.False(ViewReferences.Is(v));
        Assert.Null(v.Str("storeyId"));
        // A second, named in turn; a name and a scale given are kept, and a reference flag passed is not taken.
        Assert.Equal("Drafting view 2", f.Model.Get(Create(f))!.Name);
        var own = Create(f, new JsonObject { ["name"] = "Eaves detail", ["scale"] = 5, ["reference"] = true, ["discipline"] = "Structure" });
        Assert.Equal("Eaves detail", f.Model.Get(own)!.Name);
        Assert.Equal(5, f.Model.Get(own)!.Num("scale"));
        Assert.Equal("Structure", f.Model.Get(own)!.Str("discipline"));
        Assert.False(ViewReferences.Is(f.Model.Get(own)!));
        // References are counted apart: a reference made does not take a drafting view's number, nor the other way round.
        f.Run("reference.create", new JsonObject());
        Assert.Equal("Drafting view 3", f.Model.Get(Create(f))!.Name);
        // One undo step takes it away.
        f.Session.Undo();
        Assert.DoesNotContain(f.Model.OfClass(Views.Class), x => x.Name == "Drafting view 3");
        // Its drawing: what is drawn in it only, nothing of the model.
        f.Wall(0, 0, 4, 0);
        var (drawing, spec, problem) = Views.Generate(f.Session.Reader, f.Model.Get(id)!);
        Assert.Null(problem);
        Assert.Equal("drafting", spec!.Kind);
        Assert.Empty(drawing!.Lines);
    }

    [Fact]
    public void What_is_drawn_in_it_goes_on_a_sheet_at_its_scale_and_into_the_sheets_pdf_and_dxf()
    {
        var f = F();
        f.Wall(0, 0, 4, 0);
        var id = Create(f, new JsonObject { ["name"] = "Parapet detail", ["scale"] = 20 });
        // A 2 m line and a text drawn in it.
        f.Run("drafting.draw", new JsonObject { ["viewId"] = id, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(2, 0) } });
        f.Run("drafting.addText", new JsonObject { ["viewId"] = id, ["at"] = J(0, 0.5), ["text"] = "PARAPETDETAIL" });
        var marks = Views.Render(f.Session.Reader, f.Model.Get(id)!, print: true).Marks;
        Assert.Contains(marks, m => m.Lines.Any(l => Math.Abs((l.B - l.A).Length - 2) < 1e-6));

        // Placed on a sheet like any view: a viewport of its own, numbered, the sheet drawn by the engine with its content at 1:20.
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Details", ["paper"] = "A3" })!["id"]!;
        var r = f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = id })!;
        Assert.Equal(id, (string)r["viewId"]!);
        var vp = Sheets.Viewports(f.Model.Get(s)!).Single();
        Assert.Equal(id, vp.ViewId);
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!);
        var mine = page.Pens.Where(p => p.Viewport == vp.Id).ToList();
        // 2 m at 1:20 is 100 mm on the paper.
        Assert.Contains(mine, p => p.Segments.Any(g => Math.Abs((g.B - g.A).Length - 100) < 0.01));
        Assert.Contains(mine, p => p.Texts.Any(t => t.Text == "PARAPETDETAIL"));
        // The wall of the level is not in it.
        Assert.DoesNotContain(page.Pens, p => p.Viewport == vp.Id && p.Layer == "CUT");
        // Its title under it names it.
        Assert.Contains(page.Pens, p => p.Texts.Any(t => t.Text.Contains("Parapet detail")));

        // The sheet's PDF and DXF print it.
        Assert.Contains("PARAPETDETAIL", PdfContent(Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!])));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var dxf = Encoding.GetEncoding(1252).GetString(Sheets.Dxf(f.Session.Reader, f.Model.Get(s)!));
        Assert.Contains("PARAPETDETAIL", dxf);
        // A view goes on one sheet.
        var other = (string)f.Run("sheet.create", new JsonObject { ["name"] = "More", ["paper"] = "A3" })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("sheet.addViewport", new JsonObject { ["id"] = other, ["viewId"] = id }));
    }

    [Fact]
    public void It_is_renamed_duplicated_with_its_drawing_deleted_with_it_and_a_callout_may_refer_to_it()
    {
        var f = F();
        var id = Create(f);
        f.Run("drafting.draw", new JsonObject { ["viewId"] = id, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(1, 0) } });
        f.Run("element.rename", new JsonObject { ["id"] = id, ["name"] = "Sill detail" });
        Assert.Equal("Sill detail", f.Model.Get(id)!.Name);
        // Its scale set as any view's.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["scale"] = 10 } });
        Assert.Equal(10, f.Model.Get(id)!.Num("scale"));
        // Duplicated with its drawing: a drafting view still, the line copied to it.
        var dup = f.Run("view.duplicate", new JsonObject { ["id"] = id, ["withDetailing"] = true })!;
        var copy = f.Model.Get((string)dup["id"]!)!;
        Assert.Equal("drafting", copy.Str("kind"));
        Assert.Equal("Sill detail copy", copy.Name);
        Assert.Equal(1, (int)dup["annotations"]!);
        Assert.False(ViewReferences.Is(copy));

        // A callout in a plan refers to it.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var c = f.Run("view.callout", new JsonObject { ["viewId"] = plan, ["min"] = J(0, 0), ["max"] = J(1, 1), ["reference"] = id })!;
        Assert.Equal(id, f.Model.Get((string)c["id"]!)!.Str("target"));

        // Deleted, what was drawn in it goes too.
        var drawn = f.Model.OfClass(IfcClass.Annotation).Where(a => a.Str("viewId") == copy.Id).Select(a => a.Id).ToList();
        Assert.NotEmpty(drawn);
        f.Run("element.delete", new JsonObject { ["id"] = copy.Id });
        Assert.Null(f.Model.Get(copy.Id));
        Assert.All(drawn, a => Assert.Null(f.Model.Get(a)));
    }

    [Fact]
    public void References_stay_as_they_were()
    {
        var f = F();
        var r = f.Run("reference.create", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["name"] = "Survey" })!;
        var refView = f.Model.Get((string)r["id"]!)!;
        Assert.True(ViewReferences.Is(refView));
        Assert.Equal(100, refView.Num("scale"));
        var draft = Create(f);
        // Only the reference is among the references; a plan may not take a drafting view as one.
        Assert.Equal([refView.Id], ViewReferences.All(f.Model).Select(v => v.Id));
        Assert.Throws<CommandException>(() => f.Run("view.setReference", new JsonObject { ["id"] = (string)r["viewId"]!, ["ref"] = draft }));
    }
}
