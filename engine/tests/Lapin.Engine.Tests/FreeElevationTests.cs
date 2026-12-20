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

    /// <summary>
    /// View → Free elevation (decision PLACEHOLDER-UIB): drawn along (0, −2) → (6, −2) it looks north, its right +X; its marker stands on the
    /// line (depth −2 along the look) and reaches from 0 to 6 along its right, in one undo step.
    /// </summary>
    [Fact]
    public void A_free_elevation_drawn_in_plan_puts_its_marker_on_the_line_it_was_drawn_along()
    {
        var f = new Fixture();
        f.Wall(0, 0, 5, 0, height: 3.0);
        var id = (string)f.Run("view.addFreeElevation", new JsonObject
        {
            ["start"] = new JsonArray(0.0, -2.0), ["end"] = new JsonArray(6.0, -2.0), ["atLine"] = true,
        })!["id"]!;
        var view = Views.Find(f.Model, id)!;
        Assert.Equal(new Vec2(0, 1), Views.Look(view)!.Value);
        Assert.Equal((0.0, 6.0), ElevationMarkers.Extent(view));
        Assert.Equal(-2.0, ElevationMarkers.Placed(view).Depth);
        // In front of the wall (its face at about −0.15), it sees the whole of it: no clip.
        Assert.Null(ElevationMarkers.Clip(view, -0.15));
        // Drawn across the wall instead, it starts seeing at the line, as a marker moved into the building.
        Assert.Equal(-2.0, ElevationMarkers.Clip(view, -3.0));
        var (drawing, _, problem) = Views.Generate(new Q(f), view);
        Assert.Null(problem);
        Assert.NotEmpty(drawing!.Lines);
        // Without atLine, as before: the marker in front of the model, the whole building.
        var plain = Views.Find(f.Model, (string)f.Run("view.addFreeElevation", new JsonObject { ["start"] = new JsonArray(0.0, -2.0), ["end"] = new JsonArray(6.0, -2.0) })!["id"]!)!;
        Assert.Null(ElevationMarkers.Extent(plain));
        Assert.Null(ElevationMarkers.Placed(plain).Depth);
        // One step: undone, the view is gone.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(Views.Find(f.Model, id));
    }

    /// <summary>
    /// Properties → Direction (decision PLACEHOLDER-UIB): a custom angle sets the look; the marker on its line turns about the line's middle (3, −2):
    /// looking +X (0°) its right is −Y, so it reaches from 2 − 3 = −1 to 2 + 3 = 5 and stands at 3 along the look. North, south, east and west
    /// take it back to the compass; a marker not on a line of its own stands in front of the model again.
    /// </summary>
    [Fact]
    public void An_elevations_direction_is_chosen_with_a_custom_angle_and_its_marker_turns_about_its_middle()
    {
        var f = new Fixture();
        f.Wall(0, 0, 5, 0, height: 3.0);
        var id = (string)f.Run("view.addFreeElevation", new JsonObject
        {
            ["start"] = new JsonArray(0.0, -2.0), ["end"] = new JsonArray(6.0, -2.0), ["atLine"] = true,
        })!["id"]!;
        f.Run("view.setDirection", new JsonObject { ["id"] = id, ["direction"] = "custom", ["angle"] = 0.0 });
        var v = Views.Find(f.Model, id)!;
        Assert.Equal(1, Views.Look(v)!.Value.X, 9);
        Assert.Equal(0, Views.Look(v)!.Value.Y, 9);
        var (lo, hi) = ElevationMarkers.Extent(v)!.Value;
        Assert.Equal(-1, lo, 6);
        Assert.Equal(5, hi, 6);
        Assert.Equal(3, ElevationMarkers.Placed(v).Depth!.Value, 6);
        // One undo step back to where it was drawn.
        f.Session.Undo();
        v = Views.Find(f.Model, id)!;
        Assert.Equal(new Vec2(0, 1), Views.Look(v)!.Value);
        Assert.Equal((0.0, 6.0), ElevationMarkers.Extent(v));

        // A compass direction: west looks east; the angle kept for later, custom again without an angle takes it.
        f.Run("view.setDirection", new JsonObject { ["id"] = id, ["direction"] = "custom", ["angle"] = 30.0 });
        f.Run("view.setDirection", new JsonObject { ["id"] = id, ["direction"] = "west" });
        Assert.Equal(new Vec2(1, 0), Views.Look(Views.Find(f.Model, id)!)!.Value);
        f.Run("view.setDirection", new JsonObject { ["id"] = id, ["direction"] = "custom" });
        Assert.Equal(Math.Sqrt(3) / 2, Views.Look(Views.Find(f.Model, id)!)!.Value.X, 6);

        // A south elevation, its marker where Lapin puts it: turned, it stays unplaced (in front of the model, the whole building).
        var south = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        f.Run("view.moveMarker", new JsonObject { ["id"] = south, ["depth"] = -4.0 });
        f.Run("view.setDirection", new JsonObject { ["id"] = south, ["direction"] = "custom", ["angle"] = 45.0 });
        var s = Views.Find(f.Model, south)!;
        Assert.Null(ElevationMarkers.Placed(s).Depth);
        Assert.Null(ElevationMarkers.Extent(s));
        // A custom direction without an angle it never had, an angle with a compass direction, a section: refused.
        Assert.Throws<CommandException>(() => f.Run("view.setDirection", new JsonObject { ["id"] = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "north" })!["id"]!, ["direction"] = "custom" }));
        Assert.Throws<CommandException>(() => f.Run("view.setDirection", new JsonObject { ["id"] = id, ["direction"] = "north", ["angle"] = 10.0 }));
        Assert.Throws<CommandException>(() => f.Run("view.setDirection", new JsonObject { ["id"] = id, ["direction"] = "up" }));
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
