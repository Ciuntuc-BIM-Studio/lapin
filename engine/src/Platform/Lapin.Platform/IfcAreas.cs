using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// An area of an area scheme as IFC gets it (docs/plan-area-plans.md, decision 1192): an IfcSpace aggregated into its storey,
/// its body its outline extruded up <paramref name="Height"/>, <paramref name="Predefined"/> GFA for a gross floor area scheme
/// (IFC4's IfcSpaceTypeEnum) and USERDEFINED otherwise, its ObjectType the area's type, Name its number (else its name) and
/// LongName its name; <paramref name="Properties"/> Lapin's own set (never a <c>Pset_</c> name) and its zone the scheme's.
/// </summary>
public sealed record IfcArea(Entity Element, string? StoreyId, IReadOnlyList<Vec2> Outline, double Height, string Predefined, string? ObjectType,
    string? Number, string PropertySet, IReadOnlyList<(string Name, string Value)> Properties, string ZoneKey, string ZoneName, string? ZoneObjectType,
    string? GroupZoneKey = null, string? GroupZoneName = null);
// GroupZoneKey: its group's zone (a building of the scheme, stage 3), an IfcZone of its own assigned to the scheme's zone.

/// <summary>One value of a zone's property set: a number (<paramref name="Measure"/> its IFC type: IFCAREAMEASURE, IFCREAL) or a text (IFCLABEL).</summary>
public sealed record IfcZoneValue(string Name, double? Number, string? Text, string Measure);

/// <summary>A zone's own values (decision 1205): a scheme's site, coefficients, totals and targets, written as <paramref name="PropertySet"/> on its IfcZone, written even with no area yet.</summary>
public sealed record IfcAreaZone(string ZoneKey, string ZoneName, string? ZoneObjectType, string PropertySet, IReadOnlyList<IfcZoneValue> Values);

/// <summary>The module's areas written to IFC as IfcSpace, grouped into an IfcZone per scheme (<see cref="IfcArea"/>).</summary>
public interface IIfcAreas
{
    IEnumerable<IfcArea> Areas(IModelView model, IServices services);

    /// <summary>The zones' own values; none by default.</summary>
    IEnumerable<IfcAreaZone> Zones(IModelView model, IServices services) => [];

    /// <summary>The zones' own values with the elements' bodies at hand (a formula naming a building summary's height); by default as without.</summary>
    IEnumerable<IfcAreaZone> Zones(IModelView model, IServices services, Func<string, ElementGeometry?>? geometry) => Zones(model, services);
}

/// <summary>A property set the IfcBuilding carries (decision 5011: the building summary's figures), Lapin's own (never a <c>Pset_</c> name).</summary>
public sealed record IfcBuildingSet(string PropertySet, IReadOnlyList<IfcZoneValue> Values);

/// <summary>What a module writes on the IfcBuilding: its sets, worked out from the model as exported (the elements' bodies as <paramref name="geometry"/> gives them).</summary>
public interface IIfcBuildingValues
{
    IEnumerable<IfcBuildingSet> Sets(IModelView model, IServices services, Func<string, ElementGeometry?> geometry);
}
