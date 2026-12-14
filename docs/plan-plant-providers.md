# Plan: plant providers (realistic plants from a store extension)

Status: **S1 built** (14.12.2026, decisions 3451–3452): the open hook, SDK 1.5. **S2 built** (decision 3454): generation off the main thread, the cache, the memory cap. **S3 built** (decision 3455): budgets by profile. S4–S6 proposed. Asked for by Ionuț after the TreeGen spike; his answers of 14.12.2026 are in §3, his answers to the open questions in §6 (decision 3453).

## 1. The goal

The realistic view's plants are grown by Lapin's own generator (`ui/src/viewport/vegetation.ts`): a few prototypes per kind and size, alpha-cut leaf cards from one atlas, tinted by the species' colour. They are light and they instance well, but up close they read as stylised. A library made for realistic trees (TreeGen Studio, `threejs-tree-gen`, MIT) draws real species (a lime, a Scots pine, a silver birch) with their own bark and leaf pictures.

Lapin stays MIT and light, and the library moves fast, so it comes as a **store extension** that plugs into an **open hook** in Lapin (the hook in this repo, the library in the extension). The rest of Lapin stays as it is: the model, its plans, sections, quantities and exports keep the plantings' own bodies (`Plantings.Body`), and a project opened without the extension still draws its plants with Lapin's own generator.

## 2. What the spike found

The spike is in `~/Documents/GitHub/_wt/treegen-spike` (branch `spike/treegen`, uncommitted, never pushed): `ui/src/viewport/treegenSpike.ts`, its changes to `vegetation3d.ts` and `Viewport3D.tsx`, TreeGen 2.13.0 vendored in `ui/src/vendor/treegen`, the measurements in `.spike-treegen/` (`out-syn.json`, `out-garden.json`, `out-smoke.json`, `node-bench.json`, `map-plantings.txt`, `map-crops.txt`, screenshots in `shots/`). Apple M1 Max, Chrome (ANGLE Metal).

**What SDK 1.2 could not do.** `addPlantKind` hands a plug-in a height, a crown and a random source, and draws what it grows with Lapin's leaf atlas or plain vertex colours. An extension cannot bring its own geometry and materials through it. The spike had to patch `vegetation3d.ts` itself.

**Generation.** One tree takes 0.4–1.7 s at full detail in Node (`node-bench.json`: a lime 1.2 s and 161k triangles, a birch 1.0 s, a Norway maple 1.7 s, a spruce 0.4 s), and 0.15–0.4 s per tree in the browser at the profiles used. TreeGen's own levels of detail cost little on top (5–30 ms). The same species and seed always give the same mesh and pictures (`sameMesh`, `sameMaps`), and another seed gives another tree. So prototypes can be cached by version, species and seed. Generation must not run on the main thread during a frame.

