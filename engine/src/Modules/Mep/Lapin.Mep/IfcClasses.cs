using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The IFC classes an MEP element may be written as (forum topic 451, Mike's point 1; <see cref="IfcReclass"/>): a node (a device,
/// a mounting box, a consumer unit, a part used as a node) and its device type as any of IFC4's distribution elements that are no
/// segments; a run and a cable carrier, and a carrier's type, as one of its segments. The element keeps its class in the model: its
/// role, service, ports and body go on as before, and only the IFC export writes the class chosen.
/// </summary>
sealed class MepIfcClasses : IIfcReclassable
{
    /// <summary>The distribution elements a node may be written as, IFC4's that have predefined types (their types are not abstract).</summary>
    /// <remarks>Each checked on 18.12.2026 in IFC4 ADD2 TC1's EXPRESS (https://standards.buildingsmart.org/IFC/RELEASE/IFC4/ADD2_TC1/EXPRESS/IFC4.exp;
    /// the entity pages under https://standards.buildingsmart.org/IFC/RELEASE/IFC4/ADD2_TC1/HTML/schema/): the class, its …Type and its
    /// …TypeEnum exist, and neither the class nor its type is ABSTRACT. The same holds for <see cref="SegmentClasses"/>.</remarks>
    public static readonly string[] NodeClasses =
    [
        .. Nodes.Classes,
        "IfcJunctionBox", "IfcOutlet", "IfcSwitchingDevice", "IfcElectricDistributionBoard", "IfcProtectiveDevice", "IfcProtectiveDeviceTrippingUnit",
        "IfcLightFixture", "IfcLamp", "IfcElectricAppliance", "IfcCommunicationsAppliance", "IfcAudioVisualAppliance", "IfcElectricFlowStorageDevice",
        "IfcElectricTimeControl", "IfcTransformer", "IfcElectricMotor", "IfcElectricGenerator",
        "IfcSensor", "IfcAlarm", "IfcActuator", "IfcController", "IfcUnitaryControlElement", "IfcFlowInstrument", "IfcFlowMeter",
        "IfcCableFitting", "IfcCableCarrierFitting", "IfcPipeFitting", "IfcDuctFitting",
        "IfcValve", "IfcPump", "IfcFan", "IfcTank", "IfcBoiler", "IfcBurner", "IfcFilter", "IfcSpaceHeater",
        "IfcAirTerminal", "IfcSanitaryTerminal", "IfcWasteTerminal", "IfcFireSuppressionTerminal", "IfcDistributionChamberElement",
    ];

    /// <summary>The segments a run or a carrier may be written as.</summary>
    public static readonly string[] SegmentClasses = ["IfcCableSegment", "IfcCableCarrierSegment", "IfcPipeSegment", "IfcDuctSegment"];

    static readonly string[] Nodal = [.. NodeClasses.Distinct().Where(c => c is not ("IfcPipeSegment" or "IfcDuctSegment" or "IfcCableSegment" or "IfcCableCarrierSegment")).Order(StringComparer.Ordinal)];

    public IfcClassFamily? FamilyOf(IModelView m, Entity e)
    {
        if (Nodes.IsNode(e)) return new(e.Class, Nodal);
        if (Runs.IsRun(e) || CableCarriers.IsCarrier(e)) return new(e.Class, SegmentClasses);
        if (e.Class == DeviceTypes.Class && DeviceTypes.RoleOfSpec(e.Attrs["spec"] as JsonObject) is { } role) return new(role.IfcClass, Nodal, IsType: true);
        if (e.Class == CableCarriers.TypeClass) return new(CableCarriers.Class, SegmentClasses, IsType: true);
        return null;
    }
}
