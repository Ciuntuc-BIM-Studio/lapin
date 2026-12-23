using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What a notebook cell's last run made (docs/plan-python-notebook-2.md §1.3, decision 3502): per notebook (its key, the
/// Script panel's <c>project:&lt;name&gt;</c> or <c>mine:&lt;name&gt;</c>) and cell (its id), one <see cref="Class"/> entity
/// holding the GlobalIds the run created with their class and a hash of each as the run left it, and, for the elements it
/// changed but did not create, their values before (an inverse diff) with the hash of each as the run left it; the run's
/// code's SHA-256 and when it ran. Run again, the cell deletes what it made, puts the values back, runs, and gives its new
/// elements the old ids (<see cref="Session"/>, <c>doc.begin {outputs}</c>).
/// <para>
/// A project entity, not a property set on the elements (the user's answer of 15.12.2026): nothing of it reaches an IFC
/// export. A notebook that is not one of the project's scripts (a loose <c>.py</c>, a new one) keeps it for the session
/// only: its entity is marked <see cref="SessionOnlyKey"/>, which the package does not write.
/// </para>
/// Being in the model, it goes with the run's undo step: Undo brings back the record of the run before with its elements.
/// </summary>
/// <summary>
/// What a module keeps of its own in the model and builds again in place, keeping the GlobalIds (decision 3895): a shell, the
/// house it built and its group. A notebook cell that made or changed such an entity through its owner (<c>createShell</c>,
/// <c>applyShell</c>) does not record it as its output (<see cref="ScriptOutputs"/>): run again, the cell leaves it where it is
/// rather than deleting it (which the owner may refuse, as the shell's guard does), the notebook finds it again by name, and the
/// owner's own build updates it. Whatever else the cell made is replaced as before.
/// </summary>
public interface IScriptOutputOwner
{
    /// <summary>Whether <paramref name="e"/> is the module's own, built again in place by it.</summary>
    bool Owns(IModelView m, Entity e);
}

public static class ScriptOutputs
{
    public const string Class = "LapinScriptOutputs";

    /// <summary>An entity that is not written into the package (<c>LapinPackage.SessionOnlyKey</c> is the same key).</summary>
    public const string SessionOnlyKey = "sessionOnly";

    public const int MaxSource = 300, MaxCell = 100, MaxCells = 500;

    /// <summary>An element the run created: its id, its class and its hash as the run left it.</summary>
    /// <summary>An entity a run made: its id, its class when made, its hash now, and its key when made (<see cref="IdReuse.Key"/>; none in a record written before decision 4330).</summary>
    public sealed record Made(string Id, string Class, string Hash, string? Key = null);

    /// <summary>An element the run changed but did not create: its hash as the run left it and what it was before (name, type, attributes).</summary>
    public sealed record Changed(string Id, string Hash, JsonObject Before);

    /// <summary>One cell's record.</summary>
    public sealed record Record(string Source, string Cell, bool Append, string? Sha256, string? At, IReadOnlyList<Made> Created, IReadOnlyList<Changed> Changes);

    /// <summary>A cell of a run: its id, whether it adds to what it made (<c># %% append</c>) or replaces it, its code's SHA-256.</summary>
    public sealed record CellSpec(string Id, bool Append, string? Sha256);

    /// <summary>What <c>doc.begin {outputs}</c> carries: the notebook, its cells in the order they run, and whether elements changed by hand since are kept.</summary>
    public sealed record RunSpec(string Source, IReadOnlyList<CellSpec> Cells, bool Keep);

    /// <summary>Whether a notebook's record is kept in the project (its own scripts) or for the session only.</summary>
    public static bool Persists(string source) => source.StartsWith("project:", StringComparison.Ordinal);

