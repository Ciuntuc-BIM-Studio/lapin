using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 364 (decision 1070): a spot level placed on an element in a plan writes the element's top at that point (its
/// offset from the level, its slopes), not the storey's level, and stays on it: the element raised, the spot reads the new top.
/// Its own datum (relative, absolute, both) is changed from its properties (the engine refused the field before).
/// </summary>
public sealed class SpotLevelTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static JsonArray P(double x, double y) => new(x, y);
    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1));

    static string Floor(Fixture f, double offset) =>
        (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 4, 5), ["offset"] = offset })!["id"]!;

    static string Spot(Fixture f, double x, double y, JsonObject? extra = null)
    {
        var a = new JsonObject { ["viewId"] = "plan:" + f.Storey, ["dimKind"] = "level", ["a"] = P(x, y), ["at"] = P(x + 2, y) };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addDimension", a)!["id"]!;
    }

    static List<string> Texts(Fixture f) => ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = "plan:" + f.Storey })!)["pens"]!.AsArray()
        .OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();

    static JsonObject Info(Fixture f, string id) => (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = id })!;

    [Fact]
    public void A_spot_on_a_floor_set_below_its_level_writes_the_floor_s_top_and_follows_it()
    {
        var f = F();
        var floor = Floor(f, -0.10);
        var spot = Spot(f, 2, 2);
        Assert.Equal(floor, f.Model.Get(spot)!.Str(DimensionKinds.HostKey));
        Assert.Contains("−0.10", Texts(f));
        Assert.Equal(-0.10, (double)Info(f, spot)["value"]!, 6);
        Assert.Equal(floor, (string?)Info(f, spot)["host"]!["id"]);
        // The floor raised: the spot reads its new top, in the same drawing path the sheets, the PDF and the DXF print.
        f.Run("element.update", new JsonObject { ["id"] = floor, ["attrs"] = new JsonObject { ["offset"] = 0.05 } });
        Assert.Contains("+0.05", Texts(f));
        Assert.DoesNotContain("−0.10", Texts(f));
    }

    [Fact]
    public void A_spot_off_every_element_writes_the_storey_s_level_and_a_typed_level_wins()
    {
        var f = F();
        Floor(f, -0.10);
        var off = Spot(f, 20, 20);
        Assert.Null(f.Model.Get(off)!.Str(DimensionKinds.HostKey));
        Assert.Equal(0, (double)Info(f, off)["value"]!, 6);
        var typed = Spot(f, 2, 2, new JsonObject { ["z"] = 0.75 });
        Assert.Null(f.Model.Get(typed)!.Str(DimensionKinds.HostKey));
        Assert.Contains("+0.75", Texts(f));
        // Asked not to hold on anything (host: false), it writes the storey's level over the floor too.
        var free = Spot(f, 3, 3, new JsonObject { ["host"] = false });
        Assert.Null(f.Model.Get(free)!.Str(DimensionKinds.HostKey));
        Assert.Equal(0, (double)Info(f, free)["value"]!, 6);
    }

    [Fact]
    public void A_spot_whose_element_moved_away_is_an_orphan_and_freeing_it_writes_the_storey_s_level()
    {
        var f = F();
        var floor = Floor(f, -0.10);
        var spot = Spot(f, 2, 2);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(floor), ["op"] = "move", ["by"] = P(20, 0) });
        var info = Info(f, spot);
        Assert.True((bool)info["orphan"]!);
        Assert.Equal(0, (double)info["value"]!, 6);
        f.Run("drafting.freeDimensions", new JsonObject { ["ids"] = new JsonArray(spot) });
        Assert.Null(f.Model.Get(spot)!.Str(DimensionKinds.HostKey));
        Assert.False((bool)Info(f, spot)["orphan"]!);
        // Undo puts it back on the floor (one step each).
        f.Session.Undo();
        Assert.Equal(floor, f.Model.Get(spot)!.Str(DimensionKinds.HostKey));
    }

    [Fact]
    public void A_spot_s_own_datum_is_changed_from_its_properties()
    {
        var f = F();
        Floor(f, -0.10);
        var spot = Spot(f, 2, 2);
        f.Run("project.levelDatum", new JsonObject { ["tie"] = 100.0 });
        Assert.Contains("−0.10", Texts(f));
        f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { ["datum"] = "absolute" } });
        Assert.Contains("+99.90", Texts(f));
        f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { ["datum"] = "both" } });
        Assert.Contains("−0.10 (+99.90)", Texts(f));
        f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { ["datum"] = null } });
        Assert.Contains("−0.10", Texts(f));
        Assert.Throws<CommandException>(() => f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { ["datum"] = "sideways" } }));
    }

    [Fact]
    public void A_spot_on_a_sloped_floor_reads_the_slope_at_its_point()
    {
        var f = F();
        var type = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Tiled floor",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Ceramic tiles", ["thickness"] = 0.01 },
                new JsonObject { ["material"] = "Screed", ["thickness"] = 0.06 },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.20, ["core"] = true }),
        })!["id"]!;
        var floor = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 4, 5), ["typeId"] = type })!["id"]!;
        f.Run("architecture.setFloorSlope", new JsonObject { ["id"] = floor, ["how"] = "bend" });
        // 1 % falling in from the edge y = 0: 50 mm lower at y = 5 (FloorSlopeTests' first case).
        f.Run("architecture.addFloorSlope", new JsonObject { ["id"] = floor, ["kind"] = "edge", ["edge"] = 0, ["grade"] = "1%", ["fall"] = "in" });
        Assert.Equal(-0.005, (double)Info(f, Spot(f, 2, 0.5))["value"]!, 6);
        Assert.Equal(-0.045, (double)Info(f, Spot(f, 2, 4.5))["value"]!, 6);
    }
}
