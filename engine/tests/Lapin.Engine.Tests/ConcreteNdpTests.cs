using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete checks' EN 1992-1-1 nationally determined parameters as a named profile (docs/plan-fem.md §12.3): the
/// recommended one holds the values the checks have always had, and a project names another in its <c>analysisDesign</c>
/// (<c>analysis.setDesign concreteNdp</c>).
/// </summary>
public class ConcreteNdpTests
{
    static readonly ConcreteValues C25 = new(25e6);

    [Fact]
    public void The_recommended_profile_holds_the_values_the_checks_have_always_had()
    {
        var n = ConcreteNdp.RecommendedProfile;
        Assert.Equal("recommended", n.Name);
        Assert.Equal(0.18, n.Crdc, 12);              // VRd,c's CRd,c = 0.18/γc, 6.2.2(1)
        Assert.Equal(0.035, n.Vmin, 12);             // vmin = 0.035 k^1.5 √fck, 6.2.2(1) eq. 6.3N
        Assert.Equal(1.0, n.CotThetaMin, 12);        // 1 ≤ cot θ ≤ 2.5, 6.2.3(2)
        Assert.Equal(2.5, n.CotThetaMax, 12);
        Assert.Equal(0.6, n.Nu1Factor, 12);          // ν1 = 0.6(1 − fck/250), 6.2.3(3) eq. 6.6N
        Assert.Equal(250, n.Nu1Fck, 12);
        Assert.Equal(0.08, n.RhoWMin, 12);           // ρw,min = 0.08 √fck/fyk, 9.5N
        Assert.Equal(0.26, n.AsMinRatio, 12);        // As,min = max(0.26 fctm/fyk, 0.0013) bt d, 9.1N
        Assert.Equal(0.0013, n.AsMinFloor, 12);
        Assert.Equal(0.45, n.XuMax, 12);             // xu/d ≤ 0.45 without redistribution, 5.5(4)
        Assert.Equal(1.0, n.KSimple, 12);            // Table 7.4N: simple, end span, interior span, cantilever, flat slab
        Assert.Equal(1.3, n.KEnd, 12);
        Assert.Equal(1.5, n.KInterior, 12);
        Assert.Equal(0.4, n.KCantilever, 12);
        Assert.Equal(1.2, n.KFlat, 12);
        Assert.Equal(0.4, n.WmaxX0, 12);             // Table 7.1N: wmax X0 and XC1 0.4 mm, the rest 0.3 mm; XA classes taken as 0.3
        Assert.Equal(0.4, n.WmaxXc1, 12);
        Assert.Equal(0.3, n.WmaxXc2, 12);
        Assert.Equal(0.3, n.WmaxXc3, 12);
        Assert.Equal(0.3, n.WmaxXc4, 12);
        Assert.Equal(0.3, n.WmaxXd1, 12);
        Assert.Equal(0.3, n.WmaxXd2, 12);
        Assert.Equal(0.3, n.WmaxXd3, 12);
        Assert.Equal(0.3, n.WmaxXs1, 12);
        Assert.Equal(0.3, n.WmaxXs2, 12);
        Assert.Equal(0.3, n.WmaxXs3, 12);
        Assert.Equal(0.3, n.WmaxXa1, 12);
        Assert.Equal(0.3, n.WmaxXa2, 12);
        Assert.Equal(0.3, n.WmaxXa3, 12);
        Assert.Equal(0.3, n.WmaxOf("XC2"), 12);
        Assert.Equal(0.4, n.WmaxOf("xc1"), 12);
        Assert.Equal(0.3, n.WmaxOf(null), 12);       // the project's default exposure class, XC2
        Assert.Equal(0.8, n.K1, 12);                 // 7.3.4(3): k1 high-bond bars, k2 bending, k3 3.4, k4 0.425
        Assert.Equal(0.5, n.K2, 12);
        Assert.Equal(3.4, n.K3, 12);
        Assert.Equal(0.425, n.K4, 12);
        Assert.Equal(0.4, n.Kt, 12);                 // 7.3.4(2): kt 0.4 for long-term loads
        Assert.Equal(250, n.DeflectionLimit, 12);    // 7.4.1(4): L/250; 7.4.3(3): β 0.5 sustained; φ 2.0 indicative
        Assert.Equal(0.5, n.BetaLong, 12);
        Assert.Equal(2.0, n.Creep, 12);
        Assert.Equal(1.0, n.KOf("simple"), 12);
        Assert.Equal(1.3, n.KOf("end"), 12);
        Assert.Equal(1.5, n.KOf("interior"), 12);
        Assert.Equal(0.4, n.KOf("cantilever"), 12);
        Assert.Equal(1.2, n.KOf("flat"), 12);
        Assert.Equal(1.5, n.GammaC, 12);             // 2.4.2.4(1)
        Assert.Equal(1.15, n.GammaS, 12);
        Assert.Equal(1.0, n.AlphaCc, 12);            // 3.1.6(1)
        Assert.Null(n.LeverArmMax);                  // no cap on z: the block's own arm (issue #174, PR #184)
        // The sections' numbers are the same as with the literals: K' at αcc 0.85 the UK annex's 0.167, at 1.0 the 0.1968.
        Assert.Equal(0.1968, C25.KPrime, 9);
        Assert.Equal(0.16728, (C25 with { AlphaCc = 0.85 }).KPrime, 5);
        Assert.Equal(0.54, ConcreteDesign.Nu1(C25), 12);
        Assert.Equal(1.8166, ConcreteDesign.MinAs(0.3, 0.454, C25) * 1e4, 3);
        // The deflection values are today's numbers by default: the 6 m beam's calculated deflection under Mqp = 100 kN·m
        // is L/250's 24 mm against 23.06 mm (Ec,eff from φ = 2.0), unchanged by adding them.
        Assert.Equal(10.4919, ConcreteDesign.EffectiveModulus(C25, n.Creep) / 1e6, 4);
    }

