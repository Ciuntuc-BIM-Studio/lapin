# Direct editing, live input, CAD roles, cut order, Studio classes, the properties panel: plan

Asked on 25.10.2026. This plan starts from what the code does today; the open questions at the end need answers before the items they mark.

**Done (25.10.2026)**, every step below, with the open questions answered by the defaults proposed there (pending decision 119 lists them for review), plus walls attached to roofs. What is left for later: curved walls and beams (Q3), grips in 3D (Q4), cut order by material (Q6), parameters defined on types and inherited (E10), the pavement path taken live from the walls (Q10).

## What exists today

- **Grips.** A grip is `{key, at, move}` (`ui/src/platform/module.ts`), drawn and dragged only in the plan (`PlanView.tsx`), one at a time. Walls, beams and strip footings have their two ends, columns their point, drafted shapes their ends and vertices. Slabs, roofs, openings, platforms and terrain have none. No axis line is drawn on selection.
- **Joins.** Joined walls, beams and footings are linked by `IfcRelConnectsPathElements` (ATSTART, ATEND, ATPATH). `Joins.MoveEnds` moves the other element's joined end with the dragged one by default (`moveJoinedEnds`); T-joins do not follow.
- **Outlines.** Slabs, slab openings, roofs and platforms store a `contour`. Their commands replace the whole contour; no command moves, inserts or deletes one vertex. A roof also keeps `edges[]` by edge index (eave or gable, pitch, overhang). Terrain is no exception: its points are replaced together (`updateTerrain`).
- **Studio.** A solid keeps its `profile` and `guide` draft ids and is rebuilt from them on every change: the link is already live. One profile per solid; sweep takes one profile and one path; there is no loft between two profiles and no two-rail sweep. `studio.setClass` changes the IFC class of a solid.
- **Drafting.** A shape is an `IfcAnnotation` DRAFT with `shape`, `layer`, `color`, `hatch`. The name is automatic ("Line"). There is no role. The property section shows the shape in CAD terms (ends, length, angle, radius, area).
- **Live input.** While drawing, the plan shows the length of a two-point gesture and W × H of a rectangle; no angle, nothing editable. The command line takes `@dx,dy`, `@d<a`, a bare distance; BIM tools take no typed values.
- **Dimensions.** Aligned and linear, chained, associative to edges, grid lines and wall or beam axes, driving values on double-click. No angular, radial, diameter, arc length, slope or spot elevation; the ribbon's "Level" does nothing.
  - Since 27.10.2026 (decision 149) a chain is one object, a string of points (`pts`, `refs`) edited like a polyline: grips on its points, segment middles and line; per-segment driving values; split and join. Older projects' chains (one entity per segment, `chain`/`chainIx`) open as one string each.
- **Cut order.** The engine has it: a class priority set in code (wall 50, slab 60, beam 80, column 90, footing 95) and an element's own `cutPriority`; higher cuts lower. There is no project table and no place to change it; roofs and Studio solids take no part.
- **Properties panel.** Module sections, then the class's declared fields; `element.update` refuses any undeclared key. No user parameters, no custom property sets.

## The work, in order

Each step ends with tests ported or written first, the checks green, and its row in `docs/decisions-pending.md`.

### E1. Grips as a shared mechanism

- A grip gets a kind (`end`, `vertex`, `edgeMid`, `centre`, `radius`, `move`) and an owner (element and index), so the view can merge, filter and draw them differently.
- **Selection rule.**
  - One element selected: dragging its end moves only that end. The joined element stays where it is.
  - Several selected: grips at the same point (within a tolerance) become one grip. Dragging it moves every selected element's end there in one engine command, so one undo step.
  - Today the engine's default moves joined ends too. The UI will pass `moveJoinedEnds: false` and a new `element.moveGrips` command will take the list. What happens to the join is question Q1.
  - **One axis end on its own (decided 25.10.2026).** Even when a shared grip would move several elements, one element's axis end can be moved alone:
    - Alt (Option) while dragging moves only the element the grip is shown for.
    - Tab, while the cursor is over a shared grip, cycles which element it belongs to: one wall, the other, all of them. The owner is highlighted and named in the hint.
    - The rule confirmed on 25.10.2026 stays the default: one element selected moves only its own end; several selected move their shared end together.
