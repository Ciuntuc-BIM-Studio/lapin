using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A profile swept straight (IfcExtrudedAreaSolid): its outline and holes in the plane of <see cref="XDir"/> and
/// <see cref="Axis"/> × <see cref="XDir"/>, standing at <see cref="Origin"/>, swept along <see cref="Axis"/> (a unit
/// vector) by <see cref="Depth"/>. World metres.
/// </summary>
public sealed record IfcSweep(IReadOnlyList<Vec2> Profile, IReadOnlyList<IReadOnlyList<Vec2>> Holes, Vec3 Origin, Vec3 XDir, Vec3 Axis, double Depth)
{
    /// <summary>
    /// The profile this sweep is made of, when it has one: IFC writes it as its parametric subtype with its name and
    /// <c>Pset_ProfileMechanical</c> (decision 416), centred on its box as Lapin's sections and IFC's are, so <see cref="Origin"/>
    /// and <see cref="XDir"/> stand for it as they do for <see cref="Profile"/>. Kinds IFC has no form for keep <see cref="Profile"/>.
    /// </summary>
    public Lapin.Platform.ProfileLibraries.SectionProfile? Parametric { get; init; }

    /// <summary>
    /// The way it is swept when that is not along <see cref="Axis"/> (a leaning wall's oblique extrusion, plan-wall-lean-taper L1):
    /// a unit vector in the world, out of the profile's plane; <see cref="Depth"/> is then measured along it. Null: along the axis.
    /// </summary>
    public Vec3? Direction { get; init; }

    /// <summary>
    /// A tapered sweep's far end (decision 968, IfcExtrudedAreaSolidTapered): the profile it ends on, in the same plane's axes,
    /// moved across by its offset; null for a sweep of one profile.
    /// </summary>
    public IfcSweepEnd? End { get; init; }
}

/// <summary>
/// The profile a tapered sweep ends on: its outline and holes as <see cref="IfcSweep.Profile"/>'s are, the same number of points
/// each, and <see cref="Offset"/>, how far it lies from the straight sweep's end in the profile's x and y.
/// </summary>
public sealed record IfcSweepEnd(IReadOnlyList<Vec2> Profile, IReadOnlyList<IReadOnlyList<Vec2>> Holes, Vec2 Offset)
{
    /// <summary>Its parametric form when the start's has one, of the same kind.</summary>
    public Lapin.Platform.ProfileLibraries.SectionProfile? Parametric { get; init; }
}

/// <summary>A plane cutting a sweep: what lies on the side <see cref="Normal"/> points to (out of the material) is taken off.</summary>
public sealed record IfcClip(Vec3 Point, Vec3 Normal);

/// <summary>
/// An element's body as IFC's constructive solids (decision 268): a sweep cut by planes (IfcBooleanClippingResult of
/// IfcHalfSpaceSolid), and the openings voiding it (IfcOpeningElement, each a sweep), as Tekla, Advance Steel and
/// Revit read a steel member's cuts and copes. The body is the same as the element's geometry, which the views draw.
/// </summary>
public sealed record IfcSweptBody(IfcSweep Body, IReadOnlyList<IfcClip> Clips, IReadOnlyList<IfcSweep> Openings)
{
    /// <summary>
    /// Pieces welded onto the element (a rafter's haunches, decision 270), each written as an element of its own; the
    /// element and its pieces then make an IfcElementAssembly named <see cref="Assembly"/>, as Tekla and Advance Steel write
    /// a main part with its plates.
    /// </summary>
    public IReadOnlyList<IfcSweptPart> Parts { get; init; } = [];
    public string? Assembly { get; init; }
}

/// <summary>A piece welded onto an element: its IFC class and type (an IfcPlate, an IfcMember), its name, and its body as sweeps.</summary>
public sealed record IfcSweptPart(string Key, string Name, string Class, string Predefined, string? ObjectType, IReadOnlyList<IfcSweep> Items);

/// <summary>
/// A system a module's entity stands for in IFC (a steel hall: an IfcBuildingSystem, LOADBEARING), its members assigned to it
/// (IfcRelAssignsToGroup) and serving the building, its own properties as a property set.
/// </summary>
public sealed record IfcSystem(string Id, string Name, string Predefined, IReadOnlyList<string> Members, string PropertySet, IReadOnlyList<(string Name, string Value)> Properties);

