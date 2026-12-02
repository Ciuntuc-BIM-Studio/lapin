# Revit and Archicad to Lapin: the bridge

Status: proposed (02.12.2026), decision 970; nothing built. It replaces the decision of 05.11.2026 ("no Revit importer; send users to cad2data").

**What matters is the bridge**, the user's words: what a Revit file holds, translated straight into native Lapin elements, as many as can be, with Revit's parameters and formulas becoming Lapin's. *How* the bytes are read is a means: a reader of our own in the end, whatever gives the data meanwhile. **The same technique serves Archicad's models and elements** (the user, 02.12.2026): §8. One bridge, two sources: the translators, the name maps, the formulas and the fidelity gate are shared.

How to read the sources below: **[v]** checked on 02.12.2026 on Autodesk's `racbasicsampleproject.rvt` (Revit 2024) and a manufacturer's door family (`revit family/…Aluprof_MB-45…rfa`, Revit 2020), read with rvt-rs v0.27.0 (`rvt-elements`, `rvt-info`, `rvt-ifc`); **[u]** not verified.

## 1. The shape of the bridge

```
Revit file ──reader──▶ RevitModel ──translators──▶ Lapin commands (one undo step) ──▶ native elements
                       (our C# records)            per category                         + references for the rest
```

- **`RevitModel`** is Lapin's own description of what a Revit file says, independent of the reader: levels, grids, phases, materials, **types** (family, category, parameters with their values, units and **formulas**), **elements** (category, type, level, host, location, flips, instance parameters), the geometry Revit saved for display (to check against and to fall back on), rooms. Lengths in metres, Revit's parameter identities kept (a built-in parameter by its id, a family or shared parameter by its name and GUID).
- **Translators**, one per category, turn it into the same commands a user would run (`architecture.addWall`, the joinery configurator, `structure.addColumn`, the roof configurator…). The element is Lapin's own from the start; nothing about it remembers Revit but a property set `Lapin_Revit` (its Revit id, family and type names) for round trips and reports.
- **Checked against Revit's own geometry.** Each native element's body is compared with the mesh Revit saved for it, by the fidelity gate the IFC import uses (`RecognitionFidelity`, 1 mm / 0.5 %). What differs stays a reference drawn from Revit's mesh, and the report says why. So the rule "an import reproduces the file" holds.
- **Readers** fill `RevitModel`. The translators are written and tested against it, so they can start before our own reader exists (§4).
- **One pipeline for every source.** The Archicad connector already works this way (docs/plan-archicad.md, decision 882): an element described by its own parameters (`ArchicadForeign`) is offered to the product's recognisers (`IIfcRecognizer`: architecture's walls, slabs, openings, rooms; structure's columns and beams) and measured against Archicad's body by the gate. Revit's elements go through the same recognisers as a `RevitForeign`; what is improved for one source (a slanted wall end, a door made by parameters) is improved for both, and for IFC.

## 2. The translation table

