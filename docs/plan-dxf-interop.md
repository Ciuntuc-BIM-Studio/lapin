# DXF interoperability: layer mapping, native entities, identity (decision 1083, proposed)

Source: forum topic 361 (Leo9idas, 04.12.2026), "Proposal: DXF Interoperability Strategy for Lapin BIM", with a 5-page PDF
("Lapin BIM DXF Interoperability & Round-Trip Workflow"). It proposes: layer mapping presets (presentation-, element-, IFC- and
standard-based: AIA/NCS, DIN, ISO 13567, and a hybrid) with editable tables; native HATCH with a polyline fallback; BLOCK
definitions and INSERTs for repeated objects, one block per distinct configuration, origins at the logical insertion point;
composite walls, floors and roofs grouped with their components on their own layers; annotations, dimensions and tags on
separate layers; ByLayer or ByEntity pens; saved export profiles (Clean plot, Consultant coordination, Fabrication, BIM
round-trip); opt-in XDATA (IFC class, type, GlobalId, object id); later, an import that reads these signals back.

This plan says, for each proposal, what Lapin already does, what is missing, and how to build it.

**Status (07.12.2026, decisions 1510–1517, 1520–1523).** Done: D1–D8. Pens kept apart by class or element for a DXF write (`PenSource`); the resolver, map format, built-in presets and ISO 13567 checks (`DxfLayers`, `dxf-presets.json`); Manage → DXF export profiles with `.lapinmapping` files (1517); profiles for plans, sheets, publish sets and CDE issues (1512, 1520); the materials', floors', surfaces', finishes' and pavings' hatches as HATCH (1511, 1521); doors, windows and furniture as BLOCKs with MARK/TYPE attributes (1515); component layers and a GROUP per element (1516); XDATA (1513); linear dimensions as DIMENSION entities (1522, open question 9); the import recognising Lapin's exports (1523). Left: converting a recognised block's INSERTs into doors or windows of its type, and a command that updates the model from a DXF by GlobalId (open question 8, not planned); a "test on the current view" count per map row; angular, radial and level dimensions as DIMENSION.

## 1. What exists today

