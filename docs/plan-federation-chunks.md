# Federation and spatial chunks: many linked models, large models in memory

Approved by the user on 23.12.2026 ("da, scrie planul în docs/plan-federation-chunks.md si incepe cu 1 si 2"); the open questions answered the same day ("da, de acord cu toate recomandările, pornește S2b", §11). Decisions 4371–4380, 4461 (S1 and S2a built) and 4479–4486 (S2b built).
Stages S1 (measure) and S2 (links as separate models) are started here; S3–S7 are proposed.

## 1. Why

Two kinds of project outgrow what Lapin holds today:

- **Coordination models.** An architect's model with the structure, MEP and the neighbour's building linked in: a few large models side by side, each read-only for the host, each reloaded when its author sends a new copy.
- **A village or a district.** A 1 km radius made of a few hundred houses, each its own Lapin project (about ten types placed many times), with terrain, roads and a few thousand trees.

Today both end as one model: every link is imported into the host. The host's memory is the sum of all links, each link goes through the host's undo history, a save writes every linked element again, and each edit's diff, drawing and neighbour search walk all of it. A house type placed 40 times is held 40 times.

## 2. Today's state (read in the code, 23.12.2026)

| What | Where | How it holds the content |
|---|---|---|
| IFC link | `project.importIfc {mode: "link"}` → `IfcImport.Link` (`Lapin.Ifc/IfcImport.cs`) | The file is imported as `auto`; every entity it brought gets `linkId` (`Links.Tag`); one `LapinLink` entity. All in the host's entities, relations, builds and undo. |
| Lapin hotlink | `project.linkLapin` → `HotLinks.Link` (`Lapin.Protocol/HotLinks.cs`) | The source `.lapin` is loaded into a throw-away `Session`, placed there (`element.transform`, `Carry` for references), written as IFC with Lapin's intent, the GlobalIds re-seeded (`HotLinks.Seeded`, MD5 of `seed/id`), then `IfcImport.Link`. Same as an IFC link afterwards: in the host's entities and undo. |
| DXF link (XREF) | `drafting.linkDxf` (`Lapin.Drafting/Cad/DxfXrefs.cs`) | **The pattern to follow.** One `LapinLink {kind: "xref"}` in the model; the content in a `Store` held outside the model keyed by the file; tiles with prefix-LOD; the plan asks for the tiles it shows (`drafting.xrefTiles {id, version, lod, tiles}`); snaps from received tiles; printed through an `IViewAnnotations` (`DxfXrefs.PrintMarks`); reload by the file's key. |
| Point cloud | `pointcloud.link` (`Lapin.PointClouds`) | One `LapinLink {kind: "pointcloud"}`; an octree of tiles in the user's folder, the 3D view asks by camera (`pointcloud.tiles`). |
| Editing guard | `CommandContext.EnsureEditable` | Refuses `Add`/`Replace`/`Remove` on anything with `linkId`. |
| Visibility | `Links.Filter : IViewElementFilter` | A hidden link's elements leave every view; a halftone link draws `#9ca3af`. |
| `.lapin` format 3 | `Lapin.Package/LapinPackage.cs`, `docs/format-lapin.md` | Zip; SHA-256 content-addressed parts; Arrow tables per module × class × storey. Unchanged parts are reused between saves. |
| Instancing, levels of detail | `docs/plan-instancing.md` (decisions 166, 1206–1209) | `SharedMesh` + `RenderInstance` in the diff; `RenderPart.Lods`; the view merges what can merge. |
| Memory | `Session.Memory()` (`session.memory`), decisions 4345–4347 | Builds' bytes, reads, undo steps and `History.UndoBytes`; idle trim; a byte budget for undo. |
| Neighbour queries | `NearReads`, `PlaceReads`, `RevisionCache` | Per storey and per box; they read the host's own entities only. |
| Drawings | `Views.Render` → `Rendered(Pens, Marks…)`; `IViewAnnotations` marks; one resolver `VisibilityGraphics` | A view is drawn from the host's entities; modules add marks. |

