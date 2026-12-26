using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The cases where deflection need not be calculated in Spain's guide to its Código Estructural, <i>Guía de aplicación del Código
/// Estructural a la edificación — Hormigón Armado</i> (March 2025, revised October 2025), §7.2.2 "Casos en los que se pueden omitir los
/// cálculos", printed pages 113-115 (GitHub #120). The guide works no element end to end: its block is Table 7.2.2.a (page 114), a few
/// words on how the Código Estructural adjusts it (page 115) and the guide's own modifier (L/d)* = (L/d) √(310/σs), eq. 7.16, which is
/// printed at the head of page 116. So the numbers are worked out by hand from the table's printed values and from the Código
/// Estructural's Anejo 19 §7.4.2 that the guide cites ([CodE, A19 7.4.2], BOE-A-2021-13681 pages 98401-98403), whose eqs. (7.16.a) and
/// (7.16.b), (7.17) and Table A19.7.4 the table is drawn from. The guide's eq. 7.16 and the Código's (7.16.a/b) are two different
/// equations that happen to share a number. The CTE's DB-SE and DB-SE-AE are not among this block's sources: the span/depth rule is the
/// Código Estructural's alone, and the CTE's deflection limits belong to §7.2.1 (Ec2SpainGuideTests has the calculated deflection).
/// <para>
/// What exists. <see cref="ConcreteDesign.SpanDepth"/> is the Código's (7.16.a/b) with ρ, ρ′, fck and K, the K of each structural system
/// is the profile's (<see cref="ConcreteNdp.KOf"/>, which Spain's <c>es</c> profile fills from this table), and a beam's
/// <c>concrete.deflection</c> row reads the steel the bending needs against the actual L/d. A one metre strip of a one-way slab is a
/// beam of b = 1 m, so the slab column of the table runs through the same row.
/// </para>
/// <para>
/// What the factors add. The profile has Table 7.2.2.a as a table (<see cref="ConcreteNdp.SpanDepthTable"/>: the beam and slab columns
/// of the one-way rows and the (**) rows of a two-way slab), the guide's eq. 7.16 as the exponent ½ on 310/σs where the Código's (7.17)
/// takes it whole (<see cref="ConcreteNdp.SteelStressExponent"/>), and the Código's 0.8 for a wide flange and 7/leff or 8.5/leff for a
/// long span as functions of the span. The member's row applies them to its limit, and shows the table's L/d beside it for the pre-sizing
/// the guide uses it for. There is no row for a two-way slab: the table's two-way values are a lookup only.
/// </para>
/// <para>
/// Where the guide reads differently from the engine. The table prints whole numbers for the beam column (14, 18, 20, 6) where K × 14 gives
/// 14, 18.2, 21 and 5.6, so the engine's limit is a little over the table's at the end and interior spans and under it at a cantilever; its
/// slab column (20, 26, 30, 8, 24) is exactly 20 K. And the printed table does not move with the concrete's strength where eq. (7.16.a/b)
/// does: at ρ = 0.5 % the formula gives 18.5 for HA-25, 20.5 for HA-30 and 23.0 for HA-35, so the table's 20 is what the formula gives at
/// fck = 28.8 MPa, between HA-25 and HA-30. The tests record each; none changes the engine. Table 7.2.2.a's text calls the two ratios 1.5 ‰ and 0.5 ‰, the table itself
/// and the Código 1.5 % and 0.5 %: the tests read the table's. For two-way slabs the guide's note (*) takes the larger span where the
/// Código's note 2 says the smaller one for a slab on beams; neither reading has a check to run here.
/// </para>
/// <para>
/// Left out: the guide's §7.2.1 limits and §7.2.3's calculation, which Ec2SpainGuideTests has; the Código's ρ and ρ′ adjustment is kept to
/// the one test below that the guide's page 115 names it in, as it prints no number of its own.
/// </para>
/// </summary>
public class Ec2SpainGuideDeflectionOmittedTests
{
    // Taken by name, as a project names it. A name the code does not know reads the recommended profile, which has the same K as
    // Spain's, so no value below tells the two apart: the first test asserts that this is the Spanish profile.
    static readonly ConcreteNdp Es = ConcreteNdp.Of(ConcreteNdpAnnexes.SpainName);
    static readonly ConcreteValues C25 = new(25e6) { Ndp = Es };
    static readonly ConcreteValues C30 = new(30e6) { Ndp = Es };