**One writer.** `engine/src/Platform/Lapin.Drawing/Export/DxfWriter.cs`, DXF R2000 (AC1015) from a complete minimal skeleton
(`dxf-r2000-skeleton.dxf`: tables, blocks, layouts, dictionaries, the APPID `ACAD`, the `ACAD_GROUP` dictionary). It writes a
LAYER per pen layer (colour as ACI and true colour, line type, line weight; the first pen on a layer defines it) and entities
BYLAYER unless they differ from their layer (then their own colour 62/420, line type 6, weight 370, transparency 440). Text is
windows-1252 with `\U+XXXX` for the rest. Every DXF goes through `DxfWriter.Page`: a view (`Views.Dxf`, the plan's **DXF**
button: plan, base point or map coordinates), a sheet (`Sheets.Dxf`, the sheet's **DXF** button), a publish set
(`PublishSets`, decision 850) and a CDE issue (`CdeIssue`).

**Entities written.** LINE; LWPOLYLINE with bulges for drafted polylines (decision 998); CIRCLE, ARC, ELLIPSE for the chords
that lie on an exact curve (decision 628); HATCH for drafted hatches and filled shapes, pattern lines or SOLID, when all its
strokes or loops are in the pen (decisions 1053–1054); SOLID triangles for other fills (a fill that will not triangulate is
written as its outline, with a warning); TEXT; one BLOCK with ATTDEFs and one INSERT with ATTRIBs for a sheet's title block
(decision 340), its live texts as attributes.

**Layer names today: presentation-based.** A model view's lines go through `Pens.Of` and land on `CUT`, `SEEN`, `HIDDEN`,
`OVERHEAD`, `BEYOND`, `HATCH`, `FILL`, `MEMBRANE` (`PenLayer`). Annotations and marks bring their own layer names:
`DIMENSION` (dimension lines), `TAG`, `ROOM-TAG` (and `ROOM-TAG-<FIELD>` per line with `lineLayers`, decision 1057),
`SECTION`, `ELEVATION`, `CALLOUT`, `GRID`, `LEVEL(S)`, `ANNOTATION`, `LEADER`, `STAIR`, `STAIR-NUMBERS`, `SITE`,
`SURFACE-HATCH`, `FLOOR-HATCH`, `FINISH-HATCH`, `HARDSCAPE-HATCH`, `VIEWPORT`, `TITLE`, `FRAME`, and so on. Drafted shapes
go on their drafting layer (`draftLayers`, decision 714). Texts go to `TEXT` (dimension values too), except a room tag's
lines and a tag type's lines that name a layer (`TagLine.Layer`).

**What is lost on the way.** The drawing generator knows every line's element and class (`ViewDrawing.Lines[i].Element`,
`.Class`, `.Role`), every cut polygon's element, class, material and component key (`DPolygon(Loops, Element, Class, Key,
Material)`, `Key` = `layer:<n>` of a layered wall), and every mark's owner (`ViewMark.Owner`). `Pens.Of` and
`Views.Render` then gather everything by style (role, colour, width, dashes) into a few pens, so element, class, type,
component and phase are gone by the time `DxfWriter` sees them. A model's material cut hatches (`MaterialHatch`) are laid as
loose lines (and capped by `MaxHatchSegments`); only drafted hatches become HATCH. Doors, windows, furniture and placed
symbols are written as loose geometry.

**On the import side.** `DxfReader` + `DxfImport` (docs/dxf-import.md) read layers, lines, polylines with bulges, curves,
HATCH (with pattern definitions), TEXT/MTEXT, dimensions, INSERT (exploded, or kept as project symbols with
`blocks: "symbols"`), 3D faces and meshes. **Convert drafting to…** (`LineworkConvert`, docs/plan-user-extensibility.md
§7.4–7.5) already turns drafted shapes into walls, floors, columns, beams, rooms and more, by the shapes chosen or by a map
of layers (`A-WALL` → walls of a type), a map kept as a `.lapinmapping` file (`kind: "layers"`) and accepted by
`drafting.importDxf {map}`. XDATA is not read.

**Related standards in the project.** Visibility/Graphics categories (`LineStyles.CategoryOf`: walls, slabs, roofs, columns,
beams, doors, windows, stairs, railings, spaces, furniture, coverings, MEP…), object styles and pen tables (pen numbers →
widths by scale), material graphics (decision 678), phases (`phaseCreated`, `phaseDemolished`), classifications the user
brings (`Classifications.cs`: Uniclass, OmniClass, national or office systems, `{classification.<system>}` tokens), furniture
and sanitary types with their own plan symbols per level of development (decision 1022).

## 2. The proposals, one by one

### 2.1 Flexible layer mapping (presets and editable tables)

*Exists:* presentation-based names (above), fixed in code; drafting layers the user names; room-tag and tag-line layers.
*Gap:* no element, IFC, standard or hybrid naming; no table the user edits.

*Design: one mapping table, resolved by the engine.*

- **The key of every drawn thing (`DxfSource`).** Carried beside each pen's geometry for a DXF write only (the screen, PDF
  and SVG keep today's pens): `kind` (model, annotation, drafting, sheet), `role` (cut, projection, hidden, overhead, beyond,
  hatch, fill, membrane; for annotations: dimension, dimension-text, text, tag, room-tag, level, grid, section-marker,
  callout, title-block, viewport), `category` (the Visibility/Graphics category), `ifcClass`, `predefinedType`, `type` (type
  name and id), `element` (id and GlobalId), `component` (a layered element's layer: index, function, material), `phase`
  status (new, existing, demolished, temporary, from the view's phase and the element's `phaseCreated`/`phaseDemolished`),
  `draftLayer` (a drafted shape's own layer), `tagType`.
- **The resolver (`DxfLayers.Resolve(source, map) → LayerSpec`).** One function in `Lapin.Drawing`, used by every DXF
  write (view, sheet, publish set, CDE issue), so the same element lands on the same layer whatever exports it. A map is an
  ordered list of rows; the first row whose conditions all match wins. A condition is a field of `DxfSource` with a value,
  a list or `*`. The output is a layer name and the layer's definition (colour, weight, line type; empty: today's, from the
  first pen). A row's name may be fixed (`A-WALL`) or a template with Lapin's `{…}` tokens (`{category}-{role}`,
  `A-{classification.Uniclass}`, `{ifcClass}`), as live text elsewhere (docs/plan-user-extensibility.md): extend, never
  break.
- **A drafted shape keeps its drafting layer** unless a row asks otherwise (`kind = drafting` rows default to
  `{draftLayer}`): the user named it.
- **Presets are data the user edits.** Built-in maps ship as JSON in the engine and are copied into the project when chosen
  (`dxfLayerMaps` in the project's standards, as drafting layers are), editable in **Manage → Drafting standards → DXF
  layers**: a table with the conditions, the name or template, colour, weight, line type; add, reorder, test on the current
  view (each row shows how many entities it would take). Saved and loaded as `.lapinmapping` (`kind: "dxf-layers"`, the
  library envelope of `ui/src/platform/libraryFile.ts`), so an office keeps one file and its template carries it.
- **Built-in presets.** *Lapin (classic)*: today's names, exactly (the default; a project that never touches this exports
  byte for byte as now). *Element*: `Walls`, `Doors`, `Windows`, `Slabs`, `Columns`, `Beams`, `Stairs`, `Roofs`,
  `Furniture`… *IFC*: `IfcWall`, `IfcDoor`… *Hybrid*: `Wall-Cut`, `Wall-Projection`, `Wall-Hatch`, `Door-Projection`.
  *AIA/NCS (indicative)* and *ISO 13567 (indicative)*: below. All marked indicative: norms are the user's own.
- **AIA/NCS.** Discipline (1–2 characters), major group (4), optional minor group (4), optional status (1), joined by `-`
  (`A-WALL`, `A-WALL-PATT`, `A-DOOR`, `A-GLAZ`, `S-COLS`, `A-FURN`, `A-ANNO-DIMS`, `A-ANNO-TEXT`, `A-AREA-IDEN`). The preset
  holds only short layer identifiers per category and role; the status field comes from the phase (N, E, D, T).
- **ISO 13567 field structure.** The preset describes the fields, not a string: agent responsible (2 characters),
  element (6), presentation (2), the mandatory ten; then optional status (1), sector (4), phase (1), projection (1), scale
  (1), work package (2), user-defined (free). Each field is filled from a column of the table (the agent per discipline, the
  presentation per role: element graphics, hatching, dimensions, text, other annotation; the status per phase), padded with
  `-` to its length, and checked: a value longer than its field, or a character outside A–Z, 0–9 and `-`, is refused when
  the table is saved, with the row and field named. The element field can be a constant per category or the element's
  code in a classification system the user brings (`{classification.SfB}`, a national system), so `A-21----E-` comes from
  the table, not from code.
- **DIN.** DIN 276 is a cost-group classification, not a layer standard; German offices put its cost groups (or another
  code) into the element field of DIN EN ISO 13567. So no separate DIN preset: the user brings DIN 276 as a classification
  system and the ISO 13567 preset reads it (open question 3).
- **ByLayer, ByEntity, colour by pen.** An export setting with three values. *ByLayer*: each layer takes the row's colour
  and weight, entities carry none (what an office's CTB expects). *ByEntity*: every entity carries the colour, weight and
  line type the view showed. *Hybrid* (today's): the layer from its first pen, entities only when they differ. And an
  option *colour by pen number*: the ACI colour is the pen number from the project's pen table, so a CTB plots by colour.
  Classic keeps hybrid; the element and standard presets default to ByLayer.

### 2.2 Native HATCH, with a fallback

*Exists:* drafted hatches and filled shapes as one HATCH (pattern or SOLID) on their layer, beside their outline
(decision 1054); other fills as SOLID triangles, outlines when they will not triangulate, with a warning.
*Gap:* the model's material cut hatches (walls, slabs, roofs, columns in plans and sections), floor and surface hatches and
room fills are loose LINEs and SOLID triangles; the hatch budget of the screen applies to the DXF too.

*Design.* `Pens.Of` gives each `MaterialHatch` a `PenHatch` (its loops as boundary paths, its pattern's line families laid
from the origin, scale and angle the view used), as drafted hatches do; `DxfWriter.Hatch` writes it. A pattern hatch in DXF
is the pattern definition plus the boundary, so the DXF write does not lay strokes and has no segment budget. The boundary
must be closed and not self-intersecting: each loop is checked (closed within 1 µm, no self-crossing, non-zero area) and a
failing one falls back to its strokes as lines and its outline as a closed LWPOLYLINE, with one warning per hatch kind and
layer (never a failed export). Batt insulation and tiles stay lines (a batt is not a DXF pattern). A hatch a viewport cuts
stays lines, as today. Associativity (code 71 = 1 with source boundary handles) is not written: Lapin's outlines are not
the CAD user's objects, and a non-associative HATCH opens everywhere.

### 2.3 BLOCK definitions and INSERTs for repeated objects

*Exists:* BLOCK/INSERT machinery (`DxfWriter.Block`, `Insert`, title blocks); furniture and sanitary types have plan
symbols per LOD (decision 1022); DXF blocks imported as symbols become `SYMBOL` instances.
*Gap:* doors, windows, furniture, fixtures, columns, trees and placed symbols are written as loose geometry.

*Design: blocks found from the drawing, not configured.*

- For each element of a type that the export profile lists (doors, windows, furniture, sanitary, columns, entourage, placed
  symbols), take the element's drawn geometry (its `DxfSource.element` group) into its own local frame: its placement's
  inverse, the origin at its logical insertion point. Hash it (coordinates rounded to 0.01 mm, layers, pens). Elements
  with the same hash share one BLOCK; each is an INSERT with its position, rotation and a mirror (X scale −1).
- This gives "configuration-aware" naming for free: an 800 mm and a 1600 mm door, or a left and a right swing that is not
  a mirror image, draw differently and get different blocks. A block is never scaled non-uniformly.
- **Names.** `<type name>_<width>x<height>` (mm) for doors and windows, `<type name>` for furniture and symbols, then
  `_2`, `_3` for further variants of one name; cleaned by the writer's `Safe` (no `<>/\":;?*|=`,`), at most 255 characters.
  The preset may give a template (`{type}_{width}x{height}`).
