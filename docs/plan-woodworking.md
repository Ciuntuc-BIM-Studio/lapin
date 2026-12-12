# Woodworking: parts, part lists, STEP by property, then edging, cutters, sub-assemblies, shop drawings and publishing

Decision 1572 (07.12.2026). Asked by a furniture designer after the parametric furniture and cutter bodies video:

> *I have 100+ ideas (rebates, grooves, profile cutters, edging, material, paint, finishing, assemblies, sub-assemblies…), not only 3D modelling but also 2D drafting. Combine TopSolid'Wood features with Archicad BIMx publishing. Part list is important. CNC output can be left for later. STEP export filtered by properties (material, thickness, part type, etc.) would be a great help — many woodworkers use that for CNC. Grain direction is important — vertical, horizontal or along the longest part axis.*

The user approved the plan below with its recommended answers and asked for stage S1 to be built (decision 1573). This plan is about **furniture and joinery made of boards and solid wood**, drawn as Studio parts. It is not `docs/plan-wood.md`, which is timber framing and CLT walls (`wood` module); the two stay apart, and share nothing but the word.

## 1. What Lapin has already

| Piece | Where | What it gives a woodworker |
|---|---|---|
| **Parametric parts and the Parts editor** | `docs/plan-studio-parametric.md` (decisions 517, 520, 632, 633), `docs/plan-parts-editor.md` (decision 1068), `Lapin.Studio/Parts.cs`, `PartBodies.cs` | A part is a type (`LapinSolidType`) with a definition: parameters with formulas, sketches with constraints, **bodies** (extrude, revolve, sweep, loft; join, cut; a material per body), its own steps, named sizes. A placed part is a Studio solid built on every ask. A carcass is one placed part whose bodies are its boards. |
| **Cutter bodies and the cabinet library** | `docs/plan-cutter-bodies.md` (decision 1233; the filming fixes of decision 1353), `Cutters.cs`, `BuiltinParts.cs` | A cutter body takes its volume from the other parts of its assembly (the group), derived, never stored; IFC voids. Library → Lapin: cabinet carcass, shelf pin holes (32 mm system), adjustable shelf, the kit. |
| **Casework and its Cut list** | `docs/user/furniture.md` (Casework, the cut list ~l.145–150), `Lapin.Furniture/FurnitureSchedules.cs` `CutListSchedule` (decision 475) | The configurator's boards listed by type, carcass and size: **length along the grain × width × thickness**, material, count; hardware left out. Interior → Cut list. Only for the furniture module's casework, not for Studio parts. |
| **STEP AP214 export** | `docs/user/import-export.md` l.21, `Lapin.Ifc/StepExport.cs`, `Step.cs`, `ExactWriter.cs` (decision 781) | Every element a product of `MANIFOLD_SOLID_BREP`s on their exact surfaces where Studio knows them, in colour, in millimetres; written after ISO 10303-21/-42/-214, no dependency. Filtered only by kind, storey and what the 3D view hides; one file. |
| **Shop drawings** | `docs/plan-shop-drawings.md` (decisions 579–583) | Element frames, element views (front, top, sides, sections, iso), a part on a sheet with overall and feature dimensions, **marks** of identical parts (`marks.number`). |
| **Schedules** | `docs/user/schedules.md`, `IScheduleSource` | Any source as a schedule in the project browser; CSV and XLSX export; field schedules with conditions (`FieldCondition`, the one condition editor). |
| **Materials** | `docs/user/materials.md` | Colours, procedural textures (wood planks along the image's width, end grain), own images with a size and a turn (`textureRotation`). The texture is laid on by a box projection in world axes. |
| **Groups and components** | `docs/groups.md`, `docs/components.md` | An assembly is a group; a component's instance is a group. **Groups do not nest**: an element is in one group at most. Parts in parts (P4 of the parametric plan) is not built. |
| **Lapin for the browser** | `docs/html-export.md` (decision 482) | One `.html`: a 3D viewer, the drawings as SVG, the `.lapin` package inside. No hyperlinks between sheets and the model yet. |

What is missing for the request: a grain direction on parts, a part list for Studio parts and assemblies, STEP filtered by properties into several files, edge banding, finishes per face, a cutter library (rebates, grooves, profiles), nested assemblies, automatic shop drawings per part and per assembly, a BIMx-like publication, and CNC output.

## 2. The request, mapped

| The designer's word | TopSolid'Wood's idea | Lapin's answer | Stage |
|---|---|---|---|
| Grain direction (vertical, horizontal, longest axis) | Grain per part, in the material's texture and the cut list | `grain` on a body of a part's definition and on a placed part or solid; the 3D texture follows it; the part list measures the length along it | **S1** |
| Part list | Cut list / bill of materials per assembly | `partList` schedule source, derived from the bodies' real solids; CSV through the schedule export | **S1** |
| STEP filtered by properties for CNC | Export per material and thickness | STEP export: only the boards matching conditions, one file per group of values, boards laid flat on request | **S1** |
| Part type | Part "nature" (panel, front, back, solid wood…) | `partType` text on a body or a part, suggestions offered, free text kept | **S1** |
| Edging | Edge banding per edge, pre-milling, subtracted from the panel | `edges` on a body: per edge material, thickness, pre-mill; cut sizes reduced; the list shows both | S2 |
| Material, paint, finishing | Finishes per face | `finish` per body and per face (anchors, as steps hold faces) | S2 |
| Rebates, grooves, profile cutters | Machining library | Lapin's cutters (rebate, groove, dado, drilled row, profile bit from a drawn profile) as cutter parts in the Library | S2 |
| Assemblies, sub-assemblies | Nested assemblies | Parts in parts (P4) and groups in groups | S3 |
| 2D drafting | Automatic drawings per part and per assembly | Shop drawings with a woodworking rule: views, edge marks, grain arrow, part labels, an assembly sheet with the part list | S4 |
| BIMx-like publishing | — | Lapin for the browser with sheets, the 3D and hyperlinks between them | S5 |
| CNC | Machining output | DXF per board by layer conventions, then other open formats | Later |

## 3. Design

### 3.1 Grain (S1)

- **Values.** `"longest"` (along the longest side of the board's face: the default, what every board already is in the casework cut list), `"vertical"`, `"horizontal"`, or a **drawn direction** `[x, y, z]` in the part's own axes. Stored as `grain` on a body of a definition (`def.bodies[i].grain`), on a placed part and on a Studio solid. Nothing stored means `longest`.
- **Which wins.** The placed part's or solid's own grain, then its definition body's, then `longest` (as a placed part's own value wins over the part's default).
- **How a board is measured** (`Lapin.Platform/Boards.cs`, `Boards.Measure`): its thickness runs along the normal of its largest faces (faces grouped by direction, their areas summed); its face lies square to it. *Up* in the face is the part's Z laid on the face; on a lying board (a shelf, a top) it is the part's Y (front to back), so *vertical* on a shelf runs front to back and *horizontal* runs across the cabinet. The face's axes are tried along the face's own edges, and the box of least area is kept, so a board turned in its own plane is measured along its sides. **Longest** takes the longer of the two; **vertical** and **horizontal** take *up* and the axis across it; a **drawn direction** is laid on the face. Length is the extent along the grain, width across it, thickness through it, all from the body as built (cut by cutters, steps done), never from parameters.
- **In 3D.** A body whose grain is set (on itself or its part) carries its grain axis in the world to the interface (`GeometryPart.Grain`, `RenderPart.grain`). The texture is laid with its width along the grain (`grainUv`): the procedural *wood* planks and a material's own image (whose grain runs across its width unless the material says *Grain in the image: vertical*, `imageGrain`, decision 2881; the material's *Texture rotation* still turns it). A body with no grain set keeps the box projection it always had, so nothing already drawn changes. End faces (square to the grain) keep the box projection.
- **Shared bodies.** Placed parts share one mesh (decision 520 P3); a grain set on the part's bodies goes into the shared mesh, and a placed part with a grain of its own shares only with those of the same grain (the key carries it).

### 3.2 Part type (S1)

`partType`: free text on a definition body, a placed part or a solid; the interface suggests *Carcass side, Top, Bottom, Shelf, Back, Front, Door, Drawer front, Drawer side, Drawer bottom, Plinth, Rail, Stile, Panel, Solid wood, Worktop*, indicative and the user's own words kept. The part list and STEP filters read it as `Part type`.

### 3.3 The part list (S1)

- A schedule source `partList` in the Studio module (**Studio → Parts → Part list**, and **Interior → Part list** when the furniture module is there), derived on every ask, never stored.
- **Rows.** Every body of every placed part, and of every Studio solid that is a piece of furniture (`IfcFurnishingElement`, `IfcFurniture`, `IfcSystemFurnitureElement`) or has a grain or a part type of its own. Cutter bodies, cutters, voids and operands are left out.
- **Columns.** Assembly (its group's name), Part (its part type's or the solid's name), Board (the body's name), Part type, Material, Length (mm) along the grain, Width (mm), Thickness (mm), Grain, Count. Whole millimetres, as the casework cut list.
- **Grouping**, as the casework cut list: rows equal in assembly, part, board, part type, material, sizes and grain are one row with their count, so three carcasses of one part in three assemblies of one name are one row ×3. Sorted by assembly, part, then the body's order.
- **Export.** The schedule's own CSV and XLSX export (`docs/user/schedules.md`), nothing new.
- Later (S2): edge banding columns and the finished size beside the cut size; the mark (`marks.number`) as a column.

### 3.4 STEP by property (S1)

`project.exportStep` takes, besides what it took (`ids`, kinds, storeys, hidden; unchanged when nothing new is given):

- `where`: conditions (`FieldCondition`, the one condition of filters and schedules) on each **board**: `Material`, `Thickness`, `Length`, `Width` (millimetres), `Part type`, `Grain`, `Part`, `Board`, `Assembly`, and **any field of its element** (a parameter, a property `Pset_….Name`, `@class`, `@type`, `@storey`…), read through `ElementFields` with the board's own values first.
- `groupBy`: fields (the same names) whose values split the boards into files, one file per combination, named `<project>_<value>_<value>.step` (`Oak_18`, `MDF_8`). Names are made safe on every system: no reserved characters, no trailing dots or spaces, no Windows device names (`CON`, `NUL`, `COM1`…), at most 100 characters, a missing value `none`, two names equal but for case numbered `(2)`.
- `boards`: each board a product of its own, named `<element> <body>` (the part list's rows), instead of each element one product. A filter or a grouping on board fields keeps in each element product only its bodies that match.
- `layout`: `model` (default: where they stand, on their exact surfaces) or `flat`: each board laid flat at the origin, its thickness up (Z), its grain along X, in a row along X 50 mm apart, as a nesting program wants it. Laid flat, a body is written by its facets (its exact surfaces are not turned yet; a note says so).
- **Recommendation and default: as in the model.** It keeps the exact surfaces and the assembly as designed; flat is a tick away for CAM programs that expect it.
- **Delivered.** One file as before. Several: on the desktop into a folder chosen (each file by its name, as **Publish** does); in a browser one zip. The reply lists the files and how many boards each holds.
- The dialog (**File → Export IFC, Fragments or BOS… → STEP**) has **Each board a part of its own**, **Boards** *as in the model* / *laid flat*, **Only** (conditions, the shared operators) and **One file per** (Material, Thickness, Part type, Assembly, or a field typed).

### 3.5 Edging, finishes and the cutter library (S2)

- `edges` on a body: each edge of its face outline (by its anchors, as steps keep picked edges, decision 1068) with a band material, thickness and pre-mill; the panel's cut size is the finished size less the bands plus the pre-mill; the part list shows *finished* and *cut* sizes and a band column per side; the 3D draws the band in its material.
- `finish` per body and per face: a paint or oil (a material of kind finish), its area derived for quantities (both faces, edges).
- The cutter library: rebate, groove, dado, a row of holes (the 32 mm system already there), a profile router bit from a drawn profile (a sketch revolved or swept along an edge). Each is a cutter part (decision 1233) offered in Library → Lapin, its numbers indicative.

### 3.6 Sub-assemblies (S3)

Parts in parts (P4 of the parametric plan): a part's definition places other parts, parameters passed down by formulas, ids derived from the path so they stay stable; groups in groups for assemblies drawn freely. The part list then shows the tree (assembly › sub-assembly › part) and totals per level.

### 3.7 Shop drawings per part and per assembly (S4)

A woodworking rule for `docs/plan-shop-drawings.md`: a board's face view with its grain arrow and edge-band marks, its edge view, holes and grooves dimensioned from its reference corner (features from the cutters), its part label (mark, part type, material, sizes); an assembly sheet with the exploded iso, balloons and the part list as a table.

### 3.8 Publishing like BIMx (S5)

Lapin for the browser (`docs/html-export.md`) grows: the sheets and the 3D side by side, a click on a drawn part shows it in 3D and back, the part list with its rows selecting the parts, sheet-to-sheet links from section and detail markers. One file, offline, as today.

### 3.9 CNC (later)

First a DXF per board by layer conventions the user maps (outline, through holes, blind holes by depth, grooves, pockets), written after the published DXF reference, then other open formats on request. No dependency on proprietary formats.

## 4. IFC and STEP

- **IFC.** A placed part stays its class (`IfcFurniture`, `IfcMember`, a proxy…). Its grain and part type are written in a set of Lapin's own, `Lapin_Woodworking` (`Grain`, `PartType`), on the element (per body when its parts are written as elements). Lapin's own sets never start with `Pset_`. Edging (S2) as `IfcMaterialProfileSet`-free properties first (band material and thickness per side), finishes as `IfcSurfaceStyle` on the face's representation item.
- **STEP.** Each board a `PRODUCT` named after it; its material and part type in the product's description field for now; AP242's properties (`PROPERTY_DEFINITION` with `DESCRIPTIVE_REPRESENTATION_ITEM`) later, after its published text. Flat layout as facets in S1; exact surfaces turned with the body later.

## 5. Quantities

The part list's rows are the board quantities: count, sizes, area (length × width) and volume per row (S2 adds them as columns with edge band lengths per material). Nothing is stored: every number comes from the bodies as built. Prices stay the user's, through the cost module.

## 6. The guide

- `docs/user/studio-parts.md` and `docs/user/ro/studio-parts.md`: a section **Grain, part type and the part list**.
- `docs/user/import-export.md` and its Romanian page: STEP by property (Only, One file per, flat).
- The scene `woodworking` in `scripts/user-docs/scenes.mjs`: the cabinet kit placed, the side's grain set vertical, the Board section and the part list photographed.

## 7. Stages

| Stage | What | Size |
|---|---|---|
| **S1** | Grain per body and per part (3D texture, lists); part type; the part list (schedule, CSV); STEP filtered by properties, one file per group, boards flat or as in the model | 1 week (built, decision 1573) |
| S2 | Edge banding (cut and finished sizes), finishes per face, the cutter library (rebate, groove, dado, profile bit) | 2 weeks |
| S3 | Sub-assemblies: parts in parts (P4), groups in groups, the part list as a tree | 2–3 weeks |
| S4 | Shop drawings per board and per assembly, automatic dimensions and labels | 2 weeks |
| S5 | Publishing: sheets + 3D + hyperlinks in Lapin for the browser | 2 weeks |
| Later | CNC: DXF per board by layer conventions, then other open formats | — |

## 8. Open questions, each with the recommended answer

1. **A grain on a lying board: what is vertical?** *Recommended:* front to back (the part's Y), horizontal across (its X), as one reads a shelf from the front. Approved.
2. **Does a placed part's grain override its definition's per body?** *Recommended:* the placed part's own grain is for all its bodies and wins (as its own values do); a body's grain is set in the Parts editor. A per-body override on one placed part waits for a user who needs it. *Built (decision 2880):* Rotate grain keeps a board's turn on the placed part (`grains: {body: grain}`), first in the order: that, the placed part's own grain, its definition body's.
3. **Texture orientation for boards with no grain set.** *Recommended:* unchanged (box projection), so no existing model looks different; a grain set shows it.
4. **Which solids are in the part list.** *Recommended:* every placed part, and Studio solids of a furniture class or with a grain or part type of their own; walls and the furniture module's casework stay in their own lists (Interior → Cut list).
5. **STEP: flat or as in the model by default.** *Recommended:* as in the model (exact surfaces, the design as drawn); flat on request.
6. **Several STEP files in a browser.** *Recommended:* one zip, as Publish does; on the desktop a folder.
7. **Part types: a fixed list or free text.** *Recommended:* free text with suggestions; a project list of the user's own later, like the local notation (decision on local standards).
8. **Edging stored per edge or per side name (front, back, left, right).** *Recommended (S2):* per edge by anchors, shown by side names in lists, so a shaped board keeps its bands when its sizes change.
9. **CNC formats.** *Recommended:* DXF by layer conventions first; others only after their public specifications and on request.
