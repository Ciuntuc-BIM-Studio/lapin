using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis.Design;

/// <summary>
/// The design checks' own values (docs/plan-fem.md §12.6): the project's on the IfcProject (<c>analysisDesign</c>: the timber's
/// service class, the concrete NDP profile, the cover, the bars' and stirrups' diameters, fyk, γc, γs, αcc, the steel's γM0,
/// γM1, γM2, the masonry's mortar and γM, its seismic γM, the timber's deflection limits), and an element's on it
/// (<c>analysisDesign</c>: the buckling length factors or lengths about each axis, the laterally unrestrained length, the
/// service class, the span/depth system, the timber's deflection limits, a concrete beam's joint for 6.2.5), set by
/// <c>analysis.setDesign</c> (one undo step; null back to the default).
/// </summary>
public static class DesignSettings
{
    public const string Key = "analysisDesign";

    /// <summary>Each value a key takes: its range, and whether it is the project's, an element's, or both.</summary>
    sealed record Spec(string Name, double Min, double Max, bool Project, bool Element, string What);

    static readonly Spec[] Numbers =
    [
        new("ky", 0.3, 10, false, true, "the buckling length factor about the strong axis"),
        new("kz", 0.3, 10, false, true, "the buckling length factor about the weak axis"),
        new("lcrY", 0.01, 200, false, true, "the buckling length about the strong axis (m)"),
        new("lcrZ", 0.01, 200, false, true, "the buckling length about the weak axis (m)"),
        new("llt", 0, 200, false, true, "the laterally unrestrained length (m; 0: restrained)"),
        new("cb", 1, 3, false, true, "AISC 360-22's lateral-torsional buckling modification factor Cb (F1; none: by F1-1 from the moment diagram)"),
        new("serviceClass", 1, 3, true, true, "the timber's service class (1, 2 or 3)"),
        new("cover", 0.005, 0.1, true, false, "the concrete cover to the stirrups (m)"),
        new("footingCover", 0.02, 0.15, true, false, "the nominal cover of a footing's bottom bars (m)"),
        new("workingLife", 10, 200, true, false, "the design working life (years) that Table 4.3N's structural class reads: 100 or more raises it two classes"),
        new("aggregate", 0.004, 0.1, true, false, "the nominal maximum aggregate size (m); over 32 mm cmin,b is 5 mm more (4.4.1.2(3))"),
        new("coverDurability", 0.005, 0.1, true, false, "cmin,dur (m) as the project gives it, in place of Table 4.4N's (a national annex's own table)"),
        new("fireResistance", 0, 240, true, true, "the fire resistance R a concrete beam, column, slab or wall must hold (minutes; 0: not checked), by the tabulated method"),
        new("bar", 0.006, 0.05, true, false, "the main bars' diameter (m)"),
        new("stirrup", 0.004, 0.02, true, false, "the stirrups' diameter (m)"),
        new("fyk", 200e6, 700e6, true, false, "the reinforcement's characteristic yield strength (Pa)"),
        new("fvk0", 0.01e6, 1e6, true, false, "the masonry's initial shear strength fvk0 (Pa)"),
        new("gammaM", 1, 4, true, false, "the masonry's partial factor γM"),
        new("gammaMSeismic", 1, 4, true, false, "the masonry's γM in the seismic design situation where ag ≤ 0.12 g (CR 6 2.4.2.3.1(2))"),
        new("gammaC", 1, 2, true, false, "the concrete's partial factor γc"),
        new("gammaS", 1, 1.5, true, false, "the reinforcement's partial factor γs"),
        new("alphaCc", 0.8, 1, true, false, "the concrete's long-term coefficient αcc"),
        new("gammaM0", 1, 1.5, true, false, "the steel's partial factor γM0 (cross-sections)"),
        new("gammaM1", 1, 1.5, true, false, "the steel's partial factor γM1 (members' buckling)"),
        new("gammaM2", 1, 1.5, true, false, "the steel's partial factor γM2 (net sections, connections)"),
        new("timberInst", 100, 1000, true, true, "the timber's instantaneous deflection limit, the span over it"),
        new("timberFin", 100, 1000, true, true, "the timber's final deflection limit, the span over it"),
        // A one-way ribbed slab's ribs (EN 1992-1-1 5.3.1(6); docs/plan-fem.md §12.3): a slab's own, never the project's.
        new("ribSpacing", 0.1, 3, false, true, "the ribs' axis-to-axis spacing of a ribbed slab (m)"),
        new("ribWidth", 0.02, 1, false, true, "the ribs' width between their chords (m)"),
        new("ribFlange", 0.02, 0.5, false, true, "the thickness of the flange over the ribs (m)"),
        new("ribAngle", 0, 180, false, true, "the direction the ribs run in the plan, degrees from +x"),
        new("ribSpan", 0.5, 50, false, true, "the ribs' span (m; none: the slab's extent along them)"),
        new("ribTransverse", 0.1, 50, false, true, "the clear spacing of the cross ribs (m; none: not stated)"),
        // The second way of a two-way (waffle) floor, across the first (ribWays "two"); each defaults to the first way's.
        new("ribSpacing2", 0.1, 3, false, true, "the spacing of a waffle slab's second way of ribs, across the first (m; none: the first way's)"),
        new("ribWidth2", 0.02, 1, false, true, "the width of a waffle slab's second way of ribs between their chords (m; none: the first way's)"),
        new("ribSpan2", 0.5, 50, false, true, "the span of a waffle slab's second way of ribs (m; none: the slab's extent along them)"),
        new("jointWidth", 0.05, 3, false, true, "the width of a beam's joint between concretes cast at different times (m; none: the web's)"),
    ];
    public static readonly string[] Systems = ["simple", "end", "interior", "cantilever", "flat"];
    /// <summary>
    /// Whether a beam or slab carries partitions liable to be damaged by its deflection, which 7.4.2(2)'s F2 asks for before it
    /// lowers the span/depth limit of a span over 7 m (8.5 m for a flat slab): no by default, the clause's own case being the exception.
    /// </summary>
    public static readonly string[] Partitions = ["no", "yes"];
    public const string PartitionsKey = "partitions";
    /// <summary>Whether permanent blocks lie between a ribbed slab's ribs (the flange may then be 40 mm, 5.3.1(6)): no by default.</summary>
    public static readonly string[] RibBlocks = ["no", "yes"];
    public const string RibBlocksKey = "ribBlocks";
    /// <summary>Whether a ribbed slab's ribs run one way (the default) or both ways, across each other (a waffle slab: a two-way floor).</summary>
    public static readonly string[] RibWays = ["one", "two"];
    public const string RibWaysKey = "ribWays";
    /// <summary>The steel members' interaction factors (6.3.3): EN 1993-1-1 Annex A (method 1, the Romanian annex's, the default) or Annex B (method 2).</summary>
    public static readonly string[] SteelMethods = ["A", "B"];
    /// <summary>The snow's load duration for timber's kmod (EN 1995-1-1 Table 2.2: medium or short term, as the site's climate says; short by default).</summary>
    public static readonly string[] SnowDurations = ["short", "medium"];
    /// <summary>
    /// The buckling lengths of the steel and timber checks (§14.24): "k", the user's k·L (or the ends', or the lengths given: the
    /// default, as before), or "alpha", from the structure's elastic critical load (Lcr = π √(EI/(αcr NEd)), with their bounds).
    /// The project's, and a member's own over it.
    /// </summary>
    public static readonly string[] BucklingLengths = ["k", "alpha"];
    /// <summary>
    /// Whether a concrete column is braced, for 5.8.3.2's effective length (eq. 5.15, else 5.16): "auto" (the default), braced
    /// along a plan direction the model has a wall or a brace along, else unbraced; or said outright. The project's, and a
    /// column's own over it.
    /// </summary>
    public static readonly string[] Bracings = ["auto", "braced", "unbraced"];
    /// <summary>
    /// Where the concrete checks take fyk from (docs/plan-national-packs.md P6): "setting", the project's fyk (500 MPa by default,
    /// as before), or "steel", the fyk of the steel the project's bars take (Reinforcement settings, else the rules' default),
    /// as the rule packs give it (Lapin's own steels: the values Lapin always took).
    /// </summary>
    public static readonly string[] FykFroms = ["setting", "steel"];
    /// <summary>
    /// The exposure classes the crack-width limit wmax is read by (EN 1992-1-1 Table 7.1N, Table 4.1): X0, XC1 to XC4, XD1 to XD3,
    /// XS1 to XS3 and the chemical-attack classes XA1 to XA3 a national code may add.
    /// </summary>
    public static readonly string[] ExposureClasses = ["X0", "XC1", "XC2", "XC3", "XC4", "XD1", "XD2", "XD3", "XS1", "XS2", "XS3", "XA1", "XA2", "XA3"];
    /// <summary>The exposure class a project takes when it names none: XC2, wmax 0.3 mm (Table 7.1N).</summary>
    public const string DefaultExposure = "XC2";

