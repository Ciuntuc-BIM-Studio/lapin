# Walls whose thickness varies along their length: plan

Decision 1060, **proposed** (03.12.2026); stages L3a–L3e **done** on 07.12.2026 (decisions 1480–1482, see the stages table). Forum topic 336, "Muri a spessore variabile" (an Italian user, historic buildings).

## Where this comes from

- **First message (01.12.2026):** historic buildings have walls whose two faces are not parallel in plan, so the thickness changes from one end to the other. We answered that a Lapin wall has one thickness along its length and suggested a Studio extrusion classified IfcWall.
- **Second message (03.12.2026):** Archicad has two kinds of such walls:
  - **(a) trapezoid:** the reference line stays fixed, and the wall has a thickness at its start and another at its end;
  - **(b) polygonal:** the wall's corners are moved freely (he describes four).
- **What was planned before:** decision 963 (02.12.2026) planned (a) as stage **L3** of `docs/plan-wall-lean-taper.md` ("L3 in detail": data, joins with general face lines, openings, rooms, the ~40 readers of a constant thickness, tests, the 166 join tests that must stay green). It is not started, and its seven questions are not yet answered. It recommended against (b) and suggested a Studio solid classified IfcWall.

This plan does not repeat L3's detail; it points to it. It changes four things, now that we know what Archicad offers and have read IFC 4.3 again:

1. **IFC export.** IFC 4.3 says that a wall whose thickness changes along its path is an `IfcWall` **without** `IfcMaterialLayerSetUsage` (quoted under IFC below). L3 had planned the usage with the nominal layers, and that is wrong. The new export associates the `IfcMaterialLayerSet` itself.
2. **Which face stays put.** In Archicad the **reference line** stays fixed. When it is on a face, that face stays straight. When it is on the centre, both faces move by half the difference. Lapin already keeps a reference line (`WallReference`, decision 685), so by default the taper follows it. `plumbFace` still overrides it.
3. **The four-corner wall (b)** is not a free-footprint wall. It keeps an axis and two faces, and each face is still a straight line. Only its two ends are free: the face's offset at the start and at the end. It needs the same general face lines L3 builds (`JoinWall` with an offset per face per end), plus the free end shapes that `EndCut` already describes. So (b) becomes stage L3g, small after L3a–L3c. It does not need a new kind of element.
4. **Archicad interop.** The Archicad bridge (decision 882, `docs/plan-archicad.md`; `docs/plan-bim-bridge.md`) maps Archicad's trapezoid wall to (a) and a four-point polygonal wall to (b).

## How a Lapin wall is represented today

Read against main on 03.12.2026.

