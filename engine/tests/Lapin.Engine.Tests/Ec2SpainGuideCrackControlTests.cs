using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// Minimum crack steel and crack control without direct calculation in Spain's guide to its Código Estructural, <i>Guía de
/// aplicación del Código Estructural a la edificación — Hormigón Armado</i> (March 2025, revised October 2025), §7.1.2 "Armaduras
/// mínimas" and §7.1.3 "Control de la fisuración sin cálculo directo", printed pages 105-108 (GitHub #120). The guide works no
/// element end to end, so the numbers are worked out by hand from its equations 7.2 to 7.7 and its Tables 7.1.3.a and 7.1.3.b, at
/// the page each test names. The Código Estructural's own Anejo 19 prints the same rules (7.3.2 and 7.3.3, BOE-A-2021-13681 pages
/// 98394-98398) and the same two tables (A19.7.2 and A19.7.3, page 98397), so the Spanish values here are the Código's. The CTE's
/// DB-SE only enters through the quasi-permanent combination that gives Mk,cp, which the engine takes from the project's SLS
/// combinations (Ec2SpainGuideTests tests it with §7.1.4); no DB-SE clause is cited because DB-SE's own text is not among the sources.
/// <para>
/// What exists. fctm = 0.30 fck^(2/3) (<see cref="ConcreteValues.Fctm"/>), the least steel of EN 1992-1-1 9.2.1.1
/// (<see cref="ConcreteDesign.MinAs"/>), and the cracked transformed section with the crack width of 7.3.4
/// (<see cref="ConcreteDesign.CrackedTransformed"/>, <see cref="ConcreteDesign.CrackWidth"/>), which the beams' and the slabs'
/// crack checks read under the quasi-permanent combination. Those tests run.
/// </para>
/// <para>
/// The <c>es</c> profile holds Tables 7.1.3.a and 7.1.3.b (<see cref="CrackControlTables"/>). A beam's crack-control row
/// (<c>concrete.crackTable</c>, GitHub #120, LAPI-193) reads them for the cracks caused by loads; slabs and the cracks of
/// restrained deformations do not read them yet.
/// </para>
/// <para>
/// What does not. The engine has no 7.3.2 rule of its own (As,min σs = kc k fct,ef Act, or the steel stress it gives for a provided
/// As), no skin steel for deep beams (7.7) and no exemption for slabs up to 200 mm: it checks every
/// slab's crack width by 7.3.4, which is stricter than the guide asks. So those tests are skipped with the gap named, to be
/// re-pointed at the check when it exists; they call the stubs at the end of this class, which say what each takes.
/// </para>
/// <para>
/// Where the guide reads differently from the engine. Eq. 7.4 as printed, σs = Mk,cp (d − xf)/If, has no modular ratio n, so with the
/// If of eq. 7.6 it gives the concrete-equivalent stress at the steel's level; the steel's own stress needs n, which is what the
/// engine's σs has. Eq. 7.6's If is 10 % over the exact cracked inertia in the example below, so eq. 7.4 with n reads 9 % under the
/// engine's stress. Eq. 7.5 is the exact neutral axis of the cracked section only with ρ = As/(b d); the list under it defines ρ
/// against the whole section Ac, which gives a shallower axis. Eq. 7.3's lever arm 0.8 d is shorter than the cracked section's, so
/// it reads 14 % over the engine's stress. The tests record each; none changes the engine.
/// </para>
/// <para>
/// Left out: the Código Estructural's (7.6N) and (7.7N), which reduce the table's bar diameter by the section's depth and cover
/// (the guide prints the tables without them); the Código's kc = 0.4 [1 − σc/(k1 (h/h*) fct,ef)] ≤ 1 with an axial force (the guide
/// takes 0.4, simple bending) and its rule for the skin bars' spacing and diameter (7.3.3(3)), which the guide does not give; the rule
/// between two rows of a table, which the guide does not give (the crack row reads the row at or above σs, Lapin's reading); and Table
/// 7.1.1.a's wmax and §7.1.4's crack width, which Ec2SpainGuideTests has.
/// </para>
/// </summary>
public class Ec2SpainGuideCrackControlTests
{
    // Taken by name, as a project names it: a missing profile reads the recommended one and fails on its values.
    static readonly ConcreteNdp Es = ConcreteNdp.Of("es");
    static readonly ConcreteValues C25 = new(25e6) { Ndp = Es };
    static readonly ConcreteValues C30 = new(30e6) { Ndp = Es };

