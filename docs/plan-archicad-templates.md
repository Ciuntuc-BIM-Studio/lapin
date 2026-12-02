# Archicad templates as Lapin templates: feasibility

Asked in forum topic 339 (https://forum.lapinbim.com/t/339): a user offers Consoft's Romanian Archicad 22 template (`ROtemplateAC22.tpl`, 6.9 MB, July 2018) and an attribute file for urban plans (`Atribute pt URBANISM.tpl`, 2.8 MB) and asks for them as Lapin presets: line types, wall types (composites: plasterboard, masonry…), layers, fills, pens, building materials, structure types, zone categories, so Lapin has a ready Romanian/English template.

Status: **analysis only (02.12.2026), nothing built.** This document holds what the files are, what can be read from them, the possible routes, a recommendation, stages and the questions for the user.

## 1. What the files are

Both files were analysed read-only, as untrusted data (`file`, `xxd`, `strings`, `python3 -I`), with nothing executed.

- **Container.** Both start with the magic `ROF FDB ` followed by a version word, then a sequence of blocks each tagged `BL` with a 16-byte GUID-like id and a length. This is Graphisoft's private project-database container (the same family as `.pln`). There is no public specification of it.
- **Compression.** The payload has an entropy of 6.7–7.6 bits per byte across the file. It is compressed with a **proprietary LZ-style scheme**, not zlib, gzip, zip, bzip2, zstd or LZ4: an embedded Apple print-settings plist shows the typical picture of literal runs broken by back-references (`<?xml version="1.0" encodin\0\0\0\x80g="UTF-8"?>`).
- **Readable without decoding.** Only fragments survive:
  - 12 zlib streams near the end of `ROtemplateAC22.tpl` (about 290 KB inflated) hold settings with UTF-16 names: the **pen sets' pen descriptions** (Graphisoft's stock pen set "03 Architectural 100" and its 255 pen roles such as "Walls/Curtain Walls - Cut Structural", "Masonry blocks - Cut Lines"), a sheet index ("BORDEROU PIESE DESENATE", "PLAN PARTER", "SECTIUNE A-A", "FATADA X"), a door/window schedule's columns ("TABLOU TAMPLARIE"), and the default fill and line names ("Solid Line", "Dot & Dashed", "Solid Fill", "25 %", "Strat aer").
  - UTF-16 literals that the compressor left whole: about 3,300 unique strings in the RO template and 900 in the URBANISM file, most of them library-part image and texture names (about 1,800, e.g. `Brick 26 GS.jpg`), Graphisoft's stock property and classification names, and a few dozen **Romanian attribute names**:
    - fills: "0_Hasura caramida - tesere 5+1+Mortar", "0_Hasura piatra cioplita 02", "0_Pavaj 07/08/09/10/18/19", "0_Tigla 01/08", "1_Lemn 00/45/90/135/180", "Zid de piatra cioplita 1/2", "Caramida - Common Bond + Mortar";
    - layer combinations (URBANISM): "02 Schite", "03 Planuri - Preliminare", "04 Planuri - Autorizare", "05 Planuri - Detailate", "06 Planuri - Instalatii", "07 Planuri - Structurale", "08 Randari", "09 Paginarea planselor", "10 Zone 3D Solide", "11 Model Energetic";
    - line types for networks (URBANISM): "_Cablu TV", "_Cablu Telefon", "_Canal menajer", "_Conducta apa", "Canal pluvial".
- **Not readable.** The composites (wall and slab structures with their skins and thicknesses), the building materials' names and values, the layers' names and states, the line types' dashes, the fills' pattern geometry and the zone categories sit inside the compressed blocks. Fragments prove they are there; their content cannot be recovered without decoding the compression and the record layout.

**Conclusion for the files:** without Archicad, we can list some names, but not a single usable composite, material, line type or fill definition.

## 2. The routes

### A. Through a running Archicad, Tapir and the JSON API (recommended)

The user (or the forum user) opens the template in Archicad, and Lapin reads its attributes over the local JSON API with the Tapir add-on, exactly as the `archicad` module already reads models (decision 882, `docs/plan-archicad.md`). Tapir's command schemas (MIT, `docs/archicad-addon/command_definitions.js` in its repository; a checkout is in `~/Documents/GitHub/tapir-archicad-automation`) are the public specification.

What Tapir gives (checked in its schemas, version of 20.08.2026):

