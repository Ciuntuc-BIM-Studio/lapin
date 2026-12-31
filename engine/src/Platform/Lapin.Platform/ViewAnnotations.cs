using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What a view is drawing, for the annotations a module adds to it: the view,
/// its kind and frame (world → drawing), its scale, the standards and the
/// generated drawing (cut areas by element: what associative dimensions hold on to).
/// </summary>
public sealed record ViewContext(IModelView Model, Entity View, string Kind, ViewFrame Frame, double Scale, StyleBook Book, ViewDrawing Drawing, Func<string, ElementGeometry?>? Geometry = null)
{
    /// <summary>The modules' services (a section's line along an element is read through them); null when a caller has none.</summary>
    public IServices? Services { get; init; }

    /// <summary>The query the view is drawn in (a text on a sheet's paper reads the sheet's tokens through it); null when a caller has none.</summary>
    public IQueryContext? Query { get; init; }

    /// <summary>What the drawing shows of its materials (the one seen at a point: a material key tag's); null when a caller has none.</summary>
    public SeenSurfaces? Seen { get; init; }

    /// <summary>Whether the drawing is made to print (a sheet, its PDF): what is drawn on the screen only stays off it, what prints only goes on.</summary>
    public bool Print { get; init; }
    /// <summary>Model-space baseline of screen-level labels, in degrees. Zero for unturned output and coordinate exports.</summary>
    public double LabelAxis { get; init; }

    /// <summary>
    /// Whether something stands between the eye and <paramref name="point"/>: a face of
    /// another element, turned to the eye, nearer, with the point inside its outline.
    /// </summary>
    public bool Occluded(Vec3 point, IReadOnlySet<string> except)
    {
        if (Geometry == null) return false;
        var at = Map(point);
        var depth = Frame.Depth(point);
        var eye = Frame.Origin + Frame.Right * at.X + Frame.Up * at.Y;
        foreach (var e in Model.Entities)
        {
            if (except.Contains(e.Id) || e.Class is IfcClass.OpeningElement or IfcClass.Space || Spatial.StoreyOf(Model, e.Id) == null) continue;
            if (Geometry(e.Id) is not { } g) continue;
            foreach (var part in g.Parts)
            {
                var s = part.Solid;
                foreach (var f in s.Faces)
                {
                    var nd = Vec3.Dot(f.Normal, Frame.Dir);
                    if (nd > -1e-6 || f.Outer.Length < 3) continue;
                    var p0 = s.Vertices[f.Outer[0]];
                    var t = Vec3.Dot(f.Normal, p0 - eye) / nd;
                    if (t > depth - 1e-3) continue;
                    var rings = new Vec2[1 + f.Holes.Length][];
                    rings[0] = f.Outer.Select(i => Map(s.Vertices[i])).ToArray();
                    for (var h = 0; h < f.Holes.Length; h++) rings[h + 1] = f.Holes[h].Select(i => Map(s.Vertices[i])).ToArray();
                    if (Polygon2.Inside(rings, at)) return true;
                }
            }
        }
        return false;
    }

    /// <summary>Metres of the drawing per paper millimetre.</summary>
    public double Mm => Scale / 1000;
    public Vec2 Map(Vec3 p) => Frame.Map(p);
    public Vec2 Map(Vec2 p, double z = 0) => Frame.Map(new Vec3(p.X, p.Y, z));
}