    const string GapRestraint = "Gap: the engine has no 7.3.2 rule of its own: nothing computes the steel stress just after the first crack from a provided As "
        + "(eq. 7.2 solved for σs), which §7.1.3 reads in Table 7.1.3.a for cracks caused by restrained deformations. It checks only the cracks of loads, "
        + "by the crack width of 7.3.4 (ConcreteDesign.CrackWidth).";

    const string GapSlabExemption = "Gap: the engine has no exemption of slabs up to 200 mm from crack control: DesignRun.SlabCrack computes the 7.3.4 crack width "
        + "of every slab at every depth, so it is stricter than the guide asks; nothing reads the exemption's conditions.";

    const string GapSkin = "Gap: the engine has no skin steel for beams 1000 mm deep or more (eq. 7.7): no check or detail reads the depth for it.";

    [Fact]
    public void Page_105_fct_ef_at_28_days_is_fctm_030_fck_two_thirds_as_table_3_1_5_a_prints_it()
    {
        // §7.1.2, printed page 105: the fct,ef of eq. 7.2 is fctm, which "para 28 días ... puede tomarse fctm = 0,30 fck^(2/3)
        // (tabla 3.1.5.a)". That table (page 28) prints fctm to one decimal for HA-12 to HA-50.
        (int Fck, double Printed)[] table =
            [(12, 1.6), (16, 1.9), (20, 2.2), (25, 2.6), (30, 2.9), (35, 3.2), (40, 3.5), (45, 3.8), (50, 4.1)];
        foreach (var (fck, printed) in table)
            Assert.Equal(printed, Math.Round(new ConcreteValues(fck * 1e6).Fctm, 1), 9);
        // The rounding hides the digits the steel below depends on: HA-25 gives 0.30 × 25^(2/3) = 2.564964, HA-30 2.896468.
        Assert.Equal(2.564964, C25.Fctm, 6);
        Assert.Equal(2.896468, C30.Fctm, 6);
    }

    [Fact]
    public void Page_105_eq_7_2_the_least_steel_of_a_beam_at_fyk_is_under_the_9_2_1_1_minimum_the_engine_takes()
    {
        // §7.1.2, printed pages 105-106: As,min σs = 0.4 k fct,ef Act (7.2) for a rectangle in simple bending, where σs = fyk
        // permite "garantizar que la armadura no plastificará en el momento de la fisuración"; k = 1 for h ≤ 300 mm and 0.65 for h ≥ 800 mm,
        // interpolated between (k = 1 − 0.35 (h − 300)/500, so 0.86 at 500 mm); Act is the concrete in tension just before the first
        // crack, the gross section's half, b h/2. HA-25 (fct,ef 2.564964 MPa), B500 and b = 300 mm: As,min = 0.4 k × 2.564964 ×
        // (300 h/2)/500, which is 92.34 mm² at h = 300 mm (k 1), 132.35 mm² at 500 (k 0.86), 160.05 mm² at 800 (k 0.65) and 200.07
        // mm² at 1000 (k 0.65).
        (double H, double K, double Expected)[] rows = [(0.3, 1.00, 92.34), (0.5, 0.86, 132.35), (0.8, 0.65, 160.05), (1.0, 0.65, 200.07)];
        foreach (var (h, k, expected) in rows)
        {
            var asMin = 0.4 * k * C25.Fctm * (0.3 * h / 2) / C25.FykMpa * 1e6;
            Assert.Equal(expected, asMin, 2);
            // Page 106: "Para valores de σs = fyk, la ecuación (9.1) arroja valores superiores porque está referida a fct,flex". The
            // engine takes EN 1992-1-1 9.2.1.1's 0.26 fctm/fyk bt d ≥ 0.0013 bt d instead of the guide's 9.1, and it too stays over
            // 7.2's steel at every depth: the beam that has 9.2.1.1's minimum has the steel that will not yield at cracking.
            var d = h - C25.Edge;
            Assert.True(ConcreteDesign.MinAs(0.3, d, C25) * 1e6 > asMin, $"h = {h * 1000} mm");
        }
        // Page 106: "la armadura mínima necesaria es mayor cuanto más resistente es el hormigón, por puro equilibrio": eq. 7.2 is
        // proportional to fct,ef, so HA-30 asks (30/25)^(2/3) = 1.129243 times HA-25's steel.
        Assert.Equal(1.129243, C30.Fctm / C25.Fctm, 6);
    }

