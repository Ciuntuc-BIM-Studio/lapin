using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Make plain body (docs/plan-studio-move-edges.md §4.1, S3): <c>studio.fromElement</c> on a Studio solid with a history bakes it into
/// a <c>body</c> solid of its body as built now, its steps done, what it was built from dropped, its GlobalId, material and layer
/// kept, in one undo step. The box is x 0–2, y 0–1, z 0–1 m.
/// </summary>
public class StudioMakePlainTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r, string key = "id") => (string)r![key]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static (Fixture F, string Box, string Profile) Box()
    {
        var f = F();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var rect = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 1), J(0, 1)), ["closed"] = true };
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = rect })!["ids"]![0]!;
        return (f, Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 1 })), profile);
    }

    [Fact]
    public void An_extrusion_with_a_gable_step_becomes_a_plain_body_with_its_id_material_and_layer_and_undo_brings_its_history_back()
    {
        var (f, box, profile) = Box();
        var oak = (string)f.Run("material.create", new JsonObject { ["name"] = "Oak", ["color"] = "#a0522d" })!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(box), ["attrs"] = new JsonObject { ["material"] = oak } });
        f.Run("layers.set", new JsonObject { ["ids"] = new JsonArray(box), ["layer"] = "Massing" });
        // The top edge on the south raised 0.5 m: a step of the extrusion.
        f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(new JsonObject { ["kind"] = "edge", ["a"] = J3(0, 0, 1), ["b"] = J3(2, 0, 1) }), ["by"] = J3(0, 0, 0.5) });
        Assert.Equal(2.5, Vol(f, box), 9);
        var cls = f.Model.Get(box)!.Class;

        var r = f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(box) })!;
        Assert.Equal(box, (string)r["ids"]![0]!);
        var e = f.Model.Get(box)!;
        Assert.Equal("body", e.Str("operation"));
        Assert.Equal(cls, e.Class);
        Assert.Equal(oak, e.Str("material"));
        Assert.Equal("Massing", e.Str("layer"));
        // What it was built from is gone: its sketch, depth and steps.
        foreach (var k in new[] { "profile", "depth", "features", "placed" }) Assert.Null(e.Attrs[k]);
        Assert.Null(f.Model.Get(profile));
        Assert.Equal(2.5, Vol(f, box), 6);
        Assert.Equal(0, Measure.OpenEdges(Assert.Single(f.Session.Geometry(box)!.Parts).Solid));
        // Its edges now move in the body itself.
        var moved = f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(new JsonObject { ["kind"] = "vertex", ["point"] = J3(2, 1, 1) }), ["by"] = J3(0, 0, 0.3) })!;
        Assert.Equal("body", (string)moved["route"]!);
        f.Session.Undo();

        // One undo step: the extrusion, its sketch and its step back.
        f.Session.Undo();
        e = f.Model.Get(box)!;
        Assert.Equal("extrude", e.Str("operation"));
        Assert.Single((JsonArray)e.Attrs["features"]!);
        Assert.NotNull(f.Model.Get(profile));
        Assert.Equal(2.5, Vol(f, box), 9);
    }

    [Fact]
    public void A_primitive_is_made_plain_where_it_stands_and_a_solid_kept_beside_it_leaves_it_as_it_was()
    {
        var f = F();
        var cyl = Id(f.Run("studio.primitive", new JsonObject { ["shape"] = "cylinder", ["radius"] = 0.5, ["height"] = 2, ["at"] = J3(3, 4, 0) }));
        var v = Vol(f, cyl);
        var before = f.Bounds(cyl);
        var copy = (string)f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(cyl), ["keep"] = true })!["ids"]![0]!;
        Assert.NotEqual(cyl, copy);
        Assert.Equal("primitive", f.Model.Get(cyl)!.Str("operation"));
        Assert.Equal("body", f.Model.Get(copy)!.Str("operation"));
        // Its triangles kept to the tenth of a millimetre: the cylinder's volume within that.
        Assert.True(Math.Abs(v - Vol(f, copy)) < 1e-3 * v, $"{Vol(f, copy)} for {v}");

        f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(cyl) });
        var e = f.Model.Get(cyl)!;
        Assert.Equal("body", e.Str("operation"));
        foreach (var k in new[] { "shape", "radius", "height" }) Assert.Null(e.Attrs[k]);
        Assert.True(Math.Abs(v - Vol(f, cyl)) < 1e-3 * v, $"{Vol(f, cyl)} for {v}");
        // Where it stood.
        var (b0, b1) = (before, f.Bounds(cyl));
        Assert.Equal(b0.Min.X, b1.Min.X, 3);
        Assert.Equal(b0.Max.Y, b1.Max.Y, 3);
        Assert.Equal(b0.Max.Z, b1.Max.Z, 3);
    }

    [Fact]
    public void A_solid_cut_by_another_is_refused_until_its_operation_is_applied()
    {
        var (f, box, _) = Box();
        var cutter = Id(f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["width"] = 0.5, ["length"] = 0.5, ["height"] = 2, ["at"] = J3(1, 0.5, 0) }));
        f.Run("studio.boolean", new JsonObject { ["target"] = box, ["tools"] = new JsonArray(cutter), ["op"] = "subtract" });
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(box) }));
        Assert.Contains("Apply operation", ex.Message);
        Assert.Equal("extrude", f.Model.Get(box)!.Str("operation"));
    }
}