    /// <summary>A project's choice by name, or its default.</summary>
    public static string Choice(JsonObject? project, string key, string[] choices) => (string?)project?[key] is { } v && choices.Contains(v) ? v : choices[0];

    /// <summary>An element's choices (null: the project's).</summary>
    static readonly ChoiceSpec[] ElementChoices =
    [
        new("system", () => Systems, $"The system is one of {string.Join(", ", Systems)}."),
        new(PartitionsKey, () => Partitions, "Partitions liable to be damaged by the deflection are yes or no."),
        new("bucklingLengths", () => BucklingLengths, "The buckling lengths are k (the user's k·L) or alpha (from αcr)."),
        new("bracing", () => Bracings, "Bracing is auto, braced or unbraced."),
        new(RibBlocksKey, () => RibBlocks, "Permanent blocks between the ribs are yes or no."),
        new(RibWaysKey, () => RibWays, "The ribs run one way or two (a waffle slab)."),
        new("jointSurface", () => JointShear.Surfaces, "The joint's surface is verySmooth, smooth, rough or indented."),
    ];

    /// <summary>A choice a project (or an element) may name: its key, its choices (read when asked, the first the default), and what a wrong one must be.</summary>
    sealed record ChoiceSpec(string Key, Func<string[]> Choices, string What);

