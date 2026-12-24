using Lapin.Analysis.Design;
using static Lapin.Analysis.Design.FireResistance;

namespace Lapin.Engine.Tests;

/// <summary>
/// Fire resistance in Spain's guide to its Código Estructural, <i>Guía de aplicación del Código Estructural a la edificación —
/// Hormigón Armado</i> (March 2025, revised October 2025), §4.2, printed pages 45-51 (GitHub #120). The guide gives no fire
/// check of its own: it copies the tabulated method of the Código Técnico's DB SI, Anexo C (pages 45 and 46: "se ha optado por
/// incluir las tablas del CTE"), which asks a member for a minimum size and a minimum equivalent axis distance a_m of its bars
/// by the resistance R (REI where the member also separates: Tables 4.2.1.a, 4.2.2.a, 4.2.3.a and 4.2.4.a, clauses 4.2.5 and
/// 4.2.6). It works no element end to end, so the examples here are chosen from its tables, each worked out by hand at the
/// printed page it names.
/// <para>
/// What exists. <see cref="FireResistance"/> reads the guide's four tables as printed and its clauses 4.2.1-4.2.6, the corrected mean
/// a_m of page 46 and the cover that a_m asks; the one thing of the block the engine had before it, <see cref="ConcreteValues.Edge"/>
/// (the distance from a face to a bar's axis, page 46's "recubrimiento mecánico"), is what a test turns into a_m. The check does
/// not lay out the bars of a member: each example gives them. The design run's row for a beam or column is in <see cref="DesignRunFireResistanceTests"/>. A FireRating on a wall type or a door (<c>Pset_WallCommon</c>) is
/// text for schedules that no check reads.
/// </para>
/// <para>
/// The Código Estructural's own Anejo 20 (BOE-A-2021-13681) has other tables, and the guide says so on page 45 ("criterios
/// levemente distintos"). Where a test's element reads differently there, the test says so: its solid-slab Table A20.5.8
/// (BOE page 98534) asks 30 mm at REI 90 one way against the guide's 25 mm; its simply supported beams, Table A20.5.5 (page
/// 98531), ask 55 mm at R 120 for a 300 mm beam against 40 mm; its two-way ribbed slabs, Table A20.5.10 (page 98536), ask 40
/// mm with a 300 mm rib at REI 120 against 35 mm. The tests follow the guide.
/// </para>
/// <para>
/// A misprint. Table 4.2.3.a's second footnote reads "l_x &gt; l_y", while its columns run l_y/l_x from 1.5 to 2, which needs
/// l_y to be the longer span; Anejo 20's Table A20.5.8 says so ("ly es la mayor luz"). The tests read l_y as the longer span.
/// </para>
/// <para>
/// Left out: the isotherm method (page 46, CodE Anejo 20 Appendix B); the 250 mm least size of a column cast in place (Table
/// 4.2.1.a note 2); the REI reading of a wall exposed on one face (note 3); the tapered beam's width read at the tension
/// steel's height and a flat beam with side haunches over 100 mm taken as a slab (pages 47-48); l_y/l_x of exactly 1.5, which
/// both columns of Table 4.2.3.a print; the two-way slab's four supported edges (Anejo 20 asks it, the guide does not); the
/// slab thickness h_min of a ribbed slab, which Table 4.2.4.a does not say belongs to the slab between the ribs; and the
/// 4.2.6 protective layers by test (UNE ENV 13381-3).
/// </para>
/// </summary>
public class Ec2SpainGuideFireResistanceTests
{
    [Fact]
    public void Page_46_the_mechanical_cover_to_a_bars_axis_is_the_geometric_cover_plus_the_link_plus_half_the_bar()
    {
        // §4.2, printed page 46: "El recubrimiento geométrico se mide hasta la generatriz más exterior de la barra y el mecánico
        // hasta el eje de la barra". The a_m of the tables is a mechanical cover; §1.3 turns it into the nominal (geometric)
        // cover c_nom, which is measured to the outer face of the links. A beam with c_nom 30 mm, links ϕ8 and bars ϕ20 has its
        // bars' axis 30 + 8 + 20/2 = 48 mm from the face, which is what the engine takes for d.
        var beam = new ConcreteValues(30e6, Cover: 0.030, Bar: 0.020, Stirrup: 0.008);
        Assert.Equal(0.048, beam.Edge, 9);
        // The other way, as §1.3 uses a table's a_m: 40 mm to the axis of ϕ25 bars in ϕ8 links is a cover of 40 − 8 − 25/2 = 19.5 mm.
        Assert.Equal(0.040, new ConcreteValues(30e6, Cover: 0.0195, Bar: 0.025, Stirrup: 0.008).Edge, 9);
    }

