using System.Text.Json.Nodes;

namespace Lapin.Model;

/// <summary>What a command may do to the model. Every change goes into one transaction: one undo step.</summary>
public interface IEdit
{
    IModelView Model { get; }
    /// <summary>What this edit has changed so far (entities, relationships), for what follows from a change in the same undo step.</summary>
    IReadOnlyList<Change<Entity>> EntityChanges => [];
    IReadOnlyList<Change<Relation>> RelationChanges => [];
    /// <summary>A new stable id (an IFC GlobalId), for entities and relationships alike.</summary>
    string NewId();
    void Add(Entity entity);
    void Replace(Entity entity);
    /// <summary>
    /// Removes the entity and its part in every relationship: one it relates
    /// goes, one it is related by shrinks (and goes when empty). What cannot
    /// be without it goes too, as IFC has it: a layer set usage only it used
    /// (in Lapin a usage belongs to its occurrence), the openings it is voided
    /// by, the door or window filling an opening, and the opening a door or
    /// window filled.
    /// </summary>
    void Remove(string id);
    /// <summary>
    /// <paramref name="related"/> becomes related to <paramref name="relating"/>
    /// by a relationship of <paramref name="relationClass"/>, leaving any other
    /// of that class (an element has one storey, one type, one material
    /// association). The relating entity's existing relationship of the class
    /// grows; else a new one is made.
    /// </summary>
    Relation Relate(string relationClass, string relating, string related);
    /// <summary><paramref name="related"/> leaves the relationships of <paramref name="relationClass"/> it is related by.</summary>
    void Unrelate(string relationClass, string related);
    /// <summary>
    /// A relationship of its own, beside any other of its class: one per pair,
    /// as IfcRelConnectsPathElements (a wall joined at both ends has two).
    /// </summary>
    void AddRelation(Relation relation);
    /// <summary>A relationship changed in place: its attributes, or which side relates (a join whose priority swapped).</summary>
    void ReplaceRelation(Relation relation);
    void RemoveRelation(string id);
}

/// <summary>An entity or relationship before and after a transaction (null: absent), with its place in the order.</summary>
/// <summary>Relating many at once.</summary>
public static class EditRelations
{
    /// <summary>
    /// <see cref="IEdit.Relate"/> for many: <paramref name="related"/> leave the other relationships of
    /// <paramref name="relationClass"/> they are in and join <paramref name="relating"/>'s, each relationship written
    /// once. One at a time, each write copied the growing list and indexed it again: quadratic for a storey or a
    /// group of thousands.
    /// </summary>
    public static void RelateAll(this IEdit edit, string relationClass, string relating, IEnumerable<string> related)
    {
        var set = new HashSet<string>();
        var order = new List<string>();
        foreach (var id in related) if (set.Add(id)) order.Add(id);
        if (order.Count == 0) return;
        var leaving = new Dictionary<string, Relation>();
        foreach (var id in order)
            foreach (var r in edit.Model.RelatedBy(id, relationClass))
                if (r.Relating != relating) leaving[r.Id] = r;
        foreach (var r in leaving.Values)
        {
            var rest = r.Related.Where(x => !set.Contains(x)).ToList();
            if (rest.Count == 0) edit.RemoveRelation(r.Id);
            else edit.ReplaceRelation(r with { Related = rest });
        }
        var own = edit.Model.RelationsOf(relating, relationClass).FirstOrDefault(r => r.Relating == relating);
        var had = own == null ? [] : own.Related.ToHashSet();
        var add = order.Where(x => !had.Contains(x)).ToList();
        if (own == null) edit.AddRelation(new Relation(edit.NewId(), relationClass, relating, add));
        else if (add.Count > 0) edit.ReplaceRelation(own with { Related = [.. own.Related, .. add] });
    }
}

public sealed record Change<T>(string Id, T? Before, T? After, int Order) where T : class;

/// <summary>
/// A committed command: its changes, enough to undo and redo it. The
/// sequence of these is the operation log the project journal keeps and a
/// shared session sends. <paramref name="Author"/>: who made it (the
/// computer's own user is <see cref="History.Me"/>, a guest of a shared
/// session its participant id); <paramref name="Reverts"/> and
/// <paramref name="Redoes"/>: the transaction it undid or did again, when it
/// is an undo or a redo made as a new transaction (a shared session's).
/// </summary>
public sealed record Transaction(long Seq, string Label, IReadOnlyList<Change<Entity>> Entities, IReadOnlyList<Change<Relation>> Relations, DateTimeOffset At,
    string Author = History.Me, long? Reverts = null, long? Redoes = null)
{
    public int Count => Entities.Count + Relations.Count;

    /// <summary>
    /// Every id the transaction touched: its entities and relationships, and
    /// whom each relationship change concerns. A new or removed relationship,
    /// or one whose relating entity or attributes changed, concerns everyone in
    /// it (a join restyled from mitre to butt recuts both walls); one that
    /// only gained or lost members concerns its relating entity and those
    /// members, not the others (a storey's thousandth wall leaves the 999
    /// before it alone).
    /// </summary>
    public IEnumerable<string> TouchedIds() =>
        Entities.Select(c => c.Id).Concat(Relations.SelectMany(Concerned)).Distinct();

    /// <summary>Whether <paramref name="shorter"/> is the start of <paramref name="longer"/>.</summary>
    static bool Prefix(IReadOnlyList<string> shorter, IReadOnlyList<string> longer)
    {
        if (shorter.Count > longer.Count) return false;
        for (var i = 0; i < shorter.Count; i++)
            if (!ReferenceEquals(shorter[i], longer[i]) && !string.Equals(shorter[i], longer[i], StringComparison.Ordinal)) return false;
        return true;
    }

    public static IEnumerable<string> Concerned(Change<Relation> c)
    {
        yield return c.Id;
        if (c.Before is not { } b || c.After is not { } a || b.Relating != a.Relating || b.Class != a.Class
            || !System.Text.Json.Nodes.JsonNode.DeepEquals(b.Attrs, a.Attrs))
        {
            foreach (var r in new[] { c.Before, c.After })
                if (r != null) { yield return r.Relating; foreach (var x in r.Related) yield return x; }
            yield break;
        }
        yield return a.Relating;
        // Elements added at its end, or taken from it (an element placed on a storey of thousands, decision 4495): those, without a set of each side.
        if (Prefix(b.Related, a.Related)) { for (var i = b.Related.Count; i < a.Related.Count; i++) yield return a.Related[i]; yield break; }
        if (Prefix(a.Related, b.Related)) { for (var i = a.Related.Count; i < b.Related.Count; i++) yield return b.Related[i]; yield break; }
        var before = b.Related.ToHashSet();
        var after = a.Related.ToHashSet();
        foreach (var x in after) if (!before.Contains(x)) yield return x;
        foreach (var x in before) if (!after.Contains(x)) yield return x;
    }
}

