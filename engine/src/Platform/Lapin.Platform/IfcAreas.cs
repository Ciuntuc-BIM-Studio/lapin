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
    string? Number, string PropertySet, IReadOnlyList<(string Name, string Value)> Properties, string ZoneKey, string ZoneName, string? ZoneObjectType);

/// <summary>The module's areas written to IFC as IfcSpace, grouped into an IfcZone per scheme (<see cref="IfcArea"/>).</summary>
public interface IIfcAreas
{
    IEnumerable<IfcArea> Areas(IModelView model, IServices services);
}