    [Fact]
    public void Page_46_the_simplified_a_m_is_the_mean_of_the_bars_axis_distances_less_10_mm_at_corners_and_5_mm_elsewhere()
    {
        // §4.2, printed page 46: a_m "se calcula, de forma simplificada, como la media de los recubrimientos mecánicos corregidos
        // de las barras, restando a las barras de esquina 10 mm y al resto de barras 5 mm" (the exact form is CTE DB SI C.2.1,
        // which the guide points to). A 300 mm square column with eight ϕ20 bars, four in the corners and four at mid-face, in ϕ8
        // links under 30 mm of cover: every bar's axis is 48 mm from its face, so the corners count 38 mm and the others 43 mm
        // and a_m = (4 × 38 + 4 × 43)/8 = 40.5 mm. The same 40.5 mm is the mean of a beam's four ϕ20 bars in one layer (two in
        // the corners, two between: (2 × 38 + 2 × 43)/4), which the examples below reuse.
        var axis = new ConcreteValues(30e6, Cover: 0.030, Bar: 0.020, Stirrup: 0.008).Edge * 1000;
        var bars = Enumerable.Repeat((axis, true), 4).Concat(Enumerable.Repeat((axis, false), 4)).ToArray();
        Assert.Equal(40.5, MeanAxisDistance(bars), 6);
    }

    [Fact]
    public void Clause_1_3_1_the_fire_cover_to_the_links_that_a_m_40_asks_of_the_column_is_29_5_mm()
    {
        // §1.3-1.3.2, printed pages 6-7, and §4.2, page 46: c_min is the largest of the covers for bond (c_min,b = the bar's
        // diameter, 1.3.2), durability (Table 4.1.3.a, page 44) and fire (page 45), and c_nom = c_min + Δc_dev (eq. 1.1) with
        // Δc_dev = 10 mm; the guide does not say whether the tolerance applies to a fire cover, and this reads its chain literally.
        // The 300 mm column above must reach a_m = 40 mm for R 120 (Table 4.2.1.a), and its mean correction is (4 × 10 + 4 × 5)/8 =
        // 7.5 mm, so its bars' axes are to lie 47.5 mm from the faces: with ϕ8 links and ϕ20 bars that is a cover to the links of
        // 47.5 − 8 − 10 = 29.5 mm. Bond asks 20 mm and durability, XC1 with CEM I and fck between 25 and 40 MPa, 15 mm (Table
        // 4.1.3.a), so fire governs: c_min = 29.5 mm and c_nom = 39.5 mm. The largest of the three and the tolerance are the cover
        // design's (Ec2SpainGuideExposureCoverTests); this test holds the fire term they take.
        Assert.Equal(7.5, MeanCorrection(corners: 4, others: 4), 6);
        Assert.Equal(29.5, CoverToLinks(requiredAm: 40, meanCorrection: 7.5, bar: 20, link: 8), 6);
    }

    [Fact]
    public void Table_4_2_1_a_a_300_mm_column_with_a_m_40_5_is_R_120_and_not_R_180()
    {
        // §4.2.1, Table 4.2.1.a, printed page 47 (CTE DB SI C.2.2): columns of 3 or 4 exposed faces, "lado menor b_min / a_m": R 90
        // 250/30, R 120 250/40, R 180 350/45. The 300 mm column above (a_m = 40.5 mm) clears R 120 (300 ≥ 250, 40.5 ≥ 40) and misses
        // R 180 on both counts (300 < 350, 40.5 < 45). (Anejo 20's own column tables, A20.5.2a-b, depend on the load level μfi and
        // are not the guide's.)
        Assert.True(ColumnMeets(120, 300, 40.5));
        Assert.False(ColumnMeets(180, 300, 40.5));
        Assert.True(ColumnMeets(90, 300, 40.5));
    }

