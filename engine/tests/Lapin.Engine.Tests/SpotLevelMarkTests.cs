using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 364, post 5 (decision 1123): a spot level's mark is chosen (an open triangle, as before; a filled one; one half
/// black; any symbol, its <c>{point.elevation}</c> the level), on the spot or by the standards for what it stands on (a finish
/// or the structure, the Polish practice); a spot on a layered floor may read the structure: its core's top.
/// </summary>
public sealed class SpotLevelMarkTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static JsonArray P(double x, double y) => new(x, y);
    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1));
    static string Plan(Fixture f) => "plan:" + f.Storey;

    static string LayeredFloor(Fixture f)
    {
        var type = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Tiled floor",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Ceramic tiles", ["thickness"] = 0.01 },
                new JsonObject { ["material"] = "Screed", ["thickness"] = 0.06 },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.20, ["core"] = true }),
        })!["id"]!;
        return (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 4, 5), ["typeId"] = type })!["id"]!;
    }

    static string BareFloor(Fixture f)
    {
        var type = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Bare slab",
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.20, ["core"] = true }),
        })!["id"]!;
        return (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(10, 0, 14, 5), ["typeId"] = type })!["id"]!;
    }

    static string Spot(Fixture f, double x, double y, JsonObject? extra = null, string? view = null)
    {
        var a = new JsonObject { ["viewId"] = view ?? Plan(f), ["dimKind"] = "level", ["a"] = P(x, y), ["at"] = P(x + 2, y) };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addDimension", a)!["id"]!;
    }

    static JsonArray Pens(Fixture f, string? view = null) => (JsonArray)((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view ?? Plan(f) })!)["pens"]!;

    /// <summary>The DIMENSION layer's segments, each (x0, y0, x1, y1).</summary>
    static List<double[]> Segments(Fixture f, string? view = null) => Pens(f, view).OfType<JsonObject>().Where(p => (string?)p["layer"] == "DIMENSION" && p["segments"] is JsonArray)
        .SelectMany(p => ((JsonArray)p["segments"]!).Select(x => (double)x!).Chunk(4)).ToList();

    /// <summary>The dimensions' fills (black, as their lines): loops drawn on DRAFT-FILL in #000000.</summary>
    static int BlackFills(Fixture f, string? view = null) => Pens(f, view).OfType<JsonObject>()
        .Where(p => p["fill"] != null && (string?)p["layer"] == "DRAFT-FILL" && (string?)p["fill"] == "#000000").Sum(p => ((JsonArray)p["loops"]!).Count);

    static List<string> Texts(Fixture f, string? view = null) => Pens(f, view).OfType<JsonObject>().Where(p => p["texts"] != null)
        .SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();

    static JsonObject Info(Fixture f, string id) => (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = id })!;

    static bool Has(List<double[]> segs, double x0, double y0, double x1, double y1) => segs.Any(s =>
        (Near(s[0], x0) && Near(s[1], y0) && Near(s[2], x1) && Near(s[3], y1)) || (Near(s[0], x1) && Near(s[1], y1) && Near(s[2], x0) && Near(s[3], y0)));
    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;

    [Fact]
    public void By_default_a_spot_is_drawn_as_before_an_open_triangle_and_its_leader()
    {
        var f = F();
        var spot = Spot(f, 2, 2);
        // At 1:100 a paper mm is 0.1 m: the triangle 2.5 mm tall, 3 mm wide, its leader 12 mm out at its top (the golden figure).
        var segs = Segments(f);
        Assert.Equal(4, segs.Count);
        Assert.True(Has(segs, 2, 2, 1.85, 2.25));
        Assert.True(Has(segs, 1.85, 2.25, 2.15, 2.25));
        Assert.True(Has(segs, 2.15, 2.25, 2, 2));
        Assert.True(Has(segs, 2.15, 2.25, 4, 2.25));
        Assert.Equal(0, BlackFills(f));
        Assert.Equal("open", (string?)Info(f, spot)["mark"]);
        Assert.Equal("finish", (string?)Info(f, spot)["reads"]);
    }

    [Fact]
    public void A_spot_s_own_mark_is_filled_half_black_or_a_symbol_writing_its_level()
    {
        var f = F();
        LayeredFloor(f);
        var spot = Spot(f, 2, 2, new JsonObject { ["mark"] = "filled" });
        Assert.Equal(1, BlackFills(f));
        Assert.Equal(4, Segments(f).Count);
        f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { [DimensionKinds.MarkKey] = "half" } });
        Assert.Equal(1, BlackFills(f));
        // Half black: the triangle's middle line besides, from the point up.
        Assert.True(Has(Segments(f), 2, 2, 2, 2.25));
        // A symbol (Lapin's spot level, its {point.elevation}): the level written by the symbol, no leader of Lapin's own.
        f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { [DimensionKinds.MarkKey] = BuiltinSymbols.Prefix + "spot-level" } });
        Assert.Contains("±0.00", Texts(f));
        Assert.False(Has(Segments(f), 2.15, 2.25, 4, 2.25));
        Assert.Equal(BuiltinSymbols.Prefix + "spot-level", (string?)Info(f, spot)["mark"]);
        // Back to the standards' (none: open).
        f.Run("element.update", new JsonObject { ["id"] = spot, ["attrs"] = new JsonObject { [DimensionKinds.MarkKey] = null } });
        Assert.Equal(0, BlackFills(f));
        Assert.Throws<CommandException>(() => Spot(f, 3, 3, new JsonObject { ["mark"] = "star" }));
    }

    [Fact]
    public void A_spot_reading_the_structure_on_a_layered_floor_writes_its_core_s_top()
    {
        var f = F();
        var floor = LayeredFloor(f);
        var finish = Spot(f, 1, 1);
        var structure = Spot(f, 3, 3, new JsonObject { ["reads"] = "structure" });
        Assert.Equal(floor, f.Model.Get(structure)!.Str(DimensionKinds.HostKey));
        Assert.Equal(0, (double)Info(f, finish)["value"]!, 6);
        // 10 mm of tiles and 60 mm of screed over the core.
        Assert.Equal(-0.07, (double)Info(f, structure)["value"]!, 6);
        Assert.Equal(0.07, (double)Info(f, structure)["finishOver"]!, 6);
        Assert.Contains("−0.07", Texts(f));
        Assert.Equal("structure", (string?)Info(f, structure)["reads"]);
        // Read the finish again from its properties: the top.
        f.Run("element.update", new JsonObject { ["id"] = structure, ["attrs"] = new JsonObject { [DimensionKinds.ReadsKey] = "finish" } });
        Assert.Equal(0, (double)Info(f, structure)["value"]!, 6);
        Assert.Throws<CommandException>(() => f.Run("element.update", new JsonObject { ["id"] = structure, ["attrs"] = new JsonObject { [DimensionKinds.ReadsKey] = "sideways" } }));
    }

    [Fact]
    public void The_standards_choose_the_mark_by_what_a_spot_stands_on_the_polish_way()
    {
        var f = F();
        LayeredFloor(f);
        BareFloor(f);
        var onFinish = Spot(f, 1, 1);
        var onStructure = Spot(f, 3, 3, new JsonObject { ["reads"] = "structure" });
        var onBare = Spot(f, 12, 2);
        // Without standards of the project's own: open, whatever they stand on, as before.
        Assert.Equal(0, BlackFills(f));
        Assert.Equal("structure", (string?)Info(f, onBare)["reads"]);
        Assert.Equal("finish", (string?)Info(f, onFinish)["reads"]);
        // The Polish preset: open on a finish, filled on the structure (a bare slab, or a spot reading a floor's core).
        f.Run("standards.options", new JsonObject { ["spotMarkFinish"] = "open", ["spotMarkStructure"] = "filled" });
        Assert.Equal("filled", (string?)Info(f, onStructure)["mark"]);
        Assert.Equal("filled", (string?)Info(f, onBare)["mark"]);
        Assert.Equal("open", (string?)Info(f, onFinish)["mark"]);
        Assert.Equal(2, BlackFills(f));
        // A spot's own mark goes before the standards'.
        f.Run("element.update", new JsonObject { ["id"] = onBare, ["attrs"] = new JsonObject { [DimensionKinds.MarkKey] = "open" } });
        Assert.Equal(1, BlackFills(f));
        // A symbol as the standards' mark, and back to Lapin's (null).
        f.Run("standards.options", new JsonObject { ["spotMarkFinish"] = BuiltinSymbols.Prefix + "spot-level" });
        Assert.Equal(BuiltinSymbols.Prefix + "spot-level", (string?)Info(f, onFinish)["mark"]);
        f.Run("standards.options", new JsonObject { ["spotMarkFinish"] = null, ["spotMarkStructure"] = null });
        Assert.Equal(0, BlackFills(f));
        Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["spotMarkStructure"] = "nothing-such" }));
    }

    [Fact]
    public void A_spot_in_a_section_takes_the_same_marks()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, -2), ["end"] = new JsonArray(7, -2), ["scale"] = 100 })!["id"]!;
        var spot = Spot(f, 2, 1.5, new JsonObject { ["reads"] = "structure" }, view);
        var before = BlackFills(f, view);
        Assert.Equal(1.5, (double)Info(f, spot)["value"]!, 6);
        f.Run("standards.options", new JsonObject { ["spotMarkStructure"] = "filled" });
        Assert.Equal(before + 1, BlackFills(f, view));
        // In a section a spot measures its point: reading the structure only chooses its mark.
        Assert.Equal(1.5, (double)Info(f, spot)["value"]!, 6);
    }
}
