# Extensions as easy to install as Blender's: a zip, Python and C# (decision 3512; E1 built, decision 3551)

The user's wish (15.12.2026, after the forum message of Leo9idas, topic 524): install an extension by importing one zip, as Blender does, and not only Python: C# as well. Today (`docs/plan-extension-modules.md`, built S1–S3, `docs/user/extension-modules.md`) an engine module comes only from the store, signed by Lapin Extensions after a review, and "never unsigned modules" (§4.1); a developer mode (`LAPIN_DEV_EXTENSIONS=<folder>`, decision 1006) loads unsigned packages for one start and keeps nothing. Python scripts install from the catalogue too (`docs/user/extensions.md`, Scripts) and My tools files are shareable. This plan adds a second way in, beside the store and without changing it.

## 1. What the user sees

- **Extensions → Installed → Install from file…** (and a `.lapinext` or `.zip` dropped on the window, or double-clicked in the file manager, which the desktop shell already opens for `.lapin`): the same zip a store extension is, plus the ones an author builds by hand.
- Lapin reads the zip and says what is in it before anything is kept: its name, author, version, licence, the parts (**Python tools**, **interface**, **engine (C#)**), what it **asks to do** (`permissions`), the modules of Lapin it needs, and **Not verified: nobody at Lapin has read this code** with a checkbox the user must tick (*I trust its author*) and **Install**. A store extension keeps its **Verified** badge; a side-loaded one is **Not verified** everywhere it is listed.
- Python tools go into **My tools** (the group named in the manifest, or the extension's name) the moment it is installed; an interface part and an engine part take effect when Lapin restarts (**Restart now**), as modules do today.
- **Installed** lists them like the others: On/Off, Uninstall, what this start made of it (*Not loaded:* with the reason). A side-loaded extension is never updated by itself: **Update from file…** takes a newer zip; the same id and a changed author key or publisher name asks again.
- **Open the extensions folder** and a folder install for authors: a folder with the manifest installs as it is and is read again at each start (the developer mode of decision 1006 as a button, not an environment variable).

## 2. One package, three optional parts

The `.lapinext` stays the zip of `plan-extension-modules.md` §1.1; its `manifest.json` gains the parts as optional, and a package may carry any of them:

```
manifest.json            id, name, version, author, licence, permissions, requires, contract, sdk, python?, ui?, engine?
python/*.py              tools for My tools: a script with its icon, label and group in the manifest (lapin.ui.menu entries for a dropdown)
ui/plugin.js             as today (SDK)
engine/<assembly>.dll    managed assemblies only, as today; module.json
LICENSE.txt, FILES.sha256
```

A Python-only package needs no restart and no C#; a C#-only one has no UI. Authors get a **template** for each: `dotnet new lapin-extension` (a project referencing `Lapin.Platform` at the contract version, building the `.lapinext` with `FILES.sha256`) and a Python folder with the manifest, in `lapin-extensions/templates/`. The `lapin-extension` pack script that builds the store's packages is the one the template calls, so a package built by hand and one built for the store are the same file.

## 3. Trust, stated plainly (this relaxes "never unsigned modules")

Code in a side-loaded extension runs with everything the user can do, as a store module does; the difference is only that nobody at Lapin has read it. So:

- **Unsigned is allowed only by the user's explicit act**, per extension, with the warning above, on the desktop. The package's **SHA-256 is pinned** at install; the engine checks it at every start (`modules.json` gains `source: "store" | "sideload"`, `sha256`, `accepted`), so a file replaced on disk later is not loaded.
- **Never** loaded: in the browser edition (Python and interface parts only, if at all: the browser has no C# loading); in a guest's session (a shared session never runs an extension of the host's for the guest, as it never runs scripts); in **safe mode** (in-app report 172): side-loaded extensions are all off until the user turns them on.
- The checks that exist stay and apply to every package: safe paths, `FILES.sha256`, **no native code** (the PE check; `tools/` programs only the store may carry), the contract version, `requires`, the module id (an id of a store extension is reserved: a side-loaded zip cannot take the id of one in the catalogue, nor an id that starts with `lapin.`).
- The **revocation list** (`revoked.json`) applies to side-loaded ones too, by id and by SHA-256: a package known to be harmful is turned off at the next start with the reason.
- An edition may switch side-loading off (`overrides.md`: a company's build, a classroom): the product file says `"sideload": false`; the default is on for the open editions.
- The install dialog says *Runs code with full access* and names the folder it is kept in; Uninstall removes the files at the next start, as now.

What this does **not** do: it does not sandbox C# (nothing can, in the same process; `plan-extension-modules.md` §3.4 decided no sandbox), and it does not make the store's review optional: the store stays the way to be **Verified**, to be found, to be sold (`docs/plan-extensions.md` §12) and to be updated automatically.

## 4. The SDK, so that an add-on can use Lapin's own tools (topic 524, decision 3511)

Side-loading is only worth it if an extension can do things. Decision 3511 (tool lookup by id, an add-on's own dropdowns and groups holding built-in tools by id, tool ids shown in Customize My tools, **Export this tab to My tools**) is the SDK side of this plan and goes with it: SDK 1.6 `tools.run(id)` / `tools.find(id)`, `ribbon.addGroup`, `ribbon.addMenu` (one safe way to arrange tools, never to change a built-in one), and the same calls from Python (`lapin.ui`).

## 5. Stages

| Stage | What | Size | Tests |
|---|---|---|---|
| **E1** The package | `manifest.json` parts (`python`, `ui`, `engine`), the validator for a hand-built zip (the store's checks without the signature), `modules.json` `source`/`sha256`/`accepted`; the engine checks the pinned hash at start | M | `ExtensionLoaderTests` + a fixture zip unsigned: loads when accepted; wrong hash, not accepted, native code, store id, safe mode, guest session: each refused with its reason |
| **E2** Install from file | Install from file… / drop / double-click, the read-before-install dialog (parts, permissions, requires, **Not verified**), Python tools into My tools at once, restart for the rest, Update from file…, Open folder, folder install; browser: the Python/interface parts only or refused with a clear message | L | vitest (dialog, the manifest read), engine tests (`extensions.installLocal`), guide scene |
| **E3** Templates and docs | `dotnet new lapin-extension`, the Python folder template, the manifest schema reference, the user guide page (EN, RO) and a developer page (`docs/extensions-developers.md`): build, test with the dev folder, install, share | M | the template builds and loads in a test |
| **E4** The SDK for it (decision 3511) | `tools.run/find`, `ribbon.addGroup/addMenu`, `lapin.ui` equivalents, tool ids in Customize, Export this tab | M | SDK tests; the ribbon from the same registry |
| **E5** Platforms | the install on the notarized macOS app (quarantine on a downloaded zip), Windows (Smart App Control, Defender: an unsigned DLL under `%APPDATA%`, the installer and the portable zip), Linux packages; the revocation by hash | M | the manual checklist of S7 extended |

Order E1 → E2 → E3, E4 beside E2, E5 last.

## 6. The user's answers (15.12.2026: all the recommendations)

1. Unsigned C# allowed, by an explicit act, pinned, labelled Not verified. 2. The author is the package's claim; an author's own key is a later step. 3. The web edition: none for now. 4. `"sideload": false` per edition, on by default in the open editions.

## 6b. The questions, as asked

1. **Unsigned C# at all?** The recommendation above (allowed, by an explicit act, pinned, with a Not verified label) is the Blender and FreeCAD way and the user's wish; it is a change from "never unsigned modules" and the store's promise ("its source is reviewed") must keep saying that only **Verified** ones are.
2. **Who may read a side-loaded zip's author?** The manifest's author is only text; the dialog shows it as *claimed by the package*. A later step could let authors sign with their own key (shown as "signed by X, not verified by Lapin") so an update from the same key is trusted without asking again.
3. **The web edition**: Python and interface parts, or nothing? Recommended: nothing, until the browser's Python (its engine runs in a Web Worker, `plan-browser-engine.md`) is settled.
4. **A company switch** (`"sideload": false`): recommended default on for the open editions, off for any edition that asks.

## 7. E1 built (15.12.2026, decision 3551): the engine side

- **`modules.json`** lines carry `source` (`"store"` | `"sideload"`), and for a side-loaded one `accepted` and `sha256` (the zip's, pinned at install), or `folder: true` with `path` for a folder install (no pin; packed again in memory at each start, hidden files left out, its own `FILES.sha256` used when it has one). A line without `source` (every file written before E1) is the store's, so it still needs the store's signature; an old Lapin reading a new file ignores the fields and refuses a side-loaded line for its missing signature. `ExtensionEntry`, `ExtensionLoader.ReadList`/`WriteList`.
- **The loader** (`ExtensionSideload.Verify`): a side-loaded line loads only when the edition allows it, `accepted` is true and the kept zip's SHA-256 is still the pinned one (*Its package was replaced after it was installed…*); then `ExtensionPackage.Check` unsigned (FILES.sha256, safe paths, no native code, module.json, the contract and `requires` at admission), no store id (the catalogue's ids the interface last handed over, kept in `extensions/catalogue-ids.json`, and the store's installed ones), no id starting with `lapin.`, no `tools/` (programs only the store may carry). Each refusal has its `problemKind`: `safe`, `sideload-off`, `not-accepted`, `replaced`, `reserved`, `revoked`.
- **Safe mode** stays the engine's `--safe` (report 172, decision 1273: the shell's Restart in safe mode, `LAPIN_SAFE=1`, two starts that did not finish). It now lists every installed extension as not loaded with why (instead of none), removes nothing, and turns the side-loaded ones off in `modules.json` until the user turns them on. The developer mode (`LAPIN_DEV_EXTENSIONS`) is off in safe mode too.
- **`"sideload": false`** in `products/<id>.json` (`ProductManifest.Sideload`, `scripts/product.mjs` gives `sideload`, true by default) refuses installs from a file and loads no side-loaded line.
- **Revocation**: `revoked.json` matches a side-loaded line by its id and versions or by its pinned SHA-256, as for the store's (an entry still names its id).
- **Commands** (the desktop host's own, `EngineHub`; never a guest's, not in `AllowedRemote`; the browser's engine answers *Extensions are installed from a file in the desktop app only.*):
  - `extensions.inspectLocal {path, catalogueIds?}`: a `.lapinext`/`.zip` file or a folder, read and checked, nothing kept: `id, name, version, author` (as claimed), `license, licenseText, parts {python: [{file, label, icon?, group?}], ui, engine}, permissions, module, requires {id: range}, contract, sdk, sha256, size, folder, path, source: "sideload", verified: false, restart, problems[], installable`.
  - `extensions.installLocal {path, accepted, catalogueIds?}`: without `accepted: true` the summary above with `installed: false`; with it, the same checks (refused with the first problem), a package unpacked to `<user-dir>/extensions/<id>/<version>/` (its zip and manifest kept beside, as the store's), a folder recorded as it is; answers `{installed, id, version, name, source, verified: false, folder, sha256, python, restart}` (`restart` false for a Python-only package). An id installed from the store is refused (*uninstall it first*); a store install replaces a side-loaded line of the same id.
  - `extensions.uninstall`, `enable`, `disable` and `modules` work for side-loaded lines as for the store's; `modules` adds `source`, `verified`, `author`, `folder`/`path`, `sha256`.
- **The manifest's `python` part** (engine `PythonTool`, interface `manifest.ts`): a list of 1–64 `{file, label, icon?, group?}`, each `file` a safe path `python/….py` the package holds, `label` 1–80 characters. `ui` and `engine` keep their store meaning (`ui: {css?}` with `ui/plugin.js`, `engine: {assembly}` with `module.json`); a module now needs `engine`, `ui` or `python`. The catalogue's own validator (`lapin-extensions/tools/lib.mjs`) is another repository: to add the same `python` rule there before the store takes such packages.
- Tests: `ExtensionSideloadTests` (12, beside `ExtensionLoaderTests`), `manifest.test.ts` (the `python` part).
- Left for E2: the dialog, the Python tools into My tools, passing `catalogueIds` from the index, the Not verified badge, Update from file…. (E2 built: decision 3560.)
- **E2's engine side (15.12.2026, decision 3580)**, the commands E2's interface waited on, the desktop host's own as the others (`EngineHub`; a guest gets *Only the host can do that.*, not in `AllowedRemote`; the browser's engine answers *desktop app only*):
  - `extensions.pythonSources {id}` → `{id, version, sources: [{file, label, icon?, group?, code}]}` (`ExtensionInstaller.PythonSources`): an installed extension's Python tools, store or side-loaded, label/icon/group from its manifest's `python`. Only the files the manifest lists (another `.py` in the package is never handed over), each read from the extension's own folder by `ExtensionSideload.ReadInside` (a safe package path, no step of it a symbolic link or junction, the result inside the folder, 1 MB at most, UTF-8) and compared with its package's `FILES.sha256` line (*was changed after it was installed*). Before that, what a start checks: a store line's signature; a side-loaded line's edition (`"sideload": false` → `OffProblem`), `accepted`, the pinned SHA-256 of the kept zip (→ `ReplacedProblem`, nothing read further), the reserved ids; the revocation list in force; a folder install packed and checked again. A turned-off or uninstalled extension gives none. The interface (`syncPythonTools`) keeps nothing on a refusal.
  - `extensions.reveal {id}` → `{id, path, folder, source}`: the installed version's folder (`<user-dir>/extensions/<id>/<version>/`) or a folder install's own; the engine starts no program. Installed's side-loaded row has an **Open folder** icon that hands the path to the shell's `open_path` (Tauri, as the CDE's Open folder).
  - `extensions.modules` adds `sideload` (the edition's `"sideload"`, true unless the product says false). The interface (`moduleKind.ts` `sideloadOff`) hides Install from file…, From a folder…, Update from file… and File → Install extension from file… when it is false, and a drop or a call says *This edition of Lapin does not install extensions from a file.* (the engine's list is read first when it was not yet).
  - Tests: `ExtensionSideloadCommandsTests` (6: the listed files and the manifest's words; a changed file and a replaced zip refused; a linked file or folder refused, `ReadInside` refusing `..`, absolute, backslash and drive paths; a folder install read as it is now; the edition's flag, the user's switch, uninstalled, a store extension; a guest and the browser's engine refused), `moduleKind.test.ts` (`sideloadOff`).
  - Left: a scene of the guide for Install from file (E2's), the catalogue validator's `python` rule (another repository), and the stages E3–E5 of §5.