**Triangles and GPU time** (the detailed vegetation's triangles; GPU frame p50):

| Scene | Lapin | TreeGen Mobile | TreeGen Game | TreeGen Full |
|---|---|---|---|---|
| 50 trees | 142k, 10.3 ms | 313k, 18.1 ms | 1.22M, 14.3 ms | 2.52M, 19.9 ms |
| 500 trees | 573k, 11.9 ms | 2.09M, 13.3 ms | 3.72M, 18.2 ms | 4.60M, 17.8 ms |
| 5000 trees | 1.44M, 14.2 ms | 14.7M, 27.9 ms | 19.3M, 28.7 ms | 25.0M, 27.9 ms |
| garden-farm-test (2702 plants) | 76k, 12.0 ms | 101k, 12.6 ms | 214k, 13.0 ms | 554k, 17.5 ms |

The main thread stayed light throughout (CPU p95 ≤ 2.8 ms a frame). What limits large sites is the far trees: TreeGen's lowest mesh level is still thousands of triangles where Lapin's far cards are a few dozen.

**Pictures and memory.** Each tree carries its own pictures: 7.3 MB at 512² (bark and leaves, ORM-packed). 50 trees with 4 seeds per species used 168 MB of textures and a 517 MB heap, against Lapin's 5.7 MB and 99 MB. At 256² the 500-tree scene fell from 191 MB to 48 MB of textures and its generation from 7.4 s to 3.8 s in total. With **unique trees** (every plant its own seed), 150 trees took 49 s to settle, 1.2 GB of textures and a 3.2 GB heap. Instancing a few seeds per species is therefore required.

**Lighting.** TreeGen copies three's `lights_fragment_begin` chunk when its module loads and edits the copy. Lapin installs its own additions into that chunk later (`roomLight3d.ts`: lamps kept to their rooms, the bounced light) and reads `lapinSkyKeep` in `lights_fragment_end`. TreeGen's leaf shader therefore failed to compile ("'lapinSkyKeep' : undeclared identifier"). The spike worked around it by reading the chunk lazily in TreeGen's code.

**The path tracer** drew TreeGen's materials black. They are metalness 1 with an ORM map whose channels the tracer does not read the same way, and the leaves are shader-patched.

**Impostors.** TreeGen's depth impostors (2 triangles for a far tree) brought 5000 trees from 19.3M to 2.4M triangles (GPU 18.0 ms), but they drew near-black under Lapin's lighting, and baking them cost GPU memory (409–513 MB).

**Species.** Of Lapin's 27 planting species, 16 match a TreeGen species exactly by botanical name, 7 by genus, 1 by common name, and 3 have no match (the generic fruit tree, the lawn, sea buckthorn). Of the garden's crops, 46 match exactly, 10 by genus, 2 by name and 16 have none. TreeGen's catalogue holds 683 trees, 181 shrubs, 93 grasses, 92 flowers, 51 succulents and more.

**Licences.** TreeGen is MIT. Two of its data files, `country-ranges.js` and `brazil-domains.js` (species ranges by region), are CC BY.

The spike passed `pnpm perf:guard`.

## 3. The user's decisions (Ionuț, 14.12.2026)

- (a) TreeGen comes as a **store extension** through an **open hook** in Lapin. The hook is MIT in this repo; TreeGen is never vendored here.
- (b) TreeGen's CC BY data files (`country-ranges.js`, `brazil-domains.js`) are **replaced by stubs** in the extension, so it does not need to carry their attribution.
- (c) The default profile is **Mobile**, with 256² pictures. **Game** is an option.
- (d) **4 seeds per species.**
- (e) Trees in **Lapin's own view first**. The Twinmotion/D5 GLB (`docs/plan-render-bridge.md`) comes later.
- (f) The extension **pins TreeGen's version** only when it is packaged, once TreeGen's releases slow down.
- (g) A later stage adds **TreeGen's catalogue to Lapin's planting library**: species are chosen from their catalogue and searched by name, region and type. Each project stores its own copy of the species (name, Latin name, type, height, crown, colour), as `Plantings.Species` already does (`engine/src/Modules/Civil/Lapin.Civil/Plantings.cs`). A project opened without the extension still draws correctly in plan, in section and in quantities, and in 3D it falls back to Lapin's own generator.

## 4. The hook (SDK 1.5, `ui/src/viewport/plantProviders.ts`)

```ts
import { addPlantProvider, setPlantProfile, plantProfile } from '@lapin/sdk';

const remove = addPlantProvider({
  id: 'treegen',                               // unique among providers
  seeds: 4,                                    // prototypes per species (1–16, default 4)
  accepts: (species) => !!mapToTreeGen(species),   // asked once per species
  prototype: async ({ species, seed, index, profile, signal }) => ({
    up: 'y',                                   // its geometry is Y up: Lapin turns it Z up
    fit: 'height',                             // scaled to the species' height, its foot at the origin (default)
    ownColour: true,                           // its pictures carry the colour: no species tint
    levels: [                                  // near, middle (optional: = near), far (optional: = Lapin's far cards)
      { parts: [
        { geometry: leaves, material: leafMat, role: 'leaves', depthMaterial, distanceMaterial, tracerMaterial },
        { geometry: bark, material: barkMat, role: 'wood' },
      ] },
      { parts: [/* a lighter copy */] },
    ],
  }),
  dispose: () => { /* free its workers and caches */ },
});
// later: remove();  → Lapin's own plants again, everything the provider gave disposed
```

**What the provider gets.** The species as the project holds it: name, Latin name and type (tree, bush, grass) when known, Lapin's kind, colour, height and crown. `civil.plantInstances` now sends `latin` and `type` too. It also gets the prototype's seed (stable for the species and index), its index among the species' seeds, the profile (`mobile` by default, `game`), and an `AbortSignal` that fires when the answer is no longer wanted.

**Asynchronous.** A plant is drawn with Lapin's own prototype first. The provider's prototype is requested in the background, one at a time with a task between requests, so a generator on the main thread never holds a frame for more than one prototype. Once ready, it is swapped in: the vegetation layer is told and the view is drawn again. A slow, failing or absent provider never blocks a frame or the opening of a model. A rejected or invalid answer leaves Lapin's own prototype in place, with one console warning.

**Instancing.** Each plant takes one of its species' `seeds` prototypes, chosen by its own seed. It is turned, scaled and placed by Lapin exactly as Lapin's own plants are. There is one `InstancedMesh` per prototype, level and part, so a site of thousands of plants stays a few dozen draw calls. Nothing searches through the elements, and the layer's triangle budget (`chooseLevels`) counts the provider's levels too.

**Levels.** The provider supplies the near level. A missing middle level reuses the near one. A missing far level falls back to Lapin's own far cards, which cost a few dozen triangles and are lit the way Lapin lights them.

**Colour.** Leaves are tinted by the species' colour and the plant's own tint, and wood by Lapin's bark colour, as for Lapin's own plants. A prototype with `ownColour` is drawn in its own materials' colours, and only the selection's tint is applied.

**Lighting** (`roomLight3d.ts`). Every material a provider returns is adopted (`adoptLighting`). Lapin's hook runs after the material's own `onBeforeCompile` (and keeps running even when the library assigns another hook later, as TreeGen's wind does). If the shader holds a copy of three's light loop instead of the `#include`, the copy gets Lapin's additions (`patchLightsBegin`, the same function that patches three's chunk). The material keeps its own program cache key, marked, so two adopted materials never share a program. `lights_fragment_end` now reads `lapinSkyKeep` only where Lapin's loop defined `LAPIN_LIGHTS`. A library's copy that is not adopted, or that cannot be patched, therefore still compiles: its lamps are then not kept to their rooms and it gets no bounced light.

**The path tracer.** A part may give its own `tracerMaterial`. Without one, Lapin makes a plain stand-in (`tracerMaterialOf`): the material's colour and picture, roughness 0.9, never metal, leaves alpha-cut at 0.5, both sides drawn. The tracer draws one level finer than the live view, as for Lapin's own plants.

**Ownership and disposal.** What a provider returns belongs to Lapin from then on. When the provider is removed (the function `addPlantProvider` returned), its meshes leave every view at once. Every geometry, material, picture and stand-in it gave is disposed, its `dispose` is called, and the plants are drawn by Lapin's own generator again. Changing the profile (`setPlantProfile`) disposes the prototypes and requests them again in the new profile.

**Not mergeable, by design.** Vegetation is not made of elements: it is instanced, as Lapin's own plants are (the plantings' bodies stay in the scene, unseen but picked). No `MergeWhy` reason is needed.