    /// <summary>The project's choices: a key, its choices (the first the default).</summary>
    static readonly ChoiceSpec[] ProjectChoices =
    [
        new("steelInteraction", () => SteelMethods, "The steel interaction method is A (EN 1993-1-1 Annex A, method 1) or B (Annex B, method 2)."),
        new("snowDuration", () => SnowDurations, "The snow's load duration for timber is short or medium."),
        new("bucklingLengths", () => BucklingLengths, "The buckling lengths are k (the user's k·L) or alpha (from αcr)."),
        new("bracing", () => Bracings, "Bracing is auto, braced or unbraced."),
        new("fykFrom", () => FykFroms, "fyk comes from the setting (the project's fyk) or the steel (the bars' steel, as the rules give it)."),
        new(DesignStandards.ConcreteKey, () => DesignStandards.Concrete, $"The concrete standard is one of {string.Join(", ", DesignStandards.Concrete)}."),
        new(DesignStandards.SteelKey, () => DesignStandards.Steel, $"The steel standard is one of {string.Join(", ", DesignStandards.Steel)}."),
        new(ConcreteNdp.Key, () => ConcreteNdp.Names, $"The concrete NDP profile is one of {string.Join(", ", ConcreteNdp.Names)} (a pack's own are added to these)."),
        new("exposureClass", () => ExposureClasses, $"The exposure class is one of {string.Join(", ", ExposureClasses)}."),
        new(CoverDesign.SourceKey, () => CoverDesign.Sources, "The cover comes from the setting (the project's cover) or the design (EN 1992-1-1 4.4.1)."),
        new(CoverDesign.ControlKey, () => CoverDesign.Controls, "The execution control is normal, inSitu (a quality system that measures the cover) or precast (accurate measurement, members out of tolerance rejected)."),
        new(CoverDesign.QualityKey, () => CoverDesign.Qualities, "The concrete's quality control is normal or special (Table 4.3N)."),
        new(SteelNdp.Key, () => SteelNdp.Names, $"The steel NDP profile is one of {string.Join(", ", SteelNdp.Names)} (a pack's own are added to these)."),
        new(TimberNdp.Key, () => TimberNdp.Names, $"The timber NDP profile is one of {string.Join(", ", TimberNdp.Names)} (a pack's own are added to these)."),
    ];

