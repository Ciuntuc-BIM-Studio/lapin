using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Architecture;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Spain's guide to its Código Estructural (<i>Guía de aplicación del Código Estructural a la edificación — Hormigón Armado</i>,
/// Ministerio de Vivienda y Agenda Urbana, March 2025, revised October 2025), its §1.2 on durability (the exposure classes of
/// Table 1.2.1.a, printed pages 2-5) and §1.3 on the cover of the reinforcement (printed pages 6-7), with the Código Estructural's
/// Article 27.1 and Article 43.4.1 the guide cites for them. The guide works no element in these pages, so the numbers below are
/// worked by hand from its rules and Table 43.4.1's values.
/// What the engine has is the project's one exposure class, the cover it derives from the guide's rules when asked (cnom = cmin +
/// Δcdev with the guide's three deviations, cmin,b the bar's diameter and 5 mm more over a 32 mm aggregate, and the cmin,dur the
/// project gives) and the cover the user gives with the depth it makes; those are tested. What it does not have, so no test names
/// them: cmin,dur from Tables 4.1.3.a and b by cement type and fck, the fire cover (page 6), cnom ≥ 0.8 Tmax and 1.25 Tmax for
/// awkward bars (eq. 1.2) and the temporary cover of a staged pour (eq. 1.3), several classes at once for an element, a class per
/// element or group (page 4), XS1 against XS3 by the distance to the sea, the rainfall that stands for a humid site, and the MR,
/// SR or SRC cement of XS2 and XS3. Lapin has no cement type, one class for the whole project and no staged pour, so each of
/// those is a piece of work of its own, not a number a test can read today.
/// </summary>
public class Ec2SpainGuideExposureCoverTests
{
    /// <summary>The classes the guide works with: the Código Estructural's 21 (Table 27.1.a) without ice (XF1-XF4), abrasion (XM1-XM3) and XA3.</summary>
    static readonly string[] GuideClasses = ["X0", "XC1", "XC2", "XC3", "XC4", "XD1", "XD2", "XD3", "XS1", "XS2", "XS3", "XA1", "XA2"];

