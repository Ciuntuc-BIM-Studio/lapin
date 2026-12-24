using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// "★ Use for new" (audit 24.12.2026 P13, forum topics 607 and 598): the project's defaults for new elements, set where the choice
/// is made: a type, a dimension or text style, a hatch, a line type, a sheet's paper and the Wall tool's exterior side. One undo
/// step each, saved with the project, taken by what is made without saying its own; with none set, everything is as before.
/// </summary>
public class ToolDefaultsTests
{
    static JsonArray J(double x, double y) => new(x, y);
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static void Set(Fixture f, string key, string? value) => f.Run("project.setToolDefault", new JsonObject { ["key"] = key, ["value"] = value });
    static string? TypeOf(Fixture f, string id) => f.Model.RelatingOf(id, IfcClass.RelDefinesByType)?.Id;

    [Fact]
    public void With_none_set_a_new_wall_takes_the_first_type_as_before_and_the_project_keeps_no_defaults()
    {
        var f = new Fixture();
        var first = f.Type("Brick 25", ("Brick", 0.25, true));
        f.Type("Concrete 20", ("Concrete", 0.2, true));
        var wall = f.Wall(0, 0, 5, 0);
        Assert.Equal(first, TypeOf(f, wall));
        Assert.Null(Spatial.Project(f.Model)!.Attrs[ToolDefaults.Key]);
        Assert.Empty(f.Session.Query("project.toolDefaults", [])!.AsObject());
    }

    [Fact]
    public void A_wall_type_used_for_new_is_what_a_wall_drawn_without_a_type_takes_until_undone()
    {
        var f = new Fixture();
        f.Type("Brick 25", ("Brick", 0.25, true));
        var concrete = f.Type("Concrete 20", ("Concrete", 0.2, true));
        Set(f, "type:IfcWallType", concrete);
        Assert.Equal(concrete, ToolDefaults.TypeOf(f.Model, IfcClass.WallType)?.Id);
        Assert.Equal(concrete, TypeOf(f, f.Wall(0, 0, 5, 0)));
        // A type said is still the one taken.
        var brick = f.Model.OfClass(IfcClass.WallType).First(t => t.Name == "Brick 25").Id;
        Assert.Equal(brick, TypeOf(f, f.Wall(0, 2, 5, 2, brick)));
        // Undo the wall, then the default: one step each; the first type again.
        f.Session.Undo();
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(ToolDefaults.TypeOf(f.Model, IfcClass.WallType));
        Assert.Equal(brick, TypeOf(f, f.Wall(0, 0, 5, 0)));
    }

    [Fact]
    public void A_type_of_another_class_or_an_unknown_key_is_refused_and_null_takes_a_default_off()
    {
        var f = new Fixture();
        var t = f.Type("Brick 25", ("Brick", 0.25, true));
        Assert.Throws<CommandException>(() => Set(f, "type:IfcDoorType", t));
        Assert.Throws<CommandException>(() => Set(f, "favouriteColour", "red"));
        Assert.Throws<CommandException>(() => Set(f, "sheetPaper", "B5"));
        Assert.Throws<CommandException>(() => Set(f, "wallExterior", "up"));
        Set(f, "type:IfcWallType", t);
        Set(f, "type:IfcWallType", null);
        Assert.Null(Spatial.Project(f.Model)!.Attrs[ToolDefaults.Key]);
        // "right" is the built-in side: nothing kept.
        Set(f, "wallExterior", "right");
        Assert.Null(ToolDefaults.Get(f.Model, "wallExterior"));
        Set(f, "wallExterior", "left");
        Assert.Equal("left", ToolDefaults.Get(f.Model, "wallExterior"));
    }