    [Fact]
    public void Clause_4_2_1_a_column_over_2_percent_steel_beyond_R_90_carries_it_on_all_its_faces()
    {
        // §4.2.1, printed page 47: "Para resistencias al fuego mayores que R 90 y cuando la armadura del soporte sea superior al
        // 2 % de la sección de hormigón, dicha armadura se distribuirá en todas sus caras". The eight ϕ20 of the 300 mm column are
        // 8 × 314.16 = 2513 mm², 2.79 % of 90 000 mm²: at R 120 they go on every face (they do, four corners and four at mid-face);
        // at R 90, the limit itself, nothing is asked; four ϕ20 (1.40 %) are under the 2 % at any R.
        Assert.True(BarsOnAllFaces(120, 8 * 314.159, 300 * 300));
        Assert.False(BarsOnAllFaces(90, 8 * 314.159, 300 * 300));
        Assert.False(BarsOnAllFaces(120, 4 * 314.159, 300 * 300));
    }

    [Fact]
    public void Table_4_2_1_a_a_200_mm_bearing_wall_is_R_90_exposed_on_both_faces_and_R_120_on_one()
    {
        // §4.2.1, Table 4.2.1.a, printed page 47: bearing walls "expuesto por ambas caras" R 90 160/25, R 120 180/35; "expuesto por
        // una cara" R 120 160/25, R 180 200/40. A 200 mm wall with a_m = 30 mm: on both faces it clears R 90 (200 ≥ 160, 30 ≥ 25) and
        // misses R 120 (30 < 35); on one face it clears R 120 (30 ≥ 25) and misses R 180 (30 < 40, though 200 ≥ 200).
        Assert.True(WallMeets(90, 200, 30, bothFaces: true));
        Assert.False(WallMeets(120, 200, 30, bothFaces: true));
        Assert.True(WallMeets(120, 200, 30, bothFaces: false));
        Assert.False(WallMeets(180, 200, 30, bothFaces: false));
    }

    [Fact]
    public void Table_4_2_2_a_a_300_by_500_beam_with_a_m_40_5_is_R_120_by_option_3_on_three_faces()
    {
        // §4.2.2, Table 4.2.2.a, printed pages 47-48 (CTE DB SI C.2.3): "b_min / a_m" in four options, and a least web b_0,min.
        // R 120 reads 200/50, 250/45, 300/40, 500/35 with b_0,min 120. The beam above, four ϕ20 in one layer (a_m = 40.5 mm) and a
        // rectangular 300 mm web: option 1 misses on a_m (40.5 < 50), option 2 on a_m (40.5 < 45), option 4 on width (300 < 500);
        // option 3 holds (300 ≥ 300, 40.5 ≥ 40) and so does the web. R 180 asks a_m of 50 mm at the least (option 4): no option.
        // (Anejo 20's Table A20.5.5, BOE page 98531, asks 55 mm for a 300 mm beam at R 120, so by it the same beam is R 90.)
        Assert.Equal(3, BeamOption(120, b: 300, am: 40.5, web: 300, fourFacesArea: null));
        Assert.Equal(0, BeamOption(180, b: 300, am: 40.5, web: 300, fourFacesArea: null));
        Assert.Equal(1, BeamOption(90, b: 300, am: 40.5, web: 300, fourFacesArea: null));
    }

    [Fact]
    public void Clause_4_2_2_a_beam_exposed_on_every_face_also_needs_an_area_of_twice_b_min_squared()
    {
        // §4.2.2, printed page 47: "En el caso de vigas expuestas en todas sus caras deberá verificarse, además de las condiciones
        // de la tabla anterior, que el área de la sección transversal de la viga no sea inferior a 2 (b_min)²". The 300 × 500 beam
        // is 150 000 mm²: option 3 of R 120 (b_min 300) asks 2 × 300² = 180 000 mm² and fails, with no other option for it; at R 90
        // option 1 (b_min 150) asks only 45 000 mm² and holds.
        Assert.Equal(0, BeamOption(120, b: 300, am: 40.5, web: 300, fourFacesArea: 300 * 500));
        Assert.Equal(1, BeamOption(90, b: 300, am: 40.5, web: 300, fourFacesArea: 300 * 500));
    }