Clash detection stays in the Atrium app (decision of 26.11.2026); this plan only makes sure a clash can name (linkId, GlobalId).

## 3. Design

### 3.1 A link is a separate read-only model (S2)

A **linked model host** (`LinkedModels`, Lapin.Platform) holds, beside the project, one read-only model per distinct source:

- A *source* is keyed by the SHA-256 of its bytes (the file's content, not its path), so the same file linked twice, or a house type placed 40 times, is held once. A link (`LapinLink`) names its source by `options.hash`, keeps its own placement (x, y, rotation, mirror, z, elevation mode) and its own `seed`.
- The source is loaded once into a `Session` of its own (its builds, its drawings, never its undo: it is never edited). Nothing of it enters the host's entities, relations, builds, journal or undo history. Linking, reloading, placing anew and unlinking are each one undo step on the `LapinLink` entity alone.
- **Identity.** An element of a link is named by (linkId, GlobalId). Its GlobalId is the one the import gives it today (`HotLinks.Seeded`: MD5 of `seed + "/" + source id`), worked out on demand (`LinkedModels.IdOf`), so a project upgraded from imported hotlinks keeps the ids its dimensions, tags and schedules name.
- **3D.** The source's render is merged once per source and colour into a few batches (positions, normals, indices, and the element ranges each batch holds, for picking); every link of that source draws the same buffers under its own matrix (instancing for free). Halftone at 35 % opacity, hidden when the link is, as today.
- **Drawings.** An `IViewAnnotations` (`LinkedModels.Marks`) draws, in a host plan of a storey, the source's own plan of the storey at the same height (±1 mm, as the import matches storeys), by the source's own `Views.Render` (so its own `VisibilityGraphics`, styles and pens: "by linked view"), mapped by the link's placement, halftone or hidden as the link says, on screen and on sheets alike. The rendered source plan is cached per source and view (a source never changes while it is held).
- **Convert to native** still imports: the existing hotlink path (`HotLinks.Link`) brings the elements in, and the link becomes the project's own, in one undo step.
- **IFC links** follow the same host: the IFC is read once into a chunked cache keyed by the file's hash (S2c/S3), then served as a source.

### 3.2 Format 3 gains a spatial key (S3)

Each Arrow table is cut by module × class × storey × **cell**. A cell is a node of an adaptive quadtree over the storey's XY extent, split until a cell holds about 2,000–5,000 elements (the size automatic, an expert override in Project settings: decision 4373). Each cell part carries its bbox, its counts and an HLOD proxy (§3.4). Content addressing reuses unchanged cells, so a save after an edit in one corner of a village writes that corner's parts only.

### 3.3 A small index loaded first (S3)

`index.arrow` per package: GlobalId → (cell, bbox, class, storey, a few key properties: name, type, phase, linkable classification). Opening a project or a link reads the index and the manifest; the cells come when asked. Schedules that only count or list key properties read the index.

### 3.4 Three residency states per cell, one memory manager (S4)

| State | Holds | Used for |
|---|---|---|
| Index only | the index rows | finding, counting, a far HLOD proxy |
| Display | the cell's display meshes (from a disk mesh cache keyed by the cell's hash) | 3D, near |
| Full | the cell's entities, built | drawings, quantities, picking, snaps, editing |

A memory manager (`LinkedModels` for links first, the host in S5) keeps budgets (§6) and evicts least-recently-used cells by priority: the edit scope and selection first, then open sheets and the view in front, then camera distance. HLOD (per cell and per building) is a **derived cache, never the model**: coarse copies are for the screen only; quantities, drawings, exports and picking use the real parts (one rule: `Chords`).

### 3.5 The 3D view asks for tiles (S4)

By frustum and screen-space error, the concepts of OGC 3D Tiles (bounding volumes, geometric error, refinement by replace/add), written from the public specification with no dependency. Far cells draw their HLOD; near cells their meshes; a cell is never more than one request.

### 3.6 Editing loads a working area and a halo (S5)

