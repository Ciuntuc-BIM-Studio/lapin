using System.Text.Json.Nodes;

namespace Lapin.Analysis.Design;

/// <summary>
/// The nominal cover of EN 1992-1-1 4.4.1 (docs/plan-fem.md §12.14): cnom = cmin + Δcdev (eq. 4.1), with
/// cmin = max(cmin,b; cmin,dur; 10 mm) (eq. 4.2). cmin,b is the bar's diameter (Table 4.2) and 5 mm more over a 32 mm aggregate
/// (4.4.1.2(3)). cmin,dur is Table 4.4N's by the exposure class and the structural class of Table 4.3N, or the value the project
/// gives for what Lapin does not hold (BS 8500-1's table of the UK annex, the Código Estructural's by cement and fck).
/// Δcdev is the NDP's 10 mm, less where the execution is controlled (4.4.1.3(3) and (4)). Fire resistance is a further minimum
/// (4.4.1.2(1)) and is not read here. Lengths are metres; the profile's NDPs are millimetres.
/// </summary>
public static class CoverDesign
{
    /// <summary>The project's <c>coverFrom</c> choices: its own <c>cover</c> (the default, as before) or the cover this class works out.</summary>
    public static readonly string[] Sources = ["setting", "design"];
    /// <summary>The execution control that sets Δcdev (4.4.1.3): ordinary, in situ under a quality system that measures the cover, precast under accurate measurement that rejects members out of tolerance.</summary>
    public static readonly string[] Controls = ["normal", "inSitu", "precast"];
    /// <summary>Whether the concrete's production has the special quality control that lowers the structural class by one (Table 4.3N).</summary>
    public static readonly string[] Qualities = ["normal", "special"];

    public const string SourceKey = "coverFrom";
    public const string ControlKey = "coverControl";
    public const string QualityKey = "concreteQuality";

    /// <summary>The step cnom is specified in: the next 5 mm up (the JRC's and the Concrete Centre's practice; EN 1992-1-1 fixes none).</summary>
    public const double Step = 0.005;

    /// <summary>Table 4.4N's columns by exposure class: X0, XC1, XC2 and XC3, XC4, XD1 and XS1, XD2 and XS2, XD3 and XS3. XA has none.</summary>
    static int DurabilityColumn(string exposure) => exposure switch
    {
        "X0" => 0, "XC1" => 1, "XC2" or "XC3" => 2, "XC4" => 3, "XD1" or "XS1" => 4, "XD2" or "XS2" => 5, "XD3" or "XS3" => 6, _ => -1,
    };

    /// <summary>Table 4.3N's columns (X0, XC1, XC2 and XC3, XC4, XD1, XD2 and XS1, XD3 and XS2 and XS3), which group XS1 with XD2, not with XD1.</summary>
    static int ClassColumn(string exposure) => exposure switch
    {
        "X0" => 0, "XC1" => 1, "XC2" or "XC3" => 2, "XC4" => 3, "XD1" => 4, "XD2" or "XS1" => 5, "XD3" or "XS2" or "XS3" => 6, _ => -1,
    };

    /// <summary>Table 4.3N: the strength class (fck, MPa) at and over which the structural class is lowered by one, by <see cref="ClassColumn"/>.</summary>
    static readonly double[] StrengthLowering = [30, 30, 35, 40, 40, 40, 45];

    /// <summary>Table 4.4N: cmin,dur (mm) by structural class S1 to S6 (rows) and <see cref="DurabilityColumn"/>.</summary>
    static readonly int[][] DurabilityMm =
    [
        [10, 10, 10, 15, 20, 25, 30],
        [10, 10, 15, 20, 25, 30, 35],
        [10, 10, 20, 25, 30, 35, 40],
        [10, 15, 25, 30, 35, 40, 45],
        [15, 20, 30, 35, 40, 45, 50],
        [20, 25, 35, 40, 45, 50, 55],
    ];