- **Insertion origins.** Door and window: the opening's centre on the wall's axis at its sill (the point the opening is
  placed by). Furniture, symbols, entourage: the element's placement origin. Column: its axis point.
- **Layers inside the block.** The block's entities keep their mapped layers (cut, projection, hatch of the door), so a
  CAD user can freeze projections; the INSERT goes on the element's layer (`A-DOOR`). Its texts (a door number, a tag)
  stay out of the block, on the tag layer: they differ per instance.
- **What stays loose.** An instance whose drawing differs from its block (cut by a viewport or a crop, partly hidden, a
  joined frame, edited in the view), an element in a view's linework edits, anything not in the profile's list. A sheet's
  viewport contents follow the same rule.

### 2.4 Composite assemblies

*Exists:* layered walls, floors and roofs know each component's polygon, material and key (`DPolygon.Key`, `.Material`).
*Gap:* the components share the CUT and HATCH layers with everything.

*Design.* `DxfSource.component` (index, function such as core, insulation, finish, air gap; material) makes component
layers a matter of the map: the *Hybrid* preset has `Wall-Core`, `Wall-Insulation`, `Wall-Finish`, `Wall-AirCavity` (from
the layer's function, else its material's category); a standard preset puts the component into a minor group or the
ISO user field. The assembly's identity: an opt-in **DXF GROUP per element** (the skeleton's `ACAD_GROUP` dictionary,
unnamed `*A<n>` groups with a description of the element's name and GlobalId, its entities' handles), not a block: joined
walls are each unique, a block per wall would only make them harder to edit.

