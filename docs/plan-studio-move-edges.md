# Studio: moving a solid's edges and vertices in 3D, SketchUp's way

Approved 23.12.2026 (decisions 4427–4438, every proposed answer of §10 taken); S1 built (decision 4447), S2 built (decision 4478), S3 built (decisions 4487–4489), S4 built (decisions 4503–4507), S5 next. Forum topic 601 "Help me how to create this object as easy as in SKP":

- **Robby** (post 1) could not select a line and move it so that a box becomes a roof; he got there (post 4) by making an object, extruding and offsetting it.
- **benlungu** (post 3): "sometime we just need to explore ideas where simple tools like extrusion, loft, or to split a face with a line and move edge or point makes a big difference. I know that now if you create a line on to a face and use the push and pull it splits the face, but if you try to move the edge is not anymore. In the future will be good that a line drawn on face automatically cuts the face and you can move the line or point like in Robby's example."

The ask, plainly: draw a line across the top of a box and pull the line up, and the box is a gable house; pick a corner of a block and drag it, and the block follows. This plan says how, fitted into what Studio already has. It belongs beside `docs/plan-direct-3d-modelling.md` (faces, edges and boundaries as a selection, stage 2 there, done) and `docs/plan-studio-sketch.md` (lines split faces, stage B there, done); it uses the command layer of `docs/plan-unified-modelling.md` (decisions 3800–3808) and the steps of `docs/plan-studio-editor.md` §5 (decision 199). It does not open the kernel question of `docs/plan-studio-freeform.md` §5: it stays on planar-faced bodies.

## 1. What exists (read in the code on 23.12.2026)

| What | Where | What this plan takes from it |
|---|---|---|
| The body: a closed, orientable polyhedron with planar faces (`Solid(Vertices, Faces)`, each `Face(Outer, Holes, Normal)` indexing one vertex pool), half-edges derived on demand (`Topology.Build`) | `engine/src/Geometry/Lapin.Geometry/Solid.cs`, `Topology.cs`, `SolidBuilder.cs`, `SolidFromMesh.cs` | Moving a vertex is moving one entry of the pool: every face that uses it follows, the topology stays. Planarity per face is the one thing a move can break. |
| A Studio solid: an `operation` (`extrude`, `sweep`, `loft`, `revolve`, `followMe`, `primitive`, `prism`, `subd`, `body`) that builds a base body from a sketch or its own numbers, then `features`, the steps done in order on it (`pushPull`, `chamfer`, `fillet`, `shell`, `slice`, `array`, `move`, `rotate`, `mirror`, `scale`, `deform`, `flow`), then `placed` | `Modules/Studio/Lapin.Studio/StudioModule.Geometry.cs` (`Made`, `Base`), `Features.cs` | A history of sketch + steps: a sub-element move on such a solid is a new step, redone after the sketch changes. |
| A `body` solid: no history, its triangles stored in `solidBody` (`StoredBodies.Write`), read back by `SolidFromMesh.Build` (coplanar touching triangles become one face) | `StudioModule.Edit.cs` (`MakeSolid`, `studio.fromElement`), `StudioModule.SavePart.cs`, `ForeignSolids.cs` | A direct edit of the stored body. A non-planar face stored as triangles reads back as its folds, with nothing else to do. |
| Lines split faces: the drafts drawn on a face lie on the reference plane at the face (`FacePlane`), and the region round a click is worked out on demand (`RegionOnFace`, `SketchRegions.RegionAt`); the body itself is never split | `StudioModule.OnFace.cs`, `StudioModule.Regions.cs`, `Geometry/SketchRegions.cs` | The split is imprinted into the body only when a move needs the line as an edge. |
| How a step finds its face or edge again: a point and a normal (`BrepPick.Face`, nearest face facing the same way whose outline holds the point), an edge by its two ends (`BrepPick.Find`); a sweep along edges keeps each edge's ends and the normals of its two faces (`pathRef`, `StudioModule.EdgePaths.cs`) | `BrepPick.cs`, `Features.cs`, `StudioModule.EdgePaths.cs` | Picks of this plan are kept the `pathRef` way (§4.5). |
| The selection filter: Faces, Edges, Boundaries, a chip naming what is selected with what can be done (Push/Pull, DME on a face; Fillet, Chamfer on an edge) | `studio.subAt` (`StudioModule.SubPick.cs`), `ui/src/modules/studio/SubPick3D.tsx`, `subPick.test.ts` | Gains **Vertices**, and **Move** on an edge, a vertex or a splitting line. |
| The SubD cage editor: pick points, edges, faces (1/2/3), drag with the model's snaps and the axis keys, typed distance or `dx,dy,dz`, a distance typed after the release redoes the move (one undo step), Tab autohold | `SubDEdit3D.tsx`, `subdStore.ts` (`applyMove`, `redoMoveAs`), `studio.subdCage`, `studio.subdEdit` | The same interaction, word for word, for a solid's own edges and vertices. Its drag is factored out and shared. |
| Move and Copy in 3D, the 3D snapping core, the gizmo | `viewport/snap3d.ts`, `moveIn3d.ts`, `Gizmo3D.tsx`; `docs/plan-3d-modelling.md` stages A and D | The snaps, axis locks and typed values; the gizmo shown on a sub-selection too. |
| The exact body of a Studio solid (planes, cylinders, cones… derived, never stored, refused when the body differs from it) | `StudioModule.Exact.cs`, `docs/plan-studio-freeform.md` §9 | Tells which faces are curved (§4.6). A moved body differs from its exact one, so the export falls back to the faceted body by itself. |
| IFC export of a body: `IfcFacetedBrep`, or one face set over a shared point list | `Platform/Lapin.Ifc/IfcExport.cs` (`FacetedBrep`, `FaceSet`) | A moved body is planar faces: written exactly. |

