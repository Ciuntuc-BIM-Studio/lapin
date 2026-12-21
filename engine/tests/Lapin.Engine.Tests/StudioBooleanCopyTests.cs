using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app reports #374 and #376 (decisions 4220–4224): a solid less another (Subtract) copied keeps what the user sees, the copy
/// cut by a copy of the cutting solid that cuts only and is not drawn; Copy, Mirror with a copy, an array and Copy to storeys
/// alike. Apply operation makes the result stand on its own, the cutting solid no longer needed. A wall whose top was reshaped
/// cuts a Studio solid by the top it has, not by the flat top of its height.
/// </summary>
public class StudioBooleanCopyTests
{
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static JsonArray P(params double[] uv) => new([.. Enumerable.Range(0, uv.Length / 2).Select(i => (JsonNode)new JsonArray(uv[2 * i], uv[2 * i + 1]))]);

    static string Cylinder(Fixture f, double x, double y, double z, double r, double h) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "cylinder", ["at"] = new JsonArray(x, y, z), ["radius"] = r, ["height"] = h })!["id"]!;

    /// <summary>Two overlapping cylinders, the second subtracted from the first: (fixture, target, tool, whole volume, cut volume).</summary>
    static (Fixture F, string Target, string Tool, double Whole, double Cut) Subtracted()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var target = Cylinder(f, 0, 0, 0, 1, 2);
        var tool = Cylinder(f, 1, 0, 0, 0.6, 2);
        var whole = Vol(f, target);
        f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = target, ["tools"] = Ids(tool) });
        var cut = Vol(f, target);
        Assert.True(cut < whole - 0.3);
        return (f, target, tool, whole, cut);
    }

    /// <summary>A body solid keeps its triangles rounded as they are stored: its volume within 0.01 %.</summary>
    static void Near(double expected, double actual) => Assert.True(Math.Abs(expected - actual) <= 1e-4 * expected, $"expected {expected}, got {actual}");

    static List<string> Made(JsonNode? r) => r!["ids"]!.AsArray().Select(x => (string)x!).ToList();

    [Fact]
    public void A_cut_solid_copied_alone_keeps_its_cut_by_a_copy_of_the_cutter_that_only_cuts()
    {
        var (f, target, tool, whole, cut) = Subtracted();
        var made = Made(f.Run("element.transform", new JsonObject { ["ids"] = Ids(target), ["op"] = "copy", ["by"] = new JsonArray(10, 0) }));
        var copy = made.Single(id => f.Model.Get(id)!.Str("shape") == "cylinder" && !StudioModule.IsVoid(f.Model.Get(id)!));
        Assert.Equal(cut, Vol(f, copy), 6);
        // Cut by a copy of the cutter of its own, which cuts only (not drawn, no element of its own); the original's untouched.
        var rel = Assert.Single(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements && x.Relating == copy);
        var copiedTool = Assert.Single(rel.Related);
        Assert.NotEqual(tool, copiedTool);
        Assert.True(StudioModule.IsVoid(f.Model.Get(copiedTool)!));
        Assert.Empty(f.Session.Geometry(copiedTool)!.Parts);
        Assert.False(StudioModule.IsVoid(f.Model.Get(tool)!));
        Assert.Equal(cut, Vol(f, target), 6);
        // The copy no longer needs the original cutter: deleting it gives the original back whole, the copy stays cut.
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(tool) });
        Assert.Equal(whole, Vol(f, target), 6);
        Assert.Equal(cut, Vol(f, copy), 6);
        // Moved, the copy carries its cutter with it.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(copy), ["op"] = "move", ["by"] = new JsonArray(0, 5) });
        Assert.Equal(cut, Vol(f, copy), 6);
        // One undo step each: back to before the copy.
        f.Session.Undo(); f.Session.Undo(); f.Session.Undo();
        Assert.Null(f.Model.Get(copy));
        Assert.Null(f.Model.Get(copiedTool));
        Assert.Equal(cut, Vol(f, target), 6);
    }

    [Fact]
    public void Copied_with_its_cutter_selected_the_cutter_copy_stays_a_solid_of_its_own()
    {
        var (f, target, tool, _, cut) = Subtracted();
        var made = Made(f.Run("element.transform", new JsonObject { ["ids"] = Ids(target, tool), ["op"] = "copy", ["by"] = new JsonArray(10, 0) }));
        Assert.Equal(2, made.Count(id => f.Model.Get(id) is { } e && e.Str("shape") == "cylinder"));
        Assert.DoesNotContain(made, id => f.Model.Get(id) is { } e && StudioModule.IsVoid(e));
        var rel = Assert.Single(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements && made.Contains(x.Relating));
        Assert.Equal(cut, Vol(f, rel.Relating), 6);
        Assert.NotEmpty(f.Session.Geometry(rel.Related[0])!.Parts);
    }

    [Fact]
    public void A_cut_solid_mirrored_as_a_copy_or_arrayed_keeps_its_cut_in_every_copy()
    {
        var (f, target, _, _, cut) = Subtracted();
        var mirrored = Made(f.Run("element.transform", new JsonObject { ["ids"] = Ids(target), ["op"] = "mirror", ["a"] = new JsonArray(5, -5), ["b"] = new JsonArray(5, 5), ["copy"] = true }));
        var m = mirrored.Single(id => !StudioModule.IsVoid(f.Model.Get(id)!) && f.Model.Get(id)!.Str("shape") == "cylinder");
        Assert.Equal(cut, Vol(f, m), 6);
        // The cut on the mirrored side: the copy's body is less on its side towards the mirror line's far side.
        Assert.True(f.Bounds(m).Min.X > 8.9);

        f.Run("element.array", new JsonObject { ["ids"] = Ids(target), ["count"] = 3, ["step"] = new JsonArray(0, 5, 0) });
        var cylinders = f.Model.OfClass(IfcClass.BuildingElementProxy).Where(e => e.Str("shape") == "cylinder" && !StudioModule.IsVoid(e) && f.Model.RelationsOf(e.Id, IfcClass.RelInterferesElements).Any(r => r.Relating == e.Id)).ToList();
        Assert.Equal(4, cylinders.Count);
        foreach (var c in cylinders) Assert.Equal(cut, Vol(f, c.Id), 6);
    }

    [Fact]
    public void Apply_operation_keeps_the_result_with_its_id_and_the_cutter_can_go()
    {
        var (f, target, tool, _, cut) = Subtracted();
        f.Run("studio.applyBoolean", new JsonObject { ["ids"] = Ids(target) });
        Assert.NotNull(f.Model.Get(target));
        Assert.Equal("body", f.Model.Get(target)!.Str("operation"));
        Assert.DoesNotContain(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements);
        Near(cut, Vol(f, target));
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(tool) });
        Near(cut, Vol(f, target));
        // A copy of it is the result too, with nothing else.
        var made = Made(f.Run("element.transform", new JsonObject { ["ids"] = Ids(target), ["op"] = "copy", ["by"] = new JsonArray(10, 0) }));
        Near(cut, Vol(f, Assert.Single(made)));
        // One undo step: the live operation and the cutter back.
        f.Session.Undo(); f.Session.Undo(); f.Session.Undo();
        Assert.Equal("primitive", f.Model.Get(target)!.Str("operation"));
        Assert.Single(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements && x.Relating == target);
    }

    [Fact]
    public void Apply_operation_takes_a_union_and_its_tools_go_with_it()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var target = Cylinder(f, 0, 0, 0, 1, 2);
        var tool = Cylinder(f, 1, 0, 0, 0.6, 2);
        f.Run("studio.boolean", new JsonObject { ["op"] = "union", ["target"] = target, ["tools"] = Ids(tool) });
        var united = Vol(f, target);
        f.Run("studio.applyBoolean", new JsonObject { ["ids"] = Ids(target) });
        Near(united, Vol(f, target));
        // A union's tool was drawn inside its target: it goes, or it would show again over the result.
        Assert.Null(f.Model.Get(tool));
    }

    [Fact]
    public void Apply_operation_refuses_a_wall_and_an_element_with_no_operation()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var c = Cylinder(f, 3, 0, 1, 0.5, 1);
        Assert.Throws<CommandException>(() => f.Run("studio.applyBoolean", new JsonObject { ["ids"] = Ids(c) }));
        f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = Ids(c) });
        Assert.Throws<CommandException>(() => f.Run("studio.applyBoolean", new JsonObject { ["ids"] = Ids(wall) }));
    }

    /// <summary>
    /// #376: a wall's top raised by its profile (3 m at its start, 5 m at its end) cuts a cylinder standing over its old 3 m top
    /// where the wall now is; a top lowered under a cylinder leaves it whole.
    /// </summary>
    [Fact]
    public void A_wall_with_a_reshaped_top_cuts_a_studio_solid_by_the_top_it_has()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var t = f.Bounds(wall).Max.Y - f.Bounds(wall).Min.Y;
        // Through the wall at x = 5, from 3.5 m to 4 m up: over the wall's height, under its new top (4.67 m there).
        var high = Cylinder(f, 5, 0, 3.5, 0.3, 0.5);
        var whole = Vol(f, high);
        Assert.Equal(whole, Vol(f, high), 9);
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 6, 5) });
        Assert.True(Vol(f, high) < whole - 0.5 * 0.5 * t, "the raised top cuts the cylinder");

        // Lowered to 1.5 m at its end: a cylinder at x = 5 from 2 m to 2.5 m is over the wall there, whole.
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 6, 1.5) });
        var low = Cylinder(f, 5, 0, 2, 0.3, 0.5);
        Assert.Equal(Vol(f, high), whole, 6);
        Assert.Equal(whole, Vol(f, low), 6);
    }

    /// <summary>#376: a cylinder subtracted from a wall whose top was reshaped makes a round hole through it, the wall still a wall.</summary>
    [Fact]
    public void A_cylinder_subtracted_from_a_reshaped_wall_cuts_a_round_hole_through_it()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 6, 5) });
        var before = Vol(f, wall);
        var t = f.Bounds(wall).Max.Y - f.Bounds(wall).Min.Y;
        // Upright through the wall, 1 m across and 1 m high: it takes about 1 m × 1 m of the wall's thickness out.
        var c = Cylinder(f, 3, 0, 1, 0.5, 1);
        f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = Ids(c) });
        Assert.True(Vol(f, wall) < before - 0.8 * t, "the hole is cut");
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Class);
    }
}