### 2.5 Annotation, dimension and tag layers

*Exists:* dimension lines on `DIMENSION`, tags on `TAG`, room tags on `ROOM-TAG(-…)`, other marks on their own layers; all
texts on `TEXT` except a room tag's or a tag line's own.
*Gap:* a dimension's text is on `TEXT`, apart from its lines; no single rule across plans, sections, elevations, site
plans and details.

*Design.* Every annotation mark carries its `DxfSource` (role: dimension, dimension-text, text, tag, room-tag…), and its
texts carry it too (`PenText` takes the source as it took `Layer` in decision 1057). The classic preset keeps `TEXT`; the
others send a dimension's value with its lines (`A-ANNO-DIMS`), a tag's text with its tag. One resolver, so plans,
sections, elevations, site plans, details and sheets follow it. Overlapping edges: `LineMerge` already joins and removes
duplicates within a pen; when pens are split by element, the merge runs first over all the lines of one weight and role,
and a shared piece goes to the heavier (cut over projection), so a slab edge meeting a wall base is drawn once.

### 2.6 Export profiles and optional metadata (XDATA)

*Exists:* the plan's DXF menu (coordinates); publish sets choose DXF per sheet or view.
*Gap:* no saved profile; no metadata.

*Design.* A **DXF export profile** is a named set in the project's standards (`dxfProfiles`), shipped with four built-ins
that the user copies and edits: *Clean plot* (classic or standard layers, native hatches, ByLayer, no blocks, no
metadata), *Consultant coordination* (element or IFC layers, annotation layers apart, blocks for openings and fixtures),
*Fabrication* (1:1 model geometry, closed polylines and blocks, no annotations, no hatches), *BIM round-trip* (IFC or hybrid
layers, blocks, groups, XDATA). A profile holds: the layer map, the colour mode (ByLayer, ByEntity, hybrid, colour by pen),
hatches (native or lines), blocks (on, off, which categories), groups (on, off), XDATA (on, off), what to leave out
(annotations, hatches, fills, texts), coordinates (internal, base point, map) and units. The plan's and the sheet's DXF
buttons offer the profiles (the last one used first); a publish set and a CDE issue name a profile. One command,
`export.dxf {id, coords?, profile?}`; without `profile`, today's output.

