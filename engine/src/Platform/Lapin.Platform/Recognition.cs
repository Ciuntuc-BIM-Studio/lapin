using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A prism found in a foreign IFC element's body: a planar base polygon with
/// its holes (world coordinates, metres) swept by a vector. An extrusion gives
/// one directly; a B-rep box gives up to three (one per pair of opposite faces).
/// <see cref="Clipped"/>: the body was the first operand of a boolean cut
/// (a wall under a roof), so the prism is the uncut shape.
/// </summary>
public sealed record ShapePrism(IReadOnlyList<Vec3> Outer, IReadOnlyList<IReadOnlyList<Vec3>> Holes, Vec3 Sweep, bool Clipped, string Source)
{
    public double Height => Sweep.Length;
    public bool Vertical => Math.Abs(Sweep.X) < 1e-6 * Math.Max(1, Height) && Math.Abs(Sweep.Y) < 1e-6 * Math.Max(1, Height);
    public bool Horizontal => Math.Abs(Sweep.Z) < 1e-6 * Math.Max(1, Height);
    public double BaseZ => Outer.Count == 0 ? 0 : Outer.Min(p => p.Z);
    public double TopZ => Math.Max(BaseZ, BaseZ + Sweep.Z);
}

/// <summary>
/// What fills a foreign opening: a door or a window, with what the file says of it: its
/// OperationType or PartitioningType (its own, else its type's) with the user-defined text,
/// its panels, and the way they open (its placement's +Y, in plan; IFC's left and right are
/// seen looking that way).
/// </summary>
public sealed record ForeignFill(string GlobalId, string IfcClass, string? Name, double? Width, double? Height, string? Operation, string? TypeName, string? TypeGlobalId, JsonObject Properties,
    string? UserDefined = null, IReadOnlyList<IfcJoineryPanel>? Panels = null, Vec2? OpensTowards = null,
    // Its material per part (report #76): its IfcMaterialConstituentSet's constituents (or its type's), each its name and its material's.
    IReadOnlyList<(string Name, string Material)>? Constituents = null,
    // Its frame, sash or leaf and glass as read from its body (docs/plan-bim-bridge.md AC1, decision 970): the configurator's
    // sizes and places from it, and the fidelity gate's roles for its parts; null: not read (Lapin's default of the kind).
    JoineryFit? Fit = null);

/// <summary>
/// A foreign element given as a mesh to be placed (docs/plan-bim-bridge.md AC2, decision 975): its pieces (one per surface or material,
/// <see cref="ForeignMeshPiece.Slot"/> its name) in its own frame (x across its width, y its depth, z up; centred on 0 in plan,
/// its lowest point at 0), placed at <see cref="At"/> (world, plan), <see cref="Z"/> (its bottom, world), turned <see cref="Rotation"/>
/// degrees about it. Elements with the same <see cref="Key"/> are the same shape (an object's library part with the same parameters):
/// one model serves them. <see cref="ExportAs"/>: the IFC class the source gives it, <see cref="Source"/>: its library part's name.
/// </summary>
public sealed record ForeignMesh(IReadOnlyList<ForeignMeshPiece> Pieces, Vec2 At, double Z, double Rotation, string Key, string? ExportAs, string? Source)
{
    /// <summary>
    /// The class a foreign element is offered under when it is a free-form solid (an Archicad morph, decision 985) for the module
    /// that makes solids of meshes (Studio); its own IFC class is <see cref="ExportAs"/>.
    /// </summary>
    public const string SolidClass = "LapinForeignSolid";

    /// <summary>The attribute marking what a recogniser drew for a native element (a solid's profile and holes, decision 986; a revolution's view, decision 987): its id.</summary>
    public const string SketchOfKey = "sketchOf";

    /// <summary>What was drawn for <paramref name="ownerId"/> (<see cref="SketchOfKey"/>), removed with it when an import takes it back.</summary>
    public static void RemoveSketches(IEdit edit, string ownerId)
    {
        foreach (var e in edit.Model.OfClass(IfcClass.Annotation).Concat(edit.Model.OfClass(Views.Class)).Where(x => x.Str(SketchOfKey) == ownerId).ToList()) edit.Remove(e.Id);
    }
}

