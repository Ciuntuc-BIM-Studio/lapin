# Arrays, Sweep / Follow Me and drawing in 3D (forum topic 381)

Forum topic 381 (ravk, "Expanded functionality: Array, Sweep, 3D modeling") asks for three groups of things, plus ideas to explore. This plan says what Lapin already had for each request on 05.12.2026, what stage 1 builds (decisions 1176–1178), and what is left for later stages.

## 1. What already existed

### Arrays (decisions 448, 481, 531, 577, 597, 709)

- **Modify → Array** (`element.array`) in a row, in a grid (columns × rows × levels), round a centre, and along a path, on elements, groups and drafting alike. The step can be typed or clicked (ARRAYSTEP), the centre typed or clicked (ARRAYCENTRE).
- An array keeps its arrangement as a `LapinArray` resource. The **Array** section in Properties (on any copy) changes the count, the steps, a grid's rows and levels, the angle and centre, and along a path the spacing, start and end distances, the offset, the orientation (along the path or fixed), the turn-round and the height (as the original, on the ground or on the line). `array.update` places the items again: the items that stay keep their GlobalIds, new ones are copied from the original, and the surplus is deleted. **Select the array** selects every copy, so the whole array moves, rotates or is deleted at once, and **Explode** ends the arrangement. Each change is one undo step.
- **Path arrays** follow a drafted line, polyline, arc, circle, a wall's or a beam's axis, a road, a ditch or a site feature line. The path element is followed live: edit it and the copies move along it. A count shares the copies out, a spacing puts as many as fit, and both together give that many at that spacing. A **spline** drafted in a plan was already followed (drafting's `ShapeArrayPaths` reads it by its chords) but was not said in the guide.
- The engine's row rule already had `fit` (an extent filled, the count shared out over it). The interface did not offer it.
- BBIM blocks' arrays (decision S0–S8 in the private repo) are their own resource and are not touched here.

### Sweep and Follow Me (decisions 90, 297, 376, 1068, 1104)

- **Sweep** (`studio.sweep`): a closed profile and a path drawn on the same view, the profile placed on the path (centre, left, right, outside, inside), with twist, scale at the end, rise and turns (a helix), an end profile or a second rail.
- **Follow Me** (`studio.followMe`, FM), SketchUp's: a face picked in 3D (or its region) swept where it stands along a drafted line, polyline, arc or circle on any view, or round the outline of another face. Corners are mitred.
- **The parts editor** (0.1.2618, decisions 1068 and 1104): a part's sweep follows a path in space (points or several linked sketches, optionally smooth), with twist, scale at the end, rise and turns, so spirals and helices exist inside parts.
- **Profile libraries**: the project's profiles (`LapinProfile`, Manage → Profiles…, with a catalogue of ready-made ones) used by wall sweeps, reveals and strip footings, and the steel section library (`BuiltInProfiles`, EN sections) used by beams and columns.
- Missing: Follow Me took only a face as its profile, only a drafted line or a face as its path (no splines, no 3D edges, nothing off a plane), had no "keep upright" option (a path that turned and climbed rolled the section), and its path stayed drawn.

### Drawing in 3D (decisions 272, 374–378, 1079–1082, 1086)

- The direct sketch tools (Line, Rectangle, Circle, 2-point arc, Offset, Tape measure) draw on the face under the cursor, SketchUp's way, one click a point. ↓ or Shift locks a wall's side or a sloping face before the first click, ↑ the level (decision 1082). After the first point, → ← ↑ lock the red, green and blue axes and ↓ the last edge's way, and Shift holds what is inferred (decision 374).
- Move and Copy in 3D (decision 399 and the plan for the 3D tab) snap to ends, middles, edges, faces, guides and grid axes; → ← ↑ lock an axis, Ctrl switches Move and Copy, `*5` and `/5` make rows (decision 1082). Tab cycles overlapping elements in 3D (decision 1086).
- Push/Pull, the tape measure and guides, Sketch on face and work planes, and components (instanced groups) exist.
- Missing: lines in space that are not on one plane, X/Y/Z as axis keys, and taking an edge or a face's boundary whole while drawing.

## 2. Each request, and what is done

| # | Request | Before | Stage 1 (05.12.2026) |
|---|---|---|---|
| A1 | Edit arrays more completely, not only their creation parameters | Count, steps, path settings editable in Properties; Select the array; Explode | **Grips** in the plan on the array's first copy: a path array's start and end (dragged along the path they set the start and end distances, `array.update {startAt, endAt}`), a row between two points' end (`endAt`). **Change the path** in Properties (ARRAYREPATH, `array.update {along}`). A row between two points shows its end and its spacing to change. Moving, rotating or deleting the whole array is "Select the array" then any tool, as before. |
| A2 | An array between a start and an end point (Revit) | Engine's `fit` only, not offered | **Start and end points (the last on the end)** in the row's *Step given by* (ARRAYFIT): click the base point, then where the last copy goes; by the count (shared out, Revit's *Last*) or by a spacing (as many as fit). Kept as `fit` + `base` (+ `spacing`) on the array. |
| A3 | A path array (Blender, SketchUp) | Existed: lines, polylines, arcs, circles, walls, beams, roads, feature lines; count or spacing; along the path or fixed | Said and tested for **splines**; grips and Change the path (A1). A path in 3D (a 3D path, below) is stage 2. |
| S1 | Profile from a library or a custom sketch | A face only | Follow Me's **Profile**: a face picked, **a closed sketch picked** (any view), or **from the profile library** (a project profile, or a steel section by name), placed square to the path at its start, upright, turned by an angle. The ready-made profile is kept on the solid as a copy (`libraryProfile`: name and rings). |
| S2 | One or several picked 3D edges as the path, converted to lines or polylines | A drafted line or a face's outline | Follow Me's **Path → Edges of the model**: the edges clicked one after another (any order, either way) are joined end to end into a **3D path** (`LapinPath3D`, `studio.path3d {edges}`), which is the solid's path. A branching or broken chain is refused, said. |
| S3 | A spline as the path | No | A drafted spline is a path; a 3D path can be a smooth curve through its points (`smooth`). |
| S4 | Hide the 2D and 3D path after creation, shown only while editing | No | **Hide the path** (Follow Me's bar, and the solid's properties): `studio.hidePath` marks the path (`pathHidden`), which plans and 3D then leave out; while the solid is selected the 3D view draws its path dashed (`studio.sweepPath`). One undo step. |
| S5 | Keep the profile horizontal, no twist | No | **Keep the profile upright** (`upright`): at every bend the section is turned back by what carrying it would roll it (the rule a rising sweep already used), so its up stays the world's up. Tested: an L that turns and climbs 2 m in 4 m keeps a 0.4 m wide bar's width level (its end's height 0.0894 m, the 0.1 m height tilted by the climb; over 0.15 m rolled without it). |
| D1 | Screw paths | Helices exist in sweeps (rise, turns) and in parts | Stage 2 (§4). |
| D2 | Lines and polylines in 3D space, a single click per point | Lines only on one plane (the face or the level) | **3D polyline** (K3): one click a point anywhere in the model, snapped as Move is, axes locked by → ← ↑ or X Y Z, lengths typed, Ctrl+click on an edge adds it whole, *Smooth curve*, a click back on the first point closes it. Makes a 3D path: drawn in 3D, its shadow dashed in plan, moved, copied and raised like other elements, exported to IFC as an annotation curve. |
| D3 | With a face or edge locked (Shift), Ctrl+click an edge for a line of the whole edge; Ctrl+click a face for its boundary as lines or a polyline | No | **Line** tool: Ctrl+click on an edge before the first point makes the whole edge a line; Ctrl+click on a face makes its boundary a closed polyline on it (a sketch on the face, or on the level), to push, pull or draw over. |
| I1 | Lock drawing or moving along X, Y, Z by X, Y, Z or the arrows | Arrows existed on the sketch plane and in Move | **X, Y, Z** lock red, green, blue as → ← ↑ do, in the direct sketch tools, Move/Copy in 3D and the 3D polyline; only while nothing is typed (so `5x` stays a value). Both kept. |
| I2 | Edit lines, edges and faces freely in X, Y, Z | Push/Pull, sketch grips on planes, SubD cages | Stage 3 (§4). |
| I3 | A transformation gizmo | Axis drags (the push/pull arrow, the 3D move arrows on grips) | Stage 3. |
| I4 | Multi-object edit mode (select, Tab, edit together) | One sketch at a time (Edit sketch), one cage at a time | Stage 3. |

## 3. Stage 1 (built, decisions 1176–1178)

- **1176 Arrays.** Engine (`Arrays.cs`): a row's `spacing` with `fit` (as many as fit, the count worked out); `array.update` takes `startAt` / `endAt` points (a path's start and end distances projected on the path, `ArrayPath.Station`; a row's `fit` from its base point); refuses an end drag on an array that has none. Interface: the row's third way (ARRAYFIT, `betweenArgs`, a live ghost), the Array section's *Between two points* fields and *Change the path* (ARRAYREPATH), the grips (`arrayGrips.ts`, through a new `'*'` grips entry any module may give, on the first copy only so several selected copies drag once). Tests: `ArrayBetweenPointsTests` (5), `arrayBetween.test.ts` (6).
- **1177 Follow Me.** Engine (`StudioModule.FollowMe.cs`, `StudioModule.Paths3D.cs`): the profile from a sketch or a library (`libraryProfile`), the path from a 3D path, edges, points or a drafted spline; `upright` (`Solids.SweepShape.Upright`, a vertical piece kept as it comes); `hidePath` / `pathHidden` (drafting's `Marks` and Studio's 3D lines leave a hidden path out); `studio.sweepPath`. A ready-made profile on a 3D path or a plan's line moves and copies with its path (`StudioPlacement`), and deleting the solid deletes its 3D path. Interface: Follow Me's bar (`followMe.tsx`, `followMeModel.ts`), the solid's *Hide the path* and *Keep the profile upright*, the selected solid's hidden path drawn in 3D (`SweepPath3D`). Tests: `StudioSweepPathTests` (6), `followMeModel.test.ts` (2).
- **1178 Drawing in 3D.** `LapinPath3D` (Studio), `studio.path3d` / `studio.updatePath3d`; the 3D polyline overlay (`viewport/Path3D.tsx`, shared with Follow Me's edge picking), Ctrl+click in Line (`ctrlPick`), X/Y/Z (`letterAxis`, `letterArrow`) in Sketch3D, Move3D and the polyline. Tests: `path3dModel.test.ts` (5).
- Guide: `docs/user/groups.md`, `docs/user/studio.md` (EN and RO); scenes `array-between`, `studio-follow-path`; strings in all 16 languages.

## 4. Later stages (proposed)

- **Stage 2: paths in space for arrays and screw paths.** An array along a 3D path (copies placed in space, turned with the tangent and, optionally, the path's normal): `ArrayPath` gains a 3D variant; `level: path` in place of the plan's ground or line. A **helix** 3D path (radius, pitch, turns, left or right hand, start angle) as a 3D path kind, so Follow Me makes screw threads, spiral rails and coil springs with the profile kept upright or square to the helix; the parts editor's rise and turns stay as they are. Grips on a 3D path's points in 3D (the SketchGrips3D pattern). Medium.
- **Stage 3: free editing in 3D.** A gizmo (three arrows, three planes, three rings) on what is selected, for Move/Rotate, then on a Studio solid's vertices, edges and faces (moving a face of an extrusion = editing its sketch or adding a push step; of a SubD cage = its cage points); multi-object edit mode (Tab on several Studio solids: their sketches, paths and cages shown and editable together, one undo step per drag). Large; needs a decision on which solids are editable this way (§5, Q5).
- **Stage 4: arrays as a whole.** An array's own grips in 3D, a "move the array" handle that moves every item without selecting them, and arrays of arrays. Small to medium.

## 5. Open questions, with recommended answers

1. **Should a Follow Me solid made from edges of the model follow those edges when the model changes (a flashing along a roof's eave that moves with the roof)?** Recommended: not in stage 1; the edges are copied into a 3D path the user can edit. A live link to another element's edges (by its GlobalId and a stable edge reference) is stage 2, for roofs and slabs first.
2. **Where does a 3D path belong in the project browser, and is it exported?** Recommended: on the storey nearest its lowest point (as now), under its own class "3D path"; exported to IFC as an `IfcAnnotation` with its 3D curve (as feature lines are), never as a building element.
3. **Hidden paths in plans: shown when the solid is selected in a plan too?** Recommended: yes in stage 2 (the plan's selection overlay draws the path dashed); in stage 1 only the 3D view does, and unticking *Hide the path* shows it again.
4. **Keep upright: by default on for ready-made profiles?** Recommended: off by default for all (SketchUp's behaviour, and the existing solids keep their shape); the bar remembers the last choice for the session.
5. **Free editing (stage 3): which solids?** Recommended: Studio solids and SubD cages only; native elements (walls, slabs, beams) keep their own grips and dialogs, so the model stays parametric.
6. **X, Y, Z when the SketchUp shortcuts are on?** Recommended: X, Y, Z lock axes only while a 3D drawing or moving tool has its first point; with no point down they are free for shortcuts, as now.
7. **An array between two points in 3D (the end higher)?** Recommended: stage 2, with the end clicked in 3D (the fit's z is already kept by the engine).