- **Edge grips.** The middle of an edge moves the edge parallel to itself, keeping its neighbours' directions. Ctrl or Alt on an edge middle inserts a vertex. Ctrl on a vertex deletes it, if the shape keeps enough vertices.
- **Own angle (decision 865, 25.11.2026).** Ctrl/⌘ held *while* dragging an end grip (`Grip.along`: the fixed other end and the direction) keeps the point on the element's own line: it lengthens or shortens along its angle; snaps are projected onto the line or intersected with it; Ctrl wins over Shift's ortho; with polar on the line is also an "own angle" guide. Polyline and outline vertices lock to the edge before them. Curved elements have no lock. Not at the press: Ctrl at the press of a vertex still removes it.
- **Feedback.** While dragging: the rubber band, the length and angle of the moved segments, snaps, tracking, typed values (E5).
- **Views.** Plans first. Sections and elevations next, for heights and drafted shapes. 3D last, with grips on the active storey's plane (Q4).

### E2. Linear elements: the axis on selection

- Selecting a wall, beam, strip footing or grid line draws its reference line: the location line the element is placed by (core centre, left or right face). The reference line is dash-dot in the accent colour, with grips at its ends and a move grip in the middle.
- A wall's grips sit on its reference line, not on its faces, so a drag keeps the side the wall is drawn from, as ArchiCAD does.
- Columns get a centre grip and a rotation grip.
- Curved walls and beams are question Q3.

### E3. Surface elements: the outline on selection

- Selecting a slab, slab opening, roof, roof opening, platform or terrain outline shows the extrusion outline, with vertex and edge grips (E1).
- **One engine helper, `Contours.Edit`.** It does move vertex, insert vertex, delete vertex and offset edge on a contour, and keeps per-edge data in step: a roof's `edges[]` gets a copied entry on insert and loses one on delete, so the slopes stay with their edges.
- Each module gets one command, for example `architecture.editContour {id, op, index, at}`. Each command is one undo step and is tested against the existing contour tests.
- **Roofs.** The edge grip also shows the edge's slope arrow. A click on the arrow switches eave and gable. Typing gives the pitch.
- **Platforms and terrain.** The same helper works on the platform contour and the terrain's boundary and breaklines.

### E4. Draft and Studio: the source geometry drives the body

- Every drafted shape gets full grips:
  - arcs: ends, middle, radius;
  - polylines: edge middles and vertex insertion and deletion;
  - circles: four quadrant grips for the radius.
- **Selecting a Studio solid** shows the profile, holes, path or axis it is made from, with their grips. A drag edits the drafted shape, and the solid rebuilds (the live link exists). Plan sketches show in the plan. Section sketches show in their section, and in the plan as the cut line.
- The same rules as E1: dragging a shared vertex of two selected shapes moves both.

### E5. Live input while drawing and dragging

- **Dynamic input at the cursor.**
  - It shows two fields next to the rubber band: length and angle, the angle measured from +X counter-clockwise, as in AutoCAD.
  - Typing goes into the focused field, Tab switches fields, Enter takes the values, and an angle typed locks the direction.
  - A small arc shows the angle.
  - It works for walls, beams, footings, grid lines, sections, slab and roof outlines, and every CAD command.
- **An input bar above the view.**
  - It shows the same values in a form: length, angle, Δx, Δy, and x and y absolute or relative to the last point.
  - For walls it adds thickness and height; for an arc, radius and sweep.
  - It is the place to type with a keyboard when the cursor is elsewhere.
- **Kept angle (decision 865).** While an end grip is kept on its line, the angle field shows the element's own angle (with an "Angle kept" tag), a typed value is the change in length signed by the cursor's side, and `=` before it gives the total length.
- **One parser for everything.** BIM tools and grip drags feed their points through the command line's parser, which already reads `@d<a`. Distances take units (`2.4`, `240cm`, `2400mm`) and simple sums (`3+0.25`).
- **One preview.** The plan preview of polylines and polygons shows each segment's length too, not only two-point gestures.

