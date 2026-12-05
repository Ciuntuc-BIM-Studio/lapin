# Roof cut-outs (decision 1155)

A forum user: "I can't make a void in a roof for a balcony". A **roof cut-out** (German *Dacheinschnitt* or *Dachloggia*,
Archicad's and Revit's roof terrace) is a recessed balcony cut into a pitched roof: the roof is open over it, the balcony has
a floor, two cheek walls, a back wall with its door, and a guard at the front. In Lapin it is a third kind of roof opening,
beside the roof window and the dormer, kept on its roof, so it moves, turns, mirrors, copies, splits and goes to other
storeys with its roof as dormers do.

## Data

One entry of the roof's `openings` with `kind: "cutout"` (nothing else changes shape: no project upgrade):

| Field | Meaning | Default |
|---|---|---|
| `x`, `y` | the middle of the front line, in plan | where it was clicked |
| `width` | along the eave, outside to outside of the cheeks | 2.5 m |
| `depth` | in plan, from the front line up the slope to the back wall's face | 2.0 m |
| `front` | `setback` (the front where it was put, a strip of roof below it, the roof's cut face a parapet) or `eave` (the front on the eave line, the slope opened down to it) | `setback` |
| `floorMode` | `parapet` (the floor this far under the roof's top at the front line) or `level` (the floor's top this far over the top of the roof's storey) | `parapet` (`eave`: `level`) |
| `floorValue` | the parapet's height or the level | 1.0 m (`level`: 0) |
| `floorTypeId`, `floorThickness` | the balcony floor: a floor type's thickness and material, else its own thickness | none, 0.2 m |
| `fall` | the floor's fall towards the front, % | 1.5 |
| `wallTypeId`, `wallThickness` | the cheeks' (and the back wall's) type, else a thickness | none, 0.2 m |
| `backWall` | `wall` (a real IfcWall that takes doors and windows, kept by the cut-out) or `part` (built with the roof) | `wall` |
| `guard`, `guardHeight` | `railing`, `parapet` or `none`; its height over the floor | `railing`, 1.0 m |
| `railStyle` | the railing's design, the stairs' and balconies' (`bar`, `balusters`, `glass`, `cable`, `panel`) | `bar` |
| `flashing` | the covering returned over the cheeks' and parapet's tops | true |
| `covered` | how much of the depth, from the back, the roof still covers | 0 |

## What is built (engine)

- `RoofOpenings.Place` places a cut-out on the slope under its point; `RoofCutouts.Layout` works it out in the slope's
  frame (u along the eave, s up the slope in plan): the hole (the plan rectangle, s from 0 to depth − covered, on the
  plane), the floor's top at the back wall `zf`, its bottom at the front, the roof's top `zTop(s)`.
- The roof's covering, deck, custom layers, rafters, purlins and snow guards are cut by the hole (the same `Placed.Hole`
  roof windows use; a front on the eave is a notch in the plane's outline rather than a hole); the rafters cut stop on
  trimmers above and below it, as round a roof window. The framing schedule follows.
- The balcony's parts, each keyed by the cut-out's id (`cutout-floor:<id>`, `cutout-walls:<id>`, `cutout-parapet:<id>`,
  `cutout-railing:<id>`, `cutout-glass:<id>`, `cutout-flashing:<id>`, `cutout-backwall:<id>`) so their IFC GlobalIds are
  derived from it and stay while it is rebuilt.
- The back wall (`backWall: wall`): an IfcWall on the storey at the floor's level, its face on the back line, from the floor
  to the roof's underside, `roofTop: none`, linked by `roofCutout` (`{roofId, id}`); kept by `RoofCutouts.BackWalls` (a
  command follow-up): made, moved, resized and retyped with its cut-out after any command, taken away with it. Deleted by
  hand, the cut-out builds it as a part instead (`backWall: part`); its type changed by hand becomes the cut-out's.
- Refused with its reason: off a slope, past the slope's edges (150 mm, as other openings: hips, ridges, valleys, verges),
  over another opening, a floor over the roof at the front, under 1 m clear at the back wall; a note (not a refusal) under
  2 m.
- Quantities (`Lapin_RoofOpeningQuantities`): cut-outs counted, the balcony floor's area, the cheeks' and parapet's area,
  the railing's length; the covering's net area less the hole.
- IFC: the roof's covering, deck and layers are written cut (as round roof windows and dormers; with the export's opening
  voids on, a provision for void through the roof as for them); the parts are the roof's: the floor
  an IfcSlab FLOOR, the cheeks and a back wall part IfcWall, the parapet an IfcWall PARAPET, the railing an IfcRailing
  GUARDRAIL, the flashing an IfcCovering ROOFING; the back wall element an IfcWall of its own.
- `architecture.roofCutoutPreview` (a query): the section through the cut-out's middle, from the engine, for the
  configurator.

## Commands

`architecture.addRoofOpening {kind: "cutout", x, y, …fields}`, `architecture.updateRoofOpening {roofId, id, …fields}`,
`architecture.removeRoofOpening`, each one undo step; the back wall follows in the same step.

## Interface

- Architecture → Opening → In a roof → **Roof cut-out**: a click on a slope; the tool's Properties set the fields before.
- The roof's grips: its middle moves it, its sides resize its width, its back its depth.
- The roof's Properties list it beside the windows and dormers (width, depth); the Roof configurator's Openings tab opens
  its own settings with the engine's section, and a few presets.

## Tests

`RoofCutoutTests`: the covering's net area less the hole, the rafters cut and trimmed, the parts built, quantities, the back
wall made, moved with the roof, retyped, deleted into a part, gone with the cut-out; refusals; undo; GlobalIds stable when it
is resized; IFC export (void, IfcSlab, IfcWall, IfcRailing); gable, hip and shed roofs; split keeps it with its part.

## Left for later

- The gutter still runs across a cut-out at the eave; the eave's fascia is not returned round it.
- The roof over part of it is the main roof kept over the back (`covered`), not a roof of its own.
- Cheeks as real walls (they are the roof's parts, of the wall type's thickness); doors in the cheeks.
- Panels (the roofpanels module) treat a cut-out as a roof window's hole.
- The cut-out's own symbol in plan beyond its outline; a dimensioned plan of the balcony.