- **Element.** An `IfcWall`, typed by an `IfcWallType` whose `IfcMaterialLayerSet` gives the layers (`LayerSets.cs`). The occurrence lays those layers with its own `IfcMaterialLayerSetUsage` (AXIS2, a direction sense, `OffsetFromReferenceLine`). The model is IFC-native: the usage is an entity in the model (`Lapin.Model/MaterialLayers.cs`), not something made only on export.
- **Axis on the core (the layer rule).** The axis is the middle of the core. The line the user draws on and keeps is a separate, derived reference line (`WallReference.cs`: core centre, core exterior or interior, exterior or interior finish face, a layer's face, an offset). It is kept on the wall in `referenceLine` when asked. A wall typed thicker on its own gets a type with the same build-up whose core makes up the difference (`WallThickness.cs`).
- **Geometry.** `Walls.cs` (`Section` → bands with constant `From`/`To` across the axis; `LayoutOf`; `Footprints`; `Frame` → `JoinWall`). Each layer is `Prism.ExtrudeFootprint` of a plan polygon: vertical prisms. Tops come from `WallTops`/`topProfile`/attach. Zones are `WallZones`, extents `LayerExtents`, end wraps `WallEndWraps`, fillets `WallFillets`.
- **Joins.** `Lapin.Platform/WallJoins.cs`: `JoinWall(Start, End, YMin, YMax, StartCut, EndCut)`. Every join reduces to an axis tip on the joint and an `EndCut` (each face's reach past the tip). `Laid.Face(y)` is a line **parallel to the axis**, and so is `CutBy`'s `Reach`. Layers at joins are `Walls.LayerCorner`, `LayerCrossings`, `NodeEdges`, `NodeFill`, and `PathJoins.cs` handles nodes. `WallOutline` is already a general four-point polygon (with `Rectangular` false for slanted cuts).
- **Openings.** `Openings.cs` `WallFrame` and `FrameOf(m, wall, along)` give constant `YMin`/`YMax`. Cutter boxes go through them, and doors and windows are placed from a face by their setback. Reveals, linings, sills and lintels are built from that frame.
- **Curved walls.** An arc axis with concentric faces (`WallsAlong.cs`, decisions 886–888), tessellated by `Chords`.
- **Wall profiles of their own.** `topProfile` (the elevation of the top edge, `WallProfileDialog`) and `WallTopPlanes`. These shape the **top**, never the plan.
- **Slanted and tapered with height (done, plan-wall-lean-taper L1, L1b, L2).** `lean` (`WallLean.cs`, `WallsLean.cs`: loft between base and top layouts). `thicknessTop`/`plumbFace`/`taperLayer` (`WallTaper.cs`, record `Taper` with band edges and their change per metre up). L2's rules are the ones this plan turns on their side: the core (or the chosen layer) takes the difference, the finishes keep their normal thickness and follow their face, and a layer is refused under 10 mm.
- **Quantities.** `Walls.Quantities` writes `Qto_WallBaseQuantities` (Width is the mean thickness for a taper), layers, side areas, and volume from the solids.
- **IFC export.** `Lapin.Ifc/IfcExport.cs`: Axis plus Body per layer, and around line 1790 the occurrence's usage is written (`IFCMATERIALLAYERSETUSAGE` AXIS2). Attributes travel in `Lapin_Intent`.
- **IFC import.** `ForeignElements.Wall`: a vertical prism whose footprint has two long **parallel** sides becomes a native wall, through `RecognitionFidelity` (1 mm / 0.5 %). Anything else is skipped ("a wall whose footprint has no two long parallel sides") and stays a reference.
- **The old Lapin and BubbleBIM Pro.** Neither had walls tapered along their length.
  - The old fork's `wall-join-read.ts` reads a "four-point trapezoid" body profile, but that is a mitred end (parallel faces), not a varying thickness.
  - BubbleBIM Pro's IFC reader evaluates `IfcExtrudedAreaSolidTapered` (a profile that changes along its extrusion, which for a wall is with height, L2's case).
  - There is nothing to port. This is new specification, and transfer.md has none.

## Archicad's two kinds, mapped

| Archicad | What it is | Lapin |
|---|---|---|
| Straight | constant thickness | today's wall |
| **Trapezoid** | the reference line fixed, a begin and an end thickness | **(a)**: `thicknessEnd`, the face on the reference line stays straight (both faces by half when the reference is the centre) |
| **Polygonal** | a polygon of any number of vertices, edited freely | **(b)** when it has four corners and two long sides: per-face end offsets and free end shapes. More vertices: a chain of walls (L3f) or a Studio solid classified IfcWall |
| Curved, trapezoid in plan | an arc whose thickness changes | later (L4b), refused with a problem |

As far as we know, Archicad allows only a Basic (one-material) structure on trapezoid and polygonal walls, not a Composite. Lapin will do better and keep the layers (finishes constant, the core tapering). To be confirmed on a real Archicad file at stage L3h.

## (a) The tapered wall

### Data

- **`thicknessEnd`** (metres, 0.01–10), on the wall only. A type has no length, so it has no end thickness. It is the total thickness at the axis end. The start keeps what the layers give: the type's, or the wall's own `thickness`. Absent, or equal to the start's thickness, nothing changes: the same prisms, byte for byte (a gate test).
- **Which face stays straight:** `plumbFace` (`first` | `last` | **`centre`**, the last one new). When it is absent, it follows the wall's kept reference line, as Archicad does:
  - the exterior finish face, the core's exterior or the first layer's face gives `first`;
  - the interior faces give `last`;
  - the core centre or an offset gives `centre`, where both faces move by half and the axis stays the core's middle all along;
  - a wall with no kept reference gets `first` (the exterior), as L3 recommended.
  
  The UI shows it as "Face that stays as drawn". With `centre`, L2 can also make a symmetric top taper, using the same code.
- **Which layer absorbs:** `taperLayer` (default the core), with L2's rules turned along the axis:
  - the finishes keep their normal thickness and follow their face;
  - the layers between the straight face and the tapering layer stay parallel to the axis;
  - those beyond it follow the slanted face, each at its normal thickness (horizontally `t/cosφ`);
  - the tapering layer is refused under 10 mm at either end. The wall then keeps its constant thickness and gets a `Problem`.
  
  **Recommended: the finishes keep their thickness and the core takes the difference.** That is what a surveyed masonry wall is: plaster of constant thickness on a masonry core of varying thickness. Tapering every layer in proportion is not offered. Plaster does not thicken with the wall, and it would change the finishes' quantities.
- **The axis.** It stays the straight line it was drawn on: through the core's middle **at the start**, parallel to the straight face. With `centre` it is the core's middle all along. With `first` or `last` it is off the core's middle by half the difference at the end. That is accepted, as for any off-centre usage. The IFC Axis, joins and reference line keep a straight line. The layer rule "axis on the core" holds at the start. Question 2.
- `WallTaper.Taper` gains an axis direction (`Up` for L2, `Along` for L3). `At(bands, x)` gives the bands at a point of the axis, and `Edge(i)` gives each band edge as a plan line. L3 refuses `thicknessEnd` together with `lean` or `thicknessTop` (L4b), with a problem.
- GlobalIds are unchanged. Missing means 0, so no `IProjectUpgrade` is needed. Each command is one undo step (`element.update` with `thicknessEnd`).

### Joins at a tapered end

As in "L3 in detail" (plan-wall-lean-taper):

- `JoinWall` gains `YMinEnd`/`YMaxEnd`, which are null for a plain wall.
- `Laid.Face(side)` becomes the face's own line, and `CutBy` follows it.
- `Outline` gives the general quadrilateral.
- `LayerCorner`, `LayerCrossings` and `NodeEdges` use band edge lines from both walls' tapers.

L, T, X and mitre need no new cases, because `Line.Meet` is already general. In line, two walls meeting with different thicknesses show a step, and a chain of wedges (L3f) makes the thicknesses agree. **A wall without a taper takes exactly today's path**. The 166 join tests across 16 suites must pass unchanged, and new cases go in `WallJoinWedgeTests`.

### Openings through a tapered wall

- **The hole:** `Openings.FrameOf(m, wall, along)` takes the outermost faces over the opening's width, `[along − w/2, along + w/2]`, so the cutter goes right through (L2 widens the frame the same way).
- **The door or window:** it stands parallel to the **straight face** at its setback from that face (recommended; with `centre`, parallel to the axis, centred on the local thickness).
- **Reveal depth:** it varies along the width. The jamb on the thicker side is deeper by `w·tanφ` (13 mm for a 1 m window at 1:75), and the reveal surfaces on the slanted side are ruled quadrilaterals reaching the slanted face.
- **Lintels:** intersected with the tapering core.
- **Sills and dressings:** the local thickness at the opening's middle.
- **Quantities:** the reveal areas are measured from the real surfaces.
- **The fit check:** `CheckFits` along the axis is unchanged.

### Drawings and hatches

- **Plan:** each band is a trapezoid from `LayoutOf`. The layer hatches follow the band polygons, through the one `VisibilityGraphics` resolver that also serves sections and 3D. A hatch's origin and angle stay the wall's (`HatchOrigins`), so brick courses follow the straight face, not the slanted one.
- **Sections and elevations:** they cut the real prisms, so a section across the wall shows the local thickness.
- **Temporary dimensions and snapping:** both end thicknesses show, and the slanted face is snapped on its own line, not an axis offset. This lives in `wallDims.ts` and `WallTempDims.tsx`.

### Quantities

These are as L3 planned:

- **Width:** the mean thickness.
- **`Lapin_WallQuantities`:** a new set with `ThicknessStart` and `ThicknessEnd`.
- **Layers:** each at its normal thickness, the tapering one at its mean.
- **Length:** along the axis.
- **Side areas:** per real face, the slanted one being `L·H/cosφ`.
- **Volume:** from the solids.
- **Finishes and paint:** per real face (`Faces.cs`).
- **Formwork:** the true faces.
- **Rooms:** `RoomBounds` and `RoomScopes` read the face lines, so a room against a tapered wall gets its true area. For surveyed buildings this is essential, so it is in L3c, not later.

### IFC

**What IFC 4.3 says.** It was read from buildingSMART's IFC4.3.x-development sources on 03.12.2026, in `IfcWall.md`, `IfcMaterialLayerSetUsage.md` and `IfcMaterialLayerWithOffsets.md`.

- `IfcWall`: "_IfcWall_ with _IfcMaterialLayerSetUsage_ is used for all occurrences of walls, that have a non-changing thickness along the wall path … _IfcWall_ without _IfcMaterialLayerSetUsage_ is used for all other occurrences of wall, particularly for walls with changing thickness along the wall path (e.g. polygonal walls) …". `IfcWallStandardCase` is deprecated: an IfcWall with a usage takes its place.
- `IfcMaterialLayerSetUsage`: "primarily intended to be associated with planar building elements having a constant thickness … provided that the material layer thicknesses are constant."
- `IfcMaterialLayerWithOffsets`: offsets "applied to the edges of layered elements (that is, in directions perpendicular to the layer set direction). Offsets shall not be used in layer set direction". This means where a layer starts and stops (its example is insulation running 100 mm above the top). It never changes a layer's thickness, which confirms decision 868.
- **There is no tapered layer set in IFC 4.3.**
  - `IfcMaterialProfileSetUsageTapering` exists, but only for profile sets (beams, columns), as decision 968 uses for steel.
  - `IfcExtrudedAreaSolidTapered` changes the profile along its extrusion, which for a vertical wall means with height. It also only scales a parametric profile, so it does not express a plan wedge.

**Export (L3d):**

- The element is an `IfcWall`, its `PredefinedType` coming from the type, typed by its `IfcWallType` with the type's `IfcMaterialLayerSet`, as today.
- **No `IfcMaterialLayerSetUsage` on a tapered wall.** `IfcRelAssociatesMaterial` takes the occurrence to the `IfcMaterialLayerSet` itself, the nominal (start) layers. This is a branch at `IfcExport.cs` around line 1790, for walls whose `thicknessEnd` (or four-corner offsets) is in force. The model keeps its usage, which is only not written.
- **Body:** per layer, an `IfcExtrudedAreaSolid` of an `IfcArbitraryClosedProfileDef` (the layer's band polygon as the joins cut it), extruded vertically. Tops are cut with `IfcBooleanClippingResult` as today. It is exact and every viewer reads it, so there is no B-rep. The `Axis` representation is kept: IFC 4.3 does not forbid it, and Lapin's re-import uses it.
- **Properties:** `thicknessEnd`, `plumbFace`, `taperLayer` (and the four-corner offsets) go in `Lapin_Intent`. `Qto_WallBaseQuantities.Width` is the mean thickness.
- **L2 now does the same wrong thing:** it writes the usage with nominal layers for a wall tapered with height. IFC 4.3 puts that wall in the "without usage" group too. L1's leaning walls (constant normal thickness, oblique extrusion) are listed there as well ("an extrusion axis that is unequal to the global Z axis"). Question 6 asks whether L2 and L1 should follow.

**Import (L3d):**

- `ForeignElements.Wall` reads a vertical prism (or one prism per layer) whose plan is a quadrilateral as a native tapered wall when:
  - its two long sides are at most 20° apart and its ends are short;
  - the axis is taken from the file's `Axis` when given, which is parallel to one long side. Otherwise it is set on the straighter side, and that side becomes the straight face;
  - its layers (from a usage, or from a bare layer set as IFC 4.3 prescribes) add up to its thickness at one end, or it has one material.
- Both long sides slanting to the axis is read as (b) once L3g exists.
- The result must pass **`RecognitionFidelity`** (1 mm / 0.5 %), or the wall stays a reference. Nothing of Lapin's own is added to it.
- Lapin's own tapered walls come back from `Lapin_Intent` with their GlobalIds. An existing IFC file is never written to.

## (b) The four-corner wall (later stage L3g)

- **Data.** `faceEnds` = {`rightStart`, `rightEnd`, `leftStart`, `leftEnd`}: each face's offset from where the layers put it, at each end, in metres (+ outward). Together with the nominal layers this fixes four face points, so each face is a straight line through two of them. (a) is the special case with only one end offset. Stored as one attribute, so one `element.update` is one undo step.
  - Both ends may differ from the type, so the core (or `taperLayer`) absorbs at both ends.
  - The axis stays the drawn straight line, and the reference line stays as kept.
  - Refused with a problem, like (a): faces that cross, or a tapering layer under 10 mm at either end.
- **Free end shapes.** In Archicad a corner can also move along the wall, so an end is no longer square. `EndCut` (each face's reach past the axis tip) already says exactly that. A wall gets `ownEndCuts` {start, end}, used **only at a free end**. A joined end takes the join's cut, as today. That makes all four corners free.
- **Joins, openings, drawings, quantities, IFC and import:** the same code as (a). L3a's `JoinWall` already carries a face line per side, and nothing in it assumes that one face is parallel to the axis.
  - **Openings:** the door or window stands parallel to the face it is set from (its type's setback side, usually the exterior), and its reveals reach the other face.
- **Grips (UI).** In plan, four corner grips on a selected wall. Dragging one sets the face offset (across the axis) and, at a free end, the end cut (along it). A typed value goes in a small dialog. (a)'s two end grips on the slanted face set `thicknessEnd`.
- **Not (b):** a polygon of more than four corners. That is a chain of walls (L3f, "Walls from outline" fitting a survey within 1 mm) or a Studio solid classified IfcWall. A wall whose faces are not straight lines has no axis-and-faces meaning, and joins and hosted doors need one. Question 4.

## UI and guide

- **Wall properties:** "Thickness at end" and "Face that stays as drawn" (`first`, `last`, `centre`, or "as the reference line" when empty), next to L2's fields in `WallTaperFields.tsx`. "Layer that tapers" is shared with L2. Several walls can be set at once through `element.update {ids}`. The Wall tool's option bar gets "Thickness at end" for drawing a tapered run directly.
- **L3g:** the four corner grips, and "Corners…" in the wall's context menu.
- **Strings:** every interface string goes in all the languages of `ui/src/i18n`.
- **Guide:** a section "A wall that tapers along its length" in `docs/user/walls.md` and `docs/user/ro/walls.md`, with the scene `wall-taper-along` in `scripts/user-docs/scenes.mjs`. L3g adds "Moving a wall's corners", with the scene `wall-corners`.
- **Catalogue:** `node scripts/command-catalogue.mjs --check` (the new attributes go through `element.update`, so no new command is expected).

## Tests first

These are new specification: transfer.md has none.

**`WallWedgeTests`:**

- A 5 m wall from 0.60 m to 0.40 m, the core absorbing: volume (0.5·(0.6+0.4)·5·H), both face lengths, the footprint corners.
- `plumbFace` set to `first`, `last` and `centre`. With `centre`, the axis is the core's middle at both ends.
- The default follows the kept reference line: exterior face gives `first`, interior gives `last`, core centre gives `centre`.
- A finish keeps its normal thickness on the slanted face. Another layer can be the one that tapers.
- Refusals with their problems:
  - a tapering layer under 10 mm;
  - combined with `lean` or `thicknessTop`;
  - curved.
- No `thicknessEnd`: byte-identical, vertex for vertex.
- One undo step.

**`WallJoinWedgeTests`** (`WallJoins.Compute`):

- Butt L, with the wedge running through and with it stopping.
- A mitre on the face-line meets.
- A T into the slanted face, and a wedge ending on a plain wall.
- X with a wedge.
- In line, with equal thicknesses (continuous faces) and with unequal ones (a step).
- **All 166 existing join tests unchanged.**

**Layered joins:**

- An L of two layered wedges.
- A T into a slanted face (`TeeStop`).
- A node of three walls with one wedge.
- A crossing through a wedge.
- A wrapped free end.

Each gives a manifold union with no gap or overlap.

**Openings:**

- The hole goes right through.
- The window stands parallel to the straight face at its setback.
- The deeper jamb is deeper by `w·tanφ`.
- The lintel lies within the core.

**Plan, rooms, quantities:**

- The band polygons are trapezoids, and the hatch keeps the wall's angle.
- A room's area against a wedge is its true area.
- `ThicknessStart`/`ThicknessEnd`, and the side areas.

**IFC:**

- Export: no `IfcMaterialLayerSetUsage`, an `IfcRelAssociatesMaterial` to the `IfcMaterialLayerSet`, an arbitrary-profile extrusion per layer, and no `IfcMaterialLayerWithOffsets`.
- The round trip comes back native with the same GlobalIds.
- A foreign wedge (one-material, Archicad-like, no usage) reads native.
- A foreign wedge 2 mm off stays a reference.

**L3g (`WallCornerTests`):**

- Four offsets give two non-parallel faces, with the core absorbing at both ends.
- A free end with its own cut, and a joined end that ignores its own cut.
- Crossing faces are refused.
- The IFC round trip.
- A four-point Archicad-like polygonal wall reads native through the gate.

## Risks

- **The join solver** is Lapin's most tested and most reused code. Only walls with a taper (null `YMinEnd`/`YMaxEnd` otherwise) take the general path. As a gate, every wall of `modele/testLapin.lapin` is compared vertex for vertex before and after.
- **About 40 readers of `YMin`/`YMax`** (listed in plan-wall-lean-taper, "Other readers"). A forgotten one draws a wedge as a rectangle. They will all go through `Walls.FaceLines(wall)` and `Walls.ThicknessAt(wall, x)`, with a grep checklist recorded in the stage's history entry.
- **IFC readers** may ignore an `IfcWall` with a bare layer set and show it as one material. It is still correct to the specification, and `Lapin_Intent` and the type keep the layers. Revit and Archicad will be checked at L3h.
- **Sharp wedges** make slivers at joins. The 10 mm minimum on the tapering layer guards against them.
- **L3g's free end cuts** could fight a join that appears later (when a wall is moved onto it). The rule "a joined end ignores its own cut" must be visible: the grip disappears at a joined end.

## Stages

These continue the L3 stages of `docs/plan-wall-lean-taper.md`.

| Stage | Content | Effort | Status |
|---|---|---|---|
| L3a | Data (`thicknessEnd`, `plumbFace: centre`, the default from the reference line), `Taper` along the axis, `JoinWall` and `WallJoins` with general face lines | M | Done (1480: `WallWedge`, sloped `Band` edges, `JoinWall.KMin/KMax`) |
| L3b | Layout: layer corners, crossings, nodes, wraps, extents, zones on sloped band edges; plan; 3D | L | Done for corners, T, crossings, nodes, plan and 3D (1480); wraps, extents and zones follow the edges approximately |
| L3c | Readers of a constant thickness: openings (frame, reveals, lintels), rooms, faces and finishes, skirtings, sweeps, footings, MEP sleeves; quantities | M | Partly (1480): openings (frame at the opening, the hole right through), lintels, rooms, quantities; reveals, finishes, skirtings, sweeps, footings and sleeves still read the start thickness |
| L3d | IFC export **without usage** (bare layer set, arbitrary-profile extrusions, Lapin_Intent) and import of foreign wedges through the gate | M | Done (1481, 1482) |
| L3e | UI (properties, option bar, temporary dimensions), strings in every language, guide EN and RO, scene `wall-taper-along` | S | Done for the properties, strings, guide and scene (1480); the option bar and temporary dimensions later |
| L3f | Surveyed walls: a wall chain with a thickness per vertex; "Walls from outline" fitting a survey within 1 mm; `WallsFromSolids` gets the wedge fit | M | Not started |
| **L3g** | **The four-corner wall: `faceEnds`, free end cuts, corner grips, import of four-point polygonal walls; guide and scene `wall-corners`** | **S–M** | Not started |
| **L3h** | **Archicad: the trapezoid and four-point polygonal walls through the bridge (begin and end thickness from Archicad's API), checked on a real Archicad IFC** | **S** | Not started |
| L4b | `thicknessEnd` with `lean` or `thicknessTop`; curved walls of varying thickness (general offset curves through `Chords`) | M–L | Later |

The order is L3a → L3d first. With them, a tapered wall exists, joins and exports correctly, and can be answered on the forum. Then L3e, L3f, L3g, L3h.

## Open questions, with recommended answers

These take the place of the seven questions of decision 963 for L3. Those that stand are repeated here.

1. **Which face stays straight by default?** Recommended: **the face the wall's kept reference line is on, as in Archicad.** The centre makes both faces move by half (`plumbFace: centre`, new). A wall with no kept reference keeps its exterior face (`first`). `plumbFace` overrides it.
2. **Where does the axis go?** Recommended: **the drawn straight line**, through the core's middle at the start and parallel to the straight face. The layer rule holds at the start, and joins and the IFC Axis keep a straight line. The alternative, the axis along the core's middle all along, makes it slanted to both faces with no gain.
3. **Which layers taper?** Recommended: **the core takes the whole difference, and the finishes keep their thickness** (any layer can be chosen with `taperLayer`). No proportional taper.
4. **Is the four-corner wall (b) in or out?** Recommended: **in, as stage L3g.** It is the same code with an offset per face per end, plus `EndCut`s at free ends. A polygon of more than four corners stays a chain of walls ("Walls from outline") or a Studio solid classified IfcWall. This replaces decision 963's "no free-footprint wall", which was about any polygon.
5. **IFC export of a tapered wall.** Recommended: **as IFC 4.3 prescribes**: IfcWall with the bare `IfcMaterialLayerSet` (no usage), extruded arbitrary profiles per layer, the Axis kept, and the taper in `Lapin_Intent`. No `IfcMaterialLayerWithOffsets`, which only moves a layer's edges.
6. **Should L2 (tapered with height) and L1 (leaning) follow the same IFC rule?** Recommended: **L2 yes**, its thickness is not constant, so it should drop the usage in the same L3d change. **L1 no, for now**: its layers keep a constant normal thickness, and Revit and Archicad read the usage on a slanted wall. Re-check that against IFC 4.3's "extrusion axis unequal to Z" wording at L3h. **Answered 07.12.2026 (Ionuț): L2 yes, done in decision 1555; L1 unchanged.**
7. **Doors and windows in a tapered wall.** Recommended: **parallel to the straight face at its setback**. With `centre`, centred on the local thickness. The reveals reach the slanted face, and the deeper jamb is deeper by `w·tanφ`.
8. **Import of foreign tapered walls.** Recommended: **native when they pass the fidelity gate.** This applies to two long sides at most 20° apart, with layers or one material. Otherwise the wall stays a reference.
9. **Curved walls of varying thickness.** Recommended: **later (L4b)**, refused with a problem in L3.
10. **Order.** Recommended: L3a–L3d before L4 and before the other L3 stages, because forum 336 is waiting.
