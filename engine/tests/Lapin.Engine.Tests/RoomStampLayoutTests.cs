using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// An in-app report (#215, a Nordic architect; decision 1057): room stamps should be compact (their line spacing set on the room
/// tag type), write their area with the decimals and the decimal mark of the office (4 m², 4,3 m², 4,36 m²), show fewer lines at
/// smaller scales (the number alone at 1:500, number and name at 1:200, everything at 1:100), and put their number and area on
/// layers of their own in DXF. Each is set on the room tag type; a type without them draws as before.
/// </summary>
public sealed class RoomStampLayoutTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    /// <summary>A drawn room 2 × 2.18 m (4.36 m²), "Bath" number 101, and a plan of its storey at 1:<paramref name="scale"/>.</summary>
    static (Fixture F, string Room, string Plan) One(double scale = 100)
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        var room = (string)f.Run("architecture.addRoom", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 2, ["y2"] = 2.18, ["name"] = "Bath", ["number"] = "101",
        })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = scale })!["id"]!;
        return (f, room, plan);
    }

    static void Tag(Fixture f, JsonObject entry)
    {
        entry["id"] = "room";
        f.Run("standards.set", new JsonObject { ["kind"] = "tag", ["entry"] = entry });
    }

    static List<PenText> Texts(Fixture f, string plan) =>
        [.. Views.Render(new Q(f), Views.Find(f.Model, plan)!).Pens.SelectMany(p => p.Texts)];

    static List<string> Lines(Fixture f, string plan) => [.. Texts(f, plan).Select(t => t.Text)];

    [Fact]
    public void A_stamp_without_the_new_settings_draws_as_before()
    {
        var (f, _, plan) = One();
        var texts = Texts(f, plan);
        Assert.Equal(["Bath", "101", "4.36 m²"], texts.Select(t => t.Text));
        // A line and a half of the text's height apart, all on TEXT in DXF.
        var h = Standards.TextOf(DraftingResources.Book(f.Model), Standards.Standard).Height * 0.1;
        Assert.Equal(1.5 * h, texts[0].At.Y - texts[1].At.Y, 6);
        Assert.All(texts, t => Assert.Null(t.Layer));
        var type = Standards.TagTypeOf(DraftingResources.Book(f.Model), null, Rooms.Class)!;
        Assert.Null(type.LineSpacing);
        Assert.Null(type.Lines);
        Assert.Null(type.AreaDecimals);
        Assert.Null(type.DecimalSeparator);
    }

    [Fact]
    public void Line_spacing_brings_the_lines_closer_and_the_stamp_box_with_them()
    {
        var (f, _, plan) = One();
        Tag(f, new JsonObject { ["lineSpacing"] = 1.1 });
        var texts = Texts(f, plan);
        var h = Standards.TextOf(DraftingResources.Book(f.Model), Standards.Standard).Height * 0.1;
        Assert.Equal(1.1 * h, texts[0].At.Y - texts[1].At.Y, 6);
        Assert.Equal(1.1 * h, texts[1].At.Y - texts[2].At.Y, 6);
        // Read within its bounds.
        Assert.Equal(Standards.MinLineSpacing, Standards.Read(new JsonObject { ["tagTypes"] = new JsonArray(new JsonObject { ["id"] = "r", ["template"] = "{name}", ["lineSpacing"] = 0.1 }) }).TagTypes[0].LineSpacing);
        // One undo step.
        f.Session.Undo();
        Assert.Null(Standards.TagTypeOf(DraftingResources.Book(f.Model), null, Rooms.Class)!.LineSpacing);
    }

    [Fact]
    public void Area_decimals_and_a_decimal_comma_are_the_types_own()
    {
        var (f, _, plan) = One();
        Tag(f, new JsonObject { ["areaDecimals"] = 0 });
        Assert.Contains("4 m²", Lines(f, plan));
        Tag(f, new JsonObject { ["areaDecimals"] = 1 });
        Assert.Contains("4.4 m²", Lines(f, plan));
        Tag(f, new JsonObject { ["areaDecimals"] = 2, ["decimalSeparator"] = "comma" });
        Assert.Contains("4,36 m²", Lines(f, plan));
        Tag(f, new JsonObject { ["areaDecimals"] = 1 });
        Assert.Contains("4,4 m²", Lines(f, plan));
        // The project's rounding first, then the type's decimals: 4.36 to 0.5 is 4.5, written with two decimals.
        f.Run("standards.options", new JsonObject { ["areaRounding"] = 0.5 });
        Tag(f, new JsonObject { ["areaDecimals"] = 2 });
        Assert.Contains("4,50 m²", Lines(f, plan));
        // No decimals of its own: the step's, as before.
        Tag(f, new JsonObject { ["areaDecimals"] = null, ["decimalSeparator"] = null });
        Assert.Contains("4.5 m²", Lines(f, plan));
        // A formula still reads the area written with a comma (4,50 m², the project still rounding to 0.5).
        Tag(f, new JsonObject { ["template"] = "{number}|{= area * 2 | 0.0}", ["decimalSeparator"] = "comma", ["areaDecimals"] = 2 });
        Assert.Equal(["101", "9.0"], Lines(f, plan));
    }

    [Fact]
    public void A_line_shows_only_within_its_scale_range()
    {
        var (f, _, plan) = One();
        // The number always, the name to 1:200, the area to 1:100.
        Tag(f, new JsonObject
        {
            ["template"] = "{number}|{name}|{area}",
            ["lines"] = new JsonArray(null, new JsonObject { ["to"] = 200 }, new JsonObject { ["to"] = 100 }),
        });
        Assert.Equal(["101", "Bath", "4.36 m²"], Lines(f, plan));
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(plan), ["attrs"] = new JsonObject { ["scale"] = 200 } });
        Assert.Equal(["101", "Bath"], Lines(f, plan));
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(plan), ["attrs"] = new JsonObject { ["scale"] = 500 } });
        Assert.Equal(["101"], Lines(f, plan));
        // The first line written is the bold one.
        Assert.True(Texts(f, plan)[0].Bold);
        // A range open at its large end too: from 1:200 on.
        Tag(f, new JsonObject { ["lines"] = new JsonArray(new JsonObject { ["from"] = 200 }) });
        Assert.Equal(["101", "Bath", "4.36 m²"], Lines(f, plan));
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(plan), ["attrs"] = new JsonObject { ["scale"] = 100 } });
        Assert.Equal(["Bath", "4.36 m²"], Lines(f, plan));
    }

    [Fact]
    public void A_template_splits_into_lines_outside_its_fields()
    {
        Assert.Equal(["{number}", "{= area * 2 | 0.0}", ""], Standards.TemplateLines("{number}|{= area * 2 | 0.0}|"));
        Assert.Equal(["{name}"], Standards.TemplateLines("{name}"));
    }

    [Fact]
    public void Each_line_goes_to_a_layer_of_its_own_in_dxf()
    {
        var (f, _, plan) = One();
        Tag(f, new JsonObject
        {
            ["template"] = "{number}|{name}|{area}|Floor tiles",
            ["lineLayers"] = true,
            ["lines"] = new JsonArray(null, new JsonObject { ["layer"] = "A-AREA-IDEN" }),
        });
        var texts = Texts(f, plan);
        Assert.Equal(["ROOM-TAG-NUMBER", "A-AREA-IDEN", "ROOM-TAG-AREA", "ROOM-TAG-LINE4"], texts.Select(t => t.Layer));
        var dxf = Encoding.UTF8.GetString(Views.Dxf(new Q(f), Views.Find(f.Model, plan)!));
        foreach (var layer in new[] { "ROOM-TAG-NUMBER", "A-AREA-IDEN", "ROOM-TAG-AREA", "ROOM-TAG-LINE4" }) Assert.Contains("\n" + layer + "\n", dxf.Replace("\r", ""));
        // The number's TEXT entity sits on its layer.
        var lines = dxf.Replace("\r", "").Split('\n').Select(l => l.Trim()).ToArray();
        // Code and value pairs: the TEXT entity whose text (code 1) is 101 has its layer (code 8) on ROOM-TAG-NUMBER.
        var at = Enumerable.Range(1, lines.Length - 1).First(i => lines[i - 1] == "1" && lines[i] == "101");
        var head = Enumerable.Range(0, at).Last(i => lines[i] == "0" && lines[i + 1] == "TEXT");
        var layerAt = Enumerable.Range(head, at - head).First(i => (i - head) % 2 == 0 && lines[i] == "8");
        Assert.Equal("ROOM-TAG-NUMBER", lines[layerAt + 1]);
        // Off: every line on TEXT again, as before.
        Tag(f, new JsonObject { ["lineLayers"] = false, ["lines"] = null });
        Assert.All(Texts(f, plan), t => Assert.Null(t.Layer));
    }

    /// <summary>
    /// Forum topic 378 (decision 1160): rooms renamed in Properties (the browser's rename is the same command) or in the room
    /// schedule, their numbers changed: the plan's stamps, the sheet's copy of the plan and its PDF say the new name and number at
    /// once. A stamp line that reads another field (the building's name, "Its building" in Room tag) still reads that field.
    /// </summary>
    [Fact]
    public void A_renamed_room_is_stamped_with_its_new_name_on_the_plan_and_on_the_sheet()
    {
        var (f, room, plan) = One(50);
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["number"] = "A-101", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan, ["x"] = 200, ["y"] = 150 });
        List<string> OnSheet() => [.. Sheets.Place(new Q(f), f.Model.Get(sheet)!).Single().Drawing.Pens.SelectMany(p => p.Texts).Select(t => t.Text)];
        Assert.Equal(["Bath", "101", "4.36 m²"], Lines(f, plan));
        // Properties (and the browser): element.rename.
        f.Run("element.rename", new JsonObject { ["id"] = room, ["name"] = "Bedroom 2" });
        Assert.Equal(["Bedroom 2", "101", "4.36 m²"], Lines(f, plan));
        Assert.Equal(["Bedroom 2", "101", "4.36 m²"], OnSheet());
        // Properties' Number: element.update.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(room), ["attrs"] = new JsonObject { ["number"] = "103" } });
        Assert.Equal(["Bedroom 2", "103", "4.36 m²"], Lines(f, plan));
        // The room schedule.
        var s = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "rooms" })!["id"]!;
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = s, ["entry"] = $"r:{room}#1", ["row"] = "c:Name", ["text"] = "Guest room" });
        Assert.Equal(["Guest room", "103", "4.36 m²"], Lines(f, plan));
        Assert.Equal(["Guest room", "103", "4.36 m²"], OnSheet());
        // A line set to the building's name reads the building's, whatever the room is called.
        Tag(f, new JsonObject { ["template"] = "{building.name}|{number}|{area}" });
        Assert.Equal(["Building", "103", "4.36 m²"], Lines(f, plan));
    }
}