    [Fact]
    public void Pages_106_107_eqs_7_3_to_7_6_the_steel_stress_of_a_cracked_beam_by_the_guide_and_by_the_cracked_section()
    {
        // §7.1.3, printed pages 106-107. A 400 × 600 mm HA-30 beam, 5 ϕ20 (1570.8 mm²) in ϕ8 links under 30 mm of cover, so
        // d = 600 − (30 + 8 + 10) = 552 mm, under Mk,cp = 150 kN·m. n = Es/Ecm = 200 000/32 836.6 = 6.090771, and Mcr = fctm b
        // h²/6 = 2.896468 × 0.4 × 0.6²/6 × 10³ = 69.52 kN·m, so the section is cracked.
        var c = new ConcreteValues(30e6, Bar: 0.020) { Ndp = Es };
        const double b = 0.4, h = 0.6, asT = 5 * Math.PI * 0.01 * 0.01, mqp = 150;
        var d = h - c.Edge;
        Assert.Equal(0.552, d, 9);
        var n = ConcreteValues.Es / c.Ecm;
        Assert.Equal(6.090771, n, 6);
        var crack = ConcreteDesign.CrackWidth(b, h, d, c.Edge, asT, 0, mqp, c.Cover + c.Stirrup, c.Bar, "XC2", c)!;
        Assert.True(crack.Cracked);
        Assert.Equal(69.5152, crack.Mcr, 4);
        // Eq. 7.3 (page 106): σs = Mk,cp/(As 0.8 d) = 150 × 10³/(1570.8 × 0.8 × 552) = 216.2431 MPa.
        var s73 = mqp / (asT * 0.8 * d) / 1000;
        Assert.Equal(216.2431, s73, 4);
        // Eq. 7.5 (page 107), the cracked neutral axis with ρ = As/(b d) = 0.0071141: xf = n ρ d (√(1 + 2/(n ρ)) − 1) = 140.331 mm,
        // which is the cracked transformed section's own, as the engine solves b x²/2 = n As (d − x).
        var rhoBd = asT / (b * d);
        var xf = n * rhoBd * d * (Math.Sqrt(1 + 2 / (n * rhoBd)) - 1);
        Assert.Equal(0.140331, xf, 6);
        var (x, inertia) = ConcreteDesign.CrackedTransformed(b, d, c.Edge, asT, 0, n);
        Assert.Equal(xf, x, 9);
        Assert.Equal(xf, crack.X, 9);
        // The exact cracked inertia, b xf³/3 + n As (d − xf)² = 0.368471e-3 + 1.621390e-3 = 1.989861e-3 m⁴.
        var ifExact = b * xf * xf * xf / 3 + n * asT * (d - xf) * (d - xf);
        Assert.Equal(1.989861, ifExact * 1e3, 6);
        Assert.Equal(ifExact, inertia, 12);
        // With ρ against the whole section, ρ = As/Ac = As/(b h) = 0.0065450, as the list under eq. 7.6 defines it, the same formula
        // gives xf = 135.404 mm, 3.5 % shallower: it is the exact axis only with ρ = As/(b d).
        var rhoAc = asT / (b * h);
        var xfAc = n * rhoAc * d * (Math.Sqrt(1 + 2 / (n * rhoAc)) - 1);
        Assert.Equal(0.135404, xfAc, 6);
        // Eq. 7.6 (page 107): If = Ib 2.7 (n ρ)^0.6 (d/h)³ with Ib = b h³/12 = 7.2e-3 m⁴, ρ = As/Ac: 7.2e-3 × 2.7 × 0.039864^0.6 ×
        // 0.92^3 = 2.189819e-3 m⁴, against the exact 1.989861e-3 m⁴ above: eq. 7.6 is 10.05 % over it.
        var ib = b * h * h * h / 12;
        var if76 = ib * 2.7 * Math.Pow(n * rhoAc, 0.6) * Math.Pow(d / h, 3);
        Assert.Equal(2.189819, if76 * 1e3, 6);
        Assert.Equal(1.100488, if76 / ifExact, 6);
        // The engine's σs is the transformed section's, n Mk,cp (d − xf)/If = 6.090771 × 150 × 0.411669/1.989861e-3 = 189.0116 MPa.
        Assert.Equal(189.0116, n * mqp * (d - xf) / ifExact / 1000, 4);
        Assert.Equal(189.0116, crack.SigmaS / 1000, 4);
        // Eq. 7.4 as printed has no n: Mk,cp (d − xf)/If with eq. 7.6's If is 28.1988 MPa, the stress of the concrete the section
        // would have at the steel's level. The steel's stress needs the modular ratio: n × 28.1988 = 171.7525 MPa, 9.1 % under
        // the engine's, which is the approximate inertia's 10 % at work (the exact If gives the engine's 189.0116).
        var s74 = mqp * (d - xf) / if76 / 1000;
        Assert.Equal(28.1988, s74, 4);
        Assert.Equal(171.7525, n * s74, 4);
        Assert.Equal(0.908688, n * s74 / (crack.SigmaS / 1000), 6);
        // Eq. 7.3's lever arm 0.8 d = 441.6 mm against the cracked section's d − x/3 = 505.2 mm (0.915 d): the simplified stress is
        // 14.4 % over the engine's, on the safe side for a table read.
        Assert.Equal(0.505223, d - xf / 3, 6);
        Assert.Equal(1.144074, s73 / (crack.SigmaS / 1000), 6);
    }

