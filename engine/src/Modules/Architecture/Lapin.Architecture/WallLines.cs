using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// What a wall's temporary dimensions measure to (decisions 693, 733): the storey's walls as lines for <c>view.dimLines</c>
/// (<see cref="DimLines"/>). The older query <c>architecture.wallLines</c>, the straight walls alone, went with the command
/// triage of 24.12.2026: view.dimLines gives the same numbers, curved walls too.
/// </summary>
public static class WallLines
{
    /// <summary>
    /// The storey's straight walls as temporary-dimension lines (decision 733, <see cref="DimLines"/>): axis, faces, core faces
    /// (the whole wall when no layer is core), the reference line it keeps, its joins. Curved walls come with their arc
    /// (<see cref="DimLine.Rise"/>), for the straight walls joined to them to measure to their faces (forum topic 398).
    /// </summary>
    public static IEnumerable<DimLine> LinesOf(IModelView m, string storeyId)
    {
        foreach (var w in m.OfClass(IfcClass.Wall))
        {
            if (Spatial.StoreyOf(m, w.Id)?.Id != storeyId) continue;
            if (Walls.Frame(w, m) is not { } g) continue;
            var curve = PathCurve.Of(w);
            var bands = Walls.Section(m, w);
            var core = bands.Where(b => b.Core).ToList();
            var (c0, c1) = core.Count > 0 ? (core.Min(b => b.From), core.Max(b => b.To)) : (g.YMin, g.YMax);
            var reference = WallReference.Before(m, w);
            var (atStart, atEnd, along) = DimLines.JoinsOf(m, w.Id);
            yield return new DimLine(w.Id, w.Name, "wall", g.Start, g.End, g.YMin, g.YMax, c0, c1, reference, null, atStart, atEnd, along, curve.IsArc ? curve.Rise : 0);
        }
    }
}

/// <summary>The walls' lines for <c>view.dimLines</c> (decision 733).</summary>
sealed class WallDimLines : IDimLineProvider
{
    public IEnumerable<DimLine> Lines(IModelView model, string storeyId) => WallLines.LinesOf(model, storeyId);
}
