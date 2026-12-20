# Large models: shared bodies and instancing (decision 166)

Branch `perf/instancing`. Merged into `main` when every stage below passes its tests.

**Status (29.10.2026): stages 1–4 done, and stage 5 for IFC.** Results are under "Measured after", and what is left under "Still open".

## Why

`cubes_1m_fixed.ifc` (251 MB): a million `IfcBuildingElementProxy` sharing one
`IfcProductDefinitionShape` (a 1 m cube), each with its own `IfcLocalPlacement`.

Measured on an M1 Max, Release, after the quadratic steps were fixed (commit 9951674):

| | 10k | 100k | 1M |
|---|---|---|---|
| import | 1.6 s | 8.9 s | 113 s |
| diff frame to the UI | 22 MB | 218 MB | **fails: over 2 GB** |
| snapshot | 0.75 s | 3.5 s | 49 s |
| plan drawing | 0.65 s | 2.9 s | 70 s |
| save / open `.lapin` | 0.27 / 0.9 s | 1.4 / 6.4 s | 18 / 88 s |
| managed memory after import | 0.4 GB | 2.3 GB | ~21 GB |

### Where the cost is, per element
- **The body, in world coordinates, as JSON on the entity** (`StoredBodies`, `attrs.body`): about 60 `JsonNode`s, 3–4 KB.
  - Copied again into every `NodeDto.Props` of a diff or snapshot, so it travels to the UI twice: as JSON in the frame's header and as the render's buffers.
  - Copied again into the recovery journal.
  - Written as a JSON string per entity in `.lapin`.
- **`Built`**: its own `Solid` (`SolidFromMesh` run again on every build), a tessellation with vertices repeated per face, edges, the `Reads` set, and seam planes. About 3–4 KB.
- **In the UI**: one `THREE.Group` per element, with a `Mesh`, a new `MeshStandardMaterial` and a `LineSegments` per part. That is about 2 draw calls per element: 2M for 1M cubes, before shadows.

## What BubbleBIM-Standalone taught

These are BubbleBIM's own techniques, rewritten here (MIT). No MPL code is used: not web-ifc, not ifc-lite.

- **Dedup by representation id** (`ifcTilePipeline.worker.ts`): a geometry used two or more times becomes local geometry, plus `{elementId, matrix, colour}` per instance. One element may own several sub-meshes; highlight, hide and delete act on all of them.
- **Dedup by hash** of the centred float32 mesh, with a double-precision centre per element (`frag_writer.py`), for files written in world coordinates. "Or a million identical cubes become a million meshes."
- **`instanceId → elementId` and `elementId → refs[]`**, driving `setColorAt` (highlight), visibility and `setMatrixAt`. Opaque and transparent instances are kept in separate batches.
- **A shared buffer is copied before it is transferred**, since it can be transferred only once. Data from a memory pool is copied before it is transformed (the Fragments pitfall).
- **Containment relationships in batches of 500** in the written IFC. The importer's quadratic copy is fixed in 9951674.
- **Kept for later, not in this plan:**
  - tiles streamed by frustum and distance under an LRU byte budget, with in-flight cancellation;
  - meshlet culling;
  - a persistent cache in IndexedDB (IFC hash → gzip tiles);
  - batches merged by (material, type, storey) for native elements, with triangle ranges for picking (2 800 → 174 draw calls for a five-storey block).

## The design

### Engine model: a shared body and its instances
- **`LapinSharedBody`**: a new entity of the platform (`core`, not an element, on no storey) that holds `body` once, in local coordinates.
- **A reference that uses it** holds two attributes:
  - `bodyOf`: the shared body's id;
  - `xf`: 12 numbers, the affine 3×4 matrix, rows `X Y Z O`, as `Xf` in Lapin.Ifc.
  
  It no longer holds its own `body`. `StoredBodies.Has` is true for both forms.
- **When the import shares a body:**
  1. **A type's map**: every body item of the product is an `IfcMappedItem` of the same `IfcRepresentationMap`.
     - Key: the map's id.
     - Instance: `Placement(product) · Operator(MappingTarget) · Axis2(MappingOrigin)`.
     - Local body: the map's representation at identity.
  2. **A shape shared by two or more products** (`IfcProductDefinitionShape`).
     - Key: the shape's id.
     - Instance: `Placement(product)`.
     - Local body: `Body` at identity.
  3. **A product with openings** cut by booleans: never shared. It is baked in world coordinates, as today.
  4. **A shape used once**: baked, as today. A shared body pays off only from two uses.
  
  A second import of the same file finds its shared bodies by a GlobalId derived from the file and the key (`Step.Guid`), the way elements are found today.
- **Geometry** (`StoredBodies.Geometry`):
  - The shared body's parts are built once per shared body and revision (`SolidFromMesh` once), kept by the session.
  - An instance's `Solid` is the shared one transformed. Under a translation it keeps the shared `Face[]`, so only the vertices are new. Under a rotation, the normals are new too. A mirror flips (`SolidBuilder.Transform`).
  - Every consumer that wants world solids keeps working unchanged: plans and sections (HLR across elements), caps, Export 3D, the IFC export, WallTops.
