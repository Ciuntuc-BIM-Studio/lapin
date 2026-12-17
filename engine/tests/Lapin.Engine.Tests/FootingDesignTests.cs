using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// The footing checks' own rules where a book's worked example does not reach them (EN 1992-1-1 9.8.2, 8.4.2 and the footing's
/// loads from the analysis's reactions): what the review of the footing pull request found wrong in them, each case worked out by
/// hand from the clause or the geometry it names. The books' own numbers are in <see cref="Ec2WorkedExamplesJrcTests"/> and
/// <see cref="Ec2SpainGuideTests"/>.
/// </summary>
public class FootingDesignTests
{
    static readonly ConcreteValues C25 = new(25e6);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>The JRC's footing B-2: 2.00 × 2.00 × 0.80 m under a 500 mm column.</summary>
    static readonly AnalyticalFooting Pad = new("pad", 2.0, 2.0, 0.8, 0.5, 0.5, 0, null, 3.2);

    static AnalyticalSupport PadSupport(AnalyticalFooting f, double bottom = -0.8) =>
        new("pad", "Pad", SupportSpec.Fixed("test"), Region: [new Vec2(-f.Length / 2, -f.Width / 2), new Vec2(f.Length / 2, -f.Width / 2), new Vec2(f.Length / 2, f.Width / 2), new Vec2(-f.Length / 2, f.Width / 2)],
            Bottom: bottom, Top: bottom + f.Height) { Footing = f };

    static SupportReaction Static(string key, params NodeReaction[] nodes) => new(key, key, false, nodes);

    [Fact]
    public void Clause_8_4_2_2_a_bar_over_32_mm_bonds_with_eta2_of_132_minus_phi_over_100()
    {
        // EN 1992-1-1 8.4.2(2): η2 = 1 for φ ≤ 32 mm and (132 − φ)/100 over it. C25/30: fctk,0.05 = 0.7 · 0.30 · 25^(2/3) = 1.7955 MPa,
        // fctd = 1.1970 MPa, fbd = 2.25 · fctd = 2.6932 MPa (η2 = 1); fyd = 500/1.15 = 434.78 MPa.
        // Ø32: lb,rqd = 0.032/4 · 434.78/2.6932 = 1.2915 m. Ø40, η2 = 0.92: fbd = 2.4778 MPa, lb,rqd = 0.040/4 · 434.78/2.4778 = 1.7547 m.
        // Ø50, η2 = 0.82: fbd = 2.2084 MPa, lb,rqd = 0.050/4 · 434.78/2.2084 = 2.4609 m.
        Assert.InRange(FootingDesign.Anchorage(0.032, 0.04, C25.Fyd, C25).LbRqd, 1.2915 - 5e-4, 1.2915 + 5e-4);
        Assert.Equal(1.7547, FootingDesign.Anchorage(0.040, 0.04, C25.Fyd, C25).LbRqd, 3);
        Assert.Equal(2.4609, FootingDesign.Anchorage(0.050, 0.04, C25.Fyd, C25).LbRqd, 3);
        Assert.Equal(2.4778, FootingDesign.Anchorage(0.040, 0.04, C25.Fyd, C25).Fbd / 1000, 3);
    }

    [Fact]
    public void A_footing_that_needs_no_steel_and_asks_for_none_reads_no_anchorage_rather_than_NaN()
    {
        // A profile whose least steel is nought (As,min = max(0 · fctm/fyk, 0) b d) and a column wider than the pad: x = b/2 − 0.35 a
        // is under nought and reads nought, so no force and no bar. A division by the bars' area then gives 0/0.
        var none = new ConcreteNdp("test-none", "Test: no least steel", AsMinRatio: 0, AsMinFloor: 0);
        var wide = new AnalyticalFooting("pad", 2.0, 2.0, 0.8, 3.0, 3.0);
        var r = FootingDesign.Check(wide, [new FootingLoad("uls/1", "One", 500, 0, 0)], C25 with { Ndp = none });
        Assert.Equal([0, 0], r.Bars);
        foreach (var key in new[] { "footing.tension", "footing.anchorage", "footing.anchorageFull" })
        {
            var c = Get(r.Checks, key);
            Assert.True(c.Done, key);
            Assert.True(double.IsFinite(c.Utilisation) && c.Utilisation == 0, $"{key} {c.Utilisation}");
            Assert.All(c.Values, v => Assert.True(double.IsFinite(v.Value), $"{key} {v.Name}"));
        }
    }

