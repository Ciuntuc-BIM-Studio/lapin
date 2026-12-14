using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// EN 1992-1-1 7.3.4 crack width with the cracked transformed section of the CCIP's "Worked Examples to Eurocode 2"
/// (The Concrete Centre, 2009), Appendix B "Serviceability limit state", printed pages 190-193: B2 the neutral axis at
/// SLS (p. 191-192) and B3 the SLS stresses in the concrete and reinforcement (B3.1 singly reinforced p. 193, B3.2 doubly
/// reinforced p. 193), and the beam of §4.1.5 (p. 99), whose 3 H25 bars (As = 1473 mm²) at d = 392 mm in a 300 × 450 mm
/// C30/37 beam give σs = 237 MPa under the quasi-permanent loads and a 0.3 mm limit (XC3).
/// </summary>
public class Ec2CrackControlCcipTests
{
    static readonly ConcreteValues C30 = new(30e6);

    [Fact]
    public void Appendix_B_B2_B3_1_stress_of_the_CCIP_beam_under_quasi_permanent_moments()
    {
        // CCIP §4.1.5, page 99: b = 300 mm, h = 450 mm, d = 392 mm, As = 1473 mm² (3 H25), C30/37; the quasi-permanent moment
        // is 184.4 × (30.2 + 0.3·11.5)/50.8 = 122.15 kN·m. The report's ss is 237 MPa, and its exposure XC3 gives wmax = 0.3 mm.
        var r = ConcreteDesign.CrackWidth(0.3, 0.45, 0.392, 0.058, 1473e-6, 0, 122.15, 0.045, 0.025, "XC3", C30)!;
        Assert.True(r.Cracked);
        // B2 (pp. 191-192), with the report's αe = Es/Ecm = 6.0908 and b in mm:
        // x = [−αe As + √((αe As)² + 2 b αe As d)]/b = 126.108 mm.
        var x = (-6.090770503457344 * 1473 + Math.Sqrt(Math.Pow(6.090770503457344 * 1473, 2) + 2 * 300 * 6.090770503457344 * 1473 * 392)) / 300;
        Assert.Equal(126.1084, r.X * 1000, 4);
        Assert.Equal(x, r.X * 1000, 4);
        // B3.1 (p. 193): σs = Mqp/[As (d − x/3)] = 122.15·10^6/[1473·(392 − 42.036)] = 236.96 MPa; the CCIP rounds the beam's
        // steel stress to 237 MPa from the SLS/ULS load ratio. Our cracked transformed section gives the same.
        var sigma = 122.15e6 / (1473 * (392 - x / 3));
        Assert.Equal(236.96, r.SigmaS / 1000, 2);
        Assert.Equal(sigma, r.SigmaS / 1000, 4);
        Assert.Equal(237, Math.Round(r.SigmaS / 1000), 0);
        // 7.3.4(3) eq. 7.11 with k2 = 0.5 in bending, c = 45 mm (35 mm cover + 10 mm link), φ = 25 mm, hc,ef = (h − x)/3:
        // 3.4·0.045 + 0.8·0.5·0.425·0.025/ρp,eff. The A7.1 Table C15 limit for 0.3 mm and 237 MPa calls for 20 mm bars
        // here, so the 25 mm bars are checked by calculation: wk = 0.252 mm ≤ wmax 0.3 mm (Table 7.1N, XC3).
        var hc = (0.45 - r.X) / 3;
        var rho = 1473e-6 / (0.3 * hc);
        Assert.Equal(hc, r.HcEff, 9);
        Assert.Equal(rho, r.RhoEff, 9);
        Assert.Equal(3.4 * 0.045 + 0.8 * 0.5 * 0.425 * 0.025 / rho, r.SrMax, 6);
        Assert.Equal(0.0003, r.Wmax, 12);
        Assert.Equal(0.2519, r.Wk * 1000, 4);
        Assert.True(r.Utilisation < 1);
        Assert.Equal(0.8397, r.Utilisation, 4);
    }

    [Fact]
    public void Appendix_B_B2_B3_2_doubly_reinforced_section_matches_the_reports_stresses()
    {
        // B2 (p. 192), the general formula with compression steel As2 = 400 mm² at d2 = 58 mm, b = 300 mm, d = 392 mm,
        // As = 1473 mm², αe = 6.0908:
        // x = [−(αe − 1)As2 − αe As + √(((αe − 1)As2 + αe As)² + 2b((αe − 1)As2 d2 + αe As d))]/b = 123.244 mm.
        // B3.2 (p. 193): σc = Mqp/[As2(d − d2)(αe − 1)(x − d2)/x + b x/2 (d − x/3)], σs = σc αe (d − x)/x.
        // At Mqp = 150 kN·m this gives σs = 290.963 MPa; Lapin's cracked transformed section (from If and the neutral axis)
        // gives the same steel stress and x.
        const double ae = 6.090770503457344;
        var x = (-(ae - 1) * 400 - ae * 1473 + Math.Sqrt(Math.Pow((ae - 1) * 400 + ae * 1473, 2) + 2 * 300 * ((ae - 1) * 400 * 58 + ae * 1473 * 392))) / 300;
        var sc = 150e6 / (400 * (392 - 58) * (ae - 1) * (x - 58) / x + 300 * x / 2 * (392 - x / 3));
        var sigma = sc * ae * (392 - x) / x;
        var r = ConcreteDesign.CrackWidth(0.3, 0.5, 0.392, 0.058, 1473e-6, 400e-6, 150, 0.045, 0.025, "XC3", C30)!;
        Assert.Equal(123.2436, r.X * 1000, 4);
        Assert.Equal(x, r.X * 1000, 4);
        Assert.Equal(290.963, r.SigmaS / 1000, 3);
        Assert.Equal(sigma, r.SigmaS / 1000, 4);
        Assert.Equal(0.0003, r.Wmax, 12);
        Assert.True(r.Wk > 0);
    }
}