What is missing: nothing moves one edge or vertex of a solid with its neighbouring faces following. Move 3D and the gizmo move whole elements; a drafted line on a face, moved, is only a line; sketch points move on their own plane only; the SubD cage editor works on cages only.

## 2. What users do

1. **Pick.** With **Select faces and edges** open (Studio → Modify) and **Edges** or the new **Vertices** on, hover a Studio solid: the edge under the cursor lights as a thick line, a vertex as a dot (vertices win within a few pixels, then edges, then faces, as `studio.subAt` already ranks them). A line drawn across a face is picked as an edge too (it is lit as one: it splits the face). Click to pick, Shift-click to add or take off (several edges and vertices move together, S4). The chip names it: *Edge of Extrude 2, 2.00 m*, *Vertex of Box 1*, *Line across the top of Box 1*.
2. **Move.** **Move** on the chip, M (or MV, the command line's MOVE, any alias, Rhino's MoveEdge / MoveVertex words, §6), or the gizmo when it is on. Then as Move 3D and the SubD cage: click a base point (or start from the pick itself), move the pointer, click the end.
   - **Axis locks:** <kbd>→</kbd>/<kbd>X</kbd> red, <kbd>←</kbd>/<kbd>Y</kbd> green, <kbd>↑</kbd>/<kbd>Z</kbd> blue, <kbd>↓</kbd> the edge last inferred; the same key lets go; Shift keeps the direction inferred now.
   - **Typed distance:** `500` along the way the pointer points, `dx,dy,dz`; Enter. After the release a distance typed and Enter redoes that move along the same direction, still one undo step (SubD's `redoMoveAs`).
   - **Inference** (SketchUp's): Endpoint, Midpoint, On edge, Intersection, On face, the axes, Parallel / Perpendicular to edge, guides; and one new: **In the plane of** a neighbouring face (magenta, named: *Keeps "Top face" flat*), so a vertex can be slid on purpose where a face stays flat; on an edge, the line where two neighbouring planes meet.
   - **Preview:** the solid deformed live as the pointer moves; a face that will fold shows its fold line dashed; a move that will be refused draws the preview red and the chip says why (§3.3) before the click.
   - **Fold the other way:** <kbd>Alt</kbd>/<kbd>⌥</kbd> during the move (SketchUp's modifier for auto-fold; open question Q5) or the chip's toggle: a four-sided face that folds takes its other diagonal.
3. **A line across a face** (benlungu's case). Draw a line from edge to edge across the top of a box (Studio's Line, as today), pick it, Move it up 1 m: the line becomes the ridge, the top folds into two roof slopes, the end faces become gables. Moved within the face's own plane it only slides there, as a line, and the regions it splits follow (today's behaviour, kept).
4. **Undo** takes the whole move back in one step: the solid as it was, the line drawn back on the face.

## 3. What happens to the faces

### 3.1 SketchUp's behaviour, for comparison

SketchUp is a surface modeller. Moving an edge or a vertex moves its ends, and every face using them follows; a face that would no longer be flat is **auto-folded**: SketchUp adds the diagonal edges that split it into flat pieces (moving a face, Alt / Cmd forces the same). Nothing checks that the result is still a closed solid: a move can leave faces crossing one another, or a model that is no longer a solid (*Entity Info* stops calling it one), without a word.

### 3.2 Lapin's choice (decision 4428)

- **A face stays one flat face whenever the move keeps it flat** (every vertex of it still on one plane within the kernel's `Tolerance.Distance`): a box's top edge pulled straight up leaves the top one sloping face and the sides flat trapezoids. The inference *In the plane of* (§2) is there to make that easy on purpose.
- **A face that would not stay flat is folded, minimally and never warped.** Lapin's bodies are planar-faced (`Solid`); a warped face has no place in them, and triangulating whole faces would make every drawing and section draw diagonals.
  - One vertex of a face moved off its plane: the face keeps its plane and loses the **ear** at that vertex: the triangle of the vertex and its two neighbours is cut off as a face of its own, the rest stays one face on the old plane. Where the ear would cross the rest of the face (a concave face), the face is fanned from the moved vertex instead, as few pieces as keep each one flat.
  - Two vertices of a face moved (an edge): the face keeps the part that holds none of them; the strip between that and the moved edge is folded along one diagonal, the one through the moved edge's far end by default, the other with Alt.
  - Several vertices of one face moved by one vector off its plane, all of them in one run (a line across it, a curved edge): the face is cut along the run's ends (an imprint), each side folded as above.
- **Fold lines are real edges of the solid**: they cut in sections, count in quantities and are written to IFC as the faces they are. They are drawn in views and drawings by the rule every edge already follows (sharp edges, over the crease angle of `Tessellator.CreaseDeg`); a fold flatter than that is not drawn, as on a curved surface. SketchUp hides its fold edges (soft edges); whether Lapin hides them below a larger angle is open question Q2.
- **Refused, with a reason, and the solid left as it was** (the preview turns red and says it before the click; the command refuses the same, so Python and MCP get the same words):
  - an edge of no length or a face of no area made (two vertices brought onto one another, a face flattened onto a line): *"the move would close the face „Top" up: move it less than 1.00 m"*. Welding a vertex dropped on another (SketchUp merges them, which changes the topology) is open question Q3; S1 refuses.
  - a face turned inside out (its normal reversed against its neighbours), or the solid's volume turned negative;
  - a face crossing another face of the same solid (self-intersection), named: *"Top would cross „Back side"*";
  - anything else that would leave the body open (`Measure.OpenEdges > 0`) or non-manifold. A Lapin solid is always closed: quantities, booleans, IFC and the fidelity gate rely on it.

### 3.3 Validity, checked on every move (decision 4428)

The topology does not change (only vertex positions do, plus the imprinted split and the folds, which are made by splitting faces along their own chords), so the body stays closed and manifold by construction; what is checked is geometric: no degenerate edge or face, no inverted face, the signed volume positive, and no crossing between a face touched by the move and any other face of the body. The crossing test runs only on the faces the move touched (the star of the moved vertices), against the rest through a bounding-box broad phase: a few hundred tests for a house-sized solid, not every face against every face. The result is then built as the solid is (`SolidBuilder.Make`), so `Measure.OpenEdges == 0` is asserted by the tests, not hoped for.

## 4. How it fits the solid's representation

### 4.1 Three routes, chosen by the solid (decision 4429)

| Solid | What a move writes | Why |
|---|---|---|
| A Studio solid with an operation (extrude, sweep, loft, revolve, followMe, primitive, prism) | **A step** `moveSub` at the end of its `features` (the default) | The solid keeps its history: its sketch, depth and earlier steps stay editable, and the step is redone on the new body (§4.5), as push/pull on any other Studio solid already is (`docs/plan-studio-editor.md` §2). |
| A `body` solid (made from an element, a mesh import, `Save as part`'s copy, a solid already made plain) | **The stored body itself**, edited in place (`solidBody` rewritten) | It has no history to keep: a step would only pile up. |
| An extrusion whose **side** edge is moved in the sketch's plane (an edge the extrusion swept from one sketch vertex) | **The sketch**: its vertex moves, as dragging it on its plane already does (S5) | The extrusion stays an extrusion: exact, its outline in plan, its sketch constraints and dimensions kept. Refused with the constraint's name when the sketch's constraints hold that vertex. |

- **Making a solid plain on purpose:** `studio.fromElement {ids, keep: false}` already turns any element's built body, a Studio solid's too, into a `body` solid with the same id; the properties of a Studio solid gain **Make plain body** for it (a clear verb, not SketchUp's implicit loss of history). Whether a first sub-move on a solid with history should do that by itself is open question Q1; proposed: no, the step.
- **Successive moves of the same pick merge**: a move right after a move of the same edges or vertices (no other command between, as the SubD cage's redo) changes the last `moveSub` step instead of adding one, so ten nudges are one step in the list, each still its own undo step.
- **One undo step per move**, the absorbed line (§4.3) included. A move is one command (`studio.moveSub`); the preview is the client's (§7) and writes nothing.
- **GlobalIds stay**: the solid keeps its id on every route (the body route rewrites an attribute of the same entity; the sketch route moves the same sketch's points). Steps have no ids. The only id that goes is the absorbed line's, an annotation, back with undo.

### 4.2 The step (decision 4429)

`{op: "moveSub", picks: [...], by: [dx, dy, dz], fold?: "auto" | "other", imprint?: [[a, b], ...]}`, done by `Features.Apply` like the others: the imprint first (the faces split along the segments given), then the picked vertices moved by `by`, then each face that is no longer flat folded (§3.2), then the checks (§3.3). A step that fails says why under **Problems** and is skipped (the body built without it), as a fillet that loses its edge already does; nothing is thrown away. Its card in the steps list: *Move edge 0.50 m ↑*, *Move 3 vertices*, *Move line 1.00 m ↑*, with **Off**, up and down, remove, and `by` editable as a length and a direction. In a part's definition (the Parts editor, S5) `by` is among `StepVectors` already, so it takes formulas: a ridge height driven by a parameter.

### 4.3 A line across a face (decision 4430)

- A drafted line, polyline or arc on the reference plane at a face of a Studio solid, meeting the face's boundary at both ends (or a closed loop inside it: its points move together and the loop's region rises as a plateau), picked and moved **off the face's plane**: the move carries `imprint` (the line's segments, in the solid's frame) and picks the imprinted vertices; the face is split along it before the move, so the line is an edge of the body after it. The line itself is **absorbed**: removed from the face's plane in the same undo step (it would otherwise hang where the face used to be, and split a region that is no longer there). Whether it is kept, hidden, as the step's record instead is open question Q6.
- **Moved within the face's plane**, it stays a drafted line and slides, splitting the face's regions anew, as it does today; the chip says which of the two the move will do (*Slides the line on the face* / *Moves the edge of Box 1*).
- A line that stops short of the face's edges splits nothing today and moves the body nowhere: moving it off the plane is refused, saying that it does not reach the face's edges (S1). A line ending on another line's middle counts as reaching (the regions' graph already joins them).
- The imprint's ends lie on the face's boundary edges; the neighbouring face across each of those edges gets the new vertex in its loop too (a vertex on a straight run of its outline: still flat), and follows when it moves: the gable end of Robby's roof.

### 4.4 Sketch-based, plain and native: what is in scope (decision 4433)

- **In:** Studio solids of every operation in §4.1, with or without steps; `prism` solids made by push/pull on another element (a step on the prism); solids in the Parts editor's own bodies (S5).
- **A SubD solid** is edited by its cage (Tab, the cage editor): picking its smooth body's edges routes there, with the chip saying so, rather than moving facets of a limit surface.
- **Thick solids** (`Thick`, `boxSlab`) keep their own tools: refused with a pointer to them.
- **Placed parts** (instances of a part type): refused, pointing to the Parts editor, because a per-instance step would make the instance its own body and drop it from the shared mesh (instancing). Allowing it anyway, with a Problem saying so, is open question Q4.
- **Native elements are out of scope**: walls, slabs, roofs, stairs, beams, columns, curtain walls, doors and windows carry their geometry as parameters (a wall's axis, height and layers; a roof's outline and slopes) and their own editors (wall profile edit, slab shape points, roof edges and slopes, the curtain wall's shape). Moving one vertex of their built body has no meaning in those parameters, and writing it would leave the element lying about itself. The pick says so: *"„Wall 3" is a wall: change it with its grips, its profile or its properties; Make a Studio solid of it to edit its body freely"*: `studio.fromElement` stays the explicit, visible way out, at the price of the element's kind.
- **References** (imported IFC elements not converted) are never edited: an existing IFC file and its references are not written to.

### 4.5 Picks that are found again (decision 4431)

A pick is kept as the sweep's `pathRef` keeps its edges: a vertex as its point and the normals of the faces meeting there; an edge as its two ends and the normals of its two faces; an imprint as its segments and the normal of the face it lies on. On every rebuild the step finds each again on the body as built now: the vertex where faces facing those ways meet, nearest the point kept; the imprint's face by its normal and the segments projected onto it along that normal (as push/pull finds its face however far the sketch moved it). So the step survives what keeps the faces' directions: the box's depth 1 → 1.2 m keeps the gable, its ridge now 1.7 m. A pick not found (the face turned, the edge filleted away) is a Problem naming it; the step is skipped, never applied to a vertex of a guess.

### 4.6 Curves and the chord rule (decision 4432)

One rule for every curve: `Lapin.Geometry/Chords`. A curved face's facets exist because of the rule, not because the user drew them; a step that held one of them would be lost when the radius or the rule changes, and dragging one facet corner of a cylinder makes a dent no one asked for. So:

- **A vertex or an edge inside a curved face** (between two facets of one cylinder, cone, sphere, torus, loft surface, revolution, SubD limit; known from the exact body of `StudioModule.Exact`, or, for a `body` solid without one, from the faces meeting under the crease angle) **is not offered**: the hover passes over it to the face.
- **A curved edge as a whole** (a cylinder's top circle, a drawn arc across a face) is picked as one chain and **moved rigidly**, all its points by the same vector: its pieces stay the rule's pieces of the same curve, nothing is chorded again. A cylinder's top circle moved sideways makes an oblique cylinder whose side facets are still flat (each a parallelogram), so nothing folds.
- Scaling or bending a curved edge (which would change its chords) is not part of this plan.

## 5. IFC, quantities, drawings (decision 4435)

- **Export:** the moved body is planar faces, written as the body of any Studio solid without an exact representation (`IfcFacetedBrep`, or the face set when the export asks for it); the exact body is refused by itself (`ExactCheck.Fit`: the body differs), so a moved extrusion is no longer written as `IfcExtrudedAreaSolid`. The class, the GlobalId, the material and the type are unchanged. The step travels with the solid's other steps as design intent (`Lapin_Intent`), as they do now.
- **Quantities** (volume, areas) come from the moved body, as for every Studio solid.
- **Drawings and sections** cut and project the moved body; fold lines follow §3.2. One resolver still decides what a view shows (`VisibilityGraphics`).
- **Large models:** nothing changes in how a Studio solid is merged in the 3D view (it was mergeable before and stays so; a part instance is refused, §4.4, so no instancing is lost); the move rebuilds one element only. `pnpm perf:guard` must pass at S3 (the interface stage touches the 3D view).

## 6. Commands, Python and MCP (decision 4436)

| Name | What | Python |
|---|---|---|
| `studio.moveSub {id, picks: [{kind: "vertex", point} \| {kind: "edge", a, b} \| {kind: "line", draftId}], by: [dx, dy, dz], fold?: "auto" \| "other", route?: "auto" \| "step" \| "body" \| "sketch"}` | The move, one undo step; the route chosen by §4.1 unless given (one not possible is refused with the reason); its result `{id, route, step?, folded: [face labels], absorbed?: [draftId]}` | `lapin.studio.move_sub(id=…, picks=[…], by=[0, 0, 1])` |
| `studio.subStar {id, picks}` (query) | What the client needs to preview the move: the picked vertices and every face touching them (loops in the world, normals, which are curved), the planes the inference offers | `lapin.studio.sub_star(…)` |
| `studio.subAt` (query, exists) | Gains `vertices` (and its reach), and names an imprintable line on a face as `{kind: "line", draftId, a, b}` | unchanged |
| `studio.fromElement` (exists) | **Make plain body** on a Studio solid | unchanged |

- **Words** (decision 3800's one vocabulary): MOVE with a sub-selection moves it; **MOVEEDGE** and **MOVEVERTEX** (Rhino's MoveEdge, aliases of the same command) pick first, then move. `vocabulary.json` says where they run (3D and the part edit mode). Rhino's Ctrl+Shift-click to pick sub-objects is open question Q7.
- **Catalogue:** the command and the query go into `engine/src/Platform/Lapin.Protocol/catalogue.json` (`node scripts/command-catalogue.mjs`, then `--check`), and so reach the MCP bridge and the small models' command graph (`docs/plan-mcp-small-models.md`) with an example: *"raise the ridge of the box"*. Recordable by the Python recorder like any command; an editing guest of a shared session runs it as any model command (`doc.execute` under `EngineDispatcher.AllowedRemote`); the `dryRun` check of §7 is read only, and goes through the same rule.

## 7. Performance (decision 4434)

- **The drag is the client's.** On the pick the client asks `studio.subStar` once (the faces round the picked vertices, a few dozen for a house, a few hundred for a mesh body), then moves those vertices, refolds the faces touched and redraws them every frame without the engine. The red "would be refused" check during the drag is the client's too for degenerate and inverted faces; the crossing test is asked of the engine (`studio.moveSub {…, dryRun: true}`) at most every 150 ms while the pointer rests, never per frame.
- **The commit** runs the step (or edits the body) and the checks of §3.3 on the touched faces against the rest through a box broad phase; one element is rebuilt. Budget: under 50 ms for a 20 000-face `body` solid on the M1 Max, as an optimized build runs it (about 15 ms in Release on a 16-core Linux machine; CI's Debug build takes 35–50 ms there and 70–130 ms on four cores shared with other tests), and the vertex finding of §4.5 is one pass over the body's vertices per pick, never per face. `StudioMoveSubTests.A_vertex_of_a_twenty_thousand_face_body_moves_within_the_budget` does not hold the milliseconds, which depend on the build and the machine; it holds the work (decision 4597, the idiom of decision 666): the same dry-run move on this body and on one of 5 000 faces in the same run, the best of six interleaved, under nine times as long (a pass over the body is four, a pass per face sixteen). A ratio sees only growth faster than linear: a uniform slowdown of any factor leaves it at four and goes unseen.
- **A step redone** on a rebuild costs one move on one body: no search over other elements (no `NearReads` needed, the step reads only its own solid).
- **Limits:** a `subStar` of more than 2 000 faces (a pick at the hub of a dense mesh) is refused with a reason, as the SubD cage's `MaxCageFaces` is.

## 8. The guide and its scene (decision 4438)

- **Pages:** `docs/user/studio.md` and `docs/user/ro/studio.md`, a new part after **Lines split faces**, *Moving edges and vertices*: picking (the filter's Vertices, the chip's Move), the axis keys and typed values, the line across a face becoming a ridge, what stays flat and what folds (Alt), what is refused and why, steps versus plain bodies (Make plain body), what cannot be moved (walls and the other native elements, SubD, parts) and where they are edited instead. `commands.md` lists MOVEEDGE and MOVEVERTEX. The three tables of `docs/user/studio.md` that mention the selection chip get the new action.
- **Scene:** `studio-move-edges` in `scripts/user-docs/scenes.mjs`, `touches: ['studio']`: a 6 × 4 × 3 m box, a line drawn across its top, picked, moved up 2 m by a typed value (the gable house of topic 601: shot `studio-move-line`), a corner of a second block dragged up with the *In the plane of* inference shown (shot `studio-move-vertex`), and the refusal when the corner is pushed through the bottom (shot `studio-move-refused`, the chip's words). It fails if the chip's Move, the Vertices filter or the step card is gone.
- **Forum:** the answer to topic 601 after S3, with 1–3 stills from the verification film (`forum-replies-with-screenshots`), drafted for the user's approval.

## 9. Stages and tests (decision 4437)

Each stage is a commit with its tests, its strings in every language of `ui/src/i18n`, a decision row and a paragraph in `docs/history.md`. Engine stages on Opus.

The numbers below use one box: x 0–2, y 0–1, z 0–1 m (volume 2 m³, 6 faces).

**S1. The kernel move (`Lapin.Geometry/SubMove.cs`, no Studio).** `SubMove.Apply(Solid, moves, imprint, fold)` → the moved solid or a refusal with its reason; `SubMove.Imprint(Solid, chains)` (each chain a line or polyline of points lying on one face, its ends on the face's edge; the face found from the points); the ear and diagonal folds; the checks of §3.3. Tests `SubMoveTests`:
- the top edge at y 0 raised 0.5: 6 faces, all flat, volume 2.5, closed;
- the corner (2, 1, 1) raised 0.5: the top folded at the ear, 7 faces, volume 2 + 1/6 ≈ 2.1667; with `fold: other` 2 + 1/3 ≈ 2.3333; the sides x 2 and y 1 stay one face each (the corner moved within their planes);
- the line x = 1 across the top imprinted and raised 0.5: the gable, 7 faces (two slopes, two pentagons), volume 2.5;
- the corner slid 0.3 along x, within the top's plane and the back's: those two stay one face each and the side it leaves (x 2) folds at its ear, 7 faces, volume 2.05 (corrected when built: a corner where three faces meet cannot slide in all three planes);
- refused: the top edge lowered 1.0 (the front face closed up), the corner lowered 1.5 (through the bottom: crossing), the corner dropped on (2, 0, 1) (two vertices on one point, S1 refuses), each with its message; the solid given back unchanged;
- a concave L-shaped face with its inner corner raised: the fan rule, every piece flat, closed;
- a cylinder's top circle moved 0.3 sideways rigidly: its side facets still flat, its facet count unchanged (the chord rule untouched).

**S2. The command (`StudioModule.MoveSub.cs`).** `studio.moveSub` with the step and body routes, the merge of successive moves, the line absorbed, the picks found again, the refusals of §4.4, `studio.subStar`, `studio.subAt` vertices and lines, the catalogue and Python. Tests `StudioMoveSubTests`:
- an extrusion of a 2 × 1 rectangle, depth 1, its top line raised 0.5: a `moveSub` step, volume 2.5, the same GlobalId, the line gone; undo once: volume 2, the line back, no step;
- the same solid's depth set to 1.2 afterwards: the gable kept, ridge at 1.7, volume 2.9;
- the top face turned by a sketch change so the pick is not found: a Problem naming it, the body the extrusion alone;
- a `body` solid (`fromElement` of the box): the stored body rewritten, no step, volume 2.5;
- two moves of the same edge in a row: one step, `by` the sum, two undo steps;
- refused with their messages: a wall, a SubD (pointing to the cage), a thick solid, a placed part, a reference;
- the IFC export of the gable: an `IfcFacetedBrep` of 7 faces whose volume is 2.5 (to 1e-9), its GlobalId the solid's;
- `StudioMoveSubTests.A_vertex_of_a_twenty_thousand_face_body_moves_within_the_budget`: a 20 000-face body solid, a vertex moved, the time growing with the body as §7 says (a ratio against 5 000 faces, not milliseconds);
- `python/tests`: `move_sub` and `sub_star` called by keyword; `node scripts/command-catalogue.mjs --check`.

As built (decision 4478): the step is `{op: "moveSub", picks: [{kind: "vertex", point, faces} | {kind: "edge", a, b, faces}], imprint?: [{points, normal}], by, fold?}`, its picks kept with the normals of the faces meeting there and found again on each rebuild (an imprint's ends carried along the line to the face's edge when the face grew or shrank); the result's `folded` is a count of the faces folded, not their labels; a line moved within its face slides (`route: "slide"`); `dryRun` checks and writes nothing. Corners and edges inside a curved face are told from the faces meeting under the crease angle, and in `studio.subAt` also from the exact body; an edge that is one chord of a curved edge (a cylinder's rim) is still offered for fillets but carries `moveRefused` (whole curved edges are S4). The re-find test turns the east face by a sketch change (an extrusion drawn in plan keeps its top level). Make plain body on a Studio solid with a history is not done yet: `studio.fromElement` still refuses Studio solids other than bodies (S3, with the property's button).

**S3. The interface.** Vertices in the filter, Move on the chip, MOVE with a sub-selection, MOVEEDGE / MOVEVERTEX, the shared drag factored out of `SubDEdit3D.tsx` (`viewport/subDrag.ts`), the client preview from `subStar`, the inference *In the plane of*, Alt to fold the other way, the red refusal, the step card, the gizmo on a sub-selection; the guide pages and the scene. Tests: `subPick.test.ts` (vertices win over edges within reach; a line on a face picked as a line), `subMove.test.ts` (the preview's folds equal the engine's for the S1 cases; the plane inference; typed values and the redo after release; Alt), `editMode.test.ts` unchanged; `pnpm perf:guard`; the scene.

As built (decisions 4487–4489): the filter's **Vertices** (corners win within 12 px, edges within 8, `vertexReach`), lines across a face lit and picked as lines, **Move** on the chip (greyed with the reason when `moveRefused` or the line does not reach the face's edges), MOVE with a sub-pick, MOVEEDGE / MOVEVERTEX (one CAD command, Rhino's MoveEdge and MoveVertex in `vocabulary.json`; with nothing picked they open the filter and the next pick moves). The move is `SubMove3D.tsx` with `subMoveStore.ts`, the preview `subMove.ts` (the kernel's flat-or-fold rules in TypeScript on `subStar`'s faces, its refusals in the kernel's words), the drag factored into `viewport/subDrag.ts` and shared with `SubDEdit3D.tsx` (typed target, redo after the release); the dry run goes through `doc.preview` (the engine's copy, no undo step) 150 ms after the pointer rests. The inference *In the plane of* lights the face kept flat in magenta instead of naming it (the faces' names, "east face", "north-east slope"…, have no translations; the lit face says it in every language), two such planes give the line where they meet. The step card edits `by` as a distance and x, y, z; **Make plain body** in the solid's properties is `studio.fromElement` on a Studio solid with a history (decision 4488: its body baked, its sketch and steps and `placed` dropped, its sketch removed when no other solid uses it, refused for thick solids, placed parts, cutters and solids with live operations). The gizmo on a sub-selection is not done (S4). The kernel defect S2 found (decision 4487) was the read-back, not the move: a flat side fanned from a corner over an outline that is not star-shaped from it folds back, and `SolidFromMesh` read its triangles by facing, so the side was pieces of both ways lying over one another; they are now joined across an edge only they use when they lie on one plane facing opposite ways, kept when the boundary is one simple face holding the triangles' signed area. The 20,000-face test now lowers a bottom corner.

**S4. Several picks and curves whole.** Shift-click several edges and vertices moved together (a face's whole outline is push/pull's, not this); a curved edge picked as one chain; a closed loop inside a face raised as a plateau. Welding on landing if the user chooses it (Q3). Tests in both suites: two opposite top edges raised together (a box with a higher top, flat), a hip ridge (two vertices of a top imprint line moved at once), a circle drawn on the top raised as a plateau (a cylinder standing on the face, its facets those of the drawn circle).

As built (decisions 4503–4507): <kbd>Shift</kbd>-click adds or takes off edges, corners and lines of the same solid (`withPick`), one `studio.moveSub` for all (the command took lists already; the step's label counts by kind). A chord of a curved edge stands for the whole curve (`SubAdjacency.CurveChain`, both ends on a curved face, walked along the faces beside it), lit whole by `studio.subAt` (`chain`), moved rigidly, kept in the step as `{kind: "curve", points, closed, faces}` and found again from the flat faces beside it; `moveRefused` stays only on an edge running from a curve's end. A closed loop inside a face is raised by `SubMove.Raise` (the loop a hole of the face, its moved copy a face, a flat side per side: a plateau, a pocket when sunk, leaning when slanted). The hip ridge is built from lines drawn one by one: `SubMove.Imprint` takes lines meeting inside a face as the paths they make from edge to edge, and a point of drawn lines that is no corner yet is offered as a vertex (`{kind: "vertex", point, draftId}`), the lines met there and those meeting them imprinted and absorbed, only the picked points moved (the step's imprint keeps `move` indices). Arcs and polylines with arcs across a face are lines too. The gizmo on a sub-selection is its own overlay (`SubGizmo3D.tsx`: three arrows at the middle of the picks; a drag is the move held on that axis, let go to make it; a click leaves it held for a typed value); the selection's gizmo steps aside. Welding (Q3) is not built: the answer taken was the proposal, refusal. The S4 tests of the plan are in both suites, plus a curved edge whole and the plateau sunk and leaning.

**S5. The sketch route and the Parts editor.** An extrusion's side edge moved in its sketch plane moves the sketch vertex (constraints solved, refused with the constraint's name); the step in a part's definition, its `by` a formula (a ridge height from a parameter), found again by `PartAnchors`. Tests: the extrusion stays `extrude` and exact after a side-edge move; a part whose ridge follows its parameter across two placed sizes.

**S6 (proposed, not committed to). Move face.** Rhino's MoveFace: a face translated or tilted with its neighbours following, the same kernel move on all its vertices, the same folds and refusals. Listed here because it shares everything; Q8 asks whether it belongs here or in a plan of its own.

## 10. Questions for Ionuț: answered 23.12.2026

> **Q1. A solid with history:** a sub-move adds a `moveSub` step (proposed: the sketch and steps stay editable) or makes the solid a plain body first, as SketchUp has no history (simpler to explain, the history lost)?
>
> **Q2. Fold lines:** drawn by the same crease rule as every edge (proposed: they are real edges, they show in sections), or hidden below a larger angle (e.g. 20°) as SketchUp's soft edges are?
>
> **Q3. A vertex dropped on another:** refused (proposed for S1), or welded as SketchUp merges them (the topology changes: a face can vanish), from S4?
>
> **Q4. Placed parts:** refused with a pointer to the Parts editor (proposed: instancing kept), or a per-instance step allowed with a Problem saying the copy is now its own body?
>
> **Q5. The key that folds the other way:** Alt/⌥ (SketchUp's auto-fold modifier; proposed) or another, if Alt is taken by a navigation style?
>
> **Q6. The line across a face once moved:** absorbed, removed in the same undo step (proposed), or kept hidden as the step's record (it would come back if the step is switched off)?
>
> **Q7. Rhino's Ctrl+Shift-click** to pick an edge or a vertex without opening the filter: added (to be checked against the bindings of every navigation style first: Ctrl/⌘-click is already the selection toggle), or the filter only?
>
> **Q8. Move face** (S6): in this plan, or a plan of its own with tilting and the planes of its neighbours kept (a true direct-modelling move, Rhino's and BricsCAD's)?

**The answers, as taken (the user's choice of 23.12.2026, "ok propunerile": each proposal accepted):** (1) a move on a solid with history adds a `moveSub` step; (2) fold lines are drawn by the same crease rule as every edge; (3) a vertex dropped on another is refused in S1, welding considered from S4; (4) placed parts are refused, pointing to the Parts editor; (5) Alt/⌥ folds the other way; (6) a line across a face, once moved, is absorbed in the same undo step; (7) Ctrl+Shift-click to pick edges and vertices is added, after checking the bindings of every navigation style; (8) Move face stays in this plan as S6.
