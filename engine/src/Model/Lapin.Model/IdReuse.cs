using System.Text.Json.Nodes;

namespace Lapin.Model;

/// <summary>
/// Ids waiting to be taken again, by class, in order (docs/plan-python-notebook-2.md §1.3, decision 3502): a notebook cell
/// run again deletes what its last run made and gives what it makes now the same GlobalIds, so tags, dimensions, sheets and
/// links that named the old ones keep working. Each old entity is given back to the new one made at the same step
/// (decision 4330): first the one whose <see cref="Key"/> (what it was when the edit that made it ended: class, name,
/// attributes and the relationships it is related by) is the same, else the n-th of its class
/// in the order the last run made them, never the order the model keeps them in (openings, doors and windows are not kept in
/// the order they were made, FINDINGS.md §13 of the Sagrada Família example). Each id with the place it had in the model,
/// where the new entity is put. While a cell runs, the pool also notes what the run makes, in order, with its key: what the
/// cell's record keeps for the next run.
/// </summary>
public sealed class IdReuse
{
    sealed class Slot(string id, string? key) { public string Id = id; public string? Key = key; public bool Gone; }
    sealed class OfClass { public readonly List<Slot> All = []; public int Next; public readonly Dictionary<string, Queue<Slot>> ByKey = new(StringComparer.Ordinal); }

    readonly Dictionary<string, OfClass> _byClass = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> _orders = new(StringComparer.Ordinal);
    readonly Dictionary<string, (int At, string Key)> _made = new(StringComparer.Ordinal);
    int _left;

    /// <summary>
    /// An id of <paramref name="class"/> to give again, after those added before it; <paramref name="order"/>: its place in the
    /// model, when known; <paramref name="key"/>: its <see cref="Key"/> when it was made (none in a record written before decision 4330).
    /// </summary>
    public void Add(string @class, string id, int? order = null, string? key = null)
    {
        var c = _byClass.TryGetValue(@class, out var x) ? x : _byClass[@class] = new();
        var slot = new Slot(id, string.IsNullOrEmpty(key) ? null : key);
        c.All.Add(slot);
        if (slot.Key is { } k) (c.ByKey.TryGetValue(k, out var q) ? q : c.ByKey[k] = new()).Enqueue(slot);
        _left++;
        if (order is { } o) _orders[id] = o;
    }

    /// <summary>How many ids are left to give.</summary>
    public int Count => _left;

    /// <summary>The places the ids had in the model.</summary>
    public IReadOnlyDictionary<string, int> Orders => _orders;

    /// <summary>
    /// The id of <paramref name="class"/> to give an entity whose key is <paramref name="key"/>: the first left with the same
    /// key, else the first left; only those <paramref name="free"/> lets be taken (those it refuses are dropped for good); null
    /// when none is left.
    /// </summary>
    public (string Id, int? Order)? Take(string @class, Func<string, bool> free, string? key = null)
    {
        if (!_byClass.TryGetValue(@class, out var c)) return null;
        Slot? Give(Slot s)
        {
            s.Gone = true;
            _left--;
            return free(s.Id) ? s : null;
        }
        if (key != null && c.ByKey.TryGetValue(key, out var q))
            while (q.Count > 0)
                if (q.Dequeue() is { Gone: false } s && Give(s) is { } got) return (got.Id, _orders.TryGetValue(got.Id, out var o) ? o : null);
        while (c.Next < c.All.Count)
            if (c.All[c.Next++] is { Gone: false } s && Give(s) is { } got) return (got.Id, _orders.TryGetValue(got.Id, out var o) ? o : null);
        return null;
    }

    /// <summary>Notes an entity the run made (its id as it stays, after any id taken again) and its key, in the order made.</summary>
    public void Made(string id, string key) => _made.TryAdd(id, (_made.Count, key));

    /// <summary>When (in the run's order) an entity was made and its key; null when the pool did not see it made.</summary>
    public (int At, string Key)? MadeAt(string id) => _made.TryGetValue(id, out var m) ? m : null;

    readonly HashSet<string> _again = new(StringComparer.Ordinal);