/// <summary>
/// What an element of a module's own class is written as in IFC when that depends on more than a stored <c>exportAs</c> (a curtain
/// system by its type's use and its pitch: an IfcRoof FLAT_ROOF or SHED_ROOF, an IfcShadingDevice, an IfcCurtainWall), derived on
/// every export. <see cref="IfcExportKind.Parts"/>: written over its parts (IfcRelAggregates), each part its own element.
/// </summary>
public interface IIfcExportKind
{
    /// <summary>The class, predefined type and object type to write the element as; null: not this module's to say.</summary>
    IfcExportKind? KindOf(IModelView model, Entity element);

    /// <summary>The same, with the elements' built geometry by id, for a kind its body decides (an excavation's trench or pit, decision 5289).</summary>
    IfcExportKind? KindOf(IModelView model, Entity element, Func<string, ElementGeometry?> geometry) => KindOf(model, element);
}

/// <summary>An element's IFC class, predefined type and object type (<see cref="IIfcExportKind"/>), and whether it is written over its parts.</summary>
public sealed record IfcExportKind(string Class, string Predefined, string? ObjectType, bool Parts = false);

/// <summary>
/// What a module keeps out of the IFC export (docs/overrides.md, Driven elements): its own groups (they stay the project's,
/// in .lapin; their members are written as any element) and its own attribute keys (never written in an element's
/// Lapin_Intent set).
/// </summary>
public interface IIfcExportFilter
{
    /// <summary>Whether this group is left out (no IfcGroup, no IfcRelAssignsToGroup).</summary>
    bool SkipsGroup(IModelView model, Entity group) => false;
    /// <summary>The attribute keys never written.</summary>
    IEnumerable<string> PrivateKeys => [];
    /// <summary>Whether this element's attribute is left out of its intent set (a module writes it in a set of its own: a SubD solid's cage in Lapin_SubD).</summary>
    bool IsPrivate(Entity element, string key) => false;
    /// <summary>Whether this element is left out of the file (an element of a design option that is not its set's primary, docs/plan-design-options.md).</summary>
    bool SkipsElement(IModelView model, Entity element) => false;
}

/// <summary>
/// Voids a module cuts into an element that are no opening entities of the model (a Studio cutter body taken away from the parts of
/// its assembly, decision 1233): the IFC export writes each an <c>IfcOpeningElement</c> with <see cref="IfcElementVoid.Body"/> (world,
/// metres) voiding the element (<c>IfcRelVoidsElement</c>), its GlobalIds derived from <see cref="IfcElementVoid.Key"/>, the same at
/// every export. The element's body is then written uncut (its geometry with <c>CutOpenings: false</c>).
/// </summary>
public interface IIfcElementVoids
{
    IEnumerable<IfcElementVoid> VoidsOf(IModelView model, Entity element, IServices services);
}

/// <summary>One void of <see cref="IIfcElementVoids"/>: a key stable across exports, its name, what made it, and its body.</summary>
public sealed record IfcElementVoid(string Key, string Name, string? Description, Lapin.Geometry.Solid Body);

/// <summary>
/// An element of parts (a beam-and-block floor, a timber or CLT floor) as one plain body (#140): <see cref="Body"/> its whole thickness
/// over its outline (its own holes out); <see cref="Bottom"/> (model z) and <see cref="Depth"/> when that body is its outline extruded
/// straight up, null when it is not (a shaped floor).
/// </summary>
public sealed record IfcEnvelope(Solid Body, double? Bottom = null, double? Depth = null);

/// <summary>
/// A module's elements of parts whose IFC parent may carry a plain body of its own beside its parts (<c>IfcExportOptions.FloorBody</c>),
/// for readers that take an element only by its own body; null for the others.
/// </summary>
public interface IIfcEnvelopes
{
    IfcEnvelope? EnvelopeOf(IModelView model, Entity element);
}

/// <summary>A module's entities that IFC writes as systems of elements (IfcBuildingSystem).</summary>
public interface IIfcSystems
{
    IEnumerable<IfcSystem> Systems(IModelView model);
}

/// <summary>
/// A module's elements that are recesses in their host (a wall reveal, decision 297): related to it by IfcRelVoidsElement,
/// with no body of their own, written to IFC as an IfcOpeningElement of their predefined type (RECESS) voiding the host, its
/// body the one given here; null for the others.
/// </summary>
public interface IIfcRecesses
{
    Solid? RecessOf(IModelView model, IServices services, Entity element);
}

/// <summary>
/// A module's path elements whose axis runs in space, not level (a sloped beam, decision 3782): the IFC export writes their Axis
/// representation as a Curve3D through these points (world metres); null for the others, whose axis stays the plan's Curve2D.
/// </summary>
public interface IIfcAxes
{
    IReadOnlyList<Vec3>? AxisOf(IModelView model, Entity element);
}