    /// <summary>The NDP profiles a project may name for a key (the pack's own with the code's), or null for another choice.</summary>
    static string[]? ProfileNames(IModelView m, string key) => key switch
    {
        ConcreteNdp.Key => ConcreteNdp.NamesFor(m),
        SteelNdp.Key => SteelNdp.NamesFor(m),
        TimberNdp.Key => TimberNdp.NamesFor(m),
        _ => null,
    };

    /// <summary>The project's steel NDP profile (decision 1410): the one it names, else the recommended one.</summary>
    public static SteelNdp SteelProfile(IModelView m, JsonObject? project) => SteelNdp.Of(m, Choice(project, SteelNdp.Key, SteelNdp.NamesFor(m)));
    /// <summary>The project's timber NDP profile (decision 1410): the one it names, else the recommended one.</summary>
    public static TimberNdp TimberProfile(IModelView m, JsonObject? project) => TimberNdp.Of(m, Choice(project, TimberNdp.Key, TimberNdp.NamesFor(m)));

    /// <summary>The steel's interaction method: the project's own, else its profile's, else Annex A.</summary>
    public static string SteelMethod(JsonObject? project, SteelNdp ndp) =>
        (string?)project?["steelInteraction"] is { } v && SteelMethods.Contains(v) ? v : ndp.Interaction is { } i && SteelMethods.Contains(i) ? i : SteelMethods[0];

    /// <summary>Snow's duration for timber: the project's own, else its profile's, else short.</summary>
    public static string SnowDuration(JsonObject? project, TimberNdp ndp) =>
        (string?)project?["snowDuration"] is { } v && SnowDurations.Contains(v) ? v : ndp.SnowDuration is { } d && SnowDurations.Contains(d) ? d : SnowDurations[0];

    /// <summary>A column's bracing: its own choice, else the project's.</summary>
    public static string Bracing(JsonObject? project, JsonObject? own) =>
        (string?)own?["bracing"] is { } o && Bracings.Contains(o) ? o : Choice(project, "bracing", Bracings);

    /// <summary>Whether a member's checks take the lengths from αcr (§14.24): its own choice, else the project's.</summary>
    public static bool FromAlpha(JsonObject? project, JsonObject? own) =>
        ((string?)own?["bucklingLengths"] is { } o && BucklingLengths.Contains(o) ? o : Choice(project, "bucklingLengths", BucklingLengths)) == "alpha";

    public static double? Num(JsonObject? o, string key) => o?[key] is JsonNode n && Json.Number(n) is { } v && double.IsFinite(v) ? v : null;

    /// <summary>
    /// The project's fyk (Pa) and, when it comes from the bars' steel, what the notes say: the steel's fyk when the project takes it
    /// from the steel and the rules know it, else the project's own, else <paramref name="fallback"/>.
    /// </summary>
    public static (double Fyk, string? Note) Fyk(IModelView m, JsonObject? project, double fallback)
    {
        var own = Num(project, "fyk");
        if (Choice(project, "fykFrom", FykFroms) != "steel") return (own ?? fallback, null);
        var steel = ReinforcingSteels.ProjectSteel(m);
        if (ReinforcingSteels.FykOf(m, steel) is { } mpa)
            return (mpa * 1e6, $"fyk {mpa:0.#} MPa, the bars' steel {steel}'s (the rules', indicative).");
        return (own ?? fallback, $"fyk from the steel: the rules give {steel} no fyk, so the project's {(own ?? fallback) / 1e6:0.#} MPa is taken (Manage → Rules → Reinforcement).");
    }

    /// <summary>The project's concrete exposure class (Table 7.1N's wmax reads by it), XC2 unless it names another.</summary>
    public static string Exposure(JsonObject? project) =>
        (string?)project?["exposureClass"] is { } v && ExposureClasses.Contains(v) ? v : DefaultExposure;

    public static JsonObject? Project(IModelView m) => Spatial.Project(m)?.Attrs[Key] as JsonObject;
    public static JsonObject? Element(IModelView m, string? id) => id != null ? m.Get(id)?.Attrs[Key] as JsonObject : null;

