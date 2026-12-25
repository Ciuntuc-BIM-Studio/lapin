using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Anchorage and lap lengths in Spain's guide to its Código Estructural, <i>Guía de aplicación del Código Estructural a la
/// edificación — Hormigón Armado</i> (Arroyo Portero and Calle García, Ministerio de Vivienda y Agenda Urbana, March 2025,
/// revised October 2025), §8.2 "Anclaje y empalme", printed pages 120-129 (GitHub #120). The section prints rules and tables, not
/// a worked element, so each example here is a rule worked out by hand at the printed page it names, as in the guide's other
/// tests. Its numbers agree with the Código Estructural's own Arts. 49.5.1 (the coefficients m and β, the least net length) and
/// 49.5.2.2 (the table of α), BOE-A-2021-13681 pages 97802-97806, except where a test says so.
/// <para>
/// What runs. The mandrel of Table 8.2.2.a (<see cref="RebarShapes.Mandrel"/>), the tails of hooks and patillas
/// (<see cref="RebarShapes.HookLength"/>), the lap of a bar by default, 50 diameters, which is the page 128 practice of twice the
/// anchorage length for bars up to ϕ16 in B 500, and the splices of every other bar moved by 1.3 laps (<see cref="RebarSets"/>), which
/// is Figure 8.2.7.b's limit of one section, are the rebar module's. The section's numbers are the engine's analysis module's: the bond
/// position of a bar (8.2.1, <see cref="BarAnchorage.Condition"/>), the coefficient m, the basic length lb, the net length by β and the lap
/// by α (8.2.3 to 8.2.6, <see cref="BeamTestAnchorage"/>), the clear distances between lapped bars (8.2.7) and the transverse
/// steel at a lap (8.2.8, <see cref="BarAnchorage"/>, whose rules are Anejo 19 8.7.2 and 8.7.4's too). The helpers at the end of this
/// class only convert the guide's millimetres and centimetres to the engine's metres.
/// </para>
/// <para>
/// The anchorage of <see cref="BarAnchorage"/> and <see cref="FootingDesign.Anchorage"/> is EN 1992-1-1 8.4.2-8.4.4 (the Código
/// Estructural's Anejo 19 8.4), the route page 120 names for bars whose bond is certified by the geometry of the ribs. This section
/// prints the other route, for bars certified by the beam test, whose lengths are shorter: ϕ16 bars in HA-25 and B 500 in good bond
/// are 400 mm here (Table 8.2.3.b) and 646 mm by lb,rqd of 8.4.3. The tests do not take one for the other.
/// </para>
/// <para>
/// Where the guide reads differently from itself or from the Código Estructural, and what the tests take. (1) Eq. 8.5 prints
/// 36 ϕ for position II in B 500; eq. 8.3's own 1.4 fyk/20 is 35 ϕ, and Table 8.2.3.b prints 35, 42 and 56 cm for ϕ10, ϕ12 and
/// ϕ16, which are 35 ϕ. The Código Estructural's bound is fyk/14, 35.7 ϕ, which is 357, 429 and 571 mm. The tests follow
/// eq. 8.3 and the table, to a whole centimetre, the resolution the table prints at. (2) Table 8.2.3.b's ϕ25 in position II,
/// 132 cm, is 1.4 times the rounded 94 cm of position I; the formulas give 131.25 cm. (3) The footnote of Table 8.2.4.a gives
/// β = 1 for a cover under 3 ϕ, the Código Estructural gives β = 0.7 over 3 ϕ: the tests leave a cover of exactly 3 ϕ out.
/// (4) Page 127 asks the axes of adjacent laps to stand more than lb apart; a note on the same page says the Anejo 19 asks
/// 1.3 ls and calls it contradictory with the articles. The test takes lb. (5) Eq. 8.9 prints 4 ϕ and 50 mm in a brace; the
/// tests read the lesser, as the Código Estructural's "4 ø como máximo" and EN 1992-1-1 8.7.2(3) do, and keep clear of the zone
/// between the two readings. (6) Figure 8.2.4.a calls a bend under 150° a patilla and one over it a gancho, while Figure 8.2.5.a
/// draws its gancho of 5 ϕ at about 135°. The hook test takes that figure as drawn: at 135° Lapin's 10 ϕ meets 5 ϕ and 50 mm.
/// Read as a patilla (10 ϕ and 70 mm), Lapin's tail at 135° falls short only in ϕ5 and ϕ6, at 50 mm and 60 mm.
/// </para>
/// <para>
/// Left out: the anchorage by welded bars (Figures 8.2.4.a and 8.2.5.a c, d, Anejo 19 8.6); the groups of bars (Código Estructural
/// 49.5.1.3 and 49.5.2.3, which the guide does not take), the 10 ϕ added where dynamic effects can arise, and the study the
/// Código Estructural asks to lap bars over 32 mm; lap by welding and sleeves (8.2.6, page 125, "debe justificarse"); mesh.
/// </para>
/// </summary>
public class Ec2SpainGuideAnchorageLapsTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static string Id(JsonNode? r) => (string)r!["id"]!;

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    [Theory]
    [InlineData(6, 4)]
    [InlineData(8, 4)]
    [InlineData(10, 4)]
    [InlineData(12, 4)]
    [InlineData(14, 4)]
    [InlineData(16, 4)]
    [InlineData(17, 7)]
    [InlineData(20, 7)]
    [InlineData(25, 7)]
    [InlineData(32, 7)]
    [InlineData(40, 7)]
    public void Clause_8_2_2_table_8_2_2_a_the_mandrel_is_4_phi_up_to_16_mm_and_7_phi_above(int phi, int factor)
    {
        // §8.2.2, printed page 121, Table 8.2.2.a: the least diameter of the mandrel of a hook, patilla or U is 4 ϕ for ϕ ≤ 16 mm and
        // 7 ϕ for ϕ > 16 mm. So ϕ12 bends on 48 mm, ϕ16 on 64 mm, ϕ20 on 140 mm, and ϕ17, the first diameter over the limit, on 119 mm.
        // The bend's radius on the bar's axis is the mandrel's and half the bar, (D + ϕ)/2: 30 mm for ϕ12, 80 mm for ϕ20.
        var d = phi / 1000.0;
        Assert.Equal(factor * phi, RebarShapes.Mandrel(d) * 1000, 6);
        Assert.Equal((factor * phi + phi) / 2.0, RebarShapes.BendRadius(d) * 1000, 6);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(12)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(25)]
    [InlineData(32)]
    [InlineData(40)]
    public void Clause_8_2_4_and_8_2_5_figures_8_2_4_a_and_8_2_5_a_the_tails_of_hooks_and_patillas_are_at_least_the_guides(int phi)
    {
        // §8.2.4 Figure 8.2.4.a, printed page 123: beyond the bend of a patilla or gancho the bar goes on at least 5 ϕ. §8.2.5 Figure
        // 8.2.5.a, page 125, for the anchorage of links: a) with a gancho, 5 ϕ and not under 50 mm; b) with a patilla, 10 ϕ and not
        // under 70 mm. The guide's are minimums, and Lapin's tails (12 ϕ at 90°, 10 ϕ at 135°, 5 ϕ beyond, 50 mm at least) are
        // longer or equal at every diameter: ϕ8's patilla at 90° is 96 mm against 80, its gancho at 180° 50 mm against 50.
        var d = phi / 1000.0;
        foreach (var angle in new[] { 90, 135, 180 })
            Assert.True(RebarShapes.HookLength(d, angle) * 1000 >= 5 * phi - 1e-9, $"ϕ{phi} at {angle}°: under the 5 ϕ of Figure 8.2.4.a");
        // a) The gancho at 180°, and the one the figure draws at about 135°.
        foreach (var angle in new[] { 135, 180 })
            Assert.True(RebarShapes.HookLength(d, angle) * 1000 >= Math.Max(5 * phi, 50) - 1e-9, $"ϕ{phi} at {angle}°: under the 5 ϕ and 50 mm of Figure 8.2.5.a a)");
        // b) The patilla at 90°: ϕ6's 72 mm clears the 70 mm, which a ϕ5 would not (60 mm).
        Assert.True(RebarShapes.HookLength(d, 90) * 1000 >= Math.Max(10 * phi, 70) - 1e-9, $"ϕ{phi} at 90°: under the 10 ϕ and 70 mm of Figure 8.2.5.a b)");
    }

    [Fact]
    public void Clause_8_2_7_figure_8_2_7_b_splices_staggered_by_1_3_laps_are_in_two_sections_of_half_the_bars_each()
    {
        // §8.2.7 and Figure 8.2.7.b, printed pages 127-128: laps are "en una misma sección" when the distance between the axes of
        // the first and the last is less than 1.3 ls; the share of bars lapped in one section sets α (Table 8.2.6.a). A slab's
        // ϕ16 bars lapped by Lapin's default 50 ϕ = 0.80 m, which is twice the 0.40 m of lb for B 500 in HA-25 (Table 8.2.3.b, page
        // 122), and 14.95 m long between its covers, are cut at the 12 m stock: every bar's lap axis stands 12 − 0.40 = 11.60 m
        // along, all in one section, 100 % of the bars. Staggering moves every other bar's first piece 1.3 × 0.80 = 1.04 m shorter,
        // so its lap axis stands at 10.96 − 0.40 = 10.56 m, 1.04 m from its neighbours' and not less than 1.3 ls: two sections,
        // each of half the bars (bars 0 and 2 in one, 1 and 3 in the other).
        var f = F();
        var slab = Id(f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 15, 2) }));
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "B1", ["diameter"] = 0.016 }));
        var ls = RebarSettings.Of(f.Model).LapOf(0.016);
        Assert.Equal(0.8, ls, 9);
        double Axis(int bar) => RebarSets.Lay(f.Model, f.Session.Geometry, f.Model.Get(set)!, RebarSettings.Of(f.Model))!.Pieces.Where(p => p.Position == bar).First().Length - ls / 2;
        Assert.True(RebarSets.Lay(f.Model, f.Session.Geometry, f.Model.Get(set)!, RebarSettings.Of(f.Model))!.Pieces.Max(p => p.Position) >= 3, "the set holds at least four bars");
        Assert.All(Enumerable.Range(0, 4), k => Assert.Equal(11.6, Axis(k), 9));
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["stagger"] = true });
        Assert.Equal(11.6, Axis(0), 9);
        Assert.Equal(10.56, Axis(1), 9);
        Assert.Equal(11.6, Axis(2), 9);
        Assert.Equal(10.56, Axis(3), 9);
        // The axes of neighbouring laps are 1.3 ls apart: at 1.3 ls, not less than it, they are no longer in one section.
        Assert.Equal(1.3 * ls, Axis(0) - Axis(1), 9);
    }

    [Theory]
    [InlineData(10, 25)]
    [InlineData(12, 30)]
    [InlineData(16, 40)]
    public void Clause_8_2_7_page_128_the_lap_by_default_is_twice_the_anchorage_length_of_B_500_in_position_I_up_to_phi_16(int phi, int basicCm)
    {
        // §8.2.7, printed page 128: "en edificación convencional, suele optarse por solapar barras con el doble de la longitud de
        // anclaje". For B 500 the basic length of position I is 25 ϕ up to ϕ16 in HA-25 (eq. 8.4 and Table 8.2.3.b, page 122: 25, 30
        // and 40 cm for ϕ10, ϕ12 and ϕ16), twice which is 50, 60 and 80 cm, the 50 ϕ that Lapin's lap is by default. Over ϕ16 mφ² governs
        // (ϕ20: 1.5 × 400 = 600 mm, twice it 1.20 m against 1.00 m by default; ϕ25: 1.88 m against 1.25 m): the default is then the shorter,
        // which the user's lap, set or project, is there to change.
        Assert.Equal(2 * basicCm / 100.0, new RebarSettings().LapOf(phi / 1000.0), 9);
    }

    [Fact]
    public void Clause_8_2_1_the_position_of_a_bar_is_I_in_good_bond_or_II()
    {
        // §8.2.1, printed pages 120-121: position I, good bond, for the vertical bars and those inclined up to 45° to the vertical, and for
        // those horizontal or inclined up to 45° to the horizontal that stand in the lower half of the member's depth, and in a member
        // deeper than 60 cm those more than 30 cm from the top edge; position II is all the rest.
        // A 500 mm beam: a bottom bar 450 mm from the top is I, a top bar 50 mm from it is II. A 800 mm beam: a bar 350 mm from
        // the top is I (over 300 mm, though in the upper half), one 250 mm from it is II. A 600 mm beam is not deeper than 60 cm:
        // a bar 200 mm from the top is II, one 350 mm from it (the lower half) is I. A vertical bar is I wherever it is; a bar at 50° to
        // the horizontal (40° to the vertical) at the top is I, one at 30° to the horizontal there is II; at exactly 45° it is I.
        Assert.Equal(Bond.I, BarPosition(0, 500, 450));
        Assert.Equal(Bond.II, BarPosition(0, 500, 50));
        Assert.Equal(Bond.I, BarPosition(0, 800, 350));
        Assert.Equal(Bond.II, BarPosition(0, 800, 250));
        Assert.Equal(Bond.II, BarPosition(0, 600, 200));
        Assert.Equal(Bond.I, BarPosition(0, 600, 350));
        Assert.Equal(Bond.I, BarPosition(90, 3000, 40));
        Assert.Equal(Bond.I, BarPosition(50, 500, 40));
        Assert.Equal(Bond.II, BarPosition(30, 500, 40));
        Assert.Equal(Bond.I, BarPosition(45, 500, 40));
    }

    [Theory]
    [InlineData(25, 400, 1.2)]
    [InlineData(30, 400, 1.0)]
    [InlineData(35, 400, 0.9)]
    [InlineData(40, 400, 0.8)]
    [InlineData(45, 400, 0.7)]
    [InlineData(50, 400, 0.7)]
    [InlineData(25, 500, 1.5)]
    [InlineData(30, 500, 1.3)]
    [InlineData(35, 500, 1.2)]
    [InlineData(40, 500, 1.1)]
    [InlineData(45, 500, 1.0)]
    [InlineData(50, 500, 1.0)]
    public void Clause_8_2_3_table_8_2_3_a_the_coefficient_m_of_the_steel_and_the_concrete(int fck, int fyk, double printed)
    {
        // §8.2.3, printed page 122, Table 8.2.3.a, the same as Código Estructural 49.5.1.2.a: m falls with the concrete's fck and
        // is lower for B 400 than for B 500. m = 1.5 at HA-25 and B 500 is the page's "caso más desfavorable".
        Assert.Equal(printed, CoefficientM(fck, fyk), 9);
    }

    [Theory]
    [InlineData(10, 25, 35)]
    [InlineData(12, 30, 42)]
    [InlineData(16, 40, 56)]
    [InlineData(20, 60, 84)]
    [InlineData(25, 94, 132)]
    public void Clause_8_2_3_table_8_2_3_b_the_basic_anchorage_lengths_in_HA_25_and_B_500(int phi, int positionICm, int positionIICm)
    {
        // §8.2.3, printed page 122, Table 8.2.3.b, in cm, from eqs. 8.2-8.5 with m = 1.5 and fyk = 500 MPa: position I is the larger of
        // m ϕ² and fyk/20 ϕ = 25 ϕ, position II 1.4 times it. ϕ10: 150 mm against 250 mm, so 25 cm and 35 cm; ϕ20: 600 mm against 500 mm,
        // so 60 cm and 84 cm; ϕ25: 937.5 mm, which the table prints as 94 cm, and 1312.5 mm, which it prints as 132 cm because it
        // multiplies the rounded 94. The table's resolution is a centimetre. Eq. 8.5's 36 ϕ (and the Código Estructural's fyk/14) would
        // give 36, 43 and 57 cm for ϕ10, ϕ12 and ϕ16, which the table does not print.
        var positionIPrinted = Math.Round(BasicAnchorage(25, 500, phi, Bond.I) / 10, MidpointRounding.AwayFromZero);
        Assert.Equal(positionICm, positionIPrinted);
        Assert.Equal(positionIICm, Math.Round(1.4 * positionIPrinted, MidpointRounding.AwayFromZero));
    }

    [Theory]
    [InlineData(25, 400, 20, 480, 672)]
    [InlineData(40, 400, 12, 240, 336)]
    [InlineData(30, 500, 16, 400, 560)]
    [InlineData(30, 500, 20, 520, 728)]
    [InlineData(35, 500, 25, 750, 1050)]
    [InlineData(50, 500, 25, 625, 875)]
    public void Clause_8_2_3_eqs_8_2_and_8_3_the_larger_of_m_phi_squared_and_the_floor_in_other_steels_and_concretes(int fck, int fyk, int phi, double positionIMm, double positionIIMm)
    {
        // §8.2.3, printed page 121, eqs. 8.2 and 8.3: lb,I = m ϕ² ≥ fyk/20 ϕ, lb,II = 1.4 m ϕ² ≥ 1.4 fyk/20 ϕ, ϕ in mm. B 400 in HA-25, ϕ20:
        // m = 1.2, 1.2 × 400 = 480 mm against 400/20 × 20 = 400 mm: 480 mm, and 672 mm in position II. B 400 in HA-40, ϕ12: m = 0.8,
        // 115.2 mm against 20 × 12 = 240 mm: the floor, 240 mm, and 336 mm. B 500 in HA-30, ϕ16: m = 1.3, 332.8 mm against 25 × 16 =
        // 400 mm: 400 mm; ϕ20: 520 mm against 500 mm: 520 mm and 728 mm. B 500 in HA-35, ϕ25: 1.2 × 625 = 750 mm; in HA-50, 1.0 × 625.
        Assert.Equal(positionIMm, BasicAnchorage(fck, fyk, phi, Bond.I), 6);
        Assert.Equal(positionIIMm, BasicAnchorage(fck, fyk, phi, Bond.II), 6);
    }

    [Fact]
    public void Clause_8_2_4_eq_8_6_and_table_8_2_4_a_the_net_length_is_the_basic_one_by_beta_and_by_the_steel_not_needed()
    {
        // §8.2.4, printed pages 122-123: lb,net = lb β As,nec/As,real (eq. 8.6), β from Table 8.2.4.a: 1 for a straight bar; 0.7 for a patilla,
        // gancho or U in tension, 1 when its cover across the bend is under 3 ϕ (a corner bar) and 1 in compression, where they are
        // not effective; 0.7 for a welded transverse bar in tension and compression. ϕ16 in HA-25 and B 500, position I: lb = 400 mm
        // (Table 8.2.3.b), with 80 % of the steel needed: straight, 400 × 0.8 = 320 mm; with a patilla, 0.7 × 320 = 224 mm; the same
        // for a corner bar, 320 mm; compressed, the straight bar 320 mm, the patilla 320 mm too; a welded bar, 224 mm in tension and,
        // in compression, 224 mm raised to the floor of eq. 8.7, 2/3 lb = 266.7 mm.
        Assert.Equal(320.0, NetAnchorage(400, 16, End.Straight, tension: true, asNec: 0.8, asReal: 1), 6);
        Assert.Equal(224.0, NetAnchorage(400, 16, End.HookOrBend, tension: true, asNec: 0.8, asReal: 1), 6);
        Assert.Equal(320.0, NetAnchorage(400, 16, End.HookOrBend, tension: true, asNec: 0.8, asReal: 1, coverUnder3Phi: true), 6);
        Assert.Equal(320.0, NetAnchorage(400, 16, End.Straight, tension: false, asNec: 0.8, asReal: 1), 6);
        Assert.Equal(320.0, NetAnchorage(400, 16, End.HookOrBend, tension: false, asNec: 0.8, asReal: 1), 6);
        Assert.Equal(224.0, NetAnchorage(400, 16, End.WeldedBar, tension: true, asNec: 0.8, asReal: 1), 6);
        Assert.Equal(266.6667, NetAnchorage(400, 16, End.WeldedBar, tension: false, asNec: 0.8, asReal: 1), 4);
    }

    [Fact]
    public void Clause_8_2_4_eq_8_7_the_net_length_is_not_under_10_phi_150_mm_and_a_third_of_the_basic_length_or_two_thirds_compressed()
    {
        // §8.2.4, printed page 123, eq. 8.7: lb,net ≥ the largest of 10 ϕ, 150 mm and lb/3 in tension (2 lb/3 in compression), which is also
        // the Código Estructural's 49.5.1.1. ϕ16, lb = 400 mm, 30 % of the steel needed: 120 mm, raised to 10 ϕ = 160 mm (150 mm and 133.3 mm
        // are under it). ϕ10, lb = 250 mm, 30 %: 75 mm, raised to 150 mm (10 ϕ is 100 mm, lb/3 83.3 mm). ϕ25, lb = 937.5 mm, a patilla,
        // 35 %: 0.7 × 937.5 × 0.35 = 229.7 mm, raised to lb/3 = 312.5 mm (10 ϕ is 250 mm). Compressed, ϕ25, 50 %: 468.75 mm, raised to
        // 2 lb/3 = 625 mm.
        Assert.Equal(160.0, NetAnchorage(400, 16, End.Straight, tension: true, asNec: 0.3, asReal: 1), 6);
        Assert.Equal(150.0, NetAnchorage(250, 10, End.Straight, tension: true, asNec: 0.3, asReal: 1), 6);
        Assert.Equal(312.5, NetAnchorage(937.5, 25, End.HookOrBend, tension: true, asNec: 0.35, asReal: 1), 6);
        Assert.Equal(625.0, NetAnchorage(937.5, 25, End.Straight, tension: false, asNec: 0.5, asReal: 1), 6);
    }

    [Fact]
    public void Clause_8_2_4_figure_8_2_4_b_a_bend_on_12_phi_or_more_takes_no_reduction_but_counts_its_curve()
    {
        // §8.2.4, printed pages 124-125, Figure 8.2.4.b (b): a bend of a mandrel D ≥ 12 ϕ is no patilla for the length: β = 1 and the length
        // is measured along the bar's axis, the curve and the straight part after it, where a patilla on Dmin counts only its straight part
        // (a). ϕ16 with 80 % of the steel needed on a mandrel of 192 mm: 400 × 0.8 = 320 mm along the axis against the 224 mm of a patilla on
        // the 64 mm of Table 8.2.2.a.
        Assert.Equal(320.0, NetAnchorage(400, 16, End.BendOnLargeMandrel, tension: true, asNec: 0.8, asReal: 1), 6);
        Assert.Equal(224.0, NetAnchorage(400, 16, End.HookOrBend, tension: true, asNec: 0.8, asReal: 1), 6);
    }

    [Theory]
    [InlineData(20, 1.2, 480)]
    [InlineData(25, 1.4, 560)]
    [InlineData(33, 1.6, 640)]
    [InlineData(50, 1.8, 720)]
    [InlineData(100, 2.0, 800)]
    public void Clause_8_2_6_table_8_2_6_a_the_coefficient_alpha_with_the_laps_within_10_phi_of_one_another(double percentLapped, double alpha, double lapMm)
    {
        // §8.2.6, printed page 126, Table 8.2.6.a (the Código Estructural's 49.5.2.2): α by the share of the bars of the section lapped in
        // tension, for laps a ≤ 10 ϕ apart: 1.2, 1.4, 1.6 and 1.8 for 20, 25, 33 and 50 %, 2.0 above 50 %, and 1.0 for bars lapped in
        // compression at any share. With lb,net = 400 mm (ϕ16, HA-25, B 500, position I, the whole steel in use): ls = α lb,net (eq. 8.8) is 480,
        // 560, 640, 720 and 800 mm. Over 50 % is read at 100 %.
        Assert.Equal(alpha, LapCoefficient(percentLapped, aInPhi: 8, compression: false), 9);
        Assert.Equal(lapMm, LapLength(400, percentLapped, aInPhi: 8, compression: false), 6);
        Assert.Equal(400.0, LapLength(400, percentLapped, aInPhi: 8, compression: true), 6);
    }

    [Theory]
    [InlineData(20, 1.0, 400)]
    [InlineData(25, 1.1, 440)]
    [InlineData(33, 1.2, 480)]
    [InlineData(50, 1.3, 520)]
    [InlineData(100, 1.4, 560)]
    public void Clause_8_2_6_table_8_2_6_a_the_coefficient_alpha_with_the_laps_farther_than_10_phi_apart(double percentLapped, double alpha, double lapMm)
    {
        // §8.2.6, printed page 126, Table 8.2.6.a, second row, a > 10 ϕ: 1.0, 1.1, 1.2, 1.3 and 1.4 for 20, 25, 33, 50 % and over 50 %: the same
        // ϕ16 bar's laps are 400, 440, 480, 520 and 560 mm; ϕ16 laps at 12 ϕ = 192 mm apart.
        Assert.Equal(alpha, LapCoefficient(percentLapped, aInPhi: 12, compression: false), 9);
        Assert.Equal(lapMm, LapLength(400, percentLapped, aInPhi: 12, compression: false), 6);
    }

    [Fact]
    public void Clause_8_2_6_eq_8_8_the_lap_length_of_phi20_in_HA_30_with_a_third_of_the_bars_lapped()
    {
        // §8.2.6, printed page 126, eq. 8.8: ls = α lb,net. ϕ20 in HA-30 and B 500, position I: m = 1.3 (Table 8.2.3.a), lb = 1.3 × 400 = 520 mm
        // against the floor of 500 mm; 85 % of the steel needed, straight: lb,net = 520 × 0.85 = 442 mm (over the 200 mm of 10 ϕ, the 150 mm,
        // and 173.3 mm of a third of lb); a third of the bars lapped, a = 15 ϕ over 10 ϕ: α = 1.2, so ls = 1.2 × 442 = 530.4 mm. In
        // compression α = 1 and lb,net is not under 2 lb/3 = 346.7 mm: 442 mm.
        var lb = BasicAnchorage(30, 500, 20, Bond.I);
        Assert.Equal(520.0, lb, 6);
        var net = NetAnchorage(lb, 20, End.Straight, tension: true, asNec: 0.85, asReal: 1);
        Assert.Equal(442.0, net, 6);
        Assert.Equal(530.4, LapLength(net, 33, aInPhi: 15, compression: false), 6);
        Assert.Equal(442.0, LapLength(NetAnchorage(lb, 20, End.Straight, tension: false, asNec: 0.85, asReal: 1), 33, aInPhi: 15, compression: true), 6);
    }

    [Fact]
    public void Clause_8_2_7_eqs_8_9_and_8_10_the_clear_distance_between_two_lapped_bars_in_tension()
    {
        // §8.2.7, printed pages 126-127: two lapped bars stand a clear distance ss apart that is under 4 ϕ and 50 mm (eq. 8.9, the lesser), and
        // in tension over the least spacing between bars, the largest of the larger bar's ϕ, 20 mm, 1.25 Tmax and Tmax + 5 mm (eq. 8.10, Tmax the
        // aggregate's size); compressed bars may touch. Each of the four terms governs once: ϕ32 with a 20 mm aggregate, 32 mm (against 20, 25
        // and 25); ϕ12 with 10 mm, 20 mm (against 12, 12.5 and 15); ϕ25 with 32 mm, 40 mm (against 25, 20 and 37); ϕ12 with 16 mm, 21 mm (against
        // 12, 20 and 20). For ϕ12 with 16 mm, ss must stand in (21, 48) mm: 30 mm is right, 21 mm is not over the least and 60 mm is over
        // 4 ϕ and 50 mm.
        Assert.Equal(32.0, LappedBarsClearDistance(32, 20).MinExclusive, 9);
        Assert.Equal(20.0, LappedBarsClearDistance(12, 10).MinExclusive, 9);
        Assert.Equal(40.0, LappedBarsClearDistance(25, 32).MinExclusive, 9);
        Assert.Equal(21.0, LappedBarsClearDistance(12, 16).MinExclusive, 9);
        var (min, max) = LappedBarsClearDistance(12, 16);
        Assert.Equal(48.0, max, 9);
        Assert.True(30 > min && 30 < max);
        Assert.False(21 > min);
        Assert.False(60 < max);
        // In compression the bars may be in contact.
        Assert.Equal(0.0, LappedBarsClearDistance(12, 16, tension: false).MinExclusive, 9);
    }

    [Fact]
    public void Clause_8_2_7_eq_8_11_and_page_127_the_distances_between_adjacent_laps()
    {
        // §8.2.7, printed page 127: the transverse distance between the bars of two adjacent laps is over the larger of 2 ϕ and 20 mm (eq. 8.11), and
        // the axes of adjacent laps stand more than lb apart (the Anejo 19's 1.3 ls, of which the page says it contradicts the articles, is not taken).
        // ϕ12: 24 mm; ϕ8: 20 mm. ϕ16 in HA-25 and B 500, position I, lb = 400 mm: axes 350 mm apart are too close, 450 mm are right.
        Assert.Equal(24.0, MinDistanceBetweenAdjacentLaps(12), 9);
        Assert.Equal(20.0, MinDistanceBetweenAdjacentLaps(8), 9);
        var closest = MinDistanceBetweenLapAxes(400);
        Assert.Equal(400.0, closest, 9);
        Assert.False(350 > closest);
        Assert.True(450 > closest);
    }

    [Fact]
    public void Clause_8_2_8_a_lap_needs_transverse_steel_the_area_of_its_largest_bar_unless_it_is_under_20_mm_or_under_a_quarter_lapped()
    {
        // §8.2.8, printed page 128: the transverse steel across a lap totals the area of the largest lapped bar of the section, and no separate
        // steel is needed for laps of bars under 20 mm or with under 25 % of the bars of the section lapped, the member's links serving. ϕ25 with
        // 60 % lapped: π × 12.5² = 490.9 mm². ϕ20 at 25 %: needed, 314.2 mm². ϕ16 whole: not needed; ϕ25 at 20 %: not needed. Over 50 % with the laps
        // under 10 ϕ apart (page 129) it is made of links or U bars anchored; with 25 % at 15 ϕ apart, any bar crosswise.
        Assert.Equal(490.874, TransverseAtLap(25, percentLapped: 60, aInPhi: 20, lapMm: 1000, tension: true).TotalAreaMm2, 3);
        Assert.True(TransverseAtLap(25, percentLapped: 60, aInPhi: 8, lapMm: 1000, tension: true).LinksOrUBars);
        Assert.False(TransverseAtLap(25, percentLapped: 60, aInPhi: 20, lapMm: 1000, tension: true).LinksOrUBars);
        Assert.Equal(314.159, TransverseAtLap(20, percentLapped: 25, aInPhi: 15, lapMm: 800, tension: true).TotalAreaMm2, 3);
        Assert.False(TransverseAtLap(16, percentLapped: 100, aInPhi: 15, lapMm: 800, tension: true).Required);
        Assert.False(TransverseAtLap(25, percentLapped: 20, aInPhi: 15, lapMm: 1000, tension: true).Required);
        Assert.True(TransverseAtLap(20, percentLapped: 25, aInPhi: 15, lapMm: 800, tension: true).Required);
    }

    [Fact]
    public void Clause_8_2_8_figure_8_2_8_a_the_transverse_steel_stands_in_the_outer_thirds_of_the_lap_and_beyond_it_in_compression()
    {
        // §8.2.8, printed pages 128-129, Figure 8.2.8.a: half the transverse steel stands in each outer third of the lap, at most 150 mm apart; for bars
        // compressed one bar also stands 4 ϕ outside each end of the lap. ϕ25 lapped over 1000 mm with 60 %: 490.9 mm² in all, 245.4 mm² in 0-333.3 mm
        // and in 666.7-1000 mm, nothing in the middle third; compressed, with one bar more at 100 mm beyond each end.
        var tension = TransverseAtLap(25, percentLapped: 60, aInPhi: 20, lapMm: 1000, tension: true);
        Assert.Equal(2, tension.Zones.Count);
        var thirds = new[] { (From: 0.0, To: 1000.0 / 3), (From: 2000.0 / 3, To: 1000.0) };
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(thirds[i].From, tension.Zones[i].FromMm, 6);
            Assert.Equal(thirds[i].To, tension.Zones[i].ToMm, 6);
            Assert.Equal(245.437, tension.Zones[i].AreaMm2, 3);
        }
        Assert.Equal(0.0, tension.OutsideMm, 9);
        Assert.Equal(100.0, TransverseAtLap(25, percentLapped: 60, aInPhi: 20, lapMm: 1000, tension: false).OutsideMm, 9);
    }

    // The engine's checks in the guide's units (mm, cm, %): the tests above read the printed tables, the engine works in metres.

    enum Bond { I, II }

    enum End { Straight, HookOrBend, WeldedBar, BendOnLargeMandrel }

    static BondCondition Condition(Bond bond) => bond == Bond.I ? BondCondition.Good : BondCondition.Poor;

    static BeamTestEnd EndOf(End end) => end switch
    {
        End.HookOrBend => BeamTestEnd.HookOrBend,
        End.WeldedBar => BeamTestEnd.WeldedBar,
        End.BendOnLargeMandrel => BeamTestEnd.BendOnLargeMandrel,
        _ => BeamTestEnd.Straight,
    };

    /// <summary>The position of a bar (8.2.1): its angle with the horizontal (°), the member's depth and the bar's distance from the member's top edge (mm).</summary>
    static Bond BarPosition(double angleToHorizontalDeg, double memberDepthMm, double distanceFromTopMm) =>
        BarAnchorage.Condition(angleToHorizontalDeg, memberDepthMm / 1000, distanceFromTopMm / 1000) == BondCondition.Good ? Bond.I : Bond.II;

    /// <summary>m of Table 8.2.3.a for a concrete's fck (MPa) and a steel's fyk (400 for B 400, 500 for B 500).</summary>
    static double CoefficientM(int fckMpa, int fykMpa) => BeamTestAnchorage.CoefficientM(fckMpa, fykMpa);

    /// <summary>The basic anchorage length lb (mm) of eqs. 8.2 and 8.3 of a bar of ϕ mm in the position.</summary>
    static double BasicAnchorage(int fckMpa, int fykMpa, int phiMm, Bond bond) => BeamTestAnchorage.BasicLength(fckMpa, fykMpa, phiMm / 1000.0, Condition(bond)) * 1000;

    /// <summary>The net anchorage length (mm) of eqs. 8.6 and 8.7 from a basic length lb, with As,nec and As,real in the same unit.</summary>
    static double NetAnchorage(double basicMm, int phiMm, End end, bool tension, double asNec, double asReal, bool coverUnder3Phi = false) =>
        BeamTestAnchorage.NetLength(basicMm / 1000, phiMm / 1000.0, EndOf(end), tension, asNec, asReal, coverUnder3Phi) * 1000;

    /// <summary>α of Table 8.2.6.a: the share of bars lapped in the section (%) and the distance a between the nearest laps in ϕ.</summary>
    static double LapCoefficient(double percentLapped, double aInPhi, bool compression) => BeamTestAnchorage.LapCoefficient(percentLapped, aInPhi, compression);

    /// <summary>The lap length ls (mm) of eq. 8.8, α lb,net.</summary>
    static double LapLength(double netMm, double percentLapped, double aInPhi, bool compression) => BeamTestAnchorage.LapLength(netMm / 1000, percentLapped, aInPhi, compression) * 1000;

    /// <summary>The clear distance ss between two lapped bars (mm): over <c>MinExclusive</c> (eq. 8.10, none in compression) and under <c>Max</c> (eq. 8.9); Tmax the aggregate's size (mm).</summary>
    static (double MinExclusive, double Max) LappedBarsClearDistance(int phiMm, double aggregateMm, bool tension = true)
    {
        var (min, max) = BarAnchorage.LappedBarsClearDistance(phiMm / 1000.0, aggregateMm / 1000, tension);
        return (min * 1000, max * 1000);
    }

    /// <summary>The least transverse distance (mm), exclusive, between the bars of two adjacent laps (eq. 8.11).</summary>
    static double MinDistanceBetweenAdjacentLaps(int phiMm) => BarAnchorage.MinDistanceBetweenAdjacentLaps(phiMm / 1000.0) * 1000;

    /// <summary>The least distance (mm), exclusive, between the axes of adjacent laps along the bars (page 127): lb.</summary>
    static double MinDistanceBetweenLapAxes(double basicMm) => BeamTestAnchorage.MinDistanceBetweenLapAxes(basicMm / 1000) * 1000;

    /// <summary>The transverse steel at a lap (8.2.8): whether it is asked, its total area, whether it must be links or U bars, where it stands and the bar placed outside the lap in compression.</summary>
    static TransverseSteel TransverseAtLap(int largestPhiMm, double percentLapped, double aInPhi, double lapMm, bool tension)
    {
        var t = BarAnchorage.TransverseAtLap(largestPhiMm / 1000.0, percentLapped, aInPhi, lapMm / 1000, tension);
        return new TransverseSteel(t.Required, t.TotalArea * 1e6, t.LinksOrUBars, [.. t.Zones.Select(z => (z.From * 1000, z.To * 1000, z.Area * 1e6))], t.OutsideLength * 1000);
    }

    sealed record TransverseSteel(bool Required, double TotalAreaMm2, bool LinksOrUBars, IReadOnlyList<(double FromMm, double ToMm, double AreaMm2)> Zones, double OutsideMm);
}