**XDATA.** Opt-in per profile. An APPID `LAPIN` is added to the skeleton's APPID table (its count and handles updated), and
every entity drawn for an element carries `1001 LAPIN`, `1002 {`, then `1000` strings: `v=1`, `class=IfcDoor`,
`type=<type name>`, `typeId=<id>`, `guid=<GlobalId>`, `id=<element id>`, `component=<index>:<material>` when it is one,
`1002 }`. R2000 limits: strings at most 255 characters (cut, with a note), at most 16 KB of XDATA per entity (never reached
by these). An INSERT carries the same on itself. Off by default: no size or privacy cost for routine exchange. Block
attributes (ATTRIB) for the same values are left for later (open question 6).

## 3. Round trip: the DXF import reads Lapin's own exports

The import already maps layers to converters and keeps blocks as symbols. Stage D8 adds the signals this plan writes:

- `DxfReader` reads XDATA (`1001` application groups, kept per entity as name → strings) and the header comment Lapin
  writes, so `drafting.dxfInfo` can say "made by Lapin, profile …, layer map …".
- **A layer map backwards.** When the file's layers match a known map (a built-in or the project's), `dxfInfo` proposes
  the Convert map for it: `A-WALL` / `Walls` / `IfcWall` → walls, `S-COLS` → columns; the user confirms it in the import
  dialog's map (the existing `map` option and `.lapinmapping`).
- **Blocks backwards.** An INSERT whose XDATA names a type that the project has (by type id, else by name) is proposed as
  that type (doors and windows hosted in the wall they lie on, as the converters do today); a block without XDATA but named
  `<type>_<w>x<h>` is matched by name.
- **GlobalIds.** An entity whose `guid` belongs to an element of the open project is never applied silently: the import
  reports the elements that moved, changed or are missing (a comparison list, each one selectable), and updating the
  model from it is a later, explicit command (open question 8). A file from another project keeps its GlobalIds only as
  data on the imported drafting (`dxfGuid`), so a later convert can give the new element that id if the user asks.

## 4. Stages

| Stage | What | Size |
|---|---|---|
| **D1** | `DxfSource` through `Pens.Of`, `Views.Render`'s marks and `PenText`, for DXF writes only; pens split by layer key; `LineMerge` before the split. The *Lapin (classic)* map reproduces today's files byte for byte. | medium |
| **D2** | `DxfLayers.Resolve`, the map format, built-in presets (classic, element, IFC, hybrid, AIA/NCS, ISO 13567 indicative), ISO field checks, colour modes; **Manage → Drafting standards → DXF layers**; `.lapinmapping` `dxf-layers`. | medium |
| **D3** | Export profiles: `dxfProfiles`, the four built-ins, the DXF buttons' menus, publish sets and CDE issue, `export.dxf {profile}`; guide pages. | small |
| **D4** | Material cut hatches, floor, surface and finish hatches and room fills as HATCH, with checked boundaries and the line fallback. | medium |
| **D5** | Blocks: local-frame hashing, names, origins, INSERTs with mirror; fallbacks; sheets. | medium |
| **D6** | Component layers; GROUP per element (opt-in). | small |
| **D7** | XDATA `LAPIN` (opt-in); APPID in the skeleton; the reader reads XDATA. | small |
| **D8** | The import recognises Lapin's exports: maps backwards, blocks to types, the GlobalId comparison report. | medium |

