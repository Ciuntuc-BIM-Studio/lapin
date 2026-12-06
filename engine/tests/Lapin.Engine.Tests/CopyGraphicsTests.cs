using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A copy keeps its graphics in views (forum chat, Akani 06.12.2026): an element's graphics overridden in a view ("Graphics in
/// this view…", decision 718) are kept on the view by the element's id, so a copy, with its new id, drew as the default. Every
/// copy now takes its original's row in each view that has one (the 3D's too), in the copying command's step: Copy, its repeat,
/// an array, Copy to storeys, a door or a window copied along its wall or with its wall, an offset. Match properties carries
/// them as well (view.matchElementGraphics).
/// </summary>
public class CopyGraphicsTests
{
    static readonly JsonObject Black = new() { ["cutHatch"] = "none", ["cutFill"] = "#000000" };
    static readonly JsonObject Grey = new() { ["halftone"] = true };

    sealed record Setup(Fixture F, string Plan, string Plan2, string Wall, string Door, string Column, string Bare);

    /// <summary>A wall with a door, a column and a bare wall; graphics of their own in a plan, the column's in a second plan and in 3D.</summary>
    static Setup Make()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var wall = f.Wall(0, 0, 5, 0);
        var bare = f.Wall(0, 10, 5, 10);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 1.5 })!["id"]!;
        var column = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 8, ["y"] = 0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        var plan2 = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100 })!["id"]!;
        Set(f, plan, [wall, column], Black);
        Set(f, plan, [door], Grey);
        Set(f, plan2, [column], Grey);
        Set(f, GraphicsSets.View3d, [column], Grey);
        return new(f, plan, plan2, wall, door, column, bare);
    }

    static void Set(Fixture f, string view, string[] ids, JsonObject value) =>
        f.Run("view.elementGraphics", new JsonObject { ["id"] = view, ["ids"] = new JsonArray([.. ids.Select(x => (JsonNode)x)]), ["value"] = value.DeepClone() });

    /// <summary>An element's row in a view ("3d" the 3D), as the query gives it; null: none.</summary>
    static JsonNode? Row(Fixture f, string view, string id) =>
        f.Session.Query("view.elementGraphicsOf", new JsonObject { ["id"] = view })!["rows"]![id];

    static int Rows(Fixture f, string view) => ((JsonObject)f.Session.Query("view.elementGraphicsOf", new JsonObject { ["id"] = view })!["rows"]!).Count;

    static string FillOf(Fixture f, string wall) =>
        f.Model.RelatedOf(f.Model.RelatedOf(wall, IfcClass.RelVoidsElement).Single().Id, IfcClass.RelFillsElement).Single().Id;

    static string[] Others(Fixture f, string cls, params string[] but) => f.Model.OfClass(cls).Select(e => e.Id).Except(but).ToArray();

    [Fact]
    public void A_copy_takes_its_original_s_graphics_in_every_view_that_has_them_and_one_undo_takes_them_back()
    {
        var (f, plan, plan2, wall, door, column, bare) = Make();
        Assert.Equal((3, 1, 1), (Rows(f, plan), Rows(f, plan2), Rows(f, GraphicsSets.View3d)));
        var made = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall, column, bare), ["op"] = "copy", ["by"] = new JsonArray(0.0, 6.0) })!;
        Assert.Equal(3, ((JsonArray)made["ids"]!).Count);
        var wallCopy = Others(f, IfcClass.Wall, wall, bare).Single(w => f.Model.RelatedOf(w, IfcClass.RelVoidsElement).Any());
        var bareCopy = Others(f, IfcClass.Wall, wall, bare, wallCopy).Single();
        var columnCopy = Others(f, IfcClass.Column, column).Single();
        var doorCopy = FillOf(f, wallCopy);
        Assert.NotEqual(door, doorCopy);

        // In the plan: the wall's, the column's and the door's rows each copied to its copy; the bare wall had none, its copy has none.
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, wallCopy)));
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, columnCopy)));
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, plan, doorCopy)));
        Assert.Null(Row(f, plan, bareCopy));
        Assert.Equal(6, Rows(f, plan));
        // The second plan and the 3D: only the column's.
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, plan2, columnCopy)));
        Assert.Equal(2, Rows(f, plan2));
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, GraphicsSets.View3d, columnCopy)));
        Assert.Equal(2, Rows(f, GraphicsSets.View3d));
        // The originals' rows as they were.
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, wall)));
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, plan, door)));

        // One step: the copies and their rows go together.
        f.Session.Undo();
        Assert.Null(f.Model.Get(columnCopy));
        Assert.Equal((3, 1, 1), (Rows(f, plan), Rows(f, plan2), Rows(f, GraphicsSets.View3d)));
        f.Session.Redo();
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, columnCopy)));
        Assert.Equal((6, 2, 2), (Rows(f, plan), Rows(f, plan2), Rows(f, GraphicsSets.View3d)));
    }

    [Fact]
    public void A_copy_repeated_an_array_and_copy_to_storeys_each_give_every_copy_the_row()
    {
        var (f, plan, _, _, _, column, _) = Make();
        // Copy, then *3: two more along the same displacement, three in all.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(column), ["op"] = "copy", ["by"] = new JsonArray(2.0, 0.0), ["repeat"] = new JsonArray(1, 2, 3) });
        var copies = Others(f, IfcClass.Column, column);
        Assert.Equal(3, copies.Length);
        Assert.All(copies, c => Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, c))));
        Assert.All(copies, c => Assert.True(JsonNode.DeepEquals(Grey, Row(f, GraphicsSets.View3d, c))));

        // An array of 4 (the first and 3 copies).
        f.Run("element.array", new JsonObject { ["ids"] = new JsonArray(column), ["count"] = 4, ["step"] = new JsonArray(0.0, -2.0, 0.0) });
        var arrayed = Others(f, IfcClass.Column, [column, .. copies]);
        Assert.Equal(3, arrayed.Length);
        Assert.All(arrayed, c => Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, c))));

        // Copy to storeys: the copy upstairs keeps the row in the views that had the original's.
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3 })!["id"]!;
        f.Run("element.copyToStoreys", new JsonObject { ["ids"] = new JsonArray(column), ["storeyIds"] = new JsonArray(upper) });
        var up = f.Model.RelatedOf(upper, IfcClass.RelContainedInSpatialStructure).Single(e => e.Class == IfcClass.Column).Id;
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, up)));
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, GraphicsSets.View3d, up)));
    }

    [Fact]
    public void A_door_copied_along_its_wall_takes_its_graphics()
    {
        var (f, plan, _, _, door, _, _) = Make();
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(door), ["op"] = "copy", ["by"] = new JsonArray(2.0, 0.0) });
        var copy = Others(f, IfcClass.Door, door).Single();
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, plan, copy)));
    }

    [Fact]
    public void A_wall_s_offset_copy_takes_its_graphics()
    {
        var (f, plan, _, _, _, _, bare) = Make();
        Set(f, plan, [bare], Grey);
        f.Run("element.offset", new JsonObject { ["id"] = bare, ["distance"] = 1.0, ["side"] = new JsonArray(2.5, 12.0) });
        var copy = Others(f, IfcClass.Wall).Single(w => f.Model.Get(w)!.Attrs["start"]![1]!.GetValue<double>() > 10.5);
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, plan, copy)));
    }

    [Fact]
    public void Match_properties_gives_the_targets_the_source_s_graphics_in_every_view_in_one_step()
    {
        var (f, plan, plan2, wall, _, column, bare) = Make();
        // The bare wall has graphics of its own in the second plan, the source none there: they go.
        Set(f, plan2, [bare], Black);
        f.Run("view.matchElementGraphics", new JsonObject { ["from"] = wall, ["ids"] = new JsonArray(bare) });
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, bare)));
        Assert.Null(Row(f, plan2, bare));
        Assert.Null(Row(f, GraphicsSets.View3d, bare));
        f.Session.Undo();
        Assert.Null(Row(f, plan, bare));
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan2, bare)));

        // The column's 3D halftone to the wall.
        f.Run("view.matchElementGraphics", new JsonObject { ["from"] = column, ["ids"] = new JsonArray(wall) });
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, GraphicsSets.View3d, wall)));
        Assert.True(JsonNode.DeepEquals(Grey, Row(f, plan2, wall)));
        Assert.True(JsonNode.DeepEquals(Black, Row(f, plan, wall)));
        // Nothing left to change: no view written (3D, plan, second plan already as the column's).
        Assert.Equal(0, (int)f.Run("view.matchElementGraphics", new JsonObject { ["from"] = column, ["ids"] = new JsonArray(wall) })!["views"]!);
    }
}
