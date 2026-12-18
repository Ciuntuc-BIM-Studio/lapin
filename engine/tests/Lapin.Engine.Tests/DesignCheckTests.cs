using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// S4's design checks on their own (docs/plan-fem.md §12), each number worked out by hand from the norm's formulas in the
/// comments (SR EN 1993-1-1 with γM0 = γM1 = 1.0, SR EN 1992-1-1 with γc = 1.5, γs = 1.15, αcc = 1.0), the clause in the name.
/// The sections' properties are the catalogue's (ArcelorMittal's tables) so the hand calculations can be followed.
/// </summary>
public class DesignCheckTests
{
    // IPE 300: A 53.81 cm², Iy 8356 cm⁴, Iz 603.8 cm⁴, Wel,y 557.1 cm³, Wpl,y 628.4 cm³, Wel,z 80.5 cm³, Wpl,z 125.2 cm³, It 20.12 cm⁴, Iw 125.9·10³ cm⁶, Avz 25.68 cm².
    static readonly SectionShape Ipe300 = new("I", 0.150, 0.300, 0.0071, 0.0107, Designation: "IPE 300") { Root = 0.015 };
    static readonly SectionProps Ipe300P = new(53.81e-4, 603.8e-8, 8356e-8, 80.5e-6, 557.1e-6, 125.2e-6, 628.4e-6, 20.12e-8, default, "table", "EN 10365", "IPE", 0.015)
    { Iw = 125.9e-9, Av2 = 25.68e-4, Av3 = 2 * 0.150 * 0.0107 };
    // HEB 200: A 78.1 cm², Iy 5696 cm⁴, Iz 2003 cm⁴, Wel,y 569.6, Wpl,y 642.5, Wel,z 200.3, Wpl,z 305.8 cm³, It 59.28 cm⁴, Iw 171.1·10³ cm⁶, Avz 24.83 cm².
    static readonly SectionShape Heb200 = new("I", 0.200, 0.200, 0.009, 0.015, Designation: "HEB 200") { Root = 0.018 };
    static readonly SectionProps Heb200P = new(78.1e-4, 2003e-8, 5696e-8, 200.3e-6, 569.6e-6, 305.8e-6, 642.5e-6, 59.28e-8, default, "table", "EN 10365", "HEB", 0.018)
    { Iw = 171.1e-9, Av2 = 24.83e-4, Av3 = 2 * 0.2 * 0.015 };

