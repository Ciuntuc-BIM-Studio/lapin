using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The tie reinforcement of Spain's guide to its Código Estructural, <i>Guía de aplicación del Código Estructural a la edificación —
/// Hormigón Armado</i> (Ministerio de Vivienda y Agenda Urbana, March 2025, revised October 2025), §9.7 "Armaduras de atado" (printed
/// page 150), which hands the numbers to Anejo 19 of the Código Estructural, Art. 9.10 (Real Decreto 470/2021, BOE-A-2021-13681, pages
/// 98439-98442). The section prints four rules and no number: the design stress of the ties is their characteristic strength; they are a
/// minimum and not an addition to what the structural calculation asks; there are perimeter, interior, horizontal column and wall, and
/// vertical ties (Figure 9.7.a); and, as a way to size them beyond the formulas, As·fyk = the load in the accidental situation. The
/// numbers are Art. 9.10's, the recommended ones of EN 1992-1-1 (Ftie,int = 20 kN/m, q1 = 10 kN/m, Q2 = 70 kN, ftie,fac = 20 kN/m,
/// Ftie,col = 150 kN), which the "es" profile keeps.
///
/// The engine has one tie check, <c>concrete.ties</c>: the internal ties of 9.10.2.3, read from the bottom bars laid through the
/// columns of a flat slab. Its tests here pin what that check does with the guide's rules, on a slab whose bars are laid in the sets of
/// the rebar module so the expected value is worked by hand from the bars. The perimeter ties (9.10.2.2) and the horizontal ties
/// of columns and walls (9.10.2.4) have no check, and are left as skipped tests that name the gap; the vertical ties (9.10.2.5, panel
/// buildings of five storeys or more) and the guide's hanging-weight rule have no number printed to pin and are named here only.
/// </summary>
public class Ec2SpainGuideTieReinforcementTests
{
    const double Fyk = 500e3;

    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    static double Val(JsonObject check, string name) => check["values"]!.AsArray().First(v => (string?)v!["name"] == name)!["value"]!.GetValue<double>();

