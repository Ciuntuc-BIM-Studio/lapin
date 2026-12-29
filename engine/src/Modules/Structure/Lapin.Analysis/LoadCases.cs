using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis;

/// <summary>A load case as read from its entity (docs/plan-fem.md §8.2).</summary>
public sealed record LoadCase(string Id, string Code, string Name, string ActionType, string ActionSource, bool SelfWeight, IReadOnlyList<string> Derives, string? Category, Psi? OwnPsi)
{
    /// <summary>Where the wind blows towards (+x, −x, +y, −y): a wind case's direction, a snow case's drift (null: undrifted).</summary>
    public string? WindDirection { get; init; }
    /// <summary>A wind case's set of the roofs' pressure coefficients: min (suction) or max (pressure).</summary>
    public string? RoofCpe { get; init; }
    /// <summary>The ordered zone names of a zoned case (pattern loading, part 1 of the load arrangements); empty: not zoned.</summary>
    public IReadOnlyList<string> ZoneGroup { get; init; } = [];
    /// <summary>A zoned case's arrangements where it leads, and the span patterns of a zoned permanent case: <see cref="LoadCases.PatternsAdjacent"/> (EN 1992-1-1 5.1.3, the default) or <see cref="LoadCases.PatternsAll"/> (every subset).</summary>
    public string ZonePatterns { get; init; } = LoadCases.PatternsAdjacent;
    /// <summary>The cases whose loads are alternatives of one action (the arrangements of the snow, the directions of the wind): a combination takes one of them.</summary>
    public string? Exclusive => ExclusiveOverride ?? (Takes(LoadCases.Snow) ? LoadCases.Snow : Takes(LoadCases.Wind) ? LoadCases.Wind : null);
    /// <summary>A moving point load's sub-case: the case's id before ":position-", so its positions are one action's alternatives.</summary>
    public string? ExclusiveOverride { get; init; }
    public bool Permanent => ActionType == LoadCases.Permanent;
    public bool Variable => ActionType == LoadCases.Variable;
    public bool Wind => ActionSource == "WIND_W" || Category == Categories.Wind;
    public bool Takes(string derived) => Derives.Contains(derived);

    /// <summary>The project's own ψ of the case's category (plan-fem §13.1), when it gives one.</summary>
    public Psi? GivenPsi { get; init; }
    /// <summary>The ψ of the case's category in the project's set of factors (EN's table when read without the project).</summary>
    public Psi? SetPsi { get; init; }

    /// <summary>The ψ factors the combinations use: the case's own, else the project's for its category, else its set's by its category, else A's (the report says so).</summary>
    public Psi Psi => OwnPsi ?? GivenPsi ?? SetPsi ?? Categories.TableOf(Category) ?? Categories.Fallback;
}

/// <summary>
/// The ids of a case's sub-cases, solved on their own and combined back (a zone of a pattern-loaded case; a position of a
/// moving load): <c>caseId:part</c>. The separator is reserved: no case id, zone name or position part holds it, so a
/// sub-case id always names its case.
/// </summary>
public static class SubCases
{
    public const char Separator = ':';
    /// <summary>The sub-case of a case for one part (a zone's name, a position's <see cref="Position"/>).</summary>
    public static string Of(string caseId, string part) => caseId + Separator + part;
    /// <summary>What starts a moving load's position part (no zone name holds it).</summary>
    public const char PositionMark = '@';
    /// <summary>A moving load's position part: @1, @2, … for the listed positions in order.</summary>
    public static string Position(int index) => PositionMark + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>A moving load position's sub-case id.</summary>
    public static string OfPosition(string caseId, int index) => Of(caseId, Position(index));
    /// <summary>Whether a solver case id is a moving load's position.</summary>
    public static bool IsPosition(string id) => Part(id) is { Length: > 0 } p && p[0] == PositionMark;
    /// <summary>The case a solver case id names: a sub-case's own case, else the id itself.</summary>
    public static string Parent(string id)
    {
        var i = id.IndexOf(Separator);
        return i < 0 ? id : id[..i];
    }
    /// <summary>The part of a sub-case id (null for a case's own id).</summary>
    public static string? Part(string id)
    {
        var i = id.IndexOf(Separator);
        return i < 0 ? null : id[(i + 1)..];
    }
    public static bool IsSub(string id) => id.IndexOf(Separator) >= 0;
}

