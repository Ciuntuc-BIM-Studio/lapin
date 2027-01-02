# The Parts editor in a document of its own

Proposed on 01.01.2027, decisions 5294–5305. The owner's request (translated): "What if we make a kind of separate module in Lapin,
starting from the parts design, but with a UX like Revit's Family Editor? It shouldn't be in the application's canvas any more;
only a parts editor opens, which adds the part to the parts library."

It builds on the Parts editor as it is (decision 1068, `docs/plan-parts-editor.md`), its special shapes (1104,
`docs/plan-part-shapes.md`), furniture panels (`docs/plan-studio-furniture-panels.md`), the parametric parts and constraints
(517, 520, `docs/plan-studio-parametric.md`) and the one modelling layer (3800–3808, `docs/plan-unified-modelling.md`). It changes
**where** a part is edited, not **what** a part is. Approved on 01.01.2027 with the owner's answers (§ Owner's answers, after §9);
the templates of §4.4 were replaced by the owner's own answer. **P1 built** (decisions 5310–5313); **P2 built** on 01.01.2027
(decisions 5317–5323): the part's views on its own planes, `def.planes` with labelled dimensions, sketches and bodies on named planes;
the `editor` block (view settings kept with the part) waits for P6. **P3 built** on 01.01.2027 (decisions 5326–5331): Family Types in the window (sizes as columns, a Test column that is Flex, Reset), `studio.flexSizes` and Flex all sizes, labelled planes driven past each other refused, sizes carried through Save and Load. **P4 built** on 02.01.2027 (decisions 5337–5343): Load into project matched by the part's `key`, the rename log of parameters and sizes, the preview and report (`studio.loadPartPreview`, `part.loadPreview`), the resources carried in the file (`resources`) merged without duplicates (a conflict kept or brought beside), the conflict check with the report, Load and close, the close prompt. **P5 built** on 02.01.2027 (decisions 5345–5347): New part… opens the window on a new part in a part document of its own (`part.open {new}`, the project untouched until Load adds it), New in place beside it; the part's IFC class, predefined type and category (following the class) in Parameters with nothing selected (`studio.setPartClass`, `studio.partClass`), written on every placed part's export; every tool whatever the class; a door, window or wall-hung class says hosted placing comes with P5b. **P6 built** on 02.01.2027 (decisions 5394–5400): a `.lapinpart` opened with no project (Open part… and New part on the start screen, File → Open, the system's file association on macOS, Windows and Linux), saved to its file (Save, Save as…), Load waiting for a project and going into the one opened later by the part's key; `library.import` bringing a part file's resources without duplicates and keeping its key; the window's ribbon limited to the part's tabs and its plane labels screen-sized; the web's part tab decided (the opener's worker), built as P6b.

## 1. What exists and what changes

### 1.1 Today (read in the code on 01.01.2027)

- A part is a type entity of the project (`Parts.TypeClass`) whose `def` holds `sketches[]`, `bodies[]`, `features[]`,
  `params`, `sizes[]`, `members[]` (native elements, `PartMembers`), `ifcClass`. A placed part is an instance with its own
  `values` and `size`; every placed part is rebuilt from the definition when it changes (one undo step, GlobalIds kept).
- The **Parts editor** is an edit scope inside the project's 3D canvas (`ui/src/modules/studio/editMode.ts`,
  `platform/scope.ts`): the rest of the model faded and unpickable, the project browser replaced by the part's browser
  (`PartTree.tsx`), Properties by **Parameters** (`PartParams.tsx`, `PartSizes.tsx`), a bar over the view
  (`PartsEditorBar.tsx`: name, size, Show model, Save to library, Finish part).
