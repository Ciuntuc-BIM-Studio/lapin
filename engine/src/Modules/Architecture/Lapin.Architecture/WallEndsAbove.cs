using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A joined end that stands free above the walls joined there (forum topic 426, decision 1830): a high wall meeting a lower one
/// at a corner, a T or a butt join is the join's up to the lower wall's top, and free above it. When the end has a shape of its
/// own (<see cref="WallEndShapes"/>: wrapped, returned, chamfered…), the wall is built in two heights: under the highest top of
/// the walls joined at that end, as the join says; above it, every layer squared at the farthest its layers reach there (the
/// outer corner) and the end shaped as at a free end, so a wrapped finish caps the parapet's end above a lower wall too.
/// A straight end keeps the join's ends all the way up, as before; so does an end whose joined walls are as high as it is.
/// </summary>
public static class WallEndsAbove
{
    /// <summary>How much lower (metres) a joined wall's top must be for the end above it to count as free.</summary>
    public const double Margin = 0.01;

    /// <summary>
    /// For each end (0 start, 1 end), the height over the wall's base above which that joined end is free, or null: a free end,
    /// a straight one, one whose joined walls reach as high as <paramref name="height"/>, or one this wall cannot shape.
    /// </summary>
    public static double?[] Of(IModelView m, Entity wall, double height, bool[] joined)
    {
        var o = new double?[2];
        if (wall.Attrs[Walls.LayerEndsKey] != null || PathCurve.Of(wall).IsArc) return o;
        var z = Spatial.Base(m, wall);
        for (var end = 0; end < 2; end++)
        {
            if (!joined[end] || WallEndShapes.Of(m, wall, end).Kind == WallEndShapes.Straight) continue;
            var mine = end == 0 ? "ATSTART" : "ATEND";
            var tops = new List<double>();
            foreach (var r in Joins.Of(m, wall.Id))
            {
                if ((string?)r.Attrs?[r.Relating == wall.Id ? "relatingConnection" : "relatedConnection"] != mine) continue;
                if (m.Get(Joins.Other(r, wall.Id)) is not { Class: IfcClass.Wall } other) { tops.Clear(); tops.Add(double.MaxValue); break; }
                tops.Add(Spatial.Base(m, other) + Walls.HeightOf(m, other) - z);
            }
            if (tops.Count == 0) continue;
            var top = Math.Max(0, tops.Max());
            if (top < height - Margin) o[end] = top;
        }
        return o;
    }
}
