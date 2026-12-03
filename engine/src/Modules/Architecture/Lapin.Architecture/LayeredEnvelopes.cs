using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Walls' and floors' cutting envelopes layer by layer (decision 1036, the cut order "by layers"): a wall's skins each a band across
/// it over its whole height, a floor's layers each a slice of its contour through its thickness, each with its material. A tapered or
/// leaning wall, and a floor shaped to a slope, give none: their whole envelope stands.
/// </summary>
public sealed class LayeredEnvelopes : ILayeredEnvelopes
{
    public IReadOnlyList<(Solid Solid, string? Material)>? Layers(Entity element, IModelView model) => element.Class switch
    {
        IfcClass.Wall => Wall(element, model),
        IfcClass.Slab => Slab(element, model),
        _ => null,
    };

    static IReadOnlyList<(Solid, string?)>? Wall(Entity wall, IModelView m)
    {
        var (start, end) = (Walls.Start(wall), Walls.End(wall));
        if ((end - start).Length < 1e-3 || WallTaper.Of(m, wall) != null || WallLean.Of(m, wall) != null) return null;
        var bands = Walls.Section(m, wall);
        if (bands.Count == 0) return null;
        var left = (end - start).Normalized().Perp;
        var z = Spatial.Base(m, wall);
        var height = Walls.HeightOf(m, wall);
        var c = PathCurve.Of(wall);
        var o = new List<(Solid, string?)>();
        foreach (var b in bands)
        {
            if (b.To - b.From < 1e-6) continue;
            IReadOnlyList<Vec2> fp = c.IsArc ? c.Band(_ => 0, _ => c.Length, b.From, b.To) : [start + left * b.From, end + left * b.From, end + left * b.To, start + left * b.To];
            if (Prism.ExtrudeFootprint(fp, z, height, "wall") is { } s) o.Add((s, b.Material));
        }
        return o.Count > 0 ? o : null;
    }

    static IReadOnlyList<(Solid, string?)>? Slab(Entity slab, IModelView m)
    {
        if (FloorSlopes.Has(slab)) return null;
        var contour = Slabs.Contour(slab);
        if (contour.Count < 3) return null;
        var top = Slabs.Top(m, slab);
        var o = new List<(Solid, string?)>();
        foreach (var (from, to, material, _, _) in Slabs.Section(m, slab))
        {
            if (to - from < 1e-6) continue;
            if (Prism.ExtrudeFootprint(contour, OutlineHoles.Built(slab), top + from, to - from, "slab") is { } s) o.Add((s, material));
        }
        return o.Count > 0 ? o : null;
    }
}