D1 and D2 come first and together; D3 makes them reachable; D4 to D7 are independent of each other; D8 needs D2, D5 and D7.
Each stage updates `docs/user/drafting.md` / `sheets.md` (both languages) and a guide scene (`dxf-export-profile`).

## 5. Tests

All in the engine (xUnit), through Lapin's own reader: no ezdxf, ODA or AutoCAD dependency.

- **Classic is unchanged.** The reference details (`ReferenceDetails`) and the test model's plan and a sheet, exported
  with no profile and with *Lapin (classic)*, byte for byte against today's output (goldens taken before D1).
- **Resolver.** First match wins; `*`, lists, templates with `{…}` tokens; ISO 13567: padding, field lengths, a value too
  long or an illegal character refused with the row and field named; AIA/NCS status from the phase.
- **Round trip through `DxfReader`.** Per preset: every entity's layer is the one the map gives for its element (a wall's
  cut on `A-WALL`, its hatch on `A-WALL-PATT`, a dimension's text with its lines). HATCH: a wall's brick hatch read back as
  one HATCH with the pattern's line families and the wall's loops; a self-intersecting loop falls back to lines with one
  warning. Blocks: twelve doors of two sizes and both hands give the expected number of BLOCKs and twelve INSERTs; each
  INSERT exploded by `DxfImport` equals the loose export within 0.01 mm; a door cut by a viewport stays loose. XDATA: read
  back with class, type, GlobalId per element; an export without XDATA carries none. GROUP: one per wall, its handles
  existing entities. ByLayer: no entity carries 62/370.
- **Format checks.** `AC1015` in the header, unique handles, `$HANDSEED` above the highest, table counts right (LAYER,
  LTYPE, BLOCK_RECORD, APPID), names within the R2000 limits.
- **Dev checks only.** A script (`scripts/dxf-audit.mjs`, not in CI) runs `ezdxf audit` and the ODA File Converter on the
  test files when they are installed; the user opens a sample of each profile in AutoCAD, BricsCAD and LibreCAD/QCAD once
  per stage.

## 6. Open questions, with recommended answers

1. **Default layers stay as today?** Recommended: yes, *Lapin (classic)* is the default and unchanged; the others are
   chosen per project or per profile.
2. **Ship AIA/NCS and ISO 13567 presets?** Recommended: yes, as indicative data (short layer identifiers and the ISO
   field structure only, no text of the standards), marked indicative; the user checks them against the texts they hold
   (the ISO 13567-2 presentation codes in particular) before they are called complete.
3. **DIN?** Recommended: no separate DIN preset. DIN 276 is a cost classification: the user brings it as a classification
   system, and the ISO 13567 preset's element field reads it (`{classification.DIN276}`).
4. **Composite walls as blocks or groups?** Recommended: groups (opt-in), components on their own layers; never a block
   per wall.
5. **Blocks for which categories by default?** Recommended: doors, windows, furniture, sanitary and placed symbols in the
   coordination and round-trip profiles; columns and entourage offered but off.
6. **XDATA, block attributes, or both?** Recommended: XDATA first (on every entity of an element, and on the INSERT);
   invisible ATTRIBs with the mark and type for facility management as a later option, if asked.
7. **ByLayer by default?** Recommended: ByLayer for the element, IFC and standard presets; hybrid for classic, as today;
   *colour by pen number* as an option for offices with a CTB.
8. **Can a DXF update the model?** Recommended: not in this plan. D8 reports what moved or changed by GlobalId and
   converts new drafting into elements; applying changes to existing elements is a separate, explicit command decided
   later.
9. **Native DIMENSION entities?** Not asked in the topic; recommended as a later stage (rotated and aligned dimensions,
   which the reader already reads back as Lapin dimensions), after D2, since a dimension's layer and its text then travel
   together by construction.
10. **Where are profiles kept?** Recommended: in the project's standards (so a template carries them), each one also
    saved as a `.lapinmapping` (`dxf-profile`) for an office to share.
