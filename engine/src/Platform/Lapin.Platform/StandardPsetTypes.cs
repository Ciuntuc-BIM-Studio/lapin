namespace Lapin.Platform;

/// <summary>
/// The IFC data type of every property of the standard sets Lapin knows (<see cref="StandardPsets.All"/>), as IFC 4 ADD2 TC1's
/// property set definitions give it (the PSD-XML's PrimaryMeasureType / DataType, and an enumerated property's PEnum list):
/// github.com/buildingSMART/Standards-builds, IFC/RELEASE/IFC4/ADD2_TC1/HTML/psd/Pset_&lt;Name&gt;.xml, read on 18.12.2026 (the same
/// pages as standards.buildingsmart.org/IFC/RELEASE/IFC4/ADD2_TC1/HTML/). The IFC export writes a standard set's value as its
/// property's own type (an IfcInteger, an IfcPowerMeasure, an IfcPropertyEnumeratedValue for Status), Lapin's own sets and the
/// user's as before. Where IFC 4's PSD-XML gives no type (Pset_StairCommon's and Pset_RampCommon's ThermalTransmittance and
/// LoadBearing, Pset_RoofCommon's LoadBearing), the type every other Pset_…Common gives that property; the flow storage device's RadiativeFraction, ModuleCapacity,
/// ModulesInParallel and ModulesInSeries have none in IFC 4 and stay IfcReal. The properties IFC 4 does not define that Lapin held
/// (Pset_RoofCommon's ProjectedArea and TotalArea, IFC 2x3's; Pset_ChimneyCommon's AcousticRating) were removed from
/// <see cref="StandardPsets.All"/> on 18.12.2026; a project's values in them move to Lapin_Parameters (<see cref="PsetNotIfc4Upgrade"/>).
/// </summary>
public static class StandardPsetTypes
{
    /// <summary>A property's IFC type: <see cref="Measure"/> the defined type in STEP's capitals (IFCPOWERMEASURE), or, for an
    /// enumerated property, <see cref="Enumeration"/> the name of its IfcPropertyEnumeration (its values IfcLabels, <see cref="Values"/>).</summary>
    public sealed record DataType(string? Measure, string? Enumeration)
    {
        public IReadOnlyList<string> Values => Enumeration != null ? Enumerations[Enumeration] : [];
    }

