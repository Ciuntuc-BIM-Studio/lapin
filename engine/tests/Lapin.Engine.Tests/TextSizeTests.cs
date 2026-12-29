using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Texts sized on the paper (annotative, as every text was) or in the model (in-app report #377): a model text keeps its size
/// against the drawing when the view's scale changes, an annotative one keeps its height on the paper; a DXF's texts come in
/// as the file has them (AcadAnnotative), or all one way when the import says so.
/// </summary>
public class TextSizeTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => new(x, y);
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Text(Fixture f, string view, string body, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["at"] = J(0, 0), ["text"] = body, ["textHeight"] = 2.5 };
        if (more != null) foreach (var (k, v) in more) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addText", a)!["id"]!;
    }
    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static JsonObject Box(Fixture f, string view, string id) =>
        Drawing(f, view)["marks"]!.AsArray().OfType<JsonObject>().Single(m => (string?)m["id"] == id)["data"]!["textBox"]!.AsObject();
    /// <summary>The pen text that says <paramref name="words"/>: its height, paper mm on the view.</summary>
    static double PenHeight(Fixture f, string view, string words) =>
        (double)Drawing(f, view)["pens"]!.AsArray().OfType<JsonObject>().Where(p => p["texts"] != null)
            .SelectMany(p => p["texts"]!.AsArray().OfType<JsonObject>()).First(t => (string)t["text"]! == words)["height"]!;
    static void Scale(Fixture f, string view, double scale) => f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(view), ["attrs"] = new JsonObject { ["scale"] = scale } });

    [Fact]
    public void A_model_text_keeps_its_size_against_the_drawing_and_an_annotative_one_its_height_on_paper()
    {
        var f = F();
        var plan = Plan(f);
        var paper = Text(f, plan, "Paper");
        var model = Text(f, plan, "Model");
        // At 1:100 both are 2.5 mm on paper, 0.25 m on the drawing.
        f.Run("drafting.setTextSize", new JsonObject { ["ids"] = new JsonArray(model), ["size"] = "model" });
        Assert.Equal(100, f.Model.Get(model)!.Num(Texts.ModelScaleKey));
        Assert.Null(f.Model.Get(paper)!.NumOrNull(Texts.ModelScaleKey));
        Assert.Equal((2.5, 2.5), (PenHeight(f, plan, "Paper"), PenHeight(f, plan, "Model")));
        Assert.Equal(0.25, (double)Box(f, plan, model)["h"]!, 6);
        // At 1:50: the annotative one stays 2.5 mm on paper (half as tall on the drawing); the model one stays 0.25 m on the
        // drawing (twice as tall on paper). Its box tells the editor its own height, the one typed.
        Scale(f, plan, 50);
        Assert.Equal(2.5, PenHeight(f, plan, "Paper"), 6);
        Assert.Equal(0.125, (double)Box(f, plan, paper)["h"]!, 6);
        Assert.Equal(5, PenHeight(f, plan, "Model"), 6);
        Assert.Equal(0.25, (double)Box(f, plan, model)["h"]!, 6);
        Assert.Equal(2.5, (double)Box(f, plan, model)["height"]!, 6);
        // At 1:200, a quarter of its size on paper.
        Scale(f, plan, 200);
        Assert.Equal(1.25, PenHeight(f, plan, "Model"), 6);
        Assert.Equal(0.25, (double)Box(f, plan, model)["h"]!, 6);
        // Back on the paper (one undo step each): annotative again, 2.5 mm on paper at 1:200.
        f.Run("drafting.setTextSize", new JsonObject { ["ids"] = new JsonArray(model), ["size"] = "paper" });
        Assert.Null(f.Model.Get(model)!.NumOrNull(Texts.ModelScaleKey));
        Assert.Equal(2.5, PenHeight(f, plan, "Model"), 6);
        f.Session.Undo();
        Assert.Equal(100, f.Model.Get(model)!.Num(Texts.ModelScaleKey));
        Assert.Throws<CommandException>(() => f.Run("drafting.setTextSize", new JsonObject { ["ids"] = new JsonArray(model), ["size"] = "huge" }));
    }

    [Fact]
    public void A_model_text_s_runs_and_width_go_with_the_drawing_too()
    {
        var f = F();
        var plan = Plan(f);
        var id = Text(f, plan, "Big small", new JsonObject { ["width"] = 3 });
        f.Run("drafting.editText", new JsonObject
        {
            ["id"] = id, ["text"] = "Big small",
            ["rich"] = new JsonArray(new JsonObject { ["runs"] = new JsonArray(new JsonObject { ["t"] = "Big ", ["height"] = 5 }, new JsonObject { ["t"] = "small" }) }),
        });
        f.Run("drafting.setTextSize", new JsonObject { ["ids"] = new JsonArray(id), ["size"] = "model" });
        var before = Box(f, plan, id);
        Scale(f, plan, 50);
        // The run of 5 mm drawn 10 mm on paper at 1:50, the others 5; the box as it was on the drawing.
        Assert.Equal(10, PenHeight(f, plan, "Big "), 6);
        Assert.Equal(5, PenHeight(f, plan, "small"), 6);
        var after = Box(f, plan, id);
        Assert.Equal((double)before["h"]!, (double)after["h"]!, 6);
        Assert.Equal((double)before["w"]!, (double)after["w"]!, 6);
        Assert.Equal((int)before["lines"]!, (int)after["lines"]!);
    }

    static string Dxf(string entities) => string.Join("\n", new[]
    {
        "0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1015", "9", "$INSUNITS", "70", "4", "0", "ENDSEC",
        "0", "SECTION", "2", "ENTITIES", entities, "0", "ENDSEC", "0", "EOF",
    });

    /// <summary>A DXF TEXT of 250 mm; annotative with AutoCAD's extended data when said (its flag on or off).</summary>
    static string DxfText(string words, double x, int? annotative = null) =>
        $"0\nTEXT\n8\n0\n10\n{x}\n20\n0\n40\n250\n1\n{words}"
        + (annotative is { } on ? $"\n1001\nAcadAnnotative\n1000\nAnnotativeData\n1002\n{{\n1070\n1\n1070\n{on}\n1002\n}}" : "");

    static Dictionary<string, Entity> Import(Fixture f, string? textSize)
    {
        // A drafting view of its own each time, at 1:100.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["scale"] = 100 })!["id"]!;
        var a = new JsonObject { ["viewId"] = plan, ["data"] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Dxf(string.Join("\n", DxfText("Plain", 0), DxfText("Annotative", 5000, 1), DxfText("Off", 10000, 0))))), ["name"] = "t.dxf" };
        if (textSize != null) a["textSize"] = textSize;
        f.Run("drafting.importDxf", a);
        return f.Model.OfClass(IfcClass.Annotation).Where(e => e.PredefinedType == "TEXT" && e.Str("viewId") == plan).ToDictionary(e => e.Str("text")!);
    }

    [Fact]
    public void A_dxf_s_texts_come_in_as_the_file_has_them_or_all_one_way()
    {
        var f = F();
        Assert.True(DxfImport.Annotative(new Lapin.Drawing.Import.DxfText(default, 1, 0, "x", 0, 0) { XData = new Dictionary<string, IReadOnlyList<string>> { ["AcadAnnotative"] = ["AnnotativeData", "1", "1"] } }));
        // As the file has them: the plain text and the one whose flag is off in the model (at the view's 1:100), the annotative one on paper.
        var file = Import(f, null);
        Assert.Equal(100, file["Plain"].Num(Texts.ModelScaleKey));
        Assert.Equal(100, file["Off"].Num(Texts.ModelScaleKey));
        Assert.Null(file["Annotative"].NumOrNull(Texts.ModelScaleKey));
        // 250 mm of model at 1:100: 2.5 mm on paper, whichever way.
        Assert.All(file.Values, t => Assert.Equal(2.5, (double)t.Attrs["overrides"]!["height"]!, 6));
        Assert.All(Import(f, "paper").Values, t => Assert.Null(t.NumOrNull(Texts.ModelScaleKey)));
        Assert.All(Import(f, "model").Values, t => Assert.Equal(100, t.Num(Texts.ModelScaleKey)));
        Assert.Throws<CommandException>(() => Import(f, "big"));
    }
}
