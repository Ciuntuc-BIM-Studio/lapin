# Lapin (lapin-pro)

Lapin rewritten without ifc-lite: a classic BIM modeller on the IFC schema, desktop first, MIT.
Private repo `Ciuntuc-BIM-Studio/lapin-pro`. The user writes in Romanian; the UI, code, comments and commit messages are in English.

## Where things are

- `engine/`: Lapin's C# engine (.NET 10), `engine/Lapin.slnx`.
  - `src/Model/Lapin.Model`: IFC entities and objectified relationships, transactions (one undo step each), GlobalIds, the layer rules (axis on the core).
  - `src/Platform/Lapin.Platform`: the module contract and loader, the built-in `core` module (spatial structure, materials, rename/delete), the session and its diffs, geometry.
  - `src/Platform/Lapin.Package`: the `.lapin` package, format 3 (zip, SHA-256 parts, Arrow tables per module × class × storey).
  - `src/Modules/<Group>/Lapin.<X>`: an engine module with its `module.json` (`requires` lists the modules it needs). Built into `engine/artifacts/modules/<id>/`.
  - `src/Host/Lapin.Host`: the WebSocket JSON-RPC host (BubbleBIM Pro's protocol); prints `LAPIN_HOST_READY {"port":…}`.
  - `tests/Lapin.Engine.Tests`: xUnit, including the tests ported from the fork.
- `ui/`: React 18 + three.js + zustand + lucide, run with Vite on port 5180.
  - `ui/src/shell/`: the ribbon, project browser, properties panel and start screen.
  - `ui/src/modules/<id>/`: the UI modules (core, architecture, structure, drafting, phases, cost). The contract is in `ui/src/platform/module.ts`.
  - `ui/src/engine/session.ts`: the WebSocket JSON-RPC client.
- `products/<id>.json`: an edition, a list of modules. `scripts/product.mjs` completes it with what the modules require; dev, the UI build and `build:product` all use it, so a package holds only the product's modules (engine and UI).
- `desktop/src-tauri`: the Tauri shell.
- `engine/src/Geometry`: Lapin.Geometry (the B-rep kernel) and Lapin.Booleans (manifold's C API).
  - Taken from the user's private BubbleBIM Pro engine on 25.10.2026 (it was the submodule `vendor/bubblebim-pro`); Lapin's own MIT code since, so the repo needs no other repository to build.
  - `engine/native/<rid>/`: manifold's native library. macOS's is committed; `node scripts/build-manifold.mjs` builds it (CI builds Linux's).
  - Lapin does not use BubbleBIM Pro's graph model. Its platform patterns (module folders, session, undo, protocol, product packaging) were copied and adapted; code from BubbleBIM Pro and Atrium (`~/Documents/GitHub/Atrium`, MIT-0) may be reused.
- `docs/decisions.md`: the register of decisions taken, with their sources.
- `docs/plan.md`: decisions, the architecture and milestones M0–M9.
- `docs/format-lapin.md`: the `.lapin` package, format 3: the analysis, and what is done.
- `docs/transfer.md`: what moves from the old Lapin, and how.
- `docs/mock/`: screenshots of the UI mock.

The old Lapin (ifc-lite fork, MPL-2.0) lives in `~/Documents/GitHub/Lapin/ifc-lite`, on branch `lapin`. A full backup is in `~/Documents/GitHub/_backups/lapin-2026-10-23/`.

## Run

```sh
pnpm setup                     # packages, engine build
pnpm dev                       # engine ws://127.0.0.1:47810/ws + UI http://localhost:5180 (LAPIN_PRODUCT=<id>, default lapin; LAPIN_ENGINE_CONFIG=Release for timing a big model as a build would)
pnpm dev:desktop               # the same in the Tauri window
pnpm typecheck && pnpm test    # UI (vitest) and engine (xUnit); pnpm test:engine for the engine alone
pnpm products                  # what every product resolves to
pnpm build:product <id>        # one edition as a desktop app → build/<id>/bundle (check:licenses first)
pnpm build:web <id>            # the same edition for the browser (engine in a Web Worker) → build/<id>/web; needs the wasm-tools workload (engine/src/Host/Lapin.Browser/README.md)
pnpm docs:user                 # the user guide (docs/user/*.md, Romanian in docs/user/ro) with its pictures retaken in both languages by scripts/user-docs/scenes.mjs → build/user-docs
pnpm docs:user --full --jobs 4 # every scene again (default: only the scenes whose inputs changed; a full run by itself with no state or after 7 days), N at once
```

The user guide (https://lapin.ciuntucbimstudio.ro/docs/, Romanian at /docs/ro/; ? → User guide opens the interface's language; linked from ciuntucbimstudio.ro) is published by `deploy/web/deploy.sh` after each web build: the app goes live first, then the guide (`--app-only`, `--docs-only`, `--full`, `--jobs N`, `--dry-run`; a failing guide leaves the app published). The guide's runner (`scripts/user-docs/run.mjs`) takes scenes in parallel workers (each its own engine, Vite and Chrome; by default min(4, cores/2.5)) and only those whose inputs changed (`incremental.mjs`: the scene's code and helpers, the pages showing its pictures, the modules it drives or names in `touches`, and shared code — ui/ and engine/ outside the modules — which takes every scene again), state in `build/user-docs-cache/<product>.json`; it prints what it takes and why. A change users see (a tool, a dialog, a menu) updates its page in `docs/user` and `docs/user/ro`, and its scene in `scripts/user-docs/scenes.mjs`; a scene that no longer finds what it drives fails the run, so the guide never shows an interface that is gone. The video tutorials are on YouTube and listed in `docs/user/videos/videos.json` (id, YouTube id, length, titles in both languages) with their posters beside it; a page shows one with `<!-- video <id> -->`, which plays from youtube-nocookie.com only when clicked, and the Videos page shows them all (`<!-- videos -->`).

Linux (.deb, .rpm, .AppImage) builds run in GitHub Actions: Actions → Build Linux → Run workflow, or a tag `v*`; the packages are the run's artifacts. Without Actions, `scripts/build-linux-docker.sh [product] [ref]` runs the same steps in an Ubuntu 22.04 x64 container (Docker: OrbStack on the Mac) → `build/<product>-linux/`. Windows builds are made on the Mac with `pnpm build:product lapin --target windows` (cross-compiled: cargo-xwin, NSIS, the committed `engine/native/win-x64/manifoldc.dll`; docs/release-windows.md), or by hand on a Windows machine (`pnpm build:product lapin` from a Visual Studio x64 developer prompt; manifold built with MSVC by `node scripts/build-manifold.mjs`); either way tested on Windows and uploaded to the site with `ciuntucbimstudio-site/deploy/upload-downloads.sh` (the installer and a portable zip); the Windows workflow was removed on 26.10.2026. macOS is signed and notarized locally.

Updates: the desktop app looks for a newer build of its edition at start and from Help → Check for updates (Tauri's updater; `ui/src/app/updates.ts`). A build's version is `0.1.<commit count>`. `node scripts/publish-update.mjs <product> <folders…>` signs the update packages with the update key (`~/.tauri/lapin-updater.key`, its password in the keychain item `lapin-updater`; never in the repo) and uploads the downloads and the per-platform manifests (on the company server; the public editions are served at `lapinbim.com/updates/<product>/<target>-<arch>-<kind>.json` and `lapinbim.com/download/<product>/`, which manifests and new builds name, while `ciuntucbimstudio.ro/downloads/<product>-update/` serves the same folder for good because builds installed before the move look there; builds list both endpoints, lapinbim.com first; `LAPIN_UPDATE_HOST=old` publishes with the old address; lapinbim.com's server setup is `../lapinbim-site/deploy/README.md`, and each release is mirrored as a GitHub Release by the user). The DMG, the installer and the AppImage update themselves; the .deb asks for the password (pkexec); the portable zip (its exe unmarked by a bundler, so it asks for `windows-x86_64-unknown.json`, the installer's manifest published under that name too) installs the installer's copy. Every published build is also archived, never served: the site's `deploy/archive-builds.sh` (called by `publish-update.mjs`; `LAPIN_NO_ARCHIVE=1` skips it) keeps each version's packages and update signatures in the server's `archive/<product>/<version>/` with `SHA256SUMS.txt` and `BUILD.txt` (version, commit); only the last 5 versions are kept (`ARCHIVE_KEEP`; the user's choice of 24.12.2026, after keeping all filled the server's disk).

If pnpm complains about @tauri-apps when installing, use `CI=true pnpm install`. `.npmrc` hoists `@tauri-apps/*`. `pnpm check:licenses` checks the UI's npm packages and the engine's NuGet packages.

## Rules

- **MIT stays clean.**
  - No ifc-lite code or dependency, and no file from the fork that was modified upstream code (those stay MPL).
  - Only files created in the fork may be ported (list: `~/Documents/GitHub/Lapin/docs/lapin-own-files.txt`). Rewrite them rather than copy them.
  - The ifc-lite parts, wall joins and the drawing-2d generator, are reimplemented from the behaviour specified in `docs/transfer.md`.
  - Production dependencies must be permissive; `pnpm check:licenses` enforces it.
- **Lapin is IFC-native.** Its model is IfcWall, types, IfcMaterialLayerSetUsage and rels, held by a Lapin C# engine.
  - Interop with BubbleBIM goes through IFC carrying design intent: Axis reps, layer sets, the `Lapin_Intent` property set, and stable GlobalIds. Lapin's own property sets never start with `Pset_` (IFC keeps that prefix for its standard sets).
- **Port tests before code.** The old repo's tests listed in `docs/transfer.md` are the specification, ported with the same cases and numbers.
- **Commits** never carry a Claude co-author or a "Generated with Claude Code" line. Add files by explicit path.
- **Privacy.** The Bubbles plugins never go public. Never ask the user to paste passwords or tokens in chat.

## Models for subagents

Subagents default to Sonnet. Every code change in `engine/`, geometry, licence and architecture decisions: `model: "opus"`. Interface code, docs, translations, guide scenes, running tests: Sonnet. Searches, lists, renames: `model: "haiku"`, never for translations. When unsure whether a task touches `engine/`, use Opus. A few tool calls are done inline, not delegated.

## Standing principles

- An IFC import reproduces the file: nothing of Lapin's own is added to recognised elements (lintels, reveals, automatic joins), and what differs from the file by more than 1 mm or 0.5 % stays a reference (`RecognitionFidelity`, enforced). A door or window is measured by its parts (frame, sash or leaf, glass each within 1 mm; its volume said, not gated: the user's choice of 02.12.2026, decisions 971–973), and so are a curtain wall (its box, panels and frames, decision 979) a stair (its structure, treads and risers, decision 981) and a railing (its rails, posts and balusters, decision 982); an Archicad morph becomes a Studio solid (a box primitive, an extrusion or a revolution sketched in a view of its own when it is one, decisions 985–988, 990–991). An existing IFC file is never written to.
- One rule for every curve: `Lapin.Geometry/Chords`. Coarser copies are for the screen only; the model, drawings, exports, quantities and picking use the parts themselves.
- Drawings are made by the engine, so sheets and the PDF print what the view shows. One resolver decides what a view shows (`VisibilityGraphics`) for drawings, sheets, 3D and mesh exports.
- A configurator's preview is the engine's, built by the same code as the element.
- Large models stay smooth: a new element kind must merge in the 3D view (`mergeable`, or a `MergeWhy` reason), be instanced when it repeats, and never search every element for each element (use `NearReads`/`PlaceReads` or a per-storey `RevisionCache`); `pnpm perf:guard` must pass before a change that touches the 3D view or element builds (docs/plan-instancing.md).
- GlobalIds stay stable: what is rebuilt or regenerated keeps its ids.
- What can be worked out is derived on every ask, not stored (the critical path, a task's elements, the estimate).
- A project saved by an older build is brought up to date by an `IProjectUpgrade` when it opens.
- Each command is one undo step. A command a guest of a shared session may run is listed in `EngineDispatcher.AllowedRemote`.
- Exchange formats are written after their public specifications, with no dependency.
- Norms and prices are the user's own; anything Lapin ships is marked indicative.
- The open repo holds hooks only; premium code stays in its private repo and open modules never depend on it.
- New interface strings go in all the languages of `ui/src/i18n`.
- Whatever users can easily configure themselves — by drawing it (a saved symbol, shape or profile) or by formulas and live text (`{…}` tokens, `{= …}`) — gets that way too, beside the built-in coded one; extend, never break: the coded version stays the built-in default with the same output (docs/plan-user-extensibility.md).

## What exists, and where to read about it

The history of what was built, decision by decision, is in `docs/history.md`; the register is `docs/decisions-pending.md` (both are long: search them, never read them whole). Add a finished piece of work as a paragraph at the end of `docs/history.md` and a row in `docs/decisions-pending.md`, not here.

- Walls, joins, layers, seams, view styles: `docs/view-styles.md`, `docs/plan-direct-editing.md`; curtain grids on horizontal and sloped planes (pergolas, louvres, skylights; proposed): `docs/plan-curtain-systems.md`; curtain walls extended toward windows, doors, nested parts, Studio faces and lattices, one grid vocabulary with the joinery engines unchanged (proposed): `docs/plan-curtain-unified.md`
- Doors, windows, views, sheets: `docs/plan-views-and-joinery.md`, `docs/plan-title-blocks.md`
- Proposed (decisions 1660–1662): automatic dimensions on one line per side, room chains, dimension groups `docs/plan-dimension-chains.md`; plan regions (a part of a plan with its own view range) `docs/plan-plan-regions.md`; one host system, host snaps, EQ, a Host category `docs/plan-hosting.md`
- Sections, site plans, rooms: `docs/sections.md`, `docs/site-plans.md`, `docs/rooms.md`, `docs/spec-site.md`
- Escape routes (travel distances, dead ends, exit widths; proposed): `docs/plan-escape-routes.md`; wall type assembly data (built) and bridged layers in the U-value (proposed): `docs/plan-assembly-data.md`
- UI consistency (a contextual Modify tab beside the tabs, one editable selection toolbar, fixed viewport places, two-column Properties; forum topic 661; proposed, decision 5140): `docs/plan-ui-consistency.md`
- Trace & Reference (plan underlay with colour and opacity built; any-view reference, Trace toggle, contextual bar proposed): `docs/plan-trace-reference.md`
- Visibility / Graphics, point clouds: `docs/plan-visibility-graphics.md`; native elements from scans and splats, guided by a local AI (proposed): `docs/plan-scan-to-bim.md`
- Members from lines (trusses and frames drawn as lines, a profile per line, one assembly; M1 built, decision 3266): `docs/plan-members-from-lines.md`
- FEM optimisation loop (bands of utilisation, the most economical passing section proposed and re-checked, step by step or an automatic loop on a calculation copy, applied as one undo step; proposed, decision 5335): `docs/plan-fem-optimization.md`
- Slanted columns and beams (sloped beams by end heights, leaning columns, portal and attic frames; proposed, decisions 3778–3784, forum topic 544): `docs/plan-slanted-members.md`
- Stairs, terrain, CAD drafting: `docs/spec-stairs.md`, `docs/spec-terrain.md`, `docs/spec-drafting-cad.md`; align to faces in 3D, grid ends and scope boxes, holes in hardscapes, continue path, path junctions, temporary dimensions re-referenced (forum topic 421; proposed): `docs/plan-modelling-workflow-421.md`
- Rich text on views and sheets (in-place editing, runs, lists; proposed): `docs/plan-rich-text.md`
- Studio (solids, sketches, thick solids): `docs/spec-studio.md`, `docs/plan-studio-editor.md`, `docs/plan-studio-sketch.md`, `docs/plan-studio-thick.md`, `docs/plan-3d-modelling.md`; parametric parts, sketch constraints, STEP and FreeCAD interop (proposed): `docs/plan-studio-parametric.md`; free-form surfaces, SubD and NURBS (ideas from a reference add-on, none built): `docs/plan-studio-freeform.md`
- The Parts editor in a document of its own (Revit's Family Editor: a part session beside the project with its own undo, its own window and views, templates, Family Types and Flex, Load into project keeping GlobalIds; Edit in place kept on Tab; proposed, decisions 5294–5305): `docs/plan-parts-editor-window.md`
- One modelling layer for Draft, Studio and the Parts editor (one command vocabulary with Rhino's words, auto and named work planes, hosted or free sketches, constraints where supported, save a selection as a part; forum topic 548; proposed, decisions 3800–3808): `docs/plan-unified-modelling.md`
- Moving a Studio solid's edges and vertices in 3D, SketchUp's way (a line across a face moved up becomes a ridge; flat faces kept flat, the others folded, invalid moves refused; a step on solids with history; forum topic 601; approved, decisions 4427–4438): `docs/plan-studio-move-edges.md`
- Groups, components, links, versions: `docs/groups.md`, `docs/components.md`, `docs/links.md`, `docs/versions.md`; design options (option sets with a primary, per view and schedule; proposed): `docs/plan-design-options.md`
- IFC (import, recognition, the fidelity gate, export): `docs/spec-ifc.md`, `docs/ifc-optimize.md`
- Archicad (through Tapir and Archicad's JSON API; proposed): `docs/plan-archicad.md`
- Revit and Archicad to Lapin (one bridge: per-category translators into native elements, shared name maps for family/GDL parameters, Revit and GDL formulas as Lapin formulas, the fidelity gate against the source's own geometry; Revit through Speckle only, no `.rvt` reader of Lapin's: rvt-rs and `../lapin-revit` are a local development bench, never published or pointed to by anything users see (decision 1095); Archicad: Tapir live then `.gsm`/`.pln` offline; proposed): `docs/plan-bim-bridge.md`
- Other formats: `docs/dxf-import.md`, `docs/fragments.md`, `docs/bos.md`, `docs/sdnf.md`, `docs/plan-mesh-export.md`, `docs/html-export.md`; Twinmotion and D5 (Send to renderer, a live GLB; FBX in a store extension; proposed): `docs/plan-render-bridge.md`
- Plant providers (realistic plants from a store extension, TreeGen first: S1–S6 built 14.12.2026: the open hook SDK 1.5 `addPlantProvider`, worker data and IndexedDB cache, budgets by profile, `addPlantCatalogue` with species tagged by their catalogue, the render GLB; the TreeGen extension is the local repo `../lapin-treegen`, not published): `docs/plan-plant-providers.md`
- Fonts in drawings (installed fonts in text styles, embedded in the PDF and named in DXF; the web and SHX proposed): `docs/plan-fonts.md`
- Federation and spatial chunks (links as separate read-only models, cells in format 3 with an index, residency states under a memory manager, tiles by screen-space error, partial host loading; S1 measured, S2a built (Lapin hotlinks held apart in `LinkedModels`, opt-in `separate: true`), decisions 4371–4380, 4461): `docs/plan-federation-chunks.md`
- Large models, display: `docs/plan-instancing.md`, `docs/plan-display-precision.md`; importing big files (progress, clear failures, choosing what comes in, memory; proposed): `docs/plan-import-experience.md`; its engine side, the CPU profile and the parallel pre-pass (proposed): `docs/plan-import-performance.md`
- Browser engine, multiplayer, assistant, MCP: `docs/plan-browser-engine.md`, `docs/plan-multiplayer.md`, `docs/plan-assistant.md`, `docs/mcp.md`; the bridge for small local models (command and model graphs, profiles, an evaluation; proposed, decision 2743): `docs/plan-mcp-small-models.md`
- CDE, documents, tags: `docs/plan-cde.md`, `docs/plan-documents.md`, `docs/plan-buildup-tags.md`; reference documents (certificates, permits), folders, the generator's CDE fields and MCP on Atrium Server (proposed): `docs/plan-cde-references.md`
- 4D and 5D (`planning`, `cost`): `docs/plan-4d5d.md`
- Roofs, timber, steel, rebar, site works: `docs/plan-roof-framing.md`, `docs/plan-wood.md`, `docs/plan-steel.md`, `docs/plan-rebar.md`, `docs/plan-site-works.md`
- Profiles: libraries `docs/plan-profile-libraries.md`; one profile manager with material families, parametric profiles, usage flags, and the elements still without custom profiles (railings, skirtings, beads, drawer channels; proposed): `docs/plan-profile-manager.md`
- Earth buildings (rammed earth, adobe, cob, CSEB, earth plasters: checks over `analysis`, code values as user profiles; proposed, decision 1211): `docs/plan-earth-buildings.md`
- MEP, furniture, elevators: `docs/plan-mep.md`, `docs/plan-furniture.md`, `docs/plan-elevators.md`; a type's symbols per view and LOD (decision 1022): `docs/plan-multiview-symbols.md`
- Urban: `docs/plan-urban.md`
- Space layout (a house from rough cuts and Tetris-like blocks on the axis grid, walls as reference lines with roles, the shell as the floor's silhouette, rooms through the space configurator, Adjust, a P+1E+roof notebook; approved, stage 1 built, decisions 3581–3589, 3591–3592): `docs/plan-space-layout.md`
- The shell (Anvelopă: a building's body by storeys from a parametric part, cut at the storeys' plan cuts, as below with overrides, edit mode with a contextual ribbon tab, applied through the space layout's build; stages 1–2 built, knives, rooms and styles proposed; decisions 3668–3676): `docs/plan-shell-volume.md`; made simple (rooms first, three steps, a live house with Done and Cancel, edits only through the shell; decisions 3840–3851, stage A built): `docs/plan-shell-simple.md`
- Apartment types: `docs/plan-units.md`
- Editions' override points: `docs/overrides.md`
- The Properties panel from descriptor files (forum topic 571: a registry of what each property is, a layout per class of where it goes; steps 1–4 built: the wall, door, window, roof and floor, two columns with a divider, My properties, an IFC tab; more classes next): `docs/plan-properties-descriptors.md`
- Dev-task board for the developer and AI agents, with a whiteboard tab for brainstorming (a service in `deploy/devtasks`, decision 3720; live at https://devtasks.lapinbim.com, container `lapin-devtasks`, deployed by `deploy/devtasks/deploy.sh`, keys per person with `--new-key <label>`): `deploy/devtasks/README.md`; agents read `deploy/devtasks/AGENTS.md` and `AGENT_SETUP.md`.
- Python scripting (the `lapinbim` package in `python/`, the Script panel, the recorder, project scripts, script tools): `docs/plan-python-scripting.md` (decision 489, its stages and the user's answers), the notebook's second part (result cells for documents, picked references, re-runs that replace, prompts with the cells above as context; proposed, decisions 3500–3505) `docs/plan-python-notebook-2.md`, `docs/python.md` (developers), `docs/user/python.md`. The command catalogue (`scripts/command-catalogue.mjs` → `engine/src/Platform/Lapin.Protocol/catalogue.json`, served as `session.catalogue`) is shared with the MCP bridge; keep it fresh with `node scripts/command-catalogue.mjs --check`. `lapinbim` goes to PyPI only with app releases (`node scripts/publish-python.mjs --upload`, run by the user).
- Visual graphs (Grasshopper-like automation evaluated by the engine, nodes from the command catalogue, ghost preview, Bake; open module `graphs`): `docs/plan-visual-graphs.md` (decision 527, the user's answers, stages).
- Extensions and the store: `docs/plan-extensions.md` (decision 499 and its §9 answers; stage 2: third-party paid extensions sold by their authors, 0 %). The catalogue is the public repo `Ciuntuc-BIM-Studio/lapin-extensions` (`../lapin-extensions`: manifests, `tools/validate.mjs`, `tools/build-index.mjs`, the store site in `site/`, legal drafts in `legal/`); a new extension comes by pull request, reviewed by Claude, approved by the user. The store (stage 1, live since 12.11.2026) is `store.lapinbim.com`, the container `lapin-store` (`deploy/store/`, its README for running it); it also serves the catalogue at `https://lapinbim.com/extensions/` (index, signatures, package copies). After merging an extension's pull request: `node tools/publish.mjs --upload` in `../lapin-extensions` (signed with the store key `~/.lapin/store-key.pem`, its password in the keychain item `lapin-store-key`; never `--unsigned`). Creating public repos or releases is refused to Claude in auto mode: the user runs those commands.
- Lapin Pro, the premium platform (subscription, cloud + self-hosted, licences): its plan is private, in `../lapin-platform` (`Ciuntuc-BIM-Studio/lapin-platform`, `docs/plan-premium-platform.md`, §0.1 holds the user's answers). Only hooks go into this repo; never copy premium code, prices or plans here.

Premium modules live in private sibling repos, each with its `products/<id>.json` and `"external"`: `../lapin-urban` (`urban`), `../lapin-mep` (`mep-pro`), `../lapin-rail` (`rail`), `../lapin-planning` (`planning-pro`). Lapin Render, the premium presenter (a separate three.js and Tauri app, desktop and web, live with Lapin's engine; decision 4519), is the private `../lapin-render`, its plan in `docs/plan.md` there. The BubbleBIM editions stay in private repos' `products/`, never here.

Questions and ideas from users: the in-app reports (`./deploy/feedback/reports.sh list | show <n> | reply <n> "…" | close <n>`) and the forum https://forum.lapinbim.com (the user-level skill `lapin-forum`). Answers to users are drafted for the user's approval; the forum is in English. Release notes for testers are written in English, from the commit subjects since the version on the site (`https://ciuntucbimstudio.ro/downloads/lapin-update/darwin-aarch64-app.json`).

Video tutorials are filmed with `../lapin-film` (`film.mjs`, its rules in `GHID-video-tutoriale.md`); the videos go to `~/Movies/Lapin tutorials/` and, once on YouTube, into `docs/user/videos/videos.json`.

## Next step

The user reviews `docs/decisions-pending.md` (#1–111). Open items needing the user: signing and notarization, Windows (manifold), and what the review changes. Milestones are in `docs/plan.md`.
