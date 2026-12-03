using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Decisions 1026 and 1027 (the user's answers of 03.12.2026): a pile's head goes into its footing as NP 123 9.4.4 says by its
/// connection (5 cm pinned, 15 cm fixed), its bars' least anchorage said; a pile cap's defaults NP 123 9.3.1 and 9.4.3's; piles
/// go with the footing they carry when it moves or turns, in the same undo step; in the analysis a pile cap rests on its piles'
/// axial springs (E·A/L each, Σk and Σk·d² for the group).
/// </summary>
public class PileFoundationTests
{
    static Fixture Make() => new(new ArchitectureModule(), new StructureModule(), new Lapin.Drafting.DraftingModule());

    static string PileType(Fixture f, JsonObject? more = null)
    {
        var a = new JsonObject { ["name"] = "P60", ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.6, ["depth"] = 0.6 }, ["length"] = 12 };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("structure.createPileType", a)!["id"]!;
    }

    static string Pad(Fixture f, double x, double y, double size = 2.4, double height = 0.8)
    {
        var t = (string)f.Run("structure.createPadType", new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["length"] = size, ["width"] = size, ["height"] = height }), ["bottom"] = -1.0 })!["id"]!;
        return (string)f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = t, ["x"] = x, ["y"] = y })!["id"]!;
    }

    [Fact]
    public void The_head_goes_into_its_footing_as_NP_123_says_by_its_connection()
    {
        var f = Make();
        var pad = Pad(f, 0, 0);
        var bottom = PadFootings.Level(f.Model.Get(pad)!, f.Model)!.Bottom;
        var pinned = PileType(f);
        var fixedType = PileType(f, new JsonObject { ["name"] = "P60 fixed", ["connection"] = "fixed" });
        var a = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = pinned, ["x"] = -0.5, ["y"] = 0 })!["id"]!;
        var b = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = fixedType, ["x"] = 0.5, ["y"] = 0 })!["id"]!;
        // NP 123 9.4.4.1: articulated, 5 cm; 9.4.4.2: fixed, 15 cm.
        Assert.Equal(bottom + 0.05, Piles.Level(f.Model.Get(a)!, f.Model).Top, 9);
        Assert.Equal(bottom + 0.15, Piles.Level(f.Model.Get(b)!, f.Model).Top, 9);
        // The type's own, then the pile's own, then back.
        f.Run("structure.updateType", new JsonObject { ["id"] = pinned, ["embed"] = 0.1 });
        Assert.Equal(bottom + 0.1, Piles.Level(f.Model.Get(a)!, f.Model).Top, 9);
        f.Run("structure.updatePile", new JsonObject { ["id"] = a, ["embed"] = 0.2 });
        Assert.Equal(bottom + 0.2, Piles.Level(f.Model.Get(a)!, f.Model).Top, 9);
        f.Run("structure.updatePile", new JsonObject { ["id"] = a, ["embed"] = null });
        f.Run("structure.updateType", new JsonObject { ["id"] = pinned, ["embed"] = null });
        Assert.Equal(bottom + 0.05, Piles.Level(f.Model.Get(a)!, f.Model).Top, 9);
        // The bars' least anchorage, said: 25 cm articulated, 20 Ø (ribbed) fixed.
        var la = (JsonObject)f.Session.Query("structure.pileLevel", new JsonObject { ["id"] = a })!;
        Assert.Equal(0.25, (double)la["barAnchorage"]!["metres"]!, 9);
        var lb = (JsonObject)f.Session.Query("structure.pileLevel", new JsonObject { ["id"] = b })!;
        Assert.Equal(20, (int)lb["barAnchorage"]!["diameters"]!);
        Assert.Equal("fixed", (string)lb["connection"]!);
        Assert.Throws<CommandException>(() => PileType(f, new JsonObject { ["connection"] = "welded" }));
    }

    [Fact]
    public void A_pile_cap_spaces_its_piles_and_edges_as_NP_123_says()
    {
        var f = Make();
        // Bored Ø600, 12 m: 2d + D/100 = 1.32 m apart (9.3.1); the outer face one d (≥ 25 cm) from the edge: 0.3 + 0.6 = 0.9 (9.4.3).
        var bored = PileType(f);
        var r = f.Run("structure.addPileCap", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = bored, ["x"] = 0, ["y"] = 0, ["columns"] = 2, ["rows"] = 1 })!;
        var step = PadFootings.Steps(f.Model.RelatingOf((string)r["id"]!, IfcClass.RelDefinesByType)!).Single();
        Assert.Equal(1.32 + 2 * 0.9, step.Length, 9);
        Assert.Equal(2 * 0.9, step.Width, 9);
        // Driven 300 × 300: 3d = 0.9 apart; the edge 0.15 + max(0.3, 0.25).
        var driven = PileType(f, new JsonObject { ["name"] = "D30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["predefinedType"] = "DRIVEN" });
        var r2 = f.Run("structure.addPileCap", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = driven, ["x"] = 10, ["y"] = 0, ["columns"] = 3, ["rows"] = 1 })!;
        var s2 = PadFootings.Steps(f.Model.RelatingOf((string)r2["id"]!, IfcClass.RelDefinesByType)!).Single();
        Assert.Equal(2 * 0.9 + 2 * 0.45, s2.Length, 9);
    }

    static Vec2 At(Fixture f, string id) => Args.Point(f.Model.Get(id)!.Attrs["at"], "at");

    [Fact]
    public void Piles_go_with_the_footing_they_carry_in_the_same_undo_step()
    {
        var f = Make();
        var type = PileType(f);
        var r = f.Run("structure.addPileCap", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["columns"] = 2, ["rows"] = 1, ["spacing"] = 2.0 })!;
        var cap = (string)r["id"]!;
        var piles = ((JsonArray)r["piles"]!).Select(x => (string)x!).ToList();
        var before = piles.Select(p => At(f, p)).ToList();
        // Moved 3 m along x and turned 90° about its point (element.transform), the piles with it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cap), ["op"] = "move", ["by"] = new JsonArray(3.0, 1.0) });
        Assert.All(piles.Zip(before), x => Assert.Equal(0, (x.Second + new Vec2(3, 1) - At(f, x.First)).Length, 9));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cap), ["op"] = "rotate", ["center"] = new JsonArray(3.0, 1.0), ["angle"] = 90.0 });
        var turned = piles.Select(p => At(f, p) - new Vec2(3, 1)).ToList();
        Assert.Equal(0, turned[0].X, 9);
        Assert.Equal(1.0, Math.Abs(turned[0].Y), 9);
        Assert.Equal(90, f.Model.Get(piles[0])!.Num("rotation"), 6);
        // GlobalIds kept; one step each: undone, the turn goes and the piles with it.
        Assert.All(piles, p => Assert.NotNull(f.Model.Get(p)));
        f.Session.Undo();
        Assert.All(piles.Zip(before), x => Assert.Equal(0, (x.Second + new Vec2(3, 1) - At(f, x.First)).Length, 9));
        // A pile moved itself with its footing (both selected) is moved once.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cap, piles[0]), ["op"] = "move", ["by"] = new JsonArray(1.0, 0.0) });
        Assert.Equal(0, (before[0] + new Vec2(4, 1) - At(f, piles[0])).Length, 9);
        Assert.Equal(0, (before[1] + new Vec2(4, 1) - At(f, piles[1])).Length, 9);
    }

    [Fact]
    public void In_the_analysis_a_pile_cap_rests_on_its_piles_axial_springs()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = (string)f.Run("structure.createPileType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.4, ["depth"] = 0.4 }, ["length"] = 10 })!["id"]!;
        var footings = f.Model.OfClass(IfcClass.Footing).Select(e => (JsonNode)e.Id).ToArray();
        f.Run("structure.pilesUnderFootings", new JsonObject { ["ids"] = new JsonArray(footings), ["typeId"] = type, ["columns"] = 2, ["rows"] = 2, ["edge"] = 0.35 });
        var run = f.Session.Query("analysis.run", [])!.AsObject();
        Assert.True((bool)run["ok"]!, run["notes"]!.ToJsonString());
        Assert.Equal(4, (int)run["supports"]!["piles"]!);
        foreach (var c in run["cases"]!.AsArray()) Assert.True((bool)c!["balanced"]!, c.ToJsonString());
        // Each pile E·A/L (C25/30's Ecm, 33 GPa, Lapin's indicative concrete), four under each footing.
        var k = Lapin.Structure.StructureAnalytical.PileSpringOf(f.Model, f.Model.OfClass(IfcClass.Pile).First())!.Kz;
        var e = Lapin.Platform.Analysis.StructuralMaterials.Of(f.Model, f.Model.Get(Place2(f))!).ForBars().E!.Value;
        Assert.Equal(e * Math.PI * 0.04 / 10 / 1000, k, 6);
        var opts = f.Session.Query("analysis.supportOptions", new JsonObject { ["id"] = (string)footings[0]! })!.AsObject();
        var node = opts["nodes"]!.AsArray().Single()!.AsObject();
        Assert.Equal(4 * k, (double)node["k"]![2]!, 3);
        Assert.False((bool)node["held"]![2]!);
        // Each column's foot settles its reaction over 4k (G1).
        var g1 = f.Session.Query("analysis.results", new JsonObject { ["case"] = "G1" })!.AsObject();
        foreach (var rx in g1["reactions"]!.AsArray().Select(x => x!.AsObject()))
        {
            var nd = g1["nodes"]!.AsArray().Select(x => x!.AsObject()).First(x => x["at"]!.ToJsonString() == rx["at"]!.ToJsonString());
            Assert.Equal(-(double)rx["f"]![2]! / (4 * k), (double)nd["d"]![2]!, 9);
        }
        // Springs given on the footing (the geotechnical engineer's) take the piles' place.
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(footings.Select(x => x!.DeepClone()).ToArray()), ["springs"] = new JsonArray(null, null, 50000, null, null, null) });
        var run2 = f.Session.Query("analysis.run", [])!.AsObject();
        Assert.Null(run2["supports"]!["piles"]);
    }

    static string Place2(Fixture f) => f.Model.RelatingOf(f.Model.OfClass(IfcClass.Pile).First().Id, IfcClass.RelDefinesByType)!.Str("material")!;
}
