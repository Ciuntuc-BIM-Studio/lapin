# Earth berms and earth-sheltered houses (proposal)

Status: **proposed, nothing built** but stage B0 (06.12.2026, decision 1234). Written after filming the earth-house presentation (the earth module,
`docs/plan-earth-buildings.md`), where a house half sunk in a hill, its green roof running down into the ground, had to be
faked. This note says what the film needed, what was missing, and proposes how Lapin could do it natively. Values and
build-ups it would ship are indicative, as everything in the earth module is.

## 1. What the film showed, and how it was faked

The house: rammed-earth walls, a round front door, a flat or gently curved green roof, the ground banked against three
sides and over the roof's edge so that the roof reads as the hill continuing.

How it was made:

- **The berm**: terrain points placed by hand round the house, raised to the roof's eave so the terrain mesh climbs the walls.
  The terrain does not know the house: move the house and the hill stays; the terrain's triangles cut through the walls where the
  points were too sparse.
- **The roof flowing into the ground**: a flat roof in the `flat_green_extensive` style. The roof stops at its outline; its
  build-up (slab, insulation, screed, membrane, drainage, substrate) shows as a **striped rim** round the edge, where the real
  thing has the substrate continuing down the slope and the layers tucked under the berm.
- **The round door surround**: a Studio solid drawn by hand (a ring extruded through the wall), not a door type.
- **The camera**: Panorama and the video path were set by hand at each take, since a 3D view keeps one camera, not a list of
  named camera keys.

## 2. Gaps found

| # | Gap | What happened | Proposed fix |
|---|-----|---------------|--------------|
| G1 | No berm / earth-sheltered element | Terrain points by hand; the hill does not follow the house | A native berm (§3) |
| G2 | A green roof cannot continue into the ground | Striped build-up rim at the roof's edge | The berm's top surface takes the roof's top layers (§3, stage B2) |
| G3 | Round roofs and slabs | A circle given as two points with arcs was refused (*needs at least three corners*) and, through the scripting bridge, read as a roof that was not there; the convention for `arcs` (a rise in metres per edge, positive to the left of the edge's direction, not a DXF bulge) was nowhere in the command catalogue | **Done with this note**: a two-corner outline whose edges are arcs is now read as the circle or the lens it means (each half split at its middle into two corners), and a refused outline says what `arcs` is. See §5 |
| G4 | A round door surround | A Studio solid by hand | A door type option: an arched or round head and a surround profile following it (the joinery configurator, `docs/plan-views-and-joinery.md`) |
| G5 | Door and window types exist only after one is placed | The film's script could not pick "the round door" before placing a first door | Types made from the configurator without placing (a *New type* button in the type list; `architecture.createDoorType` / `createWindowType` like `createWallType`) |
| G6 | Saved camera keys | Panorama and the video were set by hand each take | A 3D view keeps named camera keys (position, target, lens, time of day) that Panorama, the video path and the render queue pick from |

## 3. The berm (G1, G2)

A **berm** is an element of the civil module (`civil`, beside terrains and gradings): a closed outline on the terrain, a crest
height, side slopes, and the elements it leans on.

- **Its shape**: from its outline (or a wall chain it hugs) up to its crest, then down at its side slope to meet the terrain,
  as a grading's slopes do (`Gradings.cs`). A berm hugging walls rises against them to a height relative to the wall (the eave,
  minus a margin for the damp-proof course); its inner face never cuts the walls.
- **Into the terrain**: the terrain is regraded by the berm as a grading regrades it (cut and fill quantities in
  `Lapin_EarthworkQuantities`), derived on every ask, so moving the house moves the hill.
- **A roof that continues into it** (G2): a roof edge can be marked *buried* (per edge, as overhangs are). On a buried edge the
  roof stops at its structure; its top layers (from the layer a style marks, the substrate by default) continue as the berm's
  top surface, the slope meeting the roof's surface at its edge with no step. The striped rim goes, since the build-up is
  tucked under the berm. The roof's quantities stop at the edge; the berm's substrate is counted with the berm.
- **Material and colour**: the top surface takes the greenery material; the berm's body earth fill. Diagram pastel draws the
  berm's top as greenery and its body as site.
- **IFC**: an `IfcEarthworksFill` (IFC 4.3) where the schema has it, else `IfcGeographicElement` TERRAIN; GlobalIds stable
  through regeneration.

## 4. Stages

| Stage | What | Size |
|-------|------|------|
| B0 | **Done**: round outlines from two arc corners for roofs and floors, and a clear refusal (G3) | small |
| B1 | The berm element: outline, crest, slopes, terrain regraded, quantities; the guide page and its scene | medium |
| B2 | Buried roof edges: the green roof's top layers continued as the berm's surface; no rim | medium |
| B3 | Door and window types without placing one (G5) | small |
| B4 | Round and arched door heads with a surround (G4) | medium |
| B5 | Named camera keys for Panorama, video and renders (G6) | small |

## 5. B0, done with this note

`architecture.addRoof` and `architecture.addSlab` (and the other outlines read through `ArcOutline.Check`) take `arcs`: one
rise per edge, in metres, edge *i* running from corner *i* to corner *i + 1*, positive bulging to the left of the way the edge
runs (outwards on a clockwise outline), 0 straight; never more than half the chord. A two-corner outline whose two edges both
rise is a circle (both rises half the chord) or a lens: it is read as four corners, each edge split at its middle with the
rise that keeps the same arc. A two-corner outline with a straight edge is refused, the message saying what `arcs` is.

## 6. Open questions, with recommendations

1. **Where does the berm live?** Civil (terrain, gradings) or the earth module? *Recommendation*: civil, since a berm serves any
   house (a basement's light well, a road's embankment); the earth module only links to it in its guide.
2. **Buried edge or a separate "green roof meets terrain" tool?** *Recommendation*: a per-edge *buried* flag on the roof, so a
   roof edited later keeps its berm; the berm finds buried edges by itself.
3. **Does the berm count as structure for the earth checks** (earth pressure on the walls)? *Recommendation*: not in B1; a
   later stage adds the lateral earth pressure as a load case on the walls it leans on, indicative (Rankine), with the user's
   soil values.
4. **IFC 4.3 classes** in an IFC 4 export? *Recommendation*: `IfcGeographicElement` TERRAIN with `Lapin_Intent` saying berm,
   so a round trip to Lapin rebuilds it; `IfcEarthworksFill` only when the export is IFC 4.3.
5. **Camera keys in the view or in the project?** *Recommendation*: in the 3D view (each view its own keys), with *Copy to view*.
