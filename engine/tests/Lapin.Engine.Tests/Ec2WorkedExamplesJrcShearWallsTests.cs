using Lapin.Analysis.Solver;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shear walls and core that brace the JRC's worked example, <i>Eurocode 2: design of concrete buildings</i> (Walraven and
/// Gmainer, EUR 26566, 2014), §3.2.2.5 "Design of shear walls", printed pages 84-86: two walls 0.25 m × 2.0 m and a C-shaped
/// core 3.6 m × 1.8 m with 0.25 m walls (Figure 3.2.37), the stiffness each gives the building, and the two checks that the
/// bracing system needs no second-order analysis, EN 1992-1-1 5.8.3.3 (eq. 3.42, the code's 5.18) and 5.8.7.3 (eqs. 3.43-3.45).
/// The pages use the recommended values (k1 = 0.31, doubled when the walls are uncracked at ULS, λcE = 1.2); Spain's Código
/// Estructural, Anejo 19, keeps k1 = 0.31 in 5.8.3.3(1) and 0.62 in 5.8.3.3(2) (BOE pp. 98342-98343), so the example holds there.
/// The engine has the section properties the pages start from, which the first two tests pin. It has neither 5.8.3.3 nor 5.8.7.3:
/// the last two tests hold the book's numbers for those clauses and are skipped until the engine has them.
/// </summary>
public class Ec2WorkedExamplesJrcShearWallsTests
{
    // Figure 3.2.37, in plan axes (x to the right, y up), metres: a shear wall is 0.25 wide and 2.0 long; the core's web is 3.6
    // long and a leg rises 1.8 at each end, every wall 0.25 thick.
    static readonly Vec2[] Wall = [new(0, 0), new(0.25, 0), new(0.25, 2.0), new(0, 2.0)];
    static readonly Vec2[] Core =
    [
        new(0, 0), new(3.6, 0), new(3.6, 1.8), new(3.35, 1.8), new(3.35, 0.25), new(0.25, 0.25), new(0.25, 1.8), new(0, 1.8),
    ];

    [Fact]
    public void Section_3_2_2_5_second_moments_of_the_JRC_shear_walls_and_core_from_their_outlines()
    {
        // Page 84: "Ix = (0,25·2,0³)/12 = 0,167 m⁴ for shear walls 1 and 2". The book's x-axis is the horizontal one through the
        // centroid, so it is the engine's Ixx (∫(y − yc)²); the core's "I = 0,497 m⁴" is its Ixx too.
        var (wallArea, wallIxx, _, _) = StructuralProblem.Footprint(Wall);
        Assert.Equal(0.5, wallArea, 9);
        Assert.Equal(0.25 * 2.0 * 2.0 * 2.0 / 12, wallIxx, 9);
        Assert.Equal(0.167, wallIxx, 3);
        var (coreArea, coreIxx, coreIyy, coreIxy) = StructuralProblem.Footprint(Core);
        Assert.Equal(0.9 + 2 * 0.25 * 1.55, coreArea, 9);
        Assert.Equal(0.497, coreIxx, 3);
        // Page 85, the X-direction: "Iy = (1,8·3,6³ − 1,55·3,10³)/12 = 3,15 m⁴" (the book prints 3,103 for 3,10³) is the core's
        // inertia about its vertical axis: the 1.8 × 3.6 box less the 1.55 × 3.10 opening the C leaves. The outline gives it as
        // 3.1504 m⁴, and the C, symmetric about that axis, has no product of inertia.
        Assert.Equal((1.8 * 3.6 * 3.6 * 3.6 - 1.55 * 3.1 * 3.1 * 3.1) / 12, coreIyy, 9);
        Assert.Equal(3.15, coreIyy, 2);
        Assert.Equal(0, coreIxy, 9);
        // Page 85: "Ic = (2·0,167 + 0,497) = 0,83 m⁴", the bracing system's total (the 30 961 kN of eq. 3.42 is worked from 0.8303).
        Assert.Equal(0.83, 2 * wallIxx + coreIxx, 2);
    }

