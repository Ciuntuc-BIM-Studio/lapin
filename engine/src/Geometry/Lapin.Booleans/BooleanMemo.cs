using Lapin.Geometry;

namespace Lapin.Booleans;

/// <summary>
/// The booleans done before, by what went in (docs/plan-boolean-cache.md): the operation, the content of every body
/// (<see cref="SolidHash"/>, in order) and the tag. The same bodies give the same result, so a result is taken from here when an
/// element is built again among neighbours that did not change (a cut priority against the dome next door, a Studio solid's steps,
/// a snapshot or an open building every element anew). A boolean that failed is kept as its failure and fails again the same way.
/// Bounded by <see cref="MaxBytes"/> (the least recently used go first); thread-safe.
/// </summary>
public sealed class BooleanMemo
{
    /// <summary>What the results kept may hold, in bytes (as <see cref="SolidHash.Bytes"/> estimates them).</summary>
    public long MaxBytes { get; set; } = 192L << 20;

    /// <summary>Off: every boolean done each time, as before (the tests that compare the two).</summary>
    public bool On { get; set; } = !CacheSwitch.Off("memo");

    readonly record struct Key(int Op, ulong A, ulong B, int Count, string? Tag);
    sealed record Entry(Key Key, Solid? Result, string? Failure, long Bytes);

    readonly object _lock = new();
    readonly Dictionary<Key, LinkedListNode<Entry>> _map = [];
    readonly LinkedList<Entry> _order = new();
    long _bytes, _hits, _misses;

    public (long Hits, long Misses, long Bytes, int Count) Stats { get { lock (_lock) return (_hits, _misses, _bytes, _map.Count); } }

    public void Clear() { lock (_lock) { _map.Clear(); _order.Clear(); _bytes = 0; } }

    static Key KeyOf(int op, IEnumerable<Solid> inputs, string? tag)
    {
        ulong a = (ulong)op * 0x9E3779B97F4A7C15UL, b = 0x632BE59BD9B4E019UL;
        var n = 0;
        foreach (var s in inputs)
        {
            var (ha, hb) = SolidHash.Of(s);
            // In order: a less b is not b less a.
            a = (a ^ ha) * 0x100000001b3UL + (ulong)n;
            b = Mix(b ^ hb ^ ((ulong)n << 32));
            n++;
        }
        return new Key(op, a, b, n, tag);
    }

    static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
        z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
        return z ^ (z >> 31);
    }

    public Solid? Get(int op, IEnumerable<Solid> inputs, string? tag, Func<Solid?> make)
    {
        if (!On) return make();
        var key = KeyOf(op, inputs, tag);
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                _hits++;
                if (node.Value.Failure is { } why) throw new InvalidOperationException(why);
                return node.Value.Result;
            }
            _misses++;
        }
        Solid? result;
        try { result = make(); }
        catch (InvalidOperationException ex)
        {
            Keep(new Entry(key, null, ex.Message, 256 + ex.Message.Length * 2L));
            throw;
        }
        Keep(new Entry(key, result, null, 256 + (result != null ? SolidHash.Bytes(result) : 0)));
        return result;
    }

    void Keep(Entry e)
    {
        if (e.Bytes > MaxBytes / 4) return;
        lock (_lock)
        {
            if (_map.ContainsKey(e.Key)) return;
            _map[e.Key] = _order.AddFirst(e);
            _bytes += e.Bytes;
            while (_bytes > MaxBytes && _order.Last is { } last)
            {
                _order.RemoveLast();
                _map.Remove(last.Value.Key);
                _bytes -= last.Value.Bytes;
            }
        }
    }
}
