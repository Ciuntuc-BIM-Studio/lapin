using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Model;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// Issue 120's anchorage and lap stage: EN 1992-1-1 8.4 (bond, anchorage length) and 8.7 (laps) as the general functions of
/// <see cref="BarAnchorage"/> and as the checks every beam and column carries (<c>concrete.anchorage</c>, <c>concrete.lap</c>).
/// Every expected number is worked out by hand in the comment above it from the clause. The concrete is C25/30 (fctm = 0.30·25^(2/3) =
/// 2.5650 MPa, fctk,0.05 = 0.7 fctm, fctd = fctk,0.05/1.5 = 1.19698 MPa) and the steel B500 (fyd = 500/1.15 = 434.78 MPa), so in good
/// bond fbd = 2.25·1.19698 = 2.69321 MPa (eq. 8.2). The Spanish guide's, the JRC's and the CCIP's printed numbers are in their own
/// test classes; this one holds what they do not print.
/// </summary>
public class AnchorageLapChecksTests
{
    static readonly ConcreteValues C25 = new(25e6);
    const double Fbd25 = 2693.212;   // kN/m²
    const double Fyd = 434782.6;     // kN/m²

    static Check Get(IEnumerable<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    static ForceSet Set(double l, double n, double mz, double vy) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20).Select(x => new Section(x, n, vy, 0, 0, 0, mz)).ToList(), l);

    [Fact]
    public void Clause_8_4_2_the_bond_stress_is_70_percent_in_poor_bond_and_falls_over_32_mm_bars()
    {
        // Eq. 8.2: fbd = 2.25 η1 η2 fctd; η1 = 1 in good bond, 0.7 in the others; η2 = 1 up to 32 mm and (132 − φ)/100 over it (40 mm: 0.92).
        Assert.Equal(Fbd25, BarAnchorage.Fbd(C25, 0.020), 0);
        Assert.Equal(0.7 * Fbd25, BarAnchorage.Fbd(C25, 0.020, BondCondition.Poor), 0);
        Assert.Equal(0.92 * Fbd25, BarAnchorage.Fbd(C25, 0.040), 0);
        Assert.Equal(Fbd25, BarAnchorage.Fbd(C25, 0.032), 0);
    }

    [Fact]
    public void Clause_8_4_2_the_bond_stress_takes_no_strength_above_C60_75()
    {
        // 8.4.2(2): "fctk,0.05 should be limited here to the value for C60/75". For C60/75 fctm = 2.12 ln(1 + (60 + 8)/10) = 4.3547 MPa,
        // fctd = 0.7·4.3547/1.5 = 2.03221 MPa and fbd = 2.25·2.03221 = 4.57247 MPa, for C90/105 as well.
        var c60 = BarAnchorage.Fbd(new ConcreteValues(60e6), 0.020);
        Assert.Equal(4572.47, c60, 1);
        Assert.Equal(c60, BarAnchorage.Fbd(new ConcreteValues(90e6), 0.020), 6);
        Assert.True(BarAnchorage.Fbd(new ConcreteValues(55e6), 0.020) < c60);
    }

    [Theory]
    [InlineData(90, 0.40, 0.00, true)]    // a vertical bar is good wherever it is
    [InlineData(45, 0.40, 0.00, true)]    // so is one at 45°, the figure's limit
    [InlineData(0, 0.25, 0.00, true)]     // horizontal in a member 250 mm deep: good at its top too
    [InlineData(0, 0.50, 0.30, true)]     // the lower half of a 500 mm member
    [InlineData(0, 0.50, 0.054, false)]   // its top bars, 54 mm from the top: poor
    [InlineData(0, 0.70, 0.30, true)]     // 700 mm deep: good from 300 mm below the top
    [InlineData(0, 0.70, 0.20, false)]    // and poor above, though in the upper half
    [InlineData(30, 0.50, 0.054, false)]  // under 45° it is as flat as horizontal
    public void Figure_8_2_the_bond_condition_of_a_bar_by_its_angle_and_where_it_lies(double angle, double depth, double fromTop, bool good) =>
        Assert.Equal(good ? BondCondition.Good : BondCondition.Poor, BarAnchorage.Condition(angle, depth, fromTop));

    [Theory]
    [InlineData(10, 1.0)]
    [InlineData(25, 1.0)]
    [InlineData(33, 1.15)]
    [InlineData(41.5, 1.275)]   // halfway between 1.15 at 33 % and 1.4 at 50 %
    [InlineData(50, 1.4)]
    [InlineData(75, 1.5)]
    public void Table_8_3_alpha6_by_the_share_of_the_bars_lapped(double percent, double alpha6) =>
        Assert.Equal(alpha6, BarAnchorage.Alpha6(percent), 9);

    [Fact]
    public void Table_8_2_a_bend_in_tension_takes_07_where_cd_is_over_3_phi_and_alpha2_alpha3_alpha5_never_go_under_07_together()
    {
        // φ20 at σsd = fyd in good bond: lb,rqd = 20/4·434.78/2.6932 = 807.18 mm.
        // Straight, cd 80 mm: α2 = 1 − 0.15(80 − 20)/20 = 0.55, which Table 8.2 holds to 0.7: lbd = 0.7·807.18 = 565.03 mm.
        var straight = BarAnchorage.Design(0.020, 0.080, Fyd, C25);
        Assert.Equal(0.8072, straight.LbRqd, 4);
        Assert.Equal(0.7, straight.Alpha2, 9);
        Assert.Equal(0.56503, straight.Lbd, 4);
        // A bend, cd 80 mm > 3φ = 60 mm: α1 = 0.7, α2 = 1 − 0.15(80 − 60)/20 = 0.85: lbd = 0.7·0.85·807.18 = 480.27 mm (lb,min 242.15 mm).
        var bend = BarAnchorage.Design(0.020, 0.080, Fyd, C25, BondCondition.Good, BarEnd.Bend);
        Assert.Equal(0.7, bend.Alpha1, 9);
        Assert.Equal(0.85, bend.Alpha2, 9);
        Assert.Equal(0.48027, bend.Lbd, 4);
        // Not over 3φ (cd 50 mm): α1 = 1, and α2 = 1 − 0.15(50 − 60)/20 = 1.075 is held to 1.
        var near = BarAnchorage.Design(0.020, 0.050, Fyd, C25, BondCondition.Good, BarEnd.Bend);
        Assert.Equal(1.0, near.Alpha1, 9);
        Assert.Equal(near.LbRqd, near.Lbd, 9);
        // 8.4.4(1): α2 α3 α5 ≥ 0.7. Straight at cd 50 mm, α2 = 1 − 0.15(50 − 20)/20 = 0.775, and with α3 = 0.85 (confining links) the
        // product 0.659 is held to 0.7: lbd = 565.03 mm, not 0.659·807.18 = 531.8 mm.
        var confined = BarAnchorage.Design(0.020, 0.050, Fyd, C25, alpha3: 0.85);
        Assert.Equal(0.775, confined.Alpha2, 9);
        Assert.Equal(0.56503, confined.Lbd, 4);
    }

    [Fact]
    public void Clause_8_4_4_in_compression_the_factors_are_1_and_lb_min_is_06_lb_rqd_not_under_10_phi_and_100_mm()
    {
        // φ20 at 100 N/mm²: lb,rqd = 5·100/2.6932 = 185.65 mm. Eq. 8.6's minimum in compression is max(0.6·185.65, 200, 100) = 200 mm
        // (10φ), and α2 = 1 whatever cd is (80 mm here would take it to 0.55 in tension).
        var compressed = BarAnchorage.Design(0.020, 0.080, 100e3, C25, compression: true);
        Assert.Equal(0.18565, compressed.LbRqd, 3);
        Assert.Equal(1.0, compressed.Alpha2, 9);
        Assert.Equal(0.200, compressed.LbMin, 9);
        Assert.Equal(0.200, compressed.Lbd, 9);
        // At fyd, lb,rqd = 807.18 mm and 0.6 lb,rqd = 484.31 mm governs the minimum; the length is lb,rqd itself.
        var full = BarAnchorage.Design(0.020, 0.080, Fyd, C25, compression: true);
        Assert.Equal(0.48431, full.LbMin, 4);
        Assert.Equal(full.LbRqd, full.Lbd, 9);
    }

    [Fact]
    public void Clause_8_7_3_a_tension_lap_is_alpha2_alpha6_lb_rqd_and_not_under_l0_min()
    {
        // φ20, cd 50 mm, 50 % lapped (α6 = 1.4), σsd = fyd, good bond: α2 = 1 − 0.15(50 − 20)/20 = 0.775; l0 = 0.775·1.4·807.18 = 875.79 mm.
        var lap = BarAnchorage.Lap(0.020, 0.050, Fyd, C25, 50);
        Assert.Equal(0.775, lap.Alpha2, 9);
        Assert.Equal(1.4, lap.Alpha6, 9);
        Assert.Equal(0.87579, lap.L0, 4);
        // Eq. 8.11: l0,min = max(0.3·1.4·807.18 = 339.02, 15·20 = 300, 200) = 339.02 mm; a bar at a tenth of the stress falls under it.
        Assert.Equal(0.33902, lap.L0Min, 4);
        var light = BarAnchorage.Lap(0.020, 0.050, Fyd / 10, C25, 50);
        Assert.Equal(light.L0Min, light.L0, 9);
    }

    [Fact]
    public void Figure_8_3_cd_is_the_cover_or_half_the_clear_distance_between_the_bars_whichever_is_less()
    {
        // 300 mm wide, 38 mm to the bar's surface, φ16: three bars are (300 − 76 − 16)/2 = 104 mm apart, 88 mm clear, half 44 mm, so
        // the cover's 38 mm; six bars are 208/5 = 41.6 mm apart, 25.6 mm clear (a of Figure 8.3), half 12.8 mm.
        Assert.Equal(0.038, BarAnchorage.Cd(0.300, 0.038, 0.016, 3), 9);
        Assert.Equal(0.0128, BarAnchorage.Cd(0.300, 0.038, 0.016, 6), 9);
        Assert.Equal(0.038, BarAnchorage.Cd(0.300, 0.038, 0.016, 1), 9);
    }

    [Fact]
    public void A_beams_bars_are_listed_with_the_bond_their_place_gives_and_not_verified()
    {
        // 300 × 500 C25 over 6 m under 40 kN·m needs 2.3 cm² of bottom bars: two bars φ16 a row. Bottom bars lie in good bond (Figure 8.2), the top ones 54 mm from the top of a 500 mm deep member in poor: 8.4.2(2) η1 = 0.7.
        // σsd = fyd (no bars are given): lb,rqd = 16/4·434.78/2.6932 = 645.75 mm good, 645.75/0.7 = 922.49 mm poor.
        // cd = 38 mm (cover 30 + stirrup 8; half the pitch of two bars is 74 mm): straight α2 = 1 − 0.15(38 − 16)/16 = 0.79375,
        // so lbd = 512.56 mm bottom and 732.23 mm top; a bend (cd 38 < 3φ = 48 mm) keeps α1 = 1 and α2 = 1 (1.09 held), so lbd = lb,rqd.
        var beam = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6);
        var (checks, _) = ConcreteMembers.Check(beam, [Set(6, 0, 40, 40)]);
        var a = Get(checks, "concrete.anchorage");
        Assert.Equal(16, V(a, "φ"), 9);
        Assert.Equal(38, V(a, "cd bottom"), 9);
        Assert.Equal(645.746, V(a, "lb,rqd bottom"), 2);
        Assert.Equal(922.494, V(a, "lb,rqd top"), 2);
        Assert.Equal(512.561, V(a, "lbd bottom, straight"), 2);
        Assert.Equal(732.230, V(a, "lbd top, straight"), 2);
        Assert.Equal(645.746, V(a, "lbd bottom, bend"), 2);
        Assert.False(a.Done);
        // A beam's laps: 50 % and over 50 % lapped at α2 = 0.79375: 0.79375·1.4·645.75 = 717.59 mm and 0.79375·1.5·645.75 = 768.84 mm bottom,
        // and the poor top bars 1/0.7 longer.
        var l = Get(checks, "concrete.lap");
        Assert.Equal(717.585, V(l, "l0 bottom, 50 %"), 1);
        Assert.Equal(768.841, V(l, "l0 bottom, over 50 %"), 2);
        Assert.Equal(717.585 / 0.7, V(l, "l0 top, 50 %"), 1);
        Assert.False(l.Done);
    }

    [Fact]
    public void A_columns_lap_is_over_the_lap_its_types_starter_bars_give()
    {
        // A 300 × 300 C25 column under 500 kN; each bar is stressed σsd = fyd·As,req/As,prov. Taking the need as it comes out of the check, and
        // giving the type bars of exactly that area, σsd = fyd: lb,rqd = 4·434.78/2.6932 = 645.75 mm, every bar lapped at one floor (α6 = 1.5), l0 = 968.62 mm,
        // against a lap of 1.2 m: utilisation 0.80718.
        var column = new ConcreteMember(0.3, 0.3, 3, true, C25, 3, 3);
        var forces = Set(3, -500, 0, 0);
        var (_, need) = ConcreteMembers.Check(column, [forces]);
        var held = column with { ProvidedBars = need.Total, ProvidedBarDiameter = 0.016, ProvidedBarsPerFace = 3, ProvidedLap = 1.2 };
        var (checks, _) = ConcreteMembers.Check(held, [forces]);
        var lap = Get(checks, "concrete.lap");
        Assert.True(lap.Done);
        Assert.Equal(434.783, V(lap, "σsd"), 2);
        Assert.Equal(645.746, V(lap, "lb,rqd"), 2);
        Assert.Equal(968.619, V(lap, "l0"), 2);
        Assert.Equal(1200, V(lap, "lap provided"), 9);
        Assert.Equal(968.619 / 1200, lap.Utilisation, 4);
        // A lap of 0.6 m is short of it: 968.62/600 = 1.614, and the member fails on it.
        var (shortChecks, _) = ConcreteMembers.Check(held with { ProvidedLap = 0.6 }, [forces]);
        Assert.Equal(968.619 / 600, Get(shortChecks, "concrete.lap").Utilisation, 4);
        // Where the type has no bars there is no lap to compare with: the same l0 is listed at the project's φ, not verified.
        var (bare, _) = ConcreteMembers.Check(column, [forces]);
        var unverified = Get(bare, "concrete.lap");
        Assert.False(unverified.Done);
        Assert.DoesNotContain(unverified.Values, v => v.Name == "lap provided");
    }

    [Fact]
    public void Clause_8_7_4_a_lap_of_bars_20_mm_or_more_names_its_transverse_steel()
    {
        // Bars of 20 mm or more with 25 % or more lapped need transverse reinforcement of the area of one bar, π·20²/4 = 3.1416 cm²:
        // here all of them (100 %) in a column of φ20. Below 20 mm the links stand for it, and so they do under 25 % lapped.
        var column = new ConcreteMember(0.4, 0.4, 3, true, C25, 3, 3) { ProvidedBars = 25.13e-4, ProvidedBarDiameter = 0.020, ProvidedBarsPerFace = 3, ProvidedLap = 1.5 };
        var (checks, _) = ConcreteMembers.Check(column, [Set(3, -1500, 0, 0)]);
        Assert.Equal(3.1416, V(Get(checks, "concrete.lap"), "ΣAst"), 4);
        var (small, _) = ConcreteMembers.Check(column with { ProvidedBarDiameter = 0.016 }, [Set(3, -1500, 0, 0)]);
        Assert.DoesNotContain(Get(small, "concrete.lap").Values, v => v.Name == "ΣAst");
    }

    [Fact]
    public void A_type_without_a_lap_laps_its_column_bars_a_metre_and_reads_the_one_it_is_given()
    {
        // The column bars' lap is the rebar module's setting, "lap" in the type's bars: 1 m when it names none (what the module laid before).
        Assert.Equal(1.0, ColumnBarLayout.From(new JsonObject { ["enabled"] = true, ["diameter"] = 0.016 }).Lap, 9);
        Assert.Equal(0.55, ColumnBarLayout.From(new JsonObject { ["enabled"] = true, ["diameter"] = 0.016, ["lap"] = 0.55 }).Lap, 9);
        // The bars end as starter bars, with hooks, or by the column above (auto, the default); anything else is the default.
        Assert.Equal("auto", ColumnBarLayout.From(new JsonObject { ["enabled"] = true }).Top);
        Assert.Equal("hooks", ColumnBarLayout.From(new JsonObject { ["enabled"] = true, ["top"] = "hooks" }).Top);
        Assert.Equal("auto", ColumnBarLayout.From(new JsonObject { ["enabled"] = true, ["top"] = "bent" }).Top);
    }

    [Fact]
    public void A_column_type_s_bars_and_lap_reach_the_columns_checks_of_the_model()
    {
        // A column of the 6 × 4 m frame under a 5 kN/m² floor needs 6.3 cm² for its bending (with the creep factor Kφ of 5.8.8.3, about
        // 1.19 on each axis, GitHub #272; 5.4 cm² with Kφ = 1) and 0.9 cm² for its torsion's longitudinal steel (7.2 cm², the Bars provided
        // check's "As required"). The type's eight bars φ16 (three a face) give 16.085 cm², so σsd = 434.78·7.2/16.085 = 194.62 N/mm²
        // and lb,rqd = 4·194.62/2.6932 = 289.05 mm; the lap's l0 is 1.5·289.05 = 433.58 mm (above l0,min = 15·16 = 240 mm), against
        // the 0.5 m the type sets: 0.86716. A type that names no lap lays
        // its starter bars a metre (the rebar module's own default), which the check reads as well.
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var type = f.Model.RelatingOf(t.Columns[0], IfcClass.RelDefinesByType)!.Id;
        void Bars(JsonObject more)
        {
            var a = new JsonObject { ["id"] = type, ["enabled"] = true, ["perFace"] = 3, ["diameter"] = 0.016 };
            foreach (var (k, v) in more) a[k] = v!.DeepClone();
            f.Run("rebar.setColumnBars", a);
        }
        JsonObject CheckOf(string key) => f.Session.Query("analysis.check", new JsonObject { ["id"] = t.Columns[0] })!["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);
        static bool Has(JsonObject c, string name) => c["values"]!.AsArray().Any(v => (string?)v!["name"] == name);
        static double Value(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        Bars(new JsonObject { ["top"] = "starter" });
        Assert.Equal(1000, Value(CheckOf("concrete.lap"), "lap provided"), 6);
        Bars(new JsonObject { ["top"] = "starter", ["lap"] = 0.5 });
        var lap = CheckOf("concrete.lap");
        Assert.True((bool)lap["done"]!);
        Assert.Equal(194.6188, Value(lap, "σsd"), 2);
        Assert.Equal(433.578, Value(lap, "l0"), 2);
        Assert.Equal(500, Value(lap, "lap provided"), 6);
        Assert.Equal(0.8672, (double)lap["utilisation"]!, 4);
        // Anchorage lengths are listed beside it, not verified: the support's depth is not in the model.
        Assert.False((bool)CheckOf("concrete.anchorage")["done"]!);
        // Left to the column above (auto), a column with none on it (the frame's) ends its bars in hooks: there is no lap to compare with.
        Bars(new JsonObject { ["top"] = "auto", ["lap"] = 0.5 });
        var hooked = CheckOf("concrete.lap");
        Assert.False((bool)hooked["done"]!);
        Assert.False(Has(hooked, "lap provided"));
        // With a column on it, the bars go on into it and are lapped 0.5 m ...
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.First, ["x"] = 0, ["y"] = 0, ["typeId"] = f.Model.RelatingOf(t.Columns[0], IfcClass.RelDefinesByType)!.Id });
        var above = CheckOf("concrete.lap");
        Assert.True((bool)above["done"]!);
        Assert.Equal(500, Value(above, "lap provided"), 6);
        // ... and where the type says hooks, they end in them whatever stands above.
        Bars(new JsonObject { ["top"] = "hooks", ["lap"] = 0.5 });
        Assert.False(Has(CheckOf("concrete.lap"), "lap provided"));
    }
}
