using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Decisions 1034 and 1035 (the user's answers of 03.12.2026): a pile's axial spring takes the soil (the study's k in series with
/// E·A/L, or a load test's Q/s as it is); a mirrored footing mirrors its piles, a copied one copies them; a pile type's cage (bars,
/// spiral or hoops, their anchorage into the footing by NP 123 9.4.4 and SR EN 1992-1-1 8.4) laid and scheduled.
/// </summary>
public class PileCageTests
{
    static Fixture Make() => new(new ArchitectureModule(), new StructureModule(), new Lapin.Drafting.DraftingModule(), new RebarModule());

    static string PileType(Fixture f, JsonObject? more = null)
    {
        var a = new JsonObject { ["name"] = "P60", ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.6, ["depth"] = 0.6 }, ["length"] = 12 };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("structure.createPileType", a)!["id"]!;
    }

    static (string Cap, List<string> Piles) Cap(Fixture f, string type, int cols = 2, int rows = 1)
    {
        var r = f.Run("structure.addPileCap", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["columns"] = cols, ["rows"] = rows })!;
        return ((string)r["id"]!, ((JsonArray)r["piles"]!).Select(x => (string)x!).ToList());
    }

    [Fact]
    public void The_axial_spring_takes_the_soil_in_series_or_a_load_tests_Q_over_s()
    {
        var f = Make();
        var type = PileType(f);
        var (_, piles) = Cap(f, type);
        var pile = f.Model.Get(piles[0])!;
        var body = StructureAnalytical.PileSpringOf(f.Model, pile)!;
        Assert.Equal("body", body.Basis);
        // The study's soil stiffness 200 MN/m on the type: 1/k = 1/(EA/L) + 1/k_soil.
        f.Run("structure.updateType", new JsonObject { ["id"] = type, ["soil"] = new JsonObject { ["kind"] = "soil", ["k"] = 200000 } });
        var soil = StructureAnalytical.PileSpringOf(f.Model, f.Model.Get(piles[0])!)!;
        Assert.Equal("soil", soil.Basis);
        Assert.Equal(1 / (1 / body.Kz + 1 / 200000.0), soil.Kz, 6);
        // A load test on one pile (its own): 1500 kN at 6 mm of head settlement, Q/s as it is.
        f.Run("structure.updatePile", new JsonObject { ["id"] = piles[0], ["soil"] = new JsonObject { ["kind"] = "test", ["load"] = 1500, ["settlement"] = 0.006 } });
        var test = StructureAnalytical.PileSpringOf(f.Model, f.Model.Get(piles[0])!)!;
        Assert.Equal(("test", 250000.0), (test.Basis, Math.Round(test.Kz, 6)));
        Assert.Equal("soil", StructureAnalytical.PileSpringOf(f.Model, f.Model.Get(piles[1])!)!.Basis);
        // Back to the type's; nonsense refused.
        f.Run("structure.updatePile", new JsonObject { ["id"] = piles[0], ["soil"] = null });
        Assert.Equal("soil", StructureAnalytical.PileSpringOf(f.Model, f.Model.Get(piles[0])!)!.Basis);
        Assert.Throws<CommandException>(() => f.Run("structure.updatePile", new JsonObject { ["id"] = piles[0], ["soil"] = new JsonObject { ["kind"] = "test", ["load"] = 1500 } }));
    }

    [Fact]
    public void The_analysis_says_which_stiffness_each_pile_took()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = (string)f.Run("structure.createPileType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.4, ["depth"] = 0.4 }, ["length"] = 10, ["soil"] = new JsonObject { ["kind"] = "soil", ["k"] = 150000 } })!["id"]!;
        var footings = f.Model.OfClass(IfcClass.Footing).Select(e => (JsonNode)e.Id).ToArray();
        f.Run("structure.pilesUnderFootings", new JsonObject { ["ids"] = new JsonArray(footings), ["typeId"] = type, ["columns"] = 2, ["rows"] = 2, ["edge"] = 0.35 });
        var run = f.Session.Query("analysis.run", [])!.AsObject();
        Assert.True((bool)run["ok"]!);
        var notes = string.Join(" ", run["notes"]!.AsArray().Select(x => (string?)x));
        Assert.Contains("16 the study's soil stiffness in series with E·A/L", notes);
        var k = StructureAnalytical.PileSpringOf(f.Model, f.Model.OfClass(IfcClass.Pile).First())!.Kz;
        var node = f.Session.Query("analysis.supportOptions", new JsonObject { ["id"] = (string)footings[0]! })!["nodes"]!.AsArray().Single()!;
        Assert.Equal(4 * k, (double)node["k"]![2]!, 3);
    }

    static Vec2 At(Fixture f, string id) => Args.PointOf(f.Model.Get(id)!.Attrs["at"]);

    [Fact]
    public void A_mirrored_footing_mirrors_its_piles_and_a_copied_one_copies_them()
    {
        var f = Make();
        var type = PileType(f, new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 } });
        var r = f.Run("structure.addPileCap", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 2, ["y"] = 0, ["columns"] = 2, ["rows"] = 1, ["rotation"] = 30 })!;
        var cap = (string)r["id"]!;
        var piles = ((JsonArray)r["piles"]!).Select(x => (string)x!).ToList();
        var before = piles.Select(p => At(f, p)).ToList();
        // Mirrored across the y axis: each pile across it, its rotation reflected (30° → 150°).
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cap), ["op"] = "mirror", ["a"] = new JsonArray(0.0, 0.0), ["b"] = new JsonArray(0.0, 1.0) });
        for (var i = 0; i < piles.Count; i++)
        {
            Assert.Equal(-before[i].X, At(f, piles[i]).X, 9);
            Assert.Equal(before[i].Y, At(f, piles[i]).Y, 9);
        }
        Assert.Equal(150, f.Model.Get(piles[0])!.Num("rotation"), 6);
        // Copied 5 m along y: the copy takes copies of the piles, under it; the piles stay.
        var count = f.Model.OfClass(IfcClass.Pile).Count();
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cap), ["op"] = "move", ["by"] = new JsonArray(0.0, 5.0), ["copy"] = true });
        var copy = f.Model.OfClass(IfcClass.Footing).Single(x => x.Id != cap);
        var copied = Piles.Under(f.Model, copy.Id).ToList();
        Assert.Equal(2, copied.Count);
        Assert.Equal(count + 2, f.Model.OfClass(IfcClass.Pile).Count());
        Assert.All(copied, p => Assert.Contains(piles, o => (At(f, o) + new Vec2(0, 5) - At(f, p.Id)).Length < 1e-9));
        Assert.Equal(2, Piles.Under(f.Model, cap).Count());
    }

    [Fact]
    public void A_pile_types_cage_is_laid_anchored_into_the_footing_and_scheduled()
    {
        var f = Make();
        var type = PileType(f);
        var (cap, piles) = Cap(f, type, 1, 1);
        f.Run("rebar.setPileBars", new JsonObject { ["id"] = type, ["count"] = 8, ["diameter"] = 0.016, ["cover"] = 0.075, ["spiral"] = new JsonObject { ["diameter"] = 0.008, ["pitch"] = 0.2 } });
        var pile = f.Model.Get(piles[0])!;
        var laid = PileBars.Of(f.Model, pile)!;
        Assert.Equal(8, laid.Bars.Count);
        // Pinned (the default): NP 123 9.4.4.1, 25 cm into the footing above its underside; from the cover over the toe.
        Assert.Equal(0.25, laid.Anchorage, 9);
        var level = Piles.Level(pile, f.Model);
        var underside = level.Top - Piles.EmbedOf(f.Model, pile);
        Assert.Equal(underside + 0.25 - (level.Bottom + 0.075), laid.BarLength, 9);
        // The bars inside the spiral: their axes 0.3 − 0.075 − 0.008 − 0.008 from the pile's.
        var c = Args.PointOf(pile.Attrs["at"]);
        Assert.All(laid.Bars, b => Assert.Equal(0.209, (new Vec2(b[0].X, b[0].Y) - c).Length, 9));
        // The spiral's length: its turns, each √((2πr)² + p²), r = 0.3 − 0.075 − 0.004.
        var r = 0.221;
        var turns = (level.Top - (level.Bottom + 0.075)) / 0.2;
        Assert.Equal(turns * Math.Sqrt(Math.Pow(2 * Math.PI * r, 2) + 0.04), laid.SpiralLength, 6);

        // Fixed: by calculation, SR EN 1992-1-1 8.4.4 (C25/30, B500C: lbd ≈ 40.4 Ø), at least 20 Ø.
        f.Run("structure.updateType", new JsonObject { ["id"] = type, ["connection"] = "fixed" });
        var fixedLaid = PileBars.Of(f.Model, f.Model.Get(piles[0])!)!;
        var fctd = 0.7 * 0.30 * Math.Pow(25, 2.0 / 3) / 1.5;
        Assert.Equal(0.016 / 4 * (500 / 1.15) / (2.25 * fctd), fixedLaid.Anchorage, 9);
        Assert.Contains("NP 123 9.4.4.2", fixedLaid.AnchorageRule);
        // The user's own anchorage wins.
        f.Run("rebar.setPileBars", new JsonObject { ["id"] = type, ["anchorage"] = 0.8 });
        Assert.Equal(0.8, PileBars.Of(f.Model, f.Model.Get(piles[0])!)!.Anchorage, 9);

        // The schedule: the 8 straight bars and the spiral, under the type's marks.
        var entries = PileBars.Entries(f.Model).ToList();
        Assert.Equal(8, entries.Single(e => e.Shape == "Straight bar").Count);
        Assert.Single(entries, e => e.Shape == "Spiral");
        Assert.NotEqual(0, entries[0].Mark);
        Assert.Throws<CommandException>(() => f.Run("rebar.setPileBars", new JsonObject { ["id"] = type, ["count"] = 2 }));
        _ = cap;
    }

    [Fact]
    public void A_rectangular_piles_cage_has_hoops()
    {
        var f = Make();
        var type = PileType(f, new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["length"] = 8 });
        var (_, piles) = Cap(f, type, 1, 1);
        f.Run("rebar.setPileBars", new JsonObject { ["id"] = type, ["count"] = 4, ["diameter"] = 0.02, ["cover"] = 0.05, ["spiral"] = new JsonObject { ["diameter"] = 0.008, ["pitch"] = 0.25 } });
        var laid = PileBars.Of(f.Model, f.Model.Get(piles[0])!)!;
        Assert.Equal(4, laid.Bars.Count);
        Assert.True(laid.Hoops > 30);
        Assert.Equal(laid.Hoops, PileBars.Entries(f.Model).Single(e => e.Shape == "Stirrup").Count);
    }
}