    static JsonObject Checks(Fixture f, string slab, string key) =>
        Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);

    /// <summary>
    /// The 6 × 4 m, 200 mm slab of the analysis tests on four edge columns, with a 400 × 400 mm column at its middle, loaded with
    /// <paramref name="load"/> kN/m², and a bottom bar set along x (B1, 0°) of Ø<paramref name="dx"/> at <paramref name="sx"/> and
    /// along y (B2, 90°) of Ø<paramref name="dy"/> at <paramref name="sy"/> (m), laid over the whole slab.
    /// </summary>
    static (Fixture F, string Slab) Slab(double load, double dx, double sx, double dy, double sy)
    {
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = load });
        f.Run("rebar.addSet", new JsonObject { ["host"] = t.Slab, ["layer"] = "B1", ["angle"] = 0, ["diameter"] = dx, ["step"] = sx });
        f.Run("rebar.addSet", new JsonObject { ["host"] = t.Slab, ["layer"] = "B2", ["angle"] = 90, ["diameter"] = dy, ["step"] = sy });
        return (f, t.Slab);
    }

    [Fact]
    public void Clause_9_7_the_design_stress_of_the_ties_is_their_characteristic_strength_fyk_and_not_fyd()
    {
        // §9.7, printed page 150: "La tensión de proyecto de las armaduras de atado es su resistencia característica" (CodE A19 9.10.1(4)).
        // The bottom bars through the middle column are Ø12 at 200 mm along x and Ø10 at 250 mm along y. One Ø12 is π·12²/4 = 113.10 mm²,
        // so 113.10/0.2 = 565.5 mm²/m = 5.655 cm²/m in x; a Ø10 is 78.54 mm², 78.54/0.25 = 314.2 mm²/m = 3.142 cm²/m in y.
        // The internal tie in each direction is Ftie,int = 20 kN/m (9.10.2.3(3)), and the steel resists As·fyk: 565.5 mm²/m · 500 MPa =
        // 282.7 kN/m in x and 314.2 · 500 = 157.1 kN/m in y, the thinner direction governing: 20/157.08 = 0.1273. Taken at fyd = 500/1.15
        // = 434.8 MPa the same steel would resist 136.6 kN/m and the check would read 0.1464, which is not the guide's rule.
        var (f, slab) = Slab(5, 0.012, 0.2, 0.010, 0.25);
        var ties = Checks(f, slab, "concrete.ties");
        Assert.Equal(5.6549, Val(ties, "asx bottom"), 4);
        Assert.Equal(3.1416, Val(ties, "asy bottom"), 4);
        Assert.Equal(500, Val(ties, "fyk"), 6);
        Assert.Equal(20, Val(ties, "Ftie,int"), 6);
        Assert.Equal(0.1273, (double)ties["utilisation"]!, 4);
        Assert.NotEqual(0.1464, Math.Round((double)ties["utilisation"]!, 4));
        Assert.True((bool)ties["ok"]!);
        Assert.Contains("characteristic strength (9.10.1(4), (5))", (string?)ties["note"]);
    }

    [Fact]
    public void Clause_9_7_the_ties_are_a_minimum_read_from_the_steel_laid_and_not_added_to_what_the_design_asks()
    {
        // §9.7, printed page 150: "Las armaduras de atado se dispondrán como una armadura mínima y no como una adicional a la exigida
        // por el cálculo estructural" (CodE A19 9.10.2.1(1), 9.10.1(5): steel laid for other purposes counts as the ties). So the same
        // bars give the same tie check whatever the slab carries: the load is the design's business and raises the bending steel it
        // needs, while the ties read Ø12/200 and Ø10/250, 157.08 kN/m in the thinner direction, and 20/157.08 = 0.1273 either way.
        var (light, slabLight) = Slab(5, 0.012, 0.2, 0.010, 0.25);
        var (heavy, slabHeavy) = Slab(25, 0.012, 0.2, 0.010, 0.25);
        Func<Fixture, string, double> bars = (f, slab) => Val(Checks(f, slab, "concrete.shellBars"), "as,x bottom");
        Assert.True(bars(heavy, slabHeavy) > bars(light, slabLight), $"the design's need: {bars(light, slabLight)} cm²/m at 5 kN/m², {bars(heavy, slabHeavy)} cm²/m at 25");
        var (tieLight, tieHeavy) = (Checks(light, slabLight, "concrete.ties"), Checks(heavy, slabHeavy, "concrete.ties"));
        Assert.Equal(0.1273, (double)tieLight["utilisation"]!, 4);
        Assert.Equal((double)tieLight["utilisation"]!, (double)tieHeavy["utilisation"]!, 9);
        Assert.Equal(Val(tieLight, "asy bottom"), Val(tieHeavy, "asy bottom"), 9);
    }

    [Fact]
    public void Clause_9_7_the_ties_hold_when_the_steel_times_fyk_reaches_the_tie_force_and_fail_under_it()
    {
        // §9.7, printed page 150, the guide's way to size them: "As fyk = Carga en situación accidental". The tie force is 20 kN/m
        // (9.10.2.3(3)), so the least As is 20/500 MPa = 40 mm²/m. The y bars are a Ø6, 28.27 mm², at 0.70 m: 40.39 mm²/m, As·fyk =
        // 20.20 kN/m, 20/20.196 = 0.9903 and the tie holds; at 0.75 m: 37.70 mm²/m, 18.85 kN/m and 20/18.850 = 1.0610, which fails.
        var (held, slabHeld) = Slab(5, 0.012, 0.2, 0.006, 0.70);
        var one = Checks(held, slabHeld, "concrete.ties");
        Assert.Equal(0.4039, Val(one, "asy bottom"), 4);
        Assert.Equal(0.9903, (double)one["utilisation"]!, 4);
        Assert.True((bool)one["ok"]!);
        var (thin, slabThin) = Slab(5, 0.012, 0.2, 0.006, 0.75);
        var two = Checks(thin, slabThin, "concrete.ties");
        Assert.Equal(0.3770, Val(two, "asy bottom"), 4);
        Assert.Equal(1.0610, (double)two["utilisation"]!, 4);
        Assert.False((bool)two["ok"]!);
    }

    [Fact]
    public void Clause_9_7_the_es_profile_names_CodE_A19_for_the_tie_and_a_project_that_raises_the_force_is_held_to_it()
    {
        // §9.7, printed page 150: "La definición de las armaduras de atado se desarrolla en [CodE, A19, Art. 9.10]". There the force of the
        // internal tie, 9.10.2.3(3) (BOE page 98440), is Ftie,int = 20 kN/m, the recommended value, so the "es" profile reads 20 kN/m
        // under the clause "CodE A19 9.10.2.3". A project whose own profile asks 160 kN/m (an office's rule over the code's minimum) meets
        // the Ø12/200 and Ø10/250 bars' 157.08 kN/m: 160/157.08 = 1.0186, which fails; at the code's 20 kN/m the check is 0.1273.
        var (f, slab) = Slab(5, 0.012, 0.2, 0.010, 0.25);
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es" });
        var es = Checks(f, slab, "concrete.ties");
        Assert.Equal("CodE A19 9.10.2.3", (string?)es["clause"]);
        Assert.Equal(20, Val(es, "Ftie,int"), 6);
        Assert.Equal(0.1273, (double)es["utilisation"]!, 4);

        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = NdpRuleSection.SectionKey,
            ["values"] = new JsonObject
            {
                ["profiles"] = new JsonArray(new JsonObject { ["name"] = "office", ["label"] = "Office", ["values"] = new JsonObject { ["ftieInt"] = 160 } }),
            },
        });
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "office" });
        var office = Checks(f, slab, "concrete.ties");
        Assert.Equal(160, Val(office, "Ftie,int"), 6);
        Assert.Equal(1.0186, (double)office["utilisation"]!, 4);
        Assert.False((bool)office["ok"]!);
    }

    [Fact]
    public void Clause_9_7_the_tie_check_says_which_of_the_guides_ties_it_leaves_out()
    {
        // §9.7, printed page 150 and Figure 9.7.a (page 151) list perimeter, interior, horizontal column and wall, and vertical ties. The
        // engine checks the interior ones only, and its note names what it does not (9.10.2.2, 9.10.2.4, 9.10.2.5) and the continuity
        // and anchorage of 9.10.3, so a design that passes it is not taken as one the guide's whole system of ties has passed.
        var (f, slab) = Slab(5, 0.012, 0.2, 0.010, 0.25);
        var note = (string?)Checks(f, slab, "concrete.ties")["note"];
        Assert.Contains("Not checked: the peripheral tie of 9.10.2.2", note);
        Assert.Contains("horizontal ties of edge and corner columns (9.10.2.4)", note);
        Assert.Contains("vertical ties of 9.10.2.5", note);
        Assert.Contains("continuity and anchorage at the slab's perimeter (9.10.3)", note);
    }

    [Fact(Skip = "Gap: the engine has no check of the perimeter tie (CodE A19 9.10.2.2, the guide's Figure 9.7.a, item 1); the internal tie check says it is left out.")]
    public void Clause_9_7_the_perimeter_tie_is_li_q1_and_not_under_Q2_of_70_kN()
    {
        // §9.7, printed page 150 (perimeter ties), CodE A19 9.10.2.2(2), eq. 9.15 (BOE page 98440): Ftie,per = li·q1 ≥ Q2, with li the
        // length of the end span, q1 = 10 kN/m and Q2 = 70 kN, the bar continuous within 1.2 m of the edge. The 6 × 4 m slab's end spans
        // are 6 m along x and 4 m along y: 10 · 6 = 60 kN and 10 · 4 = 40 kN, both under 70 kN, so Q2 governs and the tie is 70 kN in each
        // direction. At an 8 m end span li·q1 = 80 kN governs.
        // When the engine checks the perimeter tie and gives its force as a value, assert here: Ftie,per 70 kN for the 6 m and 4 m spans.
        Assert.Fail("The perimeter tie is not checked: remove the Skip when it is.");
    }

    [Fact(Skip = "Gap: the engine has no check of the horizontal ties of columns and walls (CodE A19 9.10.2.4, the guide's Figure 9.7.a, item 3); the internal tie check says it is left out.")]
    public void Clause_9_7_the_horizontal_tie_of_a_column_resists_20_kN_per_m_of_facade_held_to_150_kN()
    {
        // §9.7, printed page 150 (horizontal ties of columns and walls), CodE A19 9.10.2.4(2) (BOE page 98441): the tie resists
        // ftie,fac = 20 kN per metre of façade, and the force on a column is held under Ftie,col = 150 kN; a corner column is tied in
        // two directions (9.10.2.4(3)). A column taking 6 m of façade is tied for 20 · 6 = 120 kN, under 150 kN; one taking 9 m would
        // have 20 · 9 = 180 kN held to 150 kN.
        // When the engine checks the horizontal ties of the edge and corner columns and gives their force, assert here: 120 kN for 6 m of façade and 150 kN for 9 m.
        Assert.Fail("The horizontal ties of columns and walls are not checked: remove the Skip when they are.");
    }
}
