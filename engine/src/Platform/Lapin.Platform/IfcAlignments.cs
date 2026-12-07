using Lapin.Alignments;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>An IfcAlignmentHorizontalSegment: IFC's type name, the start point and direction (radians CCW from +X), the radii (0 straight, + left, − right), the length; the Viennese bend's gravity centre height.</summary>
public sealed record IfcHorizontalSegment(string Type, Vec2 Start, double Direction, double StartRadius, double EndRadius, double Length, double? GravityCenterLineHeight = null);

/// <summary>An IfcAlignmentVerticalSegment: the type, its start along the horizontal, its horizontal length, start height and gradients (ratios), the radius where the type has one.</summary>
public sealed record IfcVerticalSegment(string Type, double StartDistAlong, double HorizontalLength, double StartHeight, double StartGradient, double EndGradient, double? Radius = null);

/// <summary>An IfcAlignmentCantSegment: the type, its start and length along the horizontal, each rail's cant at its start and (transitions) its end, metres.</summary>
public sealed record IfcCantSegment(string Type, double StartDistAlong, double HorizontalLength, double StartCantLeft, double? EndCantLeft, double StartCantRight, double? EndCantRight);

/// <summary>The cant layer: the rail head distance the cant is measured over, and the segments.</summary>
public sealed record IfcCantLayer(double RailHeadDistance, IReadOnlyList<IfcCantSegment> Segments);

/// <summary>
/// Where an element of the railway stands along an alignment, for its
/// IfcLinearPlacement (IFC 4.3): the alignment's id (one the module offers in
/// Alignments), the distance along it, and the frame there — the point in 3D
/// and the heading in plan (radians, counter-clockwise from +X) — which the
/// export writes as the placement's CartesianPosition too and expresses the
/// element's body in. Metres.
/// </summary>
public sealed record IfcLinearPlacementData(string AlignmentId, double DistanceAlong, Vec3 Origin, double Heading);

/// <summary>An IfcReferent on the alignment: its distance along, name, IfcReferentTypeEnum, and its Pset_Stationing (Station, HasIncreasingStation, IncomingStation at a station equation).</summary>
public sealed record IfcReferentData(double DistanceAlong, string Name, string Type, double Station, bool? HasIncreasingStation = null, double? IncomingStation = null);

/// <summary>
/// An alignment for the IFC 4.3 export: the entity it belongs to (its GlobalId's
/// seed), its name, the station at its start, its three layers, and its plan
/// drawn through; the geometric representation of the layers as curve
/// segments (without it only the semantic segments go out) and the referents
/// along it. Metres, radians.
/// </summary>
public sealed record IfcAlignmentData(string Id, string Name, double StartStation, IReadOnlyList<IfcHorizontalSegment> Horizontal, IReadOnlyList<IfcVerticalSegment>? Vertical, IfcCantLayer? Cant, IReadOnlyList<Vec2> Plan, IfcAlignmentCurves? Curves = null, IReadOnlyList<IfcReferentData>? Referents = null);

/// <summary>
/// The alignments a module offers the IFC 4.3 export (a track's, a road's),
/// written as IfcAlignment with its semantic layers, aggregated by the project
/// and referenced in the site, and which of the module's elements belong to
/// a railway facility part ("TRACK", "TURNOUTTRACK", "LINESIDE": contained in
/// an IfcRailwayPart of an IfcRailway under the site, in IFC 4.3) rather than
/// to a storey. Offered as a service; the export works without any.
/// </summary>
public interface IIfcAlignments
{
    IEnumerable<IfcAlignmentData> Alignments(IModelView model);

    /// <summary>The railway part an element belongs to, or null (it stays on its storey).</summary>
    string? RailwayPartOf(IModelView model, Entity element);

    /// <summary>Where an element of a railway part stands along its alignment, for an IfcLinearPlacement; null: it is placed by coordinates. IFC 4.3 only; none by default.</summary>
    IfcLinearPlacementData? LinearPlacementOf(IModelView model, Entity element) => null;

