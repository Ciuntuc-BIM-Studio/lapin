using System.Runtime.CompilerServices;

namespace Lapin.Geometry;

/// <summary>
/// A 128-bit hash of a solid's content: its vertices (their bits), its faces' loops, normals and tags, and its tag. Two solids
/// with the same hash are the same solid for every purpose (docs/plan-boolean-cache.md): what is worked out from one (a Studio
/// step) may be taken for the other. Worked out once per solid (solids are never changed once made).
/// </summary>
public static class SolidHash
{
    static readonly ConditionalWeakTable<Solid, StrongBox<(ulong, ulong)>> Known = new();

    public static (ulong A, ulong B) Of(Solid s) => Known.GetValue(s, static x => new StrongBox<(ulong, ulong)>(Compute(x))).Value;

    static (ulong, ulong) Compute(Solid s)
    {
        ulong a = 0xcbf29ce484222325UL, b = 0x84222325cbf29ce4UL;
        void Add(ulong v)
        {
            a = (a ^ v) * 0x100000001b3UL;
            b = Mix(b + v * 0x9E3779B97F4A7C15UL);
        }
        void Str(string? t)
        {
            if (t == null) { Add(0xA5A5A5A5UL); return; }
            Add((ulong)t.Length);
            foreach (var c in t) Add(c);
        }
        Add((ulong)s.Vertices.Length);
        foreach (var v in s.Vertices) { Add((ulong)BitConverter.DoubleToInt64Bits(v.X)); Add((ulong)BitConverter.DoubleToInt64Bits(v.Y)); Add((ulong)BitConverter.DoubleToInt64Bits(v.Z)); }
        Add((ulong)s.Faces.Length);
        foreach (var f in s.Faces)
        {
            Add((ulong)f.Outer.Length);
            foreach (var i in f.Outer) Add((ulong)i);
            Add((ulong)f.Holes.Length);
            foreach (var h in f.Holes) { Add((ulong)h.Length); foreach (var i in h) Add((ulong)i); }
            Add((ulong)BitConverter.DoubleToInt64Bits(f.Normal.X)); Add((ulong)BitConverter.DoubleToInt64Bits(f.Normal.Y)); Add((ulong)BitConverter.DoubleToInt64Bits(f.Normal.Z));
            Str(f.Tag);
        }
        Str(s.Tag);
        return (a, b);
    }

    static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
        z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
        return z ^ (z >> 31);
    }

    /// <summary>What a solid holds, roughly, in bytes (a cache's measure).</summary>
    public static long Bytes(Solid s)
    {
        long n = 64 + s.Vertices.Length * 24L;
        foreach (var f in s.Faces) { n += 72 + f.Outer.Length * 4L; foreach (var h in f.Holes) n += 24 + h.Length * 4L; }
        return n;
    }
}