    [Fact(Skip = GapRestraint)]
    public void Pages_106_107_the_steel_stress_just_after_cracking_of_a_beams_steel_is_eq_7_2_solved_for_sigma_s()
    {
        // §7.1.3, printed page 107: for cracks "debidas fundamentalmente a coacciones" the stress is the one "inmediatamente después
        // de la fisuración", for which "puede utilizarse la expresión de la armadura mínima, introduciendo como dato la armadura
        // As de la sección": σs = 0.4 k fct,ef Act/As (7.2), read in Table 7.1.3.a. A 300 × 500 mm HA-25 beam (k 0.86, Act = 75 000
        // mm²) with 3 ϕ12 (339.29 mm²): σs = 0.4 × 0.86 × 2.564964 × 75 000/339.29 = 195.04 MPa. It lies between the table's rows of
        // 160 and 200 N/mm², where neither text says which bar to read.
        Assert.Equal(195.04, StressAtCracking(0.3, 0.5, 339.292e-6, C25), 2);
    }

    [Fact]
    public void Page_108_Table_7_1_3_a_the_largest_bar_by_the_steels_stress_and_the_crack_width()
    {
        // §7.1.3, printed page 108, Table 7.1.3.a (the Código Estructural's Table A19.7.2, BOE page 98397): the largest bar diameter,
        // in mm, by the steel's stress under the quasi-permanent combination (N/mm²) and wk of 0.4, 0.3 and 0.2 mm. A dash is no bar.
        double[] stress = [160, 200, 240, 280, 320, 360, 400, 450];
        double[] wk = [0.4, 0.3, 0.2];
        int?[][] table =
        [
            [40, 32, 25], [32, 25, 16], [20, 16, 12], [16, 12, 8], [12, 10, 6], [10, 8, 5], [8, 6, 4], [6, 5, null],
        ];
        for (var i = 0; i < stress.Length; i++)
            for (var j = 0; j < wk.Length; j++)
                Assert.Equal(table[i][j], MaxBarDiameter(stress[i], wk[j]));
        // Neither text says how to read between two rows, so a stress with no row is refused rather than interpolated.
        Assert.Throws<ArgumentOutOfRangeException>(() => MaxBarDiameter(220, 0.3));
    }

    [Fact]
    public void Page_108_Table_7_1_3_b_the_largest_spacing_by_the_steels_stress_and_the_crack_width()
    {
        // §7.1.3, printed page 108, Table 7.1.3.b (the Código Estructural's Table A19.7.3, BOE page 98397): the largest spacing
        // between bars, in mm, by the same stresses and widths. Its rows stop at 360 N/mm², and a dash is no spacing.
        double[] stress = [160, 200, 240, 280, 320, 360];
        double[] wk = [0.4, 0.3, 0.2];
        int?[][] table =
        [
            [300, 300, 200], [300, 250, 150], [250, 200, 100], [200, 150, 50], [150, 100, null], [100, 50, null],
        ];
        for (var i = 0; i < stress.Length; i++)
            for (var j = 0; j < wk.Length; j++)
                Assert.Equal(table[i][j], MaxSpacing(stress[i], wk[j]));
    }