public sealed record ForeignMeshPiece(string Slot, IReadOnlyList<Vec3> Vertices, IReadOnlyList<(int A, int B, int C)> Triangles);

/// <summary>
/// An opening that voids a foreign element: its body as prisms, and its fill when it has one.
/// <see cref="Partial"/>: the prisms are not all of its body (an item of it gives none).
/// </summary>
/// <remarks><paramref name="Floor"/>: where the host's body takes the hole down to under its fill, when lower than the fill (a door on a
/// finished floor in a wall standing in the slab: Archicad's, decision 955); the hole goes down to it and the fill stays where it is.</remarks>
public sealed record ForeignOpening(string GlobalId, string? Name, IReadOnlyList<ShapePrism> Prisms, ForeignFill? Fill, bool Partial = false, double? Floor = null);

/// <summary>
/// A foreign IFC element offered to the modules, with everything the file
/// says about it that a module may need to rebuild it natively: its class,
/// its body as prisms, its openings and their fills, its type's name, its
/// material or layers, its storey and its property sets (as text).
/// </summary>
public sealed record ForeignElement(
    string GlobalId, string IfcClass, string? PredefinedType, string? Name, string? ObjectType, string StoreyId,
    IReadOnlyList<ShapePrism> Prisms, string? ShapeNote,
    IReadOnlyList<ForeignOpening> Openings,
    string? TypeName, string? TypeGlobalId,
    IReadOnlyList<(string Material, double Thickness, bool Core)>? Layers, string? Material,
    JsonObject Properties,
    /// <summary>The 'Axis' representation (a wall's reference line), world points, when the file has one.</summary>
    IReadOnlyList<Vec3>? Axis = null,
    /// <summary>The body's bounding box, from its triangles, when it has a body at all.</summary>
    (Vec3 Min, Vec3 Max)? Box = null,
    /// <summary>The file's layer set usage: whether it runs the negative way and its offset from the reference line.</summary>
    (bool Negative, double Offset)? Usage = null,
    /// <summary>Parts aggregated under the element (a wall's layers as IfcBuildingElementParts), each with its body and material.</summary>
    IReadOnlyList<ForeignPart>? Parts = null,
    /// <summary>The body's extents in the frame of the 'Axis' (along it from its start, across it to the left, up), from its triangles, when it has both.</summary>
    AxisExtents? Extents = null,
    /// <summary>A space's LongName (its name; its Name is its number).</summary>
    string? LongName = null,
    /// <summary>
    /// A space's outline in plan from its triangles, when its body is no prism; a wall's, when a boolean cuts its prism (its
    /// ends trimmed or mitred): the outline first, then its holes.
    /// </summary>
    IReadOnlyList<IReadOnlyList<Vec2>>? Footprint = null,
    /// <summary>The file also voids it with what <see cref="Openings"/> does not hold (an IfcVoidingFeature, an IfcOpeningStandardCase).</summary>
    bool OtherVoids = false,
    /// <summary>
    /// The element as its program describes it, when that says more than its body (Archicad's parameters, decision 882 A4): a
    /// roof's pivot polygon and planes (<c>{kind: "roof", contour, edges: [{kind, pitch, overhang, cut}], level, layers}</c>), a
    /// curved wall's rise (<c>{rise}</c>), a curtain wall's grid. A recogniser that reads it builds from it; the gate still measures.
    /// </summary>
    JsonObject? Intent = null,
    /// <summary>
    /// The element as a mesh to be placed (decision 975, an Archicad object): its pieces in its own frame, centred in plan on <see
    /// cref="ForeignMesh.At"/>, standing from 0 up, turned by its rotation; elements of one shape share its key.
    /// </summary>
    ForeignMesh? Mesh = null,
    /// <summary>
    /// A wall's top along its length where it steps (decision 1146, read from its triangles): world points along its body's axis,
    /// each the top's height there, a step two points at one place; a native wall keeps it as its own top (<c>topProfile</c>).
    /// Null where its top is one height.
    /// </summary>
    IReadOnlyList<Vec3>? Top = null,
    /// <summary>
    /// A wall whose body tapers from its base to its top (decision 1151, read from its triangles): one long face upright, the other
    /// leaning across it at one slope; its prisms are its base footprint swept up. Null for a wall of one thickness.
    /// </summary>
    ForeignTaper? Taper = null);