    [Fact]
    public void Clause_4_2_2_negative_steel_over_a_support_runs_33_percent_of_the_span_at_25_percent_from_R_90()
    {
        // §4.2.2, printed page 47, repeated for solid slabs on line supports (4.2.3, page 49), two-way ribbed slabs on line
        // supports (4.2.4, page 50) and continuous one-way floors (4.2.5, page 50): "Para una resistencia al fuego R 90 o mayor,
        // la armadura de negativos de vigas continuas se prolongará hasta el 33 % de la longitud del tramo con una cuantía no
        // inferior al 25 % de la requerida en los extremos". A 6.0 m span over a support of four ϕ20 (1256.6 mm²): from R 90 the
        // negatives run 0.33 × 6.0 = 1.98 m, with at least 0.25 × 1256.6 = 314.2 mm²; at R 60 nothing is asked.
        var steel = NegativeSteel(90, span: 6.0, supportSteel: 4 * 314.159);
        Assert.NotNull(steel);
        Assert.Equal(1.98, steel!.Value.Length, 6);
        Assert.Equal(314.16, steel.Value.MinArea, 2);
        Assert.Null(NegativeSteel(60, span: 6.0, supportSteel: 4 * 314.159));
    }

    [Fact]
    public void Clauses_4_2_3_and_4_2_4_on_point_supports_20_percent_of_the_top_steel_runs_the_whole_span_from_R_90()
    {
        // §4.2.3, printed page 49, and §4.2.4, page 50: on point supports "el 20 % de la armadura superior sobre soportes deberá
        // prolongarse a lo largo de todo el tramo" for R 90 or more (in a ribbed slab, spread along the support band). Over a column
        // with 1500 mm² of top steel that is 0.20 × 1500 = 300 mm² through the span at R 90, and none at R 60.
        Assert.Equal(300, TopSteelThroughSpan(90, topSteelOverSupport: 1500), 6);
        Assert.Equal(0, TopSteelThroughSpan(60, topSteelOverSupport: 1500), 6);
    }

    [Fact]
    public void Table_4_2_3_a_a_160_mm_one_way_slab_with_a_m_31_is_REI_90_not_REI_120()
    {
        // §4.2.3, Table 4.2.3.a, printed page 49 (CTE DB SI C.2.3.3): one-way, a_m REI 90 25 mm (h_min 100), REI 120 35 mm (h_min
        // 120). A 160 mm slab with ϕ12 bars under 30 mm of cover, no links: 30 + 12/2 = 36 mm to the axis, less 5 mm (page 46) is
        // a_m = 31 mm. It clears REI 90 and misses REI 120 (31 < 35), though h = 160 ≥ 120. The correction matters: the 36 mm
        // before it would have cleared REI 120. (Anejo 20's one-way column asks 30 and 40 mm, so by it also REI 90.)
        var axis = new ConcreteValues(25e6, Cover: 0.030, Bar: 0.012, Stirrup: 0).Edge * 1000;
        Assert.Equal(36, axis, 6);
        Assert.True(SlabMeets(90, 160, axis - 5, lyOverLx: null, separating: true));
        Assert.False(SlabMeets(120, 160, axis - 5, lyOverLx: null, separating: true));
    }

    [Fact]
    public void Table_4_2_3_a_a_two_way_slab_asks_less_the_squarer_it_is()
    {
        // §4.2.3, Table 4.2.3.a, printed page 49: two-way a_m, l_y/l_x up to 1.5: REI 120 20 mm, REI 180 30 mm (h_min 150), REI 240
        // 50 mm (h_min 175); l_y/l_x from 1.5 to 2: REI 120 30 mm, REI 180 40 mm. The slab above (160 mm, a_m = 31 mm in its lower
        // layer) on a 4.0 × 5.0 m panel, l_y/l_x = 1.25, clears REI 180 (31 ≥ 30, 160 ≥ 150) and misses REI 240 (h and a_m); on a
        // 4.0 × 7.2 m panel, l_y/l_x = 1.8, it clears REI 120 (31 ≥ 30) and misses REI 180 (31 < 40). Anejo 20 reads the same here,
        // by its columns 4 and 5.
        Assert.True(SlabMeets(180, 160, 31, lyOverLx: 5.0 / 4.0, separating: true));
        Assert.False(SlabMeets(240, 160, 31, lyOverLx: 5.0 / 4.0, separating: true));
        Assert.True(SlabMeets(120, 160, 31, lyOverLx: 7.2 / 4.0, separating: true));
        Assert.False(SlabMeets(180, 160, 31, lyOverLx: 7.2 / 4.0, separating: true));
    }