The host itself becomes partial: editing loads the cells of the working area plus a halo of neighbours wide enough for joins, hosting and `NearReads`/`PlaceReads` (which go through the manager and say when they would need a cell not loaded, so it is loaded first). The riskiest stage, last.

### 3.7 Drawings and schedules per cell, Atrium sync per chunk (S6)

A view's drawing is cached per cell (through the one `VisibilityGraphics` resolver), so an edit redraws its cell only. Atrium syncs content-addressed cells, not whole models.

### 3.8 Later: a very large link in its own engine process (S7)

A link past the budget runs in an engine process of its own, serving its tiles and marks over the same protocol.

## 4. Data structures and protocol

### 4.1 A separate link (S2)

`LapinLink` attributes, beside today's (`kind`, `file`, `path`, `visible`, `halftone`, `in3d`):

```json
{ "kind": "lapin",
  "options": { "x": 0, "y": 0, "rotation": 0, "mirror": false, "z": 0, "elevation": "absolute",
               "seed": "…", "modified": "…", "separate": true, "hash": "<sha256 of the source>" } }
```

- `separate: true` marks a link held by `LinkedModels`; without it a link is imported as before (old projects, and the default until S2c, decision 4376).
- From a browser the bytes are kept by hash for the session (`LinkedModels.Keep`), as a browser XREF keeps its `key`.

Engine (`Lapin.Platform/LinkedModels.cs`):

- `LinkedModels.Source` — one held source: its `Session`, hash, bytes length, storeys with elevations, merged 3D batches, cached plan marks per view, estimated bytes.
- `LinkedModels.Placement` — a link's matrix from its options.
- `LinkedModels.IdOf(seed, sourceId)` — the GlobalId a link gives a source element.
- `LinkedModels.Marks : IViewAnnotations` — the source's plans in host plans.

Protocol:

| Method | Kind | What |
|---|---|---|
| `project.linkLapin {…, separate: true}` | command (one undo step) | a separate link: the `LapinLink` alone |
| `project.reloadLink {id, …}` | command | read again (same seed), or placed anew; the source re-read if its hash changed |
| `link.unlink`, `link.update` | command | unchanged |
| `link.convert {id}` | command | a separate hotlink is imported then made native, one step |
| `link.models` | query | the held sources: hash, file, links using it, elements, estimated bytes |
| `link.meshes {id}` | query | a separate link's merged batches (base64 float32/uint32), its matrix, halftone, element ranges |
| `session.memory` | query | gains `linkedSources`, `linkedBytes` |

None of the queries is a command; `link.meshes` and `link.models` are read-only and allowed to a shared session's guests as the other `doc.query` reads are (`EngineDispatcher.AllowedRemote`).

### 4.2 Cells and the index (S3, proposed)

Manifest part `cells.json`: `[{cell, storey, module, class, bbox:[6], count, part: sha256, hlod: sha256}]`; `index.arrow` columns `id, cell, class, storey, minx…maxz, name, type`. A disk mesh cache in the user's folder (`MeshCache/<sha256 of cell>`), as `PointClouds/<key>`.

## 5. Compatibility and upgrade

- **A project with imported hotlinks** (made before S2) opens as it is until S2c. S2c adds `SeparateHotLinksUpgrade : IProjectUpgrade`: for each `LapinLink {kind: "lapin"}` whose source can be found (path, relative path, beside the project), the imported entities are dropped and `separate: true` + `hash` set; their GlobalIds are kept by construction (`IdOf` = `Seeded`), and every host reference that named them (dimensions, tags, views' element overrides, schedules' picks) is rewritten to (linkId, GlobalId). A link whose source cannot be found stays imported (it still shows, nothing is lost).
- **Format 3 without cells** (S3) is read as one cell per module × class × storey; an older build ignores `cells.json` and reads the tables as today (cells are a split of the same tables, never a different schema).
- Each command one undo step; GlobalIds stable; `pnpm perf:guard` must pass for every stage that touches the 3D view or builds.

## 6. Budgets (proposed, decision 4375)