- **Rendering**:
  - **Shared meshes**: `RenderItem` gains `Instance: { Mesh, Matrix }`, where `Mesh` is the shared body's id and `Matrix` is 12 floats. Its `Parts` are empty.
  - **The diff** gains `Meshes`: the shared bodies' tessellated parts, sent when they are new or changed, and all of them on a reset. It also gains `MeshesRemoved`.
  - **Bounds** come from the shared body's box, its 8 corners transformed.
  - **Seams**: an instance's edges are the shared mesh's. No seams are trimmed between instances (a reference's seams are a nicety, not a drawing).
- **The wire**:
  - `NodeDto.Props` no longer carries `body` (nor a shared body's). The UI never reads it (checked), and it is the biggest part of a reference's props. This helps every reference, shared or not.
  - **A diff over a frame's limit goes out in parts.** The first part keeps `Reset`; the next ones are ordinary diffs (`Reset: false`) with increasing versions, which the UI already applies in order.
    - A snapshot's reply carries the first part, and the rest follow as diff events before the reply's promise resolves on the client. This is checked by a test with a small limit.
  - **The recovery journal** writes an import's entities as they are. The body is no longer repeated per instance, so the journal shrinks with the model.
- **`.lapin`**: nothing new. The shared body is an entity (its `body` a JSON column), and `xf` is a flat number array (`Kind.Numbers`). Saving drops a shared body that no instance uses any more. Deleting an element never removes a body another one uses.

### UI: InstancedMesh
- **Instancing** (`viewport/instancing.ts`, new):
  - For each shared mesh and part, an `InstancedMesh` of its local geometry, with one shared material per part's colour.
  - The edges are drawn by an instanced line material: the segments' local positions, plus the instance matrix as an instanced attribute, with clipping planes and fog.
  - It keeps the maps `nodeId → (batch, index)` and `(batch, instanceId) → nodeId`.
- **Per instance**:
  - colour and highlight through `setColorAt` (selection's emissive look becomes a lighter colour);
  - hidden (looks, storeys, links) as a zero-scale matrix;
  - faded (opacity < 1: scope, halftone links, phases) moves the instance to the part's second, transparent `InstancedMesh`, which casts no shadow.
- **Picking**: `instanceId` is mapped to its `nodeId`. `faceHit` turns the normal by the instance's matrix too.
- **Bounds**: fit, section box and sun use the instances' boxes (the shared box × matrix), leaving out hidden instances.
- **The walker**: instances are expanded into the triangle world within a radius of the walker (default 60 m, rebuilt as it moves on), or entirely below 200 000 triangles.
- **The store**: `render` keeps instance items keyed by `nodeId`, as today. `meshes` is a new map of shared meshes, keyed by id.

### Exports (later stage, same branch if time allows)
- IFC: a shared body is written as an `IfcRepresentationMap`, and each instance as an `IfcMappedItem` (written today as one `IfcFacetedBrep` per element).
- glTF/GLB: each instance as a node on one mesh. The export as the view shows it, cut by planes, bakes the instances it cuts.

## Stages and their tests

1. **The engine's shared bodies.**
   - The importer's two keys (type map, shared shape), `LapinSharedBody`, and `StoredBodies` for instances.
   - Geometry and bounds; render items with `Instance` and the diff's `Meshes`; props without `body`.
   - **Tests:**
     - 8 cubes sharing a shape give 1 shared body and 8 instances, each in its own place (bounds), and 1 mesh in the diff.
     - The plan draws 8 squares.
     - A rotated placement and a mirrored map are handled.
     - A product with an opening is baked.
     - A product whose items are a type's map shares with its siblings.
     - A second import does not double anything.
     - Undo removes the shared body.
     - Saving and opening keep the sharing.
     - Deleting one instance keeps the body.
     - The IFC export and a re-import give the same count of elements.
2. **The wire in parts.**
   - A diff split by size: a snapshot over the limit arrives whole.
   - **Tests:** a small limit (an internal setting), the parts' versions in order, the client's applyDiff over parts (vitest), and the frame's decoder.
3. **The UI's instancing.**
   - **Tests** (vitest): the batches from items and meshes; `instanceId ↔ nodeId`; looks to colour, hidden and faded; bounds from instances; the walker's radius.
   - **In the app:** the 100k file opened in dev (screenshot), with pick, select, hide and fade.
4. **The benchmark again**, at 10k, 100k and 1M, in this file, plus the browser's frame size. The benchmark test stays, optional (`LAPIN_IFC_BENCH`).
5. **Exports** (IFC map and glTF nodes), if stages 1–4 are in.

Merged into `main` when the engine's tests (xUnit), the UI's tests (vitest) and typecheck pass, and the 100k file works in the app.

## Measured after (29.10.2026, M1 Max, Release; `LAPIN_IFC_BENCH`)

| | 10k | 100k | 1M (before) |
|---|---|---|---|
| import | 0.76 s | 4.8 s | **61 s** (113 s) |
| managed memory after import | 0.2 GB | 1.1 GB | **9.7 GB** (21 GB) |
| the import's diff | 9 MB | 91 MB | 913 MB, sent in parts of 20,000 (failed: over 2 GB) |
| snapshot | 0.2 s | 1.0 s | **12 s** (49 s) |
| plan drawing | 0.7 s | 2.8 s | 62 s (70 s) |
| save / open `.lapin` | 0.17 / 0.34 s | 1.2 / 2.0 s | **9 / 23 s** (18 / 88 s) |

In the app (dev, engine in Debug, Chrome; `pnpm dev`, a Playwright script):

| | 10k | 100k | 1M |
|---|---|---|---|
| import, until every element is in the page | 1 s | 7.6 s | 130 s |
| the 3D view shown and fitted | – | 3.5 s | 7.8 s |
| a frame while turning, median / p95 | 17 / 17 ms | 17 / 17 ms | 17 / 150 ms |
| a pick | 0.8 s | 0.9 s | 1.8 s |
| the page's memory: JS heap after GC / renderer RSS | – | 123 MB / 476 MB | 1.07 GB / 1.64 GB |

- **Small arrays copied out of frames** (an instance's matrix; one shared object for every empty list). A typed array view kept its whole 20 MB frame alive. At 100k this took the renderer from 566 to 476 MB, and at 1M the JS heap from 4.2 GB to 1.07 GB.

## Still open
- **glTF/GLB, USD and COLLADA with real instancing**: built when asked (Export 3D → Repeated shapes, `instances`; `MeshInstancing`, decision 4084): elements of the same shape, moved and not turned, share one mesh, each a node. Left: turned copies (a node rotation from the instance's own transform rather than by comparing points), `EXT_mesh_gpu_instancing`.
- **The plan at 1M** (62 s): every instance's solid goes through the hidden-line drawing. The fix is to draw a shared body's plan once and place it.
- **Picking at 1M** (1.8 s): the InstancedMesh raycast tries every instance. The fix is a BVH over the instances' boxes.
- **Hitches while turning at 1M** (p95 150 ms), likely the garbage collector. Restyling only what changed is in; checking the rest is open.
- **The walker** takes instances within 60 m of where the walk starts, not of where it is now.
- **One opacity per batch** for the faded instances: the first faded instance's. Mixed fades in one mesh (a phase's and a link's halftone) show the same.
- **Files written in world coordinates** (no shared representation) are not shared yet. BubbleBIM's hash of the centred mesh would catch translated copies.
- Tiles, streaming by distance, an LRU budget and a persistent cache (BubbleBIM's `TileStreamingManager`) are for files beyond a few million elements.

## A real model: the 1.2 GB Revit export (29.10.2026)

`02767_0_IDP_EJE_ARQ+EST+MEP.ifc`, 20.9 million entities (5.3 million faces), 2,857 products; one of them, a dryer
exported as a mesh, 6.8 million triangles (78 % of the model's geometry). At first the file could not be read at all:
a .NET string holds at most a gigabyte. What each step gave (M1 Max, Release, server GC; the same 549 elements
recognised and 2,255 references throughout):

| step | import | after import | open `.lapin` |
|---|---|---|---|
| the parser on bytes, in parallel; elements built on every core | 233 s | 21 GB | 140 s |
| the edges' hash (a long's own hash is a ^ b), holes to their innermost outer, triangle faces straight, a stored body's parts cached, no coplanar merge above 100,000 triangles | 251 s | 21 GB | 140 s |
| references prepared on every core; no seams for a reference's body nor a part over 20,000 faces | 111 s | 18.5 GB | 6.8 s |
| what the recognisers get prepared on every core; a B-rep over 4,000 faces is no prism | 72 s | 16 GB | 2.9 s |
| a product's shape evaluated once (bounds, extents, footprint and body asked it four times) | 45 s | 15.7 GB | 3.1 s |
| the file kept as bytes with an index, entities parsed when asked for; a shell over 20,000 faces built in parts on every core | 30 s | 7.2 GB | 3.1 s |
| a body over 100,000 triangles a mesh part: drawn with shared vertices, smooth normals and its crease edges, its solid made only for a consumer that asks (`GeometryPart.Mesh`, `MeshShading`) | **19 s** | 7.6 GB | 3.9 s |

The diff frame of this model went from 856 MB to 349 MB with the mesh parts.

In the app (`LAPIN_ENGINE_CONFIG=Release pnpm dev`, Chrome): from the import call until every element is in the page, 30 s
(62 s with the Debug engine `pnpm dev` builds by default); 1,151 of its 2,846 elements are instances of 84 shared meshes;
the 3D view fitted in 3.5 s, 60 fps turning, a pick 0.8 s, the page 1.1 GB. The ~11 s past the engine's import were the
349 MB frame encoded, sent, decoded and applied. Of it, the dryer's crease edges were 109 MB (4.7 million segments at 30°,
a black blob): with the edge budget (`MeshShading.EdgeBudget`, 500,000 segments; a sharper fold, else none) the frame's
edges are 12 MB and the model reaches the page in 23 s. What is left of the frame is the dryer's own mesh: 85 MB of
positions and normals, 82 MB of indices, which only decimation would cut.

### Still open for such a file
- **A mesh part's solid, once a consumer asked for it, stays** in the stored bodies' cache (6.8 million `Face` objects for the dryer,
  ~0.7 GB): the plan, a section or an export brings it back. Making it for the consumer alone and letting it go is the next step.
- ~~The recovery journal copies an import's every entity~~ Done: an import from a file on this computer is journalled as one line
  (the file, its SHA-256, the mode, the seed of its new ids) and done again on recovery, refused when the file changed since.
- **Decimation for display** (a 10 % mesh for the 3D view, the full one kept), and tiles streamed by distance, for bigger files still.


## Merged drawing and the engine's memory (forum topic 391, decision 1206, 06.12.2026)

A 28-storey residential tower (3.00 m storeys) turned at 2.5 fps in the 3D view's Edges style on a laptop with an RTX 4060:
57,989 draw calls a frame for 1.44 M triangles and 1.11 M lines, none instanced (about 25 triangles a call), 284 ms of the
frame's 398 ms spent on the CPU submitting them. The engine (`lapin-host`) reached a 9.8 GB working set after 12 minutes for
a 2.8 MB project. Shared bodies (above) did not help: a native model's windows and doors are each built in place, not instances.

### The model that reproduces it

`node scripts/perf-3d-view.mjs --storeys 28 --save tower.lapin --gpu` builds it through the engine's commands: one storey of
twelve flats (42 × 18 m: facades, corridor and party walls, partitions, 38 windows, 24 doors, 25 rooms, a slab, a stair,
12 tables), then `storey.createMany` and `element.copyToStoreys` to 28 storeys: 6,783 nodes, 3,892 render items (1,064 walls,
1,064 windows, 672 doors, 700 rooms, 336 tables, 28 slabs and stairs). The script opens the 3D view in Edges, fits the model,
turns it frame by frame counting every WebGL draw (wrapped where it is made) and the main thread's time in the frame's
callbacks, and samples the engine's resident memory for `--minutes`. `localStorage lapin.merge3d = '0'` (`LAPIN_MERGE=0` for
the script) draws as before.

### Measured (M1 Max, Chrome on Metal, engine Debug, canvas 998 × 811, the machine loaded by other builds)

| | before | after |
|---|---|---|
| draw calls a frame | 43,289 | **455–470** |
| triangles drawn | 874 k | 882–930 k (heavy parts merged at their finest level) |
| main thread per frame (median) | 173 ms | **11.5 ms** |
| frames per second while turning | 10.8 | **60** (the display's rate) |
| engine heap after opening the tower (gcdump) | 817 MB, of which 2 × 128 MB + 16 MB pooled byte arrays | **433 MB**, none |
| engine resident memory 30 s after opening | 1.70 GB | **1.26 GB** (after the idle trim) |
| engine while the view turns for 12 minutes | flat (41 KB/s allocated, no collection) | flat |
| engine resident memory over 12 minutes of turning | – | 1.26 GB from 30 s to 12 min |
| the page's JS heap with the tower open | 770–850 MB | 615–660 MB |
| Shaded style (no edges), before | 24,249 draws, 124 ms, 15 fps | – |

### What was done

1. **Merged drawing** (`ui/src/viewport/merged3d.ts`, `MergedLayer`). Every element keeps its own group in the scene, as `meshOf`
   built it: picking, snaps, region selection, the tools that carry elements, the path tracer's scene and fit all see it as before.
   Only the frame changes: elements whose drawn objects are plain (one material each, no hook of their own, not lit) are copied in
   world coordinates into one merged mesh per material and chunk (a 6 m band of height × 48 m cells in plan) and one merged line
   set per edge material and chunk. `scene.onBeforeRender` hides the merged elements and shows the merged meshes; `onAfterRender`
   puts the scene back, so every pass of a frame (the shadows, the diagram's occlusion) draws the merged meshes and nothing else
   sees them. The merged meshes are never picked (`raycast` is a no-op); the merged elements' own buffers are let go on the GPU
   (sent again if one draws alone).
   - **Keeping up.** Each merged element's state (what is visible in it, its materials, their colour, glow, opacity and texture,
     its place) is recorded when merged. After any change but the camera's (`invalidate`), and once a second while turning, the
     next frame compares: an element that changed leaves at once (its index ranges made degenerate, a small upload) and draws as
     itself; if it comes back as it was (a highlight gone) it returns the same way. One that stays changed for 0.8 s and can be
     merged merges its chunk again; an element added, rebuilt or deleted merges its chunk again 150 ms after the last change, a
     chunk at a time in slices of 24 ms between frames. Hover, selection (`highlight` marks what it lights), looks, X-ray, hiding,
     isolating, the section box (the renderer's clipping planes apply to the merged meshes), the storeys' cut, the visual styles
     and an element carried by Move all go through this.
   - **Levels of detail.** An element with coarser copies (lod.ts) merges its finest level when it has at most 60,000 triangles;
     the level the camera shows is not part of its state. Heavier ones (imported plants, machines) draw alone with their copies.
   - **Where.** The Drawing and Diagram displays; not Medium and Realistic (their probes, room light and glass passes work on the
     elements' own materials) and not while the path tracer draws.
   - **Instancing** of identical windows and doors was not needed: merged, the tower's 1,064 windows are a few draws per chunk.
     It would save memory, not draws, and stays for later.
2. **The engine's pooled buffers** (`BinaryFrame.Encode`, `EngineHub.SocketClient`). A diff's header was serialised with
   `JsonSerializer.SerializeToUtf8Bytes`, and the whole frame was handed to the WebSocket at once; both rent their buffer from
   `ArrayPool<byte>.Shared`, which keeps what it lends per thread and per core. The tower's frames left 128 MB arrays behind on
   every thread that encoded or sent one: two of them and a 16 MB one on this 10-core Mac; on a 24-thread laptop, with the edits
   of a working session landing on different threads, gigabytes. The header is now written into a buffer of its own
   (`ArrayBufferWriter`, garbage once copied), and a frame is sent in pieces of 1 MB (one WebSocket message; the interface reads
   it whole as before).
3. **The collector's slack given back at rest** (`Lapin.Host/IdleTrim.cs`). The desktop engine runs the server collector, which
   returns little of what an import, an open or a big edit took. After 20 s without a call, when the work since the last trim
   allocated at least 256 MB and the collector holds at least 256 MB beyond its heap, one full compacting aggressive collection
   gives it back (a pause of a few hundred milliseconds, once per rest). `LAPIN_IDLE_TRIM=0` turns it off, `=log` reports it.

### Left

- Medium and Realistic still draw element by element (their per-material passes would need the merged copies kept in step).
- An edit on the tower took 3–6 s per command in the Debug engine on the loaded machine (`perf-long-session.mjs --project`): a
  separate question for the editing-speed work (`docs/experiment-editing-speed.md`).
- The page holds the merged copies besides the elements' own arrays (its heap did not grow: 615–660 MB against 770–850 MB
  before, garbage included); freeing the merged positions after their upload would save more, at the cost of a context loss.
- Frustum culling is per chunk (three's, by each merged mesh's sphere); occlusion culling and distance levels for far storeys
  were not needed at this size.

## Distance levels and the merge's cost (forum topic 391, decision 1207, 06.12.2026)

After decision 1206 the tower turned at 60 fps, but each frame still sent 755 k line segments: the frames, sashes and leaves
of 1,064 windows and 672 doors, which seen whole are a grey blur. Three things were looked at, in the order a research note
ranked them (That Open Fragments' virtual tiles and the BubbleBIM Standalone tile pipeline were read for the rules; nothing
copied).

1. **Size classes** (`mergedLod.ts`, `merged3d.ts`). A batch's key now also holds its elements' size class, by each
   element's largest dimension: small under 2.5 m (windows, doors, furniture), medium under 10 m (a flat's walls, stairs),
   large (facades, slabs). Each batch knows its biggest element and its sphere, so the pixels that element covers at the
   batch's nearest point are one multiplication (`pixelsPerMetre`, lod.ts). The tower goes from ~460 to 545 batches.
2. **Edges at a distance, tiny faces.** A batch's lines are left out under 24 px (small), 12 px (medium) or 2 px (large); its
   faces under 4 px (small) or 2 px, That Open's rule for specks. Back only above the limit × 1.25 (no flicker). Looked at again
   only when the camera moved 16 m or a tenth of its distance to the target, turned 8°, zoomed 5 % or the view changed size,
   or when the batches or the options changed; a pass is ~550 spheres, well under a millisecond, so it is not sliced over
   frames. Never left out: a selected or hovered element (lit, so drawn as itself, every edge); faces while elements are
   isolated or the renderer has clipping planes (section box, cut). The project's display quality scales the limits (Fast
   × 1.5, Balanced × 1, Precise: nothing left out); `localStorage lapin.lod3d = '0'` turns it off on one computer.
   **Picking is unchanged**: it goes to the elements themselves, never to the merged meshes, so an element left out because
   it is a few pixels can still be clicked where it is (harmless: it is that small). Drawings, sheets and exports never see it.
3. **The merge off the page's thread.** `mergeArrays.ts` merges a batch's parts with plain typed arrays (positions moved,
   normals turned by the inverse transpose, indices offset, box and sphere computed, **16-bit indices** when a batch has at most
   65,536 corners), the same code for the page and for `merged3d.worker.ts`; `MergeRunner` sends a chunk's parts and gets the
   arrays back transferred, falling back to the page when a worker cannot be made or fails; an answer for a chunk changed
   while it was away is let go. Measured, the worker does not pay: the merge's arithmetic is 45–95 ms of the tower's load,
   while gathering each element's state and drawn objects and making three's batches (which only the page can do) is the
   rest, and copying the parts out of the engine's shared buffers and cloning them to the worker cost more than the
   arithmetic saved. So the page merges by default (with the typed-array code, 2.8 × faster than before), in 24 ms slices
   between frames; `localStorage lapin.merge3dWorker = '1'` (`LAPIN_MERGE_WORKER=1` for the script) uses the worker.

### Measured (the same tower and machine as above: M1 Max, Chrome on Metal, canvas 998 × 811, fitted whole, Edges)

`node scripts/perf-3d-view.mjs --project tower.lapin --gpu` now also counts the line segments drawn and prints the merge's
time on the page's thread and in the worker since the view opened; `LAPIN_LOD=0` turns the distance levels off.

| | 1206 (main) | 1207 |
|---|---|---|
| line segments drawn a frame | 755 k | **223 k** (−70 %; 16 small and medium line batches left out) |
| triangles drawn | 922 k | 922 k (no face is a speck at this distance) |
| draw calls | 457 | 545 (size classes), 561 with the levels off |
| main thread per frame (median) | 12.4 ms | 12.0 ms (the levels' pass included) |
| the merge on the page's thread, whole tower | 937 ms | **331–341 ms** on the page; 451–1,007 ms with the worker (its own part 43–98 ms) |

### Left

- On a weaker graphics card (Alex's RTX 4060 laptop, at 2.5 fps before 1206) the line segments matter more than on the M1:
  his numbers after both decisions are the check.
- Thinning edges inside a batch (keeping a window's outline, dropping its sash) would need the engine to mark which edges
  are an element's outline; the size classes were enough here.
- Freeing the merged arrays after their upload, and occlusion culling, are still not needed at this size.

## Quality guard (decision 1208, 06.12.2026)

The speed work on the 3D view must not change what it shows. `node scripts/render-guard.mjs` checks it picture by picture.

- **What it draws.** A small residential block built through the engine's commands (three flats a storey, three storeys:
  walls, windows with glass, doors, partitions, rooms, a slab, a stair, tables; `--storeys n`, or `--project f.lapin`), at
  fixed camera poses (whole, a corner near, far away where the distance levels act), the project's sun fixed (21 June,
  14:00). 37 cases: every display (Drawing, Diagram, Medium, Realistic) × shaded and edges at each pose, and in each display
  a selection with a hover, the section box, isolation; X-ray in Drawing and Medium, wireframe in Drawing (`--list`,
  `--only regex`). There is no separate hidden-line style in 3D: Edges is it.
- **How.** Each case is drawn three times in one page, one right after the other: **base** (every element drawn as itself,
  `lapin.merge3d` and `lapin.lod3d` off, as before decision 1206), **merged** (merge on, levels off) and **current** (the
  defaults). The page's switches are set from the script (`setMergeWanted`, `setLodWanted`), and each picture waits until the
  merge has nothing left to do (`MergedLayer.busy`) and the probes and the rooms' light are baked, two frames in a row. The
  pictures are the view's own drawing (`api.snapshot`, no interface over it), SwiftShader by default (the same pixels on every
  machine; `--gpu` for Metal), saved with a difference picture per pair in `build/render-guard/`, with `report.json`.
- **Measures, per pair.** Mean absolute error (0–255), the share of pixels whose largest channel differs by more than 24,
  and the largest mean difference of a 16 × 16 px block (a local change a mean hides).
- **Tolerances** (`TOLERANCE` in the script; it exits 1 beyond them). Merged against base: at most 0.25 % of pixels changed
  and no block over 16 (the rasteriser's noise: world coordinates computed once, an edge pixel or a coplanar face rounding the
  other way). Far away 0.5 % and 48: coplanar faces already fight in the unmerged picture at that distance (the depth
  buffer's precision; the faint orange streaks on the far block's faces are in base too), and which wins a pixel follows the
  order of the draws. Current against merged: when the levels leave nothing out, the merge's tolerance (in practice 0); when
  they do, at most 6 % changed, the share reported.
- **Unit tests** for the pure parts: `merged3dGuard.test.ts` (see-through parts, the merge never pushed back, the switches,
  a batch's material), `merged3dLit.test.ts` (captures, `busy`); the lit-element and Precise rules were already in
  `merged3dLod.test.ts` and `mergedLod.test.ts` (a selected or hovered element is lit, so drawn as itself whatever the levels).

### What it found on main (before the fixes), and what was fixed

| Finding | Seen as | Fixed |
|---|---|---|
| X-ray merged: see-through faces of different colours sorted per batch, not per element | `drawing-xray-whole` 0.37 % changed, block 18.6: walls behind lost their tint | see-through parts (blended materials: X-ray, glass, faded phases) draw as themselves, sorted one by one; the element's opaque parts stay merged; `lapin.merge3dTransparent = '1'` merges them anyway |
| A batch's material copied its userData through JSON: textures there (the diagram's own map) became plain objects, which leaving the Diagram display put back as the batch's map | `Cannot read properties of undefined (reading 'elements')` in `refreshTransformUniform`, the X-ray case after the Diagram ones left without a picture | userData shared by reference; material keys take textures by identity (no texture drawn into a data URL either) |
| A view drawn again on every frame pushed the merge back for ever: each compare rescheduled the next slice | `drawing-shaded-whole` not settled after 90 s, every element drawn alone | a slice already due is kept; only the elements' own changes debounce it |

The first fix has a cost in the default view: on the tower in Drawing, Edges (the machine and conditions of the 1207 table above) the
draw calls went from 545 to 2,643 a frame and the main thread from 12.0 to 35.6 ms (60 → 40 fps), the 1,064 windows' glass
now drawing one by one. Merged glass alone was within tolerance there (one see-through material, so the order does not
matter), but the merge cannot tell in general when the order matters; `lapin.merge3dTransparent = '1'` gives the speed back
on a computer where that is preferred (an open question below).

After the fixes, on main's displays (Drawing, Diagram): all within tolerance; merged against base at most 0.015 % of pixels
changed near and whole (block ≤ 3.5), 0.18 % far away (block 28.3, the fighting faces); the levels far away change 0.03–0.08 %
(the windows' and doors' edges left out, as decision 1207 meant).

## The merged drawing in Medium and Realistic (decision 1209, 06.12.2026)

Medium and Realistic drew element by element. They now merge as Drawing and Diagram do (`Viewport3D` turns the merge on in
every display but while the path tracer draws). What had to be kept in step:

- **Light captures.** A reflection probe's faces and the bounced light's cubes hide every line and the rooms, openings,
  annotations and grids by hand (`prepareCapture`). The merged layer is held meanwhile (`MergedLayer.hold`): its line batches
  and the batches of the elements a capture skips are left out (those elements merge into batches of their own, `#k#` in the
  key, `captureSkip`), and no state is compared, so the model does not leave its batches for each capture. The bounced
  light's capture puts out glowing materials: the batches' copies too.
- **The probes' shader hook** was a new closure for each glossy material, so no two glossy materials merged (the block's 216
  elements made 270 batches). One shared hook: 65 batches. A copy of a patched material is adopted, so turning the probes off
  gives it its plain shader back.
- **Shadows** (cast and received, by batch key), **clipping** (the renderer's planes), **selection and hover** (lit, drawn as
  themselves), **isolation and hiding** (out of the batches), **picking** (the elements, never the batches), **surface maps,
  glass, flat textures** (switched on the batches' copies by the same traversals, `userData` shared), **the occlusion pass**
  (hides merged lines and see-through batches by its own traversal, which reaches into the merged group) all work unchanged.
- **Left unmerged:** see-through parts (glass in Medium, X-ray, faded phases), as above; Realistic's glass lets light through
  (transmission, not blended) and merges. Elements with their own hook, fat lines, instanced or heavy level-of-detail objects
  draw alone as before. The path tracer still builds its scene from the elements, merge off while it draws.
- `localStorage lapin.merge3d = '0'` still turns it all off.

### Guard results (SwiftShader, canvas 960 × 600)

| Display | Cases | Merged vs base: largest changed share / block | Levels far away |
|---|---|---|---|
| Drawing | 12 | 0.03 % / 5.1 (near, whole); 0.18 % / 28.3 (far) | 0.08 % changed |
| Diagram | 8 | 0.002 % / 1.6; 0.025 % / 7.8 (far) | 0.03 % |
| Medium | 9 | 0.013 % / 5.1; 0.16 % / 45 (far) | 0.07 % |
| Realistic | 8 | 0.011 % / 4.4; 0.095 % / 34.3 (far) | 0.07 % |

Before 1209 the Medium and Realistic rows compared nothing (no merge: 0 everywhere).

### Measured on the tower

`node scripts/perf-3d-view.mjs --project tower.lapin --gpu --display medium|realistic --style shaded` (the 28-storey tower
above, M1 Max, Chrome on Metal, engine Debug, canvas 998 × 811, fitted whole, one run each on a machine loaded by other
builds; before: `LAPIN_MERGE=0`, which is what main drew in these displays).

| | Medium before | Medium after | Realistic before | Realistic after |
|---|---|---|---|---|
| draw calls a frame (every pass) | 46,388 | **3,054** | 185,441 | **1,413** |
| triangles a frame | 1.70 M | 1.79 M | 6.94 M | 2.66 M |
| main thread per frame (median) | 222 ms | **67 ms** | 944 ms | **39 ms** |
| frames per second while turning | 8.5 | **24** | 2.1 | **39** |
| batches / elements merged / drawn alone | – | 453 / 3,192 / 700 | – | 468 / 3,192 / 700 |
| the merge on the page's thread, whole tower | – | 390 ms | – | 414 ms |
| page heap after turning (after a collection) | 718 MB | 701 MB | 741 MB | 671 MB |
| engine resident | 1.63 GB | 1.60 GB | 1.48 GB | 1.38 GB |

What still draws alone in Medium is mostly the 1,064 windows' glass (see-through, sorted one by one) in each of the frame's
passes, and the 700 rooms; in Realistic the glass lets light through and merges. The unmerged Realistic frame drew 2.6 times
the triangles of the merged one: more passes ran in it (shadow and capture drawings are redrawn while something changed, and
it never finished a frame quickly enough to settle); not looked into further.

### What the guard cannot catch

- Only what one frame shows at its poses: a flicker between frames, a transient wrong frame while a chunk merges again, or
  an artefact at another angle; and only the cases listed (no textured or glossy project material in the generated block, so
  no reflection probe is baked: the capture path is covered by the unit tests, not by pictures; no lamps at night, no
  phases, no point clouds or vegetation).
- SwiftShader, not the user's graphics chip: a driver's precision or anti-aliasing differences (`--gpu` runs it on Metal).
- The path tracer (merge off while it draws, unchanged).
- Speed: it measures pictures, not frames; `perf-3d-view.mjs` measures those.

### Open questions, with recommended answers

- ~~**Glass sorted one by one costs the default Drawing view (545 → 2,643 draws on the tower).**~~ Closed by decision 1210
  (below): see-through parts merge in the order three draws them one by one, where that order can be kept exactly.
- **A glossy material in the guard's block**, so the reflection probes' captures are covered by pictures too. Recommended:
  yes, with a material set through the engine's commands, once a command for a material's roughness is in the catalogue.
- **Running the guard in CI.** Recommended: not yet (about 15 minutes in SwiftShader); before a release, with the user-guide run.

## See-through parts merged in drawing order (decision 1210, 06.12.2026)

Decision 1208 drew every see-through part (glass, X-ray, faded phases) as itself, because a batch of them merged per chunk is
sorted as one object and blending is not commutative. On the tower that put the 1,064 windows' glass back into the Drawing
view one by one: 545 → 2,643 draws a frame (each two-sided see-through object is two draws: three draws its back faces, then
its front faces). They merge again now, without changing the picture.

### Why it can be exact

three draws blended objects after the opaque ones, sorted by `reversePainterSortStable`: render group, render order, then the
depth of each object's bounding sphere's centre after the camera's projection (farthest first), then the object's id; a
two-sided object is drawn in two passes, back faces then front faces. Within a draw, the graphics chip blends triangles in
index order. So one draw whose index lists, for each object in three's order, its back-facing triangles then its front-facing
ones, in their own order, produces the same fragments in the same order as the objects one by one, whatever their colours.

`ui/src/viewport/mergedThrough.ts` does that:

- **One batch per see-through material and render order over the whole view** (`ThroughBatch`, not per chunk: objects of
  different chunks overlap on screen), built on the page once no chunk is left to merge (22 ms for the tower's glass).
- **Its index written for each camera** in the batch's `onBeforeRender` (the view, a capture's faces): members sorted by
  three's own steps (the same double-precision operations on the same sphere centre and matrices, so the same ties broken
  by the same ids), each member's back-facing triangles then its front-facing ones (facing from the eye or, for an
  orthographic camera, its direction, by each triangle's winding); written again only when the camera or the merged members
  changed; the members whose element left the merged drawing (lit, changed, hidden) made empty.
- **One two-sided pass** (`forceSinglePass` on the batch's copy). The shading of back faces is the same (three's back pass
  turns the normal in the vertex stage, a two-sided pass in the fragment stage); the shadow lookup's normal offset is read
  in the vertex stage, so the copy's shader turns it for corners whose face looks away (exact for flat faces, which is how
  panes are made).
- **Drawn only when it is alone among the blended things of its render order** (`MergedLayer.throughFrame`, every frame):
  anything else blended at the same render order in render group 0 (another see-through material, an element drawn as
  itself with a see-through part, a lit or selected window, an overlay such as a face lit up or a reference plane) would be
  sorted among the members one by one, which a single draw cannot do; then the batch is off (by its draw range, so the
  occlusion pass, which hides see-through meshes itself, keeps doing so) and its members draw one by one as in 1208. The
  look over the scene skips the elements whose parts are all in batches: 0.3 ms a frame on the tower. Things of another
  render order are sorted entirely before or after the batch, so they do not matter.
- **A render order holding two see-through materials is not merged** (no batch built): glass and a tinted glass, X-ray's
  colours, faded phases next to glass draw one by one, as in 1208, since each would have to be sorted among the others.
- Also left one by one: see-through lines, a mirrored see-through mesh (three turns its front faces), a mesh under a group
  with a render order of its own.

`localStorage lapin.merge3dTransparent`: unset, the above; `'0'`: every see-through part one by one (1208); `'1'`: merged per
chunk whatever the order (fastest, the picture may change where see-through faces of different colours overlap).
`scripts/perf-3d-view.mjs` and `scripts/render-guard.mjs` take it as `LAPIN_MERGE_TRANSPARENT=0|1`.

### What the guard found on the way

The first version set the batch's visibility each frame, which showed it again inside the occlusion pass's own drawing (the
pass hides see-through meshes before drawing its depth and normals): glass darkened what is behind it, 0.13 % of pixels in
Medium. Switched off by its draw range instead, the difference is gone.

### Guard

Five glass cases were added (the windows isolated, their panes seen through one another: Drawing shaded whole and near,
Drawing edges low along a facade, Medium shaded whole and along; 42 cases in all). They hold the glass batch drawn (`glass
1/1` in the table). In the generated block the order barely shows in a picture (one glass material, much the same shading on
every pane: even merged per chunk, `LAPIN_MERGE_TRANSPARENT=1`, these cases differ by 0 %), so the order itself is held by
unit tests (`merged3dThrough.test.ts`: the batch's triangles, as world corners, are the sequence three draws one object at a
time, from four sides and in an orthographic view). X-ray's colours, where the order does show (decision 1208), stay one by
one.

SwiftShader, canvas 960 × 600, all 42 cases within tolerance. `glass` is the through batches drawn / built in the merged
picture:

| Cases | glass | Merged vs base: largest changed share / block |
|---|---|---|
| Drawing, Diagram, Medium: shaded, edges, near, whole, isolated | 1/1 | 0.015 % / 5.1 (near, whole); 0.18 % / 45 (far, the fighting faces as before) |
| Drawing edges with a window selected and hovered; Drawing with the section box | 0/1 (the lit window's glass, the box's faces are blended at the same order: one by one) | 0.015 % / 3.5 |
| Realistic (glass lets light through: not blended, merged with the opaque parts) | 0/0 | 0.011 % / 4.4; 0.094 % / 34.3 (far) |
| X-ray, wireframe (many see-through colours at one order: not merged) | 0/0 | 0.029 % / 4; 0.036 % / 14.9 (far) |
| The five glass cases | 1/1 | 0 % / 0.2 |

### The ground that takes the shadows

In Diagram and Medium the ground where the model has no terrain is a 4 km plane with three's `ShadowMaterial`: blended, at
render order 0, centred at the origin, writing depth. three sorted it among the panes by its centre, so it came before some
and after others: where it came after a pane in front of it, the shadow darkened the glass; where a pane behind it came after
it, its depth hid the pane. And as a blended thing at the glass's render order it kept the glass batch off in every frame
(Medium on the tower: no gain at first). It is now drawn first of the blended things (render order −1) and writes no depth;
the Realistic meadow (opaque) is unchanged. This is a change of the picture, deliberately, where a ground shadow lies behind
or in front of glass: between the guard's base pictures before and after it, at most 0.13 % of pixels (block 11) in Diagram and
Medium, the same order as the run-to-run noise of the base pictures where no ground is shown (Drawing: up to 0.04 %, block
13.8).

### Measured on the tower

`node scripts/perf-3d-view.mjs --project tower.lapin --gpu` (the 28-storey tower, M1 Max, Chrome on Metal, engine Debug,
canvas 998 × 811, fitted whole, Drawing, Edges; one run each on the same opened project):

| | 1208 (one by one, `LAPIN_MERGE_TRANSPARENT=0`) | 1210 | per chunk (`=1`, for comparison) |
|---|---|---|---|
| Drawing, Edges: draw calls a frame | 2,643 | **516** | 556 |
| main thread per frame (median) | 35.8 ms | **13.0 ms** | 11.1 ms |
| frames per second while turning | 40 | **60** (the display's rate) | 60 |
| triangles a frame | 922 k | 896 k (a pane's triangles drawn once, not in two passes) | 923 k |
| Medium, shaded: draw calls a frame | 3,054 | **927** | – |
| main thread per frame (median) | 65 ms | **38 ms** | – |
| frames per second while turning | 25 | **40** | – |
| the through batch: built / checked a frame | – | 23 ms once / 0.1–0.3 ms | – |

The tower's 1,064 panes are one batch (one material, render order 0). The order is written again on each frame the camera
moves (a sort of 1,064 centres and the panes' triangles copied), inside the main thread's 13 ms.

### What stays one by one

- A frame with another blended thing at the glass's render order: a selected or hovered window (lit, drawn as itself), the
  section box's faces, a face lit up, reference planes, openings shown, underlays, point clouds' splats; while it lasts the
  panes draw one by one (exact, as in 1208).
- X-ray and faded phases (many colours at one render order: not merged), and glass next to a second see-through material at
  the same render order (a tinted glass): one by one.
- See-through lines, mirrored see-through meshes, see-through meshes in a group with a render order of its own.
- `lapin.merge3dTransparent = '1'` merges all of these per chunk anyway; `'0'` draws every see-through part one by one.


## Hidden instances cost nothing (GitHub issue #202, decision 2160, 09.12.2026)

An IFC structure model with rebar turned at 11 fps although its rebar was hidden (its category off in Visibility / Graphics),
and hiding the linked file it came from did not help. Both hide elements through their looks (`hidden`), and the elements
that are shared meshes (1,079 bars in 153 shapes in that file, of 37 parts each on average) were still drawn: a hidden
instance was written as a zero matrix, but every part of its batch stayed three draw calls (the solid, the see-through
copy and the edges) every frame, each of zero-sized triangles, and raycast on every pick.

- `instancing.ts`: `usedVariants` reads, from the states the last restyle wrote, which of a batch's drawn objects any
  instance is in (per part and coarser copy: solid, see-through, edges). `Batch.show` draws only those; a batch whose
  instances are all hidden draws nothing, and the see-through copy is drawn only while an instance is faded (before,
  always). Picking takes only the objects drawn. The path tracer still takes each shown part (`PartBatch.shown`, the style
  and layers mode alone).
- The instance layer's objects never move (each instance carries its matrix): `matrixAutoUpdate` off, so three no longer
  composes and multiplies their matrices every frame. `hasCopies`, asked every frame, is kept until the next sync that
  changes something; the ground grid is looked up among the scene's own children, not the whole tree, every frame.

Measured with `node scripts/perf-3d-view.mjs --project structure.lapin --gpu` (the reporter's file, M1 Max, Chrome on
Metal, Edges, canvas 998 × 811, 60 frames turned):

| | before | after |
|---|---|---|
| draw calls a frame | 23,425 (23,112 instanced) | **424** (114 instanced) |
| main thread per frame (median) | 167–169 ms | **9.6 ms** |
| frames per second while turning | 10.9–11.3 | **60** (the display's rate) |
| triangles / line segments drawn | 25.7 k / 19.2 k | 28.7 k / 18.1 k (the same picture; the counts move with the camera) |

### Left

- Elements drawn on their own and hidden (168 bars here, 18,102 meshes and lines) are not drawn, but three still walks
  them to update their matrices every frame: `updateMatrixWorld` and `multiplyMatrices` are most of the 9.6 ms left.
  Taking hidden elements out of the scene (and back when shown) would end it, but every tool that reads an element's
  object would have to allow for it: a separate step.
- The engine is not the cause: once the file is open nothing is sent while the view turns. Opening it took 18 s in the
  Debug engine, which then held 1.7–1.9 GB.

## The user's own tower: furniture, glass, matrices (forum topic 391, decisions 2270–2274, 09.12.2026)

Alex's own project (28 storeys, 16,353 render items: 6,444 wall pieces, 2,554 pieces of furniture drawn from CAD, 1,513
doors, 919 windows, 1,558 rooms; a 2.8 MB file) was still slow on 0.1.2897 after decisions 1206–1229: the generated tower of
`perf-3d-view.mjs` had no curved furniture, no glass in other tints and no grid. Measured with
`perf-3d-view.mjs --project 28F.lapin --gpu` (M1 Max, Metal, 998 × 811 canvas, Release engine; frame = the main thread's
time in the frame's callbacks, median of 40 turning frames):

| Display, style | draws before → after | triangles before → after | frame CPU ms before → after | fps before → after |
|---|---|---|---|---|
| Drawing, Edges | 25,990 → 1,044 | 1.49 M → 1.90 M | 155.7 → 15.9 | 11.9 → 60 |
| Drawing, Shaded | 4,335 → 945 | 1.96 M → 1.90 M | 60.8 → 13.1 | 29.9 → 60 |
| Diagram, Edges | 36,488 → 1,737 | 2.92 M → 3.77 M | 270.2 → 51.4 | 7.0 → 30 |
| Medium, Edges | 36,587 → 1,976 | 2.92 M → 3.77 M | 327.7 → 55.1 | 5.6 → 29.8 |
| Medium, Shaded | 5,822 → 1,877 | 3.86 M → 3.77 M | 128.0 → 50.1 | 14.4 → 32.1 |
| Realistic, Edges | 68,114 → 3,157 | 5.80 M → 5.67 M | 362.0 → 64.4 | 5.0 → 26.4 |
| Drawing, Edges, quality Fast | 25,990 → 1,044 | 1.49 M → 1.90 M | 148.6 → 15.2 | 12.2 → 60 |

(More triangles after: the furniture's faces now merge with its finest level, where the elements drawn alone showed a
coarser copy far away. They cost the graphics chip little; the draw calls were the cost.) Line segments drawn a frame in
Edges: 1.28 M → 0.40 M (the furniture's outlines now in batches that the distance levels leave out far away).

What the profile found, in order:

1. **Furniture with curved faces was never merged** (decision 2270). Its silhouette lines (decision 1773) carry each
   corner's other end and the two faces' normals, which the merged batches had no room for, so `mergeable` refused the whole
   element: 2,554 pieces, ~30,000 meshes and line sets drawn one by one. The batches now carry those attributes:
   silhouettes merge in batches of their own (`LS` in the key), their other ends moved and normals turned into world space as
   the positions and normals are (`mergeArrays.ts`), drawn by the same shared material, so the shader's test is the same.
2. **Glass in three tints kept the glass batch off** (decision 2271). Windows and doors had one glass colour, the furniture
   two more: a render order with more than one see-through material is not merged (the panes would be sorted among
   themselves per material), so all 1,418 panes drew one by one, each in two passes, each pass a `getProgram` because
   three flips the material's side and marks it changed (most of `getParameters` in the profile). Materials that differ only
   by colour now share one batch whose corners carry the colour, the batch's material white with the panes' opacity: three
   multiplies the two, so the fragments and the order are the same (the opacity stays in the key; the user's three glass
   materials share 0.4). A first try that also put the opacity on the corners (rgba) drew the generated block's panes darker
   in the render guard's near cases and was dropped; with the colour alone the guard passes as on main. The grid's axis labels (60 sprites,
   tested against no depth) were the other blended things of render order 0 that kept the batch off; they are drawn after
   it now (render order 1): a label over a pane reads over it instead of being blended under the panes in front of it.
3. **Matrices** (decision 2272): with the draws gone, three's `updateMatrixWorld` was 8 ms a frame (the scene composes its
   matrix and forces all 60,000 objects to multiply theirs). An element's outer group now passes its subtree by while its
   own place and its parent's world matrix are unchanged (`heldMatrices.ts`); Move3D, which carries an element by its outer
   group's position, is seen at once.
4. **The engine** (decision 2273): opening the file took 64–84 s (Release) because each wall's build asked every gate for
   its host, a search over all 6,444 walls (`Gates.HostOf` from `GateCuts`): 6,444 × 3 × 6,444 tests. The wall is tested
   first now (`Gates.IsHostOf`): 22 s. After opening the engine's GC heap holds ~2.6 GB live (gen 2 1.3 GB, large objects
   1.3 GB) and ~4.8 GB committed, resident 5.1–5.8 GB; it does not grow while the view turns. What holds the large objects
   was not found (dotnet-gcdump fails on a heap this size with .NET 10's lossy buffering): left.

Left: Diagram, Medium and Realistic still spend 50–65 ms a frame on the main thread with under 3,200 draws (not profiled
yet; their extra passes are the likely cost); `held` itself costs ~2 ms a frame over 16,000 elements; the
engine's memory after opening.

## What was left of the tower, and large models in general (forum topic 391, decisions 2343–2348, 09.12.2026)

Profiled on Alex's file again (`perf-3d-view.mjs --project 28F.lapin --gpu --profile --profile-out f.cpuprofile`, summed by
`scripts/perf-profile.mjs`; M1 Max, Metal, 998 × 811 canvas, Release engine; median of 40 turning frames, effects while moving
off so every frame is the full picture):

| Display, style | draws main → now | frame CPU ms main → now | fps main → now |
|---|---|---|---|
| Drawing, Edges | 1,044 → 986 | 13.8 → 11.5 | 60 → 60 |
| Drawing, Shaded | 945 → 916 | 13.7 → 11.4 | 60 → 60 |
| Diagram, Edges | 1,737 → 1,650 | 49.5 → 17.0 | 29.9 → 60 |
| Medium, Edges | 1,976 → 1,889 | 51.2 → 16.7 | 30.0 → 60 |
| Medium, Shaded | 1,877 → 1,819 | 56.5 → 16.6 | 29.7 → 60 |
| Realistic, Edges | 4,010 → 3,012 | 97.0 → 22.4 | 12.7 → 59.7 |
| Realistic, Edges, effects while moving Automatic | 4,010 → 2,109 | 97.0 → 17.4 | 12.7 → 60 |

"main" is origin/main at d344e9ef9 measured the same day (its Realistic is slower than decision 2270's table: the churn of
point 2 below happens about once a second). The new interface with main's engine (the same picture, rooms shown) gives Diagram
14.8, Medium 18.3, Realistic 22.8 ms. With this branch's engine the 1,558 rooms are hidden in 3D, as the view's Visibility/
Graphics says (`view.looks3d` answers `hidden` for them on both engines): main's interface did not apply it on this file, the
engine being busy opening it for 30 s when the looks were asked; ~60 fewer draws come from that.

What the profile found, in order:

1. **The occlusion pass walked the whole scene twice a frame** (decision 2343). GTAOPass hides lines and points before it draws
   the normals by `scene.traverse`, and Lapin's wrapper walked the scene again for see-through meshes: 60,000 objects, 27 ms of
   every frame in Diagram, Medium and Realistic, though the merged elements' own objects are not drawn. It now walks only what
   is drawn (`render3d.ts hideFromOcclusion`, a hidden subtree passed by).
2. **The merged elements were hidden and shown again for every pass, and their states compared inside a pass**
   (decision 2343). `MergedLayer.before/after` ran on each `scene.onBeforeRender` (the picture, the occlusion's normals, the
   probes), and its once-a-second comparison of every element's state sometimes ran inside the occlusion's pass, which had hidden
   every line set: every element with edges seemed changed, ~13,000 left their batches each second, were drawn and uploaded
   alone (83,600 buffer uploads in 30 frames in Realistic) and merged again 0.8 s later. `MergedLayer.begin/end` now open one
   round for the whole frame (Viewport3D's `drawScene`); the passes inside it change nothing. The matrices are worked out once
   for all the passes (`Realism.render`), not in each pass's render.
3. What is left a frame (Medium, ~17 ms): three's own submission of ~1,900 draws and the WebGL calls behind them (`(program)`
   and `renderObjects`, ~11 ms), the held matrices' check over 16,000 elements (~4 ms), the merged layer's round (~1–2 ms).
   JavaScript of Lapin's is no longer where the time goes, so a Rust/WebAssembly batcher or culler would save ~1–2 ms: what
   would help next is fewer draws (instancing the repeated furniture types, decision 1206's stage 2), not faster code.

**The engine's memory** (decision 2345). `dotnet-dump analyze` of the engine after opening the file (2.49 GB live) found
1.67 GB in `HashSet<string>` entry arrays and 0.46 GB in their buckets: the builds' read sets. A room's build reads its storey's
free space (`RoomBounds`, worked out once per storey and revision), and `RevisionCache` copied the free space's 20,000 reads
(every wall of the model, with its layers and joins) into each of the 1,558 rooms, and the session indexed each again by key:
35 million reads. A value many builds read is now one shared set (`ReadGroup`): `RevisionCache` and the cutters' lists give a
build the group, the session indexes a group's keys once and its readers by the group (`Session.ReadersOf`), an edit touching a
key builds every reader again as before, an undo still finds the earlier builds (a group's stamp worked out once per revision:
stamping each room's copy had been a third of opening). The rooms also went over all 2,423 separation lines of the project for
their storey's (`RoomDividers.Pieces`), now once per storey and revision (decision 2346). Opening the file, headless
(`Lapin.Host --run`): 30–37 s → 10–12 s, heap 3.1 GB → 0.95 GB, working set 4.2–4.5 GB → 2.35 GB; reads 35.4 M → 2.3 M own and
0.9 M shared. Collector settings were measured and left as they are: the workstation collector halves what is committed
(1.06 GB) but opens 30 % slower; `GCConserveMemory=5`, DATAS off and 4 heaps changed nothing worth its cost here; the idle trim
(decision 1206) gives the rest back once the engine rests.

### Large models: what every new element kind must do (decision 2348)

- **Merge.** Its objects pass `mergeable()` (plain meshes and line sets, one material each, no hook of its own); one that cannot
  says why (`MergeWhy`), and that reason shows in Help → About, in `perf-3d-view.mjs` (`▸ unmerged`) and in the scale guard,
  which fails when more than 2 % of the drawn elements draw alone.
- **Instance when repeated.** Many copies of one body (a type's furniture, a library part) come as instances of a shared body,
  not as as many meshes: a native kind gives its geometry a `SharedInstance { Local, Element = true }` (its body built once in
  its own frame, as furniture does, decision 2406), drawn as elements whose geometries are shared (`copies3d.ts`) and instanced
  by the merged drawing (`mergedInstances.ts`); imported references keep `StoredBodies` and `instancing.ts`.
- **No search over every element per element.** A build that asks about others asks the store by place (`NearReads`,
  `PlaceReads`), by storey through a value shared per storey and revision (`RevisionCache`, whose reads are a `ReadGroup`), or
  by its host; never `OfClass(...)` filtered element by element inside another element's build (the gates' hosts, the rooms'
  separation lines). The scale guard holds the most a build reads of its own and the open time.
- **Covered by the scale guard.** A kind that matters on a large model goes into `scripts/stress-tower.mjs`, so the guard
  measures it.

### The scale guard (decision 2348)

`pnpm perf:guard` (`scripts/perf-guard.mjs`): builds the engine (Release), builds the stress tower once
(`stress-tower.mjs --stress`, cached in `build/perf-guard/` under a hash of the generator), opens it in the engine without a
window (time, heap, the most one build reads, `session.memory`), then turns it in one page in each display
(`perf-3d-view.mjs --displays`) and holds every measure to `scripts/perf-budgets.json`; exit 1 when one is over. A few minutes a
run. `--break-merge` turns merging off: the guard must then fail (its own check). Budgets were measured on an M1 Max with
headroom; draws, triangles and the shares do not depend on the machine, the times do (`PERF_GUARD_TIME_SCALE=2` on a slower
one). Raise a budget only on purpose: the commit says why the model needs more and what was measured.

### Effects while moving (decision 2347)

The resolution while moving (decision 1229) helps a view held back by its pixels; a large model's is held back by what the page
submits each frame. View → Display quality → *Effects while moving*, **Automatic** by default: a second controller
(`dynamicResolution.ts`, `EFFECTS_TUNING`), fed with the main thread's time of each moving frame, steps through
`MOVING_EFFECTS`: the occlusion pass off, then the glow off and far small elements left out as at Fast. The frame drawn once the
camera stops has every effect, so a still view is the same picture as with the setting **Off** (the render guard's moved case
forces the last step and checks it).

## Furniture drawn as copies (forum topic 391, decisions 2406–2408, 10.12.2026)

The next lever named above: the user's tower has 2,554 pieces of furniture, copies of a few types. Measured on it before
(`perf-3d-view.mjs --project 28F.lapin`, a probe summing the render by class and the merged batches by what they hold):
furniture was 1.22 M of the 1.87 M triangles of a Drawing frame, **406 of the 952 merged batches** (copied into every 6 m
chunk per material) and **85.8 MB** of the page's render arrays; its 2,554 pieces were **94 shapes** (translation alone; fewer
with turns). The engine built, tessellated and sent each piece in world coordinates: 186.7 MB on the wire to open the file.
Doors (1,513 in 33 shapes) and windows (919 in 14) repeat too, but are built in their walls' openings (below, left).

### Engine: one body per type, length and hand (decision 2406)

- `FurnitureModule.Geometry` still builds each piece where it stands (plans, sections, quantities, IFC and every export read
  those parts, unchanged), and gives it a `SharedInstance { Local, Element = true }`: the piece built once at the origin,
  unturned, mirrored as it is (`LocalBody`, cached by the type's spec as written, the length, the hand, the user's model and
  each part's material id, version and colour, so any material change is a new body), placed by a turn about z and a move
  (`Xf`). A mirrored piece has its own body (the matrix never mirrors).
- `Session.Render`: such an element's item is the shared mesh's id and matrix (`RenderInstance.Element`), with its plan, snaps
  and lines as any element's (the instance layer's references carry none); the mesh, tessellated once, now carries each part's
  soft edges (the silhouettes). It is not pinned (released and rebuilt as any build).
- Seams: a copy whose edges a neighbour of the same seam key would trim (two units side by side) is sent with parts of its own,
  trimmed as before (`SeamedCopy`), so no joint shows where none did.
- Tests: `FurnitureCopiesTests` (one mesh for six pieces at four angles, each placed mesh equal to the piece built in place to
  2·10⁻⁴ m; a mirrored piece, another width or a recoloured material a new body; touching units trimmed with own parts; the
  shared mesh's soft edges).

### Interface: copies as elements, instances in the merged drawing (decision 2407)

- `copies3d.ts`: a copy is an element of the view as any other (picked, lit, hovered, hidden, looks, phases, Move3D), its
  group placed by the matrix, its materials its own, its geometries the mesh's, made once and shared (`sharedGeometry`).
  Textures on a copy lie in the piece's own frame and turn with it (as on a Studio part and an IFC copy); a piece built in place
  had them laid in world coordinates: the one picture change, deliberate. Region selection, the walker, clipping and the section
  box read the mesh placed. The instance layer (`instancing.ts`) leaves copies alone.
- `mergedInstances.ts`: an object whose geometry at least `INSTANCE_FROM` (4) elements share is not copied into its chunk:
  it is an instance in one `THREE.BatchedMesh` per material over the whole view (the geometry once, a matrix per element, one
  multi-draw call), lines and silhouettes too (a BatchedMesh flagged as line segments; the silhouettes' shader places the
  segment and both normals by the instance's matrix, unchanged without batching). The merged layer's machinery is the same:
  a copy that changes leaves at once (its instances hidden, no upload but the batch's list), comes back as it was, and merged
  again (moved, rebuilt) has only its own instances taken out and put back, the batch kept (tested). Far away, each instance's
  lines (and tiny faces) are left out by `mergedLod`'s limits for its own size; only face changes redraw the shadows. Opaque
  only: see-through parts still go to the through batches. No culling or sorting per instance (a frame does no work per
  instance; three makes its list again only when an instance is shown or hidden): culling each instance for the cameras that see
  part of a batch (a probe's cube faces, the cascades) was tried and cost 4 ms of main thread a frame in Realistic on the stress
  tower, for no triangle fewer in the frames measured.
- `localStorage lapin.instance3d = '0'` (`LAPIN_INSTANCE=0` for the scripts, `--break-instancing` for the scale guard) merges
  copies per chunk again. Help → About's 3D line and the `data-merged` readout count the elements drawn as instances.
- Draws are counted as WebGL calls: a multi-draw is one call (`perf-3d-view.mjs` counts its ranges apart as `multi`).

### Measured on the user's tower (M1 Max, Metal, canvas 998 × 811, Release engine, Edges, 40 turning frames, effects while moving off)

The machine was shared with other heavy builds throughout (opening took 58–212 s instead of 30–37 s), so the frame times are
higher than the earlier tables and comparable only between the two columns, measured one after the other the same hour.
Draws, triangles and bytes do not depend on the load.

| | main | instanced |
|---|---|---|
| sent by the engine to open the file | 186.7 MB | **86.3–87.9 MB** (172.9 MB in one run where the page asked twice) |
| engine heap after opening (`session.memory`) | 928 MB | 737–826 MB |
| page heap after turning | 1,502 MB | 880–1,008 MB |
| merged batches | 952 | 587 (14 of them instance batches, 2,498 pieces) |
| Drawing: draws / triangles / frame CPU / fps | 986 / 1.87 M / 24.2 ms / 60 | **650** / 1.87 M / 18.9–21.2 ms / 60 |
| Diagram | 1,650 / 3.71 M / 28.0 ms / 59.7 | **1,086** / 3.71 M / 24.3–27.4 ms / 57–59 |
| Medium | 1,889 / 3.71 M / 44.1 ms / 34.2 | **1,215** / 3.71 M / 30.3–47.5 ms / 35–47 |
| Realistic | 3,012 / 5.58 M / 48.2 ms / 31.9 | **1,894** / 5.58 M / 32.8–38.1 ms / 37 |
| Shaded: Drawing, Medium draws | 916, 1,819 | **578, 1,143** |

The draws fall by a third (Drawing, Diagram, Medium) to nearly 40 % (Realistic), the triangles are the same, the bytes on the
wire and the page's memory fall by half and a third. The frame times moved with the machine's load by more than the change
(Medium measured 30.3 and 47.5 ms in two runs of the same build); they are not a result here.

The stress tower (`pnpm perf:guard`, its pieces: 2,688, of which 336 sofas turned and 336 beds mirrored; both runs the same
afternoon on the loaded machine):

| | main | instanced |
|---|---|---|
| draws: Drawing / Diagram / Medium / Realistic | 581 / 1,077 / 1,118 / 1,790 | **483 / 881 / 922 / 1,496** |
| triangles | 1.63 / 3.24 / 3.24 / 4.87 M | 1.63 / 3.24 / 3.24 / 4.87 M |
| frame CPU (ms), main's column `--break-instancing` (same build, instances off) run between the others | 5.5 / 7.6 / 9.9 / 20.4; 5.2 / 7.0 / 7.2 / 9.8 | 5.9 / 8.7 / 11.3 / 26.1; 5.9 / 7.2 / 13.8 / 23.0; 4.6 / 5.6 / 7.2 / 12.3 |
| sent to open (the guard's page) | 288.9 MB | **86.3 MB** (171.9 MB in runs where the page took the project twice) |
| engine heap after opening (headless) | 584 MB | 513 MB |

On the stress tower the frame's main-thread time is the same within the machine's noise with and without the instances (the
draws fall by 17 %, a draw costs ~10 µs here); on the user's file, with three times the pieces per type, the draws fall by a third.

On the way: the instance layer drew the copies a second time (it took every `instance` item: fixed, it leaves copies alone);
per-instance levels redrew the sun's shadows at nearly every move (Medium's and Realistic's triangles half again): line flips no
longer ask for it and faces are not left out per instance.

### Render guard (SwiftShader, 960 × 600; the block now has round tables and turned chairs: 36 copies drawn as instances)

All 42 cases within tolerance (six of them run again with `--only`: three had not settled while the engine's tests ran beside
them, three needed the guard to count the lines the instances leave out far away, which it did not). Merged against base, where
the copies are drawn as instances against element by element: at most 0.008 % of pixels changed, block 1.3 (whole and near),
0.132 % / 11.6 far (the fighting faces, as before); the levels' X-ray and wireframe cases change 0.06–0.22 % (the copies' edges
left out far away, counted now). The still frame after a move is the picture before it again (the instances' levels decided
afresh when the effects while moving end: with the hysteresis the lines the Fast step had left out stayed out, block 10.5).

### Not instanced, and why

- **Doors and windows** (1,513 and 919 on the tower): drawn as copies since decisions 2431–2433 (below).
- **Walls, slabs, stairs, railings**: each is its own shape (335 shapes for 6,444 wall pieces, mostly once each).
- **Placed Studio parts and IFC references** keep the instance layer (`instancing.ts`): a million references must not become a
  million elements; moving Studio parts to copies would give them hover and outline (left, same mechanism).
- **See-through parts of copies** (a table's glass) go to the through batches as before (sorted exactly).
- A copy under a mirror (none from the engine: a mirrored piece has its own body) or with attributes a batch cannot hold is
  merged per chunk.

### Left

- Bodies no longer used stay in the session's and the page's mesh maps until the project is opened again (as Studio parts').
- Doors and windows as copies: done (below).

## Doors and windows drawn as copies (forum topic 391, decisions 2431–2433, 10.12.2026)

Profiled on Alex's file (`ZzJoineryProbe`, a local probe opening the file headless and summing the render by class; never
committed): the doors were the heaviest render of the tower, **1,513 doors, 307,076 triangles, 23.6 MB** of render arrays in
6,218 parts, the windows **919, 55,140 triangles, 4.2 MB**: 28 MB of the 53 MB of the snapshot, more than the 6,444 wall pieces
(12.1 MB). Up to a move and a turn they are ~13 door and ~14 window shapes. The stress tower: 672 doors and 1,064 windows.

### Engine: the body built again in the opening's own frame, keyed by itself (decision 2431)

- A door's or window's body is the configurator's boxes and the details round them (`Openings.FillParts`: the frame, sashes or
  leaves, glass, hardware, boards, then `Dressing`: the reveal's finish from the wall's face layers, a closure's layers, sills,
  threshold, surround, lining, architraves, wings, facade dressings; a bay's faces and pieces), all mapped by one function
  `f.At(along + sx·x, centre − sy·y, fillSill + z)` of the wall's frame. For a straight wall that function is a turn about z and a
  move of the same build in a frame with the opening at the origin (`Start = (−along, −centre)`, `Dir = x`, `Left = y`,
  `Base = −fillSill`), so `CopyOf` runs the same code again in that frame and places the result by the wall's direction and the
  opening's middle. Nothing is rebuilt by hand: the hand and side stay in the body (the matrix never mirrors).
- **The key is the body itself** (`BodyKey`): a SHA-256 of every part's points (to a micrometre), faces and holes, tags, name,
  colour, material id and the material's name and fields (not its version, a counter that differs from session to session:
  the same window has the same key wherever the project is opened; furniture's key now does the same), key, the layers modes that leave it out (`ViewStyles.HiddenBy` for this element) and its smooth
  flags. So everything the build reads is in the key without naming it: the type's spec, the element's own size, the wall's
  thickness and layers (the reveal's finish, a closure, the sills reaching the faces), the hand and side, open leaves, a monoblock
  box, a material's colour. Two windows of one type in walls of different thickness share a body when nothing of it reads the
  thickness (no reveal, no sill to the face), and not otherwise. The bodies are kept in a cache of 4,096 keyed by it.
- Not copies, drawn by their own parts as before: a door or window in a curved wall (its details follow the arc), in a leaning or
  tapered wall (moved after it is built: `FillGeometry` drops the instance when `WallLean.Follow` changed it), a curtain wall's
  door (its cell's frame), a body with a mesh part or a grain, and any element a geometry filter changes (`Session`, as before).
- Plans, sections, quantities, schedules, IFC and every export read the parts built where the element stands, unchanged.
- Verified per variant (`JoineryCopiesTests`): walls at 0°, 33°, 90°, 180°, 251.5°; hand, side, own width, another sill (the same
  body), a thick wall, a layered (ETICS) wall, a closure, a bay window, a door, a door shown open, a door flipped both ways in a
  wall at 205°, a recoloured glass: each placed mesh is the element built in place, the same parts, triangles, edges and points
  to 2·10⁻⁴ m. On Alex's file all 2,432 doors and windows were compared the same way: worst point 3.8·10⁻⁶ m (float precision).

**Seams: the trimmed edges travel with the copy** (decision 2431). A Lapin wall's default door and window have a reveal of the
wall's plaster: its face goes on into the wall's render, so the seams take that edge away (`Session.Trimmed`); windows side by
side lose the edges between their frames. Sending such a copy with parts of its own (as furniture did) left most doors and windows
of an ordinary project, and 360 of the tower's windows (frames side by side), out of the copies. Now `SeamedCopy` keeps the copy
and sends, per mesh part a neighbour trims, the edges the seams leave, taken into the mesh's frame by the placement's inverse
(`RenderInstance.Edges`); its faces stay the shared mesh's. Furniture side by side goes the same way now (its test changed with it).

### Interface (decision 2432)

- `copies3d.copyOf` gives a copy's parts with those edges in place of the mesh part's (`ownEdges`); `meshOf` makes their line
  geometry the element's own (freed with it), the rest shared. In the merged drawing the faces stay instances; only those lines
  merge in the element's chunk (`mergedInstances.test.ts`: a copy with own edges, one instance and one chunk leaf).
- `MergedLayer.stats.copies` and `copiesFew` (copies merged per chunk because fewer than `INSTANCE_FROM` share their mesh):
  Help → About's 3D line and `perf-3d-view.mjs`, which also prints the instanced elements by class.
- Textures on a door leaf or a frame now lie in the element's own frame and turn with it (as on furniture, decision 2407).

### Guard (decision 2433)

`stress-tower.mjs --stress` flips half its doors' hands and a quarter's sides; `perf-budgets.json`: draws 460 / 850 / 870 / 1,350,
`instancedMin` 4,200, `instancedByClass` (IfcDoor 640, IfcWindow 1,000, IfcFurniture 2,600: a class falling back fails by its
name), `wireMB` 70. `--break-instancing` fails as it must (checked: draws 581 / 1,077 / 1,118 / 1,790, every instance floor 0).

### Measured (M1 Max, Metal, canvas 998 × 811, Release engine, Edges, 40 turning frames, effects while moving off; main and the branch run alternately, twice each, the machine shared with other sessions; ranges are the two runs)

Alex's file:

| | main (e8bd06180) | doors and windows as copies |
|---|---|---|
| sent by the engine to open | 87.2–87.9 MB | **56.7 MB** |
| render arrays of the snapshot (probe) | 53 MB (doors 23.6, windows 4.2) | 25 MB (doors' 28 meshes 0.48, windows' 14 meshes 0.07) |
| drawn as instances | 2,498 | **4,979** (1,508 doors, 917 windows, 2,554 furniture; 7 copies too few to instance) |
| Drawing: draws / triangles / frame CPU | 650 / 1.87 M / 10.6–11.5 ms | **375** / 1.87 M / 9.8–10.0 ms |
| Diagram | 1,086 / 3.71 M / 12.5–14.2 ms | **644** / 3.71 M / 10.5–11.4 ms |
| Medium | 1,215 / 3.71 M / 15.8–19.0 ms | **665** / 3.71 M / 12.5–14.2 ms |
| Realistic | 1,894 / 5.58 M / 15.7–17.8 ms | **959** / 5.58 M / 10.9–12.3 ms |
| fps (Drawing, Diagram, Medium, Realistic) | 60 / 60 / 59 / 60 | 60 / 60 / 59 / 52–59 |
| page heap after turning | 1,100 MB | **873 MB** |
| engine heap after opening (the page's run) | 1,414–1,595 MB | 845–1,044 MB (the collector's timing moves it by hundreds of MB: not claimed) |
| opening (headless, Debug) | 13.2 s | 12.6–12.9 s (building each body twice costs nothing measurable) |

The stress tower (the branch's generator, the same file for both):

| | main | copies |
|---|---|---|
| sent to open | 86.2 MB | **44.3 MB** |
| draws: Drawing / Diagram / Medium / Realistic | 483 / 881 / 922 / 1,496 | **383 / 707 / 722 / 1,112** |
| triangles | 1.63 / 3.24 / 3.24 / 4.87 M | the same |
| frame CPU (ms) | 4.4–4.8 / 5.7–5.9 / 6.6–6.7 / 8.8–9.2 | 4.0–4.2 / 5.0–5.3 / 6.2–6.5 / 6.3–6.9 |
| page heap | 1,117 MB | 872 MB |

Draws fall by 41–49 % on Alex's file and 20–26 % on the stress tower, the bytes to open by 35 % and 49 %, the page's heap by a
fifth; the main thread's time a frame falls by 1–5 ms, beyond the two runs' spread in Diagram, Medium and Realistic, within it in
Drawing. Realistic's fps on the branch (47–52 on the stress tower, 52–59 on Alex's file, against 60) is not a regression of the
frame: the dynamic resolution kept the branch's view at full size (scale 1–0.8) where main's dropped to 0.65–0.5, so the graphics
chip drew up to twice the pixels; the frame's own time is lower.

### Pictures

- What the view gets, element by element: a probe wrote every door's, window's and piece of furniture's triangles (corners in
  order), edges (the seams' trimmed ones included) and materials, in the world (a copy's placed), rounded to 10⁻⁵ m, on main and
  on the branch: the two files of Alex's 4,986 elements are byte for byte the same.
- The render guard (SwiftShader, 960 × 600): 42/42 within tolerance on the generated block (doors and windows drawn as copies:
  `inst` 132 in the whole cases). On Alex's file, five cases run on main and on the branch and their pictures compared across:
  merged, distance levels off, Drawing differs by mae ≤ 0.01 and ≤ 0.02 % of pixels over 24 (main's own merge against its
  element-by-element picture differs by more: 0.03–0.17 mae); Medium by mae 0.18 with 0.03 % over 24 (a door leaf's texture now
  lies in the leaf's frame); with the distance levels on, `drawing-edges-near` differs on 0.08 % of pixels: the frames' outlines
  of the windows of the near facade's far end are left out a little sooner, by each instance's own size and distance where main
  judged a whole 6 m chunk by its nearest point (the instances' levels, decision 2407). Main and the branch fail the same two of
  the five cases on this file (`drawing-edges-whole` levels, `medium-shaded-whole` merge), by the same amounts.

### Not instanced, and why

- Doors and windows in curved, leaning or tapered walls, curtain wall doors (above).
- A body fewer than four elements share is a copy merged per chunk (`copiesFew`).
- Walls, slabs, stairs, railings: each its own shape.

### Left

- Stairs and railings repeated storey by storey (110 stairs, 421 railings on the tower) could be copies the same way (a body
  keyed by itself), where they are not joined to what is round them.
- Bodies no longer used stay in the session's and the page's mesh maps until the project is opened again.

## Parts sent as references (decisions 3472–3474)

A free bar set's copies, and bars of one shape in other sets, are one body moved or turned (decisions 2786, 3402, 3404). Their
render parts now travel as `RenderPart.of` = `{mesh, part, matrix}` with empty arrays; the source render goes once as a
`SharedMesh` (`part:N`) in `Diff.Meshes`, counted per element and removed (`MeshesRemoved`) when nothing draws it. Only elements
no neighbour trims (`!Seamed`: bars, tendons) send them. In the page, `engine/partRefs.ts` gives such a part getters that place the
mesh part's arrays when read (held by a `WeakRef`); the 3D view draws it from the mesh's shared geometries in a placed group, so the
merged drawing instances it, finest level only. A diff is also cut by bytes (`Session.PartBytes`, 64 MB), meshes first.

The road bridge of `python/examples/bridge_rebar.py` (14,069 bars): 3.1 GB of render in one frame before (it failed), 31 MB after;
it opens in 5–8 s and turns at 60 fps, JS heap about 330 MB, renderer process about 1.4 GB.

## Orbiting: what waits for the still frame (decision 3552, 15.12.2026)

Measured first on the 28-storey stress tower of the scale guard (6,247 elements, 95,000 scene objects; M1 Max, Chrome on
Metal, vsync off, canvas 1886 × 1247, a production build, a Release engine, a real 500 Hz drag of 3 s from the same pose):
the moving frame was held back in Medium and Realistic by the reflection probes baking again while the camera moved (each
orbit moves the nearest probes: two cube faces a frame, each a full render of the tower, 50 ms), by every baking frame
calling `invalidate`, so the merged drawing compared all 6,247 elements' states on the next frame (30 ms), and in Diagram by
the occlusion pass, whose normals redraw the whole scene. Step 1 of the plan, the low-risk changes (`orbitFrame.ts`):

- **Bakes wait for the camera to stop.** `ReflectionProbes.step` and `RoomLight.step` take `hold`; a moving frame keeps the
  slots and pictures baked, and a still frame is owed (`StillWork`). A bake asks for the next frame with `schedule`, not
  `invalidate` (a bake is no change of the model: no state comparison, no shadow redraw). The captures' list of lines, meshes
  and grids is found once for a run of bakes (one walk of the scene, then kept until `invalidate`), not with `traverseVisible`
  and two `getObjectByName` per bake.
- **No shade in corners nor glow while moving.** The Automatic setting of *Effects while moving* now always leaves them out of
  a moving frame (`MOVING_EFFECTS[1]`); its controller only decides the next step (far small elements as at Fast). Off keeps
  every effect. `Realism.setMovingEffects` says whether a moving frame differs from the still one, and only then is a still
  frame drawn after the move (no extra frame in Drawing).
- **The camera published once a frame** (`perFrame`: the orbit's moves ask, `draw` flushes, the api's jumps publish at once),
  one `change` per move in the orbit about a point, and the overlays that place themselves from the camera subscribe only
  while they show something (`useCameraWhile`: reference planes, guides, location, 3D drafting); the key plan finds its storeys
  and sections once per model change.
- **The glass keeps its order while moving** (`ThroughBatch.order`): sorted again only after a turn over 12° or a move over a
  tenth of the distance to the glass, and exactly on the still frame.
- Found on the way: after the Fast step of a move, `MergedLod.update` kept its hysteresis from the Fast limits, so a few far
  lines stayed hidden on the still frame; it now decides afresh when its options change, as the instances' levels did.

| Frame interval while orbiting, p50 (p95), ms | Drawing | Diagram | Medium | Realistic |
|---|---|---|---|---|
| Before (3 runs each, medians) | 8.0 (11.4) | 18.2 (28.0) | 85.8 (92.6) | 91.6 (111.9) |
| After | 8.0 (12.9) | 9.9 (16.3) | 11.9 (23.3) | 24.7 (42.1) |
| Draw calls before → after | 397 → 397 | 721 → 398 | 1,056 → 399 | 1,460 → 787 |
| Multi-draw ranges before → after | 24,200 → 24,200 | 47,800 → 24,400 | 117,800 → 24,400 | 195,000 → 52,000 |
| Main thread of a frame (`draw`), p50 | 5.3 → 5.4 | 15.2 → 7.8 | 82.9 → 9.7 | 86.4 → 22.5 |

React commits fell from about 1.6 to 1.02–1.06 a frame; the glass's index upload from 150 KB every moving frame to about
20 KB on average. Still pictures (the pose before the drag, and the same pose after it) match the base build within the
run-to-run noise of the occlusion (the same build differs by that much between two runs), in every display.

Left for step 2 (waiting for a Windows log): Drawing is now bound by the GPU process executing about 24,000 multi-draw ranges
(the instances), which is also what remains of Diagram and Medium; true instancing (one instanced draw per batch × geometry,
157 geometries on the tower) is the next gain there, then merging across plan chunks and the per-frame matrix walk.

## Orbiting, step 2: one instanced draw per shape (decision 3590, 15.12.2026)

Step 1 left Drawing, Diagram and Medium bound by the graphics process running the instances: each batch of copies was one
three.js BatchedMesh, drawn by one multi-draw call, and ANGLE (Metal on the Mac, Direct3D 11 on Windows: every browser and
WebView users run) carries a multi-draw out as one draw per range. The stress tower's 42,392 copies of 157 shapes were
397 draw calls but about 24,400 real draws a frame (52,000 in Realistic, its shadow cascades drawing them again). With the
copies merged as plain geometry (`lapin.instance3d` = '0') the graphics process time fell to a quarter on the M1 Max, and to
half on a Windows virtual machine.

**Now** (`mergedInstances.ts`): a batch (one material and kind over the whole view, as before) holds one `InstancedMesh` per
shared geometry, the shape. Its draw uses the copies' own geometry (copies3d.ts), not a copy of it in the batch's buffers.

- **Hiding a copy** (hide, isolate, Visibility/Graphics, phases, design options, a selection or hover that lights it, an edit
  that moves it): each instance keeps a slot and its matrix in the shape; before a frame, a shape whose shown instances
  changed writes the shown ones' matrices one after the other into its draw (`frame`: runs of slots copied at once, only the
  used part uploaded) and works out its sphere from them. A copy hidden costs nothing to draw, and three culls each shape by
  the sphere of what it shows (a BatchedMesh was culled whole).
- **Levels**: the lines of a far copy are left out per instance by mergedLod's limits as before (`relevel`), and the Fast step
  of *Effects while moving* the same way; a flip marks its shape to be packed again, nothing else.
- **Picking** never sees the draws (`raycast` does nothing; the elements are picked, as before).
- **Sections and clipping**: the view's planes are the renderer's; three cuts each vertex where the instance matrix placed it.
  The silhouettes' own shader now places a segment, its other end and both normals by `instanceMatrix` (USE_INSTANCING)
  instead of the batching texture.
- **Shadows**: the faces cast and take them as the copies do; lines cast none. Every instanced draw sits under one group
  (`MergedInstances.root`), so a pass that walks the scene (the shadows') changes the shared depth material to instancing and
  back once, not at each batch.
- **Captures, the still frame, `useCameraWhile`, the glass**: unchanged; a capture hides a batch's group (its lines, the
  skipped elements' batches) as it hid a BatchedMesh, and the bounce capture puts out the glow of the draws' materials.
- **Edits**: an element rebuilt takes its instances out and puts them back (a free slot reused), the batch and its other
  shapes kept; a shape left with no instance is let go, its draw disposed (the geometry is the copies').

**The BatchedMesh path goes** (not kept as a third mode): under ANGLE it is never fewer real draws than the instanced one;
the multi-draws cost the main thread too (Realistic's fell from 20.3 to 6.5 ms), while a few hundred instanced draws are cheap
on any driver; a third mode doubles the silhouettes' shader paths, the tests and the guards; and the instanced draw keeps no copy of the geometry. The
escape hatch stays: `lapin.instance3d` = '0' merges every copy per chunk as plain geometry.

**The scale guard** now holds the real draws (a multi-draw's ranges each one, `perf-3d-view.mjs`'s `real`), not the calls:
461 / 865 / 878 / 1,346 in its turning frames (effects on while moving), budgets 560 / 1,050 / 1,070 / 1,650; main drew
383 / 707 / 722 / 1,112 calls there, but about 24,600 / 24,800 / 24,800 / 51,000 real draws.

Measured as step 1 was (M1 Max, Chrome on Metal, vsync off, canvas 1886 × 1247, a production build, a Release engine, a
real 500 Hz drag of 3 s from the reset pose, *Effects while moving* Automatic, resolution while moving off; three runs per
display and build, medians; each display's runs of the base build (step 1, dfdfba55b), this one and this one with
`lapin.instance3d` = '0' one after the other, each started with the machine's 1-minute load under 9: 5.9–8.4 at the starts;
it rose to 29 at the end of two runs, Diagram's flag and Medium's new build, whose three runs agree with each other). The
graphics process time is the GPU process's main thread per frame in a trace of a fourth run.

| Orbiting the stress tower | Drawing | Diagram | Medium | Realistic |
|---|---|---|---|---|
| Frame interval p50 (p95), ms: base | 8.1 (12.0) | 9.5 (17.2) | 11.1 (21.3) | 22.3 (39.1) |
| now | 6.5 (8.0) | 7.2 (8.9) | 8.4 (11.8) | 8.8 (10.3) |
| copies merged (`lapin.instance3d` = '0') | 7.2 (8.0) | 8.1 (9.1) | 8.3 (9.2) | 13.3 (15.1) |
| Main thread of a frame (`draw`), p50, ms: base → now (merged) | 6.2 → 4.6 (5.3) | 7.6 → 5.2 (6.0) | 9.1 → 6.1 (6.3) | 20.3 → 6.5 (11.2) |
| Draw calls: base → now (merged) | 397 → 506 (608) | 398 → 508 (596) | 399 → 508 (610) | 773 → 1,019 (1,253) |
| Multi-draw ranges: base → now | 24,206 → 0 | 24,358 → 0 | 24,406 → 0 | 50,284 → 0 |
| Real draws: base → now (merged) | 24,587 → 506 (608) | 24,743 → 510 (599) | 24,791 → 511 (613) | 51,036 → 1,026 (1,272) |
| Graphics process, ms a frame: base → now (merged) | 8.5 → 5.8 (6.4) | 10.0 → 7.1 (7.8) | 14.6 → 9.4 (9.0) | 32.3 → 10.7 (14.3) |
| The still frame's `draw`, ms: base → now | 5.2 → 4.7 | 6.6 → 5.8 | 6.0 → 7.1 | 78.5 → 17.0 |

Realistic gained most, on the main thread too (20.3 → 6.5 ms): three's BatchedMesh skips its instance list while nothing
changes, so the time most likely went in the multi-draw calls themselves, each passing its ranges' starts and counts (50,000 a
frame there, the shadow cascades drawing them again) through WebGL's validation and the browser's command buffer.

Still pictures (the pose before the drag and the same pose after it, base build against this one) differ only in the
performance panel's numbers, in every display; the render guard passes its 42 cases (SwiftShader), the section box, isolation,
selection and hover among them.

What remains per view: Drawing and Diagram are now bound by the chunks' own batches (383 of the about 510 draws) and the main thread's walk of
95,000 objects. Medium's graphics process is about the merged copies' (9.4 against 9.0 ms, within a run's spread) and its
still frame 1 ms slower than before (the occlusion pass draws its normals with one material over instanced and plain draws,
so three changes that material's program at each shape: to try, an instanced copy of it). Realistic draws everything about
twice (the shadow cascades): 1,026 real draws, and its uniform arrays (probes, lights) are uploaded per draw.

Next, ranked: merge across plan chunks (383 → about 142 batches: the chunk batches are now most of the draws); end the
per-frame matrix walk (three's `updateMatrixWorld` over 95,000 objects); upload the realistic view's uniform arrays (probes,
lights) once a frame instead of once a draw.

## Orbiting, step 3: the chunks drawn together, matrices only when moved (decision 3593, 15.12.2026)

Step 2 left the merged drawing's chunk batches as most of a moving frame's draws (383 of about 510 on the stress tower: its
46 chunks, each with a mesh per material, kind and size class), and the main thread walking the elements' matrices on every
frame (about 2 ms).

**Why the chunks exist** (and what still needs them): a chunk (6 m high, 48 m cells in plan) is what an edit merges again.
An element added, rebuilt or settled after a change marks its chunk dirty, and the chunk's elements are gathered, merged (on the
page in slices of 24 ms, or in the worker) and placed again; nothing else in the model is touched. The levels of detail
(mergedLod.ts) decide per chunk batch, by its sphere and its biggest element; three culled each batch by its own sphere. Picking,
sections, shadows, captures and the glass (mergedThrough.ts, merged over the whole view already) do not depend on the chunks.

**The chunks drawn together** (`mergedPools.ts`). A chunk still merges alone, but its batch is now a part of a pool: one mesh
(one draw) per material and kind over a pool cell of four bands (24 m) by two cells a side in plan (96 m), the size class left
out of the pool's key (the levels stay per part).

- **An edit**: the chunk's new arrays go in its own slot when they fit (each slot keeps a 32nd more room, a wall moved keeps its
  corners) and only that range is uploaded; a part that outgrows its slot goes after the others, and a pool that is full, or a
  quarter holes, is copied once into buffers half again as large, its holes closed. The other chunks are never merged again.
- **An element out of the batches** (lit, hidden, isolated, changed): its index range drawn as nothing in the pool, given back
  from the part's own index, as in its chunk's mesh before.
- **Levels**: a part left out is its whole range drawn as nothing, and comes back with its elements that are out still out; a
  pool with no part shown is not drawn.
- **Slots start on a whole triangle** (and a whole segment): a slot's index entries are a multiple of six. The draw reads its
  index three at a time from the start, so a slot starting elsewhere joins the corners of its neighbours into fans; the render
  guard found it at once (every Drawing case), the tests now read the pools that way.
- **Culling**: three culls a pool by the sphere round its parts, so what a close view draws for nothing is bounded by the pool
  cell, not the model (merging every chunk would draw the whole tower at every close view, and its shadow cascades again).
- **Picking, sections, captures, shadows, the still frame, the glass**: unchanged (a pool is never picked, the view's clipping
  planes cut it, a capture leaves out the pools of lines and of skipped elements as it did the batches).
- `lapin.mergePool3d` = '0' draws each chunk on its own again (a pool per chunk).

**Matrices only when an element moves** (`heldMatrices.ts`). Decision 2272 made each element's outer group compare its place and
its parent's world matrix on every frame and pass its subtree by when nothing changed; on the tower that was still a call and 26
numbers for each of 6,247 elements, about 2 ms a frame (the profile's `updateMatrixWorld`, read from all over the memory). Now an
element's outer group says when it moves: its position and scale are written through accessors that mark it, its rotation and
quaternion through their change callbacks (three's own keep them in step). The view's scene (`holdScene`) walks its children as
three does but passes a held element by on one flag read unless it moved, the scene moved or it was asked for
(`matrixWorldNeedsUpdate`); a moved element is updated whole on the next frame. Every other child (the camera's rig, gizmos,
grips, previews, the merged drawing, lights) is updated as three does, forced as before; Move3D's carry needs nothing new.

Measured as steps 1 and 2 were (M1 Max, Chrome 159 on Metal, vsync off, canvas 1886 × 1247, a production build, a Release
engine, a real 500 Hz drag of 3 s, *Effects while moving* Automatic, resolution while moving off), from the reset pose and from
a close one (the same direction at 0.15 of the distance: five storeys of the facade fill the view), base (step 2, 499644e4a)
and this build one right after the other, each run started with the 1-minute load under 9. The machine was busier than for
step 2 (its swap full, other builds in between), so the base's own times are slower than step 2's table: only each pair is
compared. Drawing and Realistic: two pairs of two runs (four runs each); Diagram and Medium: one pair of two runs; medians.
The graphics process is the GPU process's main thread per frame in a trace; the triangles are those of the plain draws (the
instanced ones apart).

| Orbiting the stress tower, base → now | Drawing | Diagram | Medium | Realistic |
|---|---|---|---|---|
| Frame interval p50 (p95), ms, reset pose | 6.5 (8.0) → 4.1 (5.3) | 8.9 (18.2) → 7.4 (24.0) | 14.5 (122) → 10.6 (108) | 17.1 (95) → 8.8 (99) |
| Frame interval p50 (p95), ms, close pose | 6.2 (8.2) → 4.5 (8.9) | 9.6 (29.6) → 8.2 (31.1) | 12.6 (151) → 7.5 (154) | 17.6 (123) → 12.6 (98) |
| Main thread of a frame (`draw`), p50, ms, reset / close | 4.6 / 4.4 → 2.2 / 2.4 | 6.2 / 7.0 → 3.9 / 4.7 | 9.8 / 9.6 → 5.6 / 4.4 | 12.9 / 15.0 → 4.9 / 9.4 |
| Real draws, reset / close | 506 / 409 → 227 / 227 | 498 / 795 → 217 / 385 | 501 / 1,165 → 252 / 545 | 1,051 / 1,615 → 495 / 810 |
| Graphics process, ms a frame, reset pose | 6.1 → 4.4 | 8.7 → 7.8 | 17.7 → 14.2 | 21.0 → 15.9 |
| GPU time of a frame (timer query), ms, close pose | 3.6 → 2.7 | 5.8 → 5.1 | 12.9 → 11.0 | 33.7 → 25.4 |
| Triangles of the plain draws, close pose | 282k → 346k | 600k → 662k | 916k → 968k | 1.18 M → 1.33 M |

The close pose draws a tenth to a quarter more triangles (the pools cull by their cell, and their slots' room), yet every
display is faster there too: the draws halve and the GPU time falls. Merging every chunk of the tower into one pool per
material and kind (43 pools; measured as a variant) was a little faster still in Drawing (3.9 ms reset and close) but slower in
Realistic's close pose (13.6 against 12.6 ms; its main thread 11.8 against 9.4 ms), its shadow cascades drawing the whole tower
each, and it would draw a whole city at every close view; the pool cell stays 24 m by 96 m. The still frame after a drag is
the same or faster (Medium 34 → 20 ms, the median of seven; Diagram 22 → 10 ms), and the still pictures, before and after a drag
in every display and in the close pose, differ from the base build's only in the performance panel's numbers (at most 0.27 %
of pixels faintly). The render guard passes its 42 cases.

An edit (a wall of the tower moved 5 cm and back, three times, in two runs per build): the merge's time on the page per edit
was 710 ms on the base (median of 11; 500–1,160) and 580 ms now (median of 12; 490–920, and one of 2.9 s, an edit whose frames
stalled for 3 s as one of the base's did), from the view's new object to the merged drawing settled 5.0 s and 4.6 s (mostly the
merge's own waits, SETTLE_MS and the slices); the engine's command itself took 3–44 s on that loaded machine.
An edit still merges only the chunks its rebuilt elements fall in; writing them into their slots costs about what making their
meshes did.

The scale guard (perf-guard.mjs) now draws 194 / 367 / 390 / 591 real draws in its turning frames (461 / 865 / 878 / 1,346 on
main); the budgets are 240 / 450 / 470 / 720.

What remains: Realistic's uniform arrays (probes, lights) uploaded at every draw, the next item; Medium's still frame switching
the occlusion's normal material between instanced and plain draws at each shape (step 2); the merged drawing's
`throughFrame`, which walks the scene each frame for the glass's blockers (about 0.4 ms on the tower), and its state comparison
every second (`check`, a walk of every element: the p95 of a turn); Realistic's close pose is now bound by its GPU time
(shadow cascades and probes over a million triangles).

## Orbiting, step 4: arrays sent once, shadows kept while moving, the states looked at a share a frame (decision 3667, 16.12.2026)

Step 3 left four things on the list: the realistic view's uniform arrays sent at every draw, the occlusion's normals switching
their one material between instanced and plain draws in Medium's still frame, the merged drawing's walk of the scene for the
glass's blockers on every frame (`throughFrame`, about 0.4 ms), and its comparison of every element's state once a second
(`check`, a frame of 15–30 ms each second: the slow tail of a turn).

Measuring first changed the picture of the first item. A frame's real draws, counted per framebuffer, showed where Realistic's
second set of draws comes from: not the sun's cascades but three's transmission pass (the glass lets light through in
Realistic: every opaque object drawn again into the texture the glass refracts, every frame, about 230 draws at either pose).
The cascades were drawn again only at the close pose, but there on every moving frame (about 330 draws, and 300 in Medium): the
sharp cascade follows the point looked at, which an orbit about the point under the cursor moves on each frame, and the levels
of detail change on most frames that close, each change drawing every shadow map again. Each cascade is already culled by its own
frustum (three's shadow pass, `NestedSunShadow._frustums`) and the depth material's instanced variant already comes once a pass
(step 2's group), so neither needed work.

**Uniform arrays** (`uniformArrays.ts`). three sends a material's uniforms at each draw that changes the material or program,
arrays without looking at what the program holds (it keeps a copy for single values only). GL keeps uniforms per program, so
after each frame the renderer's new programs have their shared arrays (the probes' `probeA`–`probeD`, the lamps' boxes and the
bounced light's room table, three's light probe grids) given a setter that compares the values with those it last sent that
program, as three does for single values. Values that change are sent as before, so every draw reads what it read before. On the
tower: 476 → 452 uniform calls and 9,770 → 8,810 floats a moving frame in Realistic (few of its materials are glossy, and it has
no lamps): a small saving here, larger on a model of glossy floors and lit rooms.

**Shadows while moving** (`Viewport3D.tsx`, `sunCascades.ts` `cameraOnlyRefit`). With *Effects while moving* on Automatic, a
moving frame keeps the shadow maps drawn when still: a refit of the cascades that only follows the camera (the same sun and map
size) waits, and so does a redraw for a level of detail changed; the still frame fits and draws them (`fitOwed`, `shadowsOwed`
owe it, as the bakes do). The coarse cascade reaches eight times as far as the sharp one, so the shadows stay while moving,
coarser where the sharp one has not followed yet; a small far element that came or went casts its shadow as it did until the
camera stops. Off keeps drawing them on every frame as before. The single map (Drawing, Diagram, a weak chip) is unchanged: it
has no coarse map to fall back on.

**The occlusion's normals** (`render3d.ts`). The pass draws the scene with one material in place of each object's; three sorts
by the objects' own materials, so instanced and plain draws alternated and three looked the material's program up again at each
change. The groups of instanced draws (`userData.instances`) are given a later render order for this pass only (three sorts by
the nearest group's order first) and their orders put back after it: the pass now changes program twice (5 → 2 on the tower).

**The state comparison** (`merged3d.ts` `sweep`). The look once a second is now spread: each frame looks at a share of the
records by the time since the last frame (paced to go round in three quarters of a second, a frame's share counted at most 33 ms;
the still frame after a move takes none), each record looked at as `check` does. A round not done within a second (frames slower
than 33 ms, or a pause) ends in a whole look, as before, so every record is still looked at within a second of the last look on
any frame; a change announced by `stale` is looked at on the next frame, whole, as before. Every change it caught is caught.

**The glass's blockers** (`merged3d.ts` `throughFrame`). While only the camera moves, what blocked the glass on the last walk
still blocks it: the walk is made again after any change (`stale`, an element added, gone, out of or back into its batches, the
batches made again), when the scene's own children change, and on every still frame.

Measured as steps 1–3 were (M1 Max, Chrome 159 on Metal, vsync off, canvas 1886 × 1247, a production build, a Release engine, a
real 500 Hz drag of 3 s, *Effects while moving* Automatic, resolution while moving off), from the reset pose and from the close
one, base (step 3, e70498949) and this build one right after the other per display, three runs each and a traced fourth, each
started with the 1-minute load under 9 (5.4–8.3 at the starts; it rose to 22 during Realistic's base runs, whose times are
therefore a little high). p99 and the longest frame from a second set of runs (Drawing, Diagram, Medium: three runs a build).

| Orbiting the stress tower, base → now | Drawing | Diagram | Medium | Realistic |
|---|---|---|---|---|
| Frame interval p50 (p95), ms, reset pose | 4.4 (5.7) → 4.5 (6.1) | 5.1 (7.2) → 5.4 (7.2) | 7.1 (32.7) → 5.5 (10.1) | 6.2 (21.5) → 6.0 (10.7) |
| Frame interval p50 (p95), ms, close pose | 4.1 (5.1) → 4.1 (5.2) | 5.1 (9.4) → 5.4 (10.6) | 12.0 (25.8) → 6.5 (26.1) | 12.6 (27.0) → 12.1 (25.1) |
| Second set, p50 (p95) [p99], reset pose | 4.0 (5.3) [6.1] → 3.9 (5.1) [5.9] | 4.7 (6.0) [7.7] → 4.6 (5.9) [6.5] | 4.8 (6.1) [7.2] → 5.0 (6.3) [7.2] | p99 69.6 → 12.9 (first set) |
| Second set, p50 (p95) [p99], close pose | 4.0 (4.9) [5.5] → 3.7 (4.5) [5.1] | 4.6 (5.6) [6.4] → 4.6 (5.7) [6.7] | 5.5 (11.8) [16.2] → 4.8 (10.4) [12.7] | p99 35.8 → 30.0 (first set) |
| Frames over 20 ms in a 3 s drag, reset / close | 4 / 4 → 2 / 2 | 4 / 4 → 2 / 2 | 4 / 4 → 2 / 2 | 18 / 31 → 2 / 28 |
| Longest frame interval, ms, reset pose | 33 → 32 | 74 → 33 | 35 → 38 | 175 → 46 |
| Main thread of a frame (`draw`), p50, ms, reset / close | 2.5 / 2.3 → 2.3 / 2.2 | 2.8 / 3.1 → 3.0 / 3.1 | 4.8 / 9.9 → 3.1 / 4.4 | 3.6 / 10.6 → 3.6 / 10.2 |
| The still frame's `draw` after the drag, ms, reset / close | 2.8 / 2.8 → 2.7 / 2.9 | 4.0 / 3.6 → 4.7 / 4.1 | 6.4 / 3.8 → 4.3 / 4.0 (second set 3.4 / 3.8 → 3.8 / 4.2) | 8.6 / 3.1 → 3.5 / 3.9 |
| Real draws, reset / close | 227 / 227 → 227 / 227 | 225 / 371 → 225 / 368 | 213 / 567 → 230 / 231 | 465 / 796 → 462 / 463 |
| Graphics process, ms a frame, reset pose | 4.7 → 4.8 | 4.8 → 5.0 | 2.3 → 2.8 | 6.9 → 4.4 |
| GPU time of a frame (timer query), ms, close pose | 4.6 → 4.7 | 8.3 → 9.3 | 22.4 → 20.0 | 22.6 → 21.5 |

The two sets disagree in Medium (the first set's base was slower than the second's: the machine was shared), so only each pair
is compared. What holds in both: the frames over 20 ms halve (the two left are a drag's first frames), the longest frame of a
Realistic turn falls from 175 to 46 ms, Medium's and Realistic's close pose draw about half (the shadow maps no longer drawn on
each moving frame: Medium's close turn 12.0 → 6.5 and 5.5 → 4.8 ms), and Realistic's p95 at the reset pose halves. Realistic's
close pose barely moves (12.6 → 12.1 ms): its GPU time is the transmission pass's and the main pass's shading, not the shadows'.
Diagram and Drawing are unchanged within the runs' spread (Diagram's first set 0.3 ms slower, its second 0.1 ms faster). The
still frame after the drag is the same within the spread, a little slower at the close pose in Medium and Realistic (0.4–0.8 ms:
it now draws the shadow maps the moving frames kept); the occlusion's normals changing program twice instead of five times is
not measurable there.

Still pictures (the reset pose before and after the drag, and the close pose) differ from the base build's only in the
performance panel's numbers and the occlusion's noise: in Realistic 0.55 % (reset) and 1.2 % (close) of pixels by more than 2 of
255, 0.07–0.09 % by more than 8 and 0.02–0.04 % by more than 16, which is what the base build differs from itself between two
runs (0.54–0.58 %, 1.21 %; 0.07–0.10 %; 0.03–0.06 %). The render guard passes its 42 cases; the scale guard passes (its turning
frames keep every effect, so its draws are the same: 194 / 367 / 390 / 591).

What remains: Realistic's close pose is GPU-bound by the transmission pass (every opaque object shaded twice, into a multisampled
half-float target with its mipmaps, every frame while glass is in view): a lower `transmissionResolutionScale` while moving, or
the pass skipped for glass far off, is the next gain there; the single shadow map (Diagram) is still fitted again on moving
frames at the close pose (about 145 draws); the state look's total work is the same as before, only spread.

## Large curved models: what a build works out again, kept (decision 3957, 19.12.2026)

The Hagia Sophia massing (62 elements, 274,000 triangles, Studio solids of up to 77,000) took 137 s to build and 10–12 s for a
snapshot, an open or a column moved: the seams tried every face against every neighbour's face, each script read rebuilt the
whole model, and the cuts, the Studio steps and the cutters' envelopes were done again at every revision. Seams by a grid and
kept with the part, `Flush.Move` by normals, booleans and Studio steps kept by the content of what went in, the cutters' list
kept across revisions, and `doc.nodes` for scripts' reads; every output the same bit for bit. Measured and described in
docs/plan-boolean-cache.md.

## References too few to pool (forum topic 391, post 11, decision 4088, 19.12.2026)

Alex's next file (`test.lapin`, 2.6 MB, Lapin 0.1.3507, a RTX 4060 laptop on ANGLE/Direct3D 11) still drew 13.7–14.3k draw calls a
frame in Drawing/Edges at 8–10 fps, CPU-bound: forcing the RTX changed nothing, the engine idled, and the performance status's
"GPU ms" read 53–59 on either chip. Edges off took the draws to 7.1k and the CPU from 81.7 to 57.4 ms, which he fitted as about
31 ms fixed plus 3.7 ms per thousand draws; the edges looked per element.

### What it was

Reproduced on the M1 Max (Chrome on Metal, Release engine, canvas 926 × 707, `perf-3d-view.mjs --project test.lapin --gpu`):
13,750 draws, and a probe counting `renderBufferDirect` by object (`window.__lapinRenderer`, development only) put 13,154 of
them under the scene's `instances` group, not the merged drawing. The engine sends 860 of the file's elements as references
of a shared mesh (`RenderInstance` without `element`: Studio railings, coverings, proxies, walls, roofs, slabs, a few windows),
and **each of those 860 meshes is used by fewer than four elements, nearly all by one** (6,599 parts: 4,774 for 300 railings). The
instance layer (`instancing.ts`, made for an IFC file's thousands of repeats of one shape) draws each part of a mesh as an
InstancedMesh, its edges as instanced lines and a faded copy beside them, whatever the number of instances: 6,599 solid draws
and 6,599 edge draws each holding one instance, 6,600 materials, and about 20,000 objects that three walked, multiplied and sorted
every frame (`projectObject`, `updateMatrixWorld`, `getNormalMatrix`, `setProgram`, `bindVertexArray`: the profile's top). That
walk of objects that drew whether or not their edges did was Alex's fixed part, and the edges that "stay per element" were these
instanced lines; the merged drawing never saw any of it (the HUD's "Elements" counted 3,350 of the file's 4,210, the references
apart).

### What changed

A reference whose mesh fewer than `POOL_FROM` (4) references share is drawn as a copy (`engine/instances.ts`: `referenceUses`,
counted once per render map; `pooled`; `drawnAsCopy`): an element of its own whose objects are the mesh's geometries, placed by
its matrix (copies3d.ts, decision 2407; `copyShown` marks its item a copy). The merged drawing then takes it as any element:
merged per chunk into the pools by material and kind (faces and edges alike, one draw per pool), or drawn as merged instances from
INSTANCE_FROM elements. From four references the instance layer keeps a mesh, where one instanced draw per part is the cheapest.
A mesh crossing the line (an edit adding or removing a reference) moves its references between the two at the next render map
(`InstanceLayer.sync` lets go of a reference no longer pooled even when its item is the same). Picking, hover and selection,
hide and isolate, Visibility/Graphics, the section box, the layers mode, the distance levels, the walker and the path tracer see
these elements as they see every copy.

| Alex's file (M1 Max, Metal), base → now | draws | triangles | lines | frame, main thread ms | fps |
|---|---|---|---|---|---|
| Drawing, Edges | 13,750 → 170 | 324,540 → 331,748 | 166,308 → 184,109 | 62.1 → 1.8 | 27.3 → 60 (the display's) |
| Drawing, Shaded | 7,147 → 157 | 324,540 → 331,748 | 6,512 → 6,512 | 38.7 → 1.8 | 39.3 → 60 |
| Diagram, Edges | 27,006 → 228 | 952,273 → 661,039 | 166,308 → 184,109 | 100.6 → 2.5 | 17.6 → 60 |
| Medium, Edges | 20,397 → 305 | 638,636 → 659,116 | 166,308 → 184,109 | 98.1 → 2.6 | 17.6 → 60 |
| Medium, Shaded | 26,977 → 290 | 1,118,974 → 658,284 | 6,512 → 6,512 | 94.1 → 2.5 | 18.7 → 60 |
| Realistic, Edges | 33,288 → 482 | 952,812 → 989,412 | 332,372 → 369,150 | 133.8 → 2.9 | 13.3 → 60 |

(Effects while moving off, 40 turning frames from the fitted pose. A few more triangles and lines: the merged drawing draws a part
of up to 60,000 triangles at its finest level, where the instance layer drew a heavy part's coarser copy far away. Diagram and
Medium drew the instance layer's meshes in their extra passes too.) The performance status on the same runs: CPU 56.3 → 1.4 ms,
GPU 7.1 → 1.0 ms in Edges; the page's JS heap 437 → 261 MB. In the profile of the turning frames three's own work is gone
(`renderBufferDirect` 362 → 13 ms, `projectObject` 314 → 4, `updateMatrixWorld` 214 → 5 over the run); what is left a frame is
about 2 ms, most of it the browser's own `(program)` time.

The picture: the same but where the user's flat site zones (yellow and green coverings) lie in the plane of the grey roads
under them. Which of two faces in one plane wins is decided by the order they are drawn in (three's sort and, inside a pool, the
order of the triangles), so there the speckles of the tie fall differently (0.8 % of the pixels of the fitted view by more than 2
of 255; the base build's merged and unmerged pictures differ by 0.15 % over the same zones).

### GPU ms

The timer (`perfProbe.ts`, EXT_disjoint_timer_query_webgl2) brackets the frame's drawing: the graphics chip's clock from the first
command to the last, the time it waits for the commands between included. On the M1 (ANGLE on Metal) it read 7 ms against 56 ms of
CPU on the base build: the chip's own work. On Alex's laptop (ANGLE on Direct3D 11) the GPU process translates each of 14,000 draws
before the chip sees it, and the chip waits for them, so the timer read about as long as sending them took (55 against 82 ms): an
honest clock, but not the chip's work. The HUD's GPU ms row now says so in its tooltip (`GPU_MS_NOTE`, every language).

### Tests and guards

`referencesMerged.test.ts`: the counts per mesh, pooled from POOL_FROM and a copy below; the instance layer taking a mesh's
references at the fourth and letting them go at the third (the same items); a reference shown as a copy marked one; forty railings,
each its own mesh of eight parts, merged into one draw of faces and one of edges, one lit and drawn as itself while the others stay
merged. `instancing.test.ts` keeps testing the layer's own work with `poolFrom = 1`. The scale guard passes (194 / 367 / 390 / 591
draws; its stress tower has no references); a first run on the loaded machine read 95.7 MB sent to open (the engine's, unchanged),
48.2 MB on main's interface and on this branch's when run again. The render guard passes its 42 cases on its own block (a page
lost once in a Realistic case under SwiftShader, which passed when run again). Run on Alex's file, its merge pair (every element
drawn as itself against merged, levels off) is over the near tolerance in the whole views (0.14–0.30 % of pixels, blocks up to 34):
the references now go through both pictures, and the pixels that differ are the coplanar site zones above, the case its far
tolerance already names (which face of one plane wins follows the order of the draws). On main the same cases pass, the
references drawing the same way, through the instance layer, in both pictures.

### Left

- On Windows the check is Alex's: by his fit, 170 draws should leave little of the 82 ms.
- An IFC file whose shapes repeat four times or more stays in the instance layer, two draws a part per mesh; a mesh of many parts
  repeated a few times (four Studio railings) could still be cheaper merged. The line could follow the parts as well as the count.
- The coplanar site zones fight in depth whatever draws them; a small polygon offset per covering above what it lies on would be the
  engine's or the model's to give.