### E6. Names and roles for drafted shapes, and the sweeps they make

- **Names.** Every shape gets a unique name by default: kind plus a number per view (Line 12, Profile 3). The name can be edited in the properties header, and a duplicate is refused.
- **Roles.** A new `role` field, chosen in the properties panel:

  | Role | Use |
  |---|---|
  | `draft` | Construction lines, not printed |
  | `profile` | A closed shape to extrude, sweep or revolve |
  | `hole` | A closed shape cut out of a profile |
  | `path` | What a sweep follows |
  | `rail` | A second path |
  | `axis` | What a revolve turns about |
  | `endProfile` | The profile a sweep ends with |

  Drawing with a role on (a role chooser on the command line) tags the new shapes. The Studio commands then offer only shapes of the right role, and a sketch can list its parts.
- **New Studio operations.** Their order is question Q5.
  - Sweep with a start and an end profile: a loft along a path. Both profiles are resampled to the same number of points, and corners are matched by arc length.
  - Sweep along two rails: the profile is scaled and turned between the rails.
  - Loft through several profiles without a path.

  All stay live like today's solids and are tested on volumes and end faces.
- **Parameters on 2D and 3D geometry.** These are the user parameters of E10, shown on drafted shapes and Studio solids too.

### E6b. Sweep along a straight-sided path with mitred corners (perimeter pavements, kerbs, copings)

What exists already: `Solids.Sweep` mitres the inner corners of an open polyline, with the corner section stretched by 1/cos of half the turn, capped at 5×.

What is missing:
- **Closed paths.** A closed polyline is swept as an open one today: its last corner is not mitred and two end caps overlap at the start. A closed path will give one ring, every corner mitred, the first one included, and no caps (`Loft(…, closed: true)`, which the full revolve already uses).
- **Where the profile sits on the path.** Today the middle of the profile's box sits on the path. A sweep will take an anchor: the profile's left edge, middle or right edge on the path, plus an offset.
  - For a closed path the choice is outside or inside, found from the path's orientation, so a pavement drawn along the building's outer face lies outside it, whichever way the outline was drawn.
  - The anchor and offset are properties of the solid, changeable after.
- **Checks.**
  - A side shorter than what the mitre takes at its two ends makes the section fold. The solid then fails with a message naming the side, instead of crossing itself.
  - Arcs in the path keep being split into short straight pieces, as now.
- **Pavement defaults.**
  - The profile is drawn as a section: width × thickness, with the slope away from the building on its top edge, so the slope follows round every corner.
  - The solid's class is `IfcSlab` with predefined type `PAVING`, or `IfcCovering`. It is measured by area along the path, centre-line length and volume (E9).
  - It lies below walls in the cut order (E8).
- **Tests** before the code:
  - a 10 × 6 m rectangle path with a 1.0 × 0.10 m profile placed outside: volume, corner faces at 45°, no caps, a closed manifold;
  - the same path drawn the other way round: the same solid;
  - an open L path;
  - a side too short: a clear failure.
- **A path from the model (Q10).** Instead of drawing the outline by hand, pick walls and take the outer faces of their chain, kept live, so moving a wall moves the pavement.

### E7. More kinds of dimension

- Each kind is an engine annotation with its own drawing, associative where it can be, and printed in PDF and DXF:
  - angular, between two lines or three points;
  - radial and diameter, on circles, arcs and round columns;
  - arc length;
  - slope, as %, ° or 1:n (Q8), on a roof edge, a ramp or a drafted line;
  - spot elevation, the level mark on plans, sections and elevations, through the existing `Standards.FormatLevel`, which gives the ribbon's "Level" its job;
  - ordinate, from a chosen origin.
- Each kind is a command-line command too: DIMANGULAR, DIMRADIUS, DIMDIAMETER, DIMARC, DIMSLOPE, DIMLEVEL.