    [Fact]
    public void Clause_4_2_3_a_slab_needs_h_min_only_when_it_must_separate_and_a_screed_counts_towards_it()
    {
        // §4.2.3, printed pages 48-49: "si la losa debe cumplir una función de compartimentación de incendios (criterios R, E e I)
        // su espesor deberá ser al menos el que se establece en la tabla, pero cuando se requiera únicamente una función resistente
        // (criterio R) basta con que el espesor sea el necesario [...] a temperatura ambiente"; the screed (solado) may count, if
        // the project says it cannot be thinned. A 90 mm one-way slab with a_m = 31 mm: as a load-bearing slab only it holds R 90
        // (a_m 25), but REI 90 needs 100 mm and fails; with a 20 mm screed counted it is 110 mm and holds REI 90; REI 60 (80 mm,
        // a_m 20) holds without the screed.
        Assert.True(SlabMeets(90, 90, 31, lyOverLx: null, separating: false));
        Assert.False(SlabMeets(90, 90, 31, lyOverLx: null, separating: true));
        Assert.True(SlabMeets(90, 90 + 20, 31, lyOverLx: null, separating: true));
        Assert.True(SlabMeets(60, 90, 31, lyOverLx: null, separating: true));
    }

    [Fact]
    public void Table_4_2_4_a_ribs_of_160_mm_with_a_m_40_5_hold_REI_90_and_ribs_of_250_mm_REI_120()
    {
        // §4.2.4, Table 4.2.4.a, printed page 50 (CTE DB SI C.2.3.4): "b_min / a_m" in three options. REI 90 reads 120/40, 200/30,
        // 250/25; REI 120 reads 160/50, 250/40, 300/35; REI 180 reads 200/70, 300/60, 400/55. With a_m = 40.5 mm, a rib of 160 mm
        // holds REI 90 by option 1 (160 ≥ 120, 40.5 ≥ 40) and misses REI 120 (40.5 < 50 for option 1, 160 < 250 for option 2); a
        // rib of 250 mm holds REI 120 by option 2 (250/40) and misses REI 180 (every option asks more than 40.5 mm).
        // Anejo 20's Table A20.5.10 (BOE page 98536) reads 160/60, 190/55 and 300/40 at REI 120, so by it the 250 mm rib misses REI 120 and is REI 90.
        Assert.Equal(1, RibOption(90, rib: 160, am: 40.5));
        Assert.Equal(0, RibOption(120, rib: 160, am: 40.5));
        Assert.Equal(2, RibOption(120, rib: 250, am: 40.5));
        Assert.Equal(0, RibOption(180, rib: 250, am: 40.5));
    }

    [Fact]
    public void Clause_4_2_5_a_floor_takes_the_slab_table_to_R_120_with_infill_and_a_lower_finish_and_the_beam_table_otherwise()
    {
        // §4.2.5, printed pages 50-51 (CTE DB SI C.2.3.5): with ceramic or concrete infill and a lower finish, up to R 120 it is
        // enough to meet the a_m of the solid slabs (4.2.3, one-way column); above R 120, or with other infill, or with no finish
        // under it, the floor meets the beam table with three faces exposed (4.2.2).
        Assert.Equal("4.2.3.a", FloorTable(120, ceramicOrConcreteInfill: true, lowerFinish: true));
        Assert.Equal("4.2.2.a", FloorTable(180, ceramicOrConcreteInfill: true, lowerFinish: true));
        Assert.Equal("4.2.2.a", FloorTable(90, ceramicOrConcreteInfill: false, lowerFinish: true));
        Assert.Equal("4.2.2.a", FloorTable(90, ceramicOrConcreteInfill: true, lowerFinish: false));
    }