    /// <summary>
    /// <c>{source, cells: [{id, mode?, sha256?}] | cell, mode?, sha256?, keep?}</c> read and checked: a notebook key of at most
    /// <see cref="MaxSource"/> characters, cell ids of at most <see cref="MaxCell"/>, each once.
    /// </summary>
    public static RunSpec Parse(JsonObject p)
    {
        var source = ((string?)p["source"])?.Trim() is { Length: > 0 and <= MaxSource } s ? s : throw new CommandException("A cell's run names its notebook.");
        var cells = new List<CellSpec>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(JsonNode? id, JsonNode? mode, JsonNode? sha)
        {
            var cell = ((string?)id)?.Trim() is { Length: > 0 and <= MaxCell } c ? c : throw new CommandException("A notebook cell has an id.");
            if (!seen.Add(cell)) throw new CommandException($"The cell „{cell}” is in the run twice.");
            var m = (string?)mode ?? "replace";
            if (m is not ("replace" or "append")) throw new CommandException("A cell's run replaces what it made, or appends to it.");
            cells.Add(new(cell, m == "append", (string?)sha is { Length: 64 } h ? h.ToLowerInvariant() : null));
        }
        if (p["cells"] is JsonArray list)
        {
            if (list.Count > MaxCells) throw new CommandException($"A run has at most {MaxCells} cells.");
            foreach (var n in list)
                if (n is JsonObject o) Add(o["id"], o["mode"], o["sha256"]);
                else Add(n, null, null);
        }
        else if (p["cell"] is { } one) Add(one, p["mode"], p["sha256"]);
        if (cells.Count == 0) throw new CommandException("A cell's run names its cell.");
        var keep = p["keep"] is JsonValue kv && kv.TryGetValue<bool>(out var k) && k;
        return new(source, cells, keep);
    }

    /// <summary>Whether a module keeps <paramref name="e"/> and builds it again in place (<see cref="IScriptOutputOwner"/>): never a cell's output.</summary>
    public static bool Owned(IServices? services, IModelView m, Entity? e) =>
        e != null && services != null && services.All<IScriptOutputOwner>() is { Count: > 0 } owners && owners.Any(o => o.Owns(m, e));

    /// <summary>An entity's state as a short hash (its class, name, type and attributes): what tells whether someone changed it since.</summary>
    public static string Hash(Entity e)
    {
        var text = new StringBuilder().Append(e.Class).Append('\0').Append(e.Name).Append('\0').Append(e.PredefinedType).Append('\0').Append(e.Attrs.ToJsonString()).ToString();
        return Hashes.Sha256Hex(text)[..16];
    }

    /// <summary>What an element was before (its name, type and attributes), as a record keeps it.</summary>
    public static JsonObject BeforeOf(Entity e)
    {
        var o = new JsonObject { ["name"] = e.Name, ["attrs"] = e.Attrs.DeepClone() };
        if (e.PredefinedType != null) o["type"] = e.PredefinedType;
        return o;
    }

    /// <summary><paramref name="now"/> as <paramref name="before"/> had it.</summary>
    public static Entity Restored(Entity now, JsonObject before) =>
        new(now.Id, now.Class, (string?)before["name"] ?? now.Name, before["attrs"] is JsonObject a ? (JsonObject)a.DeepClone() : [], (string?)before["type"]);

    /// <summary>Whether <paramref name="e"/> is as <paramref name="before"/> describes it.</summary>
    public static bool Same(Entity e, JsonObject before) =>
        e.Name == ((string?)before["name"] ?? e.Name) && e.PredefinedType == (string?)before["type"] && JsonNode.DeepEquals(e.Attrs, before["attrs"]);

    /// <summary>The records of <paramref name="source"/> (every cell's), or of one cell.</summary>
    public static IEnumerable<Entity> Of(IModelView m, string source, string? cell = null) =>
        m.OfClass(Class).Where(e => e.Str("source") == source && (cell == null || e.Str("cell") == cell));

    public static Entity? Find(IModelView m, string source, string cell) => Of(m, source, cell).FirstOrDefault();

    public static Record Read(Entity e)
    {
        var created = new List<Made>();
        foreach (var n in e.Attrs["created"] as JsonArray ?? [])
            if (n is JsonArray { Count: >= 3 } a && (string?)a[0] is { } id && (string?)a[1] is { } cls) created.Add(new(id, cls, (string?)a[2] ?? "", a.Count > 3 ? (string?)a[3] : null));
        var changes = new List<Changed>();
        foreach (var n in e.Attrs["changed"] as JsonArray ?? [])
            if (n is JsonObject o && (string?)o["id"] is { } id && o["before"] is JsonObject b) changes.Add(new(id, (string?)o["hash"] ?? "", b));
        return new(e.Str("source") ?? "", e.Str("cell") ?? "", e.Str("mode") == "append", e.Str("sha256"), e.Str("at"), created, changes);
    }