/// <summary>
/// A wall's taper as its body has it (decision 1151): its thickness at its top (horizontal, across its axis, metres) and the way out
/// of its leaning face in plan (a unit vector across the axis); the other long face stands upright. Its base's thickness is its footprint's.
/// A native wall keeps it as its own thickness at the top (<c>thicknessTop</c>, plan-wall-lean-taper L2), the upright face its plumb one.
/// </summary>
public sealed record ForeignTaper(double Top, Vec2 Leaning);

/// <summary>
/// The intent a file carries for an element its program describes better than its body (decision 1028, Revit import B5): a property
/// set <see cref="SetName"/> whose property <see cref="Property"/> holds <see cref="ForeignElement.Intent"/> as JSON text, written by
/// the program's translator (an extension that makes the IFC, as Revit import does) in the shapes the recognisers read. The IFC
/// import hands it to the recognisers as Archicad's intent is handed; the fidelity gate still measures what they make.
/// </summary>
public static class ForeignIntents
{
    public const string SetName = "Lapin_SourceIntent", Property = "Intent";
}

/// <summary>A part aggregated under a foreign element: its body as prisms, its material, its extents and its profile (<see cref="PartProfile"/>) in the whole's axis frame.</summary>
public sealed record ForeignPart(string GlobalId, string? Name, IReadOnlyList<ShapePrism> Prisms, string? Material, AxisExtents? Extents = null, PartProfile? Profile = null);

/// <summary>
/// A connection the file makes between two path elements (IfcRelConnectsPathElements): the relating element and where
/// it is taken (its start, its end, along its path), the related one and where (by their GlobalIds).
/// </summary>
public sealed record ForeignConnection(string Relating, Connection RelatingAt, string Related, Connection RelatedAt);

/// <summary>A body's extents in a wall's axis frame: along the axis from its start, across it (left positive), and up.</summary>
public readonly record struct AxisExtents(double Along0, double Along1, double Across0, double Across1, double Z0, double Z1);

/// <summary>
/// What one import's recognition shares between the recognisers: the services,
/// a cache for the types a recogniser makes (keyed as it likes), the ids of
/// what was made (for joins at the end), and the reasons elements were left
/// as references.
/// </summary>
public sealed class RecognitionContext(IServices services)
{
    public IServices Services { get; } = services;
    public Dictionary<string, string> TypeIds { get; } = [];
    public List<string> Made { get; } = [];
    /// <summary>The types this import made (not found in the project): a recogniser may take back one it leaves unused.</summary>
    public HashSet<string> CreatedTypes { get; } = [];
    public List<string> Notes { get; } = [];
    /// <summary>The plan outline the file gives an element made (by its id), for the joins that keep it (<see cref="FoundJoins"/>).</summary>
    public Dictionary<string, IReadOnlyList<Vec2>> Footprints { get; } = [];
    /// <summary>The file's connections between path elements (<see cref="ForeignConnection"/>), for the joins of what is made.</summary>
    public List<ForeignConnection> Connections { get; } = [];
    /// <summary>Why an element stays a reference, counted by reason.</summary>
    public Dictionary<string, int> Skipped { get; } = [];

    public void Skip(string reason)
    {
        Skipped[reason] = Skipped.GetValueOrDefault(reason) + 1;
        if (Current is { } id) SkippedWhy.TryAdd(id, reason);
    }

    /// <summary>The element being recognised (its GlobalId), while a recogniser works on it: what it skips is said of it.</summary>
    public string? Current { get; set; }

    /// <summary>
    /// The first reason given while each element was recognised, by its GlobalId: why one left a reference stays so (a recogniser's
    /// refusal, the exception it threw), or what of it was left out (an opening that does not fit) when it was made.
    /// </summary>
    public Dictionary<string, string> SkippedWhy { get; } = [];

