# Furniture in Studio: driving bodies, panels, components and smart insertion

Decisions 3180–3186 (12.12.2026); joints at any angle and the grain by edge 3187–3188. Asked on the forum by a cabinet maker (NordicDraft), in three ideas:

- **Topic 491, Idea 01: panels from a driving body.** Sketch any shape, extrude it, mark it a *driving body* (a reference volume, not a real part; its faces become reference faces); *Create panel from face*: click a face, see the panel previewed as a dashed outline, type its thickness (or a parameter), choose inside / outside / centred on the face and an offset. Fully parametric: when the driving body changes, the panels follow; a fallback when a face others depend on disappears (turn static, or pick a new face). Then joints at the corners (butt with which panel runs past and a flip; mitre), and a grain direction per panel picked on an edge.
- **Topic 492, Idea 02: inserting components with anchor points.** Hardware (hinges, runners, locks, LEDs) modelled on XY with named anchor points and cutting bodies (the lock's hole, the screws' pre-drill); inserted with a preview riding the face under the cursor (any slope), placed roughly then dimensioned from edges or faces (or centred between two parallel ones), the dimensions kept as constraints so the lock follows the door; switch the anchor, rotate, flip; swap one component for another with the same anchors, keeping the dimensions. Ionuț answered on the forum that a starting point would come with Monday's release.
- **Topic 493, Idea 03: quick panels and smart insertion of library parts.** The new part's box stays as its driving body, with a triangle on the front face pointing up; three panel tools, vertical, horizontal and frontal: click the limiting faces, the positioning plane and a shift; each edge an inset (a value or a parameter), a thickness; every panel and component an *Active* tick box (hidden and out of the BOM when off, usable in formulas); a grain per panel and a global grain tool (turn by 90°, any angle), the BOM's length along the grain; then inserting library parts into a driving body drawn in the room (adapting to its size), onto three picked planes, or into a niche of an existing cabinet (reading the geometry round the cursor) with six arrows for the references and offsets; swapping parts built from one template (a flat door for a shaker door), one or all alike.

TopSolid'Wood and OpenCutList (SketchUp) are the references the user named; nothing of theirs is used, only the ideas.

## 1. What Lapin has already