    [Fact]
    public void A_pressing_combination_with_its_resultant_past_the_base_stays_in_the_result_as_not_verified()
    {
        // 2.00 × 2.00 m pad: eL = 1.10 m is past L/2 = 1.00 m, where no effective length is left (EN 1997-1 Annex D). The first load
        // alone gives a finished check; with the second beside it the footing reads not verified and names the combination.
        var fine = new FootingLoad("uls/1", "Centred", 1000, 0, 0);
        var past = new FootingLoad("uls/2", "Far out", 1000, 1.1, 0);
        var alone = FootingDesign.Check(Pad, [fine], C25);
        Assert.All(alone.Checks, c => Assert.True(c.Done, c.Key));
        var both = FootingDesign.Check(Pad, [fine, past], C25);
        Assert.Equal("uls/1", Get(both.Checks, "footing.tension").Combination);
        Assert.True(Get(both.Checks, "footing.tension").Done);
        var outside = Get(both.Checks, "footing.outside");
        Assert.False(outside.Done);
        Assert.Equal("uls/2", outside.Combination);
        Assert.Equal(1, V(outside, "combinations"), 12);
        Assert.Contains("1 of the 2 combinations", outside.Note);
        Assert.Contains(both.Checks, c => !c.Done);
    }

    [Fact]
    public void A_column_pulling_the_pad_up_less_than_the_pad_weighs_still_presses_the_soil_with_its_moment()
    {
        // EN 1992-1-1 9.8.2 reads the soil's pressure: the pad of 2.00 × 2.00 × 0.80 m weighs 1.35 · 25 · 3.2 = 108 kN, and a column foot
        // that pulls it up 10 kN leaves 98 kN on the soil. Its 20 kN·m about x puts the load 20/98 = 0.2041 m across (eB = M/N).
        var support = PadSupport(Pad);
        var foot = new NodeReaction(new Vec3(0, 0, 0), [0, 0, -10, 20, 0, 0]);
        var load = Assert.Single(FootingDesign.Loads(support, [Static("uls/up", foot)]));
        Assert.Equal(98, load.N, 9);
        Assert.Equal(20.0 / 98, load.EB, 9);
        Assert.Equal(0, load.EL, 9);
        // Pulled up by more than the weight: nothing presses the soil, N ≤ 0, and the checks leave the combination out.
        var lifted = Assert.Single(FootingDesign.Loads(support, [Static("uls/up", new NodeReaction(new Vec3(0, 0, 0), [0, 0, -120, 0, 0, 0]))]));
        Assert.Equal(-12, lifted.N, 9);
    }

    [Fact]
    public void A_strips_net_uplift_is_tested_after_its_weight_is_added()
    {
        // A strip of 1.00 m × 0.40 m with a 0.20 × 1.40 m stem, 6 m long: 0.68 m² of concrete, 1.35 · 25 · 0.68 = 22.95 kN/m. One foot
        // at mid-length takes the whole 6 m (a station's share runs half way to its neighbours, the ends to the strip's): −60 kN there
        // is −10 kN/m, and the strip still presses 12.95 kN/m on the soil.
        var strip = new AnalyticalFooting("strip", 1.0, 1.0, 0.4, 1.0, 0.2, 0, null, 0.68);
        var support = new AnalyticalSupport("strip", "Strip", SupportSpec.Fixed("test"), LineA: new Vec2(0, 0), LineB: new Vec2(6, 0), Width: 1.0, Bottom: -1.0, Top: 0.4) { Footing = strip };
        var load = Assert.Single(FootingDesign.Loads(support, [Static("uls/up", new NodeReaction(new Vec3(3, 0, 0), [0, 0, -60, 0, 0, 0]))]));
        Assert.Equal(12.95, load.N, 9);
    }