/// <summary>Applies one command's changes as it goes, recording them for undo.</summary>
sealed class TransactionBuilder(ModelStore store, Func<string> newId) : IEdit
{
    readonly Dictionary<string, Change<Entity>> _entities = [];
    readonly List<string> _entityOrder = [];
    readonly Dictionary<string, Change<Relation>> _relations = [];
    readonly List<string> _relationOrder = [];

    public IModelView Model => store;
    public string NewId() => newId();

    void Record(string id, Entity? after)
    {
        if (_entities.TryGetValue(id, out var c)) _entities[id] = c with { After = after };
        else { _entities[id] = new(id, store.Get(id), after, store.OrderOf(id) ?? -1); _entityOrder.Add(id); }
    }

    void Record(string id, Relation? after)
    {
        if (_relations.TryGetValue(id, out var c)) _relations[id] = c with { After = after };
        else { _relations[id] = new(id, store.GetRelation(id), after, store.OrderOf(id) ?? -1); _relationOrder.Add(id); }
    }

    public void Add(Entity entity)
    {
        if (store.Get(entity.Id) != null || store.GetRelation(entity.Id) != null) throw new ModelException($"There is already an entity {entity.Id}.");
        Record(entity.Id, entity);
        // Removed earlier in this transaction and added again: back at its own place, as redo and replay put it.
        var at = _entities[entity.Id].Order;
        store.Put(entity, at >= 0 ? at : null);
        if (_entities[entity.Id].Order < 0) _entities[entity.Id] = _entities[entity.Id] with { Order = store.OrderOf(entity.Id)!.Value };
    }

    public void Replace(Entity entity)
    {
        var old = store.Get(entity.Id) ?? throw new ModelException($"There is no entity {entity.Id}.");
        if (old.Class != entity.Class) throw new ModelException("An entity cannot change its class.");
        Record(entity.Id, entity);
        store.Put(entity);
    }

    public void Remove(string id)
    {
        if (store.Get(id) == null) return;
        var usages = new List<string>();
        foreach (var r in store.RelationsOf(id).ToList())
        {
            if (r.Class is IfcClass.RelVoidsElement or IfcClass.RelFillsElement && r.Relating == id) usages.AddRange(r.Related);
            if (r.Class == IfcClass.RelFillsElement && r.Related.Contains(id)) usages.Add(r.Relating);
            if (r.Relating == id) { RemoveRelation(r.Id); continue; }
            var rest = r.Related.Where(x => x != id).ToList();
            if (r.Class == IfcClass.RelAssociatesMaterial && rest.Count == 0 && store.Get(r.Relating) is { Class: IfcClass.MaterialLayerSetUsage }) usages.Add(r.Relating);
            if (rest.Count == 0) RemoveRelation(r.Id);
            else PutRelation(r with { Related = rest });
        }
        Record(id, (Entity?)null);
        store.Delete(id);
        foreach (var u in usages) Remove(u);
    }

    public Relation Relate(string relationClass, string relating, string related)
    {
        if (store.Get(relating) == null) throw new ModelException($"There is no entity {relating}.");
        if (store.Get(related) == null) throw new ModelException($"There is no entity {related}.");
        if (store.RelationRelating(related, relationClass) is { } current && current.Relating == relating) return current;
        Unrelate(relationClass, related);
        var own = store.RelationsOf(relating, relationClass).FirstOrDefault(r => r.Relating == relating);
        var next = own == null ? new Relation(newId(), relationClass, relating, [related]) : own with { Related = [.. own.Related, related] };
        PutRelation(next);
        return next;
    }

    public void Unrelate(string relationClass, string related)
    {
        foreach (var r in store.RelatedBy(related, relationClass).ToList())
        {
            var rest = r.Related.Where(x => x != related).ToList();
            if (rest.Count == 0) RemoveRelation(r.Id);
            else PutRelation(r with { Related = rest });
        }
    }

    public void AddRelation(Relation relation)
    {
        if (store.GetRelation(relation.Id) != null || store.Get(relation.Id) != null) throw new ModelException($"There is already a relationship {relation.Id}.");
        foreach (var id in relation.Related.Prepend(relation.Relating))
            if (store.Get(id) == null) throw new ModelException($"There is no entity {id}.");
        PutRelation(relation);
    }

    public void ReplaceRelation(Relation relation)
    {
        var old = store.GetRelation(relation.Id) ?? throw new ModelException($"There is no relationship {relation.Id}.");
        if (old.Class != relation.Class) throw new ModelException("A relationship cannot change its class.");
        foreach (var id in relation.Related.Prepend(relation.Relating))
            if (store.Get(id) == null) throw new ModelException($"There is no entity {id}.");
        PutRelation(relation);
    }

    void PutRelation(Relation r)
    {
        Record(r.Id, r);
        var at = _relations[r.Id].Order;
        store.Put(r, at >= 0 ? at : null);
        if (_relations[r.Id].Order < 0) _relations[r.Id] = _relations[r.Id] with { Order = store.OrderOf(r.Id)!.Value };
    }

    public void RemoveRelation(string id)
    {
        if (store.GetRelation(id) == null) return;
        Record(id, (Relation?)null);
        store.DeleteRelation(id);
    }

    public IReadOnlyList<Change<Entity>> EntityChanges =>
        _entityOrder.Select(id => _entities[id]).Where(c => !(c.Before == null && c.After == null)).ToList();

    public IReadOnlyList<Change<Relation>> RelationChanges =>
        _relationOrder.Select(id => _relations[id]).Where(c => !(c.Before == null && c.After == null)).ToList();

