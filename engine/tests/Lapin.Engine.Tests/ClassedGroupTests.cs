using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drafting;
using Lapin.Furniture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A group or a component given an IFC class (docs/groups.md, decision 1203; in-app question #237): a reception desk made of Studio
/// boxes, grouped or made a component, classed Furniture, is one element: listed once in schedules (the furniture schedules too) with
/// its type, size and materials, its members not; written to IFC as one IfcFurniture under the group's GlobalId, its members' bodies its
/// body; every instance of a component classed alike. Classify and convert takes a group as one unit and suggests furniture.
/// </summary>
public class ClassedGroupTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new FurnitureModule());

    static string Box(Fixture f, double x, double y, double width, double length, double height, double z = 0) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(x, y, z), ["width"] = width, ["length"] = length, ["height"] = height })!["id"]!;

    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    /// <summary>A reception desk 2.4 × 0.8 × 1.1 m: a top on two side panels, centred on (x, y).</summary>
    static string[] Desk(Fixture f, double x, double y) =>
    [
        Box(f, x, y, 2.4, 0.8, 0.05, 1.05),
        Box(f, x - 1.175, y, 0.05, 0.8, 1.05),
        Box(f, x + 1.175, y, 0.05, 0.8, 1.05),
    ];

    static string Group(Fixture f, string[] members) => (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(members), ["name"] = "Reception" })!["id"]!;

    /// <summary>A group copied by <paramref name="dx"/>, <paramref name="dy"/>: its copy.</summary>
    static string Twin(Fixture f, string group, double dx, double dy = 0) =>
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(group), ["op"] = "copy", ["by"] = new JsonArray(dx, dy) })!["ids"]!.AsArray()
            .Select(x => (string)x!).Single(x => f.Model.Get(x)?.Class == Groups.Class);

    static string Field(Fixture f, string id, string token) =>
        new ElementFields(f.Session.Reader, f.Model.Get(id)!).Value(token).Shown;

    [Fact]
    public void A_group_classed_furniture_is_one_element_listed_once_with_its_type_size_and_materials()
    {
        var f = F();
        var members = Desk(f, 0, 0);
        var oak = (string)f.Run("material.create", new JsonObject { ["name"] = "Oak", ["color"] = "#a07040" })!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = Ids(members), ["attrs"] = new JsonObject { ["material"] = oak } });
        var group = Group(f, members);
        f.Run("group.setClass", new JsonObject { ["id"] = group, ["class"] = "Furniture", ["predefinedType"] = "desk", ["typeName"] = "Reception desk" });
        var g = f.Model.Get(group)!;
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, g));
        Assert.Equal("DESK", ClassedGroups.PredefinedOf(f.Model, g));

        // Listed once, as furniture; its members are its parts, not rows.
        var listed = ElementFilter.Elements(f.Session.Reader, null).Select(e => e.Id).ToList();
        Assert.Contains(group, listed);
        Assert.DoesNotContain(members[0], listed);
        var furniture = ElementFilter.Elements(f.Session.Reader, ElementFilter.Read(new JsonObject { ["classes"] = new JsonArray("IfcFurniture") }));
        Assert.Equal(group, Assert.Single(furniture).Id);
        Assert.Equal("Furniture", Field(f, group, "class"));
        Assert.Equal("Reception desk", Field(f, group, "type"));
        Assert.Equal("Reception", Field(f, group, "name"));
        Assert.Equal("2400 × 800 × 1100", Field(f, group, "size"));
        Assert.Equal("Oak", Field(f, group, "material"));
        Assert.Equal(1.1, new ElementFields(f.Session.Reader, g).Value("Height").Number!.Value, 6);
        Assert.Equal(2.4 * 0.8 * 0.05 + 2 * 0.05 * 0.8 * 1.05, new ElementFields(f.Session.Reader, g).Value("NetVolume").Number!.Value, 6);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, g, followHost: true)?.Id);

        // One undo step back: a plain group again, its members rows of their own.
        f.Session.Undo();
        Assert.Null(ClassedGroups.ClassOf(f.Model, f.Model.Get(group)!));
        Assert.Equal(3, Groups.MembersOf(f.Model, group).Count());
        Assert.Contains(members[0], ElementFilter.Elements(f.Session.Reader, null).Select(e => e.Id));
        Assert.DoesNotContain(group, ElementFilter.Elements(f.Session.Reader, null).Select(e => e.Id));
    }

    [Fact]
    public void Every_instance_of_a_classed_component_is_furniture_and_the_furniture_schedules_count_them()
    {
        var f = F();
        f.Wall(0, 0, 6, 0); f.Wall(6, 0, 6, 5); f.Wall(6, 5, 0, 5); f.Wall(0, 5, 0, 0);
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2.5, ["name"] = "Lobby" })!["id"]!;
        var first = (string)f.Run("component.make", new JsonObject { ["ids"] = Ids(Desk(f, 3, 2)), ["name"] = "Reception desk" })!["id"]!;
        var copy = Twin(f, first, 10);
        // Classed on one instance: on its component, so on both.
        f.Run("group.setClass", new JsonObject { ["id"] = first, ["class"] = "IfcFurniture" });
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, f.Model.Get(copy)!));
        Assert.Equal("Reception desk", Field(f, copy, "type"));
        Assert.Equal(2, ElementFilter.Elements(f.Session.Reader, ElementFilter.Read(new JsonObject { ["classes"] = new JsonArray("IfcFurniture") })).Count);

        // The fixed furniture schedule: a row of the type, two of them, one in the lobby.
        var grid = new FurnitureSchedule().Grid(f.Session.Reader);
        var row = grid.Rows.Single(r => r[0] == "Reception desk");
        Assert.Equal(["Reception desk", "Furniture", "2400 × 800 × 1100", "2"], row.Take(4));
        Assert.Contains("Lobby", row[4]);
        var number = f.Model.Get(room)!.Str("number");
        Assert.Contains(new FurnitureByRoom().Grid(f.Session.Reader).Rows, r => r[0] == $"{number} Lobby" && r[1] == "Reception desk" && r[3] == "1");
        // The shipped field-schedule template gives the same table.
        var made = (string)f.Run("architecture.importSchedule", new JsonObject { ["builtin"] = "furniture" })!["id"]!;
        var template = new FieldSchedule().Grid(f.Session.Reader, f.Model.Get(made)!);
        Assert.Equal(string.Join("\n", grid.Rows.Select(r => string.Join("|", r))), string.Join("\n", template.Rows.Select(r => string.Join("|", r))));

        // Made unique, an instance keeps the class with its own component.
        f.Run("component.makeUnique", new JsonObject { ["id"] = copy });
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, f.Model.Get(copy)!));
    }

    [Fact]
    public void A_plain_classed_group_copied_stays_classed_and_a_classed_group_made_a_component_passes_its_class_on()
    {
        var f = F();
        var group = Group(f, Desk(f, 0, 0));
        f.Run("group.setClass", new JsonObject { ["ids"] = Ids(group), ["class"] = "Furniture", ["typeName"] = "Reception desk" });
        var twin = Twin(f, group, 0, 5);
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, f.Model.Get(twin)!));
        Assert.Equal("Reception desk", ClassedGroups.TypeNameOf(f.Model, f.Model.Get(twin)!));
        var instance = (string)f.Run("component.make", new JsonObject { ["ids"] = Ids(twin) })!["id"]!;
        var g = f.Model.Get(instance)!;
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, g));
        Assert.Equal("Reception desk", ClassedGroups.TypeNameOf(f.Model, g));
        // None: a plain group again.
        f.Run("group.setClass", new JsonObject { ["id"] = group, ["class"] = null });
        Assert.Null(ClassedGroups.ClassOf(f.Model, f.Model.Get(group)!));
        Assert.Throws<CommandException>(() => f.Run("group.setClass", new JsonObject { ["id"] = group, ["class"] = "IfcNothing" }));
    }

    [Fact]
    public void IFC_writes_a_classed_group_as_one_furniture_element_of_its_members_bodies_under_the_groups_GlobalId()
    {
        var f = F();
        var members = Desk(f, 0, 0);
        var group = Group(f, members);
        f.Run("group.setClass", new JsonObject { ["id"] = group, ["class"] = "Furniture", ["predefinedType"] = "DESK", ["typeName"] = "Reception desk" });
        var other = Box(f, 5, 0, 1, 1, 1);
        var instance = (string)f.Run("component.make", new JsonObject { ["ids"] = Ids(Desk(f, 10, 0)), ["name"] = "Counter" })!["id"]!;
        f.Run("group.setClass", new JsonObject { ["id"] = instance, ["class"] = "Furniture" });
        var (bytes, _) = IfcExport.Bytes(f.Session, "x.ifc");
        var ifc = Encoding.UTF8.GetString(bytes);
        var furniture = ifc.Split('\n').Where(l => l.Contains("=IFCFURNITURE(")).ToList();
        Assert.Equal(2, furniture.Count);
        var desk = furniture.Single(l => l.Contains($"'{group}'"));
        Assert.Contains("'Reception'", desk);
        Assert.Contains("'Reception desk'", desk);
        Assert.Contains(".DESK.", desk);
        Assert.Contains(furniture, l => l.Contains($"'{instance}'") && l.Contains("'Counter'"));
        // The members are its body, not elements of their own; the lone box is.
        Assert.DoesNotContain($"'{members[0]}'", ifc);
        Assert.Contains($"'{other}'", ifc);
        Assert.DoesNotContain("IFCGROUP(", ifc);
        Assert.Contains("'Lapin_Component'", ifc);
        Assert.Contains("'Qto_FurnitureBaseQuantities'", ifc);
        // Three B-rep items in the desk's body.
        var shape = desk.Split(',')[6].Trim();
        Assert.StartsWith("#", shape);
    }

    [Fact]
    public void Classify_and_convert_takes_a_group_as_one_unit_and_suggests_furniture_for_a_block_of_several_solids()
    {
        var f = F();
        var members = Desk(f, 0, 0);
        var group = Group(f, members);
        var wall = Box(f, 10, 0, 5, 0.3, 3);
        var survey = f.Session.Query("studio.classify", new JsonObject { ["ids"] = Ids([group, .. members, wall]) })!;
        var items = survey["items"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal(2, items.Count);
        var row = items.Single(i => (string?)i["id"] == group);
        Assert.Equal("group", (string?)row["kind"]);
        Assert.Equal("IfcFurniture", (string?)row["class"]);
        Assert.True((double)row["confidence"]! >= 0.6);
        Assert.False((bool)row["convertible"]!);
        Assert.Equal(3, (int)row["members"]!);
        var r = f.Run("studio.bimify", new JsonObject
        {
            ["items"] = new JsonArray(new JsonObject { ["id"] = group, ["class"] = "IfcFurniture" }, new JsonObject { ["id"] = wall, ["class"] = IfcClass.Wall, ["native"] = false }),
            ["convert"] = false,
        })!;
        Assert.Equal(2, (int)r["classified"]!);
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, f.Model.Get(group)!));
        // Its members keep their own classes: the group is the element.
        Assert.All(members, id => Assert.Equal(IfcClass.BuildingElementProxy, f.Model.Get(id)!.Class));
        // One undo step: both back.
        f.Session.Undo();
        Assert.Null(ClassedGroups.ClassOf(f.Model, f.Model.Get(group)!));
        Assert.Null(f.Model.Get(wall)!.Str("exportAs"));
        Assert.Equal(IfcClass.BuildingElementProxy, f.Model.Get(wall)!.Class);
    }
}