    /// <summary>One bar's forces at 21 stations, sagging (the bottom in tension): the parabola of a load all along, M at mid-span.</summary>
    static ForceSet Sagging(double l, double m) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i =>
        {
            var x = l * i / 20;
            return new Section(x, 0, 0, 0, 0, 0, m * 4 * x * (l - x) / (l * l));
        }).ToList(), l);

    /// <summary>A cantilever's forces, fixed at x = 0: hogging, M at the root and falling to nothing at the tip as a uniform load does.</summary>
    static ForceSet Hogging(double l, double m) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i =>
        {
            var x = l * i / 20;
            return new Section(x, 0, 0, 0, 0, 0, -m * (1 - x / l) * (1 - x / l));
        }).ToList(), l);

    static Check Row(ConcreteMember m, ForceSet f) => ConcreteMembers.Check(m, [f]).Checks.Single(c => c.Key == "concrete.deflection");
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_7_2_2_the_tests_read_the_Spanish_profile_and_not_the_recommended_one_a_missing_name_falls_back_to()
    {
        // ConcreteNdp.Of(name) answers the recommended profile for a name it does not know, and that profile has the K of Table
        // 7.2.2.a as well, so a missing Spanish registration would leave every other test of this class green.
        Assert.Equal(ConcreteNdpAnnexes.SpainName, Es.Name);
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_the_slab_column_is_twenty_times_the_profiles_K_at_every_unidirectional_row()
    {
        // §7.2.2, printed page 114, Table 7.2.2.a, the slab column (ρ = 0.5 %): simply supported 20, end span 26, interior span 30,
        // cantilever 8, and the interior panel of a two-way slab on columns 24. The Código's Table A19.7.4 (BOE page 98402-98403) gives
        // the same five numbers with the K that makes them: 1.0, 1.3, 1.5, 0.4 and 1.2 times the basic 20. Spain's profile carries those K,
        // so each printed value is 20 K; the recommended profile has the same K, as EN 1992-1-1's Table 7.4N prints them.
        (string System, double Printed)[] slab = [("simple", 20), ("end", 26), ("interior", 30), ("cantilever", 8), ("flat", 24)];
        foreach (var (system, printed) in slab)
        {
            Assert.Equal(printed, 20 * Es.KOf(system), 9);
            Assert.Equal(printed, 20 * ConcreteNdp.RecommendedProfile.KOf(system), 9);
        }
        // A system the profile does not know is read as simply supported, the table's first row.
        Assert.Equal(20, 20 * Es.KOf("unknown"), 9);
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_the_beam_column_against_the_formula_at_one_and_a_half_percent_of_HA_30()
    {
        // §7.2.2, printed page 114, Table 7.2.2.a, the beam column (ρ = 1.5 %): 14, 18, 20 and, at a cantilever, 6. The Código's (7.16.b) at
        // ρ = 1.5 % above ρ0 = √fck × 10⁻³, with ρ′ = 0, is K (11 + 1.5 √fck ρ0/ρ) = K (11 + fck/10 at 1.5 %): HA-30 gives 11 + 3 = 14.0 exactly
        // (HA-25 13.5, HA-35 14.5), so the table's 14 is the formula at HA-30. The other rows are K times 14: 18.2, 21.0 and 5.6, against the
        // table's rounded 18, 20 and 6. The engine's limit is 1.1 % over the table's at an end span, 5 % over at an interior span and 6.7 %
        // under it at a cantilever, where a beam at the table's own 6 is over the engine's limit.
        (string System, double Printed, double Formula, double Ratio)[] beam =
            [("simple", 14, 14.0, 1.0), ("end", 18, 18.2, 1.011111), ("interior", 20, 21.0, 1.05), ("cantilever", 6, 5.6, 0.933333)];
        foreach (var (system, printed, formula, ratio) in beam)
        {
            var limit = ConcreteDesign.SpanDepth(0.015, 0, 30, Es.KOf(system));
            Assert.Equal(formula, limit, 9);
            Assert.Equal(ratio, limit / printed, 6);
        }
        // HA-25 and HA-35 (ρ = 1.5 %): 11 + fck/10 = 13.5 and 14.5, so the table's 14 sits between them.
        Assert.Equal(13.5, ConcreteDesign.SpanDepth(0.015, 0, 25, 1.0), 9);
        Assert.Equal(14.5, ConcreteDesign.SpanDepth(0.015, 0, 35, 1.0), 9);
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_the_slab_column_against_the_formula_at_half_a_percent_for_three_concretes()
    {
        // §7.2.2, printed page 114, Table 7.2.2.a, the slab column (ρ = 0.5 %): the basic 20, which the table prints for every concrete.
        // The Código's (7.16): for HA-25, ρ0 = 5 × 10⁻³ is the ρ itself, so the two branches meet and K (11 + 1.5 × 5) = 18.5; for HA-30,
        // ρ0 = 5.477 × 10⁻³ is over ρ, so (7.16.a) gives 11 + 1.5 × 30 × 10⁻³/0.005 + 3.2 √30 (ρ0/ρ − 1)^1.5 = 11 + 9 + 0.5168 = 20.5168;
        // for HA-35, ρ0 = 5.916 × 10⁻³ gives 22.9847. The table's 20 is the formula at about HA-28: HA-25's slab at the table's own L/d of 20
        // is over the engine's limit by 8.1 %, HA-30's is 2.5 % under it, and HA-35's 13 % under.
        var (ha25, ha30, ha35) = (ConcreteDesign.SpanDepth(0.005, 0, 25, 1.0), ConcreteDesign.SpanDepth(0.005, 0, 30, 1.0), ConcreteDesign.SpanDepth(0.005, 0, 35, 1.0));
        Assert.Equal(18.5, ha25, 9);
        Assert.Equal(20.5168, ha30, 4);
        Assert.Equal(22.9847, ha35, 4);
        Assert.Equal(1.081081, 20 / ha25, 6);
        Assert.Equal(0.974810, 20 / ha30, 6);
        Assert.Equal(0.870145, 20 / ha35, 6);
        // K carries over: the end span at HA-30 is 1.3 × 20.5168 = 26.6719 against the printed 26, the cantilever 8.2067 against 8, a slab on
        // columns 24.6202 against 24.
        Assert.Equal(26.6719, ConcreteDesign.SpanDepth(0.005, 0, 30, Es.KOf("end")), 4);
        Assert.Equal(8.2067, ConcreteDesign.SpanDepth(0.005, 0, 30, Es.KOf("cantilever")), 4);
        Assert.Equal(24.6202, ConcreteDesign.SpanDepth(0.005, 0, 30, Es.KOf("flat")), 4);
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_a_beam_at_the_tables_L_over_d_with_steel_at_one_and_a_half_percent_is_read_by_the_members_row()
    {
        // §7.2.2, printed pages 113-114: "Si se utilizan los valores máximos de la relación luz-canto útil (L/d) de la tabla 7.2.2.a, puede
        // considerarse garantizado el cumplimiento del ELS de flechas". A 300 × 500 mm HA-30 beam, d = 500 − (30 + 8 + 16/2) = 454 mm, whose
        // bending takes M = 337.5 kN·m: K = M/(b d² fck) = 337.5/(0.3 × 0.454² × 30 000) = 0.181936, z = d (0.5 + √(0.25 − K/1.33333)) =
        // 0.379984 m and As = M/(fyd z) = 337.5/(434.783 × 0.379984) = 20.4285 cm², ρ = 1.49989 %, the table's beam column. The span is the
        // table's L/d times d: 14 × 0.454 = 6.356 m simply supported, 18 × 0.454 = 8.172 m at an end span, 20 × 0.454 = 9.08 m at an
        // interior span, 6 × 0.454 = 2.724 m a cantilever. The row's limit is K × 14.0002 = 14.00, 18.20, 21.00 and 5.60, so the utilisation is
        // 1.000 at a simple span, 18/18.2 = 0.989, 20/21 = 0.952 and, at the cantilever, 6/5.6 = 1.071: the table lets that cantilever
        // go without a deflection calculation, and Lapin's row asks for one.
        (string System, double Ld, double Limit, double Utilisation)[] rows =
            [("simple", 14, 14.00, 1.000), ("end", 18, 18.20, 0.989), ("interior", 20, 21.00, 0.952), ("cantilever", 6, 5.60, 1.071)];
        foreach (var (system, ld, limit, utilisation) in rows)
        {
            var l = ld * 0.454;
            var member = new ConcreteMember(0.3, 0.5, l, false, C30, l, l, Es.KOf(system), system);
            var row = Row(member, system == "cantilever" ? Hogging(l, 337.5) : Sagging(l, 337.5));
            Assert.Equal(ld, V(row, "L/d"), 9);
            Assert.Equal(Es.KOf(system), V(row, "K"), 12);
            Assert.Equal(1.4999, V(row, "ρ"), 4);
            Assert.Equal(0.5477, V(row, "ρ0"), 4);
            Assert.Equal(limit, V(row, "limit"), 2);
            Assert.Equal(utilisation, row.Utilisation, 3);
        }
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_a_slab_strip_at_the_tables_L_over_d_with_steel_at_half_a_percent_is_read_by_the_members_row()
    {
        // §7.2.2, printed page 114, the slab column. A one metre strip of HA-30 and 346 mm, d = 346 − 46 = 300 mm, whose bending takes
        // M = 185 kN·m/m: K = 185/(1 × 0.3² × 30 000) = 0.068519, z = 0.283697 m, As = 14.9984 cm²/m and ρ = 0.49995 %, the table's slab column
        // (a strip this heavy is a transfer slab: the point is the table's two numbers, not a floor). The span is the table's L/d times d:
        // 20 × 0.3 = 6 m, 26 × 0.3 = 7.8 m, 30 × 0.3 = 9 m, 8 × 0.3 = 2.4 m, 24 × 0.3 = 7.2 m for the two-way slab on columns read as a strip.
        // The row's limit is K × 20.5188, and every utilisation is 20/20.5188 = 0.9747 because the table's slab values are 20 K and so are the
        // limits: the table's slab at 0.5 % passes the engine's row at HA-30 everywhere.
        (string System, double Ld, double Limit)[] rows =
            [("simple", 20, 20.52), ("end", 26, 26.67), ("interior", 30, 30.78), ("cantilever", 8, 8.21), ("flat", 24, 24.62)];
        foreach (var (system, ld, limit) in rows)
        {
            var l = ld * 0.3;
            var member = new ConcreteMember(1.0, 0.346, l, false, C30, l, l, Es.KOf(system), system);
            var row = Row(member, system == "cantilever" ? Hogging(l, 185) : Sagging(l, 185));
            Assert.Equal(ld, V(row, "L/d"), 9);
            Assert.Equal(0.49995, V(row, "ρ"), 5);
            Assert.Equal(limit, V(row, "limit"), 2);
            Assert.Equal(0.9747, row.Utilisation, 3);
        }

        // The same strip of HA-25 with the moment that gives 0.5 % again, M = 183 kN·m/m (K = 0.081333, z = 0.280422 m, ρ = 0.50032 %): ρ is
        // just over ρ0 = 0.5 %, the limit is 18.50 K, and the table's L/d of 20 is 8.1 % over it. The table says the slab needs no
        // calculation, and Lapin's row, which reads the concrete's strength, asks for one.
        var c25 = new ConcreteMember(1.0, 0.346, 6.0, false, C25, 6.0, 6.0, Es.KOf("simple"), "simple");
        var weak = Row(c25, Sagging(6.0, 183));
        Assert.Equal(0.5003, V(weak, "ρ"), 4);
        Assert.Equal(18.5, V(weak, "limit"), 1);
        Assert.Equal(1.081, weak.Utilisation, 2);
        Assert.True(weak.Utilisation > 1);
    }

    [Fact]
    public void Clause_7_2_2_page_115_the_compression_steel_raises_the_limit_where_the_formula_has_it_and_the_members_row_leaves_it_out()
    {
        // §7.2.2, printed page 115: "El Código Estructural permite ajustar la esbeltez de la tabla conociendo las cuantías de tracción y
        // compresión en el centro del vano". The guide prints no number: the adjustment is the Código's (7.16.b) (BOE page 98401), whose second
        // term √fck/12 √(ρ′/ρ0) and denominator ρ − ρ′ raise the limit above ρ0. HA-30 at ρ = 1.5 % with ρ′ = 0.5 %: 11 + 1.5 × 30 × 10⁻³/0.01 +
        // (√30/12) √(0.005/0.0054772) = 11 + 4.5 + 0.4564 × 0.9555 = 15.9361, against 14.0 without it. Below ρ0 the Código's (7.16.a) has no ρ′.
        Assert.Equal(15.9361, ConcreteDesign.SpanDepth(0.015, 0.005, 30, 1.0), 4);
        Assert.Equal(14.0, ConcreteDesign.SpanDepth(0.015, 0, 30, 1.0), 9);
        Assert.Equal(ConcreteDesign.SpanDepth(0.005, 0, 30, 1.0), ConcreteDesign.SpanDepth(0.005, 0.002, 30, 1.0), 9);

        // A 300 × 500 mm HA-30 beam under M = 450 kN·m is doubly reinforced: K = 0.242582 over K′ = 0.1968, so the bottom needs
        // 27.342 cm² (ρ = 2.0075 %) and the top bars 4.788 cm² (ρ′ = 0.3515 %). With both, the formula gives 14.0830; the row reads ρ′ as
        // nothing and gives 13.2416, 6 % under it: on the safe side, and the table, which asks for no ρ, is not moved by either.
        var beam = new ConcreteMember(0.3, 0.5, 6.0, false, C30, 6.0, 6.0, Es.KOf("simple"), "simple");
        var (checks, need) = ConcreteMembers.Check(beam, [Sagging(6.0, 450)]);
        Assert.Equal(27.34, need.Bottom * 1e4, 2);
        Assert.Equal(4.79, need.Top * 1e4, 2);
        var row = checks.Single(c => c.Key == "concrete.deflection");
        Assert.Equal(2.0075, V(row, "ρ"), 4);
        Assert.Equal(13.2416, V(row, "limit"), 4);
        var withCompression = ConcreteDesign.SpanDepth(need.Bottom / (0.3 * 0.454), need.Top / (0.3 * 0.454), 30, 1.0);
        Assert.Equal(14.0830, withCompression, 3);
        Assert.Equal(1.0635, withCompression / V(row, "limit"), 3);
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_prints_the_unidirectional_rows_of_both_columns()
    {
        // §7.2.2, printed page 114, Table 7.2.2.a (the Código's Table A19.7.4, BOE page 98402-98403, for the same rows). Beams, ρ = 1.5 %:
        // simply supported 14, end span 18, interior span 20, cantilever 6. Slabs, ρ = 0.5 %: 20, 26, 30 and 8. The guide says of the table
        // that "no se precisa conocer la cuantía de armadura" and that it is used to pre-size the depth, so a row is read by the member's kind.
        (string System, string Kind, int Printed)[] table =
        [
            ("simple", "beam", 14), ("end", "beam", 18), ("interior", "beam", 20), ("cantilever", "beam", 6),
            ("simple", "slab", 20), ("end", "slab", 26), ("interior", "slab", 30), ("cantilever", "slab", 8),
        ];
        foreach (var (system, kind, printed) in table)
            Assert.Equal(printed, TableSpanDepth(system, kind));
    }

    [Fact]
    public void Clause_7_2_2_table_7_2_2_a_prints_the_rows_of_a_two_way_slab_by_its_supports_and_its_panel()
    {
        // §7.2.2, printed page 114, Table 7.2.2.a, slab column (the (**) values, which the guide's authors took from EN 1992-1-1:2023 art. 9.3.2):
        // a slab on columns, exterior panel 21 and interior panel 24; a slab on beams on all its sides, whose panel has Lmin/Lmax over 0.7,
        // exterior panel 30 and interior panel 34. Note (*): in two-way slabs the spans are the larger one. The Código's own note 2 (BOE page
        // 98403) reads a slab on beams by its smaller span and a flat slab by its larger one: the guide's note takes the larger for both.
        Assert.Equal(21, TwoWaySpanDepth("columns", "exterior", 6.0, 6.0));
        Assert.Equal(24, TwoWaySpanDepth("columns", "interior", 6.0, 6.0));
        Assert.Equal(30, TwoWaySpanDepth("beams", "exterior", 5.0, 6.0));
        Assert.Equal(34, TwoWaySpanDepth("beams", "interior", 5.0, 6.0));
        // A panel whose short side is 4 m on a 6 m one (Lmin/Lmax = 0.667) is outside the rows of a slab on beams: the table prints no value.
        Assert.Null(TwoWaySpanDepth("beams", "interior", 4.0, 6.0));
    }

    [Fact]
    public void Clause_7_2_2_page_116_eq_7_16_raises_the_limit_by_the_root_of_310_over_the_steels_stress()
    {
        // §7.2.2, printed pages 115-116: the table is made for σs = 310 N/mm² (the Código's note, BOE page 98402: "se corresponde
        // aproximadamente con fyk = 500 N/mm²"), and for less the Código raises the slenderness by 310/σs, which the guide finds too bold
        // ("arroja valores de esbeltez atrevidos, que los autores desaconsejan"): the guide asks for the root, (L/d)* = (L/d) √(310/σs) (7.16),
        // because the cracked inertia, and so the deflection, goes about with the root of the steel. The Código's (7.17) estimates
        // 310/σs = 500/(fyk As,req/As,prov); with B500 and As,req/As,prov = 0.8, σs = 310 × 0.8 = 248 N/mm² and 310/σs = 1.25: a simply
        // supported slab of the table's 20 reads 20 × √1.25 = 22.3607 by the guide, and 25.0 by the Código's linear factor. At σs = 310 the
        // table's own 20 stays, and at 372 N/mm² the root is 0.9129 and the limit 18.2574.
        Assert.Equal(22.3607, GuideSpanDepth(20, 248), 4);
        Assert.Equal(20.0, GuideSpanDepth(20, 310), 9);
        Assert.Equal(18.2574, GuideSpanDepth(20, 372), 4);
        Assert.Equal(15.6525, GuideSpanDepth(14, 248), 4);
        Assert.Equal(25.0, 20 * ConcreteDesign.SteelStressFactor(248, ConcreteNdp.RecommendedProfile), 9);
        Assert.Equal(0.5, Es.SteelStressExponent, 12);
        Assert.Equal(1.0, ConcreteNdp.RecommendedProfile.SteelStressExponent, 12);
    }

    [Fact]
    public void Clause_7_2_2_page_115_the_codigo_estructural_reduces_the_limit_for_a_wide_flange_and_for_a_long_span()
    {
        // §7.2.2, printed page 115: "El Código Estructural propone también modificaciones de la esbeltez para tener en cuenta secciones en T y
        // luces superiores a 7 m". The guide prints no factor; the Código's (BOE page 98402) multiplies (7.16)'s L/d by 0.8 for a T or box
        // section whose flange is over three times the web wide, by 7/leff for a beam or slab other than a flat slab spanning over 7 m that
        // carries partitions a deflection could damage, and by 8.5/leff for a flat slab spanning over 8.5 m, leff in metres. Read on the
        // table's values: a T beam of simple span at 14 gives 11.2; a 9 m beam at an interior span (20) with such partitions, 20 × 7/9 = 15.5556;
        // a 10 m flat slab (24), 24 × 8.5/10 = 20.4. A flange of exactly three webs and a span of exactly 7 m keep the table's value.
        Assert.Equal(11.2, FactoredSpanDepth(14, flangeOverWeb: 4, leff: 6, flat: false, partitions: true), 9);
        Assert.Equal(14.0, FactoredSpanDepth(14, flangeOverWeb: 3, leff: 6, flat: false, partitions: true), 9);
        Assert.Equal(15.5556, FactoredSpanDepth(20, flangeOverWeb: 1, leff: 9, flat: false, partitions: true), 4);
        Assert.Equal(20.0, FactoredSpanDepth(20, flangeOverWeb: 1, leff: 7, flat: false, partitions: true), 9);
        Assert.Equal(20.4, FactoredSpanDepth(24, flangeOverWeb: 1, leff: 10, flat: true, partitions: true), 9);
        Assert.Equal(20.0, FactoredSpanDepth(20, flangeOverWeb: 1, leff: 9, flat: false, partitions: false), 9);
    }

    [Fact]
    public void Clause_7_2_2_the_members_row_shows_the_tables_L_over_d_for_the_column_its_steel_does_not_exceed()
    {
        // The guide uses Table 7.2.2.a to pre-size, so the row of the Spanish profile prints the table's L/d beside its limit: the slab
        // column (ρ = 0.5 %) for a member whose steel is at most 0.5 %, the beam column (1.5 %) up to 1.5 %, none above, because the
        // table's values hold for no more steel than they were drawn for. The row's utilisation is the formula's, not the table's.
        // The 300 × 500 beam at ρ = 1.4999 % (the test above) reads 14, 18, 20 and 6; the strip at 0.49995 % reads 20, 26, 30 and 8.
        (string System, double Beam, double Slab)[] rows = [("simple", 14, 20), ("end", 18, 26), ("interior", 20, 30), ("cantilever", 6, 8)];
        foreach (var (system, beam, slab) in rows)
        {
            var lb = beam * 0.454;
            var b = Row(new ConcreteMember(0.3, 0.5, lb, false, C30, lb, lb, Es.KOf(system), system) { SystemKey = system }, system == "cantilever" ? Hogging(lb, 337.5) : Sagging(lb, 337.5));
            Assert.Equal(beam, V(b, "Table 7.2.2.a"), 9);
            var ls = slab * 0.3;
            var s = Row(new ConcreteMember(1.0, 0.346, ls, false, C30, ls, ls, Es.KOf(system), system) { SystemKey = system }, system == "cantilever" ? Hogging(ls, 185) : Sagging(ls, 185));
            Assert.Equal(slab, V(s, "Table 7.2.2.a"), 9);
        }
        // Over 1.5 % the table reads nothing (the doubly reinforced beam of the test above, ρ = 2.0075 %), and the recommended profile has no table.
        var heavy = Row(new ConcreteMember(0.3, 0.5, 6.0, false, C30, 6.0, 6.0, 1.0, "simple") { SystemKey = "simple" }, Sagging(6.0, 450));
        Assert.DoesNotContain(heavy.Values, v => v.Name == "Table 7.2.2.a");
        var plain = ConcreteMembers.Check(new ConcreteMember(0.3, 0.5, 6.356, false, new ConcreteValues(30e6), 6.356, 6.356) { SystemKey = "simple" }, [Sagging(6.356, 337.5)])
            .Checks.Single(c => c.Key == "concrete.deflection");
        Assert.DoesNotContain(plain.Values, v => v.Name == "Table 7.2.2.a");
    }

    /// <summary>Table 7.2.2.a's printed L/d of a one-way row ("simple", "end", "interior", "cantilever") for a "beam" (ρ = 1.5 %) or a "slab" (ρ = 0.5 %).</summary>
    static int TableSpanDepth(string system, string kind) => Es.SpanDepthTable!.OneWay(system, kind);

    /// <summary>
    /// Table 7.2.2.a's printed L/d of a two-way slab on "columns" or "beams" at an "exterior" or "interior" panel with spans lmin and lmax
    /// (m); null where the table prints none (a slab on beams whose Lmin/Lmax is 0.7 or less).
    /// </summary>
    static int? TwoWaySpanDepth(string supports, string panel, double lmin, double lmax) => Es.SpanDepthTable!.TwoWay(supports, panel, lmin, lmax);

    /// <summary>The guide's eq. 7.16: the table's L/d raised by √(310/σs), σs in N/mm².</summary>
    static double GuideSpanDepth(double tableLd, double sigmaS) => tableLd * ConcreteDesign.SteelStressFactor(sigmaS, Es);

    /// <summary>The Código's reductions of a limit: 0.8 for a flange over three webs, 7/leff over 7 m with partitions (8.5/leff for a flat slab over 8.5 m).</summary>
    static double FactoredSpanDepth(double ld, double flangeOverWeb, double leff, bool flat, bool partitions) =>
        ld * ConcreteDesign.WideFlangeFactor(flangeOverWeb, Es) * ConcreteDesign.LongSpanFactor(leff, flat, partitions);
}
