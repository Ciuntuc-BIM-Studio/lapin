using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// The Parts editor window's way back into the project (docs/plan-parts-editor-window.md §5, decisions 5301–5302; P1, done fully in P4):
/// a part edited in a part document of its own is loaded into the project by its file's text. <c>studio.partState</c> says what the
/// project's copy is now (its hash, to tell whether it changed while the window was open); <c>studio.loadPartPreview</c> says what Load
/// would do, the model left as it is; <c>studio.loadPart</c> does it, one undo step of the project.
/// <para>What Load does (§5.2–5.4): it finds the project's part by <c>typeId</c>, else by the file's <c>key</c> (its identity, so a part
/// renamed in the editor still updates its own placed parts), else by name; none, a new part. It replaces that part's definition in
/// place (its placed parts rebuilt, ids and GlobalIds kept). Each placed part's own values and size follow the part document's rename
/// log (<see cref="Note"/>): a parameter renamed carries the value to its new key, one removed drops it, a size renamed follows, a size
/// removed lets go of it (its own values kept, the defaults for the rest). Against the new definition, a value of a parameter gone,
/// made derived or the part's (a type parameter) is dropped, one of a kind changed converted or dropped, one out of a new range kept
/// and listed; a placed part that would not build is listed with why. The resources the file carries (types, layer sets, materials)
/// are merged by the rules of a project's types (<see cref="TypePacks.Merge"/>): the project's own, by GlobalId or name, reused when
/// the same; one that differs is listed, and kept as the project has it unless the user chooses to bring the part's beside it
/// („Name (2)”), the part then naming that one.</para>
/// </summary>
public static class PartLoad
{
    /// <summary>The hash a part document keeps of the definition it came from (its <c>base</c>): SHA-256 of the definition's canonical JSON, lowercase hex.</summary>
    public static string Hash(JsonObject? def) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalJson.Text(def))));

    // ------------------------------------------------------------ the rename log (§5.3)

    /// <summary>On a part document's part type: the renames and removals of its parameters and sizes, in order: <c>[{id, what, from, to?}]</c>.</summary>
    public const string LogAttr = "partLog";
    public const string Param = "param", Size = "size";

    /// <summary>
    /// A parameter or a size renamed (<paramref name="to"/>) or removed (null) noted in the part document's log, in the same undo step as
    /// the command, so undo takes it back too. Nothing is noted in a project: only the part a part document edits keeps a log.
    /// </summary>
    internal static void Note(ICommandContext ctx, Entity type, string what, string from, string? to)
    {
        if (PartPlaneViews.DocumentPart(ctx.Model) is not { } doc || doc.Type.Id != type.Id || ctx.Model.Get(type.Id) is not { } now) return;
        var attrs = now.CloneAttrs();
        var log = attrs[LogAttr] as JsonArray ?? (JsonArray)(attrs[LogAttr] = new JsonArray());
        var entry = new JsonObject { ["id"] = ctx.NewId(), ["what"] = what, ["from"] = from };
        if (to != null) entry["to"] = to;
        log.Add((JsonNode)entry);
        ctx.Replace(now.With(attrs: attrs));
    }

    /// <summary>The log of a part document's part (empty elsewhere).</summary>
    public static JsonArray LogOf(Entity? type) => type?.Attrs[LogAttr] as JsonArray ?? [];

    // ------------------------------------------------------------ the project's copy

    /// <summary>{id} → {exists: false} or {exists: true, name, hash, uses, key}: the project's part as it stands now.</summary>
    static JsonNode State(IQueryContext q, JsonObject a)
    {
        if (q.Model.Get((string?)a["id"] ?? "") is not { Class: Parts.TypeClass } e || Parts.DefOf(e) is not { } def) return new JsonObject { ["exists"] = false };
        return new JsonObject { ["exists"] = true, ["name"] = e.Name, ["hash"] = Hash(def), ["uses"] = Parts.Uses(q.Model, e), ["key"] = Parts.KeyOf(e) };
    }

    // ------------------------------------------------------------ what Load would do

    sealed record Change(Entity Placed, JsonObject Attrs);

    sealed record Plan(Entity? Target, bool Missing, string Name, string? Key, JsonObject Def, List<Change> Changes, JsonObject Report,
        TypePacks.Pack? Pack, TypePacks.Choices Choices);

    static bool Flag(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    static JsonObject? ParamOf(JsonObject def, string key) =>
        PartParams.ParamsOf(def).FirstOrDefault(p => string.Equals((string?)p["key"], key, StringComparison.OrdinalIgnoreCase));

    static string? KeyIn(JsonObject o, string key) => o.Select(kv => kv.Key).FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));

    /// <summary>The counts of a report's lists, by what they are counted by, in the order first met.</summary>
    sealed class Counts
    {
        readonly List<(string A, string? B)> _order = [];
        readonly Dictionary<(string, string?), int> _n = [];
        public void Add(string a, string? b = null) { if (!_n.TryGetValue((a, b), out var n)) _order.Add((a, b)); _n[(a, b)] = n + 1; }
        public JsonArray Json(string a, string b) =>
            [.. _order.Select(k => (JsonNode)new JsonObject { [a] = k.A, [b] = k.B, ["count"] = _n[k] })];
        public JsonArray Json(string a) => [.. _order.Select(k => (JsonNode)new JsonObject { [a] = k.A, ["count"] = _n[k] })];
        public int Count => _order.Count;
    }

    static JsonObject ReadFile(string? text)
    {
        if (text == null) throw new CommandException("The part's file text is missing.");
        try { return LibraryFile.Read(text, LibraryFile.Of(Parts.FileFormat), Families.FileFormat).Root; }
        catch (CommandException e) when (!e.Message.Contains("newer", StringComparison.Ordinal)) { throw new CommandException("That is not a part file (.lapinpart or .lapinfamily)."); }
    }

    /// <summary>
    /// The resources' choices as given (<c>{"type:ref" | "material:name": rename | keep}</c>); every conflict not chosen keeps the
    /// project's. Keep is the default: nothing of the project's changes unless asked.
    /// </summary>
    internal static TypePacks.Choices ChoicesOf(JsonObject? given, List<TypePacks.Conflict> materials, List<TypePacks.Conflict> types)
    {
        string Word(string key) => given?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "keep";
        var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var t = new Dictionary<string, string>();
        foreach (var c in materials)
            m[c.Name] = Word("material:" + c.Name) switch { "rename" or LibraryMerge.Both => LibraryMerge.Both, "keep" or LibraryMerge.Keep => LibraryMerge.Keep, var x => throw new CommandException($"„{x}” is not a choice for „{c.Name}” (rename or keep).") };
        foreach (var c in types)
            t[c.Key] = Word("type:" + c.Key) switch { "rename" or LibraryMerge.Both => LibraryMerge.Both, "keep" or LibraryMerge.Skip => LibraryMerge.Skip, var x => throw new CommandException($"„{x}” is not a choice for „{c.Name}” (rename or keep).") };
        return new TypePacks.Choices(m, t);
    }

    /// <summary>
    /// What Load would do with <c>{text, typeId?, asNew?, renames?: [{what: param | size, from, to?}], resources?: {…}}</c>, worked out on
    /// the model as it is (nothing changed). The report (§5.4):
    /// <c>{name, target: {id, name, hash, uses} | null, missing?, added, placed, values: {carried: [{from, to, count}], dropped: [{key,
    /// why: removed | gone | derived | type | kind, count}]}, sizes: {renamed: [{from, to, count}], removed: [{name, count}]},
    /// outOfRange: [{id, name, key, problem}], notBuilding: [{id, name, reason}], resources: {conflicts: [{key, class, name, differs,
    /// choice: keep | rename}], added: [{class, name}]}, lossy}</c>. <c>lossy</c>: anything dropped, let go, out of range, not building,
    /// or a resource in conflict: what the editor shows before loading.
    /// </summary>
    static Plan Work(IModelView m, IServices services, JsonObject a)
    {
        var file = ReadFile((string?)a["text"]);
        var name = ((string?)file["name"])?.Trim() is { Length: > 0 } n ? n : "Part";
        var key = (string?)file["key"] is { Length: > 0 } fk ? fk : null;
        var def = Parts.Sketched(Parts.Check(file["def"]));
        var asNew = a["asNew"] is JsonValue nv && nv.TryGetValue<bool>(out var b) && b;
        Entity? target = null;
        var missing = false;
        if (!asNew)
        {
            if ((string?)a["typeId"] is { Length: > 0 } typeId)
            {
                target = m.Get(typeId) is { Class: Parts.TypeClass } t && Parts.DefOf(t) != null ? t : null;
                missing = target == null;
            }
            else target = Parts.OfKey(m, key) ?? m.OfClass(Parts.TypeClass).FirstOrDefault(e => Parts.DefOf(e) != null && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        }
        PartBodies.Use(services);
        var changes = new List<Change>();
        var carried = new Counts();
        var dropped = new Counts();
        var sizesRenamed = new Counts();
        var sizesRemoved = new Counts();
        var outOfRange = new JsonArray();
        var notBuilding = new JsonArray();
        var renames = (a["renames"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(r => ((string?)r["what"], (string?)r["from"], (string?)r["to"])).Where(r => r.Item2 is { Length: > 0 }).ToList();
        if (target != null && Parts.DefOf(target) is { } oldDef)
        {
            var built = new Dictionary<string, string?>();
            foreach (var placed in m.RelatedOf(target.Id, IfcClass.RelDefinesByType).Where(Parts.IsInstance).ToList())
            {
                var own = placed.Attrs["values"] is JsonObject had ? (JsonObject)had.DeepClone() : [];
                // Each value's key as the project names it now, for telling what became of it.
                var origin = own.ToDictionary(kv => kv.Key, kv => kv.Key, StringComparer.OrdinalIgnoreCase);
                var size = placed.Str("size");
                // Told by the name the project has it under.
                var sizeWas = size;
                foreach (var (what, from, to) in renames)
                {
                    if (what == Size)
                    {
                        if (size == null || !string.Equals(size, from, StringComparison.OrdinalIgnoreCase)) continue;
                        size = to;
                        if (to == null) sizesRemoved.Add(sizeWas!);
                        continue;
                    }
                    if (KeyIn(own, from!) is not { } k) continue;
                    var v = own[k]?.DeepClone();
                    var was = origin[k];
                    own.Remove(k); origin.Remove(k);
                    if (to == null) { dropped.Add(was, "removed"); continue; }
                    own[to] = v; origin[to] = was;
                }
                // Against the new definition.
                foreach (var k in own.Select(kv => kv.Key).ToList())
                {
                    var p = ParamOf(def, k);
                    string? why = p == null ? "gone" : PartParams.IsDerived(p) ? "derived" : !PartParams.IsInstance(p) ? "type" : null;
                    if (why == null && ParamOf(oldDef, origin[k]) is { } before && ((string?)before["kind"] ?? "length") != ((string?)p!["kind"] ?? "length"))
                    {
                        if (PartParams.Convert(own[k], (string?)p["kind"] ?? "length") is { } converted) own[k] = converted;
                        else why = "kind";
                    }
                    if (why != null) { own.Remove(k); dropped.Add(origin[k], why); continue; }
                    if (Json.Number(own[k]) is { } x && PartParams.OutOfBounds(p!, x) is { } problem)
                        outOfRange.Add((JsonNode)new JsonObject { ["id"] = placed.Id, ["name"] = placed.Name, ["key"] = k, ["problem"] = problem });
                }
                foreach (var k in own.Select(kv => kv.Key))
                    if (!string.Equals(k, origin[k], StringComparison.OrdinalIgnoreCase)) carried.Add(origin[k], k);
                if (size != null && Parts.SizeOf(def, size) == null) { sizesRemoved.Add(sizeWas!); size = null; }
                if (size != null && !string.Equals(size, sizeWas, StringComparison.OrdinalIgnoreCase)) sizesRenamed.Add(sizeWas!, size);
                var attrs = placed.CloneAttrs();
                if (own.Count == 0) attrs.Remove("values"); else attrs["values"] = own;
                if (size == null) attrs.Remove("size"); else attrs["size"] = size;
                if (!JsonNode.DeepEquals(attrs, placed.Attrs)) changes.Add(new Change(placed, attrs));
                // Whether it builds with the new definition: once per set of values.
                var then = placed.With(attrs: attrs);
                var follow = Parts.Followed(m, def, then);
                var ownThen = Parts.OwnOf(def, then);
                var sig = CanonicalJson.Text(new JsonObject { ["o"] = ownThen?.DeepClone(), ["f"] = follow?.DeepClone() });
                if (!built.TryGetValue(sig, out var reason))
                {
                    var one = PartFlex.One(def, size, ownThen, build: true, follow);
                    built[sig] = reason = Flag(one["ok"]) ? null : (string?)one["reason"] ?? "It does not build.";
                }
                if (reason != null) notBuilding.Add((JsonNode)new JsonObject { ["id"] = placed.Id, ["name"] = placed.Name, ["reason"] = reason });
            }
        }
        // The resources the file carries, set against the project's.
        var pack = TypePacks.PackOf(file["resources"]);
        var (materialConflicts, typeConflicts) = pack != null ? TypePacks.Conflicts(m, pack, keepIds: true) : ([], []);
        var choices = ChoicesOf(a["resources"] as JsonObject, materialConflicts, typeConflicts);
        var conflicts = new JsonArray();
        foreach (var c in typeConflicts)
            conflicts.Add((JsonNode)new JsonObject { ["key"] = "type:" + c.Key, ["class"] = c.Class, ["name"] = c.Name, ["differs"] = new JsonArray([.. c.Differs.Select(d => (JsonNode)d)]), ["choice"] = choices.Types[c.Key] == LibraryMerge.Both ? "rename" : "keep" });
        foreach (var c in materialConflicts)
            conflicts.Add((JsonNode)new JsonObject { ["key"] = "material:" + c.Name, ["class"] = c.Class, ["name"] = c.Name, ["differs"] = new JsonArray([.. c.Differs.Select(d => (JsonNode)d)]), ["choice"] = choices.Material(c.Name) == LibraryMerge.Both ? "rename" : "keep" });
        var newResources = new JsonArray();
        foreach (var t in pack?.Types ?? [])
            if (TypePacks.SameId(m, t) == null && !m.OfClass(t.Class).Any(e => string.Equals(e.Name, t.Name, StringComparison.OrdinalIgnoreCase)))
                newResources.Add((JsonNode)new JsonObject { ["class"] = t.Class, ["name"] = t.Name });
        foreach (var r in (pack?.Resources ?? []).Where(x => x.Class == IfcClass.Material).DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            if (Materials.Find(m, r.Name) == null) newResources.Add((JsonNode)new JsonObject { ["class"] = r.Class, ["name"] = r.Name });

        var report = new JsonObject
        {
            ["name"] = name,
            ["target"] = target == null ? null : new JsonObject { ["id"] = target.Id, ["name"] = target.Name, ["hash"] = Hash(Parts.DefOf(target)), ["uses"] = Parts.Uses(m, target) },
            ["added"] = target == null,
            ["placed"] = target == null ? 0 : Parts.Uses(m, target),
            ["values"] = new JsonObject { ["carried"] = carried.Json("from", "to"), ["dropped"] = dropped.Json("key", "why") },
            ["sizes"] = new JsonObject { ["renamed"] = sizesRenamed.Json("from", "to"), ["removed"] = sizesRemoved.Json("name") },
            ["outOfRange"] = outOfRange,
            ["notBuilding"] = notBuilding,
            ["resources"] = new JsonObject { ["conflicts"] = conflicts, ["added"] = newResources },
            ["lossy"] = dropped.Count > 0 || sizesRemoved.Count > 0 || outOfRange.Count > 0 || notBuilding.Count > 0 || conflicts.Count > 0,
        };
        if (missing) report["missing"] = true;
        return new Plan(target, missing, name, key, def, changes, report, pack, choices);
    }

    /// <summary><c>studio.loadPartPreview</c>: what <c>studio.loadPart</c> would do with the same arguments (the report of <see cref="Work"/>). A query: nothing is changed.</summary>
    static JsonNode Preview(IQueryContext q, JsonObject a) => Work(q.Model, q.Services, a).Report;

    /// <summary>
    /// <c>studio.loadPart {text, typeId?, asNew?, renames?, resources?}</c> → the report, with <c>{id, name, key, updated, added, hash}</c>:
    /// the part file's part loaded, one undo step. With <c>typeId</c> naming a part of the project that is gone, refused (the caller asks
    /// first: <c>studio.partState</c>). <c>asNew</c>: a new part whatever the project has, „Name (2)” when the name is taken, with an
    /// identity of its own.
    /// </summary>
    static JsonNode? Load(ICommandContext ctx, JsonObject a)
    {
        var plan = Work(ctx.Model, ctx.Services, a);
        if (plan.Missing) throw new CommandException($"„{plan.Name}” is no longer in the project: load it as a new part.");
        var def = plan.Def;
        if (plan.Pack != null)
        {
            var (_, _, map, names) = TypePacks.Merge(ctx, plan.Pack, plan.Choices);
            def = (JsonObject)TypePacks.MapRefs(def, map, names)!;
        }
        var taken = ctx.Model.OfClass(Parts.TypeClass).ToList();
        var o = (JsonObject)plan.Report.DeepClone();
        if (plan.Target is { } mine)
        {
            foreach (var c in plan.Changes) ctx.Replace(ctx.Model.Get(c.Placed.Id)!.With(attrs: c.Attrs));
            var free = !taken.Any(e => e.Id != mine.Id && string.Equals(e.Name, plan.Name, StringComparison.OrdinalIgnoreCase));
            Parts.Update(ctx, new JsonObject { ["def"] = def, ["name"] = free ? plan.Name : null }, mine);
            var now = ctx.Model.Get(mine.Id)!;
            o["id"] = mine.Id; o["name"] = now.Name; o["key"] = Parts.KeyOf(now);
            o["updated"] = Parts.Uses(ctx.Model, now); o["added"] = false; o["hash"] = Hash(Parts.DefOf(now));
            return o;
        }
        var names2 = taken.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var attrs = new JsonObject { ["def"] = def };
        // Not found in the project: it keeps the identity it came with. Loaded as a new part beside its own: an identity of its own.
        if (!(a["asNew"] is JsonValue anv && anv.TryGetValue<bool>(out var an) && an) && plan.Key != null && Parts.OfKey(ctx.Model, plan.Key) == null && ctx.Model.Get(plan.Key) == null) attrs[Parts.KeyAttr] = plan.Key;
        var added = new Entity(ctx.NewId(), Parts.TypeClass, names2.Contains(plan.Name) ? LibraryMerge.FreeName(names2.Contains, plan.Name) : plan.Name, attrs);
        ctx.Add(added);
        o["id"] = added.Id; o["name"] = added.Name; o["key"] = Parts.KeyOf(added);
        o["updated"] = 0; o["added"] = true; o["hash"] = Hash(def);
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("partState", State);
        r.Query("loadPartPreview", Preview);
        r.Command("loadPart", "Load part into project", Load);
    }
}