    /// <summary>{ids?, …}: with ids, the elements' own values; without, the project's. One undo step.</summary>
    public static void Write(ICommandContext ctx, JsonObject a)
    {
        var ids = Args.Ids(a);
        var element = ids.Count > 0;
        var keys = a.Select(x => x.Key).Where(k => k != "ids" && k != "id").ToList();
        if (keys.Count == 0) throw new CommandException("Say a value: " + string.Join(", ", Numbers.Where(s => element ? s.Element : s.Project).Select(s => s.Name).Concat((element ? ElementChoices : ProjectChoices).Select(x => x.Key)).Append(element ? OptimisationSettings.LockKey : OptimisationSettings.Key)) + ".");
        void Apply(JsonObject own)
        {
            foreach (var k in keys)
            {
                // The optimisation bands (docs/plan-fem-optimization.md §3) are the project's; the lock against resizing an element's or a type's.
                if (k == OptimisationSettings.Key)
                {
                    if (element) throw new CommandException("The optimisation bands are the project's: leave out ids.");
                    if (OptimisationSettings.Merge(own[k] as JsonObject, a[k]) is { } merged) own[k] = merged; else own.Remove(k);
                    continue;
                }
                if (k == OptimisationSettings.LockKey)
                {
                    if (!element) throw new CommandException("The lock against resizing is an element's or a type's: say the ids.");
                    if (a[k] is null) own.Remove(k);
                    else if (a[k] is JsonValue lv && lv.TryGetValue<bool>(out var locked)) { if (locked) own[k] = true; else own.Remove(k); }
                    else throw new CommandException("optimisationLock is true, false or null.");
                    continue;
                }
                if ((element ? ElementChoices : ProjectChoices).FirstOrDefault(x => x.Key == k) is { } pc)
                {
                    // A pack's own NDP profiles (§12.13) are names a project may take too, so they are read from the model.
                    var choices = ProfileNames(ctx.Model, pc.Key) ?? pc.Choices();
                    if (a[k] is null) own.Remove(k);
                    else if (a[k] is JsonValue jv && jv.TryGetValue<string>(out var s) && choices.Contains(s)) own[k] = s;
                    else throw new CommandException(pc.What);
                    continue;
                }
                var spec = Numbers.FirstOrDefault(s => s.Name == k && (element ? s.Element : s.Project))
                    ?? throw new CommandException($"„{k}” is not a design value of {(element ? "an element" : "the project")}.");
                if (a[k] is null) { own.Remove(k); continue; }
                if (Json.Number(a[k]) is not { } v || !double.IsFinite(v) || v < spec.Min || v > spec.Max)
                    throw new CommandException($"{char.ToUpperInvariant(spec.What[0])}{spec.What[1..]} is a number from {spec.Min.ToString(CultureInfo.InvariantCulture)} to {spec.Max.ToString(CultureInfo.InvariantCulture)}.");
                if (k == "serviceClass" && v != Math.Round(v)) throw new CommandException("The service class is 1, 2 or 3.");
                own[k] = v;
            }
        }
        if (!element)
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            ctx.Replace(Written(project, Apply));
            return;
        }
        foreach (var id in ids)
        {
            var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id);
            if (UserLoads.Classes.Contains(e.Class) || e.Class == LoadCases.Class) throw new CommandException("Design values are a structural element's.");
            ctx.Replace(Written(e, Apply));
        }
    }

    static Entity Written(Entity e, Action<JsonObject> apply)
    {
        var attrs = e.CloneAttrs();
        var own = attrs[Key] is JsonObject had ? (JsonObject)had.DeepClone() : new JsonObject();
        apply(own);
        attrs.Remove(Key);
        if (own.Count > 0) attrs[Key] = own;
        return e.With(attrs: attrs);
    }

    public static JsonObject ToJson(IModelView m)
    {
        var project = Project(m);
        var ndp = ConcreteNdp.Of(m, Choice(project, ConcreteNdp.Key, ConcreteNdp.NamesFor(m)));
        var steel = SteelProfile(m, project);
        var timber = TimberProfile(m, project);
        return new JsonObject
        {
            ["project"] = project?.DeepClone(), ["indicative"] = true, [OptimisationSettings.Key] = OptimisationSettings.Of(project).ToJson(),
            ["defaults"] = new JsonObject
            {
                ["serviceClass"] = 1, ["cover"] = 0.030, ["footingCover"] = new ConcreteValues(25e6).FootingCover, ["fireResistance"] = 0, ["bar"] = 0.016, ["stirrup"] = 0.008, ["fyk"] = 500e6, ["fvk0"] = 0.20e6, ["gammaM"] = 2.2, ["steelInteraction"] = steel.Interaction ?? "A", ["snowDuration"] = timber.SnowDuration ?? "short", ["bucklingLengths"] = "k", ["bracing"] = "auto", ["fykFrom"] = "setting", ["exposureClass"] = DefaultExposure,
                [CoverDesign.SourceKey] = "setting", [CoverDesign.ControlKey] = "normal", [CoverDesign.QualityKey] = "normal", ["workingLife"] = 50.0,
                ["gammaMSeismic"] = MasonryDesign.GammaMSeismic, ["gammaC"] = ndp.GammaC, ["gammaS"] = ndp.GammaS, ["alphaCc"] = ndp.AlphaCc, [ConcreteNdp.Key] = ndp.Name,
                ["gammaM0"] = steel.GammaM0, ["gammaM1"] = steel.GammaM1, ["gammaM2"] = steel.GammaM2, [SteelNdp.Key] = steel.Name,
                ["timberInst"] = timber.InstLimit, ["timberFin"] = timber.FinLimit, [TimberNdp.Key] = timber.Name,
                [DesignStandards.ConcreteKey] = DesignStandards.Ec2, [DesignStandards.SteelKey] = DesignStandards.Ec3,
            },
            // The standards a project may take for each material (docs/plan-aci-aisc.md §2), the Eurocode first (the default).
            ["standards"] = new JsonArray(DesignStandards.All.Select(x => (JsonNode)x.ToJson()).ToArray()),
            [DesignStandards.ConcreteKey] = new JsonArray(DesignStandards.Concrete.Select(x => (JsonNode)x).ToArray()),
            [DesignStandards.SteelKey] = new JsonArray(DesignStandards.Steel.Select(x => (JsonNode)x).ToArray()),
            ["systems"] = new JsonArray(Systems.Select(s => (JsonNode)s).ToArray()),
            ["steelInteraction"] = new JsonArray(SteelMethods.Select(s => (JsonNode)s).ToArray()),
            ["snowDuration"] = new JsonArray(SnowDurations.Select(s => (JsonNode)s).ToArray()),
            ["bucklingLengths"] = new JsonArray(BucklingLengths.Select(s => (JsonNode)s).ToArray()),
            ["fykFrom"] = new JsonArray(FykFroms.Select(s => (JsonNode)s).ToArray()),
            ["bracing"] = new JsonArray(Bracings.Select(s => (JsonNode)s).ToArray()),
            ["exposureClass"] = new JsonArray(ExposureClasses.Select(s => (JsonNode)s).ToArray()),
            [CoverDesign.SourceKey] = new JsonArray(CoverDesign.Sources.Select(s => (JsonNode)s).ToArray()),
            [CoverDesign.ControlKey] = new JsonArray(CoverDesign.Controls.Select(s => (JsonNode)s).ToArray()),
            [CoverDesign.QualityKey] = new JsonArray(CoverDesign.Qualities.Select(s => (JsonNode)s).ToArray()),
            // The steel the bars take and the fyk the rules give it (null: none known), for "fyk from the steel".
            ["steel"] = ReinforcingSteels.ProjectSteel(m), ["steelFyk"] = ReinforcingSteels.FykOf(m, ReinforcingSteels.ProjectSteel(m)) is { } sf ? sf * 1e6 : null,
            [ConcreteNdp.Key] = new JsonArray(ConcreteNdp.NamesFor(m).Select(s => (JsonNode)s).ToArray()),
            [SteelNdp.Key] = new JsonArray(SteelNdp.NamesFor(m).Select(s => (JsonNode)s).ToArray()),
            [TimberNdp.Key] = new JsonArray(TimberNdp.NamesFor(m).Select(s => (JsonNode)s).ToArray()),
            // The profile a project takes when it names none (the checks' own values): the list's empty choice says so.
            ["concreteNdpFallback"] = ConcreteNdp.RecommendedName,
            ["steelNdpFallback"] = SteelNdp.RecommendedName,
            ["timberNdpFallback"] = TimberNdp.RecommendedName,
        };
    }
}
