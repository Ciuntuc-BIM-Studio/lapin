using System.Collections.Concurrent;
using Lapin.Model;

namespace Lapin.Analysis.Design;

/// <summary>
/// EN 1993-1-1's nationally determined parameters the steel member checks take (docs/plan-fem.md §12.13, decision 1410), as a
/// named profile the way <see cref="ConcreteNdp"/> is: <see cref="RecommendedProfile"/> (EN 1993-1-1's recommended values, the
/// numbers the checks have always had), one the code registers, or one a project's rule pack holds as data (<c>steelNdps</c>).
/// A project names one in its <c>analysisDesign</c> (<c>steelNdp</c>); a project that names none takes the recommended one, so
/// it opens unchanged. The project's own γM0, γM1, γM2 and interaction method still win over the profile's.
/// </summary>
/// <param name="GammaM0">γM0, 6.1(1): resistance of cross-sections.</param>
/// <param name="GammaM1">γM1, 6.1(1): resistance of members to instability.</param>
/// <param name="GammaM2">γM2, 6.1(1): net sections in tension (kept for the connections).</param>
/// <param name="LambdaLt0">λ̄LT,0 of 6.3.2.3(1), rolled and equivalent welded sections: 0.4 recommended (at most 0.4).</param>
/// <param name="BetaLt">β of 6.3.2.3(1): 0.75 recommended (at least 0.75).</param>
/// <param name="LtbModification">Whether χLT is modified by f for the moment's shape, 6.3.2.3(2) (kc of Table 6.6).</param>
/// <param name="Interaction">The interaction factors of 6.3.3, "A" (Annex A) or "B" (Annex B); null: Annex A, Lapin's default.</param>
public sealed record SteelNdp(
    string Name, string Label,
    double GammaM0 = 1.0, double GammaM1 = 1.0, double GammaM2 = 1.25,
    double LambdaLt0 = 0.4, double BetaLt = 0.75, bool LtbModification = true,
    string? Interaction = null)
{
    /// <summary>The project's <c>analysisDesign</c> key that names its profile.</summary>
    public const string Key = "steelNdp";
    public const string RecommendedName = "recommended";

    public static readonly ConcurrentDictionary<string, SteelNdp> Profiles = new(StringComparer.Ordinal);
    public static readonly SteelNdp RecommendedProfile = Register(new SteelNdp(RecommendedName, "EN 1993-1-1, recommended values"));

    /// <summary>The profiles the code registers, the recommended one first.</summary>
    public static string[] Names => Profiles.Keys.OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    public static SteelNdp Of(string? name) => name is { } n && Profiles.TryGetValue(n, out var p) ? p : RecommendedProfile;

    /// <summary>The profile a project names: its pack's first, then the code's, else the recommended one.</summary>
    public static SteelNdp Of(IModelView m, string? name) => SteelNdpRuleSection.Find(m, name) ?? Of(name);

    /// <summary>The names a project may take: the recommended one first, then its pack's, then the code's.</summary>
    public static string[] NamesFor(IModelView m) =>
        Names.Concat(SteelNdpRuleSection.Profiles(m).Select(p => p.Name)).Distinct(StringComparer.Ordinal)
            .OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    public static SteelNdp Register(SteelNdp profile)
    {
        Profiles[profile.Name] = profile;
        return profile;
    }
}

/// <summary>
/// EN 1995-1-1's nationally determined parameters (and the office values next to them) the timber member checks take
/// (docs/plan-fem.md §12.13, decision 1410), as a named profile the way <see cref="ConcreteNdp"/> is. A project names one in its
/// <c>analysisDesign</c> (<c>timberNdp</c>); none, the recommended one, so a project opens unchanged. The project's own
/// deflection limits and snow duration still win over the profile's, and an element's limits over the project's.
/// </summary>
/// <param name="GammaMSolid">γM of solid timber, Table 2.3: 1.3 recommended.</param>
/// <param name="GammaMGlulam">γM of glued laminated timber, Table 2.3: 1.25 recommended.</param>
/// <param name="Kcr">kcr of 6.1.7(2), the cracks' effect on shear: 0.67 for solid timber and glulam.</param>
/// <param name="InstLimit">The instantaneous deflection limit as the span over it, Table 7.2's range (L/300 to L/500): 300.</param>
/// <param name="FinLimit">The final deflection limit as the span over it, Table 7.2's range (L/250 to L/350): 250.</param>
/// <param name="SnowDuration">Snow's load duration class, Table 2.2 ("short" or "medium"); null: short, Lapin's default.</param>
public sealed record TimberNdp(
    string Name, string Label,
    double GammaMSolid = 1.3, double GammaMGlulam = 1.25, double Kcr = 0.67,
    double InstLimit = 300, double FinLimit = 250, string? SnowDuration = null)
{
    public const string Key = "timberNdp";
    public const string RecommendedName = "recommended";

    public static readonly ConcurrentDictionary<string, TimberNdp> Profiles = new(StringComparer.Ordinal);
    public static readonly TimberNdp RecommendedProfile = Register(new TimberNdp(RecommendedName, "EN 1995-1-1, recommended values"));

    public static string[] Names => Profiles.Keys.OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    public static TimberNdp Of(string? name) => name is { } n && Profiles.TryGetValue(n, out var p) ? p : RecommendedProfile;

    public static TimberNdp Of(IModelView m, string? name) => TimberNdpRuleSection.Find(m, name) ?? Of(name);

    public static string[] NamesFor(IModelView m) =>
        Names.Concat(TimberNdpRuleSection.Profiles(m).Select(p => p.Name)).Distinct(StringComparer.Ordinal)
            .OrderBy(n => n == RecommendedName ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToArray();

    public static TimberNdp Register(TimberNdp profile)
    {
        Profiles[profile.Name] = profile;
        return profile;
    }

    /// <summary>γM of a class (Table 2.3): glulam's or solid timber's.</summary>
    public double GammaM(TimberClass t) => t.Glulam ? GammaMGlulam : GammaMSolid;
}
