# Modelling workflow: forum topic 421, the remaining items

Forum topic 421 (benlungu, 08.12.2026, "Some things that could help general workflow") lists eleven items. Items 1–3 (horizontal and vertical guides, Align's hover feedback, the preview of Extend, Fillet and Trim), 8 (elements below hidden by those above), 9 (a path inheriting its hardscape type's hatch) and 11 (the shaft tool) are handled elsewhere. This plan covers the rest. Proposed; decision 1802 in `docs/decisions-pending.md`. Built since: 4 A1–A2 (decisions 4040–4041, 19.12.2026), 6 H1, 7 C1, 7b J1 and 10 T1 (each section's status, 18.12.2026); the rest is proposed. The topic numbers two items "4"; here they are 4 (align to faces in 3D) and 5 (grids), and the rest follow the topic's own numbers plus one.

**Quick wins** (small, self-contained, no new model data): 5c (no grids from the reference level), 5a (all grid ends at once), 6 (holes in a hardscape), 7's first stage (continue a polyline element), 10's first stage (drag a temporary dimension's end onto another element).

## 4. Align to faces in 3D

**Status (19.12.2026):** A1 and A2 built (decisions 4040–4041: `element.align`'s plane form, the 3D tool `modify.align3d` started by AL in the 3D view, guide scene `align-3d`); A3, the lock to a named face, is not built.

**What exists.** Align (`element.align`, `Lapin.Platform/ElementAlign.cs`, `ui/src/viewport/cad/align.tsx`; forum topics 109, 170, 171, 234) works on a view's lines: in a plan, or in a section or an elevation through its `frame`. It moves the element square to the reference, with `rotate` for a line not parallel, and `lock` to a grid axis or a reference plane (`Pins.LockTo`). In 3D it does not exist. 3D has what it needs: `core.faceAt {id, point, normal}` (`ElementFaces.cs`) finds the named face a pick lands on (a floor's soffit, a beam's side), and `Draft3D` already picks a face and its normal (`planeOnFace`).

**The plan.**

- `element.align` takes planes as well as lines: `{ids, referencePlane: {point, normal}, plane: {point, normal}, referenceId?, rotate?}`. Two parallel planes (within the same 0.1°): the element moves along the reference's normal by the distance between them. A vertical face moves the element in plan; a horizontal one (a slab's top, a hardscape's top) moves it up or down (`ElementRise`, as a section's align does). With `rotate`, a plane not parallel is turned onto the reference first, about its picked point; a turn out of the horizontal is refused for elements that stand on a storey.
- In 3D (AL in the 3D view): pick a face of anything (the face is highlighted as the pointer passes, its outline from `core.faceAt` or the triangle's coplanar neighbours for a mesh), then a face of the element to move. Same options bar as in plan.
- **Lock** to a named face (a wall's `Side.Right`): the element follows that face when the wall moves, through `Pins` with the face's role, which is stable (decision of `ElementFaces`: worked out from attributes, not from the B-rep).

**Stages.** A1: the plane form of `element.align` (`AlignTests`: a hardscape's edge face onto a wall's face; a slab's top onto another's; not parallel refused, then turned with `rotate`; one undo step). A2: the 3D tool and its face highlight (vitest for the pick model, a guide scene). A3: the lock to a named face.

## 5. Grids: all ends together, a scope box, and no grids from the reference level

**What exists.** One `IfcGrid` holds the project's axes, for every storey (`Lapin.Drafting/Grids.cs`). **Line up grid axes** (`drafting.alignAxes`, decision 531, from the properties panel) puts every axis of a family on the same start and end lines, or on one axis's. A plan's **reference level** (the underlay chip in the plan, `ui/src/viewport/underlay.ts`) draws another storey's plan beneath, faded, from that plan's whole drawing (`useDrawing('plan:<storey>')`), so its grids, dimensions, tags and texts come too, at that plan's scale: the doubled grids of the topic's picture.

**5a. All ends together (quick win; built, decision 3860: Shift at the drag's start; the grip-options tick not made).** Dragging an axis end with Shift (or with **Move all ends** ticked on the grip's options) moves the ends of every axis of its family whose end lies on the same line, by the same amount along their direction: Revit's aligned-ends lock, without a stored lock. Engine: `drafting.moveAxisEnds {gridId, tag, end: "start" | "end", by}`, one undo step, built on `Grids.Align`'s families. Tests (`GridRenumberTests`' neighbours, a new `GridEndTests`): five parallel axes, one end dragged 2 m, all five move; an axis whose end was elsewhere stays.

**5b. A scope box.** A `LapinScopeBox` (Revit's): a named rectangle in plan, turned at any angle, with an offset per side. Axes assigned to it (`scopeBoxId` on the axis) end at its edges plus the offset, derived on every ask (the axis keeps only its position and direction), so moving or resizing the box moves every end. Later, a plan view may take a scope box as its crop. Tests: an axis in a box ends 1.5 m past its edge; the box resized, the ends follow; an axis taken out of the box keeps the ends it had.

**5c. No grids from the reference level (quick win).** The underlay is for the model beneath: it draws the other storey's elements only, not its annotations (grids, levels, dimensions, tags, texts, section marks: `VisibilityGraphics.AnnotationCategories`) or its drafting. Engine: `view.drawing {id, underlay: true}` leaves them out; the plan asks with it. Tests: a storey plan with a reference level has its own grid drawn once; the underlay holds no text. **Built** (decision 3859, `UnderlayDrawingTests`): annotations left out by `VisibilityGraphics.AsUnderlay`; the plan's drafted lines kept, and a DXF imported on that level kept whole (decision 2291).

**Later.** Axes that show on some storeys only (Revit's per-view extents), for buildings whose grids change from floor to floor.

## 6. Holes in a hardscape's outline (quick win)

**What exists.** Floors, ceilings and platforms keep **holes** in their own outline (`OutlineHoles.cs`, audit S4), drawn as closed loops inside the outline in **Edit sketch** (`studio.editOutline`, `OutlineSketches.cs`). The hardscape (`Lapin.Civil/Hardscapes.cs`, decision 797) has an outline only: `OutlineSketches.TakesHoles` names `Slab`, `LapinCeiling` and `IfcEarthworksCut`, not `LapinHardscape`.

**The plan.** The hardscape takes `holes` as a floor does: `OutlineHoles.Apply` in `civil.addHardscape` and `updateHardscape`, `LapinHardscape` added to `TakesHoles`, the body built from the outline less its holes (each layer), the top surface (`TopSurface`) over the same region, the area quantities net of the holes. When it is cut into a terrain, the holes' edges are breaklines too and the survey points inside a hole stay in the triangulation, so the ground shows in a hole (a tree pit, a planting bed). A kerb can run along a hole's edges as along the outline's. IFC: the body as built.

**Status (18.12.2026).** H1 built (decision 3864): `holes` on `civil.addHardscape` / `updateHardscape` (`OutlineHoles.Apply`), `LapinHardscape` in `TakesHoles`, the hole corner edits through `hole` as a platform's, each layer cut plumb by the holes (booleans), plan outline and hatch round them, quantities net (`HardscapeHoleTests`). H2 (the terrain and the kerbs) not built: a hardscape cut into a terrain still cuts the ground under its holes.

**Stages.** H1: the holes, the body, the quantities, Edit sketch (`HardscapeTests`: a 10 × 10 m plaza with a 2 × 2 m hole has 96 m²; Edit sketch with a loop inside writes a hole; a loop crossing the outline is refused). H2: the terrain and the kerbs (the ground shows in the hole; a kerb around it).

## 7. Continue a path from its end

**What exists.** A dimension line's end continues with Ctrl/⌘-click on its grip (forum topic 74), through the grip contract's `extend` hook (`ui/src/platform/module.ts`). Every element along a path can be split, trimmed, extended and offset (`PathEdits`: walls, beams and straight path elements; `IPolylinePieces` / `PolylineEdits`: railings, MEP runs, roads and paths), so the engine already reads and writes a stretch of any line-based element, including an end "carried on" past where it was.

**The plan.** On every line-based element's end grip, in plan, in sections and in 3D: right-click → **Continue path**, or Ctrl/⌘-click (the `extend` hook, now for all):

- **Polyline elements** (those with `IPolylinePieces` today: railings, MEP runs, paths and roads; then skirtings, kerb lines, channels and drafted polylines, each given the same small hook): the next clicks add points beyond that end, with arcs (A) and typed lengths and angles as the element's own drawing tool takes them, Enter or Esc ends; one engine command, `element.continue {id, end: "start" | "end", points, rises}`, in `PolylineEdits` for every `IPolylinePieces` module (a piece carried on past its end, which they already write), one undo step; what hangs on the element (a run's fittings, a railing's posts) is rebuilt as when it is extended.
- **Single-segment elements** (walls, beams, strip footings, wall sweeps, drafted lines and arcs, steel members): Continue starts the element's own drawing tool chained from that end, with the element's type and settings; the first new segment joins the end as drawing does (`Joins.Auto` for walls). No new engine command.
- **In 3D** (Studio's 3D lines and polylines, MEP runs in 3D, steel members from a sketch): the same on the work plane through the end, or along a 3D snap.

**Status (18.12.2026).** C1 built (decision 3866): `element.continue {id, end, points, rises?}` in `PolylineEdits.Continue` for every `IPolylinePieces` module (railings, MEP runs, paths, roads, retaining walls; one undo step, the module's `Piece` and `Rehost` as for an end carried on), and in plan the CONTINUE command (`ui/src/viewport/cad/continuePath.ts`) from an end grip's right-click → Continue path, or from the selection (an end grip's Ctrl/⌘-click keeps taking the point out: extend, never break): points with typed lengths and angles, tangent arcs (A, L back), U, Enter sends them (`PolylineContinueTests`, `continuePath.test.ts`). Skirtings, kerb lines, channels and drafted polylines are not given the hook yet; C2 (single-segment elements chained) and C3 (sections, 3D) not built.

**Stages.** C1 (quick win): polyline elements in plan (`PolylineEditTests`: a railing continued by two points keeps its posts' spacing; an MEP run continued keeps its fittings; undo). C2: walls and the other single-segment elements chained (vitest for the chained tool's start). C3: sections and 3D.

## 7b. Paths joining or filleting where they cross

**What exists.** A path or road (`Lapin.Civil/Paths.cs`) is a corridor along a polyline: carriageway, crossfall, courses, and on each side a gutter, a kerb and a sidewalk; its own corners are mitred and its joints made (`Corridors.Joints`). Where two paths cross or meet in a T, nothing happens: their bodies overlap, with kerbs through each other.

**The plan.** A path takes **Join where it meets paths** (`autoJoin`, on by default, as the topic asks, and the user can switch it off), with **Junction**: `join` (square corners) or `fillet` with a radius (the path's, else the project's default). The junction is derived on every ask, never stored:

1. In plan, the carriageways' outlines meeting are united and their re-entrant corners filleted (`ArcOutline.Fillet` for the corner arcs; a 2D union in plan, which the platform does not have yet: one to write in `Lapin.Geometry`, or done with the 3D boolean on thin prisms as the terrain cut is).
2. The junction surface takes its height from the major path's red line (the wider one, else the older), with the minor path's crossfall run into it; the minor path's courses stop at the junction's edge.
3. Kerbs, gutters and sidewalks follow the junction's filleted outline and stop where the other path's carriageway begins.
4. The terrain cut covers the union.

**Status (18.12.2026).** J1 built (decision 3877): `Lapin.Civil/PathJunctions.cs`, called from `Paths.Geometry`. The union is not computed as one outline: each path draws the part of its own outline outside the outlines of the paths it joins (together, the union), the re-entrant corners filleted with the larger of the two paths' radii (`junctionRadius`, blank 3 m for a road and 1 m for a path; `junction: "join"` square), each arc drawn by one path; its carriageway edges, joints and end stop inside the other, and its axis only where it ends inside the other (a path passing through keeps its axis whole: the main path of a T, both paths of a cross). The outlines joined are those the plan draws heavy (with gutters, kerbs and sidewalks when the path has them); for an alley that is its carriageway. `autoJoin` is written on for every new path; a path saved before has none and is off, so old projects draw as they did. Neighbours through `NearReads` cells, picked from the joining paths indexed once per revision (`PathJunctionTests`). Limits: a fillet stops at the end of the straight edge it starts on (short on curved paths), and a corner where three paths meet stays square. J2 and J3 not built: the bodies still overlap in 3D.

**Stages.** J1: the outline in plan, union and fillets, drawn in plan (`PathJunctionTests`: a cross of two 4 m paths with 3 m fillets; a T; switched off, nothing changes). J2: the surface and courses in 3D, the minor path stopped. J3: kerbs, gutters and sidewalks along the junction, the terrain cut.

## 10. A temporary dimension's end moved to another element

**What exists.** Walls, columns and beams show temporary dimensions in plan (decisions 693, 733, 738; `ui/src/viewport/lineDims.ts`, `LineTempDims.tsx`) from the lines the engine gives (`view.dimLines`: axes, faces, core faces, reference lines) and the grid's axes. A click on an end's dot cycles that end through the faces of the element it found (near face, far face, core faces, centre of core, axis); a right-click chooses the reference kind; a value typed moves the element. The end cannot be taken to another element: the nearest one is the only one.

**The plan (Revit's way).** Drag an end's dot: it snaps to any line of `view.dimLines`, a grid axis, a reference plane or a drafted line parallel to the dimension's witness line, highlighted as the pointer passes. Dropped, that end measures to it (the face, axis or core face under the pointer), and the value typed moves the selected element from there. The choice holds while the element stays selected, as Revit's does; the dot's menu offers **Back to nearest**.

**Status (18.12.2026).** T1 built (decision 3865), UI only: `DimPick.target` holds the line or grid axis an end was dropped on, `lineDims` takes it on that side (across) or at that end (from a free end) wherever it runs, `dropTarget` finds what lies under the pointer (a parallel line's faces, core faces, centre of core or axis on the dimension's side within 8 px; for an end, a line across the host whose body the pointer is over), the reference dot drags with the line it would measure to lit (`TempDimMarks`), and the dot's menu offers **Back to nearest**. Drafted lines and reference planes are not yet targets (they are not in `view.dimLines`). T2 and T3 not built.

**Stages.** T1 (quick win): walls, columns and beams in plan (`lineDims.test.ts`: dragged from the nearest wall to a wall two bays away, the value is the distance to it; typing moves the selected wall; deselect forgets it). T2: doors and windows (an opening's end dragged to another wall's face). T3: angular and arc temporary dimensions.