What the sample showed for each category, and what it becomes in Lapin. "Built-in" parameters come by their id (Revit's public `BuiltInParameter` enumeration names them), family and shared ones by name.

| Revit | Seen in the sample [v] | Lapin | Notes |
|---|---|---|---|
| Levels | 6 storeys | `IfcBuildingStorey` with elevation and height | |
| Grids | (not dumped yet) | grid axes | |
| Materials | 174, with names and colours | project materials (`Materials.Ensure`), colour, Revit's identity data in properties | hatch from Revit's cut pattern later |
| **Walls** (47) | type name, type mark, base level, base/top offsets, unconnected height, location point and box, thickness, trims at the ends; 15 built-in parameters each, no family ones | **native wall** of a Lapin wall type made from the Revit type's compound structure (layers, functions, materials); axis from the location line; base/top from the level constraints | location line and joins to decode; the IFC route already gave 27/47 native, the failures being Lapin's recognition of slanted ends and joins (fix those either way) |
| Curtain walls (9) + mullions (144) + panels (44) | each a wall of curtain type; mullions and panels as their own elements | Lapin **curtain wall**: grid from the mullions' positions, mullion profiles, panel types | the IFC route got 130/132 mullions native |
| **Floors** (8), ceilings (2) | type, level, offset from level; outline to decode | **native slab** of a Lapin slab type with Revit's layers; outline from the sketch | all 12 slabs were native through IFC |
| **Roofs** (2) | 8 built-in parameters; footprint and slopes to decode | Lapin **roof configurator** (footprint, slope per edge, overhang) when footprint-based; an extrusion roof as a slab-like roof | |
| **Doors** (16) | type name ("800 x 2100"), host wall, level, location, `flip_facing`, `flip_hand`; type parameters by name: Door Panel Width, Frame Thickness, Trim Width, Trim Projection Ext/Int, Jamb Rebate, materials (door, frame, handle, glazing) | Lapin **door** from the **joinery configurator**: width and height, leaves, frame depth and width, lining, opening side from the flips, materials by name | the width and height live on the type (symbol), whose own record must be read; the IFC route left doors as meshes |
| **Windows** (17) | host, level, location, sill; instance: Casement, Top Hung/Bottom Hung Casement, Casement Swing, Install Depth, Window Cill Interior/Exterior; type: Frame Width/Depth, Casement Width/Depth, materials | Lapin **window** from the configurator: size, sill, sash layout (fixed, side-hung, top-hung, bottom-hung), frame and sash sizes, sills inside and out, reveal depth | the family's parameter names are its author's: a **name map** per family style (§3) |
| Structural columns (3) | type parameters b, d, t, W, A, x, y, k (a profile family), instance Show Capital/Drop Panel | Lapin **column** with the matching section (a catalogue profile when b/d/t/W match, else a section of those sizes); a concrete column with capital as a column + its capital | |
| Structural framing | (none in the sample) | Lapin **beam** or steel member, profile as for columns, its ends and offsets | |
| Foundations (23) | footings | Lapin **footing** (pad, strip) | native through IFC already |
| Stairs (3), runs, landings | records found, no parameters decoded yet | Lapin **stair configurator** from the run's width, risers, treads, landing | to decode |
| Railings (10) | 1 built-in parameter | Lapin **railing** along its path, from the type's height and balusters | to decode |
| Rooms (14) | name, number, level; boundary, area, volume to decode | Lapin **room** with its boundary, name, number | |
| Furniture, casework, fixtures, equipment, planting, entourage, generic models | family instances with their saved meshes | Lapin **component** per family type (its saved mesh as the body, instances sharing it), its parameters as properties | native but not parametric |
| Family formulas | none found in the sample family (§5) | the Lapin type's parameters with the same formulas in `{= …}` | research first |

## 3. Families: parameters, name maps, formulas

A Revit family is its author's: one maker's "Door Panel Width" is another's "Width of the active leaf". So the door and window translators read a family's parameters through a **name map**: for each Lapin configurator field, the Revit parameter names that mean it, most likely first (built-in `DOOR_WIDTH`/`WINDOW_WIDTH` and the like, then the common names of Autodesk's families, then the big makers' on BIMobject). The map is a rule pack file the user can extend (docs/plan-user-extensibility.md): a new maker's family is one more line, not new code. What no map names comes in as a property, never lost.

**Formulas.** A family's parameter that is a formula in Revit becomes a Lapin type parameter with the formula translated to `{= …}`: arithmetic, `if`, `and/or/not`, comparisons, `sin/cos/tan/asin/acos/atan`, `sqrt`, `round/roundup/rounddown`, `abs`, `pi`, units. A formula Lapin cannot evaluate keeps its value and shows its Revit text in a note. Then changing the width of a door type made from a Revit family moves what depended on it, as in Revit.

## 4. Readers

- **Now: whatever gives `RevitModel`.** To build and test the translators at once, `RevitModel` can be filled from rvt-rs's JSON (`rvt-elements`, `rvt-info --json`), run by the user's own copy of rvt-rs (Apache-2.0; never shipped by Lapin). This is a test bench and an optional bridge, not the product.
- **Then: our own reader (`Lapin.Revit`, C#).** The compound file, the gzip streams with their trailer left off, the schema Revit embeds in every file (`Formats/Latest`: every class and field), the element table and partitions; enough to fill `RevitModel`, nothing more. Written from public observations of the files, under clean-room rules (no Revit SDK internals, no ODA material); rvt-rs's published findings may be followed and credited, its code is not copied. Its results are compared with the bench's on the corpus.
- **The corpus:** Autodesk's sample projects and families, fetched for a run and never committed; the user's families (`revit family/`); testers' files with their consent, kept outside the repo.

## 5. What is not known yet

- **Where families keep formulas.** No formula text was found as a string in the Aluprof family's decompressed streams [v]: either it has none (its 46 parameters are values) or Revit stores them otherwise. To settle on an Autodesk family known to hold formulas, before any formula code.
- **Doors' and windows' sizes** are on their types (symbols); the instance records seen do not carry them [v]. The type records must be read.
- **Wall location lines, joins, floor and roof sketches, stair and railing parameters, room boundaries**: present in the files, not yet decoded by the means at hand [v for their absence in the dump].
- **Family geometry** (a family's own solids and their parameters' effect on them) is not read by anything at hand; families come in by their parameters (configurator) or their saved mesh (component).

## 6. Stages

- **B0. `RevitModel` and the bench.** The records, filled from rvt-rs's JSON for the corpus; the import report (per category: native, component, reference, and why).
- **B1. Levels, grids, materials, rooms; walls and slabs native.** With the fidelity gate against Revit's meshes; and the wall-recognition fixes found on the sample (slanted ends, joins), which help every IFC too.
- **B2. Doors and windows through the configurators**, with the name map as a rule pack; columns and beams by profile; foundations.
- **B3. Components** for the other family instances, one per type.
- **B4. Formulas**: the research on families, then the translator to `{= …}`.
- **B5. Curtain walls, roofs, stairs, railings** through their configurators.
- **B6. Our own reader** replaces the bench for the releases the corpus shows; File → Open takes `.rvt`, `.rfa`.
- **B7. A family file (.rfa) as a Lapin type** (a joinery or member type through the name map, else a component).

## 7. Questions for the user (Revit)

1. Start with **B0 + B1** (the bridge's skeleton, walls and slabs native, the wall fixes), then doors and windows?
2. The name map for doors and windows: which makers' families matter first (the Aluprof one here; others you have)?
3. Open module or premium? The plan assumes open, as the IFC import is.
4. Until our reader exists, may Lapin offer the bench to users who install rvt-rs themselves ("Open a Revit file (needs rvt-rs)"), or keep it for development only?

## 8. Archicad by the same technique

Archicad already reaches Lapin **live**, through Tapir and Archicad's JSON API (docs/plan-archicad.md, stages A1–A4 done): walls, slabs, columns, beams, zones and roofs come native from Archicad's own parameters and are checked against Archicad's bodies. The bridge extends that in three ways.

**What stays a reference today, and why** (`ArchicadRecognition`):

| Archicad | Today | By the bridge |
|---|---|---|
| Walls, slabs, columns, beams, zones, roofs | native from Tapir's details, gate enforced | the same, with the recognisers' fixes shared with Revit and IFC |
| **Doors, windows** | the opening native, the door or window a reference where the configurator's body is not Archicad's (`FillDiffers`) | the **name map** reads the library part's GDL parameters (`A`, `B`, sill, frame and sash sizes, opening type, `gs_…` parameters of Graphisoft's standard library) into the joinery configurator; native where the gate passes, and the configurator learns the conventions it misses (reveal, frame position, sill) so more pass |
| Stairs, railings, curtain walls | references (Lapin's configurators make their parts otherwise) | the stair, railing and curtain-wall translators shared with Revit (§2), from Archicad's own parameters (risers, treads, structures; railing segments; curtain wall scheme) |
| **Objects** (GDL library parts: furniture, equipment, …) | references | a Lapin **component** per library part and parameter set (instances with the same values share it), its body Archicad's, its GDL parameters as properties |
| Morphs, shells | references | components (their bodies); a morph that is a box or an extrusion, native through mesh recognition |

**GDL parameters and formulas.** A library part (`.gsm`) holds its parameter list (names, types, defaults, descriptions) and its scripts as text: master, parameter, 2D, 3D, UI. Where a parameter is worked out from others (`PARAMETERS frame_w = A - 2 * gs_frame_thk` in the parameter script, `VALUES` ranges, the master script's assignments), the relation is translated to `{= …}` on the Lapin type, as Revit's family formulas are (§3): arithmetic, `IF … THEN … ELSE`, `MIN`/`MAX`, `ABS`, `SQR`/`SQRT`, `SIN`/`COS`/`TAN`, `INT`/`ROUND_INT`, `PI`. GDL is a full language: loops, macros, `REQUEST`s and the 3D script are not translated; their parameters come with their values and the script's text in a note.

**Archicad files without Archicad.** Today Archicad must be running. Offline sources, in order of effort:

1. **Library parts (`.gsm`)**: their parameters and scripts; a door, window or object type comes in through the name map and the formulas, its body Lapin's configurator's or, for an object, none until placed (a symbol from its 2D script later).
2. **The project file (`.pln`, `.pla`, `.tpl`)**: a database of Archicad's objects in its own container (a signature, compressed groups, objects by class GUID [u: from Rodeo's published description; not read in its code, which is AGPL]). Our own reader, from our own observations of files the user saves, as Revit's (§4); it fills an `ArchicadModel` with what Tapir would give, so the translators are the same. Research first: what a wall, a slab and a window record hold.
3. **IFC saved by Archicad**: works today (the IFC import and recognition); the fallback for what neither route reads.

**Stages for Archicad** (beside B0–B7):

- **AC1. Doors and windows by their GDL parameters** through the shared name map, with the configurator's missing conventions added; measured on Casa Verde (`fixtures/casa-verde`: 13 windows, 4 doors) and the user's projects.
  - **The gate for doors and windows (the user's choice (b), 02.12.2026, decision 971):** a door or window is native when each of its parts (frame, sash or leaf, glass) stands where the file's does, its box within 1 mm; the finer profiles may differ, and the volume is said in the report, not gated (`RecognitionFidelity.CheckParts`). Handles and other small parts are left out of both.
  - **Done (02.12.2026): read from the body.** `JoineryFits.Read` (Lapin.Platform) reads a fill's parts in its wall's frame: the frame (parts at the outer edges), the glass (the thinnest large parts), hardware (small parts), the sash or leaf (the rest); the configurator gets the frame's width, depth and place from the exterior face, the sash's face, depth, offset from the frame's centre and lap over it (`JoinerySash.Offset`, `Lap`: new, null keeps the old body), the glass's thickness, one panel, no handle. Casa Verde's 13 windows come in native (each part 0 mm off, volume +6 %). Shared with Revit and IFC fills: the reader takes any body's parts.
  - **Done (02.12.2026, decision 972): doors.** The reader also finds architraves (parts on the wall's faces), a lining (edge parts not standing across where the leaf does) and a glazed leaf's glass panel set in more at the bottom or top than at the sides; the configurator gained a **lining** (`JoineryDetails.Lining`: boards from the frame's faces to the wall's, inside the opening), **architraves** (`JoineryDetails.Architrave`: on either face, width, thickness, overlap into the opening; a door's stop at the floor), a door leaf **lapping over the frame** at its sides and head (`JoinerySash.Lap`) and a glass panel set in from the leaf's bottom and top (`JoinerySash.GlassBottom`, `GlassTop`, its rails filled). Casa Verde's 4 doors come in native (each part 0 mm off, volume +2.5 to +3.5 %). The configurator's dialog shows them (Details: lining, architraves inside and outside; by the frame: the sash or leaf off the frame's centre and over the frame; Glass: set in at the bottom and top).
  - **Done (02.12.2026, decision 973): GDL parameters.** A receive asks Tapir's `GetGDLParametersOfElements` for its doors and windows, only the parameters Lapin reads (`ArchicadGdl.Names`; a Tapir without the command: none, the body's reading stands), keeps them among the element's properties (group `GDL`), and takes from them what the body cannot say: the operation (window `gs_optype_01`: Fixed Glass → fixed, Side Hung, Tilt-Turn, Top Hung, Bottom Hung, Reversible (Horizontal) → pivots, Sliding, Single/Double Hung → sliding-vertical; Fixed Sash, Double Sash and Double Sliding: none, Lapin has no such operation; door `gs_leaf_optype`: Side Hung → swing, Double Acting), the hand and the handle. Measured in Archicad 29 through the doors' plan swing: Archicad's `ac_OpeningSide` L is Lapin's (IFC's) right hand, R its left ("… Mirrored" already turns it); `oSide` false opens towards the wall's right, true its left, flipped or not. A door or window opening to the wall's right is placed flipped (Lapin opens one towards the wall's left), and its body is then read from the wall's left face, mirrored. Types read from bodies are shared only when their specs are the same (they were shared by name and size, so a reflected door took its neighbour's hand). Recorded fixture `gdl-joinery` (two walls, five windows of five operations, five doors placed, reflected and opening the other way): all ten native. Window hands follow the doors' rule, not checked on a window's own swing (Archicad's plan shows none).
  - **Next:** the new parts in the plan symbols and sections' 2D.
- **AC2. Objects as components** per library part and parameter set; morphs and shells as components.
  - **Done (02.12.2026, decision 975): objects as furniture of their own models.** A component in Lapin must hold Lapin's own elements, never a file's references (docs/components.md), so an object becomes **Lapin's own furniture**: a receive offers each Object as a mesh to be placed (`ForeignMesh`: its body turned back by its angle about its origin into its own frame, centred in plan, standing from its lowest point; its pieces by surface), and the furniture module's recogniser (`ForeignFurniture`) makes of it a model of the user's (`LapinModelAsset`: a GLB written from the pieces, its natural size their extent, kept by the shape's key `sourceKey`), a type of that model at that size, and the piece placed where Archicad has it, turned as it is, at its height over its storey, keeping its GlobalId and Archicad's IFC class (`exportAs`). Objects of one library part with the same shape share one model and one type whatever their place and turn. The gate measures it against Archicad's body (an open mesh: its box, outline and place; its summed volume within 1 %). Recorded fixture `objects` (Archicad 29: two armchairs, three dining tables, a wardrobe, a bed, a bathtub, turned 0–180°): all 8 native, 6 models. A product without the furniture module keeps them references. Morphs and shells: still references (next).
- **AC3. Stairs, railings, curtain walls** through the translators shared with Revit (B5).
  - **Done (02.12.2026, decision 979): curtain walls.** A receive keeps the curtain walls' frames' and panels' details (Archicad's subelements, `ArchicadModel.Subelements`) and makes of a straight, plumb curtain wall Lapin's: its axis in the panels' plane, its grid the vertical frames' lines and the horizontal frames' heights (`offsets`), its boundary frames, mullions and transoms each a section (width a1 + a2, depth b1 + b2, standing off the panels' plane as `frameContour` says, the panels running into it as deep as its `panelConnectionHole`), its panels' thickness from its thinnest bodies. Lapin's curtain wall spec gained a **boundary** section of its own (`CurtainSpec.Boundary`) and, per section, an **offset** across the wall and an **engagement** of the panels (`CurtainSection.Offset`, `Engage`), all optional. Lapin's edge members lie inside its extent, so the axis runs half a boundary frame past Archicad's ends, the base and the top likewise. Measured by its parts (`RecognitionFidelity.CheckCurtain`): its box, each panel box for box, each frame against the member it lies in (across the wall and wide as it); how members meet at a crossing is each program's own and not compared; the volume is said (+1.7 %: Lapin's members have no groove for the panels). Recorded fixture `curtain` (6 × 3 m, columns of 1.5 m, rows of 1 m and 2 m): native, 0 mm. Curved, polygonal and slanted curtain walls stay references; the new fields are not in the curtain wall dialog yet.
  - **Done (02.12.2026, decision 981): straight stairs, measured by their parts** (the user's choice). A straight stair of one flight on a visible monolithic structure, without side stringers, comes in as Lapin's straight concrete stair with its risers, tread, width, height and slab thickness, **clad as Archicad's** (`StairFinish.Clad`, a `StairCladding`, optional): each tread board on its bed, its nose proud of a riser board standing off the concrete riser, running back under the next riser board; a last tread at the top floor; the slab's foot under the floor and its first riser's set back read from Archicad's structure body. Measured by its parts (`RecognitionFidelity.CheckStair`): its structure, treads and risers each within 1 mm as boxes, as many boards as Archicad's, the structure's volume within 0.5 %. Recorded fixture `stair` (18 risers × 166.7 mm, treads of 280 mm, 1.2 m wide): native, every part 0 mm, the structure's volume equal, all +0.09 %. Stairs of several flights, with landings, winders, arcs or stringers stay references (the demo model's of several flights says so); the cladding is not in the stair dialog yet.
  - **Done (02.12.2026, decision 982): straight railings, measured by their parts.** A railing of one straight, upright segment standing on its floor (not rising along a stair) comes in as Lapin's railing **built of Archicad's parts** (`Railings.Built`, kept on the element as `parts`, optional): a top rail, a handrail beside it on brackets and a bottom rail (each its size, height and offset from the line), the rails' extension past both ends (the bottom rail's not), posts (size, spacing, height) and balusters (size, spacing, from, to) between them. Its parts are read from its body along its line (`RailingFits`, shared by the translator and the gate): long horizontal bars are rails, short ones in line past a rail's end its extension, uprights from the lowest foot posts, the others balusters, the rest hardware; its line the posts' centres. Measured by its parts (`RecognitionFidelity.CheckRailing`): each kind's box within 1 mm, as many posts and balusters as Archicad's; brackets and plates are each program's own; the volume is said. Recorded fixture `stair` (Archicad's default railing, 4 m): native, 0 mm, volume +28 % (the bars' profiles are each program's own). Railings of several segments, curved, slanted or on a stair, and glass or panel infills stay references; the parts are not in the railing dialog yet.
- **AC4. Library parts offline (`.gsm`)**: parameters, scripts, formulas into Lapin types.
- **AC5. The project file offline (`.pln`)**: research, then the reader filling `ArchicadModel`.

Questions for the user on Archicad:

5. AC1 first (doors and windows native: what users see most), before the Revit stages?
6. Which window and door libraries matter: Graphisoft's standard library, or makers' (on BIMcomponents.com)?
7. May the user's own `.pln` files serve as the corpus for AC5 (kept outside the repo)?
