using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Types and parts made by mistake taken out (forum topic 451, items 3 and 4): a device type deleted from Device types…, refused
/// while devices are of it unless another type of its role takes them; a part deleted from the Library, refused while objects
/// are of it or a device type is drawn with it unless another part takes its place; unused parts purged at once. Each one step.
/// </summary>
public sealed class MepTypeDeletionTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule(), new StudioModule());

    static JsonArray J(params object[] xs) => new([.. xs.Select(x => x switch { JsonNode n => n, double d => JsonValue.Create(d), int i => JsonValue.Create(i), _ => (JsonNode)JsonValue.Create((string)x)! })]);

    static string Part(Fixture f, string name, double depth = 0.8) => (string)f.Run("studio.createPart", new JsonObject
    {
        ["name"] = name,
        ["def"] = new JsonObject
        {
            ["params"] = J(new JsonObject { ["key"] = "W", ["label"] = "Width", ["default"] = 0.6 }),
            ["bodies"] = J(new JsonObject { ["name"] = "Box", ["plane"] = "xy", ["points"] = J(J(0, 0), J("W", 0), J("W", 0.25), J(0, 0.25)), ["depth"] = depth }),
        },
    })!["id"]!;

    static string Device(Fixture f, string kindOrType, double x, bool typed = false)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0.4 };
        a[typed ? "typeId" : "kind"] = kindOrType;
        return (string)f.Run("mep.placeDevice", a)!["id"]!;
    }

    static string? TypeOf(Fixture f, string id) => DeviceTypes.TypeOf(f.Model, f.Model.Get(id)!)?.Id;

    [Fact]
    public void A_device_type_nothing_uses_is_deleted_in_one_step()
    {
        var f = F();
        var t = (string)f.Run("mep.createDeviceType", new JsonObject { ["kind"] = "dimmer", ["name"] = "ToBeDeleted" })!["id"]!;
        f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = t });
        Assert.Null(f.Model.Get(t));
        f.Session.Undo();
        Assert.Equal("ToBeDeleted", f.Model.Get(t)!.Name);
    }

    [Fact]
    public void A_device_type_in_use_is_refused_unless_a_type_of_its_role_takes_its_devices()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var a = Device(f, "socket", 1);
        var b = Device(f, "socket", 2);
        var old = TypeOf(f, a)!;
        Assert.Equal(old, TypeOf(f, b));
        var e = Assert.ThrowsAny<Exception>(() => f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = old }));
        Assert.Contains("2 device", e.Message);
        Assert.NotNull(f.Model.Get(old));
        // A type of another role cannot take them.
        var light = (string)f.Run("mep.createDeviceType", new JsonObject { ["kind"] = "downlight" })!["id"]!;
        Assert.ThrowsAny<Exception>(() => f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = old, ["replaceWith"] = light }));
        Assert.NotNull(f.Model.Get(old));
        // Another socket type takes both, the old one goes: one step, undone whole.
        var other = (string)f.Run("mep.createDeviceType", new JsonObject { ["kind"] = "doubleSocket", ["name"] = "Double" })!["id"]!;
        f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = old, ["replaceWith"] = other });
        Assert.Null(f.Model.Get(old));
        Assert.Equal(other, TypeOf(f, a));
        Assert.Equal(other, TypeOf(f, b));
        // The devices keep their ids, and follow their new type (two sockets on the plate).
        Assert.Equal(2, ((IQueryContext)f.Session.Reader).Geometry(a)!.Parts.Count(p => p.Key?.StartsWith("socket:") == true));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(old));
        Assert.Equal(old, TypeOf(f, a));
        // Not itself, nor something that is not a device type.
        Assert.ThrowsAny<Exception>(() => f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = old, ["replaceWith"] = old }));
        Assert.ThrowsAny<Exception>(() => f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = a }));
    }

    [Fact]
    public void A_part_a_device_type_is_drawn_with_is_refused_naming_the_type_and_another_part_can_take_its_place()
    {
        var f = F();
        var part = Part(f, "Cabinet");
        var type = (string)f.Run("mep.deviceTypeFromPart", new JsonObject { ["partId"] = part, ["role"] = "panel", ["name"] = "Cabinet node" })!["id"]!;
        var e = Assert.ThrowsAny<Exception>(() => f.Run("studio.deletePart", new JsonObject { ["id"] = part }));
        Assert.Contains("Cabinet node", e.Message);
        Assert.ThrowsAny<Exception>(() => f.Run("element.delete", new JsonObject { ["ids"] = J(part) }));
        Assert.NotNull(f.Model.Get(part));
        // Another part takes its place in the type: the type is drawn with it, the first part goes.
        var other = Part(f, "Cabinet 2", 1.2);
        f.Run("studio.deletePart", new JsonObject { ["id"] = part, ["replaceWith"] = other });
        Assert.Null(f.Model.Get(part));
        Assert.Equal(other, (string?)f.Model.Get(type)!.Attrs["spec"]?["part"]);
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(part));
        Assert.Equal(part, (string?)f.Model.Get(type)!.Attrs["spec"]?["part"]);
        // The type deleted first, the part goes too.
        f.Run("mep.deleteDeviceType", new JsonObject { ["id"] = type });
        f.Run("studio.deletePart", new JsonObject { ["id"] = part });
        Assert.Null(f.Model.Get(part));
    }

    [Fact]
    public void A_placed_part_is_refused_unless_another_part_takes_its_objects_which_keep_their_ids()
    {
        var f = F();
        var part = Part(f, "Box A");
        var placed = (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(1, 1) })!["id"]!;
        var e = Assert.ThrowsAny<Exception>(() => f.Run("studio.deletePart", new JsonObject { ["id"] = part }));
        Assert.Contains("1 object", e.Message);
        var other = Part(f, "Box B", 1.2);
        f.Run("studio.deletePart", new JsonObject { ["id"] = part, ["replaceWith"] = other });
        Assert.Null(f.Model.Get(part));
        Assert.Equal(other, f.Model.RelatingOf(placed, IfcClass.RelDefinesByType)?.Id);
        // Built from its new part: 1.2 high.
        Assert.Equal(1.2, f.Bounds(placed).Max.Z - f.Bounds(placed).Min.Z, 6);
    }

    [Fact]
    public void Purge_unused_parts_takes_out_every_part_nothing_uses_in_one_step()
    {
        var f = F();
        var used = Part(f, "Placed");
        f.Run("studio.placePart", new JsonObject { ["typeId"] = used, ["storeyId"] = f.Storey, ["at"] = J(1, 1) });
        var body = Part(f, "Body of a node");
        f.Run("mep.deviceTypeFromPart", new JsonObject { ["partId"] = body, ["role"] = "panel" });
        var a = Part(f, "ToBeDeleted");
        var b = Part(f, "_ToBeDeleted");
        var r = f.Run("studio.purgeParts", new JsonObject())!;
        Assert.Equal(["ToBeDeleted", "_ToBeDeleted"], r["removed"]!.AsArray().Select(x => (string)x!).Order().ToArray());
        Assert.Null(f.Model.Get(a));
        Assert.Null(f.Model.Get(b));
        Assert.NotNull(f.Model.Get(used));
        Assert.NotNull(f.Model.Get(body));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(a));
        Assert.NotNull(f.Model.Get(b));
    }
}