| Archicad attribute | Tapir command | What comes back |
|---|---|---|
| any kind, listed | `GetAttributesByType` (`Layer`, `Line`, `Fill`, `Composite`, `Surface`, `LayerCombination`, `ZoneCategory`, `Profile`, `PenTable`, `MEPSystem`, `OperationProfile`, `BuildingMaterial`) | guid, index, name, folder path |
| Pens | `GetPenTables` | each pen table's pens: colour, width, description. (Tapir's schemas list no `GetPens`, which `ArchicadDrawing.cs` calls inside a try with a fallback to the layers' colours: worth checking in T0.) |
| Line types | `GetLines` | `lineType` Solid / Dashed / Symbol, `scaleWithPlan`, `period`, `dashItems` (dash, gap), symbol `lineItems` |
| Fills | `GetFills` | `subType` Vector / Solid / Empty / Symbol / gradients, `scaleWithPlan`, spacing, angle, vector `lineItems` (frequency, direction, offset, dash lengths), symbol lines, arcs and hotspots |
| Building materials | `GetBuildingMaterials`, `GetBuildingMaterialPhysicalProperties` | name, id, manufacturer, intersection priority, cut fill with its pens and orientation, cut surface, λ, density, heat capacity, embodied energy and carbon |
| Composites | `GetComposites` | use (wall, slab, roof, shell), skins (Core / Finish / Other, thickness, building material, frame pen), separators (pen, line type) |
| Surfaces | `GetSurfaces` | colour, transparency, reflection, texture name and size |
| Profiles | `GetProfiles` | use, size, stretch, skins, the outline polygons with their building materials |
| Layers, combinations | `GetLayers`, `GetLayerCombinations` | name, hidden, locked, wireframe, intersection group; each combination's layer states |
| Zone categories | `GetZoneCategories` | name, code, colour, stamp |

Lapin's `archicad` module already calls `GetAttributesByType`, `GetComposites`, `GetBuildingMaterials`, `GetSurfaces`, `GetProfiles` and `GetFills` during a model receive (`ArchicadRead.cs`, `ArchicadDrawing.cs`, `ArchicadTypes.cs`), with fixtures recorded in `engine/tests/Lapin.Engine.Tests/Archicad/fixtures/demo/`. An attribute import reuses the client, the transport and the recording for tests.

