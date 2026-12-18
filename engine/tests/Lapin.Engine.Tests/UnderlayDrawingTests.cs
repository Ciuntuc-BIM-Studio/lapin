using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A plan's reference level draws the other storey's model only (forum topic 421, docs/plan-modelling-workflow-421.md §5c):
/// <c>view.drawing {id, underlay: true}</c> leaves out that plan's annotations (grids, levels, dimensions, tags, texts, rooms'
/// stamps, section marks), so the plan over it draws its grid once; its walls and its rooms' fills stay, and a DXF imported on
/// that level stays whole (decision 2291).
/// </summary>
public class UnderlayDrawingTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static JsonArray J(double x, double y) => new(x, y);

    static JsonObject Drawing(Fixture f, string view, bool underlay) =>
        (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view, ["underlay"] = underlay })!;

    static HashSet<string> Owners(JsonObject d) => [.. d["marks"]!.AsArray().OfType<JsonObject>().Select(m => (string?)m["id"]).OfType<string>()];

    static List<string> Texts(JsonObject d) =>
        [.. d["pens"]!.AsArray().OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().Select(t => (string)t!["text"]!))];

    [Fact]
    public void A_plan_drawn_as_an_underlay_leaves_out_its_annotations_and_keeps_its_model()
    {
        var f = F();
        var walls = new[] { f.Wall(0, 0, 8, 0), f.Wall(8, 0, 8, 6), f.Wall(8, 6, 0, 6), f.Wall(0, 6, 0, 0) };
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 4, ["y"] = 3 })!["id"]!;
        var grid = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 2, ["y1"] = -1, ["x2"] = 2, ["y2"] = 10 })!["gridId"]!;
        var plan = "plan:" + f.Storey;
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = J(0, 0), ["b"] = J(8, 0), ["at"] = J(0, -2) })!["id"]!;
        var text = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = plan, ["at"] = J(1, 1), ["text"] = "Note below" })!["id"]!;
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = walls[0], ["field"] = "name", ["at"] = J(4, 1) })!["id"]!;
        f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = J(3, -2), ["end"] = J(3, 8), ["name"] = "A-A" });

        // As its own plan: everything, as before.
        var own = Drawing(f, plan, underlay: false);
        var ownOwners = Owners(own);
        Assert.Contains(grid + "#A", ownOwners);
        Assert.Contains(dim, ownOwners);
        Assert.Contains(text, ownOwners);
        Assert.Contains(tag, ownOwners);
        Assert.Contains(room, ownOwners);
        Assert.Contains("Note below", Texts(own));

        // As the underlay of another level's plan: the model only.
        var under = Drawing(f, plan, underlay: true);
        var owners = Owners(under);
        Assert.DoesNotContain(owners, o => o.StartsWith(grid, StringComparison.Ordinal));
        Assert.DoesNotContain(dim, owners);
        Assert.DoesNotContain(text, owners);
        Assert.DoesNotContain(tag, owners);
        Assert.All(walls, w => Assert.Contains(w, owners));
        // The room's stamp (its name and area, by which a plan picks it) goes with the annotations.
        Assert.DoesNotContain(room, owners);
        // The underlay holds no text at all: no axis bubble, no dimension value, no note, no tag, no room stamp, no section mark.
        Assert.Empty(Texts(under));
        // Its walls drawn as in its own plan.
        int Segments(JsonObject d) => d["pens"]!.AsArray().OfType<JsonObject>().Where(p => ((string?)p["layer"])?.StartsWith("CUT", StringComparison.Ordinal) == true)
            .Sum(p => p["segments"]?.AsArray().Count ?? 0);
        Assert.Equal(Segments(own), Segments(under));
        Assert.True(Segments(under) > 0);
    }

    [Fact]
    public void A_storeys_plan_over_a_reference_level_draws_the_shared_grid_once()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var grid = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 2, ["y1"] = -1, ["x2"] = 2, ["y2"] = 10 })!["gridId"]!;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        f.Run("view.setUnderlay", new JsonObject { ["id"] = "plan:" + upper, ["storeyId"] = f.Storey });
        // The upper plan draws the grid (one IfcGrid for every storey); the reference level's drawing, as the plan asks for it, does not.
        Assert.Contains(grid + "#A", Owners(Drawing(f, "plan:" + upper, underlay: false)));
        Assert.DoesNotContain(grid + "#A", Owners(Drawing(f, "plan:" + f.Storey, underlay: true)));
    }
}