    /// <summary>
    /// The entities this edit created given ids <paramref name="pool"/> holds for their class, in the order they were made
    /// (a notebook cell run again, docs/plan-python-notebook-2.md §1.3: each takes the id of the one the run before made with
    /// the same key, else the n-th of its class made, decision 4330; each noted in the pool as made), and every reference to them in what the edit wrote (attributes,
    /// relationships) rewritten with them. Only what
    /// this edit wrote can name an entity it created, so nothing else is looked at. Null when nothing was renamed; else each
    /// id given and the id it took.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Reuse(IdReuse pool)
    {
        Dictionary<string, string>? map = null;
        // Each made entity's key (IdReuse.Key) reads every id this edit made as a blank: fresh ids differ at each run, and
        // whether one takes an old id must not change the keys (the first run has none to give).
        var made = _entityOrder.Where(id => _entities[id] is { Before: null, After: not null }).ToList();
        var ids = made.ToDictionary(x => x, _ => "~", StringComparer.Ordinal);
        // An entity made again keeps its id, but is read as a blank like a new one: what the edit made that names it had it blank the
        // run before, when it was new.
        var keyIds = new Dictionary<string, string>(ids, StringComparer.Ordinal);
        foreach (var id in _entityOrder) if (pool.IsMadeAgain(id)) keyIds[id] = "~";
        var relatedBy = new Dictionary<string, List<Relation>>(StringComparer.Ordinal);
        var given = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rid in _relationOrder)
            if (_relations[rid].After is { } r)
                foreach (var x in r.Related)
                    if (ids.ContainsKey(x) || pool.IsMadeAgain(x)) (relatedBy.TryGetValue(x, out var l) ? l : relatedBy[x] = []).Add(r);
        // In the order the edit touched them: an entity it makes again keeps its place among what it made.
        foreach (var id in _entityOrder.ToList())
        {
            if (!ids.ContainsKey(id))
            {
                if (pool.IsMadeAgain(id) && _entities[id].After is { } again)
                    pool.Made(id, IdReuse.Key(again, relatedBy.GetValueOrDefault(id) ?? [], keyIds));
                continue;
            }
            var e = _entities[id].After!;
            var key = IdReuse.Key(e, relatedBy.GetValueOrDefault(id) ?? [], keyIds);
            var old = pool.Take(e.Class, x => store.Get(x) == null && store.GetRelation(x) == null && !given.Contains(x), key);
            if (old != null) { (map ??= new(StringComparer.Ordinal))[id] = old.Value.Id; given.Add(old.Value.Id); }
            pool.Made(old?.Id ?? id, key);
        }
        pool.ForgetAgain();
        if (map == null) return null;
        var orders = pool.Orders;
        // Relationships first (the store indexes them by the ids they name), then the entities.
        foreach (var id in _relationOrder)
        {
            var c = _relations[id];
            if (c.After is not { } r) continue;
            var attrs = r.Attrs is { } ra && IdRewrite.Names(ra, map) ? (JsonObject)IdRewrite.Apply(ra.DeepClone(), map)! : r.Attrs;
            var related = r.Related.Any(map.ContainsKey) ? r.Related.Select(x => map.GetValueOrDefault(x, x)).ToList() : r.Related;
            if (!map.ContainsKey(r.Relating) && ReferenceEquals(related, r.Related) && ReferenceEquals(attrs, r.Attrs)) continue;
            var next = r with { Relating = map.GetValueOrDefault(r.Relating, r.Relating), Related = related, Attrs = attrs };
            store.Put(next);
            _relations[id] = c with { After = next };
        }
        var order = _entityOrder.ToList();
        var changes = new Dictionary<string, Change<Entity>>(_entities);
        _entityOrder.Clear();
        _entities.Clear();
        foreach (var id in order)
        {
            var c = changes[id];
            if (c.After is { } e)
            {
                var to = map.GetValueOrDefault(id, id);
                var attrs = IdRewrite.Names(e.Attrs, map) ? (JsonObject)IdRewrite.Apply(e.Attrs.DeepClone(), map)! : e.Attrs;
                if (to != id)
                {
                    var renamed = new Entity(to, e.Class, e.Name, attrs, e.PredefinedType);
                    store.Delete(id);
                    store.Put(renamed, orders.TryGetValue(to, out var at) ? at : null);
                    c = new Change<Entity>(to, null, renamed, store.OrderOf(to)!.Value);
                }
                else if (!ReferenceEquals(attrs, e.Attrs))
                {
                    var rewritten = new Entity(e.Id, e.Class, e.Name, attrs, e.PredefinedType);
                    store.Put(rewritten);
                    c = c with { After = rewritten };
                }
            }
            _entities[c.Id] = c;
            _entityOrder.Add(c.Id);
        }
        return map;
    }

    /// <summary>Put the model back as it was (a command threw half way).</summary>
    public void Rollback() =>
        Replaying.Revert(store, _entityOrder.Select(id => _entities[id]).ToList(), _relationOrder.Select(id => _relations[id]).ToList());
}

/// <summary>Applying and reverting recorded changes: shared by rollback, undo and redo.</summary>
static class Replaying
{
    public static void Revert(ModelStore s, IReadOnlyList<Change<Entity>> entities, IReadOnlyList<Change<Relation>> relations)
    {
        // Relationships out, entities back, then relationships back: a relationship never points at a missing entity.
        foreach (var c in relations.Reverse()) if (c.Before == null) s.DeleteRelation(c.Id);
        foreach (var c in entities.Reverse()) if (c.Before == null) s.Delete(c.Id); else s.Put(c.Before, c.Order);
        foreach (var c in relations.Reverse()) if (c.Before != null) s.Put(c.Before, c.Order);
    }

    public static void Apply(ModelStore s, IReadOnlyList<Change<Entity>> entities, IReadOnlyList<Change<Relation>> relations)
    {
        foreach (var c in relations) if (c.After == null) s.DeleteRelation(c.Id);
        foreach (var c in entities) if (c.After == null) s.Delete(c.Id); else s.Put(c.After, c.Order);
        foreach (var c in relations) if (c.After != null) s.Put(c.After, c.Order);
    }
}

