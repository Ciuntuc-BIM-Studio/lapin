# From 3D to BIM: classify and convert free solids

Decision 1193 (`docs/decisions-pending.md`). Asked for in the in-app idea #232 (Arcwright, 05.12.2026): BricsCAD BIM's
**BIMify** in Lapin. Model freely in 3D first (Studio solids, extrusions, meshes, geometry from other programs and old DWG
models), then let Lapin recognise walls, slabs, roofs, columns, beams, doors and windows, assign their IFC classes, make native
BIM objects where it can, and move the classified objects to layers named after their IFC classes, with a mapping the user can
edit, import and export.

## What already exists

- **An IFC class on any free solid.** A Studio solid is a proxy or one of Studio's own classes (member, plate, covering, railing,
  chimney, furniture); any other class rides in `exportAs` (`StudioModule.Offered`, `studio.setClass`, the class and predefined
  type in its properties). The IFC export writes `exportAs` as the element's class, its type as that class's type
  (`IfcExport`, forum topic #245); quantities and cut priority follow it (`StudioModule.Quantities`, `ModuleCatalog.ClassPriority`).
- **References from other programs.** OBJ, STL, glTF, PLY and COLLADA come in as references (`MeshImport`, proxies drawn from
  their stored triangles); DXF 3D solids, Fragments, BOS, IFC and Speckle too. **Make Studio solid** turns a reference into an
  editable Studio solid (`ReferenceSolids`, `EditableReferences`).
- **Recognition from triangles** (decision 214, `MeshRecognition`): a reference's triangles merged into faces, a prism read
  from them and offered to the same recognisers as an IFC file's elements (`IIfcRecognizer`: walls with their doors and windows,
  slabs, columns, beams, footings, piles, roofs by intent, curtain walls). **Convert to native** (Modify, NV) runs it on
  references that already carry a class.
- **The fidelity gate** (`RecognitionFidelity`, enforced by default): what is made native is measured against the body it came
  from; more than 1 mm (box, base outline) or 0.5 % of volume off, and it goes back to what it was.
- **The BIM bridge** (`docs/plan-bim-bridge.md`): per-category translators, used by Speckle and Archicad; an Archicad morph
  becomes a Studio solid (`ForeignSolids`, decisions 985–991).
- **Layers** exist for drafting only (`DraftLayers`, `DraftingResources` `layer` entries, DXF layers kept on imported lines);
  model elements are organised by IFC class, type and Visibility/Graphics, not by layer. IFC export writes no
  IfcPresentationLayerAssignment.

What was missing: a reading of the shape that **suggests** the class, a review where the user confirms many at once, the
conversion of **Studio solids** (not only references) to native elements, and the layers.

## The workflow

1. **Select** the solids: Studio solids, references from meshes and other programs. A group or a component selected is one
   unit (decision 1203): one row, its members read together, classed as one element (`ClassedGroups`, docs/groups.md), never
   made native; several pieces making a block or filling less than half of their box (a desk's top on its sides) are
   suggested as furniture (`IfcFurniture`), pieces filling a plate or a bar as its class. Native elements and voids are left
   out (counted).
2. **Studio → BIM → Classify and convert** (BF) opens the review. The engine reads each solid's shape (`studio.classify`):
   - the smallest box that holds it, turned as its own faces lie: its thin way is one of its larger faces' normals (the one it
     is least deep along), the other two the smallest rectangle holding it across that (`BimifyShapes.Fit`);
   - a **plate** (thickness at most half the lesser of its two other sides): standing → **IfcWall**, lying → **IfcSlab**,
     leaning (2° to 88°) → **IfcRoof**;
   - a **bar** (its long way at least twice either other): upright → **IfcColumn**, level → **IfcBeam**, leaning →
     **IfcMember**;
   - anything else a **block**: a proxy;
   - **confidence** = the share of its box it fills × how clearly it is thin or long (four times counts whole) × how square
     it stands (0.9 when a hair off level or plumb). A solid already classed keeps its class at 100 %.
3. The dialog lists each with its shape, thickness, suggested class (a drop-down of every class a Studio solid takes, door and
   window added), confidence and a **Native** tick. Rows under 60 % and blocks start unticked. Native is offered only for walls,
   slabs, columns and beams, and not for a solid in a boolean, a placed part, a box's walls, bottom or top, or an open surface.
4. **Classify** (`studio.bimify`, one undo step): every ticked solid takes its class (Studio solids through the same code as
   `studio.setClass`, keeping their type, booleans and groups; references through `exportAs`). Each one ticked Native is
   offered to the recognisers as a reference of its body, as the view drew it, under its own id
   (`MeshRecognition.Recognize`, outline sections on); what comes back native keeps its GlobalId and its groups, its plan
   sketch (if no other solid used it) goes. What the recognisers refuse or the gate measures off comes back as the solid it
   was, classed, with why.
5. The result shows how many were classed, made native, and what stayed with its reason.

## Stages