    /// <summary>Whether the fidelity gate enforces: what differs from the file comes back as its reference.</summary>
    public bool GateEnforced { get; init; }

    /// <summary>The elements a recogniser keeps references (their GlobalIds), not to be tried again from their triangles.</summary>
    public HashSet<string> Kept { get; } = [];

    /// <summary>
    /// Whether a column or beam whose section is none of the parametric ones (a steel profile, a shaped concrete section) is
    /// made with its body's own section as an outline (or its type's catalogue profile when that is the body's), the fidelity gate
    /// judging it; and a beam keeps the length its body has, through the columns on its axis (it does not stop at their faces).
    /// Off for an IFC file's own representations (its profiles are read as profiles); on for recognition from triangles (a Speckle
    /// receive, and an IFC body no profile is read from: a faceted B-rep, a triangulated set, a shaped profile; decision 826).
    /// </summary>
    public bool OutlineSections { get; init; }

    /// <summary>
    /// Whether the joins found between the walls made (<see cref="FoundJoins"/>) end every layer where the join cuts the whole
    /// body (<see cref="Joins.AsBodiesKey"/>): no finish turns the corner, no wall's core runs into the other's finishes. On for
    /// an Archicad receive (decision 955), whose bodies are each wall's own whole section, cut square where it meets another
    /// (measured on Casa Verde, 30.11.2026); off for IFC, whose joins are settled by the gate (<see cref="FidelityOptions.Joins"/>).
    /// </summary>
    public bool JoinsAsBodies { get; init; }
}

/// <summary>
/// A reference's body offered whole, for what no prism reads (an open-web joist: its chords, its webs drawn as lines): its
/// triangles' solids (world metres, as the reference draws them), the lines its program draws with it (<see cref="BodyLines"/>),
/// its class, names (its own, its file type's, its object type) and properties as the file gave them, and the storey it stands on.
/// </summary>
public sealed record ForeignBody(string GlobalId, string IfcClass, string? Name, string? TypeName, string? ObjectType, string StoreyId,
    IReadOnlyList<Solid> Solids, IReadOnlyList<(Vec3 A, Vec3 B)> Lines, JsonObject Properties);

/// <summary>
/// Offered by a module that makes elements no prism is read as (decision 827: the steel module's open-web joists), from a
/// reference's body whole (<see cref="ForeignBody"/>). Recognition from triangles asks it before reading prisms, only for a body it
/// <see cref="Takes(ForeignBody)"/> (by its class and names); what it makes is measured by the fidelity gate as any other.
/// </summary>
public interface IBodyRecognizer
{
    /// <summary>Whether it may make anything of a reference of this class (what none takes is not read at all).</summary>
    bool Takes(string ifcClass);

    /// <summary>Whether this body is one it makes (its names say so: a family "K-Series Bar Joist", a type "16K2").</summary>
    bool Takes(ForeignBody body);

    /// <summary>The native element made (its id, the reference's GlobalId), or null with a reason in <see cref="RecognitionContext.Skip"/>.</summary>
    string? Recognize(IEdit edit, ForeignBody body, RecognitionContext ctx);
}

/// <summary>
/// The lines a reference's program draws with its body (Revit's bar joists draw their webs as model lines beside their chords),
/// kept on the reference as segments [x1, y1, z1, x2, y2, z2] (world metres) under <see cref="Key"/>: not drawn, read by an
/// <see cref="IBodyRecognizer"/>.
/// </summary>
public static class BodyLines
{
    public const string Key = "bodyLines";

    public static JsonArray Write(IEnumerable<(Vec3 A, Vec3 B)> segments) =>
        new([.. segments.Select(s => (JsonNode)new JsonArray(R(s.A.X), R(s.A.Y), R(s.A.Z), R(s.B.X), R(s.B.Y), R(s.B.Z)))]);

    public static List<(Vec3 A, Vec3 B)> Read(Entity e)
    {
        var o = new List<(Vec3, Vec3)>();
        if (e.Attrs[Key] is not JsonArray arr) return o;
        foreach (var n in arr)
            if (n is JsonArray { Count: 6 } s && s.Select(Json.Number).ToArray() is var v && v.All(x => x != null))
                o.Add((new Vec3(v[0]!.Value, v[1]!.Value, v[2]!.Value), new Vec3(v[3]!.Value, v[4]!.Value, v[5]!.Value)));
        return o;
    }

