# Extension modules: plan

The user decided (26.11.2026) that the planning work of this round (the location-based schedule, level of effort and ALAP, the PBS tools, procurement chains and cash flow; the unmerged branches `feat/plan-lbs`, `feat/plan-loe-alap`, `feat/plan-pbs`, `feat/plan-procurement` and `feat/plan-cashflow`) ships as an **extension** in Lapin Extensions. It is free for now (price 0), under its **own licence**, and written with Yoram Mass PhD (his credit waits on his answer). Today the store takes content packs and Python scripts only. Kinds 3 (JS interface plug-ins) and 4 (C# modules) are still "to be built" (`docs/plan-extensions.md` §4, §11, §12.8). This plan builds them, as one kind: an **extension module**, with an engine half, an interface half, or both.

Status: **proposed**. Nothing here is built yet.

## 1. What an extension module is

### 1.1 The package (`.lapinext`, a zip)

```
manifest.json            the catalogue's manifest (kind "module"), the same file as in lapin-extensions/extensions/<id>/
module.json              the engine module's manifest, as today plus "contract" (§1.3)
engine/<assembly>.dll    managed assemblies only (any CPU); its own NuGet dependencies beside it
engine/Lapin.catalogue.json   (embedded in the assembly in practice: CommandCatalogue.ModuleResource)
ui/plugin.js             one ES module, nothing outside it imported except the host's shared libraries (§3.2)
ui/plugin.css            optional
ui/i18n/<lang>.json      the phrase tables, one per language of ui/src/i18n
LICENSE.txt              the licence text (shown at install, §5)
tools/<rid>/<name>       its own programs, native (decision 1011, contract 1.2): only the names its manifest lists in `tools`
FILES.sha256             every other file's SHA-256 and size
```

- The store's signature stays as it is (`package.signature` over id, version, SHA-256 and size of the zip; `ui/src/platform/extensions/signature.ts`, `lapin-extensions/tools/sign.mjs`). `FILES.sha256` is inside the signed zip. It lets the engine check the unpacked files on every start without keeping the zip open (§2.1).
- Native libraries (`.dylib`, `.so`, a native `.dll`) are **refused** in stage 2. The validator reads each `.dll`'s PE header for a CLI header. The reasons are in §2.4.
- **Tools, the one exception (decision 1011, 03.12.2026, contract 1.2).** An extension may carry programs of its own, run as separate processes and never loaded into the engine: Revit import (a local development bench only, never published: decision 1095) carries a pinned rvt-rs (decision 1007). They sit at `tools/<rid>/<name>` (`<name>.exe` under `win-…`; rids `osx-arm64`, `osx-x64`, `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`), each name listed in the manifest's `tools` (plain names, at most 16), and the manifest asks for the permission `process` beside `full`. `ExtensionPackage.Check` refuses anything else under `tools/` and native code anywhere else, as before. The engine half finds its tool with `ExtensionTools.Find(moduleId, name)`: the path for this computer's platform, its bytes checked against the package's `FILES.sha256` at every ask (a tool changed after the start is never run), marked executable; in the developer mode (decision 1006) it is written from the checked bytes to `<temp>/lapin-extension-tools/<id>/<version>/<sha>/`. The interface's `manifest.ts` checks `tools` the same way. Still to do: the catalogue's `tools/lapinext.mjs` and `lib.mjs` (they refuse native code today), and signing the tools with Lapin's Developer ID at publication on macOS (§2.4).
- Size: the 64 MB limit stays (`MAX_PACKAGE`, plan-extensions §9.8).

### 1.2 Where it is installed

`<user-dir>/extensions/<id>/<version>/`, unpacked, with `<user-dir>/extensions/modules.json` beside it: `{id, version, enabled, pendingRemoval?}` for each one. `<user-dir>` is the folder the shell passes as `--user-dir`, which is Tauri's `app_data_dir()` (`desktop/src-tauri/src/lib.rs`, `spawn_engine`). **The engine owns this file.** The extension list the interface keeps today (`lapin.extensions` in settings) is not enough here, because the engine must know what to load before any interface connects. One folder per version means an update unpacks next to the running version, and the switch happens at the next start.

### 1.3 Compatibility: a contract version (new)

There is no contract version today. `ILapinModule` (`engine/src/Platform/Lapin.Platform/Module.cs`) has only `SchemaVersion`, which versions the module's part of the project file. `ProductManifest.Extensions` (`Wire.cs`) exists but nothing reads it. Two versions are added:

- **Engine:** `Lapin.Platform.LapinContract { Major, Minor }`, starting at 1.0. Minor goes up when the platform's public surface gains something; Major goes up when a public type an extension may use changes or goes away. `module.json` gets `"contract": "1.x"`. The loader refuses a Major it does not have and a Minor newer than its own.
- **Interface:** `SDK_VERSION` in the new `@lapin/sdk` (§3.2), with the same rule. The manifest has `"sdk": "1.x"`.
- **Module-to-module APIs:** planning-plus uses `Lapin.Planning`'s public types (`Plan`, `Cpm`, `CpmResult`, `TaskElements`, `PlanningModule.Solve`, `ReadResolved`). Each open module that extensions may build on gets an `"api": N` in its `module.json`, raised when its public surface breaks. An extension's `module.json` says `"requires": {"planning": "^1", "cost": "^1"}`. A bare list `["planning"]` still means "any".
- The manifest's `lapin` range (`>=0.1.X`) stays, and both checks apply. Lapin's version is `0.1.<commit count>`, so a range alone does not show a break. The contract and api numbers do.

### 1.4 `requires`

`requires` is checked as `ModuleLoader.Load` checks it today ("Module „x” needs „y”, which the product does not have."). The difference: a failed check **disables the extension** with a notice in Extensions → Installed, and the engine still starts. planning-plus needs `planning` and `cost`, and through them `phases` and `architecture`. Editions without those (lapin-architecture, lapin-urban) show it as "needs Planning and Cost".

## 2. Engine loading

### 2.1 At start (desktop host)

`engine/src/Host/Lapin.Host/Program.cs` calls `ModuleLoader.Load(--modules-dir, product.Modules)`. A second step comes after it: `ExtensionLoader.Load(userDir, product, loadedModules)`. For each enabled entry in `modules.json` it:

1. Reads the stored manifest and checks its `package.signature` against the store keys. **The engine gets its own copy of `STORE_KEYS`** (today only the interface has them, in `ui/src/platform/extensions/keys.ts`). A test keeps the two lists equal, as `manifest.ts` and `tools/lib.mjs` are kept equal now. The engine verifies with .NET's Ed25519 if the target framework has it, otherwise with a port of the interface's RFC 8032 verifier. To check at S2.
2. Hashes every file against `FILES.sha256`. A wrong file disables the extension. Hashing a few MB is a few milliseconds.
3. Checks `contract`, the `api` requirements and `requires`.
4. Loads the assembly into **its own `AssemblyLoadContext`** (`ExtensionLoadContext`, not collectible). Its `Load(name)` returns the Default context's copy of any assembly the host or a product module has already loaded: `Lapin.Model`, `Lapin.Platform`, `Lapin.Planning` and the BCL. This keeps `ILapinModule` one type and works whatever version the extension was built against. Everything else is loaded from the extension's own folder. The extension's folder is **not** added to `ModuleLoader.SearchDirs`, so its private dependencies never reach other modules, and two extensions can carry different versions of the same NuGet package.
5. Runs `Register` against a **recording registry** and commits the recorded calls to the real `ModuleCatalog` only if `Register` returned without throwing. A `TypeLoadException` or `MissingMethodException` (an extension built against an API that has changed) then disables that one extension and the engine still starts. Today a module's `Register` writes straight into the catalog (`ModuleCatalog.cs`, `m.Register(new Registry(c, m.Id))`).

The collectible option was rejected. A module's delegates sit in the catalog, the session and its caches, so unloading would need all of them dropped. Install, update and uninstall therefore **take effect at the next start**. The shell can restart the engine and reload the window on request ("Restart Lapin now"); `run_engine` already restarts the engine.

Commands the extension registers are named under its id (`planning-plus.lbs`). They get one undo step each, `CommandEntry.Module`, and they are not in `EngineDispatcher.AllowedRemote`, so a shared session's guest cannot run them, an editor neither (decision 1005, 03.12.2026): `EngineDispatcher.ExtensionCommand` refuses a guest's `doc.execute` that names one, itself or as a batch's step ("Only the host can do that: it is an extension's command."), and `ModuleCatalog` wraps every command an extension registers so that its handler refuses a guest's call however it is reached (a table import's row, another command). A guest still edits what an extension made with the app's own commands (move, delete, properties) and reads its queries, except those it keeps with `HostOnly`. Its commands reach `session.catalogue` through the catalogue embedded in its assembly (`CommandCatalogue.ModuleResource`, which `OfModules` reads for every loaded module's assembly). That mechanism already serves premium modules. The extension's build runs `scripts/command-catalogue.mjs --root <its engine/src> --out …`.

### 2.2 Trimming, single-file, AOT

The desktop host is published untrimmed (`Lapin.Host.csproj`: `PublishTrimmed=false`, "Modules are found by reflection"), as a single file (`scripts/build-product.mjs`: `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`). It loads its own modules from a folder with `LoadFromAssemblyPath` already, so extension assemblies load the same way. The whole framework ships with it, so an extension can use any BCL or ASP.NET API. AOT is not used and must stay off while extension modules exist. Extensions target `net10.0` and reference the contract assemblies with `Private="false"`, as `../lapin-planning`'s `Lapin.PlanningPro.csproj` does.

### 2.3 The web edition

The browser engine (`engine/src/Host/Lapin.Browser`) is trimmed and builds its modules in (`scripts/product.mjs`, `engineModules`). Its `Resolving` hook loads assemblies from bytes for its lazy parts, but an extension would reach APIs the trimmer removed. **Extension modules with an engine half are desktop only** (`desktopOnly`, as Speckle is). In the browser, Extensions shows them with "Desktop app only" and no Install button, as for scripts. A project that holds their content opens in the browser as in any edition without the module (§4.4). Extensions with only an interface half could later run in the browser too; that is not in this plan.

### 2.4 macOS, Windows, Linux

- **macOS.** The bundle is signed with the hardened runtime (`build-product.mjs`: `hardenedRuntime: true, entitlements: 'entitlements.plist'`). `desktop/src-tauri/entitlements.plist` **already has** `com.apple.security.cs.allow-jit`, `allow-unsigned-executable-memory` and `disable-library-validation`; the last is there for manifold's native library, which the single-file host extracts. Managed assemblies are not covered by library validation in any case: the runtime reads them as data and JIT-compiles them, and code signing does not check them. **So a signed or unsigned managed extension loads in today's notarized app with no entitlement change.** Native libraries would load too, because library validation is off. That is why stage 2 refuses them: Lapin's own check (the store signature and `FILES.sha256`) would be the only gate, and a native library can do things the managed runtime cannot. Recommendation: keep the entitlements as they are (manifold needs them). If an extension ever needs a native library, the store signs it with Lapin's Developer ID at publication (`codesign`, on the Mac, like the updater key). Quarantine: the engine downloads files itself (`extensions.fetch`) and writes them; that does not set `com.apple.quarantine` the way a browser download does. To verify at S7 on a clean machine.
- **Windows.** No signing requirement for managed DLLs loaded by the process. To test at S7: Smart App Control and Defender with an unsigned extension DLL under `%APPDATA%`, the installer build and the portable zip.
- **Linux.** No checks. The AppImage mounts read-only, but extensions live in the user's data folder, so that does not matter. To test at S7 on the .deb, .rpm and AppImage.

## 3. Interface loading

### 3.1 When

Interface modules are compiled into the bundle (`virtual:lapin-modules`, `ui/vite.config.ts`), and `ui/src/platform/modules.ts` computes `modules` once, when it is imported. Loading them at runtime and adding them to a live interface would touch every caller of that list. It is not needed: `ui/src/main.tsx` already awaits `restoreUserSettings()` before `import('./boot')`. **The plug-ins load there**, before `modules.ts` is evaluated:

1. A small first call to the engine, `extensions.modules`, returns the extensions the engine loaded: `{id, version, sdk, js, css, phrases}`, the texts read from the files it has just verified.
2. Each `js` is imported from a `blob:` URL. Its default export is a `LapinModule` (`ui/src/platform/module.ts`, the same contract as built-in modules), which goes into a registry that `modules.ts` appends to its list. Ribbon tabs, tools, `views` (the LBS pane is `views.lbs`, as `gantt` is), `dialogs`, `propertySections`, `planOverlays` and the rest work unchanged.
3. A plug-in that throws while loading, or asks for an `sdk` the app does not have, is left out, and Extensions → Installed shows why.

Why the engine serves the files: the engine is then **the only verifier**, for both halves. The webview's CSP (`tauri.conf.json`: `script-src 'self'`) needs `blob:` added to `script-src` and nothing else: no new Rust code, no custom protocol, no asset-protocol scope over the user's folder. The cost is that a plug-in must be **one file** (no chunks of its own; Vite `inlineDynamicImports`). That is fine at planning-plus's size, a few hundred KB. A Tauri custom protocol (`lapin-ext://`) serving verified files is the alternative if plug-ins grow. Deferred.

### 3.2 Shared libraries: `@lapin/sdk` and a global registry

Premium modules today import whatever they need by path (`@lapin/app/store`, `@lapin/engine/session`, `@lapin/modules/core/PendingDialog`, `@lapin/modules/planning/schedule`), because they are compiled with the app. A plug-in cannot do that, and it must not ship its own React: two React copies break hooks.

- The host publishes `globalThis.__lapin = { version: 1, libs: { react, 'react-dom', 'react/jsx-runtime', zustand, 'lucide-react', three }, sdk: {...} }` before plug-ins load.
- `@lapin/extension-kit` (a Vite preset, in the open repo) builds a plug-in as ESM, rewriting those imports to reads from `__lapin`, and gives the TypeScript types. An import map was considered and rejected: it needs an inline script under the CSP, and whether WebKitGTK on Ubuntu 22.04 supports import maps is unverified. The registry works in every webview.
- **`@lapin/sdk` v1** is a curated façade, `ui/src/platform/sdk.ts`, versioned by `SDK_VERSION`. Its first contents are what planning-plus imports, measured on the branches: `execute`, `query`, `useSession` (engine/session); `useUi`, `select`, `notify`, `focusPane` (app/store); `useLang`, `t` (i18n); `promptText` (shell/prompts); `FieldPicker`, `PendingDialog`; `saveFile`, `safeFileName` (engine/files); `openImportTable`. Plus `module(id)`, which returns what an open module exports for extensions (§6.3), and its `api` number.
- **SDK 1.1** (decision 952, measured on the Converge IFC extension, `../lapin-convergeifc`): `call` (an engine call as the app makes it, its failure thrown; `long` waits ten minutes), `isDesktop`, `pickPath`, `projectTitle`, `notifyProblem`, the progress overlay (`beginProgress`, `endProgress`), `openIfcImport` (a file on this computer into the Import IFC dialog) and the desktop's secure store (`readSecret`, `writeSecret`, `deleteSecret`, under `ext:<module id>:<name>`, which the shell's `secret_key_allowed` takes). A module's own File-menu entries are `LapinModule.fileActions` (`{…FileAction, section: 'import' | 'export' | 'collaborate'}`), put at the end of that submenu (`shell/fileActions.ts`, `hostSections`); an id the menu has already is left out.
- **SDK 1.2** (the garden extension, `../lapin-garden`, decision 1004): the realistic view's detailed vegetation takes plants from extensions. `addPlantSource({classes, query, keepParts?})` (`ui/src/viewport/plantSources.ts`): the elements of those classes are drawn as plants placed by the engine query (`{ids}` → `{items: PlantingPlants[]}`, as `civil.plantInstances`), their own body unseen but picked except the parts `keepParts` keeps (a raised bed's soil); `addPlantKind(kind, {grow, budget, leaves?, small?, coloured?, bark?})` (`ui/src/viewport/vegetation.ts`): a kind of plant grown by the plug-in, level by level, held to its budget, its leaves with the foliage atlas or in their vertex colours, chosen by its tuft's size when `small`, its prototypes kept per colour when `coloured`. The app's own kinds and the plantings' source cannot be replaced; each call returns what takes it out again.
- **SDK 1.3** (the garden's greenhouses, `../lapin-garden` branch `greenhouses`, decision 1137): `TypePreview` (`ui/src/modules/core/TypePreview.tsx`), the type configurators' preview (decision 529), so an extension's configurator shows its type as the engine builds it: `<TypePreview typeClass="…" type={draft} caption="…" />` asks `types.preview` for the draft, unsaved, stood up in a scratch project by the `ITypePreview` the extension's engine half registers (`r.Service<ITypePreview>`, already open to extensions), and draws its plan and section through the drawings' pipeline and its 3D, as walls', portals' and piles' configurators do.
- **SDK 1.4** (the Converge IFC extension's original Lapin file, `../lapin-convergeifc`; PR #204 by bau-tech, decision 2805): `openProject(path)`, a project file on this computer opened in the window the plug-in runs in, as File → Open does it (`engine/files.ts` `openProject`): the user is asked when the open project has unsaved changes, the panes and views start afresh, the file joins the recent ones, and an old project's or an absent module's notice is shown. Resolves true when it opened, false when the user kept the open project or it could not be opened (the reason as a notice); rejects in the browser edition, which has no paths, in a guest's window of a shared session (only the host changes which project is open; the engine refuses `project.open` from the network too), and for a file File → Open would not offer (anything but `.lapin`, `.html`, `.htm`), before the user or the engine is asked anything. Without it an extension can fetch a project but not open it (a plug-in cannot reset the window's state itself: `enter()` also clears the CDE and 3D memory).
- **SDK 1.5** (plant providers, `docs/plan-plant-providers.md`, decision 3452): `addPlantProvider({id, accepts(species), prototype(request), seeds?, dispose?})` (`ui/src/viewport/plantProviders.ts`): a library an extension brings (TreeGen) draws the realistic view's plants of the species it accepts with its own geometry and materials. Its `prototype` is asked per species and seed (`seeds` per species, 4 by default; the request carries the species' name, Latin name, type, kind, colour, height and crown, the seed, its index, the profile and an `AbortSignal`) in the background, one at a time, while Lapin's own plants are drawn, then swapped in. It answers `{levels: [near, middle?, far?], up?: 'z' | 'y', fit?: 'height' | 'none', ownColour?}`, each level's parts a geometry and material with `role` (leaves or wood), shadow materials and an optional `tracerMaterial`. Lapin instances, turns and scales them as its own plants, keeps its own far cards when the provider gives no far level, compiles their materials with its lighting (`adoptLighting`: a copied light loop gets Lapin's additions) and gives the path tracer plain stand-ins (never metal, leaves alpha-cut). `plantProfile()` / `setPlantProfile('mobile' | 'game')` choose the detail asked for (Mobile by default). The function returned takes the provider out: Lapin's own plants again, everything it gave disposed, its `dispose` called. Before its release 1.5 also gained (decision 3454) `generate` / `build` / `version` on a provider (its prototype as plain data, `ui/src/viewport/plantData.ts`, grown in its own Web Worker and cached by Lapin in IndexedDB), `plantWorker(make, size)` (the worker's requests and transferred answers), `clearPlantCache(provider?)` and `plantProviderStats()`.
- **SDK 1.6** (sculptural parts, `docs/plan-parts-sculptural.md` S5/S8): `addDepthProvider({id, name, estimateDepth(imageBytes, {invert?})})` and `addImageTo3DProvider({id, name, generateMesh(imageBytes)})` (`ui/src/platform/sculpturalProviders.ts`), with `depthProviders()` and `imageTo3DProviders()`. Relief's **Generate depth map** hands the chosen photo to the first depth provider, and says so before it does. The function returned takes out that registration only: a later one under the same id stays.
- **SDK 1.6** (navigation providers, `docs/plan-3d-mouse.md`, decision 3991): `addNavigationProvider({id, attach})` (`ui/src/viewport/navProviders.ts`): an extension that reads an input device Lapin does not (a 3D mouse through its maker's driver, a game pad, a tracker) is given the active pane's view and moves it: the 3D view's camera as plain numbers (it reads the matrix, perspective or orthographic, field of view, the frustum and orthographic extents, the model's main body and the selection's extents, a ray hit test, the pointer; it sets back only the matrix, the field of view in perspective and the extents in orthographic), a plan, section, elevation, drafting view or sheet its centre, scale and extents. `attach` is called when the pane's view is offered (`useViewNavigator.ts`), and what it returns when another pane becomes active. `claimNavigation(id, on)` makes Lapin's own 3D mouse reading (WebHID) step aside; `navigationActions()` and `runNavigationAction(id)` give the view actions and commands, with their translated labels, groups and ribbon icons, for the device's buttons. Nothing in it names a device's maker.
- **Contract 1.1** (decision 952): `IModuleRegistry.HostOnly(name)`, a query or command of the module, or a namespace of them ending in ".", that no guest of a shared session may call (`EngineDispatcher.HostOnlyByModule`, beside the fixed `HostOnlyQueries` and `HostOnlyCommands`); an extension names only its own.
- **Contract 1.2** (decision 1009, stage R4 of `docs/plan-render-bridge.md`): a module adds a 3D export format. `Lapin.Platform.IKeyedService` (a service there is one of per key: `IModuleRegistry.Service` refuses a second with the same key, from any module, and the extension's whole registration fails) and, in `Lapin.Mesh`, `MeshFormat`, `MeshOptions`, `MeshWriteOutput`, `MeshFile` and `MeshExportHooks.Register(registry, format)`. The extension references `Lapin.Platform` and `Lapin.Mesh` (`Private="false"`, as `lapin-revit` references `Lapin.Platform`). The format is a service of the product's catalog: one per engine process, kept while the product is loaded (modules do not unload), and a test's catalog has its own. An id of Lapin's own (glb, gltf, usdz, usda, dae, obj, frag, bos, and ifc, ifczip, ifcxml, step, stp, zip) is refused. `project.exportMesh` with its id runs its writer on the scene built for it (lights, cameras, sun, edges and point clouds only when it honours them; the user told of those asked for and left out); `mesh.formats` lists Lapin's own in order, then the registered ones with the module that added them (`from`), and File → Export 3D… shows them under their names, greying what they do not honour. A guest of a shared session may export to it, as they read an extension's queries: an export is bytes, it changes nothing.

  ```csharp
  public sealed class FbxModule : ILapinModule
  {
      public string Id => "fbx";
      public string Name => "FBX for D5 Render";
      public void Register(IModuleRegistry r) => MeshExportHooks.Register(r, new MeshFormat(
          "fbx", "FBX (D5 Render)", ["fbx"],
          (scene, options) => MeshWriteOutput.Of(FbxWriter.Write(scene), "FBX 7.4, binary"),
          binary: true, honours: MeshOptions.Lights | MeshOptions.Cameras | MeshOptions.Textures));
  }
  ```

  A writer that makes several files returns `MeshWriteOutput.Zip([new MeshFile("model.x", bytes), …])` and declares `"zip"` as its first extension (the file is named by it). What it throws reaches the user as „The <name> writer failed: …”. Its `module.json` says `"contract": "1.2"` (or newer).
- **Contract 1.3** (decision 1067, 04.12.2026): `ClassDescriptor.PlanBySymbol` (an init property, so a module built against 1.2 loads unchanged): plans draw the class's elements by their plan symbols (`ElementGeometry.Plan`) whatever their height, never cut away or left out because they stand over the plan's cut, and site plans by them as the site, as plantings and the terrain's features are. The registry adds the class to `Generator.SymbolicInPlan` and `SitePlans.SiteClasses` and takes it out again when an extension's registration fails. The garden's raised bed on a slope (`lapin-garden`) asks for it.
- **Contract 1.4** (decision 1137, 05.12.2026): `GeometryPart.Ifc` (`PartIfcClass(Class, Predefined, ObjectType)`, an init property, so a module built against 1.3 loads unchanged): a part says what its element is in IFC when its element is written over its parts (an `IfcElementAssembly`: a greenhouse's hoops `IfcMember`, its film `IfcCovering` ROOFING, its door `IfcDoor`), before the export's own table of part keys, which an extension cannot add to. A class the schema has not becomes a proxy named by the part; a predefined type its class has not, USERDEFINED named by the object type. Each part's GlobalId comes from the element's and the part's key, as before.
- **Contract 1.5** (decisions 5015–5016, 29.12.2026; the SolidCraft bridge's SC1, `docs/plan-solidcraft-bridge.md`): an extension brings part types and placed parts in from another program's file, and reads STEP through Lapin's own import.
  - **`Lapin.Platform.IPartImports`**, a service Studio registers (`ctx.Services.Get<IPartImports>()` in the extension's own command; null in an edition without Studio, so a module.json that needs it says `"requires": ["studio"]`). `Import(ctx, new PartImport(source, types, instances) { StoreyId?, RemoveMissing = true })`: each `PartTypeImport(key, name, bodies) { IfcClass = "IfcBuildingElementProxy", PredefinedType?, Description?, PropertySet?, Properties? }` becomes a Studio part type whose bodies are fixed bodies of their triangles (`PartBodyImport(name, vertices, triangles) { Material?, Colour? }`, metres, the part's frame; a material named the project lacks is made in the colour, a body with a colour and no material takes a material `Colour #rrggbb`), each `PartInstanceImport(key, typeKey, at) { Name?, Properties? }` a placed part of it at a `PartPlacement(origin, x, y, z)` (rigid, maybe mirrored; a turn about z is kept as the placed part's rotation, any other as its new `tilt`, nine numbers done after the mirror and before the rotation). Placed parts of one type share one body (instancing), and are written to IFC as any part. Keys are the extension's, scoped by `source` (its module id): imported again, the same key updates the type or instance in place, its GlobalId kept; with `RemoveMissing` the placed parts of the imported types whose keys are gone are taken out. A field the user changed since the last import (a type's name, IFC class, predefined type, a body's material; an instance's name) is kept and named in `PartImported.Kept`; the extension's own property set (never `Pset_…`, refused) is replaced. Each body's triangles are welded at a micrometre and must close a solid (every edge met by two); each closed piece is faced one way (a triangle wound against its neighbours turned round, a piece inside no other faced out), so a reader that wound a face backwards does not add a pocket's volume. A body that closes no solid, or is one-sided, keeps its whole type out with why (`PartImportResult.Problems`): all of a type or none, never a part with a piece missing. `Check(body)` says the same before importing, so what an extension shows first agrees with the import. The whole import is the calling command's one undo step. `Types(model, source)` lists the imported types as they stand (key, id, name, class, predefined type, each body's material, instances); `Remap(ctx, source, key, PartRemap { Name?, IfcClass?, PredefinedType?, Materials? })` changes one as Studio's `updatePart` does, its placed parts following (a translation profile applied again).
  - **`Lapin.Ifc.StepProducts.Read(bytes, name)`**: a STEP file read by `StepBreps` (File → Import STEP…'s reader) and given back as data, nothing placed: each shape once (`StepShape`: its entity number, name, product, colour, triangles in its own frame in metres by the chord rule, faces counted, read, drawn approximately and left out by why) and each placement (`StepPlacement`: the shape, its product, its `PartPlacement`, the NEXT_ASSEMBLY_USAGE_OCCURRENCE names it goes through, top first). A file that is not STEP Lapin reads throws `CommandException` naming it. `StepSolid` gained `Shape`, `At`, `Local` and `Occurrences` for it (init properties: nothing that read it before changes).
  - The extension references `Lapin.Platform` and `Lapin.Ifc` (`Private="false"`); its `module.json` says `"contract": "1.5"`. Extensions built against 1.1–1.4 load unchanged.
- **Contract 1.6** (decision 5309, 01.01.2027; the SolidCraft bridge's SC2–SC3): an imported part type can be parametric.
  - **`PartTypeImport.Definition`** (an init property): the type's definition in the Parts editor's schema (`params`, `sketches`, `bodies`, `features`, `sizes`). With bodies of its own the type is built from them, not from `Bodies`; a body's `material` is a name, made in its `colour` when the project lacks it, as the fixed bodies' are; a chamfer, fillet or push/pull given by points with no `on` and `anchors` is found on its body with the defaults and anchored as `studio.addPartStep` anchors it, so it follows the parameters. With `params` alone, the fixed `Bodies` come with parameters that drive nothing (an extension says why in each one's description). A definition that does not check or build keeps the whole type out with why (`Problems`), as a body that closes no solid does. Imported again, the definition is the import's; the user's kept fields stay as before.
  - **`IPartImports.Evaluate(services, definition, values?)`**: a definition checked and built as a part of it would be, at its defaults or with other values, nothing of the model touched: each body's name, volume and extents (`PartEvaluation`, `PartEvaluatedBody`), and what its steps passed over. An extension measures its translation against the source's own bodies with it (the bridge's fidelity gate) before anything comes in.
  - The extension's `module.json` says `"contract": "1.6"`; extensions built against 1.1–1.5 load unchanged.
- CSS: the plug-in's CSS goes in one `<style data-ext="<id>">`. Its class names must start with its id. The validator checks this; the tokens of `theme.css` are the styling API.

### 3.3 i18n

The translator loads languages lazily (`ui/src/i18n/index.ts`, `LOADERS`, `loadLanguage`). planning-pro adds its phrases by mutating each language's table when it is imported (`../lapin-planning/ui/src/modules/planning-pro/i18n.ts`). A plug-in ships `ui/i18n/<lang>.json`: `{phrases: {en: tr}, patterns: [[regexSource, template]]}`, where a template uses `{1}`, `{2}` for the groups, because JSON cannot hold planning-pro's functions. A new `addPhrases(lang, table)` in `i18n/index.ts` merges them when the language loads. As planning-pro does it, a phrase the host already translates keeps the host's translation. The validator requires one table per language of `ui/src/i18n` (15 besides English today), following the standing rule that new strings come in every language.

### 3.4 Sandboxing: decided, no sandbox

An `iframe` sandbox (what plan-extensions §5 expected for JS) would cut the plug-in off from what makes it useful: panes in the layout, the Gantt's selection, plan and 3D overlays, the ribbon and the properties panel. Its engine half is unrestricted C# in any case, so sandboxing only the JS would give **no real protection**. **Decision: plug-ins run in the app's context with full power, like the C# half. Trust rests on review, the signature, permissions shown at install, and revocation (§4).** Plug-ins with an interface half only, for anyone, would get sandboxing in a later stage if ever wanted. Not here.

## 4. Trust and security

### 4.1 Review and signature

- **Who may publish one:** in stage 2, kind `module` is open only to authors the maintainer lists (`MODULE_AUTHORS` in `tools/lib.mjs`), starting with Ciuntuc BIM Studio. Partners come later.
- **The review:** "the code is read by Claude and approved by the user" means, for a module, its **full source** at a tagged commit. The pull request names the repository and the commit. CI builds the package **reproducibly** from that commit: `dotnet build -p:Deterministic=true -p:ContinuousIntegrationBuild=true`, a pinned SDK, and Vite with no timestamps. The SHA-256 must equal the submitted package's. Claude's review is a written checklist in the pull request: what it reads and writes, network, processes, files outside the project, and reflection or dynamic loading. Then the user approves. Only then does `publish.mjs` sign it.
- **The signature check:** in the interface at install (as now) and in the engine at **every start** (§2.1). A package that is not signed, or whose signature is wrong, never loads. A user's own catalogue may list unsigned content packs (plan-extensions §10), but **never unsigned modules**. A developer mode (decision 1006, done 03.12.2026): `LAPIN_DEV_EXTENSIONS=<folder>` in the engine's environment (`pnpm dev` passes it on) loads, at that start, each package of the folder as an extension's pack script leaves it (its catalogue manifest `<id>-<version>.json` beside the `.lapinext` its `contents.file` names), unsigned or signed with a test key; everything else is checked as at an install (the zip against the manifest's SHA-256 and size when it gives them, FILES.sha256, safe paths, no native code, the contract, the requirements, the module id). Nothing is installed or kept; an installed extension of the same id is left out for that start. Only the variable turns it on, in any build, never by default: the host prints `lapin: DEVELOPER MODE: …` at start and a line per extension it loaded so (`ExtensionLoader.DevVariable`, `ReadDev`; `ExtensionState.Dev`; `extensions.modules` marks them `dev: true`, and Disable / Uninstall refuse them).

- **Installed from a file (decision 3512, E1 built, decision 3551):** besides the store, the user may install an unsigned `.lapinext` or `.zip` (or a folder) by an explicit act, its SHA-256 pinned in `modules.json` and checked at every start, never in safe mode, a guest's session, the browser or an edition that says `"sideload": false`; every check above but the signature still applies. `docs/plan-extension-sideload.md`.

### 4.2 Permissions

The manifest's `permissions` gets one new value: `full` ("Runs code with everything you can do on this computer: read and change your files, use the network, start programs"). It is required for kind `module`, and the install dialog shows it in plain words. It is honest: nothing restricts a C# module. The other permissions remain as descriptions of what the module does.

### 4.3 Revocation, updates, uninstall

- **Revocation list:** `revoked.json` (signed like the index, `lapinbim.com/extensions/revoked.json`) lists `{id, versions, reason}`. It is read with the catalogue and kept on the computer. A revoked module is **disabled at the next start**, with its reason shown. Content packs keep today's rule: what is installed stays (plan-extensions §5, §12.5). Code is different.
- **Update:** download, verify, unpack beside the running version, switch `modules.json` at the next start. The old version's folder is removed the start after that.
- **Uninstall:** `pendingRemoval`. The folder is deleted at the next start, before anything loads; Windows locks loaded DLLs.

### 4.4 Projects that use an extension that is not there

The core already keeps the content of an absent module (decision 484, `docs/overrides.md` "Content of an absent module"):

- the package records the module that wrote each class (`PackageManifest.Classes`), and an edition without that module keeps its entities and writes them back as they came (`Session.ModuleOf`, `_foreignClasses`, `Session.AbsentModules()`);
- an entity of a platform class the module owns carries `ownerModule` and is kept as it is (`ModuleOwned`, `AbsentModules`);
- its text parts are written back unchanged (`PackageForeign.ModuleParts`).

An extension module is just another absent module there. Two gaps:

1. `AbsentModules()` counts classes and owned entities only. Cash flow's terms are an attribute on the estimate (`CashFlowSettings.Attr`), so a project with only those would not be reported. Fix: `PackageModule` gets `Extension: {id, version}?`, written for every extension module loaded at save, and `project.open` returns `absentExtensions`. The interface then says "This project uses Planning+ 1.2 (extension). Install it from Extensions…" with a button that opens that extension's page in Extensions.
2. Attributes owned by an extension on core entities (a task's procurement tag) are kept because `CloneAttrs` keeps unknown keys. A test (`AbsentExtensionTests`) checks that a round trip through an edition without planning-plus keeps them all.

## 5. Licence

- `license` stays required. For planning-plus it is `LicenseRef-PlanningPlus` (a placeholder name), with its text in `LICENSE.txt` in the package and on the store page. `isSpdx` already accepts `LicenseRef-…` (plan-extensions §9.1).
- New optional manifest field `eula: {file, version}`. Installing then shows the text with **I accept** / Cancel (a click-through). The acceptance is kept as `{id, eulaVersion, at}` in `lapin.extensions`; a new `eula.version` asks again at update.
- Price 0: no `purchase`. `PAID_KINDS` stays without `module` until the user decides; the machinery of §12 (Gumroad, `/api/licensed/…`) works for it then unchanged.
- **The source and the MIT rule:** the five branches were made in this MIT repository but never merged. The extension's code moves to a **separate repository** (`Ciuntuc-BIM-Studio/lapin-planning-plus`) and **never lands on `main`**. Only the core hooks (§6.1) do, under MIT. The branches are deleted after the move.
- **What the user must decide** (no legal text is written here): the licence type (proprietary freeware, source-available, or an open licence after all); the copyright holders (Ciuntuc BIM Studio SRL alone, or with Yoram Mass); his credit line and role (co-author, scientific adviser); whether it allows commercial use, redistribution and modification; warranty and liability wording (indicative schedules, financial figures in cash flow); whether the EULA is required or the licence alone is enough; the law and jurisdiction (Romania); whether a future paid version keeps the free one.

## 6. The split: core hooks and the extension

The principle: **a project's numbers and links must not depend on whether an extension is installed.** What changes a schedule's dates, a task's elements or an estimate's totals stays in the open modules. What is a derived view, a dialog or an extra tool goes to the extension.

### 6.1 Stays in the open `planning` / `cost` (merged to `main`, MIT)

| From | What | Why |
|---|---|---|
| loe-alap | Level of effort and ALAP in `Cpm` (`IsLoe`, `Leaves`, the ALAP pass), `PlanTask.Loe/EffortFrom/EffortTo`, `constraint: "alap"`, the MS Project and IFC reading and writing, the Gantt's LOE bar and Properties fields | They change every date: inseparable from CPM |
| loe-alap | Time-related estimate items (`TimeRelated`, `EstimateLine.Per/Span`, the chapter, `MeasureUnits` additions, `ScheduleTimes.Length`) | They change the estimate's total |
| lbs | `planning.updateTasks` and the shared `UpdateTask` | A generic command |
| procurement | The `chart` attribute (`Plan.ChartKey`, `InCharts`), `phase` in the exports, the `Task` order as a double | Generic task data |
| pbs | The rule's `products` and `locations` terms in `TaskRule`, their resolution (`Breakdowns.Pbs`, `CodeOf`, `InLocations`), which classification is the PBS (read), `byProduct` in the unlinked report, TaskCheck naming products, MS Project Text2 | They decide a task's elements |
| pbs | The IFC classification-import fix (`IfcImport.cs`: entity numbers read as such; codes of a system the project lacks give way) | A core bug fix |
| cashflow | `ICertifiedProgress` and `CertifiedValue` (`Lapin.Platform/CashFlowProgress.cs`) | The hook planning-pro fills |

### 6.2 Moves to the extension `planning-plus`

| From | Engine | Interface |
|---|---|---|
| lbs | `Lbs.cs`, `PlanningLbs.cs` (the `lbs` query, `lbsView`, `lbsSheet`, `LbsSheet : ISheetContent`, its class `Lbs.Class` now owned by planning-plus) | `LbsView.tsx`, `lbs.ts`, the ribbon tools, its CSS |
| pbs | `setPbs`, `pbsStarter` (indicative), `rulePreview` counts (`Breakdowns.Counted`, `Locations` for pickers) | `BreakdownDialog.tsx`, `BreakdownPickers.tsx`, `breakdown.ts` |
| procurement | `Procurement.cs` and the chain code from `Generator.cs`, behind the new contributor hook (§6.3) | the generator's Procurement section |
| cashflow | `CashFlow.cs`, `CashFlowSettings.cs`, `setCashFlow`, `cashFlow`, `cashFlowXlsx`, `cashFlowCsv`, the "Cash flow" `IScheduleSource` | `CashFlowView.tsx`, `cashFlow.ts`, Construction → Cash flow |

Command ids change with the move (`cost.cashFlow` → `planning-plus.cashFlow`). This costs nothing because the branches are unmerged: no saved project or script uses them yet. A project made while the module was absent does not have its ids changed later.

### 6.3 Registration points the core needs

1. **Generator contributors** (engine): `IGeneratorContributor { string Key; void Contribute(GenContext ctx, JsonObject? spec) }`, registered with `r.Service`. It is called after the steps, with a `Task` factory and the step tasks, and returns tasks and links. `GenSpec` keeps unknown keys (`procurement`) as they came. Tasks a contributor made carry `gen: "<key>/…"`. **Regeneration without that contributor keeps them** rather than removing them as no longer generated. That keeps the schedule independent of what is installed.
2. **Generator sections** (interface): `planning` exports `addGeneratorSection({id, label, component, read, write})`, which GenerateDialog shows as a section (procurement).
3. **Module exports for extensions** (interface): a new `LapinModule.exports?: Record<string, unknown>` plus `api`, read through `sdk.module(id)`. Planning exports `gantt` helpers (`dateOf`, `dayOf`, `ticks`, `showDate`, `namesOf`, `dragDays`), `openGantt` and the task types. Cost exports `money`, `shortMoney`, `axisOf`, `niceStep`, `useEstimateData`, `formOnSheet` and `openCostTime`. Today's extension files import these by path.
4. **Views, ribbon, dialogs, sheets:** no new hook. `views`, tabs merged by id (planning-plus adds groups to the Construction and Planning tabs), `dialogs`, `ISheetContent` and `IScheduleSource` already take another module's additions.
5. **Product files:** products list engine modules only. An extension is never in `products/*.json`; it comes from the user's folder. `ProductManifest.Extensions` is removed, because nothing reads it.

## 7. Stages

Each stage can ship on its own. Sizes are rough (S under a day, M 1–3 days, L 3–6 days).

| Stage | What | Size | Tests |
|---|---|---|---|
| **S1** Manifest | kind `module` in `manifest.ts`, `tools/lib.mjs` and `schema/manifest.schema.json` (`engine`, `ui`, `contract`, `sdk`, `full`, `eula`, `MODULE_AUTHORS`); `validate.mjs` checks the zip's layout, `FILES.sha256`, no native code, one phrase table per language, CSS prefix; `LapinContract`, `api` in module.json | M | `manifest.test.ts`, `lib.test.mjs` (good and bad packages) |
| **S2** Engine loader | `ExtensionLoader` (signature, hashes, ALC, recording registry, `requires`/`contract`/`api`), `modules.json`, `extensions.install/uninstall/modules` in `EngineHub`, the engine's `STORE_KEYS`; Extensions → Installed: Enable, Disable, Restart now | L | `ExtensionLoaderTests`: a test module in a fixture zip: loads; wrong hash, wrong signature, newer contract, missing requirement, `Register` that throws → disabled, engine runs; two extensions with different versions of one dependency |
| **S3** Interface loader | `extensions.modules` before boot, blob import, `__lapin` registry, `@lapin/sdk` v1, `addPhrases`, CSS, CSP `blob:`; `@lapin/extension-kit` | L | vitest: a fixture plug-in registers a tab, a view and phrases; a throwing plug-in is left out; SDK version refused |
| **S4** Core hooks | §6.1 merged from the branches (MIT), `IGeneratorContributor` with keep-when-absent, `addGeneratorSection`, `LapinModule.exports`, `PackageModule.Extension`, `absentExtensions` | M | port the branches' core tests (`PlanningEffortTests`, `CostTimeRelatedTests`, the pbs rule tests); `AbsentExtensionTests` |
| **S5** planning-plus | the new repo, the §6.2 code moved, renamed ids, built with the kit, its tests (`PlanningLbsTests`, `CashFlowTests`, `PlanningProcurementTests`, `PlanningBreakdownTests` and the vitest files) run against a lapin-pro checkout, as `../lapin-planning`'s do | L | its own; a round trip without it |
| **S6** Store and docs | reproducible build in the catalogue's CI, `publish.mjs` for modules, `revoked.json`, the store page (licence, "Runs code with full access", "Desktop app only"); the user guide: Extensions page and the planning-plus pages (EN, RO) with scenes run against the installed extension; `docs/history.md`, `docs/decisions-pending.md` | M | `catalogue.test.mjs`, `site/build.test.mjs`, guide scenes |
| **S7** Platforms | install, run, update, uninstall on the notarized macOS app, the Windows installer and portable zip, .deb/.rpm/AppImage; quarantine, Smart App Control | M | a manual checklist in `docs/release-windows.md` and its siblings |

Order: S1 → S2 → S3 → S4 (S4 can run beside S2 and S3) → S5 → S6 → S7. Until S5, the five branches stay unmerged.

## 8. Risks

1. **API drift.** planning-plus leans on planning's internals, which change often. Mitigations: `api` numbers, the recording registry (no crash, only a disabled extension), and a release check that loads every catalogue module and runs its smoke test before a Lapin build is published.
2. **Full power.** A malicious or careless module can do anything the user can. The answer is people and process: author allow-list, full source review, reproducible build, signature, revocation.
3. **Restart to apply.** Install, update and uninstall need a restart. That is a small cost for a desktop app, and it is said in the dialog.
4. **The engine's Ed25519.** It must match the interface's byte for byte, which the shared test vectors check.
5. **The SDK surface.** Too small and plug-ins copy code; too large and every refactor breaks them. It starts from what planning-plus measured and grows by Minor versions.
6. **Licence on code born in an MIT repo.** The extension code must never be merged, and its history goes to the new repository. Whether a commit authored there needs a statement of ownership is for the user and Yoram Mass to settle.
7. **Webview differences.** Blob module imports in WKWebView, WebView2 and WebKitGTK 2.36+ are expected to work. To check at S3 on all three.

## 9. Open questions for the user

1. The licence of planning-plus and its EULA (§5, the list there), and Yoram Mass's credit.
2. Its name: "Planning+" (`ro.ciuntucbimstudio.planning-plus`), or another.
3. Is time-related cost in the core (recommended, §6) or in the extension?
4. Are partners' modules allowed later, or only ours? (`MODULE_AUTHORS`)
5. Should the extension also be available as a built-in module of a private edition (products with `"external"`), or only through the store?
6. Should it stay free with no limit in time, or does a paid version come later (then `module` joins `PAID_KINDS`)?
7. The source repository: private, or public under its own licence?
