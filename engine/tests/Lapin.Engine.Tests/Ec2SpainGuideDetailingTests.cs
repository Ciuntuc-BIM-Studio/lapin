using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Model;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// Detailing rules for slabs, columns and walls in Spain's guide to its Código Estructural, <i>Guía de aplicación del Código
/// Estructural a la edificación — Hormigón Armado</i> (Arroyo Portero and Calle García, March 2025, revised October 2025): §9.3
/// "Losas", §9.4 "Pilares" and §9.5 "Muros", printed pages 140-148 (GitHub #120). The guide works no element end to end in this
/// chapter: it states rules (minimum and maximum steel, bar spacings, link diameters, how many perimeters of punching links), so
/// each test works a rule out by hand at the page that prints it, with a member the rule's numbers come out round for. The values
/// are Spain's; they are also the Código Estructural's own Anejo 19 (BOE-A-2021-13681, §9.4, §9.5 and §9.6, BOE pages
/// 98430-98436), which the guide follows, and where the two differ the test says so.
/// <para>
/// What runs. The engine has, from this block: the layout of punching links (two perimeters at least, at most 0.75 d apart, the
/// legs 1.5 d apart, the least density of eq. 9.12), the note that a slab under 200 mm takes no shear reinforcement, the count of
/// bottom bars through an interior column, a column's least and greatest longitudinal steel, and a wall's vertical minimum and
/// greatest steel. Those tests run. Two of the guide's numbers differ from EN 1992-1-1's recommended ones, and the <c>es</c>
/// profile carries both: a column's least steel counts at most 400 MPa (eq. 9.14) and a wall's horizontal least steel is a share
/// of its section (eq. 9.20). A running test records each profile's value.
/// </para>
/// <para>
/// What is skipped, with the gap named in each test's skip reason: the spacing of a slab's bars (eq. 9.8), the steel at the
/// supports of a slab (pages 140-141), the effective width of an edge or a corner column (eqs 9.9 and 9.10), the share of a flat
/// slab's hogging steel over its column (page 141), the links of a one-way slab (eq. 9.11), a column's proportions, bar
/// diameters and bar counts, its links (eqs 9.16 and 9.17) and the restraint of its bars, a wall's tension-face share, bar
/// spacing and transverse steel. Each calls a stub at the end of the
/// class that says what the missing check would take, so removing a skip without writing the check fails the test rather than
/// passing it. No feature is built here.
/// </para>
/// <para>
/// Not here: the minimum steel of §9.3.1's first sentence (7.1.2 and 9.1), which <see cref="Ec2SpainGuideTests"/> holds for 9.1; the
/// secondary steel of 20 % of a one-way slab (page 140), which <c>Ec2RibbedSlabTests</c> holds for the ribbed floor, the only
/// slab the engine details one way (a solid slab is designed in both directions by Wood-Armer); the free-edge steel of Figure
/// 9.3.1.a; and the pieces of §9.3.4, which are products, not a detailing rule.
/// </para>
/// </summary>
public class Ec2SpainGuideDetailingTests
{
    // Taken by name, as a project names it: a missing profile reads the recommended one and fails on its values.
    static readonly ConcreteNdp Es = ConcreteNdp.Of("es");
    static readonly ConcreteValues C25 = new(25e6) { Ndp = Es };
    static readonly ConcreteValues C30 = new(30e6) { Ndp = Es };

    /// <summary>The same concrete with B400 steel, where fyd is 347.8 MPa, under the 400 MPa that eq. 9.14 caps the steel in compression at.</summary>
    static readonly ConcreteValues C25B400 = new(25e6, 400e6) { Ndp = Es };

    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    static double Val(JsonObject check, string name) => check["values"]!.AsArray().First(v => (string?)v!["name"] == name)!["value"]!.GetValue<double>();

    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>A column's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double>? n = null) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, n?.Invoke(x) ?? 0, 0, 0, 0, 0, mz(x))).ToList(), l);

    /// <summary>A square column of the given side (m) under a compression NEd (kN, a force in the engine's sign: compression negative), with no moment.</summary>
    static Check Column(ConcreteValues c, double side, double nEd)
    {
        var (checks, _) = ConcreteMembers.Check(new ConcreteMember(side, side, 3.0, true, c, 3.0, 3.0), [Set(3.0, _ => 0, _ => -nEd)]);
        return checks.Single(k => k.Key == "concrete.column");
    }