/// <summary>
/// The project's load cases (<c>IfcStructuralLoadCase</c>, Kind resource): a code unique in the project, the action's type and
/// source as IFC names them, whether it carries the self weight (one case at most), the derived loads it takes (finishes and
/// partitions in one case each, the rooms' imposed loads in one case per category), a variable case's category and its own ψ.
/// The defaults (G1, G2, Q-A, S, W) are made when a project has none, by <c>analysis.defaultCases</c> or by any command that
/// needs a case, in the same undo step.
/// </summary>
public static class LoadCases
{
    public const string Class = "IfcStructuralLoadCase";
    public const string Permanent = "PERMANENT_G", Variable = "VARIABLE_Q", Extraordinary = "EXTRAORDINARY_A";
    public static readonly string[] ActionTypes = [Permanent, Variable, Extraordinary];
    public static readonly string[] ActionSources = ["DEAD_LOAD_G", "COMPLETION_G1", "LIVE_LOAD_Q", "SNOW_S", "WIND_W", "EARTHQUAKE_E", "USERDEFINED"];
    public const string Finishes = "finishes", Partitions = "partitions", Occupancy = "occupancy", Snow = "snow", Wind = "wind";
    public static readonly string[] DerivedKinds = [Finishes, Partitions, Occupancy, Snow, Wind];

    /// <summary>At most this many zones in a case's zone group: the 2^n arrangements stay in the user's hands.</summary>
    public const int MaxZones = 8;
    /// <summary>A zoned lead's arrangements: EN 1992-1-1 5.1.3's (all, alternate, adjacent pairs; the default) or every subset (2^n − 1).</summary>
    public const string PatternsAdjacent = "en1992", PatternsAll = "all";
    public static readonly string[] ZonePatternChoices = [PatternsAdjacent, PatternsAll];

    /// <summary>A zone's name: letters, digits, _ or -, at most 16 characters.</summary>
    public static bool ZoneNameOk(string name) =>
        name.Length is >= 1 and <= 16 && name.All(c => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '-');

