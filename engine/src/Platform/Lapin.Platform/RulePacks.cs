using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A section of a rule pack a module reads (docs/plan-user-extensibility.md §5.4): its key (<c>stairs</c>, <c>rebar</c>, <c>bolts</c>,
/// <c>roofs</c>), its label, Lapin's own values (the ones the module's code has always used, the built-in pack's) and how a pack's
/// section is checked and filled in (a missing value takes Lapin's).
/// </summary>
public interface IRuleSection
{
    string Key { get; }
    string Label { get; }
    JsonObject Default { get; }
    /// <summary>A section as a pack gives it, checked and completed; refused with why when it cannot be read.</summary>
    JsonObject Check(JsonNode? section);
    /// <summary>
    /// A section as one pack is written with it: its own words checked, which a section may do more strictly than <see cref="Check"/>,
    /// the check of the packs of a stack merged (one pack's values then sit beside another's, so a pair that is fine apart may not agree).
    /// </summary>
    JsonObject CheckGiven(JsonNode? section) => Check(section);
}

/// <summary>What a module finds against the project's rules: an element (or a type), how bad, what.</summary>
public sealed record RuleFinding(string Module, string? ElementId, string Severity, string Message);

/// <summary>A module's check of the project against the active rule pack (the Check against rules report).</summary>
public interface IRuleCheck
{
    IEnumerable<RuleFinding> Check(IQueryContext q);
}

/// <summary>
/// Rule packs (docs/plan-user-extensibility.md §5.4): the norms the configurators use as data — stair limits, reinforcement steels,
/// diameters, mandrels and hook tails, bolt grades, coverings' least pitches —, each a section a module reads. Lapin's own,
/// „Romania (indicative)”, holds the values its code has always had; a project's own packs (<c>LapinRulePack</c>) are copies the
/// user changes, or files brought in (<c>.lapinrules</c>); the project names the one it uses (<c>rulePack</c> on the IfcProject).
/// A pack may say the country, the edition, the language and the sources it was written from (<see cref="MetaKeys"/>), and hold
/// the loads (factor sets, imposed loads: docs/plan-national-packs.md N1) beside the configurators' sections.
/// Every pack is indicative: the norms are the user's to check. Configurators propose and warn from the pack; they never refuse.
/// </summary>
public static class RulePacks
{
    public const string Class = "LapinRulePack";
    public const string Key = "rulePack";
    public const string Builtin = "builtin:rules:ro";
    public const string BuiltinName = "Romania (indicative)";
    public const string FileFormat = "lapin-rules";
    public const int FileVersion = 1;

    public static IEnumerable<IRuleSection> Sections(IServices s) => s.All<IRuleSection>();

    /// <summary>The project's stacked packs (docs/plan-national-packs.md P3), bottom to top, on the IfcProject; one pack: <see cref="Key"/> alone.</summary>
    public const string StackKey = "rulePacks";
    public const int MaxStack = 12;

    /// <summary>
    /// The packs the project reads, bottom to top (Lapin's values always under them all): <c>rulePacks</c> when it names more than
    /// one, else the one <c>rulePack</c> names, else none. A build that knows only <c>rulePack</c> and chose another pack there wins:
    /// the stack is then that pack alone.
    /// </summary>
    public static IReadOnlyList<string> Stack(IModelView m)
    {
        var p = Spatial.Project(m);
        var top = p?.Str(Key) is { Length: > 0 } id && m.Get(id) is { Class: Class } ? id : null;
        if (p?.Attrs[StackKey] is JsonArray a)
        {
            var ids = a.Select(x => (string?)x).Where(x => x is { Length: > 0 } && m.Get(x) is { Class: Class }).Select(x => x!).Distinct().ToList();
            if (ids.Count > 0 && (top == null || ids[^1] == top)) return ids;
        }
        return top != null ? [top] : [];
    }

    /// <summary>The pack the project uses on top (the one its edits go into): its own named one, else Lapin's.</summary>
    public static string ActiveId(IModelView m) => Stack(m) is { Count: > 0 } s ? s[^1] : Builtin;

    /// <summary>A pack's name (Lapin's: <see cref="BuiltinName"/>).</summary>
    public static string NameOf(IModelView m, string id) => id == Builtin ? BuiltinName : m.Get(id)?.Name ?? id;

    // The merged sections of a stack, by the top pack's definition (a new object whenever that pack changes) and checked against
    // the lower ones' (the same objects while they are unchanged).
    sealed record MergedCache(JsonObject[] Lower, Dictionary<string, JsonObject?> Sections);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<JsonObject, MergedCache> Merges = new();

    /// <summary>
    /// A section as the project's stack gives it, before the module completes it: each value from the topmost pack that has it
    /// (objects merged key by key, a list or a number taken whole; a value given as null in a pack above still overrides), null
    /// when no pack of the stack holds the section. One pack: its section itself.
    /// </summary>
    static JsonObject? Merged(IModelView m, string key)
    {
        var defs = Stack(m).Select(id => m.Get(id)?.Attrs["def"] as JsonObject).OfType<JsonObject>().ToArray();
        if (defs.Length == 0) return null;
        if (defs.Length == 1) return defs[0][key] as JsonObject;
        var top = defs[^1];
        var lower = defs[..^1];
        var cache = Merges.GetValue(top, _ => new MergedCache(lower, []));
        if (!cache.Lower.SequenceEqual(lower, ReferenceEqualityComparer.Instance))
        {
            cache = new MergedCache(lower, []);
            Merges.AddOrUpdate(top, cache);
        }
        lock (cache.Sections)
        {
            if (cache.Sections.TryGetValue(key, out var had)) return had;
            JsonObject? merged = null;
            foreach (var d in defs)
                if (d[key] is JsonObject o) merged = merged == null ? (JsonObject)o.DeepClone() : Overlay(merged, o);
            cache.Sections[key] = merged;
            return merged;
        }
    }

    /// <summary>An upper pack's values over a lower's: objects key by key, anything else whole.</summary>
    public static JsonObject Overlay(JsonObject lower, JsonObject upper)
    {
        foreach (var (k, v) in upper)
            lower[k] = v is JsonObject uo && lower[k] is JsonObject lo ? Overlay(lo, uo) : v?.DeepClone();
        return lower;
    }

    /// <summary>
    /// Where each value of a section comes from (docs/plan-national-packs.md P3): its path (keys joined with a dot; a list is one
    /// value) and the topmost pack of the stack that gives it, Lapin's for a value no pack gives.
    /// </summary>
    public static Dictionary<string, string> Origins(IModelView m, string key, JsonObject completed)
    {
        var stack = Stack(m);
        var o = new Dictionary<string, string>();
        void Walk(JsonObject node, string prefix, List<JsonNode?> raws)
        {
            foreach (var (k, v) in node)
            {
                var path = prefix.Length == 0 ? k : prefix + "." + k;
                var below = raws.Select(r => r is JsonObject ro && ro.ContainsKey(k) ? ro[k] : null).ToList();
                var present = raws.Select(r => r is JsonObject ro && ro.ContainsKey(k)).ToList();
                if (v is JsonObject vo && vo.Count > 0) { Walk(vo, path, below); continue; }
                var i = present.LastIndexOf(true);
                o[path] = i >= 0 ? stack[i] : Builtin;
            }
        }
        Walk(completed, "", stack.Select(id => (JsonNode?)(m.Get(id)?.Attrs["def"]?[key])).ToList());
        return o;
    }

    /// <summary>A pack's definition (its sections as stored; Lapin's is its sections' defaults).</summary>
    static JsonObject? Def(IModelView m, IServices s, string id)
    {
        if (id == Builtin) return new JsonObject(Sections(s).Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Default.DeepClone())));
        return m.Get(id) is { Class: Class } e ? e.Attrs["def"] as JsonObject : null;
    }

    /// <summary>A section of the project's pack, completed with Lapin's values where it says nothing.</summary>
    public static JsonObject Section(IModelView m, IServices s, string key)
    {
        var section = Sections(s).FirstOrDefault(x => x.Key == key) ?? throw new CommandException($"No module of this edition reads the rules' „{key}”.");
        try { return section.Check(Merged(m, key)); }
        catch (CommandException) { return section.Default; }
    }

    /// <summary>
    /// The project's packs' section as stored, read from the model alone, the stack's packs merged (each value from the topmost
    /// pack that has it); null: Lapin's pack alone, or the section left to Lapin's values. The module completes it.
    /// </summary>
    public static JsonObject? RawSection(IModelView m, string key) => Merged(m, key);

    /// <summary>A section of the project's pack when the edition has it; null otherwise (a module reading another's).</summary>
    public static JsonObject? TrySection(IModelView m, IServices? s, string key) =>
        s != null && Sections(s).Any(x => x.Key == key) ? Section(m, s, key) : null;

    /// <summary>
    /// A whole pack as a command gives it: every section checked, and kept as given (what it leaves out is read from the packs
    /// under it in a stack, then from Lapin's: docs/plan-national-packs.md P3); one the edition does not know kept as it is
    /// (another edition's).
    /// </summary>
    static JsonObject Parse(IServices s, JsonNode? n)
    {
        if (n is not JsonObject o) throw new CommandException("A rule pack is an object of sections (stairs, rebar, bolts, roofs).");
        var checkedPack = new JsonObject();
        foreach (var (k, v) in o)
        {
            if (k is "format" or "version" or "name" or "indicative" or "description" || MetaKeys.Contains(k) || v is null) continue;
            var section = Sections(s).FirstOrDefault(x => x.Key == k);
            try { checkedPack[k] = section != null ? Given(section, v) : v.DeepClone(); }
            catch (CommandException e) { throw new CommandException($"{section?.Label ?? k}: {e.Message}"); }
        }
        return checkedPack;
    }

    /// <summary>A section as given, once its check takes it (refused with why otherwise): what it does not say is left to the packs under it.</summary>
    static JsonNode Given(IRuleSection section, JsonNode v)
    {
        section.CheckGiven(v);
        return v.DeepClone();
    }

    /// <summary>
    /// What a pack says of itself (docs/plan-national-packs.md): the country it is for, the edition of the rules it follows
    /// (rules change: a pack names the one it was written from), the language of its texts (ISO 639-1) and its sources (each a
    /// line: a title, a link). Kept on the pack, exported and imported with it; none is required.
    /// </summary>
    public static readonly string[] MetaKeys = ["country", "edition", "language", "sources"];

    /// <summary>A pack's metadata as given (a command's arguments or a file), checked: null for a key not given, the key removed for an empty one.</summary>
    static JsonObject Meta(JsonObject given, JsonObject? had = null)
    {
        var o = had?.DeepClone() as JsonObject ?? new JsonObject();
        foreach (var k in MetaKeys)
        {
            if (!given.ContainsKey(k)) continue;
            var v = given[k];
            if (k == "sources")
            {
                if (v is null) { o.Remove(k); continue; }
                if (v is not JsonArray a || a.Count > 30 || a.Any(x => x is not JsonValue xv || !xv.TryGetValue<string>(out var t) || t.Length > 300))
                    throw new CommandException("The sources are a list of at most 30 lines of up to 300 characters.");
                var lines = a.Select(x => ((string)x!).Trim()).Where(x => x.Length > 0).ToList();
                if (lines.Count == 0) o.Remove(k); else o[k] = new JsonArray(lines.Select(x => (JsonNode)x).ToArray());
                continue;
            }
            var text = v is null ? "" : v is JsonValue sv && sv.TryGetValue<string>(out var t0) ? t0.Trim() : throw new CommandException($"The pack's {k} is a text.");
            var max = k == "language" ? 10 : 120;
            if (text.Length > max) throw new CommandException($"The pack's {k} is at most {max} characters.");
            if (k == "language" && text.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(text, "^[a-z]{2}(-[A-Z]{2})?$")) throw new CommandException("The pack's language is a two-letter code (sv, ro, en).");
            if (text.Length == 0) o.Remove(k); else o[k] = text;
        }
        return o;
    }

    static void PutMeta(JsonObject target, JsonObject? meta)
    {
        foreach (var k in MetaKeys) target.Remove(k);
        if (meta != null) foreach (var (k, v) in meta) target[k] = v?.DeepClone();
    }

    static JsonObject MetaOf(Entity e) => new(MetaKeys.Where(k => e.Attrs[k] != null).Select(k => KeyValuePair.Create(k, (JsonNode?)e.Attrs[k]!.DeepClone())));

    static string FreeName(IModelView m, string name, string? except = null)
    {
        var taken = m.OfClass(Class).Where(e => e.Id != except).Select(e => e.Name).Append(BuiltinName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Lapin.Model.Names.Free(taken.Contains, name);
    }

    static Entity Require(IModelView m, string? id) =>
        m.Get(id ?? "") is { Class: Class } e ? e
        : id == Builtin ? throw new CommandException("Lapin's rules stay as they are: duplicate them to change them.")
        : throw new CommandException("There is no such rule pack.");

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Rule pack", [], "#555555", Kind: "resource"));
        r.Service<IRuleSection>(NotationRuleSection.Instance);
        r.Service<IRuleCheck>(NotationRuleSection.Instance);

        // The packs: Lapin's, then the project's; which one the project uses; the sections this edition reads.
        r.Query("rules.list", (q, _) =>
        {
            var m = q.Model;
            var active = ActiveId(m);
            var stack = Stack(m);
            var items = new JsonArray((JsonNode)new JsonObject { ["id"] = Builtin, ["name"] = BuiltinName, ["builtin"] = true, ["active"] = active == Builtin });
            foreach (var e in m.OfClass(Class).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase))
                items.Add((JsonNode)new JsonObject
                {
                    ["id"] = e.Id, ["name"] = e.Name, ["builtin"] = false, ["active"] = active == e.Id, ["description"] = e.Str("description"), ["meta"] = MetaOf(e),
                    ["stacked"] = stack.Contains(e.Id) && stack.Count > 1, ["own"] = new JsonArray([.. ((e.Attrs["def"] as JsonObject) ?? new JsonObject()).Select(x => (JsonNode)x.Key)]),
                });
            return new JsonObject
            {
                ["items"] = items, ["active"] = active,
                ["stack"] = new JsonArray([.. stack.Select(x => (JsonNode)x)]),
                ["sections"] = new JsonArray(Sections(q.Services).Select(x => (JsonNode)new JsonObject { ["key"] = x.Key, ["label"] = x.Label }).ToArray()),
            };
        });

        // A pack whole (the project's by default), each section completed with Lapin's values.
        r.Query("rules.get", (q, a) =>
        {
            var id = (string?)a["id"] is { Length: > 0 } given ? given : ActiveId(q.Model);
            var def = Def(q.Model, q.Services, id) ?? throw new CommandException("There is no such rule pack.");
            var o = new JsonObject { ["id"] = id, ["name"] = id == Builtin ? BuiltinName : q.Model.Get(id)?.Name, ["builtin"] = id == Builtin, ["indicative"] = true };
            o["meta"] = id == Builtin ? new JsonObject() : MetaOf(q.Model.Get(id)!);
            // The sections the pack holds itself (Lapin's: all); one it leaves out is read from the packs under it.
            o["own"] = new JsonArray([.. (id == Builtin ? Sections(q.Services).Select(x => x.Key) : def.Select(x => x.Key)).Select(x => (JsonNode)x)]);
            var sections = new JsonObject();
            foreach (var s in Sections(q.Services))
                try { sections[s.Key] = s.Check(def[s.Key]); } catch (CommandException) { sections[s.Key] = s.Default; }
            o["sections"] = sections;
            o["defaults"] = new JsonObject(Sections(q.Services).Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Default.DeepClone())));
            return o;
        });

        // A pack of the project's: a copy of another (Lapin's too), or sections given; its name.
        r.Command("rules.create", "New rule pack", (ctx, a) =>
        {
            JsonObject def;
            string name;
            if ((string?)a["from"] is { Length: > 0 } from)
            {
                def = (JsonObject)(Def(ctx.Model, ctx.Services, from) ?? throw new CommandException("There is no such rule pack to copy.")).DeepClone();
                name = (string?)a["name"] is { Length: > 0 } n0 ? n0 : (from == Builtin ? BuiltinName : ctx.Model.Get(from)!.Name) + " copy";
            }
            else
            {
                def = Parse(ctx.Services, a["def"] ?? new JsonObject());
                name = (string?)a["name"] ?? "Rules";
            }
            var attrs = new JsonObject { ["def"] = def };
            if ((string?)a["description"] is { Length: > 0 } d) attrs["description"] = d;
            if ((string?)a["from"] is { Length: > 0 } src && src != Builtin && ctx.Model.Get(src) is { Class: Class } srcPack) PutMeta(attrs, MetaOf(srcPack));
            PutMeta(attrs, Meta(a, MetaOf(new Entity("", Class, "", attrs))));
            var e = new Entity(ctx.NewId(), Class, FreeName(ctx.Model, name.Trim()), attrs);
            ctx.Add(e);
            if (a["activate"] is JsonValue av && av.TryGetValue<bool>(out var act) && act) SetActive(ctx, e.Id);
            return new JsonObject { ["id"] = e.Id, ["name"] = e.Name };
        });

        // A pack's name, description or sections changed: {id, name?, description?, def? (whole), section?, values? (one section's)}.
        r.Command("rules.update", "Edit rule pack", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var attrs = e.CloneAttrs();
            var def = (attrs["def"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            if (a["def"] is JsonObject whole) def = Parse(ctx.Services, whole);
            if ((string?)a["section"] is { Length: > 0 } key)
            {
                var section = Sections(ctx.Services).FirstOrDefault(x => x.Key == key) ?? throw new CommandException($"No module of this edition reads the rules' „{key}”.");
                if (a["values"] is { } values) def[key] = Given(section, values); else def.Remove(key);
            }
            attrs["def"] = def;
            if (a.ContainsKey("description")) { if ((string?)a["description"] is { Length: > 0 } d) attrs["description"] = d; else attrs.Remove("description"); }
            if (MetaKeys.Any(a.ContainsKey)) PutMeta(attrs, Meta(a, MetaOf(e)));
            var name = (string?)a["name"] is { } n ? n.Trim() is { Length: > 0 } nn ? FreeName(ctx.Model, nn, e.Id) : throw new CommandException("A rule pack needs a name.") : null;
            ctx.Replace(e.With(name: name, attrs: attrs));
            return null;
        });

        r.Command("rules.delete", "Delete rule pack", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            if (Stack(ctx.Model).Contains(e.Id)) SetStack(ctx, [.. Stack(ctx.Model).Where(x => x != e.Id)]);
            ctx.Remove(e.Id);
            return null;
        });

        // The pack the project uses (Lapin's: none named).
        r.Command("rules.setActive", "Project rules", (ctx, a) =>
        {
            var id = (string?)a["id"] is { Length: > 0 } given ? given : Builtin;
            if (id != Builtin) Require(ctx.Model, id);
            SetActive(ctx, id);
            return null;
        });

        // The project's notation (Settings → Notation: each domain's preset and own texts) copied into a pack of the project's, as
        // its notation section (docs/plan-national-packs.md P1): how a pack's author writes `4-DB16` once and ships it. A project
        // with no notation of its own takes the section out (the pack then says nothing of notation). One undo step.
        r.Command("rules.notationFromProject", "Notation into rule pack", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var attrs = e.CloneAttrs();
            var def = (attrs["def"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            var notation = NotationRuleSection.Instance.Check(Spatial.Project(ctx.Model)?.Attrs[Notations.Key]?.DeepClone());
            if (notation.Count > 0) def[NotationRuleSection.SectionKey] = notation; else def.Remove(NotationRuleSection.SectionKey);
            attrs["def"] = def;
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject { ["domains"] = new JsonArray([.. notation.Select(x => (JsonNode)x.Key)]) };
        });

        // The packs the project reads, stacked bottom to top ({ids}: the project's packs; Lapin's is always under them): each value
        // from the topmost pack that has it (docs/plan-national-packs.md P3). One undo step.
        r.Command("rules.setStack", "Project rules", (ctx, a) =>
        {
            if (a["ids"] is not JsonArray given) throw new CommandException("Give the packs to stack, bottom to top: {ids: [...]}.");
            var ids = new List<string>();
            foreach (var x in given)
            {
                var id = (string?)x ?? "";
                if (id == Builtin) continue;
                Require(ctx.Model, id);
                if (!ids.Contains(id)) ids.Add(id);
            }
            if (ids.Count > MaxStack) throw new CommandException($"A project stacks at most {MaxStack} rule packs.");
            SetStack(ctx, ids);
            return null;
        });

        // The rules as the project reads them: the stack (bottom to top), every section merged and completed, and the pack each
        // value comes from ({section: {path: pack id}}; Lapin's for what no pack gives).
        r.Query("rules.effective", (q, _) =>
        {
            var m = q.Model;
            var sections = new JsonObject();
            var from = new JsonObject();
            foreach (var x in Sections(q.Services))
            {
                var done = Section(m, q.Services, x.Key);
                sections[x.Key] = done;
                from[x.Key] = new JsonObject(Origins(m, x.Key, done).Select(p => KeyValuePair.Create(p.Key, (JsonNode?)p.Value)));
            }
            var stack = Stack(m);
            return new JsonObject
            {
                ["stack"] = new JsonArray([.. stack.Prepend(Builtin).Select(id => (JsonNode)new JsonObject { ["id"] = id, ["name"] = NameOf(m, id), ["builtin"] = id == Builtin })]),
                ["sections"] = sections, ["from"] = from,
            };
        });

        // A pack as a .lapinrules file: its sections as the project reads them, marked indicative.
        r.Query("rules.export", (q, a) =>
        {
            var id = (string?)a["id"] is { Length: > 0 } given ? given : ActiveId(q.Model);
            var def = Def(q.Model, q.Services, id) ?? throw new CommandException("There is no such rule pack.");
            var name = id == Builtin ? BuiltinName : q.Model.Get(id)!.Name;
            var o = new JsonObject { ["name"] = name, ["indicative"] = true };
            if (id != Builtin && q.Model.Get(id)!.Str("description") is { Length: > 0 } desc) o["description"] = desc;
            if (id != Builtin) PutMeta(o, MetaOf(q.Model.Get(id)!));
            foreach (var (k, v) in Parse(q.Services, def)) o[k] = v?.DeepClone();
            return new JsonObject { ["text"] = LibraryFile.Write(Spec, o, LibraryFile.SourceOf(q.Model)).ToJsonString(new JsonSerializerOptions { WriteIndented = true }), ["file"] = name + ".lapinrules" };
        });

        // A .lapinrules file brought in as a pack of the project's (one of its name there: beside it as „Name (2)”), used at once when
        // asked. With `choices` ({name: both | update | skip}) or `all`, as every library import (LibraryMerge): one the same kept,
        // one of the same name kept both, updated in place (what uses it follows) or skipped.
        // catalogue description: A .lapinrules file brought in as a rule pack of the project, and used at once with activate: true; library.import brings it in without using it.
        r.Command("rules.import", "Import rule pack", (ctx, a) =>
        {
            var merge = a["choices"] is JsonObject || a["all"] is not null;
            var o = Import(ctx, (string?)a["text"] ?? "", a["choices"] as JsonObject, (string?)a["all"], merge);
            if (a["activate"] is JsonValue av && av.TryGetValue<bool>(out var act) && act && (string?)o["id"] is { } made) SetActive(ctx, made);
            return o;
        });

        r.Service<ILibraryFormat>(new LibraryFormat(Spec, (q, text) => [Row(q.Model, q.Services, Read(text))], (ctx, text, choices, all) => Import(ctx, text, choices, all, merge: true)));

        // The project checked against its rules: each module's findings.
        r.Query("rules.check", (q, _) =>
        {
            var findings = new List<RuleFinding>();
            foreach (var c in q.Services.All<IRuleCheck>())
                try { findings.AddRange(c.Check(q)); } catch (CommandException) { }
            return new JsonObject
            {
                ["pack"] = Stack(q.Model) is { Count: > 0 } st ? string.Join(" + ", st.Select(id => NameOf(q.Model, id))) : BuiltinName,
                ["findings"] = new JsonArray(findings.Select(f => (JsonNode)new JsonObject { ["module"] = f.Module, ["element"] = f.ElementId, ["severity"] = f.Severity, ["message"] = f.Message }).ToArray()),
            };
        });
    }

    public static LibraryFile.Spec Spec => LibraryFile.Of(FileFormat);

    static JsonObject Read(string text) => LibraryFile.Read(text, Spec).Root;

    static string NameIn(JsonObject file) => ((string?)file["name"])?.Trim() is { Length: > 0 } nm ? nm : "Rules";

    /// <summary>The pack of a file as the import preview shows it: new, the same as the project's of its name, or of the same name (keep both by default).</summary>
    static LibraryMerge.Row Row(IModelView m, IServices s, JsonObject file)
    {
        var name = NameIn(file);
        var mine = m.OfClass(Class).FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        var match = mine is null ? LibraryMerge.Match.New
            : JsonNode.DeepEquals(mine.Attrs["def"], Parse(s, file)) && mine.Str("description") == (string?)file["description"] && JsonNode.DeepEquals(MetaOf(mine), Meta(file)) ? LibraryMerge.Match.Same : LibraryMerge.Match.Name;
        return new LibraryMerge.Row(name, "rulePack", name, match, match == LibraryMerge.Match.Name ? ["rules"] : null);
    }

    /// <summary>
    /// A file's pack brought in: without <paramref name="merge"/>, always made (beside one of its name as „Name (2)”), as the
    /// command always did; with it, as its row's choice says. The pack's id (the project's when kept or skipped) and the counts.
    /// </summary>
    static JsonObject Import(ICommandContext ctx, string text, JsonObject? choices, string? all, bool merge)
    {
        var file = Read(text);
        var row = Row(ctx.Model, ctx.Services, file);
        var mine = ctx.Model.OfClass(Class).FirstOrDefault(e => string.Equals(e.Name, row.Name, StringComparison.OrdinalIgnoreCase));
        var tally = new LibraryMerge.Tally();
        var choice = !merge ? (mine is null && row.Name != BuiltinName ? LibraryMerge.Add : LibraryMerge.Both) : LibraryMerge.Decide(row, choices, all);
        string id;
        switch (choice)
        {
            case LibraryMerge.Same: tally.Kept++; id = mine!.Id; break;
            case LibraryMerge.Skip: tally.Skipped++; id = mine!.Id; break;
            case LibraryMerge.Update:
            {
                var attrs = mine!.CloneAttrs();
                attrs["def"] = Parse(ctx.Services, file);
                if ((string?)file["description"] is { Length: > 0 } d) attrs["description"] = d; else attrs.Remove("description");
                PutMeta(attrs, Meta(file));
                ctx.Replace(mine.With(attrs: attrs));
                tally.Updated++;
                id = mine.Id;
                break;
            }
            default:
            {
                var taken = ctx.Model.OfClass(Class).Select(e => e.Name).Append(BuiltinName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var name = taken.Contains(row.Name) ? LibraryMerge.FreeName(taken.Contains, row.Name) : row.Name;
                var e = new Entity(ctx.NewId(), Class, name, new JsonObject { ["def"] = Parse(ctx.Services, file) });
                if ((string?)file["description"] is { Length: > 0 } d) e.Attrs["description"] = d;
                PutMeta(e.Attrs, Meta(file));
                ctx.Add(e);
                tally.Added++;
                if (name != row.Name) tally.Renamed.Add(name);
                id = e.Id;
                break;
            }
        }
        var o = tally.ToJson();
        o["id"] = id;
        o["name"] = ctx.Model.Get(id)!.Name;
        return o;
    }

    static void SetActive(ICommandContext ctx, string id) => SetStack(ctx, id == Builtin ? [] : [id]);

    /// <summary>
    /// The project's stack written: none, Lapin's alone; one pack, <c>rulePack</c> alone (as every project before stacks); more,
    /// <c>rulePacks</c> bottom to top and the top one in <c>rulePack</c> too, which a build that knows no stacks reads.
    /// </summary>
    static void SetStack(ICommandContext ctx, IReadOnlyList<string> ids)
    {
        var p = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var attrs = p.CloneAttrs();
        attrs.Remove(StackKey);
        if (ids.Count == 0) attrs.Remove(Key); else attrs[Key] = ids[^1];
        if (ids.Count > 1) attrs[StackKey] = new JsonArray([.. ids.Select(x => (JsonNode)x)]);
        ctx.Replace(p.With(attrs: attrs));
    }

    // ------------------------------------------------------------ for sections

    /// <summary>A number of a section: given, a finite number within [min, max]; absent: the default's.</summary>
    public static double Num(JsonObject given, JsonObject fallback, string key, double min, double max, string label)
    {
        if (given[key] is not { } v) return Json.Number(fallback[key]) ?? min;
        var n = Json.Number(v) ?? throw new CommandException($"{label} is a number.");
        return double.IsFinite(n) && n >= min && n <= max ? n : throw new CommandException($"{label} is between {min} and {max}.");
    }
}