    /// <summary>
    /// A 6 × 4 m flat slab on one interior column (400 mm square, at the middle) and four edge columns, an area load in kN/m² on it,
    /// at the depth asked (m); with bottom bars of Ø16 in each direction at a step when one is asked (m), none otherwise.
    /// </summary>
    static (Fixture F, string Slab) FlatSlab(double thickness, double load, double? bottomStep = null)
    {
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        var type = f.Model.OfClass(IfcClass.SlabType).Single();
        f.Run("architecture.updateSlabType", new JsonObject
        {
            ["id"] = type.Id,
            ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = thickness, ["core"] = true }),
        });
        var interior = ColumnType(f, "C40x40");
        var edge = ColumnType(f, "CL40x40");
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = interior });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        foreach (var (cx, cy) in new[] { (3.0, 0.0), (3.0, 4.0), (0.0, 2.0), (6.0, 2.0) })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = cx, ["y"] = cy, ["typeId"] = edge });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = cx, ["y"] = cy });
        }
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = load });
        if (bottomStep is { } step)
            foreach (var (layer, angle) in new[] { ("B1", 0.0), ("B2", 90.0) })
                f.Run("rebar.addSet", new JsonObject { ["host"] = t.Slab, ["layer"] = layer, ["angle"] = angle, ["diameter"] = 0.016, ["step"] = step });
        return (f, t.Slab);
    }

    static string ColumnType(Fixture f, string name) => (string)f.Run("structure.createColumnType", new JsonObject
    {
        ["name"] = name, ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
    })!["id"]!;

    /// <summary>The interior column's punching row: the one with a u1 of its own, which the edge columns' rows (they show the interior u1 beside it) do not have.</summary>
    static JsonObject InteriorPunching(Fixture f, string slab)
    {
        var surface = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();
        return surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => ((string?)c["key"])?.StartsWith("concrete.punching") == true
            && c["values"]!.AsArray().Any(v => (string?)v!["name"] == "u1") && !c["values"]!.AsArray().Any(v => (string?)v!["name"] == "u1 (interior)"));
    }

    /// <summary>
    /// The first wall of a concrete floor on four concrete walls, 250 mm thick: the wall's reinforcement row (its surface's), with the
    /// project's NDP profile and fyk (Pa) set when they are asked for.
    /// </summary>
    static JsonObject WallBars(string? ndp = null, double? fyk = null)
    {
        var (f, _) = ShellAnalysisTests.FloorOnWalls(AnalysisRunTests.Concrete, "both");
        if (ndp is not null) f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = ndp, ["fyk"] = fyk ?? 500e6 });
        var wall = f.Model.OfClass(IfcClass.Wall).First().Id;
        var surface = Q(f, "check", new JsonObject { ["id"] = wall })["surfaces"]!.AsArray().Single()!.AsObject();
        Assert.Equal("wall", (string?)surface["kind"]);
        return surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.shellBars");
    }

    // --- 9.3 Losas ---------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0.15, true)]
    [InlineData(0.20, true)]
    [InlineData(0.25, false)]
    public void Section_9_3_1_page_141_an_interior_column_has_two_bottom_bars_each_way_through_it(double step, bool holds)
    {
        // §9.3.1, printed page 141: "En pilares interiores debe disponerse una armadura inferior (al menos 2 barras por dirección)
        // que atraviese el pilar." A 400 mm column with bottom bars every `step` (Ø16, both ways) has 0.4/step bars through it:
        // 2.67 at 150 mm and 2.0 at 200 mm hold the rule, 1.6 at 250 mm does not. Lapin counts the bars from the set's area (the
        // reader takes areas, not bar positions), so a fraction is what it reports.
        var (f, slab) = FlatSlab(0.2, 5, step);
        var note = (string)InteriorPunching(f, slab)["note"]!;
        Assert.True(holds == !note.Contains("9.4.1(3) asks two bottom bars each way through an internal column"), note);
        if (!holds)
            Assert.Contains("the bottom sets here give 1.6 in x and 1.6 in y bars of Ø16 mm", note);
    }

    [Fact]
    public void Section_9_3_1_page_141_a_column_no_bottom_bar_reaches_has_no_bars_through_it()
    {
        // The same rule where the slab has no bottom set at all: nothing passes through the column, and Lapin says there is nothing
        // to count rather than reading a number from the bars it would need.
        var (f, slab) = FlatSlab(0.2, 5);
        Assert.Contains("no bottom rebar set reaches the column in x, so the check reads none", (string)InteriorPunching(f, slab)["note"]!);
    }

    [Fact]
    public void Section_9_3_2_page_142_a_slab_under_200_mm_takes_no_shear_reinforcement()
    {
        // §9.3.2, printed page 142: "En losas de menos de 200 mm de canto no se puede considerar la armadura de cortante en el
        // cálculo", and §9.3.3 beside it: such slabs "se dimensionen para no necesitar armadura de punzonamiento". The same
        // 6 × 4 m slab on a 400 mm column, d = t − 46 mm (cover and bar):
        //   180 mm at 15 kN/m²: the concrete carries the punching (vEd at u1 under vRd,c), no links: the row stands.
        //   180 mm at 50 kN/m²: links are needed and a slab under 200 mm may not count them: the row is not verified.
        //   200 mm at 50 kN/m²: the same need, a slab of 200 mm may have them: the row is verified with its links.
        var sentence = "A slab under 200 mm deep takes no shear reinforcement (9.3.2(1))";
        var (lightF, lightSlab) = FlatSlab(0.18, 15);
        var light = InteriorPunching(lightF, lightSlab);
        Assert.Equal(0.18 - 0.046, Val(light, "d"), 9);
        Assert.StartsWith("No punching shear reinforcement required", (string)light["note"]!);
        Assert.DoesNotContain(sentence, (string)light["note"]!);
        Assert.True((bool)light["done"]!);

        var (thinF, thinSlab) = FlatSlab(0.18, 50);
        var thin = InteriorPunching(thinF, thinSlab);
        Assert.StartsWith("Punching shear reinforcement is required", (string)thin["note"]!);
        Assert.Contains(sentence, (string)thin["note"]!);
        Assert.False((bool)thin["done"]!);

        var (deepF, deepSlab) = FlatSlab(0.2, 50);
        var deep = InteriorPunching(deepF, deepSlab);
        Assert.Equal(0.2 - 0.046, Val(deep, "d"), 9);
        Assert.StartsWith("Punching shear reinforcement is required", (string)deep["note"]!);
        Assert.DoesNotContain(sentence, (string)deep["note"]!);
        Assert.True((bool)deep["done"]!);
    }

    [Fact]
    public void Section_9_3_3_page_142_143_the_links_a_slab_needs_follow_the_layout_and_the_least_density_of_the_guide()
    {
        // §9.3.3, printed pages 142-143: at least two perimeters, at most 0.75 d apart, the first more than 0.3 d from the column
        // (usually 0.5 d), the legs of one perimeter no more than 1.5 d apart (eq. 9.12's Asw,min is one leg), and
        // ρw,min = Asw,min/(sl st) ≥ 0.08 √fck/(1.5 fyk) (9.12) for vertical links, sl the radial spacing and st the one round a
        // perimeter. A 250 mm slab at 50 kN/m², C25/30 and B500: d = 250 − 46 = 204 mm, so 0.5 d = 0.102 m and 0.75 d = 0.153 m.
        var (f, slab) = FlatSlab(0.25, 50);
        var punching = InteriorPunching(f, slab);
        var (d, sr, n, outermost) = (Val(punching, "d"), Val(punching, "sr"), (int)Val(punching, "perimeters"), Val(punching, "outermost"));
        Assert.Equal(0.204, d, 9);
        Assert.True(n >= 2, $"{n} perimeters");
        Assert.True(sr <= 0.75 * d + 1e-9, $"sr {sr}, 0.75 d = {0.75 * d}");
        // The outermost perimeter is the first one (d/2) and n − 1 spacings further.
        // The row's values are rounded to four decimals, so the comparisons hold to a third.
        Assert.Equal(0.5 * d + (n - 1) * sr, outermost, 3);
        // Asw,min = 0.08 √25/(1.5 · 500) · sr · 1.5 d, in cm²; one leg at least.
        Assert.Equal(0.08 * Math.Sqrt(25) / (1.5 * 500) * sr * 1.5 * d * 1e4, Val(punching, "Asw,min"), 3);
    }

    [Fact]
    public void Section_9_3_3_page_143_a_joint_with_little_need_is_still_reinforced_with_two_perimeters()
    {
        // §9.3.3, printed page 143: "para nudos con poca necesidad de armadura transversal, puede armarse tan solo con dos
        // perímetros". A 400 mm column on a 200 mm slab of C30/37 (es profile) with ρx = 0.5 %, ρy = 0.4 % and VEd = 430 kN, β = 1.15:
        //   u0 = 4 · 0.4 = 1.6 m, u1 = 1.6 + 4π · 0.2 = 4.113 m; vEd at u1 = 1.15 · 430/(4.113 · 0.2) = 601.1 kN/m²;
        //   vRd,c = 0.12 · 2 · (100 · √(0.005 · 0.004) · 30)^(1/3) = 570.3 kN/m² (k = 1 + √(200/200) = 2), so a little over it;
        //   uout = β VEd/(vRd,c d) = 4.336 m, at (4.336 − 1.6)/2π = 0.435 m from the face; less kd = 0.3 m, the links stop 0.135 m out.
        // The zone from the first perimeter (0.5 d = 0.1 m) to there is 0.035 m, under one spacing of 0.75 d = 0.15 m: two
        // perimeters, 0.035 m apart, and the legs 1.5 d = 0.3 m apart (2 d = 0.4 m outside u1).
        var links = ConcreteDesign.PunchingReinforcement(0.4, 0.4, 0.2, 430, 1.15, 0.005 * 0.2, 0.004 * 0.2, C30);
        Assert.NotNull(links);
        var p = links!;
        var vRdc = 0.12 * 2.0 * Math.Cbrt(100 * Math.Sqrt(0.005 * 0.004) * 30) * 1000;
        var uout = 1.15 * 430 / (vRdc * 0.2);
        var last = (uout - 1.6) / (2 * Math.PI) - 1.5 * 0.2;
        Assert.Equal(4.3355, p.Uout, 3);
        Assert.Equal(uout, p.Uout, 9);
        Assert.Equal(0.1, p.First, 9);
        Assert.Equal(0.13538, p.Last, 4);
        Assert.Equal(last, p.Last, 9);
        Assert.Equal(2, p.Perimeters);
        Assert.Equal(last - 0.1, p.Sr, 9);
        Assert.Equal(0.3, p.StInner, 9);
        Assert.Equal(0.4, p.StOuter, 9);
        // 9.12: Asw,min = 0.08 √30/(1.5 · 500) · sr · st, one leg.
        Assert.Equal(0.08 * Math.Sqrt(30) / (1.5 * 500) * (last - 0.1) * 0.3, p.AswMin, 12);
    }

    [Fact(Skip = GapSlabSpacing)]
    public void Section_9_3_1_page_140_slab_bars_are_spaced_300_mm_or_three_times_the_depth_at_most()
    {
        // Eq. 9.8: smax,slabs ≤ min(300 mm, 3 h), in tension and in compression.
        Assert.Equal(0.24, MaxSlabBarSpacing(0.08), 9);
        Assert.Equal(0.30, MaxSlabBarSpacing(0.25), 9);
    }

    [Fact(Skip = GapSlabSupports)]
    public void Section_9_3_1_page_140_141_a_slab_has_steel_at_its_supports_in_proportion_to_its_span_steel()
    {
        // Page 140: at a linear end support of a simply supported slab, the bottom steel is at least 0.50 of the span's (here
        // 8.0 cm²/m: 4.0), anchored. Page 141: at an interior linear support the top steel is at least 0.25 of the span's bottom
        // steel (2.0 cm²/m) and runs at least 0.2 of the adjacent span (5 m: 1.0 m) from the support's face, continuous across it.
        var (endSteel, _) = SupportSteel(8.0, 5.0, interior: false);
        var (topSteel, extent) = SupportSteel(8.0, 5.0, interior: true);
        Assert.Equal(4.0, endSteel, 9);
        Assert.Equal(2.0, topSteel, 9);
        Assert.Equal(1.0, extent, 9);
    }

    [Fact(Skip = GapEffectiveWidth)]
    public void Section_9_3_1_page_141_eqs_9_9_and_9_10_the_steel_perpendicular_to_a_free_edge_is_laid_in_the_effective_width()
    {
        // Figure 9.3.1.b: at an edge column be = c2 + y (9.9), at a corner column be = z + y/2 (9.10), with c2 the column's side along
        // the edge, y the distance from the column's face to the free edge and z its other side. A 400 mm column 0.5 m from the edge:
        // be = 0.4 + 0.5 = 0.9 m at the edge, 0.4 + 0.25 = 0.65 m at the corner.
        Assert.Equal(0.9, EffectiveWidth(corner: false, c2: 0.4, y: 0.5, z: 0.4), 9);
        Assert.Equal(0.65, EffectiveWidth(corner: true, c2: 0.4, y: 0.5, z: 0.4), 9);
    }

    [Fact(Skip = GapColumnStrip)]
    public void Section_9_3_1_page_141_half_the_hogging_steel_over_an_interior_column_goes_in_a_quarter_of_the_frame_width()
    {
        // The Código Estructural's proposal for a flat slab: unless a stricter analysis says otherwise, half the virtual frame's
        // negative steel in a quarter of its width (the equivalent-frame method's 75 % in half the width is less concentrated).
        // A frame 6 m wide with 12 cm²/m of top steel has 72 cm²: half of it, 36 cm², in a quarter of the width, 1.5 m.
        var (steel, width) = ColumnStripSteel(12.0, 6.0);
        Assert.Equal(36.0, steel, 9);
        Assert.Equal(1.5, width, 9);
    }

    [Fact(Skip = GapSlabShearLinks)]
    public void Section_9_3_2_page_142_eq_9_11_the_links_of_a_one_way_slab_are_1_5_d_apart_across_it_at_most()
    {
        // Eq. 9.11: st,max = 1.5 d across the slab, with 9.2.4's least density where links are needed; d = 0.2 m: 0.3 m.
        Assert.Equal(0.3, MaxShearLinkSpacingAcross(0.2), 9);
    }

    // --- 9.4 Pilares -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Section_9_4_1_page_144_eq_9_13_a_column_has_at_least_a_tenth_of_its_axial_force_over_the_steel_strength()
    {
        // §9.4.1, printed page 144: As,min = 0.1 NEd/fyc,d (9.13) with fyc,d = min(fyd, 400 N/mm²) (9.14), the total of the four
        // faces. B400 steel: fyd = 400/1.15 = 347.8 MPa, under 400, so fyc,d = fyd; a 400 × 400 column at NEd = 1500 kN:
        // 0.1 · 1500/347.83 = 0.4313 · 10⁻³ m² = 4.31 cm², over 0.002 Ac = 3.2 cm² (EN 1992-1-1 9.5.2(2)'s floor, which the guide's
        // equation does not print and which does not govern here).
        var column = Column(C25B400, 0.4, 1500);
        Assert.Equal(0.1 * 1500 / (400.0 / 1.15 / 10), V(column, "As,min"), 9);
        Assert.Equal(4.3125, V(column, "As,min"), 4);
    }

    [Fact]
    public void Section_9_4_1_page_144_eq_9_13_at_B500_the_recommended_profile_takes_the_steel_strength_whole()
    {
        // The same column in B500 steel: fyd = 500/1.15 = 434.8 MPa. EN 1992-1-1 9.5.2(2) counts fyd whole, so under the recommended
        // profile As,min at NEd = 3000 kN is 0.1 · 3000/434.8 = 6.90 cm². Spain's cap is the next test's.
        var column = Column(new ConcreteValues(25e6), 0.4, 3000);
        Assert.Equal(6.9, V(column, "As,min"), 4);
    }

    [Fact]
    public void Section_9_4_1_page_144_eq_9_14_the_steel_strength_a_column_counts_is_capped_at_400_MPa()
    {
        // B500 steel under Spain's profile: fyc,d = min(434.8, 400) = 400 MPa, so As,min at NEd = 3000 kN is 0.1 · 3000/400 =
        // 7.50 cm², 9 % over the recommended 6.90.
        Assert.Equal(7.5, V(Column(C25, 0.4, 3000), "As,min"), 9);
    }

    [Theory]
    [InlineData(0.4, 64.0)]
    [InlineData(0.3, 36.0)]
    public void Section_9_4_1_page_145_eq_9_15_a_column_has_at_most_4_percent_of_its_section_in_steel(double side, double asMaxCm2)
    {
        // As,max = 0.04 Ac (9.15), outside the lapped zones: 0.4 × 0.4 m is 1600 cm², so 64 cm², and 0.3 × 0.3 m is 900 cm², so
        // 36 cm². The doubling at the laps is not a number of the check.
        Assert.Equal(asMaxCm2, V(Column(C25, side, 1500), "As,max"), 9);
    }

    [Fact(Skip = GapColumnProportions)]
    public void Section_9_4_page_144_a_column_has_its_larger_side_under_four_times_its_smaller()
    {
        Assert.True(ColumnProportionsHold(0.3, 1.1));
        Assert.False(ColumnProportionsHold(0.3, 1.2));
    }

    [Fact(Skip = GapColumnBars)]
    public void Section_9_4_1_page_144_145_a_column_has_bars_of_12_mm_at_least_one_in_each_corner_and_four_in_a_round_one()
    {
        // Bars of 12 mm or more; a polygon has a bar in each corner (a 400 mm rectangle: four); a round column has four at least
        // (six recommended).
        Assert.True(ColumnBarsHold(diameter: 0.012, corners: 4, polygon: true, bars: 4));
        Assert.False(ColumnBarsHold(diameter: 0.010, corners: 4, polygon: true, bars: 4));
        Assert.False(ColumnBarsHold(diameter: 0.016, corners: 4, polygon: false, bars: 3));
    }

    [Fact(Skip = GapColumnLinks)]
    public void Section_9_4_2_page_145_eq_9_16_a_columns_links_are_6_mm_or_a_quarter_of_its_largest_bar()
    {
        // φt ≥ max(6 mm, φmax/4): Ø25 bars: 6.25 mm, so Ø8 in practice; Ø16: 6 mm.
        Assert.Equal(0.00625, LinkDiameterLeast(0.025), 9);
        Assert.Equal(0.006, LinkDiameterLeast(0.016), 9);
    }

    [Fact(Skip = GapColumnLinks)]
    public void Section_9_4_2_page_145_146_eq_9_17_a_columns_links_are_spaced_15_bar_diameters_300_mm_or_its_smaller_side_at_most()
    {
        // st < min(15 φmin, 300 mm, least side): Ø16 bars in a 400 mm column: 240 mm. Times 0.6 within the column's larger side
        // above and below a slab, and in the laps where the bars exceed 12 mm (the guide; the Código Estructural, Anejo 19 9.5.3(4),
        // says 14 mm): 144 mm; and at least three links in a lap.
        Assert.Equal(0.24, LinkSpacingMost(0.016, 0.4, 0.4, nearSlabOrLap: false), 9);
        Assert.Equal(0.144, LinkSpacingMost(0.016, 0.4, 0.4, nearSlabOrLap: true), 9);
    }

    [Fact(Skip = GapColumnRestraint)]
    public void Section_9_4_2_page_146_a_columns_corner_bars_are_all_restrained_and_no_bar_is_over_150_mm_from_one_that_is()
    {
        // A bar is restrained if it has links in two directions. A 400 mm column with Ø16 bars every 150 mm and a link round them:
        // the corner bars are held and no bar is more than 150 mm from one; with the bars 200 mm apart the middle one is.
        Assert.True(BarsRestrained(0.4, 0.15));
        Assert.False(BarsRestrained(0.4, 0.20));
    }

    // --- 9.5 Muros ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Section_9_5_1_page_146_eqs_9_18_and_9_19_a_walls_vertical_steel_is_at_least_0_2_percent_and_at_most_4_percent_of_its_section()
    {
        // §9.5.1, printed page 146: As,min = 0.002 Ac (9.18) and As,max = 0.04 Ac (9.19) of vertical steel; the Código Estructural
        // (Anejo 19, 9.6.2, BOE page 98435) adds that where the minimum governs half goes in each face. A wall 250 mm thick on a metre:
        // Ac = 2500 cm²/m, so at least 5.0 cm²/m of vertical steel, 2.5 on each face, and at most 100 cm²/m. In a wall carrying a
        // 6 × 4 m floor at 2 kN/m² the minimum governs. Lapin's row reads its utilisation as the bars it needs over As,max:
        // 5.0/100 = 0.05. The local y of a wall is vertical (its x is horizontal).
        var row = WallBars();
        var (bottomY, topY) = (Val(row, "as,y bottom"), Val(row, "as,y top"));
        Assert.Equal(2.5, bottomY, 9);
        Assert.Equal(2.5, topY, 9);
        Assert.Equal(0.002 * 2500, bottomY + topY, 9);
        Assert.Equal(0.05, (double)row["utilisation"]!, 9);
    }

    [Fact]
    public void Section_9_5_2_page_147_eq_9_20_the_recommended_profile_lays_a_tenth_of_a_percent_of_horizontal_steel()
    {
        // The same wall's horizontal steel under the recommended profile. EN 1992-1-1 9.6.3 asks 25 % of the vertical steel or
        // 0.001 Ac, whichever is more: the 0.001 Ac = 2.5 cm²/m of the 250 mm wall, 1.25 cm²/m on each face, with no minimum of its
        // own in the row. Spain's share is the next test's.
        var row = WallBars();
        var (bottomX, topX) = (Val(row, "as,x bottom"), Val(row, "as,x top"));
        Assert.Equal(1.25, bottomX, 9);
        Assert.Equal(1.25, topX, 9);
        Assert.Equal(0.001 * 2500, bottomX + topX, 9);
        Assert.DoesNotContain(row["values"]!.AsArray(), v => (string?)v!["name"] == "as,min x");
    }

    [Theory]
    [InlineData(500e6, 4.0)]
    [InlineData(400e6, 5.0)]
    public void Section_9_5_2_page_147_eq_9_20_a_walls_horizontal_steel_is_0_32_percent_at_B500_and_0_4_at_B400(double fyk, double aFace)
    {
        // As,min = 0.004 Ac at fyk = 400 N/mm² and 0.0032 Ac at 500 (9.20), half on each face of a wall seen from both. The 250 mm
        // wall on a metre: 8.0 cm²/m at B500, 4.0 on each face; 10.0 at B400, 5.0 on each. The Código Estructural (Anejo 19, 9.6.3,
        // BOE page 98435) gives the same two values.
        var row = WallBars("es", fyk);
        Assert.Equal(aFace, Val(row, "as,x bottom"), 9);
        Assert.Equal(aFace, Val(row, "as,x top"), 9);
        Assert.Equal(aFace, Val(row, "as,min x"), 9);
        // The vertical steel stays 9.18's 0.002 Ac, half a face.
        Assert.Equal(2.5, Val(row, "as,y bottom"), 9);
    }

    [Fact]
    public void Section_9_5_2_page_147_a_wall_over_500_mm_counts_500_mm_of_it()
    {
        // The same page: walls over 50 cm thick take an effective area of 50 cm at most. An 800 mm wall at B500: 0.0032 × 500 mm =
        // 16.0 cm²/m, where the whole thickness would give 25.6.
        Assert.Equal(16.0, ConcreteDesign.WallHorizontalMin(0.8, C25)!.Value * 1e4, 9);
    }

    // Page 147 (eq. 9.21, Figure 9.5.2.a): the least horizontal steel is 0.002 Ac in the upper part of a wall over 2.5 m high, above
    // max(h/2, 2.5 m) from its base; below it the share of eq. 9.20 stays. The 250 mm wall on a metre, both faces: 0.0032 Ac is
    // 8.0 cm²/m at B500, 0.004 Ac is 10.0 at B400, and 0.002 Ac is 5.0 wherever it is reduced.
    [Theory]
    [InlineData(500e6, 6.0, 1.0, 8.0)]
    [InlineData(500e6, 6.0, 3.0, 8.0)]
    [InlineData(500e6, 6.0, 3.5, 5.0)]
    [InlineData(500e6, 4.0, 2.4, 8.0)]
    [InlineData(500e6, 4.0, 3.0, 5.0)]
    [InlineData(500e6, 2.5, 2.4, 8.0)]
    [InlineData(400e6, 6.0, 1.0, 10.0)]
    [InlineData(400e6, 6.0, 4.0, 5.0)]
    public void Section_9_5_2_page_147_eq_9_21_the_upper_part_of_a_tall_wall_takes_0_2_percent(double fyk, double h, double z, double cm2PerM)
    {
        var c = new ConcreteValues(25e6, fyk) { Ndp = Es };
        Assert.Equal(cm2PerM, ConcreteDesign.WallHorizontalMinAt(0.25, c, z, h)!.Value * 1e4, 9);
    }

    [Fact]
    public void Section_9_5_2_page_147_eq_9_21_the_reduced_share_counts_the_same_500_mm_of_thickness()
    {
        // An 800 mm wall above the reduced line takes 0.002 × 500 mm = 10.0 cm²/m, as eq. 9.20 counts it below.
        var c = new ConcreteValues(25e6, 500e6) { Ndp = Es };
        Assert.Equal(10.0, ConcreteDesign.WallHorizontalMinAt(0.8, c, 5.0, 6.0)!.Value * 1e4, 9);
    }

    [Fact]
    public void Section_9_5_2_page_147_eq_9_21_a_wall_of_the_shell_notes_the_upper_part_it_may_reduce()
    {
        // The 3 m walls of the floor: their upper part, above 2.5 m, may take 0.002 Ac, and the note says so; the joints are not checked.
        var row = WallBars("es", 500e6);
        Assert.Contains("0.002 Ac (9.21)", (string)row["note"]!);
        Assert.Contains("no joints are modelled", (string)row["note"]!);
    }

    [Fact(Skip = GapWallTensionFace)]
    public void Section_9_5_1_page_146_60_percent_of_a_walls_least_vertical_steel_goes_in_the_face_in_tension()
    {
        // 60 % of As,min on the tension face: 0.6 · 5.0 = 3.0 cm²/m of the 250 mm wall, 2.0 on the other.
        var (tension, other) = WallVerticalFaces(0.25, tensionFace: true);
        Assert.Equal(3.0, tension, 9);
        Assert.Equal(2.0, other, 9);
    }

    [Fact(Skip = GapWallSpacingAndLinks)]
    public void Section_9_5_1_to_9_5_3_page_146_148_a_walls_bars_are_spaced_and_tied_as_the_guide_says()
    {
        // Vertical bars no more than 400 mm or 3 t apart, horizontal ones no more than 400 mm (a 100 mm wall: 300 mm). Links
        // (as for a column, 9.4.2, with four times the thickness as its larger side) where the vertical steel on both faces is over
        // 0.02 Ac: 0.025 Ac is; 0.015 Ac is not.
        Assert.Equal(0.4, WallVerticalBarSpacingMost(0.25), 9);
        Assert.Equal(0.3, WallVerticalBarSpacingMost(0.10), 9);
        Assert.True(WallNeedsLinks(0.025));
        Assert.False(WallNeedsLinks(0.015));
    }

    // --- The checks the engine does not have: each says what it would take --------------------------------------------------------

    const string GapSlabSpacing = "Gap: the engine does not check the spacing of a solid slab's bars (eq. 9.8: 300 mm or 3 h): it designs areas a metre and reads the bars a rebar set lays only for the steel it provides.";
    const string GapSlabSupports = "Gap: the engine has no support-steel rule for a slab (the 0.5 and 0.25 shares of the span's steel and the 0.2 l extent): a solid slab's steel is Wood-Armer's at each node, not a detail at a linear support.";
    const string GapEffectiveWidth = "Gap: the engine does not work the effective width be of an edge or a corner column (eqs 9.9 and 9.10) nor lay the steel in it.";
    const string GapColumnStrip = "Gap: the engine has no virtual-frame split of a flat slab's hogging steel (half in a quarter of the width); a flat slab is a shell designed node by node.";
    const string GapSlabShearLinks = "Gap: the engine checks a one-way slab's shear only without shear reinforcement (concrete.slabShear) and designs no links for it, so eq. 9.11's st,max has nothing to read.";
    const string GapColumnProportions = "Gap: the engine does not check a column's proportions (larger side under four times the smaller, 9.4).";
    const string GapColumnBars = "Gap: the engine designs a column's steel as an area, with no bar diameters or counts, so a 12 mm least diameter, a corner bar and a round column's four bars have nothing to read.";
    const string GapColumnLinks = "Gap: the engine designs no column links (eqs 9.16 and 9.17: diameter, spacing, the 0.6 reduction near slabs and at laps).";
    const string GapColumnRestraint = "Gap: the engine does not lay a column's bars and links, so which bars are restrained cannot be read.";
    const string GapWallTensionFace = "Gap: a wall's least vertical steel is split half and half between its faces; the guide's 60 % on the tension face has no source in the check.";
    const string GapWallSpacingAndLinks = "Gap: the engine designs a wall's steel as areas on each face, with no bar spacing, and adds no links for a wall highly reinforced or in compression (9.5.3).";

    /// <summary>Eq. 9.8: the greatest spacing (m) of a slab's bars, depth h (m).</summary>
    static double MaxSlabBarSpacing(double h) => throw Missing("eq. 9.8's spacing of a slab's bars");

    /// <summary>Pages 140-141: the steel (cm²/m) at a support from the span's bottom steel, and how far it runs (m) from the support's face along a span of the given length; (bottom share, 0) at an end support, (top share, length) at an interior one.</summary>
    static (double As, double Extent) SupportSteel(double spanBottomAs, double span, bool interior) => throw Missing("the steel at a slab's supports of page 140");

    /// <summary>Eqs 9.9 and 9.10: the effective width be (m) of an edge or corner column, y from the column's face to the free edge.</summary>
    static double EffectiveWidth(bool corner, double c2, double y, double z) => throw Missing("the effective width of eqs 9.9 and 9.10");

    /// <summary>Page 141: the steel (cm²) and the width (m) of the strip that takes half the virtual frame's hogging steel, from its steel a metre (cm²/m) and its width (m).</summary>
    static (double As, double Width) ColumnStripSteel(double hoggingAsPerMetre, double frameWidth) => throw Missing("the column strip of page 141");

    /// <summary>Eq. 9.11: the greatest spacing (m) of a one-way slab's shear links across it, at an effective depth d (m).</summary>
    static double MaxShearLinkSpacingAcross(double d) => throw Missing("eq. 9.11 for a one-way slab's links");

    /// <summary>§9.4: whether the larger side (m) is under four times the smaller.</summary>
    static bool ColumnProportionsHold(double smaller, double larger) => throw Missing("a column's proportions of 9.4");

    /// <summary>§9.4.1: whether a column's bar diameter (m), count and shape hold the rule.</summary>
    static bool ColumnBarsHold(double diameter, int corners, bool polygon, int bars) => throw Missing("a column's bars of 9.4.1");

    /// <summary>Eq. 9.16: the least diameter (m) of a column's links for its largest bar (m).</summary>
    static double LinkDiameterLeast(double largestBar) => throw Missing("eq. 9.16's link diameter");

    /// <summary>Eq. 9.17: the greatest spacing (m) of a column's links for its least bar and its two sides (m), reduced by 0.6 near a slab or in a lap.</summary>
    static double LinkSpacingMost(double leastBar, double side1, double side2, bool nearSlabOrLap) => throw Missing("eq. 9.17's link spacing");

    /// <summary>Page 146: whether every corner bar is restrained and no bar is over 150 mm from a restrained one, for a column side (m) and the bar step (m).</summary>
    static bool BarsRestrained(double side, double barStep) => throw Missing("the restraint of a column's bars");

    /// <summary>Page 146: a wall's least vertical steel (cm²/m) on the tension face and on the other.</summary>
    static (double Tension, double Other) WallVerticalFaces(double thickness, bool tensionFace) => throw Missing("the 60 % on the tension face of 9.5.1");

    /// <summary>Pages 146-147: the greatest spacing (m) of a wall's vertical bars, thickness t (m).</summary>
    static double WallVerticalBarSpacingMost(double thickness) => throw Missing("a wall's bar spacing of 9.5.1");

    /// <summary>Pages 147-148: whether a wall with that vertical steel on both faces (a fraction of Ac) needs links.</summary>
    static bool WallNeedsLinks(double verticalSteelOverAc) => throw Missing("a wall's transverse steel of 9.5.3");

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