### E8. Cut order in Manage

- A **Cut order** dialog in Manage shows the table of classes with their priority and a short note on what cuts what. The project stores the table, and new projects start from these defaults:

  | Priority | Class |
  |---|---|
  | 95 | Footings |
  | 90 | Columns |
  | 80 | Beams and ring beams |
  | 70 | Lintels |
  | 60 | Slabs |
  | 55 | Roofs |
  | 50 | Walls |
  | 40 | Studio solids and proxies |
  | 10 | Furnishing |

- Roofs and Studio solids take part. A Studio solid takes its class's priority (E9).
- An element can still set its own priority in the properties panel, shown as "from the project" or "own".
- Whether priority can also follow materials, the way ArchiCAD's building materials do, is question Q6.

### E9. Studio solids: IFC class and type from the properties panel

- **The panel shows the class.** It lists the building-element classes Lapin knows (wall, slab, beam, column, footing, roof, stair, railing, covering, plate, member, furnishing, proxy…), plus a predefined type and, when there is one, a type object (`IfcBeamType`…). The panel writes through `studio.setClass` and a new `studio.setType`.
- **The class decides the rest:**
  - the quantities: generic solid quantities always (`NetVolume`, `GrossSurfaceArea`), plus each class's own `Qto_*` from the shape, such as length along the path for beams and members, top area for slabs and coverings, side area for walls;
  - the property sets: `Pset_*Common`;
  - the cut priority (E8);
  - the IFC export.
- Changing the class recomputes all four at once.

### E10. The properties panel, rebuilt

- **A grid with a spreadsheet's feel, in Lapin's style.**
  - Each row is a label cell and a value cell, separated by hairline grid lines.
  - Numbers are right-aligned in tabular figures, with the unit as a muted suffix.
  - Computed values are read-only and greyed. A value that differs from the type's shows a small mark.
- **Editing like a spreadsheet.**
  - A click selects a cell. Typing or Enter starts editing.
  - Enter commits and moves down; Tab and Shift+Tab move across; arrow keys move when not editing.
  - Escape reverts. Validation shows inline.
  - Values take units and sums (E5); copy and paste work between cells and elements.
- **Several elements selected:** a value they share is shown, otherwise "varies"; typing sets it on all of them, as one undo step.
- **Groups:** Identity, Type, Geometry, Position, Phases, Quantities, Property sets, Parameters. Groups collapse and remember it, and a filter field searches the rows.
- **User parameters:** "Add parameter" on any element, drafted shape or Studio solid, with a name, a kind (text, number, length, area, angle, yes/no, choice) and a value. They are stored in the element's `params` and exported as an IFC property set (Q7). They can also be defined on a type and inherited.
- **The panel's width** can be dragged, and is remembered.

### E11. Dimensions as the way to edit: walls by a typed distance, levels in elevation (forum topic 404, decision 2211, proposed)

Asked by mxw (topic 404, 09.12.2026, a bump on an earlier request): edit walls directly through the dimension values in plan, as in Revit (click the temporary or a permanent dimension, type a distance, the wall moves), and edit a **level** in elevation through the dimension next to it.

**What exists (verified on main at 24d583cbd).**