/// <summary>A module's elements whose bodies the IFC export writes as constructive solids rather than as B-reps; null for the others.</summary>
public interface IIfcSweptBodies
{
    IfcSweptBody? BodyOf(IModelView model, Entity element);
    /// <summary>The same with the session's services at hand: what reads other elements' bodies (a column's top attached to a slab's soffit) needs them.</summary>
    IfcSweptBody? BodyOf(IModelView model, IServices services, Entity element) => BodyOf(model, element);
}

/// <summary>
/// A module's elements whose bodies are known exactly (docs/plan-studio-freeform.md §9): faces on planes, cylinders, cones, spheres, tori
/// and B-spline surfaces, written to IFC4 as IfcAdvancedBrep (when the export asks) and to STEP as MANIFOLD_SOLID_BREP. Given the element's
/// body as its geometry has it (<paramref name="body"/>, in the world), the exact body that is that body, or null (then it is written as its
/// facets).
/// </summary>
public interface IIfcExactBodies
{
    ExactBody? ExactOf(IModelView model, IServices services, Entity element, Solid body);

    /// <summary>
    /// The exact body of one of an element's parts (<paramref name="key"/>, its body <paramref name="body"/>) written as an element of its
    /// own (a wing of an abutment, decision 789 S3), or null (written as its facets). Only what knows its parts says.
    /// </summary>
    ExactBody? ExactOfPart(IModelView model, IServices services, Entity element, string key, Solid body) => null;
}

/// <summary>
/// A connection between two elements an element realizes (a steel connection between a column and a rafter, decision 273):
/// written as IfcRelConnectsWithRealizingElements, <see cref="Realizing"/> the element (an assembly of plates and bolts)
/// that makes it, <see cref="Type"/> its ConnectionType.
/// </summary>
public sealed record IfcConnection(string Realizing, string Relating, string Related, string? Type);

/// <summary>A module's elements that connect others (steel connections).</summary>
public interface IIfcConnections
{
    IEnumerable<IfcConnection> Connections(IModelView model);
}

/// <summary>
/// An element with no body written as an IfcAnnotation (a feature line on the site, docs/plan-site-grading.md §4): its curves in
/// space (model metres, z the model's height), its IFC 4.3 PredefinedType and its ObjectType. Lapin_Intent goes with it, so an
/// import makes the element again.
/// </summary>
public sealed record IfcAnnotationCurve(IReadOnlyList<IReadOnlyList<Vec3>> Curves, string Predefined, string? ObjectType);

/// <summary>The module's elements written as IfcAnnotation with a 3D curve (<see cref="IfcAnnotationCurve"/>); null for the others.</summary>
public interface IIfcAnnotationCurves
{
    IfcAnnotationCurve? CurveOf(IModelView model, Entity element);
}

/// <summary>A piece of a bar's centreline (world metres): a straight piece from <see cref="Start"/> to <see cref="End"/>, or, with <see cref="Mid"/>, an arc through it.</summary>
public sealed record IfcCurvePiece(Vec3 Start, Vec3 End, Vec3? Mid = null);

/// <summary>
/// A reinforcing bar of a module's own (a free-form bar, decision 928, GitHub #169) as IFC writes it: an IfcReinforcingBar whose body is
/// one IfcSweptDiskSolid of <see cref="Radius"/> along each of <see cref="Directrices"/> (one per bar of its set; IFC4 an
/// IfcIndexedPolyCurve of lines and arcs), its control polygon <see cref="Axis"/> as the Axis representation (Curve3D), its
/// attributes (SteelGrade, NominalDiameter, CrossSectionArea, BarLength one bar's, PredefinedType, BarSurface) and an
/// IfcReinforcingBarType per <see cref="TypeKey"/> (named <see cref="TypeName"/>, with its BendingShapeCode). Lapin_Intent goes with it,
/// so Lapin reads it back as the bar it was.
/// </summary>
public sealed record IfcReinforcingBarShape(IReadOnlyList<IReadOnlyList<IfcCurvePiece>> Directrices, double Radius, IReadOnlyList<Vec3> Axis,
    double NominalDiameter, double CrossSectionArea, double BarLength, string? SteelGrade, string Predefined, string Surface,
    string TypeKey, string TypeName, string? BendingShapeCode, string Color);

/// <summary>The module's elements written as reinforcing bars with swept-disk bodies (<see cref="IfcReinforcingBarShape"/>); null for the others.</summary>
public interface IIfcReinforcingBars
{
    IfcReinforcingBarShape? BarOf(IModelView model, Entity element);
}
