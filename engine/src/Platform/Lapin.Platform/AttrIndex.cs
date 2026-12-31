using System.Runtime.CompilerServices;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A class's elements by the value of one of their text attributes (a room's finish parts by <c>roomId</c>; audit 24.12.2026, E15),
/// indexed once per revision of the store instead of the class listed and filtered for each one asked about (each room of a plan
/// redraw, of a schedule). What reads it notes the class, as the listing did: its dependencies are what they were.
/// </summary>
public static class AttrIndex
{
    sealed class Maps(long revision)
    {
        public readonly long Revision = revision;
        public readonly Dictionary<(string Class, string Attr), Dictionary<string, List<Entity>>> ByKey = [];
    }

    static readonly ConditionalWeakTable<ModelStore, Maps> indexes = new();

    /// <summary>
    /// The elements of <paramref name="ifcClass"/> whose <paramref name="attr"/> is <paramref name="value"/>, in the document's order;
    /// over an edit (a command checking) the class listed, as before.
    /// </summary>
    public static IReadOnlyList<Entity> Of(IModelView m, string ifcClass, string attr, string value)
    {
        if (NearReads.Store(m) is not { } store) return [.. m.OfClass(ifcClass).Where(e => e.Str(attr) == value)];
        if (m is TrackingView tv) tv.Read.Add(TrackingView.ClassKey(ifcClass));
        Dictionary<string, List<Entity>> map;
        lock (indexes)
        {
            if (!indexes.TryGetValue(store, out var maps) || maps.Revision != store.Revision)
            {
                maps = new Maps(store.Revision);
                indexes.AddOrUpdate(store, maps);
            }
            if (!maps.ByKey.TryGetValue((ifcClass, attr), out map!))
            {
                map = new Dictionary<string, List<Entity>>(StringComparer.Ordinal);
                foreach (var e in store.OfClass(ifcClass))
                    if (e.Str(attr) is { } v) (map.TryGetValue(v, out var l) ? l : map[v] = []).Add(e);
                maps.ByKey[(ifcClass, attr)] = map;
            }
        }
        return map.TryGetValue(value, out var found) ? found : [];
    }
}
