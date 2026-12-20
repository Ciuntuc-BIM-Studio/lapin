using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A layer's declared sd (issue #262's remaining point): the product's water vapour diffusion-equivalent air layer thickness at its thickness,
/// which wins over μ·d in the Glaser check, a membrane of no thickness included. Expected values worked out independently with EN ISO 13788's
/// formulas (p_sat after Annex E, δ0 = 2·10⁻¹⁰ kg/(m·s·Pa), Rsi 0.13, Rse 0.04), as the reference cases of issue #262.
/// Materials (d m, λ W/mK, μ): plasterboard 0.0125, 0.25, 10; mineral wool 0.08, 0.035, 1; lime plaster 0.015, 0.70, 10;
/// hollow clay brick 0.25, 0.50, 10; mineral render 0.010, 0.90, 25. Inside 20 °C 65 %, outside 0 °C 85 %.
/// </summary>
public sealed class DeclaredSdTests
{
    static JsonObject P(string pset, string name, double value) => new() { ["pset"] = pset, ["name"] = name, ["value"] = value };

    static readonly Dictionary<string, (double Lambda, double Mu)> M = new()
    {
        ["Plasterboard"] = (0.25, 10), ["Mineral wool"] = (0.035, 1), ["Lime plaster"] = (0.70, 10), ["Hollow clay brick"] = (0.50, 10), ["Mineral render"] = (0.90, 25),
    };

    static JsonObject Layer(string material, double d, bool core = false, double? sd = null)
    {
        var o = new JsonObject { ["material"] = material, ["thickness"] = d, ["core"] = core };
        if (sd != null) o["declaredSd"] = sd;
        return o;
    }

