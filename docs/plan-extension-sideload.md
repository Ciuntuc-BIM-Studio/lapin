# Extensions as easy to install as Blender's: a zip, Python and C# (proposed, decision 3512)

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
