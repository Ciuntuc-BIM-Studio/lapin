using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// The strut-and-tie model in Spain's guide to its Código Estructural, <i>Guía de aplicación del Código Estructural a la
/// edificación — Hormigón Armado</i> (March 2025, revised October 2025), §6.4, printed pages 98-101 (GitHub #120): the strength
/// of a strut (6.4.1, eqs. 6.57-6.58), of a tie and of the transverse tie a spreading strut needs (6.4.2, eqs. 6.59-6.60,
/// Figure 6.4.2.a) and of a node (6.4.3, eqs. 6.61-6.64). The guide works no element end to end, so these are not a book's
/// answers but its rules, each worked out by hand at the printed page it names. Its equations are those of Anejo 19 of the
/// Código Estructural (BOE-A-2021-13681, §6.5, BOE pages 98380-98384, eqs. 6.55-6.62 there, k1 = 1.0, k2 = 0.85, k3 = 0.75, k4 =
/// 3.00), read against it for the coefficients.
/// <para>
/// What exists and what does not. The engine has no strut-and-tie check: it does not take a model of struts, ties and nodes,
/// does not find the force of a tie, does not check a node and has no transverse tie of a bottle-shaped strut. The values these
/// clauses read from the material are there, and those tests run: fcd (eq. 3.1), the strut's 0.6 (1 − fck/250), which the engine
/// keeps as <see cref="ConcreteDesign.Nu1"/> for the shear strut (ν1 of 6.2.3 and the guide's eq. 6.58 are the same expression), and fyd. The others are skipped with that gap named, to be re-pointed at the check when it exists; they
/// call the stubs at the end of this class, which say what each takes.
/// </para>
/// <para>
/// Where the guide and Anejo 19 differ. The guide leaves out Anejo 19 §6.5.4(5), which lets the node values of 6.5.4(4) go up by 10
/// % when triaxial compression is assured, the angles between struts and ties are at least 55°, the bearing is uniform and
/// confined by transverse steel, the steel is in several layers or the node is held by the bearing or by friction (BOE page
/// 98384); and its eq. 6.64 puts the triaxial limit as 3 (1 − fck/250) fcd, Anejo 19's σRd,max ≤ k4 ν' fcd with k4 = 3.00. Nothing
/// here uses the 10 %: the guide does not give it.
/// </para>
/// <para>
/// Cross-references. Clause 6.4.2 sends the strength of the steel to "el apartado 3.2.2" (page 99), which is the guide's section
/// on welded wires; the bars and their fyk are in 3.2.1, Table 3.2.1.a (page 38), which is what the tie test reads. The tie's
/// lower design stress for crack control (7.1.3, page 99) has no number in this block and is left to the crack-control tests.
/// </para>
/// </summary>
public class Ec2SpainGuideStrutAndTieTests
{
    const string Gap = "Gap: the engine has no strut-and-tie check: it takes no model of struts, ties and nodes, finds no tie force, has no "
        + "transverse tie of a spreading strut (eqs. 6.59-6.60), no node strength (eqs. 6.61-6.64) and no confined concrete (eq. 3.9). "
        + "Only fcd, ν1 and fyd, the values those clauses read, exist.";

    static readonly ConcreteValues C25 = new(25e6);
    static readonly ConcreteValues C30 = new(30e6);
    static readonly ConcreteValues C50 = new(50e6);

    /// <summary>The engine keeps stress in kN/m²; 1000 kN/m² is 1 N/mm², the MPa these pages print.</summary>
    static double Mpa(double kNPerM2) => kNPerM2 / 1000;

    [Fact]
    public void Clause_6_4_1_a_strut_with_no_transverse_tension_takes_fcd_eq_6_57()
    {
        // §6.4.1, printed page 99, eq. (6.57): σRd,max = fcd for a strut with transverse compression or none, with fcd = αcc fck/γc
        // (eq. 3.1, §3.1.6, page 29), αcc = 1.0 in ordinary building work and γc = 1.5 in a persistent or transient situation
        // (Table 1.7.1.a, page 14): HA-25 → 25/1.5 = 16.667 N/mm², HA-30 → 20.0, HA-50 → 33.333.
        Assert.Equal(16.6667, Mpa(C25.Fcd), 4);
        Assert.Equal(20.0, Mpa(C30.Fcd), 9);
        Assert.Equal(33.3333, Mpa(C50.Fcd), 4);
        // §3.1.6, page 29, eq. (3.2): where the permanent load is over 80 % of the total the guide recommends 0.85 fck/γc, and the
        // strut's fcd goes down with it: 0.85 × 25/1.5 = 14.167 N/mm².
        Assert.Equal(14.1667, Mpa(new ConcreteValues(25e6, AlphaCc: 0.85).Fcd), 4);
    }

