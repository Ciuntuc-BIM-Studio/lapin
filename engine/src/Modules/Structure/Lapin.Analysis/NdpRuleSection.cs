using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis;

/// <summary>
/// A project's own EN 1992-1-1 NDP profiles (docs/plan-fem.md §12.13): the values a national annex, a client or an office sets,
/// kept in the project's rule pack as data the way the loads and the climate are (decision 869) — `{"profiles": [{"name",
/// "label", "values": {…}}]}` — so a project can name a profile Lapin does not ship (`analysisDesign`'s `concreteNdp`, and the
/// profiles the concrete checks take). A value left out is the recommended profile's, so a profile is the recommended one with
/// its own differences; `recommended` itself cannot be redefined, and a project without such a profile opens unchanged. Every
/// value is the pack writer's, indicative: the norms are the user's to check.
/// </summary>
public sealed class NdpRuleSection : IRuleSection
{
    public const string SectionKey = "concreteNdps";
    public string Key => SectionKey;
    public string Label => "Concrete NDPs";

    public static readonly NdpRuleSection Instance = new();

    const int MaxProfiles = 20;
    const int MaxName = 40;
    const int MaxLabel = 80;
    const int MaxNorm = 40;

    /// <summary>Each value a profile may set (the record's own name), its bounds, and what it is.</summary>
    sealed record Spec(string Key, double Min, double Max, string What);