    /// <summary>
    /// Table 4.3N's structural class, 1 to 6, of a member in an exposure class: S4 for a 50-year working life, two classes more for
    /// 100 years, one fewer for a strength class at or over the table's, one fewer for a slab geometry (the bars' position not
    /// affected by the pour) and one fewer where the production has special quality control; null for a class the table has no
    /// column for (XA).
    /// </summary>
    public static int? StructuralClass(string exposureClass, double fckMpa, double workingLifeYears, bool slabGeometry, bool specialQuality)
    {
        var column = ClassColumn(Norm(exposureClass));
        if (column < 0) return null;
        var s = 4;
        if (workingLifeYears >= 100) s += 2;
        if (fckMpa >= StrengthLowering[column]) s--;
        if (slabGeometry) s--;
        if (specialQuality) s--;
        return Math.Clamp(s, 1, 6);
    }

    /// <summary>Table 4.4N's cmin,dur (m) for a structural class (1 to 6) and an exposure class; null for XA, which the table has no column for.</summary>
    public static double? Durability(int structuralClass, string exposureClass)
    {
        var column = DurabilityColumn(Norm(exposureClass));
        return column < 0 ? null : DurabilityMm[Math.Clamp(structuralClass, 1, 6) - 1][column] / 1000.0;
    }

    /// <summary>
    /// cmin,b (m), 4.4.1.2(3): the cover to the stirrup is the greater of the stirrup's own diameter and the bar's less the stirrup's
    /// that lies between it and the face (a stirrup is itself a bar the cover must bond), and the profile's extra over its aggregate limit.
    /// </summary>
    public static double Bond(double bar, double link, double aggregate, ConcreteNdp ndp) =>
        Math.Max(Math.Max(bar - link, link), 0) + AggregateExtra(aggregate, ndp);

    /// <summary>What cmin,b gains (m) from an aggregate over the profile's limit, 4.4.1.2(3): the profile's extra, else nothing.</summary>
    public static double AggregateExtra(double aggregate, ConcreteNdp ndp) => aggregate > ndp.CoverAggregateLimit / 1000 ? ndp.CoverAggregateExtra / 1000 : 0;

    /// <summary>Δcdev (m) of an execution control, 4.4.1.3: the profile's value for ordinary, in situ controlled or precast controlled work.</summary>
    public static double Deviation(string control, ConcreteNdp ndp) => control switch
    {
        "inSitu" => ndp.CoverDeviationInSitu / 1000,
        "precast" => ndp.CoverDeviationPrecast / 1000,
        _ => ndp.CoverDeviation / 1000,
    };

    /// <summary>
    /// cnom (m) from its parts: cmin = max(cmin,b; cmin,dur; the profile's floor) and cnom = cmin + Δcdev, with <paramref name="link"/> the
    /// stirrup's diameter between the bar and the face (0 for the cover to the bar itself) and its next 5 mm up as <see cref="CoverResult.Specified"/>.
    /// </summary>
    public static CoverResult Nominal(double bar, double link, double durability, double deviation, double aggregate, ConcreteNdp ndp)
    {
        var bond = Bond(bar, link, aggregate, ndp);
        var min = Math.Max(Math.Max(bond, durability), ndp.CoverMin / 1000);
        var nominal = min + deviation;
        return new CoverResult(bond, durability, min, deviation, nominal, Math.Ceiling(nominal / Step - 1e-9) * Step, null, null);
    }

    /// <summary>The exposure class as the tables read it (trimmed, upper case).</summary>
    static string Norm(string? exposureClass) => (exposureClass ?? "").Trim().ToUpperInvariant();

    /// <summary>
    /// The project's cover design (<c>analysisDesign</c>): where the cover comes from, its exposure class, working life, concrete
    /// quality, execution control, aggregate and cmin,dur given. Null when the project takes its own <c>cover</c>, as every
    /// project has until it asks.
    /// </summary>
    public static CoverBasis? Basis(JsonObject? project, ConcreteNdp ndp, double bar, double stirrup)
    {
        if (DesignSettings.Choice(project, SourceKey, Sources) != "design") return null;
        return new CoverBasis(
            DesignSettings.Exposure(project), DesignSettings.Num(project, "workingLife") ?? 50,
            DesignSettings.Choice(project, QualityKey, Qualities) == "special", DesignSettings.Choice(project, ControlKey, Controls),
            DesignSettings.Num(project, "aggregate") ?? 0, DesignSettings.Num(project, "coverDurability"), bar, stirrup, ndp);
    }