    [Fact]
    public void Clause_6_4_1_a_strut_in_a_cracked_zone_takes_0_6_of_1_minus_fck_over_250_times_fcd_eq_6_58()
    {
        // §6.4.1, printed page 99, eq. (6.58): σRd,max = 0.6 (1 − fck/250) fcd for a strut in a cracked zone, with fck in N/mm². The
        // guide prints the span: "varía entre 0,54 fcd para hormigón HA-25 y 0,48 fcd para hormigón HA-50". That is the engine's ν1
        // of the shear strut (ConcreteDesign.Nu1, §6.2.3, which the strut test of Ec2SpainGuideTests also reads):
        // 0.6 × (1 − 25/250) = 0.54, 0.6 × (1 − 30/250) = 0.528, 0.6 × (1 − 50/250) = 0.48.
        Assert.Equal(0.54, ConcreteDesign.Nu1(C25), 9);
        Assert.Equal(0.528, ConcreteDesign.Nu1(C30), 9);
        Assert.Equal(0.48, ConcreteDesign.Nu1(C50), 9);
        // The stresses: 0.54 × 16.667 = 9.0 N/mm² (HA-25), 0.528 × 20.0 = 10.56 (HA-30), 0.48 × 33.333 = 16.0 (HA-50), each under
        // its fcd (the strut cracked across by the transverse tension carries 54 % and 48 % of what an uncracked one does).
        Assert.Equal(9.0, Mpa(ConcreteDesign.Nu1(C25) * C25.Fcd), 6);
        Assert.Equal(10.56, Mpa(ConcreteDesign.Nu1(C30) * C30.Fcd), 6);
        Assert.Equal(16.0, Mpa(ConcreteDesign.Nu1(C50) * C50.Fcd), 6);
        // With αcc = 0.85 (eq. 3.2) the HA-25 strut is 0.54 × 14.167 = 7.65 N/mm².
        Assert.Equal(7.65, Mpa(ConcreteDesign.Nu1(C25) * new ConcreteValues(25e6, AlphaCc: 0.85).Fcd), 6);
    }