    [Fact]
    public void Clause_4_2_6_gypsum_plaster_counts_as_1_8_times_its_thickness_of_concrete_and_a_ceramic_infill_as_twice()
    {
        // §4.2.6, printed page 51: "Los revestimientos con mortero de yeso pueden considerarse como espesores adicionales de
        // hormigón equivalentes a 1,8 veces su espesor real. Cuando estén aplicados en techos, [...] para valores mayores que R 120
        // su aportación solo puede justificarse mediante ensayo", and (page 51) "las bovedillas cerámicas pueden considerarse como
        // espesores adicionales de hormigón equivalentes a dos veces el espesor real de la bovedilla". 15 mm of gypsum plaster on a
        // ceiling at R 120 are 27 mm of concrete, 20 mm on a wall at R 180 are 36 mm, and on a ceiling at R 180 nothing; a 25 mm
        // ceramic infill piece is 50 mm.
        Assert.Equal(27, EquivalentConcrete(FireLayer.GypsumPlaster, 15, 120, onCeiling: true), 6);
        Assert.Equal(36, EquivalentConcrete(FireLayer.GypsumPlaster, 20, 180, onCeiling: false), 6);
        Assert.Equal(0, EquivalentConcrete(FireLayer.GypsumPlaster, 20, 180, onCeiling: true), 6);
        Assert.Equal(50, EquivalentConcrete(FireLayer.CeramicInfill, 25, 120, onCeiling: false), 6);
    }

    [Fact]
    public void Clause_4_2_5_a_ceiling_plaster_lifts_a_joist_floor_from_REI_60_to_REI_120()
    {
        // §4.2.5 and §4.2.6, printed pages 50-51: for a floor with ceramic infill the a_m of a one-way solid slab is to be met, and
        // the equivalent concrete of the finish counts towards it. Joist bars of ϕ16 under 20 mm of cover, no links at the soffit:
        // 20 + 16/2 = 28 mm to the axis, less 5 mm is a_m = 23 mm, which holds REI 60 (20 mm) and misses REI 90 (25 mm). With 15 mm
        // of gypsum plaster on the ceiling, 27 mm of equivalent concrete (4.2.6), the distance is 23 + 27 = 50 mm, which clears
        // REI 120 (35 mm); the plaster is counted at R 120, the last rating the method takes (above, 4.2.2).
        var axis = new ConcreteValues(25e6, Cover: 0.020, Bar: 0.016, Stirrup: 0).Edge * 1000;
        Assert.Equal(28, axis, 6);
        Assert.True(SlabMeets(60, 250, axis - 5, lyOverLx: null, separating: false));
        Assert.False(SlabMeets(90, 250, axis - 5, lyOverLx: null, separating: false));
        var plaster = EquivalentConcrete(FireLayer.GypsumPlaster, 15, 120, onCeiling: true);
        Assert.Equal(50, axis - 5 + plaster, 6);
        Assert.True(SlabMeets(120, 250, axis - 5 + plaster, lyOverLx: null, separating: false));
    }

    // The tables as the guide prints them (pages 47-49), typed here from the page and not from the code: each printed pair is met, and
    // a millimetre short of it in the size or in a_m is not. The examples above read single cells; a slipped digit in another cell
    // would pass them.
    static readonly int[] Rated = [30, 60, 90, 120, 180, 240];

    [Fact]
    public void Table_4_2_1_a_page_47_columns_and_walls_meet_each_printed_pair_and_not_a_millimetre_short()
    {
        (double B, double A)[] columns = [(150, 15), (200, 20), (250, 30), (250, 40), (350, 45), (400, 50)];
        (double B, double A)[] wallOneFace = [(100, 15), (120, 15), (140, 20), (160, 25), (200, 40), (250, 50)];
        (double B, double A)[] wallBothFaces = [(120, 15), (140, 15), (160, 25), (180, 35), (250, 45), (300, 50)];
        for (var i = 0; i < Rated.Length; i++)
        {
            var r = Rated[i];
            Assert.True(ColumnMeets(r, columns[i].B, columns[i].A), $"column R {r}");
            Assert.False(ColumnMeets(r, columns[i].B - 1, columns[i].A), $"column R {r} a size short");
            Assert.False(ColumnMeets(r, columns[i].B, columns[i].A - 1), $"column R {r} an axis distance short");
            Assert.True(WallMeets(r, wallOneFace[i].B, wallOneFace[i].A, bothFaces: false), $"wall on one face R {r}");
            Assert.False(WallMeets(r, wallOneFace[i].B - 1, wallOneFace[i].A, bothFaces: false), $"wall on one face R {r} a size short");
            Assert.False(WallMeets(r, wallOneFace[i].B, wallOneFace[i].A - 1, bothFaces: false), $"wall on one face R {r} an axis distance short");
            Assert.True(WallMeets(r, wallBothFaces[i].B, wallBothFaces[i].A, bothFaces: true), $"wall on both faces R {r}");
            Assert.False(WallMeets(r, wallBothFaces[i].B - 1, wallBothFaces[i].A, bothFaces: true), $"wall on both faces R {r} a size short");
            Assert.False(WallMeets(r, wallBothFaces[i].B, wallBothFaces[i].A - 1, bothFaces: true), $"wall on both faces R {r} an axis distance short");
        }
    }