- Every editor command runs **on a placed part** in the project (`PartEditor.AddStep` takes a step picked in the world into the
  part's frame, `ToPart`). With no placed part, `studio.openPartEditor` makes a **temporary** one (`PartEditor.Temporary`) that
  `closePartEditor` removes and a project opening removes if it was left.
- A part's sketch is edited on a **board** (`PartSketches.Board.cs`): a reference plane and drafts made in the project for the time
  of the edit, written back at `studio.finishPartSketch`.
- Every edit is an undo step **of the project**: the part's history and the project's are one list.
- Files: `.lapinpart` is `{format: "lapinpart", version, lapin: {envelope…}, name, def}` (`Parts.FileText`, `LibraryFile`).
  *Save to library* / *Keep on this computer* keep a copy offered in every project; firm folders list and take them
  (`PartsDialog.tsx`, `FirmFolderFiles`); `library.import` brings a file back with the merge preview (`LibraryMerge`: new, same,
  same name → keep both, update in place, skip). Update in place already rebuilds the placed parts and keeps their GlobalIds.

### 1.2 What changes

The part is edited in a **part document**: a small model of its own, with its own undo history, its own views, its own ribbon,
browser and Properties, shown in a window (later also a tab) that shows **only the part**. The project is touched at two moments
only: when the editor opens from it (the part's definition is copied out) and when the user presses **Load into project** (the
definition is copied back, one undo step of the project). Nothing temporary is ever put in the project: no temporary placed part,
no board reference plane, no undo steps of half-made bodies.

### 1.3 What stays identical

- **The part's definition** (`def`) and every command that edits it (`studio.addPartBody`, `updatePartSketch`, `addPartStep`,
  `addPartParam`, `addPartSize`, `addPartSubD`…): the same commands run in the part document, on a placed part that the part
  document holds (§2.2). No second implementation of a body, a step or a sketch.
- **`.lapinpart`**: the payload version stays; what this plan adds is optional (§2.6), so a file written by the new editor opens in
  an older Lapin and a file from an older Lapin opens in the new editor.
- **Placed parts** keep their ids and GlobalIds through Load into project, as a library update in place keeps them today; their
  members keep theirs by slot (`memberIds`).