    [Fact]
    public void The_recommended_profile_holds_6_2_2s_and_6_2_4s_values()
    {
        var n = ConcreteNdp.RecommendedProfile;
        Assert.Equal(0.15, n.SigmaCpK1, 12);            // k1 of 6.2.2(1) eq. 6.2a/b, σcp's coefficient in VRd,c
        Assert.Equal(1.0, n.AlphaCt, 12);               // αct of 3.1.6(2)P, fctd's coefficient
        Assert.Equal(0.4, n.FlangeShearK, 12);          // k of 6.2.4(6), the web–flange junction's k fctd
        Assert.Equal(2.0, n.CotThetaFCompression, 12);  // cot θf of a compression flange, 6.2.4(4)
        Assert.Equal(1.25, n.CotThetaFTension, 12);     // cot θf of a tension flange, 6.2.4(4)
        // fctd at C25/30 (3.1.6(2)P with fctk,0.05 = 0.7 fctm, Table 3.1): 1.0·1.79547/1.5 = 1.19698 MPa.
        Assert.Equal(1.19698, C25.Fctd, 5);
        // A profile that raises k moves the junction's limit with it: 0.5 fctd = 0.59849 MPa.
        var raised = C25 with { Ndp = ConcreteNdp.Register(new ConcreteNdp("test-flange-k-0.5", "Test: flange k 0.5", FlangeShearK: 0.5)) };
        Assert.Equal(0.59849, raised.Ndp.FlangeShearK * raised.Fctd, 5);
    }

    [Fact]
    public void The_recommended_profile_holds_9_8_2_1s_least_footing_bar_and_a_profile_may_raise_it()
    {
        // 9.8.2.1(1): φmin 8 mm recommended, where the Spanish guide (§9.6.1, p. 149) keeps 12 mm for a footing.
        Assert.Equal(8, ConcreteNdp.RecommendedProfile.FootingBarMin, 12);
        var guide = ConcreteNdp.Register(new ConcreteNdp("test-footing-12", "Test: footing bars of 12 mm", FootingBarMin: 12));
        Assert.Equal(12, guide.FootingBarMin, 12);
        Assert.Equal(8, ConcreteNdp.Of("no such annex").FootingBarMin, 12);
    }

