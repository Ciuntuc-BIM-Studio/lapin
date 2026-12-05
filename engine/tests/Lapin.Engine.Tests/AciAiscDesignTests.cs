using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Host;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Rebar;
using Lapin.Structure;
using Section = Lapin.Analysis.Solver.Section;

namespace Lapin.Engine.Tests;

/// <summary>
/// ACI CODE-318-25 beams and ANSI/AISC 360-22 LRFD members (issue #190, docs/plan-aci-aisc.md): the fixtures the issue's author
/// attached (a two-storey RC house with a steel hip roof, Lapin 0.1.2557's forces fed in as they were extracted), each number
/// reproduced within the tolerance given; independent worked examples (the AISC Manual's W18×50, a textbook rectangle) worked by
/// hand in the comments; the standards chosen per project, and the Eurocode left as it was.
/// </summary>
public class AciAiscDesignTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static ForceSet Set(double l, params Section[] s) => new("uls/G3", "G3", s.Length == 1 ? [s[0] with { X = 0 }, s[0] with { X = l }] : s, l);
    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    // The fixture's IPE 160 (section_properties_and_constants.json, the Lapin export, mm): A 2009.54 mm², Ix 8 694 896, Iy 683 162 mm⁴,
    // J 36 043 mm⁴, Sx 108 686, Sy 16 662, Zx 123 888, Zy 26 102 mm³, Cw 3.977·10⁹ mm⁶, d 160, bf 82, tw 5, tf 7.4, r 9 mm; S235.
    static readonly SectionShape Ipe160 = new("I", 0.082, 0.160, 0.005, 0.0074, Designation: "IPE 160") { Root = 0.009 };
    static readonly SectionProps Ipe160P = new(2009.53957e-6, 683162.251e-12, 8694896.15e-12, 16662.4939e-9, 108686.202e-9, 26102.2649e-9, 123887.977e-9, 36043.3738e-12,
        default, "table", "EN 10365", "IPE", 0.009) { Iw = 3977158845.02419e-18 };

    static AiscMember Roof(double l) => new(Ipe160, Ipe160P, 235e6, l, l, l, l) { Fu = 360e6, Cb = 1.0 };

    [Fact]
    public void Issue_190_RF_X_6_4_in_G3_gives_the_fixtures_H1_1b_ratio_0_2205()
    {
        // roof_member_lrfd.csv, RF-X 6,4: L = Lb = Lc = 2.236068 m (K = 1, Cb = 1), G3 at x = 2.236 m: N −9.536569 kN, Vy 3.692108,
        // Vz 0.033130 kN, T 0.000743, My 0.036463, Mz −4.107330 kN·m. H1-1b: 9.536569/(2·204.232) + 4.107330/21.555 + 0.036463/5.5206 = 0.220504.
        var l = Math.Sqrt(5);
        var m = Roof(l);
        var cs = AiscDesign.Check(m, [Set(l, new Section(l, -9.536569, 3.692108, 0.033130, 0.000743, 0.036463, -4.107330))]);
        var h = Get(cs, "aisc.interaction");
        Assert.Equal(0.220504, h.Utilisation, 1e-4);
        Assert.Contains("H1-1b", h.Clause);
        Assert.True(h.Done);
        // The strengths the fixture tabulates for 2.236 m: φcPn 204.232 kN (E3, minor axis), φbMnx 21.555 kN·m (F2-2), φbMny 5.5206 kN·m (F6).
        Assert.Equal(204.232, V(Get(cs, "aisc.compression"), "φc Pn"), 1e-2);
        Assert.Equal(134.2107, V(Get(cs, "aisc.compression"), "Fe,y"), 1e-3);
        Assert.Equal(464.1332, V(Get(cs, "aisc.compression"), "Fe,z"), 1e-3);
        var fx = Get(cs, "aisc.flexureMajor");
        Assert.Equal(21.5549, V(fx, "φb Mnx"), 1e-3);
        Assert.Equal(0.946689, V(fx, "Lp"), 1e-5);
        Assert.Equal(3.751962, V(fx, "Lr"), 1e-5);
        Assert.Contains("F2-2", fx.Note);
        Assert.Equal(5.52063, V(Get(cs, "aisc.flexureMinor"), "φb Mny"), 1e-4);
        // G2.1(a): 1.0·0.6·235·160·5 = 112.8 kN; G6: 0.9·0.6·235·2·82·7.4 = 154.006 kN.
        var v = Get(cs, "aisc.shear");
        Assert.Equal(112.8, V(v, "φv Vn (web)"), 1e-3);
        Assert.Equal(154.006, V(v, "φv Vn (flanges)"), 1e-2);
    }

    [Fact]
    public void Issue_190_the_hip_rafter_in_compression_and_the_other_lengths_strengths()
    {
        // Hip 0,0→2,2: L = 3.0 m, G3 at x = 0: N −23.242928 kN: 23.242928/118.264 = 0.196534 (E3, minor axis).
        var cs = AiscDesign.Check(Roof(3.0), [Set(3.0, new Section(0, -23.242928, -0.657944, -0.008491, -0.000025, 0.012571, -0.837323))]);
        Assert.Equal(0.196534, Get(cs, "aisc.compression").Utilisation, 1e-4);
        Assert.Equal(18.8014, V(Get(cs, "aisc.flexureMajor"), "φb Mnx"), 1e-3);
        // The 2.0 m members: φcPn 236.473 kN, φbMnx 22.406 kN·m; D2: 0.9·235·2009.54 = 425.018 kN, 0.75·360·2009.54 = 542.576 kN.
        var two = AiscDesign.Check(Roof(2.0), [Set(2.0, new Section(0, 4.0, 0, 0, 0, 0, -1.59149))]);
        Assert.Equal(22.4058, V(Get(two, "aisc.flexureMajor"), "φb Mnx"), 1e-3);
        var t = Get(two, "aisc.tension");
        Assert.Equal(425.018, V(t, "φt Pn (yielding, D2-1)"), 1e-2);
        Assert.Equal(542.576, V(t, "φt Pn (rupture, D2-2)"), 1e-2);
        Assert.Equal(236.473, AiscDesign.Compression(Roof(2.0)).PhiPn, 1e-2);
        // In tension H1.2: 4.0/425.018 < 0.2, so H1-1b: 4.0/(2·425.018) + 1.59149/22.4058 = 0.075736.
        var h = Get(two, "aisc.interaction");
        Assert.Contains("H1.2 H1-1b", h.Clause);
        Assert.Equal(4.0 / (2 * 425.0176) + 1.59149 / 22.40576, h.Utilisation, 1e-4);
    }

    [Fact]
    public void AISC_Manual_W18x50_has_Lp_5_83_ft_Lr_16_9_ft_and_302_kip_ft_at_11_7_ft()
    {
        // W18×50, A992 (Fy 50 ksi = 344.7 MPa): A 14.7 in², d 18.0, bf 7.50, tw 0.355, tf 0.570 in, Ix 800, Iy 40.1, J 1.24 in⁴,
        // Sx 88.9, Zx 101 in³, Cw 3040 in⁶ (AISC Manual Table 1-1). Lp = 1.76 ry √(E/Fy) = 5.83 ft and Lr = 16.9 ft as the Manual's
        // Table 3-2 lists; at Lb = 11.67 ft (a 35 ft span braced at its third points) with Cb = 1.0, F2-2 gives φbMn = 302 kip·ft
        // (Table 3-10's curve), and φbMp = 0.9·50·101/12 = 379 kip·ft. (E = 200 000 MPa against the Manual's 29 000 ksi: 0.03 %.)
        const double inch = 0.0254, ft = 0.3048, kipft = 1.355818;
        var shape = new SectionShape("I", 7.5 * inch, 18.0 * inch, 0.355 * inch, 0.570 * inch, Designation: "W18X50") { Root = 0 };
        var p = new SectionProps(14.7 * Math.Pow(inch, 2), 40.1 * Math.Pow(inch, 4), 800 * Math.Pow(inch, 4), 10.7 * Math.Pow(inch, 3), 88.9 * Math.Pow(inch, 3),
            16.6 * Math.Pow(inch, 3), 101 * Math.Pow(inch, 3), 1.24 * Math.Pow(inch, 4), default, "table", "ASTM A6", "W", 0) { Iw = 3040 * Math.Pow(inch, 6) };
        var m = new AiscMember(shape, p, 50 * 6.894757e6, 35 * ft, 35 * ft, 11.67 * ft, 11.67 * ft) { Cb = 1.0 };
        var (phiMn, mode, covered, lp, lr, mp) = AiscDesign.MajorFlexure(m, 1.0);
        Assert.True(covered);
        Assert.Equal(5.83, lp / ft, 1e-2);
        Assert.Equal(16.9, lr / ft, 0.1);
        Assert.Equal(302, phiMn / kipft, 1.0);
        Assert.Equal(379, 0.9 * mp / kipft, 1.0);
        Assert.Equal("F2-2 inelastic LTB", mode);
        // Cb by F1-1 of a uniformly loaded simple span over its whole length: 12.5/(2.5 + 3·0.75 + 4·1 + 3·0.75) = 1.136.
        Assert.Equal(1.136, AiscDesign.Cb(1, 0.75, 1, 0.75), 1e-3);
    }

    [Fact]
    public void AISC_HSS_and_shapes_outside_the_stage()
    {
        // A square HSS 200×200×10 (B4.1b(d): b = 200 − 3·10 = 170 mm, b/t = 17 ≤ 1.12 √(E/Fy) = 32.7 for Fy 235): compact, F7-1 Mn = Mp;
        // G4: φv Vn = 0.9·0.6·235·2·170·10 = 431.46 kN each way.
        var shape = new SectionShape("RHS", 0.2, 0.2, 0.01);
        var p = SectionProperties.Of(shape)!;
        var m = new AiscMember(shape, p, 235e6, 4, 4, 4, 4);
        var (phiMn, mode, covered, _, _, mp) = AiscDesign.MajorFlexure(m, 1.0);
        Assert.True(covered);
        Assert.Equal("F7-1 yielding", mode);
        Assert.Equal(0.9 * mp, phiMn, 1e-6);
        Assert.Equal(431.46, AiscDesign.Shear(m).Major, 1e-1);
        // A channel: not covered in this stage, said so, not verified.
        var u = AiscDesign.Check(new AiscMember(new SectionShape("U", 0.065, 0.16, 0.0075, 0.0105), p, 235e6, 3, 3, 3, 3), [Set(3, new Section(0, -10, 0, 0, 0, 0, 0))]);
        Assert.False(Assert.Single(u).Done);
    }

    // ------------------------------------------------------------ ACI 318-25

    static AciBeam Beam(double? top = null, double? bottom = null, IReadOnlyList<AciStirrupZone>? st = null) =>
        new(0.25, 0.45, 4, 25e6, 400e6, 400e6, 0.386, 0.386) { TopProvided = top, BottomProvided = bottom, Stirrups = st };

    [Fact]
    public void Issue_190_B_L1_X_0_4_flexure_with_axial_tension_and_the_minimum_steel()
    {
        // aci_checks.json, B L1 X 0,4 (250×450, d = 386 mm, f'c 25, fy 400), G2-no-Lr at x = 1.6 m: Mz 17.475638 kN·m with N +105.272276 kN.
        // Bottom: Mu − Tu(d − h/2) = 17.475638 − 105.272·0.161 = 0.52680 kN·m → C = 1 534.7 N; As = (C + Tu/0.9)/fy = 296.2154 mm².
        // Top: the tension alone, Tu/(0.9 fy) = 292.4230 mm². As,min (9.6.1.2): max(0.25√25, 1.4)·250·386/400 = 337.75 mm², which governs both.
        var bottom = AciDesign.Required(17.475638e6, 250, 450, 386, 25, 400, 105272.276)!.Value;
        Assert.Equal(296.2154, bottom.As, 0.0005);
        Assert.Equal(292.4230, AciDesign.Required(0, 250, 450, 386, 25, 400, 105272.276)!.Value.As, 0.0005);
        Assert.Equal(337.75, AciDesign.AsMin(250, 386, 25, 400), 1e-6);
        var cs = AciDesign.Check(Beam(top: 402.1239e-6, bottom: 402.1239e-6), [Set(4, new Section(1.6, 105.272276, -0.894115, -0.077891, 0.052387, 0.001292, 17.475638))]).Checks;
        Assert.Equal(337.75, V(Get(cs, "aci.flexure.bottom"), "As required"), 1e-2);
        Assert.Equal(296.215, V(Get(cs, "aci.flexure.bottom"), "As (flexure)"), 0.01);
        // With 2Ø16 (402.12 mm²) and the tension: C = 402.12·400 − 105 272/0.9 = 43 880 N, a = 8.26 mm, φMn = 0.9·43 880·(386 − 4.13)
        // + 105 272·(386 − 225) = 32.030 kN·m (the moment about the centroid); 17.4756/32.030 = 0.5456.
        var fb = Get(cs, "aci.flexure.bottom");
        Assert.Equal(32.0298, V(fb, "φMn"), 1e-3);
        Assert.Equal(0.545606, fb.Utilisation, 1e-5);
        // The bars provided: 2Ø16 = 402.12 mm² a face over 337.75: 0.8399.
        Assert.Equal(337.75 / 402.1239, Get(cs, "aci.barsProvided").Utilisation, 1e-4);
    }

    [Fact]
    public void Issue_190_shear_strengths_of_two_beams_as_the_fixture_gives_them()
    {
        // B L1 X 0,4, G2-no-Lr at x = 4: Vu 41.94286 kN, N −90.151853 kN (compression), Mz −29.047 (the top bars in tension, 2Ø16 = 402.12 mm²),
        // Ø8 at 150 mm: Av/s = 670.21 mm²/m ≥ Av,min. Vc (a) = (0.17·5 + 90151.853/(6·250·450))·250·386 = 94.913 kN; (b) smaller;
        // φVn = 0.75(94.913 + 0.67021·400·386/1000) = 148.795 kN; 41.94286/148.795 = 0.28188 (beams.csv: 148.795, 0.2819).
        var st8 = new AciStirrupZone(0, 4, 2 * Math.PI * 0.008 * 0.008 / 4 / 0.15, 0.15);
        var cs = AciDesign.Check(Beam(top: 402.1239e-6, bottom: 402.1239e-6, st: [st8]), [Set(4, new Section(4, -90.151853, 41.94286, 0.287635, -0.05684, 0.100355, -29.047401))]).Checks;
        var v = Get(cs, "aci.shear");
        Assert.Equal(94.9134, V(v, "Vc"), 1e-3);
        Assert.Equal(148.7949, V(v, "φVn"), 1e-3);
        Assert.Equal(0.281884, v.Utilisation, 1e-5);
        Assert.Equal(193, V(v, "s max"), 1e-6);
        // B G X 0,0, G2-no-Lr at x = 4: Vu 30.979953, N −44.852776, Mz −21.477 (top 2Ø20 = 628.32 mm²), Ø10 at 125: φVn = 211.8465 kN.
        var st10 = new AciStirrupZone(0, 4, 2 * Math.PI * 0.01 * 0.01 / 4 / 0.125, 0.125);
        var cs2 = AciDesign.Check(Beam(top: 628.3185e-6, bottom: 628.3185e-6, st: [st10]), [Set(4, new Section(4, -44.852776, 30.979953, -6.551787, 2.31573, -1.790794, -21.477407))]).Checks;
        Assert.Equal(211.8465, V(Get(cs2, "aci.shear"), "φVn"), 1e-2);
        // The torsion threshold (22.7.4.1(a)): φTth = 0.75·0.083·5·(250·450)²/1400 = 2.8138 kN·m; Tu 2.31573: 0.823, so torsion may be neglected.
        var t = Get(cs2, "aci.torsion");
        Assert.Equal(2.8138, V(t, "φTth"), 1e-3);
        Assert.True(t.Done);
        // The stirrups provided: Av,min/s = max(0.062·5, 0.35)·250/400 = 218.75 mm²/m is what Vu > 0.5φVc asks (beams.csv's 218.75).
        var sp = Get(cs, "aci.stirrupsProvided");
        Assert.Equal(218.75, V(sp, "Av/s required"), 1e-2);
    }

    [Fact]
    public void A_textbook_rectangle_is_tension_controlled_with_its_Whitney_block()
    {
        // b 300, d 500, 3Ø25 (1472.6 mm²), f'c 28 (β1 0.85), fy 420: a = 1472.6·420/(0.85·28·300) = 86.62 mm, c = 101.91 mm,
        // εt = 0.003(500 − 101.91)/101.91 = 0.01172 ≥ εty + 0.003 = 0.0051: φ 0.90, φMn = 0.9·1472.6·420·(500 − 43.31) = 254.22 kN·m.
        var (phiMn, phi, a, c, et) = AciDesign.Strength(1472.6216, 300, 560, 500, 28, 420);
        Assert.Equal(86.625, a, 1e-2);
        Assert.Equal(101.912, c, 1e-2);
        Assert.Equal(0.011719, et, 1e-5);
        Assert.Equal(0.90, phi, 1e-9);
        Assert.Equal(254.2156, phiMn / 1e6, 1e-3);
        // β1 (Table 22.2.2.4.3) and φ in the transition (Table 21.2.2): f'c 42 → 0.75; εt = εty + 0.0015 → 0.775.
        Assert.Equal(0.75, AciDesign.Beta1(42), 1e-9);
        Assert.Equal(0.775, AciDesign.Phi(420.0 / 200000 + 0.0015, 420), 1e-9);
        // The tension-controlled limit (9.3.3.1): c ≤ 0.003 d/(0.006 + εty).
        Assert.Equal(0.85 * 28 * 300 * 0.85 * (0.003 * 500 / (0.006 + 0.0021)) / 420, AciDesign.AsMax(300, 500, 28, 420), 1e-6);
        // Table 9.3.1.1: a 6 m simple span with fy 420 needs h ≥ ℓ/16 = 375 mm; with fy 500, × (0.4 + 500/700).
        Assert.Equal(0.375, AciDesign.MinDepth("simple", 6, 420), 1e-9);
        Assert.Equal(0.375 * (0.4 + 500.0 / 700), AciDesign.MinDepth("simple", 6, 500), 1e-9);
    }

    // ------------------------------------------------------------ on models

    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    [Fact]
    public void A_project_chooses_ACI_318_25_for_its_concrete_and_the_Eurocode_results_stay_as_they_were()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var before = Q(f, "checks").ToJsonString();
        var ec = Q(f, "checks");
        Assert.Equal("EC2", (string?)ec["standards"]!["concrete"]!["key"]);
        Assert.All(ec["members"]!.AsArray(), x => Assert.Equal("SR EN 1992-1-1", (string?)x!["standard"]));
        f.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = "ACI318-25" });
        var aci = Q(f, "checks");
        Assert.Equal("ACI CODE-318-25", (string?)aci["standards"]!["concrete"]!["label"]);
        var beam = Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!.AsObject();
        var keys = beam["checks"]!.AsArray().Select(c => (string?)c!["key"]).ToList();
        Assert.Contains("aci.flexure.bottom", keys);
        Assert.Contains("aci.shear", keys);
        Assert.Contains("aci.torsion", keys);
        Assert.Contains("aci.depth", keys);
        Assert.All(beam["checks"]!.AsArray(), c => Assert.StartsWith("ACI 318-25", (string?)c!["clause"]));
        Assert.True((double)beam["reinforcement"]!["bottom"]! > 0);
        // The columns and the slab are outside the stage: said so, not verified.
        var col = Q(f, "check", new JsonObject { ["id"] = t.Columns[0] })["members"]!.AsArray()[0]!.AsObject();
        Assert.False((bool)col["checks"]!.AsArray()[0]!["done"]!);
        Assert.Empty(aci["surfaces"]!.AsArray());
        var notes = aci["notes"]!.AsArray().Select(n => (string?)n).ToList();
        Assert.Contains(notes, n => n!.StartsWith("Concrete: ACI CODE-318-25"));
        Assert.Contains(notes, n => n!.Contains("ASCE/SEI 7-22"));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = "ACI318-19" }));
        // Back to the default (one undo step): exactly the Eurocode results again.
        f.Session.Undo();
        Assert.Equal(Strip(before), Strip(Q(f, "checks").ToJsonString()));
    }

    /// <summary>A report without the time it took.</summary>
    static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, "\"ms\":[0-9.]+", "\"ms\":0");

    [Fact]
    public void A_project_chooses_AISC_360_22_for_its_steel_and_the_ASCE_7_combinations()
    {
        var f = LoadCaseTests.F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        f.Run("analysis.defaultCases", []);
        var a = AnalysisRun.Of(f.Session.Reader);
        var frame = Assert.Single(a.Problem.Model.Frames);
        var h = frame.J.At.Z - frame.I.At.Z;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 50, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 5, ["direction"] = "+x", ["caseId"] = LoadCaseTests.IdOf(f, "W") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 5, ["direction"] = "+y", ["caseId"] = LoadCaseTests.IdOf(f, "W") });
        f.Run("analysis.setDesign", new JsonObject { ["steelStandard"] = "AISC360-22" });
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "asce7" });
        var d = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!.AsObject();
        Assert.Equal("ANSI/AISC 360-22", (string?)d["standard"]);
        var cs = d["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        var keys = cs.Select(c => (string?)c["key"]).ToList();
        Assert.Contains("aisc.compression", keys);
        Assert.Contains("aisc.flexureMajor", keys);
        Assert.Contains("aisc.flexureMinor", keys);
        Assert.Contains("aisc.shear", keys);
        Assert.Contains("aisc.interaction", keys);
        // The governing combinations are ASCE/SEI 7-22's: the column (a cantilever, k = 2) under 1.2D + 1.6L or the wind's 1.0W.
        Assert.All(cs, c => Assert.StartsWith("uls/asce7/", (string?)c["combination"]));
        // ASCE/SEI 7-22 §2.3.1 with D = G1 (G2 holds nothing), L = Q-A, W, no roof live load or snow: (1) 1.4D, (2) 1.2D + 1.6L,
        // (4) 1.2D + 1.0W + L, (5) 0.9D + 1.0W; (3) needs Lr or S.
        var combos = f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().Select(c => c!.AsObject()).ToDictionary(c => (string)c["key"]!, c => (string)c["formula"]!);
        var w = LoadCaseTests.IdOf(f, "W");
        Assert.Equal("1.4 G1", combos["uls/asce7/1"]);
        Assert.Equal("1.2 G1 + 1.6 Q-A", combos["uls/asce7/2/none"]);
        Assert.Equal("1.2 G1 + W + Q-A", combos[$"uls/asce7/4/none/{w}"]);
        Assert.Equal("0.9 G1 + W", combos[$"uls/asce7/5/{w}"]);
        Assert.DoesNotContain(combos.Keys, k => k.StartsWith("uls/asce7/3/") || !k.Contains("asce7"));
        Assert.DoesNotContain(Q(f, "checks")["notes"]!.AsArray(), n => ((string?)n)!.Contains("not ASCE/SEI 7-22's"));
        // A member's own Cb (F1).
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["cb"] = 1.0 });
        var fx = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "aisc.flexureMajor");
        Assert.Contains("Cb given", (string?)fx["note"]);
    }

    /// <summary>
    /// The issue author's model end to end, when its folder is given (LAPIN_ISSUE190_DIR: the AISC kit's folder; the fixture is
    /// theirs and not committed): opened by Lapin's own loader, checked by AISC 360-22 under ASCE 7's combinations (G1–G3 of the
    /// fixture are its (1), (2) and (3)), RF-X 6,4 with Cb = 1 as the fixture assumes.
    /// </summary>
    [Fact]
    public void Issue_190_the_fixture_model_end_to_end_when_its_folder_is_given()
    {
        var dir = Environment.GetEnvironmentVariable("LAPIN_ISSUE190_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new AnalysisModule(), new DraftingModule(), new RebarModule(), new Lapin.Steel.SteelModule());
        PackageFiles.Open(f.Session, Path.Combine(dir, "RC2_Hip_Roof_ACI318_25_R02.lapin"));
        var member = f.Model.Get("0h61j6hP16tv9lisfYiqV_") ?? f.Model.Entities.First(e => e.Name == "RF-X 6,4");
        f.Run("analysis.setDesign", new JsonObject { ["steelStandard"] = "AISC360-22", ["concreteStandard"] = "ACI318-25" });
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "asce7" });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(member.Id), ["cb"] = 1.0 });
        // The model's own combinations (a test ULS of EN factors, a service one) are switched off: ASCE 7's govern alone.
        foreach (var c in f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().Where(c => ((string)c!["key"]!).StartsWith("user/")).ToList())
            f.Run("analysis.setCombinationEnabled", new JsonObject { ["key"] = (string)c!["key"]!, ["enabled"] = false });
        foreach (var c in f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray()) output.WriteLine($"{c!["key"]}: {c["formula"]}");
        var d = Q(f, "check", new JsonObject { ["id"] = member.Id });
        foreach (var m in d["members"]!.AsArray())
            foreach (var c in m!["checks"]!.AsArray())
                output.WriteLine($"{m["id"]} {c!["key"]} {c["utilisation"]} {c["combinationName"]} x={c["x"]} {c["clause"]}");
        var h = d["members"]!.AsArray().SelectMany(m => m!["checks"]!.AsArray()).Where(c => (string?)c!["key"] == "aisc.interaction").Max(c => (double)c!["utilisation"]!);
        // The fixture's G3 at x = 2.236 m: 0.220504; the same solver, so within 0.5 %.
        Assert.InRange(h, 0.220504 * 0.995, 0.220504 * 1.005);
        // A beam by ACI 318-25 (beams.csv's B L1 X 0,4: φVn 148.795 kN, 0.2819 under G2-no-Lr with d = 386 mm): Lapin's d is the
        // type's cover and stirrup with the modelled bars' diameter (394 mm), and ASCE's (2) keeps 0.5Lr, so within 5 %.
        var beam = Q(f, "check", new JsonObject { ["id"] = "15n8Dimw9F594q_zxkScin" })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        foreach (var c in beam) output.WriteLine($"B L1 X 0,4 {c["key"]} {c["utilisation"]} {c["combinationName"]} x={c["x"]} {string.Join("; ", c["values"]!.AsArray().Select(v => $"{v!["name"]} {v["value"]} {v["unit"]}"))}");
        Assert.InRange((double)beam.Single(c => (string?)c["key"] == "aci.shear")["utilisation"]!, 0.2819 * 0.95, 0.2819 * 1.05);
        Assert.Equal(337.75 * 394 / 386, beam.Single(c => (string?)c["key"] == "aci.flexure.bottom")["values"]!.AsArray().Single(v => (string?)v!["name"] == "As,min")!["value"]!.GetValue<double>(), 0.01);
        var all = Q(f, "checks");
        foreach (var n in all["notes"]!.AsArray()) output.WriteLine((string?)n);
    }
}
