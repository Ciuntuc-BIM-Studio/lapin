using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Several regions of a part's sketch at once (docs/plan-sketch-regions-parts.md §5, stage R2): EXTRUDE and REVOLVE on the open
/// sketch take regions picked by a point inside each, merged where they touch; New, A body each, Join, Cut and Intersect; the picks
/// are kept by their point and the ids of the sketch's shapes round them, found again after a dimension change; a region lost is a
/// Problem of the part, the other bodies still built.
/// </summary>
public sealed class PartRegionTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonArray P(double x, double y) => [x, y];
    static JsonArray P3(double x, double y, double z) => [x, y, z];
    static JsonObject Def(Fixture f, string instance) => Parts.DefOf(Parts.TypeOf(f.Model, f.Model.Get(instance)!))!;
    static List<JsonObject> Bodies(Fixture f, string instance) => [.. Def(f, instance)["bodies"]!.AsArray().OfType<JsonObject>()];
    static double BodyVol(Fixture f, string instance, string body) =>
        f.Session.Geometry(instance)!.Parts.Where(p => p.Key == $"part:{body}").Sum(p => Measure.Volume(p.Solid));
    static double Vol(Fixture f, string instance) => f.Session.Geometry(instance)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = J(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)), ["closed"] = true };
    static JsonObject Line(double x0, double y0, double x1, double y1) => new() { ["type"] = "line", ["a"] = P(x0, y0), ["b"] = P(x1, y1) };
    static JsonObject At(string board, double x, double y) => new() { ["viewId"] = board, ["point"] = P3(x, y, 0) };

    /// <summary>A part placed at the origin with an empty sketch "s1" on xy (its board's x, y the world's), and no body.</summary>
    static string Part(Fixture f)
    {
        var def = new JsonObject
        {
            ["sketches"] = J(new JsonObject { ["id"] = "base", ["name"] = "Base", ["plane"] = "xy", ["shapes"] = J(new JsonObject { ["id"] = "sq", ["type"] = "polyline", ["pts"] = J(P(10, 10), P(10.1, 10), P(10.1, 10.1), P(10, 10.1)), ["closed"] = true }) }),
            ["bodies"] = J(new JsonObject { ["name"] = "Base", ["sketch"] = "base", ["depth"] = 0.1 }),
        };
        var type = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Bracket", ["def"] = def })!["id"]!;
        var instance = (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = type, ["storeyId"] = f.Storey, ["at"] = P(0, 0) })!["id"]!;
        f.Run("studio.addPartSketch", new JsonObject { ["partId"] = instance, ["plane"] = "xy" });
        return instance;
    }

    static string Board(Fixture f, string instance, string sketch = "s1") =>
        (string)f.Run("studio.editPartSketch", new JsonObject { ["partId"] = instance, ["sketchId"] = sketch })!["viewId"]!;

    /// <summary>On the part's sketch: a 4 × 2 rectangle split by a line at x = 1, and a 1 × 1 square apart at x 6..7.</summary>
    static (Fixture F, string Part, string Board) Split()
    {
        var f = F();
        var part = Part(f);
        var board = Board(f, part);
        Draw(f, board, Rect(0, 0, 4, 2));
        Draw(f, board, Line(1, -1, 1, 3));
        Draw(f, board, Rect(6, 0, 7, 1));
        return (f, part, board);
    }

    [Fact]
    public void Both_halves_picked_on_the_part_s_sketch_make_one_body_of_the_whole_area()
    {
        var (f, part, board) = Split();
        var r = f.Run("studio.extrude", new JsonObject { ["regions"] = J(At(board, 0.5, 1), At(board, 3, 1)), ["depth"] = 0.5 })!;
        Assert.True((bool)r["inPart"]!);
        var body = (string)r["body"]!;
        Assert.Equal(8 * 0.5, BodyVol(f, part, body), 6);
        // The picks are kept by their point and the shapes round them, on the sketch the board was.
        var made = Bodies(f, part).Single(b => (string?)b["name"] == body);
        Assert.Equal("s1", (string?)made["sketch"]);
        var regions = made["regions"]!.AsArray();
        Assert.Equal(2, regions.Count);
        Assert.All(regions, x => Assert.NotEmpty(x!["ids"]!.AsArray()));
        Assert.Null(Views.Find(f.Model, board));
    }

    [Fact]
    public void A_body_each_gives_a_body_for_each_separate_outline_and_join_adds_to_the_body_before()
    {
        var (f, part, board) = Split();
        var before = Bodies(f, part).Count;
        var r = f.Run("studio.extrude", new JsonObject { ["regions"] = J(At(board, 0.5, 1), At(board, 3, 1), At(board, 6.5, 0.5)), ["depth"] = 1, ["mode"] = "each" })!;
        var names = r["bodies"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(2, names.Count);
        Assert.Equal(before + 2, Bodies(f, part).Count);
        Assert.Equal(8, BodyVol(f, part, names[0]), 6);
        Assert.Equal(1, BodyVol(f, part, names[1]), 6);
        // Cut: a region of a new sketch picked, cut from the body before it.
        var (g, gpart, gboard) = Split();
        g.Run("studio.extrude", new JsonObject { ["regions"] = J(At(gboard, 0.5, 1), At(gboard, 3, 1)), ["depth"] = 1 });
        var all = Vol(g, gpart);
        var board2 = Board(g, gpart);
        g.Run("studio.extrude", new JsonObject { ["regions"] = J(At(board2, 0.5, 1)), ["depth"] = 1, ["mode"] = "cut" });
        Assert.Equal(all - 2, Vol(g, gpart), 4);
    }

    [Fact]
    public void A_dimension_changed_moves_the_line_and_the_picks_are_found_again()
    {
        var (f, part, board) = Split();
        var body = (string)f.Run("studio.extrude", new JsonObject { ["regions"] = J(At(board, 3, 1)), ["depth"] = 1 })!["body"]!;
        Assert.Equal(6, BodyVol(f, part, body), 6);
        // The split moved from x = 1 to x = 3.5: the right region is 0.5 wide now; its point (3, 1) is in the left one, so it is
        // found again by the shapes round it, not by its point.
        var shapes = (JsonArray)PartSketches.Find(Def(f, part), "s1")!["shapes"]!.DeepClone();
        var line = shapes.OfType<JsonObject>().Single(s => (string?)s["type"] == "line");
        line["a"] = P(3.5, -1); line["b"] = P(3.5, 3);
        f.Run("studio.partSketchSetShapes", new JsonObject { ["partId"] = part, ["sketchId"] = "s1", ["shapes"] = shapes });
        Assert.Equal(0.5 * 2, BodyVol(f, part, body), 6);
    }

    [Fact]
    public void A_region_lost_is_a_problem_of_the_part_and_its_other_bodies_are_still_built()
    {
        var (f, part, board) = Split();
        var body = (string)f.Run("studio.extrude", new JsonObject { ["regions"] = J(At(board, 6.5, 0.5)), ["depth"] = 1 })!["body"]!;
        Assert.Equal(1, BodyVol(f, part, body), 6);
        // The square apart deleted from the sketch: its region is lost.
        var shapes = (JsonArray)PartSketches.Find(Def(f, part), "s1")!["shapes"]!.DeepClone();
        var square = shapes.OfType<JsonObject>().Single(s => (string?)s["type"] == "polyline" && (double)s["pts"]![0]![0]! >= 5.9);
        shapes.Remove(square);
        f.Run("studio.partSketchSetShapes", new JsonObject { ["partId"] = part, ["sketchId"] = "s1", ["shapes"] = shapes });
        var g = f.Session.Geometry(part)!;
        Assert.Contains(g.Diagnostics ?? [], d => d.Contains("lost", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, BodyVol(f, part, body), 6);
        Assert.True(BodyVol(f, part, "Base") > 0);
    }

    [Fact]
    public void Revolve_takes_several_regions_too()
    {
        var (f, part, board) = Split();
        // The two halves of the rectangle (x 0..4, y 0..2) turned 360° about the sketch's v axis (x = 0): a cylinder r 4, h 2.
        var r = f.Run("studio.revolve", new JsonObject { ["regions"] = J(At(board, 0.5, 1), At(board, 3, 1)), ["axis"] = "v", ["angle"] = 360 })!;
        var body = (string)r["body"]!;
        Assert.Equal(Math.PI * 16 * 2, BodyVol(f, part, body), 1);
    }

    [Fact]
    public void Loft_takes_neighbouring_regions_as_its_first_profile()
    {
        // Stage R4: the two halves of the 4 × 2 rectangle merged, lofted to a 4 × 2 rectangle 1 m up: a 4 × 2 × 1 block.
        var (f, part, board) = Split();
        f.Run("studio.addPartSketch", new JsonObject { ["partId"] = part, ["plane"] = "xy", ["offset"] = J(0, 0, 1) });
        var sketches = PartSketches.SketchesOf(Def(f, part)).OfType<JsonObject>().Select(s => (string)s["id"]!).ToList();
        var top = sketches[^1];
        var shapes = J(new JsonObject { ["id"] = "q1", ["type"] = "polyline", ["pts"] = J(P(0, 0), P(4, 0), P(4, 2), P(0, 2)), ["closed"] = true });
        f.Run("studio.partSketchSetShapes", new JsonObject { ["partId"] = part, ["sketchId"] = top, ["shapes"] = shapes });
        var board2 = Views.Find(f.Model, board) == null ? Board(f, part) : board;
        var r = f.Run("studio.loft", new JsonObject { ["regions"] = J(At(board2, 0.5, 1), At(board2, 3, 1)), ["profileSketchIds"] = J(top) })!;
        Assert.Equal(8, BodyVol(f, part, (string)r["body"]!), 4);
    }
}