| | Default | Notes |
|---|---|---|
| Held sources (S2) | no limit in S2; LRU above 2 GB of estimated source bytes in S4 | a source no link names is dropped at once |
| Display cells | 1.5 GB of meshes, or 25 % of the machine's memory | |
| Full cells | 1 GB built, or 15 % | the edit scope never evicted |
| Cell size | automatic, 2,000–5,000 elements | expert override (decision 4373) |
| First frame | under 2 s for the village, HLOD first | |

## 7. Tests per stage

- **S1.** `FederationBenchmarkTests` (opt-in, `LAPIN_FED_BENCH=1`; `LAPIN_FED_IFC=<file.ifc>` for an IFC copy case; `LAPIN_FED_N`, `LAPIN_FED_HOUSES` for sizes): coordination and village cases, imported vs separate, printed as a table.
- **S2.** `LinkedModelTests`: a separate link adds no entity but the `LapinLink` and one undo step whatever the source holds; memory grows by about one copy per distinct source (the same file twice is one source); reload keeps ids and takes the new content; place anew; unlink; convert to native brings the elements in under the same GlobalIds, in one step; ids by (linkId, GlobalId) equal the imported ones; the plan of the host's storey shows the source's plan, placed; hidden/halftone; `link.meshes` batches placed by the matrix. S2c: upgrade of an old project keeps references.
- **S3.** Round trip of a celled package; an edit in one cell rewrites one part; an old package reads as one cell.
- **S4.** Eviction order under a small budget; HLOD never used by quantities, drawings, exports or picking.
- **S5.** Joins and hosting across a cell border with only the working area loaded give the same model as fully loaded.

## 8. Baseline and results (S1, S2)

Measured on 23.12.2026 on the M1 Max, Debug engine in the test host, `LAPIN_FED_BENCH=1 LAPIN_FED_N=8 LAPIN_FED_HOUSES=400 dotnet test --filter FederationBenchmarkTests` (`LAPIN_FED_MODES=apart` for the separate cases alone). The building is 6 storeys of 8 × 8 rooms, a wall and a door each side, a slab a storey (≈ 3,500 elements a copy); the village 400 houses of ten types (4–6 walls, a door, two windows, a floor) on a spiral of 1 km radius, on a flat terrain 2.1 km square; the trees were left out (the planting refused the density first asked, fixed afterwards in the bench, not yet re-run). `modele/Bloc-P-4.ifc` was not in the checkout, so the IFC case (`LAPIN_FED_IFC`) was not run.

"Imported" is today's hotlink (the source exported as IFC and imported into the host); "apart" is S2a (`project.linkLapin {separate: true}`). "Heap" is the managed heap over a fresh session's after a full collection; "3D first frame, engine" is the host's snapshot plus, apart, each source's merged batches once; "3D sent" what both weigh on the wire.

| Case | Mode | Links | Host entities | Link (s) | Heap after linking (MB) | Heap after 3D (MB) | Undo (KB) | Save (s) | Save (KB) | 3D first frame, engine (s) | 3D sent (MB) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| coordination, 8 × building | imported (before) | 8 | 27,811 | 961.0 | 1,397 | 1,195 | 416 | 0.57 | 3,537 | 169.0 | 149 |
| coordination, 8 × building | apart (S2a) | 8 | 12 | 6.8 | 116 | 369 | 0 | 0.02 | 5 | 0.28 | 35 |
| village, 400 houses | imported (before) | 400 | 10,508 | 1,931.7 | 350 | 167 | 8,069 | 0.12 | 1,193 | 17.4 | 61 |
| village, 400 houses | apart (S2a) | 400 | 414 | 0.3 | 68 | 70 | 39 | 0.01 | 39 | 4.6 | 26 |

What the numbers say:

