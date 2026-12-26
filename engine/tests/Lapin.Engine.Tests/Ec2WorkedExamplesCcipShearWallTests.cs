using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shear wall of the CCIP's <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041, The Concrete Centre, December
/// 2009), section 6.1 (printed pages 167-182; the book counts ten fewer than the PDF): wall A, 200 mm thick and 4.4 m long in a
/// four-storey office block, C30/37, designed by hand for its in-plane wind moment as a couple, the global imperfections, a sway
/// check, the moments out of its plane, its slenderness, the combinations of actions, the steel and the stability of its footing.
/// The book is written to the UK National Annex, so where Lapin's recommended values differ the test says which it takes.
/// <para>
/// What the engine has, and these tests run: the section properties of the lift shaft that shares the wind with the wall
/// (<see cref="StructuralProblem.Footprint"/>), 5.8.3.3's sway check, by its formula and from a model of the shaft and the wall,
/// EN 1992-1-1 5.2(5)'s global tilt (<see cref="Imperfections"/>), the combinations
/// of actions (<c>analysis.combinations</c>), and the concrete column check (<see cref="ConcreteMembers.Check"/>) of a one-metre
/// strip of the wall, which carries its slenderness (5.8.3.2), design moment (5.8.8, 6.1(4)), minimum steel (9.6.2) and the
/// resistance by strain compatibility (<see cref="ConcreteDesign.MomentResistance"/>). The strip is B = 1.0 m by H = 0.2 m, and
/// bending about its strong axis is bending out of the wall's plane, so the kN and kN·m the book gives per metre are the
/// section's own.
/// </para>
/// <para>
/// What it has not, each a test skipped with the gap named: the horizontal steel of 9.6.3, a fire rating, a cover derived from
/// the exposure, the favourable and unfavourable parts of a permanent action, the equilibrium (EQU) check of a footing and the
/// reduction of imposed loads by storeys. Not tested either, because they are the book's hand arithmetic with nothing in the
/// engine to compare: the load take-down (6.1.2-6.1.3),
/// the couple that resolves the wall's in-plane moment (6.1.4, footnote), the sub-frame moments (6.1.7) and the chart reading
/// (6.1.13).
/// </para>
/// <para>
/// Spain, as the project's rule for concrete asks. The Código Estructural's Anejo 19 keeps the book's formulas for 5.2 (BOE
/// p. 98330: θ0 = 1/200, αh = 2/√l between 2/3 and 1, αm = √(0.5 (1 + 1/m)), ei = l0/400 for a wall in a braced system) and for
/// 9.6.2 (As,v,min = 0.002 Ac, half on each face, spacing at most 400 mm and 3 t; p. 98435). It differs in 9.6.3, where the
/// horizontal steel is at least 0.0032 Ac for fyk = 500 N/mm² (0.004 Ac for 400), not the book's greater of 0.001 Ac and a quarter
/// of the vertical steel (p. 98435-98436). Its Anejo 20 reads a fire rating of 60 minutes for a wall exposed on both faces at
/// μfi = 0.7 as 140 mm thick with a 10 mm axis distance (Tabla A20.5.4, p. 98527), as the book does from EC2-1-2 Table 5.4.
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipShearWallTests
{
    // C30/37 as the book has it, with its bars' axis 43 mm from the face: 25 mm cover to the 10 mm lacers (cnom, §6.1.11, page 179)
    // + 10 mm + 16/2 for the H16 verticals = 43 mm, d2 of §6.1.13 (page 179). The recommended NDP profile: γc 1.5, γs 1.15, αcc 1.0.
    static readonly ConcreteValues C30 = new(30e6) { Cover = 0.025, Stirrup = 0.010, Bar = 0.016 };
    // The UK annex's αcc = 0.85, which the book's n = NEd/(Ac fcd) takes (§6.1.8, page 177: Acfd = 200 × 1000 × 0.85 × 30/1.5 = 3400 kN).
    static readonly ConcreteValues C30Uk = C30 with { AlphaCc = 0.85 };

    /// <summary>A metre of the wall as the engine's column: 1.0 m wide, 0.2 m thick, its effective length l0 both ways.</summary>
    static ConcreteMember Strip(double height, double l0, ConcreteValues c) => new(1.0, 0.2, height, true, c, l0, l0);

    /// <summary>The strip's forces: NEd kN compression (negative: tension) and the same out-of-plane moment kN·m at every station, so the end moments are equal.</summary>
    static ForceSet Forces(double height, double nEd, double m) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => new Section(height * i / 20, -nEd, 0, 0, 0, 0, m)).ToList(), height);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    // ── 6.1.4 and 6.1.6: the lift shaft and wall A (pages 170-171 and 174) ──

    [Fact]
    public void Section_6_1_4_second_moments_of_the_CCIP_lift_shaft_and_wall_A_from_their_outlines()
    {
        // Pages 170-171: the lift shaft is a 2.4 m square of 0.2 m walls with a 1.6 m door slot in one wall (Figure 6.4), traced
        // here as one outline, its slot on the right: the 2.4 × 2.4 box less the 2.0 × 2.0 void less the 1.6 × 0.2 slot, area
        // 1.44 m². "ILS = 2.4⁴/12 − 2.0⁴/12 − 0.2 × 1.6³/12 = 1.36 m⁴" for the N–S wind; wall A, 0.2 × 4.4 m, "0.2 × 4.4³/12 =
        // 1.41 m⁴" (it is 1.4197), and so "wall A takes 1.41/(1.41 + 1.36) = 51 %" of the wind.
        Vec2[] shaft =
        [
            new(0, 0), new(2.4, 0), new(2.4, 0.4), new(2.2, 0.4), new(2.2, 0.2), new(0.2, 0.2),
            new(0.2, 2.2), new(2.2, 2.2), new(2.2, 2.0), new(2.4, 2.0), new(2.4, 2.4), new(0, 2.4),
        ];
        Vec2[] wallA = [new(0, 0), new(0.2, 0), new(0.2, 4.4), new(0, 4.4)];
        var (area, shaftIxx, shaftIyy, _) = StructuralProblem.Footprint(shaft);
        var wallIxx = StructuralProblem.Footprint(wallA).Ixx;
        Assert.Equal(5.76 - 4.0 - 0.32, area, 9);
        Assert.Equal((Math.Pow(2.4, 4) - Math.Pow(2.0, 4)) / 12 - 0.2 * Math.Pow(1.6, 3) / 12, shaftIxx, 9);
        Assert.Equal(1.36, shaftIxx, 2);
        Assert.Equal(0.2 * Math.Pow(4.4, 3) / 12, wallIxx, 9);
        Assert.Equal(1.4197, wallIxx, 4);
        Assert.Equal(0.51, wallIxx / (wallIxx + shaftIxx), 2);
        // Page 174, the E–W stiffness: the book builds the shaft's second moment about its own vertical axis from Σ(I + A x²) − A x̄²
        // = 0.851 + 1.431 − 1.44 × 0.956² = 0.965 m⁴. Its slot's line prints "−1.683" for A x² where 0.32 × 2.3² is 1.693, which is
        // 0.010 m⁴ over the sum; with it, the centroid x̄ = 1.376/1.44 = 0.9556 m and Iyy = 0.841 + 1.431 − 1.44 × 0.9556² =
        // 0.9572 m⁴, which is what the outline gives. The sway check that uses it passes either way.
        Assert.Equal(0.9572, shaftIyy, 4);
    }

    [Fact]
    public void Clause_5_8_3_3_the_CCIP_building_needs_no_second_order_analysis_under_27200_kN()
    {
        // §6.1.6, pages 173-174: four storeys including the roof, L = 14.7 m of building above the foundation, Ecd = Ecm/γCE =
        // 33/1.2 = 27.5 GPa and k1 = 0.31 (uncracked-state doubling not taken), Ic = 0.965 m⁴ on the weak E–W axis (0.957 from the
        // outline: see the test above). FV,Ed ≤ k1 ns/(ns + 1.6) ΣEcd Ic/L² = 0.31 × 4/5.6 × 27.5·10⁶ × 0.965/14.7² = 27 200 kN
        // (27 193 worked out; 26 970 with Ic = 0.957). The building's load is FV,Ed = 13 705 × 1.35 + 1.5 × 2644 = 22 468 kN, so it
        // is under the limit by 17 to 21 % and second-order effects are not designed for. The Código Estructural keeps k1 = 0.31
        // in 5.8.3.3(1) (BOE p. 98342).
        var p = ConcreteNdp.RecommendedProfile;
        var limit = GlobalSecondOrder.Limit(p.SwayK1, storeys: 4, height: 14.7, ecd: 33e6 / p.GammaCE, inertia: 0.965);
        Assert.Equal(27193, limit, 1.0);
        Assert.True(22468 < limit);
    }

    [Fact]
    public void Clause_5_8_3_3_the_engine_takes_the_CCIP_shaft_and_wall_A_from_a_model_of_their_walls()
    {
        // The shaft and wall A of Figure 6.4 as walls on their centrelines, four storeys of 3.675 m (14.7 m in all): the shaft a
        // 2.2 m square of 0.2 m walls with the 1.6 m door slot in its east wall on every storey, wall A 4.4 m long running
        // north–south. The slot leaves two 0.3 m returns that act with the other three walls: the shaft's centreline rectangles
        // give 0.948 m⁴ along X (the outline's 0.957) and 1.354 m⁴ along Y (the book's 1.36); wall A adds 4.4 × 0.2³/12 = 0.003
        // and 0.2 × 4.4³/12 = 1.420 m⁴. A slab on the ground, at the walls' feet, is no storey of ns.
        var f = LoadCaseTests.F();
        var wallType = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Wall 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Concrete C30/37", ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Concrete C30/37", ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        AnalysisRunTests.Density(f, "Concrete C30/37", 2500);
        var storeys = new List<string> { f.Storey };
        for (var i = 1; i <= 4; i++)
            storeys.Add((string)f.Run("storey.create", new JsonObject { ["name"] = $"Level {i}", ["elevation"] = 3.675 * i, ["height"] = 3.675 })!["id"]!);
        string Wall(string storey, double x1, double y1, double x2, double y2) =>
            (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = storey, ["typeId"] = wallType, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["height"] = 3.675 })!["id"]!;
        foreach (var s in storeys.Take(4))
        {
            Wall(s, 0, 0, 2.2, 0);
            var east = Wall(s, 2.2, 0, 2.2, 2.2);
            Wall(s, 2.2, 2.2, 0, 2.2);
            Wall(s, 0, 2.2, 0, 0);
            f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = east, ["along"] = 1.1, ["width"] = 1.6, ["height"] = 2.5 });
            Wall(s, 8, -1.1, 8, 3.3);
        }
        foreach (var s in storeys)
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = s, ["typeId"] = slabType, ["points"] = AnalysisRunTests.Rect(-1, -2, 9, 4) });
        f.Run("analysis.defaultCases", []);

        var rows = f.Session.Query("analysis.checks", [])!["globalSecondOrder"]!.AsArray().Select(r => r!.AsObject()).ToDictionary(r => (string)r["direction"]!);
        double V(string direction, string name) => (double)rows[direction]["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        foreach (var (direction, inertia) in new[] { ("X", 0.948361 + 0.002933), ("Y", 1.354400 + 1.419733) })
        {
            Assert.Equal(4, V(direction, "ns"));
            Assert.Equal(14.7, V(direction, "L"), 2);
            Assert.Equal(27500 * inertia, V(direction, "ΣEcdIc"), 27500 * inertia * 0.002);
            Assert.Equal(0.31 * 4 / 5.6 * 27.5e6 * inertia / (14.7 * 14.7), V(direction, "FV,lim"), 100.0);
            Assert.True((bool)rows[direction]["ok"]!);
        }
    }

    // ── 6.1.5: global imperfections (pages 172-173) ──

    [Fact]
    public void Clause_5_2_5_the_CCIP_global_tilt_of_the_building_and_the_forces_it_gives_each_floor()
    {
        // §6.1.5, pages 172-173: θi = θ0 αh αm, θ0 = 1/200; αh = 2/√l for the building's l = 14.7 m is 0.5216, held by the
        // clause's 2/3 floor (the book's UK annex writes "0.67 ≤ 2/√14.7 ≤ 1.0 = 0.67"), and αm = √(0.5 (1 + 1/m)) for the book's
        // m = 25 elements × 4 floors = 100 is 0.7106 (the book: 0.71). θi = 0.0023688, which the book rounds up to 0.0024 by
        // taking its 0.67 and 0.71 (0.67 × 0.71/200 = 0.002379).
        Assert.Equal(2.0 / 3, Imperfections.AlphaH(14.7), 9);
        Assert.Equal(0.710634, Imperfections.AlphaM(100), 6);
        var theta = Imperfections.Phi(14.7, 100);
        Assert.Equal(0.0023688, theta, 7);
        // Hi = θi (Nb − Na) (5.4) on the floors' vertical loads of the page: the roof's 3286.4 + 252.2 kN (7.9 + 0.6 = 8.5 in the
        // book) and each of the three floors' 3615.7 + 1050.8 kN (8.7 + 2.5 = 11.2), 1.3 % under the book's for its rounded θi.
        Assert.Equal(8.38, theta * (3286.4 + 252.2), 2);
        Assert.Equal(11.05, theta * (3615.7 + 1050.8), 2);
        // The same clause in the Código Estructural (Anejo 19, 5.2(5), BOE p. 98330) has the same θ0, αh and αm.
    }

    // ── 6.1.10: combinations of actions at ground to first floor (page 178) ──

    static Fixture Project(string set, JsonObject? psi = null)
    {
        var f = LoadCaseTests.F();
        var o = new JsonObject { ["set"] = set };
        if (psi != null) o["psi"] = psi;
        f.Run("analysis.setCombinationOptions", o);
        return f;
    }

    static string Case(Fixture f, string code, string actionType, string? category = null)
    {
        var a = new JsonObject { ["name"] = code, ["code"] = code, ["actionType"] = actionType };
        if (category != null) a["category"] = category;
        return (string)f.Run("analysis.addCase", a)!["id"]!;
    }

    static void Point(Fixture f, string caseId, double kN, string direction = "down") =>
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["value"] = kN, ["caseId"] = caseId, ["direction"] = direction });

    /// <summary>The ultimate combination whose factors are exactly these; it fails listing what the project makes.</summary>
    static Dictionary<string, double> Find(Fixture f, params (string Code, double Factor)[] expected)
    {
        var all = f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().Select(c => (
            Kind: (string)c!["kind"]!,
            Factors: c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!))).ToList();
        var want = expected.ToDictionary(x => x.Code, x => x.Factor);
        var found = all.FirstOrDefault(c => c.Kind == "uls" && c.Factors.Count == want.Count
            && c.Factors.All(x => want.TryGetValue(x.Key, out var v) && Math.Abs(v - x.Value) < 1e-9));
        return found.Factors ?? throw new Xunit.Sdk.XunitException(
            $"No uls combination holds exactly {string.Join(" + ", expected.Select(x => $"{x.Factor} {x.Code}"))}. Lapin makes: "
            + string.Join("; ", all.Select(c => $"{c.Kind}: {string.Join(" + ", c.Factors.Select(x => $"{x.Value} {x.Key}"))}")));
    }

    /// <summary>A design axial force (kN/m): each factor on the book's effect of the action.</summary>
    static double N(Dictionary<string, double> factors, Dictionary<string, double> effects) =>
        factors.Sum(x => x.Value * effects[x.Key]);

    /// <summary>
    /// The book's effects on the wall's axial force (kN/m, §6.1.9, page 177): the permanent load 214.6 with the imperfections' 50.1
    /// (a permanent action by its footnote), the office floors' imposed 35.7 and the wind couple's 502.9, as three cases.
    /// </summary>
    static (Fixture F, Dictionary<string, double> Effects) Wall(string set, JsonObject? psi = null)
    {
        var f = Project(set, psi);
        var effects = new Dictionary<string, double> { ["G"] = 214.6 + 50.1, ["Q-B"] = 35.7, ["W"] = 502.9 };
        Point(f, Case(f, "G", "PERMANENT_G"), effects["G"]);
        Point(f, Case(f, "Q-B", "VARIABLE_Q", "B"), effects["Q-B"]);
        Point(f, Case(f, "W", "VARIABLE_Q", "wind"), effects["W"]);
        return (f, effects);
    }

    [Fact]
    public void Section_6_1_10_the_CCIP_wall_combinations_with_wind_leading_and_with_the_imposed_load_leading()
    {
        // Page 178, expression 6.10 with the UK annex's ψ0 (offices 0.7, wind 0.5; EN 1990's recommended wind is 0.6, which the
        // project gives as its own): (a) maximum axial load, the wind leading: 1.35 (214.6 + 50.1) + 1.5 × 502.9 + 1.5 × 0.7 × 35.7
        // = 357.3 + 754.4 + 37.5 = 1149.2 kN/m; (c) the imposed load leading: 1.35 (214.6 + 50.1) + 1.5 × 35.7 + 1.5 × 0.5 × 502.9
        // = 357.3 + 53.6 + 377.2 = 788.1 kN/m. (The book's "d) design load cases" carries the first as 1149.4: a slip for 1149.2.)
        var uk = new JsonObject { ["wind"] = new JsonObject { ["0"] = 0.5, ["1"] = 0.2, ["2"] = 0 } };
        var (f, effects) = Wall("en", uk);
        Assert.Equal(1149.2, N(Find(f, ("G", 1.35), ("W", 1.5), ("Q-B", 1.05)), effects), 1);
        Assert.Equal(788.1, N(Find(f, ("G", 1.35), ("Q-B", 1.5), ("W", 0.75)), effects), 1);
    }

    [Fact]
    public void Section_6_1_10_Spain_takes_the_wind_accompanying_the_imposed_load_at_0_9()
    {
        // The Código Estructural's application guide, Tabla 1.6.3.a (p. 12), as the CCIP loading class holds: wind ψ0 0.6 (the book's
        // UK value is 0.5), offices 0.7. The wind-led combination is the book's 1149.2 unchanged; the imposed-led one carries the
        // wind at 1.5 × 0.6 = 0.9 instead of 0.75: 1.35 × 264.7 + 1.5 × 35.7 + 0.9 × 502.9 = 357.3 + 53.6 + 452.6 = 863.5 kN/m.
        var (f, effects) = Wall("es");
        Assert.Equal(1149.2, N(Find(f, ("G", 1.35), ("W", 1.5), ("Q-B", 1.05)), effects), 1);
        Assert.Equal(863.5, N(Find(f, ("G", 1.35), ("Q-B", 1.5), ("W", 0.9)), effects), 1);
    }

    [Fact(Skip = "Gap: a combination takes its permanent actions at one factor. The book's (b), page 178, takes the permanent load at γG,inf 1.0 because it holds the wall down, and the imperfections' 50.1 kN/m at γG,sup 1.35 because it adds to the wind's tension: 1.0 × 214.6 − 1.35 × 50.1 − 1.5 × 502.9 = −607.4 kN/m. Lapin splits no permanent action into a favourable and an unfavourable part (the same gap as the CCIP loading class's Figures 2.14 and 2.22-2.24; the Código Estructural, Anejo 18, 6.4.3.1(4), p. 98252, asks for it).")]
    public void Section_6_1_10_the_CCIP_minimum_axial_load_takes_the_permanent_load_at_1_0_and_the_imperfections_at_1_35()
    {
        var f = Project("en");
        Point(f, Case(f, "Gk", "PERMANENT_G"), 214.6);
        Point(f, Case(f, "GkH", "PERMANENT_G"), 50.1, "up");
        Point(f, Case(f, "W", "VARIABLE_Q", "wind"), 502.9, "up");
        var factors = Find(f, ("Gk", 1.0), ("GkH", 1.35), ("W", 1.5));
        Assert.Equal(-607.4, N(factors, new() { ["Gk"] = 214.6, ["GkH"] = -50.1, ["W"] = -502.9 }), 1);
    }

    // ── 6.1.8: slenderness of the wall (page 177) ──

    [Fact]
    public void Clause_5_8_3_2_the_CCIP_wall_is_slender_under_Lapins_C_where_the_book_has_it_stocky()
    {
        // §6.1.8, page 177: the ground-floor wall's clear height is 3300 − 200 = 3100 mm and the book's Table C16 gives l0 = 0.75 ×
        // 3100 = 2325 mm; λ = 3.46 l0/h = 3.46 × 2325/200 = 40.2 (the engine's l0/i, i = h/√12, reads 40.27). The book's λlim =
        // 20 A B C/√n with A = 0.7, B = 1.1, C = 1.7 − rm = 1.7 + 0.25 = 1.95 (rm = M01/M02 "say −0.25") and n = NEd/(Ac fcd) =
        // 1158.6/3400 = 0.34 (αcc 0.85) is 51.5, so the wall "is not slender and so no secondary moments".
        Assert.Equal(51.5, 20 * 0.7 * 1.1 * 1.95 / Math.Sqrt(0.34), 1);
        // Lapin keeps C at its smallest, 0.7 (equal end moments, the safe side, as for the CCIP column of §5.3.9): its
        // λlim = 20 × 0.7 × 1.1 × 0.7/√n = 10.78/√0.28965 = 20.03 on αcc 1.0 (n = 1158.6/(1.0 × 0.2 × 20 000 kN/m²)), and 18.47 on the book's
        // αcc 0.85. 40.27 is over both, so the wall is slender and Lapin adds the nominal-curvature moment the book does not.
        var forces = Forces(3.3, 1158.6, 28.4);
        var (checks, need) = ConcreteMembers.Check(Strip(3.3, 2.325, C30), [forces]);
        var wall = Get(checks, "concrete.column");
        Assert.Equal(1158.6, V(wall, "NEd"), 6);
        Assert.Equal(40.2702, V(wall, "λ (strong)"), 4);
        Assert.Equal(20.0300, V(wall, "λlim"), 4);
        Assert.Contains("Slender", wall.Note);
        Assert.Equal(18.4668, V(Get(ConcreteMembers.Check(Strip(3.3, 2.325, C30Uk), [forces]).Checks, "concrete.column"), "λlim"), 4);
        // The second-order moment is M2 = NEd × (1/r) l0²/10 with 1/r = Kr εyd/(0.45 d), d = 200 − 43 = 157 mm, εyd = 434.8/200 000
        // and Kr = 1 (n 0.29 against ν = 1 + ω = 1.043): 1158.6 × 0.030769 × 2.325²/10 = 19.27 kN·m/m, 55 % of the 35.13 first-order
        // design moment M + ei NEd = 28.4 + 1158.6 × 2325/400/1000, so Lapin's design moment is 54.41 where the book's is 35.1.
        Assert.Equal(19.27, V(wall, "M2 (strong)"), 2);
        Assert.Equal(54.41, V(wall, "My,Ed (strong)"), 2);
        // The steel is 0.002 Ac = 400 mm²/m all the same (§6.1.13's minimum, 9.6.2(1)): the resistance at that steel and this axial
        // load is well over the larger moment.
        Assert.Equal(4.0, V(wall, "As required"), 6);
        Assert.Equal(400.0, need.Total * 1e6, 6);
    }

    // ── 6.1.10 and 6.1.16: design moment MEd = M + ei NEd, not below e0 NEd (pages 178, 181) ──

    [Fact]
    public void Clause_5_8_8_2_and_6_1_4_the_CCIP_wall_design_moment_is_the_first_order_moment_plus_the_imperfection_not_below_the_minimum_eccentricity()
    {
        // §6.1.10 (a), page 178: M = 28.4 kN·m/m, ei = l0/400 = 2325/400 = 5.8 mm, e0 = h/30 ≥ 20 mm = 20 mm, NEd = 1149.2:
        // MEd = 28.4 + 0.0058 × 1149.2 = 35.1 against e0 NEd = 23.0, so 35.1. (c): M = 31.6 and NEd = 788.1: 31.6 + 4.6 = 36.2.
        // Lapin's design moment for this wall is slender (see the test above) and adds M2 to it; the first-order part, MEd − M2, is
        // what the book works: 28.4 + 1149.2 × 0.0058125 = 35.08 and 31.6 + 788.1 × 0.0058125 = 36.18.
        foreach (var (n, m, book, lapin) in new[] { (1149.2, 28.4, 35.1, 35.08), (788.1, 31.6, 36.2, 36.18) })
        {
            var wall = Get(ConcreteMembers.Check(Strip(3.3, 2.325, C30), [Forces(3.3, n, m)]).Checks, "concrete.column");
            Assert.Equal(book, V(wall, "My,Ed (strong)") - V(wall, "M2 (strong)"), 1);
            Assert.Equal(lapin, V(wall, "My,Ed (strong)") - V(wall, "M2 (strong)"), 2);
        }
        // §6.1.16, page 181, the top of the foundation: NEd = 1261.0 kN/m and no moment, so "MEd = nominal = e0 NEd = 0.02 × 1261.0
        // = 25.2": the 20 mm governs (h/30 is 6.7 mm). A piece of wall this short is not slender (here the 0.9 m depth of the base of
        // §6.1.18, l0 = 0.9: λ = 15.6 under λlim = 19.2), so the design moment has no M2 and is the nominal one, over ei NEd = 2.8.
        var foot = Get(ConcreteMembers.Check(Strip(0.9, 0.9, C30), [Forces(0.9, 1261.0, 0)]).Checks, "concrete.column");
        Assert.Equal(0, V(foot, "M2 (strong)"));
        Assert.Equal(25.22, V(foot, "My,Ed (strong)"), 2);
    }

    // ── 6.1.13: the steel (pages 179-180) ──

    [Fact]
    public void Clause_9_6_2_the_CCIP_wall_in_compression_needs_only_the_minimum_steel()
    {
        // §6.1.13, page 179: for NEd = 1149.4 kN/m and MEd = 36.2 kN·m/m the chart (C5d-C5e at d2/h = 0.215) reads
        // As fyk/(b h fck) = 0, so "minimum area of reinforcement required = 0.002 Ac = 400 mm²/m, 200 mm²/m each face" (9.6.2(1),
        // the same 0.002 Ac in the Código Estructural, p. 98435), "max. 400 mm cc, min. 12 mm diameter: try T12 @ 400".
        // The section carries the moment with no steel at all. Lapin integrates the parabola–rectangle diagram of 3.1.7 (Figure
        // 3.3, εc2 2.0 ‰, εcu2 3.5 ‰, n 2) at αcc 1.0: at NEd = 1149.4 the compressed zone is 71.0 mm deep and MRd = 81.00 kN·m/m,
        // 2.2 times 36.2. (The rectangular block of 3.1.7(3), 57.5 mm deep, would give NEd (h − a)/2 = 81.91.)
        Assert.Equal(81.00, ConcreteDesign.MomentResistance(1149.4, 1.0, 0.2, C30.Edge, 0, C30)!.Value, 2);
        // With the 400 mm²/m, 200 on each face, it is 90.35 (the compressed bars take fcd off the concrete they displace): the steel
        // adds 11.5 %.
        Assert.Equal(90.35, ConcreteDesign.MomentResistance(1149.4, 1.0, 0.2, C30.Edge, 0.0004, C30)!.Value, 2);
        // The column check, with the first-order 31.6 that goes with 36.2 and the load case's 1149.4: it designs the wall's strip
        // with 400 mm²/m = its 0.002 Ac, and reports that as its As,min too.
        var wall = ConcreteMembers.Check(Strip(3.3, 2.325, C30), [Forces(3.3, 1149.4, 31.6)]);
        Assert.Equal(400.0, wall.Need.Total * 1e6, 6);
        Assert.Equal(4.0, V(Get(wall.Checks, "concrete.column"), "As,min"), 6);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_wall_in_tension_with_an_out_of_plane_moment_by_strain_compatibility()
    {
        // §6.1.13, pages 179-180: NEd = −607.4 kN/m (tension) with MEd = 36.2 kN·m/m, d = 157 mm and d2 = 43 mm (Lapin's Edge
        // 0.043). "Working from first principles ... ignoring the contribution from concrete in tension": As = NEd/σst1 + MEd/
        // ((d − d2) σst1) with σst1 = 500/1.15 = 434.8 = 607.4/434.8 + 36.2/(0.114 × 434.8) = 1397 + 730 = 2127 mm², σst2 = 136 MPa,
        // "all concrete is in tension ... may be ignored"; "use 6 no. H16 @ 200 both sides (2412 mm²)".
        Assert.Equal(0.043, C30.Edge, 9);
        // The two layers 114 mm apart carry the moment about the mid-depth on 57 mm arms, M = (T1 − T2) × 57 mm: with the
        // book's 2127 mm² and σst of 434.8 and 136 MPa that is 18.1 kN·m/m, half of 36.2, because the book's expression takes
        // the whole 114 mm as the arm. Its eccentricity is e = M/N = 36.2/607.4 = 59.6 mm, outside the layers' 57 mm, too, so
        // the section is not wholly in tension: the concrete's compression zone carries part of the moment.
        // Lapin takes it into account: strain compatibility on the parabola–rectangle diagram of 3.1.7, both layers elastic–plastic.
        // The smallest symmetric steel that resists −607.4 with 36.2 is 2326 mm², 9 % over the book's, with the neutral axis 24.9 mm
        // from the compressed face and both layers in tension and yielding.
        Assert.Equal(36.20, ConcreteDesign.MomentResistance(-607.4, 1.0, 0.2, C30.Edge, 2326e-6, C30)!.Value, 2);
        Assert.Equal(29.15, ConcreteDesign.MomentResistance(-607.4, 1.0, 0.2, C30.Edge, 2127e-6, C30)!.Value, 2);
        // The steel the book provides, 2412 mm², does carry it: 38.94 kN·m/m, utilisation 0.93.
        Assert.Equal(38.94, ConcreteDesign.MomentResistance(-607.4, 1.0, 0.2, C30.Edge, 2412e-6, C30)!.Value, 2);
        // The column check takes the bars in steps of 0.1 % Ac = 200 mm²: the first that resists is 2400 mm². It takes the
        // out-of-plane moment as it is given, with no ei NEd and no e0 NEd on a member in tension (the book adds ei NEd = 3.5 to its
        // minimum-axial case, page 178, and e0 NEd = 13.2 to the foundation's, page 181).
        var wall = ConcreteMembers.Check(Strip(3.3, 2.325, C30), [Forces(3.3, -607.4, 36.2)]);
        var column = Get(wall.Checks, "concrete.column");
        Assert.Equal(-607.4, V(column, "NEd"), 6);
        Assert.Equal(36.2, V(column, "My,Ed (strong)"), 6);
        Assert.Equal(2400.0, wall.Need.Total * 1e6, 6);
        // §6.1.15, page 181, the top of the foundation: NEd = −660.7 kN/m and the nominal MEd = 0.02 × 660.7 = 13.2 kN·m/m; the
        // book's 660.7/434.8 + 13.2/(0.114 × 434.8) = 1520 + 266 = 1786 mm², "not critical" against the 2412 it provides. Strain
        // compatibility needs 1834 mm² (steps of 200: 2000), the book's 1786 resists 11.24 kN·m/m, and 2412 resists 34.93, so it
        // is not critical in Lapin either.
        Assert.Equal(13.20, ConcreteDesign.MomentResistance(-660.7, 1.0, 0.2, C30.Edge, 1834.27e-6, C30)!.Value, 2);
        Assert.Equal(11.24, ConcreteDesign.MomentResistance(-660.7, 1.0, 0.2, C30.Edge, 1786e-6, C30)!.Value, 2);
        Assert.Equal(34.93, ConcreteDesign.MomentResistance(-660.7, 1.0, 0.2, C30.Edge, 2412e-6, C30)!.Value, 2);
        Assert.Equal(2000.0, ConcreteMembers.Check(Strip(3.3, 2.325, C30), [Forces(3.3, -660.7, 13.2)]).Need.Total * 1e6, 6);
    }

    // ── What the engine does not check ──

    [Fact(Skip = "Gap: the engine has no strip check of a wall's horizontal steel (EN 1992-1-1 9.6.3) or of its links (9.6.4); only the shell wall's reinforcement takes a minimum inside analysis.reinforcement, a quarter of the vertical one and not under 0.0005 t a face, which is not Spain's number.")]
    public void Clause_9_6_3_the_CCIP_wall_horizontal_steel_and_no_links()
    {
        // §6.1.14, page 180: As,h,min = the greater of 0.001 Ac = 200 mm² and 25 % of the vertical steel, 0.25 × 2036 = 509 mm²/m,
        // so 254 mm²/m each side at no more than 400 mm: H10 @ 300 both sides (262 mm²/m each side). "Links not required" (9.6.4(1)):
        // the vertical steel, 2412 mm²/m, is 1.2 % Ac, under the 2 % (4000 mm²/m) above which links are asked.
        // The Código Estructural's 9.6.3 (BOE pp. 98435-98436) asks 0.0032 Ac for fyk 500 = 640 mm²/m, 320 mm²/m each face, over
        // the book's H10 @ 300 (262): reducible to 0.002 Ac = 400 mm²/m (200 each face, which H10 @ 300 meets) where the wall's shaft
        // is over 2.5 m high and that height is not under half the wall's; and its 9.6.4(1) asks links over 0.02 Ac = 4000 mm²/m.
        Assert.Fail("Gap: no 9.6.3 or 9.6.4 check of a wall strip.");
    }

    [Fact(Skip = "Gap: the engine has no fire-resistance check: nothing rates a concrete member R or REI or reads EN 1992-1-2's Table 5.4 or the Código Estructural's Tabla A20.5.4, the same gap the Spanish guide's class holds. Only ConcreteValues.Edge, the axis distance, exists.")]
    public void Section_6_1_12_the_CCIP_wall_needs_140_mm_and_10_mm_axis_distance_for_one_hour()
    {
        // Page 179: one hour with fire on both sides, μfi = 0.7 "as a worst case": EC2-1-2 Table 5.4's minimum thickness 140 mm
        // and axis distance 10 mm. The wall's 200 mm and its 43 mm axis distance (Edge) pass, "not critical". The Código
        // Estructural's Tabla A20.5.4, REI 60, μfi = 0.7, both faces: 140/10 (BOE p. 98527), the same.
        Assert.Fail("Gap: no fire-resistance check.");
    }

    [Fact]
    public void Section_6_1_11_the_CCIP_wall_cover_above_and_below_ground()
    {
        // Pages 179 and 181: cnom = cmin + Δcdev, Δcdev = 10 mm. Above ground, XC1: cmin,b = the 20 mm vertical or 10 mm lacer bar,
        // cmin,dur = 15 mm (BS 8500-1 for the UK annex, given as the project's cmin,dur), so cnom = 25 mm to the lacers, the outer
        // bars, and 35 mm to the verticals inside them. Below ground, AC1 ground: cmin,dur = 25 mm, cnom = 35 mm to the lacers
        // and 45 mm to the verticals (the 50 mm of the foundation's locally thicker 250 mm wall is a choice, not a derivation).
        var ndp = ConcreteNdp.RecommendedProfile;
        var above = CoverDesign.Nominal(bar: 0.010, link: 0, durability: 0.015, deviation: 0.010, aggregate: 0, ndp);
        Assert.Equal(0.015, above.Min, 9);
        Assert.Equal(0.025, above.Specified, 9);
        // The 20 mm verticals lie one lacer inside: 25 + 10 = 35 mm clears their own bond cover of 20 mm.
        Assert.Equal(0.020, CoverDesign.Bond(0.020, 0, 0, ndp), 9);
        Assert.True(above.Specified + 0.010 >= CoverDesign.Bond(0.020, 0, 0, ndp));
        var below = CoverDesign.Nominal(bar: 0.010, link: 0, durability: 0.025, deviation: 0.010, aggregate: 0, ndp);
        Assert.Equal(0.025, below.Min, 9);
        Assert.Equal(0.035, below.Specified, 9);
        Assert.Equal(0.045, below.Specified + 0.010, 9);
        // EN 1992-1-1's own Table 4.4N for the wall's C30/37 in XC1 is 10 mm (S4 less one class for fck ≥ 30, S3), under the UK annex's 15 mm.
        var s = CoverDesign.StructuralClass("XC1", 30, 50, slabGeometry: false, specialQuality: false)!.Value;
        Assert.Equal(3, s);
        Assert.Equal(0.010, CoverDesign.Durability(s, "XC1")!.Value, 9);
    }

    [Fact(Skip = "Gap: the engine has no equilibrium (EQU) combination (the CCIP loading class holds it too) and no overturning check of a footing. The Código Técnico's DB SE equilibrium factors are not in the PDFs at hand, so no Spanish value is pinned.")]
    public void Section_6_1_18_the_CCIP_footing_of_the_wall_is_stable_against_overturning_with_a_1_05_m_outstand()
    {
        // Page 182: a base 5.0 m long, 1.2 m wide and 0.9 m deep, 0.3 m beyond the wall's ends. Overturning moments about the toe:
        // wind 17.2 × 14.1 × (14.1/2 + 1.5) = 2073.5 kN·m and imperfections 0.51 × [8.5 × 14.7 + 11.2 × 25.8] = 211 kN·m; restoring
        // (1021.0 + 5.0 × 1.2 × 0.9 × 25) × (0.3 + 2.2) = 2890 kN·m. EC0 Table A1.2(A): overturning 1.5 × 2073.5 + 1.1 × 211.0 =
        // 3342.4 kN·m against restoring 0.9 × 2890 = 2601, "no good" (the book prints ">1818.4" for the overturning, a stray value).
        // With a 1.05 m outstand, restoring 2890 × (1.05 + 2.2)/(0.3 + 2.2) = 3757 and × 0.9 = 3381.3 ≥ 3342.4: "OK".
        Assert.Fail("Gap: no EQU check.");
    }

    [Fact(Skip = "Gap: the engine takes no reduction of imposed loads by the number of storeys (EN 1991-1-1 6.3.1.2(11)). The Código Técnico's DB SE-AE is not in the PDFs at hand, so no Spanish rule is pinned.")]
    public void Section_6_1_3_the_CCIP_imposed_load_is_reduced_to_0_8_for_three_storeys()
    {
        // Page 169: αn = 1.1 − n/10 with n = 3 storeys qualifying (offices, categories A-D; not storage, traffic or roofs) = 0.8, so
        // Qk = 0.8 × 196.1 = 156.9 kN for the wall, 35.7 kN/m on 4.4 m, which the combinations above use.
        Assert.Fail("Gap: no imposed-load reduction by storeys.");
    }
}
