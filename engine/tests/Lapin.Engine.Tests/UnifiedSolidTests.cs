using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// 3D commands from the same lines in every place (docs/plan-unified-modelling.md §4.4, stage U5, decision 3803): Extrude,
/// Revolve and Loft take the same arguments in the model and in the Parts editor, and the place decides what is made: a Studio
/// solid in the model, a body of the part on the part's sketch board (the sketch written back first, one undo step). The volumes
/// are the same either way; the booleans on a part's bodies make them Cut, Join or Intersect, as Studio's live booleans do between
/// solids, with the same volumes.
/// </summary>
public sealed class UnifiedSolidTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonArray P(double x, double y) => [x, y];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static double BodyVol(Fixture f, string instance, string body) =>
        f.Session.Geometry(instance)!.Parts.Where(p => p.Key == $"part:{body}").Sum(p => Measure.Volume(p.Solid));
    static JsonObject Def(Fixture f, string instance) => Parts.DefOf(Parts.TypeOf(f.Model, f.Model.Get(instance)!))!;
    static JsonArray Bodies(Fixture f, string instance) => Def(f, instance)["bodies"]!.AsArray();

    static JsonObject Poly(params (double X, double Y)[] pts) => new()
    {
        ["type"] = "polyline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)P(p.X, p.Y))]), ["closed"] = true,
    };
    static JsonObject Rect(double x0, double y0, double x1, double y1) => Poly((x0, y0), (x1, y0), (x1, y1), (x0, y1));
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static string Line(Fixture f, string view, double x0, double y0, double x1, double y1) =>
        Draw(f, view, new JsonObject { ["type"] = "line", ["a"] = P(x0, y0), ["b"] = P(x1, y1) });

    /// <summary>A level reference plane at height z (its x, y the world's).</summary>
    static string Plane(Fixture f, double z) =>
        Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(new JsonArray(0, 0, z), new JsonArray(1, 0, z), new JsonArray(0, 1, z)) }));

    /// <summary>A placed part with a small base body far off, and an empty sketch "s1" on its xy plane (what the Sketch tool adds).</summary>
    static string PartWithSketch(Fixture f, JsonArray? more = null)
    {
        var sketches = J(new JsonObject { ["id"] = "base", ["name"] = "Base", ["plane"] = "xy", ["shapes"] = J(new JsonObject { ["id"] = "sq", ["type"] = "polyline", ["pts"] = J(P(10, 10), P(10.1, 10), P(10.1, 10.1), P(10, 10.1)), ["closed"] = true }) });
        foreach (var s in more ?? []) sketches.Add(s!.DeepClone());
        var def = new JsonObject
        {
            ["sketches"] = sketches,
            ["bodies"] = J(new JsonObject { ["name"] = "Base", ["sketch"] = "base", ["depth"] = 0.1 }),
        };
        var type = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Bracket", ["def"] = def })!["id"]!;
        var instance = (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = type, ["storeyId"] = f.Storey, ["at"] = P(0, 0) })!["id"]!;
        if (more == null) f.Run("studio.addPartSketch", new JsonObject { ["partId"] = instance, ["plane"] = "xy" });
        return instance;
    }

    static string Board(Fixture f, string instance, string sketch = "s1") =>
        (string)f.Run("studio.editPartSketch", new JsonObject { ["partId"] = instance, ["sketchId"] = sketch })!["viewId"]!;

    [Fact]
    public void An_extrusion_has_the_same_volume_made_in_the_model_and_in_the_Parts_editor()
    {
        var f = F();
        // The model: a 1 × 0.5 rectangle with a 0.2 × 0.2 hole, pushed 0.4 m: (0.5 − 0.04) × 0.4 = 0.184 m³.
        var plane = Plane(f, 0);
        var outer = Draw(f, plane, Rect(0, 0, 1, 0.5));
        Draw(f, plane, Rect(0.4, 0.15, 0.6, 0.35));
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = outer, ["depth"] = 0.4 }));
        Assert.Equal(0.184, Vol(f, solid), 9);

        // The Parts editor: the same lines on the part's sketch board, the same command and arguments.
        var part = PartWithSketch(f);
        var board = Board(f, part);
        var profile = Draw(f, board, Rect(0, 0, 1, 0.5));
        Draw(f, board, Rect(0.4, 0.15, 0.6, 0.35));
        var before = Bodies(f, part).Count;
        var r = f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 0.4 })!;
        Assert.True((bool)r["inPart"]!);
        var body = (string)r["body"]!;
        Assert.Equal("Body 2", body);
        // A body of the part, not a Studio solid of the model; the board written back and closed.
        Assert.Equal(before + 1, Bodies(f, part).Count);
        Assert.Single(f.Model.OfClass("IfcBuildingElementProxy"), e => e.Str("operation") == "extrude");
        Assert.Null(Views.Find(f.Model, board));
        Assert.Equal(Vol(f, solid), BodyVol(f, part, body), 9);
        // The sketch kept the shapes, their ids the body names.
        var sketch = PartSketches.Find(Def(f, part), "s1")!;
        Assert.Equal(2, sketch["shapes"]!.AsArray().Count);
        Assert.Equal((string)r["shape"]!, (string)Bodies(f, part)[^1]!["shape"]!);
        var placedId = f.Model.Get(part)!.Id;

        // One undo step: the body gone, the board open again with its lines; the placed part's id kept throughout.
        f.Session.Undo();
        Assert.Equal(before, Bodies(f, part).Count);
        Assert.NotNull(Views.Find(f.Model, board));
        Assert.Equal(2, Drafts.On(f.Model, board).Count());
        Assert.Equal(placedId, f.Model.Get(part)!.Id);
    }

    [Fact]
    public void Join_cut_and_intersect_are_keywords_of_the_same_extrusion_in_the_Parts_editor()
    {
        var f = F();
        var part = PartWithSketch(f);
        var board = Board(f, part);
        var a = Draw(f, board, Rect(0, 0, 1, 1));
        f.Run("studio.extrude", new JsonObject { ["profileId"] = a, ["depth"] = 1 });
        Assert.Equal(1, BodyVol(f, part, "Body 2"), 9);
        // A second sketch, a 0.5 square over the first's corner, extruded 1 m as a cut: 1 − 0.25 × 0.25 = 0.9375 m³ left.
        f.Run("studio.addPartSketch", new JsonObject { ["partId"] = part, ["plane"] = "xy" });
        var b = Draw(f, Board(f, part, "s2"), Rect(0.75, 0.75, 1.25, 1.25));
        f.Run("studio.extrude", new JsonObject { ["profileId"] = b, ["depth"] = 1, ["mode"] = "cut", ["of"] = "Body 2" });
        Assert.Equal(0.9375, BodyVol(f, part, "Body 2"), 6);
        f.Session.Undo();
        f.Run("studio.extrude", new JsonObject { ["profileId"] = b, ["depth"] = 1, ["mode"] = "join" });
        Assert.Equal(1.1875, BodyVol(f, part, "Body 2"), 6);
        f.Session.Undo();
        f.Run("studio.extrude", new JsonObject { ["profileId"] = b, ["depth"] = 1, ["mode"] = "intersect" });
        Assert.Equal(0.0625, BodyVol(f, part, "Body 2"), 6);
        Assert.Throws<CommandException>(() => f.Run("studio.extrude", new JsonObject { ["partId"] = part, ["sketchId"] = "s2", ["depth"] = 1, ["mode"] = "glue" }));
    }

    [Fact]
    public void A_revolution_has_the_same_volume_made_in_the_model_and_in_the_Parts_editor()
    {
        var f = F();
        // A 0.5 × 1 rectangle 1 m off its axis, turned all the way round: π (1.5² − 1²) × 1 = 3.93 m³ (by the chord rule).
        var plane = Plane(f, 0);
        var profile = Draw(f, plane, Rect(1, 0, 1.5, 1));
        var axis = Line(f, plane, 0, 0, 0, 1);
        var solid = Id(f.Run("studio.revolve", new JsonObject { ["profileId"] = profile, ["axisId"] = axis, ["angle"] = 360 }));
        var model = Vol(f, solid);
        Assert.Equal(Math.PI * 1.25, model, 1);

        var part = PartWithSketch(f);
        var board = Board(f, part);
        var p2 = Draw(f, board, Rect(1, 0, 1.5, 1));
        var a2 = Line(f, board, 0, 0, 0, 1);
        var r = f.Run("studio.revolve", new JsonObject { ["profileId"] = p2, ["axisId"] = a2, ["angle"] = 360 })!;
        Assert.Equal(model, BodyVol(f, part, (string)r["body"]!), 9);
        // The axis is the line it became in the sketch.
        Assert.Equal(PartSketches.Find(Def(f, part), "s1")!["shapes"]!.AsArray().Select(s => (string)s!["id"]!).Last(), (string)Bodies(f, part)[^1]!["axis"]!);
        // Half way round: half the volume, either way.
        f.Session.Undo();
        var half = f.Run("studio.revolve", new JsonObject { ["profileId"] = p2, ["axisId"] = a2, ["angle"] = 180 })!;
        var other = Plane(f, 5);
        var halfModel = Id(f.Run("studio.revolve", new JsonObject { ["profileId"] = Draw(f, other, Rect(1, 0, 1.5, 1)), ["axisId"] = Line(f, other, 0, 0, 0, 1), ["angle"] = 180 }));
        Assert.Equal(Vol(f, halfModel), BodyVol(f, part, (string)half["body"]!), 9);
        Assert.Equal(model / 2, BodyVol(f, part, (string)half["body"]!), 2);
    }

    [Fact]
    public void A_loft_has_the_same_volume_made_in_the_model_and_in_the_Parts_editor()
    {
        var f = F();
        // A 1 × 1 square at z = 0 to a 0.5 × 0.5 one centred over it at z = 1: a frustum, 1/3 (1 + 0.25 + 0.5) = 0.5833 m³.
        var bottom = Draw(f, Plane(f, 0), Rect(0, 0, 1, 1));
        var top = Draw(f, Plane(f, 1), Rect(0.25, 0.25, 0.75, 0.75));
        var solid = Id(f.Run("studio.loft", new JsonObject { ["profileId"] = bottom, ["profileIds"] = J(bottom, top) }));
        Assert.Equal(1.75 / 3, Vol(f, solid), 6);

        // The part: the same two squares on two sketches of it, the top one 1 m up; the loft named by its sketches.
        var part = PartWithSketch(f, J(
            new JsonObject { ["id"] = "s1", ["name"] = "Bottom", ["plane"] = "xy", ["shapes"] = J(new JsonObject { ["id"] = "p1", ["type"] = "polyline", ["pts"] = J(P(0, 0), P(1, 0), P(1, 1), P(0, 1)), ["closed"] = true }) },
            new JsonObject { ["id"] = "s2", ["name"] = "Top", ["plane"] = "xy", ["offset"] = J(0, 0, 1), ["shapes"] = J(new JsonObject { ["id"] = "p1", ["type"] = "polyline", ["pts"] = J(P(0.25, 0.25), P(0.75, 0.25), P(0.75, 0.75), P(0.25, 0.75)), ["closed"] = true }) }));
        var r = f.Run("studio.loft", new JsonObject { ["partId"] = part, ["sketchId"] = "s1", ["profileSketchIds"] = J("s2") })!;
        Assert.Equal(Vol(f, solid), BodyVol(f, part, (string)r["body"]!), 9);
        // From the bottom sketch's board too: the profile drafted there, the other sketch named.
        f.Session.Undo();
        var board = Board(f, part);
        var p = Drafts.On(f.Model, board).Single().Id;
        var r2 = f.Run("studio.loft", new JsonObject { ["profileId"] = p, ["profileSketchIds"] = J("s2") })!;
        Assert.Equal(Vol(f, solid), BodyVol(f, part, (string)r2["body"]!), 9);
        Assert.Equal("p1", (string)Bodies(f, part)[^1]!["shape"]!);
        Assert.Throws<CommandException>(() => f.Run("studio.loft", new JsonObject { ["partId"] = part, ["sketchId"] = "s1" }));
    }

    [Fact]
    public void The_booleans_give_the_same_volumes_between_solids_in_the_model_and_bodies_in_the_Parts_editor()
    {
        var f = F();
        // Two 1 m deep blocks: 1 × 1 and 0.5 × 0.5 over its corner, a quarter of it inside.
        var plane = Plane(f, 0);
        var a = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0, 0, 1, 1)), ["depth"] = 1 }));
        var b = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0.75, 0.75, 1.25, 1.25)), ["depth"] = 1 }));
        var part = PartWithSketch(f, J(new JsonObject
        {
            ["id"] = "s1", ["name"] = "Blocks", ["plane"] = "xy",
            ["shapes"] = J(
                new JsonObject { ["id"] = "a", ["type"] = "polyline", ["pts"] = J(P(0, 0), P(1, 0), P(1, 1), P(0, 1)), ["closed"] = true },
                new JsonObject { ["id"] = "b", ["type"] = "polyline", ["pts"] = J(P(0.75, 0.75), P(1.25, 0.75), P(1.25, 1.25), P(0.75, 1.25)), ["closed"] = true }),
        }));
        f.Run("studio.extrude", new JsonObject { ["partId"] = part, ["sketchId"] = "s1", ["shape"] = "a", ["depth"] = 1, ["name"] = "A" });
        f.Run("studio.extrude", new JsonObject { ["partId"] = part, ["sketchId"] = "s1", ["shape"] = "b", ["depth"] = 1, ["name"] = "B" });
        double PartVol() => Vol(f, part) - 0.001;   // less the 0.1 base cube far off
        Assert.Equal(1.25, PartVol(), 6);
        foreach (var (op, want) in new[] { ("subtract", 0.9375), ("union", 1.1875), ("intersect", 0.0625) })
        {
            f.Run("studio.boolean", new JsonObject { ["target"] = a, ["tools"] = J(b), ["op"] = op });
            var model = Vol(f, a);
            f.Run("studio.boolean", new JsonObject { ["target"] = $"{part}#part:A", ["tools"] = J($"{part}#part:B"), ["op"] = op });
            Assert.Equal(want, model, 6);
            Assert.Equal(model, PartVol(), 6);
            // One undo step each.
            f.Session.Undo();
            f.Session.Undo();
            Assert.Equal(1.25, PartVol(), 6);
            Assert.Null((string?)Bodies(f, part)[^1]!["mode"]);
        }
        // A body before the target is refused, said; so is a body of another part.
        Assert.Throws<CommandException>(() => f.Run("studio.boolean", new JsonObject { ["target"] = $"{part}#part:B", ["tools"] = J($"{part}#part:A"), ["op"] = "subtract" }));
        Assert.Throws<CommandException>(() => f.Run("studio.boolean", new JsonObject { ["target"] = $"{part}#part:A", ["tools"] = J($"other#part:B"), ["op"] = "subtract" }));
    }

    [Fact]
    public void A_profile_drawn_in_the_model_still_makes_a_Studio_solid_as_before()
    {
        var f = F();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var r = f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plan, Rect(0, 0, 2, 1)), ["depth"] = 0.5 })!;
        Assert.Null(r["inPart"]);
        var e = f.Model.Get(Id(r))!;
        Assert.Equal("extrude", e.Str("operation"));
        Assert.Equal(1, Vol(f, e.Id), 9);
    }
}