    static double R(double v) => Math.Round(v, 6);
}

/// <summary>
/// Offered by a module that can rebuild foreign IFC elements as its own
/// (docs/spec-ifc.md, Recunoașterea). The importer asks the recognisers in
/// turn; the first that returns an id has made the element.
/// </summary>
public interface IIfcRecognizer
{
    /// <summary>The native element made for <paramref name="element"/> (its id, the file's GlobalId when it can be kept), or null with a reason in <see cref="RecognitionContext.Skip"/>.</summary>
    string? Recognize(IEdit edit, ForeignElement element, RecognitionContext ctx);

    /// <summary>Whether it may make anything of an element of this class (a door or window comes with its wall): what none takes is not read at all.</summary>
    bool Takes(string ifcClass) => true;

    /// <summary>After every element: what needs them all (joins between walls).</summary>
    void Finish(IEdit edit, RecognitionContext ctx) { }
}

/// <summary>What a prism's base polygon says, for the recognisers: a wall's axis and thickness, a column's rectangle or circle.</summary>
public static class Footprints
{
    /// <summary>The base polygon in plan (z dropped), without repeated or collinear points.</summary>
    public static List<Vec2> Plan(IReadOnlyList<Vec3> loop)
    {
        var pts = loop.Select(p => new Vec2(p.X, p.Y)).ToList();
        return Clean(pts);
    }

    /// <summary>A polygon in the plane of a vertical face, as (along, up) coordinates: <paramref name="along"/> a unit vector in plan.</summary>
    public static List<Vec2> Elevation(IReadOnlyList<Vec3> loop, Vec2 origin, Vec2 along) =>
        Clean(loop.Select(p => new Vec2(Vec2.Dot(new Vec2(p.X, p.Y) - origin, along), p.Z)).ToList());

    public static List<Vec2> Clean(List<Vec2> pts, double tol = 1e-6)
    {
        var o = new List<Vec2>();
        foreach (var p in pts) if (o.Count == 0 || (o[^1] - p).Length > tol) o.Add(p);
        if (o.Count > 1 && (o[0] - o[^1]).Length <= tol) o.RemoveAt(o.Count - 1);
        for (var guard = 0; guard < 3; guard++)
        {
            var changed = false;
            for (var i = 0; i < o.Count && o.Count > 3; i++)
            {
                Vec2 a = o[(i + o.Count - 1) % o.Count], b = o[i], c = o[(i + 1) % o.Count];
                var ac = c - a; var ab = b - a;
                if (ac.Length > tol && Math.Abs(ac.X * ab.Y - ac.Y * ab.X) / ac.Length <= Math.Max(tol, 2e-4)) { o.RemoveAt(i); i--; changed = true; }
            }
            if (!changed) break;
        }
        return o;
    }

    /// <summary>
    /// A thin polygon's axis: along its longest edge; the thickness across it; the
    /// ends where the polygon ends along it; <c>Coverage</c>, how much of the two
    /// long sides is made of edges parallel to the axis (1 for a rectangle, less
    /// for mitred ends). Null for a degenerate polygon.
    /// </summary>
    public static (Vec2 Start, Vec2 End, double Thickness, double Coverage)? Axis(IReadOnlyList<Vec2> poly)
    {
        if (poly.Count < 3) return null;
        Vec2 dir = default; double best = 0;
        for (var i = 0; i < poly.Count; i++)
        {
            var e = poly[(i + 1) % poly.Count] - poly[i];
            if (e.Length > best) { best = e.Length; dir = e; }
        }
        if (best <= 0) return null;
        dir = dir.Normalized();
        var nrm = new Vec2(-dir.Y, dir.X);
        double aMin = double.MaxValue, aMax = double.MinValue, nMin = double.MaxValue, nMax = double.MinValue;
        foreach (var p in poly)
        {
            var a = Vec2.Dot(p, dir); var n = Vec2.Dot(p, nrm);
            aMin = Math.Min(aMin, a); aMax = Math.Max(aMax, a); nMin = Math.Min(nMin, n); nMax = Math.Max(nMax, n);
        }
        var length = aMax - aMin; var thickness = nMax - nMin;
        if (!(length > 0) || !(thickness > 0)) return null;
        double parallel = 0;
        for (var i = 0; i < poly.Count; i++)
        {
            var e = poly[(i + 1) % poly.Count] - poly[i];
            if (e.Length > 0 && Math.Abs(Vec2.Dot(e.Normalized(), nrm)) < 0.02) parallel += e.Length;
        }
        var mid = (nMin + nMax) / 2;
        return (dir * aMin + nrm * mid, dir * aMax + nrm * mid, thickness, Math.Min(1, parallel / (2 * length)));
    }