/// <summary>
/// The model's history: every edit is one transaction, undone and redone
/// whole. The store is changed only here.
/// <para>
/// Each transaction has its author. While every transaction is one author's
/// (a project worked on alone), undo takes the last one off and redo puts it
/// back, as always. Once several have edited (a shared session,
/// docs/plan-multiplayer.md), each undoes only their own: the last of theirs
/// is put back as it was by a new transaction, provided what it changed is
/// still as they left it; if someone changed it since, the undo is refused
/// rather than half done. Redo likewise. The log only grows.
/// </para>
/// </summary>
public sealed class History(ModelStore store)
{
    /// <summary>The computer's own user: the author of every edit made on it.</summary>
    public const string Me = "me";

    /// <summary>Where an edit's new ids come from: random, unless a replay seeds them (<see cref="Lapin.Platform.Session.SeededIds"/>).</summary>
    public Func<string> NewId { get; set; } = GlobalId.New;

    readonly List<Transaction> _undo = [];
    readonly List<Transaction> _redo = [];
    /// <summary>
    /// Who has a transaction in the history (undone or not): an author once in it stays in it (undo moves a
    /// transaction to the redo list, a new edit drops only its own author's redos), so this is kept as it goes.
    /// </summary>
    readonly HashSet<string> _authors = [];
    /// <summary>In a shared history, the transactions undone by a later one (their <see cref="Transaction.Reverts"/>).</summary>
    readonly HashSet<long> _undone = [];
    long _seq;
    long _savedAt;

    public ModelStore Store => store;
    public bool CanUndo => CanUndoOf(Me);
    public bool CanRedo => CanRedoOf(Me);
    public string? UndoLabel => UndoLabelOf(Me);
    public string? RedoLabel => RedoLabelOf(Me);

    /// <summary>Only <paramref name="author"/> has edited: undo and redo work as a stack.</summary>
    bool Solo(string author) => _authors.Count == 0 || _authors.Count == 1 && _authors.Contains(author);

    /// <summary>The transaction <paramref name="author"/>'s undo would undo.</summary>
    Transaction? LastOf(string author)
    {
        if (Solo(author)) return _undo.Count > 0 ? _undo[^1] : null;
        for (var i = _undo.Count - 1; i >= 0; i--)
            if (_undo[i] is { } t && t.Author == author && t.Reverts == null && !_undone.Contains(t.Seq)) return t;
        return null;
    }

    Transaction? NextOf(string author)
    {
        for (var i = _redo.Count - 1; i >= 0; i--) if (_redo[i].Author == author) return _redo[i];
        return null;
    }

    public bool CanUndoOf(string author) => LastOf(author) != null;
    public bool CanRedoOf(string author) => NextOf(author) != null;
    public string? UndoLabelOf(string author) => LastOf(author)?.Label;
    public string? RedoLabelOf(string author) => NextOf(author)?.Label;
    /// <summary>
    /// The transactions since the project was opened, oldest first (what the journal writes); with a <see cref="Limit"/>, only
    /// the latest that many while one author edits.
    /// </summary>
    public IReadOnlyList<Transaction> Done => _undo;
    /// <summary>Changed since the last save (or open).</summary>
    public bool Dirty => Top != _savedAt;

    /// <summary>The last transaction's sequence number; when every one kept was undone, the last one dropped by the <see cref="Limit"/> (0 when none).</summary>
    long Top => _undo.Count > 0 ? _undo[^1].Seq : _floor;

    // ------------------------------------------------------------ the steps listed, and how many are kept (decision 3872)

    /// <summary>
    /// The steps <paramref name="author"/>'s undo would take, one after the other, most recent first (forum topic 555, decision
    /// 3872): the first is <see cref="UndoLabelOf"/>'s. In a shared history only their own, not yet undone.
    /// </summary>
    public IReadOnlyList<Transaction> UndoStepsOf(string author = Me)
    {
        var steps = new List<Transaction>();
        var solo = Solo(author);
        for (var i = _undo.Count - 1; i >= 0; i--)
            if (solo || _undo[i] is { } t && t.Author == author && t.Reverts == null && !_undone.Contains(t.Seq)) steps.Add(_undo[i]);
        return steps;
    }

    /// <summary>The steps <paramref name="author"/>'s redo would do again, one after the other, the next first.</summary>
    public IReadOnlyList<Transaction> RedoStepsOf(string author = Me)
    {
        var steps = new List<Transaction>();
        for (var i = _redo.Count - 1; i >= 0; i--) if (_redo[i].Author == author) steps.Add(_redo[i]);
        return steps;
    }

    /// <summary>
    /// The most steps undo keeps (decision 3872, Preferences → General → Undo): past it the oldest are dropped
    /// from the history (their changes stay in the model, out of undo's reach). 0, the default: every step, as before. Only a
    /// history one author edits is trimmed: a shared one keeps its log whole (each undoes their own, checked against it).
    /// </summary>
    public int Limit
    {
        get => _limit;
        set { _limit = Math.Max(0, value); Trim(); }
    }

    int _limit;
    /// <summary>The sequence number of the last transaction dropped by the limit: what <see cref="Dirty"/> compares once every one kept is undone.</summary>
    long _floor;

    /// <summary>
    /// What the steps undo keeps may hold beyond the model, in estimated bytes (<see cref="HeldBytes(Transaction)"/>, decision 4347):
    /// past it the oldest steps are dropped as <see cref="Limit"/> drops them, the last one always kept. A step holds what it took
    /// out of the model, so a notebook's Run all holds the whole of the last run's elements: Sagrada Família's about 8 MB by this
    /// estimate (15 MB of heap measured, with the bodies cached for its replaced part definitions), and run after run the history
    /// grew with no end while the steps limit is 0, its default. 0: no budget. Only a history one author edits is trimmed, as by
    /// the limit.
    /// </summary>
    public long ByteBudget
    {
        get => _byteBudget;
        set { _byteBudget = Math.Max(0, value); Trim(); }
    }

    /// <summary>The budget a history starts with: 64 MB of the states its steps took out (seven Run alls of Sagrada Família, about twenty of Trei Ierarhi, thousands of ordinary edits).</summary>
    public const long DefaultByteBudget = 64L << 20;

