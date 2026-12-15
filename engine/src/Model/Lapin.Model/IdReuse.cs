using System.Text.Json.Nodes;

namespace Lapin.Model;

/// <summary>
/// Ids waiting to be taken again, by class, in order (docs/plan-python-notebook-2.md §1.3, decision 3502): a notebook cell
/// run again deletes what its last run made and gives what it makes now the same GlobalIds, the n-th new entity of a class
/// the n-th old one's, so tags, dimensions, sheets and links that named the old ones keep working. Each id with the place it
/// had in the model, where the new entity is put.
/// </summary>
public sealed class IdReuse
{
    readonly Dictionary<string, Queue<string>> _byClass = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> _orders = new(StringComparer.Ordinal);

    /// <summary>An id of <paramref name="class"/> to give again, after those added before it; <paramref name="order"/>: its place in the model, when known.</summary>
    public void Add(string @class, string id, int? order = null)
    {
        (_byClass.TryGetValue(@class, out var q) ? q : _byClass[@class] = new()).Enqueue(id);
        if (order is { } o) _orders[id] = o;
    }

    /// <summary>How many ids are left to give.</summary>
    public int Count => _byClass.Values.Sum(q => q.Count);

    /// <summary>The places the ids had in the model.</summary>
    public IReadOnlyDictionary<string, int> Orders => _orders;

    /// <summary>The next id of <paramref name="class"/> that <paramref name="free"/> lets be taken (those it refuses are skipped for good); null when none is left.</summary>
    public (string Id, int? Order)? Take(string @class, Func<string, bool> free)
    {
        if (!_byClass.TryGetValue(@class, out var q)) return null;
        while (q.Count > 0)
        {
            var id = q.Dequeue();
            if (free(id)) return (id, _orders.TryGetValue(id, out var o) ? o : null);
        }
        return null;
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