    [Fact]
    public void Nodes_of_a_fine_mesh_along_a_strip_do_not_chain_into_one_station()
    {
        // A wall edge of 0.96 m meshed at 0.05 m is 20 intervals of 0.048 m, each node within 5 cm of the one before: a station that
        // took each node from the one before took all 21 and averaged the foot's reactions over the strip. A station reaches 5 cm from
        // its first node, so nodes 0.048 m apart pair up: ten pairs and the last node alone (centre 0.96 m; the one before centres at
        // 0.888 m, so its share would run from 0.924 m to the strip's end, 0.036 m, and a station takes 0.05 m at least).
        var strip = new AnalyticalFooting("strip", 1.0, 1.0, 0.4, 1.0, 0.2, 0, null, 0.68);
        var support = new AnalyticalSupport("strip", "Strip", SupportSpec.Fixed("test"), LineA: new Vec2(0, 0), LineB: new Vec2(0.96, 0), Width: 1.0, Bottom: -1.0, Top: 0.4) { Footing = strip };
        var nodes = Enumerable.Range(0, 21).Select(i => new NodeReaction(new Vec3(0.048 * i, 0, 0), [0, 0, i == 20 ? 36 : 0, 0, 0, 0])).ToArray();
        var loads = FootingDesign.Loads(support, [Static("uls/1", nodes)]);
        // The last station: 36 kN over 0.05 m is 720 kN/m, with the strip's 22.95 kN/m. The chained one read 36/0.96 = 37.5 kN/m + 22.95.
        // Every station is passed on: the ten before it carry nothing of the foot's, the strip's weight alone.
        Assert.Equal(11, loads.Count);
        Assert.Equal(720 + 22.95, loads[^1].N, 6);
        Assert.All(loads.Take(10), x => Assert.Equal(22.95, x.N, 9));
    }

    [Fact]
    public void A_combination_that_takes_its_permanent_load_at_1_0_takes_the_pads_weight_at_1_0_too()
    {
        // The footing's weight is a permanent action, so it takes the factor the combination
        // gives the permanent load (EN 1990 6.10: 1.0 in the wind-uplift combination where the weight holds the footing down), not
        // always 1.35. The pad of 2.00 × 2.00 × 0.80 m weighs 25 · 3.2 = 80 kN. A foot that pulls it up 50 kN with 40 kN·m about x:
        // at 1.0, N = −50 + 80 = 30 kN and the resultant is 40/30 = 1.333 m across, past B/2 = 1.00 m; at 1.35, 58 kN and 0.690 m.
        var foot = new NodeReaction(new Vec3(0, 0, 0), [0, 0, -50, 40, 0, 0]);
        var light = Assert.Single(FootingDesign.Loads(PadSupport(Pad), [Static("uls/wind-uplift", foot) with { PermanentFactor = 1.0 }]));
        Assert.Equal(30, light.N, 9);
        Assert.Equal(40.0 / 30, light.EB, 9);
        Assert.Equal(1.0, light.WeightFactor, 12);
        var usual = Assert.Single(FootingDesign.Loads(PadSupport(Pad), [Static("uls/1", foot)]));
        Assert.Equal(58, usual.N, 9);
        Assert.Equal(40.0 / 58, usual.EB, 9);
        Assert.Equal(FootingDesign.GammaG, usual.WeightFactor, 12);
        // The same at a strip's station: 0.68 m²/m of concrete weighs 25 · 0.68 = 17 kN/m at 1.0.
        var strip = new AnalyticalFooting("strip", 1.0, 1.0, 0.4, 1.0, 0.2, 0, null, 0.68);
        var support = new AnalyticalSupport("strip", "Strip", SupportSpec.Fixed("test"), LineA: new Vec2(0, 0), LineB: new Vec2(6, 0), Width: 1.0, Bottom: -1.0, Top: 0.4) { Footing = strip };
        var held = Assert.Single(FootingDesign.Loads(support, [Static("uls/wind-uplift", new NodeReaction(new Vec3(3, 0, 0), [0, 0, -60, 0, 0, 0])) with { PermanentFactor = 1.0 }]));
        Assert.Equal(-10 + 17, held.N, 9);
    }