/// <summary>
/// One annotation drawn on a view: its owner (the entity a click selects, or
/// null), its lines (layer, paper width and dashes, colour) and texts, and what
/// a click hits (segments in the view's coordinates).
/// </summary>
public sealed class ViewMark(string? owner)
{
    public string? Owner { get; } = owner;
    /// <summary>Drawn under the model's own pens, not over them: a room's colour fill and hatch, which walls and furniture stand on.</summary>
    public bool Under { get; init; }
    /// <summary>
    /// For a mark drawn under the model on a surface (a hardscape's paving hatch, a path's, a grading's): the surface's highest
    /// level (m). A plan hides the mark where it sees the model standing over that level within its range (forum topic 421,
    /// decision 1771: <see cref="PlanMasks.Over"/>); null: never hidden so.
    /// </summary>
    public double? Top { get; init; }
    /// <summary>
    /// Its fill masks what is drawn under it (a text's background, GitHub issue 95): drawn after the other annotations not
    /// given a place in the draw order, its fill over their lines, not with the other fills under them.
    /// </summary>
    public bool Masks { get; init; }
    /// <summary>An element's pick lines from the drawing (never drawn): a plan picks the element by its own plan lines first, these only for what has none.</summary>
    public bool Pick { get; init; }
    public List<(Vec2 A, Vec2 B, string Layer, double Width, string Color, double[]? Dash)> Lines { get; } = [];
    public List<(PenText Text, string Color)> Texts { get; } = [];
    public List<Vec2> Snaps { get; } = [];
    /// <summary>Lines a click and a selection box take but nothing draws (a hatch's outline: a solid hatch has no lines of its own).</summary>
    public List<(Vec2 A, Vec2 B)> Edges { get; } = [];
    /// <summary>The area a click inside takes (even-odd loops), and whether it is opaque: a solid hatch is, a pattern's lines leave the model under it showing.</summary>
    public (IReadOnlyList<IReadOnlyList<Vec2>> Loops, bool Solid)? Hit { get; set; }
    /// <summary>
    /// The layer its fills go on, a pen of their own: a wipeout's (<c>WIPEOUT</c>, in-app report #310), which the screen fills with its
    /// own background; null: the fill layer of the marks drawn with it (DRAFT-FILL, ROOM-FILL).
    /// </summary>
    public string? FillLayer { get; set; }
    /// <summary>Filled areas (even-odd loops) and their colour, under the lines.</summary>
    public List<(IReadOnlyList<IReadOnlyList<Vec2>> Loops, string Color)> Fills { get; } = [];
    /// <summary>Pictures under everything (an orthophoto), by their corners in the view's coordinates; not counted in the view's extent.</summary>
    public List<PenImage> Images { get; } = [];
    /// <summary>The exact shapes a click or a snap uses (drafted lines, arcs, circles), as their JSON.</summary>
    public List<System.Text.Json.Nodes.JsonObject> Shapes { get; } = [];
    /// <summary>The exact curves the mark's lines were laid along (a drafted circle, arc or ellipse), for DXF (<see cref="PenCurve"/>).</summary>
    public List<PenCurve> Curves { get; } = [];
    /// <summary>The drafted polylines the mark's lines were laid along, with their arc sides, for DXF's LWPOLYLINE (<see cref="PenPath"/>).</summary>
    public List<PenPath> Paths { get; } = [];
    /// <summary>The hatches the mark's strokes or fills were laid as (a drafted hatch, a filled shape), for DXF's HATCH (<see cref="PenHatch"/>).</summary>
    public List<PenHatch> Hatches { get; } = [];
    /// <summary>The linear dimensions the mark draws (decision 1522), for DXF's DIMENSION; each goes with every pen its lines go to.</summary>
    public List<PenDimension> Dimensions { get; } = [];
    /// <summary>What the mark tells the interface of itself (a dimension string: its points as drawn now, for its grips).</summary>
    public System.Text.Json.Nodes.JsonObject? Data { get; set; }
    /// <summary>
    /// A label levelled in a plan that adjusts its annotations (forum topic 641): its box, whether it was placed by hand, and how
    /// it is drawn again moved, for <see cref="LabelNudges.Resolve"/>; null: not one (nothing nudges it, and it nudges nothing).
    /// </summary>
    public LabelSpot? Label { get; set; }

    public ViewMark Line(Vec2 a, Vec2 b, string layer, double width, string color = "#000000", double[]? dash = null)
    {
        Lines.Add((a, b, layer, width, color, dash is { Length: > 0 } ? dash : null));
        return this;
    }

    public ViewMark Polyline(IReadOnlyList<Vec2> pts, bool closed, string layer, double width, string color = "#000000", double[]? dash = null)
    {
        for (var i = 0; i + 1 < pts.Count + (closed ? 1 : 0); i++) Line(pts[i], pts[(i + 1) % pts.Count], layer, width, color, dash);
        return this;
    }