    /// <summary>
    /// An entity already in the model that the edit running now makes again, keeping its id: when the edit ends it is noted as made
    /// where it was touched among what the edit made, with the key a new one would have, so the cell's record lists it like the rest.
    /// </summary>
    public void MakeAgain(string id)
    {
        _again.Add(id);
        // Its id is taken for good: a later entity of its class must not get it, should the cell delete it after.
        foreach (var c in _byClass.Values)
            foreach (var s in c.All)
                if (!s.Gone && s.Id == id) { s.Gone = true; _left--; }
    }

    public bool IsMadeAgain(string id) => _again.Contains(id);

    /// <summary>Ends what <see cref="MakeAgain"/> noted: the edit it was for ended, or was rolled back.</summary>
    public void ForgetAgain() => _again.Clear();

    /// <summary>
    /// The ids <paramref name="t"/> gave the entities it created, in the order it made them, each with its place in the model and
    /// its <see cref="Key"/> worked out as <see cref="TransactionBuilder.Reuse"/> works out a new one's: what an edit done again in
    /// its place takes (Adjust last operation, <see cref="History.Amend"/>).
    /// </summary>
    public static IdReuse Of(Transaction t)
    {
        var pool = new IdReuse();
        var made = t.Entities.Where(c => c is { Before: null, After: not null }).ToList();
        var ids = made.ToDictionary(c => c.Id, _ => "~", StringComparer.Ordinal);
        var relatedBy = new Dictionary<string, List<Relation>>(StringComparer.Ordinal);
        foreach (var c in t.Relations)
            if (c.After is { } r)
                foreach (var x in r.Related)
                    if (ids.ContainsKey(x)) (relatedBy.TryGetValue(x, out var l) ? l : relatedBy[x] = []).Add(r);
        foreach (var c in made) pool.Add(c.After!.Class, c.Id, c.Order, Key(c.After!, relatedBy.GetValueOrDefault(c.Id) ?? [], ids));
        return pool;
    }

    /// <summary>
    /// What tells one made entity from another across runs: a short hash of its class, name, type and attributes, and of the
    /// relationships it is a related part of (their class and what relates it), every id this edit made read through
    /// <paramref name="ids"/> (as a blank), so it comes out the same at every run.
    /// </summary>
    public static string Key(Entity e, IEnumerable<Relation> relations, IReadOnlyDictionary<string, string> ids)
    {
        var attrs = IdRewrite.Names(e.Attrs, ids) ? IdRewrite.Apply(e.Attrs.DeepClone(), ids)! : e.Attrs;
        var text = new System.Text.StringBuilder().Append(e.Class).Append('\0').Append(e.Name).Append('\0').Append(e.PredefinedType).Append('\0').Append(attrs.ToJsonString());
        foreach (var r in relations.Select(r => $"{r.Class}\u0001{ids.GetValueOrDefault(r.Relating, r.Relating)}").Order(StringComparer.Ordinal))
            text.Append('\0').Append(r);
        return Hashes.Sha256Hex(text.ToString())[..16];
    }
}

/// <summary>Ids named in an entity's attributes or a relationship's, rewritten: any text value that is exactly one of the ids.</summary>
public static class IdRewrite
{
    /// <summary>Whether <paramref name="node"/> holds, anywhere, a text that is one of <paramref name="map"/>'s keys.</summary>
    public static bool Names(JsonNode? node, IReadOnlyDictionary<string, string> map) => node switch
    {
        JsonObject o => o.Any(kv => Names(kv.Value, map)),
        JsonArray a => a.Any(x => Names(x, map)),
        JsonValue v => v.TryGetValue<string>(out var s) && map.ContainsKey(s),
        _ => false,
    };

    /// <summary><paramref name="node"/> (changed in place, so give it a copy) with each text that is a key of <paramref name="map"/> replaced by its value.</summary>
    public static JsonNode? Apply(JsonNode? node, IReadOnlyDictionary<string, string> map)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Select(kv => kv.Key).ToList())
                {
                    var was = o[key];
                    var n = Apply(was, map);
                    if (!ReferenceEquals(n, was)) o[key] = n;
                }
                return o;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++) { var n = Apply(a[i], map); if (!ReferenceEquals(n, a[i])) a[i] = n; }
                return a;
            case JsonValue v when v.TryGetValue<string>(out var s) && map.TryGetValue(s, out var to):
                return JsonValue.Create(to);
            default:
                return node;
        }
    }
}