1. **Stage 1 — classify and convert boxes (done, 05.12.2026).** `BimifyShapes` (the shape reading), `studio.classify` and
   `studio.bimify` (`StudioModule.Bimify.cs`), the dialog (`ui/src/modules/studio/BimifyDialog.tsx`, `bimifyModel.ts`),
   door and window offered as Studio classes, a group's member keeping its group through a class change. Walls, slabs, columns
   and beams made native within the gate. Tests: `BimifyTests` (8), `bimifyModel.test.ts` (3).
   **Groups as one unit (done, 06.12.2026, decision 1203; in-app question #237).** `studio.classify` gives a group or a
   component one row (`kind: group | component`), `studio.bimify` classes it (`ClassedGroups.Set`). Tests: `ClassedGroupTests`.
2. **Stage 2 — IFC-class layers (done, 07.12.2026, decision 1400).** A model element's `layer` attribute names one of the project's
   drafting layers (`draftLayers`, the one list of Draft → Layers); `ClassLayers` (Platform) keeps the mapping IFC class → layer
   on the project (`classLayers`; none stored: Walls, Slabs, Doors, Windows, Roofs, Columns, Beams, Members, Plates, Stairs,
   Railings, Coverings, Curtain walls, Footings, Furniture), reads and writes it as a CSV file of `IfcClass,Layer name` lines
   (a comma, semicolon or tab between, a name quoted, a heading and `#` comments skipped), and moves elements to their class's
   layer making the missing ones, only the layer changing (`layers.fromClasses`; `layers.setClassMap`, `layers.set`,
   `layers.classMap`). **Manage → Layers by IFC class** (also Studio → BIM) edits the mapping, imports and exports the CSV and
   applies it to the selection or every element; Classify and convert has **Put them on layers named by their IFC class**
   (`studio.bimify {layers: true}`, off by default); Properties shows an element's **Layer**. A layer switched off hides its
   elements in every view (`VisibilityGraphics.Hides`). The IFC export writes an IfcPresentationLayerAssignment per layer over
   the elements' shape representations (`Step.Observer` notes them as they are written); the import reads another program's
   assignments (and IfcPresentationLayerWithStyle) onto its elements, the file's layers made in the project. A solid made native
   keeps its layer (`MeshRecognition`). Tests: `ClassLayersTests` (7), `classLayersModel.test.ts` (3).
3. **Stage 3 — more shapes made native.** **Roofs from leaning plates (done, 07.12.2026, decision 1402):** a leaning plate classed
   IfcRoof (a box of one thickness, its eave level) is told to the roofs' recogniser as a roof of one plane
   (`BimifyShapes.RoofIntent`, the reference's `fileIntent` read by `MeshRecognition` as the element's intent, as Archicad's
   roof planes are, `ForeignRoofs.FromIntent`): the contour from the top's low edge (an eave cut square) to the underside's high
   edge (a gable cut square to the slope: `eaveCut: square` on a gable edge, `Roof.SquareGables`), its sides plumb gables, no
   overhang, one layer of the plate's thickness in its material; the gate measures the roof against the plate (open question 1:
   IfcRoof, exported with its slab). A plate leaning two ways, or no box, stays a classed solid with why. Tests:
   `BimifyRoofTests` (2). **Left:** stepped and L-shaped walls (a wall per straight run, joined), slabs with holes and sloped
   edges, round and polygonal columns, beams on a slope (a member), footings, several plates meeting at a ridge as one roof.
4. **Stage 4 — doors and windows (done, 07.12.2026, decision 1401).** `studio.classify` reads a standing plate whose box lies
   mostly inside a larger standing plate selected, or inside a native wall (`IWallFills.HostOf`), as a door when its underside is
   on the wall's base (within 5 cm), else a window (row `inWall`, at least 80 %); a solid cut away whole by the wall it stands in
   is read by its own body. Door and window are among `BimifyNative`: `studio.bimify` offers them to the walls' recognition with
   their walls (a mesh wall with a hole takes the mesh door in it as its fill, decision 214); one not taken is placed after every
   wall is native (`IWallFills.Place`, Architecture's `SolidFills`): the straight native wall it overlaps most (half its box along,
   up and across at least), a hole as wide along it and as high as the solid from its underside, the project's first door or window
   type at that size (`Openings.AddFill`, the solid's GlobalId kept), its groups and layer kept. One in no wall or not fitting stays
   a classed solid with why. Read by parts (`JoineryFits`, decision 1098) only for meshes taken by a wall's hole; a Studio solid's
   door is the type's. Tests: `BimifyFillTests` (3).
5. **Stage 5 — whole models.** Classify a whole imported model (a DWG of 3D solids, a SketchUp or Blender export) in one go:
   the survey sorted by confidence, filters by class and by source layer (a DXF layer name hinting the class: "WALL", "MUR",
   "PERETE"…), select-similar from a row; the source layer kept as a property.

## Open questions, with recommended answers

1. **A leaning plate: IfcRoof or IfcSlab (ROOF)?** IFC models a roof as an IfcRoof aggregating IfcSlab.ROOF planes.
   *Recommended:* suggest IfcRoof for a single free solid (what the user asked and what BricsCAD does); when stage 3 makes it
   native, make a roof of one plane, which exports as IfcRoof with its slab.
2. **Should the shape thresholds be settings?** (plate: thickness ≤ ½ the lesser side; bar: ≥ 2× either side; square within
   2°; unticked under 60 %). *Recommended:* no settings in stage 1; the user corrects a row in the list. Revisit after testers
   use it on real models.
3. **Material of a converted solid.** A native wall takes its layers from a type, a Studio solid has one material.
   *Recommended:* stage 2 or 3: a type per material and thickness (`Masonry 300`), its one layer in the solid's material,
   reused for every solid that matches.
4. **Layer names: Revit-like or IFC?** The user asked for IFC as the reference with plain names. *Recommended:* the defaults
   are the English plural of the IFC class (Walls, Slabs, …), translated with the interface language when the project is
   made; the CSV mapping overrides them.
5. **Should a converted solid keep its free shape anywhere?** *Recommended:* no: the gate guarantees the native element is the
   solid within 1 mm; Undo brings the solid back. An option to keep the solid hidden beside the native element is not needed.
6. **Model layers at all, given Lapin organises by class?** *Recommended:* yes, as an optional attribute: DWG and IFC users
   expect them, IFC carries them (IfcPresentationLayerAssignment), and the Visibility/Graphics resolver can filter by them
   without changing anything for projects that never use them.