    [Fact]
    public void Clause_6_4_2_a_tie_takes_the_design_strength_of_its_steel_fyd()
    {
        // §6.4.2, printed page 99: the strength of a tie is that of the steel ("Se suele tomar como resistencia del tirante fyd"),
        // unless cracking is to be controlled, when a lower stress is recommended (7.1.3, left to the crack-control tests).
        // fyd = fyk/γs with γs = 1.15 (Table 1.7.1.a, page 14) and fyk 500 or 400 N/mm² for B 500 S or B 400 S (Table 3.2.1.a,
        // page 38): 500/1.15 = 434.78 N/mm², 400/1.15 = 347.83.
        Assert.Equal(434.7826, Mpa(C25.Fyd), 4);
        Assert.Equal(347.8261, Mpa(new ConcreteValues(25e6, Fyk: 400e6).Fyd), 4);
        // A tie of four ϕ20 bars of B 500 S: As = 4 π 10² = 1256.6 mm², so TRd = As fyd = 1256.64 × 434.78 = 546.36 kN.
        var area = 4 * Math.PI * 0.010 * 0.010;
        Assert.Equal(1256.637e-6, area, 9);
        Assert.Equal(546.364, area * C25.Fyd, 3);
        // Table 1.7.1.a's accidental situation takes γs = 1.0, a value the project gives: fyd = 500 N/mm² then.
        Assert.Equal(500.0, Mpa(new ConcreteValues(25e6, GammaS: 1.0).Fyd), 9);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_4_2_eq_6_59_the_transverse_tie_of_a_strut_in_a_partial_discontinuity_zone()
    {
        // §6.4.2, printed pages 99-100, eq. (6.59) and Figure 6.4.2.a (left): where the member's width b is at most half its
        // length H there is a B region between the two D regions, h = b, and the transverse tie is T = (b − a)/(4 b) F, a the
        // strut's width at the node and F its force. A 400 mm wide wall 1200 mm long (b = 400 ≤ 0.5 H = 600) under a 100 mm
        // bearing carrying F = 800 kN: T = (400 − 100)/(4 × 400) × 800 = 0.1875 × 800 = 150.0 kN, to be taken by As = 150.0 ×
        // 10³/434.78 = 345.0 mm² of transverse steel (fyd, above), spread over h = b = 400 mm. The width over which the
        // compression spreads is b_ef = b = 400 mm.
        Assert.Equal(150.0, TransverseTie(b: 400, a: 100, length: 1200, f: 800), 6);
        Assert.Equal(345.0, TransverseTie(b: 400, a: 100, length: 1200, f: 800) * 1000 / (C25.Fyd / 1000), 6);
        Assert.Equal(400.0, StressFieldWidth(b: 400, length: 1200, a: 100), 6);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_4_2_eq_6_60_the_transverse_tie_of_a_strut_in_a_total_discontinuity_zone()
    {
        // §6.4.2, printed pages 99-100, eq. (6.60) and Figure 6.4.2.a (right): where b > 0.5 H the D regions meet, the bending zone
        // is h = H/2 long, and T = (1/4)(1 − 0.7 a/h) F, the stress field being b_ef = 0.5 H + 0.65 a wide with a < h. A 1000 mm wide
        // wall 1200 mm long (b = 1000 > 600) under a 200 mm bearing, F = 800 kN: h = 600 mm, a/h = 0.3333 and T = 0.25 × (1 − 0.7 ×
        // 0.3333) × 800 = 0.25 × 0.76667 × 800 = 153.33 kN, As = 153.33 × 10³/434.78 = 352.67 mm²; b_ef = 600 + 0.65 × 200 =
        // 730 mm, inside the 1000 mm of b.
        Assert.Equal(153.3333, TransverseTie(b: 1000, a: 200, length: 1200, f: 800), 4);
        Assert.Equal(352.6667, TransverseTie(b: 1000, a: 200, length: 1200, f: 800) * 1000 / (C25.Fyd / 1000), 4);
        Assert.Equal(730.0, StressFieldWidth(b: 1000, length: 1200, a: 200), 6);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_4_2_a_width_of_exactly_half_the_length_is_still_a_partial_discontinuity()
    {
        // §6.4.2, printed page 99: eq. 6.59 is for "b ⩽ 0,5H", eq. 6.60 for "b > 0,5H", so b = 0.5 H takes 6.59. A 600 mm wide wall
        // 1200 mm long under a 150 mm bearing, F = 500 kN: 6.59 gives (600 − 150)/(4 × 600) × 500 = 93.75 kN; at 601 mm the wall
        // is a total discontinuity and 6.60 gives 0.25 × (1 − 0.7 × 150/600) × 500 = 103.125 kN. The two formulas do not meet at
        // the limit, a step of 9.4 kN that the guide has and the check keeps: nothing smooths it.
        Assert.Equal(93.75, TransverseTie(b: 600, a: 150, length: 1200, f: 500), 6);
        Assert.Equal(103.125, TransverseTie(b: 601, a: 150, length: 1200, f: 500), 6);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_4_3_eqs_6_61_to_6_63_the_stress_a_node_takes_by_the_ties_anchored_in_it()
    {
        // §6.4.3, printed pages 100-101: the compression at a node's edges is limited to (1 − fck/250) fcd where no tie is anchored
        // in it (6.61), 0.85 of that with ties in one direction (6.62) and 0.75 of it with ties in more than one (6.63), k1, k2 and
        // k3 of Anejo 19. HA-25: ν' = 0.9, so 0.9 × 16.667 = 15.0 N/mm², 12.75 and 11.25. HA-50: ν' = 0.8 and fcd = 33.333, so
        // 26.667, 22.667 and 20.0.
        Assert.Equal(15.0, NodeLimit(Node.Compression, C25), 6);
        Assert.Equal(12.75, NodeLimit(Node.TieOneDirection, C25), 6);
        Assert.Equal(11.25, NodeLimit(Node.TiesSeveralDirections, C25), 6);
        Assert.Equal(26.6667, NodeLimit(Node.Compression, C50), 4);
        Assert.Equal(22.6667, NodeLimit(Node.TieOneDirection, C50), 4);
        Assert.Equal(20.0, NodeLimit(Node.TiesSeveralDirections, C50), 6);
        // A 250 × 250 mm bearing under 750 kN stresses the node with 750 × 10³/(250 × 250) = 12.0 N/mm²: it holds with no tie in
        // the node (15.0) and with one direction of ties (12.75) and fails where ties are anchored in two directions (11.25).
        const double stress = 750e3 / (250.0 * 250.0);
        Assert.Equal(12.0, stress, 9);
        Assert.True(stress <= NodeLimit(Node.Compression, C25));
        Assert.True(stress <= NodeLimit(Node.TieOneDirection, C25));
        Assert.False(stress <= NodeLimit(Node.TiesSeveralDirections, C25));
    }

    [Fact(Skip = Gap)]
    public void Clause_6_4_3_eq_6_64_a_node_in_triaxial_compression_is_capped_at_three_times_nu_prime_fcd()
    {
        // §6.4.3, printed page 101, eq. (6.64), and §6.4.1, page 99 (the same criterion serves a strut in multiaxial compression,
        // where the Código Estructural "no define un valor concreto"): the strength is that of confined concrete (§3.1.13, page
        // 33, eq. 3.9: fck,c = fck (1.125 + 2.5 σ2/fck) for σ2 > 0.05 fck, over γc for the design value, the reading taken here),
        // capped at 3 (1 − fck/250) fcd. HA-25, cap 3 × 0.9 × 16.667 = 45.0 N/mm². With σ2 = 2 N/mm² of lateral pressure: fck,c =
        // 25 × (1.125 + 2.5 × 2/25) = 33.125, design 22.083 N/mm², under the cap. With σ2 = 20 N/mm²: 25 × (1.125 + 2.5 × 20/25) =
        // 78.125, design 52.083, so the cap governs and the strength is 45.0. HA-50 with σ2 = 40 N/mm²: 50 × (1.125 + 2.5 × 40/50) = 156.25, design 104.17,
        // over the cap 3 × 0.8 × 33.333 = 80.0, which governs.
        Assert.Equal(22.0833, TriaxialNodeLimit(C25, sigma2: 2), 4);
        Assert.Equal(45.0, TriaxialNodeLimit(C25, sigma2: 20), 6);
        Assert.Equal(80.0, TriaxialNodeLimit(C50, sigma2: 40), 6);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_4_3_the_anchorage_of_a_tie_starts_where_the_node_starts_and_runs_its_whole_length()
    {
        // §6.4.3, printed page 101: "El anclaje de la armadura en nudos a tracción y compresión comienza en el inicio del nudo y
        // se prolongará al menos en toda su longitud." A node 300 mm long (from the inner edge of the support) with the tie's bars
        // reaching 300 mm from that edge holds; 280 mm does not, whatever the bond length lbd asks (the anchorage rules of 8.4 are
        // their own tests). Anejo 19 §6.5.4(7) adds that the steel may be anchored behind the node.
        Assert.True(TieAnchoredThroughNode(nodeLength: 300, barLengthFromNodeStart: 300));
        Assert.True(TieAnchoredThroughNode(nodeLength: 300, barLengthFromNodeStart: 450));
        Assert.False(TieAnchoredThroughNode(nodeLength: 300, barLengthFromNodeStart: 280));
    }

    // What the skipped tests call once the engine has the clauses. Forces in kN, lengths in mm, stresses in N/mm².

    enum Node { Compression, TieOneDirection, TiesSeveralDirections }

    /// <summary>Eqs. 6.59-6.60: the transverse tie force T (kN) of a strut of force F entering a member b wide and H (length) long through a width a (b ≤ 0.5 H partial, else total with h = H/2).</summary>
    static double TransverseTie(double b, double a, double length, double f) => throw Missing("the transverse tie of eqs. 6.59-6.60");

    /// <summary>Figure 6.4.2.a: the width (mm) of the spreading stress field, b where b ≤ 0.5 H and 0.5 H + 0.65 a where not.</summary>
    static double StressFieldWidth(double b, double length, double a) => throw Missing("the stress field width of Figure 6.4.2.a");

    /// <summary>Eqs. 6.61-6.63: the greatest compression (N/mm²) at the edges of a node of that kind.</summary>
    static double NodeLimit(Node kind, ConcreteValues c) => throw Missing("the node strengths of eqs. 6.61-6.63");

    /// <summary>Eq. 6.64: the strength (N/mm²) of a node or strut in triaxial compression with lateral pressure σ2 (N/mm²): confined concrete (eq. 3.9) up to 3 (1 − fck/250) fcd.</summary>
    static double TriaxialNodeLimit(ConcreteValues c, double sigma2) => throw Missing("the triaxial node strength of eq. 6.64 and confined concrete of eq. 3.9");

    /// <summary>§6.4.3: whether bars reaching that far (mm) from the node's start are anchored over the node's whole length (mm).</summary>
    static bool TieAnchoredThroughNode(double nodeLength, double barLengthFromNodeStart) => throw Missing("the anchorage rule of 6.4.3");

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
