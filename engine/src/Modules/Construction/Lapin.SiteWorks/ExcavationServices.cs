using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.SiteWorks;

/// <summary>
/// The excavations dug out of the terrain (decision 5289): each one's raised body (<see cref="Excavations.Dig.Cutter"/>) taken out
/// of the terrain it was dug in, the topsoil strips first; the earth each took stays a part of the terrain
/// (<see cref="GroundCut.Key"/>) that <see cref="ExcavationBackfill"/> leaves out where the view shows the excavation.
/// </summary>
public sealed class ExcavationGroundCuts : IGroundCuts
{
    public IEnumerable<GroundCut> CutsOf(IModelView model, IServices services, Entity terrain)
    {
        var o = new List<(bool Topsoil, string Id, GroundCut Cut)>();
        foreach (var e in model.OfClass(Excavations.Class))
            if (Excavations.ShapeOf(e, model, services) is { Cutter: { } cutter } d && d.Terrain == terrain.Id)
                o.Add((d.Kind == "topsoil", e.Id, new GroundCut(e.Id, cutter)));
        return o.OrderByDescending(x => x.Topsoil).ThenBy(x => x.Id, StringComparer.Ordinal).Select(x => x.Cut);
    }
}

/// <summary>
/// The ground over an excavation, filled back (decision 5289): the terrain's part standing for the earth an excavation took is left
/// out where the view shows the excavation (its phase, the date a 4D view shows, its category, its own hiding), so the hole shows
/// while it is dug and the ground is whole before and after. Plans, sections, elevations, sheets and the 3D exports ask it; the
/// 3D view works the same out from its looks (ui sitework/groundCuts.ts).
/// </summary>
public sealed class ExcavationBackfill : IViewPartFilter
{
    public bool Hides(IQueryContext q, Entity view, Entity element, string? partKey)
    {
        if (GroundCut.ElementOf(partKey) is not { } id || q.Model.Get(id) is not { } x) return false;
        return Shown(q, view, x);
    }

    /// <summary>Whether a view shows an element: not hidden by its graphics, by name, or by a module's filter (phases, a date).</summary>
    public static bool Shown(IQueryContext q, Entity view, Entity x)
    {
        if (VisibilityGraphics.Of(q.Model, view).Hides(x)) return false;
        if (view.Attrs["hiddenElements"] is JsonArray hidden && hidden.Any(h => (string?)h == x.Id)) return false;
        foreach (var f in q.Services.All<IViewElementFilter>())
            if (f.For(q, view, x) is { Hide: true }) return false;
        return true;
    }
}

/// <summary>An excavation written to IFC as what its body is now (decision 5289): a pit or a trench as its footings make it, not as it was dug first.</summary>
public sealed class ExcavationExportKind : IIfcExportKind
{
    public IfcExportKind? KindOf(IModelView model, Entity element) => null;

    public IfcExportKind? KindOf(IModelView model, Entity element, Func<string, ElementGeometry?> geometry)
    {
        if (element.Class != Excavations.Class || Excavations.DigOf(geometry(element.Id)) is not { } d) return null;
        return new IfcExportKind(IfcClass.EarthworksCut, Excavations.Predefined(d.Kind), null);
    }
}

/// <summary>
/// The excavations on the work schedule (decision 5289): each is dug its <c>digDays</c> working days (a sample: 2, a topsoil strip
/// 3) before the first task on its footings starts, and filled back <c>backfillDays</c> (a sample: 1) after the last task on its
/// footings and on what stands in it (basement walls, a slab's bottom layers, pipes) finishes.
/// </summary>
public static class ExcavationLives
{
    public const int DigDays = 2, TopsoilDays = 3, BackfillDays = 1;

    public static IEnumerable<TemporaryLife> Of(IModelView m, IServices? s)
    {
        var digs = new List<(Entity E, List<string> Footings, List<string> Until)>();
        foreach (var e in m.OfClass(Excavations.Class))
        {
            var footings = Excavations.FootingsOf(m, e).Select(f => f.Id).ToList();
            if (footings.Count == 0) continue;
            var until = new List<string>(footings);
            if (s != null && e.Str("kind") != "topsoil" && Excavations.DigOf(e, m, s) is { } d) until.AddRange(d.Occupiers.Where(x => !until.Contains(x)));
            digs.Add((e, footings, until));
        }
        foreach (var (e, footings, until) in digs)
        {
            var topsoil = e.Str("kind") == "topsoil";
            var lead = (int)Math.Max(0, Math.Round(e.NumOrNull("digDays") ?? (topsoil ? TopsoilDays : DigDays)));
            var after = (int)Math.Max(0, Math.Round(e.NumOrNull("backfillDays") ?? BackfillDays));
            // A topsoil strip is spread back once what is dug under it is filled: after what stands in those digs too.
            var all = topsoil ? until.Concat(digs.Where(x => x.E.Str("kind") != "topsoil" && x.Footings.Intersect(footings).Any()).SelectMany(x => x.Until)).Distinct().ToList() : until;
            yield return new TemporaryLife(e.Id, "excavation", footings, after, true, lead, all);
        }
    }
}

/// <summary>
/// An excavation's footings deleted (audit 02.01.2027): they leave its list in the same undo step, so it names no element that is
/// gone, and an excavation left with none of its footings goes with the last of them (it is dug for them alone: left behind it
/// built nothing and stayed in the model, the schedules and the IFC file), as a sunshade goes with its window.
/// </summary>
public sealed class ExcavationFootingsGoing : IDeletionFollowers
{
    public void Deleting(ICommandContext ctx, IReadOnlySet<string> deleting)
    {
        foreach (var e in ctx.Model.OfClass(Excavations.Class).Where(x => !deleting.Contains(x.Id)).ToList())
        {
            if (e.Attrs["footings"] is not JsonArray list) continue;
            var ids = list.Select(x => (string?)x).OfType<string>().ToList();
            if (!ids.Any(deleting.Contains)) continue;
            var left = ids.Where(id => !deleting.Contains(id)).ToList();
            if (left.All(id => ctx.Model.Get(id) is not { Class: IfcClass.Footing })) { ctx.Remove(e.Id); continue; }
            var attrs = e.CloneAttrs();
            attrs["footings"] = new JsonArray([.. left.Select(id => (JsonNode)id)]);
            ctx.Replace(e.With(attrs: attrs));
        }
    }
}