    /// <summary>A rectangle: its centre, its sides (the first along the first edge) and that edge's angle (degrees). Null unless four corners at right angles.</summary>
    public static (Vec2 Centre, double Width, double Depth, double RotationDeg)? Rectangle(IReadOnlyList<Vec2> poly)
    {
        if (poly.Count != 4) return null;
        for (var i = 0; i < 4; i++)
        {
            var a = poly[(i + 1) % 4] - poly[i]; var b = poly[(i + 2) % 4] - poly[(i + 1) % 4];
            if (a.Length <= 0 || b.Length <= 0 || Math.Abs(Vec2.Dot(a.Normalized(), b.Normalized())) > 0.01) return null;
        }
        var e0 = poly[1] - poly[0]; var e1 = poly[2] - poly[1];
        var centre = new Vec2((poly[0].X + poly[1].X + poly[2].X + poly[3].X) / 4, (poly[0].Y + poly[1].Y + poly[2].Y + poly[3].Y) / 4);
        return (centre, e0.Length, e1.Length, Math.Atan2(e0.Y, e0.X) * 180 / Math.PI);
    }

    /// <summary>
    /// A regular polygon: its centre, the radius its corners stand on, its sides, and the angle (degrees, within one
    /// side's turn from 0) of a corner seen from the centre. Null unless every corner stands at one radius (within 0.5 %)
    /// and each turns from the last by one side's angle (within 0.5°).
    /// </summary>
    public static (Vec2 Centre, double Radius, int Sides, double RotationDeg)? RegularPolygon(IReadOnlyList<Vec2> poly)
    {
        var n = poly.Count;
        if (n < 3) return null;
        var c = new Vec2(poly.Average(p => p.X), poly.Average(p => p.Y));
        var r = poly.Average(p => (p - c).Length);
        if (!(r > 0) || poly.Any(p => Math.Abs((p - c).Length - r) > Math.Max(1e-5, 0.005 * r))) return null;
        var step = 2 * Math.PI / n;
        for (var i = 0; i < n; i++)
        {
            var (a, b) = (poly[i] - c, poly[(i + 1) % n] - c);
            var turn = Math.Abs(Math.Atan2(a.X * b.Y - a.Y * b.X, Vec2.Dot(a, b)));
            if (Math.Abs(turn - step) > 0.5 * Math.PI / 180) return null;
        }
        var first = poly[0] - c;
        var side = 360.0 / n;
        var angle = Math.Atan2(first.Y, first.X) * 180 / Math.PI;
        angle = ((angle % side) + side) % side;
        if (side - angle < 1e-6) angle = 0;
        return (c, r, n, angle);
    }

    /// <summary>A circle drawn as a polygon: its centre and diameter. Null unless eight or more vertices at one radius (within 2 %).</summary>
    public static (Vec2 Centre, double Diameter)? Circle(IReadOnlyList<Vec2> poly)
    {
        if (poly.Count < 8) return null;
        var c = new Vec2(poly.Average(p => p.X), poly.Average(p => p.Y));
        var radii = poly.Select(p => (p - c).Length).ToList();
        var r = radii.Average();
        return r > 0 && radii.All(x => Math.Abs(x - r) <= 0.02 * r) ? (c, 2 * r) : null;
    }
}