    /// <summary>
    /// A line drawn with a complex line type (forum topic 372, decision 1110): laid by <see cref="LinePatterns.Lay"/> into solid
    /// strokes, fills and texts in the line's colour, <paramref name="k"/> drawing units a paper millimetre, <paramref name="scale"/>
    /// the view's (for a type sized on the model).
    /// </summary>
    public ViewMark Patterned(IReadOnlyList<Vec2> pts, LineTypeDef def, double k, string layer, double width, string color = "#000000", string font = "sans", double scale = 0)
    {
        var laid = LinePatterns.Lay(pts, def, k, font, scale);
        foreach (var s in laid.Strokes) Polyline(s, false, layer, width, color);
        if (laid.Fills.Count > 0) Fills.Add((laid.Fills, color));
        foreach (var t in laid.Texts) Text(t, color);
        return this;
    }

    public ViewMark Text(PenText t, string color = "#000000") { Texts.Add((t, color)); return this; }

    /// <summary>A circle as a polygon of <paramref name="n"/> sides (0: as <see cref="Chords"/> makes it).</summary>
    public static Vec2[] Circle(Vec2 c, double r, int n = 0) => n <= 0
        ? [.. Chords.Ring(c, r)]
        : Enumerable.Range(0, n).Select(k => c + new Vec2(Math.Cos(2 * Math.PI * k / n), Math.Sin(2 * Math.PI * k / n)) * r).ToArray();
}

/// <summary>A module's annotations on views: grids, dimensions, texts…</summary>
public interface IViewAnnotations
{
    IEnumerable<ViewMark> Marks(ViewContext c);
}

/// <summary>
/// A module's annotations placed on a saved 3D view's drawing (decision 1197: tags, a material tag reading the face its leader
/// points at), in the drawing's coordinates; the views' own marks (grids, levels, markers) are never drawn there.
/// </summary>
public interface IView3dAnnotations
{
    IEnumerable<ViewMark> Marks3d(ViewContext c);
}

/// <summary>
/// The fill an element's cut takes in a plan, a section or an elevation when
/// neither its material nor the view's graphics give one: a colour, or null
/// to leave it to another module (a Studio solid is filled with the paper's
/// white, so a sketch made a solid reads as matter, not as a thicker line).
/// </summary>
public interface ICutFill
{
    string? FillOf(IModelView model, Entity element);
}

/// <summary>How a module shows an element in a view: hidden, or drawn in another colour; null: as it is (phases).</summary>
public interface IViewElementFilter
{
    (bool Hide, string? Color)? For(IModelView model, Entity view, Entity element);
    /// <summary>The same, asked with the whole query (a filter that needs the services: the schedule's state at a date).</summary>
    (bool Hide, string? Color)? For(IQueryContext q, Entity view, Entity element) => For(q.Model, view, element);
    /// <summary>What hides an element when this filter does, for "Why is it like this?" in Properties: <c>phase</c>, <c>design-option</c>, <c>link</c>, <c>date</c>, or <c>module</c>.</summary>
    string Why => "module";
}

/// <summary>
/// Whether a view leaves out one part of an element it shows (a layered wall's plaster not yet laid on the date a view
/// shows: the 4D simulation's state at a date); <paramref name="partKey"/> is the part's key (<c>layer:&lt;n&gt;</c>).
/// </summary>
public interface IViewPartFilter
{
    bool Hides(IQueryContext q, Entity view, Entity element, string? partKey);
}

/// <summary>
/// Elements that follow another's phases: generated from it and living with
/// it (a turnout's routes, a crossover's turnouts and connection, a
/// crossing's slips). Assigning a phase to the owner assigns it to them too;
/// the module that generates them keeps the phases on them when it re-makes
/// them. Offered as a service; the phases work without any.
/// </summary>
public interface IPhaseFollowers
{
    IEnumerable<string> FollowersOf(IModelView model, Entity element);
}
