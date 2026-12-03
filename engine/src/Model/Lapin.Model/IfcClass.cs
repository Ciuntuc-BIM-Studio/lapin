namespace Lapin.Model;

/// <summary>The IFC4X3 entity names Lapin's model uses, spelled once.</summary>
public static class IfcClass
{
    // Spatial structure.
    public const string Project = "IfcProject";
    public const string Site = "IfcSite";
    public const string Building = "IfcBuilding";
    public const string BuildingStorey = "IfcBuildingStorey";
    /// <summary>A room: an area of a storey, bounded by walls or drawn, aggregated into its storey in IFC.</summary>
    public const string Space = "IfcSpace";

    // Elements and their types.
    public const string Wall = "IfcWall";
    public const string WallType = "IfcWallType";
    public const string Slab = "IfcSlab";
    public const string Roof = "IfcRoof";
    public const string Grid = "IfcGrid";
    public const string Annotation = "IfcAnnotation";
    public const string SlabType = "IfcSlabType";
    public const string Column = "IfcColumn";
    public const string ColumnType = "IfcColumnType";
    public const string Beam = "IfcBeam";
    public const string BeamType = "IfcBeamType";
    public const string Footing = "IfcFooting";
    public const string FootingType = "IfcFootingType";
    public const string Pile = "IfcPile";
    public const string PileType = "IfcPileType";
    public const string OpeningElement = "IfcOpeningElement";
    public const string Door = "IfcDoor";
    public const string DoorType = "IfcDoorType";
    public const string Window = "IfcWindow";
    public const string WindowType = "IfcWindowType";
    public const string Stair = "IfcStair";
    public const string StairType = "IfcStairType";
    public const string StairFlight = "IfcStairFlight";
    public const string Ramp = "IfcRamp";
    public const string RampType = "IfcRampType";
    public const string RampFlight = "IfcRampFlight";
    public const string GeographicElement = "IfcGeographicElement";
    public const string EarthworksCut = "IfcEarthworksCut";
    public const string Pavement = "IfcPavement";
    public const string BuildingElementProxy = "IfcBuildingElementProxy";

    // Materials.
    public const string Material = "IfcMaterial";
    public const string MaterialLayerSet = "IfcMaterialLayerSet";
    public const string MaterialLayerSetUsage = "IfcMaterialLayerSetUsage";

    // Relationships.
    public const string RelAggregates = "IfcRelAggregates";
    public const string RelContainedInSpatialStructure = "IfcRelContainedInSpatialStructure";
    public const string RelDefinesByType = "IfcRelDefinesByType";
    public const string RelAssociatesMaterial = "IfcRelAssociatesMaterial";
    public const string RelVoidsElement = "IfcRelVoidsElement";
    public const string RelFillsElement = "IfcRelFillsElement";
    public const string RelConnectsPathElements = "IfcRelConnectsPathElements";
    public const string RelInterferesElements = "IfcRelInterferesElements";
    public const string RelConnectsElements = "IfcRelConnectsElements";
}