    static readonly Spec[] Values =
    [
        new("crdc", 0.05, 0.5, "CRd,c's coefficient"),
        new("vmin", 0.0, 0.2, "vmin's coefficient"),
        new("punchingVRdMax", 0.2, 0.8, "the ν fcd coefficient at u0 (6.4.5(3))"),
        new("cotThetaMin", 0.5, 2.5, "the least cot θ"),
        new("cotThetaMax", 1.0, 4.0, "the largest cot θ"),
        new("nu1Factor", 0.3, 1.0, "ν1's coefficient"),
        new("nu1Fck", 100, 500, "the fck ν1 falls from"),
        new("rhoWMin", 0.0, 0.3, "ρw,min's coefficient"),
        new("asMinRatio", 0.0, 1.0, "As,min's 0.26"),
        new("asMinFloor", 0.0, 0.01, "As,min's floor"),
        new("xuMax", 0.2, 0.8, "the ductility limit xu/d"),
        new("kSimple", 0.2, 3.0, "Table 7.4N's K of a simple span"),
        new("kEnd", 0.2, 3.0, "Table 7.4N's K of an end span"),
        new("kInterior", 0.2, 3.0, "Table 7.4N's K of an interior span"),
        new("kCantilever", 0.2, 3.0, "Table 7.4N's K of a cantilever"),
        new("kFlat", 0.2, 3.0, "Table 7.4N's K of a flat slab"),
        new("gammaC", 1.0, 2.0, "γc"),
        new("gammaS", 1.0, 1.5, "γs"),
        new("alphaCc", 0.5, 1.0, "αcc"),
        new("leverArmMax", 0.5, 1.0, "the lever arm's cap z/d"),
        new("punchK", 0.5, 3.0, "k of 6.4.5(4), the kd within uout"),
        new("ftieInt", 0.0, 200, "the internal tie's force, kN/m"),
        new("wmaxX0", 0.05, 1.0, "Table 7.1N's wmax for X0, mm"),
        new("wmaxXc1", 0.05, 1.0, "Table 7.1N's wmax for XC1, mm"),
        new("wmaxXc2", 0.05, 1.0, "Table 7.1N's wmax for XC2, mm"),
        new("wmaxXc3", 0.05, 1.0, "Table 7.1N's wmax for XC3, mm"),
        new("wmaxXc4", 0.05, 1.0, "Table 7.1N's wmax for XC4, mm"),
        new("wmaxXd1", 0.05, 1.0, "Table 7.1N's wmax for XD1, mm"),
        new("wmaxXd2", 0.05, 1.0, "Table 7.1N's wmax for XD2, mm"),
        new("wmaxXd3", 0.05, 1.0, "Table 7.1N's wmax for XD3, mm"),
        new("wmaxXs1", 0.05, 1.0, "Table 7.1N's wmax for XS1, mm"),
        new("wmaxXs2", 0.05, 1.0, "Table 7.1N's wmax for XS2, mm"),
        new("wmaxXs3", 0.05, 1.0, "Table 7.1N's wmax for XS3, mm"),
        new("wmaxXa1", 0.05, 1.0, "wmax for XA1, mm"),
        new("wmaxXa2", 0.05, 1.0, "wmax for XA2, mm"),
        new("wmaxXa3", 0.05, 1.0, "wmax for XA3, mm"),
        new("k1", 0.4, 1.6, "7.3.4's bond factor k1"),
        new("k2", 0.2, 1.0, "7.3.4's strain distribution coefficient k2"),
        new("k3", 1.0, 5.0, "7.3.4's k3"),
        new("k4", 0.2, 0.6, "7.3.4's k4"),
        new("kt", 0.2, 0.8, "7.3.4's load-duration factor kt"),
        new("deflectionLimit", 100, 1000, "7.4.1(4)'s span/deflection limit"),
        new("betaLong", 0.1, 1.0, "7.4.3(3)'s β for sustained loads"),
        new("creep", 0.0, 10.0, "the creep coefficient φ(∞,t0) of 7.4.3(5) and of a column's Kφ (5.8.4)"),
        new("sigmaCpK1", 0.0, 0.5, "k1 of 6.2.2(1), σcp's coefficient in VRd,c"),
        new("alphaCt", 0.5, 1.5, "αct of 3.1.6(2)P, fctd's coefficient"),
        new("flangeShearK", 0.0, 1.0, "k of 6.2.4(6), the web–flange junction's k fctd"),
        new("cotThetaFCompression", 1.0, 2.5, "the largest cot θf of a compression flange (6.2.4(4))"),
        new("cotThetaFTension", 1.0, 2.0, "the largest cot θf of a tension flange (6.2.4(4))"),
        new("footingBarMin", 4, 40, "the least bar diameter in a footing, mm (9.8.2.1(1))"),
        new("columnFycdMax", 200, 600, "the most fyd a column's least steel counts, MPa (9.5.2(2))"),
        new("wallHorizontalRatioB400", 0.0, 0.02, "a wall's least horizontal steel over Ac, both faces, with fyk under 500 MPa"),
        new("wallHorizontalRatioB500", 0.0, 0.02, "a wall's least horizontal steel over Ac, both faces, with fyk of 500 MPa or more"),
        new("wallHorizontalThicknessMax", 0.1, 2.0, "the most thickness a wall's horizontal steel share counts, m"),
        new("wallHorizontalRatioReduced", 0.0, 0.02, "a wall's least horizontal steel over Ac in its upper part, both faces (9.21)"),
        new("ribSpacingMax", 0.3, 3.0, "the ribs' greatest axis-to-axis spacing for a ribbed slab to be taken as a slab (5.3.1(6)), m"),
        new("ribDepthRatio", 1.0, 8.0, "the ribs' greatest depth below the flange over their width (5.3.1(6))"),
        new("ribFlangeFraction", 0.02, 0.3, "the flange's least thickness over the clear distance between ribs (5.3.1(6))"),
        new("ribFlangeMin", 0.02, 0.15, "the flange's least thickness (5.3.1(6)), m"),
        new("ribFlangeMinBlocks", 0.02, 0.15, "the flange's least thickness with permanent blocks between the ribs (5.3.1(6)), m"),
        new("ribTransverseRatio", 2.0, 30.0, "the cross ribs' greatest clear spacing over the overall depth (5.3.1(6))"),
        new("ribWideFlangeRatio", 1.0, 10.0, "the flange breadth over the rib's or web's width above which 7.4.2(2)'s factor applies"),
        new("ribWideFlangeFactor", 0.5, 1.0, "7.4.2(2)'s factor on the span/depth limit of a ribbed slab or a flanged beam"),
        new("coverMin", 0, 50, "the floor of cmin (4.4.1.2(2)), mm"),
        new("coverDeviation", 0, 30, "the allowance for deviation Δcdev (4.4.1.3(1)P), mm"),
        new("coverDeviationInSitu", 0, 30, "Δcdev of in situ concrete under a quality system that measures the cover (4.4.1.3(3)), mm"),
        new("coverDeviationPrecast", 0, 30, "Δcdev of members measured accurately and rejected out of tolerance (4.4.1.3(4)), mm"),
        new("coverAggregateLimit", 8, 100, "the aggregate size over which cmin,b is increased (4.4.1.2(3)), mm"),
        new("coverAggregateExtra", 0, 20, "the increase of cmin,b over that aggregate size (4.4.1.2(3)), mm"),
        new("coverStructuralClasses", 0, 1, "1: cmin,dur by Table 4.3N and 4.4N; 0: the annex's own table, so the project gives cmin,dur"),
        new("steelStressFactorMax", 1.0, 5.0, "the ceiling on 7.4.2(2)'s factor 310/σs (1.5 in the UK annex); none where it is not given"),
        new("steelStressExponent", 0.1, 1.0, "the exponent 7.4.2(2)'s factor 310/σs is raised to (1 in EN 1992-1-1, 0.5 in the guide of Spain)"),
        new("swayK1", 0.1, 0.62, "k1 of 5.8.3.3(1), eq. (5.18): global second-order effects, the bracing cracked"),
        new("swayK2", 0.1, 1.2, "k2 of 5.8.3.3(2): the bracing verified uncracked"),
        new("gammaCE", 1.0, 2.0, "γcE of 5.8.6(3), Ecm's factor for the design stiffness"),
        new("nuPrimeFck", 100, 500, "the fck ν' falls from (6.5.2(2))"),
        new("nodeK1", 0.5, 1.2, "k1 of 6.5.4(4), a node with no tie"),
        new("nodeK2", 0.4, 1.2, "k2 of 6.5.4(4), ties in one direction"),
        new("nodeK3", 0.4, 1.2, "k3 of 6.5.4(4), ties in more than one direction"),
        new("nodeK4", 1.0, 4.0, "k4 of 6.5.4(6), a node in triaxial compression"),
        new("fireLoadFactor", 0.3, 1.0, "ηfi of EN 1992-1-2 2.4.2(3), the fire situation's share of the design load"),
        new("fireEccentricityMax", 0.15, 0.4, "e_max of EN 1992-1-2 5.3.2(2), Method A's largest eccentricity over h"),
    ];

