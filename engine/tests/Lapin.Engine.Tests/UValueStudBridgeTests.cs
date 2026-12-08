using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Lapin.Wood;

namespace Lapin.Engine.Tests;

/// <summary>
/// Layers bridged by studs (forum topic 412, Andras; decisions 1880–1882): a layer's studs given by their width and centre-to-centre
/// spacing (the fraction derived and shown), or by the fraction as a labelled fallback; the U-value by EN ISO 6946 § 6.7.2's upper
/// and lower limits, RT their mean, e the relative error; metal studs flagged, not computed; a timber-frame wall type's core bridged by
/// its frame's studs, live. Every expected number is worked out by hand in the comments, not taken from the code.
/// </summary>
public sealed class UValueStudBridgeTests
{
    static void Lambda(Fixture f, string material, double lambda)
    {
        var id = Materials.Find(f.Model, material)!.Id;
        f.Run("material.setData", new JsonObject { ["id"] = id, ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialThermal", ["name"] = "ThermalConductivity", ["value"] = lambda }) });
    }

    static JsonObject Layer(string material, double thickness, bool core = false, JsonObject? bridge = null)
    {
        var o = new JsonObject { ["material"] = material, ["thickness"] = thickness, ["core"] = core };
        if (bridge != null) o["bridge"] = bridge;
        return o;
    }

    /// <summary>Gypsum board 12.5 (λ 0.25) / Mineral wool 150 (λ 0.04) bridged by timber studs (λ 0.12) / Fibreboard 60 (λ 0.05); every λ the material's own.</summary>
    static (Fixture F, string Type) Frame(JsonObject bridge, Fixture? fixture = null)
    {
        var f = fixture ?? new Fixture(new ArchitectureModule());
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Timber frame 150",
            ["layers"] = new JsonArray(Layer("Gypsum board", 0.0125), Layer("Mineral wool", 0.15, true, bridge), Layer("Fibreboard", 0.06)),
        })!["id"]!;
        Lambda(f, "Gypsum board", 0.25);
        Lambda(f, "Mineral wool", 0.04);
        Lambda(f, "Fibreboard", 0.05);
        Lambda(f, (string)bridge["material"]!, 0.12);
        return (f, type);
    }

    // The worked example, by hand (EN ISO 6946:2017 § 6.7.2), studs 50 mm wide at 625 mm centres: f = 50 / 625 = 0.08.
    //   R: gypsum 0.0125 / 0.25 = 0.05; wool 0.15 / 0.04 = 3.75; stud 0.15 / 0.12 = 1.25; fibreboard 0.06 / 0.05 = 1.2; Rsi 0.13, Rse 0.04.
    //   Section a (through the wool):  RTa = 0.13 + 0.05 + 3.75 + 1.2 + 0.04 = 5.17
    //   Section b (through a stud):    RTb = 0.13 + 0.05 + 1.25 + 1.2 + 0.04 = 2.67
    //   Upper limit: 1 / R'T = 0.92 / 5.17 + 0.08 / 2.67 = 0.1779497 + 0.0299625 = 0.2079122  →  R'T = 4.809721
    //   Lower limit: 1 / Rj = 0.92 / 3.75 + 0.08 / 1.25 = 0.2453333 + 0.064 = 0.3093333 → Rj = 3.232759;
    //                R''T = 0.13 + 0.05 + 3.232759 + 1.2 + 0.04 = 4.652759
    //   RT = (4.809721 + 4.652759) / 2 = 4.731240;  U = 1 / 4.731240 = 0.211361 W/m²K
    //   e = (4.809721 − 4.652759) / (2 × 4.731240) = 0.156962 / 9.462480 = 0.016588 (1.66 %)
    const double RUpper = 4.809721, RLower = 4.652759, RT = 4.731240, U = 0.211361, E = 0.016588;