    [Fact]
    public void Page_108_the_bars_read_the_row_at_or_above_the_stress_and_either_table_passes_them()
    {
        // §7.1.3, printed pages 107-108, with the stress of page 107's 400 × 600 mm beam: σs = 189.0116 N/mm² lies between the rows of
        // 160 and 200, and the row above is read. Five ϕ20 bars run across 400 − 2 × (30 + 8) = 324 mm, so their centres are
        // (324 − 20)/4 = 76 mm apart. At wk 0.3 the row of 200 gives 25 mm (Table 7.1.3.a) and 250 mm (Table 7.1.3.b): the spacing
        // 76/250 = 0.304 governs over the diameter 20/25 = 0.8, since either table passes the bars.
        var tables = Es.CrackControlTables!;
        var at189 = tables.ReadBars(189.0116, 20, 5, 324, 0.3);
        Assert.Equal(200.0, at189.DiameterRow);
        Assert.Equal(200.0, at189.SpacingRow);
        Assert.Equal(25.0, at189.PhiMax);
        Assert.Equal(250.0, at189.SpacingMax);
        Assert.Equal(76.0, at189.Spacing);
        Assert.Equal(0.304, at189.Utilisation!.Value, 9);
        // At σs 250 the row is 280 (12 mm and 150 mm at wk 0.3): the spacing 76/150 governs over 20/12.
        var at250 = tables.ReadBars(250, 20, 5, 324, 0.3);
        Assert.Equal(12.0, at250.PhiMax);
        Assert.Equal(150.0, at250.SpacingMax);
        Assert.Equal(76.0 / 150.0, at250.Utilisation!.Value, 9);
        // Above 360 N/mm² Table 7.1.3.b stops, so the diameter alone reads: the row of 400 gives 6 mm at wk 0.3, and 20/6 fails.
        var at380 = tables.ReadBars(380, 20, 5, 324, 0.3);
        Assert.Null(at380.SpacingRow);
        Assert.Null(at380.SpacingMax);
        Assert.Equal(20.0 / 6.0, at380.Utilisation!.Value, 9);
        // A dash in Table 7.1.3.b (320 N/mm² at wk 0.2) leaves Table 7.1.3.a: the row of 320 gives 6 mm.
        var dash = tables.ReadBars(320, 20, 5, 324, 0.2);
        Assert.Null(dash.SpacingMax);
        Assert.Equal(20.0 / 6.0, dash.Utilisation!.Value, 9);
        // One bar has no spacing to limit, and bars that do not fit one layer (15 mm for five ϕ20) give no spacing either: the diameter reads.
        var single = tables.ReadBars(189.0116, 20, 1, 324, 0.3);
        Assert.Null(single.Spacing);
        Assert.Equal(20.0 / 25.0, single.Utilisation!.Value, 9);
        var tight = tables.ReadBars(189.0116, 20, 5, 15, 0.3);
        Assert.True(tight.Spacing < 0);
        Assert.Equal(20.0 / 25.0, tight.Utilisation!.Value, 9);
        // A stress above the diameters' last row (450 N/mm²) and a width the tables do not print read nothing.
        Assert.Null(tables.ReadBars(460, 20, 5, 324, 0.3).Utilisation);
        Assert.False(tables.HasWidth(0.1));
        Assert.True(tables.HasWidth(0.3));
    }

    [Fact]
    public void Page_108_a_beams_crack_control_row_reads_the_tables_under_es_and_is_absent_under_the_recommended_profile()
    {
        // §7.1.3, printed page 108: a beam's bars under loads must pass Table 7.1.3.a or b at the steel's stress, so the es profile's
        // beam has the concrete.crackTable row, reading the tables with its own tension bars, while the recommended profile, which
        // holds no tables, has none. A 300 × 500 mm C25 beam over 6 m with 150 kN·m at mid-span (ULS) and 100 kN·m quasi-permanent.
        static ForceSet Parabola(string key, string name, double peak) =>
            new(key, name, Enumerable.Range(0, 21).Select(i => 6.0 * i / 20).Select(x => new Section(x, 0, 0, 0, 0, 0, peak * 4 * x * (6 - x) / 36)).ToList(), 6);
        var uls = Parabola("uls/test", "test", 150);
        var quasi = Parabola("slsq", "SLS quasi-permanent", 100);
        var (es, _) = ConcreteMembers.Check(new ConcreteMember(0.3, 0.5, 6, false, C25, 6, 6), [uls], [quasi], "XC2");
        var table = Assert.Single(es, c => c.Key == "concrete.crackTable");
        Assert.True(table.Done);
        Assert.Contains("Table 7.1.3.a", table.Note);
        Assert.True(table.Utilisation > 0);
        var (plain, _) = ConcreteMembers.Check(new ConcreteMember(0.3, 0.5, 6, false, new ConcreteValues(25e6), 6, 6), [uls], [quasi], "XC2");
        Assert.DoesNotContain(plain, c => c.Key == "concrete.crackTable");
    }

