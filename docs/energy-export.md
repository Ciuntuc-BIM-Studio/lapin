# Energy model export (gbXML, EnergyPlus IDF)

GitHub issue #25, decisions 1440–1441. File → Export → Energy model… writes the project's rooms as a thermal model for
OpenStudio and EnergyPlus. Both formats are written after their public specifications with no dependency (the framework's
`XmlWriter` for gbXML, plain text for the IDF). Code: `engine/src/Modules/Architecture/Lapin.Architecture/Energy/`.

## What is built (`EnergyModel.Build`)

- **Spaces**: one per room (`IfcSpace`) with an outline; a room that is not closed keeps its last outline and is listed.
  A space runs from the room's floor (`Spatial.Base`) to the floor of the rooms above it when there are some (their base
  within 1 m over the room's top), else to its own height. So the floor between two storeys is one surface both share.
- **Walls (second-level space boundaries)**: each edge of the room's outline (and islands) is cut where what is across may
  change (other rooms' corners, walls' ends); each piece probes 1 cm into the wall (`PathCurve` projection against the wall's
  bands, straight or curved) and, past the wall's depth, the room across. Room across → `InteriorWall` (or `Air` across a
  room separation line), written once by the first room, its normal away from it; nothing across → `ExteriorWall`, or
  `UndergroundWall` when the wall's thermal case is `wallGround`. A room taller than its neighbour gets the rest as exterior.
- **Floors and roofs**: the room's outline intersected with each room below (`RegionBooleans`) is an `InteriorFloor`
  (first adjacent space the upper one, normal down); the rest is `SlabOnGrade` (a base slab, a floor whose case is
  `floorGround`, or the lowest rooms without a floor) or `RaisedFloor`. The top less the rooms above is a `Roof`.
- **Openings**: doors and windows of the piece's wall whose centre falls on it, at the hole's size, clipped to the surface.
  Windows (and doors with a g-value) take a window type from their data (U, g; indicative 1.3 / 0.6 otherwise); doors a
  one-layer construction of R = 1/U − Rsi − Rse (indicative U 2.0). Bare openings are `Air` openings (gbXML only).
- **Constructions**: from the wall's bands (ordered away from the room: outside first), the slab's section (floor: bottom
  up; over the room: top down), a roof's own layers (top down). λ as `Thermal` takes it (material, indicative by name, air
  layers by EN ISO 6946 Table 8, none → missing); ρ and c from the material's data, else indicative by the same name match
  (`EnergyModel.IndicativeMass`, EN ISO 10456 typical values); U with the case's Rsi/Rse (exterior wall `wall`, interior
  `wallUnheated`, roof `roof`, interior floor `floorUnheated`, ground `floorGround`, raised `floor`).
- **Check**: rooms not closed, surfaces without materials (no layers, no floor, nothing over), layers without λ, materials
  without ρ or c (IDF: Material:NoMass), indicative values used, windows in walls no room touches. No rooms blocks the export.

## gbXML (`GbXml`)

Root `version="0.37"`, SI units; Campus → Location (CADModelAzimuth = the base point's north angle, clockwise from true north
to +Y) → Building → BuildingStorey, Space (floor polygon, area, volume, CADObjectId = room id); Surfaces with
AdjacentSpaceId (first = the space the normal points away from), RectangularGeometry (azimuth, tilt, and corner/size for
rectangles), PlanarGeometry, Openings; Construction (U-value, LayerIds outside to inside), Layer (one material each),
Material (R, thickness, λ, ρ, c), WindowType (U, SHGC). Validated against the gbXML 5.12 and 6.01 XSDs with xmllint.

## IDF (`EnergyIdf`)

EnergyPlus 24.1: Version, Building (north axis), GlobalGeometryRules (UpperLeftCorner, Counterclockwise, World),
Site:Location when latitude and longitude are known (time zone from the longitude, indicative), Zone per space, Material /
Material:NoMass / Material:AirGap / WindowMaterial:SimpleGlazingSystem, Construction (and a reversed one per interior
construction), Construction:AirBoundary, BuildingSurface:Detailed and FenestrationSurface:Detailed. An interior surface is
written twice, once per zone, the second's vertices reversed, each naming the other. Geometry and constructions only:
schedules, loads, HVAC and the weather file are added in EnergyPlus or OpenStudio.

## Not done yet

Curved walls follow the room's chords; curtain walls are written as opaque walls; a floor or roof with an island is written
whole; a pitched roof over a room is a flat roof at the room's top with the roof's build-up; shading surfaces (balconies,
overhangs) are not written; reading simulation results back is not built. Not run in EnergyPlus or OpenStudio here (neither
is installed on the build machine): the files were checked against the schema (gbXML) and by tests.