    /// <summary>
    /// The standard property sets (IFC 4.3's own, named Pset_…) an element of the
    /// module carries — or, with <paramref name="part"/>, one of its parts (a
    /// track's rails and sleepers): the turnout panel's radius and diverging
    /// speed, a rail's position in the track. IFC 4.3 only; none by default.
    /// </summary>
    IEnumerable<IfcStandardSet> StandardSets(IModelView model, Entity element, GeometryPart? part) => [];
}

/// <summary>
/// The standard property sets (Pset_…, IFC 4 and 4.3 alike) a module's element carries in IFC with its own names only
/// (a lift's Pset_TransportElementCommon: CapacityPeople, CapacityWeight, FireExit). A set named as the element's class's
/// common set goes into that set beside what the export writes there itself.
/// </summary>
public interface IIfcElementSets
{
    IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element);
}

/// <summary>
/// A module's element (or type) whose layers are worked out from its own spec rather than held as a layer set in the model
/// (a room finish's covering, issue #143): IFC writes them as an IfcMaterialLayerSet, the element's through an
/// IfcMaterialLayerSetUsage, the type's associated directly. Null: the element (type) has none of its own, written as before.
/// </summary>
public interface IIfcLayerSets
{
    IfcLayerSet? ElementLayers(IModelView model, Entity element);
    IfcLayerSet? TypeLayers(IModelView model, Entity type) => null;
    /// <summary>
    /// Whether an element with a layer set usage is built with a thickness that is not constant (a wall tapered over its height,
    /// decision 1060 question 6, decision 1555): IFC 4.3 then asks for its layer set associated itself, no usage, the usage's sense and offset
    /// in its intent (as a wall varying along its length, decision 1480).
    /// </summary>
    bool ThicknessVaries(IModelView model, Entity element) => false;
}

/// <summary>A layer: its material's id, its thickness (0: measured by its area), its name, a note (IfcMaterialLayer.Description) and its category.</summary>
public sealed record IfcLayer(string Material, double Thickness, string? Name = null, string? Note = null, string? Category = null);

/// <summary>A layer set: its name and layers, the direction they are laid in (AXIS2 across, AXIS3 up) and the way, from the reference (the offset).</summary>
public sealed record IfcLayerSet(string Name, IReadOnlyList<IfcLayer> Layers, string Direction = "AXIS3", bool Negative = false, double Offset = 0);

/// <summary>One standard property: its name, its IFC measure type (IFCLABEL, IFCBOOLEAN, IFCLENGTHMEASURE…) and its value (a string, a bool or a number in SI units); its description, when it has one.</summary>
public sealed record IfcStandardProperty(string Name, string Measure, object Value, string? Description = null);

/// <summary>
/// A module's types that IFC writes with a body of their own (Studio's parts, decision 520 stage P3): the type's body, its block
/// definition, written once as the IfcTypeProduct's representation map, and the set of Lapin's own the type carries.
/// </summary>
public interface IIfcTypeShapes
{
    /// <summary>
    /// The type's body in its own frame, with the key the elements built with the same values carry as their shared instance
    /// (<see cref="SharedInstance.Body"/>): those are written as mapped items of the type's map. Null for a type without one.
    /// </summary>
    IfcTypeBody? TypeBody(IModelView model, Entity type);

    /// <summary>A set the type carries (never named Pset_…), with its properties; null for none.</summary>
    IfcStandardSet? TypeSet(IModelView model, Entity type) => null;

    /// <summary>What the type's intent set adds (its Lapin id under a name of its own); none by default.</summary>
    IReadOnlyList<(string Name, string Value)> TypeIntent(IModelView model, Entity type) => [];
}

/// <summary>A type's body: the key its instances share it by, and its parts in the type's frame.</summary>
public sealed record IfcTypeBody(string Key, IReadOnlyList<GeometryPart> Parts);

/// <summary>A standard property set (Pset_…) and its properties.</summary>
public sealed record IfcStandardSet(string Name, IReadOnlyList<IfcStandardProperty> Properties);