    long _byteBudget = DefaultByteBudget;

    /// <summary>The estimated bytes the steps undo keeps hold beyond the model (<see cref="HeldBytes(Transaction)"/> summed).</summary>
    public long UndoBytes => _undo.Sum(HeldBytes);

    void Trim()
    {
        if (_authors.Count > 1) return;
        var over = _limit > 0 ? _undo.Count - _limit : 0;
        if (_byteBudget > 0 && _undo.Count > 1)
        {
            long held = 0;
            var keep = 0;
            for (var i = _undo.Count - 1; i >= 0; i--)
            {
                held += HeldBytes(_undo[i]);
                if (keep > 0 && held > _byteBudget) break;
                keep++;
            }
            over = Math.Max(over, _undo.Count - keep);
        }
        if (over <= 0) return;
        _floor = _undo[over - 1].Seq;
        _undo.RemoveRange(0, over);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Transaction, System.Runtime.CompilerServices.StrongBox<long>> _held = [];

    /// <summary>
    /// What a step holds beyond the model, estimated once per step: the states it took out (each change's before, its attributes
    /// unless the after shares them); what it put in is the model's, or the next step's before. A new element costs nothing, a
    /// replaced one its old attributes, a removed one all of it.
    /// </summary>
    public static long HeldBytes(Transaction t) => _held.GetValue(t, x =>
    {
        long bytes = 96;
        foreach (var c in x.Entities)
            if (c.Before is { } b) bytes += 120 + (ReferenceEquals(b.Attrs, c.After?.Attrs) ? 0 : JsonBytes(b.Attrs));
        foreach (var c in x.Relations)
            if (c.Before is { } r) bytes += 120 + r.Related.Count * 8L + (r.Attrs is { } a && !ReferenceEquals(a, c.After?.Attrs) ? JsonBytes(a) : 0);
        return new(bytes);
    }).Value;

    /// <summary>A JSON tree's size in the heap, roughly (measured against System.Text.Json.Nodes: an object's entry and key, a value's box, a string's characters).</summary>
    public static long JsonBytes(JsonNode? n)
    {
        switch (n)
        {
            case null: return 0;
            case JsonObject o:
            {
                long bytes = 96;
                foreach (var (k, v) in o) bytes += 48 + 2L * k.Length + JsonBytes(v);
                return bytes;
            }
            case JsonArray a:
            {
                long bytes = 72;
                foreach (var v in a) bytes += 8 + JsonBytes(v);
                return bytes;
            }
            default:
                return n is JsonValue jv && jv.TryGetValue<string>(out var str) ? 56 + 2L * str.Length : 40;
        }
    }

    /// <summary>
    /// Several transactions done one after the other, as one (each id's state before the first and after the last, in the order
    /// first touched; what came and went again left out): what a run of undos or redos changed, for its diff.
    /// </summary>
    public static Transaction Fold(string label, IEnumerable<Transaction> parts)
    {
        var step = new OpenStep(label, Me);
        foreach (var t in parts) step.Join(t);
        return new Transaction(0, label, step.Entities, step.Relations, DateTimeOffset.UtcNow);
    }

    /// <summary><paramref name="t"/>'s changes the other way round, last first: what undoing it does.</summary>
    public static Transaction Backwards(Transaction t) => t with
    {
        Entities = [.. t.Entities.Reverse().Select(c => new Change<Entity>(c.Id, c.After, c.Before, c.Order))],
        Relations = [.. t.Relations.Reverse().Select(c => new Change<Relation>(c.Id, c.After, c.Before, c.Order))],
    };

    /// <summary>
    /// Runs <paramref name="edit"/> as one transaction; nothing changed means no transaction (null). A throw leaves the model as it was.
    /// While a step is open (<see cref="Begin"/>) the transaction joins it instead of the history: the one returned has no
    /// sequence number (0) and is not in the undo list; the step becomes one transaction when it is committed.
    /// </summary>
    public Transaction? Execute(string label, Action<IEdit> edit, string author = Me)
    {
        var b = new TransactionBuilder(store, NewId);
        LastRenamed = null;
        try
        {
            edit(b);
            // A notebook cell run again (docs/plan-python-notebook-2.md §1.3): what it makes takes the ids its last run's had.
            if (_open != null && Reuse is { } pool) LastRenamed = b.Reuse(pool);
        }
        catch { b.Rollback(); LastRenamed = null; Reuse?.ForgetAgain(); throw; }
        if (b.EntityChanges.Count == 0 && b.RelationChanges.Count == 0) return null;
        if (_open != null)
        {
            var part = new Transaction(0, label, b.EntityChanges, b.RelationChanges, DateTimeOffset.UtcNow, author);
            _open.Join(part);
            return part;
        }
        var t = new Transaction(++_seq, label, b.EntityChanges, b.RelationChanges, DateTimeOffset.UtcNow, author);
        Push(t);
        return t;
    }

    /// <summary>
    /// The last step done again another way (Adjust last operation, docs/plan-adjust-last.md, decision 4801): <paramref name="last"/>,
    /// which must be the top of the history, taken back, and <paramref name="edit"/> run from the state before it, its new entities
    /// given the ids <paramref name="pool"/> holds (the ones <paramref name="last"/> made, <see cref="IdReuse.Of"/>), so what names
    /// them keeps working. The transaction it makes takes <paramref name="last"/>'s place: still one undo step, by its author. A throw,
    /// or an edit that changes nothing, leaves the model and the history as they were (<paramref name="last"/> back on top).
    /// <paramref name="reverted"/> is called once the step is taken back, before the edit runs.
    /// </summary>
    public Transaction Amend(Transaction last, string label, Action<IEdit> edit, IdReuse pool, Action? reverted = null)
    {
        if (_open != null) throw new ModelException($"A step is open („{_open.Label}”).");
        if (_undo.Count == 0 || !ReferenceEquals(_undo[^1], last)) throw new ModelException($"„{last.Label}” is no longer the last step: it cannot be adjusted.");
        Replaying.Revert(store, last.Entities, last.Relations);
        _undo.RemoveAt(_undo.Count - 1);
        var b = new TransactionBuilder(store, NewId);
        LastRenamed = null;
        try
        {
            // What was built from the step's state is stale now (<paramref name="reverted"/>: the session forgets it).
            reverted?.Invoke();
            edit(b);
            LastRenamed = b.Reuse(pool);
            if (b.EntityChanges.Count == 0 && b.RelationChanges.Count == 0) throw new ModelException($"With these values „{last.Label}” changes nothing: the step is left as it was.");
        }
        catch
        {
            b.Rollback();
            LastRenamed = null;
            pool.ForgetAgain();
            Replaying.Apply(store, last.Entities, last.Relations);
            _undo.Add(last);
            throw;
        }
        var t = new Transaction(++_seq, label, b.EntityChanges, b.RelationChanges, DateTimeOffset.UtcNow, last.Author);
        Push(t);
        return t;
    }

    void Push(Transaction t)
    {
        _undo.Add(t);
        _authors.Add(t.Author);
        // A new edit ends what its author could redo (and no one else's).
        _redo.RemoveAll(x => x.Author == t.Author);
        Trim();
    }

    // ------------------------------------------------------------ a step held open

    /// <summary>
    /// A step held open across several edits (a script's run, docs/plan-python-scripting.md §8): the changes of each
    /// edit made while it is open, folded together as one transaction would hold them (each id's state before the
    /// first edit that touched it, and after the last).
    /// </summary>
    sealed class OpenStep(string label, string author)
    {
        public string Label { get; } = label;
        public string Author { get; } = author;
        readonly Dictionary<string, Change<Entity>> _entities = [];
        readonly List<string> _entityOrder = [];
        readonly Dictionary<string, Change<Relation>> _relations = [];
        readonly List<string> _relationOrder = [];

        public void Join(Transaction t)
        {
            foreach (var c in t.Entities) Fold(_entities, _entityOrder, c);
            foreach (var c in t.Relations) Fold(_relations, _relationOrder, c);
        }

        static void Fold<T>(Dictionary<string, Change<T>> map, List<string> order, Change<T> c) where T : class
        {
            if (map.TryGetValue(c.Id, out var was)) map[c.Id] = was with { After = c.After };
            else { map[c.Id] = c; order.Add(c.Id); }
        }

        public int EntityCount => _entityOrder.Count;
        public IReadOnlyList<string> EntityOrder => _entityOrder;

        public IReadOnlyList<Change<Entity>> Entities => _entityOrder.Select(id => _entities[id]).Where(c => !(c.Before == null && c.After == null)).ToList();
        public IReadOnlyList<Change<Relation>> Relations => _relationOrder.Select(id => _relations[id]).Where(c => !(c.Before == null && c.After == null)).ToList();
    }

    OpenStep? _open;

    /// <summary>
    /// While a step is open, the ids the entities its edits create take, by class (<see cref="IdReuse"/>): a notebook cell
    /// run again gives its new elements the ids of the ones its last run made. Null otherwise; dropped when the step ends.
    /// </summary>
    public IdReuse? Reuse { get; set; }

    /// <summary>The ids the last edit's new entities were given from <see cref="Reuse"/> (each id made and the one it took); null when none.</summary>
    public IReadOnlyDictionary<string, string>? LastRenamed { get; private set; }

    /// <summary>The open step's changes of entities so far, folded (each id's state before the step and now), in the order first touched; none when no step is open.</summary>
    public IReadOnlyList<Change<Entity>> StepEntities => _open?.Entities ?? [];

    /// <summary>How many entities the open step has touched so far: a mark between two parts of it (a notebook's cells run together).</summary>
    public int StepEntityCount => _open?.EntityCount ?? 0;

    /// <summary>The ids the open step has touched, in the order first touched (<see cref="StepEntityCount"/> counts them).</summary>
    public IReadOnlyList<string> StepEntityIds => _open?.EntityOrder ?? [];

    /// <summary>Whether a step is open (<see cref="Begin"/>).</summary>
    public bool StepOpen => _open != null;

    /// <summary>The open step's name, null when none is open.</summary>
    public string? StepLabel => _open?.Label;

    /// <summary>
    /// A step opened: every edit until <see cref="Commit"/> or <see cref="Rollback"/> joins it, and it is undone and
    /// redone whole, named <paramref name="label"/>. Undo and redo wait for it to end (the caller refuses them).
    /// </summary>
    public void Begin(string label, string author = Me)
    {
        if (_open != null) throw new ModelException($"A step is open already („{_open.Label}”).");
        _open = new OpenStep(label, author);
    }

    /// <summary>The open step ended and kept: one transaction in the history (null when it changed nothing).</summary>
    public Transaction? Commit()
    {
        var o = _open ?? throw new ModelException("No step is open.");
        _open = null;
        Reuse = null;
        var entities = o.Entities;
        var relations = o.Relations;
        if (entities.Count == 0 && relations.Count == 0) return null;
        var t = new Transaction(++_seq, o.Label, entities, relations, DateTimeOffset.UtcNow, o.Author);
        Push(t);
        return t;
    }

    /// <summary>
    /// The open step ended and its edits taken back: the model as it was when the step began, nothing in the history.
    /// Returns what was taken back (as an undone transaction is: the changes it had made), null when nothing.
    /// </summary>
    public Transaction? Rollback()
    {
        var o = _open ?? throw new ModelException("No step is open.");
        _open = null;
        Reuse = null;
        var entities = o.Entities;
        var relations = o.Relations;
        if (entities.Count == 0 && relations.Count == 0) return null;
        Replaying.Revert(store, entities, relations);
        return new Transaction(0, o.Label, entities, relations, DateTimeOffset.UtcNow, o.Author);
    }

    /// <summary>
    /// <paramref name="author"/>'s last edit undone. Alone: taken off the
    /// history (the transaction returned is the one undone). Shared: a new
    /// transaction putting back what it changed (the one returned), refused
    /// when someone changed any of it since.
    /// </summary>
    public Transaction? Undo(string author = Me)
    {
        if (Solo(author))
        {
            if (_undo.Count == 0) return null;
            var t = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            Replaying.Revert(store, t.Entities, t.Relations);
            _redo.Add(t);
            return t;
        }
        if (LastOf(author) is not { } last) return null;
        var undo = Compensate(last, back: true);
        _undone.Add(last.Seq);
        _redo.Add(last);
        return undo;
    }

    /// <summary><paramref name="author"/>'s last undo done again: alone, put back on the history; shared, as a new transaction (refused, as undo, when what it changes has changed since).</summary>
    public Transaction? Redo(string author = Me)
    {
        if (Solo(author))
        {
            if (_redo.Count == 0) return null;
            var t = _redo[^1];
            _redo.RemoveAt(_redo.Count - 1);
            Replaying.Apply(store, t.Entities, t.Relations);
            _undo.Add(t);
            return t;
        }
        if (NextOf(author) is not { } next) return null;
        var redo = Compensate(next, back: false);
        _redo.Remove(next);
        return redo;
    }

    /// <summary>
    /// <paramref name="t"/>'s changes put back (<paramref name="back"/>) or done
    /// again, as a new transaction of its author, provided every entity and
    /// relationship it touched is still as it left it (or as it found it).
    /// </summary>
    Transaction Compensate(Transaction t, bool back)
    {
        foreach (var c in t.Entities)
            if (!Same(store.Get(c.Id), back ? c.After : c.Before)) throw new ModelException(Conflict(t, c.Id, back));
        var entities = t.Entities.Select(c => back ? new Change<Entity>(c.Id, c.After, c.Before, c.Order) : c).ToList();
        var relations = new List<Change<Relation>>();
        foreach (var c in t.Relations)
        {
            var (from, to) = back ? (c.After, c.Before) : (c.Before, c.After);
            var now = store.GetRelation(c.Id);
            var made = Members(from, to, now) ?? (Same(now, from) ? to : throw new ModelException(Conflict(t, c.Id, back)));
            relations.Add(new(c.Id, now, ReferenceEquals(made, Gone) ? null : made, c.Order));
        }
        // Undoing runs the changes the other way round, as Revert does: relationships never point at a missing entity.
        if (back) { entities.Reverse(); relations.Reverse(); }
        Replaying.Apply(store, entities, relations);
        var done = new Transaction(++_seq, t.Label, entities, relations, DateTimeOffset.UtcNow, t.Author, back ? t.Seq : null, back ? null : t.Seq);
        _undo.Add(done);
        return done;
    }

    /// <summary>
    /// A relationship whose change was only of its members (a storey's
    /// containment gaining a wall): that change made again, from
    /// <paramref name="from"/> to <paramref name="to"/>, on its members as they
    /// are <paramref name="now"/>, so the others' members stay (a guest's wall
    /// on the same storey). Null when the change was more than its members, or
    /// the relationship is no longer the one it was; then it must be as left.
    /// </summary>
    static Relation? Members(Relation? from, Relation? to, Relation? now)
    {
        var shape = to ?? from;
        if (shape == null) return null;
        bool Like(Relation? r) => r == null || r.Class == shape.Class && r.Relating == shape.Relating && System.Text.Json.Nodes.JsonNode.DeepEquals(r.Attrs, shape.Attrs);
        if (!Like(from) || !Like(to) || !Like(now)) return null;
        var before = from?.Related ?? [];
        var after = to?.Related ?? [];
        var members = (now?.Related ?? []).Where(x => !before.Contains(x) || after.Contains(x)).ToList();
        foreach (var x in after) if (!before.Contains(x) && !members.Contains(x)) members.Add(x);
        // A relationship left without members goes, as when its last member is removed.
        return members.Count == 0 ? Gone : (now ?? shape) with { Related = members };
    }

    /// <summary>What <see cref="Members"/> answers for a relationship left empty: it is removed.</summary>
    static readonly Relation Gone = new("", "", "", []);

    /// <summary>The same state: the same object, or equal field by field (a recovered history reads its transactions anew).</summary>
    static bool Same(Entity? a, Entity? b) =>
        ReferenceEquals(a, b) || a != null && b != null && a.Id == b.Id && a.Class == b.Class && a.Name == b.Name && a.PredefinedType == b.PredefinedType
            && System.Text.Json.Nodes.JsonNode.DeepEquals(a.Attrs, b.Attrs);

    static bool Same(Relation? a, Relation? b) =>
        ReferenceEquals(a, b) || a != null && b != null && a.Id == b.Id && a.Class == b.Class && a.Relating == b.Relating && a.Related.SequenceEqual(b.Related)
            && System.Text.Json.Nodes.JsonNode.DeepEquals(a.Attrs, b.Attrs);

    /// <summary>Who changed <paramref name="id"/> after <paramref name="t"/>, in words.</summary>
    string Conflict(Transaction t, string id, bool back)
    {
        var by = _undo.LastOrDefault(x => x.Seq > t.Seq && x.TouchedIds().Contains(id))?.Author;
        var who = by == null || by == t.Author ? "Someone" : AuthorName?.Invoke(by) ?? by;
        return $"{(back ? "Undo" : "Redo")} „{t.Label}”: {who} changed it after you; it is left as it is.";
    }

    /// <summary>An author's name for the messages (a shared session's participants); their id when null.</summary>
    public Func<string, string?>? AuthorName { get; set; }

    /// <summary>A new or opened project: an empty history, nothing to save.</summary>
    public void Reset()
    {
        _undo.Clear();
        _redo.Clear();
        _undone.Clear();
        _replayed.Clear();
        _places.Clear();
        _authors.Clear();
        _open = null;
        Reuse = null;
        _savedAt = 0;
        _floor = 0;
        _seq = 0;
    }

    /// <summary>The sequence numbers of the transactions replayed, as they were recorded: an undo recorded as a transaction names what it reverts by them.</summary>
    readonly Dictionary<long, long> _replayed = [];

    /// <summary>
    /// Where this model keeps what a replayed change names, by its id and the place the session that recorded it had it at. That
    /// session counted its places on from the model it had (interleaved, with gaps where things went), this one from the file read
    /// again, so the same entity stands at another number here (audit 28.12.2026): an entity changed keeps the place it has here,
    /// one taken out and put back returns to the place it had here, and a new one comes after everything, in the order recorded.
    /// </summary>
    readonly Dictionary<(string Id, int Order), int> _places = [];

    /// <summary><paramref name="recorded"/> with each change at its place in this model (<see cref="_places"/>).</summary>
    Transaction Placed(Transaction recorded)
    {
        int? Known(string id, int order) => store.OrderOf(id) ?? (_places.TryGetValue((id, order), out var was) ? was : null);
        // What is new here takes the next places, in the order the recording session gave them.
        var fresh = recorded.Entities.Select(c => (c.Id, c.Order)).Concat(recorded.Relations.Select(c => (c.Id, c.Order)))
            .Where(x => Known(x.Id, x.Order) == null).Distinct().OrderBy(x => x.Order).ToList();
        foreach (var x in fresh) _places[x] = store.Reserve();
        Change<T> At<T>(Change<T> c) where T : class
        {
            var at = Known(c.Id, c.Order)!.Value;
            _places[(c.Id, c.Order)] = at;
            return at == c.Order ? c : c with { Order = at };
        }
        return recorded with { Entities = [.. recorded.Entities.Select(At)], Relations = [.. recorded.Relations.Select(At)] };
    }

    /// <summary>The replay ended (a recovery done): the places it looked up are let go.</summary>
    public void EndReplay() => _places.Clear();

    /// <summary>A transaction recorded earlier (the recovery journal), done again: applied, and the top of the undo stack.</summary>
    public Transaction Replay(Transaction recorded)
    {
        recorded = Placed(recorded);
        Replaying.Apply(store, recorded.Entities, recorded.Relations);
        long? Mapped(long? seq) => seq is { } x ? _replayed.GetValueOrDefault(x, x) : null;
        var t = recorded with { Seq = ++_seq, Reverts = Mapped(recorded.Reverts), Redoes = Mapped(recorded.Redoes) };
        if (recorded.Seq > 0) _replayed[recorded.Seq] = t.Seq;
        if (t.Reverts is { } undone)
        {
            _undone.Add(undone);
            if (_undo.FirstOrDefault(x => x.Seq == undone) is { } original) _redo.Add(original);
        }
        else if (t.Redoes is { } redone) _redo.RemoveAll(x => x.Seq == redone);
        else _redo.RemoveAll(x => x.Author == t.Author);
        _undo.Add(t);
        _authors.Add(t.Author);
        Trim();
        return t;
    }

    /// <summary>
    /// An undo or redo the recovery journal recorded with the transaction it undid or did again (<paramref name="recorded"/>),
    /// done again: through the history when that transaction was replayed from the same journal and is the one
    /// <paramref name="author"/>'s undo or redo would take; else (it was made before the last save, so the history
    /// read from the file does not hold it) its changes applied, reverted for an undo, as a transaction of their own.
    /// </summary>
    public Transaction? ReplayUndo(Transaction recorded, bool undo, string author = Me)
    {
        var target = undo ? LastOf(author) : NextOf(author);
        if (target != null && _replayed.TryGetValue(recorded.Seq, out var seq) && target.Seq == seq) return undo ? Undo(author) : Redo(author);
        var entities = recorded.Entities.Select(c => undo ? new Change<Entity>(c.Id, c.After, c.Before, c.Order) : c).ToList();
        var relations = recorded.Relations.Select(c => undo ? new Change<Relation>(c.Id, c.After, c.Before, c.Order) : c).ToList();
        if (undo) { entities.Reverse(); relations.Reverse(); }
        return Replay(new Transaction(0, recorded.Label, entities, relations, recorded.At, recorded.Author));
    }

    public void MarkSaved() => _savedAt = Top;

    /// <summary>The model and its history as they stand, to be put back by <see cref="PutBack"/> (a recovery that fails partway, audit 24.12.2026 E1).</summary>
    public sealed class Kept
    {
        internal IReadOnlyList<Entity> Entities = [];
        internal IReadOnlyList<Relation> Relations = [];
        /// <summary>Each one's place in the model, and the next place: the steps kept name them (an undo puts an entity back at its own).</summary>
        internal Dictionary<string, int> Orders = [];
        internal int Next;
        internal Transaction[] Undo = [], Redo = [];
        internal string[] Authors = [];
        internal long[] Undone = [];
        internal KeyValuePair<long, long>[] Replayed = [];
        internal long Seq, SavedAt, Floor;
    }

    /// <summary>What <see cref="PutBack"/> restores: the model's entities and relations, the undo and redo steps, what is saved. Not while a step is open.</summary>
    public Kept Keep()
    {
        if (_open != null) throw new InvalidOperationException("A step is open.");
        return new Kept
        {
            Entities = [.. store.Entities], Relations = [.. store.Relations],
            Orders = store.Entities.Select(e => e.Id).Concat(store.Relations.Select(r => r.Id)).ToDictionary(id => id, id => store.OrderOf(id)!.Value), Next = store.Next,
            Undo = [.. _undo], Redo = [.. _redo], Authors = [.. _authors], Undone = [.. _undone], Replayed = [.. _replayed],
            Seq = _seq, SavedAt = _savedAt, Floor = _floor,
        };
    }

    /// <summary>The model and history <see cref="Keep"/> took, back as they were.</summary>
    public void PutBack(Kept k)
    {
        store.Clear();
        foreach (var e in k.Entities) store.Put(e, k.Orders[e.Id]);
        foreach (var r in k.Relations) store.Put(r, k.Orders[r.Id]);
        store.Next = k.Next;
        Reset();
        _undo.AddRange(k.Undo);
        _redo.AddRange(k.Redo);
        _authors.UnionWith(k.Authors);
        _undone.UnionWith(k.Undone);
        foreach (var (a, b) in k.Replayed) _replayed[a] = b;
        _seq = k.Seq;
        _savedAt = k.SavedAt;
        _floor = k.Floor;
    }

    /// <summary>Loads entities and relationships as they were saved: no transaction, no undo step.</summary>
    public void Load(IEnumerable<Entity> entities, IEnumerable<Relation> relations)
    {
        store.Clear();
        foreach (var e in entities) store.Put(e);
        foreach (var r in relations) store.Put(r);
        Reset();
    }
}

/// <summary>An edit refused for a reason the user should read.</summary>
public class ModelException(string message) : Exception(message);
