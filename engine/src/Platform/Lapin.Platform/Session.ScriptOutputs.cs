using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A notebook cell run again replaces what its last run made, in its one step (docs/plan-python-notebook-2.md §1.3,
/// decision 3502). <c>doc.begin {label, outputs: {source, cells | cell, mode?, keep?}}</c> opens the step as any begin,
/// then, inside it: (1) deletes what each replacing cell's last run created and is still in the model; (2) puts back the
/// values it changed on other elements where nobody changed them since (the others are kept and listed); and gets the
/// old ids ready (<see cref="History.Reuse"/>) so that (3) what the run creates (4) takes them, each the id of the old
/// entity made at the same step (the same key, else the n-th of its class made, decision 4330). <c>doc.cell {cell}</c> marks where the next cell of a Run all begins. <c>doc.commit</c>
/// records, from the step's own changes, what each cell made (<see cref="ScriptOutputs"/>), then keeps the step: one
/// undo step, so Undo brings back the previous result with its record. A rollback leaves everything as it was.
/// </summary>
public sealed partial class Session
{
    /// <summary>The cell run going on in the open step, null when the step is not a notebook cell's.</summary>
    sealed class CellRun(ScriptOutputs.RunSpec spec)
    {
        public ScriptOutputs.RunSpec Spec { get; } = spec;
        /// <summary>What step (1) deleted (with what it took with it).</summary>
        public HashSet<string> Deleted { get; } = new(StringComparer.Ordinal);
        /// <summary>What step (2) put back: the cell whose record it came from and the value put back (the element's before any of that cell's runs).</summary>
        public Dictionary<string, (string Cell, JsonObject Before)> Restored { get; } = new(StringComparer.Ordinal);
        /// <summary>Elements changed by hand since and kept (Keep mine): left out of the cells' records.</summary>
        public HashSet<string> KeptEdited { get; } = new(StringComparer.Ordinal);
        /// <summary>Where each cell of a Run all began, as a count of the entities the step had touched (<see cref="History.StepEntityCount"/>).</summary>
        public List<(string Cell, int At)> Marks { get; } = [];
        /// <summary>The cell each old id was taken again in.</summary>
        public Dictionary<string, string> ReusedIn { get; } = new(StringComparer.Ordinal);
        /// <summary>
        /// The class each entity the run created had when the edit that made it ended: what the next run's creations are paired
        /// by, so an element made as one class and given another later in the run (a Studio solid made a proxy, then an
        /// <c>IfcMember</c> by <c>studio.setClass</c>) takes back its own id, not the n-th id of the class it ended as.
        /// </summary>
        public Dictionary<string, string> MadeAs { get; } = new(StringComparer.Ordinal);
        /// <summary>The old ids to give and what the run made, in order, with their keys (<see cref="IdReuse"/>).</summary>
        public IdReuse Pool { get; set; } = new();
        /// <summary>
        /// The materials step (1) kept because a kept type names them by their name, by that name: a cell that makes one again with
        /// <c>material.create</c> gets the kept one back, not the refusal of a second material of the name (<see cref="TakeKeptMaterial"/>).
        /// </summary>
        public Dictionary<string, string> KeptByName { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>The outputs of the cells' last runs that step (1) found still in the model.</summary>
        public HashSet<string> Recorded { get; } = new(StringComparer.Ordinal);
        /// <summary>The kept materials a cell made again (<see cref="TakeKeptMaterial"/>), each with the cell that did: that cell's output once more, so the next run asks the same of them.</summary>
        public Dictionary<string, string> Taken { get; } = new(StringComparer.Ordinal);

        /// <summary>What an edit that fails must give back of <see cref="KeptByName"/> and <see cref="Taken"/>: the model's rollback does not reach them. Null when no kept material waits to be made again.</summary>
        public (Dictionary<string, string> Kept, Dictionary<string, string> Taken)? SaveReuse() =>
            KeptByName.Count == 0 ? null : (new(KeptByName, KeptByName.Comparer), new(Taken, Taken.Comparer));

        public void RestoreReuse((Dictionary<string, string> Kept, Dictionary<string, string> Taken)? saved)
        {
            if (saved is not { } was) return;
            var (kept, taken) = was;
            KeptByName.Clear();
            foreach (var (name, id) in kept) KeptByName[name] = id;
            Taken.Clear();
            foreach (var (id, cell) in taken) Taken[id] = cell;
        }

        public string Current => Marks.Count > 0 ? Marks[^1].Cell : Spec.Cells[0].Id;
    }

    CellRun? _cellRun;

    /// <summary>Whether the open step is a notebook cell's run (<see cref="BeginCells"/>).</summary>
    public bool CellRunOpen => _cellRun != null;

    /// <summary>
    /// <c>doc.begin {label, outputs}</c>: a step opened for a notebook's cells (<see cref="ScriptOutputs.Parse"/>), their last
    /// runs' outputs replaced as the class says. Returns <c>{joined, deleted, restored, kept, keptEdited}</c> and the diff of
    /// what was deleted and put back. Begun inside the connection's own open step, it only joins it (nothing is replaced).
    /// </summary>
    public JsonObject BeginCells(string label, JsonObject outputs, out Diff diff)
    {
        var spec = ScriptOutputs.Parse(outputs);
        diff = Empty();
        if (Begin(label)) return new JsonObject { ["joined"] = true };
        try
        {
            var run = new CellRun(spec);
            var deleting = new List<string>();
            var restoring = new List<Entity>();
            var pool = new IdReuse();
            var kept = new JsonArray();
            // A record written before decision 3895 may hold what a module owns (a shell's house): left to its owner, as a new record leaves it.
            bool Owned(Entity? e) => ScriptOutputs.Owned(_catalog, _store, e);
            foreach (var cell in spec.Cells.Where(c => !c.Append))
            {
                if (ScriptOutputs.Find(_store, spec.Source, cell.Id) is not { } record) continue;
                var r = ScriptOutputs.Read(record);
                foreach (var made in r.Created)
                {
                    var now = _store.Get(made.Id);
                    if (Owned(now)) continue;
                    // Changed by hand since, and the user said Keep mine: it stays, theirs now, and its id is not given again.
                    if (now != null && spec.Keep && ScriptOutputs.Hash(now) != made.Hash) { run.KeptEdited.Add(made.Id); continue; }
                    if (now != null) deleting.Add(made.Id);
                    pool.Add(made.Class, made.Id, key: made.Key);
                }
                foreach (var c in r.Changes)
                {
                    if (_store.Get(c.Id) is not { } now || run.Deleted.Contains(c.Id) || deleting.Contains(c.Id) || Owned(now)) continue;
                    // Put back only where nobody changed it since the run; otherwise it is kept and said.
                    if (ScriptOutputs.Hash(now) == c.Hash)
                    {
                        restoring.Add(ScriptOutputs.Restored(now, c.Before));
                        run.Restored[c.Id] = (cell.Id, c.Before);
                    }
                    else kept.Add((JsonNode)c.Id);
                }
            }
            var deletedElements = 0;
            if (deleting.Count > 0 || restoring.Count > 0)
            {
                var t = Commit(label, edit =>
                {
                    if (deleting.Count > 0) deletedElements = DeleteOutputs(edit, deleting, restoring, run);
                    foreach (var e in restoring) if (edit.Model.Get(e.Id) != null) edit.Replace(e);
                }, Author);
                if (t != null)
                {
                    var orders = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var c in t.Entities)
                        if (c.Before != null && c.After == null) { run.Deleted.Add(c.Id); orders[c.Id] = c.Order; }
                    pool = WithOrders(spec, orders, run);
                    diff = DiffAfter(t);
                }
            }
            // Kept even when empty: it notes what the run makes, in order, with each one's key, for the record.
            run.Pool = pool;
            _history.Reuse = pool;
            _cellRun = run;
            return new JsonObject
            {
                ["joined"] = false,
                ["deleted"] = deletedElements,
                ["restored"] = run.Restored.Count,
                ["kept"] = kept,
                ["keptEdited"] = new JsonArray([.. run.KeptEdited.Select(x => (JsonNode)x)]),
            };
        }
        catch
        {
            RollbackStep();
            throw;
        }
    }

    /// <summary>
    /// What the cells' last runs made taken out (step 1), as Delete takes elements out (what hangs on them with them): the
    /// elements first; then the types and resources they made (a default wall type, its materials) only when nothing else
    /// still uses them, so a wall drawn since with the cell's type keeps it (it stays, the project's from then on).
    /// </summary>
    int DeleteOutputs(IEdit edit, IReadOnlyList<string> ids, IReadOnlyList<Entity> restoring, CellRun run)
    {
        bool Shared(string id) => edit.Model.Get(id) is { } e && (_catalog.Class(e.Class)?.Kind ?? "resource") is "type" or "resource";
        var elements = ids.Where(id => edit.Model.Get(id) != null && !Shared(id)).ToList();
        if (elements.Count > 0) RunIn(edit, "element.delete", new JsonObject { ["ids"] = new JsonArray([.. elements.Select(x => (JsonNode)x)]) });
        var rest = ids.Where(id => edit.Model.Get(id) != null).ToHashSet(StringComparer.Ordinal);
        if (rest.Count == 0) return elements.Count;
        // Used by anything that stays: in a relationship with it, or named in its attributes; and so on, what a kept one uses is
        // kept too (a type a wall still uses keeps its layer set, which keeps its materials).
        var used = new HashSet<string>(StringComparer.Ordinal);
        bool Stays(string x) => !rest.Contains(x) || used.Contains(x);
        void Named(Entity e, Dictionary<string, string> lookup)
        {
            if (IdRewrite.Names(e.Attrs, lookup))
                foreach (var id in lookup.Keys.ToList())
                    if (IdRewrite.Names(e.Attrs, new Dictionary<string, string> { [id] = id })) { used.Add(id); lookup.Remove(id); }
            // A material is named by its name too (a door type's frame, glass and leaf): one a kept type names is used, though no id says so.
            foreach (var id in lookup.Keys.ToList())
                if (edit.Model.Get(id) is { Class: IfcClass.Material } mat && DraftingResources.NamesMaterial(e.Attrs, mat.Name)) { used.Add(id); lookup.Remove(id); }
        }
        // What step (2) puts back names only what it names after that: a type the cell gave its new material no longer
        // names it once restored, so the material is no one's. Two cells' records can both say they put the same element back:
        // the last one is what the step puts back. The same holds for a kept output that a record puts back (Run all, a cell
        // that changed a type another cell made).
        var putBack = new Dictionary<string, Entity>(StringComparer.Ordinal);
        foreach (var r in restoring) putBack[r.Id] = r;
        Entity AsPutBack(Entity e) => putBack.GetValueOrDefault(e.Id) ?? e;
        var first = true;
        for (var before = -1; before != used.Count;)
        {
            before = used.Count;
            foreach (var id in rest.Where(x => !used.Contains(x)).ToList())
                foreach (var r in edit.Model.RelationsOf(id))
                    if (r.Related.Prepend(r.Relating).Any(x => x != id && Stays(x))) { used.Add(id); break; }
            var lookup = rest.Where(x => !used.Contains(x)).ToDictionary(x => x, x => x, StringComparer.Ordinal);
            if (lookup.Count == 0) break;
            if (first)
            {
                foreach (var e in _store.AnyOrder)
                    // The cells' own records name everything they made: they do not keep it.
                    if (!rest.Contains(e.Id) && e.Class is not (ScriptOutputs.Class or NotebookResults.Class)) Named(AsPutBack(e), lookup);
                first = false;
            }
            foreach (var id in used.ToList())
                if (edit.Model.Get(id) is { } kept) Named(AsPutBack(kept), lookup);
        }
        // A kept material a cell makes again with material.create gets that material back (TakeKeptMaterial), whether a kept type
        // names it by its name or by its id (a layer set of a wall type a wall drawn since uses): not the refusal of a second one.
        foreach (var id in used)
            if (edit.Model.Get(id) is { Class: IfcClass.Material } mat) run.KeptByName[mat.Name] = id;
        // What the cells' records list and step (1) kept: an image among them that a material made again no longer uses may go with
        // it; one the project had apart from the cells stays (DraftingResources.Remake).
        run.Recorded.UnionWith(rest);
        var free = rest.Where(id => !used.Contains(id)).ToList();
        if (free.Count > 0) RunIn(edit, "element.delete", new JsonObject { ["ids"] = new JsonArray([.. free.Select(x => (JsonNode)x)]) });
        return elements.Count;
    }

    /// <summary>
    /// <c>material.create</c> in a replacement run, for a name step (1) kept a material under (a kept type names it): that material,
    /// made as the command makes one (<see cref="DraftingResources.Remake"/>). A script that makes its materials with this command runs again as it did when step (1) took
    /// them away; a second one of the name in the run is the refusal it always was. Null for any other call.
    /// </summary>
    JsonNode? TakeKeptMaterial(ICommandContext ctx, CellRun run, JsonObject args)
    {
        if (run.KeptByName.Count == 0 || args["name"] is not JsonValue v || !v.TryGetValue<string>(out var given)) return null;
        var name = given.Trim();
        if (!run.KeptByName.TryGetValue(name, out var id) || ctx.Model.Get(id) is not { Class: IfcClass.Material } mat || !string.Equals(mat.Name, name, StringComparison.OrdinalIgnoreCase)) return null;
        DraftingResources.Remake(ctx, mat, name, args, run.Recorded.Contains);
        // Taken only once it is given what the call said: a call that failed leaves the material for the call tried next.
        run.KeptByName.Remove(name);
        run.Taken[id] = run.Current;
        run.Pool.MakeAgain(id);
        return new JsonObject { ["id"] = id };
    }

    /// <summary>The ids to give again, with the places they had in the model (known once they are deleted), in the order of the records.</summary>
    IdReuse WithOrders(ScriptOutputs.RunSpec spec, Dictionary<string, int> orders, CellRun run)
    {
        var pool = new IdReuse();
        foreach (var cell in spec.Cells.Where(c => !c.Append))
            if (ScriptOutputs.Find(_store, spec.Source, cell.Id) is { } record)
                foreach (var made in ScriptOutputs.Read(record).Created)
                    if (!run.KeptEdited.Contains(made.Id)) pool.Add(made.Class, made.Id, orders.TryGetValue(made.Id, out var o) ? o : null, made.Key);
        return pool;
    }

    /// <summary><c>doc.cell {cell}</c>: the next part of the open step is this cell's (a Run all's cells, one after the other).</summary>
    public void MarkCell(string? cell)
    {
        RefuseIfNotOwner();
        if (_cellRun is not { } run) return;
        var id = cell?.Trim() ?? "";
        if (!run.Spec.Cells.Any(c => c.Id == id)) throw new CommandException($"The cell „{id}” is not one of this run's.");
        run.Marks.Add((id, _history.StepEntityCount));
    }

    /// <summary>A command run inside an edit as <see cref="Execute(string, JsonObject, string, out JsonNode?)"/> runs it, with what follows from it.</summary>
    void RunIn(IEdit edit, string command, JsonObject args)
    {
        var entry = _catalog.Command(command) ?? throw new CommandException($"Unknown command „{command}”.");
        var ctx = new CommandContext(edit, _catalog, new QueryContext(this));
        var r = entry.Handler(ctx, args);
        Driven.After(ctx, edit, command);
        foreach (var f in ctx.Services.All<ICommandFollowUp>()) r = f.After(ctx, edit, command, args, r);
        TypeDefaults.Settle(edit);
        Components.Settle(ctx, edit);
    }

    /// <summary>After an edit in a cell's run: the old ids its new entities took, noted for the cell running now; the edit's result with them.</summary>
    JsonNode? AfterReuse(JsonNode? result, Transaction? t = null)
    {
        if (_cellRun is { } made && t != null)
            foreach (var c in t.Entities)
                if (c.Before == null && c.After is { } e) made.MadeAs.TryAdd(c.Id, e.Class);
        if (_history.LastRenamed is not { Count: > 0 } renamed) return result;
        if (_cellRun is { } run) foreach (var old in renamed.Values) run.ReusedIn[old] = run.Current;
        return result == null ? null : IdRewrite.Apply(result.DeepClone(), renamed);
    }

    /// <summary>
    /// The step's own changes as each cell's record (<see cref="ScriptOutputs"/>), written into the step: what it created
    /// (new, or an id taken again), and the values it changed on elements it did not create with what they were before.
    /// Null when there is nothing to write.
    /// </summary>
    Transaction? WriteCellRecords(CellRun run)
    {
        var spec = run.Spec;
        var at = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = _history.StepEntityIds;
        for (var i = 0; i < order.Count; i++) at.TryAdd(order[i], i);
        string CellOf(string id)
        {
            if (run.ReusedIn.TryGetValue(id, out var c)) return c;
            if (run.Marks.Count == 0 || !at.TryGetValue(id, out var i)) return run.Marks.Count > 0 ? run.Marks[^1].Cell : spec.Cells[0].Id;
            var cell = spec.Cells[0].Id;
            foreach (var m in run.Marks) if (m.At <= i) cell = m.Cell; else break;
            return cell;
        }
        var created = spec.Cells.ToDictionary(c => c.Id, _ => new List<ScriptOutputs.Made>(), StringComparer.Ordinal);
        var changed = spec.Cells.ToDictionary(c => c.Id, _ => new List<ScriptOutputs.Changed>(), StringComparer.Ordinal);
        // What a module keeps and builds again in place (a shell, its house): its owner's, not a cell's output (decision 3895).
        foreach (var c in _history.StepEntities)
        {
            if ((c.Before ?? c.After)!.Class is ScriptOutputs.Class or NotebookResults.Class) continue;
            if (c.After is not { } after) continue;
            if (ScriptOutputs.Owned(_catalog, _store, after)) continue;
            // A kept material the cell made again is the cell's output as it was, whatever the call changed on it (added below).
            if (run.Taken.ContainsKey(c.Id)) continue;
            if (c.Before == null || run.Deleted.Contains(c.Id))
            {
                created[CellOf(c.Id)].Add(new(c.Id, run.MadeAs.GetValueOrDefault(c.Id) ?? after.Class, ScriptOutputs.Hash(after), run.Pool.MadeAt(c.Id)?.Key));
                continue;
            }
            if (run.Restored.TryGetValue(c.Id, out var restored))
            {
                // Put back by step (2): changed again by the run, it keeps the value before any of the cell's runs.
                if (!ScriptOutputs.Same(after, restored.Before))
                    changed[restored.Cell].Add(new(c.Id, ScriptOutputs.Hash(after), restored.Before));
                continue;
            }
            if (ScriptOutputs.Hash(c.Before) != ScriptOutputs.Hash(after))
                changed[CellOf(c.Id)].Add(new(c.Id, ScriptOutputs.Hash(after), ScriptOutputs.BeforeOf(c.Before)));
        }

        foreach (var (id, cell) in run.Taken)
            if (_store.Get(id) is { } taken) created[cell].Add(new(id, taken.Class, ScriptOutputs.Hash(taken), run.Pool.MadeAt(id)?.Key));

        // In the order they were made (decision 4330): the step lists an id taken again where step (1) deleted it, so the
        // model's order, which is not the order openings, doors and windows were made in (FINDINGS.md §13).
        foreach (var list in created.Values)
        {
            var sorted = list.Select((m, i) => (m, i)).OrderBy(x => run.Pool.MadeAt(x.m.Id)?.At ?? int.MaxValue).ThenBy(x => x.i).Select(x => x.m).ToList();
            list.Clear();
            list.AddRange(sorted);
        }
        var now = DateTimeOffset.UtcNow.ToString("O");
        var records = new List<(Entity? Old, ScriptOutputs.Record? New)>();
        foreach (var cell in spec.Cells)
        {
            var old = ScriptOutputs.Find(_store, spec.Source, cell.Id);
            var made = created[cell.Id];
            var changes = changed[cell.Id];
            if (cell.Append && old != null)
            {
                // Each run adds: what the runs before made (still in the model) and what this one made; a value changed again keeps its first before.
                var prev = ScriptOutputs.Read(old);
                var ids = made.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
                made = [.. prev.Created.Where(m => _store.Get(m.Id) != null && !ids.Contains(m.Id)), .. made];
                var mine = changes.ToDictionary(x => x.Id, StringComparer.Ordinal);
                var merged = new List<ScriptOutputs.Changed>();
                foreach (var p in prev.Changes)
                {
                    if (mine.Remove(p.Id, out var again)) merged.Add(p with { Hash = again.Hash });
                    else if (_store.Get(p.Id) is { } e) merged.Add(p with { Hash = ScriptOutputs.Hash(e) });
                }
                merged.AddRange(changes.Where(x => mine.ContainsKey(x.Id)));
                changes = merged;
            }
            if (made.Count == 0 && changes.Count == 0)
            {
                if (old != null) records.Add((old, null));
                continue;
            }
            records.Add((old, new ScriptOutputs.Record(spec.Source, cell.Id, cell.Append, cell.Sha256, now, made, changes)));
        }
        if (records.Count == 0) return null;
        _history.Reuse = null;
        return Commit("Script outputs", edit =>
        {
            foreach (var (old, record) in records)
            {
                if (record == null) { if (old != null) edit.Remove(old.Id); continue; }
                var attrs = ScriptOutputs.Attrs(record);
                if (old == null) edit.Add(new Entity(edit.NewId(), ScriptOutputs.Class, ScriptOutputs.NameOf(record.Source, record.Cell), attrs));
                else edit.Replace(old.With(attrs: attrs));
            }
        }, Author);
    }
}