    /// <summary>
    /// The cover to the stirrups for a concrete of strength fck, in a slab or not, or a result with no <see cref="CoverResult.Specified"/>
    /// and the reason when cmin,dur is neither given nor in Table 4.4N (XA, or a profile whose annex has its own table).
    /// </summary>
    public static CoverResult Design(CoverBasis b, double fckMpa, bool slab)
    {
        var ndp = b.Ndp;
        var deviation = Deviation(b.Control, ndp);
        int? sclass = null;
        double? durability = b.Durability;
        string? why = null;
        if (durability is null)
        {
            if (ndp.CoverStructuralClasses < 0.5)
                why = $"{ndp.Label} reads cmin,dur from a table of its own that Lapin does not hold: give cmin,dur (coverDurability).";
            else if (StructuralClass(b.Exposure, fckMpa, b.WorkingLife, slab, b.SpecialQuality) is not { } s)
                why = $"Table 4.4N has no column for {b.Exposure}: give cmin,dur (coverDurability).";
            else
            {
                sclass = s;
                durability = Durability(s, b.Exposure);
            }
        }
        if (durability is not { } d) return new CoverResult(Bond(b.Bar, b.Stirrup, b.Aggregate, ndp), double.NaN, double.NaN, deviation, double.NaN, double.NaN, null, why);
        return Nominal(b.Bar, b.Stirrup, d, deviation, b.Aggregate, ndp) with { StructuralClass = sclass };
    }

    /// <summary>The note a cover derived by <see cref="Design"/> adds to a run, or why it could not be.</summary>
    public static string Describe(CoverBasis b, CoverResult r, double fckMpa, double projectCover)
    {
        static string Mm(double m) => $"{m * 1000:0.#} mm";
        if (r.Why is { } why)
            return $"Cover (EN 1992-1-1 4.4.1) not derived: {why} The project's cover {Mm(projectCover)} is taken.";
        var dur = r.StructuralClass is { } s
            ? $"cmin,dur {Mm(r.MinDurability)} (Table 4.4N, {b.Exposure}, structural class S{s} of Table 4.3N: fck {fckMpa:0.#} MPa, {b.WorkingLife:0.#} years)"
            : $"cmin,dur {Mm(r.MinDurability)} (the project's)";
        var extra = AggregateExtra(b.Aggregate, b.Ndp);
        var aggregate = extra > 0 ? $", plus {Mm(extra)} for an aggregate over {Mm(b.Ndp.CoverAggregateLimit / 1000)}" : "";
        return $"Cover (EN 1992-1-1 4.4.1): {dur}; cmin,b {Mm(r.MinBond)} (the greater of the {Mm(b.Bar)} bar less its {Mm(b.Stirrup)} stirrup and the stirrup's own diameter{aggregate}); cmin {Mm(r.Min)}; " +
            $"Δcdev {Mm(r.Deviation)}; cnom {Mm(r.Nominal)}, taken as {Mm(r.Specified)} to the stirrups (the project's cover setting is not used). Fire resistance is not read.";
    }
}

/// <summary>cnom and its parts (m); NaN where cmin,dur could not be found, with <see cref="Why"/> saying so.</summary>
/// <param name="MinBond">cmin,b.</param>
/// <param name="MinDurability">cmin,dur.</param>
/// <param name="Min">cmin, the greatest of the two and the profile's floor.</param>
/// <param name="Deviation">Δcdev.</param>
/// <param name="Nominal">cnom = cmin + Δcdev.</param>
/// <param name="Specified">cnom to the next 5 mm up, which the drawings give and the checks take.</param>
/// <param name="StructuralClass">The structural class of Table 4.3N that cmin,dur was read at, null when it was given.</param>
/// <param name="Why">Why there is no cnom, or null.</param>
public sealed record CoverResult(double MinBond, double MinDurability, double Min, double Deviation, double Nominal, double Specified, int? StructuralClass, string? Why);

/// <summary>What a project asks of the cover design: see <see cref="CoverDesign.Basis"/>.</summary>
public sealed record CoverBasis(string Exposure, double WorkingLife, bool SpecialQuality, string Control, double Aggregate, double? Durability, double Bar, double Stirrup, ConcreteNdp Ndp);
