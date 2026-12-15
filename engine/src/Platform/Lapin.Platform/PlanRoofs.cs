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

    /// <summary>What lies over a roof's framing (forum topic 537): its covering, its deck, its layers; hidden all, a plan looking down sees the framing.</summary>
    public static bool Covers(string? key) =>
        key != null && (key is "covering" or "deck" || key.StartsWith("layer:", StringComparison.Ordinal));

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

/// <summary>
/// A plan's view range under its own level (forum topic 367, ravk's post 3; decision 1186): a plan whose Bottom or Depth lies on the
/// level below, or is unlimited, draws what lies in that range whatever storey it stands on, seen from above, as a section draws
/// everything its range holds. A plan whose range ends on its own floor (the default) shows its own storey alone, as before
/// (and the others as <c>Storeys shown</c> says).
/// </summary>
public static class PlanReach
{
    /// <summary>A plan looking down whose range reaches under its own level: its cut and the range's lowest height; null otherwise.</summary>
    public static (double Cut, double Lowest)? Below(IModelView m, Entity view)
    {
        if (PlanRoofs.LookingDown(m, view) is not { } d || m.Get(view.Str("storeyId") ?? "") is not { } storey) return null;
        return d.Bottom < storey.Num("elevation") - 1e-6 ? (d.Cut, d.Bottom) : null;
    }

    /// <summary>Whether an element's body reaches into the range: some of it under the cut, its top over the range's lowest height.</summary>
    public static bool Holds(ElementGeometry g, double cut, double lowest)
    {
        double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
        foreach (var p in g.Parts)
            if (p.Bounds() is { } b) { lo = Math.Min(lo, b.Min.Z); hi = Math.Max(hi, b.Max.Z); }
        return double.IsFinite(lo) && lo < cut - 1e-6 && hi > lowest + 1e-6;
    }
}