    static ForceSet Moments(double l, double mz) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => new Section(l * i / 20, 0, 0, 0, 0, 0, mz)).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Table_1_2_1_a_the_thirteen_classes_of_the_guide_are_named_by_a_project_and_the_ice_and_abrasion_classes_it_leaves_out_are_refused()
    {
        // §1.2.1, Table 1.2.1.a (pages 2-3) [CodE, Art. 27.1, Tabla 27.1.a]: the guide works with X0, XC1 to XC4, XD1 to XD3, XS1
        // to XS3 and XA1 and XA2, and says on page 2 that it has no strategy for chemical attack XA3, for ice (XF) or for abrasion
        // (XM). The Código itself lists 21 classes (those 13, XA3, XF1-XF4, XM1-XM3). Lapin's list is the guide's 13 and XA3, which
        // EN 1992-1-1's Table 4.1 has and the guide leaves out: 14, with no XF or XM, so a project cannot name one and have it
        // read as another class. The wmax each class reads is the es profile's own and Ec2SpainGuideTests owns it.
        Assert.Equal(13, GuideClasses.Length);
        Assert.Empty(GuideClasses.Except(DesignSettings.ExposureClasses));
        Assert.Equal(14, DesignSettings.ExposureClasses.Length);
        Assert.Equal("XA3", Assert.Single(DesignSettings.ExposureClasses.Except(GuideClasses)));
        var f = new Fixture(new ArchitectureModule(), new Lapin.Structure.StructureModule(), new AnalysisModule());
        JsonNode? Named() => f.Session.Query("analysis.designOptions", [])!["project"]!["exposureClass"];
        foreach (var cls in GuideClasses)
        {
            f.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = cls });
            Assert.Equal(cls, (string?)Named());
        }
        // The last class named stays when a class the guide leaves out is refused: ice and abrasion, each of their grades.
        foreach (var left in new[] { "XF1", "XF2", "XF3", "XF4", "XM1", "XM2", "XM3" })
        {
            Assert.DoesNotContain(left, DesignSettings.ExposureClasses);
            Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = left }));
        }
        Assert.Equal("XA2", (string?)Named());
    }

    static readonly ConcreteNdp Es = ConcreteNdp.Of(ConcreteNdpAnnexes.SpainName);

    [Fact]
    public void Equation_1_1_the_nominal_cover_is_the_minimum_plus_the_tolerance_margin_and_the_depth_of_a_beam_follows_it()
    {
        // §1.3, equation 1.1 (page 6) [CodE, Art. 43.4.1, Tabla 43.4.1]: cnom = cmin + Δcdev, the nominal cover the drawings give,
        // with Δcdev 10 mm, 5 mm for a member cast in situ under intense execution control and 0 for a precast member under intense
        // control at the plant. The guide measures cover to the nearest bar, stirrups included (page 6), so Lapin's cover, which
        // is to the stirrups, is cnom, and the main bars' axis lies cnom + φt + φ/2 from the face (φt = 8 mm, φ = 16 mm: 12 mm more).
        // cmin is 20 mm: the cmin,dur the project gives (the es profile does not hold Tables 4.1.3.a and b), over the bond cover of
        // 16 − 8 = 8 mm and the 10 mm floor. A 300 × 500 mm HA-25 beam over 6 m under a uniform design moment of 150 kN·m, simply
        // supported:
        //   cnom 30 mm: d = 500 − 30 − 8 − 8 = 454 mm, K = 150/(0.3 × 0.454² × 25 000) = 0.097033, z = d (0.5 + √(0.25 − K/1.33333))
        //   = 418.13 mm and As = 150/(434 783 × 0.41813) = 825.11 mm², L/d = 6000/454 = 13.2159;
        //   cnom 25 mm: d = 459 mm, K = 0.094930, z = 423.59 mm, As = 814.47 mm², L/d = 13.0719;
        //   cnom 20 mm: d = 464 mm, K = 0.092895, z = 429.04 mm, As = 804.12 mm², L/d = 12.9310.
        // The tolerance margin only moves d: 1.3 % and 2.5 % less bottom steel for the 5 mm and 10 mm saved.
        var cases = new (string Control, double Nominal, double D, double As)[]
        {
            ("normal", 0.030, 0.454, 825.11), // other cases
            ("inSitu", 0.025, 0.459, 814.47), // in situ, intense control
            ("precast", 0.020, 0.464, 804.12), // precast, intense control
        };
        foreach (var (control, nominal, d, asRequired) in cases)
        {
            var cover = CoverDesign.Nominal(0.016, 0.008, 0.020, CoverDesign.Deviation(control, Es), 0, Es);
            Assert.Equal(nominal, cover.Nominal, 9);
            var beam = new ConcreteMember(0.3, 0.5, 6.0, false, new ConcreteValues(25e6, Cover: cover.Nominal), 6.0, 6.0);
            var (checks, need) = ConcreteMembers.Check(beam, [Moments(6.0, 150)]);
            Assert.Equal(6.0 / d, V(Get(checks, "concrete.deflection"), "L/d"), 6);
            Assert.Equal(asRequired, need.Bottom * 1e6, 2);
        }
    }

    [Fact]
    public void Section_1_3_2_page_7_the_bond_cover_is_the_bar_and_5_mm_more_over_a_32_mm_aggregate_and_the_es_profile_gives_no_cmin_dur_of_its_own()
    {
        // §1.3.2, page 7: cmin,b is not under the bar's diameter, and 5 mm more where the nominal aggregate size is over 32 mm
        // (not at 32 mm). A 25 mm bar with no stirrup in between: 25 mm; with a 40 mm aggregate, 30 mm.
        Assert.Equal(0.025, CoverDesign.Bond(0.025, 0, 0.032, Es), 9);
        Assert.Equal(0.030, CoverDesign.Bond(0.025, 0, 0.040, Es), 9);
        // The profile's cmin,dur is the project's (Tables 4.1.3.a and b read by cement type and fck, which Lapin does not hold): with
        // none given there is no cover, and the reason says so; with one given cnom = cmin + Δcdev. XC2 in HA-25 with a CEM I cement
        // is Table 4.1.3.a's 15 mm (25 ≤ fck < 40), so cnom = 15 + 10 = 25 mm to the stirrups, the 10 mm floor and the bond cover of
        // 16 − 8 = 8 mm under it.
        var basis = new CoverBasis("XC2", 50, false, "normal", 0, null, 0.016, 0.008, Es);
        var none = CoverDesign.Design(basis, 25, slab: false);
        Assert.Null(none.StructuralClass);
        Assert.Contains("cmin,dur", none.Why);
        Assert.True(double.IsNaN(none.Specified));
        var given = CoverDesign.Design(basis with { Durability = 0.015 }, 25, slab: false);
        Assert.Null(given.Why);
        Assert.Equal(0.015, given.Min, 9);
        Assert.Equal(0.025, given.Nominal, 9);
        // The recommended profile, asked the same, reads Table 4.4N: XC2 at S4 is 25 mm, not the guide's 15 mm.
        var recommended = CoverDesign.Design(basis with { Ndp = ConcreteNdp.RecommendedProfile }, 25, slab: false);
        Assert.Equal(4, recommended.StructuralClass);
        Assert.Equal(0.035, recommended.Nominal, 9);
    }
}
