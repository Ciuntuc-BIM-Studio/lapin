using System.Runtime.CompilerServices;

namespace Lapin.Geometry;

/// <summary>
/// Solids whose flats stand for a smooth surface (a free-form SubD body's limit surface): views draw them by their outline and
/// their real edges (creases, borders, where they meet other faces), not by the folds between their flats, as the 3D draws its
/// edges (filming, decision 1154: a free-form seat drew as a black blob of facets in a 1:100 plan). The mark rides on the solid
/// object, carried by <see cref="SolidBuilder.Transform"/> and by whoever makes a new body out of a marked one (<see cref="Carry"/>).
/// </summary>
public static class SmoothBodies
{
    static readonly ConditionalWeakTable<Solid, object> Marked = [];
    static readonly object Yes = new();

    /// <summary>The solid marked smooth, and given back.</summary>
    public static Solid Mark(Solid s)
    {
        Marked.AddOrUpdate(s, Yes);
        return s;
    }

    public static bool Is(Solid? s) => s != null && Marked.TryGetValue(s, out _);

    /// <summary><paramref name="to"/> marked when any of <paramref name="from"/> is; given back.</summary>
    public static Solid Carry(Solid to, params Solid?[] from)
    {
        foreach (var f in from) if (Is(f)) return Mark(to);
        return to;
    }
}