- **Temporary dimensions of a selected wall, column or beam in plan** (decisions 693, 733, 738, 932; `ui/src/viewport/LineTempDims.tsx`, `lineDims.ts`, `TempDimMarks.tsx`, the engine's `view.dimLines`): across to the neighbouring walls and grid axes, along from the free ends, and the wall's length on each face. A value is clicked and typed, Enter commits and the wall moves in one undo step (the free end for a length, the wall for a distance across); the dots at the ends cycle the reference (axis, faces, core, centre of the core), a right click makes one the default (File, Preferences, Grid and snaps, Temporary dimensions; the Wall, Column and Beam tools' bars). They also show while drawing, read-only. So in plan the Revit way of editing a wall by a typed distance already exists for walls, columns and beams.
- **Permanent dimensions that drive** (`ui/src/viewport/dimensionEdit.ts`, `drafting.setDimensionValue`): a dimension held on wall faces, axes or grid lines, double-clicked: the value typed moves the element, and in a string what follows it (a segment is chosen under the cursor). A dimension with no element on either end says so. Angular dimensions drive likewise. The double-click can be turned off for texts only, not for dimensions.
- **Temporary dimensions of doors, windows and wall openings** in plan, sections and elevations (decision 511), and of grid axes (forum 78).
- **A level's data:** a storey has `elevation` and `height`, edited in Properties and the project browser; elevations draw each storey's level mark and spot elevations can be placed (`Standards.FormatLevel`).

**What is missing.**

1. **A single click on a permanent dimension's value** (Revit's way) does not edit it; the double-click does, and it is not announced anywhere. Temporary dimensions do not turn into permanent ones from the plan in one gesture where the user asked for it (the `permanent` callback exists on the marks, the gesture is not general).
2. **Other elements:** slabs, roofs, platforms and openings in slabs have no temporary dimensions (they have no grips either, `docs/plan-direct-editing.md` E1, E3); curved walls have them, sections and elevations have them for openings only.
3. **Walls in sections and elevations** show no temporary dimensions for their heights or offsets from the level.
4. **Levels:** no temporary dimension on a level in an elevation or a section: neither the height to the level below and above, nor a way to type a new one. Changing a storey height is a property field, far from the drawing.
5. **Chains and groups of dimensions** with temporary dimensions between them when one is selected are planned (`docs/plan-dimension-chains.md` D3).

**Proposal**, in the order of size:

- **T1. Click to edit a permanent dimension** (small, interface only). A click on the value of a selected driving dimension opens the same in-place box as the temporary dimensions' (Enter commits, Escape leaves), the double-click stays; a Preferences switch (Mouse) for those who click to select and do not want the box. A tooltip says what the value will move ("the wall moves to match"). Commands are unchanged (`drafting.setDimensionValue`).
- **T2. Levels in elevation and section** (medium). Selecting a level's mark in an elevation or a section shows temporary dimensions to the level below and above (the storey heights) and, optionally, to the project's ±0.00; a value typed sets the storey's `height` or `elevation`, in one undo step. Two modes the user chooses (the dots at the ends cycle them, as for walls): **move this level and keep the others where they are** (this storey's height and its neighbour's change), or **shift the levels above** (the heights of the others stay). What the elements on a moved level do is the open question below. A level mark's grip in the elevation drags it, the temporary dimension shown live.
  - **Built (29.12.2026, decisions 4983–4985, forum topic 404 follow-up).** The rule, the refusal and the two ways of typing are on main: `storey.moveLevel` {id, elevation | by, shift} (one undo step, ids kept). Keep mode (the default): the level moves between its neighbours, its top kept where it was, the storey under it keeping its top on it. Shift: the level and all above move by as much, every height kept. Selecting a level in a section or an elevation shows its temporary distances to the level below and above (`ui/src/modules/core/LevelDimsInView.tsx`, from the level mark's `data.level` drawn by `Views.cs`); the dot at a distance's end switches keep and shift; a click on the marker's number asks the new elevation with the same choice. A level dragged or moved in the view (`element.transform`) now keeps the storey below's top on it too. Every element whose height is read from the levels follows: on the level, it keeps its base offset; a wall or a column whose top is on it stretches or shrinks (WallTop, ColumnTop), beams with it; an unconnected height stays. A move that would pass another level, or leave a wall or a column with no height, is refused naming it (`LevelMoves`, `ILevelHeights` per module), on all three paths (`storey.update` too), so the review (decision 2776) answers why instead of drawing a red problem.
  - **Left (stages, not built):** (a) a level mark's grip dragged in the view with the temporary distance shown live; (b) the optional distance to ±0.00; (c) Andras's "change the drawing only, not the model" option (no model change: a level mark moved as an annotation); (d) floors staying put while the walls under them stretch (Revit's attached floors: a separate rule, still open below); (e) tinting the review's colours in the elevation itself.
- **T3. Walls in sections and elevations** (medium): a wall's base and top offsets from the level as temporary dimensions, typed to change `baseOffset` and `topOffset`/height (the plan's properties already have these fields).
- **T4. Slabs, platforms and roofs' edges** (depends on E1 and E3): temporary dimensions from an edge to its neighbours, typed to move the edge; with the grips of E3.
- **T5. Dimension chains** (`plan-dimension-chains.md` D3): the chain's offset and gap as temporary dimensions when selected.
- **T6. The Dimension tool picks what a temporary dimension measures** (forum topic 432, Leo9idas, 09.12.2026; decisions 2340–2342; built). The ask: a dimension placed with the tool should hold on a wall's face the way one converted from a temporary dimension does, and the tool should offer faces, axis, core and grid lines as the temporary dimensions' end dots do, so that the two are the same object, driven by typing the value.
  - **What (a) turned out to be.** Reproduced in the app (a layered wall and a one-layer room, 1:100): over a face the cursor does snap (**Nearest**, the hourglass, no "face" label) and the point holds on the face (`edge`), and typing the value moves the wall. Two things made it look otherwise. (1) A real bug: a point on a corner or where a wall ends on another (the **Endpoint** snap, on two faces at once) held on the first face found, often the wall measured along (`addDimension`, `moveDimensionPoint`, `insertDimensionPoint` and a string's next points did not give `Associate` the string's direction, as the exterior dimensions do), so typing the value moved nothing ("Both ends hold on the same element") or the wrong wall. Fixed: they pass the direction, and of two faces as near the one across it wins (decision 2340). (2) By design, a plan in **Without finishes** (the default style) does not draw the plaster, so its face can be neither snapped nor held: a point clicked there held on the core face 20 mm away and moved onto it.
  - **What T6 does.** While a dimension's point is asked (Dimension smart, aligned and linear; DIMALIGNED, DIMLINEAR; a chain's and a baseline's next points), ↓ and ↑ cycle what the point holds on over a straight wall, a column or a beam: **As snapped** (today's way, the default), near face, far face, near core face, far core face, centre of core, axis, from the storey's `view.dimLines`, the lines the temporary dimensions measure (`ui/src/modules/drafting/dimHold.ts`). The reference under the cursor is lit and named by the cursor (`Step.highlight`); the bar's list (`data-dim-hold`) shows and sets it; it is kept on the computer (`lapin.dimension.hold`), as the string's mode is. Near and far are toward the previous point (the first point: toward the cursor), as a temporary dimension's "the other's near face". A place the element lacks stands for the nearest it has (a one-layer wall's core faces are its faces).
  - **The same object.** The point clicked goes onto that line, and `drafting.addDimension` gets `holds` (per point, the element). The engine holds it on a face the view draws there (`edge`, which follows thickness changes), else, for a wall or a beam, on the line parallel to its axis through the point (`axis` with `off`: the centre of the core, a face the view leaves out), else (a column) at the point in its frame (`local`). A temporary dimension made permanent sends the same `holds` (its two elements), so the two paths make one kind of dimension, and a converted centre of core no longer slips onto the nearest drawn edge or the axis.
  - **Why ↓ ↑, not Tab.** Tab is taken in that command: the box by the cursor's fields (dynamic input), a linear dimension's direction at the line's step and a chain's points, and with no box open the panels (`app.togglePanels`). The arrows nudge a selection only when no command runs, so they are free while a point is asked. The end dots of a placed dimension cycling its references (as a temporary dimension's) would be the next step, with a command that holds an existing point again.
  - **Grid lines** already hold (`grid` refs) and are not in the cycle: over a grid axis the snap is the axis.
- **Hosting** (`docs/plan-hosting.md`): a hosted element's dimension to its host's face or end is a temporary dimension of the same kind; it is the same component, not a new one.

**A level move reviewed in 3D before it is made (forum topic 404, post 5, mxw; decision 2776, built).** mxw asked for an intermediate step: the change shown in 3D over the rest in halftone, red what would be removed or merged, green what would be extended or made, and a click to confirm.

- **What the engine does today when a level moves** (verified on this branch). `storey.update` changes only the storey's `elevation` and `height` (`keepTop` keeps the top where it is; `top` sets the top); `element.transform` on a storey (a level dragged or moved in a section or an elevation, report #264) adds the move's height to its `elevation`, its height kept. Nothing else is written: every element's heights are worked out from its storey on every build. So what stands on the level goes with it (its `baseOffset` kept); a wall whose top is `above` or a storey's id (`WallTop`) has its top at that storey's level plus its `topOffset`, so walls reaching the moved level grow or shrink, and on the topmost storey a wall goes to the storey's own top (`keepTop` with the base raised shortens it). A top that would end at or below its base left the wall at its own stored height and said so (`WallTop.Problem`, a build diagnostic); since decision 4984 a level move that would do it is refused, naming the wall. Nothing is deleted or merged by a level move today, and no element is made; beams (`topOffset` from the level above), roofs and stairs (`topStorey`) follow by the same rule of reading the levels when they are built.
- **The dry run** (`Session.PreviewImpact`, `doc.preview` with `impact: true`). The command runs on the engine's copy of the model, by its own handler, in a transaction given back (the mechanism Trim/Extend/Fillet's halftone already uses, decision 1792): no undo step, no diff, no journal, GlobalIds untouched. The elements looked at are exactly those the session's own rebuild would take after the edit: the readers of what it touched (`TouchedKeys`, now shared with `DiffOf`), so for a level move the elements on that storey and those whose build reads it (the walls going up to it, those reading the storeys' order) and nothing else. Each is built on the copy and set against its build now: `moved` (same box elsewhere), `extended`, `shortened`, `changed`, `added`, `removed`, or `same` with a new `problem` (a diagnostic its build did not have). Boxes before and after are answered in world coordinates. It costs what the edit's own rebuild costs, once per typed value, never per frame; the near-reads second round (seams with neighbours) is not taken, so an element touched only through a neighbour's seam is not listed. A guest may ask it as `doc.preview` (an editor, under the same rule).
- **The review** (`ui/src/viewport/impactReview.ts`, `ImpactReviewBar.tsx`). `execute` asks its reviewers before an edit is sent (`executeReviewers`, engine/session.ts); the level reviewer holds `storey.update` with a level given and `element.transform` moving a storey. While held, the 3D view tints red what would be removed or broken, green what would be extended or made, amber what would change otherwise, leaves what only moves with its level as it is, fades the rest at the project's scope halftone, and draws the reshaped elements' boxes after the change in their colour. A bar over the views counts each colour; Enter or Confirm makes the same command (one undo step), Esc or Cancel drops it.
- **When** (Preferences → General → Level changes): **auto** (the default) holds it when something would be removed or left with a problem, or when at least 10 elements would change shape (`REVIEW_FROM`); elements that only move with their level never count, since that is what a level move is; **always** whenever anything is touched; **never**. Ten is a guess for "more than a single bay": a house's ground floor has about that many walls going up to the floor above, so raising a typical house's first floor shows the review and a one-room test does not.
- **Reusable.** Any command can be reviewed: a new reviewer names the commands it holds; the engine's dry run is generic (any command, any element kind that builds geometry).

**Open points for the user (E11, the review).**

- **Red has nothing to show for a level move today**: no element is deleted or merged by moving a level. Red is used for elements left with a problem (a wall top under its base). Should a level move ever delete or merge (a wall that would have no height, a floor on a level moved onto another level's)? Recommended: no; the problem is shown and the wall keeps its own height, as now.
- **Floors and roofs**: a floor stands on its level (it moves with it, `moved`); a roof's wall plate is from its storey's top. Neither is reshaped by the engine when a level moves, so the review shows them moving or not at all. If floors should instead stay put and the walls under them stretch (Revit's "attached"), that is a separate rule to decide.
- **Levels crossing**: a level moved past another changes which storey is "above" for every wall; the review shows it, but the order of storeys is not refused. Should a move that reorders levels be refused, or asked about?
- **The threshold** (10 reshaped elements in auto) and the default (auto rather than always): to confirm.
- **Elevation and section views**: the colours are drawn in the 3D view only; a review started in an elevation shows the bar there and the colours in the 3D pane if one is open. Tinting the elevation itself would need the engine's drawing to take the looks (not done).

**The user's answers (29.12.2026, "go with the recommendations", decisions 4983–4985).**

- A level move never deletes or merges: an element that would be left with no height refuses the move, naming it, instead of keeping its stored height with a problem (the review's red stays for problems other commands leave).
- Levels crossing: refused. A level moves between its neighbours; shifting the levels above, never under the one below.
- Question 1: as recommended (everything on the level keeps its offset and goes with it, tops on the level follow, own heights stay), one undo step; the review's counts are the one-line summary.
- Question 2: keep the levels above is the default; shift is the dot's and the box's option.
- Question 3 and 4: T1 was built (decision 4947); T2 as above; T3 next.
- Floors staying put (attached), the threshold of 10 and tinting the elevation: unchanged, still open.

**Questions for the user, with the recommended answer.**

1. **Moving a level: what do the elements on it do?** Recommended: everything on the level keeps its offset from it and goes with it (walls, slabs, doors); walls that reach from this level to the next keep their top on the next level, so their height changes. Elements with an absolute elevation set stay. Shown before the change in one line ("14 elements move, 6 walls change height"), and one undo step.
2. **Default mode when typing a level's height:** shift the levels above, or keep them? Recommended: keep the levels above (the usual building rule: other levels are fixed by the design), shift as the option on the dot.
3. **Click or double-click to edit a permanent dimension?** Recommended: click on a selected dimension's value, double-click stays; a switch in Preferences.
4. **Order:** T1, then T2, then T3. T4 follows E3. Agreed?

## Order and size

| Step | Depends on | Size |
|---|---|---|
| E10 panel grid (without parameters) | — | medium |
| E1 grips mechanism | — | medium |
| E2 axes on selection | E1 | small |
| E3 outlines | E1 | medium (engine + UI) |
| E5 live input | E1 (drag feedback) | medium |
| E4 Draft/Studio grips | E1, E3 | small |
| E8 cut order | — | small |
| E9 Studio class and type | E8, E10 | medium |
| E6 names, roles, new sweeps | E4, E10 | large (geometry) |
| E6b closed and anchored sweeps (pavements) | — | small; can go first |
| E7 dimensions | E5 (input) | medium |
| E10 user parameters | E10 grid | small |

I would start with E10 (the panel grid) and E1 together, because everything after them shows up in one or the other.

## Open questions

- **Q1.** One wall selected, its joined end dragged away: is the join dropped, or does the other wall keep its end and the join stay as long as they still touch? Proposed: keep it while they touch (today's `Refresh` does that); a corner pulled apart loses its join.
- **Q2.** Two walls selected but only one end dragged that is not shared: only that wall changes. Correct? (The selection rule itself, and moving one axis end alone with Alt or Tab, are decided.)
- **Q3.** Are curved walls and curved beams (arcs) part of this work, or later?
- **Q4.** Grips in sections and 3D: plans first, sections second, 3D later. Agreed?
- **Q5.** Which Studio operation first: sweep with two end profiles, sweep along two rails, or loft through several profiles?
- **Q6.** Cut order by class only (with per-element exceptions), or also by material and per type, as ArchiCAD does with building materials?
- **Q7.** User parameters on export: one property set `Pset_Lapin_Parameters`, or named groups of your own (each group its own set)?
- **Q8.** Slope dimensions by default in %, °, or 1:n? A different default for roofs and for ramps or terraces?
- **Q9.** Dynamic input: the angle from +X counter-clockwise (AutoCAD), or relative to the previous segment as an option too?
- **Q10.** Pavements: is a drawn path enough at first, or should the path come live from the walls' outer faces (moving a wall moves the pavement)? And their class: `IfcSlab` PAVING or `IfcCovering`?