    [Fact]
    public void The_effective_pressure_takes_back_the_weight_at_the_factor_it_was_added_at()
    {
        // 1000 kN centred on the 2.00 × 2.00 m pad: σ = 1000/4 = 250 kN/m², and the pad's weight over its area takes back
        // 25 · 0.8 = 20 kN/m² at 1.0 (σ'Ed = 230), where at 1.35 it takes 27 (223).
        var at1 = FootingDesign.Check(Pad, [new FootingLoad("uls/wind-uplift", "Wind", 1000, 0, 0) { WeightFactor = 1.0 }], C25);
        Assert.Equal(230, V(Get(at1.Checks, "footing.tension"), "σ'Ed"), 9);
        var usual = FootingDesign.Check(Pad, [new FootingLoad("uls/1", "One", 1000, 0, 0)], C25);
        Assert.Equal(223, V(Get(usual.Checks, "footing.tension"), "σ'Ed"), 9);
        Assert.Contains("(20 kN/m²)", Get(at1.Checks, "footing.tension").Note);
    }

    [Fact]
    public void A_strip_is_checked_at_the_station_that_needs_the_most_steel_not_at_the_one_pressing_the_soil_hardest()
    {
        // A strip 1.00 m wide and 0.40 m deep under a 0.30 m wall, Ø12, cover 40 mm:
        // d = 0.40 − 0.04 − 1.5 · 0.012 = 0.342 m, zi = 0.3078 m, x = 0.50 − 0.35 · 0.30 = 0.395 m; its weight 1.35 · 25 · 0.4 = 13.5 kN/m².
        // Station A, 1500 kN/m centred: σ = 1500, σ' = 1486.5, Fs = 1486.5 · 0.395 · 0.1975 / 0.3078 = 376.76 kN/m, 8.665 cm²/m: 8 bars.
        // Station B, 320 kN/m with its resultant 0.40 m off the axis: B' = 0.20 m, σ = 1600 (the harder press), σ' = 1586.5, the
        // effective span 0.20 m cuts the crack short: Fs = 1586.5 · 0.20 · 0.295 / 0.3078 = 304.10 kN/m, 6.994 cm²/m: 7 bars.
        // The footing is built for the one that needs the most steel: A, with 8 bars (the harder-pressed station gave 7).
        var strip = new AnalyticalFooting("strip", 1.0, 1.0, 0.4, 1.0, 0.3, 0, null, 0.4);
        var support = new AnalyticalSupport("strip", "Strip", SupportSpec.Fixed("test"), LineA: new Vec2(0, 0), LineB: new Vec2(6, 0), Width: 1.0, Bottom: -1.0, Top: -0.6) { Footing = strip };
        // Two feet, each taking half of the 6 m run (3 m); the second turns 0.4 · 320 · 3 = 384 kN·m about the strip's axis.
        var feet = new[]
        {
            new NodeReaction(new Vec3(1.5, 0, -1.0), [0, 0, 3 * (1500 - 13.5), 0, 0, 0]),
            new NodeReaction(new Vec3(4.5, 0, -1.0), [0, 0, 3 * (320 - 13.5), 384, 0, 0]),
        };
        var loads = FootingDesign.Loads(support, [Static("uls/1", feet)]);
        Assert.Equal([1500, 320], loads.Select(x => Math.Round(x.N, 6)));
        Assert.Equal(0.4, loads[1].EB, 9);
        var r = FootingDesign.Check(strip, loads, C25 with { Bar = 0.012 });
        var tension = Get(r.Checks, "footing.tension");
        Assert.Equal(1500, V(tension, "NEd"), 6);
        Assert.Equal(376.756, V(tension, "Fs,max"), 3);
        Assert.Equal(8.665, V(tension, "As,req"), 3);
        Assert.Equal(8, r.Bars[1]);
    }