    // Set → "Property:IfcType" or "Property:PEnum_…", in StandardPsets' order of properties.
    static readonly Dictionary<string, string> Table = new(StringComparer.Ordinal)
    {
        ["Pset_WallCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FireRating:IfcLabel Combustible:IfcBoolean SurfaceSpreadOfFlame:IfcLabel ThermalTransmittance:IfcThermalTransmittanceMeasure IsExternal:IfcBoolean ExtendToStructure:IfcBoolean LoadBearing:IfcBoolean Compartmentation:IfcBoolean",
        ["Pset_CurtainWallCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FireRating:IfcLabel Combustible:IfcBoolean SurfaceSpreadOfFlame:IfcLabel ThermalTransmittance:IfcThermalTransmittanceMeasure IsExternal:IfcBoolean",
        ["Pset_SlabCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FireRating:IfcLabel Combustible:IfcBoolean SurfaceSpreadOfFlame:IfcLabel ThermalTransmittance:IfcThermalTransmittanceMeasure IsExternal:IfcBoolean LoadBearing:IfcBoolean PitchAngle:IfcPlaneAngleMeasure Compartmentation:IfcBoolean",
        ["Pset_RoofCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FireRating:IfcLabel ThermalTransmittance:IfcThermalTransmittanceMeasure IsExternal:IfcBoolean LoadBearing:IfcBoolean",
        ["Pset_ColumnCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus Slope:IfcPlaneAngleMeasure Roll:IfcPlaneAngleMeasure IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure LoadBearing:IfcBoolean FireRating:IfcLabel",
        ["Pset_BeamCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus Span:IfcPositiveLengthMeasure Slope:IfcPlaneAngleMeasure Roll:IfcPlaneAngleMeasure IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure LoadBearing:IfcBoolean FireRating:IfcLabel",
        ["Pset_MemberCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus Span:IfcPositiveLengthMeasure Slope:IfcPlaneAngleMeasure Roll:IfcPlaneAngleMeasure IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure LoadBearing:IfcBoolean FireRating:IfcLabel",
        ["Pset_PlateCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FireRating:IfcLabel ThermalTransmittance:IfcThermalTransmittanceMeasure IsExternal:IfcBoolean LoadBearing:IfcBoolean",
        ["Pset_FootingCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus LoadBearing:IfcBoolean",
        ["Pset_PileCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus LoadBearing:IfcBoolean",
        ["Pset_DoorCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus FireRating:IfcLabel AcousticRating:IfcLabel SecurityRating:IfcLabel DurabilityRating:IfcLabel HygrothermalRating:IfcLabel WaterTightnessRating:IfcLabel MechanicalLoadRating:IfcLabel WindLoadRating:IfcLabel Infiltration:IfcVolumetricFlowRateMeasure IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure GlazingAreaFraction:IfcPositiveRatioMeasure HandicapAccessible:IfcBoolean FireExit:IfcBoolean HasDrive:IfcBoolean SelfClosing:IfcBoolean SmokeStop:IfcBoolean",
        ["Pset_WindowCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FireRating:IfcLabel SecurityRating:IfcLabel IsExternal:IfcBoolean Infiltration:IfcVolumetricFlowRateMeasure ThermalTransmittance:IfcThermalTransmittanceMeasure GlazingAreaFraction:IfcPositiveRatioMeasure HasSillExternal:IfcBoolean HasSillInternal:IfcBoolean HasDrive:IfcBoolean SmokeStop:IfcBoolean FireExit:IfcBoolean WaterTightnessRating:IfcLabel MechanicalLoadRating:IfcLabel WindLoadRating:IfcLabel",
        ["Pset_CoveringCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus AcousticRating:IfcLabel FlammabilityRating:IfcLabel FragilityRating:IfcLabel Combustible:IfcBoolean SurfaceSpreadOfFlame:IfcLabel Finish:IfcText IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure FireRating:IfcLabel",
        ["Pset_RailingCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus Height:IfcPositiveLengthMeasure Diameter:IfcPositiveLengthMeasure IsExternal:IfcBoolean",
        ["Pset_StairCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus NumberOfRiser:IfcCountMeasure NumberOfTreads:IfcCountMeasure RiserHeight:IfcPositiveLengthMeasure TreadLength:IfcPositiveLengthMeasure NosingLength:IfcLengthMeasure WalkingLineOffset:IfcPositiveLengthMeasure TreadLengthAtOffset:IfcPositiveLengthMeasure TreadLengthAtInnerSide:IfcPositiveLengthMeasure WaistThickness:IfcPositiveLengthMeasure RequiredHeadroom:IfcPositiveLengthMeasure HandicapAccessible:IfcBoolean HasNonSkidSurface:IfcBoolean IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure LoadBearing:IfcBoolean FireRating:IfcLabel FireExit:IfcBoolean",
        ["Pset_RampCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus RequiredHeadroom:IfcPositiveLengthMeasure RequiredSlope:IfcPlaneAngleMeasure HandicapAccessible:IfcBoolean HasNonSkidSurface:IfcBoolean IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure LoadBearing:IfcBoolean FireRating:IfcLabel FireExit:IfcBoolean",
        ["Pset_ChimneyCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus NumberOfDrafts:IfcCountMeasure FireRating:IfcLabel LoadBearing:IfcBoolean IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure",
        ["Pset_TransportElementCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus CapacityPeople:IfcCountMeasure CapacityWeight:IfcMassMeasure FireExit:IfcBoolean",
        ["Pset_TransportElementElevator"] = "FireFightingLift:IfcBoolean ClearWidth:IfcPositiveLengthMeasure ClearDepth:IfcPositiveLengthMeasure ClearHeight:IfcPositiveLengthMeasure",
        ["Pset_BuildingElementProxyCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus IsExternal:IfcBoolean ThermalTransmittance:IfcThermalTransmittanceMeasure LoadBearing:IfcBoolean FireRating:IfcLabel",
        ["Pset_SpaceCommon"] = "Reference:IfcIdentifier IsExternal:IfcBoolean GrossPlannedArea:IfcAreaMeasure NetPlannedArea:IfcAreaMeasure PubliclyAccessible:IfcBoolean HandicapAccessible:IfcBoolean",
        ["Pset_JunctionBoxTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus NumberOfGangs:IfcInteger ClearDepth:IfcPositiveLengthMeasure ShapeType:PEnum_JunctionBoxShapeType PlacingType:PEnum_JunctionBoxPlacingType MountingType:PEnum_JunctionBoxMountingType IsExternal:IfcBoolean IP_Code:IfcLabel",
        ["Pset_OutletTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus IsPluggableOutlet:IfcLogical NumberOfSockets:IfcInteger",
        ["Pset_SwitchingDeviceTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus NumberOfGangs:IfcInteger SwitchFunction:PEnum_SwitchFunctionType HasLock:IfcBoolean IsIlluminated:IfcBoolean Legend:IfcLabel",
        ["Pset_ElectricDistributionBoardTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_ProtectiveDeviceTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_LightFixtureTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus NumberOfSources:IfcInteger TotalWattage:IfcPowerMeasure LightFixtureMountingType:PEnum_LightFixtureMountingType LightFixturePlacingType:PEnum_LightFixturePlacingType MaintenanceFactor:IfcReal MaximumPlenumSensibleLoad:IfcPowerMeasure MaximumSpaceSensibleLoad:IfcPowerMeasure SensibleLoadToRadiant:IfcPositiveRatioMeasure",
        ["Pset_LampTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus ContributedLuminousFlux:IfcLuminousFluxMeasure LightEmitterNominalPower:IfcPowerMeasure LampMaintenanceFactor:IfcReal LampBallastType:PEnum_LampBallastType LampCompensationType:PEnum_LampCompensationType ColorAppearance:IfcLabel ColorTemperature:IfcThermodynamicTemperatureMeasure ColorRenderingIndex:IfcInteger",
        ["Pset_ElectricApplianceTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_CommunicationsApplianceTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_AudioVisualApplianceTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_ElectricFlowStorageDeviceTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus NominalSupplyVoltage:IfcElectricVoltageMeasure NominalFrequency:IfcFrequencyMeasure ConnectedConductorFunction:PEnum_ConductorFunctionEnum ShortCircuit3PoleMaximumState:IfcElectricCurrentMeasure ShortCircuit3PolePowerFactorMaximumState:IfcReal ShortCircuit2PoleMinimumState:IfcElectricCurrentMeasure ShortCircuit2PolePowerFactorMinimumState:IfcReal ShortCircuit1PoleMaximumState:IfcElectricCurrentMeasure ShortCircuit1PolePowerFactorMaximumState:IfcReal ShortCircuit1PoleMinimumState:IfcElectricCurrentMeasure ShortCircuit1PolePowerFactorMinimumState:IfcReal EarthFault1PoleMaximumState:IfcElectricCurrentMeasure EarthFault1PolePowerFactorMaximumState:IfcReal EarthFault1PoleMinimumState:IfcElectricCurrentMeasure EarthFault1PolePowerFactorMinimumState:IfcReal",
        ["Pset_SensorTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_AlarmTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_UnitaryControlElementTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_CableSegmentTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_CableFittingTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_CableCarrierSegmentTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_CableCarrierFittingTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus",
        ["Pset_PipeSegmentTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus WorkingPressure:IfcPressureMeasure NominalDiameter:IfcPositiveLengthMeasure InnerDiameter:IfcPositiveLengthMeasure OuterDiameter:IfcPositiveLengthMeasure",
        ["Pset_PipeFittingTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus PressureClass:IfcPressureMeasure FittingLossFactor:IfcReal",
        ["Pset_DuctSegmentTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus Shape:PEnum_DuctSegmentShape WorkingPressure:IfcPressureMeasure LongitudinalSeam:IfcText NominalDiameterOrWidth:IfcPositiveLengthMeasure NominalHeight:IfcPositiveLengthMeasure Reinforcement:IfcLabel ReinforcementSpacing:IfcPositiveLengthMeasure",
        ["Pset_DuctFittingTypeCommon"] = "Reference:IfcIdentifier Status:PEnum_ElementStatus PressureClass:IfcPressureMeasure",
        ["Pset_MaterialCommon"] = "MolecularWeight:IfcMolecularWeightMeasure Porosity:IfcNormalisedRatioMeasure MassDensity:IfcMassDensityMeasure",
        ["Pset_MaterialThermal"] = "SpecificHeatCapacity:IfcSpecificHeatCapacityMeasure BoilingPoint:IfcThermodynamicTemperatureMeasure FreezingPoint:IfcThermodynamicTemperatureMeasure ThermalConductivity:IfcThermalConductivityMeasure",
        ["Pset_MaterialHygroscopic"] = "UpperVaporResistanceFactor:IfcPositiveRatioMeasure LowerVaporResistanceFactor:IfcPositiveRatioMeasure IsothermalMoistureCapacity:IfcIsothermalMoistureCapacityMeasure VaporPermeability:IfcVaporPermeabilityMeasure MoistureDiffusivity:IfcMoistureDiffusivityMeasure",
        ["Pset_MaterialMechanical"] = "DynamicViscosity:IfcDynamicViscosityMeasure YoungModulus:IfcModulusOfElasticityMeasure ShearModulus:IfcModulusOfElasticityMeasure PoissonRatio:IfcPositiveRatioMeasure ThermalExpansionCoefficient:IfcThermalExpansionCoefficientMeasure",
        ["Pset_MaterialConcrete"] = "CompressiveStrength:IfcPressureMeasure MaxAggregateSize:IfcPositiveLengthMeasure AdmixturesDescription:IfcText Workability:IfcText WaterImpermeability:IfcText ProtectivePoreRatio:IfcNormalisedRatioMeasure",
        ["Pset_MaterialSteel"] = "YieldStress:IfcPressureMeasure UltimateStress:IfcPressureMeasure UltimateStrain:IfcPositiveRatioMeasure HardeningModule:IfcModulusOfElasticityMeasure ProportionalStress:IfcPressureMeasure PlasticStrain:IfcPositiveRatioMeasure",
        ["Pset_MaterialWood"] = "Species:IfcLabel StrengthGrade:IfcLabel AppearanceGrade:IfcLabel MoistureContent:IfcPositiveRatioMeasure",
    };

    /// <summary>IFC 4's enumerations (PEnum_…) the sets above use, each with its values in IFC's order (OTHER, NOTKNOWN and UNSET in each).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Enumerations = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["PEnum_ConductorFunctionEnum"] = ["PHASE_L1", "PHASE_L2", "PHASE_L3", "NEUTRAL", "PROTECTIVEEARTH", "PROTECTIVEEARTHNEUTRAL", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_DuctSegmentShape"] = ["FLATOVAL", "RECTANGULAR", "ROUND", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_ElementStatus"] = ["NEW", "EXISTING", "DEMOLISH", "TEMPORARY", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_JunctionBoxMountingType"] = ["FACENAIL", "SIDENAIL", "CUT_IN", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_JunctionBoxPlacingType"] = ["CEILING", "FLOOR", "WALL", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_JunctionBoxShapeType"] = ["RECTANGULAR", "ROUND", "SLOT", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_LampBallastType"] = ["CONVENTIONAL", "ELECTRONIC", "LOWLOSS", "OTHER", "RESISTOR", "NOTKNOWN", "UNSET"],
        ["PEnum_LampCompensationType"] = ["CAPACITIVE", "INDUCTIVE", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_LightFixtureMountingType"] = ["CABLESPANNED", "FREESTANDING", "POLE_SIDE", "POLE_TOP", "RECESSED", "SURFACE", "SUSPENDED", "TRACKMOUNTED", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_LightFixturePlacingType"] = ["CEILING", "FLOOR", "FURNITURE", "POLE", "WALL", "OTHER", "NOTKNOWN", "UNSET"],
        ["PEnum_SwitchFunctionType"] = ["ONOFFSWITCH", "INTERMEDIATESWITCH", "DOUBLETHROWSWITCH", "OTHER", "NOTKNOWN", "UNSET"],
    };

    static readonly Lazy<Dictionary<(string Set, string Property), DataType>> Types = new(() =>
    {
        var o = new Dictionary<(string, string), DataType>();
        foreach (var (set, row) in Table)
            foreach (var item in row.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var i = item.IndexOf(':');
                var (name, type) = (item[..i], item[(i + 1)..]);
                o[(set, name)] = type.StartsWith("PEnum_", StringComparison.Ordinal) ? new(null, type) : new(type.ToUpperInvariant(), null);
            }
        return o;
    });

    /// <summary>The IFC type of a standard set's property; null when the set is not one Lapin knows or IFC 4 gives the property none.</summary>
    public static DataType? Of(string set, string property) => Types.Value.GetValueOrDefault((set, property));

    /// <summary>Every set's table (for tests and the reader).</summary>
    public static IEnumerable<((string Set, string Property) Key, DataType Type)> All => Types.Value.Select(kv => (kv.Key, kv.Value));
}