- **Pros:** public specification (Tapir, MIT; Graphisoft's JSON API documentation); complete and exact values; works for any template or project, not only Consoft's; Mac and Windows; no file format to maintain; the user's own licensed Archicad does the reading.
- **Cons:** needs Archicad 25–29 with Tapir (Tapir publishes builds for those). An Archicad 22 template opens in a newer Archicad, which converts it; whoever imports needs such an Archicad once. Some Archicad concepts have no Lapin counterpart (§3).

### B. Archicad's Attribute Manager export (.xml)

Archicad's Attribute Manager can save attributes to an `.aat` file (binary, proprietary) or to an XML file.

- The XML is readable text, but Graphisoft publishes **no schema or specification** for it (none found). Reading it would mean inferring its structure from samples: lighter than decoding the `.tpl`, but still not "after a public specification" as Lapin's rule asks.
- It also needs Archicad to write it, so it saves nothing over route A, except for someone whose Archicad is 22–24 (no Tapir).
- **Verdict:** not now. If users on Archicad 22–24 ask for it, the user decides whether an XML reader written from the files the user exports is acceptable (no code copied, the file the user's own export). Until then, not built.

### C. Parsing the .tpl directly

- It needs the container's record layout and the proprietary compression decoded. Neither is published.
- Decoding them is reverse engineering of Graphisoft's private format. Lapin's rule (exchange formats are written after public specifications, with no proprietary SDK code) excludes it. The EU interoperability exception for decompilation does not make it a clean source for an MIT codebase. A format that changes with each Archicad version would also be a constant maintenance cost.
- **Verdict: rejected.** The fragments in §1 were read only to describe the files, not to build a reader.

### D. Side routes that already work

- **IFC:** a sample model with one wall or slab per composite, saved as IFC by Archicad, brings the composites in as `IfcMaterialLayerSet` types with their materials through Lapin's IFC import (names, thicknesses, layer order). No fills, line types, pens or layers. This is useful today, with no new code.
- **DXF/DWG:** a plan saved as DWG/DXF carries line types and hatches as AutoCAD definitions, which Lapin's DXF import and `.lin`/`.pat` readers take. This is partial and indirect.

## 3. Mapping onto Lapin

| Archicad | Lapin | Notes |
|---|---|---|
| Pen set (255 pens, colour + width) | the project's pen table (`penTable`, in `.lapinstandards` options) | Archicad picks a pen by index per element role; Lapin draws by material, category and role (object styles, `Pens.cs`). Import the colours and widths, then map the roles named in the pen descriptions to object styles where a role matches; the rest stays a pen-table entry. |
| Line type, Dashed | `LineTypeDef` (`drafting.lineTypes`, `Standards.cs`) | Dashes in paper mm when `scaleWithPlan` is false; exact. |
| Line type, Symbol | `LineTypeDef` | Lapin's line types are dashes only: the symbol's dash pattern is kept, its drawn symbols are dropped and listed. A symbol line type would need a new Lapin feature (open question). |
| Fill, Vector | `HatchPattern` with `HatchLineFamily` (angle, origin, shift, spacing, dashes) | The same model as a `.pat` line family; `scaleWithPlan` → `HatchUnits.Model`, else `Paper`. |
| Fill, Symbol | `HatchPattern` with a tile (stage 7 of `docs/plan-material-graphics.md`) | Symbol lines → tile lines; arcs as chords by `Lapin.Geometry/Chords`; hotspots dropped. |
| Fill, Solid / Empty / percentage | solid fill, no hatch, a grey of that percentage | Gradients become solid (listed). Image fills are left out. |
| Building material | `IfcMaterial` with Lapin's graphics (section hatch, pen, fill colour), λ (`Thermal.cs`), density | The intersection priority maps to Lapin's cut order (decision 497; `connPriority` is already read in the model receive, decision 955). A material of the same name is settled by `LibraryMerge` (update, keep both, skip). |
| Surface | the material's appearance (colour, transparency) | Textures are Archicad library images: not taken (their licence is Graphisoft's). |
| Composite | wall type and slab/roof type with `IfcMaterialLayerSet` | Skins → layers (thickness, material, Core → the core). Archicad lists skins from the outside face; Lapin from the right of the drawing direction (decision 3): the same conversion as `ArchicadTypes`. Separator pens and line types → the layer lines' pens where Lapin has them. |
| Profile | profile library (`lapin-profiles`) or a wall type with a profile | Later stage: Lapin's profiled walls and the profile library cover part of it. |
| Layer | drafting layer (`DraftLayer`: name, colour, pen, line type, shown, locked) | Lapin's model elements are not on layers (IFC classes and categories; Q4 of `docs/plan-archicad.md`). Archicad's model layers become drafting layers plus a name map, so a later model receive can place elements' 2D on them. |
| Layer combination | Visibility/Graphics sets or layer groups | No exact counterpart: open question Q4 below. |
| Zone category | a room function (`Rooms.Functions` list) and an entry of the "By function" colour scheme (`colorSchemes`, `docs/rooms.md`) | Name, code and colour. |
| Favorites, MEP systems, operation profiles, the property and classification set | — | Out of scope. Favorites are Archicad tool settings; MEP and energy profiles belong to other plans. |

**Where the result goes.** The import writes into the open project as **one undo step**, with a preview (`ImportPreview`, the same dialog as every library import, D13). Then the existing tools make it reusable:

- **File → Save as template…** (decision 470) keeps the types, materials, standards, line types, hatches, pen table and colour schemes as a `.lapin` template in `<user-dir>/templates`, which can be the default for new projects;
- **`.lapinstandards`** (line types, hatches, layers, pen table, object styles), **`.lapintypes`** or the `lapin-types` JSON (wall and slab types with their materials) to share them;
- the store's kinds `template`, `standards`, `types`, `hatches`, `lineTypes` to publish them (only for content one may publish, see §4).

So "a Romanian template" in Lapin is a **project template** (`.lapin`) plus, for stacking, a `standards` pack and a `types` pack, and the `ro` rule pack of `docs/plan-national-packs.md` (P7–P9). It is not a new edition: an edition is a set of modules (`products/`), and the template is content that any edition loads.

## 4. Licence and content

- **The Consoft template is third-party content.** Its selection and arrangement of attributes (names, structures, fills, pen sets) is the work of Consoft (and in part Graphisoft's stock template it is built on: its pen set, library images and properties). **Lapin must not ship it**, in a build, in the store or in this repository, even converted. The forum user's sharing does not change that.
- **A user's own copy may be imported.** A licensed Archicad user reads their own template through their own Archicad (route A) into their own Lapin project or template. That is their use of their content, as with any IFC file.
- **The shippable alternative is a Lapin-authored Romanian template.** Its wall and floor types should come from common Romanian practice: BCA 25/30, cărămidă 25 with plasters, plasterboard on CW/UW 50/75/100 with one or two boards, ETICS with EPS or mineral wool, RC slabs with screed and finish. Its λ and densities should be indicative values with their public source (e.g. C107 tables, producers' public data sheets: values, never copied tables, as in `docs/plan-national-packs.md`). Its hatches should follow SR ISO 128-50 and be drawn by Lapin (`docs/plan-material-graphics.md`, no `.pat` copied). Layer names should follow Romanian practice and be written fresh. The template is marked indicative and lives with the `ro` pack (P8 of the national packs plan).
- **The Romanian names seen in §1** ("Hasura caramida", "Pavaj", "Tigla", "Lemn 45") are ordinary trade words. Lapin's own template may use the same plain words, but must not reproduce Consoft's list, numbering or definitions.

## 5. Recommendation

1. **Route A**, as a new stage of the `archicad` module: **File → Import → Attributes from Archicad…** (`archicad.attributes.survey` reads and counts; `archicad.attributes.import {kinds, choices}` writes them, one undo step, through `LibraryMerge`). It is open, MIT, desktop only like the module. This serves the forum user and any office moving from Archicad, with their own templates.
2. **Route D documented now** in the guide (Archicad page): composites through an IFC sample until A ships.
3. **A Lapin-authored Romanian template** shipped with the `ro` pack: separate work, independent of Archicad.
4. **Routes B and C not built** (B on demand, if the user accepts it; C never).
5. **The forum answer:** thank the user; say that Lapin will not convert or ship Consoft's template (third-party content); offer the Archicad import for their own use and a Lapin-written Romanian template; ask which Archicad version they have (§7, Q1).

## 6. Stages

| Stage | What | Effort |
|---|---|---|
| T0 | Measure: open `ROtemplateAC22.tpl` in the user's Archicad (with Tapir), record every attribute command's answer as fixtures (`RecordingTransport`, like A1) under `engine/tests/.../Archicad/fixtures/` (a **synthetic** template, not Consoft's: the fixtures go into the public repo; Consoft's answers stay on the user's disk for local runs only). Count each kind. | S |
| T1 | **Materials and composites → materials and wall/slab types** (engine, Opus): building materials with graphics, λ, density, priority; composites as types, skin order and core; merge preview. Tests first on the synthetic fixtures: a 3-skin wall (plaster 15 / brick 250 / plaster 20) gives the Lapin type with the layers in Lapin's order and the core on the brick; a material already in the project with other values asks update / keep both / skip. | M |
| T2 | **Fills and line types → hatches and line types**: vector fills as line families (spacing, angle, dashes, paper or model units), symbol fills as tiles, dashed line types exact, symbol line types reduced to their dashes and listed. Tests: one fill of each kind drawn and compared with Archicad's own numbers. | M |
| T3 | **Pens, layers, zone categories**: pen table, drafting layers with their states, room functions and the "By function" scheme. | S |
| T4 | **UI and guide**: the import dialog (kinds to take, counts, `ImportPreview`), then Save as template; guide page (Archicad, EN and RO) and a scene in `scripts/user-docs/scenes.mjs` (on the synthetic fixtures, with Archicad faked); strings in every language of `ui/src/i18n`. | S |
| T5 | Profiles and layer combinations, after Q4 and Q5. | M |
| R1 | **Lapin's Romanian template** (separate track): wall, floor and roof types, materials with indicative λ and density and sources, SR ISO 128-50 hatches, layers, zone functions in Romanian and English; as a built-in template card and in the store (`template` + `standards` + `types`), with the `ro` pack (national packs P8). | M |

T1–T4 make a usable import (about a week of work). R1 does not depend on them.

## 7. Open questions for the user

- **Q1.** Which Archicad does the forum user have (22, or 25–29)? Tapir starts at 25. If only 22–24, route A needs someone else's newer Archicad or route B. *Meanwhile: route A.*
- **Q2.** May Lapin read an undocumented XML that the user's own Archicad writes (route B), if users on Archicad 22–24 ask for it? *Meanwhile: no.*
- **Q3.** Is the Lapin-authored Romanian template (R1) wanted now, and in which languages (RO names with EN beside them, or two templates)? *Meanwhile: proposed, one template with Romanian names and English descriptions.*
- **Q4.** Archicad's layer combinations: should they become Visibility/Graphics sets (by category) or a new "layer state" of drafting layers? *Meanwhile: not imported; the layers themselves are.*
- **Q5.** Should Lapin gain symbol line types (dashes plus drawn symbols such as the networks' "_Canal menajer")? *Meanwhile: reduced to dashes, listed in the report.*
- **Q6.** Should the forum answer be drafted now, for approval? (The forum is in English.)