    [Fact]
    public void Table_4_2_2_a_page_48_beams_meet_each_printed_option_with_its_web_and_not_a_millimetre_short()
    {
        // Options 1 to 4 as b_min / a_m, the fourth empty where the table prints a dash, and b_0,min.
        (double B, double A)?[][] options =
        [
            [(80, 20), (120, 15), (200, 10), null],
            [(100, 30), (150, 25), (200, 20), null],
            [(150, 40), (200, 35), (250, 30), (400, 25)],
            [(200, 50), (250, 45), (300, 40), (500, 35)],
            [(300, 75), (350, 65), (400, 60), (600, 50)],
            [(400, 75), (500, 70), (700, 60), null],
        ];
        double[] web = [80, 100, 100, 120, 140, 160];
        for (var i = 0; i < Rated.Length; i++)
            for (var k = 0; k < 4; k++)
            {
                if (options[i][k] is not { } o) continue;
                var at = $"R {Rated[i]} option {k + 1}";
                Assert.Equal(k + 1, BeamOption(Rated[i], o.B, o.A, web[i]));
                Assert.True(BeamOption(Rated[i], o.B - 1, o.A, web[i]) == 0, $"{at} a size short");
                Assert.True(BeamOption(Rated[i], o.B, o.A - 1, web[i]) == 0, $"{at} an axis distance short");
                Assert.True(BeamOption(Rated[i], o.B, o.A, web[i] - 1) == 0, $"{at} a web short");
            }
    }

    [Fact]
    public void Table_4_2_3_a_page_49_solid_slabs_meet_each_printed_row_one_way_and_two_ways_and_not_a_millimetre_short()
    {
        // h_min, then a_m for bending one way, two ways with l_y/l_x up to 1.5, and two ways from 1.5 to 2.
        (double H, double One, double Square, double Long)[] rows = [(60, 10, 10, 10), (80, 20, 10, 20), (100, 25, 15, 25), (120, 35, 20, 30), (150, 50, 30, 40), (175, 60, 50, 50)];
        for (var i = 0; i < Rated.Length; i++)
        {
            var r = Rated[i];
            foreach (var (ratio, a) in new (double?, double)[] { (null, rows[i].One), (1.0, rows[i].Square), (1.75, rows[i].Long) })
            {
                var at = $"R {r}, l_y/l_x {ratio}";
                Assert.True(SlabMeets(r, rows[i].H, a, ratio, separating: true), at);
                Assert.False(SlabMeets(r, rows[i].H - 1, a, ratio, separating: true), $"{at} a thickness short");
                Assert.False(SlabMeets(r, rows[i].H, a - 1, ratio, separating: true), $"{at} an axis distance short");
            }
        }
    }

    [Fact]
    public void Table_4_2_4_a_page_50_ribbed_slabs_meet_each_printed_option_and_not_a_millimetre_short()
    {
        (double B, double A)[][] options =
        [
            [(80, 20), (120, 15), (200, 10)], [(100, 30), (150, 25), (200, 20)], [(120, 40), (200, 30), (250, 25)],
            [(160, 50), (250, 40), (300, 35)], [(200, 70), (300, 60), (400, 55)], [(250, 90), (350, 75), (500, 70)],
        ];
        for (var i = 0; i < Rated.Length; i++)
            for (var k = 0; k < 3; k++)
            {
                var o = options[i][k];
                Assert.Equal(k + 1, RibOption(Rated[i], o.B, o.A));
                Assert.Equal(0, RibOption(Rated[i], o.B - 1, o.A));
                Assert.Equal(0, RibOption(Rated[i], o.B, o.A - 1));
            }
    }
}