| Piece | Where | What it gives |
|---|---|---|
| Parametric parts and the Parts editor | `docs/plan-parts-editor.md` (1068), `docs/plan-studio-parametric.md`, `Lapin.Studio/Parts.cs`, `PartBodies.cs` | A part is a type with a definition: parameters with formulas, sketches with constraints, bodies (extrude, revolve, sweep, loft, SubD; new, join, cut, cutter), its own steps, named sizes; edited on a placed part. The new part is a box W × D × H. |
| Conditions on bodies | `when` on a body (`PartBodies.Build`) | A body made only when its formula holds: what the *Active* tick box of idea 03 asks for (a body switched off is not built, so it is in no list); a tick box in the interface is what is missing. |
| Woodworking | `docs/plan-woodworking.md` (1572, 1573, 2880, 2881) | Grain per body, per placed part and per board (`grains`); Rotate grain; part type; the part list (length along the grain); STEP by property; the wood texture laid along the grain. |
| Cutter bodies | `docs/plan-cutter-bodies.md` (1233), `Cutters.cs` | A body that cuts the other parts of its assembly (a group): the *cutting bodies* of idea 02 (the lock's hole), live, IFC voids. |
| Part members | `PartMembers.cs` | Native elements held by a part. |
| Face picks and on-canvas handles | `studio.faceAt`, `viewport/axisDrag.ts` | A face under the cursor in 3D, a distance dragged or typed along its normal with a preview (push/pull). |
| Furniture module | `docs/plan-furniture.md` | Built-in kinds and the casework configurator with its cut list; separate from Studio parts, unchanged here. |

Missing for the three ideas: a body that is only a reference, panels made from its faces, joints between panels, picking reference faces of a body that has no faces of its own on screen, anchor points on parts, insertion onto faces with constrained dimensions, swapping parts by anchors or by template, and insertion into a driving body or a niche drawn in the project.

## 2. The model

### 2.1 The driving body (3180)

A body of a part's definition with `mode: "driving"` (beside new, join, cut and cutter). It is built as any body (an extrusion of its outline, from a sketch or corners, symmetric or not; stage 1 reads extrusions only, without taper or twist) and then kept apart:

- **never a body of the part**: no quantities, IFC, part list, STEP, volume, cut priorities, clashes; the raw geometry other modules read leaves it out;
- **drawn as a ghost** in the views (its edges in blue, through the faces, as a cutter's ghost; View → Cutters hides both), with an **orientation triangle** on its front face (the one facing the part's −Y) pointing up;
- its **faces** are named by where they come from, so they follow the parameters: `start` and `end` (the extrusion's two ends), `side:k` (the side over edge k of its outline); each **labelled** by the way it faces in the part's frame (Left −X, Right +X, Front −Y, Back +Y, Bottom −Z, Top +Z) or by its place (Side 2).

Placed parts with a driving body are drawn without instancing (as placed parts with cutter bodies are): the ghost is per placed part.

### 2.2 Panels (3181)

A body `{op: "panel", face, from?, thickness, align, shift, limits, insets, material?, grain?, partType?, when?}`:

1. **The section**: the driving body cut by the plane parallel to the face, `shift` inward (0: the face itself; negative: outward). On an end face the outline moved; on a side the outline cut by the line parallel to its edge (the stretch nearest the edge's middle kept), so a divider in a sloped body takes the body's section there.
2. **The limits**: the panels it stops at, by name. Each limiting panel's slab (its plane and its thickness) cuts the section on the side the panel stands on: a **butt joint**, the limiting panel running past. A parallel panel is no limit. `face:<key>` limits by a face of the driving body.
3. **The insets**: `{left, right, front, back, bottom, top}`, each edge moved in by the inset of the side it faces in the part's frame (a value or a formula; negative: out).
4. **The thickness** (default 18 mm, a formula allowed), **aligned** `inside` the face (default), `outside` it or `centre`d on its plane.

A panel is a real body: material, grain, part type, IFC (the part's class, its bodies as items), quantities, the part list, STEP, the steps (fillet, chamfer…) with anchors on its corners. Everything is a formula of the part's parameters where it is a number, so a panel follows its driving body.

**The fallback** (idea 01): a panel whose face is gone (`side:9` on a body of four sides), whose driving body is switched off, or whose limits leave nothing, is passed over and named under Problems; the rest of the part is built, and the panel is fixed by picking another face in its form. A driving body with panels made from it cannot be removed (switch it off, or remove the panels). A panel renamed: those stopping at it follow; removed: they let go of it.

### 2.3 Commands and queries

| Command or query | Arguments |
|---|---|
| `studio.addPartPanel` | `{partId, face, from?, thickness?, align?, shift?, limits?, insets?, name?, material?, grain?, partType?, when?}` → `{name}`. `limits` not given: every panel already made from the same driving body that is not parallel to it (it butts into them); `[]`: none. Name: `<face label> panel` |
| `studio.updatePartBody` | takes `face`, `from`, `align`, `shift`, `limits`, `insets` (and `thickness`) for a panel; `mode: "driving"` makes any body a driving body and back |
| `studio.drivingFaces` (query) | `{partId}` → `{frame, faces: [{body, key, label, normal, local, outline, centre}]}`; world coordinates for a placed part |
| `studio.drivingFaceAt` (query) | `{id, origin, dir, facing?: x, y or z}` → the driving face a ray meets first, or null; `facing` keeps the faces square to that axis of the part |

### 2.4 Joints at any angle (3187, part of S2)

A panel's sides stay square to its face, as before, except where it meets another panel:

- **Butt** (a limit, as before): the end lies on the plane its limit cuts it on (the other panel's inner or outer plane) through the panel's whole thickness, so a corner at 26.57° closes as a square one does. The panel that **runs past** (one whose name is in the other's limits) reaches the other's outer plane at a convex corner (each face behind the other's plane) and its inner plane at a concave one: the corner is filled whatever the angle, the alignment (inside, centred, outside) or the thicknesses. At a square convex corner of two inside panels nothing changes.
- **Mitre**: `mitres: [names]` on both panels; each is cut on the plane through the line their outer planes meet on and the line their inner planes meet on, any angle, any two thicknesses.
- Each side is a plane of its own and each corner where its two sides' planes and the panel's top or bottom plane meet (`PanelSlab`); a joint that would fold an edge back is refused with why.
- `studio.partPanelJoint {partId, a, b, kind: butt | mitre | none, through?, flip?}`: one undo step, kept on both panels (a butt as the limit of the one that stops, a mitre in both `mitres`); `studio.partPanelJoints {partId}` lists them. The form's **Mitre with** ticks set a mitre on both at once; **Stops at** stays the butt and its flip.

### 2.5 The grain by edge (3188, S3)

`grainEdge: left | right | front | back | bottom | top` on a panel: the edge of its outline facing that side in the part's frame (the longest such) leads its grain, found again as the outline changes, so the texture and the part list's length along the grain follow the part's sizes. It wins over the panel's word grain (`grain`), and gives way to a placed part's own grain and its per-board turns (Rotate grain). **Panel grain** (with the panel tools) shows an arrow on the edge nearest the cursor over a placed part's panel (`studio.panelGrainAt`) and a click sets it; the form's **Grain along** sets it too.

## 3. The interface (stage 1)

- **New part**: its box is the driving body, named *Driving body*, drawn as the blue ghost with the front triangle. Any body's *Operation* has **Driving body (reference)**.
- **Panel tools** in the Parts editor's strip and the Studio ribbon: **Panel from face**, **Vertical panel**, **Horizontal panel**, **Frontal panel**. Click a face of the driving body (the ray finds it through the ghost; the vertical tool takes only its left and right faces, the horizontal its bottom and top, the frontal its front and back).
  - *Panel from face*: the panel is previewed as a dashed prism on the face; drag or type the **thickness** (inward positive, outward negative), the chip's choice **On the face / Centred**.
  - *Vertical / horizontal / frontal*: the plane is previewed moving in from the face; drag or type the **shift**; the panel stands there, 18 mm thick (or the part's `T` / `Thickness` parameter when it has one), between the panels made before it.
- **The panel's form** (its row in the browser): face, thickness, alignment, shift, the panels it stops at (tick boxes: the joint's flip is untick here, tick there), the six insets, material, grain, part type, name, and **Active** (the body's condition: a formula or a tick).

## 4. Stages

| Stage | What | Size |
|---|---|---|
| **S1** | Driving body (mode, ghost, front triangle, faces, removal rules); panels from faces with thickness, alignment, shift, limits (butt joints), insets; the fallback; the new part's box as its driving body; Panel from face, Vertical, Horizontal and Frontal tools with previews; the panel's form; tests, guide | built (3180–3184) |
| S2 | **Joints**: mitre and butt at any angle, convex and concave, different thicknesses, `partPanelJoint` with flip, the form's Mitre with (**built, 3187**); left: a joint list per corner with *flip* on the canvas (a click on the corner), rebates and grooves at joints from the cutter library (woodworking S2); limits by picked faces of other panels in 3D; **Active** as a tick box on every body and member, `active(<name>)` in formulas | 1 week |
| S3 | **Grain on the canvas**: hover a panel, an arrow, click the edge that leads the grain (**built, 3188**: Panel grain in 3D, `grainEdge`, Grain along in the form); left: a global Rotate grain by any angle on panels | 3 days |
| S4 | **Driving bodies of other kinds**: revolved and lofted bodies, tapered extrusions, any Studio solid of the project as a part's driving body; sections of non-convex bodies with several pieces | 1 week |
| S5 | **Anchor points** (idea 02): named points on a part (on its sketches' planes or any point of a body), its cutting bodies (cutters) carried with it; **insert on a face** with the preview riding the face under the cursor (any slope), simple and dynamic modes (live distances to the face's edges), then dimensions from picked edges or faces (or centred between two parallel ones) kept as constraints of the placement, rotate and flip, switch anchor | 2–3 weeks |
| S6 | **Swap** (ideas 02, 03): a placed part for another with the same anchors (its constraints kept) or of the same template (parameters mapped by name and group), one or all alike in the project | 1 week |
| S7 | **Insertion into a driving body or a niche** (idea 03): a part dropped on a box or solid drawn in the project adapts W, D, H and its frame to it; onto three picked planes (base, side, back); into the niche round the cursor in an existing cabinet (the free box between its panels), with six arrows for the references and offsets per side | 2 weeks |
| Later | Mechanical mates (corner to corner, corner to plane); a woodworking module of its own if the tools grow past the Parts editor | — |

## 5. Open questions, each with the recommended answer (taken for stage 1)

1. **Which face is the front?** *Recommended:* the part's −Y (its y = 0 side), as the woodworking plan reads a shelf front to back; the triangle shows it.
2. **What does a positive shift mean?** *Recommended:* inward, into the driving body (a back set in by 10 mm is `shift: 10 mm`); negative moves it out.
3. **Default joint.** *Recommended:* the panel made later butts into the panels made before it that it meets (not parallel): sides first, then bottom and top between them, then a back between all four. The form flips it.
4. **Should the driving body's ghost show in projects?** *Recommended:* yes, as a cutter's ghost does, hidden with View → Cutters; a switch of its own if users ask.
5. **The new part's box.** *Recommended:* a driving body (idea 03). A part made from it shows only its ghost until a panel is added; the box is a solid again with *Operation → New*. Parts already in projects and in libraries are unchanged.
6. **Picking a face that has no faces on screen.** *Recommended:* the click's ray goes to the engine (`studio.drivingFaceAt`), which finds the driving face; the 3D view hands a face tool the ray when nothing or something else is hit.

## 6. Tests and guide

`PartPanelsTests` (the driving body as a reference; a carcass 600 × 560 × 720 dressed with sides, bottom, top and a back set in by 10 mm, its volume, the part list, 800 wide, the joint flipped; a divider at W/2 centred, set in 20 mm at the front, between bottom and top, and a door outside the front; the fallback, renaming and removing; a sloped driving face and the ray in the world on a turned part); `furniturePanels.test.ts` (the interface's arguments). The guide: `docs/user/studio-parts.md` and its Romanian page, section *Panels from a driving body*, with the scene `furniturePanels`.

`PartPanelJointsTests` (3187, 3188): a mitre on a wedge's 26.57° corner (both panels share the mitre's corners at y = T (√1.25 + 1) / 0.5, neither crosses it, undone in one step) and with 20 and 30 mm panels; a butt there both ways (flush with the slope's face, ending on the bottom's inner face, then flipped), kept as the form's limits, removed, parallel panels refused; an L's inner corner closed by the panel that runs through; the grain led by the left panel's bottom edge (560 along, 720 across, 600 once deeper, cleared, undone) and the hover's arrow. `furniturePanels.test.ts` (the mitre and grain requests).
