# Direct 3D modelling and geometry selection

In-app idea #297 (Arcwright, 12.12.2026, lapin-pro 0.1.3053): a direct modelling workflow after BricsCAD (and Vectorworks for 2D): select faces, edges and closed areas, not only whole objects; Push/Pull that modifies, and Ctrl + Push/Pull and DME (Direct Modeling Extrude) that make a new independent solid from a face or a closed area; closed areas found in 2D outlines drawn in 3D (a rectangle is a region, a line through it splits it in two); 2D fills and hatches shown in the 3D view. A later link to the Quad (idea #296) is wished for, but nothing here depends on it. Decisions 3220–3249 in `docs/decisions-pending.md`.

## What exists

**Push/Pull** (`studio.pushPull`, `StudioModule.Edit.cs`; the tool in `ui/src/modules/studio/index.tsx`, its drag in `viewport/axisDrag.ts` and `AxisDrag3D.tsx`). A face picked in 3D (`studio.faceAt`: any flat face of the built body, `BrepPick`) gets an arrow; the mouse or a typed value sets the distance; a click or Enter applies it as one undo step. What it does depends on the face:

- an extrusion's end changes its depth, its side moves the sketch's edge under it (`Parametric`);
- another Studio solid takes it as a step (`features`, redone when the sketch changes);
- a pushed face's prism changes its depth;
- any other element (a wall, a slab): pulled, a `prism` solid of its own in the face's material standing on the face, its `host` the element (it moves with it); pushed, the same prism as a void the element is less (`IfcRelInterferesElements` Subtract), live;
- a pocket's floor or side (`CutFaceAt`): the cut changes;
- a face split by lines sketched on it (decisions 375, 377): the region round the pick (`RegionOnFace`, `SketchRegions`), a loop inside it a hole.

**Face picking.** Face tools (`gesture: { kind: 'face' }`) light the face under the cursor in the 3D view (`Viewport3D.tsx`, the `face-hover` group, its name beside the cursor); `core.faceAt` names an element's faces (a wall's sides), `studio.faceAt` gives any flat face, or the region of it. Without a tool a click selects the whole element (`pickByMods`; Ctrl/⌘ toggles it in or out of the selection in Lapin's own navigation style); a part a module selects on its own is `owner#tag` (a stair's railing). There is no selection of a face or an edge as such: faces and edges are picked only by the tool that works on them. Edges are found by the engine for Fillet and Chamfer (`BrepPick.EdgeAt`) and drawn by the client as sharp edges (`sketch/edges.ts`).

**Studio solids and 2D in 3D.** Studio's direct tools (Line, Rectangle, Circle, Arc, decision 374) draw on a face or on the storey's level; a closed shape gets the push/pull arrow at once, Esc leaves it a sketch. Lines on a face split it into regions (above). Shapes drawn on the level are drafts on the storey's plan (`drafting.draw`), shown in 3D as lines (`Drafts.Geometry3d`, View → Drafts in 3D); there was no region from several of them, and no fill: a closed draft is drawn in 3D as its outline only, whatever its fill or hatch in plan.

**Phases** (module `phases`): an element's `phaseCreated` / `phaseDemolished`, the project's phases (Existing, New construction by default), set by `phases.assign`. An element with none counts as created in the first construction phase.

## What is asked, and the answers chosen