    public static JsonObject Attrs(Record r)
    {
        var o = new JsonObject
        {
            ["source"] = r.Source, ["cell"] = r.Cell, ["mode"] = r.Append ? "append" : "replace",
            ["created"] = new JsonArray([.. r.Created.Select(c => (JsonNode)(c.Key is { } k ? new JsonArray(c.Id, c.Class, c.Hash, k) : new JsonArray(c.Id, c.Class, c.Hash)))]),
            ["changed"] = new JsonArray([.. r.Changes.Select(c => (JsonNode)new JsonObject { ["id"] = c.Id, ["hash"] = c.Hash, ["before"] = c.Before.DeepClone() })]),
        };
        if (r.Sha256 != null) o["sha256"] = r.Sha256;
        if (r.At != null) o["at"] = r.At;
        if (!Persists(r.Source)) o[SessionOnlyKey] = true;
        return o;
    }

    /// <summary>A record's name, as the project browser would show it: the notebook and the cell.</summary>
    public static string NameOf(string source, string cell) => $"{source} · {cell}";

    /// <summary>
    /// What the cells' last runs made that was changed by another step since (moved, renamed, edited by hand): replacing it
    /// would lose that, so the interface asks first (Replace / Keep mine / Stop). Each <c>{id, class, name, cell}</c>.
    /// </summary>
    /// <param name="services">The modules' services: what a module owns (<see cref="Owned"/>, a record written before decision 3895) is not asked about.</param>
    public static JsonArray Edited(IModelView m, string source, IEnumerable<string> cells, IServices? services = null)
    {
        var list = new JsonArray();
        foreach (var cell in cells)
            if (Find(m, source, cell) is { } e)
                foreach (var made in Read(e).Created)
                    if (m.Get(made.Id) is { } now && Hash(now) != made.Hash && !Owned(services, m, now))
                        list.Add((JsonNode)new JsonObject { ["id"] = now.Id, ["class"] = now.Class, ["name"] = now.Name, ["cell"] = cell });
        return list;
    }

    /// <summary>
    /// <c>scripting.cellOutputs</c>: what a cell's last run made, as it is now: <c>{source, cell, ids (still in the model),
    /// gone (how many no longer are), edited (ids changed since), changed (ids of others' elements it changed), sha256, at,
    /// mode}</c>; <c>ids: []</c> when it has no record.
    /// </summary>
    /// <param name="element">Which classes count as elements to select (not types or resources); null: every class.</param>
    /// <param name="services">The modules' services: what a module owns (<see cref="Owned"/>) is left out.</param>
    public static JsonObject Describe(IModelView m, string source, string cell, Func<string, bool>? element = null, IServices? services = null)
    {
        var o = new JsonObject { ["source"] = source, ["cell"] = cell };
        if (Find(m, source, cell) is not { } e)
        {
            o["ids"] = new JsonArray();
            o["gone"] = 0;
            o["edited"] = new JsonArray();
            o["changed"] = new JsonArray();
            return o;
        }
        var r = Read(e);
        var ids = new JsonArray();
        var edited = new JsonArray();
        var gone = 0;
        foreach (var made in r.Created)
        {
            if (m.Get(made.Id) is not { } now) { gone++; continue; }
            if (element != null && !element(now.Class)) continue;
            if (Owned(services, m, now)) continue;
            ids.Add((JsonNode)made.Id);
            if (Hash(now) != made.Hash) edited.Add((JsonNode)made.Id);
        }
        o["ids"] = ids;
        o["gone"] = gone;
        o["edited"] = edited;
        o["changed"] = new JsonArray([.. r.Changes.Where(c => m.Get(c.Id) is { } e && !Owned(services, m, e)).Select(c => (JsonNode)c.Id)]);
        o["mode"] = r.Append ? "append" : "replace";
        if (r.Sha256 != null) o["sha256"] = r.Sha256;
        if (r.At != null) o["at"] = r.At;
        return o;
    }

    /// <summary><c>scripting.madeBy {id}</c>: the notebook and cell whose last run made the element (<c>{source, cell, script}</c>), null when none.</summary>
    /// <param name="services">The modules' services: what a module owns (<see cref="Owned"/>) is its own, made by no cell.</param>
    public static JsonObject? MadeBy(IModelView m, string id, IServices? services = null)
    {
        if (Owned(services, m, m.Get(id))) return null;
        foreach (var e in m.OfClass(Class))
            if (e.Attrs["created"] is JsonArray a && a.Any(n => n is JsonArray x && x.Count > 0 && (string?)x[0] == id))
            {
                var source = e.Str("source") ?? "";
                var colon = source.IndexOf(':');
                return new JsonObject { ["source"] = source, ["cell"] = e.Str("cell"), ["script"] = colon >= 0 ? source[(colon + 1)..] : source };
            }
        return null;
    }
}
