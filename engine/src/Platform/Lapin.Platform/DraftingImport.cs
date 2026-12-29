using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A 2D curve another program drew, as Lapin's drafting draws it (decision 882, A4: Archicad's 2D): a <c>line</c> (two points),
/// a <c>polyline</c> (its points, closed or not), a <c>circle</c> (centre, radius), an <c>arc</c> (centre, radius, start and end
/// angles in radians, anticlockwise) or an <c>ellipse</c> (centre, the major axis's angle, its half length as the radius, the minor's
/// ratio to it, and start and end angles for an elliptic arc; 0 and 2π for a whole one). A polyline's <c>Bulges</c>, one a vertex,
/// bend its sides into arcs as DXF's LWPOLYLINE does (null: all straight).
/// </summary>
public sealed record DraftCurve(string Kind, IReadOnlyList<Vec2> Points, bool Closed = false, Vec2 Centre = default, double Radius = 0, double Start = 0, double End = 0,
    double Ratio = 1, double Angle = 0, IReadOnlyList<double>? Bulges = null)
{
    public static DraftCurve Line(Vec2 a, Vec2 b) => new("line", [a, b]);
    public static DraftCurve Polyline(IReadOnlyList<Vec2> pts, bool closed) => new("polyline", pts, closed);
    public static DraftCurve Circle(Vec2 c, double r) => new("circle", [], Centre: c, Radius: r);
    public static DraftCurve Arc(Vec2 c, double r, double start, double end) => new("arc", [], Centre: c, Radius: r, Start: start, End: end);
}

/// <summary>A drafted shape's own look: its colour (#rrggbb), its pen on paper (mm) and its line type (Lapin's: continuous, dashed, dotted, dashdot); null: its layer's.</summary>
public sealed record DraftStyle(string? Color = null, double? Weight = null, string? LineType = null);

/// <summary>
/// Offered by the drafting module: another program's 2D drawing written as Lapin's own drafting on a view (a plan's lines,
/// hatches, texts and dimensions), each entity with the id it is given and the attributes the caller adds (where it came
/// from). Used by the Archicad connector (decision 882, A4); a product without drafting has none, and the 2D stays out.
/// </summary>
public interface IDraftingImport
{
    /// <summary>A drafting layer of this name (made with this look when the project has none; one it has stays as it is): its name.</summary>
    string Layer(IEdit edit, string name, string? color = null, double? weight = null, string? lineType = null);

    /// <summary>A line, polyline, circle, arc or ellipse on the view.</summary>
    Entity? Curve(IEdit edit, string id, string viewId, DraftCurve curve, string layer, DraftStyle style, JsonObject? extra = null);

    /// <summary>A hatch over loops (the first the outline, the rest holes by parity), of a pattern of the project's (<see cref="Pattern"/>).</summary>
    Entity? Hatch(IEdit edit, string id, string viewId, IReadOnlyList<IReadOnlyList<Vec2>> loops, string pattern, double angleDeg, string layer, DraftStyle style, JsonObject? extra = null);

    /// <summary>A text: its anchor, its content, its height on paper (mm), its angle (degrees) and its alignment (left, center, right).</summary>
    Entity? Text(IEdit edit, string id, string viewId, Vec2 at, string text, double heightMm, double angleDeg, string align, string layer, DraftStyle style, JsonObject? extra = null);

    /// <summary>A linear dimension through its points, its line through <paramref name="at"/>, along <paramref name="dir"/> (null: aligned to its points).</summary>
    Entity? Dimension(IEdit edit, string id, string viewId, IReadOnlyList<Vec2> points, Vec2 at, Vec2? dir, string layer, DraftStyle style, JsonObject? extra = null);

    /// <summary>The project's hatch pattern nearest to a fill's name (its own of that name, else one its words name: brick, concrete, insulation…; else 45° lines).</summary>
    string Pattern(IModelView m, string fillName);

    /// <summary>
    /// Drafting taken between a view of the model's scale and a sheet's paper (a paste onto paper, or from it): its points scaled by
    /// <paramref name="factor"/> about <paramref name="centre"/>, what is sized on paper kept (texts' heights, dimensions' texts, paper
    /// symbols, hatches laid on paper, pens), what is sized in the view's metres scaled with it, so it prints the size it printed.
    /// </summary>
    void Rescale(ICommandContext ctx, IReadOnlyList<string> ids, Vec2 centre, double factor);
}