    [Fact]
    public void A_combination_with_one_station_past_the_base_counts_once_among_the_combinations_that_press_the_footing()
    {
        // Each station of a strip is a load, and the message counts combinations: uls/1 has a fine station and one at e = 0.60 m of
        // a 1.00 m strip (past B/2), uls/2 has one fine station. One of the two combinations is not verified, where counting loads read 1 of 3.
        var strip = new AnalyticalFooting("strip", 1.0, 1.0, 0.4, 1.0, 0.3, 0, null, 0.4);
        var r = FootingDesign.Check(strip,
        [
            new FootingLoad("uls/1", "One", 500, 0, 0), new FootingLoad("uls/1", "One", 500, 0, 0.6), new FootingLoad("uls/2", "Two", 500, 0, 0),
        ], C25);
        var outside = Get(r.Checks, "footing.outside");
        Assert.Equal(1, V(outside, "combinations"), 12);
        Assert.Contains("1 of the 2 combinations", outside.Note);
        Assert.Equal("uls/1", outside.Combination);
    }

    [Fact]
    public void A_seismic_bounds_resultant_is_formed_from_the_signed_modal_reactions_before_they_are_combined()
    {
        // Two feet of one pad at x = ∓0.5 m in a mode that lifts one and presses the other by 100 kN: the pad's resultant is 0 kN with a
        // 100 kN·m rocking moment about y. The nodes' own combined reactions are magnitudes, 100 kN each, and their sum read 200 kN
        // and no moment. One mode's AEd is the magnitude of its value, so the combination of one mode is the absolute value.
        var feet = new[] { new Vec3(-0.5, 0, 0), new Vec3(0.5, 0, 0) };
        var mode = new[] { new NodeReaction(feet[0], [0, 0, -100, 0, 0, 0]), new NodeReaction(feet[1], [0, 0, 100, 0, 0, 0]) };
        var staticPart = feet.Select(p => new NodeReaction(p, new double[6])).ToArray();
        var set = new SupportReaction("seismic/+", "Seismic +", true, staticPart)
        {
            Sign = 1,
            Spectral = quantity => quantity(mode).Select(Math.Abs).ToArray(),
        };
        var load = Assert.Single(FootingDesign.Loads(PadSupport(Pad), [set]));
        // N = the pad's weight alone (the modal Fz cancel); my = −Σ rx Fz = −(−0.5 · −100 + 0.5 · 100) = −100, AEd 100; e = 100/108.
        Assert.Equal(108, load.N, 9);
        Assert.Equal(100.0 / 108, Math.Abs(load.EL), 9);
        Assert.True(load.Seismic);
        // The footing reads the size of the eccentricity, not its side, so each bound puts the spectral moment on the side that adds to
        // the static one: with no static moment it is the spectral part's own, in both bounds, and the bounds differ in N only.
        var lower = Assert.Single(FootingDesign.Loads(PadSupport(Pad), [set with { Sign = -1 }]));
        Assert.Equal(108, lower.N, 9);
        Assert.Equal(load.EL, lower.EL, 9);
    }

