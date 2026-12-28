using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Protocol;

/// <summary>
/// What each command and query of the engine reads (decision 489, docs/python.md): the arguments found in the engine's
/// source at build time (<c>scripts/command-catalogue.mjs</c> writes <c>catalogue.json</c>, embedded here), joined with
/// the commands and queries the running product has. Served as <c>session.catalogue</c>, so the MCP bridge and the Python
/// package know the arguments in an installed app too, where there is no source. A command the source catalogue lacks (a
/// premium module's, built elsewhere) is listed with no arguments.
/// </summary>
public static class CommandCatalogue
{
    const string Resource = "Lapin.Protocol.catalogue.json";

    static readonly Lazy<(Dictionary<string, JsonObject> Commands, Dictionary<string, JsonObject> Queries)> Source = new(Read);

    /// <summary>
    /// The typed vocabulary (decision 3807, docs/plan-unified-modelling.md §4.8): the command words with their aliases, Rhino
    /// words, where they run and the engine commands they end in, as <c>scripts/command-catalogue.mjs</c> wrote them from
    /// <c>ui/src/viewport/cad/vocabulary.json</c>. Served as is.
    /// </summary>
    static readonly Lazy<JsonNode?> Words = new(() =>
    {
        using var s = typeof(CommandCatalogue).Assembly.GetManifestResourceStream(Resource);
        return s == null ? null : (JsonNode.Parse(s) as JsonObject)?["words"]?.DeepClone();
    });

    static (Dictionary<string, JsonObject>, Dictionary<string, JsonObject>) Read() => Parse(typeof(CommandCatalogue).Assembly, Resource);

    static (Dictionary<string, JsonObject>, Dictionary<string, JsonObject>) Parse(System.Reflection.Assembly asm, string resource)
    {
        using var s = asm.GetManifestResourceStream(resource);
        if (s == null) return ([], []);
        var root = JsonNode.Parse(s) as JsonObject ?? [];
        static Dictionary<string, JsonObject> ByName(JsonNode? list) =>
            (list as JsonArray ?? []).OfType<JsonObject>().Where(o => (string?)o["name"] != null).GroupBy(o => (string)o["name"]!).ToDictionary(g => g.Key, g => g.First());
        return (ByName(root["commands"]), ByName(root["queries"]));
    }

    /// <summary>
    /// What a module built elsewhere (a premium module's own repository, docs/overrides.md) says of its own commands: the
    /// catalogue its repository made with <c>scripts/command-catalogue.mjs --root &lt;its engine/src&gt; --out catalogue.json</c>,
    /// embedded in its assembly as <see cref="ModuleResource"/>. Read once per assembly.
    /// </summary>
    public const string ModuleResource = "Lapin.catalogue.json";

    static readonly System.Collections.Concurrent.ConcurrentDictionary<System.Reflection.Assembly, (Dictionary<string, JsonObject> Commands, Dictionary<string, JsonObject> Queries)> Modules = new();

    static (Dictionary<string, JsonObject> Commands, Dictionary<string, JsonObject> Queries) OfModules(Session session)
    {
        var commands = new Dictionary<string, JsonObject>();
        var queries = new Dictionary<string, JsonObject>();
        foreach (var asm in session.Catalog.Modules.Select(m => m.GetType().Assembly).Distinct())
        {
            var (c, q) = Modules.GetOrAdd(asm, a => Parse(a, ModuleResource));
            foreach (var (k, v) in c) commands.TryAdd(k, v);
            foreach (var (k, v) in q) queries.TryAdd(k, v);
        }
        return (commands, queries);
    }

    /// <summary>The source catalogue's names (tests: every command a module registers is in it).</summary>
    public static IReadOnlyCollection<string> SourceCommands => Source.Value.Commands.Keys;
    public static IReadOnlyCollection<string> SourceQueries => Source.Value.Queries.Keys;

