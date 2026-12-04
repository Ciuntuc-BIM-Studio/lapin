using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A roof as a plan looking down on it draws it (forum topic 367, decision 1100; docs/plan-roof-drawings.md, stage 1): a roof
/// wholly under the plan's cut that reaches into its range is drawn by its body seen from above (its covering's outline, eaves,
/// ridges, hips and valleys, its gutters, roof windows and dormers), whatever storey it stands on, instead of the overhead
/// symbols a roof over the cut draws. Its framing stays under the covering (the roof framing plan's, stage 2).
/// </summary>
public static class PlanRoofs
{
    /// <summary>A roof's framing member (a rafter, a purlin, a truss's chord): <c>timber:…</c> or <c>truss:…</c> parts.</summary>
    public static bool Framing(string? key) =>
        key != null && (key.StartsWith("timber:", StringComparison.Ordinal) || key.StartsWith("truss:", StringComparison.Ordinal));

    /// <summary>
    /// A plan looking down (not a reflected ceiling plan, nor a site plan) of a storey: its cut and its range's bottom (absolute
    /// heights); null for any other view.
    /// </summary>
    public static (double Cut, double Bottom)? LookingDown(IModelView m, Entity view)
    {
        if (view.Str("kind") is not ("plan" or null) || view.Str("look") == "up" || SitePlans.Of(view) != null) return null;
        if (m.Get(view.Str("storeyId") ?? "") is not { Class: IfcClass.BuildingStorey }) return null;
        var r = Views.Range(m, view);
        return (r.Cut, r.Cut - ViewRanges.Bands(r).Below);
    }

    /// <summary>
    /// Whether a plan cut at <paramref name="cut"/> whose range reaches down to <paramref name="bottom"/> (absolute heights) sees the
    /// roof from above: its body (framing aside) lies wholly under the cut and its top over the range's bottom.
    /// </summary>
    public static bool SeenFromAbove(ElementGeometry g, double cut, double bottom)
    {
        var top = double.NegativeInfinity;
        foreach (var p in g.Parts)
        {
            if (Framing(p.Key)) continue;
            foreach (var v in p.Solid.Vertices) top = Math.Max(top, v.Z);
        }
        return double.IsFinite(top) && top < cut - 1e-6 && top > bottom + 1e-9;
    }
}
