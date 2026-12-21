using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// A roof's ridge height (in-app report #368, decision 4234): the highest point of its covering's top over its storey's level,
/// derived on every ask from the shape, never stored. Set, it is an input in place of the pitch: the roof's pitch (its eaves', the
/// edges with no pitch of their own) worked out so the ridge stands that high. A vault's crown is its rise (<c>rise</c>), a flat
/// roof has no ridge.
/// </summary>
public static class RoofRidge
{
    /// <summary>The ridge's height over the roof's storey's level (m); null for a flat roof, a vault or a shape that does not solve.</summary>
    public static double? Height(Entity roof, IModelView m)
    {
        if (Roof.Resolve(roof, m) is not { Flat: false, Barrel: false } r || Roof.Solve(r).Shape is not { Planes.Count: > 0 } shape) return null;
        var top = shape.Planes.Max(p => p.Points.Max(q => q.Z) + r.Thickness / Math.Cos(p.Pitch * Math.PI / 180));
        return top - (Spatial.StoreyOf(m, roof.Id)?.Num("elevation") ?? 0);
    }

    /// <summary>The pitch (degrees, the roof's own) that puts the ridge <paramref name="height"/> over the storey's level; refused when none does.</summary>
    public static double PitchFor(Entity roof, IModelView m, double height)
    {
        if (Roof.Resolve(roof, m) is not { Flat: false, Barrel: false }) throw new CommandException("Only a sloped roof has a ridge height (a vault's crown is its rise).");
        double? At(double pitch)
        {
            var attrs = roof.CloneAttrs();
            attrs["pitch"] = pitch;
            return Height(roof.With(attrs: attrs), m);
        }
        const double lo = 1, hi = 85;
        if (At(lo) is not { } low || At(hi) is not { } high) throw new CommandException("The roof's shape does not solve.");
        if (high - low < 0.001)
            throw new CommandException("Every eave has a pitch of its own (the edge table): its ridge height follows them; clear them to set it here.");
        if (height < low - 0.0005 || height > high + 0.0005)
            throw new CommandException($"A ridge {height:0.###} m high is out of reach: between {low:0.###} m (1°) and {high:0.###} m (85°) for this roof.");
        var (a, b) = (lo, hi);
        for (var i = 0; i < 60 && b - a > 1e-7; i++)
        {
            var mid = (a + b) / 2;
            if ((At(mid) ?? height) < height) a = mid; else b = mid;
        }
        return Math.Round((a + b) / 2, 5);
    }

    /// <summary>Tells the interface each sloped roof's ridge height (<c>ridgeHeight</c>), so its Properties show it and take a new one.</summary>
    public sealed class Props : INodeProps
    {
        public void Add(Entity e, IModelView m, JsonObject props)
        {
            if (e.Class != IfcClass.Roof || e.Attrs["imported"] != null || e.Str("shape") is "flat" or "barrel") return;
            if (Height(e, m) is { } h) props["ridgeHeight"] = Math.Round(h, 6);
        }
    }
}