**For developers.** In a development build, `localStorage['lapin.dev.plantProvider'] = '1'` turns on a demo provider (`ui/src/viewport/plantProviderDemo.ts`). It draws lollipop trees for broadleaf and fruit trees, each 0.7 s late, Y up, with a crown material that copies the light loop and is metal. `__lapinDemoPlants()` removes it. It is imported only under `import.meta.env.DEV`, so no build carries it.

## 5. Stages

- **S1, the open hook. Built (decision 3452).** It covers `addPlantProvider`, `plantProfile`, `setPlantProfile` (SDK 1.5), the asynchronous swap, instancing per species and seed, the lighting adoption with its guard, the tracer stand-ins, disposal, `latin` and `type` in `civil.plantInstances`, the vitest suite (`plantProviders.test.ts`), the demo provider, and the SDK typings (`ui/extension-kit/sdk.d.ts`).
- **S2, a worker and a cache. Built (decision 3454).** A provider may answer with `generate` and `build` instead of `prototype`:
  - `generate(request)` returns the prototype as **plain data** (`ui/src/viewport/plantData.ts`, `PlantData`): levels of parts (a role, a geometry's attributes by three's names and its index, a material's name), materials with their pictures as RGBA8 pixels (albedo, normal, ORM in glTF's channels, with their own smaller copies if they have them) and plain parameters, and an `extra` for the provider. It is checked (`plantDataProblem`) before it is cached or drawn.
  - `plantWorker(make, size)` runs it in the provider's **own Web Worker** (a pool of `size`): the request goes without its signal, the answer comes back with its buffers transferred (the protocol is in `plantWorker.ts`), an aborted request tells the worker, and a failing worker is replaced and its requests rejected. Nothing generates on the main thread. Lapin asks a worker provider for up to `parallel` prototypes at once (2 by default, at most 8), a main-thread provider for one.
  - Lapin keeps the data in an **IndexedDB cache** (`plantCache.ts`, database `lapin-plants`, 768 MB, least recently used out first) keyed by provider id, `version`, species, seed and profile. Another version of the provider generates again; a project opened again reads its plants from the cache. `clearPlantCache(provider?)` empties it (an extension's settings).
  - `build(hydrated, request)` makes the provider's materials on the main thread from the data turned into three.js geometries and `DataTexture`s (`hydratePlantData`: cheap, no generation); without `build`, Lapin makes plain PBR materials (`standardPrototype`).
  - The pictures' copies in memory are let go of once the GPU has them (`freeAfterUpload`); their size is kept for the path tracer. When another renderer comes (the 3D view opened again: `attachPlantRenderer`), the prototypes whose pictures were let go of are asked for again, from the cache.
  - Every provider's prototypes together are held to a **memory cap** (`PLANT_MEMORY_CAP`: 256 MB in Mobile, 512 MB in Game, geometry and pictures counted). Past it, a species' further prototypes stay Lapin's, with one note in the console.
  - `plantProviderStats()` says what was generated, read from the cache, the bytes held and the time to the first swap.
  - The development demo runs in a worker with `localStorage['lapin.dev.plantProvider'] = 'worker'`.
  - **Measured** (the demo's worker, 700 ms a prototype, a synthetic 500-tree site, Chrome on an M1 Max): 16 prototypes generated in the worker in 11.2 s in total, the first swapped in 0.71 s after the view opened, the main thread at 1.1 ms a frame (CPU p50) throughout. Opened again from the cache, nothing was generated: the first swap came at 0.19 s, and the plants settled (the layer unchanged for 4 s) at 4.5 s against 15.8 s cold. Frame times stayed those of Lapin's own plants (GPU p50 10.8–11.1 ms, against 12.1 ms with Lapin's own). TreeGen's own numbers are in S4.
- **S3, far levels and budgets. Built (decision 3455).**
  - The far level stays **Lapin's own cards** (decision 3453); a provider may still give its own far level.
  - While a provider's prototypes are drawn, the live view's vegetation is held to a **budget by profile** (`PROFILE_TRIANGLES`, `vegetation.ts`): 1.6 million triangles in Mobile, Lapin's 2.4 million in Game. Lapin's own plants alone keep `LIVE_TRIANGLES`.
  - A provider's plant steps down at **its profile's sizes on screen** (`PROVIDER_PX`): Mobile as Lapin's own (110 and 26 px), Game later (180 and 34 px), since Game's near level is heavier.
  - `chooseLevels` takes those thresholds per plant and counts each plant's triangles at its provider's levels; a step that saves nothing (a provider's middle level that is its near one) is passed over to the far cards.
  - **Measured** with TreeGen (S4) on the spike's synthetic grids (Chrome, M1 Max, the view as the spike's script sets it):

    | Scene | Lapin's own | TreeGen Mobile, spike → S3 | TreeGen Game, spike → S3 |
    |---|---|---|---|
    | 500 trees | 573k, 12.1 ms | 2.09M, 13.3 ms → 1.63M, 13.9 ms | 3.72M, 18.2 ms → 2.46M, 14.7 ms |
    | 5000 trees | 1.44M, 14.5 ms | 14.7M, 27.9 ms → 2.36M, 15.0 ms | 19.3M, 28.7 ms → 3.18M, 14.5 ms |

    (the vegetation's triangles; GPU frame p50). The main thread stayed at 1.5–1.7 ms a frame (CPU p50). The far cards beyond the budget are what a large site shows from afar, as with Lapin's own plants.
- **S4, the extension package** in `../lapin-extensions` (a new extension module):
  - a vendored, pinned TreeGen `src/` (pinned when packaging, decision (f));
  - the shader patch made unnecessary by S1, kept only if a TreeGen chunk still clashes;
  - stubs in place of `country-ranges.js` and `brazil-domains.js` (decision (b));
  - the species map from Lapin's library to TreeGen's (by Latin name, then genus, then common name: §2), with a small interface to choose the profile (Mobile / Game) and to see or override the map;
  - a `NOTICE` carrying TreeGen's MIT notice.

  It is reviewed and published through the store as other extensions are.
- **S5, TreeGen's catalogue in the planting library** (decision (g)). The planting dialog searches the extension's catalogue (683 trees, 181 shrubs, and more) by name, Latin name, region and type. A chosen species is copied into the project as a `Plantings.Species` (name, Latin name, type, height, crown, colour, and a reference to the provider's species), so plans, sections, schedules and quantities never need the extension. In 3D, a project without the extension falls back to Lapin's kind for that species (its `Family`). Engine work: a species' provider reference stored with it, and the catalogue served by the extension's interface half (no engine dependency on the extension).
- **S6 (optional), the render bridge's GLB.** Today the realistic GLB (`docs/plan-render-bridge.md`, `mesh.realistic` and `GltfWriter`) writes Lapin's own prototypes. This stage lets the interface send per-prototype geometry and materials (base colour, alpha-cut leaves, bark pictures) to `mesh.realistic`, and lets `GltfWriter` write them, so Twinmotion and D5 receive the provider's trees. It comes after decision (e) ("view first").

## 6. The open questions, answered (Ionuț, 14.12.2026, decision 3453)

- In S3, the far level: **Lapin's own cards are kept** now. A lit impostor comes later, and only if the difference shows.
- In S4, the garden's crops: **the extension also takes the garden's crops that have an exact TreeGen match** (by botanical name). The others stay on Lapin's generator (the garden's own kinds).
- In S5, a project that uses TreeGen species, opened without the extension: **Lapin shows a short notice that links to the store.**
