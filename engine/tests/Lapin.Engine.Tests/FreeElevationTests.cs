using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Elevations in any direction (in-app report #319) and sheet layout presets (forum topic 211).</summary>
public sealed class FreeElevationTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    [Fact]
    public void A_free_elevation_looks_left_across_its_line_until_given_a_compass_direction()
    {
        var f = new Fixture();
        f.Wall(0, 0, 5, 5, height: 3.0);
        var id = (string)f.Run("view.addFreeElevation", new JsonObject
        {
            ["name"] = "Diagonal facade", ["start"] = new JsonArray(0.0, 0.0), ["end"] = new JsonArray(4.0, 4.0), ["depth"] = 12.0,
        })!["id"]!;
        var view = Views.Find(f.Model, id)!;
        Assert.Equal("elevation", view.Str("kind"));
        Assert.Equal("Diagonal facade", view.Name);
        var look = Views.Look(view)!.Value;
        Assert.Equal(-Math.Sqrt(0.5), look.X, 6);
        Assert.Equal(Math.Sqrt(0.5), look.Y, 6);
        var (drawing, _, problem) = Views.Generate(new Q(f), view);
        Assert.Null(problem);
        Assert.NotEmpty(drawing!.Lines);

        // The same points the other way round: it looks the other way.
        var back = (string)f.Run("view.addFreeElevation", new JsonObject { ["start"] = new JsonArray(4.0, 4.0), ["end"] = new JsonArray(0.0, 0.0) })!["id"]!;
        Assert.Equal(Math.Sqrt(0.5), Views.Look(Views.Find(f.Model, back)!)!.Value.X, 6);
        Assert.Throws<CommandException>(() => f.Run("view.addFreeElevation", new JsonObject { ["start"] = new JsonArray(1.0, 1.0), ["end"] = new JsonArray(1.0, 1.0) }));

        // Made a south elevation in its properties: it looks north, as every south elevation does.
        f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["direction"] = "south" } });
        Assert.Equal(new Vec2(0, 1), Views.Look(Views.Find(f.Model, id)!)!.Value);
    }

    [Fact]
    public void A_sheet_layout_preset_puts_another_sheets_views_where_the_first_had_them()
    {
        var f = new Fixture();
        var plan = $"plan:{f.Storey}";
        var s1 = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Sheet 1", ["paper"] = "A2", ["orientation"] = "landscape" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s1, ["viewId"] = plan, ["x"] = 120.0, ["y"] = 150.0 });
        f.Run("sheet.saveLayoutPreset", new JsonObject { ["id"] = s1, ["name"] = "Standard A2" });
        var listed = ((JsonObject)f.Session.Query("sheet.listLayoutPresets", new JsonObject())!)["presets"]!.AsArray();
        Assert.Equal("Standard A2", (string?)Assert.Single(listed)!["name"]);
        Assert.Throws<CommandException>(() => f.Run("sheet.saveLayoutPreset", new JsonObject { ["id"] = s1, ["name"] = " " }));

        var elevation = (string)f.Run("view.addFreeElevation", new JsonObject { ["start"] = new JsonArray(0.0, 0.0), ["end"] = new JsonArray(5.0, 0.0) })!["id"]!;
        var s2 = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Sheet 2", ["paper"] = "A1", ["orientation"] = "portrait" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s2, ["viewId"] = elevation, ["x"] = 50.0, ["y"] = 50.0 });
        Assert.Equal(1, (int)f.Run("sheet.applyLayoutPreset", new JsonObject { ["id"] = s2, ["name"] = "Standard A2" })!["applied"]!);
        var sheet = f.Model.Get(s2)!;
        Assert.Equal("A2", sheet.Str("paper"));
        Assert.Equal("landscape", sheet.Str("orientation"));
        var vp = Sheets.Viewports(sheet).First();
        Assert.Equal(120.0, vp.X, 3);
        Assert.Equal(150.0, vp.Y, 3);
        // The paper and the views in one step.
        f.Session.Undo();
        Assert.Equal("A1", f.Model.Get(s2)!.Str("paper"));
        Assert.Equal(50.0, Sheets.Viewports(f.Model.Get(s2)!).First().X, 3);
        Assert.Throws<CommandException>(() => f.Run("sheet.applyLayoutPreset", new JsonObject { ["id"] = s2, ["name"] = "Nope" }));
    }
}
