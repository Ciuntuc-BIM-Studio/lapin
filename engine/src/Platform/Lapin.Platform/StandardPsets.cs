using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The standard IFC property sets a user (or the model assistant,
/// docs/plan-assistant.md) may write values into: each set with the classes it
/// applies to (and their types) and its properties with the kind of parameter
/// they are held as. The names are IFC 4's (Pset_…Common). A set that starts
/// with „Pset_” is IFC's own: only one of these, on its classes, with one of
/// its property names. Any other set is the user's own and must not start with
/// „Pset_” or „Qto_” (IFC keeps those prefixes), nor be one of Lapin's own sets.
/// </summary>
public static class StandardPsets
{
    public sealed record Set(string Name, string[] Classes, IReadOnlyDictionary<string, string> Properties);

    static Dictionary<string, string> P(params (string Name, string Kind)[] props) =>
        props.ToDictionary(p => p.Name, p => p.Kind, StringComparer.Ordinal);

    const string T = "text", B = "bool", N = "number", L = "length", A = "area", G = "angle";

    public static readonly IReadOnlyList<Set> All =
    [
        new("Pset_WallCommon", [IfcClass.Wall, "IfcCurtainWall"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FireRating", T), ("Combustible", B), ("SurfaceSpreadOfFlame", T),
            ("ThermalTransmittance", N), ("IsExternal", B), ("ExtendToStructure", B), ("LoadBearing", B), ("Compartmentation", B))),
        new("Pset_CurtainWallCommon", ["IfcCurtainWall"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FireRating", T), ("Combustible", B), ("SurfaceSpreadOfFlame", T),
            ("ThermalTransmittance", N), ("IsExternal", B))),
        new("Pset_SlabCommon", ["IfcSlab"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FireRating", T), ("Combustible", B), ("SurfaceSpreadOfFlame", T),
            ("ThermalTransmittance", N), ("IsExternal", B), ("LoadBearing", B), ("PitchAngle", G), ("Compartmentation", B))),
        new("Pset_RoofCommon", ["IfcRoof"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FireRating", T), ("ThermalTransmittance", N), ("IsExternal", B),
            ("ProjectedArea", A), ("TotalArea", A))),
        new("Pset_ColumnCommon", ["IfcColumn"], P(("Reference", T), ("Status", T), ("Slope", G), ("Roll", G), ("IsExternal", B), ("ThermalTransmittance", N), ("LoadBearing", B), ("FireRating", T))),
        new("Pset_BeamCommon", ["IfcBeam"], P(("Reference", T), ("Status", T), ("Span", L), ("Slope", G), ("Roll", G), ("IsExternal", B), ("ThermalTransmittance", N), ("LoadBearing", B), ("FireRating", T))),
        new("Pset_MemberCommon", ["IfcMember"], P(("Reference", T), ("Status", T), ("Span", L), ("Slope", G), ("Roll", G), ("IsExternal", B), ("ThermalTransmittance", N), ("LoadBearing", B), ("FireRating", T))),
        new("Pset_PlateCommon", ["IfcPlate"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FireRating", T), ("ThermalTransmittance", N), ("IsExternal", B), ("LoadBearing", B))),
        new("Pset_FootingCommon", ["IfcFooting"], P(("Reference", T), ("Status", T), ("LoadBearing", B))),
        new("Pset_PileCommon", [IfcClass.Pile], P(("Reference", T), ("Status", T), ("LoadBearing", B))),
        new("Pset_DoorCommon", ["IfcDoor"], P(("Reference", T), ("Status", T), ("FireRating", T), ("AcousticRating", T), ("SecurityRating", T), ("DurabilityRating", T),
            ("HygrothermalRating", T), ("WaterTightnessRating", T), ("MechanicalLoadRating", T), ("WindLoadRating", T), ("Infiltration", N), ("IsExternal", B),
            ("ThermalTransmittance", N), ("GlazingAreaFraction", N), ("HandicapAccessible", B), ("FireExit", B), ("HasDrive", B), ("SelfClosing", B), ("SmokeStop", B))),
        new("Pset_WindowCommon", ["IfcWindow"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FireRating", T), ("SecurityRating", T), ("IsExternal", B),
            ("Infiltration", N), ("ThermalTransmittance", N), ("GlazingAreaFraction", N), ("HasSillExternal", B), ("HasSillInternal", B), ("HasDrive", B), ("SmokeStop", B),
            ("FireExit", B), ("WaterTightnessRating", T), ("MechanicalLoadRating", T), ("WindLoadRating", T))),
        new("Pset_CoveringCommon", ["IfcCovering"], P(("Reference", T), ("Status", T), ("AcousticRating", T), ("FlammabilityRating", T), ("FragilityRating", T), ("Combustible", B),
            ("SurfaceSpreadOfFlame", T), ("Finish", T), ("IsExternal", B), ("ThermalTransmittance", N), ("FireRating", T))),
        new("Pset_RailingCommon", ["IfcRailing"], P(("Reference", T), ("Status", T), ("Height", L), ("Diameter", L), ("IsExternal", B))),
        new("Pset_StairCommon", ["IfcStair"], P(("Reference", T), ("Status", T), ("NumberOfRiser", N), ("NumberOfTreads", N), ("RiserHeight", L), ("TreadLength", L),
            ("NosingLength", L), ("WalkingLineOffset", L), ("TreadLengthAtOffset", L), ("TreadLengthAtInnerSide", L), ("WaistThickness", L), ("RequiredHeadroom", L),
            ("HandicapAccessible", B), ("HasNonSkidSurface", B), ("IsExternal", B), ("ThermalTransmittance", N), ("LoadBearing", B), ("FireRating", T), ("FireExit", B))),
        new("Pset_RampCommon", ["IfcRamp"], P(("Reference", T), ("Status", T), ("RequiredHeadroom", L), ("RequiredSlope", G), ("HandicapAccessible", B), ("HasNonSkidSurface", B),
            ("IsExternal", B), ("ThermalTransmittance", N), ("LoadBearing", B), ("FireRating", T), ("FireExit", B))),
        new("Pset_ChimneyCommon", ["IfcChimney"], P(("Reference", T), ("Status", T), ("NumberOfDrafts", N), ("AcousticRating", T), ("FireRating", T), ("LoadBearing", B),
            ("IsExternal", B), ("ThermalTransmittance", N))),
        // Lifts (docs/plan-elevators.md): IFC 4's sets of an IfcTransportElement and of one whose PredefinedType is ELEVATOR.
        new("Pset_TransportElementCommon", ["IfcTransportElement"], P(("Reference", T), ("Status", T), ("CapacityPeople", N), ("CapacityWeight", N), ("FireExit", B))),
        new("Pset_TransportElementElevator", ["IfcTransportElement"], P(("FireFightingLift", B), ("ClearWidth", L), ("ClearDepth", L), ("ClearHeight", L))),
        new("Pset_BuildingElementProxyCommon", [IfcClass.BuildingElementProxy], P(("Reference", T), ("Status", T), ("IsExternal", B), ("ThermalTransmittance", N), ("LoadBearing", B), ("FireRating", T))),
        new("Pset_SpaceCommon", [IfcClass.Space], P(("Reference", T), ("IsExternal", B), ("GrossPlannedArea", A), ("NetPlannedArea", A), ("PubliclyAccessible", B), ("HandicapAccessible", B))),
        // Distribution elements (forum topic 451, Mike's point 1): IFC 4's Pset_…TypeCommon sets of the classes an MEP node, run or carrier
        // may be written as (IfcReclass), each on the element and on its type. Checked against IFC4 ADD2 TC1 on 18.12.2026, set by set:
        //   https://standards.buildingsmart.org/IFC/RELEASE/IFC4/ADD2_TC1/HTML/ — schema/ifcelectricaldomain/pset/ (junction box, outlet,
        //   switching device, distribution board, protective device, light fixture, lamp, the appliances, flow storage, cable segment and
        //   fitting, cable carrier segment and fitting), schema/ifcbuildingcontrolsdomain/pset/ (sensor, alarm, unitary control element),
        //   schema/ifchvacdomain/pset/ (pipe and duct segments and fittings): pset_<name>.htm and its PSD-XML, psd/Pset_<Name>.xml
        //   (the same build is buildingSMART's github.com/buildingSMART/Standards-builds, IFC/RELEASE/IFC4/ADD2_TC1/HTML/psd/).
        // Every single or enumerated value IFC 4 defines, nothing else; a table value (Pset_AlarmTypeCommon's Condition, the switching
        // device's SetPoint, the unitary control element's Mode, the audio-visual appliance's MediaSource and AudioVolume, the lamp's
        // Spectrum) and a bounded one (PressureRange, TemperatureRange, NominalSupplyVoltageOffset) are left out: a parameter holds one value.
        // Status is IFC's element status (NEW, EXISTING, DEMOLISH, TEMPORARY, OTHER) and an enumeration's value its name, held as text;
        // a power in W, a pressure in Pa, a voltage in V, a current in A, a temperature in K, as IFC holds them. The flow storage device's
        // RadiativeFraction, ModuleCapacity, ModulesInParallel and ModulesInSeries have no data type in IFC 4's own definition: numbers here.
        new("Pset_JunctionBoxTypeCommon", ["IfcJunctionBox"], P(("Reference", T), ("Status", T), ("NumberOfGangs", N), ("ClearDepth", L), ("ShapeType", T), ("PlacingType", T),
            ("MountingType", T), ("IsExternal", B), ("IP_Code", T))),
        new("Pset_OutletTypeCommon", ["IfcOutlet"], P(("Reference", T), ("Status", T), ("IsPluggableOutlet", B), ("NumberOfSockets", N))),
        new("Pset_SwitchingDeviceTypeCommon", ["IfcSwitchingDevice"], P(("Reference", T), ("Status", T), ("NumberOfGangs", N), ("SwitchFunction", T), ("HasLock", B),
            ("IsIlluminated", B), ("Legend", T))),
        new("Pset_ElectricDistributionBoardTypeCommon", ["IfcElectricDistributionBoard"], P(("Reference", T), ("Status", T))),
        new("Pset_ProtectiveDeviceTypeCommon", ["IfcProtectiveDevice"], P(("Reference", T), ("Status", T))),
        new("Pset_LightFixtureTypeCommon", ["IfcLightFixture"], P(("Reference", T), ("Status", T), ("NumberOfSources", N), ("TotalWattage", N), ("LightFixtureMountingType", T),
            ("LightFixturePlacingType", T), ("MaintenanceFactor", N), ("MaximumPlenumSensibleLoad", N), ("MaximumSpaceSensibleLoad", N), ("SensibleLoadToRadiant", N))),
        new("Pset_LampTypeCommon", ["IfcLamp"], P(("Reference", T), ("Status", T), ("ContributedLuminousFlux", N), ("LightEmitterNominalPower", N), ("LampMaintenanceFactor", N),
            ("LampBallastType", T), ("LampCompensationType", T), ("ColorAppearance", T), ("ColorTemperature", N), ("ColorRenderingIndex", N))),
        new("Pset_ElectricApplianceTypeCommon", ["IfcElectricAppliance"], P(("Reference", T), ("Status", T))),
        new("Pset_CommunicationsApplianceTypeCommon", ["IfcCommunicationsAppliance"], P(("Reference", T), ("Status", T))),
        new("Pset_AudioVisualApplianceTypeCommon", ["IfcAudioVisualAppliance"], P(("Reference", T), ("Status", T))),
        new("Pset_ElectricFlowStorageDeviceTypeCommon", ["IfcElectricFlowStorageDevice"], P(("Reference", T), ("Status", T), ("NominalSupplyVoltage", N), ("NominalFrequency", N),
            ("ConnectedConductorFunction", T), ("ShortCircuit3PoleMaximumState", N), ("ShortCircuit3PolePowerFactorMaximumState", N), ("ShortCircuit2PoleMinimumState", N),
            ("ShortCircuit2PolePowerFactorMinimumState", N), ("ShortCircuit1PoleMaximumState", N), ("ShortCircuit1PolePowerFactorMaximumState", N),
            ("ShortCircuit1PoleMinimumState", N), ("ShortCircuit1PolePowerFactorMinimumState", N), ("EarthFault1PoleMaximumState", N),
            ("EarthFault1PolePowerFactorMaximumState", N), ("EarthFault1PoleMinimumState", N), ("EarthFault1PolePowerFactorMinimumState", N),
            ("RadiativeFraction", N), ("ModuleCapacity", N), ("ModulesInParallel", N), ("ModulesInSeries", N))),
        new("Pset_SensorTypeCommon", ["IfcSensor"], P(("Reference", T), ("Status", T))),
        new("Pset_AlarmTypeCommon", ["IfcAlarm"], P(("Reference", T), ("Status", T))),
        new("Pset_UnitaryControlElementTypeCommon", ["IfcUnitaryControlElement"], P(("Reference", T), ("Status", T))),
        new("Pset_CableSegmentTypeCommon", ["IfcCableSegment"], P(("Reference", T), ("Status", T))),
        new("Pset_CableFittingTypeCommon", ["IfcCableFitting"], P(("Reference", T), ("Status", T))),
        new("Pset_CableCarrierSegmentTypeCommon", ["IfcCableCarrierSegment"], P(("Reference", T), ("Status", T))),
        new("Pset_CableCarrierFittingTypeCommon", ["IfcCableCarrierFitting"], P(("Reference", T), ("Status", T))),
        new("Pset_PipeSegmentTypeCommon", ["IfcPipeSegment"], P(("Reference", T), ("Status", T), ("WorkingPressure", N), ("NominalDiameter", L), ("InnerDiameter", L),
            ("OuterDiameter", L))),
        new("Pset_PipeFittingTypeCommon", ["IfcPipeFitting"], P(("Reference", T), ("Status", T), ("PressureClass", N), ("FittingLossFactor", N))),
        new("Pset_DuctSegmentTypeCommon", ["IfcDuctSegment"], P(("Reference", T), ("Status", T), ("Shape", T), ("WorkingPressure", N), ("LongitudinalSeam", T),
            ("NominalDiameterOrWidth", L), ("NominalHeight", L), ("Reinforcement", T), ("ReinforcementSpacing", L))),
        new("Pset_DuctFittingTypeCommon", ["IfcDuctFitting"], P(("Reference", T), ("Status", T), ("PressureClass", N))),
        // A material's own sets (IFC 4's Pset_Material…, docs/plan-buildup-tags.md): SI values, as IFC holds them (W/(m·K), kg/m³, Pa).
        new("Pset_MaterialCommon", [IfcClass.Material], P(("MolecularWeight", N), ("Porosity", N), ("MassDensity", N))),
        new("Pset_MaterialThermal", [IfcClass.Material], P(("SpecificHeatCapacity", N), ("BoilingPoint", N), ("FreezingPoint", N), ("ThermalConductivity", N))),
        new("Pset_MaterialHygroscopic", [IfcClass.Material], P(("UpperVaporResistanceFactor", N), ("LowerVaporResistanceFactor", N), ("IsothermalMoistureCapacity", N),
            ("VaporPermeability", N), ("MoistureDiffusivity", N))),
        new("Pset_MaterialMechanical", [IfcClass.Material], P(("DynamicViscosity", N), ("YoungModulus", N), ("ShearModulus", N), ("PoissonRatio", N), ("ThermalExpansionCoefficient", N))),
        new("Pset_MaterialConcrete", [IfcClass.Material], P(("CompressiveStrength", N), ("MaxAggregateSize", L), ("AdmixturesDescription", T), ("Workability", T),
            ("WaterImpermeability", T), ("ProtectivePoreRatio", N))),
        new("Pset_MaterialSteel", [IfcClass.Material], P(("YieldStress", N), ("UltimateStress", N), ("UltimateStrain", N), ("HardeningModule", N), ("ProportionalStress", N), ("PlasticStrain", N))),
        new("Pset_MaterialWood", [IfcClass.Material], P(("Species", T), ("StrengthGrade", T), ("AppearanceGrade", T), ("MoistureContent", N))),
    ];

    /// <summary>
    /// The IFC measure a material set's number is written as (IFC 4's types for these properties); a number not listed is an IfcReal.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> MaterialMeasures = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["MolecularWeight"] = "IFCMOLECULARWEIGHTMEASURE", ["Porosity"] = "IFCNORMALISEDRATIOMEASURE", ["MassDensity"] = "IFCMASSDENSITYMEASURE",
        ["SpecificHeatCapacity"] = "IFCSPECIFICHEATCAPACITYMEASURE", ["BoilingPoint"] = "IFCTHERMODYNAMICTEMPERATUREMEASURE", ["FreezingPoint"] = "IFCTHERMODYNAMICTEMPERATUREMEASURE",
        ["ThermalConductivity"] = "IFCTHERMALCONDUCTIVITYMEASURE",
        ["UpperVaporResistanceFactor"] = "IFCPOSITIVERATIOMEASURE", ["LowerVaporResistanceFactor"] = "IFCPOSITIVERATIOMEASURE",
        ["IsothermalMoistureCapacity"] = "IFCISOTHERMALMOISTURECAPACITYMEASURE", ["VaporPermeability"] = "IFCVAPORPERMEABILITYMEASURE", ["MoistureDiffusivity"] = "IFCMOISTUREDIFFUSIVITYMEASURE",
        ["DynamicViscosity"] = "IFCDYNAMICVISCOSITYMEASURE", ["YoungModulus"] = "IFCMODULUSOFELASTICITYMEASURE", ["ShearModulus"] = "IFCMODULUSOFELASTICITYMEASURE",
        ["PoissonRatio"] = "IFCPOSITIVERATIOMEASURE", ["ThermalExpansionCoefficient"] = "IFCTHERMALEXPANSIONCOEFFICIENTMEASURE",
        ["CompressiveStrength"] = "IFCPRESSUREMEASURE", ["ProtectivePoreRatio"] = "IFCNORMALISEDRATIOMEASURE",
        ["YieldStress"] = "IFCPRESSUREMEASURE", ["UltimateStress"] = "IFCPRESSUREMEASURE", ["UltimateStrain"] = "IFCPOSITIVERATIOMEASURE",
        ["HardeningModule"] = "IFCMODULUSOFELASTICITYMEASURE", ["ProportionalStress"] = "IFCPRESSUREMEASURE", ["PlasticStrain"] = "IFCPOSITIVERATIOMEASURE",
        ["MoistureContent"] = "IFCPOSITIVERATIOMEASURE",
    };

    /// <summary>Lapin's own sets, which only Lapin writes.</summary>
    public static readonly string[] Reserved = ["Lapin_Intent", "Lapin_Phase"];

    /// <summary>The set a material's own parameters are written to in IFC (the user's, not a standard one).</summary>
    public const string MaterialOwn = "Lapin_Material";

    /// <summary>The set the user's parameters go to when none is named.</summary>
    public const string Own = "Lapin_Parameters";

    public static bool IsStandard(string pset) => pset.StartsWith("Pset_", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a set applies to an entity of this class (an element's, or its type's: IfcDoorType takes Pset_DoorCommon).</summary>
    public static bool AppliesTo(Set set, string ifcClass) =>
        set.Classes.Any(c => c == ifcClass || c + "Type" == ifcClass || (c == "IfcCurtainWall" && ifcClass == "IfcCurtainWallType"));

    /// <summary>
    /// The set a parameter is written to (null: the user's own Lapin_Parameters)
    /// and, for a standard set, the kind its property is held as; or why it may not be written.
    /// </summary>
    public static (string? Pset, string? Kind) Check(string ifcClass, string? pset, string name)
    {
        var p = pset?.Trim();
        if (string.IsNullOrEmpty(p) || p == Own) return (null, null);
        if (IsStandard(p))
        {
            var set = All.FirstOrDefault(s => s.Name == p)
                ?? throw new CommandException($"„{p}” is not a standard property set Lapin knows; a set of your own must not start with „Pset_”.");
            if (!AppliesTo(set, ifcClass)) throw new CommandException($"{set.Name} is not for {ifcClass}.");
            return set.Properties.TryGetValue(name, out var kind)
                ? (set.Name, kind)
                : throw new CommandException($"{set.Name} has no property „{name}” ({string.Join(", ", set.Properties.Keys)}).");
        }
        if (p.StartsWith("Qto_", StringComparison.OrdinalIgnoreCase)) throw new CommandException("„Qto_” sets are IFC's quantities: Lapin computes them.");
        if (Reserved.Contains(p, StringComparer.OrdinalIgnoreCase) || p.StartsWith("Pset_Lapin", StringComparison.OrdinalIgnoreCase))
            throw new CommandException($"„{p}” is Lapin's own set: it cannot be written by hand.");
        return (p, null);
    }

    /// <summary>The table, for the interface (the assistant checks its proposals with it).</summary>
    public static JsonObject ToJson() => new()
    {
        ["own"] = Own,
        ["reserved"] = new JsonArray(Reserved.Select(r => (JsonNode)r).ToArray()),
        ["sets"] = new JsonArray(All.Select(s => (JsonNode)new JsonObject
        {
            ["name"] = s.Name,
            ["classes"] = new JsonArray(s.Classes.Select(c => (JsonNode)c).ToArray()),
            ["properties"] = new JsonObject(s.Properties.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))),
        }).ToArray()),
    };
}