    [Fact]
    public void A_pad_seismic_bound_takes_the_moment_that_adds_to_the_static_one_with_either_axial_bound()
    {
        // Third review of the footing pull request. Static: N = 892 kN + the pad's 108 = 1000 kN with 100 kN·m along the length.
        // One mode's increment is N 500 kN with −100 kN·m: the combination gives magnitudes (500; 100), so the lower bound read
        // N = 500 kN with 100 − 100 = 0 kN·m, where the mode itself (N 500, M 100 + 100) puts the resultant 200/500 = 0.40 m out.
        // The footing reads |e|, so each bound takes |M| = 100 + 100 = 200 kN·m: the upper N = 1500 kN, e = 200/1500, the lower e = 0.40 m.
        var at = new Vec3(0, 0, -0.8);
        var staticPart = new[] { new NodeReaction(at, [0, 0, 892, 0, -100, 0]) };
        var mode = new[] { new NodeReaction(at, [0, 0, 500, 0, 100, 0]) };
        var set = new SupportReaction("seismic/+", "Seismic +", true, staticPart)
        {
            Sign = 1,
            Spectral = quantity => quantity(mode).Select(Math.Abs).ToArray(),
        };
        var upper = Assert.Single(FootingDesign.Loads(PadSupport(Pad), [set]));
        Assert.Equal(1500, upper.N, 9);
        Assert.Equal(200.0 / 1500, upper.EL, 9);
        var lower = Assert.Single(FootingDesign.Loads(PadSupport(Pad), [set with { Sign = -1 }]));
        Assert.Equal(500, lower.N, 9);
        Assert.Equal(0.4, lower.EL, 9);
        Assert.Equal(0, lower.EB, 9);
    }

    [Fact]
    public void A_strip_seismic_bound_takes_the_moment_that_adds_to_the_static_one_with_either_axial_bound()
    {
        // The same at a strip's station, per metre of its 6 m run (one foot at mid-length takes the whole run): static 600 kN and
        // 60 kN·m about the strip's axis, 100 kN/m and 10 kN·m/m; the mode's increment 300 kN with −60 kN·m, magnitudes (300; 60).
        // The lower bound: 300 kN, 50 kN/m with the strip's 22.95 kN/m = 72.95 kN/m, and |M| = 60 + 60 = 120 kN·m, 20 kN·m/m: eB = 20/72.95.
        // Taken as 60 − 60 = 0 it read the strip centred.
        var strip = new AnalyticalFooting("strip", 1.0, 1.0, 0.4, 1.0, 0.2, 0, null, 0.68);
        var support = new AnalyticalSupport("strip", "Strip", SupportSpec.Fixed("test"), LineA: new Vec2(0, 0), LineB: new Vec2(6, 0), Width: 1.0, Bottom: -1.0, Top: 0.4) { Footing = strip };
        var at = new Vec3(3, 0, -1.0);
        var staticPart = new[] { new NodeReaction(at, [0, 0, 600, 60, 0, 0]) };
        var mode = new[] { new NodeReaction(at, [0, 0, 300, -60, 0, 0]) };
        var set = new SupportReaction("seismic/+", "Seismic +", true, staticPart)
        {
            Sign = 1,
            Spectral = quantity => quantity(mode).Select(Math.Abs).ToArray(),
        };
        var upper = Assert.Single(FootingDesign.Loads(support, [set]));
        Assert.Equal(150 + 22.95, upper.N, 9);
        Assert.Equal(20 / (150 + 22.95), upper.EB, 9);
        var lower = Assert.Single(FootingDesign.Loads(support, [set with { Sign = -1 }]));
        Assert.Equal(50 + 22.95, lower.N, 9);
        Assert.Equal(20 / (50 + 22.95), lower.EB, 9);
    }

