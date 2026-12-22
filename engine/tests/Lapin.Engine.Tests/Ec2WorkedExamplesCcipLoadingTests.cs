using System.Text.Json.Nodes;

namespace Lapin.Engine.Tests;

/// <summary>
/// The loading examples of the CCIP's <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041, The Concrete Centre,
/// December 2009), section 2.12 (printed pages 27-34; the book counts ten fewer than the PDF): the design load of a continuous
/// beam by EN 1990's expressions 6.10, 6.10a and 6.10b (2.12.1, 2.12.2), the load arrangements of its Figures 2.10-2.14, the
/// combinations of a propped cantilever (2.12.3) and the factors of the overall stability frame (2.12.4). The book works loads,
/// not moments, so each test reads the combinations Lapin makes (<c>analysis.combinations</c>) from the loads of a model and
/// checks their factors on the book's kN/m: the factors are Lapin's, the loads and the numbers the book's.
/// <para>
/// The book is written to the UK National Annex. Where Lapin's recommended values differ, the test says which it takes: the
/// UK's ξ = 0.925 (the book writes ξ γG,sup = 0.925 × 1.35 = 1.249 as 1.25, so its 6.10b values are up to 0.11 kN/m above Lapin's
/// exact ones: <see cref="PrintedTolerance"/>), ψ0 of wind 0.5 and of roofs 0.7 (EN 1990's recommended 0.6 and 0), which the
/// project gives as its own.
/// </para>
/// <para>
/// Spain (the project's rule for Spanish structural checks in concrete): the Código Estructural's Anejo 18, Apéndice A.1 (BOE núm. 190, 10 August 2021,
/// p. 98256) sends buildings to the CTE and fixes expression 6.10 alone for the persistent and transient combination, so 6.10a
/// and 6.10b, which the book prefers, are not Spain's; its 6.4.3.1(4) (p. 98252) says to split a permanent action that
/// matters by its place into a favourable and an unfavourable part "as individual actions". The CTE DB SE's ψ are those of
/// the Código Estructural's application guide (Guía de aplicación del Código Estructural a Edificación, Tabla 1.6.3.a, p. 12):
/// wind 0.6/0.5/0, roofs accessible only for maintenance 0/0/0. Its Tabla 1.6.4.a (p. 13) gives the resistance factors alone:
/// the DB SE's own equilibrium row is not in the PDFs at hand, so no Spanish EQU value is pinned.
/// </para>
/// <para>
/// Four things the book draws are not what Lapin makes yet; each has a test, skipped, that names the gap and holds the book's
/// factors: the EQU combination of favourable and unfavourable parts (Figures 2.16, 2.22-2.24), an accompanying variable load
/// only on the spans where it adds to the effect (Figures 2.10-2.13), permanent actions at γG,inf under a variable lead
/// (Figure 2.14) and the quasi-permanent load on the span that deflects most (Figures 2.19, 2.20).
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipLoadingTests
{
    /// <summary>
    /// ξ γG,sup of 6.10b as Lapin keeps it: 0.925 × 1.35 = 1.24875 to four decimals. The book prints 1.25 and one decimal of the
    /// result, so a printed n is within 0.05 + 51 × (1.25 − 1.24875) = 0.114 of Lapin's exact one at gk = 51 kN/m.
    /// </summary>
    const double Xi610b = 1.2488;
    const double PrintedTolerance = 0.115;

    /// <summary>The book's permanent line load of the continuous beam, 2.12.1 (p. 27): kN/m.</summary>
    const double Gk = 51.0;

    static Fixture Project(string set = "en", string? expression = null, double? xi = null, JsonObject? psi = null)
    {
        var f = LoadCaseTests.F();
        var o = new JsonObject { ["set"] = set };
        if (expression != null) o["expression"] = expression;
        if (xi != null) o["xi"] = xi;
        if (psi != null) o["psi"] = psi;
        f.Run("analysis.setCombinationOptions", o);
        return f;
    }

    static string Case(Fixture f, string code, string actionType, string? category = null, params string[] zones)
    {
        var a = new JsonObject { ["name"] = code, ["code"] = code, ["actionType"] = actionType };
        if (category != null) a["category"] = category;
        if (zones.Length > 0) a["zoneGroup"] = new JsonArray(zones.Select(z => (JsonNode)z).ToArray());
        return (string)f.Run("analysis.addCase", a)!["id"]!;
    }

    const string Perm = "PERMANENT_G", Var = "VARIABLE_Q";

    /// <summary>A line load along the beam's axis (y = 0) from x1 to x2, kN/m, in a case and one of its zones.</summary>
    static void Line(Fixture f, string caseId, double x1, double x2, double kNm, string? zone = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(x1, 0), ["b"] = new JsonArray(x2, 0), ["value"] = kNm, ["caseId"] = caseId };
        if (zone != null) a["zone"] = zone;
        f.Run("analysis.addLineLoad", a);
    }

    static void Point(Fixture f, string caseId, double x, double kN, string? zone = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(x, 0), ["value"] = kN, ["caseId"] = caseId };
        if (zone != null) a["zone"] = zone;
        f.Run("analysis.addPointLoad", a);
    }

    /// <summary>The total force (kN) the model holds in each case, by code.</summary>
    static Dictionary<string, double> Totals(Fixture f) =>
        f.Session.Query("analysis.loads", [])!["cases"]!.AsArray().ToDictionary(c => (string)c!["code"]!, c => (double)c!["total"]!);

    sealed record Combo(string Key, string Kind, Dictionary<string, double> Factors);

    static List<Combo> Combos(Fixture f) =>
        f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().Select(c => new Combo(
            (string)c!["key"]!, (string)c["kind"]!,
            c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!))).ToList();

    /// <summary>
    /// The ultimate combination whose factors are exactly these (by code, a code a zone's name follows with a colon), those of the
    /// cases in <paramref name="ignore"/> left out of the comparison; it fails listing what the project makes.
    /// </summary>
    static Combo Find(Fixture f, (string Code, double Factor)[] expected, params string[] ignore) => FindOfKind(f, "uls", expected, ignore);

    /// <summary>As <see cref="Find"/> for a combination of one kind: the same factors in another kind (a serviceability one) are a different combination.</summary>
    static Combo FindOfKind(Fixture f, string kind, (string Code, double Factor)[] expected, params string[] ignore)
    {
        var all = Combos(f);
        var want = expected.ToDictionary(x => x.Code, x => x.Factor);
        var found = all.FirstOrDefault(c =>
        {
            var have = c.Factors.Where(x => !ignore.Contains(x.Key)).ToList();
            return c.Kind == kind && have.Count == want.Count && have.All(x => want.TryGetValue(x.Key, out var v) && Math.Abs(v - x.Value) < 1e-9);
        });
        return found ?? throw new Xunit.Sdk.XunitException(
            $"No {kind} combination holds exactly {string.Join(" + ", expected.Select(x => $"{x.Factor} {x.Code}"))}"
            + (ignore.Length > 0 ? $" (leaving out {string.Join(", ", ignore)})" : "")
            + $". Lapin makes: {string.Join("; ", all.Select(c => $"{c.Key} ({c.Kind}): {string.Join(" + ", c.Factors.Select(x => $"{x.Value} {x.Key}"))}"))}");
    }

    /// <summary>A design load n (kN/m) at one place: each factor on the load the model holds there.</summary>
    static double N(Combo c, Dictionary<string, double> loadsHere) => c.Factors.Sum(x => x.Value * loadsHere.GetValueOrDefault(x.Key));

    /// <summary>A value the book prints (one decimal) against the exact one Lapin works out from its own factors.</summary>
    static void Printed(double book, double lapin) => Assert.InRange(lapin, book - PrintedTolerance, book + PrintedTolerance);

    // ── 2.12.1 Continuous beam in a domestic structure (p. 27) ──

    /// <summary>One 6 m span stands for the four of Figure 2.8: the loads on each are gk = 51 kN/m and the dwelling's qk = 1.5 × 6.0 = 9.0 kN/m.</summary>
    static Fixture Domestic(string set = "en", string? expression = null)
    {
        var f = Project(set, expression, xi: expression == "6.10ab" ? 0.925 : null);
        Line(f, Case(f, "G1", Perm), 0, 6, Gk);
        Line(f, Case(f, "Q-A", Var, "A"), 0, 6, 9.0);
        return f;
    }

    [Fact]
    public void Section_2_12_1_the_ultimate_load_by_6_10_and_by_the_worst_of_6_10a_and_6_10b_with_6_10a_critical()
    {
        // p. 27: gk = 51.0 kN/m (slab 26.3, downstand 4.5, screed 6.6, finishes 3.0, wall 10.6), qk = 9.0 kN/m, category A, ψ0 = 0.7.
        var f = Domestic(expression: "6.10ab");
        var totals = Totals(f);
        Assert.Equal(51.0 * 6, totals["G1"], 6);
        Assert.Equal(9.0 * 6, totals["Q-A"], 6);
        var loads = new Dictionary<string, double> { ["G1"] = Gk, ["Q-A"] = 9.0 };

        // Exp. (6.10a): n = 1.35 × 51 + 0.7 × 1.5 × 9.0 = 68.85 + 9.45 = 78.3, the book's 78.3.
        var a = Find(f, [("G1", 1.35), ("Q-A", 1.05)]);
        Assert.Equal(78.30, N(a, loads), 2);
        Printed(78.3, N(a, loads));
        // Exp. (6.10b): n = 1.25 × 51 + 1.5 × 9.0 = 77.25 in the book (printed 77.3); with ξ γG,sup = 1.2488, 63.69 + 13.5 = 77.19.
        var b = Find(f, [("G1", Xi610b), ("Q-A", 1.5)]);
        Assert.Equal(77.19, N(b, loads), 2);
        Printed(77.3, N(b, loads));
        // "In this case Exp. (6.10a) would be critical" and the ultimate load is 78.3.
        Assert.True(N(a, loads) > N(b, loads));

        // Footnote ‡ (p. 27): "determining that gk > 4.5 qk". 6.10a and 6.10b give the same n where (1.5 − 1.05) qk = (1.35 − 1.2488) gk,
        // at gk/qk = 0.45/0.1012 = 4.447 with Lapin's factors (4.5 with the book's 1.25): above it 6.10a governs.
        var meet = (b.Factors["Q-A"] - a.Factors["Q-A"]) / (a.Factors["G1"] - b.Factors["G1"]);
        Assert.Equal(4.447, meet, 3);
        Assert.True(meet <= 4.5);
        Assert.True(Gk > 4.5 * 9.0);

        // Exp. (6.10), the other way the book allows (p. 27): n = 1.35 × 51 + 1.5 × 9.0 = 82.35, printed 82.4.
        var g610 = Domestic();
        var c610 = Find(g610, [("G1", 1.35), ("Q-A", 1.5)]);
        Assert.Equal(82.35, N(c610, loads), 2);
        Printed(82.4, N(c610, loads));
    }

    [Fact]
    public void Section_2_12_1_Spain_makes_the_ultimate_load_by_6_10_alone_which_is_the_books_first_value()
    {
        // The Código Estructural, Anejo 18, Apéndice A.1 (p. 98256): buildings follow the CTE and the fundamental combination is
        // verified "de acuerdo a la ecuación 6.10": the book's 82.4 kN/m, not its 78.3 of 6.10a, is Spain's n for these loads.
        var f = Domestic("es");
        var loads = new Dictionary<string, double> { ["G1"] = Gk, ["Q-A"] = 9.0 };
        var c = Find(f, [("G1", 1.35), ("Q-A", 1.5)]);
        Assert.Equal(82.35, N(c, loads), 2);
        // The set makes no 6.10a or 6.10b of its own accord: the only combination with a variable lead is 6.10's.
        Assert.DoesNotContain(Combos(f), x => x.Key == "uls/6.10a");
        Assert.Single(Combos(f), x => x.Kind == "uls" && x.Factors.ContainsKey("Q-A"));
    }

    // ── 2.12.2 Continuous beam in mixed use structure (pp. 28-30) ──

    /// <summary>
    /// Figure 2.9: four 6 m spans AB, BC, CD, DE under gk = 51 kN/m, office use (qk1 = 15 kN/m, category B) on AB and BC and
    /// shopping (qk2 = 24 kN/m, category D1) on CD and DE, each a variable action of its own with its spans as zones, 6.10a and
    /// 6.10b as the book uses them with the UK's ξ.
    /// </summary>
    static Fixture MixedUse()
    {
        var f = Project(expression: "6.10ab", xi: 0.925);
        Line(f, Case(f, "G1", Perm), 0, 24, Gk);
        var office = Case(f, "Q1", Var, "B", "AB", "BC");
        Line(f, office, 0, 6, 15, "AB");
        Line(f, office, 6, 12, 15, "BC");
        var shop = Case(f, "Q2", Var, "D1", "CD", "DE");
        Line(f, shop, 12, 18, 24, "CD");
        Line(f, shop, 18, 24, 24, "DE");
        return f;
    }

    static readonly Dictionary<string, double> OnAb = new() { ["G1"] = Gk, ["Q1:AB"] = 15 }, OnCd = new() { ["G1"] = Gk, ["Q2:CD"] = 24 };

    [Fact]
    public void Section_2_12_2_the_design_load_of_each_use_by_6_10a_and_6_10b_with_6_10b_governing_both()
    {
        var f = MixedUse();
        var totals = Totals(f);
        Assert.Equal(51.0 * 24, totals["G1"], 6);
        Assert.Equal(15.0 * 12, totals["Q1"], 6);
        Assert.Equal(24.0 * 12, totals["Q2"], 6);

        // p. 28 i) "c0 = 0.7" for both uses (Figure 2.9): office, category B, and shopping, D1.
        // Exp. (6.10a): every variable action at ψ0.
        var a = Find(f, [("G1", 1.35), ("Q1:AB", 1.05), ("Q1:BC", 1.05), ("Q2:CD", 1.05), ("Q2:DE", 1.05)]);
        // Exp. (6.10b), each use leading in turn.
        var bOffice = Find(f, [("G1", Xi610b), ("Q1:AB", 1.5), ("Q1:BC", 1.5), ("Q2:CD", 1.05), ("Q2:DE", 1.05)]);
        var bShop = Find(f, [("G1", Xi610b), ("Q1:AB", 1.05), ("Q1:BC", 1.05), ("Q2:CD", 1.5), ("Q2:DE", 1.5)]);

        // Office: 6.10a 1.35 × 51 + 0.7 × 1.5 × 15.0 = 84.6; 6.10b 1.25 × 51 + 1.5 × 15.0 = 86.25, printed 86.3.
        Assert.Equal(84.60, N(a, OnAb), 2);
        Assert.Equal(86.19, N(bOffice, OnAb), 2);
        Printed(84.6, N(a, OnAb));
        Printed(86.3, N(bOffice, OnAb));
        // Shopping: 6.10a 1.35 × 51 + 1.5 × 0.7 × 24.0 = 94.05, printed 94.1; 6.10b 1.25 × 51 + 1.5 × 24.0 = 99.75, printed 99.8.
        Assert.Equal(94.05, N(a, OnCd), 2);
        Assert.Equal(99.69, N(bShop, OnCd), 2);
        Printed(94.1, N(a, OnCd));
        Printed(99.8, N(bShop, OnCd));
        // "By inspection Exp. (6.10b) governs in both cases."
        Assert.True(N(bOffice, OnAb) > N(a, OnAb));
        Assert.True(N(bShop, OnCd) > N(a, OnCd));
    }

    [Fact]
    public void Section_2_12_2_the_arrangements_of_Figures_2_10_to_2_13_place_the_leading_load_with_the_books_unit_loads()
    {
        var f = MixedUse();

        // Figure 2.10, maximum moment in span AB (p. 29): gG gk = 63.8 (1.25 × 51), the leading office load on AB alone
        // γQ qk1 = 1.5 × 15 = 22.5 and the accompanying shopping load on CD, ψ0 γQ qk2 = 0.7 × 1.5 × 24 = 25.2. Lapin's
        // arrangement of the office as leader on its alternate span AB also loads the shopping on DE (gap, skipped below).
        var ab = Find(f, [("G1", Xi610b), ("Q1:AB", 1.5), ("Q2:CD", 1.05), ("Q2:DE", 1.05)]);
        Assert.Equal(22.5, ab.Factors["Q1:AB"] * 15, 6);
        Assert.Equal(25.2, ab.Factors["Q2:CD"] * 24, 6);
        Assert.Equal(63.69, ab.Factors["G1"] * Gk, 2);
        Printed(63.8, ab.Factors["G1"] * Gk);

        // Figure 2.11, maximum moment in span CD (p. 29): the shopping leads on CD, 1.5 × 24 = 36.0, the office accompanies
        // at ψ0 γQ qk1 = 0.7 × 1.5 × 15 = 15.75 (printed 15.75 in the list and 15.8 on the figure).
        var cd = Find(f, [("G1", Xi610b), ("Q2:CD", 1.5), ("Q1:AB", 1.05), ("Q1:BC", 1.05)]);
        Assert.Equal(36.0, cd.Factors["Q2:CD"] * 24, 6);
        Assert.Equal(15.75, cd.Factors["Q1:AB"] * 15, 6);

        // Figure 2.12, maximum moment at support B (p. 30): the office leads on both AB and BC, 22.5; Figure 2.13, at support D:
        // the shopping leads on CD and DE, 36.0. As in the book, the leader loads adjacent spans.
        var b = Find(f, [("G1", Xi610b), ("Q1:AB", 1.5), ("Q1:BC", 1.5), ("Q2:CD", 1.05), ("Q2:DE", 1.05)]);
        Assert.Equal(22.5, b.Factors["Q1:BC"] * 15, 6);
        var d = Find(f, [("G1", Xi610b), ("Q2:CD", 1.5), ("Q2:DE", 1.5), ("Q1:AB", 1.05), ("Q1:BC", 1.05)]);
        Assert.Equal(36.0, d.Factors["Q2:DE"] * 24, 6);
    }

    [Fact(Skip = "Gap: Lapin loads an accompanying case on every one of its zones at ψ0; the book loads it only on the span that adds to the effect (Figure 2.10 the shopping on CD alone, not DE; Figures 2.12 and 2.13 none), as EN 1990 6.4.3.2 counts only the unfavourable part of an accompanying action.")]
    public void Section_2_12_2_Figure_2_10_loads_the_accompanying_shopping_on_span_CD_alone()
    {
        var f = MixedUse();
        Find(f, [("G1", Xi610b), ("Q1:AB", 1.5), ("Q2:CD", 1.05)]);
    }

    [Fact(Skip = "Gap: Lapin's ultimate combinations with a variable lead carry the permanent actions at γG,sup on every span; the book's Figure 2.14 (pp. 29-30) checks curtailment and hogging in span CD with all spans at γG,inf = 1.0 (51 kN/m), as EC2 2.4.3(2) allows either on all spans.")]
    public void Section_2_12_2_Figure_2_14_loads_all_spans_with_the_permanent_action_at_gamma_G_inf()
    {
        var f = MixedUse();
        Find(f, [("G1", 1.0), ("Q2:CD", 1.5)], "Q1:AB", "Q1:BC", "Q2:DE");
    }

    // ── 2.12.3 Propped cantilever (pp. 31-32) ──

    /// <summary>
    /// Figure 2.15: a span AB of 6 m and a cantilever BC of 2 m under gk, qk and the end action P of a wall, which "is considered
    /// to be from a separate source than the self-weight", so it is a permanent case of its own. The book gives symbols, not
    /// values: gk = 12 kN/m, qk = 5 kN/m (office, category B, a zone for each of AB and BC) and P = 30 kN are round values, only
    /// the factors on them are checked.
    /// </summary>
    static Fixture Propped(string set = "en")
    {
        var f = Project(set);
        Line(f, Case(f, "G1", Perm), 0, 8, 12);
        Point(f, Case(f, "G2", Perm), 8, 30);
        var q = Case(f, "Q-B", Var, "B", "AB", "BC");
        Line(f, q, 0, 6, 5, "AB");
        Line(f, q, 6, 8, 5, "BC");
        return f;
    }

    [Fact]
    public void Section_2_12_3_the_ULS_combinations_of_Figures_2_17_and_2_18_and_the_quasi_permanent_and_frequent_ones_of_2_19_and_2_20()
    {
        var f = Propped();

        // Figure 2.17, maximum moment at B and anchorage of top bars BA (Exp. 6.10): γG,sup gk = 1.35 gk on both spans, the variable
        // load on the cantilever alone γQ qk = 1.5 qk, and the wall's γG,sup P = 1.35 P.
        Find(f, [("G1", 1.35), ("G2", 1.35), ("Q-B:BC", 1.5)]);

        // Figure 2.18, maximum sagging moment AB: 1.35 gk and 1.5 qk on AB, none on the cantilever. The book draws P at 1.1 P
        // there, where Lapin's combination keeps P at 1.35 as it does under any variable lead (see the γG,inf gap above): the
        // test pins what Lapin makes.
        Find(f, [("G1", 1.35), ("G2", 1.35), ("Q-B:AB", 1.5)]);

        // Figures 2.19 and 2.20, quasi-permanent deformation: 1.0 gk + 1.0 P + ψ2 qk with ψ2 = 0.3 "assuming office area".
        // Lapin loads the variable action on both spans, the book on BC for the deflection at C and on AB for that of AB.
        FindOfKind(f, "sls-quasi", [("G1", 1.0), ("G2", 1.0), ("Q-B:AB", 0.3), ("Q-B:BC", 0.3)]);
        // Note (p. 32): "the frequent combination is used to determine whether a member has cracked or not": ψ1 of offices 0.5.
        FindOfKind(f, "sls-frequent", [("G1", 1.0), ("G2", 1.0), ("Q-B:AB", 0.5), ("Q-B:BC", 0.5)]);
    }

    [Fact(Skip = "Gap: Lapin loads the quasi-permanent variable action on every zone; the book's Figure 2.19 (maximum deformation at C) loads it on the cantilever BC alone and Figure 2.20 (maximum deformation AB) on AB alone, 0.3 qk each.")]
    public void Section_2_12_3_Figures_2_19_and_2_20_load_the_quasi_permanent_variable_action_on_one_span()
    {
        var f = Propped();
        FindOfKind(f, "sls-quasi", [("G1", 1.0), ("G2", 1.0), ("Q-B:BC", 0.3)]);
        FindOfKind(f, "sls-quasi", [("G1", 1.0), ("G2", 1.0), ("Q-B:AB", 0.3)]);
    }

    [Fact(Skip = "Gap: Lapin makes no equilibrium (EQU) combination: its permanent actions take γG,sup 1.35 under a variable lead and γG,inf only with the wind. The book's Figure 2.16 (p. 31, EC0 Table A1.2(A)) splits the permanent action by place, γG,inf 0.9 where it stabilises (gk on AB), γG,sup 1.1 where it does not (gk on BC, P), 1.5 qk on BC and none on AB; the Código Estructural (Anejo 18, 6.4.3.1(4), p. 98252) asks for the same split into two actions.")]
    public void Section_2_12_3_Figure_2_16_the_EQU_combination_for_the_maximum_uplift_at_A_splits_the_permanent_action()
    {
        var f = Project();
        Line(f, Case(f, "Gs", Perm), 0, 6, 12);
        Line(f, Case(f, "Gd", Perm), 6, 8, 12);
        Point(f, Case(f, "P", Perm), 8, 30);
        var q = Case(f, "Q-B", Var, "B", "AB", "BC");
        Line(f, q, 0, 6, 5, "AB");
        Line(f, q, 6, 8, 5, "BC");
        Find(f, [("Gs", 0.9), ("Gd", 1.1), ("P", 1.1), ("Q-B:BC", 1.5)]);
    }

    // ── 2.12.4 Overall stability, EQU (pp. 33-34) ──

    /// <summary>
    /// Figure 2.21: an office block whose floors' imposed load (qk2 and qk3, "arising from one source") is one case, its roof's
    /// (qk1) another and the wind (wk) a third; a permanent case under them. The book gives symbols: the loads are round
    /// values, only the factors on them are checked.
    /// </summary>
    static Fixture Frame(string set, JsonObject? psi = null)
    {
        var f = Project(set, psi: psi);
        Point(f, Case(f, "G1", Perm), 0, 100);
        Point(f, Case(f, "Q-B", Var, "B"), 0, 30);
        Point(f, Case(f, "Q-H", Var, "H"), 0, 8);
        Point(f, Case(f, "W", Var, "wind"), 0, 12);
        return f;
    }

    [Fact]
    public void Section_2_12_4_the_variable_factors_of_Figures_2_22_to_2_24_by_the_UK_values_of_psi_0()
    {
        // EN 1990's recommended ψ0 are 0 for a roof and 0.6 for wind; the UK's (Table 2.17, p. 24: roofs 0.7, wind 0.5) are the project's own.
        var uk = new JsonObject
        {
            ["H"] = new JsonObject { ["0"] = 0.7, ["1"] = 0, ["2"] = 0 },
            ["wind"] = new JsonObject { ["0"] = 0.5, ["1"] = 0.2, ["2"] = 0 },
        };
        var f = Frame("en", uk);

        // Figure 2.22, the floors' imposed load leads: γQ qk2,3 = 1.5, the roof accompanies at γQ ψ0 = 1.5 × 0.7 = 1.05 and the
        // wind at 1.5 × 0.5 = 0.75 wk.
        Find(f, [("G1", 1.35), ("Q-B", 1.5), ("Q-H", 1.05), ("W", 0.75)]);
        // Figure 2.23, the roof's imposed load leads: 1.5 qk1, the floors 1.5 × 0.7 = 1.05 qk2,3, the wind 0.75 wk.
        Find(f, [("G1", 1.35), ("Q-H", 1.5), ("Q-B", 1.05), ("W", 0.75)]);
        // Figure 2.24, the wind leads: 1.5 wk, both imposed loads at 1.5 × 0.7 = 1.05.
        Find(f, [("G1", 1.35), ("W", 1.5), ("Q-B", 1.05), ("Q-H", 1.05)]);

        // The recommended values alone leave the roof out of the accompanying loads (ψ0 = 0) and take the wind at 0.9 wk.
        var recommended = Frame("en");
        Find(recommended, [("G1", 1.35), ("Q-B", 1.5), ("W", 0.9)]);
    }

    [Fact]
    public void Section_2_12_4_Spain_takes_the_wind_at_0_9_and_leaves_a_maintenance_roof_out_of_the_accompanying_loads()
    {
        // The Código Estructural's application guide, Tabla 1.6.3.a (p. 12): wind ψ0 0.6 (the CCIP's UK value is 0.5), roofs
        // accessible for maintenance only 0 (the UK's 0.7): 1.5 × 0.6 = 0.9 wk and no roof load beside the floors' or the wind's lead.
        var f = Frame("es");
        Find(f, [("G1", 1.35), ("Q-B", 1.5), ("W", 0.9)]);
        Find(f, [("G1", 1.35), ("Q-H", 1.5), ("Q-B", 1.05), ("W", 0.9)]);
        Find(f, [("G1", 1.35), ("W", 1.5), ("Q-B", 1.05)]);
    }

    [Fact(Skip = "Gap: Lapin makes no equilibrium (EQU) combination. The book's Figures 2.22-2.24 (pp. 33-34, EC0 Table A1.2(A)) take each floor's permanent action twice, 0.9 gk where it stabilises and 1.1 gk where it overturns, with the leading variable action at 1.5; Lapin's permanent actions are one action at γG,sup 1.35 under a variable lead.")]
    public void Section_2_12_4_Figure_2_22_the_EQU_combination_takes_the_permanent_action_at_0_9_and_1_1()
    {
        var f = Project();
        Point(f, Case(f, "Gk-fav", Perm), 0, 100);
        Point(f, Case(f, "Gk-unfav", Perm), 0, 100);
        Point(f, Case(f, "Q-B", Var, "B"), 0, 30);
        Find(f, [("Gk-fav", 0.9), ("Gk-unfav", 1.1), ("Q-B", 1.5)]);
    }
}