1. **Ctrl + Push/Pull: a new solid.** Holding Ctrl (⌘ on a Mac) while applying the push/pull makes a new independent solid from the face; the original is unchanged. **DME** is the same as an explicit command, with a classification field (the phase, e.g. Existing / New).
2. **Selecting faces, edges and boundaries.** Three independent modes (Select Faces, Select Edges, Select Boundaries) beside normal object selection; Ctrl while hovering picks the face or edge under the cursor instead of the whole object.
3. **Closed areas from 2D outlines.** A rectangle drawn in 3D is a planar region; a line through it splits it into two regions, each selectable and available to Push/Pull and DME.
4. **2D fills and hatches in 3D.**
5. **The Quad** (idea #296): later, and nothing depends on it.

## Stages

### Stage 1: Ctrl + Push/Pull and DME (decision 3220; done)

- **Engine:** `studio.extrudeNew` (one undo step): `{id, point, normal, distance, class?, phase?, name?}` extrudes the face picked (the region of it round the pick, where sketched lines split it) by the distance along its normal (negative: into the element) into a new `prism` marked `standalone`: no host (it does not move with its source), no void, no boolean, its true size (the host's prism is pulled a hair into its element so the two share volume; a standalone one is exact, so its volume and quantities are its own). The region form `{outline, holes?, normal, distance, storeyId?, …}` takes a closed planar region given in the model (stage 3). Its class: the one given (Studio's words: SLAB, PLATE…, or any `IfcXxx`), else its source's IFC class (a slab's extension is written as IfcSlab, a proxy with `exportAs` as EXTRUDE's SLAB is), else a proxy. Its material: the face's. Its phase: `phase` writes `phaseCreated`, checked through `IPhaseService.HasPhase` (a new default member, so the platform does not depend on the phases module); asked for without the phases module it is refused. `studio.setPush` on a standalone prism changes its distance either way and it stays a solid.
- **Ctrl + Push/Pull:** the drag (`axisDrag.ts`) takes an `alternate` (its label and hint); with Ctrl/⌘ held at the click or at Enter, or with the chip's **New solid** toggle on (held Ctrl turns it back), `commit` is told so; Push/Pull then calls `studio.extrudeNew` instead of `studio.pushPull`. The preview is drawn blue while it is on; the chip's hint says what it does. Plain Push/Pull is unchanged.
- **DME** (Studio → Modify, **Extrude new solid (DME)**, typed DME): a face tool whose drag always makes a new solid (drawn blue), the chip offering **Phase** (No phase, then the project's phases; the last chosen kept while the app runs) where the edition has phases. The new solid is selected; its distance (Push/pull distance), class and phase are edited in its properties as any element's.
- Tests: `DirectModellingTests` (a cube's top extruded as new: the cube keeps depth, volume, no step; the new one 0.5 m³ from z 1 to 1.5, no host, no boolean, one undo; into the element it cuts nothing and `setPush` keeps it a solid; a wall's face: its material, written as IfcWall, a class given wins; the phase written, left out, refused unknown or without phases; a face region split by a sketched line), `axisDrag.test.ts` (Ctrl, the toggle, Enter as held, none without an alternate), `directModel.test.ts`.

### Stage 3: closed regions of 2D outlines (decision 3221; done)

- **Engine:** `studio.regionAt {viewId, point | ray}`: every drafted line, arc and shape on the view (a plan, a reference plane, an elevation; a DXF's 3D linework is left out) is one planar graph (`SketchRegions`, the same as a face's); the answer is the smallest region round the point, with its holes (the outermost loops strictly inside it), in the model, with the plane's normal, its storey and its net area. A big drawing is not walked whole: the segments meeting a window round the point are tried, the window growing four times until the region found lies wholly inside it (then every segment that could cut it was in the window).
- **3D:** Push/Pull and DME take the click's ray (`gesture.ray`); where no flat face of a body is under the cursor (empty space, or a drafted line), the region of the storey's plan drafts under the cursor is the one extruded, into a new solid (`studio.extrudeNew`'s region form): on a region nothing is modified, so Push/Pull and DME both make a new solid there.
- Tests: `DirectRegionTests` (a rectangle is a region of 8 m²; a line through it splits it in two, 2 and 6 m², also asked by a ray; a loop inside is its hole and a region of its own; three separate lines meeting end to end close a triangle, and a far frame and a big frame round everything do not change it, the frame's region holding both as holes; a region extruded as a slab of 1.8 m³ on its storey, a region off one plane refused).

### Stage 2: faces, edges and boundaries as a selection (decision 3222; done)

- A **selection filter** in the 3D view, a bar over it opened by Studio → Modify → **Select faces and edges** (shown only while open, so the view is as it was until then; its × turns every mode off): **Faces**, **Edges**, **Boundaries**, each on or off independently (kept on this computer), objects always selectable. With one on, the hover lights what it can take under the cursor (a face's outline, an edge as a thick line, a region of drafts on the level), nearest first: an edge within a few pixels, else the face, else a boundary; a click selects it instead of the object.
- **Ctrl while hovering**: with **Ctrl picks faces and edges** ticked in the filter (off by default, because Ctrl/⌘-click already adds to and takes from the selection in Lapin's navigation style, and that stays as it is unless the user chooses), Ctrl held lights the face or edge under the cursor and a Ctrl-click selects it; let go, and hovering is the object again.
- **What a selected face, edge or boundary is for:** a chip over the view names it (*Top face of Slab 1*, *Edge of Extrude 2*, *Region, 6 m²*) with what can be done: on a face or a boundary **Push/Pull** and **Extrude new solid (DME)** (the drag starts at once, no pick), on an edge of a Studio solid **Fillet** and **Chamfer**. Esc lets it go.
- **Engine:** `studio.subAt {id, point, normal, reach, edges, faces}`: the edge of the face picked nearest the point when within reach (the view gives the reach from 8 px at the point), `{kind: edge, a, b, normal, length}`; else the face or its region, `{kind: face, outline, side, …}`. The view's own pick is lent to overlays as `CameraApi.probe` (what is shown, cut and hidden taken into account, merged batches too). Not yet: a face's card in the properties panel, several faces at once.
- Tests: `subPick.test.ts` (the filter read back, independent modes, Ctrl only when chosen, closing, the reach, the chip's words), `DirectSubPickTests` (a cube's top edge within reach, the face beyond it or with edges off, nothing with faces off, a wider reach).

### Stage 4: 2D fills and hatches in 3D (decision 3223; described, not built)

- A closed draft with a solid fill or a hatch (a filled region in plan) is drawn in 3D as a flat face on its view's plane in the fill's colour (or the hatch's line colour, lighter), a hair above the plane, beside its outline; a hatch's pattern lines are not drawn in 3D at first (each hatch would add thousands of segments: the face's colour carries it; the lines on demand later, merged).
- **Cost on large models.** The fill is a few triangles per draft, merged with the drafts' lines (`mergeable` like the lines, one batch per storey), not instanced (each outline is its own); View → Drafts in 3D hides them with the lines; `pnpm perf:guard` must pass.
- Tests: `Drafts.Geometry3d` gives a closed filled draft a face of its area on the view's plane, an open one none, a hatch its colour; a vitest for the merge.
- **Why it waits.** `ElementGeometry` carries bodies (`Parts`, solids) and lines, not a flat face without a body. A 1 mm plate per filled draft would be the quick way, and the wrong one: each would be a body to pick, to cut in sections and to write to IFC, and an imported plan with thousands of hatches would add thousands of meshes to the 3D view. The sound way is a face kind of its own (`ElementGeometry.Faces`, triangles in the model) through the mesh pipeline, merged per storey with the drafts' lines and measured with `pnpm perf:guard`: a piece of the platform's geometry contract, left for a round of its own.

## Order

1 (the sharpest request, and a small engine piece), 3 (the regions the new solids are made from), 2 (the selection, the largest interface change), 4 (display). Each stage is a commit of its own, with its tests, the guide (Studio → *Changing a solid in 3D*, both languages), its scene, the strings in every language file and a decision row. A stage not finished soundly is described here rather than built in half.

## Status

- Stage 1: done (13.12.2026, decision 3220).
- Stage 3: done (13.12.2026, decision 3221).
- Stage 2: done (13.12.2026, decision 3222).
- Stage 4: described, not built (decision 3223).
- Moving the edges and vertices this selection picks (Move on an edge, a vertex or a line across a face): proposed in `docs/plan-studio-move-edges.md` (decisions 4427–4438).
