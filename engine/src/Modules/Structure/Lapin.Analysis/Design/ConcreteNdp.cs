using System.Collections.Concurrent;

namespace Lapin.Analysis.Design;

/// <summary>
/// EN 1992-1-1's nationally determined parameters (NDPs) that the concrete checks use (docs/plan-fem.md §12.3), as a named
/// profile: <see cref="RecommendedProfile"/> (the values the checks have always had), a national annex's, or a test's. A
/// project names one in its <c>analysisDesign</c> (<c>concreteNdp</c>, the name only) and a project that names none, or names
/// one that is not registered, takes the recommended one, so a project saved before this opens unchanged. The project's own
/// γc, γs and αcc still win over the profile's (<c>analysis.setDesign</c>).
/// </summary>
/// <param name="Name">The name a project stores (recommended, or a national annex's).</param>
/// <param name="Label">The profile as the notes name it.</param>
/// <param name="Crdc">CRd,c's coefficient, 6.2.2(1): CRd,c = Crdc/γc.</param>
/// <param name="K1SigmaCp">6.2.2(1)'s k1, the coefficient of σcp: held here for the axial-force term the checks do not take yet.</param>
/// <param name="Vmin">vmin's coefficient, 6.2.2(1) eq. 6.3N: vmin = Vmin k^1.5 √fck.</param>
/// <param name="CotThetaMin">The least cot θ of the variable strut, 6.2.3(2).</param>
/// <param name="CotThetaMax">The largest cot θ of the variable strut, 6.2.3(2).</param>
/// <param name="Nu1Factor">ν1's coefficient, 6.2.3(3) eq. 6.6N: ν1 = Nu1Factor (1 − fck/Nu1Fck).</param>
/// <param name="Nu1Fck">The fck ν1 falls from, in MPa, 6.2.3(3) eq. 6.6N.</param>
/// <param name="RhoWMin">ρw,min's coefficient, 9.5N: ρw,min = RhoWMin √fck/fyk.</param>
/// <param name="AsMinRatio">9.1N's 0.26: As,min = max(AsMinRatio fctm/fyk, AsMinFloor) bt d.</param>
/// <param name="AsMinFloor">9.1N's 0.0013.</param>
/// <param name="XuMax">
/// The ductility limit xu/d of a section without redistribution, 5.5(4) with δ = 1: the recommended k1 0.44 and k2 1.25
/// (1.25(0.6 + 0.0014/εcu2) at εcu2 = 3.5 ‰) give 0.448, the 0.45 the checks have always used.
/// </param>
/// <param name="RedistributionK1">5.5(4)'s k1 (fck ≤ 50 MPa), for a later redistribution clause.</param>
/// <param name="RedistributionK2">5.5(4)'s k2 evaluated at εcu2 = 3.5 ‰, 1.25(0.6 + 0.0014/0.0035), for a later redistribution clause.</param>
/// <param name="RedistributionK3">5.5(4)'s k3 (fck > 50 MPa), for a later redistribution clause.</param>
/// <param name="RedistributionK4">5.5(4)'s k4 evaluated at εcu2 = 3.5 ‰, for a later redistribution clause.</param>
/// <param name="KSimple">Table 7.4N's K of a simply supported span.</param>
/// <param name="KEnd">Table 7.4N's K of an end span of a continuous beam.</param>
/// <param name="KInterior">Table 7.4N's K of an interior span.</param>
/// <param name="KCantilever">Table 7.4N's K of a cantilever.</param>
/// <param name="KFlat">Table 7.4N's K of a flat slab.</param>
/// <param name="GammaC">γc, 2.4.2.4(1): the concrete's partial factor (the project's own wins).</param>
/// <param name="GammaS">γs, 2.4.2.4(1): the reinforcement's partial factor (the project's own wins).</param>
/// <param name="AlphaCc">αcc, 3.1.6(1): the concrete's long-term coefficient (the project's own wins).</param>
public sealed record ConcreteNdp(
    string Name, string Label,
    double Crdc = 0.18, double K1SigmaCp = 0.15, double Vmin = 0.035,
    double CotThetaMin = 1.0, double CotThetaMax = 2.5,
    double Nu1Factor = 0.6, double Nu1Fck = 250,
    double RhoWMin = 0.08, double AsMinRatio = 0.26, double AsMinFloor = 0.0013,
    double XuMax = 0.45,
    double RedistributionK1 = 0.44, double RedistributionK2 = 1.25, double RedistributionK3 = 0.54, double RedistributionK4 = 1.25,
    double KSimple = 1.0, double KEnd = 1.3, double KInterior = 1.5, double KCantilever = 0.4, double KFlat = 1.2,
    double GammaC = 1.5, double GammaS = 1.15, double AlphaCc = 1.0)
{
    /// <summary>The project's <c>analysisDesign</c> key that names its profile.</summary>
    public const string Key = "concreteNdp";
    public const string RecommendedName = "recommended";

    /// <summary>The profiles a project may name, the recommended one first; a rule pack, a national annex or a test adds its own.</summary>
    public static readonly ConcurrentDictionary<string, ConcreteNdp> Profiles = new(StringComparer.Ordinal);

    /// <summary>The recommended values: EN 1992-1-1's, which the checks have always had.</summary>
    public static readonly ConcreteNdp RecommendedProfile = Register(new ConcreteNdp(RecommendedName, "EN 1992-1-1, recommended values"));

    /// <summary>The profiles a project may name, the recommended one first.</summary>
    public static string[] Names => Profiles.Keys.OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    /// <summary>The profile of a name (the recommended one for none, or one not registered: a project of before this opens unchanged).</summary>
    public static ConcreteNdp Of(string? name) => name is { } n && Profiles.TryGetValue(n, out var p) ? p : RecommendedProfile;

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