    /// <summary>
    /// The wall insulated inside, with an airtight sheet of <paramref name="vclThickness"/> between the board and the wool (λ 0.35, no μ of its
    /// own) declaring <paramref name="sd"/>; listed from outside, as Lapin keeps them.
    /// </summary>
    static (Fixture F, string Type) Wall(double vclThickness, double? sd)
    {
        var f = new Fixture(new ArchitectureModule());
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Insulated inside",
            ["layers"] = new JsonArray(Layer("Mineral render", 0.010), Layer("Hollow clay brick", 0.25, true), Layer("Lime plaster", 0.015), Layer("Mineral wool", 0.08),
                Layer("Airtight sheet", vclThickness, sd: sd), Layer("Plasterboard", 0.0125)),
        })!["id"]!;
        foreach (var (n, v) in M)
            f.Run("material.setData", new JsonObject
            {
                ["id"] = Materials.Find(f.Model, n)!.Id,
                ["params"] = new JsonArray(P("Pset_MaterialThermal", "ThermalConductivity", v.Lambda), P("Pset_MaterialHygroscopic", "UpperVaporResistanceFactor", v.Mu)),
            });
        f.Run("material.setData", new JsonObject
        {
            ["id"] = Materials.Find(f.Model, "Airtight sheet")!.Id,
            ["params"] = new JsonArray(P("Pset_MaterialThermal", "ThermalConductivity", 0.35)),
        });
        return (f, type);
    }

    static CondensationResult Check((Fixture F, string Type) w) =>
        Condensation.Of(w.F.Model, w.F.Model.Get(w.Type)!, new CondensationConditions(20, 65, 0, 85, 0.25))!;

    static void Profile(CondensationResult c, double[] theta, double[] s, double[] pSat, double[] p)
    {
        Assert.True(c.Complete);
        Assert.Equal(theta.Length, c.Interfaces.Count);
        for (var k = 0; k < theta.Length; k++)
        {
            // The expected values to the figures given: θ to 0.01 °C, s′ to 1 mm, pressures to 0.1 Pa.
            Assert.Equal(theta[k], c.Interfaces[k].Theta, 0.0051);
            Assert.Equal(s[k], c.Interfaces[k].S, 0.00051);
            Assert.Equal(pSat[k], c.Interfaces[k].PSat, 0.051);
            Assert.Equal(p[k], c.Interfaces[k].P!.Value, 0.051);
        }
    }

    [Fact]
    public void A_declared_sd_wins_over_mu_times_d_and_stops_the_condensation()
    {
        // Without it the sheet has no μ (none of its own, none Lapin knows by its name): incomplete, and named.
        var none = Check(Wall(0.0002, null));
        Assert.Contains("Airtight sheet (μ)", none.Missing);

        // A 0.2 mm layer declaring sd 20 m: reference case C of issue #262 (there as μ 100000 × 0.2 mm), no condensation.
        var w = Wall(0.0002, 20);
        var c = Check(w);
        var vcl = Assert.Single(c.Layers, l => l.Name == "Airtight sheet");
        Assert.Equal("declared", vcl.MuSource);
        Assert.Equal(20, vcl.Sd!.Value, 9);
        Assert.Equal(100000, vcl.Mu!.Value, 6);
        Assert.Equal(3.0388, c.RTotal, 4);
        Profile(c, [19.14, 18.82, 18.81, 3.77, 3.63, 0.34, 0.26], [0, 0.125, 20.125, 20.205, 20.355, 22.855, 23.105],
            [2216.0, 2171.0, 2170.5, 799.7, 791.8, 625.6, 622.3], [1519.0, 1513.6, 647.9, 644.5, 638.0, 529.7, 518.9]);
        Assert.False(c.Condenses);

        // The thermal query shows it as the layer's sd, marked declared.
        var t = Thermal.Of(w.F.Model, w.F.Model.Get(w.Type)!)!;
        var tl = Assert.Single(t.Layers, l => l.Name == "Airtight sheet");
        Assert.Equal([20.0], tl.Sd);
        var q = (JsonObject)w.F.Session.Query("thermal.of", new JsonObject { ["id"] = w.Type })!;
        var ql = ((JsonArray)q["layers"]!).Select(x => (JsonObject)x!).Single(x => (string?)x["name"] == "Airtight sheet");
        Assert.True((bool)ql["sdDeclared"]!);
        Assert.Equal(20, (double)((JsonArray)ql["sd"]!)[0]!);
    }

    [Fact]
    public void A_membrane_of_no_thickness_takes_its_declared_sd()
    {
        // sd 1 m on a membrane of no thickness (R 0): not enough here. By hand: (1519.0 − 799.7)/1.205 = 596.93 Pa/m in,
        // (799.7 − 518.9)/(4.105 − 1.205) = 96.83 Pa/m out, g_c = 2·10⁻¹⁰ × (596.93 − 96.83) = 1.0002·10⁻⁷ kg/(m²·s), on the wool's cold face.
        var c = Check(Wall(0, 1));
        var vcl = Assert.Single(c.Layers, l => l.Name == "Airtight sheet");
        Assert.Equal("declared", vcl.MuSource);
        Assert.Null(vcl.Mu);
        Assert.Equal(3.0383, c.RTotal, 4);
        Profile(c, [19.14, 18.82, 18.82, 3.77, 3.63, 0.34, 0.26], [0, 0.125, 1.125, 1.205, 1.355, 3.855, 4.105],
            [2216.0, 2170.9, 2170.9, 799.7, 791.8, 625.6, 622.3], [1519.0, 1444.4, 847.5, 799.7, 785.2, 543.1, 518.9]);
        var plane = Assert.Single(c.Interfaces, i => i.Condenses);
        Assert.Equal(3, plane.Position);
        Assert.Equal(1.0002e-7, plane.Rate!.Value, 10);

        // At sd 20 m the same membrane stops it.
        Assert.False(Check(Wall(0, 20)).Condenses);
    }

    [Fact]
    public void The_declared_sd_has_one_limit_travels_with_the_type_and_goes_to_ifc_and_back()
    {
        var (f, type) = Wall(0.0002, 20);
        void Relayer(double? sd) => f.Run("architecture.updateWallType", new JsonObject
        {
            ["id"] = type,
            ["layers"] = new JsonArray(Layer("Mineral render", 0.010), Layer("Hollow clay brick", 0.25, true), Layer("Lime plaster", 0.015), Layer("Mineral wool", 0.08),
                Layer("Airtight sheet", 0.0002, sd: sd), Layer("Plasterboard", 0.0125)),
        });
        Assert.Throws<CommandException>(() => Relayer(0));
        Assert.Throws<CommandException>(() => Relayer(-1));
        Assert.Throws<CommandException>(() => Relayer(5000.5));
        Assert.Throws<CommandException>(() => Relayer(0.0005));    // below 1 mm: the editors' floor, so no value is changed on a save
        Relayer(LayerSets.MinDeclaredSd);
        Assert.Equal(0.001, LayerSets.LayersOf(f.Model, type)[4].DeclaredSd);
        // An object or an array is refused, never dropped; null is none.
        void RelayerNode(JsonNode? sd)
        {
            var layers = new JsonArray(Layer("Mineral render", 0.010), Layer("Hollow clay brick", 0.25, true), Layer("Lime plaster", 0.015), Layer("Mineral wool", 0.08),
                Layer("Airtight sheet", 0.0002), Layer("Plasterboard", 0.0125));
            layers[4]!.AsObject()["declaredSd"] = sd;
            f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = layers });
        }
        Assert.Throws<CommandException>(() => RelayerNode(new JsonObject { ["value"] = 20 }));
        Assert.Throws<CommandException>(() => RelayerNode(new JsonArray()));
        Assert.Throws<CommandException>(() => RelayerNode(JsonValue.Create("twenty")));
        RelayerNode(null);
        Assert.Null(LayerSets.LayersOf(f.Model, type)[4].DeclaredSd);
        Relayer(5000);
        Relayer(20);
        Assert.Equal(20, LayerSets.LayersOf(f.Model, type)[4].DeclaredSd);
        // A type with the sd and one without are two build-ups (type reuse).
        var with = LayerSets.LayersOf(f.Model, type);
        Assert.NotEqual(WallThickness.Key(with), WallThickness.Key([.. with.Select(l => l with { DeclaredSd = null })]));
        // As a command gives it again (copy, type files).
        Assert.Equal(20, LayerSets.SpecOf(f.Model, with[4]).DeclaredSd);

        f.Wall(0, 0, 6, 0, type);   // a type's layer set goes to IFC with its walls
        var dir = Path.Combine(Path.GetTempPath(), $"sd-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var ifc = Path.Combine(dir, "sd.ifc");
            IfcExport.Write(f.Session, ifc, null);
            var text = File.ReadAllText(ifc);
            Assert.Contains("'Lapin_LayerThermal'", text);
            Assert.Contains("'EquivalentAirLayerThickness',$,IFCPOSITIVELENGTHMEASURE(20.)", text);
            var b = new Fixture(new ArchitectureModule());
            IfcImport.Run(b.Session, ifc, null, out _);
            var back = b.Model.OfClass(IfcClass.WallType).Single(x => x.Name == "Insulated inside");
            Assert.Equal(new double?[] { null, null, null, null, 20, null }, LayerSets.LayersOf(b.Model, back.Id).Select(l => l.DeclaredSd));

            // A file declaring 9000 m (a slip): left out, said, the layer back on μ·d; the type stays saveable.
            File.WriteAllText(ifc, text.Replace("IFCPOSITIVELENGTHMEASURE(20.)", "IFCPOSITIVELENGTHMEASURE(9000.)"));
            var c = new Fixture(new ArchitectureModule());
            var result = IfcImport.Run(c.Session, ifc, null, out _);
            Assert.Contains(result.Notes, n => n.StartsWith("1 layer(s) declared an sd outside 0.001–5000 m", StringComparison.Ordinal));
            var back2 = c.Model.OfClass(IfcClass.WallType).Single(x => x.Name == "Insulated inside");
            Assert.All(LayerSets.LayersOf(c.Model, back2.Id), l => Assert.Null(l.DeclaredSd));

            // And one below 1 mm (0.1 nm here): left out the same way, never kept as a zero that would make the type unsaveable.
            File.WriteAllText(ifc, text.Replace("IFCPOSITIVELENGTHMEASURE(20.)", "IFCPOSITIVELENGTHMEASURE(0.0000000001)"));
            var d = new Fixture(new ArchitectureModule());
            result = IfcImport.Run(d.Session, ifc, null, out _);
            Assert.Contains(result.Notes, n => n.StartsWith("1 layer(s) declared an sd outside 0.001–5000 m", StringComparison.Ordinal));
            var back3 = d.Model.OfClass(IfcClass.WallType).Single(x => x.Name == "Insulated inside");
            Assert.All(LayerSets.LayersOf(d.Model, back3.Id), l => Assert.Null(l.DeclaredSd));
            // And the smallest one a layer takes goes there and back unchanged.
            File.WriteAllText(ifc, text.Replace("IFCPOSITIVELENGTHMEASURE(20.)", "IFCPOSITIVELENGTHMEASURE(0.001)"));
            var e = new Fixture(new ArchitectureModule());
            IfcImport.Run(e.Session, ifc, null, out _);
            var back4 = e.Model.OfClass(IfcClass.WallType).Single(x => x.Name == "Insulated inside");
            Assert.Equal(0.001, LayerSets.LayersOf(e.Model, back4.Id)[4].DeclaredSd);
        }
        finally { Directory.Delete(dir, true); }
    }
}