    /// <summary>
    /// The product's commands and queries with their arguments: <c>{format, version, commands: [{name, module, label,
    /// args: [{name, type?, doc?}], description?, returns?, deprecated?, use?}], queries: [{name, module, args, description?, returns?,
    /// deprecated?, use?}]}</c>, each sorted by name; <c>description</c> says what one does and <c>returns</c> what it gives back,
    /// where its source says it; <c>deprecated</c> marks an old name kept for one release, <c>use</c> the name to call instead; <c>words</c> is the typed vocabulary (<see cref="Words"/>).
    /// </summary>
    public static JsonObject For(Session session)
    {
        var (commands, queries) = Source.Value;
        var (ownCommands, ownQueries) = OfModules(session);
        // Lapin's own catalogue first; a module built elsewhere fills in its own commands from the catalogue it carries.
        JsonObject? Entry(Dictionary<string, JsonObject> from, string name) =>
            from.TryGetValue(name, out var o) ? o : (ReferenceEquals(from, commands) ? ownCommands : ownQueries).GetValueOrDefault(name);
        JsonArray Args(Dictionary<string, JsonObject> from, string name) => Entry(from, name) is { } e && e["args"] is JsonArray a ? (JsonArray)a.DeepClone() : [];
        // What it does and gives back, where the source says (`// catalogue description: …`, `// catalogue returns: …`); an old
        // name kept for one release (IModuleRegistry.Alias): deprecated, with the name to use.
        JsonObject WithReturns(JsonObject o, Dictionary<string, JsonObject> from, string name)
        {
            if (Entry(from, name)?["description"] is JsonValue d) o["description"] = d.DeepClone();
            if (Entry(from, name)?["returns"] is JsonValue r) o["returns"] = r.DeepClone();
            if (session.Catalog.AliasOf(name) is { } use) { o["deprecated"] = true; o["use"] = use; }
            // What Adjust last operation can do again with other values (docs/plan-adjust-last.md): AdjustLast's list, as the file has it.
            if (ReferenceEquals(from, commands) && Entry(from, name)?["adjust"] is JsonArray adjust) o["adjust"] = adjust.DeepClone();
            return o;
        }
        var c = new JsonArray();
        foreach (var e in session.Catalog.Commands.OrderBy(e => e.Name, StringComparer.Ordinal))
            c.Add((JsonNode)WithReturns(new JsonObject { ["name"] = e.Name, ["module"] = e.Module, ["label"] = e.Label, ["args"] = Args(commands, e.Name) }, commands, e.Name));
        var q = new JsonArray();
        foreach (var name in session.Catalog.QueryNames.Order(StringComparer.Ordinal))
            q.Add((JsonNode)WithReturns(new JsonObject
            {
                ["name"] = name,
                ["module"] = (queries.TryGetValue(name, out var o) || ownQueries.TryGetValue(name, out o)) && (string?)o["module"] is { } m ? m : name.Split('.')[0],
                ["args"] = Args(queries, name),
            }, queries, name));
        var result = new JsonObject { ["format"] = 1, ["version"] = Session.AppVersion, ["commands"] = c, ["queries"] = q };
        if (Words.Value is { } w) result["words"] = w.DeepClone();
        return result;
    }

    /// <summary>
    /// A command's (or query's) arguments as its handler reads them (report #384): a value of another JSON kind given where the
    /// catalogue says the handler reads a string, a number or a yes/no (an MCP client, a script, a batch's step sending
    /// <c>true</c> for a string-typed key: „'True' cannot be converted to 'System.String'”) is turned into that kind: a yes/no or a
    /// number into its text where a string is read, „true”/„false” into a yes/no, a number's text into the number. Anything else is
    /// left as it came, for the command's own check to name. The steps of an <c>edit.batch</c> are brought the same way. The
    /// arguments themselves when nothing changes, else a copy.
    /// </summary>
    public static JsonObject Coerce(Session session, string name, JsonObject args, bool query = false, int depth = 0)
    {
        var (commands, queries) = Source.Value;
        var from = query ? queries : commands;
        JsonObject? entry = from.GetValueOrDefault(name);
        if (entry == null)
        {
            var (ownCommands, ownQueries) = OfModules(session);
            entry = (query ? ownQueries : ownCommands).GetValueOrDefault(name);
        }
        JsonObject? copy = null;
        JsonObject Edited() => copy ??= (JsonObject)args.DeepClone();
        foreach (var arg in (entry?["args"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if ((string?)arg["name"] is not { } key || (string?)arg["type"] is not { } type || args[key] is not JsonValue v) continue;
            if (Coerced(v, type) is { } changed) Edited()[key] = changed;
        }
        if (!query && name == "edit.batch" && depth < 8 && (copy ?? args)["steps"] is JsonArray steps)
            for (var i = 0; i < steps.Count; i++)
                if (steps[i] is JsonObject step && (string?)step["command"] is { } stepName && step["args"] is JsonObject stepArgs
                    && Coerce(session, stepName, stepArgs, depth: depth + 1) is var brought && !ReferenceEquals(brought, stepArgs))
                    ((JsonObject)((JsonArray)Edited()["steps"]!)[i]!)["args"] = brought;
        return copy ?? args;
    }

    /// <summary>A value as the kind <paramref name="type"/> names (str, float, int, bool), or null when it is that kind already or cannot be.</summary>
    static JsonNode? Coerced(JsonValue v, string type)
    {
        var kind = v.GetValueKind();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        switch (type)
        {
            case "str":
                if (kind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False) return JsonValue.Create(kind == System.Text.Json.JsonValueKind.True ? "true" : "false");
                if (kind == System.Text.Json.JsonValueKind.Number) return JsonValue.Create(v.ToJsonString());
                return null;
            case "bool":
                if (kind == System.Text.Json.JsonValueKind.String && v.GetValue<string>().Trim().ToLowerInvariant() is var t && t is "true" or "false") return JsonValue.Create(t == "true");
                if (kind == System.Text.Json.JsonValueKind.Number && double.TryParse(v.ToJsonString(), System.Globalization.NumberStyles.Float, inv, out var n) && n is 0 or 1) return JsonValue.Create(n == 1);
                return null;
            case "float" or "int":
                if (kind == System.Text.Json.JsonValueKind.String && double.TryParse(v.GetValue<string>().Trim(), System.Globalization.NumberStyles.Float, inv, out var d) && double.IsFinite(d))
                    return type == "int" && d == Math.Floor(d) && Math.Abs(d) < long.MaxValue ? JsonValue.Create((long)d) : JsonValue.Create(d);
                return null;
            default: return null;
        }
    }
}
