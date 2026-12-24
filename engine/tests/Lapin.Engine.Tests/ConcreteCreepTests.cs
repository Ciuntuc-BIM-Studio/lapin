using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The creep helper of the column check (GitHub #272): EN 1992-1-1 Annex B's φ(∞,t0) (3.1.4), the effective ratio φef and the
/// exemption of 5.8.4(4), and Kφ of 5.8.8.3 in a column's nominal curvature. The worked examples' own numbers (the JRC column B2
/// and the CCIP perimeter column) are in <c>Ec2WorkedExamplesJrcColumnB2Tests</c> and <c>Ec2WorkedExamplesCcipPerimeterColumnTests</c>.
/// </summary>
public class ConcreteCreepTests
{
    // The Guía de aplicación del Código Estructural's Table 3.1.14.a (printed page 35), "Coeficientes de fluencia": HA-30 and cement
    // class N by Anejo 19's Annex B, for the mean thickness 100, 200 and 300 mm at relative humidity 50, 70 and 90 %, by the time t
    // and the age at loading t0. Each row is t0 in days and the nine values in the order RH 50 (h0 100, 200, 300), RH 70, RH 90.
    // The table's t = 1 mes is 30 days, 2 meses 60, 3 meses 90, 1 año 365, and its t = 5 años rows are the final values.
    static readonly (double T, (double T0, double[] Values)[] Rows)[] GuideTable =
    [
        (30, [(1, [2.2, 1.8, 1.6, 1.8, 1.5, 1.3, 1.0, 0.9, 0.9]), (7, [1.5, 1.2, 1.1, 1.2, 1.0, 0.9, 0.7, 0.6, 0.6]), (14, [1.1, 0.9, 0.8, 0.9, 0.8, 0.7, 0.5, 0.5, 0.5])]),
        (60, [(1, [2.7, 2.2, 2.0, 2.1, 1.8, 1.6, 1.3, 1.1, 1.1]), (7, [1.8, 1.5, 1.3, 1.5, 1.2, 1.1, 0.9, 0.8, 0.7]), (14, [1.5, 1.3, 1.1, 1.2, 1.1, 0.9, 0.7, 0.6, 0.6]),
            (28, [1.2, 1.0, 0.9, 1.0, 0.8, 0.7, 0.6, 0.5, 0.5])]),
        (90, [(1, [3.0, 2.5, 2.2, 2.4, 2.0, 1.8, 1.4, 1.2, 1.2]), (7, [2.0, 1.7, 1.5, 1.6, 1.4, 1.3, 1.0, 0.9, 0.8]), (14, [1.8, 1.5, 1.3, 1.4, 1.2, 1.1, 0.8, 0.7, 0.7]),
            (28, [1.5, 1.2, 1.1, 1.2, 1.0, 0.9, 0.7, 0.6, 0.6]), (60, [1.1, 0.9, 0.8, 0.9, 0.7, 0.7, 0.5, 0.5, 0.4])]),
        (365, [(1, [4.0, 3.4, 3.1, 3.2, 2.8, 2.6, 2.0, 1.8, 1.8]), (7, [2.8, 2.4, 2.2, 2.2, 2.0, 1.8, 1.4, 1.3, 1.2]), (14, [2.5, 2.1, 1.9, 2.0, 1.7, 1.6, 1.3, 1.1, 1.1]),
            (28, [2.1, 1.8, 1.6, 1.7, 1.5, 1.4, 1.1, 1.0, 1.0]), (60, [1.9, 1.6, 1.4, 1.5, 1.3, 1.2, 0.9, 0.8, 0.8])]),
        (double.PositiveInfinity, [(1, [4.9, 4.4, 4.1, 3.9, 3.6, 3.4, 2.9, 2.8, 2.7]), (7, [3.4, 3.1, 2.9, 2.8, 2.5, 2.4, 2.0, 1.9, 1.9]), (14, [3.0, 2.7, 2.5, 2.4, 2.2, 2.1, 1.8, 1.7, 1.7]),
            (28, [2.7, 2.4, 2.2, 2.1, 2.0, 1.9, 1.6, 1.5, 1.5]), (60, [2.3, 2.1, 2.0, 1.9, 1.7, 1.6, 1.4, 1.3, 1.3]), (365, [1.6, 1.5, 1.4, 1.3, 1.2, 1.2, 1.0, 0.9, 0.9])]),
    ];

    [Fact]
    public void Annex_B_gives_the_Spanish_guides_creep_coefficients_of_Table_3_1_14_a_for_HA_30()
    {
        // The table is rounded to 0.1 and says nothing of how it counts a month, so a value agrees when it lies within 0.12 of the
        // table's (twice the rounding), and the mean of the 207 differences must stay under 0.05: a wrong exponent in β(t0) or βH
        // moves whole rows by more than that. The largest difference is 0.116, at t = 1 year, t0 = 60 days, RH 50 %, h0 = 100 mm.
        var humidity = new double[] { 50, 70, 90 };
        var sizes = new double[] { 100, 200, 300 };
        var differences = new List<double>();
        foreach (var (t, rows) in GuideTable)
            foreach (var (t0, values) in rows)
                for (var i = 0; i < 9; i++)
                {
                    var phi = ConcreteCreep.Coefficient(30, humidity[i / 3], sizes[i % 3], t0, t);
                    Assert.InRange(phi - values[i], -0.12, 0.12);
                    differences.Add(Math.Abs(phi - values[i]));
                }
        Assert.Equal(207, differences.Count);
        Assert.True(differences.Average() < 0.05, $"mean difference {differences.Average():0.####}");
    }

    [Fact]
    public void Annex_B_worked_by_hand_for_a_500_mm_square_column_of_C30_37_loaded_at_28_days()
    {
        // The JRC's column B2 (EUR 26566, §3.2.2.4) is 500 mm square, so h0 = 2 Ac/u = 2 × 0.25/2.0 = 0.25 m; indoor air, RH 50 %,
        // loaded at 28 days. fcm = 38 > 35, so B.3b: α1 = (35/38)^0.7 = 0.9441, α2 = (35/38)^0.2 = 0.9837, α3 = (35/38)^0.5 = 0.9597;
        // φRH = [1 + (1 − 0.5)/(0.1 × ∛250) × α1] α2 = [1 + 0.7937 × 0.9441] × 0.9837 = 1.7208; β(fcm) = 16.8/√38 = 2.7253;
        // β(t0) = 1/(0.1 + 28^0.2) = 0.4884; φ(∞,t0) = φ0 = 1.7208 × 2.7253 × 0.4884 = 2.2906. The book takes 2 (page 81).
        Assert.Equal(2.2906, ConcreteCreep.Coefficient(30, 50, 250, 28), 4);
        // At five years (1826 days): βH = 1.5 [1 + (0.012 × 50)^18] × 250 + 250 α3 = 375.04 + 239.93 = 614.97 (B.8b, under its limit
        // 1500 α3 = 1439.6), βc = (1798/(614.97 + 1798))^0.3 = 0.9155, so φ = 2.2906 × 0.9155 = 2.0972.
        Assert.Equal(2.0972, ConcreteCreep.Coefficient(30, 50, 250, 28, 1826), 4);
        // C25/30 has fcm = 33 ≤ 35, so B.3a: φRH = 1 + 0.7937 = 1.7937, β(fcm) = 16.8/√33 = 2.9244, φ0 = 1.7937 × 2.9244 × 0.4884 = 2.5620,
        // and at five years βH = 375.04 + 250 = 625.04 (B.8a), βc = (1798/2423.04)^0.3 = 0.9145, φ = 2.3428.
        Assert.Equal(2.5623, ConcreteCreep.Coefficient(25, 50, 250, 28), 4);
        Assert.Equal(2.3429, ConcreteCreep.Coefficient(25, 50, 250, 28, 1826), 4);
    }

    [Fact]
    public void Annex_B_9_moves_the_age_at_loading_by_the_cement_class()
    {
        // B.9: t0 = t0,T (9/(2 + t0,T^1.2) + 1)^α, α = −1 for slow (S), 0 for normal (N) and +1 for rapid (R) cement: at 28 days the
        // factor is 9/(2 + 54.5) + 1 = 1.1593, so t0 = 24.15, 28 and 32.46 days; the later the effective age, the less creep.
        Assert.Equal(2.3559, ConcreteCreep.Coefficient(30, 50, 250, 28, cement: CementClass.S), 4);
        Assert.Equal(2.2906, ConcreteCreep.Coefficient(30, 50, 250, 28, cement: CementClass.N), 4);
        Assert.Equal(2.2271, ConcreteCreep.Coefficient(30, 50, 250, 28, cement: CementClass.R), 4);
    }

    [Fact]
    public void Annex_B_reads_the_CCIP_perimeter_columns_figure_3_1_reading_to_three_percent()
    {
        // CCIP-041 §5.4.5 (page 162) reads φ(∞,t0) ≈ 2.4 off Figure 3.1a for "h = 350 mm, C30/37, t0 = 15", inside conditions
        // (RH 50 %). Annex B, the formula behind the figure, gives 2.461 for h0 = 350 mm, 2.5 % over the reading; the notional size
        // of a 350 mm square column is 2 Ac/u = 2 × 0.35²/1.4 = 175 mm, which gives 2.718, so the book's reading takes h for h0.
        Assert.Equal(2.4613, ConcreteCreep.Coefficient(30, 50, 350, 15), 4);
        Assert.InRange(ConcreteCreep.Coefficient(30, 50, 350, 15) / 2.4, 1.0, 1.03);
        Assert.Equal(2.7179, ConcreteCreep.Coefficient(30, 50, 175, 15), 4);
    }

    [Fact]
    public void Annex_B_gives_no_creep_before_the_load_and_refuses_a_humidity_over_100_percent()
    {
        Assert.Equal(0, ConcreteCreep.Coefficient(30, 50, 250, 28, 28));
        Assert.Equal(0, ConcreteCreep.Coefficient(30, 50, 250, 28, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ConcreteCreep.Coefficient(30, 110, 250, 28));
    }

    [Fact]
    public void Clause_5_8_8_3_Kphi_is_one_plus_beta_phi_ef_and_never_below_one()
    {
        // β = 0.35 + fck/200 − λ/150 = 0.35 + 0.15 − 0.1 = 0.4 at λ = 15, so Kφ = 1 + 0.4 × 1.5 = 1.6.
        Assert.Equal(0.4, ConcreteCreep.Beta(30, 15), 9);
        Assert.Equal(1.6, ConcreteCreep.Kphi(30, 15, 1.5), 9);
        // At λ = 100 in a C20/25, β = 0.35 + 0.1 − 0.6667 = −0.2167: the product would take Kφ under 1, which 5.37 does not allow.
        Assert.Equal(-0.2167, ConcreteCreep.Beta(20, 100), 4);
        Assert.Equal(1.0, ConcreteCreep.Kphi(20, 100, 1.0), 9);
    }

    [Fact]
    public void Clause_5_8_4_2_the_effective_creep_ratio_is_phi_inf_times_the_quasi_permanent_share_of_the_moment()
    {
        // The JRC's column B2 (page 81): φef = 2 × 0.3/1.5 = 0.4.
        Assert.Equal(0.4, ConcreteCreep.EffectiveCreep(2, 0.3, 1.5), 9);
        Assert.Equal(0, ConcreteCreep.EffectiveCreep(2, 0.3, 0), 9);
    }

    [Theory]
    [InlineData(2.0, 75, 300, 1000, 0.3, true)]    // the three limits met together: φ = 2, λ = 75 and M0Ed/NEd = 0.3 m = h exactly
    [InlineData(2.01, 75, 300, 1000, 0.3, false)]  // φ(∞,t0) just over 2
    [InlineData(2.0, 75.1, 300, 1000, 0.3, false)] // λ just over 75
    [InlineData(2.0, 75, 299.9, 1000, 0.3, false)] // an eccentricity just under h
    public void Clause_5_8_4_4_creep_may_be_ignored_only_when_all_three_conditions_hold(double phiInf, double lambda, double m0Ed, double nEd, double h, bool ignored)
    {
        Assert.Equal(ignored, ConcreteCreep.MayIgnore(phiInf, lambda, m0Ed, nEd, h));
    }

    [Fact]
    public void Clause_5_8_4_4_a_column_meeting_the_conditions_has_phi_ef_nought_whatever_its_quasi_permanent_moment()
    {
        var exempt = ConcreteCreep.ForColumn(30, 2.0, 46.19, 300, 0.3, 103, 90);
        Assert.Equal(CreepBasis.Exempt, exempt.Basis);
        Assert.Equal(0, exempt.PhiEf);
        Assert.Equal(1, exempt.Kphi);
        // The same column with φ(∞,t0) = 2.5 is not exempt: β = 0.35 + 0.15 − 46.19/150 = 0.1921, the quasi-permanent share
        // 51.5/103 = 0.5 gives φef = 1.25 and Kφ = 1 + 0.1921 × 1.25 = 1.2401.
        var creeping = ConcreteCreep.ForColumn(30, 2.5, 46.19, 300, 0.3, 103, 51.5);
        Assert.Equal(CreepBasis.Ratio, creeping.Basis);
        Assert.Equal(0.5, creeping.Ratio, 9);
        Assert.Equal(1.25, creeping.PhiEf, 9);
        Assert.Equal(1.2401, creeping.Kphi, 4);
    }

    [Fact]
    public void Clause_5_8_4_2_without_a_quasi_permanent_moment_the_ratio_is_unknown_and_Kphi_is_one()
    {
        var unknown = ConcreteCreep.ForColumn(30, 2.5, 46.19, 300, 0.3, 40, null);
        Assert.Equal(CreepBasis.Unknown, unknown.Basis);
        Assert.Equal(1, unknown.Kphi);
        Assert.Equal(0, unknown.PhiEf);
    }

    [Fact]
    public void Clause_5_8_4_2_has_no_upper_bound_on_the_quasi_permanent_over_the_design_moment()
    {
        // A design combination that leaves some permanent load off can have less moment than the quasi-permanent one, and 5.8.4(2)
        // gives φef = φ(∞,t0) M0Eqp/M0Ed with no cap: φef = 2.5 × 60/40 = 3.75; β = 0.35 + 0.15 − 46.19/150 = 0.1921, so
        // Kφ = 1 + 0.192067 × 3.75 = 1.72025.
        var over = ConcreteCreep.ForColumn(30, 2.5, 46.19, 300, 0.3, 40, 60);
        Assert.Equal(1.5, over.Ratio, 9);
        Assert.Equal(3.75, over.PhiEf, 9);
        Assert.Equal(1.72025, over.Kphi, 5);
    }

    // ── The column check (ConcreteMembers.Check) with Kφ ──

    // A 300 mm square C30/37 column 4 m long and pinned at both ends (l0 = 4 m, λ = 46.19), under 300 kN: n = 0.167 and λlim = 26.4, so
    // it is slender about both axes. The strong-axis moment of 100 kN·m at both ends makes the first-order eccentricity 103/300 =
    // 343 mm ≥ h about that axis, where about the weak axis there is only the imperfection, 10 mm.
    static readonly ConcreteValues C30 = new(30e6) { Cover = 0.025, Bar = 0.020, Stirrup = 0.008 };
    const double Side = 0.3, Length = 4.0, Axial = 300, EndMoment = 100;

    static ConcreteMember Column(ConcreteValues c) => new(Side, Side, Length, true, c, Length, Length);

    static ForceSet Forces(string key, double share) =>
        new(key, key, [new Section(0, -Axial * share, 0, 0, 0, 0, EndMoment * share), new Section(Length, -Axial * share, 0, 0, 0, 0, EndMoment * share)], Length);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_5_8_4_4_the_check_ignores_creep_about_the_axis_that_meets_the_conditions_and_takes_it_about_the_other()
    {
        // Strong axis: φ(∞,t0) = 2.0 (the profile's), λ = 46.2 ≤ 75, M0Ed/NEd = 343 mm ≥ h = 300 mm: φef = 0, Kφ = 1. Weak axis: the
        // eccentricity is the imperfection l0/400 = 10 mm, under h, so φef = 2 × (a share of 0.5) = 1 and β = 0.35 + 0.15 − 0.3079 =
        // 0.1921 give Kφ = 1.1921.
        var (checks, _) = ConcreteMembers.Check(Column(C30), [Forces("uls/test", 1)], [Forces("slsq", 0.5)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1.0, V(column, "Kφ (strong)"), 9);
        Assert.Equal(1.1921, V(column, "Kφ (weak)"), 4);
        Assert.Contains("About the strong axis Kφ = 1: creep is ignored by 5.8.4(4) (φ(∞,t0) = 2 ≤ 2, λ ≤ 75 and M0Ed/NEd ≥ h)", column.Note);
        Assert.Contains("About the weak axis Kφ = 1.192 = 1 + β φef with β = 0.192 and φef = φ(∞,t0) M0Eqp/M0Ed = 2 × 0.5 = 1", column.Note);
    }

    [Fact]
    public void Clause_5_8_4_4_a_profile_creep_over_2_takes_the_exemption_away()
    {
        // φ(∞,t0) = 2.5 fails the first condition about the strong axis too: φef = 2.5 × the share of 0.5 = 1.25 and Kφ = 1.2401.
        var c = C30 with { Ndp = C30.Ndp with { Creep = 2.5 } };
        var (checks, _) = ConcreteMembers.Check(Column(c), [Forces("uls/test", 1)], [Forces("slsq", 0.5)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1.2401, V(column, "Kφ (strong)"), 4);
        Assert.Equal(1.2401, V(column, "Kφ (weak)"), 4);
        Assert.Contains("About the strong axis Kφ = 1.24 = 1 + β φef with β = 0.192 and φef = φ(∞,t0) M0Eqp/M0Ed = 2.5 × 0.5 = 1.25", column.Note);
        Assert.Contains("About the weak axis Kφ = 1.24 = 1 + β φef with β = 0.192 and φef = φ(∞,t0) M0Eqp/M0Ed = 2.5 × 0.5 = 1.25", column.Note);
    }

    [Fact]
    public void Clause_5_8_8_3_a_Kphi_held_at_its_floor_of_one_says_so_in_the_note()
    {
        // The same 300 mm square C30/37 column 8 m long (l0 = 8 m, λ = 92.4): β = 0.35 + 0.15 − 92.38/150 = −0.1158, and with φef = 2 ×
        // 0.5 = 1 about both axes 1 + β φef = 0.884, which 5.37 holds at 1.
        const double l = 8;
        ForceSet Long(string key, double share) =>
            new(key, key, [new Section(0, -Axial * share, 0, 0, 0, 0, EndMoment * share), new Section(l, -Axial * share, 0, 0, 0, 0, EndMoment * share)], l);
        var (checks, _) = ConcreteMembers.Check(new ConcreteMember(Side, Side, l, true, C30, l, l), [Long("uls/test", 1)], [Long("slsq", 0.5)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1.0, V(column, "Kφ (strong)"), 9);
        Assert.Equal(1.0, V(column, "Kφ (weak)"), 9);
        Assert.Contains("About the strong axis Kφ = 1, the floor of 5.37 (1 + β φef = 0.884 is below 1) with β = -0.116 and φef = φ(∞,t0) M0Eqp/M0Ed = 2 × 0.5 = 1", column.Note);
        Assert.Contains("About the weak axis Kφ = 1, the floor of 5.37 (1 + β φef = 0.884 is below 1) with β = -0.116 and φef = φ(∞,t0) M0Eqp/M0Ed = 2 × 0.5 = 1", column.Note);
    }

    [Fact]
    public void Clause_5_8_4_3_each_section_takes_the_imperfection_of_its_own_axial_force_before_the_largest_moment_is_chosen()
    {
        // Review of the pull request: the same 4 m column carries 300 kN with 10 kN·m at one end and 1000 kN with no moment at the
        // other. With l0/400 = 10 mm, M0Ed is max(10 + 3, 0 + 10) = 13 kN·m, not the 10 + 10 = 20 that pairs the largest moment with
        // the largest force of another section. A quasi-permanent moment of 6.5 kN·m (3.5 + 3 at the 300 kN end) gives 6.5/13 = 0.5,
        // φef = 2 × 0.5 = 1 and Kφ = 1 + 0.1921 = 1.1921, where the pairing across sections gave 0.325 and 1.1249.
        ForceSet Ends(string key, double n0, double m0, double n1, double m1) =>
            new(key, key, [new Section(0, -n0, 0, 0, 0, 0, m0), new Section(Length, -n1, 0, 0, 0, 0, m1)], Length);
        var (checks, _) = ConcreteMembers.Check(Column(C30), [Ends("uls/test", 300, 10, 1000, 0)], [Ends("slsq", 300, 3.5, 300, 0)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1.1921, V(column, "Kφ (strong)"), 4);
        Assert.Contains("About the strong axis Kφ = 1.192 = 1 + β φef with β = 0.192 and φef = φ(∞,t0) M0Eqp/M0Ed = 2 × 0.5 = 1", column.Note);
    }
}