    [Fact]
    public void Section_3_2_2_5_the_JRC_shear_wall_1_takes_20_percent_of_the_bracing_stiffness()
    {
        // Page 84: 0,167 / (2·0,167 + 0,497) = 0,20 (20 %); with the inertias the outlines give, 0.16667 / 0.83048 = 0.2007.
        var wall = StructuralProblem.Footprint(Wall).Ixx;
        var core = StructuralProblem.Footprint(Core).Ixx;
        Assert.Equal(0.20, wall / (2 * wall + core), 2);
        // The book prints no share for the core; the rest of the stiffness is its 60 %.
        Assert.Equal(0.60, core / (2 * wall + core), 2);
    }

    [Fact(Skip = "Gap: the engine has no EN 1992-1-1 5.8.3.3 check (second-order effects of a bracing system, eq. 5.18); the JRC's numbers wait for it.")]
    public void Clause_5_8_3_3_the_JRC_bracing_system_needs_no_second_order_analysis_under_30961_kN()
    {
        // Page 85: six storeys, L = 19 m above the foundation, Ecd = Ecm/λcE = 33·10⁶/1.2 kN/m², Ic = 0.83033 m⁴ (2·0.25·2.0³/12
        // + 0.497) and k1 = 2·0.31 = 0.62, because the walls are uncracked at ULS: σN = 2392.6/0.5 = 4.78 MN/m² against
        // σM = 66.59/0.1667 = 0.40 MN/m² leaves no tension. FV,Ed ≤ 0.62 · 6/(6 + 1.6) · (33·10⁶/1.2) · 0.83033/19² = 30 961 kN.
        var limit = BracingLimit(k1: 0.62, storeys: 6, height: 19, ecm: 33e6, lambdaCE: 1.2, inertia: 0.83033);
        Assert.Equal(30961, limit, 1.0);
        // The building's load, qEd = 9.75 + 0.3·2·1.5 = 10.65 kN/m² on 30 × 14.25 m, is 4553 kN a storey and 27 318 kN in all (the
        // page prints "6553" for the storey, but 27 318 is 6 · 4553): under the limit, so second-order effects may be ignored.
        Assert.True(27318 < limit);
        // The X-direction takes the core alone with the cracked k1 = 0.31 and Iy = 3.15 m⁴ (0.98), against 0.62 · 0.83 = 0.51 in
        // the Y-direction: "the condition is fulfilled in the X-direction also".
        Assert.True(BracingLimit(0.31, 6, 19, 33e6, 1.2, 3.15) > BracingLimit(0.62, 6, 19, 33e6, 1.2, 0.83));
    }

    [Fact(Skip = "Gap: the engine has no EN 1992-1-1 5.8.7.3 moment magnification of a bracing system (eq. 5.30, eqs. 3.43-3.45); the JRC's numbers wait for it.")]
    public void Clause_5_8_7_3_the_JRC_bracing_system_magnifies_its_moments_by_less_than_1_1()
    {
        // Pages 85-86: f = 1/(1 − NEd/NB) ≤ 1.1 asks NEd/NB ≤ 0.091 (eq. 3.44). With NB = π²EI/(1.12 l)², EI = (33·10⁶/1.2)·0.83,
        // NEd = 27 318 kN and l = 19 m, that is l·√(NEd/EI) = 0.66 against the 0.85 the limit allows (eq. 3.45): the uncracked
        // assumption holds and only the minimum reinforcement As,v,min is needed. The book prints the limit, not the ratio; worked
        // from its inputs, NEd/NB = 27 318 · (1.12 · 19)² / (π² · 22.825·10⁶) = 0.0549 and f = 1/(1 − 0.0549) = 1.058.
        var (ratio, f) = Magnification(ned: 27318, ecm: 33e6, lambdaCE: 1.2, inertia: 0.83, height: 19);
        Assert.Equal(0.0549, ratio, 4);
        Assert.Equal(1.058, f, 3);
    }

    // What the two skipped tests call once the engine has the clauses: eq. 5.18's limit on FV,Ed (kN), and eq. 5.30's NEd/NB and f.
    static double BracingLimit(double k1, int storeys, double height, double ecm, double lambdaCE, double inertia) =>
        throw new NotImplementedException("EN 1992-1-1 5.8.3.3 is not in the engine.");

    static (double Ratio, double F) Magnification(double ned, double ecm, double lambdaCE, double inertia, double height) =>
        throw new NotImplementedException("EN 1992-1-1 5.8.7.3 is not in the engine.");
}
