using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The dynamic thermal characteristics (EN ISO 13786, issue #290) against numbers that are not Lapin's: the standard's own example of a
/// 200 mm concrete wall (as QuickField's verification page quotes it), four build-ups of a published TerMus report (Università del Molise,
/// annex RC.I5, sheets MR1, MR2, SS1, SI1), and the same cases cut into 4000 resistance-capacity slices a layer, a second method that
/// shares nothing with the matrices but the heat balance. The last are the values to five figures here.
/// </summary>
public sealed class ThermalDynamicsTests
{
    static JsonObject P(string pset, string name, double value) => new() { ["pset"] = pset, ["name"] = name, ["value"] = value };

    /// <summary>A layer from the room outwards; <paramref name="R"/>: an air layer or a declared resistance.</summary>
    static ThermalLayer L(string name, double d, double lambda, double rho, double c) => new(0, name, name, null, d, lambda, "material", null, d / lambda, null, rho, c);
    static ThermalLayer Air(double d, double r) => new(0, "Air", "Air", null, d, null, "air", null, r);

    static readonly ThermalLayer Gypsum = L("Gypsum board", 0.015, 0.21, 900, 1090), Foil = L("Polypropylene", 0.001, 0.22, 910, 1800),
        Felt = L("Bituminous felt", 0.001, 0.23, 1100, 1000), Eps = L("EPS", 0.15, 0.028, 40, 1450), Board = L("Cement board", 0.015, 0.35, 1150, 880);
    static ThermalLayer Wool(double d) => L("Wood wool", d, 0.045, 400, 1470);

    /// <summary>The result of an element of these layers, room side first (Lapin lists a wall's and a roof's from outside, a floor's from its top).</summary>
    static ThermalResult T(string kase, double rsi, double rse, params ThermalLayer[] insideOut)
    {
        var layers = kase.StartsWith("floor", StringComparison.Ordinal) ? insideOut : insideOut.Reverse().ToArray();
        var sum = layers.Sum(l => l.R ?? 0);
        return new("x", "wall", kase, null, "type", rsi, rse, layers, sum, rsi + sum + rse, 1 / (rsi + sum + rse), [], null, false, []);
    }

    static void Close(double expected, double? actual, double within) => Assert.InRange(actual!.Value, expected - within, expected + within);

    public static TheoryData<string> Cases => new("ISO", "MR1", "MR2", "SS1", "SI1");

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_reference_cases_give_the_values_worked_out_elsewhere(string name)
    {
        // The case; then |Yie|, f, shift (h), κ1, κ2 by the slices.
        var (t, slices) = name switch
        {
            "ISO" => (T("wall", 0.13, 0.04, L("Concrete", 0.2, 1.8, 2400, 1000)), new[] { 1.82707, 0.51361, 5.67569, 86.16771, 170.87491 }),
            "MR1" => (T("wall", 1 / 7.7, 0.04, Gypsum, Foil, Wool(0.27), Board), [0.00561, 0.03529, 21.27311, 26.04920, 29.08907]),
            "MR2" => (T("wall", 1 / 7.7, 0.04, Gypsum, Foil, Wool(0.28), Air(0.09, 0.18), Board), [0.00381, 0.02553, 22.59276, 26.07901, 25.77838]),
            "SS1" => (T("roof", 0.10, 0.04, L("Gypsum board", 0.02, 0.21, 900, 1090), Air(0.2, 0.23), L("Concrete", 0.19, 1.35, 2000, 1000), Felt, Foil, Eps,
                L("Gravel", 0.08, 0.7, 1500, 840)), [0.00982, 0.05977, 13.23353, 33.28245, 86.33309]),
            _ => (T("floorGround", 1 / 5.9, 0.04, L("Tiles", 0.02, 1.3, 2300, 840), L("Concrete", 0.04, 1.65, 2200, 1000), Felt, L("Screed", 0.08, 1.06, 2000, 1000), Eps,
                L("Slab", 0.1, 1.35, 2000, 1000)), [0.02628, 0.15135, 12.21791, 65.60892, 143.34040]),
        };
        var r = ThermalDynamics.Of(t);
        Assert.True(r.Complete);
        foreach (var (e, a) in slices.Zip([r.Yie, r.Decrement, r.TimeShift, r.Kappa1, r.Kappa2])) Close(e, a, 2e-5);
        // What the standard (|Y12| 1.83, −5.68 h) and TerMus print, to the digits they print. TerMus counts the air layers' own little mass
        // (1.3 kg/m³), which Lapin leaves out as agreed in #290: a hundredth of an hour in MR2 and SS1, 0.13 % of SS1's κ1. The mass is Σ ρ·d of every
        // layer by hand: TerMus prints it without the inner lining, as Italy's rule has it (MR1 139.66 − 13.50 = 126.16), but for SI1, which has none.
        var (u, y, f, h, k1, mass) = name switch
        {
            "ISO" => (3.56, 1.83, 0.514, 5.68, 86.17, 480.0),
            "MR1" => (0.1590, 0.01, 0.04, 21.27, 26.049, 139.66),
            "MR2" => (0.1495, 0.00, 0.03, 22.60, 26.079, 143.66),
            "SS1" => (0.1643, 0.01, 0.06, 13.24, 33.327, 526.01),
            _ => (0.1736, 0.03, 0.15, 12.22, 65.609, 501.10),
        };
        Close(u, t.U, 0.005);
        Close(y, r.Yie, 0.005);
        Close(f, r.Decrement, 0.005);
        Close(h, r.TimeShift, 0.0101);
        Close(k1, r.Kappa1, name == "SS1" ? 0.05 : 0.005);
        Close(mass, r.SurfaceMass, 0.011);
    }

    [Fact]
    public void Resistances_alone_let_the_wave_through_as_U_does_at_once()
    {
        // Two declared boards and air: no heat stored, so |Yie| = U, f = 1, no shift, κ 0; the boards still weigh.
        var board = new ThermalLayer(0, "Board", "Board", null, 0.1, null, "declared", null, 3.0, null, 30, 1450);
        var r = ThermalDynamics.Of(T("wall", 0.13, 0.04, board, Air(0.05, 0.18), board with { Name = "Second board" }));
        Close(1 / 6.35, r.Yie, 1e-12);
        Close(1, r.Decrement, 1e-12);
        Assert.Equal(0, r.TimeShift);
        Close(0, r.Kappa1, 1e-9);
        Close(6, r.SurfaceMass, 1e-9);
        Assert.Equal(["Board", "Air", "Second board"], r.AsResistance);
        // Turned round, a wall has the same |Yie| and shift, and κ1 and κ2 change places.
        ThermalLayer[] wall = [Gypsum, Wool(0.1), L("Brick", 0.25, 0.8, 1800, 1000)];
        var a = ThermalDynamics.Of(T("wall", 0.13, 0.13, wall));
        var b = ThermalDynamics.Of(T("wall", 0.13, 0.13, [.. wall.Reverse()]));
        Close(a.Yie!.Value, b.Yie, 1e-12);
        Close(a.TimeShift!.Value, b.TimeShift, 1e-9);
        Close(a.Kappa1!.Value, b.Kappa2, 1e-9);
        Assert.True(Math.Abs(a.Kappa1.Value - b.Kappa1!.Value) > 5);
        // A layer of metres stays a number: hardly anything comes through.
        var rock = ThermalDynamics.Of(T("wall", 0.13, 0.04, L("Rock", 20, 2, 2500, 900)));
        Assert.True(rock.Complete);
        Assert.InRange(rock.Yie!.Value, double.Epsilon, 1e-20);
    }

    [Fact]
    public void A_very_small_transmittance_is_never_written_as_zero()
    {
        // 600 mm of wood wool: |Yie| 4.914e-6 W/m²K, under the five decimals the others are written to.
        var t = T("wall", 0.13, 0.04, Wool(0.6));
        var r = ThermalDynamics.Of(t);
        Close(4.9138e-6, r.Yie, 1e-10);
        var o = r.ToJson();
        Assert.Equal(4.914e-6, (double)o["yie"]!, 9);
        Assert.True((double)o["yie"]! > 0 && (double)o["decrement"]! > 0);
        var set = ThermalDynamics.IfcSet(t)!;
        Assert.All(set.Properties.Take(2), p => Assert.True((double)p.Value > 0, p.Name));
    }

    static Fixture F() => new(new ArchitectureModule());

    static void Data(Fixture f, string material, double? lambda, double? rho, double? c)
    {
        var ps = new JsonArray();
        if (lambda is { } l) ps.Add((JsonNode)P("Pset_MaterialThermal", "ThermalConductivity", l));
        if (rho is { } r) ps.Add((JsonNode)P("Pset_MaterialCommon", "MassDensity", r));
        if (c is { } x) ps.Add((JsonNode)P("Pset_MaterialThermal", "SpecificHeatCapacity", x));
        f.Run("material.setData", new JsonObject { ["id"] = Materials.Find(f.Model, material)!.Id, ["params"] = ps });
    }

    /// <summary>MR1's build-up as a wall type in a project, with a wall of it: outside first, as Lapin lists it.</summary>
    static (Fixture F, string Type, string Wall) Mr1()
    {
        var f = F();
        var type = f.Type("MR1", ("Cement board", 0.015, false), ("Wood wool", 0.27, true), ("Polypropylene", 0.001, false), ("Gypsum board", 0.015, false));
        Data(f, "Cement board", 0.35, 1150, 880);
        Data(f, "Wood wool", 0.045, 400, 1470);
        Data(f, "Polypropylene", 0.22, 910, 1800);
        Data(f, "Gypsum board", 0.21, 900, 1090);
        f.Run("thermal.setSettings", new JsonObject { ["cases"] = new JsonObject { ["wall"] = new JsonObject { ["rsi"] = 1 / 7.7, ["rse"] = 0.04 } } });
        return (f, type, f.Wall(0, 0, 6, 0, type));
    }

    static JsonObject Query(Fixture f, string id) => (JsonObject)((JsonObject)f.Session.Query("thermal.of", new JsonObject { ["id"] = id })!)["dynamic"]!;

    [Fact]
    public void A_wall_reads_its_types_materials_and_a_layer_without_density_or_specific_heat_is_named()
    {
        var (f, type, wall) = Mr1();
        foreach (var id in new[] { type, wall })
        {
            var q = Query(f, id);
            Assert.True((bool)q["complete"]!);
            Assert.Equal(26.049, (double)q["kappa1"]!, 2);
            Assert.Equal(21.27, (double)q["timeShift"]!, 2);
            Assert.Equal(139.66, (double)q["surfaceMass"]!, 2);
        }
        // Tags, schedules and formulas read the same.
        var w = f.Model.Get(wall)!;
        Assert.Equal("0.005612", TagText.Value(f.Model, w, "PeriodicTransmittance"));
        Assert.Equal("139.66", TagText.Value(f.Model, w, "SurfaceMass"));
        Assert.True(string.IsNullOrEmpty(TagText.Value(f.Model, w, "DynamicMissing")));
        // Without c: U stays, the dynamic values go, the layer is named; the mass needs ρ alone.
        Data(f, "Wood wool", 0.045, 400, null);
        var no = Query(f, wall);
        Assert.False((bool)no["complete"]!);
        Assert.Null(no["yie"]);
        Assert.Equal(["Wood wool (c)"], ((JsonArray)no["missing"]!).Select(x => (string)x!));
        Assert.Equal(139.66, (double)no["surfaceMass"]!, 2);
        Assert.NotNull(Thermal.Of(f.Model, f.Model.Get(wall)!)!.U);
        // Without ρ too (its λ is Lapin's indicative one then): both named, the mass not given.
        Data(f, "Wood wool", 0.045, null, null);
        no = Query(f, wall);
        Assert.Equal(["Wood wool (ρ)", "Wood wool (c)"], ((JsonArray)no["missing"]!).Select(x => (string)x!));
        Assert.Equal(["Wood wool"], ((JsonArray)no["massMissing"]!).Select(x => (string)x!));
        Assert.Null(no["surfaceMass"]);
        Assert.Equal("Wood wool (ρ), Wood wool (c)", TagText.Value(f.Model, f.Model.Get(wall)!, "DynamicMissing"));
    }

    [Fact]
    public void A_layer_bridged_by_studs_is_not_computed_and_a_floor_reads_its_top_as_the_rooms_side()
    {
        var (f, type, _) = Mr1();
        JsonObject Layer(string m, double d, bool core = false) => new() { ["material"] = m, ["thickness"] = d, ["core"] = core };
        var wool = Layer("Wood wool", 0.27, true);
        wool["bridge"] = new JsonObject { ["material"] = Materials.Find(f.Model, "Cement board")!.Id, ["width"] = 0.045, ["spacing"] = 0.6 };
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = new JsonArray(Layer("Cement board", 0.015), wool, Layer("Polypropylene", 0.001), Layer("Gypsum board", 0.015)) });
        Assert.True(Thermal.Of(f.Model, f.Model.Get(type)!)!.Bridged);
        Assert.Equal(["Wood wool (studs)"], ((JsonArray)Query(f, type)["missing"]!).Select(x => (string)x!));
        Assert.Null(Query(f, type)["surfaceMass"]);   // the studs' share weighs differently: not given rather than wrong

        // A floor: a light finish on top, concrete under it. κ1, the room's side above, is the finish's: the smaller one.
        var g = F();
        var slab = (string)g.Run("architecture.createSlabType", new JsonObject { ["name"] = "Floor", ["layers"] = new JsonArray(Layer("Carpet", 0.02), Layer("Concrete", 0.2, true)) })!["id"]!;
        Data(g, "Carpet", 0.06, 200, 1300);
        Data(g, "Concrete", 2.0, 2400, 1000);
        var q = Query(g, slab);
        Assert.True((double)q["kappa1"]! < (double)q["kappa2"]!);
    }

    [Fact]
    public void Ifc_gets_them_in_lapins_own_set_in_si_units()
    {
        var (f, _, _) = Mr1();
        string Export()
        {
            var path = Path.Combine(Path.GetTempPath(), $"dynamics-{Guid.NewGuid():N}.ifc");
            try { IfcExport.Write(f.Session, path); return File.ReadAllText(path); }
            finally { File.Delete(path); }
        }
        var text = Export();
        Assert.Contains($"'{ThermalDynamics.SetName}'", text);
        Assert.DoesNotContain("Pset_ThermalDynamics", text);
        Assert.Contains("IFCTHERMALTRANSMITTANCEMEASURE(0.00561)", text);
        Assert.Matches(@"'TimeShift',[^;]*IFCTIMEMEASURE\(76583\.\)", text);              // 21.273 h
        Assert.Matches(@"'InternalArealHeatCapacity',[^;]*IFCREAL\(26049\.\)", text);
        Assert.Contains("IFCAREADENSITYMEASURE(139.66)", text);
        // Incomplete: the mass alone, which needs no c.
        Data(f, "Wood wool", 0.045, 400, null);
        text = Export();
        Assert.DoesNotContain("PeriodicThermalTransmittance", text);
        Assert.Contains("IFCAREADENSITYMEASURE(139.66)", text);
    }
}