- The Library, firm folders, *Keep on this computer*, `Studio → Parts…` and the Part placing tool.
- Edit in place (today's mode) stays available (§6).

## 2. The part document

### 2.1 A second session in the same engine (decision 5295)

The engine already holds a `Session` that is not the project's: a linked model's source (`LinkedModels.Source.Session`, decision
4376) and the headless runs (`Program.cs`). A part document is the same idea, writable:

- `EngineHub` keeps a **document table**: `project` (the session it has today, unchanged) and any number of `part:<n>`, each a
  `Session` made with the same `ModuleCatalog` and `ProductManifest` (so a part's members, a wall or a cabinet, build with their own
  modules), its own `History`, builds, `RevisionCache` and `Recovery` journal.
- Every `doc.*` call may carry `document: "part:3"`; without it the call goes to the project, so every existing caller, test,
  script, the MCP bridge and the Python package stay as they are. A connection can be **bound** to a document
  (`session.bind {document}`, sent by the part window after `hello`): its calls default to it, and it receives only that
  document's diffs and events. The project's clients never see a part document's diffs.
- The host stays single-threaded: one gate for all documents, so a part command and a project command never run together.
- New methods (not `doc.*`): `part.open {typeId? | text? | file?}` → `{document, name, base}`, `part.list`,
  `part.save {document, path? | binary?}` (the `.lapinpart`), `part.close {document, discard?}`, `part.load {document, into:
  "project", choice?}` (§5). `part.open` from a `typeId` copies the project's part out; from `text` or a file it reads a
  `.lapinpart` through `LibraryFile.Read`; with nothing, an empty part (no templates, §4.4).
- Memory: a part document is small (one part, one placed part, its views); it is dropped on `part.close`. `session.memory`
  lists each document.

Alternatives weighed: **a second engine process** per part (isolation for free, but a second .NET start, about 200 MB, and no way
to show the project as a reference or load into it without a file round trip; and the browser edition would need a second
worker) and **a scratch area inside the project session** (one process, but one undo history and one diff stream: exactly what
the owner wants gone). Both rejected.

### 2.2 What a part document holds (decision 5296)

A Lapin model, saved as nothing but a `.lapinpart`:

- a project entity and **one storey, "Ref. Level"**, at 0 (the part's xy plane), so every module that places by storey works;
- the **part type** (the definition) and **one placed part** of it at the origin, turn 0, not mirrored, with the test values (Flex,
  §4.3). Every existing editor command takes it as `partId`, so P1 needs no new modelling command. It is the document's, never the
  project's: it needs no `Temporary` mark and nothing cleans it up;
- the part's **reference planes** (§4.2): Lapin reference planes bound to `def.planes`;
- the part's **views** (§4.2), made by the document when it opens and kept in the file's `editor` block;
- the **resources** the part names: the materials of its bodies and the types, materials and layer sets its members name, copied
  from the project when opened from one, or read from the file's `resources` (§2.6);
- for a hosted part, the **test host** (a wall, a floor, a ceiling; §4.4's host option), marked as the editor's: it is never
  written into the definition and never loaded into a project.

The part board (sketch editing on a reference plane, `studio.editPartSketch` / `finishPartSketch`) works as it does today, in
the part document: the board's plane and drafts are the document's and go when the sketch is finished.

### 2.3 Commands and undo

- Each command is one undo step **of the document it ran in**. Ctrl+Z in the part window undoes the part; in the project window,
  the project. `doc.history` answers per document (the Undo list, decision 3872).
- Leaving, saving, and switching windows are not steps.
- **Load into project** is one step of the project (Undo in the project brings the part and every placed part back as they
  were); the part document is not changed by it, except its `base` (§5.4).
- `EngineDispatcher.AllowedRemote`: a guest of a shared session never addresses the host's part documents (`document` or
  `part.*` from a remote connection: refused, "Only the host can do that."). A guest edits a part in their own Lapin, in their
  own engine, and loads it with `doc.execute studio.loadPart {text, …}` (§5), allowed to editors as `doc.execute` is.

### 2.4 Saving

- **Save** (Ctrl+S in the part window) writes the `.lapinpart`: to the file it came from, else asks where (the desktop's save
  dialog; a download or the File System Access handle on the web, as projects do).
- **Save to library** keeps it on this computer (today's *Keep on this computer*, `keepComputerFile('lapinpart', …)`);
  **Save to firm folder…** as today. Saving does not touch the project.
- Opened from a project and never saved to a file: Save asks *Save as file* or *Save to library*; closing asks
  **Load into project / Save to library / Discard / Cancel** when there is anything not loaded and not saved (§5.5).

### 2.5 Autosave and recovery

- Each part document has its own `Recovery` journal (`Lapin.Protocol/Recovery.cs`, one per `Session` already), under
  `recovery/parts/`, beginning with the `.lapinpart` text it was opened from (the journal's base), then one line per transaction,
  as the project's. Saving starts it again.
- At start, the recovery list shows unsaved part documents beside projects ("Part: Table, 12 changes, 01.01.2027 14:20"):
  reopening one brings the window back with its history. The project it came from is named; loading into it still goes through
  §5's conflict check, so a recovered part cannot overwrite a project silently.
- Web: the journals are kept where the project's are (the origin private file system, a Web Lock each).

### 2.6 The file (decision 5297)

The `.lapinpart` payload version stays as it is; three optional keys are added, read only by builds that know them, ignored by
older ones (they read `name` and `def`):

- `key`: the part's identity, a GlobalId given once (the project type's GlobalId when the part was made in a project, else new)
  and never changed by a rename. Load into project and library imports match by `key` first, then by name as today, so a part
  renamed in the editor updates its own placed parts instead of arriving as a second part.
- `resources`: the materials and types the definition names (`materials[]`, `types[]` as the `.lapintypes` format writes them),
  so a part with members opens with no project and loads into a project that lacks them (merged by name through the types
  import's rules: the same kept, a different one of the same name kept beside as "Name (2)" and the member retargeted, reported).
- `editor`: what the editor shows and keeps, not the part: the views (their names, crops, scales and visibility), the test
  values, the test host's size (no template: §4.4). Dropped by any build that does not know it, with nothing lost of the part.

`def.planes` (§4.2) is the only addition to the definition itself: optional, absent in every saved part, so no `IProjectUpgrade`
is needed (§7).

## 3. Opening the editor (decision 5298)

| From | Does | The part document |
|---|---|---|
| **Studio → Parts → New part…**, **Library → Parts → New part** | the window, on an empty part (no templates, §4.4) | a new part |
| **Edit part** on a placed part (Properties, right-click, the Modify tab) | the window, on that part | copied from the project's type, with that placed part's values as its test values |
| **Edit** on a Library card (the project's part) | the same, no placed part needed | copied from the type |
| **Edit** on a Library card (kept on this computer, a firm folder) | the window on the file | read from the file; Load into project adds or updates by `key` |
| **File → Open…** a `.lapinpart`; the start screen's **Open part…**; a double click on a `.lapinpart` in the system (file association in the Tauri bundle) | the window, with **no project open** if there is none | read from the file |
| **Save as part** (`studio.partFromSelection`, decision 3805) | as today, and then *Open in Parts editor* opens the window on the new part | copied from the new type |
| **Import into the editor** (§3.1) | a body added to the open part | — |

Opening a part that is already open focuses its window; one part document per part type at a time (a second **Edit part**
focuses the first window).

### 3.1 Import paths

- **STEP** (`studio.importStep`, the STEP reader of decisions 5085, 5245, 5283) run **in the part document**: each solid becomes a
  fixed body of its triangles (`PartMesh`), with its name and colour as material; the editor's *Import STEP…* button.
- **A Studio solid saved as a part** (`partFromSelection`), as above.
- **SolidCraft and other programs through their extensions**: contract 1.5's `IPartImports` already makes part types in the
  model of the command's context. An extension's import command run with `document: "part:n"` makes its type in the part
  document; a new hook, `IPartDocuments.Open(typeKey)` (contract 1.7, a minor: 1.6 went to `PartTypeImport.Definition` and `IPartImports.Evaluate`, decision 5309), lets an extension open the type it imported in the
  editor. Only the hook goes into the open repo; the SolidCraft bridge stays in `../lapin-solidcraft`, and the editor's
  SolidCraft parameters (a design's own parameters driving its geometry, `docs/plan-solidcraft-bridge.md`) are the extension's to
  show in the Parameters panel through the existing `addPanel` hooks.
- **Older `.lapinfamily`** files open as parts, as `library.import` reads them.

## 4. The editor's interface

### 4.1 A window that shows only the part (decision 5298)

- **Desktop**: the part editor is a window of its own, a `WebviewWindow` opened as the detached view windows are
  (`ui/src/app/windows.ts`, decision 445), started with `?document=part:<n>`, its connection bound to that document. On macOS the
  windows share a tabbing identifier, so the user can merge them into the main window as native tabs (Window → Merge All Windows).
  The main window's tab strip shows one chip per open part ("Table ↗"), which brings its window forward.
- **Why a window first.** The interface reads the model from one store (`useSession`, read by about 744 files) and the view state
  from others (`useUi`, the part tree, the sketch store). A second web page is a second JavaScript world with its own stores for
  free, so the whole interface (3D, plans, elevations, dimensions, the Draft tools, snapping) works on the part document unchanged.
  A tab inside the main window would need every store that holds the model to be per document (kept aside and brought back on each
  switch), which is a large change across the interface, with the 3D scene of a big project dropped and rebuilt at each switch.
  It stays a later option (§8, P8).
- **Web edition**: the same page in a new browser tab (`window.open`, same origin). It has no engine of its own: it talks to the
  project tab's worker through the opener (`OpenerTransport`, beside `webSocketTransport` and `workerTransport`, relaying the
  JSON-RPC text and frames with `postMessage`), bound to its document. Closing the project tab tells the part tab, which offers to
  save the `.lapinpart` (a download) before it closes. ~~A `.lapinpart` opened with no project runs a worker of its own.~~ Decided
  at P6 (decision 5400): **no second worker**. A part with no project is a part document in the worker of the tab it was opened
  from (the start screen's tab, whose engine holds no project yet); that tab is its opener, and a project opened there later is the
  one Load goes into, as on the desktop. The worker needs the host's document table (`Lapin.Browser`: `document` on a call, the
  `part.*` calls, a document's frames tagged so the page passes them to the part tab), and `OpenerTransport` relays the part tab's
  calls with its `document`. When the opener tab closes, the part tab's engine goes with it: the opener's `beforeunload` asks while a
  part tab has changes not saved, and on `pagehide` it tells the part tabs, which offer the part's last file text (fetched after each
  change) as a download, then say the part is closed. Until that is built (P6b), the web edition opens a part file **in place**:
  imported into the project (a new one when none is open) and opened with Edit in place, as Edit part and New part do there.
- The window is the ordinary interface in a **part workspace**:
  - **Ribbon** with the part's tabs only: **Create** (Sketch, Extrude, Revolve, Sweep, Loft, Free form, Sphere, Torus, Panels;
    Reference plane; Members: wall, floor, furniture… as today's members), **Modify** (Fillet, Chamfer, Push/pull, Shell, Mirror,
    Array, Move, the Boolean words of decision 3800), **Annotate** (dimensions, labelled with parameters), **View**, **Manage**
    (Materials, Object styles, the part's IFC class and category), **Part** (Family Types, Save, Save to library, Load into
    project, Load and close). The project's tabs (walls, sheets, schedules, site…) are absent, not greyed.
  - **Browser**: the part's views (§4.2), then today's part tree (origin, reference planes, bodies with their sketches, steps,
    members).
  - **Properties**: of what is selected in the part (a body, a sketch, a plane, a step, a member); with nothing selected, the part
    itself (name, IFC class and predefined type, category, material, publish flags).
  - **Family Types** (§4.3) as a dialog and a panel.
  - The status bar names the document: "Part: Table — not loaded" / "loaded into Casa P+1".

### 4.2 Views and reference planes

- The document opens with the views of Revit's family templates: **Ref. Level** (plan, looking down on xy), **Front** (elevation
  on xz, looking +y), **Right** (yz, looking −x), **Back**, **Left**, and **{3D}**. They are Lapin's own views (plans, elevations,
  3D) in the part document, on the part's planes, not the project's levels; their crops follow the part's box; each may be
  duplicated, and sections may be added. Their settings go into the file's `editor` block.
- **Reference planes** (Revit's core of a family): `def.planes: [{name, plane: xy | xz | yz, offset: number | formula, role?:
  left | right | front | back | top | bottom | centre}]`, in the part's frame. The three origin planes stay what they are. A sketch's
  `plane` may name one (`"Top"`) instead of `xy` with an offset: the sketch moves with the plane when its formula's parameter
  changes. A dimension drawn between two planes in a part view may be **labelled** with a parameter (`W`): the plane's offset
  becomes the formula, as `Width = 1200` binds a sketch dimension today. Planes are drawn in every part view as dashed green
  lines, pickable, with their name.
- The test host (§4.4) and the part's members show in these views as they do in a project.

### 4.3 Family Types and Flex (decision 5299)

- **Family Types** is today's Parameters panel (`PartParams.tsx`, `PartSizes.tsx`) as Revit's dialog: the sizes as columns (or a
  select), the parameters as rows, grouped, each value, formula, kind (type or instance), published flag, unit, min and max.
- **Flex**: the test values are the placed part's of the document. Choosing a size or typing a value changes them, each one an
  undo step of the part document, with the engine's preview of the same code as the placed part (the standing rule). **Reset**
  returns to the defaults. **Flex all sizes** builds the part once per size and lists those that do not build, with the reason
  (`studio.flexSizes {partId}`, a query on a copy: nothing stays).
- A min or max on a parameter is checked in Flex and on placed parts (a value out of range is refused, saying the range).

### 4.4 No category templates: one editor with every tool (decision 5300, changed by the owner)

The owner's answer (01.01.2027) replaced the category templates this section first proposed: *"a system without templates, more
like what we have now, Inventor or SolidWorks: put all the functions in the same engine."*

- There are **no template files** and no template chooser. **New part…** opens the editor on an empty part, as today's
  `studio.createPart` makes one.
- The editor is **one editor with every tool** (sketches, bodies, steps, panels, free-form, members, parameters), whatever the part
  is.
- The part's **category and IFC class** (and predefined type) are properties of the part chosen in the editor, as today
  (`def.ifcClass`, Properties with nothing selected, §4.1), and reach every placed part on Load (`Parts.Update`).
- **Hosted parts** (a door, a window, a wall-hung basin): when the part's class needs a host, the same editor offers a **host
  option**: a test host (a wall, a floor, a ceiling) of the document, marked as the editor's, never written into the definition and
  never loaded into a project, and an **opening body** (a body of mode `void`) that cuts the host. Placing such a part in a project
  by picking a wall needs the one host system of `docs/plan-hosting.md` (a part hosted by `wallId` + `along`, today only balconies
  and sunshades); it stays its own stage (P5b), after that plan. The native doors and windows and their joinery engines do not
  change: a hosted part is for what the configurators do not make (a round window, a custom gate).
- *Save as template* and the user's Templates folder are dropped with the templates; a part the user wants to start from is a part
  in the library, duplicated (`studio.duplicatePart`).

## 5. Leaving: Load into project (decisions 5301, 5302)

### 5.1 The buttons

- **Load into project**: the part goes into the project the document came from (or, opened from a file, the project open in
  the main window, if any); the window stays open, the document now "loaded".
- **Load and close**: the same, then the window closes.
- **Save to library**, **Save**: §2.4.
- With several projects possible later (federation, `docs/plan-federation-chunks.md`) the target is asked; today there is one.

### 5.2 What it does in the project

`studio.loadPart {text, key?, typeId?, choice?, renames?}` in the project, one undo step:

- Finds the project's part by `typeId` (opened from it), else by `key`, else by name; none: a new part type, named freely
  ("Name (2)" when the name is taken by another part).
- Replaces its definition as `library.import`'s *update* does (`Parts.Update`): every placed part is rebuilt in place, ids and
  GlobalIds kept, members kept by slot.
- Merges the resources (§2.6).
- Returns and shows the **report** (§5.4).

### 5.3 Parameters and sizes matched

- Parameters are matched by **key**. The part document keeps a **rename log** from the commands that rename
  (`updatePartParam` with a new key, `updatePartSize` with a new name) since it was opened or last loaded; Load sends it, and each
  placed part's own values and `size` follow the rename, as a rename inside the project does today.
- **A parameter removed**: the placed parts' own values for it are dropped (counted). **Made derived or a type parameter**: the
  own values dropped, as `updatePartParam` does now. **Kind changed** (length → count…): a value that converts is kept, one that
  does not is dropped. **Out of a new range**: kept and listed (the placed part tells it under Problems), not clamped.
- **Instance values are kept** otherwise: a placed part keeps its own width, its shelf switched off, its size.
- **A size removed**: the placed parts naming it keep their own values and take the defaults for the rest; their `size` cleared,
  listed. **A size renamed**: followed through the log.
- A placed part that no longer builds with its values keeps its last geometry's ids and tells why under Problems; it is listed.

### 5.4 The report and its preview

Before the step, `studio.loadPartPreview` (a query on a copy, as `doc.preview`) answers what Load would do, and the editor shows it
when anything is lost; with nothing lost Load goes straight through:

> Load "Table" into *Casa P+1*: 14 placed parts updated. Renamed: Depth → D (14 values followed). Dropped: 3 own values of
> *Shelf* (removed). Size "Large" removed: 2 placed parts go back to the defaults. 1 placed part does not build with W = 0.2 m
> (min 0.4 m): Table 7. **Load** · **Cancel**

The same report stays in the project's Messages after the step.

### 5.5 When the project's copy changed meanwhile

The part document keeps a **base**: the hash of the definition it was opened from (`CanonicalJson` of the `def`), updated at each
Load. At Load, the project's part is hashed again:

- the same: loaded;
- different (edited in place meanwhile, undone in the project, updated from the library, changed by a guest of a shared
  session): the editor asks **Overwrite** (the editor's version goes in; the project's change is in its Undo), **Load as a new
  part** ("Table (2)", no placed part changed), or **Cancel** (and *Open the project's version* beside it in another window to
  compare). No three-way merge in this plan.
- the part deleted from the project: **Load as a new part** or Cancel.

While a part document is open, the project's copy stays editable (in place, by scripts, by guests); only Load checks.

## 6. Edit in place (Revit's in-place) (decision 5303)

Two possible behaviours of Tab on a placed part:

1. **Tab keeps today's mode**, renamed **Edit in place**: the part edited in the project's 3D canvas, the model faded, its
   steps the project's undo steps. **Edit part** (the Properties button, the right-click menu, the Modify tab) opens the window.
2. **Tab opens the window**, with the project shown there as a ghost reference around the part (read-only, as a linked model's
   merged batches, `LinkedModels`), so the part is shaped against its surroundings.

**Recommended: 1 now, 2's ghost as a later option inside the window.** Edit in place is what a user does to nudge one part against
a wall, and it already works, filmed and documented; keeping it breaks nothing (extend, never break). The window is the family
editor the owner asks for, reached by its own button and by the Library. The ghost (*Show project*, around the placed part the
editor was opened from, within 5 m) is P9; it needs the project's geometry drawn in another document's window, which the
linked-model batches already do for a link. Both ways write the same definition, so a part edited in place and then in the window
(or the other way) is one part; §5.5 catches the window's stale copy.

## 7. Rules the repo holds

- **IFC-native**: the part's class, chosen in the editor, is an IFC class (§4.4), exported as the part's IFC class and its `IfcTypeProduct` as today
  (`PartIfc`); Lapin's own sets never start with `Pset_`. The part's IFC class set in the editor reaches every placed part on Load.
- **One rule for curves**: the part document builds with `Lapin.Geometry/Chords` (and `Chords.ForBody` where it applies) as the
  project does; the views, Flex and the project's placed parts use the same bodies.
- **Engine-made previews**: Flex, Flex all sizes and Load's preview are the engine's, by the same code as the placed part.
- **Large models stay smooth**: the project does no work while a part is edited (today every editor step rebuilds the placed
  parts in the project; now only Load does, once). A Load that rebuilds many placed parts keeps them instanced (one shared body per
  values set) and merged; `pnpm perf:guard` must pass on P1 and P4 (the host's document table must not slow the project's calls).
- **GlobalIds stable**: placed parts, their members, the part type on update in place; the part's `key` never changes.
- **IProjectUpgrade**: none needed; nothing stored in a project changes. `def.planes` is optional; a temporary placed part left by
  today's mode is still removed on open as now. If the in-canvas mode were ever removed, nothing saved would depend on it.
- **AllowedRemote**: §2.3 (guests never address the host's part documents; `studio.loadPart` with `text` under `doc.execute`'s
  editor rule).
- **Strings**: every new string (the window, the ribbon's part tabs, Family Types, the report, the conflict dialog, the host
  option) in all the languages of `ui/src/i18n`.
- **Extend, never break**: today's editor stays working, the same commands, until the window has everything it has; a part made in either way is the same part.
- **Browser edition**: §4.1 (a browser tab through the opener; a worker of its own for a part with no project; files by download
  or the File System Access API). `pnpm check:web` budgets unchanged: the part workspace is the same code, no new lazy part.
- **Command catalogue**: `part.*` and the new `studio.*` commands and queries go into `scripts/command-catalogue.mjs` (the MCP
  bridge and `lapinbim` can open, edit and load a part by document); `--check` kept fresh.
- **The guide and the film**: `docs/user/studio-parts.md` and `families.md` (and their Romanian pages) rewritten around the window
  ("Make a part, step by step" in the editor window; Edit in place as its own section); the scenes `parts-editor` and
  `studio-part` in `scripts/user-docs/scenes.mjs` retaken in the window, a new scene per stage (Family Types and Flex, Load into
  project and its report, a conflict, a door with its host option); the `studio-parts` tutorial film (its `parts-editor`
  scenario in `../lapin-film`) redone after P4 with the window, following the lessons of 12.12.2026 (a furnished room to load into,
  zoom on the part, real values).

## 8. Stages

Each stage ships on its own, behind nothing: the in-canvas editor keeps working through all of them.

| Stage | What | Size | Risks |
|---|---|---|---|
| **P1. The part document and its window** | The host's document table, `document` on `doc.*`, `session.bind`, `part.open/list/save/close`; the part document's model (§2.2) with resources copied; its own recovery journal; the desktop window `?document=` with the part workspace (ribbon filtered to today's editor tools, the part browser, Parameters); Save, Save to library; a first **Load into project** (the library's update in place, today's report); **Edit part** on a placed part and on Library cards. Tests: two documents, undo in each apart, the project's diffs untouched by part commands, a part edited and loaded with GlobalIds kept, recovery of a part document. | L (2–3 weeks) | Code that assumes one session: statics and caches keyed by model or by entity id across sessions (the part sketch solve cache, `LinkedModels.Loader`, `Session.AppVersion`, the extension host, the render's instancing), diffs broadcast to every client; the window's start time. |
| **P2. Part views and reference planes** | Ref. Level, Front, Right, Back, Left, {3D} made by the document, crops by the part's box, settings in `editor`; `def.planes` with labelled dimensions, sketches on named planes; planes drawn and picked in every view. | L (2 weeks) | Dimensions between planes labelled with parameters are new in views (today only in sketches); elevations fixed on the part origin, not a project's markers. |
| **P3. Family Types and Flex** (built, 5326–5331) | The Family Types dialog (sizes as columns), test values, Reset, **Flex all sizes** (`studio.flexSizes`), min/max. | M (1 week) | Little: the parameter and size commands exist; the preview's speed on parts with many sizes. |
| **P4. Load into project, done fully** (built, 5337–5343) | `studio.loadPart` with `key`, the rename log, resources merged, the preview and report, the conflict check by base hash (Overwrite / Load as new / Cancel), Load and close, the close prompt. `perf:guard`. | M (1–1.5 weeks) | A definition loaded into a project whose own types or materials differ (members retargeted); a guest changing the part meanwhile. |
| **P5. One editor, no templates** (changed by the owner, §4.4; built, 5345–5347) | New part… opens the window on an empty part; the category, IFC class and predefined type chosen in the editor's Properties (with nothing selected), every tool in the one ribbon whatever the class. No template files, no chooser, no Save as template. | S (a few days) | Little: the class and category are today's `def.ifcClass`; the ribbon shows the same tools for every class. |
| **P5b. The host option** | For a class that needs a host (door, window, a wall-hung fixture): a test host in the same editor, the `void` body, hosted placing in a project. After `docs/plan-hosting.md`'s host system. | L (2–3 weeks) | Depends on the host plan; overlaps the native door and window tools (kept apart: those stay the configurators). |
| **P6. A part with no project** (built on the desktop on 02.01.2027, decisions 5394–5400; the web decided, P6b) | Open a `.lapinpart` from the start screen, File → Open and the system (file association); ~~the web's own worker for it~~ the web's part document in its opener's worker (decided, not built: P6b); Load into a project opened later. | M (1 week) | The web opener transport and what happens when the project tab closes; file association on Linux packages. |
| **P6b. The web's part tab** | The document table in the browser engine (`Lapin.Browser`), `OpenerTransport`, the opener tab closing (§4.1). Until then a part file opens in place on the web. | M | It needs the wasm build (the wasm-tools workload) to be tested; two tabs on one worker. |
| **P7. Import into the editor** | STEP into the part document, Save as part → editor, the extension hook `IPartDocuments.Open` (contract 1.7), SolidCraft wired in its own repo. | S–M (1 week in the open repo) | The contract's minor bump; a STEP body of triangles is fixed, so the editor says which bodies take no parameters. |
| **P8 (later). A tab inside the main window** | The part workspace as a document tab of the main window (per-document stores kept aside and restored), if the owner wants it after using the window. | XL | Every store that holds the model; a big project's scene dropped and rebuilt at each switch. |
| **P9 (later). The project as a ghost** | *Show project* in the window: the project around the placed part, read-only merged batches. | M | Drawing another session's geometry in a window bound to one document. |

Guide pages, scenes and translations go with each stage; the film is redone after P4.

## 9. Open questions for the owner (answered 01.01.2027: § Owner's answers)

1. **A window first, or a tab inside the main window?** Recommended: **a window** (and native tabs on macOS, a browser tab on the
   web). It isolates the part's interface for free and reuses the detached windows; a tab inside the main window is P8, if wanted
   after using the window.
2. *(Superseded by the owner's answer 3: no templates.)* **Which templates first?** Recommended: **Generic model, Furniture, Casework** in P5 (what parts are used for today), then
   Lighting, Plumbing fixture and Column; **Door and Window** after the host system (P5b).
3. **Does Edit in place stay?** Recommended: **yes**, on Tab and double click as today, renamed *Edit in place*; **Edit part**
   opens the window. Revisit after P4 with testers' use.
4. **Must a project be open?** Recommended: **no** (P6): a `.lapinpart` opens alone, and a library of parts can be made without
   a project, as Revit's family editor does.
5. **The name.** Recommended: keep **Parts editor** for the window (the word users already know from the guide and the film);
   *Edit in place* for the in-canvas mode; the file stays `.lapinpart`.
6. **Three-way merge when the project's copy changed?** Recommended: **no** for now; Overwrite, Load as a new part, or Cancel
   (§5.5).
7. *(Templates superseded by the owner's answer 3; P2 came first.)* **Reference planes labelled with parameters (P2) before templates (P5)?** Recommended: **yes**: templates are built from
   planes, as Revit's are.

## Owner's answers (01.01.2027)

1. **Window first.** The editor opens in its own window (a native tab on macOS, a browser tab on the web); the tab inside the
   main window stays for later (P8).
2. **Edit in place stays**: today's in-canvas mode, renamed **Edit in place** (Tab or a double click on a placed object).
   **Edit part** opens the editor window.
3. **No templates** (the owner's own answer, replacing the recommendation): *"am putea face un sistem fara sabloane - ceva mai
   semenea cum avem acum - inventor - solidworks - practic sa punem toate functiile in acelasi motor"* ("a system without templates,
   more like what we have now, Inventor or SolidWorks: put all the functions in the same engine"). No category templates and no
   template files: one editor with every tool, the part's category or IFC class a property chosen in the editor, as today. Hosted
   parts (doors, windows) get a host option or a test host inside the same editor when their class needs one, still after
   `docs/plan-hosting.md`. §4.4, P5 and P5b rewritten so; decision 5300 changed.
4. **Load into project when the project's copy changed**: Overwrite / Load as a new part / Cancel. No three-way merge.
5. Unanswered, the plan's recommendations taken: **no project needs to be open** (P6); the name **Parts editor** is kept for the
   window and the file stays `.lapinpart`; **reference planes (P2) come before the rest**.
