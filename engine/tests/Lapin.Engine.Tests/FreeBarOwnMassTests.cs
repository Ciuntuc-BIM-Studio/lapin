using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A free bar's own area or mass per metre (decision 3405, the bridge script's mail of 13.12.2026, point 2c): a 15.7 mm prestressing
/// strand is 150 mm², not the 193.6 mm² of its diameter's circle, so four 10 m strands weigh 47.10 kg, not 60.79 kg. The body stays
/// the nominal diameter's.
/// </summary>
public class FreeBarOwnMassTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonObject Describe(Fixture f, string id) => (JsonObject)f.Session.Query("rebar.describeBar", new JsonObject { ["id"] = id })!;

    static double Weight(Fixture f, string id) => f.Session.Quantities(id).Single(s => s.Name == "Qto_ReinforcingElementBaseQuantities").Quantities.Single(q => q.Name == "Weight").Value;

    /// <summary>Four straight strands 10 m long, Ø15.7, 0.1 m apart.</summary>
    static string Strands(Fixture f, JsonObject? own = null)
    {
        var a = new JsonObject
        {
            ["points"] = new JsonArray(new JsonArray(0, 0, 1), new JsonArray(10, 0, 1)), ["diameter"] = 0.0157, ["count"] = 4, ["spacing"] = 0.1, ["direction"] = new JsonArray(0, 1, 0),
        };
        foreach (var (k, v) in own ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("rebar.addBar", a)!["id"]!;
    }

    [Fact]
    public void A_strand_of_150_mm2_is_counted_at_its_own_area_and_drawn_at_its_diameter()
    {
        var f = F();
        var plain = Strands(f);
        var strand = Strands(f, new JsonObject { ["area"] = 150 });
        // By the diameter: π·15.7²/4 = 193.593 mm², 1.519703 kg/m, 60.79 kg for 40 m.
        Assert.Equal(193.593, (double)Describe(f, plain)["area"]!, 3);
        Assert.Equal(1.51970, (double)Describe(f, plain)["massPerMetre"]!, 5);
        Assert.Equal(60.788, Weight(f, plain), 3);
        // Its own 150 mm²: 1.1775 kg/m, 47.10 kg.
        var d = Describe(f, strand);
        Assert.Equal(150, (double)d["area"]!, 6);
        Assert.Equal(1.1775, (double)d["massPerMetre"]!, 6);
        Assert.Equal(47.1, (double)d["mass"]!, 6);
        Assert.True((bool)d["ownMass"]!);
        Assert.Equal(47.1, Weight(f, strand), 6);
        // The same body as the plain one: the nominal diameter.
        Assert.Equal(Measure.Volume(f.Session.Geometry(plain)!.Parts[0].Solid), Measure.Volume(f.Session.Geometry(strand)!.Parts[0].Solid), 9);
        // In IFC its CrossSectionArea is 150 mm², its diameter 15.7 mm.
        var bar = f.Session.Catalog.All<IIfcReinforcingBars>().Select(x => x.BarOf(f.Model, f.Model.Get(strand)!)).OfType<IfcReinforcingBarShape>().Single();
        Assert.Equal(150e-6, bar.CrossSectionArea, 12);
        Assert.Equal(0.0157, bar.NominalDiameter, 9);
    }

    [Fact]
    public void The_schedules_count_its_own_mass_and_a_mark_of_two_masses_is_noted()
    {
        var f = F();
        var strand = Strands(f, new JsonObject { ["area"] = 150 });
        var entries = RebarSchedule.Entries(f.Model);
        var rows = RebarSchedule.Rows(entries, out var mass);
        Assert.Equal(47.1, mass, 6);
        Assert.Equal("47.10", rows[0][6]);
        var bending = (JsonObject)f.Session.Query("rebar.bendingSchedule", new JsonObject())!;
        Assert.Equal(47.1, (double)bending["rows"]![0]!.AsArray()[^1]!, 2);
        // Its mass per metre given instead (1.18 kg/m, before the area): 47.20 kg; null takes it off, back to the area's.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = strand, ["massPerMetre"] = 1.18 });
        Assert.Equal(47.2, (double)Describe(f, strand)["mass"]!, 6);
        f.Run("rebar.updateBar", new JsonObject { ["id"] = strand, ["massPerMetre"] = null });
        Assert.Equal(47.1, (double)Describe(f, strand)["mass"]!, 6);
        f.Run("rebar.updateBar", new JsonObject { ["id"] = strand, ["area"] = null });
        Assert.Equal(60.788, (double)Describe(f, strand)["mass"]!, 3);
        Assert.Throws<CommandException>(() => f.Run("rebar.updateBar", new JsonObject { ["id"] = strand, ["area"] = -1 }));
    }
}