    [Fact]
    public void Studs_by_width_and_spacing_give_the_hand_worked_upper_and_lower_limits()
    {
        var (f, type) = Frame(new JsonObject { ["material"] = "Timber stud", ["width"] = 0.05, ["spacing"] = 0.625 });
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.True(t.Complete);
        Assert.True(t.Bridged);
        var b = t.Layers[1].Bridge!;
        Assert.Equal(("Timber stud", 0.05, 0.625), (b.Material, b.Width!.Value, b.Spacing!.Value));
        // The fraction derived, not typed: 50 / 625.
        Assert.Equal(0.08, b.Fraction!.Value, 9);
        Assert.False(b.FractionTyped);
        Assert.Equal(("material", 0.12, 1.25), (b.Source, b.Lambda!.Value, Math.Round(b.R!.Value, 9)));
        Assert.Equal(RUpper, t.RUpper!.Value, 5);
        Assert.Equal(RLower, t.RLower!.Value, 5);
        Assert.Equal(RT, t.RTotal, 5);
        Assert.Equal(U, t.U!.Value, 6);
        Assert.Equal(E, t.Error!.Value, 5);
        Assert.Equal(RT - 0.13 - 0.04, t.RLayers, 5);
        // Without the studs, the wool alone: 1 / (0.13 + 0.05 + 3.75 + 1.2 + 0.04) = 1 / 5.17 = 0.193424: the studs cost 0.018 W/m²K.
        Assert.True(t.U > 1 / 5.17);
        // The query says it too, for the properties' Thermal section.
        var wall = f.Wall(0, 0, 5, 0, type);
        var q = (JsonObject)f.Session.Query("thermal.of", new JsonObject { ["id"] = wall })!;
        Assert.True((bool)q["bridged"]!);
        Assert.Equal(0.08, (double)q["layers"]![1]!["bridge"]!["fraction"]!, 6);
        Assert.Equal(0.2114, (double)q["u"]!, 4);
        Assert.Equal(0.0166, (double)q["error"]!, 4);
        // IFC and the fields take the bridged U.
        Assert.Equal("0.211", TagText.Value(f.Model, f.Model.Get(wall)!, "ThermalTransmittance"));
    }

    [Fact]
    public void The_fraction_typed_is_the_fallback_and_width_and_spacing_win_over_it()
    {
        // The fraction typed as a fallback: 0.08, the same as 50 at 625 above, gives the same U.
        var (f, type) = Frame(new JsonObject { ["material"] = "Timber stud", ["fraction"] = 0.08 });
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.True(t.Layers[1].Bridge!.FractionTyped);
        Assert.Equal(U, t.U!.Value, 6);
        var stored = LayerSets.LayersOf(f.Model, type)[1].Bridge!;
        Assert.Equal((null, null, 0.08), (stored.Width, stored.Spacing, stored.Fraction));
        // Given with width and spacing, the fraction is dropped: it is worked out from them on every ask, never stored.
        var (g, type2) = Frame(new JsonObject { ["material"] = "Timber stud", ["width"] = 0.045, ["spacing"] = 0.6, ["fraction"] = 0.5 });
        var s2 = LayerSets.LayersOf(g.Model, type2)[1].Bridge!;
        Assert.Null(s2.Fraction);
        Assert.Equal(0.075, Thermal.Of(g.Model, g.Model.Get(type2)!)!.Layers[1].Bridge!.Fraction!.Value, 9);
    }

