using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A port of an element as IFC takes it (IfcDistributionPort): its key (the
/// port's name), where it is and which way it faces, its flow (SOURCE, SINK,
/// SOURCEANDSINK), what carries it (PIPE, DUCT, CABLE, CABLECARRIER,
/// WIRELESS) and the system type it belongs to (HEATING, DOMESTICCOLDWATER…).
/// </summary>
public sealed record IfcPort(string Key, Vec3 At, Vec3 Dir, string Flow, string Kind, string SystemType)
{
    /// <summary>
    /// The GlobalId the port keeps (a file's port at the end of a run converted from it, decision 3333); null: one derived from
    /// its element and key. A connection the file made to it, carried by another element, is written to it again.
    /// </summary>
    public string? GlobalId { get; init; }
}

/// <summary>Two ports joined (IfcRelConnectsPorts): an element's port and another's.</summary>
public sealed record IfcPortConnection(string ElementA, string PortA, string ElementB, string PortB);

/// <summary>
/// A system (IfcDistributionSystem): its id (a GlobalId), name, type and the elements it groups; it serves the building.
/// <paramref name="Entity"/>: the IFC entity written, IFCDISTRIBUTIONSYSTEM or its subtype IFCDISTRIBUTIONCIRCUIT (a switch leg, decision 1504).
/// </summary>
public sealed record IfcSystemGroup(string Id, string Name, string Predefined, IReadOnlyList<string> Members, string Entity = "IFCDISTRIBUTIONSYSTEM")
{
    /// <summary>The system that aggregates it (IfcRelAggregates: an electrical system decomposed into its circuits, decision 3700); null: none.</summary>
    public string? Parent { get; init; }
    /// <summary>Its property sets of Lapin's own (a circuit record's results and data).</summary>
    public IReadOnlyList<IfcStandardSet> Sets { get; init; } = [];
}

/// <summary>
/// An element the network has as data only, written in the element that holds it (a circuit's protective device in its board, decision 3372):
/// its id (its GlobalId derived from it), the host's id, the IFC entity (IFCPROTECTIVEDEVICE) and its predefined type, its name and its
/// sets of Lapin's own. Written with no body, placed at its host, the host aggregating it; a system may name it as a member.
/// </summary>
public sealed record IfcNestedElement(string Id, string HostId, string Entity, string Predefined, string Name, IReadOnlyList<IfcStandardSet> Sets);

/// <summary>
/// What a module adds to the IFC distribution network on export: the ports of
/// its elements, the connections between ports, the systems. The export
/// writes IfcDistributionPort nested in the element, IfcRelConnectsPorts and
/// IfcDistributionSystem with its members, serving the building.
/// </summary>
public interface IIfcNetwork
{
    IEnumerable<IfcPort> PortsOf(IModelView model, Entity element);
    IEnumerable<IfcPortConnection> Connections(IModelView model);
    IEnumerable<IfcSystemGroup> Systems(IModelView model);
    /// <summary>The elements held as data in others (none by default).</summary>
    IEnumerable<IfcNestedElement> Nested(IModelView model) => [];
}
