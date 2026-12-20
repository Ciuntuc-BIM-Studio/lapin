namespace Lapin.Geometry;

/// <summary>
/// Bodies made by a pure function of numbers (a profile turned about an axis), kept by a 128-bit hash of every number that went
/// in, bit for bit (docs/plan-boolean-cache.md, decision 3993). The same numbers make the same body, so it is taken
/// from here when a Studio solid is built again (its own build, or its envelope for a neighbour's cut at every revision).
/// Bounded by <see cref="MaxBytes"/>, the least recently used out first; thread-safe. Off with <c>LAPIN_NOCACHE=made</c>.
/// </summary>
public sealed class MadeMemo(long maxBytes)
{
    public static bool On = !CacheSwitch.Off("made");

    public long MaxBytes { get; set; } = maxBytes;

    readonly record struct Key(ulong A, ulong B);
    sealed record Entry(Key Key, Solid? Solid, long Bytes);

    readonly object _lock = new();
    readonly Dictionary<Key, LinkedListNode<Entry>> _map = [];
    readonly LinkedList<Entry> _order = new();
    long _bytes, _hits, _misses;

    public (long Hits, long Misses, long Bytes, int Count) Stats { get { lock (_lock) return (_hits, _misses, _bytes, _map.Count); } }

    public void Clear() { lock (_lock) { _map.Clear(); _order.Clear(); _bytes = 0; } }

    /// <summary>The numbers of a call, hashed in order: every one goes in by its bits, and the count of each list before it.</summary>
    public struct Hasher
    {
        ulong _a, _b;
        public Hasher(int kind) { _a = 0xcbf29ce484222325UL ^ (ulong)kind; _b = 0x9E3779B97F4A7C15UL * (ulong)(kind + 1); }
        public void Add(ulong v) { _a = (_a ^ v) * 0x100000001b3UL; _b = Mix(_b + v * 0x9E3779B97F4A7C15UL); }
        public void Add(double v) => Add((ulong)BitConverter.DoubleToInt64Bits(v));
        public void Add(Vec3 v) { Add(v.X); Add(v.Y); Add(v.Z); }
        public void Add(IReadOnlyList<Vec3> l) { Add((ulong)l.Count); foreach (var p in l) Add(p); }
        public readonly (ulong, ulong) Value => (_a, _b);
        static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
            z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
            return z ^ (z >> 31);
        }
    }

    public Solid? Get(Hasher h, Func<Solid?> make)
    {
        if (!On) return make();
        var (a, b) = h.Value;
        var key = new Key(a, b);
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                _hits++;
                return node.Value.Solid;
            }
            _misses++;
        }
        var made = make();
        var bytes = 128 + (made != null ? SolidHash.Bytes(made) : 0);
        if (bytes > MaxBytes / 4) return made;
        lock (_lock)
        {
            if (_map.ContainsKey(key)) return made;
            _map[key] = _order.AddFirst(new Entry(key, made, bytes));
            _bytes += bytes;
            while (_bytes > MaxBytes && _order.Last is { } last)
            {
                _order.RemoveLast();
                _map.Remove(last.Value.Key);
                _bytes -= last.Value.Bytes;
            }
        }
        return made;
    }
}
