using Lapin.Drawing;

namespace Lapin.Platform;

/// <summary>
/// The colour a solid hatch pattern fills with (forum topic 88, decisions 678 and 4304), one rule for the elevations' surfaces
/// (<see cref="SurfaceHatches"/>) and the 3D view's caps, the rule the drawings' bands follow (Lapin.Drawing's Pens, which the
/// legends' swatches are drawn by; audit 2026-11-22), <see cref="ResolvedMaterial.SolidInk"/>: a fill the view gives
/// (<c>viewFill</c>: a Visibility / Graphics category's fill colour, a filter's fill, an element's override) over a hatch colour
/// the material gives (its background's for a background hatch), but not over a hatch colour the view gives itself; else the
/// material's hatch colour; else its fill (<c>fill</c>: the material's, as the caller has it), else the ink (<c>ink</c>: the
/// category's line colour, black without one); halftone and the hatch's opacity applied. No fill from the view (the 3D caps
/// take none): the material's hatch colour over everything, as before.
/// </summary>
public static class SolidFill
{
    /// <summary>The ink without a category: what a drawing's lines and a legend's are drawn in.</summary>
    public const string Ink = "#000000";

    public static string Of(ResolvedMaterial? look, string? fill, string ink = Ink, bool background = false, string? viewFill = null) =>
        ResolvedMaterial.SolidInk(look, viewFill, fill, ink, background);
}