    /// <summary>A member's forces at 21 stations from functions of x.</summary>
    static ForceSet Set(double l, Func<double, double> n, Func<double, double> mz, Func<double, double> vy, Func<double, double>? my = null) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20).Select(x => new Section(x, n(x), vy(x), 0, 0, my?.Invoke(x) ?? 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Table_5_2_classes_an_IPE_300_in_S275_as_class_1_in_bending()
    {
        // ε = √(235/275) = 0.9244. Web c = 300 − 2·10.7 − 2·15 = 248.6 mm, c/t = 35.01 ≤ 72ε = 66.56; flange c = (150 − 7.1 − 30)/2 = 56.45 mm,
        // c/t = 5.276 ≤ 9ε = 8.32: class 1, the flange the nearer its limit.
        var (cls, part, ratio, lim) = SteelDesign.Classify(Ipe300, Ipe300P, 275e6, 0, 50);
        Assert.Equal(1, cls);
        Assert.Equal("flange", part);
        Assert.Equal(5.2757, ratio, 3);
        Assert.Equal(9 * Math.Sqrt(235.0 / 275), lim[0], 6);
        // Pure compression: the web as an internal part in compression, 33ε = 30.5 < 35.01 ≤ 38ε = 35.13: class 2.
        Assert.Equal(2, SteelDesign.Classify(Ipe300, Ipe300P, 275e6, 500, 0).Class);
    }

    [Fact]
    public void Clause_6_3_1_flexural_buckling_of_a_HEB_200_column_4_m_long()
    {
        // S235, pinned at both ends (Lcr = 4 m). h/b = 1.0 ≤ 1.2, tf ≤ 100 mm: Table 6.2 curve b about y, c about z (α = 0.49).
        // Ncr,z = π²·210 000·2003·10⁴/4000² = 2594.6 kN; λ̄z = √(7810·235/2 594 600) = 0.8410; Φ = 0.5[1 + 0.49(0.8410 − 0.2) + 0.8410²] = 1.0107;
        // χz = 1/(Φ + √(Φ² − λ̄²)) = 0.63642; Nb,Rd = 0.63642·7810·235 = 1168.05 kN; NEd = 1000 kN: 0.85613.
        var m = new SteelMember(Heb200, Heb200P, 235e6, 210e9, 4, 4, 4, 0);
        var cs = SteelDesign.Check(m, [Set(4, _ => -1000, _ => 0, _ => 0)]);
        var b = Get(cs, "steel.buckling");
        Assert.Equal(0.84105, V(b, "λ̄z"), 4);
        Assert.Equal(0.63642, V(b, "χz (curve c)"), 4);
        Assert.Equal(1168.05, V(b, "Nb,Rd"), 1);
        Assert.Equal(1000 / 1168.05, b.Utilisation, 4);
        // The section: Npl,Rd = 7810·235 = 1835.35 kN.
        Assert.Equal(1000 / 1835.35, Get(cs, "steel.section").Utilisation, 4);
    }

    [Fact]
    public void NCCI_SN003_gives_Mcr_of_an_IPE_300_over_6_m()
    {
        // Mcr = C1 π²EIz/L² √(Iw/Iz + L²GIt/(π²EIz)), E = 210 GPa, G = E/2.6 = 80.77 GPa:
        // π²·210·10⁶·603.8·10⁻⁸/36 = 347.62 kN; √(125.9·10⁻⁹/603.8·10⁻⁸ + 36·80 769·20.12·10⁻⁸/(π²·210·10⁶·603.8·10⁻⁸)) = √(0.020851 + 0.046748) = 0.26000 m: Mcr = 90.38 kN·m (C1 = 1).
        Assert.Equal(90.382, SteelDesign.Mcr(1, 210e9, 210e9 / 2.6, 603.8e-8, 125.9e-9, 20.12e-8, 6), 2);
        Assert.Equal(101.860, SteelDesign.Mcr(1.127, 210e9, 210e9 / 2.6, 603.8e-8, 125.9e-9, 20.12e-8, 6), 2);
        // C1 by ψ (SN003 Table 3.1): 1.77 for ψ = 0, 2.33 for ψ = −0.5, interpolated 1.31 + (1.52 − 1.31)/2 between 0.5 and 0.25.
        var sh = (double a, double b) => MomentShape.Of(Set(6, _ => 0, x => a + (b - a) * x / 6, _ => 0), 5);
        Assert.Equal(1.77, SteelDesign.C1Of(sh(100, 0)).C1, 6);
        Assert.Equal(2.33, SteelDesign.C1Of(sh(100, -50)).C1, 6);
        Assert.Equal(1.415, SteelDesign.C1Of(sh(100, 37.5)).C1, 6);
    }

    [Fact]
    public void Clause_6_3_2_3_lateral_torsional_buckling_of_a_rolled_IPE_300_under_a_uniform_load()
    {
        // S275, simply supported over 6 m, unrestrained, M = 80 kN·m at mid-span (q = 17.78 kN/m). C1 = 1.127: Mcr = 101.860 kN·m;
        // λ̄LT = √(628.4·275/101 860) = 1.30251; curve b (h/b = 2 ≤ 2), λ̄LT,0 = 0.4, β = 0.75: Φ = 0.5[1 + 0.34(0.90251) + 0.75·1.69654] = 1.28962,
        // χLT = 1/(Φ + √(Φ² − 0.75 λ̄²)) = 0.52227 (≤ 1/λ̄² = 0.58944); kc = 0.94: f = 1 − 0.5·0.06·[1 − 2(0.50251)²] = 0.98515;
        // χLT,mod = 0.53014; Mb,Rd = 0.53014·628.4·275 = 91.614 kN·m: utilisation 80/91.614 = 0.87323.
        var q = 8 * 80 / 36.0;
        var m = new SteelMember(Ipe300, Ipe300P, 275e6, 210e9, 6, 6, 6, 6);
        var cs = SteelDesign.Check(m, [Set(6, _ => 0, x => q * x * (6 - x) / 2, x => q * (3 - x))]);
        var ltb = Get(cs, "steel.ltb");
        Assert.Equal(1.127, V(ltb, "C1"), 6);
        Assert.Equal(1.30251, V(ltb, "λ̄LT"), 4);
        Assert.Equal(0.98515, V(ltb, "f"), 4);
        Assert.Equal(91.614, V(ltb, "Mb,Rd"), 2);
        Assert.Equal(80 / 91.614, ltb.Utilisation, 4);
        // The section (class 1): Mpl,Rd = 628.4·275 = 172.81 kN·m.
        Assert.Equal(80 / 172.81, Get(cs, "steel.section").Utilisation, 4);
        // Shear: Vpl,Rd = 25.68·10⁻⁴·275 000/√3 = 407.73 kN; VEd = 3q = 53.33 kN.
        Assert.Equal(3 * q / (25.68e-4 * 275e3 / Math.Sqrt(3)), Get(cs, "steel.shear").Utilisation, 4);
        // Restrained laterally: no LTB check.
        Assert.DoesNotContain(SteelDesign.Check(m with { Llt = 0 }, [Set(6, _ => 0, x => q * x * (6 - x) / 2, x => q * (3 - x))]), c => c.Key == "steel.ltb");
    }

    [Fact]
    public void Annex_B_interaction_of_a_HEB_200_column_under_compression_and_end_moment()
    {
        // HEB 200 S235, 4 m, N = 500 kN, My from 30 kN·m at the foot to 0 at the head (ψ = 0), laterally restrained (Llt = 0: Table B.1).
        // χy (curve b, λ̄y = 0.49874) = 0.88477, χz = 0.63642; NRk = 1835.35 kN; ny = 500/(0.88477·1835.35) = 0.30791, nz = 0.42806;
        // Cmy = 0.6 + 0.4·0 = 0.6; kyy = min(0.6(1 + (0.49874 − 0.2)·0.30791), 0.6(1 + 0.8·0.30791)) = 0.65519; kzy = 0.6 kyy = 0.39311;
        // My,Rk = 642.5·235 = 150.99 kN·m: eq. 6.61 = 0.30791 + 0.65519·30/150.99 = 0.43809; eq. 6.62 = 0.42808 + 0.39311·30/150.99 = 0.50619.
        var m = new SteelMember(Heb200, Heb200P, 235e6, 210e9, 4, 4, 4, 0) { Method = "B" };
        var cs = SteelDesign.Check(m, [Set(4, _ => -500, x => 30 * (1 - x / 4), _ => -7.5)]);
        var i = Get(cs, "steel.interaction");
        Assert.Equal(0.6, V(i, "Cmy"), 6);
        Assert.Equal(0.65519, V(i, "kyy"), 4);
        Assert.Equal(0.43809, V(i, "eq. 6.61"), 4);
        Assert.Equal(0.50617, V(i, "eq. 6.62"), 4);
        Assert.Equal(0.50617, i.Utilisation, 4);
    }

    static readonly ConcreteValues C25 = new(25e6);

    [Fact]
    public void Clause_6_1_bending_reinforcement_of_a_300_by_500_beam_for_150_kNm()
    {
        // The block at η αcc fck/γc = 1·1.0/1.5 = 0.6667 fck (3.1.7(3)): z = d[0.5 + √(0.25 − K/(2·0.6667))] = d[0.5 + √(0.25 − K/1.3333)].
        // d = 500 − 30 − 8 − 8 = 454 mm; K = 150·10⁶/(300·454²·25) = 0.097033 ≤ K' = 0.6667·0.8·0.45·(1 − 0.8·0.45/2) = 0.1968;
        // z = 0.454·(0.5 + √(0.25 − 0.072775)) = 0.454·0.920981 = 0.41813 m; As = 150/(434 783·0.41813) = 8.2511 cm².
        // As,min (9.1N) = 0.26·2.565/500·300·454 = 1.817 cm² (fctm = 0.30·25^(2/3) = 2.565 MPa).
        var d = 0.5 - C25.Edge;
        Assert.Equal(0.454, d, 9);
        Assert.Equal(0.1968, C25.KPrime, 9);
        var (asT, as2, k, z) = ConcreteDesign.Bending(150, 0.3, d, C25.Edge, C25);
        Assert.Equal(0.097033, k, 5);
        Assert.Equal(0.41813, z, 4);
        Assert.Equal(8.2511, asT * 1e4, 3);
        Assert.Equal(0, as2);
        Assert.Equal(1.8166, ConcreteDesign.MinAs(0.3, d, C25) * 1e4, 3);
        // Doubly reinforced past K': for 330 kN·m, K = 330/(0.3·0.454²·25 000) = 0.21347 > 0.1968: As2 = (0.21347 − 0.1968)·25 000·0.3·0.454²/(434 783·(0.454 − 0.046)) > 0.
        Assert.True(ConcreteDesign.Bending(330, 0.3, d, C25.Edge, C25).As2 > 0);
    }

    [Fact]
    public void Bending_takes_the_projects_alpha_cc_not_the_UK_annex_constants()
    {
        // C25, b = 0.30, d = 0.45, M = 280 kN·m: K = 280/(0.3·0.45²·25 000) = 0.18436. The UK constants (αcc 0.85: K' = 0.167, z with 1.134)
        // asked for compression bars; with αcc = 1.0, K' = 0.1968 > K: none. z = 0.45·(0.5 + √(0.25 − 0.18436/1.3333)) = 0.45·0.834258 = 0.37542 m,
        // As = 280/(434 783·0.37542) = 17.154 cm² (x/d = 2(1 − 0.834258)/0.8 = 0.414 ≤ 0.45).
        var (asT, as2, k, z) = ConcreteDesign.Bending(280, 0.30, 0.45, C25.Edge, C25);
        Assert.Equal(0.18436, k, 5);
        Assert.Equal(0, as2);
        Assert.Equal(0.37542, z, 4);
        Assert.Equal(17.154, asT * 1e4, 2);
        // The same section at αcc = 0.85 (the UK annex's): K' = 0.5667·0.8·0.45·0.82 = 0.16728 < K, so compression bars, and below K' the
        // lever arm the UK's: M = 150, K = 0.098765, z = 0.45·(0.5 + √(0.25 − 0.098765/1.1333)) = 0.40660 m (As = 8.4850 cm²).
        var uk = C25 with { AlphaCc = 0.85 };
        Assert.Equal(0.16728, uk.KPrime, 5);
        Assert.True(ConcreteDesign.Bending(280, 0.30, 0.45, uk.Edge, uk).As2 > 0);
        Assert.Equal(0.40660, ConcreteDesign.Bending(150, 0.30, 0.45, uk.Edge, uk).Z, 4);
        // Below K' with αcc = 1.0: M = 150, z = 0.45·(0.5 + √(0.25 − 0.098765/1.3333)) = 0.41375 m, As = 150/(434 783·0.41375) = 8.3385 cm².
        Assert.Equal(8.3385, ConcreteDesign.Bending(150, 0.30, 0.45, C25.Edge, C25).As * 1e4, 3);
    }

    [Fact]
    public void Clause_6_2_shear_of_the_beam_and_its_stirrups()
    {
        // VRd,c (6.2a): k = 1 + √(200/454) = 1.6637; ρl = 8.392/(300·454) = 0.0061616; 0.12·1.6637·(100·0.0061616·25)^(1/3) = 0.49673 MPa
        // ≥ vmin = 0.035·1.6637^1.5·5 = 0.37557: VRd,c = 0.49673·300·454 = 67.66 kN.
        var d = 0.454;
        var (vrdc, k, vmin) = ConcreteDesign.VRdc(0.3, d, 8.3921e-4, C25);
        Assert.Equal(1.66372, k, 4);
        Assert.Equal(67.658, vrdc, 2);
        // VEd = 200 kN: z = 0.9 d = 0.4086 m, ν1 = 0.6(1 − 25/250) = 0.54, VRd,max(cot θ = 2.5) = 0.3·0.4086·0.54·16 667/2.9 = 380.42 kN ≥ VEd,
        // so cot θ = 2.5 and Asw/s = 200/(0.4086·434 783·2.5) = 4.503 cm²/m (ρw,min: 0.08·5/500·300 = 2.4 cm²/m).
        var st = ConcreteDesign.Stirrups(200, 0.3, d, C25)!.Value;
        Assert.Equal(2.5, st.CotTheta, 9);
        Assert.Equal(380.42, st.VRdMax, 1);
        Assert.Equal(4.5032, st.AswS * 1e4, 3);
        Assert.Equal(2.4, st.AswSMin * 1e4, 6);
        // 500 kN: past VRd,max at 2.5, under 551.61 kN at cot θ = 1: the cot θ where VRd,max = 500 kN.
        var st2 = ConcreteDesign.Stirrups(500, 0.3, d, C25)!.Value;
        Assert.Equal(500, st2.VRdMax, 6);
        Assert.Null(ConcreteDesign.Stirrups(560, 0.3, d, C25));
    }

    [Fact]
    public void Clause_6_2_2_the_axial_term_of_VRd_c_raises_a_compressed_beam_and_column()
    {
        // 6.2.2(1): VRd,c = [CRd,c k (100 ρl fck)^(1/3) + k1 σcp] bw d ≥ (vmin + k1 σcp) bw d, k1 = 0.15 recommended, σcp = NEd/Ac
        // in MPa, compression positive, under 0.2 fcd. The 300 × 500 beam of the test above (d = 454 mm, Asl = 8.392 cm²,
        // VRd,c = 67.658 kN): NEd = 200 kN is σcp = 200/(0.3·0.5) = 1333.3 kN/m² = 1.3333 MPa, under 0.2 fcd = 3333.3, so VRd,c
        // rises by k1 σcp bw d = 0.15·1.3333·0.3·0.454·1000 = 27.24 kN to 94.90.
        var d = 0.5 - C25.Edge;
        var (plain, _, _) = ConcreteDesign.VRdc(0.3, d, 8.3921e-4, C25);
        var (pressed, _, _) = ConcreteDesign.VRdc(0.3, d, 8.3921e-4, C25, 200 / 0.15 / 1000);
        Assert.Equal(67.658, plain, 2);
        Assert.Equal(94.898, pressed, 2);
        // The clause's own bound: σcp above 0.2 fcd = 3.3333 MPa reads as 3.3333, so the term is at most 68.1 kN.
        var atCap = 0.2 * C25.Fcd / 1000;
        var (capped, _, _) = ConcreteDesign.VRdc(0.3, d, 8.3921e-4, C25, atCap);
        Assert.Equal(capped, ConcreteDesign.VRdc(0.3, d, 8.3921e-4, C25, 50).VRdc, 6);
        Assert.Equal(135.757, capped, 2);
        // A section in net tension loses what compression gains: σcp = −1 MPa takes 20.43 kN away.
        Assert.Equal(47.228, ConcreteDesign.VRdc(0.3, d, 8.3921e-4, C25, -1).VRdc, 2);
        // Through the checks: a compressed beam's shear check reads σcp at its own section, ...
        var q = 8 * 150 / 36.0;
        var beam = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6);
        var (loose, _) = ConcreteMembers.Check(beam, [Set(6, _ => 0, x => q * x * (6 - x) / 2, x => q * (3 - x))]);
        var (held, _) = ConcreteMembers.Check(beam, [Set(6, _ => -200, x => q * x * (6 - x) / 2, x => q * (3 - x))]);
        Assert.Equal(0, V(Get(loose, "concrete.shear"), "σcp"), 9);
        Assert.Equal(1.3333, V(Get(held, "concrete.shear"), "σcp"), 4);
        Assert.Equal(27.24, V(Get(held, "concrete.shear"), "VRd,c") - V(Get(loose, "concrete.shear"), "VRd,c"), 2);
        // ... and a column's, where 500 kN on 300 × 300 is 5.556 MPa and the clause's cap reads 3.3333.
        var column = new ConcreteMember(0.3, 0.3, 3, true, C25, 3, 3);
        var (cs, _) = ConcreteMembers.Check(column, [Set(3, _ => -500, _ => 0, x => 20 * (1 - x / 3))]);
        var sh = Get(cs, "concrete.shear");
        Assert.Equal(3.3333, V(sh, "σcp"), 4);
        Assert.Contains("σcp = NEd/Ac (6.2.2(1))", sh.Note);
        Assert.DoesNotContain("not taken", sh.Note);
    }

    [Fact]
    public void Clause_6_2_2_the_stirrups_are_the_largest_a_beams_sections_need()
    {
        // σcp falls along a member, so the section with the largest shear is not the one needing the most links: with 2000 kN of
        // compression at one end falling to none at the other over 6 m, a 300 × 500 C25 beam carrying 112 kN of shear everywhere
        // has VRd,c = 119.25 kN at the compressed end (σcp at the clause's 0.2 fcd), where the minimum links (2.4 cm²/m) do, and
        // 51.15 kN at the free end, where 6.2.3's design gives Asw/s = VEd/(0.9 d fywd cot θ) = 112/(0.9·0.454·434.78·2.5) =
        // 2.52 cm²/m at cot θ = 2.5. The check reads the largest of them, not the largest section's.
        var beam = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6);
        var (cs, _) = ConcreteMembers.Check(beam, [Set(6, x => -2000 * (1 - x / 6), _ => 60, _ => 112)]);
        var sh = Get(cs, "concrete.shear");
        Assert.Equal(2.4, V(sh, "Asw/s,min"), 1);
        Assert.Equal(2.52, V(sh, "Asw/s"), 2);
        Assert.Contains("less compression", sh.Note);
        // Held in compression all along, every section needs the minimum and the note says nothing of another section.
        var (held, _) = ConcreteMembers.Check(beam, [Set(6, _ => -2000, _ => 60, _ => 112)]);
        var hs = Get(held, "concrete.shear");
        Assert.Equal(V(hs, "Asw/s,min"), V(hs, "Asw/s"), 6);
        Assert.DoesNotContain("less compression", hs.Note);
    }

    [Fact]
    public void Clause_6_2_4_a_junction_stress_at_the_struts_capacity_still_gets_its_bars()
    {
        // Eq. 6.22 at cot θf = 1 gives the strut ν1 fcd/2 = 0.54·16.667/2 = 4.5 MPa; a junction stress exactly there is carried at
        // that angle, so the bars of eq. 6.21 are designed: Asf/sf = vEd hf/(cot θf fywd) = 4500·0.2/(0.795·434.78) = 2.60 cm²/m at
        // d = 0.454 and fywd 434.78 MPa (the angle taken, 1.037, is the one eq. 6.22 solves at that stress). Only a stress past the
        // capacity, within the check's own rounding, loses them.
        var d = 0.5 - C25.Edge;
        var v = 4500 * (1.0 * 0.9 * d * 0.2) / 0.35;
        var at = ConcreteDesign.WebFlange(0.3, 1.0, 0.35, 0.2, d, v, C25);
        Assert.Equal(4500, at.VEd, 6);
        Assert.Equal(1, at.Utilisation, 6);
        Assert.True(at.AsfS > 0);
        Assert.InRange(at.CotThetaF, 1.0, 1.05);
        // A per cent more shear is past what the strut carries at any angle: no bars, and the check fails.
        var over = ConcreteDesign.WebFlange(0.3, 1.0, 0.35, 0.2, d, 1.01 * v, C25);
        Assert.True(over.Utilisation > 1);
        Assert.Equal(0, over.AsfS, 9);
    }

    [Fact]
    public void Clause_6_2_4_both_overhangs_keep_their_own_transverse_bars()
    {
        // The two junctions carry their own share, so the worse stress and the more bars can come from different sides: a
        // 300 × 500 C25 beam with b_eff 1.2 m carrying 200 kN has, on an overhang of 0.3 m and a 0.12 m slab, vEd = 200·0.3/
        // (1.2·0.9·0.454·0.12) = 1019.5 kN/m² (utilisation 1019.5/4500 = 0.227) and 1.41 cm²/m of bars; on 0.6 m and 0.30 m,
        // vEd = 200·0.6/(1.2·0.9·0.454·0.30) = 815.6 kN/m² (0.181) and 2.81 cm²/m. The check shows the worse stress and the more
        // bars, and its note names the side the bars come from.
        var beam = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6)
        {
            Beff = 1.2, Flange1 = 0.3, FlangeH1 = 0.12, Flange2 = 0.6, FlangeH2 = 0.30,
        };
        var (cs, _) = ConcreteMembers.Check(beam, [Set(6, _ => 0, _ => 40, _ => 200)]);
        var ws = Get(cs, "concrete.flangeShear");
        Assert.Equal(0.3, V(ws, "b_i"), 9);
        Assert.Equal(0.12, V(ws, "h_f"), 9);
        Assert.Equal(1019.5, V(ws, "vEd"), 0);
        Assert.Equal(0.2266, ws.Utilisation, 4);
        Assert.Equal(2.81, V(ws, "Asf/sf"), 2);
        Assert.Contains("The other overhang", ws.Note);
    }

    [Fact]
    public void Clause_6_2_4_each_overhang_is_checked_with_its_own_slabs_depth()
    {
        // A beam may carry a thick slab on one side and a thin one on the other: b_eff = 0.3 + 0.3 + 0.3 = 0.9 m over a 300 × 500
        // C25 beam, with 0.30 m on the first side and 0.12 m on the second. The junction's stress is V b_i/(b_eff z h_f), so the
        // thin side carries 0.30/0.12 = 2.5 times what the thick one does for the same shear: vEd = 100·0.3/(0.9·0.9·0.454·0.12) =
        // 680.6 kN/m² over k fctd 478.8, so transverse bars are needed, where the thick side (272.2) needs none.
        var beam = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6)
        {
            Beff = 0.9, Flange1 = 0.3, Flange2 = 0.3, FlangeH1 = 0.30, FlangeH2 = 0.12,
        };
        var (cs, _) = ConcreteMembers.Check(beam, [Set(6, _ => 0, _ => 40, _ => 100)]);
        var ws = Get(cs, "concrete.flangeShear");
        Assert.Equal(0.12, V(ws, "h_f"), 9);
        Assert.Equal(0.3, V(ws, "b_i"), 9);
        Assert.Equal(679.8, V(ws, "vEd"), 1);
        Assert.True(V(ws, "Asf/sf") > 0);
        Assert.Contains("its own slab's depth", ws.Note);
        // Both sides thick: the same reading as before, and no word of two depths.
        var even = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6)
        {
            Beff = 0.9, Flange1 = 0.3, Flange2 = 0.3, FlangeH1 = 0.30, FlangeH2 = 0.30,
        };
        var (ec, _) = ConcreteMembers.Check(even, [Set(6, _ => 0, _ => 40, _ => 100)]);
        var es = Get(ec, "concrete.flangeShear");
        Assert.Equal(0.30, V(es, "h_f"), 9);
        Assert.Equal(271.9, V(es, "vEd"), 1);
        Assert.DoesNotContain("own slab's depth", es.Note);
    }

    [Fact]
    public void Clause_6_4_punching_of_the_JRCs_flat_slab_at_its_column_B2()
    {
        // JRC "Eurocode 2: Design of concrete buildings - Worked examples" (Walraven, Gmainer) 3.2.2.3, printed pages 70-74: column B2
        // of a flat slab, 500 × 500, slab 210 mm of C25/30, cover 30 mm, Ø16, the ULS vertical load from the slab VEd = 705 kN.
        // The mean effective depth d = 210 − 30 − 16 = 164 mm (172 one way, 156 the other); β = 1.15 (an interior column, Figure 6.21N);
        // ρl = √(0.83 · 0.83) = 0.83 % each way.
        // u0 = 2(0.5 + 0.5) = 2.0 m (page 71, eq. 3.25) and u1 = 2.0 + 2π·2·0.164 = 4.061 m (page 72).
        // ν = 0.6(1 − 25/250) = 0.54 and fcd = 25/1.5 = 16.667 MPa: vRd,max = 0.4·0.54·16.667 = 3.6 MPa = 3600 kN/m² (page 71).
        // vEd at u0 = 1.15·705/(2.0·0.164) = 2472 kN/m² (2.47 MPa, under the limit); at u1 = 1.15·705/(4.061·0.164) = 1217 kN/m² (1.22 MPa).
        // k = 1 + √(200/164) = 2.10, over 2.0: k = 2.0; vRd,c = 0.12·2.0·(100·0.0083·25)^(1/3) = 0.659 MPa ≥ vmin = 0.035·2^1.5·5 = 0.495.
        // vEd(u1) 1.22 > vRd,c 0.66: punching shear reinforcement is required (page 72, the design of it is not this check's).
        var asPerMetre = 0.0083 * 0.164;
        var r = ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25);
        Assert.Equal(2.0, r.U0, 9);
        Assert.Equal(4.061, r.U1, 3);
        Assert.Equal(2472, r.VEd0, 0);
        Assert.Equal(1.22, r.VEd1 / 1000, 2);
        Assert.Equal(3600, r.VRdMax, 0);
        Assert.Equal(2.0, r.K, 9);
        Assert.Equal(0.0083, r.RhoL, 6);
        Assert.Equal(0.66, r.VRdc / 1000, 2);
        Assert.Equal(0.49, r.Vmin / 1000, 2);
        Assert.True(r.VEd0 < r.VRdMax);
        Assert.True(r.VEd1 > r.VRdc);
        // ρl stops at 2 %, the limit of 6.4.4(1); ν falls with the class (0.6(1 − fck/250)), so a C50/30 slab's VRd,max rises with fcd.
        Assert.Equal(0.02, ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, 0.1, 0.1, C25).RhoL, 9);
        // 6.4.4(1) takes the two directions' ratios' geometric mean, √(ρx ρy): half the bars across one way (0.42 % against 0.83 %)
        // gives 0.5904 %, which their arithmetic mean (0.625 %) would not.
        Assert.Equal(0.0059042, ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, 0.0083 * 0.164, 0.0042 * 0.164, C25).RhoL, 6);
        Assert.Equal(0.48, ConcreteDesign.Nu1(C25 with { Fck = 50e6 }), 9);
        // A smaller column: a shorter perimeter and a higher stress for the same load.
        Assert.True(ConcreteDesign.Punching(0.3, 0.3, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25).VEd1 > r.VEd1);
    }

    [Fact]
    public void Clause_6_4_5_punching_shear_reinforcement_of_the_JRCs_column_B2()
    {
        // The same column B2 (500 × 500, d = 164 mm, C25/30, VEd 705 kN, β 1.15, ρl 0.83 % each way): vEd at u1 1217 kN/m² passes
        // vRd,c 659, so 6.4.5 designs the links and 9.4.3 lays them out.
        // fywd,ef = 250 + 0.25·164 = 291 MPa, under fyd = 434.8. uout = β VEd/(vRd,c d) = 1.15·705/(659.5·0.164) = 810.75/108.16
        // = 7.496 m, so (7.496 − 2.0)/2π = 0.875 m from the column's face, less kd = 1.5·0.164 = 0.246: the outermost perimeter
        // stands 0.629 m out, the first at d/2 = 0.082 m. That is 0.547 m of rings, 4.45 spacings of 0.75 d = 0.123 m, so six
        // perimeters at 0.1093 m each.
        // Asw = (1217 − 0.75·659.5)·0.1093·4.061/(1.5·291 000) = 722.8·0.1093·4.061/436 500 = 7.352·10⁻⁴ m² = 735 mm² a perimeter,
        // and one leg's least is 0.08 √25/500 · 0.1093 · 0.246 / 1.5 = 1.434·10⁻⁵ m² = 14.3 mm² (9.4.3(2), eq. 9.11 at α = 90°, where
        // (1.5 sin α + cos α) = 1.5).
        // vRd,cs at that area is 0.75·659.5 + 1.5·7.352·10⁻⁴·291 000/(0.1093·4.061) = 494.6 + 722.7 = 1217 kN/m²: the design's check.
        var asPerMetre = 0.0083 * 0.164;
        var links = ConcreteDesign.PunchingReinforcement(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25)!;
        Assert.Equal(291, links.FywdEf, 6);
        Assert.Equal(7.50, links.Uout, 2);
        Assert.Equal(0.082, links.First, 6);
        Assert.Equal(0.629, links.Last, 3);
        Assert.Equal(0.1093, links.Sr, 4);
        Assert.Equal(6, links.Perimeters);
        Assert.Equal(735, links.Asw * 1e6, 0);
        Assert.Equal(14.3, links.AswMin * 1e6, 1);
        Assert.Equal(0.246, links.StInner, 6);
        Assert.Equal(0.328, links.StOuter, 6);
        Assert.Equal(1217, links.VRdcs, 0);
        // The outermost ring is where the links stop: u0 + 2π·0.629 = 2.0 + 3.950 = 5.950 m of perimeter.
        Assert.Equal(5.950, links.ULast, 3);
        // Nothing to design where vRd,c already carries the column (VEd 300 kN is 518 kN/m² at u1), and nothing helps where the
        // slab crushes at u0 (VEd 1100 kN is 3857 kN/m² against vRd,max's 3600).
        Assert.Null(ConcreteDesign.PunchingReinforcement(0.5, 0.5, 0.164, 300, 1.15, asPerMetre, asPerMetre, C25));
        Assert.Null(ConcreteDesign.PunchingReinforcement(0.5, 0.5, 0.164, 1100, 1.15, asPerMetre, asPerMetre, C25));
        // A profile whose k of 6.4.5(4) is 1.0 lets the links reach 0.711 m out instead of 0.629, which takes seven perimeters at
        // a finer 0.1048 m: less steel in each, more of them.
        var tight = ConcreteDesign.PunchingReinforcement(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre,
            C25 with { Ndp = ConcreteNdp.RecommendedProfile with { PunchK = 1.0 } })!;
        Assert.Equal(0.711, tight.Last, 3);
        Assert.Equal(7, tight.Perimeters);
        Assert.Equal(0.1048, tight.Sr, 4);
        Assert.True(tight.Asw < links.Asw);
    }

    [Fact]
    public void Clause_6_4_2s_edge_column_control_perimeter()
    {
        // The Concrete Centre, "Worked Examples to Eurocode 2" (CCIP-041, 2009), 3.4.11 "Punching shear, edge column", pages 85-86: a
        // 400 × 400 column at the edge of a 250 mm slab of C30/30, the edge parallel to c2 = 400 mm and c1 = 400 mm across it, the
        // ULS shear VEd 609.5 kN, β = 1.4 (Figure 6.21N, the recommended value at an edge column).
        // u0 = min(c2 + 2c1, c2 + 3d) = min(1200, 1150) = 1150 mm and vEd there = 1.4 · 609.5/(1.15 · 0.25) = 2.97 MPa (page 85).
        // u1 = c2 + 2c1 + 2πd = 400 + 800 + 2π · 250 = 2771 mm (6.4.2(4), Figure 6.15; page 86) and vEd there = 1.4 · 609.5/(2.771 · 0.25) = 1.23 MPa.
        // ρl from their bars: 3818 mm² over 1900 mm and 1997 mm² over 1150 mm, each at 250 mm deep, so ρy = 0.8038 % and ρz = 0.6946 %,
        // √(ρy ρz) = 0.7473 %, k = 1 + √(200/250) = 1.894 and vRd,c = 0.12 · 1.894 · (100 · 0.007473 · 30)^(1/3) = 0.64 MPa (page 86) ≥ vmin.
        var c30 = new ConcreteValues(30e6);
        var asx = 0.008038 * 0.25;
        var asy = 0.006946 * 0.25;
        var r = ConcreteDesign.PunchingEdge(0.4, 0.4, 0.25, 609.5, 1.4, asx, asy, c30);
        Assert.Equal(1.150, r.U0, 3);
        Assert.Equal(2.7708, r.U1, 3);
        Assert.Equal(2967.8, r.VEd0, 0);
        Assert.Equal(1231.9, r.VEd1, 0);
        Assert.Equal(1.894427, r.K, 5);
        Assert.Equal(0.0074722, r.RhoL, 6);
        Assert.Equal(640.8, r.VRdc, 0);
        Assert.Equal(499.9, r.Vmin, 0);
        Assert.True(r.VEd1 > r.VRdc);
        // The perimeters the clause gives, on their own: the edge column's u1 is the part of an interior column's 2(c1 + c2) + 4πd the slab holds.
        var (edgeU0, edgeU1) = ConcreteDesign.EdgePerimeters(0.4, 0.4, 0.25);
        Assert.Equal(1.150, edgeU0, 6);
        Assert.Equal(2.770796, edgeU1, 6);
        Assert.Equal(4.741593, ConcreteDesign.ControlPerimeter1(0.4, 0.4, 0.25), 6);
        // 6.4.5's links: 9.4.3's rings are those of the cut shape, u(x) = c2 + 2c1 + πx, so the outermost ring stands where they reach
        // uout = 1.4 · 609.5/(0.6408 · 0.25) = 5.326 m, x = (5.326 − 1.2)/π = 1.313 m, 1.5 d = 0.375 m inside it: 0.938 m out from the face
        // (the worked example's 940 mm). fywd,ef = 250 + 0.25 · 250 = 312.5 MPa. Asw = (1.2319 − 0.75 · 0.6408) · 0.1627 · 2.7708/
        // (1.5 · 312.5) = 7.22 · 10⁻⁴ m² = 722 mm² a perimeter, at the 0.1626 m the six rings are spread over (the example's 175 mm
        // spacing takes 777 mm²).
        var links = ConcreteDesign.PunchingReinforcementEdge(0.4, 0.4, 0.25, 609.5, 1.4, asx, asy, c30)!;
        Assert.Equal(312.5, links.FywdEf, 6);
        Assert.Equal(5.325, links.Uout, 3);
        Assert.Equal(0.125, links.First, 6);
        Assert.Equal(0.938, links.Last, 3);
        Assert.Equal(0.1626, links.Sr, 4);
        Assert.Equal(6, links.Perimeters);
        Assert.Equal(722, links.Asw * 1e6, 0);
        Assert.Equal(35.6, links.AswMin * 1e6, 0);
        Assert.Equal(4.147, links.ULast, 3);
        // A column whose u1 is under vRd,c needs no links, and the same column with the interior perimeter would read a lower stress:
        // cutting the perimeter to the part in the slab is what makes vEd there 1.23 MPa and not 0.72.
        Assert.Null(ConcreteDesign.PunchingReinforcementEdge(0.4, 0.4, 0.25, 200, 1.4, asx, asy, c30));
        Assert.True(r.VEd1 > ConcreteDesign.Punching(0.4, 0.4, 0.25, 609.5, 1.4, asx, asy, c30).VEd1);
    }

    [Fact]
    public void Clause_6_4_2s_corner_column_control_perimeter()
    {
        // 6.4.2(4) and Figure 6.15 at a corner column: two of the loaded area's faces and one quarter arc of radius 2d, and
        // 6.4.5(3)'s face perimeter u0 = min(c1 + c2, 3d) there. A 400 × 400 column at d = 250 mm, VEd 400 kN, β = 1.5 (Figure
        // 6.21N, the recommended value at a corner column): u0 = min(800, 750) = 750 mm and u1 = 800 + π · 250 = 1585 mm.
        // vEd at u0 = 1.5 · 400/(0.75 · 0.25) = 3.2 MPa, under vRd,max 3.6; at u1 = 1.5 · 400/(1.585 · 0.25) = 1.514 MPa.
        var c30 = new ConcreteValues(30e6);
        var (asx, asy) = (0.008038 * 0.25, 0.006946 * 0.25);
        var (cornerU0, cornerU1) = ConcreteDesign.CornerPerimeters(0.4, 0.4, 0.25);
        Assert.Equal(0.750, cornerU0, 6);
        Assert.Equal(1.585398, cornerU1, 6);
        var r = ConcreteDesign.PunchingCorner(0.4, 0.4, 0.25, 400, 1.5, asx, asy, c30);
        Assert.Equal(0.750, r.U0, 3);
        Assert.Equal(1.5854, r.U1, 3);
        Assert.Equal(3200.0, r.VEd0, 0);
        Assert.Equal(1513.5, r.VEd1, 0);
        // At VEd 609.5 kN the same corner column crushes at u0 (vEd 4.876 MPa over vRd,max 3.6), where no reinforcement helps: no links.
        Assert.Null(ConcreteDesign.PunchingReinforcementCorner(0.4, 0.4, 0.25, 609.5, 1.5, asx, asy, c30));
        // The rings take the same quarter shape, u(x) = c1 + c2 + πx/2: uout 3.744 m is (3.744 − 0.8) · 2/π = 1.874 m out, less kd.
        var links = ConcreteDesign.PunchingReinforcementCorner(0.4, 0.4, 0.25, 400, 1.5, asx, asy, c30)!;
        Assert.Equal(3.744, links.Uout, 3);
        Assert.Equal(1.499, links.Last, 3);
        Assert.Equal(0.8 + Math.PI * links.Last / 2, links.ULast, 6);
    }

    [Fact]
    public void Clause_6_4_3s_general_moment_transfer_factor()
    {
        // 6.4.3's general expression where the simplified values of Figure 6.21N may not be used: β = 1 + k (MEd/VEd)(u1/W1).
        // k by Table 6.1, a function of c1/c2 with c1 the side parallel to the eccentricity: 0.45, 0.60, 0.70 and 0.80 at 0.5, 1,
        // 2 and 3, linear between and held at the ends.
        Assert.Equal(0.45, ConcreteDesign.MomentK(0.2, 0.4), 9);
        Assert.Equal(0.60, ConcreteDesign.MomentK(0.4, 0.4), 9);
        Assert.Equal(0.70, ConcreteDesign.MomentK(0.8, 0.4), 9);
        Assert.Equal(0.80, ConcreteDesign.MomentK(1.6, 0.4), 9);
        Assert.Equal(0.75, ConcreteDesign.MomentK(0.6, 0.24), 9);
        // W1 of a 400 × 400 column at d = 154 mm: 0.4²/2 + 0.4·0.4 + 4·0.4·0.154 + 16·0.154² + 2π·0.154·0.4
        //   = 0.08 + 0.16 + 0.2464 + 0.379456 + 0.387044 = 1.252900 m².
        Assert.Equal(1.252900, ConcreteDesign.W1Rectangle(0.4, 0.4, 0.154), 6);
        Assert.Equal(3.535221, ConcreteDesign.ControlPerimeter1(0.4, 0.4, 0.154), 6);
        // β = 1 + 0.6·(100/200)·(3.535221/1.252900) = 1 + 0.3·2.82163 = 1.84649; a column with no unbalanced moment takes 1.
        Assert.Equal(1.8465, ConcreteDesign.BetaGeneral(0.6, 100, 200, 3.535221, 1.252900), 4);
        Assert.Equal(1, ConcreteDesign.BetaGeneral(0.6, 0, 200, 3.535221, 1.252900), 9);
        // A round column's own expression (eq. 6.42): β = 1 + 0.6π e/(D + 4d), here D = 0.4 m, d = 0.154 m and e = 20/200 = 0.1 m:
        // 1 + 0.6π·0.1/1.016 = 1 + 0.188496/1.016 = 1.18553; no moment, 1.
        Assert.Equal(1.18553, ConcreteDesign.BetaCircle(20, 200, 0.4, 0.154), 5);
        Assert.Equal(1, ConcreteDesign.BetaCircle(0, 200, 0.4, 0.154), 9);
    }

    [Fact]
    public void Clause_6_4_punching_reads_CRd_c_vmin_and_the_vRd_max_coefficient_from_the_NDP_profile()
    {
        // 6.4.5(1) takes vRd,c from CRd,c and vmin as 6.2.2(1) gives them, and 6.4.5(3) leaves the ν fcd coefficient of its upper
        // limit to an NDP, so all three are the profile's. At the JRC's section
        // (column B2, 500 × 500, d = 164 mm, C25/30, ρl = 0.83 % each way, k = 2): CRd,c = 0.36/1.5 = 0.24 and vmin = 0.070·2^1.5·5 =
        // 0.99 MPa, so vRd,c = 0.24·2·(100·0.0083·25)^(1/3) = 1.32 MPa; and 0.5 ν fcd = 0.5·0.54·16.667 = 4.5 MPa.
        var asPerMetre = 0.0083 * 0.164;
        var doubled = C25 with { Ndp = ConcreteNdp.Register(new ConcreteNdp("test-punching-0.36-0.070-0.5", "Test: doubled CRd,c and vmin, 0.5 ν fcd", Crdc: 0.36, Vmin: 0.070, VRdMaxFactor: 0.5)) };
        var r = ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, doubled);
        Assert.Equal(1319, r.VRdc, 0);
        Assert.Equal(990, r.Vmin, 0);
        Assert.Equal(4500, r.VRdMax, 0);
        // The recommended profile keeps the values the check has always had (the same test as the JRC example above).
        var rec = ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25);
        Assert.Equal(0.66, rec.VRdc / 1000, 2);
        Assert.Equal(0.49, rec.Vmin / 1000, 2);
        Assert.Equal(3600, rec.VRdMax, 0);
        Assert.Equal("SR EN 1992-1-1", ConcreteNdp.RecommendedProfile.Norm);
    }

    [Fact]
    public void Clause_6_4_punching_takes_sigma_cp_into_the_resistance()
    {
        // 6.4.4(1): vRd,c = CRd,c k (100 ρl fck)^(1/3) + k1 σcp with k1 = 0.1 and σcp in MPa, compression positive, so on the JRC slab
        // (vRd,c = 0.659 MPa without it) 1 MPa of compression adds 0.1 MPa = 100 kN/m² and 1 MPa of tension takes the same off.
        var asPerMetre = 0.0083 * 0.164;
        var plain = ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25);
        var compressed = ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25, 1.0);
        var tensioned = ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25, -1.0);
        Assert.Equal(100, compressed.VRdc - plain.VRdc, 6);
        Assert.Equal(-100, tensioned.VRdc - plain.VRdc, 6);
        // A net tension beyond the base resistance never reads a negative resistance (which would hide the need for reinforcement).
        Assert.Equal(0, ConcreteDesign.Punching(0.5, 0.5, 0.164, 705, 1.15, asPerMetre, asPerMetre, C25, -100).VRdc, 9);
    }

    [Fact]
    public void Clause_7_4_2_span_to_depth_ratio()
    {
        // ρ = 0.0061616 > ρ0 = √25·10⁻³ = 0.005: eq. 7.16b with ρ′ = 0, K = 1: 11 + 1.5·5·0.005/0.0061616 = 17.086.
        Assert.Equal(17.0860, ConcreteDesign.SpanDepth(0.0061616, 0, 25, 1), 3);
        // ρ = 0.5 % = ρ0: 11 + 7.5 + 0 = 18.5 (Table 7.4N gives 20 for ρ = 0.5 %, with C30: √30 = 5.48: 11 + 8.22 = 19.2... the formula, not the table).
        Assert.Equal(18.5, ConcreteDesign.SpanDepth(0.005, 0, 25, 1), 6);
        Assert.Equal(0.4 * 18.5, ConcreteDesign.SpanDepth(0.005, 0, 25, 0.4), 6);
    }

    [Fact]
    public void Strain_compatibility_gives_a_columns_moment_of_resistance()
    {
        // 300 × 300, As = 8 cm² (4 cm² at each face, d2 = 50 mm), C25/30 (fcd = 16 667 kN/m², fyd = 434 783 kN/m²), the parabola-rectangle
        // diagram of 3.1.7(1): over the compressed depth x, εcu2 = 3.5 ‰ at the face, the diagram is flat at fcd over its first 3x/7 and
        // parabolic over the other 4x/7, so its force is (3/7 + 4/7 · 2/3) x b fcd = 17/21 x b fcd with its centroid at
        // (9/98 + 8/21 · 9/14)/(17/21) x = 0.41597 x from the face. With x = 0.14988 m the top bar is at 3.5‰·(x − 0.05)/x = 2.33 ‰
        // > εyd = 2.17 ‰ and yields, as the bottom one does in tension; the top bar's concrete, at fcd (over 2 ‰), is taken out of
        // it: N = 17/21 · 0.14988 · 0.3 · 16 667 + 4·10⁻⁴ · (434 783 − 16 667 − 434 783) = 606.67 − 6.67 = 600 kN;
        // M = 606.67 (0.15 − 0.41597 · 0.14988) + 4·10⁻⁴ · (418 116 + 434 783) · 0.10 = 53.18 + 34.12 = 87.29 kN·m.
        Assert.Equal(87.293, ConcreteDesign.MomentResistance(600, 0.3, 0.3, 0.05, 8e-4, C25)!.Value, 2);
        // Beyond the axial resistance either way: none.
        Assert.Null(ConcreteDesign.MomentResistance(2000, 0.3, 0.3, 0.05, 8e-4, C25));
        Assert.Null(ConcreteDesign.MomentResistance(-400, 0.3, 0.3, 0.05, 8e-4, C25));
        // 5.39's exponent: 1.0 at NEd/NRd = 0.1, 1.5 at 0.7, 2.0 at 1.0.
        Assert.Equal(1.25, ConcreteDesign.BiaxialA(0.4), 9);
    }

    /// <summary>The JRC's column B2 section (EUR 26566, 3.2.2.4): C30/37, the bars' axis 28 + 8 + 20/2 = 46 mm from the face.</summary>
    static readonly ConcreteValues C30Jrc = new(30e6) { Cover = 0.028, Bar = 0.020, Stirrup = 0.008 };

    [Theory]
    [InlineData(1500, 479.55)]
    [InlineData(2500, 502.40)]
    [InlineData(3500, 416.48)]
    [InlineData(4384, 303.43)]
    [InlineData(5500, 103.63)]
    public void Clause_3_1_7_1_a_columns_moment_of_resistance_at_high_axial_load_follows_the_parabola_rectangle(double nEd, double expected)
    {
        // The rectangular block of 3.1.7(3) is a bending device: used on a column at high NEd it read 485.4, 515.2, 436.3, 331.7 and 128.9 kN·m
        // here, 1.2, 2.5, 4.8, 9.3 and 24 % over. The values below are 3.1.7(1)'s diagram integrated numerically, in 10⁵ strips over the
        // compressed depth with the strain compatible at each, the bars' concrete taken out, outside Lapin: a 500 mm square C30/37 section,
        // 8 H20 (2513 mm², half at each face, 46 mm from it), B500, γc = 1.5, γs = 1.15. The neutral axis x is 0.38 h, 0.60 h, 0.77 h and 0.95 h
        // at the first four loads, inside the section (the block was over there too), and 1.49 h at 5500 kN, where the strain pivots on 2 ‰ at 3h/7.
        const double asBars = 8 * Math.PI * 0.010 * 0.010;
        var mr = ConcreteDesign.MomentResistance(nEd, 0.5, 0.5, C30Jrc.Edge, asBars, C30Jrc);
        Assert.NotNull(mr);
        Assert.InRange(mr!.Value, expected - 0.05, expected + 0.05);
    }

    [Fact]
    public void Clause_6_1_the_axial_limit_of_a_section_is_the_concrete_less_the_bars_at_2_permille_plus_the_bars()
    {
        // x → ∞ is the whole section at εc2 = 2 ‰: (0.25 − 0.0025133) · 20 000 + 0.0025133 · min(434 783, 0.002 · 200·10⁶) = 4949.73 + 1005.31
        // = 5955.0 kN of the JRC column's section and bars. A little under it the resistance is small and positive (28.4 kN·m at 5900 kN, from
        // the same numerical integration as the loads above, x = 3.8 h), past it there is none.
        const double asBars = 8 * Math.PI * 0.010 * 0.010;
        var near = ConcreteDesign.MomentResistance(5900, 0.5, 0.5, C30Jrc.Edge, asBars, C30Jrc);
        Assert.NotNull(near);
        Assert.Equal(28.4, near!.Value, 1);
        Assert.Null(ConcreteDesign.MomentResistance(5955.1, 0.5, 0.5, C30Jrc.Edge, asBars, C30Jrc));
    }

    [Theory]
    [InlineData(7999.93, 0.08155)]
    [InlineData(7999.999, 0.00117)]
    public void Clause_6_1_a_load_just_under_the_axial_limit_has_its_neutral_axis_far_beyond_the_section(double nEd, double expected)
    {
        // Bisecting x only in 1 µm … 1 km returned the moment at 1 km, 0.1665 kN·m for 7999.93 kN, though N has not reached the load there.
        // A 500 mm square C25/30 section with 1 % steel (As = 100 cm², d2 = 46 mm) has the limit
        // 0.24 · 16 667 + 0.01 · min(434 783, 0.002 · 200·10⁶) = 4000 + 4000 = 8000 kN. The moments are the same numerical integration as
        // the loads above gives, with the neutral axis x at 2041 m and 142 860 m.
        var mr = ConcreteDesign.MomentResistance(nEd, 0.5, 0.5, 0.046, 0.01, C25);
        Assert.NotNull(mr);
        Assert.InRange(mr!.Value, expected - 0.0002, expected + 0.0002);
    }

    [Fact]
    public void Table_3_1_the_diagrams_strains_and_exponent_by_fck()
    {
        // Up to C50/60 εc2 = 2.0 ‰, εcu2 = 3.5 ‰, n = 2.0; above, 3.1.7's (3.14)–(3.16) with fck = 70: εc2 = 2.0 + 0.085 · 20^0.53 = 2.4159 ‰,
        // εcu2 = 2.6 + 35 · 0.2⁴ = 2.656 ‰, n = 1.4 + 23.4 · 0.2⁴ = 1.43744; C90/105 and its 2.6 ‰, 2.6 ‰ and 1.4 are the table's last.
        Assert.Equal((0.002, 0.0035, 2.0), (C25.EpsC2, C25.EpsCu2, C25.ExpN));
        var c70 = new ConcreteValues(70e6);
        Assert.Equal(0.0024159, c70.EpsC2, 7);
        Assert.Equal(0.002656, c70.EpsCu2, 9);
        Assert.Equal(1.43744, c70.ExpN, 9);
        var c90 = new ConcreteValues(90e6);
        Assert.Equal(0.0026005, c90.EpsC2, 7);
        Assert.Equal(0.0026, c90.EpsCu2, 9);
        Assert.Equal(1.4, c90.ExpN, 9);
    }

    [Theory]
    [InlineData(1500, 536.35)]
    [InlineData(5500, 772.15)]
    public void Clause_3_1_7_1_a_high_strength_columns_moment_of_resistance_takes_the_diagram_of_its_class(double nEd, double expected)
    {
        // The same 500 mm square section and 8 H20 in C70/85 (fcd = 46 667 kN/m², εc2 = 2.416 ‰, εcu2 = 2.656 ‰, n = 1.437), integrated numerically
        // outside Lapin as the C30/37 values above are: x is 0.23 h at 1500 kN, and 0.71 h at 5500 kN.
        var c70 = new ConcreteValues(70e6) { Cover = 0.028, Bar = 0.020, Stirrup = 0.008 };
        var mr = ConcreteDesign.MomentResistance(nEd, 0.5, 0.5, c70.Edge, 8 * Math.PI * 0.010 * 0.010, c70);
        Assert.NotNull(mr);
        Assert.InRange(mr!.Value, expected - 0.05, expected + 0.05);
    }

    [Fact]
    public void Wood_Armer_moments_for_slabs()
    {
        // No twist: the moments themselves, the bottom's positive.
        Assert.Equal((10.0, 5.0, 0.0, 0.0), ConcreteDesign.WoodArmer(10, 5, 0));
        // mx = my = 10, mxy = 4: bottom 14, 14; top mx − 4 > 0, so x 0 and y 10 − 16/10 > 0: none.
        Assert.Equal((14.0, 14.0, 0.0, 0.0), ConcreteDesign.WoodArmer(10, 10, 4));
        // mx = 10, my = −5, mxy = 5: bottom 15, 0; top: mx − 5 > 0, so x 0 and y −5 − 25/10 = −7.5: 7.5 on top in y.
        Assert.Equal((15.0, 0.0, 0.0, 7.5), ConcreteDesign.WoodArmer(10, -5, 5));
        // mx = 10, my = −20, mxy = 5: bottom: my + 5 < 0, so y 0 and x 10 + 25/20 = 11.25; top x 10 − 5 > 0 → 0, y −20 − 2.5 → 22.5.
        Assert.Equal((11.25, 0.0, 0.0, 22.5), ConcreteDesign.WoodArmer(10, -20, 5));
    }

    [Fact]
    public void A_concrete_beams_checks_give_its_reinforcement()
    {
        // The 300 × 500 beam simply supported over 6 m with q = 33.33 kN/m: M = 150 kN·m at mid-span, V = 100 kN at the ends.
        var q = 8 * 150 / 36.0;
        var m = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6);
        var (cs, need) = ConcreteMembers.Check(m, [Set(6, _ => 0, x => q * x * (6 - x) / 2, x => q * (3 - x))]);
        // As = 8.2511 cm² (the 150 kN·m of the 6.1 test above, αcc = 1.0).
        Assert.Equal(8.2511, need.Bottom * 1e4, 3);
        Assert.Equal(1.8166, need.Top * 1e4, 3);
        Assert.Equal((need.Bottom + need.Top) / (0.04 * 0.15), Get(cs, "concrete.bending").Utilisation, 6);
        // L/d = 6/0.454 = 13.216 against 7.16a with ρ = 8.2511/(300·454) = 0.0060580 > ρ0 = 0.005: 11 + 1.5·5·0.005/0.0060580 = 17.1902.
        Assert.Equal(6 / 0.454 / 17.1902, Get(cs, "concrete.deflection").Utilisation, 4);
        // V = 100 kN > VRd,c = 67.66 kN: Asw/s = 100/(0.4086·434 783·2.5) = 2.2516 cm²/m < the minimum 2.4.
        Assert.Equal(2.4, need.Stirrups * 1e4, 6);
    }

    [Fact]
    public void Crack_control_is_not_verified_with_quasi_permanent_axial_tension_or_invalid_depth()
    {
        // EN 1992-1-1 7.3.4: the cracked section is bending-only. Axial tension (N = 500 kN, Mz = 1 kN·m) can crack a
        // 300 × 500 C25 beam whose gross tensile stress is 500/0.15 + 6·1/(0.3·0.25) = 3.41 MPa > fctm 2.56 MPa;
        // the bending-only row must not pass it.
        var m = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6);
        var uls = Set(6, _ => 0, x => 150 * 4 * x * (6 - x) / 36, x => 0);
        var tension = new ForceSet("slsq", "SLS quasi-permanent",
            Enumerable.Range(0, 21).Select(i => new Section(6.0 * i / 20, 500, 0, 0, 0, 0, 1)).ToList(), 6);
        var (checks, _) = ConcreteMembers.Check(m, [uls], [tension], "XC2");
        var crack = Get(checks, "concrete.crack");
        Assert.False(crack.Done);
        Assert.Equal(500, V(crack, "N tension"), 9);
        Assert.Contains("not verified", crack.Note);
        // An invalid effective depth (H = 40 mm < cover + stirrup + half a bar = 46 mm) with a real quasi-permanent
        // moment is not verified either; only a genuine zero-moment case keeps the passing zero row.
        var shallow = new ConcreteMember(0.3, 0.04, 6, false, C25, 6, 6);
        var (bad, _) = ConcreteMembers.Check(shallow, [Set(6, _ => 0, _ => 0, _ => 0)],
            [new ForceSet("slsq", "SLS quasi-permanent",
                Enumerable.Range(0, 21).Select(i => new Section(6.0 * i / 20, 0, 0, 0, 0, 0, 100)).ToList(), 6)], "XC2");
        var badCrack = Get(bad, "concrete.crack");
        Assert.False(badCrack.Done);
        Assert.Equal(-6, V(badCrack, "d"), 3);
        Assert.Contains("not verified", badCrack.Note);
        // The same invalid section with no quasi-permanent moment must not turn into a passing zero row.
        var (badNone, _) = ConcreteMembers.Check(shallow, [Set(6, _ => 0, _ => 0, _ => 0)],
            [new ForceSet("slsq", "SLS quasi-permanent",
                Enumerable.Range(0, 21).Select(i => new Section(6.0 * i / 20, 0, 0, 0, 0, 0, 0)).ToList(), 6)], "XC2");
        var badNoneCrack = Get(badNone, "concrete.crack");
        Assert.False(badNoneCrack.Done);
        Assert.Equal(-6, V(badNoneCrack, "d"), 3);
        Assert.Contains("not verified", badNoneCrack.Note);
        var (none, _) = ConcreteMembers.Check(m, [uls],
            [new ForceSet("slsq", "SLS quasi-permanent",
                Enumerable.Range(0, 21).Select(i => new Section(6.0 * i / 20, 0, 0, 0, 0, 0, 0)).ToList(), 6)], "XC2");
        var noneCrack = Get(none, "concrete.crack");
        Assert.True(noneCrack.Done);
        Assert.Contains("No station had a quasi-permanent moment", noneCrack.Note);
    }

    [Fact]
    public void Sls_checks_report_weak_axis_bending_and_nonfinite_steel_as_not_verified()
    {
        // A horizontal beam with only My has no strong-axis Mz to read; neither SLS check may call it a completed zero.
        var m = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6);
        var uls = Set(6, _ => 0, x => 150 * 4 * x * (6 - x) / 36, x => 0);
        var weak = new ForceSet("slsq", "SLS quasi-permanent",
            Enumerable.Range(0, 21).Select(i => new Section(6.0 * i / 20, 0, 0, 0, 0, 12, 0)).ToList(), 6);
        var (checks, _) = ConcreteMembers.Check(m, [uls], [weak], "XC2");
        var crack = Get(checks, "concrete.crack");
        Assert.False(crack.Done);
        Assert.Equal(12, V(crack, "My"), 9);
        Assert.Contains("Weak-axis bending", crack.Note);
        var defl = Get(checks, "concrete.deflectionCalc");
        Assert.False(defl.Done);
        Assert.Equal(12, V(defl, "My"), 9);
        Assert.Contains("Weak-axis bending", defl.Note);
        // With Mz also present, the check still covers only the strong axis, so a significant My cannot pass either row.
        var biaxial = new ForceSet("slsq", "SLS quasi-permanent",
            Enumerable.Range(0, 21).Select(i => new Section(6.0 * i / 20, 0, 0, 0, 0, 12, 1)).ToList(), 6);
        var (both, _) = ConcreteMembers.Check(m, [uls], [biaxial], "XC2");
        var bothCrack = Get(both, "concrete.crack");
        Assert.False(bothCrack.Done);
        Assert.Equal(12, V(bothCrack, "My"), 9);
        Assert.Contains("Weak-axis bending", bothCrack.Note);
        var bothDefl = Get(both, "concrete.deflectionCalc");
        Assert.False(bothDefl.Done);
        Assert.Equal(12, V(bothDefl, "My"), 9);
        Assert.Contains("Weak-axis bending", bothDefl.Note);
        // The design helpers reject nonfinite steel instead of propagating it into a passing utilisation.
        Assert.Null(ConcreteDesign.CrackWidth(0.3, 0.5, 0.454, 0.046, double.PositiveInfinity, 1.8e-4, 150, 0.036, 0.016, "XC2", C25));
        Assert.Null(ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, double.PositiveInfinity, 1.8e-4, 150, C25));
        Assert.Null(ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 8.25e-4, double.NaN, 150, C25));
    }

    [Fact]
    public void Crack_control_does_not_verify_after_a_demanded_face_has_no_usable_tension_steel()
    {
        // A rule pack with no minimum steel leaves the top face without bars when the ULS only needs sagging steel; the
        // quasi-permanent set then demands a hogging face, whose CrackWidth evaluation is rejected and must not be skipped.
        var zeroMin = C25 with { Ndp = new ConcreteNdp("zero-min-test", "test", AsMinRatio: 0, AsMinFloor: 0) };
        var m = new ConcreteMember(0.3, 0.5, 6, false, zeroMin, 6, 6);
        var uls = Set(6, _ => 0, x => 150 * 4 * x * (6 - x) / 36, x => 0);
        var quasi = new ForceSet("slsq", "SLS quasi-permanent",
            Enumerable.Range(0, 21).Select(i => { var x = 6.0 * i / 20; return new Section(x, 0, 0, 0, 0, 0, 60 * (x / 6) * (1 - x / 6) - 10); }).ToList(), 6);
        var (checks, _) = ConcreteMembers.Check(m, [uls], [quasi], "XC2");
        var crack = Get(checks, "concrete.crack");
        Assert.False(crack.Done);
        Assert.Contains("demanded station", crack.Note);
    }

    [Fact]
    public void Split_beam_and_unidentified_cantilever_deflection_are_not_verified()
    {
        var uls = Set(6, _ => 0, x => 33.33 * x * (6 - x) / 2, x => 33.33 * (3 - x));
        var quasi = Set(6, _ => 0, x => 20 * x * (6 - x) / 2, _ => 0);
        // A 6 m source beam split into two 3 m pieces: piece length alone would give a 12 mm limit and a false pass.
        var split = new ConcreteMember(0.3, 0.5, 3, false, C25, 3, 3) { SourceLength = 6 };
        var (sc, _) = ConcreteMembers.Check(split, [uls], [quasi], "XC2");
        var splitCalc = Get(sc, "concrete.deflectionCalc");
        Assert.False(splitCalc.Done);
        Assert.Equal(24, V(splitCalc, "limit"), 9);
        Assert.Contains("split into pieces", splitCalc.Note);
        // A cantilever whose model does not identify which end is restrained must not default to the i end.
        var cant = new ConcreteMember(0.3, 0.5, 3, false, C25, 3, 3, 2, "cantilever") { CantileverRootKnown = false };
        var (cc, _) = ConcreteMembers.Check(cant, [uls], [quasi], "XC2");
        var cantCalc = Get(cc, "concrete.deflectionCalc");
        Assert.False(cantCalc.Done);
        Assert.Contains("restrained end is not identified", cantCalc.Note);
    }

    [Fact]
    public void A_completed_calculated_deflection_governs_over_the_span_depth_row()
    {
        var span = new Check("concrete.deflection", "Deflection (span/depth)", "EN 1992-1-1 7.4.2", 1.2, [], "info");
        var calc = new Check("concrete.deflectionCalc", "Deflection (by calculation)", "EN 1992-1-1 7.4.3", 0.8, [], "info");
        var pass = new MemberDesign(0, "m", "s", "B1", "concrete", "C25/30", "beam", null, [span, calc], null, []);
        Assert.Equal("concrete.deflectionCalc", pass.Governing?.Key);
        Assert.Equal(0.8, pass.Utilisation, 9);
        var pending = new MemberDesign(0, "m", "s", "B1", "concrete", "C25/30", "beam", null, [span, calc with { Done = false }], null, []);
        Assert.Equal("concrete.deflection", pending.Governing?.Key);
        Assert.Equal(1.2, pending.Utilisation, 9);
    }

    [Fact]
    public void Stirrups_in_zones_are_checked_where_each_zone_lies()
    {
        // The 300 × 500 C25 beam over 6 m with q = 90 kN/m: V = 270 kN at the ends, 90 kN at 2 m and 4 m.
        // The type's stirrups: Ø8 in zones of a third each at 100/200/100 mm (uniform step 150 mm, unused in zones).
        // Asw/s given: 2·π·8²/4/100 = 10.053 cm²/m at the ends, 5.0265 cm²/m in the middle.
        // Needed at the ends: VEd = 270 kN ≤ VRd,max(2.5) = 380.42 kN, so cot θ = 2.5: 270/(0.4086·434 783·2.5) = 6.0794 cm²/m: 6.0794/10.053 = 0.60474.
        // In the middle: VEd ≤ 90 kN ≤ VRd,c = 96.67 kN (ρl = 24.476/(300·454) = 1.797 %: 0.12·1.6637·(100·0.01797·25)^(1/3) = 0.70976 MPa):
        // the minimum 2.4 cm²/m: 2.4/5.0265 = 0.47747. The ends govern: 0.60474. Read at the uniform 150 mm it was 6.0794/6.7021 = 0.907.
        var type = new System.Text.Json.Nodes.JsonObject
        {
            ["enabled"] = true, ["diameter"] = 0.008, ["mode"] = "zones", ["step"] = 0.15,
            ["zones"] = new System.Text.Json.Nodes.JsonArray(
                new System.Text.Json.Nodes.JsonObject { ["share"] = 1.0 / 3, ["step"] = 0.1 },
                new System.Text.Json.Nodes.JsonObject { ["share"] = 1.0 / 3, ["step"] = 0.2 },
                new System.Text.Json.Nodes.JsonObject { ["share"] = 1.0 / 3, ["step"] = 0.1 }),
        };
        var layout = StirrupLayout.From(type);
        var zones = layout.Along(6).Select(z => new StirrupZone(z.From, z.To, layout.AswS(z.Step))).ToList();
        Assert.Equal(3, zones.Count);
        Assert.Equal(2, zones[0].To, 9);
        Assert.Equal(10.053, zones[0].AswS * 1e4, 3);
        Assert.Equal(2 * Math.PI * 0.008 * 0.008 / 4 / 0.2, zones[1].AswS, 12);
        var q = 90.0;
        var m = new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6) { ProvidedStirrups = zones };
        var (cs, _) = ConcreteMembers.Check(m, [Set(6, _ => 0, x => q * x * (6 - x) / 2, x => q * (3 - x))]);
        var pc = Get(cs, "concrete.stirrupsProvided");
        Assert.Equal(0.60474, pc.Utilisation, 4);
        Assert.Equal(6.0794, V(pc, "Asw/s required (0–2 m)"), 3);
        Assert.Equal(2.4, V(pc, "Asw/s required (2–4 m)"), 6);
        // A missing perFace takes the spec's default 3: 4·(3 − 1) = 8 bars Ø16 = 16.085 cm².
        var bars = ColumnBarLayout.From(new System.Text.Json.Nodes.JsonObject { ["enabled"] = true, ["diameter"] = 0.016 });
        Assert.Equal(8, bars.Count);
        Assert.Equal(16.085, bars.Area * 1e4, 3);
    }

    [Fact]
    public void Clause_6_1_6_6_3_2_6_3_3_a_C24_beam_column_in_service_class_1()
    {
        // C24 (EN 338:2016: fm,k 24, fc,0,k 21, fv,k 4.0, E0,05 7400 MPa), 100 × 200, 4 m, a medium-term combination (kmod 0.80), γM 1.3:
        // fm,d = 0.8·24/1.3 = 14.769 MPa, fc,0,d = 12.923 MPa, fv,d = 2.4615 MPa; kh = 1 at h = 200 mm.
        // M = 5 kN·m (a uniform load, V = 5 kN at the ends), N = −20 kN: σm = 5/(0.1·0.2²/6) = 7.5 MPa, σc = 1.0 MPa.
        var t = TimberDesign.Find("C24")!;
        var m = new TimberMember(0.1, 0.2, 4, t, 1, 4, 4);
        var q = 8 * 5 / 16.0;
        var cs = TimberDesign.Check(m, [Set(4, _ => -20, x => q * x * (4 - x) / 2, x => q * (2 - x)) with { Duration = "medium" }]);
        // 6.2.4: (σc/fc,0,d)² + σm/fm,d = (1/12.923)² + 7.5/14.769 = 0.51380.
        Assert.Equal(Math.Pow(1 / (0.8 * 21 / 1.3), 2) + 7.5 / (0.8 * 24 / 1.3), Get(cs, "timber.section").Utilisation, 6);
        // 6.1.7: τ = 1.5·5/(0.67·0.1·0.2) = 0.5597 MPa: 0.22738.
        Assert.Equal(0.22738, Get(cs, "timber.shear").Utilisation, 4);
        // 6.3.2: λz = 4/(0.1/√12) = 138.56, λrel,z = 138.56/π·√(21/7400) = 2.34960, k = 0.5[1 + 0.2(2.0496) + 2.3496²] = 3.4654, kc,z = 0.16632;
        // λrel,y = 1.17480, kc,y = 0.56194; eq. 6.24 = 1.0/(0.16632·12.923) + 0.7·7.5/14.769 = 0.82071 (6.23: 0.64552).
        var b = Get(cs, "timber.buckling");
        Assert.Equal(0.16632, V(b, "kc,z"), 4);
        Assert.Equal(0.64552, V(b, "eq. 6.23"), 4);
        Assert.Equal(0.82071, b.Utilisation, 4);
        // 6.3.3: lef = 0.9 L = 3.6 m (Table 6.1, a uniform load); σm,crit = 0.78·0.1²·7400/(0.2·3.6) = 80.167 MPa, λrel,m = 0.54715 ≤ 0.75: kcrit = 1.
        var ltb = Get(cs, "timber.ltb");
        Assert.Equal(3.6, V(ltb, "lef"), 9);
        Assert.Equal(80.1667, V(ltb, "σm,crit"), 3);
        Assert.Equal(1, V(ltb, "kcrit"), 9);
        // kmod by duration and service class (Table 3.1), kdef (Table 3.2).
        Assert.Equal(0.6, TimberDesign.Kmod(1, "permanent"));
        Assert.Equal(0.9, TimberDesign.Kmod(2, "short"));
        Assert.Equal(0.9, TimberDesign.Kmod(3, "instantaneous"));
        Assert.Equal(2.0, TimberDesign.Kdef(3));
    }

    [Fact]
    public void CR_6_checks_of_a_brick_wall_by_hand()
    {
        // l = 3 m, t = 25 cm, h = 3 m, ρ2 = 0.75 (hef = 2.25 m), fk = 4.47 MPa, E = 4470 MPa, fb = 10 MPa, fvk0 = 0.20 MPa, γM = 2.2: fd = 2.0318 MPa.
        // At the foot N = 200 kN, V = 40 kN, M = 60 kN·m in plane, m = 1 kN·m/m out of plane.
        var w = new MasonryWall(3, 0.25, 3, 0.75, 4.47, 4470, 10, 0.20, 2.2, 2.2);
        var s = new WallSection(200, 40, 60, 1.0, 0);
        var cs = MasonryDesign.Check(w, [new WallForceSet("uls/x", "x", false, s, s, null)]);
        // CR 6 eq. 6.18: ea = max(t/30, hef/300, 10 mm) = 10 mm; ei = 1/(200/3) + 0.010 = 0.025 m ≥ 0.05 t; Φ = 1 − 2·0.025/0.25 = 0.8;
        // NRd = 0.8·3·0.25·2031.8 = 1219.09 kN (eq. 6.16): 0.16406.
        var foot = Get(cs, "masonry.vertical.foot");
        Assert.Equal(0.8, V(foot, "Φ"), 9);
        Assert.Equal(1219.09, V(foot, "NRd"), 1);
        // EN 1996-1-1 Annex G: λ = 2.25/0.25·√(4.47/4470) = 0.28460; A1 = 0.8; u = (0.28460 − 0.063)/(0.73 − 1.17·0.1) = 0.36151; Φm = 0.8·e^(−u²/2) = 0.74940.
        Assert.Equal(0.74940, V(Get(cs, "masonry.vertical.middle"), "Φm"), 4);
        // Shear (eq. 4.4a): e = 60/200 = 0.3 ≤ l/6, lc = 3 m; σd = 0.26667 MPa, fvk = 0.20 + 0.4·0.26667 = 0.30667 ≤ 0.065·10; VRd = 0.30667/2.2·250·3000 = 104.545 kN: 0.38261.
        Assert.Equal(1150.0 / 11, V(Get(cs, "masonry.shear"), "VRd"), 3);
        Assert.Equal(0.38261, Get(cs, "masonry.shear").Utilisation, 4);
        // Bending in plane: x = 200/(0.85·2031.8·0.25) = 0.46322 m; MRd = 200(3 − 0.46322)/2 = 253.678 kN·m: 0.23652.
        Assert.Equal(253.678, V(Get(cs, "masonry.bending"), "MRd"), 2);
        // A large eccentricity: e = 1.2 m > l/6, lc = 3(1.5 − 1.2) = 0.9 m.
        Assert.Equal(0.9, MasonryDesign.CompressedLength(3, 100, 120), 9);
    }

    [Fact]
    public void Annex_A_method_1_interaction_of_the_same_HEB_200_column()
    {
        // EN 1993-1-1 Annex A (Tables A.1, A.2; the ECCS manual's Tables 3.13–3.15), class 1, laterally restrained (not susceptible: χLT = 1):
        // Ncr,y = π²EIy/L² = 7378.52 kN, Ncr,z = 2594.66 kN; μy = (1 − N/Ncr,y)/(1 − χy N/Ncr,y) = 0.99169, μz = 0.92014;
        // wy = 642.5/569.6 = 1.12798, wz = min(305.8/200.3, 1.5) = 1.5; npl = 500/1835.35 = 0.27243;
        // Cmy,0 = 0.79 + 0.21·0 + 0.36(0 − 0.33)·500/7378.52 = 0.78195 (ψ = 0); λmax = λ̄z = 0.84105;
        // Cyy = 1 + (wy − 1)[(2 − 1.6/wy Cmy² λmax − 1.6/wy Cmy² λmax²) npl] = 1.02291; Czy = 1 + (wy − 1)[(2 − 14 Cmy² λmax²/wy⁵) npl] = 0.95412;
        // kyy = Cmy μy/(1 − N/Ncr,y)/Cyy = 0.81319; kzy = Cmy μz/(1 − N/Ncr,y)/Czy · 0.6√(wy/wz) = 0.42089;
        // eq. 6.61 = 500/(0.88477·1835.35) + 0.81319·30/150.99 = 0.46948; eq. 6.62 = 500/(0.63642·1835.35) + 0.42089·30/150.99 = 0.51169.
        var m = new SteelMember(Heb200, Heb200P, 235e6, 210e9, 4, 4, 4, 0);
        Assert.Equal("A", m.Method);
        var i = Get(SteelDesign.Check(m, [Set(4, _ => -500, x => 30 * (1 - x / 4), _ => -7.5)]), "steel.interaction");
        Assert.Contains("Annex A", i.Clause);
        Assert.Equal(0.99169, V(i, "μy"), 4);
        Assert.Equal(0.781950, V(i, "Cmy"), 5);
        Assert.Equal(1.02291, V(i, "Cyy"), 4);
        Assert.Equal(0.81319, V(i, "kyy"), 4);
        Assert.Equal(0.42089, V(i, "kzy"), 4);
        Assert.Equal(0.46948, V(i, "eq. 6.61"), 4);
        Assert.Equal(0.51169, i.Utilisation, 4);
        // Table A.2: a simple span's uniform load 1 + 0.03 N/Ncr, its mid-span point load 1 − 0.18 N/Ncr.
        var udl = MomentShape.Of(Set(4, _ => 0, x => x * (4 - x), _ => 0), 5);
        Assert.Equal(1 + 0.03 * 0.1, SteelDesign.Cm0(udl, 0.1), 9);
        var point = MomentShape.Of(Set(4, _ => 0, x => x <= 2 ? x : 4 - x, _ => 0), 5);
        Assert.Equal(1 - 0.18 * 0.1, SteelDesign.Cm0(point, 0.1), 9);
    }
}
