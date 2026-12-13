# Format plugins: a Formats view on the Extensions store, and which formats are realistic

Status: stage F1 built on branch `format-plugins-plan` (decision 3250); the rest proposed (decisions 3251–3252). Asked in the in-app question #299 (Arcwright, 12.12.2026, Lapin 0.1.3053): direct import of Vectorworks files, possibly on top of Rodeo's open VWX reader, and a "Format Plugin Manager" that lets users browse, install, update and remove optional format plugins and shows what each supports (import, export, external references, known limits). Arcwright wants **import** of `.vwx`; export back is not a priority, as IFC covers it.

How to read the sources: **[v]** checked in the cited source on 13.12.2026; **[u]** not verified (search summaries, inference). Nothing here is legal advice.

## 1. Rodeo and its Vectorworks reader

**The project.**

- Repository: <https://github.com/rodeobuild/rodeo>, site <https://rodeo.build>. Created 03.11.2026, last push 08.12.2026, 716 commits, 53 stars [v]. Two contributors: `callycodes` (693 commits) and `BIM4GIB` (21) [v]. Credited as "Cal Bass and the Rodeo contributors" [v]. Announced on OSArch on 01.12.2026 (<https://community.osarch.org/discussion/3869>) [v].
- A browser CAD/BIM editor and converter, mostly TypeScript (also Python, Rust compiled to WebAssembly) [v]. It claims 33 input and 23 output formats [v]. A converter runs in the browser (<https://rodeo.build/convert>) and from a terminal (`npx @rodeo.build/cli convert`) [v].
- It is young and built fast by essentially one author. The repository carries a `CLAUDE.md` and a `.claude/` folder, so much of it is likely written with an AI agent [v: the files exist; how it was written is inference].

**Licences: two layers.**

| Part | Licence | Can Lapin's MIT code use it? |
|---|---|---|
| Rodeo itself: the editor, server, desktop app, `@rodeo.build/cli`, the Python `openvwx/` reader in the repository root | **AGPL-3.0** (root `LICENSE`; npm `@rodeo.build/cli` 0.1.1 says `AGPL-3.0-only`) [v] | **No.** Not in the core, not linked into an MIT module. Calling the CLI as a separate program the user installs is arm's length; shipping it inside a Lapin package would make that package carry AGPL obligations (source offer, licence text). |
| The format packages `web/packages/*`, published on npm as `@rodeo.build/<name>` | **MIT OR Apache-2.0**, except `dwg`, `dwf`, `tekla`, `blend` (AGPL-3.0-only) and `allplan` (LGPL-3.0-or-later) [v] | `@rodeo.build/vwx` **is** MIT OR Apache-2.0 [v: its `package.json`, README and npm 0.2.0], and so are its two Rodeo dependencies `@rodeo.build/format` and `@rodeo.build/codecs` [v: npm]. Its third-party ones are `earcut` (ISC) and `polygon-clipping` (MIT) [u: their usual licences]. Its `NOTICES.md` credits only csg.js (MIT) [v]. Licence-wise it could be used as a library, in Lapin or in an extension. |

**`@rodeo.build/vwx` 0.2.0** (<https://github.com/rodeobuild/rodeo/tree/main/web/packages/vwx>, npm since 08.12.2026) [v]:

- Plain ECMAScript with no DOM and no Node APIs. It runs in a browser, a worker, Node, Deno or Bun.
- `vwx.read(bytes)` returns an `EditSession`. Its document holds layers, classes, symbols and resources, every object with its attributes, walls with their openings, worksheets with live formulas, record data, textures and 3D.
- `vwx.write(session, {version})` writes back for 2023–2026.
- It is also Rodeo's own drawing model: Rodeo keeps every drawing as a Vectorworks document.
- Versions [v: its README table]:
  - **Read "yes"**: Vectorworks 2018, 2019, 2021, 2022, 2023, 2024, 2025, 2026, 2027.
  - **Read "partly"**: 2013 (2D only, one file measured), 2016 (2D, extrudes, sweeps), 2017 (no record data, images, worksheets or textures), MiniCAD 7.
  - **Not read**: 2008–2012, 2014, 2015, 2020 (no file seen), VectorWorks 8–12.5.
  - **Written**: 2023–2026, "partly". Written files "have not yet been opened in Vectorworks itself". The README asks users to keep originals and to check an edited copy in Vectorworks or the free Vectorworks Viewer.
- What is read, from the object ledger (`docs/formats/vwx-objects.md`) [v]:
  - **2D**: lines, polygons, text, hatches, dimensions, viewports and sheets.
  - **Walls**: plan box and ends, thickness, heights, style, components, breaks; openings cut in plan and 3D; mitre and tee joins inferred, but "how Vectorworks records the joins is not known".
  - **Doors and windows** (plug-ins `Door`, `Window`): width, height, sill, data fields.
  - **Slabs and roof faces**: thickness, heights, style.
  - **Other plug-ins**: `Space`; `Simple Stair` and `Column2`, drawn from their cached 3D.
  - **Worksheets, records, textures.**
  - **Parasolid free-form bodies**: edges only. Their faces need an external mesher (Rodeo uses cadmpeg, Apache-2.0, in its editor), which a program must pass in.
  - **Kept unread**: other plug-in objects (cabinets, framing, title blocks, data tags, section lines), the site model's NURBS drape, and much of the record bytes (many 🟡/🟠 lines: "likely", "not known").
- Corrections from users [v: OSArch thread, 01–02.12.2026]: Vectorworks 2026 files open "reasonably well". A file saved by Rodeo would not open in Vectorworks 2026.

**Maturity verdict.** Promising and moving fast, but 0.2, five weeks old, with one main author. A Lapin plugin would have to pin a version and test it on its own corpus, as decision 1007 planned for rvt-rs. The lack of licensed test files is visible in the ledger: there is no 2014, 2015 or 2020 file, and no file with a story.

## 2. The legal question for `.vwx`

**What Rodeo says.** It "reads and writes other programs' files by reverse engineering their formats for interoperability, which the EU Software Directive (Art. 6) and US law (DMCA §1201(f)) permit. It uses no Vectorworks program code or libraries" [v: README]. Its format notes say the format is closed and the reading is "measured against files and against Vectorworks' own exports, not against a spec" [v: `docs/formats/vwx.md`]. Its references [v]:

- lkraider/vwx-export (Apache-2.0) and vwx-rosetta (Apache-2.0: test files saved by Vectorworks for 2022–2026).
- OpenAEC-Foundation/vectorworks-dll (licence not stated; "read for facts only").
- Vectorworks' public scripting reference, for the object type numbers.
- Some test files with no licence, kept local.

**What is known against it** [v unless marked]:

- Vectorworks' help says users may not "decipher, decompile, or reverse engineer" its products, and that interoperability information may be provided on request (<https://app-help.vectorworks.net/2022/eng/VW2022_Guide/UsingHelp/Copyright_and_trademark_information.htm>).
- The Vectorworks SDK licence also prohibits reverse engineering (<https://download2.vectorworks.net/www_misc/Vectorworks_SDK_License_10_2020.pdf>).
- A Japanese NFR EULA allows decompiling only where the law permits it for interoperability, after the information has been requested from Vectorworks [u: from a search summary].
- These bind **licensees** of Vectorworks: whoever made the test files with a licensed copy. Lapin would never be a party to them.

**Engineering reading (not legal advice).**

- In the EU, a data file format is not protected as a computer program (CJEU, *SAS Institute v WPL*, C-406/10, 2012) [u: from memory of the judgment, not re-read].
- Art. 6 of the Software Directive is about decompiling a *program*. Observing files is not decompiling. A contract term that forbids what Art. 5(3) and 6 allow is void (Art. 8) [u].
- So reading `.vwx` from public observations of files is probably lawful in the EU. The residual risks are three:
  - a contractual claim against whoever produced the corpus under a EULA;
  - a US-law question if any protection measure were circumvented (none is described: the body is Snappy-compressed, not encrypted [v]);
  - Vectorworks, Inc. objecting commercially.
- Trademark: "Vectorworks" may be used only to name the file type, never with logos or any hint of endorsement (as `docs/plan-dwg.md` §1 does for DWG).

**Lapin's own precedent.** Decision 1095 (04.12.2026): "Reading Revit's proprietary format directly is a legal grey zone, so Lapin ships no `.rvt` reader. Speckle is the universal converter." rvt-rs stays a local bench, "never pointed to from anything users see". `.vwx` is the same kind of case:

- a closed, proprietary format read by reverse engineering;
- a young, single-author reader;
- an official route through the vendor's own connector (§3).

The consistent answer is the same as for Revit unless the user decides otherwise: **Lapin ships no `.vwx` reader, in the core or in its own store extensions, and points to no third-party one.** This is decision 3251, proposed, waiting for the user.

**If the user decides otherwise** (a `.vwx` import extension):

- It must be a **store extension, never the core**, as FBX was put in an extension because it has no public specification (`docs/plan-render-bridge.md`).
- It must use only the **MIT/Apache** package `@rodeo.build/vwx`, pinned. Never the AGPL CLI, editor or `openvwx`.
- It must ship the package's `LICENSE-MIT`/`LICENSE-APACHE` and `NOTICES.md`, credit Rodeo in the app, and pass `pnpm check:licenses`.
- Its manifest must say "experimental" and list its limits (§4).
- It should get a lawyer's look before it is listed, because Lapin Extensions **signs and distributes** what it lists (`lapin-extensions/legal/` drafts).
- Lapin's own code must not copy Rodeo's code or its AGPL-licensed notes (`FORMAT.md`, `docs/formats/*`). Facts may be followed and credited, as `docs/gsm-format.md` does for `.gsm`.

## 3. What Lapin has today for other programs' files

| Program / format | Route in Lapin today | Import | Export | Link (xref) | Where |
|---|---|---|---|---|---|
| IFC 2x3 / 4 / 4x3 | core | yes, recognised as native elements behind the fidelity gate | yes | yes (File → Link IFC…) | `docs/spec-ifc.md`, `docs/links.md` |
| DXF | core | yes, 2D and 3D surfaces, as native drafting | yes, R2000, views and sheets | yes (`drafting.linkDxf`, `importXref`, `updateXref`) | `docs/dxf-import.md`, `docs/links.md` |
| DWG | core, **own reader** from the ODA's public specification (decision 961) | reader on `main` (`Lapin.Drawing/Import/Dwg/`), **not wired**: a DWG is still refused with "save it as DXF" | never (decided in `docs/plan-dwg.md` §6) | after the import is wired (as DXF links) | `docs/plan-dwg.md` |
| PDF | core | as an underlay or drafting | sheets | — | `drafting.importPdf` |
| Revit | **Speckle only** (decision 1095) | through Speckle's own Revit connector | through Speckle | — | `docs/plan-speckle.md`, `docs/plan-bim-bridge.md` |
| Archicad | **live, through Tapir** and Archicad's JSON API (MIT add-on the user installs) | native elements from Archicad's parameters | — | live, incremental | `docs/plan-archicad.md` |
| Archicad files without Archicad (`.pln`) | proposed in `docs/plan-bim-bridge.md` §8 (own reader from observed files) | — | — | — | (see §5: the same grey zone as `.rvt` and `.vwx`) |
| Speckle | core module `speckle`, official SDK (decision 807) | yes | yes | — | `docs/plan-speckle.md` |
| SketchUp, Rhino, Blender, renderers | through mesh files | OBJ, STL, glTF/GLB, PLY, COLLADA as meshes (`Lapin.Mesh/MeshImport.cs`, `ColladaReader.cs`) | GLB, COLLADA, USD/USDZ, OBJ; FBX in a store extension | GLB kept live (Send to renderer) | `docs/plan-mesh-export.md`, `docs/plan-render-bridge.md` |
| Converge IFC | **store extension** (decision 952) | — | — | — | `../lapin-convergeifc` |
| LandXML, CityJSON, GeoJSON, SDNF, BVBS, MSP XML, Fragments | core modules | various | various | — | `docs/sdnf.md`, `docs/fragments.md`, … |

**The store already has what a format plugin needs.**

- Kind `module`: a signed C# engine half plus a JS interface half, desktop only. It is reviewed from its full source and rebuilt reproducibly (`docs/plan-extension-modules.md` §4).
- A module may carry **native programs of its own, run apart** (`tools`, decision 1011, made for rvt-rs). This is the "called as a separate tool" shape: the converter runs as a separate process with its own licence, and the module reads its output.
- Kind `script` (Python) suits light formats (CSV, survey files).
- Install, update, uninstall, revocation and signatures are already there.

So a format plugin is **an extension that says which formats it handles**, not a second system.

## 4. The Formats view (stage F1, built)

**The manifest field** (optional, for kinds `module` and `script` only, since reading a file is code):

```
formats: [{ name: "SketchUp",            // as users call it, ≤ 60 characters, each name once
            extensions?: ["skp"],        // lowercase, no dot, 1–8
            import?: true,               // opens it or brings it into a project
            export?: false,              // writes it
            xref?: false,                // links it, read again when it changes
            limits?: ["SketchUp 2017 and newer.", "Components come in as meshes."] }]   // ≤ 12 sentences, ≤ 200 characters
```

At least one of `import`, `export`, `xref` must be true. There are at most 16 formats, and no field beyond these.

**In Lapin** (File → Extensions…):

- An extension's **details** show a "File formats" table: format and file extensions, Import, Export, Xref, and the known limits under each format. A note says the limits are the author's words and where Lapin's own formats are.
- A third tab, **Formats**, lists every format the catalogue's extensions declare, one row per format (case not counted). Each row shows the extensions that handle it, the installed ones first, with what each does and its limits. A click on an extension opens its details in Browse.
- The tab has its own search (format name, file extension, extension name). Browse's search also finds an extension by the formats it handles.
- Install, update and uninstall are the existing ones: nothing new is installed, and nothing runs.

**Code.**

- `ui/src/platform/extensions/manifest.ts`: the type, `validateFormats`, `FORMAT_KINDS`.
- `formats.ts`: `formatRows`, `formatCount`.
- `install.ts`: the search.
- `ui/src/shell/ExtensionsDialog.tsx`, `theme.css`.
- Tests: `formats.test.ts`.
- The guide: `docs/user/extensions.md` § File formats (and `ro`), with the scene `extensions` (an example script with two formats; two new pictures).

**Needed in `../lapin-extensions`, not done here (the brief):**

1. `tools/lib.mjs` `validateManifest`: the same `formats` rule, with the same sentences as `validateFormats` in `manifest.ts`; tests in `lib.test.mjs`.
2. `schema/manifest.schema.json`: add `formats` (the root has `additionalProperties: false`, so CI rejects a manifest with `formats` until then).
3. `site/build.mjs`: the formats table on an extension's page, and optionally a `/formats/` page built from the index, the same rows as the tab.
4. Then copy `lib.mjs` to `lapin-pro/deploy/store/server/catalogue-lib.mjs` (its test fails while they differ), and add the formats fields to the store dashboard's form (`deploy/store/server/public/dashboard.*`).

Until (1)–(2) land, the catalogue cannot list a manifest with `formats`. Lapin itself already reads one, and ignores the field in a catalogue that has none.

## 5. Which formats are realistic

| Format | Realistic route | Plugin? | Licence and legal conditions |
|---|---|---|---|
| **DWG** | Lapin's own reader (decision 961): wire it (stages 2–6 of `docs/plan-dwg.md`), with xrefs like DXF links | **No, core.** The Formats view should list it as built in (stage F2) | Written from the ODA's public specification; "DWG" used only to name the file type. ODA File Converter is non-commercial for non-members, so it is not a route to recommend. Rodeo's `dwg` package is AGPL: not usable. |
| **SketchUp (.skp)** | Today: the sender exports COLLADA or OBJ, which Lapin imports as meshes, or IFC (SketchUp Pro) [u]. A plugin could use **OpenSKP** (<https://github.com/iamahsanmehmood/openskp>, MIT [v], reads and writes `.skp`, ports in .NET, Rust, TypeScript [v: its description]) or **Trimble's SketchUp SDK** (free, proprietary terms [u]) inside a module's `tools` | **Yes**, store extension, import first (meshes, components as Lapin components, materials) | OpenSKP reverse-engineers a proprietary format: **the same grey zone** as `.vwx`, same decision. The official SDK is the sanctioned route if its licence allows redistribution with a third-party program (to read before anything is built). |
| **Vectorworks (.vwx)** | Today: **IFC exported by the sender** (Vectorworks exports IFC 2x3/4 [u: certified]) and **Speckle**: Vectorworks' own Speckle connector, made and supported by Vectorworks, Inc., for Vectorworks 2026 Update 3 [v: <https://docs.speckle.systems/connectors/third-party/vectorworks>]; Lapin receives Speckle models (S2). Direct `.vwx`: `@rodeo.build/vwx` only if the user lifts the 1095 rule for it (§2) | Only by the user's decision (3251) | §2: MIT/Apache package usable; format reverse-engineered; EULA terms bind its makers, not Lapin; a lawyer's look before Lapin Extensions signs it. **Import only**, as asked. |
| **Archicad (.pln)** | Today: Tapir live (needs Archicad) and IFC. Offline `.pln`: `docs/plan-bim-bridge.md` §8 item 2 proposes an own reader | Would be a plugin, not core | **The same grey zone** as `.rvt`/`.vwx`. §8 item 2 should be held to the same rule as 1095 until the user says otherwise (noted under decision 3251). `.gsm` library parts are read already (`docs/gsm-format.md`), with the same caution. |
| **Revit (.rvt)** | Speckle only (1095) | No | Decided. Note: the draft manifest `ro.ciuntucbimstudio.revitimport` still sits in `../lapin-extensions/extensions/` with `PLACEHOLDER` (never published). Remove it or keep it as a draft, to match 1095: the user's call. |
| CSV/GSI survey points, LandXML, etc. | `script` or `module` | Yes, light | Public or documented formats: no issue. |

## 6. Stages

- **F1 (built, decision 3250):** the `formats` manifest field, the details table, the Formats tab, the search, the guide.
- **F1b (lapin-extensions, the user or a session there):** §4 items 1–4. Small: about half a day with tests.
- **F2 (proposed):** the Formats tab also lists **Lapin's own formats**, marked "Built in", from one table kept with the code: each module registers what it imports, exports and links, as `addContentInstaller` does today. The user then sees IFC, DXF and PDF beside the plugins, and a format a plugin and the core both handle shows both. About 1–2 days.
- **F3 (proposed):** File → Import offers "Find a format plugin…" when a file's extension is not one Lapin reads: Formats, filtered by that extension (the `requestExtensionsEntry` path that Send to renderer already uses for FBX). About 1 day.
- **F4 (proposed, needs the user):** the first real format plugin. Recommended: **wire the core DWG reader** (not a plugin) before any proprietary-format plugin, since it is already written, clean-room, and the most asked-for. A SketchUp import plugin is next if the SDK's terms allow it.
- **F5 (only on the user's decision 3251):** a Vectorworks import extension on the pinned `@rodeo.build/vwx`:
  - **The shape**: a module whose interface half runs the package in a Web Worker (it needs no Node). It turns the `EditSession` into a neutral model (layers to drafting layers, 2D shapes to drafting, walls, slabs, doors and windows through the same recognisers and `RecognitionFidelity` gate as IFC and Speckle, the rest as references) and sends it to an engine command. Or it runs a `tools` program that writes JSON for the engine.
  - **Its manifest's limits**: Vectorworks 2018–2027 best; 2013/2016/2017 partly; free-form surfaces as edges; other plug-in objects not read; import only.
  - **Effort**: 2–3 weeks after the decision.
  - **Shared improvements**: improvements reach Lapin by moving the pinned version, which is what Arcwright asked for. Fixes found in Lapin go upstream to Rodeo as issues, never as AGPL code coming back.

## 7. Questions for the user

1. **Vectorworks (decision 3251):** keep the 1095 rule (no `.vwx` reader shipped or pointed to; IFC and Vectorworks' Speckle connector are the routes), or allow a store extension on `@rodeo.build/vwx` (MIT/Apache) after a lawyer's look?
2. Should the same rule be written down for SketchUp (OpenSKP) and offline Archicad `.pln` (bim-bridge §8 item 2)?
3. F2 and F3: build now, or with the first real format plugin?
4. The `revitimport` draft in `../lapin-extensions`: remove it, or keep it as a draft?

## 8. Draft reply to Arcwright (for the user's approval)

> Thank you, this is a good idea, and part of it is now built. In File → Extensions… a new **Formats** tab lists every file format the store's extensions handle, with Import, Export and Xref and each plugin's known limits, and an extension's details show the same. Install, update and uninstall are the store's own. It reaches you with the next release, once the catalogue accepts the new field.
>
> On Vectorworks: we looked at Rodeo carefully. Its VWX reader (`@rodeo.build/vwx`) is MIT/Apache-licensed, separate from the AGPL editor, and reads Vectorworks 2018–2027 well, with walls, doors, windows, slabs, worksheets and records. It is also very young (0.2), and it works by reverse-engineering a closed format. For Revit we decided not to ship a reader of the proprietary format, and to go through Speckle instead. We are applying the same caution to `.vwx` until that is decided.
>
> Today the routes are IFC from the sender, and Speckle: Vectorworks 2026 Update 3 has its own Speckle connector, made by Vectorworks, and Lapin receives Speckle models. We'll tell you when the Vectorworks question is decided.