    [Fact]
    public void A_deleted_default_type_is_ignored()
    {
        var f = new Fixture();
        var brick = f.Type("Brick 25", ("Brick", 0.25, true));
        var concrete = f.Type("Concrete 20", ("Concrete", 0.2, true));
        Set(f, "type:IfcWallType", concrete);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(concrete) });
        Assert.Null(ToolDefaults.TypeOf(f.Model, IfcClass.WallType));
        Assert.Equal(brick, TypeOf(f, f.Wall(0, 0, 5, 0)));
    }

    [Fact]
    public void Dimension_and_text_styles_used_for_new_are_taken_by_new_dimensions_and_texts_only()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = Plan(f);
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "dim-arch", ["name"] = "Architectural" } });
        f.Run("standards.set", new JsonObject { ["kind"] = "text", ["entry"] = new JsonObject { ["id"] = "text-notes", ["name"] = "Notes", ["height"] = 3.5 } });
        var before = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = J(0, 0), ["b"] = J(4, 0), ["at"] = J(2, 1) })!["id"]!;
        var textBefore = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = plan, ["at"] = J(0, 3), ["text"] = "Before" })!["id"]!;
        Assert.Null(f.Model.Get(before)!.Str("dimStyle"));
        Assert.Null(f.Model.Get(textBefore)!.Str("textStyle"));

        Set(f, "dimStyle", "dim-arch");
        Set(f, "textStyle", "text-notes");
        Assert.Throws<CommandException>(() => Set(f, "dimStyle", "no-such-style"));
        var after = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = J(0, 0), ["b"] = J(4, 0), ["at"] = J(2, 2) })!["id"]!;
        var angle = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["dimKind"] = "angular", ["c"] = J(0, 0), ["a"] = J(1, 0), ["b"] = J(0, 1), ["at"] = J(0.7, 0.7) })!["id"]!;
        var text = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = plan, ["at"] = J(0, 4), ["text"] = "After" })!["id"]!;
        Assert.Equal("dim-arch", f.Model.Get(after)!.Str("dimStyle"));
        Assert.Equal("dim-arch", f.Model.Get(angle)!.Str("dimStyle"));
        Assert.Equal("text-notes", f.Model.Get(text)!.Str("textStyle"));
        // What the in-place editor writes in before the text exists: the default's height.
        Assert.Equal(3.5, (double)f.Session.Query("drafting.textDefaults", new JsonObject { ["viewId"] = plan })!["height"]!, 6);
        // A style said is still the one taken; those made before keep theirs.
        var standard = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = J(0, 0), ["b"] = J(4, 0), ["at"] = J(2, 3), ["dimStyle"] = "standard" })!["id"]!;
        Assert.Equal("standard", f.Model.Get(standard)!.Str("dimStyle"));
        Assert.Null(f.Model.Get(before)!.Str("dimStyle"));
    }

    [Fact]
    public void A_hatch_and_a_sheet_paper_used_for_new_are_taken_when_none_is_said()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = Plan(f);
        var before = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Before" })!["id"]!;
        Assert.Equal("A1", f.Model.Get(before)!.Str("paper"));
        Assert.Equal("landscape", f.Model.Get(before)!.Str("orientation"));
        f.Run("project.setToolDefault", new JsonObject { ["values"] = new JsonObject { ["sheetPaper"] = "A3", ["sheetOrientation"] = "portrait" } });
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "After" })!["id"]!;
        Assert.Equal("A3", f.Model.Get(sheet)!.Str("paper"));
        Assert.Equal("portrait", f.Model.Get(sheet)!.Str("orientation"));
        // A paper said keeps its own orientation (landscape unless said).
        var a2 = (string)f.Run("sheet.create", new JsonObject { ["name"] = "A2", ["paper"] = "A2" })!["id"]!;
        Assert.Equal("landscape", f.Model.Get(a2)!.Str("orientation"));

        Set(f, "hatch", "cross");
        Assert.Equal("CROSS", ToolDefaults.Get(f.Model, "hatch"));
        var h = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 2)) })!["id"]!;
        Assert.Equal("CROSS", (string?)(f.Model.Get(h)!.Attrs["infill"] as JsonObject)?["pattern"]);
        Set(f, "lineType", "dashed");
        Assert.Equal("dashed", ToolDefaults.Get(f.Model, "lineType"));
    }

    [Fact]
    public void A_wall_drawn_flipped_on_its_exterior_face_keeps_that_face_on_the_line_clicked()
    {
        // The Wall tool's Exterior: left (forum topic 598): on any line, the wall mirrored so its exterior is on the left as drawn,
        // the line clicked still the face chosen.
        var f = new Fixture();
        var type = f.Type("Brick 37", ("Plaster", 0.02, false), ("Brick", 0.25, false), ("Insulation", 0.1, false));
        var plain = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0, ["typeId"] = type, ["reference"] = "exterior" })!["id"]!;
        var flipped = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 3, ["x2"] = 5, ["y2"] = 3, ["typeId"] = type, ["reference"] = "exterior", ["flip"] = true })!["id"]!;
        var loose = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 6, ["x2"] = 5, ["y2"] = 6, ["typeId"] = type, ["reference"] = "exterior", ["rememberReference"] = false, ["flip"] = true })!["id"]!;
        var (pMin, pMax) = f.Bounds(plain);
        // Drawn on its exterior face: the face on the line, the body to its left (exterior right).
        Assert.Equal(0, pMin.Y, 6);
        Assert.Equal(0.37, pMax.Y, 6);
        // Flipped: the face still on the line, the body to its right, the exterior to the left.
        var (min, max) = f.Bounds(flipped);
        Assert.Equal(3, max.Y, 6);
        Assert.Equal(3 - 0.37, min.Y, 6);
        Assert.True(f.Usage(flipped).Negative);
        // Kept or not as its reference line, the same place.
        var (lMin, lMax) = f.Bounds(loose);
        Assert.Equal(6, lMax.Y, 6);
        Assert.Equal(6 - 0.37, lMin.Y, 6);
    }

    [Fact]
    public void Saved_and_opened_again_the_project_keeps_its_defaults_and_new_walls_take_them()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        f.Type("Brick 25", ("Brick", 0.25, true));
        var concrete = f.Type("Concrete 20", ("Concrete", 0.2, true));
        Set(f, "type:IfcWallType", concrete);
        Set(f, "wallExterior", "left");
        Set(f, "hatch", "CROSS");
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        var content = LapinPackage.Read(new MemoryStream(ms.ToArray()));
        var g = new Fixture(new ArchitectureModule(), new DraftingModule());
        g.Session.Load(content.Entities, content.Relations, null, content.Classes, content.Extensions);
        Assert.Equal(concrete, ToolDefaults.TypeOf(g.Model, IfcClass.WallType)?.Id);
        Assert.Equal("left", ToolDefaults.Get(g.Model, "wallExterior"));
        Assert.Equal("CROSS", ToolDefaults.Get(g.Model, "hatch"));
        Assert.Equal(concrete, TypeOf(g, g.Wall(0, 0, 5, 0)));
    }

    [Fact]
    public void An_editor_guest_may_set_a_default_a_viewer_may_not()
    {
        var p = new JsonObject { ["command"] = "project.setToolDefault", ["args"] = new JsonObject { ["key"] = "hatch", ["value"] = "CROSS" } };
        Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", p, "editor"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", p, "viewer"));
    }
}
