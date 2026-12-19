using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Select and save as part, and back (docs/plan-unified-modelling.md §4.6, §7, stage U7, decision 3805). What is selected in place
/// becomes one placed part where it stood: each Studio solid a body (its sketch a sketch of the part, its steps the part's, its live
/// booleans Join, Cut, Intersect), a drafted hole a cut through them, native elements members; the same volume within 1 mm³, the
/// first solid's GlobalId kept, one undo step. Explode part gives the solids back, with the same volumes, in one undo step.
/// </summary>
public sealed class PartFromSelectionTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonArray P(double x, double y) => [x, y];
    static JsonArray P3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)?.Parts.Sum(p => Measure.Volume(p.Solid)) ?? 0;
    static double Vols(Fixture f, IEnumerable<string> ids) => ids.Sum(id => Vol(f, id));
    static JsonObject Def(Fixture f, string placed) => Parts.DefOf(Parts.TypeOf(f.Model, f.Model.Get(placed)!))!;
    static List<JsonObject> Bodies(Fixture f, string placed) => [.. Def(f, placed)["bodies"]!.AsArray().OfType<JsonObject>()];
    static int Solids(Fixture f) => StudioModule.Classes.SelectMany(f.Model.OfClass).Count(e => e.Str("operation") is { } op && op != Parts.Operation);

    static JsonObject Rect(double x0, double y0, double x1, double y1) => new()
    {
        ["type"] = "polyline", ["pts"] = J(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)), ["closed"] = true,
    };
    static string Draw(Fixture f, string view, JsonObject shape, string? role = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["shape"] = shape };
        if (role != null) a["role"] = role;
        return (string)f.Run("drafting.draw", a)!["ids"]![0]!;
    }

    /// <summary>A level reference plane at height z (its x, y the world's).</summary>
    static string Plane(Fixture f, double z) =>
        Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = J(P3(0, 0, z), P3(1, 0, z), P3(0, 1, z)) }));

    /// <summary>A 1 × 0.6 × 0.4 block at (2, 1), its top east edge rounded 0.05, a 0.1-radius cylinder through it subtracted.</summary>
    static (string Block, string Cylinder) Bracket(Fixture f)
    {
        var plane = Plane(f, 0);
        var outline = Draw(f, plane, Rect(2, 1, 3, 1.6));
        var block = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = outline, ["depth"] = 0.4 }));
        f.Run("studio.addFeature", new JsonObject { ["id"] = block, ["feature"] = new JsonObject { ["op"] = "fillet", ["radius"] = 0.05, ["point"] = P3(2.97, 1.3, 0.4), ["normal"] = P3(0, 0, 1) } });
        var cylinder = Id(f.Run("studio.primitive", new JsonObject { ["shape"] = "cylinder", ["at"] = P3(2.4, 1.3, -0.1), ["radius"] = 0.1, ["height"] = 0.6, ["storeyId"] = f.Storey }));
        f.Run("studio.boolean", new JsonObject { ["target"] = block, ["tools"] = J(cylinder), ["op"] = "subtract" });
        return (block, cylinder);
    }

    [Fact]
    public void An_extrusion_with_a_fillet_and_a_subtracted_cylinder_becomes_a_part_of_two_bodies_with_the_same_volume()
    {
        var f = F();
        var (block, cylinder) = Bracket(f);
        var want = Vol(f, block);
        Assert.True(want < 0.24 - 0.01);
        var solidsBefore = Solids(f);

        var r = (JsonObject)f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(block, cylinder), ["name"] = "Bracket" })!;
        var placed = Id(r);
        // The placed part is the block to the user: its GlobalId kept; both solids and their sketches gone.
        Assert.Equal(block, placed);
        Assert.True(Parts.IsInstance(f.Model.Get(placed)!));
        Assert.Null(f.Model.Get(cylinder));
        Assert.Equal(solidsBefore - 2, Solids(f));
        Assert.Equal("Bracket", Parts.TypeOf(f.Model, f.Model.Get(placed)!)!.Name);
        // Two bodies from their recipes, the cylinder a Cut of the block; the fillet the part's step on the block.
        var bodies = Bodies(f, placed);
        Assert.Equal(2, bodies.Count);
        Assert.Null(r["fixed"]);
        Assert.Equal("cut", (string?)bodies[1]["mode"]);
        Assert.Equal((string)bodies[0]["name"]!, (string?)bodies[1]["of"]);
        Assert.NotNull(bodies[0]["sketch"]);
        var steps = Def(f, placed)["features"]!.AsArray();
        Assert.Equal("fillet", (string?)steps.Single()!["op"]);
        Assert.Equal((string)bodies[0]["name"]!, (string?)steps[0]!["on"]);
        // The same volume within 1 mm³, standing where the solids stood (its origin their lowest corner at the storey's level).
        Assert.Equal(want, Vol(f, placed), 9);
        var at = f.Model.Get(placed)!.Attrs["at"]!.AsArray();
        Assert.Equal(2, (double)at[0]!, 9);
        Assert.Equal(1, (double)at[1]!, 9);

        // One undo step: the two solids back with their boolean, no part.
        f.Session.Undo();
        Assert.False(Parts.IsInstance(f.Model.Get(block)!));
        Assert.NotNull(f.Model.Get(cylinder));
        Assert.Equal(want, Vol(f, block), 9);
        Assert.DoesNotContain(f.Model.OfClass(Parts.TypeClass), t => t.Name == "Bracket");
    }

    [Fact]
    public void Explode_part_gives_the_solids_back_with_the_same_volumes_in_one_undo_step()
    {
        var f = F();
        var (block, cylinder) = Bracket(f);
        var want = Vol(f, block);
        var placed = Id(f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(block, cylinder), ["name"] = "Bracket" }));
        var typeId = Parts.TypeOf(f.Model, f.Model.Get(placed)!)!.Id;

        var r = (JsonObject)f.Run("studio.explodePart", new JsonObject { ["id"] = placed })!;
        var ids = r["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(2, ids.Count);
        // Plain Studio solids again: the first takes the placed part's GlobalId; the cylinder a void subtracted from it.
        Assert.Equal(placed, ids[0]);
        Assert.Equal("extrude", f.Model.Get(ids[0])!.Str("operation"));
        Assert.True(f.Model.Get(ids[1])!.Bool("void"));
        Assert.Single(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements && x.Relating == ids[0] && x.Related.Contains(ids[1]));
        // Their sketches on a reference plane where the part put them; the fillet on the block.
        var profile = f.Model.Get(f.Model.Get(ids[0])!.Str("profile")!)!;
        Assert.Equal(RefPlanes.Kind, Views.Find(f.Model, profile.Str("viewId")!)!.Str("kind"));
        Assert.Equal("fillet", (string?)f.Model.Get(ids[0])!.Attrs["features"]!.AsArray().Single()!["op"]);
        Assert.Equal(want, Vols(f, ids), 6);
        // The part type stays in the project.
        Assert.NotNull(f.Model.Get(typeId));

        f.Session.Undo();
        Assert.True(Parts.IsInstance(f.Model.Get(placed)!));
        Assert.Equal(want, Vol(f, placed), 9);
    }

    [Fact]
    public void Two_solids_and_a_drafted_hole_make_one_part_with_its_origin_picked()
    {
        var f = F();
        var plane = Plane(f, 0);
        var a = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0, 0, 1, 1)), ["depth"] = 0.2 }));
        var b = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0, 0, 0.2, 1)), ["depth"] = 0.8, ["offset"] = 0.2 }));
        // A 0.2 × 0.2 hole drawn on a plane of its own (on the plate's own plane it would be the plate's hole), through the plate only.
        var hole = Draw(f, Plane(f, 0), Rect(0.5, 0.4, 0.7, 0.6), "hole");
        var want = Vol(f, a) + Vol(f, b) - 0.2 * 0.2 * 0.2;

        var info = (JsonObject)f.Session.Query("studio.savePartInfo", new JsonObject { ["ids"] = J(a, b, hole) })!;
        Assert.Null(info["refused"]);
        Assert.Equal(["body", "body", "cut"], info["items"]!.AsArray().Select(x => (string)x!["as"]!).ToArray());

        var r = (JsonObject)f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(a, b, hole), ["name"] = "Bracket", ["origin"] = P3(1, 0, 0) })!;
        var placed = Id(r);
        var bodies = Bodies(f, placed);
        Assert.Equal(3, bodies.Count);
        Assert.Equal("cut", (string?)bodies[2]["mode"]);
        Assert.Equal(want, Vol(f, placed), 9);
        // The origin picked at the plate's far corner: the bodies stand where they were, drawn from it.
        Assert.Equal(1, (double)f.Model.Get(placed)!.Attrs["at"]![0]!, 9);
        var sketch = PartSketches.Find(Def(f, placed), (string)bodies[0]["sketch"]!)!;
        Assert.Contains(sketch["shapes"]!.AsArray(), s => s!["pts"]!.AsArray().Any(p => Math.Abs((double)p![0]! + 1) < 1e-9));
        // The hole draft went with the selection.
        Assert.Null(f.Model.Get(hole));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(hole));
    }

    [Fact]
    public void A_wall_and_its_window_become_members_keeping_their_ids()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0, height: 2.5);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["x"] = 2.0, ["y"] = 0 });
        var window = f.Model.OfClass(IfcClass.Window).Single().Id;
        var plane = Plane(f, 0);
        var plinth = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0, -0.5, 4, -0.2)), ["depth"] = 0.1 }));

        var placed = Id(f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(plinth, wall, window), ["name"] = "Bay" }));
        var def = Def(f, placed);
        Assert.Single(PartMembers.MembersOf(def));
        // The wall is the placed part's member under its own id, its window with it.
        Assert.Equal(wall, f.Model.RelatedOf(placed, IfcClass.RelAggregates).Single(e => e.Class == IfcClass.Wall).Id);
        Assert.Equal(window, f.Model.OfClass(IfcClass.Window).Single().Id);

        // Exploded: the wall a plain wall again, its window in it; the plinth a solid.
        var r = (JsonObject)f.Run("studio.explodePart", new JsonObject { ["id"] = placed })!;
        Assert.Equal(wall, (string)r["members"]![0]!);
        Assert.Null(f.Model.Get(wall)!.Str(PartMembers.KeyAttr));
        Assert.Empty(f.Model.RelationsOf(wall, IfcClass.RelAggregates));
        Assert.Single(f.Model.OfClass(IfcClass.Window));
        Assert.Equal(0.3 * 0.1 * 4, Vols(f, r["ids"]!.AsArray().Select(x => (string)x!)), 9);
    }

    [Fact]
    public void A_solid_a_part_cannot_redo_is_kept_as_a_fixed_body_of_the_same_volume()
    {
        var f = F();
        var plane = Plane(f, 0);
        var sphere = Id(f.Run("studio.primitive", new JsonObject { ["shape"] = "sphere", ["at"] = P3(5, 5, 0), ["radius"] = 0.5, ["storeyId"] = f.Storey }));
        var box = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(4, 4, 6, 6)), ["depth"] = 0.1 }));
        var want = Vol(f, sphere) + Vol(f, box);
        var r = (JsonObject)f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(box, sphere), ["keep"] = true })!;
        var placed = Id(r);
        Assert.Equal("Part", Parts.TypeOf(f.Model, f.Model.Get(placed)!)!.Name);
        Assert.Equal(PartMesh.Op, (string?)Bodies(f, placed)[1]["op"]);
        Assert.Equal(f.Model.Get(sphere)!.Name, (string)r["fixed"]![0]!);
        // Its triangles kept: a merged face of the sphere's that is not quite flat is two triangles again (a few parts in a million).
        Assert.Equal(want, Vol(f, placed), 4);
        // Keep the originals: both still there, the part a new object.
        Assert.NotEqual(box, placed);
        Assert.NotNull(f.Model.Get(box));
        Assert.NotNull(f.Model.Get(sphere));
        // Exploded: the sphere a body solid of the same triangles.
        var ids = ((JsonObject)f.Run("studio.explodePart", new JsonObject { ["id"] = placed })!)["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal("body", f.Model.Get(ids[1])!.Str("operation"));
        Assert.Equal(want, Vols(f, ids), 4);
    }

    [Fact]
    public void A_turned_part_keeps_its_bodies_where_they_stood()
    {
        var f = F();
        var plane = Plane(f, 0);
        var a = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0, 0, 2, 1)), ["depth"] = 0.5 }));
        var bounds = Measure.Bounds(f.Session.Geometry(a)!.Parts[0].Solid)!.Value;
        var placed = Id(f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(a), ["rotation"] = 30, ["origin"] = P(0, 0) }));
        Assert.Equal(30, f.Model.Get(placed)!.Num("rotation"), 9);
        var after = Measure.Bounds(f.Session.Geometry(placed)!.Parts[0].Solid)!.Value;
        Assert.Equal(bounds.Min.X, after.Min.X, 6);
        Assert.Equal(bounds.Max.Y, after.Max.Y, 6);
        Assert.Equal(1, Vol(f, placed), 9);
    }

    [Fact]
    public void What_cannot_be_in_a_part_is_refused_by_name()
    {
        var f = F();
        var plane = Plane(f, 0);
        var a = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0, 0, 1, 1)), ["depth"] = 0.2 }));
        var b = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plane, Rect(0.5, 0.5, 2, 2)), ["depth"] = 0.2 }));
        f.Run("studio.boolean", new JsonObject { ["target"] = a, ["tools"] = J(b), ["op"] = "subtract" });
        // A boolean with something not selected.
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(a) }));
        Assert.Contains(f.Model.Get(b)!.Name, ex.Message);
        // An open draft.
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plane, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = P(5, 5), ["b"] = P(6, 5) } })!["ids"]![0]!;
        Assert.Contains("not closed", Assert.Throws<CommandException>(() => f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(a, b, line) })).Message);
        // A placed part.
        var placed = Id(f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(a, b) }));
        Assert.Contains("placed part", Assert.Throws<CommandException>(() => f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(placed) })).Message);
        // The dialog's query says why rather than throwing.
        Assert.NotNull(f.Session.Query("studio.savePartInfo", new JsonObject { ["ids"] = J(placed) })!["refused"]);
        // An element on another storey.
        var upper = Id(f.Run("storey.create", new JsonObject { ["name"] = "Upper", ["elevation"] = 3 }));
        var w = f.Wall(10, 0, 12, 0);
        var w2 = Id(f.Run("architecture.addWall", new JsonObject { ["storeyId"] = upper, ["x1"] = 10, ["y1"] = 5, ["x2"] = 12, ["y2"] = 5 }));
        Assert.Contains("another storey", Assert.Throws<CommandException>(() => f.Run("studio.partFromSelection", new JsonObject { ["ids"] = J(w, w2) })).Message);
    }
}
