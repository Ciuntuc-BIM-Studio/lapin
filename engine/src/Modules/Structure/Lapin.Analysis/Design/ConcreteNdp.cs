using System.Collections.Concurrent;
using Lapin.Model;

namespace Lapin.Analysis.Design;

/// <summary>
/// EN 1992-1-1's nationally determined parameters (NDPs) that the concrete checks use (docs/plan-fem.md §12.3), as a named
/// profile: <see cref="RecommendedProfile"/> (the values the checks have always had), a national annex's or a test's (the code's
/// registry, <see cref="Register"/>), or one a project's rule pack holds as data (§12.13). A
/// project names one in its <c>analysisDesign</c> (<c>concreteNdp</c>, the name only) and a project that names none, or names
/// one that is not registered, takes the recommended one, so a project saved before this opens unchanged. The project's own
/// γc, γs and αcc still win over the profile's (<c>analysis.setDesign</c>).
/// </summary>
/// <param name="Name">The name a project stores (recommended, or a national annex's).</param>
/// <param name="Label">The profile as the notes name it.</param>
/// <param name="Norm">
/// The norm and edition the profile's values are its national annex's of, which the checks cite beside their clause numbers
/// ("UNE EN 1992-1-1 6.4"); the recommended profile's is <see cref="ConcreteDesign.Norm" />, the label the checks have always had.
/// </param>
/// <param name="Crdc">CRd,c's coefficient, 6.2.2(1): CRd,c = Crdc/γc, and 6.4.4(1)'s punching shear takes the same one.</param>
/// <param name="Vmin">vmin's coefficient, 6.2.2(1) eq. 6.3N: vmin = Vmin k^1.5 √fck, and 6.4.4(1)'s punching shear the same.</param>
/// <param name="VRdMaxFactor">
/// ν fcd's coefficient at the loaded area u0, 6.4.5(3) eq. 6.53: 0.4 recommended (the JRC's worked example and the checks' own
/// value), 0.5 where a national annex raises it.
/// </param>
/// <param name="CotThetaMin">The least cot θ of the variable strut, 6.2.3(2).</param>
/// <param name="CotThetaMax">The largest cot θ of the variable strut, 6.2.3(2).</param>
/// <param name="Nu1Factor">ν1's coefficient, 6.2.3(3) eq. 6.6N: ν1 = Nu1Factor (1 − fck/Nu1Fck).</param>
/// <param name="Nu1Fck">The fck ν1 falls from, in MPa, 6.2.3(3) eq. 6.6N.</param>
/// <param name="RhoWMin">ρw,min's coefficient, 9.5N: ρw,min = RhoWMin √fck/fyk.</param>
/// <param name="AsMinRatio">9.1N's 0.26: As,min = max(AsMinRatio fctm/fyk, AsMinFloor) bt d.</param>
/// <param name="AsMinFloor">9.1N's 0.0013.</param>
/// <param name="XuMax">
/// The ductility limit xu/d of a section without redistribution, 5.5(4) with δ = 1: 0.45 recommended.
/// </param>
/// <param name="KSimple">Table 7.4N's K of a simply supported span.</param>
/// <param name="KEnd">Table 7.4N's K of an end span of a continuous beam.</param>
/// <param name="KInterior">Table 7.4N's K of an interior span.</param>
/// <param name="KCantilever">Table 7.4N's K of a cantilever.</param>
/// <param name="KFlat">Table 7.4N's K of a flat slab.</param>
/// <param name="GammaC">γc, 2.4.2.4(1): the concrete's partial factor (the project's own wins).</param>
/// <param name="GammaS">γs, 2.4.2.4(1): the reinforcement's partial factor (the project's own wins).</param>
/// <param name="AlphaCc">αcc, 3.1.6(1): the concrete's long-term coefficient (the project's own wins).</param>
/// <param name="LeverArmMax">
/// An upper bound on the bending lever arm z, as a fraction of d (0.95 for the z ≤ 0.95 d a national annex, a code of practice
/// or an office's rule may keep); null, the default, applies none, so z is the stress block's own (6.1, issue #174).
/// </param>
/// <param name="PunchK">
/// k of 6.4.5(4): the outermost perimeter of punching shear reinforcement is placed kd within uout (1.5 recommended).
/// </param>
/// <param name="FtieInt">
/// The internal tie's design tensile force, 9.10.2.3(3) (20 kN/m recommended), per metre of width at each floor and roof.
/// </param>
/// <param name="WmaxX0">Table 7.1N's wmax for exposure class X0 (mm; reinforced members, quasi-permanent).</param>
/// <param name="WmaxXc1">Table 7.1N's wmax for exposure class XC1 (mm).</param>
/// <param name="WmaxXc2">Table 7.1N's wmax for exposure class XC2 (mm).</param>
/// <param name="WmaxXc3">Table 7.1N's wmax for exposure class XC3 (mm).</param>
/// <param name="WmaxXc4">Table 7.1N's wmax for exposure class XC4 (mm).</param>
/// <param name="WmaxXd1">Table 7.1N's wmax for exposure class XD1 (mm).</param>
/// <param name="WmaxXd2">Table 7.1N's wmax for exposure class XD2 (mm).</param>
/// <param name="WmaxXd3">Table 7.1N's wmax for exposure class XD3 (mm).</param>
/// <param name="WmaxXs1">Table 7.1N's wmax for exposure class XS1 (mm).</param>
/// <param name="WmaxXs2">Table 7.1N's wmax for exposure class XS2 (mm).</param>
/// <param name="WmaxXs3">Table 7.1N's wmax for exposure class XS3 (mm).</param>
/// <param name="WmaxXa1">wmax for the chemical-attack class XA1 (mm; not in EN 1992-1-1's table, 0.3 mm is Lapin's default and is to be verified for the project).</param>
/// <param name="WmaxXa2">wmax for the chemical-attack class XA2 (mm).</param>
/// <param name="WmaxXa3">wmax for the chemical-attack class XA3 (mm).</param>
/// <param name="K1">7.3.4(3)'s bond factor k1: 0.8 for high bond bars, 1.6 for plain bars.</param>
/// <param name="K2">7.3.4(3)'s strain distribution coefficient k2: 0.5 for bending, 1.0 for pure tension.</param>
/// <param name="K3">7.3.4(3)'s recommended k3 = 3.4 in s_r,max = k3 c + k1 k2 k4 φ/ρp,eff.</param>
/// <param name="K4">7.3.4(3)'s recommended k4 = 0.425.</param>
/// <param name="Kt">7.3.4(2)'s load-duration factor kt: 0.6 for short-term, 0.4 for long-term (quasi-permanent) loads.</param>
/// <param name="DeflectionLimit">7.4.1(4)'s total sag limit as the span over this number: 250 recommended (the sag under quasi-permanent loads).</param>
/// <param name="BetaLong">7.4.3(3)'s β for sustained or repeated loads: 0.5 recommended.</param>
/// <param name="Creep">
/// The creep coefficient φ(∞,t0) that 7.4.3(5) eq. 7.20 puts in Ec,eff = Ecm/(1 + φ) and a column's creep factor Kφ takes
/// (5.8.4, 5.8.8.3): 2.0 recommended as an indicative long-term value (not an EN 1992-1-1 NDP; the user's to give from Annex B,
/// which <see cref="ConcreteCreep.Coefficient"/> works, or the guide's Table 3.1.14.a).
/// </param>
/// <param name="SigmaCpK1">k1 of 6.2.2(1) eq. 6.2a/b, the axial stress's coefficient in VRd,c (0.15 recommended).</param>
/// <param name="AlphaCt">αct of 3.1.6(2)P, the concrete's design tensile strength's coefficient (1.0 recommended).</param>
/// <param name="FlangeShearK">
/// k of 6.2.4(6): up to k fctd the web–flange junction needs no transverse reinforcement above flexure's (0.4 recommended).
/// </param>
/// <param name="CotThetaFCompression">The largest cot θf of a compression flange, 6.2.4(4) (2.0 recommended).</param>
/// <param name="CotThetaFTension">The largest cot θf of a tension flange, 6.2.4(4) (1.25 recommended).</param>
/// <param name="FootingBarMin">The least bar diameter in a footing, in mm, 9.8.2.1(1) (8 mm recommended; 12 mm in Spain's <c>es</c> profile).</param>
/// <param name="ColumnFycdMax">
/// The most fyd (MPa) that a column's least longitudinal steel counts, As,min = 0.1 NEd/fyc,d (9.5.2(2)): null, EN 1992-1-1's, counts
/// fyd whole; Spain's <c>es</c> profile takes 400 (the guide's eq. 9.14, and the Código Estructural's 9.5.2(2)).
/// </param>
/// <param name="WallHorizontalRatioB400">
/// A wall's least horizontal steel over Ac, both faces together, with fyk under 500 MPa, in place of 9.6.3(1)'s rule: null, the
/// recommended profile's, keeps that rule; Spain's is 0.004 (the guide's eq. 9.20).
/// </param>
/// <param name="WallHorizontalRatioB500">The same with fyk of 500 MPa or more: Spain's 0.0032.</param>
/// <param name="WallHorizontalThicknessMax">
/// The most thickness (m) Ac counts in those two ratios: Spain's 0.5; null counts the whole wall.
/// </param>
/// <param name="WallHorizontalRatioReduced">
/// The share of Ac a wall's least horizontal steel falls to in its upper part, over max(h/2, 2.5 m) of a wall taller than 2.5 m (9.21,
/// Figure 9.5.2.a): Spain's 0.002; null keeps the share whole at every height.
/// </param>
/// <param name="CrackControlTables">
/// Spain's Tables 7.1.3.a and 7.1.3.b (the largest bar and spacing by σs and wk); null where the profile has none. Code only: a pack's
/// data does not give one. The beams' crack-control row (7.1.3) reads them; the crack-width row computes the width by 7.3.4.
/// </param>
/// <param name="RibSpacingMax">
/// The greatest spacing of the ribs of a ribbed or waffle slab, in metres, that 5.3.1(6) lets the slab be taken as a slab and
/// not as discrete ribs (1.5 recommended, 1500 mm).
/// </param>
/// <param name="RibDepthRatio">5.3.1(6): the rib's depth below the flange is at most this times its width (4 recommended).</param>
/// <param name="RibFlangeFraction">5.3.1(6): the flange is at least this fraction of the clear distance between the ribs (1/10 recommended).</param>
/// <param name="RibFlangeMin">5.3.1(6): the flange is at least this thick, in metres (0.05 recommended, 50 mm).</param>
/// <param name="RibFlangeMinBlocks">The least flange, in metres, where permanent blocks lie between the ribs (0.04 recommended, 40 mm; Guía de aplicación del Código Estructural, 5.3.1).</param>
/// <param name="RibTransverseRatio">5.3.1(6): transverse ribs are at a clear spacing of at most this times the slab's overall depth (10 recommended).</param>
/// <param name="RibWideFlangeRatio">
/// 7.4.2(2): the span/depth limit of a ribbed slab or a flanged beam is reduced where the flange breadth over the rib's or web's
/// breadth is above this (3 recommended). The name is the ribbed slab's, which a pack's data already uses.
/// </param>
/// <param name="RibWideFlangeFactor">7.4.2(2): the factor the limit of such a slab or beam is multiplied by (0.8 recommended).</param>
/// <param name="CoverMin">4.4.1.2(2): the floor of cmin (mm), 10 recommended.</param>
/// <param name="CoverDeviation">4.4.1.3(1)P: the allowance for deviation Δcdev (mm), 10 recommended.</param>
/// <param name="CoverDeviationInSitu">4.4.1.3(3): Δcdev (mm) of concrete cast in situ under a quality system that measures the cover (5 mm, the least the clause allows).</param>
/// <param name="CoverDeviationPrecast">4.4.1.3(4): Δcdev (mm) where an accurate measuring device is used and members out of tolerance are rejected, as in precast work (0 mm, the least the clause allows).</param>
/// <param name="CoverAggregateLimit">4.4.1.2(3): the nominal maximum aggregate size (mm) over which cmin,b is increased (32 recommended).</param>
/// <param name="CoverAggregateExtra">4.4.1.2(3): the increase of cmin,b (mm) over that aggregate size (5 recommended).</param>
/// <param name="CoverStructuralClasses">
/// 1 where cmin,dur is Table 4.4N's by the structural class of Table 4.3N (the recommended values), 0 where the annex reads it from a
/// table of its own that Lapin does not hold (Spain's, by cement type and fck): the project then gives cmin,dur.
/// </param>
/// <param name="SteelStressFactorMax">
/// A ceiling on 7.4.2(2)'s factor 310/σs (eq. 7.17): 1.5 in the UK annex (Table NA.5 note 5); null, EN 1992-1-1's and the
/// Código Estructural's, applies none.
/// </param>
/// <param name="SteelStressExponent">
/// The exponent 310/σs is raised to: 1 in EN 1992-1-1 and the Código Estructural (7.17), ½ in the guide of Spain, which finds the whole
/// factor too bold (its §7.2.2, eq. 7.16: (L/d)* = (L/d) √(310/σs)).
/// </param>
/// <param name="SpanDepthTable">
/// The printed table of L/d values that need no deflection calculation (the guide of Spain's Table 7.2.2.a); null where the profile has none.
/// Code only: a pack's data does not give one.
/// </param>
/// <param name="SwayK1">k1 of 5.8.3.3(1), eq. (5.18): bracing that may be cracked at the ultimate limit state (0.31 recommended).</param>
/// <param name="SwayK2">k2 of 5.8.3.3(2), in k1's place where the bracing is verified uncracked (0.62 recommended).</param>
/// <param name="GammaCE">γcE of 5.8.6(3), the factor Ecm is divided by for the bracing's design stiffness (1.2 recommended).</param>
/// <param name="NuPrimeFck">The fck ν' falls from, in MPa, 6.5.2(2) eq. 6.57N: ν' = 1 − fck/NuPrimeFck (250 recommended).</param>
/// <param name="NodeK1">k1 of 6.5.4(4)(a), a node with no tie anchored in it: σRd,max = k1 ν' fcd (1.0 recommended).</param>
/// <param name="NodeK2">k2 of 6.5.4(4)(b), a node with ties anchored in one direction (0.85 recommended).</param>
/// <param name="NodeK3">k3 of 6.5.4(4)(c), a node with ties anchored in more than one direction (0.75 recommended).</param>
/// <param name="NodeK4">k4 of 6.5.4(6), the most a node in triaxial compression takes: k4 ν' fcd (3.0 recommended).</param>
/// <param name="FireTablesCte">
/// Whether the fire rows read the CTE DB SI tables Lapin holds (Spain's, as the guide to the Código Estructural copies them): true
/// in the <c>es</c> profile. Elsewhere only EN 1992-1-2's tables Lapin has are read (Methods A and B, Table 5.4), and the other
/// rows are not verified. Code only: a pack's data does not give it.
/// </param>
/// <param name="FireLoadFactor">ηfi of EN 1992-1-2 2.4.2(3), the share of the design load a fire's situation takes (0.7 recommended).</param>
/// <param name="FireEccentricityMax">e_max of EN 1992-1-2 5.3.2(2), Method A's largest first-order eccentricity, a fraction of h (0.15 recommended).</param>
/// <param name="FlatSlabShares">
/// The column and middle strips' shares of a flat slab's virtual-frame moments (Annex I, Table I.1), six fractions: column and middle
/// at an interior support, at an exterior support, in a span. Null takes the middle of Table I.1's ranges, 0.70/0.30, 0.70/0.30 and
/// 0.60/0.40 (<see cref="FlatSlabStripShares.TableI1"/>). Code only: a pack's data does not give them.
/// </param>
public sealed record ConcreteNdp(
    string Name, string Label, string Norm = ConcreteDesign.Norm,
    double Crdc = 0.18, double Vmin = 0.035, double VRdMaxFactor = 0.4,
    double CotThetaMin = 1.0, double CotThetaMax = 2.5,
    double Nu1Factor = 0.6, double Nu1Fck = 250,
    double RhoWMin = 0.08, double AsMinRatio = 0.26, double AsMinFloor = 0.0013,
    double XuMax = 0.45,
    double KSimple = 1.0, double KEnd = 1.3, double KInterior = 1.5, double KCantilever = 0.4, double KFlat = 1.2,
    double GammaC = 1.5, double GammaS = 1.15, double AlphaCc = 1.0,
    double? LeverArmMax = null,
    double PunchK = 1.5, double FtieInt = 20,
    double WmaxX0 = 0.4, double WmaxXc1 = 0.4, double WmaxXc2 = 0.3, double WmaxXc3 = 0.3, double WmaxXc4 = 0.3,
    double WmaxXd1 = 0.3, double WmaxXd2 = 0.3, double WmaxXd3 = 0.3, double WmaxXs1 = 0.3, double WmaxXs2 = 0.3, double WmaxXs3 = 0.3,
    double WmaxXa1 = 0.3, double WmaxXa2 = 0.3, double WmaxXa3 = 0.3,
    double K1 = 0.8, double K2 = 0.5, double K3 = 3.4, double K4 = 0.425, double Kt = 0.4,
    double DeflectionLimit = 250, double BetaLong = 0.5, double Creep = 2.0,
    double SigmaCpK1 = 0.15, double AlphaCt = 1.0,
    double FlangeShearK = 0.4, double CotThetaFCompression = 2.0, double CotThetaFTension = 1.25,
    double FootingBarMin = 8,
    double? ColumnFycdMax = null, double? WallHorizontalRatioB400 = null, double? WallHorizontalRatioB500 = null, double? WallHorizontalThicknessMax = null,
    double? WallHorizontalRatioReduced = null,
    CrackControlTables? CrackControlTables = null,
    double RibSpacingMax = 1.5, double RibDepthRatio = 4, double RibFlangeFraction = 0.1, double RibFlangeMin = 0.05, double RibFlangeMinBlocks = 0.04,
    double RibTransverseRatio = 10, double RibWideFlangeRatio = 3, double RibWideFlangeFactor = 0.8,
    double CoverMin = 10, double CoverDeviation = 10, double CoverDeviationInSitu = 5, double CoverDeviationPrecast = 0,
    double CoverAggregateLimit = 32, double CoverAggregateExtra = 5, double CoverStructuralClasses = 1,
    double? SteelStressFactorMax = null, double SteelStressExponent = 1.0, SpanDepthTable? SpanDepthTable = null,
    double SwayK1 = 0.31, double SwayK2 = 0.62, double GammaCE = 1.2,
    double NuPrimeFck = 250, double NodeK1 = 1.0, double NodeK2 = 0.85, double NodeK3 = 0.75, double NodeK4 = 3.0,
    bool FireTablesCte = false, double FireLoadFactor = 0.7, double FireEccentricityMax = 0.15,
    FlatSlabStripShares? FlatSlabShares = null)
{
    /// <summary>The flat slab's strip shares this profile takes: its own, else the middle of Table I.1's ranges.</summary>
    public FlatSlabStripShares StripShares => FlatSlabShares ?? FlatSlabStripShares.TableI1;

    /// <summary>The project's <c>analysisDesign</c> key that names its profile.</summary>
    public const string Key = "concreteNdp";
    public const string RecommendedName = "recommended";

    /// <summary>The profiles a project may name, the recommended one first; a rule pack, a national annex or a test adds its own.</summary>
    public static readonly ConcurrentDictionary<string, ConcreteNdp> Profiles = new(StringComparer.Ordinal);

    /// <summary>The recommended values: EN 1992-1-1's, which the checks have always had.</summary>
    public static readonly ConcreteNdp RecommendedProfile = Register(new ConcreteNdp(RecommendedName, "EN 1992-1-1, recommended values"));

    /// <summary>The national annexes' profiles the code ships (<see cref="ConcreteNdpAnnexes"/>), registered after the recommended one.</summary>
    public static readonly IReadOnlyList<ConcreteNdp> Annexes = ConcreteNdpAnnexes.Create().Select(Register).ToList();

    /// <summary>The profiles the code registers, the recommended one first (a project's pack adds its own: <see cref="NamesFor"/>).</summary>
    public static string[] Names => Profiles.Keys.OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    /// <summary>The profile of a name (the recommended one for none, or one not registered: a project of before this opens unchanged).</summary>
    public static ConcreteNdp Of(string? name) => name is { } n && Profiles.TryGetValue(n, out var p) ? p : RecommendedProfile;

    /// <summary>
    /// The profile a project names, its pack's first (a national annex, a client or an office's values as data, §12.13), then
    /// the code's registry, else the recommended one.
    /// </summary>
    public static ConcreteNdp Of(IModelView m, string? name) => NdpRuleSection.Find(m, name) ?? Of(name);

    /// <summary>The profiles a project may name: the recommended one first, then its pack's, then the code's (a name once).</summary>
    public static string[] NamesFor(IModelView m) =>
        Names.Concat(NdpRuleSection.Profiles(m).Select(p => p.Name)).Distinct(StringComparer.Ordinal)
            .OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    /// <summary>Registers a profile (a national annex's, a rule pack's or a test's), which projects may then name.</summary>
    public static ConcreteNdp Register(ConcreteNdp profile)
    {
        Profiles[profile.Name] = profile;
        return profile;
    }

    /// <summary>Table 7.4N's K of a span system (its key, <see cref="DesignSettings.Systems"/>).</summary>
    public double KOf(string system) => system switch
    {
        "cantilever" => KCantilever, "end" => KEnd, "interior" => KInterior, "flat" => KFlat, _ => KSimple,
    };

    /// <summary>Table 7.1N's wmax (mm) for an exposure class (X0, XC1…XA3, case-insensitive); an unknown class takes <see cref="DesignSettings.DefaultExposure"/>'s.</summary>
    public double WmaxOf(string? exposureClass) => (exposureClass ?? "").Trim().ToUpperInvariant() switch
    {
        "X0" => WmaxX0,
        "XC1" => WmaxXc1,
        "XC2" => WmaxXc2,
        "XC3" => WmaxXc3,
        "XC4" => WmaxXc4,
        "XD1" => WmaxXd1,
        "XD2" => WmaxXd2,
        "XD3" => WmaxXd3,
        "XS1" => WmaxXs1,
        "XS2" => WmaxXs2,
        "XS3" => WmaxXs3,
        "XA1" => WmaxXa1,
        "XA2" => WmaxXa2,
        "XA3" => WmaxXa3,
        _ => WmaxOf(DesignSettings.DefaultExposure),
    };
}

/// <summary>
/// The column and middle strips' shares of a flat slab's virtual-frame moment (EN 1992-1-1 Annex I, Table I.1), as fractions: at an
/// interior support, at an exterior support and in a span.
/// </summary>
public sealed record FlatSlabStripShares(double ColumnInterior, double MiddleInterior, double ColumnExterior, double MiddleExterior, double ColumnSpan, double MiddleSpan)
{
    /// <summary>The middle of Table I.1's ranges for the column strip (60-80 % of a support moment, 50-70 % of a span's), the middle strip the rest.</summary>
    public static readonly FlatSlabStripShares TableI1 = new(0.70, 0.30, 0.70, 0.30, 0.60, 0.40);
}
