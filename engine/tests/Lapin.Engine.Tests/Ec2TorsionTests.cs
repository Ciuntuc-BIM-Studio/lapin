using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// Torsion of concrete beams and columns (EN 1992-1-1 6.3, issue 120). No worked example with torsion is in hand, so every
/// number here is worked out by hand from the clause in the comments: it pins the formulas as read, not a published result.
/// The section is 300 × 500 of C25/30 with 30 mm cover, 8 mm links and 16 mm bars (axis at 46 mm, d = 454 mm), B500, γc 1.5,
/// γs 1.15: fcd 16.667 MPa, fctd 1.197 MPa, fyd 434.78 MPa, ν = 0.54. Its thin wall: tef = A/u = 150 000/1600 = 93.75 mm,
/// Ak = 206.25 × 406.25 = 0.083789 m², uk = 1.225 m, TRd,c = 2·Ak·tef·fctd = 18.805 kN·m, TRd,max at cot θ = 1 is
/// ν·fcd·Ak·tef = 70.697 kN·m and VRd,max is 0.3 × 0.4086 × 0.54 × 16 667/2 = 551.61 kN.
/// </summary>
public class Ec2TorsionTests
{
    static readonly ConcreteValues C25 = new(25e6);

    static ForceSet Set(double v, double t, double n = 0, double l = 4) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => new Section(l * i / 20, n, v, 0, t, 0, 0)).ToList(), l);

    static ConcreteMember Beam(ConcreteValues? c = null) => new(0.3, 0.5, 4, false, c ?? C25, 4, 4);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_6_3_2_1_the_thin_wall_is_A_over_u_but_never_under_twice_the_bars_axis()
    {
        var (tef, ak, uk) = ConcreteDesign.ThinWall(0.3, 0.5, C25)!.Value;
        Assert.Equal(0.09375, tef, 6);
        Assert.Equal(0.083789, ak, 6);
        Assert.Equal(1.225, uk, 6);
        // 200 × 500: A/u = 71.4 mm is under 2 × 46 = 92 mm; Ak = 0.108 × 0.408 = 0.044064 m², uk = 1.032 m.
        var (thin, core, around) = ConcreteDesign.ThinWall(0.2, 0.5, C25)!.Value;
        Assert.Equal(0.092, thin, 6);
        Assert.Equal(0.044064, core, 6);
        Assert.Equal(1.032, around, 6);
    }

    [Fact]
    public void Clause_6_3_a_beam_in_torsion_and_shear_asks_closed_links_and_longitudinal_steel()
    {
        // TEd = 20 kN·m, VEd = 150 kN. 6.29 at cot θ = 1: 20/70.697 + 150/551.61 = 0.55483; at cot θ = 2.5 the struts keep
        // 2/2.9 of it (48.757 kN·m, 380.42 kN), so θ stays at 2.5. 6.31: 20/18.805 > 1, so the steel is designed.
        // 6.27–6.28: At/s = TEd/(2·Ak·fyd·cot θ) = 1.0980 cm²/m a leg; ΣAsl = TEd·uk·cot θ/(2·Ak·fyd) = 8.4065 cm².
        // Links: VEd/(z·fyd·cot θ) = 150/(0.4086 × 434 783 × 2.5) = 3.3774 cm²/m, and with 2·At/s 5.5734 cm²/m.
        var (checks, need) = ConcreteMembers.Check(Beam(), [Set(150, 20)]);
        var t = Get(checks, "concrete.torsion");
        Assert.Equal(0.55483, t.Utilisation, 4);
        Assert.Equal(20, V(t, "TEd"), 6);
        Assert.Equal(150, V(t, "VEd"), 6);
        Assert.Equal(2.5, V(t, "cot θ"), 6);
        Assert.Equal(18.805, V(t, "TRd,c"), 1e-3);
        Assert.Equal(48.757, V(t, "TRd,max"), 1e-3);
        Assert.Equal(380.42, V(t, "VRd,max"), 1e-2);
        Assert.Equal(1.0980, V(t, "At/s"), 1e-4);
        Assert.Equal(8.4065, V(t, "ΣAsl"), 1e-4);
        Assert.Equal(5.5734, V(t, "Asw/s"), 1e-4);
        // 9.2.3(3): u/8 = 1600/8 = 200 mm, under 0.75·d = 340 mm and the 300 mm side.
        Assert.Equal(200, V(t, "s,max"), 6);
        // With no moment the bars are As,min = 1.8166 cm² a face. ΣAsl goes round uk: 0.20625/1.225 of it to the bottom and to
        // the top (1.4154 cm²), 0.40625/1.225 to each side (2.7879 cm²).
        Assert.Equal(5.5734e-4, need.Stirrups, 1e-8);
        Assert.Equal((1.8166 + 1.4154) * 1e-4, need.Bottom, 1e-8);
        Assert.Equal((1.8166 + 1.4154) * 1e-4, need.Top, 1e-8);
        Assert.Equal((1.8166 + 1.4154) * 2e-4, need.Total, 1e-8);
        Assert.Equal(2.7879e-4, need.Side, 1e-8);

        // The same beam and shear without torsion keeps what it had.
        var (plain, was) = ConcreteMembers.Check(Beam(), [Set(150, 0)]);
        Assert.DoesNotContain(plain, c => c.Key == "concrete.torsion");
        Assert.DoesNotContain("Torsion", Get(plain, "concrete.shear").Note);
        Assert.Equal(3.3774e-4, was.Stirrups, 1e-8);
        Assert.Equal(1.8166e-4, was.Bottom, 1e-8);
        Assert.Equal(0, was.Side);
    }

    [Fact]
    public void Clause_6_3_2_the_struts_steepen_only_as_far_as_6_29_needs()
    {
        // TEd = 40 kN·m, VEd = 200 kN: at cot θ = 1, 40/70.697 + 200/551.61 = 0.92837, so cot θ + tan θ ≤ 2/0.92837 = 2.1543:
        // cot θ = 1.4775 (under 2.5). At/s = 40/(2·Ak·fyd·1.4775) = 3.7157 cm²/m, ΣAsl = 9.9365 cm², the links 7.6196 + 2 × 3.7157.
        var (checks, _) = ConcreteMembers.Check(Beam(), [Set(200, 40)]);
        var t = Get(checks, "concrete.torsion");
        Assert.Equal(0.92837, t.Utilisation, 4);
        Assert.Equal(1.4775, V(t, "cot θ"), 1e-4);
        Assert.Equal(3.7157, V(t, "At/s"), 1e-4);
        Assert.Equal(9.9365, V(t, "ΣAsl"), 1e-4);
        Assert.Equal(15.0511, V(t, "Asw/s"), 1e-4);

        // TEd = 60 kN·m, VEd = 300 kN: 60/70.697 + 300/551.61 = 1.3926 even at cot θ = 1. The section is too small, and no
        // steel is asked for it: the links stay the shear's own, 300/(0.4086 × 434 783 × 2.5) = 6.7547 cm²/m.
        var (over, need) = ConcreteMembers.Check(Beam(), [Set(300, 60)]);
        Assert.Equal(1.3926, Get(over, "concrete.torsion").Utilisation, 3);
        Assert.Equal(6.7547e-4, need.Stirrups, 1e-8);
        Assert.Equal(0, need.Side);
    }

    [Fact]
    public void Clause_6_31_light_torsion_and_shear_take_minimum_reinforcement_only()
    {
        // TEd = 5 kN·m, VEd = 30 kN. VRd,c with As,min is vmin's 0.3757 MPa × 300 × 454 = 51.17 kN:
        // 6.31 gives 5/18.805 + 30/51.17 = 0.852 ≤ 1. No ΣAsl, the links ρw,min·bw = 0.08·√25/500 × 0.3 = 2.4 cm²/m.
        var m = Beam() with { ProvidedStirrups = [new StirrupZone(0, 4, 2 * Math.PI * 0.008 * 0.008 / 4 / 0.25, 0.25)] };
        var (checks, need) = ConcreteMembers.Check(m, [Set(30, 5)]);
        var t = Get(checks, "concrete.torsion");
        Assert.Equal(5 / 70.697 + 30 / 551.61, t.Utilisation, 4);
        Assert.Equal(0, V(t, "At/s"));
        Assert.Equal(0, V(t, "ΣAsl"));
        Assert.Equal(2.4, V(t, "Asw/s"), 3);
        Assert.Equal(2.4e-4, need.Stirrups, 1e-8);
        Assert.Equal(0, need.Side);
        // Ø8 at 250 (4.021 cm²/m) is past 9.2.3(3)'s 200 mm, which binds torsion links only: the minimum ones are the area's.
        Assert.Equal(2.4 / 4.0212, Get(checks, "concrete.stirrupsProvided").Utilisation, 4);
    }

    [Fact]
    public void Spains_profile_takes_the_torsion_struts_no_flatter_than_cot_theta_2()
    {
        // Código Estructural, Anejo 19: cot θ ≤ 2. TEd = 20, VEd = 150: At/s = 1.3725 cm²/m, ΣAsl = 6.7252 cm², links 6.9667 cm²/m.
        var (checks, _) = ConcreteMembers.Check(Beam(C25 with { Ndp = ConcreteNdp.Of(ConcreteNdpAnnexes.SpainName) }), [Set(150, 20)]);
        var t = Get(checks, "concrete.torsion");
        Assert.Equal(2.0, V(t, "cot θ"), 6);
        Assert.Equal(1.3725, V(t, "At/s"), 1e-4);
        Assert.Equal(6.7252, V(t, "ΣAsl"), 1e-4);
        Assert.Equal(6.9667, V(t, "Asw/s"), 1e-4);
    }

    [Fact]
    public void Clause_6_3_2_3_a_column_adds_the_torsion_bars_to_its_own()
    {
        // NEd = 500 kN, VEd = 150 kN, TEd = 20 kN·m on the same section, 3 m: the column needs As,min = 0.002·Ac = 3.0 cm² and
        // the torsion ΣAsl = 8.4065 cm² on top, against 8 Ø16 = 16.085 cm².
        var m = new ConcreteMember(0.3, 0.5, 3, true, C25, 3, 3) { ProvidedBars = 8 * Math.PI * 0.016 * 0.016 / 4 };
        var (checks, need) = ConcreteMembers.Check(m, [Set(150, 20, n: -500, l: 3)]);
        Assert.Equal(8.4065, V(Get(checks, "concrete.torsion"), "ΣAsl"), 1e-4);
        Assert.Equal((3.0 + 8.4065) * 1e-4, need.Total, 1e-8);
        Assert.Equal((3.0 + 8.4065) / 16.085, Get(checks, "concrete.barsProvided").Utilisation, 4);
        Assert.Equal(5.5734e-4, need.Stirrups, 1e-8);
    }

    [Fact]
    public void Clause_9_2_3_3_the_types_stirrups_in_torsion_need_the_area_and_the_spacing()
    {
        // TEd = 20, VEd = 150 ask 5.5734 cm²/m at no more than 200 mm. Ø8 at 150 (6.702 cm²/m) passes at 5.5734/6.702 = 0.8316;
        // Ø10 at 250 (6.283 cm²/m) has the area (0.887) but is 250/200 = 1.25 past the spacing.
        static StirrupZone Zone(double from, double to, double d, double s) => new(from, to, 2 * Math.PI * d * d / 4 / s, s);
        var close = Beam() with { ProvidedStirrups = [Zone(0, 4, 0.008, 0.15)] };
        Assert.Equal(0.8316, Get(ConcreteMembers.Check(close, [Set(150, 20)]).Checks, "concrete.stirrupsProvided").Utilisation, 3);

        var wide = Beam() with { ProvidedStirrups = [Zone(0, 2, 0.008, 0.15), Zone(2, 4, 0.010, 0.25)] };
        var s = Get(ConcreteMembers.Check(wide, [Set(150, 20)]).Checks, "concrete.stirrupsProvided");
        Assert.Equal(1.25, s.Utilisation, 6);
        Assert.Equal(250, V(s, "s (2–4 m)"), 6);
        Assert.Equal(200, V(s, "s,max (2–4 m)"), 6);
        Assert.Equal(5.5734, V(s, "Asw/s required (2–4 m)"), 3);
    }

    [Fact]
    public void A_cantilevers_torsion_reaches_the_edge_beams_checks_and_their_stirrup_step()
    {
        // A 4 m edge beam 30 × 50 on two columns, a 1.5 m cantilever off its middle with Q = 20 kN at the tip: by symmetry each
        // half of the edge beam carries half the root moment, TEd = 1.5 × 20 × 1.5 / 2 = 22.5 kN·m (6.10's γQ = 1.5).
        // cot θ = 2.5: At/s = 22.5/(2·Ak·fyd·2.5) = 1.2352 cm²/m, ΣAsl = 22.5 × 1.225 × 2.5/(2·Ak·fyd) = 9.4573 cm².
        // Its type's Ø8 at 250 is 250/200 = 1.25 past the torsion spacing.
        var f = LoadCaseTests.F(rebar: true);
        string Type(string command, string name, double w, double d) => (string)f.Run(command, new JsonObject
        {
            ["name"] = name, ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = w, ["depth"] = d }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var column = Type("structure.createColumnType", "C30x30", 0.3, 0.3);
        var beam = Type("structure.createBeamType", "B30x50", 0.3, 0.5);
        foreach (var x in new[] { 0.0, 4.0 })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0, ["typeId"] = column });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0 });
        }
        string Add(double x1, double y1, double x2, double y2) => (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["typeId"] = beam })!["id"]!;
        var edge = Add(0, 0, 4, 0);
        Add(2, 0, 2, -1.5);
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(2, -1.5), ["z"] = 2.75, ["value"] = 20, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = beam, ["enabled"] = true, ["diameter"] = 0.008, ["step"] = 0.25 });

        var members = f.Session.Query("analysis.check", new JsonObject { ["id"] = edge })!["members"]!.AsArray();
        Assert.NotEmpty(members);
        foreach (var member in members)
        {
            JsonObject Row(string key) => member!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);
            double Value(string key, string name) => (double)Row(key)["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
            Assert.Equal(22.5, Value("concrete.torsion", "TEd"), 1);
            Assert.Equal(1.2352, Value("concrete.torsion", "At/s"), 2);
            Assert.Equal(9.4573, Value("concrete.torsion", "ΣAsl"), 1);
            Assert.Equal(1.25, (double)Row("concrete.stirrupsProvided")["utilisation"]!, 6);
        }
    }
}
