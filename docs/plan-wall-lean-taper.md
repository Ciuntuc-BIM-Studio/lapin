# Leaning and tapered native walls: plan

Asked on 25.11.2026 in in-app report #191 (how to make a wall of variable thickness at top and/or bottom or along its length, and a wall that is slanted, not 90° vertical).

**Order: 4 of 6** (angle lock, structural usage, level datums, leaning walls, national packs, 3D mouse).
**Status: L1 and L1b done (branch `feat/wall-lean`, 25.11.2026); L2 done (branch `feat/wall-taper`, 25.11.2026); L3–L4 not started. L3 designed in detail on 02.12.2026 (below, "L3 in detail"), awaiting the user's answers.**

**03.12.2026 (decision 1060): `docs/plan-tapered-walls.md` takes L3 further after forum 336's second message (Archicad's trapezoid and polygonal walls). It replaces L3's questions, corrects L3's IFC export (IFC 4.3: a wall of changing thickness has no `IfcMaterialLayerSetUsage`), makes the taper follow the kept reference line (`plumbFace: centre` new) and adds the four-corner wall (L3g) and Archicad (L3h).**

**Forum 336** (01.12.2026, an Italian user): "variable-thickness walls, very important for historic buildings". That is L3, the thickness changing along the wall's length (`thicknessEnd`). Old masonry walls thin or thicken from one corner to the next, and a survey gives an outline, not a constant thickness. So L3 now comes before L4, and it has a section of its own on surveyed walls (L3f).

## What exists today

- `Lapin.Architecture/Walls.cs` (`Geometry`, `LayoutOf`, `Section`/`Band`, `Frame` → `JoinWall`) builds every layer as `Prism.ExtrudeFootprint(footprint, z, h)`: strictly vertical. Band edges `From`/`To` are constant offsets from the axis. Joins (`Joins.EndsOf`, `LayerCorners`, `LayerCrossings`, `NodeFill`), extents (`LayerExtents`), end wraps (`WallEndWraps`, decision 862), zones, sweeps, roof/attach tops (`WallTops.Profile`, `topProfile`, decision 372) and openings (`Openings.Cutters` on a `WallFrame`) all assume that 2D footprint and vertical extrusion.
- Workarounds today: Studio solids (`WallsFromSolids` cannot turn them back into walls: it fits a plan rectangle); Civil's `BatteredWalls.cs` / `LapinRetainingWall` (plan-wing-walls S1–S4): front and back batters n:1, crown and base thickness, warped faces, exact IFC; unlayered, not a host for doors and windows. Wall by profile shapes only the top edge.
- IFC export writes IfcWall with a Brep per layer, `IfcMaterialLayerSetUsage` (AXIS2) and the attributes carried in `Lapin_Intent` (`IntentProperties` walks `e.Attrs`). The import does not read oblique extrusions, so such walls stay references (fidelity gate).

## Design

One idea serves all stages: a band edge becomes a function of height, `y(z) = y0·s + z·k`.

