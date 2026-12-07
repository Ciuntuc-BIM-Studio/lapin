using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A free solid classed as a door or a window made a real one (docs/plan-bimify.md stage 4, decision 1401; in-app idea #232): the
/// straight native wall it stands in found by its box in the wall's frame, a hole cut through the wall where it stands (as wide
/// along the wall and as high as the solid, from its underside), filled with the project's first door or window type at that size.
/// </summary>
public sealed class SolidFills : IWallFills
{
    /// <summary>At least this share of the solid's box along the wall, up it and of the thinner of the two across must lie in the wall.</summary>
    const double Within = 0.5;

    sealed record Fit(Entity Wall, double Along, double Width, double Sill, double Height, double Score);

    static Fit? Best(IModelView m, IReadOnlyList<Vec3> body)
    {
        if (body.Count == 0) return null;
        var (z0, z1) = (body.Min(p => p.Z), body.Max(p => p.Z));
        Fit? best = null;
        foreach (var wall in m.OfClass(IfcClass.Wall))
        {
            // A wall still a reference (its body stored) has no axis to place in.
            if (StoredBodies.Has(wall) || wall.Attrs["start"] == null) continue;
            var path = PathCurve.Of(wall);
            if (path.IsArc || path.Length < 1e-6) continue;
            Openings.WallFrame f;
            try { f = Openings.FrameOf(m, wall); }
            catch (Exception ex) when (ex is InvalidOperationException or ModelException) { continue; }
            double a0 = double.MaxValue, a1 = double.MinValue, c0 = double.MaxValue, c1 = double.MinValue;
            foreach (var p in body)
            {
                var d = p.Xy - f.Start;
                var a = Vec2.Dot(d, f.Dir);
                var c = Vec2.Dot(d, f.Left);
                a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); c0 = Math.Min(c0, c); c1 = Math.Max(c1, c);
            }
            var height = Walls.HeightOf(m, wall);
            var along = Math.Min(a1, path.Length) - Math.Max(a0, 0);
            var across = Math.Min(c1, f.YMax) - Math.Max(c0, f.YMin);
            var up = Math.Min(z1, f.Base + height) - Math.Max(z0, f.Base);
            if (along < Within * (a1 - a0) || up < Within * (z1 - z0) || across < Within * Math.Min(c1 - c0, f.YMax - f.YMin) || across <= 0) continue;
            var score = along * across * up;
            if (best == null || score > best.Score)
                best = new Fit(wall, Math.Round((a0 + a1) / 2, 4), Math.Round(a1 - a0, 4), Math.Round(Math.Max(0, z0 - f.Base), 4), Math.Round(z1 - Math.Max(z0, f.Base), 4), score);
        }
        return best;
    }

    public string? HostOf(IModelView m, IReadOnlyList<Vec3> body, out string? why)
    {
        why = null;
        if (Best(m, body) is { } fit) return fit.Wall.Id;
        why = "it stands in no straight native wall";
        return null;
    }

    public string? Place(IEdit edit, string id, bool door, IReadOnlyList<Vec3> body, out string? why)
    {
        why = null;
        if (Best(edit.Model, body) is not { } fit) { why = "it stands in no straight native wall"; return null; }
        try
        {
            var type = Openings.EnsureType(edit, door ? "door" : "window");
            return Openings.AddFill(edit, fit.Wall, type, fit.Along, fit.Sill, fit.Width, fit.Height, id: id).Id;
        }
        catch (CommandException ex)
        {
            why = $"it does not fit its wall ({ex.Message.TrimEnd('.')})";
            return null;
        }
    }
}
