using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// An array as a parametric group (decision 1183, Ionuț's of 05.12.2026), stage 1 in the engine: what changes on the original
/// (its sizes, its type, its properties, its layer usage) reaches every copy that still had what the original had, in the same
/// undo step; a copy changed on its own keeps its change, key by key; where each copy is stays its own (a join or an edit
/// that moved the original's end does not move the copies'). Nothing new is stored, so an array of an older build does it too.
/// </summary>
public class ArrayParametricTests
{
    static JsonArray Ids(params string[] ids) => new(ids.Select(x => (JsonNode)x).ToArray());
    static Vec2 V(JsonNode? n) => Args.PointOf(n);
    static List<string> Items(Fixture f, string arr) => Arrays.Items(f.Model.Get(arr)!).Select(i => i.Ids.Single()).ToList();
    static double Thick(Fixture f, string id) => f.Model.Get(id)!.Num("thickness");

    static (Fixture F, string Array, List<string> Ids) Row()
    {
        var f = new Fixture(new ArchitectureModule());
        var src = f.Wall(0, 0, 0, 2);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(src), ["count"] = 4, ["step"] = new JsonArray(3, 0, 0) })!["array"]!;
        return (f, arr, Items(f, arr));
    }

    [Fact]
    public void The_original_made_thicker_makes_every_copy_thicker_in_one_undo_step()
    {
        var (f, arr, ids) = Row();
        var was = Thick(f, ids[1]);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["thickness"] = 0.4, ["height"] = 2.5 });
        Assert.All(ids, id => Assert.Equal(0.4, Thick(f, id), 6));
        Assert.All(ids, id => Assert.Equal(2.5, f.Model.Get(id)!.Num("height"), 6));
        // Still where the rule put them, the same ids.
        Assert.Equal(ids, Items(f, arr));
        Assert.All(ids.Select((id, i) => (id, i)), x => Assert.Equal(3.0 * x.i, V(f.Model.Get(x.id)!.Attrs["start"]).X, 6));
        f.Session.Undo();
        Assert.All(ids, id => Assert.Equal(was, Thick(f, id), 6));
    }

    [Fact]
    public void A_copy_changed_on_its_own_keeps_its_change_and_takes_the_rest()
    {
        var (f, _, ids) = Row();
        // The third copy made thinner by hand: an override.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[2], ["thickness"] = 0.1 });
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["thickness"] = 0.4, ["height"] = 2.5 });
        Assert.Equal(0.4, Thick(f, ids[1]), 6);
        Assert.Equal(0.1, Thick(f, ids[2]), 6);
        // What it did not change on its own it takes.
        Assert.Equal(2.5, f.Model.Get(ids[2])!.Num("height"), 6);
        // A copy's change reaches nothing else.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[1], ["height"] = 4 });
        Assert.Equal(2.5, f.Model.Get(ids[0])!.Num("height"), 6);
        Assert.Equal(2.5, f.Model.Get(ids[3])!.Num("height"), 6);
    }

    [Fact]
    public void The_original_s_type_reaches_the_copies_that_had_its_type()
    {
        var (f, _, ids) = Row();
        var brick = f.Type("Brick", ("Brick", 0.25, true));
        var block = f.Type("Block", ("Block", 0.3, true));
        f.Run("architecture.setWallType", new JsonObject { ["id"] = ids[3], ["typeId"] = block });
        Assert.Equal(block, f.Model.RelatingOf(ids[3], IfcClass.RelDefinesByType)?.Id);
        var before = f.Model.RelatingOf(ids[1], IfcClass.RelDefinesByType)?.Id;
        f.Run("architecture.setWallType", new JsonObject { ["id"] = ids[0], ["typeId"] = brick });
        Assert.Equal(brick, f.Model.RelatingOf(ids[0], IfcClass.RelDefinesByType)?.Id);
        Assert.Equal(brick, f.Model.RelatingOf(ids[1], IfcClass.RelDefinesByType)?.Id);
        Assert.Equal(brick, f.Model.RelatingOf(ids[2], IfcClass.RelDefinesByType)?.Id);
        // The one given another type by hand keeps it.
        Assert.Equal(block, f.Model.RelatingOf(ids[3], IfcClass.RelDefinesByType)?.Id);
        f.Session.Undo();
        Assert.Equal(before, f.Model.RelatingOf(ids[1], IfcClass.RelDefinesByType)?.Id);
    }

    /// <summary>The same type change sent as a batch's step (Match Properties, grips, a script's batch) reaches the copies too (audit 24.12.2026, E9).</summary>
    [Fact]
    public void The_original_s_type_given_in_a_batch_reaches_the_copies()
    {
        var (f, _, ids) = Row();
        var brick = f.Type("Brick", ("Brick", 0.25, true));
        var before = f.Model.RelatingOf(ids[1], IfcClass.RelDefinesByType)?.Id;
        f.Run("edit.batch", new JsonObject
        {
            ["steps"] = new JsonArray(
                new JsonObject { ["command"] = "architecture.setWallType", ["args"] = new JsonObject { ["id"] = ids[0], ["typeId"] = brick } },
                new JsonObject { ["command"] = "architecture.updateWall", ["args"] = new JsonObject { ["id"] = ids[0], ["height"] = 2.6 } }),
        });
        Assert.All(ids, id => Assert.Equal(brick, f.Model.RelatingOf(id, IfcClass.RelDefinesByType)?.Id));
        f.Session.Undo();
        Assert.Equal(before, f.Model.RelatingOf(ids[1], IfcClass.RelDefinesByType)?.Id);
    }

    [Fact]
    public void Where_the_original_is_stays_its_own()
    {
        var (f, _, ids) = Row();
        var ends = ids.Skip(1).Select(id => V(f.Model.Get(id)!.Attrs["end"])).ToList();
        // Its end drawn out: the copies stay as long as they were.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 5 });
        Assert.Equal(ends, ids.Skip(1).Select(id => V(f.Model.Get(id)!.Attrs["end"])));
        // Moved: the copies stay too (a copy moved by hand keeps its offset; so does the original).
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(ids[0]), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        Assert.Equal(ends, ids.Skip(1).Select(id => V(f.Model.Get(id)!.Attrs["end"])));
    }

    [Fact]
    public void An_array_saved_before_opens_and_its_original_still_reaches_the_copies()
    {
        var (f, arr, ids) = Row();
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = Lapin.Package.LapinPackage.Read(ms);
        var g = new Fixture(new ArchitectureModule());
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        g.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["thickness"] = 0.35 });
        Assert.All(ids, id => Assert.Equal(0.35, Thick(g, id), 6));
        Assert.Equal(ids, Items(g, arr));
    }
}