- **Linking** is 140× (coordination) and 6,000× (village) faster: an imported hotlink exports its source as IFC and imports it, each copy again, and every import walks a host that grows with each link; apart, a source is read once and each further link is one entity.
- **Memory** grows by one copy per distinct source: 369 MB for the building linked eight times, the same as linked twice (measured with 2 and 8 links), against 1,195 MB imported for eight. One source held apart still costs more than one imported copy (≈ 150 MB): its session keeps its builds and the render its load made, and the merged 3D (25 MB) is built from that render; finding what else the source keeps after its batches are merged (≈ 250 MB that a heap dump did not attribute) is S4's first task.
- **Undo** holds nothing of a link apart (39 KB for 400 links: the link entities), against 8 MB imported.
- **Saving** writes the link entities only (39 KB for the village against 1.2 MB).
- **3D:** the engine's share of the first frame falls from 169 s to 0.28 s (the source's load render is merged, never built again), and the wire from 149 MB to 35 MB, the same batches drawn under each link's matrix. The village's 4.6 s is the host's own terrain (2.1 km square), not the houses.
- **Re-run after S2b (23.12.2026, Debug, `LAPIN_FED_MODES=apart`):** coordination 8 links in 8.4 s, 116 MB after linking, 369 MB after the 3D, 0 KB undo, save 0.01 s and 5 KB, first frame 0.29 s and 35 MB sent; the village (its trees planted now, no refusal) 0.3 s, 68 MB, 70 MB, 39 KB undo, save 39 KB, first frame 4.71 s and 26 MB. The same as S2a within noise: S2b's picks, sections and schedules cost nothing until a view asks for them.
- **Where the held source's extra memory goes (S4's first question, `Probe_when_asked`, `LAPIN_FED_PROBE=1`, each stage in a method of its own).** The 6-storey building held apart costs 116 MB once linked and 131 MB with its 3D merged (the batches 25 MB): the same as the project opened on its own (116 MB, 137 MB after its snapshot), the source's builds (2,598, 89 MB estimated) being most of it. The ~240 MB more comes only after its batches are written once as JSON (35 MB of base64 text, the 3D view's `link.meshes`): 369 MB. Nothing of the source grows; what stays is the serialisation's working memory (the shared array pool's large buffers kept by the JSON writer, and the strings it made), which a later phase gives back (the imported run that followed measured below its own baseline). S4's first task becomes: send `link.meshes` as a binary frame (the protocol's `BinaryFrame`, as the render diff is) or batch by batch, never as one 35 MB JSON text; then drop the builds' render items of a held source once merged (its drawings need the B-reps, not the render arrays).
- **The plan's message after decision 4490 (23.12.2026, Debug, `LAPIN_FED_MODES=apart`; `view.drawing` of the host's first level, the bench's `PlanMessage`).** Coordination, 8 links: 5,354 KB with 2,312 marks, all of linked elements, drawn in 0.43 s cold and 0.24 s again, before; 2,062 KB with no mark, 0.26 s and 0.09 s, after (−61 %). Village, 400 links: 13,469 KB with 3,787 marks (3,787 of linked elements; the rest of its size is the host's terrain), 0.83 s and 0.86 s, before; 8,649 KB with 10 marks, 0.59 s and 0.48 s, after (−36 %). A pick near a point (`link.pickNear`, radius 1 m) in the coordination case: 15.8 KB, 49 ms the first time (the source drawing's index built), then 0.39 ms an ask; the other columns unchanged within noise.
- The imported rows were measured before the separate source reused its load's render and before the frame was measured in a method of its own, so their "after 3D" column may count a few tens of MB of the measurement itself; the separate rows are the final code's.

## 9. Stages

| Stage | What | State |
|---|---|---|
| S1 | Measure: coordination (N copies of a model, IFC and Lapin) and a village of linked houses | built |
| S2 | Links as separate models | S2a and S2b built (see §10); S2c next |
| S3 | Cells in format 3, the index, a disk mesh cache | proposed |
| S4 | Memory manager, HLOD, tiles by screen-space error | proposed |
| S5 | Partial loading of the host itself | proposed, last (decision 4374) |
| S6 | Drawings and schedules per cell; Atrium sync per chunk | proposed |
| S7 | A very large link in its own engine process | proposed |

## 10. What S2 holds, and what is next

**S2a, built (23.12.2026).**

- `Lapin.Platform/LinkedModels.cs`: the linked model host. Sources keyed by SHA-256, held once, let go when no link of the project names them (after a reload took another, an unlink; an undo reads them again from the file). `Source` (its session, storeys, altitude, elements, estimated bytes), `Placement` (mirror, turn, move, raise; the 12-number matrix), `IdOf` (the import's seeded GlobalId), `Batches` (the source's load render merged by colour, packed arrays kept, JSON made when asked), `PlanMarks : IViewAnnotations` (the source's plan of the storey at the same height, by its own `Views.Render`, placed, halftone, hidden; cached per source and view), `Report`, `MeshesOf`; queries `link.models` and `link.meshes`. `Links.ToJson` counts a separate link's source; `link.unlink` lets its source go; `session.memory` gains `LinkedSources` and `LinkedBytes`.
- `Lapin.Protocol/HotLinks.cs`: `Source` (a package read into a read-only session, its own links made part of it as an import does), `Install` (the reader for sources found after a project opens), `LinkSeparate` (link, reload, place anew: one step on the link entity), `ConvertSeparate` (imported under the link's seed and made native in one step, through a new `after` hook of `IfcImport.Link`).
- `EngineDispatcher`: `project.linkLapin {separate: true}`; `project.reloadLink` reads a separate link again or places it anew; `link.convert` of a separate link goes through `ConvertSeparate`.
- `ui/src/viewport/linkedModels3d.ts` and `Viewport3D.tsx`: the 3D view asks `link.meshes` once per source and draws every link of it with the same geometries under its matrix (from the link's options, as the engine places it), halftone at 35 %, hidden as the link is; not picked.
- Tests: `LinkedModelTests` (9: only the link and one undo step; the same file ten times held once, a second source a second copy; the ids an import gives; reload under the same seed, the old source let go; convert to native in one step under the same ids, undone back to the link; unlink lets the source go and undo finds it again; a plan shows the source's plan placed, halftone grey, hidden none; the 3D merged by colour under the link's matrix; a saved project finds its link again by its file), `linkedModels3d.test.ts` (3), `FederationBenchmarkTests` (opt-in).

**S2b, built (23.12.2026; decisions 4479–4486).**

- **Identity.** A link's element is `linkId#GlobalId` (`LinkedModels.KeyOf`, `Split`; the form of a part of an owner, `grid#A`), its GlobalId the import's (`IdOf`), both ways once per seed (`IdsOf`). `ElementOf(model, key)` reads it from the source; `link.element {id}` gives its properties read-only (class, name, type, storey, link, file, both ids, attributes), allowed to guests as the other reads.
- **Picking and snaps.** In plans, sections and elevations each linked element has a pick mark under its key (the source drawing's own PICK lines and cut loops, placed; `data.linked` its class and name), taken by a click, a selection box and the object snaps (`planPick.linkedNodeOf`). In 3D a click (not the hover) ray-casts the links' merged batches; the triangle's batch range names the source element and the interface works its GlobalId out as the engine does (`ui/src/viewport/linkedIds.ts`: MD5, the Guid's byte order, IFC's 22 characters; the same values asserted on both sides); the selected linked elements are lit. Neighbour searches stay the source's own: nothing walks the project's elements for a link's.
- **Properties.** `LinkedElementPanel`, the sub-selection panel of `LapinLink` (owner#tag), read-only, with **Select the link**.
- **Sections and elevations** (`LinkedModels.SectionOf`): a plain section's or an elevation's frame brought into the source's coordinates (the placement undone), drawn by the source with the host's plane (an elevation's line moved back past the source's extent, so it cuts nothing), a mirrored link's x read backwards; cached per source, plane, depth, scale and overlay. Tested against an imported copy at the same placement (turned 30°, plain and mirrored): the walls' drawn extents agree within 2 cm. Developed, jogged and across-element sections do not show links yet.
- **Visibility / Graphics per link**: the view's row hides or greys the link there; displayed `custom`, the row's categories and classes over the source view's graphics (drawn by the source's own resolver, cached by the overlay); the 3D view's row (`view3d.graphics.links`) hides or greys the batches; the dialog's classes tab lists the source's classes.
- **Tags** of linked elements (`drafting.addTag {element: key}`): text read from the source, leader to where it was picked, never held to follow (it moves with its link), found again after a reload under the same seed. Part, material key and build-up tags are refused (they read the project's own elements).
- **Schedules**: a field schedule with `links: true` (**Linked elements** in its dialog) lists the separate links' elements too, keyed rows read from each source, their link's name in the `link` field; a source placed by many links is listed once per link.
- **File → Link Lapin project…** has **Hold apart (lighter)**, off until S2c, its hint said in the box; every language; the guide's Import/Export page (EN and RO) and the `hotlink` scene (offered off by default; a third placement held apart brings only its link, its walls picked by key).
- Tests: `LinkedElementTests` (8, written first and failing on the code before: the key API did not exist), `LinkedModelTests` (9, the plan's marks now counted without the pick marks), `linkedIds.test.ts`, `linkedModels3d.test.ts` (6), `planPick.test.ts` (linked picking).
- **Picked near the cursor (decisions 4490–4491, the user's answers of 23.12.2026).** A plan, a section or an elevation sends no pick mark of a linked element any more (one each made the drawing grow with every link: 2,312 on the coordination benchmark's first-level plan); the drawing carries the shown links' boxes (`links: [{id, box}]`, for framing) and the view asks `link.pickNear {view, at, radius}` near the cursor (48 px round it, asked again only when the cursor nears the edge, one ask in flight), `{view, box}` for a selection box and `{view, ids}` for the selection and the selected tags' targets, so they stay lit (`ui/src/viewport/linkedPicks.ts`). The engine answers from a grid index each source drawing builds once (`LinkedModels.PickIndex` on `Drawn`, cells sized from the drawing's area per mark, large marks apart; a section's or an elevation's frame cached per view and revision): an ask looks at the cells round it, never at every element. Snaps are unchanged: the links' lines are in the drawing's pens. Hover, click, Tab, box and the tag tool take linked elements as before; **only the plain selection and Tag** do: every other tool and command step passes over them (`pickAt` with classes never returns one, `CadHost.pickAny(p, {linked})` only for a step marked `linked`, the tag command's; no carry-drag of a linked element), the engine's refusal kept behind it. Message sizes: §8 (coordination 5,354 KB → 2,062 KB).
- Left for S2c: dimensions associative to linked elements (a dimension snapped to a link keeps its points today), sections developed along a path through links, "by host view".

**S2c.** Separate links the default; `SeparateHotLinksUpgrade : IProjectUpgrade` (decision 4378); IFC links held apart, read once into a cache keyed by the file's hash; nested links held as their own sources rather than flattened.

## 11. Open questions for the user

Answered by the user on 23.12.2026 ("da, de acord cu toate recomandările, pornește S2b"): every recommendation taken.

1. Cell size automatic with an expert override (decision 4373): confirmed.
2. Partial loading of the host's own model only in S5, after links and cells (decision 4374): confirmed.
3. The village case (400 houses, 10 types) is the target, and later a variant with real terrain and trees (decision 4372): confirmed.
4. A linked plan drawn "by linked view" now, "by host view" later (decision 4377): confirmed; S2b draws sections and elevations the same way.
5. When S2c makes separate links the default, old imported hotlinks are turned separate automatically on open when their source is found, with a message and undo; a missing source leaves them imported (decision 4378): confirmed, built in S2c.

Answered by the user on 23.12.2026, after S2b:

6. Linked elements are pickable only near the cursor: the drawing sends no per-element pick marks for links, the interface asks the engine for those near the cursor (or in a box), answered from an index built once per source view (decision 4490): built.
7. Tools other than tags ignore linked elements altogether: none offers, lights or takes them; selection, Properties (read-only) and snaps to their lines stay; the engine keeps its refusal as a safety net (decision 4491): built.