    [Fact]
    public void A_profile_that_names_its_own_norm_is_cited_by_the_concrete_clauses_of_every_footing_check()
    {
        // Third review of the footing pull request: the concrete clauses cite the norm of the project's NDP profile, finished or not
        // (docs/plan-fem.md §12.3); the guide's and EN 1997-1's references stay as they are.
        var une = new ConcreteNdp("test-footing-norm", "Test: UNE EN 1992-1-1", Norm: "UNE EN 1992-1-1:2013");
        var c = C25 with { Ndp = une };
        var pressed = new FootingLoad("uls/1", "One", 1000, 0, 0);
        var done = FootingDesign.Check(Pad, [pressed], c).Checks;
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2.1(1)", Get(done, "footing.bars").Clause);
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2.2 (9.13), 9.1", Get(done, "footing.tension").Clause);
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2.2(5)", Get(done, "footing.anchorage").Clause);
        Assert.Equal("Guía CE 9.6.1 (9.23), UNE EN 1992-1-1:2013 9.8.2.2", Get(done, "footing.anchorageFull").Clause);
        var thin = new AnalyticalFooting("pad", 2.0, 2.0, 0.05, 0.5, 0.5);
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2.2", Get(FootingDesign.Check(thin, [pressed], c).Checks, "footing.tension").Clause);
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2.2", Get(FootingDesign.Check(Pad, [new FootingLoad("uls/2", "Up", -5, 0, 0)], c).Checks, "footing.tension").Clause);
        var past = FootingDesign.Check(Pad, [new FootingLoad("uls/3", "Far out", 1000, 1.1, 0)], c).Checks;
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2.2", Get(past, "footing.tension").Clause);
        Assert.Equal("EN 1997-1 Annex D", Get(past, "footing.outside").Clause);
    }

    [Fact]
    public void A_turned_pads_modal_moments_are_put_on_its_own_axes_before_the_modes_are_combined()
    {
        // The pad of 2.00 × 2.00 m turned 45°. Mode 1 puts +100 kN on the foot at (−0.5, 0) and −100 kN on the foot at (0.5, 0): about y
        // my = −Σ rx Fz = −(−0.5 · 100 + 0.5 · −100) = +100 kN·m (and nothing about x). Mode 2 does the same about x with the feet at
        // (0, ∓0.5): mx = Σ ry Fz = (−0.5 · 100 + 0.5 · −100) = −100 kN·m. Along the pad's length (cos 45° = sin 45° = 1/√2) each mode
        // gives |M| = 100/√2 = 70.71 kN·m, across it the same with opposite signs in the two modes; SRSS of 70.71 and 70.71 is
        // 100 kN·m on each axis. The footing's weight alone presses the soil (the modal Fz cancel): N = 108 kN, eL = eB = 100/108.
        // Combined on the global axes first (100 about each) and turned after, the turn adds the two to 0 along the length and 141.42 across.
        var feet1 = new[] { new Vec3(-0.5, 0, 0), new Vec3(0.5, 0, 0) };
        var feet2 = new[] { new Vec3(0, -0.5, 0), new Vec3(0, 0.5, 0) };
        var mode1 = new[] { new NodeReaction(feet1[0], [0, 0, 100, 0, 0, 0]), new NodeReaction(feet1[1], [0, 0, -100, 0, 0, 0]) };
        var mode2 = new[] { new NodeReaction(feet2[0], [0, 0, 100, 0, 0, 0]), new NodeReaction(feet2[1], [0, 0, -100, 0, 0, 0]) };
        var footing = Pad with { Angle = Math.PI / 4 };
        var set = new SupportReaction("seismic/+", "Seismic +", true, [])
        {
            Sign = 1,
            Spectral = quantity =>
            {
                var (a, b) = (quantity(mode1), quantity(mode2));
                return a.Zip(b, (x, y) => Math.Sqrt(x * x + y * y)).ToArray();
            },
        };
        var load = Assert.Single(FootingDesign.Loads(PadSupport(footing), [set]));
        Assert.Equal(108, load.N, 9);
        Assert.Equal(100.0 / 108, Math.Abs(load.EL), 9);
        Assert.Equal(100.0 / 108, Math.Abs(load.EB), 9);
    }
}