    public JsonObject Default => new() { ["profiles"] = new JsonArray() };

    /// <summary>
    /// A pack's NDP profiles, checked and completed: at most <see cref="MaxProfiles"/>, each with a name (1 to 40 characters,
    /// once, not <see cref="ConcreteNdp.RecommendedName"/>, which stays Lapin's own), an optional label (80) and values within
    /// their bounds; a value it does not give is the recommended profile's. A wrong one is refused with why.
    /// </summary>
    public JsonObject Check(JsonNode? section)
    {
        if (section is null) return Default;
        if (section is not JsonObject o) throw new CommandException("The concrete NDP profiles are an object: {profiles}.");
        if (o["profiles"] is null) return Default;
        if (o["profiles"] is not JsonArray given) throw new CommandException("The concrete NDP profiles are a list: [{name, label, values}].");
        if (given.Count > MaxProfiles) throw new CommandException($"A pack lists at most {MaxProfiles} NDP profiles.");
        var profiles = new JsonArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in given)
        {
            if (n is not JsonObject r) throw new CommandException("A concrete NDP profile is {name, label, values}.");
            var name = r["name"] is JsonValue nv && nv.TryGetValue<string>(out var nm) && nm.Trim() is { Length: > 0 and <= MaxName } nt
                ? nt : throw new CommandException($"A profile's name is 1 to {MaxName} characters.");
            if (string.Equals(name, ConcreteNdp.RecommendedName, StringComparison.OrdinalIgnoreCase))
                throw new CommandException($"„{ConcreteNdp.RecommendedName}” is Lapin's own profile and stays as it is: give the profile another name.");
            if (!seen.Add(name)) throw new CommandException($"The profile „{name}” is listed twice.");
            var label = Text(r["label"], MaxLabel, $"{name}'s label");
            var norm = Text(r["norm"], MaxNorm, $"{name}'s norm");
            var values = new JsonObject();
            if (r["values"] is not null)
            {
                if (r["values"] is not JsonObject v) throw new CommandException($"{name}: its values are an object.");
                foreach (var (key, node) in v)
                {
                    var spec = System.Array.Find(Values, s => s.Key == key)
                        ?? throw new CommandException($"{name}: Lapin has no NDP „{key}”: {string.Join(", ", Values.Select(s => s.Key))}.");
                    if (node is null) { values[key] = null; continue; }
                    values[key] = RulePacks.Num(v, new JsonObject(), key, spec.Min, spec.Max, $"{name}: {spec.What}");
                }
            }
            // cot θ's bounds are each right but the pair can be wrong (2.0 as the least and 1.5 as the largest): no strut angle is
            // left to take, so the pair is refused here rather than silently read as the largest.
            if (Json.Number(values["cotThetaMin"]) is { } min && Json.Number(values["cotThetaMax"]) is { } max && min > max)
                throw new CommandException($"{name}: the least cot θ ({min}) is above the largest ({max}).");
            var item = new JsonObject { ["name"] = name, ["values"] = values };
            if (label != null) item["label"] = label;
            if (norm != null) item["norm"] = norm;
            profiles.Add((JsonNode)item);
        }
        return new JsonObject { ["profiles"] = profiles };
    }

    static string? Text(JsonNode? n, int max, string what)
    {
        if (n is null) return null;
        if (n is not JsonValue v || !v.TryGetValue<string>(out var t)) throw new CommandException($"{what} is a text.");
        return t.Trim() is { Length: > 0 } tt ? tt.Length <= max ? tt : throw new CommandException($"{what} is at most {max} characters.") : null;
    }

    static readonly ConditionalWeakTable<JsonObject, IReadOnlyList<ConcreteNdp>> Cache = new();

    /// <summary>
    /// The NDP profiles of the project's pack (none for Lapin's, or for a section that does not read). A section a command wrote is
    /// checked before it is stored, but one a project file carries can be wrong: it then reads as no profile of its own, because a
    /// wrong row of a rule pack must not fail the checks a project is reading them for (<see cref="DesignRun"/> says which name it
    /// could not take).
    /// </summary>
    public static IReadOnlyList<ConcreteNdp> Profiles(IModelView m)
    {
        if (RulePacks.RawSection(m, SectionKey) is not { } raw) return [];
        return Cache.GetValue(raw, r => Stored(r));
    }

    static IReadOnlyList<ConcreteNdp> Stored(JsonObject raw)
    {
        try { return Read(Instance.Check(raw)); }
        catch (CommandException) { return []; }
    }

    static IReadOnlyList<ConcreteNdp> Read(JsonObject section) =>
        section["profiles"]!.AsArray().Select(n => Profile((string)n!["name"]!, (string?)n["label"], (string?)n["norm"], (JsonObject?)n["values"])).ToList();

    /// <summary>The profile a pack lists: the recommended one with the values it gives.</summary>
    static ConcreteNdp Profile(string name, string? label, string? norm, JsonObject? values)
    {
        var p = new ConcreteNdp(name, label ?? name) { Norm = norm ?? ConcreteDesign.Norm };
        if (values is null) return p;
        static double? D(JsonObject v, string key) => Json.Number(v[key]);
        if (D(values, "crdc") is { } crdc) p = p with { Crdc = crdc };
        if (D(values, "vmin") is { } vmin) p = p with { Vmin = vmin };
        if (D(values, "punchingVRdMax") is { } vmax) p = p with { VRdMaxFactor = vmax };
        if (D(values, "cotThetaMin") is { } tmin) p = p with { CotThetaMin = tmin };
        if (D(values, "cotThetaMax") is { } tmax) p = p with { CotThetaMax = tmax };
        if (D(values, "nu1Factor") is { } nu1) p = p with { Nu1Factor = nu1 };
        if (D(values, "nu1Fck") is { } nu1Fck) p = p with { Nu1Fck = nu1Fck };
        if (D(values, "rhoWMin") is { } rho) p = p with { RhoWMin = rho };
        if (D(values, "asMinRatio") is { } ratio) p = p with { AsMinRatio = ratio };
        if (D(values, "asMinFloor") is { } floor) p = p with { AsMinFloor = floor };
        if (D(values, "xuMax") is { } xu) p = p with { XuMax = xu };
        if (D(values, "kSimple") is { } ks) p = p with { KSimple = ks };
        if (D(values, "kEnd") is { } ke) p = p with { KEnd = ke };
        if (D(values, "kInterior") is { } ki) p = p with { KInterior = ki };
        if (D(values, "kCantilever") is { } kc) p = p with { KCantilever = kc };
        if (D(values, "kFlat") is { } kf) p = p with { KFlat = kf };
        if (D(values, "gammaC") is { } gc) p = p with { GammaC = gc };
        if (D(values, "gammaS") is { } gs) p = p with { GammaS = gs };
        if (D(values, "alphaCc") is { } acc) p = p with { AlphaCc = acc };
        if (values.ContainsKey("leverArmMax")) p = p with { LeverArmMax = D(values, "leverArmMax") };
        if (D(values, "punchK") is { } pk) p = p with { PunchK = pk };
        if (D(values, "ftieInt") is { } ft) p = p with { FtieInt = ft };
        if (D(values, "wmaxX0") is { } w0) p = p with { WmaxX0 = w0 };
        if (D(values, "wmaxXc1") is { } wxc1) p = p with { WmaxXc1 = wxc1 };
        if (D(values, "wmaxXc2") is { } wxc2) p = p with { WmaxXc2 = wxc2 };
        if (D(values, "wmaxXc3") is { } wxc3) p = p with { WmaxXc3 = wxc3 };
        if (D(values, "wmaxXc4") is { } wxc4) p = p with { WmaxXc4 = wxc4 };
        if (D(values, "wmaxXd1") is { } wxd1) p = p with { WmaxXd1 = wxd1 };
        if (D(values, "wmaxXd2") is { } wxd2) p = p with { WmaxXd2 = wxd2 };
        if (D(values, "wmaxXd3") is { } wxd3) p = p with { WmaxXd3 = wxd3 };
        if (D(values, "wmaxXs1") is { } wxs1) p = p with { WmaxXs1 = wxs1 };
        if (D(values, "wmaxXs2") is { } wxs2) p = p with { WmaxXs2 = wxs2 };
        if (D(values, "wmaxXs3") is { } wxs3) p = p with { WmaxXs3 = wxs3 };
        if (D(values, "wmaxXa1") is { } wxa1) p = p with { WmaxXa1 = wxa1 };
        if (D(values, "wmaxXa2") is { } wxa2) p = p with { WmaxXa2 = wxa2 };
        if (D(values, "wmaxXa3") is { } wxa3) p = p with { WmaxXa3 = wxa3 };
        if (D(values, "k1") is { } k1) p = p with { K1 = k1 };
        if (D(values, "k2") is { } k2) p = p with { K2 = k2 };
        if (D(values, "k3") is { } k3) p = p with { K3 = k3 };
        if (D(values, "k4") is { } k4) p = p with { K4 = k4 };
        if (D(values, "kt") is { } kt) p = p with { Kt = kt };
        if (D(values, "deflectionLimit") is { } dl) p = p with { DeflectionLimit = dl };
        if (D(values, "betaLong") is { } bl) p = p with { BetaLong = bl };
        if (D(values, "creep") is { } cr) p = p with { Creep = cr };
        if (D(values, "sigmaCpK1") is { } sk1) p = p with { SigmaCpK1 = sk1 };
        if (D(values, "alphaCt") is { } act) p = p with { AlphaCt = act };
        if (D(values, "flangeShearK") is { } fk) p = p with { FlangeShearK = fk };
        if (D(values, "cotThetaFCompression") is { } tfc) p = p with { CotThetaFCompression = tfc };
        if (D(values, "cotThetaFTension") is { } tft) p = p with { CotThetaFTension = tft };
        if (D(values, "footingBarMin") is { } fbm) p = p with { FootingBarMin = fbm };
        if (D(values, "columnFycdMax") is { } cfm) p = p with { ColumnFycdMax = cfm };
        if (D(values, "wallHorizontalRatioB400") is { } wh4) p = p with { WallHorizontalRatioB400 = wh4 };
        if (D(values, "wallHorizontalRatioB500") is { } wh5) p = p with { WallHorizontalRatioB500 = wh5 };
        if (D(values, "wallHorizontalThicknessMax") is { } wht) p = p with { WallHorizontalThicknessMax = wht };
        if (D(values, "wallHorizontalRatioReduced") is { } whr) p = p with { WallHorizontalRatioReduced = whr };
        if (D(values, "ribSpacingMax") is { } rsm) p = p with { RibSpacingMax = rsm };
        if (D(values, "ribDepthRatio") is { } rdr) p = p with { RibDepthRatio = rdr };
        if (D(values, "ribFlangeFraction") is { } rff) p = p with { RibFlangeFraction = rff };
        if (D(values, "ribFlangeMin") is { } rfm) p = p with { RibFlangeMin = rfm };
        if (D(values, "ribFlangeMinBlocks") is { } rfb) p = p with { RibFlangeMinBlocks = rfb };
        if (D(values, "ribTransverseRatio") is { } rtr) p = p with { RibTransverseRatio = rtr };
        if (D(values, "ribWideFlangeRatio") is { } rwr) p = p with { RibWideFlangeRatio = rwr };
        if (D(values, "ribWideFlangeFactor") is { } rwf) p = p with { RibWideFlangeFactor = rwf };
        if (D(values, "coverMin") is { } cmn) p = p with { CoverMin = cmn };
        if (D(values, "coverDeviation") is { } cdv) p = p with { CoverDeviation = cdv };
        if (D(values, "coverDeviationInSitu") is { } cdi) p = p with { CoverDeviationInSitu = cdi };
        if (D(values, "coverDeviationPrecast") is { } cdp) p = p with { CoverDeviationPrecast = cdp };
        if (D(values, "coverAggregateLimit") is { } cal) p = p with { CoverAggregateLimit = cal };
        if (D(values, "coverAggregateExtra") is { } cae) p = p with { CoverAggregateExtra = cae };
        if (D(values, "coverStructuralClasses") is { } csc) p = p with { CoverStructuralClasses = csc };
        if (values.ContainsKey("steelStressFactorMax")) p = p with { SteelStressFactorMax = D(values, "steelStressFactorMax") };
        if (D(values, "steelStressExponent") is { } sse) p = p with { SteelStressExponent = sse };
        if (D(values, "swayK1") is { } sw1) p = p with { SwayK1 = sw1 };
        if (D(values, "swayK2") is { } sw2) p = p with { SwayK2 = sw2 };
        if (D(values, "gammaCE") is { } gce) p = p with { GammaCE = gce };
        if (D(values, "nuPrimeFck") is { } npf) p = p with { NuPrimeFck = npf };
        if (D(values, "nodeK1") is { } nk1) p = p with { NodeK1 = nk1 };
        if (D(values, "nodeK2") is { } nk2) p = p with { NodeK2 = nk2 };
        if (D(values, "nodeK3") is { } nk3) p = p with { NodeK3 = nk3 };
        if (D(values, "nodeK4") is { } nk4) p = p with { NodeK4 = nk4 };
        if (D(values, "fireLoadFactor") is { } flf) p = p with { FireLoadFactor = flf };
        if (D(values, "fireEccentricityMax") is { } fem) p = p with { FireEccentricityMax = fem };
        return p;
    }

    /// <summary>The profile of that name as the pack lists it (null: not one of its own).</summary>
    public static ConcreteNdp? Find(IModelView m, string? name)
    {
        if (name is not { Length: > 0 } n) return null;
        return Profiles(m).FirstOrDefault(p => string.Equals(p.Name, n.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