- **L1, lean.** An affine map `(x,y,z) → (x, y/cosθ + z·tanθ, z)` in the wall frame. Faces stay planes, layers keep their normal thickness, every horizontal section is a translated copy of the base footprint, the vertical height H stays the storey's.
  - New attributes on the wall (default on the type): `lean` (degrees from vertical, + towards the left face) and `leanFrom` (`base` | `top` | `axis`; default `base`: the wall stays on its footing or slab edge).
  - Build the layout at z0 and at z1 (joins computed on both levels, the other wall's frame also moved); each band piece is a loft between two footprints with the same vertices (`Lofts`/`SolidBuilder`), not `ExtrudeFootprint`. A vertical wall (lean 0) keeps the prism path and gives byte-identical output (a gate test).
  - Corner joins between two leaning walls: each corner trace is the line where two face planes meet, linear in z, so the loft is exact.
  - Openings: `openingCut` = `wall` (default: the cutter box goes through the same affine map, jambs lean in the wall's plane, sill and head stay level) or `vertical` (a plumb box). Joinery 3D placement follows the same matrix; a lintel or sill follows its opening.
  - Stage 1 refuses with a `Problem`, not silently: curved walls, `topProfile`, attach-to-roof or slab, layer extents that extend up or down, end wraps. Each comes back in L4.
- **L2, taper bottom to top.** `thicknessTop`, one face plumb (`plumbFace`, the user's answer of 25.11.2026 below; no per-face angles). Finish and other non-core layers keep their thickness and follow their face; the core (or a chosen `taperLayer`, any layer selectable) takes the difference. Zones taper with the core; the end faces of mitred joins become ruled (triangulated, allowed by the kernel).
- **L3, taper along the length.** `thicknessEnd`. Face lines are no longer parallel to the axis, so `JoinWall` must carry a face line per end and the join solver must use general lines. This touches every join suite. The design is in "L3 in detail" below.
- **L4.** Lift the L1 refusals: roof/attach tops, `topProfile`, extents, wraps, sweeps. A curved leaning wall (a conical surface) later, with the exact tessellation from `Chords`.
- Retaining walls: Civil's `LapinRetainingWall` stays for footings, keys and warps; the native leaning wall serves buildings (and gets doors and windows). Both.
- GlobalIds unchanged (only attributes are added); missing means 0, so no `IProjectUpgrade`; each command is one undo step. Rooms: the boundary is taken at the floor.

## IFC

- A leaning wall (lean only) exports as IfcWall, PredefinedType from its type, Axis kept; the body is a SweptSolid `IfcExtrudedAreaSolid` with an oblique `ExtrudedDirection` (exact, best read by Revit and ArchiCAD); a Brep stays the fallback when joins make the ends irregular. `IfcMaterialLayerSetUsage` stays, thicknesses measured normal to the faces.
- Taper: a Brep, the `IfcMaterialLayerSetUsage` with the nominal (base) layers, the attributes in `Lapin_Intent`. **Not `IfcMaterialLayerWithOffsets`** (checked against the specification, 25.11.2026): its OffsetDirection (AXIS3 or AXIS1, never the layer set's direction) and OffsetValues[1..2] move a layer's *edges* at the start and end of its extrusion (the spec's example: an insulation layer running 100 mm past the top of the wall, OffsetValues = (0, 100)), with ReferenceExtent required on the usage. It says where a layer starts and stops, not that its thickness changes, so a reader would take a tapered core for a core stopping short of the top. It fits Lapin's layer extents (`LayerExtents`, a layer short of or past the wall's top or base) instead, a separate piece of work. Same conclusion as plan-floor-slopes for sculpted floor layers.
- `lean`, `thicknessTop`, `thicknessEnd` travel in `Lapin_Intent`. For L3's export and import, see "L3 in detail".
- Import (L1b): read an IfcWall SweptSolid with an oblique direction and a layer set as a native leaning wall; it must pass `RecognitionFidelity` (1 mm / 0.5 %), otherwise it stays a reference.

## UI and drawings

- Wall properties: a "Lean" angle field with a ratio display n:1 for civil users; L2 adds "Thickness at top" and "Layer that tapers". Multi-select through `element.update {ids}`; the same defaults on the type in `WallTypesDialog`; the wall tool's option bar gets "Lean". A section-view grip to drag the lean comes later.
- One `VisibilityGraphics` resolver: plan cut = the footprint at cut height, translated by `cut·tanθ`; the base line drawn below and the top edge overhead when outside the cut; openings' plan gaps at cut height. Sections and 3D cut the real solids; elevations show the true sloping faces.
- Quantities (`Walls.Quantities`): Width is the nominal normal thickness, Height is vertical; GrossSideArea and NetSideArea per face (L·H/cosθ); Volume from the solids; finishes' and paint areas per real face; formwork (Construction) the leaning faces with their true areas.

## Tests first (new specification; docs/transfer.md has none for this)

`WallLeanTests`: a 5 m × 3 m wall at 10° with 0.3 m (volume, face area, top edge offset 3·tan10°); vertical identical to today vertex for vertex; an L corner of two leaning walls and one leaning plus one vertical (traces on the plane intersections, no gap or overlap: manifold union volume); a layered type keeps each layer's normal thickness; a door with `wall` and with `vertical` cut (volume removed, sill level); plan cut translated; IFC round trip (an oblique extrusion read back native, same GlobalIds; a gate fail means a reference); each refused combination names its problem; undo is one step. L2: `WallTaperTests` (core absorbs, finishes constant, one face plumb, another layer tapering, zones, corners with a plumb, a leaning and a tapered wall, door, plan, type and own values, refusals, one undo step, IFC round trip with the nominal layers and no `IfcMaterialLayerWithOffsets`, see IFC).

## Risks

The dense join code computed at two levels can give different piece topologies (loft only when vertex counts match, otherwise split by height bands); roof and attach cuts after the map; loft performance on big models (keep the prism path at lean 0); hosted families (sweeps, skirtings, curtain walls) on a leaning host; snapping and temporary dimensions measure at the base.

## Stages

| Stage | Content | Effort | Status |
|---|---|---|---|
| L1 | Lean, straight walls: layers, joins, openings, plan, quantities, IFC export; guide (walls.md EN and RO), scene `wall-lean`, strings, catalogue | L | Done |
| L1b | IFC import of oblique walls | M | Done |
| L2 | Bottom/top taper, one face plumb, the core absorbs | M–L | Done |
| L3a | Data (`thicknessEnd`), the taper worked out along the length, `JoinWall` and `WallJoins` with general face lines | M | Not started |
| L3b | The wall's layout: layer corners, crossings, nodes, wraps, extents, zones on sloped band edges; plan; 3D (vertical prisms) | L | Not started |
| L3c | Consumers of a constant thickness: openings, rooms, faces and finishes, skirtings, sweeps, strip footings, MEP sleeves; quantities | M | Not started |
| L3d | IFC export (trapezoid extrusion, nominal layers, Lapin_Intent) and import (a wedge wall back native through the fidelity gate) | M | Not started |
| L3e | UI, strings in every language, guide (walls.md EN and RO), scene `wall-taper-along`, catalogue | S | Not started |
| L3f | Surveyed walls: a chain of wedge walls from a polyline with a thickness per vertex, and "Walls from outline" fitting a survey's closed outline | M | Not started |
| L4 | Lift the L1 refusals | M | Not started |
| L4b | Combinations: `thicknessEnd` with `lean` or `thicknessTop`; curved walls of varying thickness | M–L | Later |

### What L1 and L1b are (25.11.2026)

- `WallLean.cs`: `lean`, `leanFrom` (`base`, `top`, `axis` = mid-height), `openingCut` (`wall`, `vertical`) on a wall and on its type (the wall's wins); `Refusal` names what stage 1 does not lean (curved, `topProfile`, a roof top or attach, layer extents, wrapped ends; layers going on into the floors were refused until GitHub issue #205 and now lean with the wall, `Walls.Extensions` lofting each piece between the base's and the top's layouts carried on past them), which then stands plumb with that problem. `WallLean.At(z)` puts a level in force: every leaning wall's `Walls.Section` is then its bands as they are at that height (each edge `y/cosθ + (z − pivot)·tanθ`), so `LayoutOf` and the joins give the layout there.
- `WallsLean.cs` (`Walls.LeanGeometry`): the layout at the base and at the top, each band's pieces matched vertex for vertex (the top's turned to the base's start) and lofted (`WallLean.Loft`: planar sides where the corners are on a plane, else two triangles); zones and height pieces cut from the same lofts (the vertices move linearly up). A plumb wall joined to a leaning one is lofted too (its end follows the other's face); a wall touching none is built as before (byte-identical, a gate test). Openings, lintels and bare openings' linings: the plumb wall's leaned by the wall's map (the hole is the same whichever way the door stands); doors and windows lean with the wall or stand plumb (`WallLean.Follow`). Plan: the cut at the plan's height, the base line seen below and the top edge overhead on the sides outside the cut. Quantities: side areas / cosθ, Width the normal thickness, Height vertical. `Envelope` leaned.
- IFC: `IfcSweep.Direction` (oblique `ExtrudedDirection`) and `LeaningWallBodies` write a one-layer leaning wall as an oblique `IfcExtrudedAreaSolid` where it is the body (else the B-rep); `lean` in Lapin_Intent. L1b: `ForeignElements.Wall` reads a slanted prism swept straight across its footprint as a leaning wall (normal thickness = horizontal · cosθ), through the fidelity gate; a prism swept along the wall stays a reference.
- Not yet: room boundaries use the wall's base footprint at its normal thickness (a few mm off the floor's true one at a steep lean); hosted sweeps, skirtings and curtain walls on a leaning host; snapping and temporary dimensions measure at the base; the wall tool's option bar has Lean, Lean from and the openings (UI, 25.11.2026, `useWallSlantPrefs`).

### What L2 is (25.11.2026)

- `WallTaper.cs`: `thicknessTop` (metres, 0.01–10), `plumbFace` (`first`: the first layer's face, the wall's right as drawn and usually its exterior, the default; `last`), `taperLayer` (a layer's index from the first, 0; empty: the core) on a wall and on its type (the wall's wins). The base keeps the layers' thickness; the leaning face moves by (top − base)·h/H; the layers between the plumb face and the tapering one stay plumb, those beyond lean with the other face, each its normal thickness (horizontally t/cosφ); the tapering layer takes what is left, refused (a problem, the wall keeping its thickness) when that is under 10 mm at its base or top, or when the layer asked for does not exist (the core then tapers). Same refusals as L1 (`WallLean.Refusal`, worded for a taper); a tapered wall ignores its lean, with a problem. `WallLean.Sectioned` gives the tapered bands at the level in force, so `WallsLean.LeanGeometry` lofts it as it does a leaning wall, zones included; `WallLean.Loft` splits a twisted side on the diagonal through its lowest corner, so two walls sharing a mitre split it alike.
- Openings: the frame is the wall's widest section (`Openings.FrameOf`), so every hole goes right through; doors and windows on the wall's middle at their mid-height (`WallTaper.Follow`); lintels intersected with the tapering core. Plan: the cut at the plan's height, the leaning face's base line below (thinning) or its top edge overhead (thickening). Quantities: Width the mean thickness, each layer its normal thickness, the tapering one its mean; GrossSideArea the elevation's. `Envelope` lofted.
- UI: Thickness at top, Face that stays plumb, Layer that tapers in a wall's properties (several walls, `element.update`) and in Wall types (`WallTaperFields.tsx`); guide (Walls → A tapered wall), scene `wall-taper`. Tests: `WallTaperTests` (13).
- Not yet: reveals and bay-window dressings of a tapered wall's openings are set against its widest section; room boundaries use the base; the wall tool's option bar has Thickness at top too; a tapered wall from another program's IFC stays a reference (only Lapin's own come back native, through Lapin_Intent).

## L3 in detail (02.12.2026)

Read against the code on main: `WallJoins.cs` (`JoinWall`, `EndCut`, `Laid.Face`, `CutBy`, `Outline`), `PathJoins.cs` (`Joins.EndsOf`, `NodeOf`, `Fan`), `Walls.cs` (`Frame`, `LayoutOf`, `Footprints`, `LayerCorner`, `LayerCrossings`, `NodeEdges`, `NodeFill`), `WallTaper.cs`, `WallLean.cs`, `WallsLean.cs`, `Openings.cs` (`WallFrame`, `FrameOf`, `Cutter`), `ForeignElements.cs` (`Wall`).

### What makes L3 different from L2

- L2 moves a band edge with height: `y(h) = y0 + k·h`. L3 moves it along the axis: `y(x) = y0 + k·x`. The algebra is the same, so `WallTaper.Build` can do both. It already orders the bands from the plumb face, keeps the other layers' normal thickness (horizontally `t/cosφ`) and refuses a tapering layer under 10 mm. Its "per metre up" becomes "per metre along", and the height becomes the length.
- Faces stay **vertical planes**. A wedge wall with no lean and no top taper is still a set of vertical prisms over trapezoid footprints: `Prism.ExtrudeFootprint` serves, with no loft. This is the cheap part.
- The expensive part is plan geometry. Every piece of join code assumes that a band edge is a line parallel to the wall's own axis. `WallJoins.Laid.Face(y)` is `new Line(Start + Left·y, Along)`. `CutBy` follows `new Line(joint + Left·y, Along)`. `Walls.LayerCorner` uses `Mine(y) = start + left·y` and `Theirs(y) = os + od.Perp·y`, both along their axes. `Footprints` puts the corners at `P(x, band.From)`. `Openings.WallFrame` holds a constant `YMin`/`YMax`. All of these must take a general line.

### Data

- **`thicknessEnd`** (metres, 0.01–10; the wall's own, never its type's, since a type has no length): the total thickness at the wall's end point. The start keeps the thickness its layers give, the type's or the wall's own `thickness`. Absent, or equal to the start's thickness, nothing changes and the wall is the prism it was. This is a gate test, byte for byte.
- **Which face stays straight:** reuse L2's `plumbFace` (`first` | `last`, default `first`, the wall's right as drawn and usually its exterior). For a wedge it means the face that stays on its drawn line. One attribute answers "which face is the reference" for both tapers, and with both set the moving face is still a plane (see L4b). The UI labels it "Face that stays as drawn". **Recommended** over a second attribute (`straightFace`); question 1.
- **Which layer absorbs:** reuse `taperLayer` (default the core). Finishes keep their normal thickness and follow their face. Layers between the straight face and the tapering layer stay parallel to the axis. Those beyond it run parallel to the slanted face. These are L2's rules turned on their side.
- `WallTaper.Taper` gains an axis: `Up` (L2) or `Along` (L3). `Taper.At(bands, x)` gives the bands at a point of the axis, and `Taper.Edge(i, side)` gives a band edge as a plan line (a point at x = 0 and its slope `k`). A wall with both `thicknessTop` and `thicknessEnd` is refused in L3 with a problem (the end taper is ignored) and comes in L4b.
- The axis stays where the wall was drawn. With `plumbFace: first` and the axis on the first face (the usual "right" reference line), the reference line stays exact. With the axis on the centre, the axis is no longer the middle of the wall at its end. That is accepted: the axis is the drawing's reference, not the wall's middle (as for any off-centre usage).
- Refusals, as in L2 (`WallLean.Refusal`, worded for a wedge): curved walls (L4b), a lean or a top taper together with it (L4b), a tapering layer under 10 mm at either end. Not refused, unlike L1/L2: roof and attach tops, `topProfile`, layer extents and end wraps. A wedge's faces are vertical, so a top cut along the axis profile still works (it is level across the thickness, as today). That is one reason L3 is less constrained than L1 and L2.
- GlobalIds unchanged, missing means 0, no `IProjectUpgrade`, each command one undo step.

### Joins: general face lines

- **`JoinWall`** gains `YMinEnd` and `YMaxEnd` (nullable; null means the same as at the start). `Thickness` stays the start's. Add `ThicknessAt(x)` and a face line per side: through `(0, YMin)` and `(L, YMinEnd)` in the axis frame. `Walls.Frame` fills them from the taper.
- **`WallJoins.Laid`:** `Face(y)` becomes `Face(side)`, a `Line` whose direction is the face's own and not `Along`. `FaceNear`, `FaceAwayFrom` and `Lateral` keep their meaning (the side is still taken from the axis). In `CutBy`, `Reach(y)` follows the wall's own face line on that side, not a parallel through the joint. `EndCut` keeps its meaning (each face's reach past the tip, measured along the axis). `Outline` puts each corner at the face's y at that x, so a wedge's outline is a general quadrilateral and `Rectangular` is false.
- Butt corner, mitre and T then need no new cases. `Line.Meet` is already general. The mitre's diagonal joins the meet of the inner faces to the meet of the outer faces. A T's ending wall stops on the crossed wall's slanted face. In line (`EndToEnd`): both walls still stop square halfway. Where the thicknesses at the joint differ, the step stays visible. That is right for a chain of wedges only when they agree, which is what L3f's chain does.
- **Gate:** a wall with no `thicknessEnd` takes exactly today's path. The 26 cases of `WallJoinTests` (ported from the old Lapin, transfer.md) must pass unchanged. New wedge cases go in a separate `WallJoinWedgeTests`.
- **Layers at joins (`Walls.cs`):** `LayerCorner`'s `Mine(y)` and `Theirs(y)` become band edge lines from both walls' tapers, and `ReachTo` meets two general lines. `TeeStop` and `CornerEdges` pick edges by index (unchanged) and then use the edge lines. `LayerCrossings`' `Cutter` lines come from the other wall's edge lines. `NodeEdges` and `NodeFill` (nodes of three walls or more) use the same edges. `Joins.Fan` falls back as today. `WallEndWraps` turns the finish round the free end of the slanted face. `LayerExtents` reaches are along the axis, unchanged.
- **Footprints:** `P(x, band.From)` becomes `P(x, band.FromAt(x))` at both ends. A crossing gap still cuts the footprint between two lines (`Pieces`), now non-parallel. Zones (`WallZones`) are cut by height and taper with the core, so nothing changes there.

### Openings on a wedge

- **The frame:** `Openings.FrameOf(m, wall, along)` returns the wall's local thickness over the opening's width. `YMin`/`YMax` are the outermost faces over `[along − w/2, along + w/2]`, so the cutter box goes right through. Tapered walls already widen the frame this way (L2, `Taper.Envelope`).
- **The door or window:** it stands parallel to the **straight face**, set back from it as on a plumb wall (`WallTaper.Follow`'s move, along x instead of up). Most fills are set from the exterior, which is the straight face by default. **Recommended**; question 3 offers the alternative, centred on the local thickness and turned to its bisector.
- **Linings and reveals:** on the slanted side, the jamb reveals differ in depth by `w·tanφ` (about 13 mm for a 1 m window at 1:75). Stage L3c draws the reveal surfaces to the slanted face (ruled quads). Lintels are intersected with the tapering core, as in L2.
- `CheckFits` measures along the axis, unchanged. Bay windows and dressings take the local thickness at the opening's middle.

### Plan, sections, quantities

- **Plan cut:** the trapezoid footprints from `LayoutOf`. One `VisibilityGraphics` resolver serves plan, sections and 3D. Hatches follow the band polygons. Temporary dimensions show both end thicknesses.
- **Sections and elevations:** these cut the real prisms. A section across the wall shows the local thickness.
- **Quantities (`Walls.Quantities`):**
  - Width: the mean thickness, as L2 does. Add `ThicknessStart` and `ThicknessEnd` in a new `Lapin_WallQuantities` set.
  - Each layer: its normal thickness, the tapering one its mean.
  - Length: the axis length.
  - Side areas: the straight face `L·H`, the slanted face `L·H/cosφ`.
  - Volume: from the solids.
  - Finish and paint areas: per real face (`Faces.cs`).
- **Rooms:** `RoomBounds` and `RoomScopes` read the wall faces (they use `YMin`/`YMax` today). They take the face lines instead, so a room against a wedge wall gets its true area. This matters for historic surveys, so it is in L3c, not later.
- **Other readers of a constant thickness:** `grep YMin|YMax` finds about 40 files. Each in turn gets a `Walls.FaceLines(wall)` or `Walls.ThicknessAt(wall, x)` helper:
  - Architecture: `Faces`, `FinishZones`, `OpeningReferences`, `ThroughOpenings`, `Skirtings`, `WallLines`, `WallFillets`, `WallEndWraps`, `Sunshades`, `WindowSills`, `BareOpenings`.
  - Structure: `Foundations` (a strip footing under a wedge wall follows it) and `Analytical` (the mean thickness).
  - MEP: `Sleeves` and `Provisions`.
  - Platform: `RoomBounds` and `AcrossSections`.
  
  A reader not yet changed takes the start thickness and logs nothing. Each is listed in history as it is done.

### IFC

- **Export:** IfcWall, Axis kept. The body of a wedge wall (vertical faces) is an **`IfcExtrudedAreaSolid` of an `IfcArbitraryClosedProfileDef`** (the trapezoid, or its outline as the joins cut it), per layer as today. This is exact and read by every viewer. It is not a Brep, since nothing in the shape needs one. `IfcMaterialLayerSetUsage` with the **nominal (start) layers**, as L2 decided. `IfcMaterialLayerWithOffsets` is still not used: it moves a layer's edges, it does not vary its thickness (see IFC above). `thicknessEnd`, `plumbFace` and `taperLayer` go in `Lapin_Intent`. `Qto_WallBaseQuantities.Width` is the mean thickness.
- **Import:**
  - **Today:** a foreign wedge wall is skipped by `ForeignElements.Wall` ("a wall whose footprint has no two long parallel sides"), so it stays a reference.
  - **L3d:** a vertical prism whose plan is a quadrilateral reads as a native wedge wall when:
    - it has two long sides at most 20° apart, and short ends;
    - the axis given by the file (`Axis` rep) is parallel to one long side, or the straighter side is taken when it has none;
    - its layers (if any) add up to its thickness at one end.
  
  The axis goes on that side, `plumbFace` on it, `thicknessEnd` from the other end. The result must pass **`RecognitionFidelity`** (1 mm / 0.5 %) like any recognised element, or it stays a reference. Nothing of Lapin's own is added (standing principle). Lapin's own wedge walls come back through `Lapin_Intent` with their GlobalIds.

### Curved walls

A curved wall of varying thickness has a face that is no longer an arc (a spiral in plan when the thickness changes linearly along the arc). Recommended: **later (L4b)**. It needs the arc joins' general offset curves, tessellated by `Chords` (one rule for every curve). Surveyed historic walls are almost always polygonal anyway. L3 refuses it with a problem.

### Historic buildings: surveyed walls

The forum's case is a building measured on site, often from a point cloud or a surveyor's DXF. Its walls thicken and thin from corner to corner, and their two faces are not parallel. There are two ways to model them.

- **A. Chains of wedge walls (L3 + L3f).** Each straight run of a surveyed wall becomes a native wall with `thicknessEnd`. Consecutive runs join in line (or at a corner) with equal thicknesses at the joint, so the face is continuous. Everything native stays: layers (plaster over masonry), joins, doors and windows, rooms, quantities, IFC with layers, phases (existing/demolished). L3f adds two tools:
  - **Wall chain with thicknesses:** draw along the straight face, typing (or snapping) the thickness at each vertex.
  - **Walls from outline:** pick a closed polyline (a survey DXF's wall hatch boundary, or traced over a point cloud's plan section). Lapin fits a chain of wedge walls with the axis on the longer, straighter face, splitting where a side bends by more than a tolerance (default 1 mm deviation). The fitted chain must stay within the fidelity gate's 1 mm of the outline. What does not fit (a pier, a rounded jamb) is reported and left as an outline.
  
  `WallsFromSolids` gets the same wedge fit (it fits a plan rectangle today).
- **B. A free-footprint wall.** An IfcWall whose plan is any polygon, with layers as offsets inward from the outline. No axis means no joins (joins need an axis and faces), no hosted doors (the frame needs an axis), and no `IfcMaterialLayerSetUsage` (no reference axis): it would be a Studio solid with a wall's class. Lapin already has that path: a Studio extrusion classified IfcWall, or a DXF outline extruded.

**Recommendation: A.** It keeps every native behaviour and costs L3 plus one M stage, and the polygon case is covered by B's existing paths for the rare piece that is neither straight nor wedge-shaped. Question 5.

### Tests first (new specification; transfer.md has none)

- **`WallWedgeTests`:**
  - A 5 m wall from 0.6 m to 0.4 m, core absorbing: volume, both face lengths, footprint corners. The other face is straight (`plumbFace` both ways).
  - Another layer tapers. A finish keeps its normal thickness on the slanted face (horizontal `t/cosφ`).
  - A tapering layer under 10 mm is refused with its problem.
  - No `thicknessEnd` is byte-identical to today, vertex for vertex.
  - Combined with `thicknessTop` or `lean`: refused, with a problem.
  - Curved: refused.
  - One undo step.
- **`WallJoinWedgeTests`** (solver, `WallJoins.Compute`):
  - Butt L with the wedge running through, and with it stopping.
  - Mitre L whose diagonal is on the face-line meets.
  - T into a wedge's slanted face, and a wedge ending on a plain wall.
  - X with a wedge.
  - In line with equal thickness at the joint (faces continuous) and with unequal (a step).
  - A cut that would eat the wedge is refused.
- **Layered joins:** an L of two layered wedge walls (finishes turn the corner unbroken, cores as the style says). A T of a layered wall into a wedge's slanted face (`TeeStop`). A node of three with one wedge. A crossing through a wedge. A free end wrapped. All give a manifold union with no gap or overlap.
- **Openings:** a window in a wedge goes right through, stands parallel to the straight face at its setback, its reveals reach the slanted face. A door's `CheckFits` along the axis.
- **Plan, rooms, quantities:** the plan polygons are the trapezoids. A room's area against a wedge wall is its true area. The quantities above.
- **IFC:**
  - Export: an `IfcArbitraryClosedProfileDef` extrusion, the nominal layer set, no `IfcMaterialLayerWithOffsets`.
  - Round trip: native again, same GlobalIds.
  - A foreign wedge IfcWall reads native when it passes the gate, and stays a reference at 2 mm off.
- **L3f:**
  - A surveyed L-shaped outline with 4 wedge runs is fitted within 1 mm; a curved stretch is reported.
  - The chain tool's typed thicknesses agree at the joints.

**Join suites L3a–L3b touch:** 16 suites, **166 tests**. Every one must stay green unchanged:
- The core join suites (92): `WallJoinTests` 26 (ported specification), `JoinModelTests` 22, `JoinPriorityTests` 8, `AutoJoinTests` 4, `TransformJoinTests` 8, `MaterialJoinsTests` 5, `WallNodeTests` 4, `WallEndCutTests` 4, `IfcRecognitionTests.Joins` 11.
- The layer and shape suites over the same code (74): `WallEndWrapTests` 8, `WallFilletTests` 9, `WallZoneTests` 6, `LayerExtentTests` 18, `WallFloorLayerJoinTests` 6, `WallLeanTests` 14, `WallTaperTests` 13.

### Risks (L3)

- **The join solver is the most tested and most reused code in Lapin.** Changing `Laid.Face` and `LayerCorner` to general lines must not move a single vertex of a plain wall. Mitigation: keep the parallel path where `YMinEnd`/`YMaxEnd` are null, and route only wedges through the general one. The gate test compares every wall of `modele/testLapin.lapin` vertex for vertex before and after.
- About 40 readers of `YMin`/`YMax`: a forgotten one draws a wedge as a rectangle. Mitigation: `Walls.ThicknessAt` and `FaceLines` helpers, and a grep checklist in the stage's history entry.
- Very sharp wedges (a thickness going to 10 mm) make slivers at joins. The 10 mm minimum on the tapering layer guards it.
- Snapping and temporary dimensions on the slanted face need its line, not the axis offset.

## The user's answers (25.11.2026)

The user accepted every recommendation:

1. A leaning wall keeps its normal thickness (not the horizontal one). **Yes.**
2. The base stays put when the lean changes. **Yes.**
3. Openings follow the wall by default, vertical as an option; room boundaries at the floor. **Yes.**
4. On a taper the core changes by default, any layer selectable; finishes stay constant. **Yes.**
5. Retaining walls: both the Civil `LapinRetainingWall` and the native leaning wall. **Yes.**
6. L2, which face moves when `thicknessTop` is set: **one face stays plumb** and the other leans (retaining and foundation walls); a parameter picks which face stays plumb (`plumbFace`, default the first layer's face, the wall's right as drawn: its exterior); the core (or a chosen `taperLayer`) absorbs the change, the other layers keep their thickness and follow their face; zones taper with the core. Asked again: `IfcMaterialLayerWithOffsets` checked against the IFC4 specification before writing it (not used, see IFC above).

## Open questions for the user (L3, 02.12.2026)

1. **Which face stays straight.** Recommended: reuse `plumbFace` (shown as "Face that stays as drawn"), so one attribute names the reference face for both tapers, rather than a second attribute `straightFace`.
2. **Where the thickness is set.** Recommended: `thicknessEnd` on the wall only, never on its type. The start keeps the type's (or the wall's own) thickness. Alternative: two fields on the wall, "Thickness at start" and "Thickness at end", where the start overrides the type's total.
3. **Doors and windows in a wedge.** Recommended: parallel to the straight face, set back from it as on a plain wall; the hole goes through the local thickness. Alternative: centred on the local thickness and turned to the wall's bisector.
4. **Order.** Recommended: L3 (a–f) before L4, because of forum 336.
5. **Historic walls.** Recommended: chains of wedge walls, with a "Walls from outline" tool fitting a surveyed outline within 1 mm (A), and no new free-footprint wall (B stays a Studio solid classified IfcWall). Should "Walls from outline" also accept a point-cloud slice directly, or only a polyline traced or imported first?
6. **IFC import of foreign wedge walls.** Recommended: native when they pass the fidelity gate (two long sides at most 20° apart, layers adding up at one end). Otherwise a reference.
7. **Curved walls of varying thickness.** Recommended: later (L4b), refused with a problem in L3.

