using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// element.setParam on a placed part (the film findings of 06.12.2026): a name that is one of its part's parameters sets this
/// object's own value, as studio.setPartValues does, in one undo step; a name that is one of the element's fields (its material)
/// is refused with the command that changes it, never with "A new parameter needs its kind".
/// </summary>
public sealed class SetParamOnPartsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static string Carcass(Fixture f)
    {
        var type = (string)f.Run("studio.addBuiltinPart", O(("keys", new JsonArray("cabinet-carcass"))))!["ids"]!.AsArray()[0]!;
        return (string)f.Run("studio.placePart", O(("typeId", type), ("storeyId", f.Storey), ("at", new JsonArray(0, 0))))!["id"]!;
    }

    [Fact]
    public void A_part_parameter_by_key_or_label_sets_the_objects_own_value_in_one_undo_step()
    {
        var f = F();
        var id = Carcass(f);
        f.Run("element.setParam", O(("ids", new JsonArray(id)), ("name", "W"), ("value", 0.8)));
        var e = f.Model.Get(id)!;
        Assert.Equal(0.8, (double)e.Attrs["values"]!["W"]!, 9);
        Assert.Null(e.Attrs["params"]);
        Assert.Equal(0.8, f.Bounds(id).Max.X - f.Bounds(id).Min.X, 3);
        f.Run("element.setParam", O(("ids", new JsonArray(id)), ("name", "Height"), ("value", 0.9)));
        Assert.Equal(0.9, (double)f.Model.Get(id)!.Attrs["values"]!["H"]!, 9);
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.Attrs["values"]!["H"]);
        Assert.Equal(0.8, (double)f.Model.Get(id)!.Attrs["values"]!["W"]!, 9);
        // Out of what the part takes: refused as setPartValues refuses it, nothing changed.
        Assert.ThrowsAny<Exception>(() => f.Run("element.setParam", O(("ids", new JsonArray(id)), ("name", "W"), ("value", "wide"))));
        // A name the part has no parameter for is the user's own parameter, as on any element.
        f.Run("element.setParam", O(("ids", new JsonArray(id)), ("name", "Supplier"), ("kind", "text"), ("value", "Joinery Ltd")));
        Assert.Equal("Joinery Ltd", (string)f.Model.Get(id)!.Attrs["params"]!.AsArray().Single()!["value"]!);
    }

    [Fact]
    public void A_field_given_to_setParam_is_refused_with_the_command_that_changes_it()
    {
        var f = F();
        var id = Carcass(f);
        var m = f.Run("material.create", O(("name", "Birch plywood")))!;
        var ex = Assert.ThrowsAny<Exception>(() => f.Run("element.setParam", O(("ids", new JsonArray(id)), ("name", "material"), ("value", "Birch plywood"))));
        Assert.Contains("element.update", ex.Message);
        Assert.DoesNotContain("needs its kind", ex.Message);
        // That command does it.
        f.Run("element.update", O(("id", id), ("attrs", O(("material", (string)m["id"]!)))));
        Assert.Equal((string)m["id"]!, f.Model.Get(id)!.Str("material"));
        // A name that is neither still asks for its kind.
        var wall = f.Wall(0, 2, 4, 2);
        Assert.Contains("needs its kind", Assert.ThrowsAny<Exception>(() => f.Run("element.setParam", O(("ids", new JsonArray(wall)), ("name", "Supplier"), ("value", "x")))).Message);
    }
}
