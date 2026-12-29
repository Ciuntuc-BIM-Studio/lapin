using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Parts editor (decision 1068, docs/plan-parts-editor.md): a step belongs to the part and follows its parameters; holes found by
/// themselves; bodies revolved, swept, lofted, joined and cut; sizes; the class it is written as reaching the objects placed before.
/// </summary>
public sealed class PartEditorTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static double Volume(Fixture f, string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value;
    static string Place(Fixture f, string part, JsonObject? values = null, double x = 0, double rotation = 0, bool mirror = false) =>
        (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(x, 0)), ("values", values), ("rotation", rotation), ("mirror", mirror)))!["id"]!;
    static JsonObject Tree(Fixture f, string id) => f.Session.Query("studio.partTree", O(("id", id)))!.AsObject();
    static JsonObject Def(Fixture f, string part) => f.Model.Get(part)!.Attrs["def"]!.AsObject();

    /// <summary>A box W × 0.5 × 0.8 whose corners follow W.</summary>
    static string Box(Fixture f) => (string)f.Run("studio.createPart", O(("name", "Box"), ("constrain", true), ("def", O(
        ("params", J(O(("key", "W"), ("default", 1)), O(("key", "R"), ("default", 0.1)), O(("key", "T"), ("default", 0.1), ("instance", false)))),
        ("bodies", J(O(("name", "Body"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", 0.5), J(0, 0.5))), ("depth", 0.8))))))))!["id"]!;

    static string Sketch(Fixture f, string part, string plane, JsonArray shapes, JsonArray? offset = null)
    {
        var id = (string)f.Run("studio.addPartSketch", O(("partId", part), ("plane", plane), ("offset", offset)))!["id"]!;
        f.Run("studio.partSketchSetShapes", O(("partId", part), ("sketchId", id), ("shapes", shapes)));
        return id;
    }
    static JsonObject Rect(string id, double x0, double y0, double x1, double y1) => O(("id", id), ("type", "polyline"), ("closed", true), ("pts", J(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1))));

    [Fact]
    public void A_step_belongs_to_the_part_and_follows_its_parameters()
    {
        var f = F();
        var part = Box(f);
        var (a, b) = (Place(f, part), Place(f, part, O(("W", 2)), 5, rotation: 90));
        // The chamfer of the upright edge at x = W, picked on the first object.
        f.Run("studio.addPartStep", O(("partId", a), ("feature", O(("op", "chamfer"), ("distance", "R"), ("a", J(1, 0, 0)), ("b", J(1, 0, 0.8))))));
        double cut = 0.1 * 0.1 / 2 * 0.8;
        Assert.Equal(0.4 - cut, Volume(f, a), 4);
        Assert.Equal(0.8 - cut, Volume(f, b), 4);
        Assert.Equal(0.4 - cut, Volume(f, Place(f, part, x: 10)), 4);
        // Its edge found where W puts it, its size where R does.
        f.Run("studio.setPartValues", O(("ids", J(a)), ("values", O(("W", 3), ("R", 0.2)))));
        Assert.Equal(1.2 - 0.2 * 0.2 / 2 * 0.8, Volume(f, a), 4);
        Assert.Contains("chamfer", (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!);
        Assert.Contains(Tree(f, b)["steps"]!.AsArray(), s => (int?)s!["partFeature"] == 0 && (string?)s["data"]!["distance"] == "R");
        // R is used by it, renamed with it; gone with the step.
        Assert.Throws<CommandException>(() => f.Run("studio.removePartParam", O(("partId", part), ("key", "R"))));
        f.Run("studio.updatePartParam", O(("partId", part), ("key", "R"), ("changes", O(("newKey", "Edge")))));
        Assert.Equal("Edge", (string)Def(f, part)["features"]![0]!["distance"]!);
        f.Run("studio.removePartStep", O(("partId", part), ("index", 0)));
        Assert.Equal(1.2, Volume(f, a), 6);
        f.Session.Undo();
        Assert.Equal(1.2 - 0.2 * 0.2 / 2 * 0.8, Volume(f, a), 4);
    }

    [Fact]
    public void A_part_opened_in_the_editor_is_not_cut_by_what_stands_at_the_origin()
    {
        var f = F();
        var part = Box(f);
        f.Wall(-3, 0.2, 3, 0.2, height: 3);
        var id = (string)f.Run("studio.openPartEditor", O(("typeId", part), ("storeyId", f.Storey)))!["id"]!;
        Assert.Equal(0.4, Volume(f, id), 6);
        // A copy placed there is cut by the wall when the project asks for its parts to be cut (decision 4334).
        f.Run("cutOrder.set", O(("partsCut", true)));
        Assert.True(Volume(f, Place(f, part)) < 0.39);
    }

    [Fact]
    public void A_face_pulled_on_a_turned_over_object_is_the_part_s()
    {
        var f = F();
        var part = Box(f);
        var (a, m) = (Place(f, part), Place(f, part, x: 5, mirror: true));
        // The end at x = W: on the mirrored object it faces −x, at 5 − 1.
        f.Run("studio.addPartStep", O(("partId", m), ("feature", O(("op", "pushPull"), ("distance", 0.5), ("point", J(4, 0.25, 0.4)), ("normal", J(-1, 0, 0))))));
        Assert.Equal(1.5 * 0.5 * 0.8, Volume(f, a), 3);
        f.Run("studio.setPartValues", O(("ids", J(a)), ("values", O(("W", 2)))));
        Assert.Equal(2.5 * 0.5 * 0.8, Volume(f, a), 3);
    }

    [Fact]
    public void Holes_are_found_by_themselves_and_every_outline_is_made()
    {
        var f = F();
        var part = Box(f);
        var a = Place(f, part);
        var s = Sketch(f, part, "xy", J(Rect("h", 0.25, 0.25, 0.75, 0.75), Rect("o", 0, 0, 1, 1), Rect("leg", 2, 0, 2.1, 0.1)), J(0, 0, "W"));
        f.Run("studio.addPartBody", O(("partId", a), ("sketchId", s), ("depth", 1), ("holes", "auto")));
        Assert.Equal(0.4 + 0.75 + 0.01, Volume(f, a), 6);
        Assert.Equal("W", (string)Tree(f, a)["sketches"]!.AsArray().Single(x => (string?)x!["id"] == s)!["offset"]![2]!);
        // As before without it: the outline named, solid.
        f.Run("studio.updatePartBody", O(("partId", a), ("name", "Body 2"), ("holes", null), ("shape", "o")));
        Assert.Equal(0.4 + 1, Volume(f, a), 6);
    }

    [Fact]
    public void Bodies_are_cut_joined_revolved_swept_and_lofted()
    {
        var f = F();
        var part = Box(f);
        var a = Place(f, part);
        var s = Sketch(f, part, "xy", J(Rect("r", 0.2, 0.1, 0.4, 0.3)));
        f.Run("studio.addPartBody", O(("partId", a), ("sketchId", s), ("depth", 0.8), ("mode", "cut"), ("name", "Hole")));
        Assert.Equal(0.4 - 0.2 * 0.2 * 0.8, Volume(f, a), 5);
        f.Run("studio.updatePartBody", O(("partId", a), ("name", "Hole"), ("mode", "join"), ("depth", 1)));
        Assert.Equal(0.4 + 0.2 * 0.2 * 0.2, Volume(f, a), 4);
        // The host named by a body after it is not removed.
        f.Run("studio.updatePartBody", O(("partId", a), ("name", "Hole"), ("of", "Body")));
        Assert.Throws<CommandException>(() => f.Run("studio.removePartBody", O(("partId", a), ("name", "Body"))));
        f.Run("studio.removePartBody", O(("partId", a), ("name", "Hole")));

        // A rectangle turned about the sketch's v axis: a cylinder of radius 0.5.
        var rs = Sketch(f, part, "xz", J(Rect("r", 0, 0, 0.5, 2)));
        f.Run("studio.addPartBody", O(("partId", a), ("sketchId", rs), ("op", "revolve"), ("axis", "v"), ("name", "Drum")));
        Assert.InRange(Volume(f, a) - 0.4, Math.PI * 0.25 * 2 * 0.98, Math.PI * 0.25 * 2);
        // Across its axis: refused.
        var bad = Sketch(f, part, "xz", J(Rect("r", -0.2, 0, 0.5, 2)));
        Assert.Throws<CommandException>(() => f.Run("studio.addPartBody", O(("partId", a), ("sketchId", bad), ("op", "revolve"), ("axis", "v"))));
        f.Run("studio.removePartBody", O(("partId", a), ("name", "Drum")));

        // Swept up and over: 1 m up, 1 m along x, the mitre on the profile's middle.
        var profile = Sketch(f, part, "xy", J(Rect("r", -0.05, -0.05, 0.05, 0.05)));
        var path = Sketch(f, part, "xz", J(O(("id", "l1"), ("type", "line"), ("a", J(0, 0)), ("b", J(0, 1))), O(("id", "l2"), ("type", "line"), ("a", J(1, 1)), ("b", J(0, 1)))));
        f.Run("studio.addPartBody", O(("partId", a), ("sketchId", profile), ("op", "sweep"), ("path", O(("sketch", path))), ("name", "Rail")));
        Assert.Equal(0.4 + 0.1 * 0.1 * 2, Volume(f, a), 5);
        Assert.Throws<CommandException>(() => f.Run("studio.removePartSketch", O(("partId", a), ("sketchId", path))));
        f.Run("studio.removePartBody", O(("partId", a), ("name", "Rail")));

        // Lofted from 1 × 1 to 0.5 × 0.5 over 1 m: a frustum.
        var low = Sketch(f, part, "xy", J(Rect("r", 0, 0, 1, 1)));
        var high = Sketch(f, part, "xy", J(Rect("r", 0.25, 0.25, 0.75, 0.75)), J(0, 0, 1));
        f.Run("studio.addPartBody", O(("partId", a), ("sketchId", low), ("op", "loft"), ("profiles", J(high))));
        Assert.Equal(0.4 + (1 + 0.25 + 0.5) / 3, Volume(f, a), 4);
    }

    [Fact]
    public void A_part_placed_before_any_part_command_ran_still_joins_and_intersects_its_bodies()
    {
        // As in a project just opened: the booleans PartBodies remembers are not there until some part command ran.
        var f = F();
        var part = (string)f.Run("studio.createPart", O(("name", "Half"), ("def", O(("bodies", J(
            O(("name", "Body"), ("plane", "xy"), ("points", J(J(0, 0), J(1, 0), J(1, 1), J(0, 1))), ("depth", 1)),
            O(("name", "Keep"), ("plane", "xy"), ("points", J(J(0, 0), J(0.5, 0), J(0.5, 1), J(0, 1))), ("depth", 1), ("mode", "intersect"))))))))!["id"]!;
        var field = typeof(PartBodies).GetField("_booleans", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var was = field.GetValue(null);
        field.SetValue(null, null);
        try { Assert.Equal(0.5, Volume(f, Place(f, part)), 6); }
        finally { field.SetValue(null, was); }
    }

    [Fact]
    public void A_placed_part_takes_a_size_and_its_own_values_go_over_it()
    {
        var f = F();
        var part = Box(f);
        var a = Place(f, part);
        f.Run("studio.addPartSize", O(("partId", part), ("name", "Large"), ("values", O(("W", 3), ("T", 1)))));
        // A type parameter is not a size's.
        Assert.Null(Def(f, part)["sizes"]![0]!["values"]!["T"]);
        f.Run("studio.setPartValues", O(("ids", J(a)), ("values", O(("W", 2)))));
        f.Run("studio.setPartSize", O(("ids", J(a)), ("size", "Large")));
        Assert.Equal(3 * 0.4, Volume(f, a), 6);
        f.Run("studio.updatePartSize", O(("partId", part), ("name", "Large"), ("newName", "XL"), ("values", O(("W", 4)))));
        Assert.Equal(4 * 0.4, Volume(f, a), 6);
        f.Run("studio.updatePartParam", O(("partId", part), ("key", "W"), ("changes", O(("newKey", "Width")))));
        Assert.Equal(4 * 0.4, Volume(f, a), 6);
        f.Run("studio.setPartValues", O(("ids", J(a)), ("values", O(("Width", 5)))));
        Assert.Equal(5 * 0.4, Volume(f, a), 6);
        f.Run("studio.setPartValues", O(("ids", J(a)), ("values", O(("Width", null)))));
        // The size gone: what it gave stays.
        f.Run("studio.removePartSize", O(("partId", part), ("name", "XL")));
        Assert.Equal(4 * 0.4, Volume(f, a), 6);
        Assert.Null(f.Model.Get(a)!.Str("size"));
    }

    [Fact]
    public void The_class_reaches_the_objects_placed_before()
    {
        var f = F();
        var part = Box(f);
        var a = Place(f, part);
        var def = (JsonObject)Def(f, part).DeepClone();
        def["ifcClass"] = "IfcFurniture";
        f.Run("studio.updatePart", O(("id", part), ("def", def)));
        Assert.Equal("IfcFurniture", f.Model.Get(a)!.Str("exportAs"));
    }

    [Fact]
    public void A_part_nobody_placed_is_edited_on_an_object_that_goes_after()
    {
        var f = F();
        var part = Box(f);
        var open = f.Run("studio.openPartEditor", O(("typeId", part), ("storeyId", f.Storey)))!;
        Assert.True((bool)open["temporary"]!);
        var id = (string)open["id"]!;
        // Saved with the editor open: not there when the project opens.
        var (es, rs) = new PartEditorUpgrade().Upgrade([.. f.Model.Entities], [.. f.Model.Relations]);
        Assert.DoesNotContain(es, e => e.Id == id);
        Assert.DoesNotContain(rs, r => r.Related.Contains(id));
        f.Run("studio.closePartEditor", O(("id", id)));
        Assert.Null(f.Model.Get(id));
        // One the user placed stays.
        var mine = Place(f, part);
        Assert.Equal(mine, (string)f.Run("studio.openPartEditor", O(("typeId", part), ("storeyId", f.Storey)))!["id"]!);
        f.Run("studio.closePartEditor", O(("id", mine)));
        Assert.NotNull(f.Model.Get(mine));
        var copy = (string)f.Run("studio.duplicatePart", O(("id", part)))!["id"]!;
        Assert.Equal(Def(f, part).ToJsonString(), Def(f, copy).ToJsonString());
    }
}
