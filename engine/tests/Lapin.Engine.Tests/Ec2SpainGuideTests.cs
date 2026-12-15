using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// EN 1992-1-1 7.3 crack control and 7.4.3 calculated deflection against the Spanish "Guía de aplicación del Código
/// Estructural a la edificación: Hormigón Armado" (Ministerio de Vivienda y Agenda Urbana, October 2025), §7.1 "Control de
/// la fisuración", printed pages 103-110: Table 7.1.1.a (p. 104) for wmax by exposure class, eq. 7.8 (p. 108), eq. 7.10-7.11
/// (pp. 109-110) and eqs. 7.12-7.14 (p. 110) for sr,max and hc,ef; and eq. 7.5 (p. 107) for the cracked neutral axis xf;
/// and §7.2 "Control de flechas", printed pages 111-119: §7.2.1 limits (p. 111), §7.2.3 curvature interpolation
/// (pp. 116-118, eqs. 7.17-7.20) and §7.2.4 deferred creep deformation (p. 118-119, eqs. 7.21-7.22).
/// </summary>
public class Ec2SpainGuideTests
{
    static readonly ConcreteValues C25 = new(25e6);

    static ForceSet Moments(double l, double mz, string key = "uls/test") =>
        new(key, key == "slsq" ? "SLS quasi-permanent" : "test", Enumerable.Range(0, 21).Select(i => new Section(l * i / 20, 0, 0, 0, 0, 0, mz)).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_7_1_1_table_7_1_1_a_limits_by_exposure_class_and_a_guide_annex_profile()
    {
        // Table 7.1.1.a (page 104) [CodE, Tabla 27.2]: X0 and XC1 0.4 mm; XC2, XC3 and XC4 0.3 mm. These are also the
        // recommended EN values, so the default profile reads them without a national profile.
        Assert.Equal(0.4, ConcreteNdp.RecommendedProfile.WmaxOf("X0"), 12);
        Assert.Equal(0.4, ConcreteNdp.RecommendedProfile.WmaxOf("XC1"), 12);
        Assert.Equal(0.3, ConcreteNdp.RecommendedProfile.WmaxOf("XC2"), 12);
        Assert.Equal(0.3, ConcreteNdp.RecommendedProfile.WmaxOf("XC3"), 12);
        Assert.Equal(0.3, ConcreteNdp.RecommendedProfile.WmaxOf("XC4"), 12);
        // The guide's national values for the aggressive classes: XS1, XS2, XD1, XD2, XD3 and XA1 0.2 mm; XS3 and XA2
        // 0.1 mm. The recommended EN profile has 0.3 mm for them, so they are data of a Spanish annex profile.
        Assert.Equal(0.3, ConcreteNdp.RecommendedProfile.WmaxOf("XS1"), 12);
        // The guide profile itself, with its published numbers:
        var guide = new ConcreteNdp("test-guia-ce-7.1.1", "Test: Guía 7.1.1",
            WmaxXs1: 0.2, WmaxXs2: 0.2, WmaxXs3: 0.1, WmaxXd1: 0.2, WmaxXd2: 0.2, WmaxXd3: 0.2, WmaxXa1: 0.2, WmaxXa2: 0.1);
        Assert.Equal(0.2, guide.WmaxOf("XS1"), 12);
        Assert.Equal(0.2, guide.WmaxOf("XS2"), 12);
        Assert.Equal(0.1, guide.WmaxOf("XS3"), 12);
        Assert.Equal(0.2, guide.WmaxOf("XD1"), 12);
        Assert.Equal(0.2, guide.WmaxOf("XD2"), 12);
        Assert.Equal(0.2, guide.WmaxOf("XD3"), 12);
        Assert.Equal(0.2, guide.WmaxOf("XA1"), 12);
        Assert.Equal(0.1, guide.WmaxOf("XA2"), 12);
        Assert.Equal(0.4, guide.WmaxOf("XC1"), 12);
    }

    [Fact]
    public void Clause_7_1_4_crack_width_of_a_rectangular_section_and_the_guides_equations()
    {
        // A 300 × 500 mm C25/30 beam, d = 454 mm (30 mm cover + 8 mm link + 16/2 mm bar), As = 1000 mm², c = 38 mm to the
        // bar surface, φ = 16 mm, under Mqp = 100 kN·m; the project's exposure class XC2 gives wmax = 0.3 mm (Table 7.1.1.a).
        // Mcr = fctm b h²/6 = 2.565·0.3·0.5²/6 = 32.06 kN·m (eq. 7.10), so the section is cracked.
        var c = C25;
        var r = ConcreteDesign.CrackWidth(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 100, 0.038, 0.016, "XC2", c)!;
        Assert.True(r.Cracked);
        Assert.Equal(32.062049, r.Mcr, 5);
        Assert.Equal(0.0003, r.Wmax, 12);
        // Eq. 7.5 (page 107): xf = n ρ d (√(1 + 2/(n ρ)) − 1), n = Es/Ecm = 6.35409, ρ = As/(b d) = 0.0073423; xf = 119.106 mm.
        var n = 200e6 / c.Ecm;
        var rhoFull = 1000e-6 / (0.3 * 0.454);
        var xf = n * rhoFull * 0.454 * (Math.Sqrt(1 + 2 / (n * rhoFull)) - 1);
        Assert.Equal(0.119106, r.X, 6);
        Assert.Equal(xf, r.X, 9);
        // Eq. 7.14 (page 110): hc,ef = min(2.5(h − d), (h − x)/3) = min(2.5·0.046 = 0.115, (0.5 − 0.119106)/3 = 0.126965)
        // = 0.115 m; ρp,eff = As/(b hc,ef) = 1000/(300·115) = 2.8986 %.
        Assert.Equal(0.115, r.HcEff, 9);
        Assert.Equal(1000e-6 / (0.3 * 0.115), r.RhoEff, 9);
        // Eq. 7.13 (page 110): sr,max = 3.4c + 0.17 φ b hc,ef/As = 3.4·38 + 0.17·16·300·115/1000 = 129.2 + 93.84 = 223.04 mm
        // (the simplified eq. 7.12 with hc,ef = h/4 gives 225.2 mm; Lapin uses the precise eq. 7.13).
        var sr = 3.4 * 0.038 + 0.17 * 0.016 * (0.3 * 0.115) / 1000e-6;
        Assert.Equal(0.22304, sr, 6);
        Assert.Equal(sr, r.SrMax, 9);
        // Eq. 7.11 (page 110, [CodE A19 7.3.4]): εsm − εcm = [σs − kt fctm/ρp,eff (1 + αe ρp,eff)]/Es ≥ 0.6 σs/Es. The steel
        // stress of the cracked section is 241.372 MPa; with kt = 0.4, fctm = 2.56496 MPa and αe = 6.35409:
        // (241.372 − 0.4·2.565/0.028986·(1 + 6.35409·0.028986))/200000 = 0.99728e-3, above the 0.72412e-3 floor.
        var sigma = (r.SigmaS / 1000);
        var eps = (sigma * 1000 - 0.4 * (c.Fctm * 1000 / r.RhoEff) * (1 + n * r.RhoEff)) / 200e6;
        Assert.Equal(241.372, sigma, 3);
        Assert.Equal(0.99728e-3, eps, 8);
        Assert.Equal(eps, r.EpsDiff, 9);
        Assert.Equal(0.72412e-3, 0.6 * sigma * 1000 / 200e6, 8);
        // Eq. 7.8 (page 108): wk = sr,max (εsm − εcm) = 223.04·0.99728e-3 = 0.22243 mm ≤ wmax 0.3 mm; utilisation 0.741446.
        Assert.Equal(0.22243, r.Wk * 1000, 5);
        Assert.Equal(0.22243388 / 0.3, r.Utilisation, 6);
        Assert.Equal(r.Wk * 1000 / 0.3, r.Utilisation, 12);
        // Under Mcr (30 kN·m < 32.06 kN·m) the section is uncracked: wk 0, no utilisation.
        var uncracked = ConcreteDesign.CrackWidth(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 30, 0.038, 0.016, "XC2", c)!;
        Assert.False(uncracked.Cracked);
        Assert.Equal(0, uncracked.Wk, 12);
        Assert.Equal(0, uncracked.Utilisation, 12);
    }

    [Fact]
    public void Clause_7_1_4_the_members_crack_check_reads_the_quasi_permanent_combination_and_exposure()
    {
        // Same section as above in a 6 m beam: ULS M = 150 kN·m gives K = 150/(0.3·0.454²·25 000) = 0.097033,
        // z = 0.454·(0.5 + √(0.25 − 0.097033/1.33333)) = 0.41813 m and As,required = 150/(434 783·0.41813) = 825.11 mm²
        // (above As,min = 0.26·2.56496/500·0.3·0.454 = 181.66 mm², which is also the top bars the bending check keeps).
        // The quasi-permanent Mqp = 100 kN·m gives, with 825.11 mm² tension at d = 454 mm and 181.66 mm² top at d2 = 46 mm,
        // x = 108.1065 mm, σs = 290.197 MPa, wk = 0.29246 mm and 0.97487 utilisation under XC2's 0.3 mm.
        var beam = new ConcreteMember(0.3, 0.5, 6.0, false, C25, 6.0, 6.0);
        var uls = Moments(6.0, 150);
        var (checks, need) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 100, "slsq")], "XC2");
        Assert.Equal(825.11, need.Bottom * 1e6, 2);
        Assert.Equal(181.66, need.Top * 1e6, 2);
        var crack = Get(checks, "concrete.crack");
        Assert.Equal("slsq", crack.Combination);
        Assert.Equal(100, V(crack, "Mqp"), 6);
        Assert.Equal(0.3, V(crack, "wmax"), 12);
        Assert.Equal(0.29246, V(crack, "wk"), 5);
        Assert.Equal(0.97487, crack.Utilisation, 5);
        Assert.Equal(290.197, V(crack, "σs"), 3);
        Assert.Equal(108.1065, V(crack, "x"), 4);
        Assert.Equal(115, V(crack, "hc,ef"), 3);
        Assert.Equal(2.3916, V(crack, "ρp,eff"), 3);
        Assert.Equal(242.930, V(crack, "sr,max"), 3);
        Assert.Equal(1.2039, V(crack, "εsm−εcm"), 4);
        // The same beam under XC1 reads 0.4 mm (Table 7.1.1.a), and under a Spanish profile XS1 0.2 mm: wk stays 0.29246 mm,
        // the utilisation becomes 0.73116 and 1.46231, failing at 0.2 mm.
        var (xc1, _) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 100, "slsq")], "XC1");
        Assert.Equal(0.4, V(Get(xc1, "concrete.crack"), "wmax"), 12);
        Assert.Equal(0.73116, Get(xc1, "concrete.crack").Utilisation, 5);
        var guide = new ConcreteNdp("test-guia-ce-xs1", "Test: Guía XS1", WmaxXs1: 0.2);
        var (xs1, _) = ConcreteMembers.Check(beam with { C = C25 with { Ndp = guide } }, [uls], [Moments(6.0, 100, "slsq")], "XS1");
        Assert.Equal(0.2, V(Get(xs1, "concrete.crack"), "wmax"), 12);
        Assert.Equal(1.46231, Get(xs1, "concrete.crack").Utilisation, 5);
        Assert.True(Get(xs1, "concrete.crack").Utilisation > 1);
        // Without a quasi-permanent combination there is no crack check to report.
        var (noSlqs, _) = ConcreteMembers.Check(beam, [uls], [], "XC2");
        Assert.DoesNotContain(noSlqs, c => c.Key == "concrete.crack");
    }

    [Fact]
    public void Clause_7_1_4_wide_bar_spacing_uses_equation_7_14_not_7_11()
    {
        // EN 1992-1-1 7.3.4(3) / guide eq. 7.15 (p. 110): when the implied bar spacing exceeds 5(c + φ/2),
        // sr,max = 1.3(h − x). A 250 mm C25 slab strip (b = 1 m), 20 mm cover, 8 mm links, 20 mm bars,
        // As = 1560.11 mm²/m and Mqp = 91 kN·m/m imply s = 1.0·π·0.02²/(4·1560.11e-6) = 201.37 mm > 5(28 + 10) = 190 mm.
        var c = new ConcreteValues(25e6, Cover: 0.02, Bar: 0.02, Stirrup: 0.008);
        var r = ConcreteDesign.CrackWidth(1.0, 0.25, 0.212, 0.038, 1560.11e-6, 0, 91, 0.028, 0.02, "XC2", c)!;
        Assert.True(r.Cracked);
        Assert.Equal(201.37, r.Spacing * 1000, 2);
        Assert.True(r.WideSpacing);
        // The cracked transformed section gives x = 55.672 mm, so sr,max = 1.3(250 − 55.672) = 252.626 mm;
        // eq. 7.11 would give 236.368 mm. εsm − εcm = 1.26207e-3 gives wk = 0.31883 mm, above XC2's 0.3 mm;
        // eq. 7.11's 0.29831 mm would wrongly pass.
        Assert.Equal(252.626, r.SrMax * 1000, 3);
        Assert.Equal(0.31883, r.Wk * 1000, 5);
        Assert.Equal(0.31883 / 0.3, r.Utilisation, 4);
        Assert.True(r.Utilisation > 1);
    }

    [Fact]
    public void Clause_7_2_3_curvature_of_the_cracked_section_and_the_interpolation_factor()
    {
        // Guía §7.2.3, printed pages 116-118 (PDF pages 134-136), and EN 1992-1-1 7.4.3(3)(5): a 300 × 500 mm C25/30 beam,
        // d = 454 mm, d2 = 46 mm, As = 1000 mm², no compression steel, under M = 100 kN·m, with β = 0.5 (sustained loads) and
        // φ = 2 (the profile's indicative default). Ec,eff = Ecm/(1 + φ) = 31.4758/3 = 10.4919 GPa (eq. 7.20) and
        // αe = Es/Ec,eff = 19.0623; Mcr = fctm b h²/6 = 32.062 kN·m (eq. 7.10), so the section is cracked.
        // Transformed sections: uncracked y = 271.925 mm, Iu = 3.79589e-3 m⁴; cracked x = 184.919 mm, Ic = 2.01253e-3 m⁴.
        // ζ = 1 − β (Mcr/M)² = 1 − 0.5·(32.062/100)² = 0.948601 (eq. 7.19); κI = M/(Ec,eff Iu) = 0.00251091 1/m,
        // κII = M/(Ec,eff Ic) = 0.00473590 1/m and κ = ζ κII + (1 − ζ) κI = 0.00462154 1/m (eq. 7.18).
        var c = C25;
        var r = ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 100, c)!;
        Assert.True(r.Cracked);
        Assert.Equal(10491935.4, r.EcEff, 1);
        Assert.Equal(10491935.4, ConcreteDesign.EffectiveModulus(c, 2), 1);
        Assert.Equal(32.062049, r.Mcr, 5);
        Assert.Equal(0.003795893, r.InertiaUncracked, 9);
        Assert.Equal(0.184919, r.X, 6);
        Assert.Equal(0.002012526, r.InertiaCracked, 9);
        Assert.Equal(0.948601, r.Zeta, 5);
        Assert.Equal(0.00251091, r.CurvatureUncracked, 7);
        Assert.Equal(0.00473590, r.CurvatureCracked, 7);
        Assert.Equal(0.00462154, r.Curvature, 7);

        // On a simply supported 6 m span under a constant moment, eq. 7.17's deflection is κ L²/8: fI = 11.299 mm and
        // fII = 21.312 mm, so f = ζ fII + (1 − ζ) fI = 20.797 mm. The integrator produces the same value.
        var (f, at) = ConcreteDesign.DeflectionFromCurvature(_ => r.Curvature, 6.0);
        Assert.Equal(0.011299075, r.CurvatureUncracked * 36 / 8, 8);
        Assert.Equal(0.021311566, r.CurvatureCracked * 36 / 8, 8);
        Assert.Equal(0.020796936, f, 8);
        Assert.Equal(3.0, at, 2);

        // Below Mcr = 32.062 kN·m the section is uncracked: ζ = 0 and M = 20 kN·m gives κ = 20/(10.4919e6·3.79589e-3)
        // = 0.000502181 1/m, f = κ L²/8 = 2.25982 mm at mid-span. The same moment with φ = 0 gives Ec,eff = Ecm =
        // 31.4758 GPa, κ = 0.000190234 1/m and f = 0.85605 mm: Deff = the guide's §7.2.4 deferred creep, read through
        // Ec,eff (EN 1992-1-1 7.4.3(5) eq. 7.20 rather than a separate multiplication of the instantaneous deflection).
        var uncracked = ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 20, c)!;
        Assert.False(uncracked.Cracked);
        Assert.Equal(0, uncracked.Zeta, 12);
        Assert.Equal(0.000502181, uncracked.Curvature, 7);
        var (fu, _) = ConcreteDesign.DeflectionFromCurvature(_ => uncracked.Curvature, 6.0);
        Assert.Equal(0.002259815, fu, 8);
        var phi0 = c with { Ndp = new ConcreteNdp("test-guia-7.2.4-phi0", "Test: Guía §7.2.4 φ = 0", Creep: 0) };
        var fast = ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 20, phi0)!;
        Assert.Equal(c.Ecm, fast.EcEff, 1);
        Assert.Equal(0.000190234, fast.Curvature, 7);
        var (fi, _) = ConcreteDesign.DeflectionFromCurvature(_ => fast.Curvature, 6.0);
        Assert.Equal(0.85605, fi * 1000, 3);
        Assert.True(fu > 2.5 * fi && fu < 3 * fi);
    }

    [Fact]
    public void Clause_7_2_1_the_members_deflection_check_reads_slsq_and_the_guides_creep_and_limits()
    {
        // Same 300 × 500 mm, 6 m beam as the crack member test: ULS M = 150 kN·m needs 825.11 mm² bottom and 181.66 mm²
        // top; the SLS quasi-permanent Mqp = 100 kN·m, with φ = 2 and β = 0.5, gives ζ = 0.948601, x = 166.039 mm,
        // Ec,eff = 10.4919 GPa, κ = 0.005124498 1/m and f = κ L²/8 = 23.0602 mm on the 6 m span. L/250 (Guía §7.2.1,
        // p. 111, and EN 1992-1-1 7.4.1(4)) is 24 mm, so the utilisation is 0.96084.
        var c = C25;
        var beam = new ConcreteMember(0.3, 0.5, 6.0, false, c, 6.0, 6.0);
        var uls = Moments(6.0, 150);
        var slsq = Moments(6.0, 100, "slsq");
        var (checks, need) = ConcreteMembers.Check(beam, [uls], [slsq], "XC2");
        Assert.Equal(825.11, need.Bottom * 1e6, 2);
        Assert.Equal(181.66, need.Top * 1e6, 2);
        var defl = Get(checks, "concrete.deflectionCalc");
        Assert.Equal("slsq", defl.Combination);
        Assert.Equal("SLS quasi-permanent", defl.CombinationName);
        Assert.Equal(23.0602, V(defl, "w"), 4);
        Assert.Equal(24.0, V(defl, "limit"), 3);
        Assert.Equal(0.96084, defl.Utilisation, 5);
        Assert.Equal(6.0, V(defl, "L"), 9);
        Assert.Equal(2.0, V(defl, "φ"), 6);
        Assert.Equal(0.5, V(defl, "β"), 6);
        Assert.Equal(10.4919, V(defl, "Ec,eff"), 4);
        Assert.Equal(32.06205, V(defl, "Mcr"), 5);
        Assert.Equal(166.0386, V(defl, "x"), 4);
        Assert.Equal(8.2511, V(defl, "As"), 4);
        Assert.Equal(100, V(defl, "Mqp"), 6);
        Assert.True(defl.Done);

        // §7.2.4 with φ = 0 (short-term): Ec,eff = Ecm = 31.4758 GPa, κ = 0.004028082 1/m and f = 18.1264 mm; the profile's
        // creep coefficient is what turns the instantaneous deflection into the deferred total.
        var fast = new ConcreteNdp("test-guia-7.2.4-member-phi0", "Test: Guía §7.2.4 member φ = 0", Creep: 0);
        var (fastChecks, _) = ConcreteMembers.Check(beam with { C = c with { Ndp = fast } }, [uls], [slsq], "XC2");
        Assert.Equal(18.1264, V(Get(fastChecks, "concrete.deflectionCalc"), "w"), 4);
        Assert.Equal(31.4758, V(Get(fastChecks, "concrete.deflectionCalc"), "Ec,eff"), 4);

        // §7.2.1's limit is an NDP choice: a profile with L/500 halves the limit to 12 mm and doubles the utilisation.
        var half = new ConcreteNdp("test-guia-7.2.1-L500", "Test: Guía §7.2.1 L/500", DeflectionLimit: 500);
        var (halfChecks, _) = ConcreteMembers.Check(beam with { C = c with { Ndp = half } }, [uls], [slsq], "XC2");
        Assert.Equal(12.0, V(Get(halfChecks, "concrete.deflectionCalc"), "limit"), 3);
        Assert.Equal(1.92169, Get(halfChecks, "concrete.deflectionCalc").Utilisation, 5);

        // A cantilever of 2.0 m with the same section and constant Mqp = 100 kN·m: κ L²/2 = 10.2490 mm from the fixed end,
        // against L/250 taken on twice the cantilever's length (2·2.0/250 = 16 mm), utilisation 0.64056.
        var cant = new ConcreteMember(0.3, 0.5, 2.0, false, c, 2.0, 2.0, 0.4, "cantilever");
        var (cantChecks, _) = ConcreteMembers.Check(cant, [uls], [slsq], "XC2");
        var cd = Get(cantChecks, "concrete.deflectionCalc");
        Assert.Equal(10.2490, V(cd, "w"), 4);
        Assert.Equal(16.0, V(cd, "limit"), 3);
        Assert.Equal(0.64056, cd.Utilisation, 5);

        // Without a quasi-permanent combination neither crack nor calculated deflection is reported.
        var (noSlqs, _) = ConcreteMembers.Check(beam, [uls], [], "XC2");
        Assert.DoesNotContain(noSlqs, x => x.Key == "concrete.deflectionCalc");
        Assert.Contains(noSlqs, x => x.Key == "concrete.deflection" && x.Clause.Contains("7.4.2"));
        // A quasi-permanent combination with no moment has nothing to integrate (a zero-deflection row, as crack width);
        // axial tension above solver noise is outside the bending-only section and leaves the row not verified.
        var (noMoment, _) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 0, "slsq")], "XC2");
        var nm = Get(noMoment, "concrete.deflectionCalc");
        Assert.True(nm.Done);
        Assert.Equal(0, nm.Utilisation, 12);
        Assert.Contains("No station had a quasi-permanent moment", nm.Note);
        var tension = new ForceSet("slsq/tension", "SLS quasi-permanent", Enumerable.Range(0, 21).Select(i =>
        {
            var x = 6.0 * i / 20;
            return new Section(x, 10, 0, 0, 0, 0, 100);
        }).ToList(), 6.0);
        var (tensed, _) = ConcreteMembers.Check(beam, [uls], [tension], "XC2");
        var td = Get(tensed, "concrete.deflectionCalc");
        Assert.False(td.Done);
        Assert.Equal(10, V(td, "N tension"), 6);
        Assert.Contains("Axial tension", td.Note);
    }
}
