using System.Text.Json.Nodes;
using Lapin.Geometry;

namespace Lapin.Studio;

/// <summary>
/// The Studio steps done before, by the body they were done on (its content, <see cref="SolidHash"/>), the step's own numbers
/// (its JSON as written) and, for a shell, its inner body (docs/plan-boolean-cache.md). A Studio solid's steps are all done
/// again each time it is built — a step added, a neighbour asking for its envelope at each revision — and each is a boolean
/// on bodies of tens of thousands of faces; the same step on the same body gives the same body, so it is taken from here.
/// Bounded (<see cref="MaxBytes"/>, the least recently used go first); a step that throws is not kept.
/// </summary>
public static class StepMemo
{
    /// <summary>Off only for the tests that compare with the steps done each time.</summary>
    public static bool On = !CacheSwitch.Off("step");

    /// <summary>What the bodies kept may hold, in bytes (estimated as <see cref="SolidHash.Bytes"/>).</summary>
    public static long MaxBytes = 96L << 20;

    readonly record struct Key(ulong A, ulong B, ulong IA, ulong IB, string Step);
    sealed record Entry(Key Key, Solid? Solid, string? Problem, long Bytes);

    static readonly object Lock = new();
    static readonly Dictionary<Key, LinkedListNode<Entry>> Map = [];
    static readonly LinkedList<Entry> Order = new();
    static long _bytes;
    static long _hits, _misses;

    public static (long Hits, long Misses, long Bytes, int Count) Stats { get { lock (Lock) return (_hits, _misses, _bytes, Map.Count); } }

    public static void Clear() { lock (Lock) { Map.Clear(); Order.Clear(); _bytes = 0; } }

    public static (Solid? Solid, string? Problem) Get(Solid cur, JsonObject f, Solid? inner, Func<(Solid? Solid, string? Problem)> make)
    {
        var (a, b) = SolidHash.Of(cur);
        var (ia, ib) = inner != null ? SolidHash.Of(inner) : (0UL, 0UL);
        var key = new Key(a, b, ia, ib, f.ToJsonString());
        lock (Lock)
        {
            if (Map.TryGetValue(key, out var node))
            {
                Order.Remove(node);
                Order.AddFirst(node);
                _hits++;
                return (node.Value.Solid, node.Value.Problem);
            }
            _misses++;
        }
        var made = make();
        var bytes = 256 + key.Step.Length * 2L + (made.Solid != null ? SolidHash.Bytes(made.Solid) : 0);
        if (bytes > MaxBytes / 4) return made;
        lock (Lock)
        {
            if (Map.ContainsKey(key)) return made;
            Map[key] = Order.AddFirst(new Entry(key, made.Solid, made.Problem, bytes));
            _bytes += bytes;
            while (_bytes > MaxBytes && Order.Last is { } last)
            {
                Order.RemoveLast();
                Map.Remove(last.Value.Key);
                _bytes -= last.Value.Bytes;
            }
        }
        return made;
    }
}