    public static LoadCase Read(Entity e) => new(
        e.Id, e.Str("code") ?? e.Name, e.Name, e.Str("actionType") ?? Variable, e.Str("actionSource") ?? "USERDEFINED", e.Bool("selfWeight"),
        (e.Attrs["derives"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Where(DerivedKinds.Contains).Distinct().ToList() ?? [],
        e.Str("category"), ReadPsi(e.Attrs["psi"]))
    {
        WindDirection = e.Str("windDirection") is { } d && Climate.Directions.Contains(d) ? d : null,
        RoofCpe = e.Str("roofCpe") is { } r && Climate.RoofSets.Contains(r) ? r : null,
        ZoneGroup = (e.Attrs["zoneGroup"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Where(ZoneNameOk).Distinct().ToList() ?? [],
        ZonePatterns = e.Str("zonePatterns") == PatternsAll ? PatternsAll : PatternsAdjacent,
    };

    static Psi? ReadPsi(JsonNode? n) =>
        n is JsonObject o && Json.Number(o["0"]) is { } a && Json.Number(o["1"]) is { } b && Json.Number(o["2"]) is { } c ? new Psi(a, b, c) : null;

    /// <summary>The project's cases in the order they were made, their ψ by the project's set of factors (§13.1).</summary>
    public static List<LoadCase> All(IModelView m)
    {
        var s = CombinationSettings.Of(m);
        return m.OfClass(Class).Select(e => WithFactors(Read(e), s)).ToList();
    }

    static LoadCase WithFactors(LoadCase c, CombinationSettings s) => c with { GivenPsi = s.GivenPsi(c.Category), SetPsi = s.SetPsi(c.Category) };

    public static LoadCase? Find(IModelView m, string? id) => id != null && m.Get(id) is { Class: Class } e ? WithFactors(Read(e), CombinationSettings.Of(m)) : null;

    /// <summary>
    /// The case taking a derived kind: the rooms' imposed loads the one of that category; the snow the one of that drift
    /// (<paramref name="direction"/> null: undrifted); the wind the one of that direction and roof set (min when none is said).
    /// </summary>
    public static LoadCase? Taking(IEnumerable<LoadCase> cases, string kind, string? category = null, string? direction = null, string? set = null) =>
        cases.FirstOrDefault(c => c.Takes(kind) && kind switch
        {
            Occupancy => c.Category == category,
            Snow => c.WindDirection == direction,
            Wind => c.WindDirection == direction && (c.RoofCpe ?? "min") == (set ?? "min"),
            _ => true,
        });

    sealed record Spec(string Code, string Name, string ActionType, string ActionSource, bool SelfWeight, string[] Derives, string? Category);

    static readonly Spec[] Defaults =
    [
        new("G1", "Self weight", Permanent, "DEAD_LOAD_G", true, [], null),
        new("G2", "Finishes and partitions", Permanent, "COMPLETION_G1", false, [Finishes, Partitions], null),
        new("Q-A", "Imposed, category A", Variable, "LIVE_LOAD_Q", false, [Occupancy], "A"),
        new("S", "Snow", Variable, "SNOW_S", false, [Snow], Categories.Snow),
        new("W", "Wind", Variable, "WIND_W", false, [], Categories.Wind),
    ];

    /// <summary>A snow or wind case the climate's loads go in (<see cref="Climate.EnsureCases"/>); its id.</summary>
    public static string Make(ICommandContext ctx, string code, string name, string category, string derives, string? direction, string? set)
    {
        var e = Make(ctx, new Spec(code, name, Variable, category == Categories.Snow ? "SNOW_S" : "WIND_W", false, [derives], category));
        var attrs = e.CloneAttrs();
        if (direction != null) attrs["windDirection"] = direction;
        if (set != null) attrs["roofCpe"] = set;
        if (direction != null || set != null) ctx.Replace(e.With(attrs: attrs));
        return e.Id;
    }

    static Entity Make(ICommandContext ctx, Spec s)
    {
        var attrs = new JsonObject { ["code"] = s.Code, ["actionType"] = s.ActionType, ["actionSource"] = s.ActionSource };
        if (s.SelfWeight) attrs["selfWeight"] = true;
        if (s.Derives.Length > 0) attrs["derives"] = new JsonArray(s.Derives.Select(d => (JsonNode)d).ToArray());
        if (s.Category != null) attrs["category"] = s.Category;
        var e = new Entity(ctx.NewId(), Class, s.Name, attrs);
        ctx.Add(e);
        return e;
    }

    /// <summary>The default cases, made only when the project has none; the ids made.</summary>
    public static List<string> EnsureDefaults(ICommandContext ctx) =>
        ctx.Model.OfClass(Class).Any() ? [] : Defaults.Select(s => Make(ctx, s).Id).ToList();

    /// <summary>The case a load goes in when none is named: Q-A, made if missing (all the defaults when the project has no case).</summary>
    public static string DefaultForLoads(ICommandContext ctx)
    {
        EnsureDefaults(ctx);
        if (All(ctx.Model).FirstOrDefault(c => string.Equals(c.Code, "Q-A", StringComparison.OrdinalIgnoreCase)) is { } qa) return qa.Id;
        return Make(ctx, Defaults[2] with { Derives = Taking(All(ctx.Model), Occupancy, "A") == null ? [Occupancy] : [] }).Id;
    }

    /// <summary>The case of a category's rooms (derives occupancy), made if missing: Q-&lt;category&gt;, its code unique.</summary>
    public static string EnsureCategory(ICommandContext ctx, string category)
    {
        EnsureDefaults(ctx);
        var cases = All(ctx.Model);
        if (Taking(cases, Occupancy, category) is { } has) return has.Id;
        var code = Unique(cases, $"Q-{category}");
        return Make(ctx, new Spec(code, $"Imposed, category {category}", Variable, "LIVE_LOAD_Q", false, [Occupancy], category)).Id;
    }

    public static string Unique(IReadOnlyList<LoadCase> cases, string code)
    {
        if (!cases.Any(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase))) return code;
        for (var i = 2; ; i++) if (!cases.Any(c => string.Equals(c.Code, $"{code}{i}", StringComparison.OrdinalIgnoreCase))) return $"{code}{i}";
    }

    /// <summary>A code of its own for a new case without one: G1, G2… for a permanent one, Q-&lt;category&gt; or Q1… for a variable one, A1… else.</summary>
    static string FreshCode(IReadOnlyList<LoadCase> cases, string actionType, string? category)
    {
        if (actionType == Variable && category != null)
            return Unique(cases, category switch { Categories.Snow => "S", Categories.Wind => "W", _ => $"Q-{category}" });
        var prefix = actionType switch { Permanent => "G", Variable => "Q", _ => "A" };
        for (var i = 1; ; i++) if (!cases.Any(c => string.Equals(c.Code, $"{prefix}{i}", StringComparison.OrdinalIgnoreCase))) return $"{prefix}{i}";
    }

    static string DefaultSource(string actionType, string? category) => actionType switch
    {
        Permanent => "DEAD_LOAD_G",
        Variable => category switch { Categories.Snow => "SNOW_S", Categories.Wind => "WIND_W", _ => "LIVE_LOAD_Q" },
        _ => "USERDEFINED",
    };

    /// <summary>
    /// A case's attributes from a command's arguments over what it had (<paramref name="was"/>; null: a new case), checked:
    /// the code unique, the action's type and source IFC's, the category a variable case's (a category of use, snow or wind) or a
    /// permanent case's (earth or water pressure), one case with the self weight,
    /// a derived kind in one case (the rooms' in one a category), ψ between 0 and 1.
    /// </summary>
    public static (string Name, JsonObject Attrs) Write(JsonObject a, IModelView m, Entity? was)
    {
        var others = All(m).Where(c => c.Id != was?.Id).ToList();
        var attrs = was?.CloneAttrs() ?? [];
        var name = a.ContainsKey("name") ? ((string?)a["name"])?.Trim() : was?.Name;
        if (string.IsNullOrEmpty(name)) throw new CommandException("Every load case needs a name.");

        var actionType = a.ContainsKey("actionType") ? (string?)a["actionType"] : was?.Str("actionType");
        if (actionType == null || !ActionTypes.Contains(actionType)) throw new CommandException($"A load case's action is {string.Join(", ", ActionTypes)}.");
        attrs["actionType"] = actionType;

        if (a.ContainsKey("category"))
        {
            if ((string?)a["category"] is { Length: > 0 } c) attrs["category"] = c; else attrs.Remove("category");
        }
        var category = (string?)attrs["category"];
        var pressure = category != null && Categories.PermanentKinds.Contains(category);
        if (category != null && !pressure && !Categories.IsCaseCategory(category))
            throw new CommandException($"„{category}” is not a category: one of {string.Join(", ", Categories.All.Select(x => x.Key))}, snow or wind for a variable case, earth or water for a permanent one.");
        if (category != null && (pressure ? actionType != Permanent : actionType != Variable))
            throw new CommandException(pressure ? "Only a permanent case is earth or water pressure." : "Only a variable case has a category of use, snow or wind.");

        if (a.ContainsKey("actionSource"))
        {
            if ((string?)a["actionSource"] is { Length: > 0 } s) attrs["actionSource"] = s; else attrs.Remove("actionSource");
        }
        var source = (string?)attrs["actionSource"] ?? DefaultSource(actionType, category);
        if (!ActionSources.Contains(source)) throw new CommandException($"A load case's source is {string.Join(", ", ActionSources)}.");
        attrs["actionSource"] = source;

        if (a.ContainsKey("selfWeight"))
        {
            if (a["selfWeight"] is JsonValue sv && sv.TryGetValue<bool>(out var sw) && sw) attrs["selfWeight"] = true; else attrs.Remove("selfWeight");
        }
        if (attrs["selfWeight"] is JsonValue swv && swv.TryGetValue<bool>(out var self) && self)
        {
            if (actionType != Permanent) throw new CommandException("The self weight is a permanent action.");
            if (others.FirstOrDefault(c => c.SelfWeight) is { } sw2) throw new CommandException($"The self weight is in „{sw2.Code}” already: one case carries it.");
        }

        if (a.ContainsKey("derives"))
        {
            if (a["derives"] is JsonArray d && d.Count > 0)
            {
                var kinds = new List<string>();
                foreach (var x in d)
                {
                    var k = (string?)x;
                    if (k == null || !DerivedKinds.Contains(k)) throw new CommandException($"A case derives {string.Join(", ", DerivedKinds)}.");
                    if (!kinds.Contains(k)) kinds.Add(k);
                }
                attrs["derives"] = new JsonArray(kinds.Select(k => (JsonNode)k).ToArray());
            }
            else if (a["derives"] is null or JsonArray) attrs.Remove("derives");
            else throw new CommandException("A case's derived loads are a list: finishes, partitions, occupancy, snow, wind.");
        }
        foreach (var (key, allowed) in new[] { ("windDirection", Climate.Directions), ("roofCpe", Climate.RoofSets) })
            if (a.ContainsKey(key))
            {
                if ((string?)a[key] is { Length: > 0 } v)
                {
                    if (!allowed.Contains(v)) throw new CommandException($"A case's {key} is {string.Join(", ", allowed)}.");
                    attrs[key] = v;
                }
                else attrs.Remove(key);
            }
        var direction = (string?)attrs["windDirection"];
        var roofSet = (string?)attrs["roofCpe"];
        var derives = (attrs["derives"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [];
        foreach (var k in derives)
        {
            if (k == Occupancy)
            {
                if (actionType != Variable || category == null || Categories.Of(category) == null)
                    throw new CommandException("The rooms' imposed loads go in a variable case of their category of use.");
                if (Taking(others, Occupancy, category) is { } o) throw new CommandException($"The rooms of category {category} are in „{o.Code}” already.");
            }
            else if (k == Snow)
            {
                if (actionType != Variable || category != Categories.Snow) throw new CommandException("The snow goes in a variable case of category snow.");
                if (Taking(others, Snow, null, direction) is { } o) throw new CommandException($"This arrangement of the snow is in „{o.Code}” already.");
            }
            else if (k == Wind)
            {
                if (actionType != Variable || category != Categories.Wind) throw new CommandException("The wind goes in a variable case of category wind.");
                if (direction == null) throw new CommandException("A wind case says where the wind blows towards: windDirection +x, -x, +y or -y.");
                if (Taking(others, Wind, null, direction, roofSet) is { } o) throw new CommandException($"This wind is in „{o.Code}” already.");
            }
            else if (Taking(others, k) is { } o) throw new CommandException($"The {k} are in „{o.Code}” already: a derived load goes in one case.");
        }

        if (a.ContainsKey("zoneGroup"))
        {
            if (a["zoneGroup"] is null or JsonArray) attrs.Remove("zoneGroup");
            else throw new CommandException("A case's zone group is a list of zone names, e.g. [\"L\", \"C\", \"R\"].");
        }
        var zoneGroup = (attrs["zoneGroup"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [];
        if (a["zoneGroup"] is JsonArray given)
        {
            zoneGroup = new List<string>();
            foreach (var x in given)
            {
                if (x is not JsonValue v || !v.TryGetValue<string>(out var zone) || zone == null || !ZoneNameOk(zone))
                    throw new CommandException("A zone's name is letters, digits, _ or -, at most 16 characters.");
                if (zoneGroup.Contains(zone)) throw new CommandException($"The zone „{zone}” is in the group twice.");
                zoneGroup.Add(zone);
            }
        }
        if (zoneGroup.Any(z => !ZoneNameOk(z))) throw new CommandException("A zone's name is letters, digits, _ or -, at most 16 characters.");
        if (zoneGroup.Distinct().Count() != zoneGroup.Count) throw new CommandException("A case's zone group names each zone once.");
        if (zoneGroup.Count > MaxZones) throw new CommandException($"A case's zone group holds {MaxZones} zones at most.");
        if (zoneGroup.Count > 0) attrs["zoneGroup"] = new JsonArray(zoneGroup.Select(z => (JsonNode)z).ToArray());
        else attrs.Remove("zoneGroup");
        if (a.ContainsKey("zonePatterns"))
        {
            var zp = a["zonePatterns"] is JsonValue zv && zv.TryGetValue<string>(out var zs) ? zs : null;
            if (a["zonePatterns"] is null || zp == PatternsAdjacent) attrs.Remove("zonePatterns");
            else if (zp == PatternsAll) attrs["zonePatterns"] = PatternsAll;
            else throw new CommandException("A case's zone patterns are „en1992” (EN 1992-1-1 5.1.3: all, alternate and adjacent zones) or „all” (every arrangement).");
        }
        if (zoneGroup.Count == 0) attrs.Remove("zonePatterns");
        if (zoneGroup.Count > 0 && UserLoads.All(m).Any(l => l.CaseId == was?.Id && l.Moving))
            throw new CommandException("This case holds a moving point load: its positions are the case's arrangements, so it takes no zones.");
        // A load's zone names one of its case's zones: changing or clearing the group may not strand a load's zone.
        foreach (var l in UserLoads.All(m).Where(l => l.CaseId == was?.Id && l.Zone != null && !zoneGroup.Contains(l.Zone)))
            throw new CommandException($"The load „{l.Entity.Name}” is in the zone „{l.Zone}”, which is not in the case's zone group.");

        if (a.ContainsKey("psi"))
        {
            if (a["psi"] is null) attrs.Remove("psi");
            else if (a["psi"] is JsonObject p)
            {
                var psi = new JsonObject();
                foreach (var k in new[] { "0", "1", "2" })
                {
                    if (Json.Number(p[k]) is not { } v || !(v >= 0 && v <= 1)) throw new CommandException("ψ0, ψ1 and ψ2 are numbers between 0 and 1.");
                    psi[k] = v;
                }
                attrs["psi"] = psi;
            }
            else throw new CommandException("ψ is {\"0\": ψ0, \"1\": ψ1, \"2\": ψ2}.");
        }

        var code = a.ContainsKey("code") ? ((string?)a["code"])?.Trim() : was?.Str("code");
        if (string.IsNullOrEmpty(code)) code = FreshCode(others, actionType, category);
        if (code.Length > 16) throw new CommandException("A load case's code is short: G1, Q-A, S.");
        if (others.Any(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"There is a load case „{code}” already.");
        attrs["code"] = code;
        return (name, attrs);
    }

    /// <summary>The user's loads in a case.</summary>
    public static IEnumerable<Entity> UserLoadsOf(IModelView m, string caseId) => UserLoads.Classes.SelectMany(m.OfClass).Where(e => e.Str("caseId") == caseId);
}
