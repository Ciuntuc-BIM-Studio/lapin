using System.Runtime.CompilerServices;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Schedules;

/// <summary>
/// What the views on sheets show, for a field schedule filtered by sheet (docs/plan-schedules-2.md S6, decision 4885): the elements
/// each view's drawing shows (<see cref="QuickSelect.ShownIn"/>: its storey, range and crop, its Visibility / Graphics and the
/// elements hidden in it, resolved by the one resolver the drawings use), the sheets named by their ids, numbers or names, or
/// <see cref="FieldScheduleOptions.ThisSheet"/> for the sheets the schedule is placed on. Worked out on every ask; each view's set
/// is kept for its model revision only (per session), so a schedule asked again, or a sheet drawn with it, does not draw the
/// views again until the model changes.
/// </summary>
public static class SheetShows
{
    static readonly ConditionalWeakTable<object, Dictionary<string, (long Revision, HashSet<string> Ids)>> Caches = new();

    /// <summary>The sheets <paramref name="wanted"/> names, in the project's order.</summary>
    public static List<Entity> SheetsOf(IModelView m, IReadOnlyList<string> wanted, Entity? schedule) =>
    [
        .. m.OfClass(Sheets.Class).Where(sh => wanted.Any(w => w == FieldScheduleOptions.ThisSheet
            ? schedule != null && Sheets.Viewports(sh).Any(vp => vp.ViewId == schedule.Id)
            : w == sh.Id || string.Equals(w, sh.Str("number"), StringComparison.OrdinalIgnoreCase) || string.Equals(w, sh.Name, StringComparison.OrdinalIgnoreCase))),
    ];

    /// <summary>The ids of the elements the views on those sheets show.</summary>
    public static HashSet<string> Of(IQueryContext q, IReadOnlyList<string> wanted, Entity? schedule)
    {
        var m = q.Model;
        var o = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sheet in SheetsOf(m, wanted, schedule))
            foreach (var vp in Sheets.Viewports(sheet))
                // A view, a level's default plan too (a schedule placed beside it shows no elements).
                if (Views.Find(m, vp.ViewId) is { } view) o.UnionWith(ShownIn(q, view));
        return o;
    }

    /// <summary>What a view shows, kept for the model's revision.</summary>
    public static HashSet<string> ShownIn(IQueryContext q, Entity view)
    {
        var cache = Caches.GetValue(q.Services, _ => []);
        var revision = q.Model.Revision;
        lock (cache)
            if (cache.TryGetValue(view.Id, out var hit) && hit.Revision == revision) return hit.Ids;
        var ids = QuickSelect.ShownIn(q, view);
        lock (cache) cache[view.Id] = (revision, ids);
        return ids;
    }
}