    [Fact]
    public void Setting_the_studs_is_one_undo_step_and_they_travel_with_the_type()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Frame", ["layers"] = new JsonArray(Layer("Gypsum board", 0.0125), Layer("Mineral wool", 0.15, true)),
        })!["id"]!;
        Assert.Null(LayerSets.LayersOf(f.Model, type)[1].Bridge);
        f.Run("architecture.updateWallType", new JsonObject
        {
            ["id"] = type, ["layers"] = new JsonArray(Layer("Gypsum board", 0.0125), Layer("Mineral wool", 0.15, true, new JsonObject { ["material"] = "Timber stud", ["width"] = 0.045, ["spacing"] = 0.6 })),
        });
        var b = LayerSets.LayersOf(f.Model, type)[1].Bridge!;
        Assert.Equal("Timber stud", f.Model.Get(b.Material)!.Name);
        Assert.Equal(0.075, b.Share!.Value, 9);
        // The type's file carries them, and reads them back.
        var json = (JsonObject)TypeExchange.Json(f.Model)["types"]!.AsArray().First(t => (string?)t!["name"] == "Frame")!;
        Assert.Equal(0.6, (double)json["layers"]![1]!["bridge"]!["spacing"]!, 9);
        Assert.Equal(0.045, TypeExchange.Read(new JsonObject { ["types"] = new JsonArray(json.DeepClone()) }.ToJsonString())[0].Layers[1].Bridge!.Width!.Value, 9);
        f.Session.Undo();
        Assert.Null(LayerSets.LayersOf(f.Model, type)[1].Bridge);
    }

    [Fact]
    public void Studs_that_are_not_whole_are_refused()
    {
        var f = new Fixture(new ArchitectureModule());
        void Refused(JsonObject bridge) => Assert.Throws<CommandException>(() => f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Bad", ["layers"] = new JsonArray(Layer("Mineral wool", 0.15, true, bridge)),
        }));
        Refused(new JsonObject { ["width"] = 0.045, ["spacing"] = 0.6 });                           // no material
        Refused(new JsonObject { ["material"] = "Timber", ["width"] = 0.045 });                      // no spacing
        Refused(new JsonObject { ["material"] = "Timber", ["width"] = 0.6, ["spacing"] = 0.45 });     // wider than their spacing
        Refused(new JsonObject { ["material"] = "Timber", ["fraction"] = 1.5 });                     // a fraction over 1
        Refused(new JsonObject { ["material"] = "Timber" });                                         // neither
    }

    [Fact]
    public void Metal_studs_are_flagged_and_not_computed()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Drywall", ["layers"] = new JsonArray(Layer("Gypsum board", 0.0125), Layer("Mineral wool", 0.075, true, new JsonObject { ["material"] = "Steel C-stud", ["width"] = 0.05, ["spacing"] = 0.6 }), Layer("Gypsum board", 0.0125)),
        })!["id"]!;
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.True(t.Layers[1].Bridge!.Metal);
        Assert.Null(t.U);
        Assert.Contains("Mineral wool (metal studs)", t.Missing);
        Assert.Contains(t.Notes, n => n.Contains("metal studs", StringComparison.Ordinal));
        Assert.Null(t.RUpper);
    }

    [Fact]
    public void A_timber_frame_wall_takes_its_studs_from_the_framing_live()
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule(), new WoodModule());
        // The core's own studs named by a fraction: the frame's width and spacing replace it, their material is kept.
        var (_, type) = Frame(new JsonObject { ["material"] = "Timber stud", ["fraction"] = 0.3 }, f);
        f.Run("architecture.updateWallType", new JsonObject
        {
            ["id"] = type,
            ["layers"] = new JsonArray(Layer("Gypsum board", 0.0125), Layer("Mineral wool", 0.145, true, new JsonObject { ["material"] = "Timber stud", ["fraction"] = 0.3 }), Layer("Fibreboard", 0.06)),
        });
        var wall = f.Wall(0, 0, 6, 0, type);
        f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = FrameSpec.Nordic.ToJson() });
        // By hand, Nordic 45 × 145 at 600: f = 45 / 600 = 0.075; wool 0.145 / 0.04 = 3.625; stud 0.145 / 0.12 = 1.208333.
        //   RTa = 0.13 + 0.05 + 3.625 + 1.2 + 0.04 = 5.045; RTb = 0.13 + 0.05 + 1.208333 + 1.2 + 0.04 = 2.628333
        //   1 / R'T = 0.925 / 5.045 + 0.075 / 2.628333 = 0.1833499 + 0.0285352 = 0.2118850 → R'T = 4.719540
        //   1 / Rj = 0.925 / 3.625 + 0.075 / 1.208333 = 0.2551724 + 0.0620690 = 0.3172414 → Rj = 3.152174; R''T = 1.42 + 3.152174 = 4.572174
        //   RT = (4.719540 + 4.572174) / 2 = 4.645857, U = 1 / 4.645857 = 0.215246
        var t = Thermal.Of(f.Model, f.Model.Get(wall)!)!;
        var b = t.Layers[1].Bridge!;
        Assert.Equal(("framing", "Timber stud", 0.045, 0.6), (b.From, b.Material, b.Width!.Value, b.Spacing!.Value));
        Assert.Equal(4.719540, t.RUpper!.Value, 5);
        Assert.Equal(4.572174, t.RLower!.Value, 5);
        Assert.Equal(0.215246, t.U!.Value, 5);
        // The type reads the same.
        Assert.Equal(t.U, Thermal.Of(f.Model, f.Model.Get(type)!)!.U);
        // The frame's spacing changed, the U follows at once: 45 at 400 puts more timber through the wool.
        f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = (FrameSpec.Nordic with { Spacing = 0.4 }).ToJson() });
        var closer = Thermal.Of(f.Model, f.Model.Get(wall)!)!;
        Assert.Equal(0.1125, closer.Layers[1].Bridge!.Fraction!.Value, 9);
        Assert.True(closer.U > t.U);
        // No frame: the layer's own fallback fraction again.
        f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = null });
        var own = Thermal.Of(f.Model, f.Model.Get(wall)!)!.Layers[1].Bridge!;
        Assert.Equal(("layer", 0.3), (own.From, own.Fraction!.Value));
    }
}
