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
/// <param name="SigmaCpK1">k1 of 6.2.2(1) eq. 6.2a/b, the axial stress's coefficient in VRd,c (0.15 recommended).</param>
/// <param name="AlphaCt">αct of 3.1.6(2)P, the concrete's design tensile strength's coefficient (1.0 recommended).</param>
/// <param name="FlangeShearK">
/// k of 6.2.4(6): up to k fctd the web–flange junction needs no transverse reinforcement above flexure's (0.4 recommended).
/// </param>
/// <param name="CotThetaFCompression">The largest cot θf of a compression flange, 6.2.4(4) (2.0 recommended).</param>
/// <param name="CotThetaFTension">The largest cot θf of a tension flange, 6.2.4(4) (1.25 recommended).</param>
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
    double SigmaCpK1 = 0.15, double AlphaCt = 1.0,
    double FlangeShearK = 0.4, double CotThetaFCompression = 2.0, double CotThetaFTension = 1.25)
{
    /// <summary>The project's <c>analysisDesign</c> key that names its profile.</summary>
    public const string Key = "concreteNdp";
    public const string RecommendedName = "recommended";

    /// <summary>The profiles a project may name, the recommended one first; a rule pack, a national annex or a test adds its own.</summary>
    public static readonly ConcurrentDictionary<string, ConcreteNdp> Profiles = new(StringComparer.Ordinal);

    /// <summary>The recommended values: EN 1992-1-1's, which the checks have always had.</summary>
    public static readonly ConcreteNdp RecommendedProfile = Register(new ConcreteNdp(RecommendedName, "EN 1992-1-1, recommended values"));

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
}