    [Fact(Skip = GapSlabExemption)]
    public void Page_106_a_building_slab_up_to_200_mm_in_bending_needs_no_crack_control_when_9_3_applies()
    {
        // §7.1.3, printed page 106 (the Código Estructural's 7.3.3(1)): "Las losas de hormigón armado en edificación sometidas a
        // flexión sin esfuerzos axiles de tracción significativos, no necesitan medidas específicas para el control de la fisuración
        // si el canto total no supera los 200 mm y se aplican las disposiciones del apartado 9.3". With restrained shrinkage or
        // temperature strains the slab has tension, and the guide does not recommend the exemption.
        Assert.False(CrackControlNeeded(0.200, tension: false, clause93: true));
        Assert.True(CrackControlNeeded(0.201, tension: false, clause93: true));
        Assert.True(CrackControlNeeded(0.200, tension: true, clause93: true));
        Assert.True(CrackControlNeeded(0.200, tension: false, clause93: false));
    }

    [Fact(Skip = GapSkin)]
    public void Pages_107_108_eq_7_7_the_skin_steel_of_a_beam_1000_mm_deep_or_more()
    {
        // §7.1.3, printed pages 107-108: in beams "con un canto total mayor o igual a 1000 mm" whose main steel lies in a small part
        // of the depth, skin steel goes between the tension steel and the neutral axis, inside the links, with the least area of
        // 7.1.2 at k = 0.5: As,min = 0.2 (fct,ef/fyk) Act (7.7). A 400 × 1100 mm HA-30 beam, Act = 0.4 × 1.1/2 = 0.22 m² (the tension
        // zone before cracking is the gross section's half): 0.2 × 2.896468/500 × 220 000 = 254.89 mm². The guide does not say
        // whether that area is the total or each face's.
        Assert.Equal(254.89, SkinSteel(0.4, 1.1, C30)!.Value * 1e6, 2);
        Assert.NotNull(SkinSteel(0.4, 1.0, C30));
        Assert.Null(SkinSteel(0.4, 0.95, C30));
    }

    /// <summary>Table 7.1.3.a's largest bar (mm) at σs (N/mm²) and wk (mm); null where the table prints a dash.</summary>
    static int? MaxBarDiameter(double sigmaS, double wk) => Es.CrackControlTables!.MaxBarDiameter(sigmaS, wk);

    /// <summary>Table 7.1.3.b's largest spacing (mm) at σs (N/mm²) and wk (mm); null where the table prints a dash.</summary>
    static int? MaxSpacing(double sigmaS, double wk) => Es.CrackControlTables!.MaxSpacing(sigmaS, wk);

    /// <summary>σs just after the first crack (MPa) of a b × h beam with As of tension steel: 0.4 k fct,ef Act/As (7.2) with k by h and Act = b h/2.</summary>
    static double StressAtCracking(double b, double h, double asProvided, ConcreteValues c) =>
        throw Missing("the steel stress just after cracking, eq. 7.2 solved for σs");

    /// <summary>Whether a building slab of depth h (m) needs crack control: not when h ≤ 0.2 m in bending without tension and with 9.3's provisions.</summary>
    static bool CrackControlNeeded(double h, bool tension, bool clause93) => throw Missing("the slab exemption of 7.1.3");

    /// <summary>The least skin steel (m²) of eq. 7.7 for a b × h beam; null when h is under 1.0 m.</summary>
    static double? SkinSteel(double b, double h, ConcreteValues c) => throw Missing("the skin steel of eq. 7.7");

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