    [Fact]
    public void A_project_that_names_no_profile_or_an_unknown_one_takes_the_recommended_one()
    {
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(null));
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(""));
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of("no such annex"));
        Assert.Equal(ConcreteNdp.RecommendedName, ConcreteNdp.Names[0]);
    }

    [Fact]
    public void Spains_profile_is_registered_beside_the_recommended_one_and_is_taken_by_its_name()
    {
        // GitHub issue 120: the es profile (the Código Estructural's Anejo 19) is a profile of the code's own registry, so a project
        // names it in analysisDesign and the settings list it after the recommended one; a name no profile has still reads the
        // recommended values.
        Assert.Equal(ConcreteNdp.RecommendedName, ConcreteNdp.Names[0]);
        Assert.Contains("es", ConcreteNdp.Names);
        var es = ConcreteNdp.Of("es");
        Assert.Equal("es", es.Name);
        Assert.NotSame(ConcreteNdp.RecommendedProfile, es);
        Assert.Equal(2.0, es.CotThetaMax, 12);
        Assert.Equal(2.5, ConcreteNdp.RecommendedProfile.CotThetaMax, 12);
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of("ES-not-a-profile"));
    }

    [Fact]
    public void Another_profile_changes_the_results_its_constants_hold()
    {
        // CRd,c doubled: at ρl = 2 %, k = 1.664, C25 the CRd,c term (0.12·1.664·(50)^(1/3) = 0.735 MPa) governs over vmin (0.376): 100.2 kN; doubled, 200.4.
        var doubled = ConcreteNdp.Register(new ConcreteNdp("test-double-crdc", "Test: CRd,c doubled", Crdc: 0.36));
        var (vrdc, _, vmin) = ConcreteDesign.VRdc(0.3, 0.454, 0.02 * 0.3 * 0.454, C25);
        var (vrdc2, _, vmin2) = ConcreteDesign.VRdc(0.3, 0.454, 0.02 * 0.3 * 0.454, C25 with { Ndp = doubled });
        Assert.Equal(vmin, vmin2, 12);
        Assert.Equal(2 * vrdc, vrdc2, 6);
        // ν1's 0.6 and 250 at another fck: C30 gives 0.6(1 − 30/250) = 0.528.
        Assert.Equal(0.528, ConcreteDesign.Nu1(new ConcreteValues(30e6)), 12);
        // K' at xu/d = 0.40: 1·1.0/1.5·0.8·0.40·(1 − 0.8·0.40/2) = 0.1792.
        var shallow = C25 with { Ndp = ConcreteNdp.Register(new ConcreteNdp("test-xu-0.40", "Test: xu/d = 0.40", XuMax: 0.40)) };
        Assert.Equal(0.1792, shallow.KPrime, 5);
    }

    [Fact]
    public void SetDesign_names_the_profiles_and_the_projects_own_gamma_c_still_wins()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        JsonObject Bending() => f.Session.Query("analysis.check", new JsonObject { ["id"] = t.Beams[0] })!["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending");
        double Kp() => (double)Bending()["values"]!.AsArray().Single(v => (string?)v!["name"] == "K'")!["value"]!;
        Assert.Equal(0.1968, Kp(), 4);

        // A test profile: xu/d 0.40, so K' would be 0.21504, and a γc of 9.9 the project does not override yet.
        ConcreteNdp.Register(new ConcreteNdp("test-ndp-xu-0.40", "Test: xu/d = 0.40, γc = 9.9", XuMax: 0.40, GammaC: 9.9));
        var opts = f.Session.Query("analysis.designOptions", [])!.AsObject();
        Assert.Contains("test-ndp-xu-0.40", opts["concreteNdp"]!.AsArray().Select(x => (string?)x));
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "test-ndp-xu-0.40" });
        Assert.Equal("test-ndp-xu-0.40", (string?)f.Session.Query("analysis.designOptions", [])!["project"]!["concreteNdp"]);
        // The profile's γc 9.9 in K' = 1·1/9.9·0.8·0.40·0.84 = 0.02715.
        Assert.Equal(0.0272, Kp(), 4);
        // The project's own γc wins over the profile's: 1·1/1.5·0.8·0.40·0.84 = 0.1792.
        f.Run("analysis.setDesign", new JsonObject { ["gammaC"] = 1.5 });
        Assert.Equal(0.1792, Kp(), 4);
        // Null puts both back: 1.5 and xu/d 0.45.
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = null, ["gammaC"] = null });
        Assert.Equal(0.1968, Kp(), 4);
        Assert.Null(f.Session.Query("analysis.designOptions", [])!["project"]);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "no such annex" }));
    }
}
