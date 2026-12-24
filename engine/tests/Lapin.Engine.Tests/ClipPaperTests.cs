using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Pasting onto a sheet's paper (<c>paper:&lt;sheet&gt;</c>, decision 620): drafting copied on a paper pastes onto a paper (the same
/// sheet or another) at its size there; drafting copied in a view of the model's scale (a drafting view, a plan) pastes onto paper
/// scaled by 1/the view's scale, so it prints the size it printed, its texts keeping their height on paper; from the paper onto a
/// view it is scaled by that view's scale; model elements copied in a plan come onto paper as their drawing at that scale, one group.
/// Model elements themselves never land on a sheet. One undo step each.
/// </summary>
public sealed class ClipPaperTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    static JsonArray J(double x, double y) => new(x, y);
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };

    static string Sheet(Fixture f, string name) => (string)f.Run("sheet.create", new JsonObject { ["name"] = name, ["paper"] = "A3" })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) => (string)((JsonArray)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]!)[0]!;
    static string Text(Fixture f, string view, double x, double y, string body) => (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = view, ["at"] = J(x, y), ["text"] = body })!["id"]!;
    static string Copy(Fixture f, string? viewId, params string[] ids) =>
        (string)f.Session.Query("clip.copy", new JsonObject { ["ids"] = Ids(ids), ["viewId"] = viewId })!["text"]!;
    static JsonObject Paste(Fixture f, string text, string viewId, (double X, double Y)? at) =>
        (JsonObject)f.Run("clip.paste", new JsonObject { ["text"] = text, ["viewId"] = viewId, ["storeyId"] = f.Storey, ["at"] = at is { } p ? J(p.X, p.Y) : null })!;

    static List<Entity> Made(Fixture f, JsonObject r) => [.. r["ids"]!.AsArray().Select(x => f.Model.Get((string)x!)!)];
    static Entity? LineOf(IEnumerable<Entity> made) => made.FirstOrDefault(e => (string?)e.Attrs["shape"]?["type"] == "line");
    static double Length(Entity line) => (Args.PointOf(line.Attrs["shape"]!["b"]) - Args.PointOf(line.Attrs["shape"]!["a"])).Length;
    static double TextHeight(Fixture f, Entity t) => Lapin.Drawing.Standards.ResolveText(DraftingResources.Book(f.Model), Dimensions.ParamsOf(t)).Height;

    [Fact]
    public void Drafting_copied_on_a_sheets_paper_pastes_onto_another_sheets_paper_at_its_size_there()
    {
        var f = F();
        var (a, b) = (Sheet(f, "A101"), Sheet(f, "A102"));
        var paperA = PaperViews.IdOf(a);
        // A 100 mm line and a note on A101's paper (paper metres).
        var line = Draw(f, paperA, Line(0.05, 0.05, 0.15, 0.05));
        var note = Text(f, paperA, 0.05, 0.08, "General notes");
        var text = Copy(f, paperA, line, note);

        var paperB = PaperViews.IdOf(b);
        var r = Paste(f, text, paperB, (0.2, 0.1));
        var made = Made(f, r);
        Assert.Equal(2, made.Count);
        Assert.All(made, e => Assert.Equal(paperB, e.Str("viewId")));
        var pasted = LineOf(made)!;
        // The same 100 mm, its lowest corner where it was clicked.
        Assert.Equal(0.1, Length(pasted), 9);
        Assert.Equal(new Vec2(0.2, 0.1), Args.PointOf(pasted.Attrs["shape"]!["a"]));
        var t = Assert.Single(made, e => e.PredefinedType == "TEXT");
        Assert.Equal(TextHeight(f, f.Model.Get(note)!), TextHeight(f, t));
        Assert.Equal(new Vec2(0.2, 0.13), new Vec2(Math.Round(Args.PointOf(t.Attrs["at"]).X, 9), Math.Round(Args.PointOf(t.Attrs["at"]).Y, 9)));
        // B's paper holds them, and its sheet prints them; A's are where they were.
        Assert.Equal(2, PaperViews.Owned(f.Model, b).Count());
        Assert.Equal(paperA, f.Model.Get(line)!.Str("viewId"));

        // Onto the same sheet's paper too; one undo step takes a paste away.
        var again = Made(f, Paste(f, text, paperA, (0.3, 0.2)));
        Assert.All(again, e => Assert.Equal(paperA, e.Str("viewId")));
        Assert.Equal(4, PaperViews.Owned(f.Model, a).Count());
        f.Session.Undo();
        Assert.Equal(2, PaperViews.Owned(f.Model, a).Count());
    }

    [Fact]
    public void A_symbol_placed_on_a_sheet_itself_pastes_onto_another_sheet_and_prints_the_same()
    {
        var f = F();
        var (a, b) = (Sheet(f, "Plans"), Sheet(f, "Plans"));
        // Placed on the sheet (paper mm from its top-left, y down), turned 30°.
        var arrow = (string)f.Run("drafting.placeSymbol", new JsonObject { ["sheetId"] = a, ["symbolId"] = BuiltinSymbols.Prefix + "north-arrow", ["at"] = J(60, 50), ["angle"] = 30 })!["id"]!;
        var text = Copy(f, PaperViews.IdOf(a), arrow);
        // Pasted on B at the same place: its point on the paper's view is (0.06, (297 − 50) / 1000).
        var made = Made(f, Paste(f, text, PaperViews.IdOf(b), (0.06, 0.247)));
        var pasted = Assert.Single(made);
        Assert.Equal(PaperViews.IdOf(b), pasted.Str("viewId"));
        static List<(double, double, double, double)> Segs(IEnumerable<Pen> pens) =>
            [.. pens.SelectMany(p => p.Segments).Select(sg => (Math.Round(sg.A.X, 3), Math.Round(sg.A.Y, 3), Math.Round(sg.B.X, 3), Math.Round(sg.B.Y, 3))).Order()];
        var printedA = Segs(Symbols.SheetPens(f.Session.Reader, f.Model.Get(a)!));
        var printedB = Segs(PaperViews.PrintPens(f.Session.Reader, f.Model.Get(b)!, Sheets.Place(f.Session.Reader, f.Model.Get(b)!)));
        Assert.NotEmpty(printedA);
        Assert.Equal(printedA, printedB);
    }

    [Fact]
    public void Drafting_from_a_view_at_1_50_pastes_onto_paper_scaled_so_a_metre_prints_20_mm_and_texts_keep_their_height()
    {
        var f = F();
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Details", ["scale"] = 50 })!["id"]!;
        var line = Draw(f, detail, Line(1, 1, 2, 1));
        var note = Text(f, detail, 1, 1.5, "Drip");
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = detail, ["a"] = J(1, 1), ["b"] = J(2, 1), ["at"] = J(1.5, 0.5) })!["id"]!;
        var text = Copy(f, detail, line, note, dim);

        var sheet = Sheet(f, "A501");
        var paper = PaperViews.IdOf(sheet);
        var made = Made(f, Paste(f, text, paper, (0.1, 0.1)));
        Assert.Equal(3, made.Count);
        Assert.All(made, e => Assert.Equal(paper, e.Str("viewId")));
        // 1 m at 1:50 printed 20 mm: on the paper it is 20 mm.
        Assert.Equal(0.02, Length(LineOf(made)!), 9);
        // The note keeps its height on paper and stands 10 mm above the line, as it printed (0.5 m at 1:50).
        var t = Assert.Single(made, e => e.PredefinedType == "TEXT");
        Assert.Equal(TextHeight(f, f.Model.Get(note)!), TextHeight(f, t));
        var la = Args.PointOf(LineOf(made)!.Attrs["shape"]!["a"]);
        Assert.Equal(0.01, Args.PointOf(t.Attrs["at"]).Y - la.Y, 9);
        // The dimension measures the 20 mm line on paper.
        var d = Assert.Single(made, e => e.Id != t.Id && e.Id != LineOf(made)!.Id);
        var pts = Dimensions.Stations(d).Select(s => s.P).ToList();
        Assert.Equal(0.02, (pts[^1] - pts[0]).Length, 9);

        // Back from the paper onto a drafting view at 1:20: the 20 mm line is 0.4 m there.
        var back = Copy(f, paper, LineOf(made)!.Id);
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Large details", ["scale"] = 20 })!["id"]!;
        var onView = Made(f, Paste(f, back, other, (5, 5)));
        Assert.Equal(0.4, Length(Assert.Single(onView)), 9);
    }

    [Fact]
    public void Pasting_between_paper_and_a_view_needs_a_point_and_a_scale_and_refuses_with_why()
    {
        var f = F();
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Details", ["scale"] = 50 })!["id"]!;
        var line = Draw(f, detail, Line(1, 1, 2, 1));
        var text = Copy(f, detail, line);
        var paper = PaperViews.IdOf(Sheet(f, "A501"));
        // In place: the view's metres are no place on a sheet.
        var e = Assert.Throws<CommandException>(() => Paste(f, text, paper, null));
        Assert.Contains("Click where it goes", e.Message);
        // From the paper onto a 3D view: no scale to size it by.
        var onPaper = Draw(f, paper, Line(0.05, 0.05, 0.15, 0.05));
        var fromPaper = Copy(f, paper, onPaper);
        var e3 = Assert.Throws<CommandException>(() => Paste(f, fromPaper, "3d", (0, 0)));
        Assert.Contains("a 3D view has none", e3.Message);
        // Between two drafting views of different scales nothing changes size: both are in the model's metres.
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Other", ["scale"] = 5 })!["id"]!;
        Assert.Equal(1, Length(Assert.Single(Made(f, Paste(f, text, other, (0, 0))))), 9);
    }

    /// <summary>A strip foundation from (0, 0) to (4, 0), its foundation plan; the clip copied in that plan.</summary>
    static (string Strip, string Plan, double Scale, string Text) Foundation(Fixture f)
    {
        var strip = (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["foundation"] = true })!["id"]!;
        var text = Copy(f, plan, strip);
        var scale = (double)JsonNode.Parse(text)!["drawing"]!["view"]!["scale"]!;
        return (strip, plan, scale, text);
    }

    static (double X0, double Y0, double X1, double Y1) Box(JsonArray loop)
    {
        var pts = loop.Select(p => Args.PointOf(p)).ToList();
        return (Math.Round(pts.Min(p => p.X), 6), Math.Round(pts.Min(p => p.Y), 6), Math.Round(pts.Max(p => p.X), 6), Math.Round(pts.Max(p => p.Y), 6));
    }

    [Fact]
    public void Model_elements_copied_in_a_plan_paste_onto_paper_as_their_drawing_at_the_plans_scale_in_one_group()
    {
        var f = F();
        var (strip, _, scale, text) = Foundation(f);
        var sheet = Sheet(f, "S101");
        var paper = PaperViews.IdOf(sheet);
        var footings = f.Model.OfClass(IfcClass.Footing).Count();
        var r = Paste(f, text, paper, (0.1, 0.1));
        Assert.True((int)r["drawn"]! >= 5);
        Assert.Equal(footings, f.Model.OfClass(IfcClass.Footing).Count());
        var made = Made(f, r);
        Assert.All(made, e => Assert.Equal(paper, e.Str("viewId")));
        // The stem's concrete, cut from 0 to 4 along and ±0.15 across, its base (0, −0.3) at the point: 1/scale on paper.
        var concrete = Assert.Single(made, e => (string?)e.Attrs["hatch"]?["pattern"] == "CONCRETE");
        var k = 1 / scale;
        Assert.Equal((Math.Round(0.1, 6), Math.Round(0.1 + 0.15 * k, 6), Math.Round(0.1 + 4 * k, 6), Math.Round(0.1 + 0.45 * k, 6)), Box(concrete.Attrs["hatch"]!["loops"]![0]!.AsArray()));
        // Laid on paper, the pattern keeps its size there: as it is pasted into a drafting view.
        Assert.Equal("paper", (string?)concrete.Attrs["hatch"]!["units"]);
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Details" })!["id"]!;
        var inDetail = Made(f, Paste(f, text, detail, (0, 0))).Single(e => (string?)e.Attrs["hatch"]?["pattern"] == "CONCRETE");
        Assert.Equal((double)inDetail.Attrs["hatch"]!["scale"]!, (double)concrete.Attrs["hatch"]!["scale"]!, 9);
        // One group on the paper.
        Assert.Contains(Groups.All(f.Model), g => g.Name.StartsWith("Drawing from") && Groups.MembersOf(f.Model, g.Id).All(id => f.Model.Get(id)!.Str("viewId") == paper));
        Assert.NotNull(f.Model.Get(strip));

        // One undo step each: the drafting view's paste, the drafting view, then the paper's paste.
        f.Session.Undo();
        f.Session.Undo();
        Assert.NotEmpty(PaperViews.Owned(f.Model, sheet));
        f.Session.Undo();
        Assert.Empty(PaperViews.Owned(f.Model, sheet));
    }

    [Fact]
    public void Model_elements_with_no_drawing_are_refused_by_a_sheet_with_why()
    {
        var f = F();
        var strip = (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var text = Copy(f, "3d", strip);
        var paper = PaperViews.IdOf(Sheet(f, "S101"));
        var e = Assert.Throws<CommandException>(() => Paste(f, text, paper, (0.1, 0.1)));
        Assert.Contains("A sheet takes the model's elements as drawing only", e.Message);
        Assert.Single(f.Model.OfClass(IfcClass.Footing));
    }
}
