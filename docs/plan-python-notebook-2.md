# The Python notebook, second part: results, references, re-runs, context (proposed)

Asked by the user on 15.12.2026 (in Romanian), after EngineeringPAD (`../EginnersingPAD`, the user's own CalcPAD-like calculation document): the notebook of decision 897 (`docs/plan-python-notebook.md`) to become more than a script editor, with the AI assistant writing cells. Five wishes:

1. More kinds of cells, among them a **result cell** with an id of its own that a **document** (`docs/plan-documents.md`) can load on demand.
2. **Prompt cells** where the assistant writes code cells.
3. A code cell **run again replaces what its last run made**, in one undo step.
4. Elements and geometry **picked with the mouse** in the open session become **references** in the Python code.
5. The code, text and prompt cells above a prompt cell are its **context**.

Decisions 3500–3505 (`docs/decisions-pending.md`), approved by the user on 15.12.2026 with every proposal of §4; stages 1 and 2 started the same day. Open, MIT, in the `scripting` module; the contracts of decisions 489 and 897 stay: a notebook is still a `.py` file with `# %%` markers that runs from a terminal, a run is still one undo step, generated code is never run by itself.

**Status of stage 2 (15.12.2026): built** on branch `feat/notebook-stage2`. A cell run again replaces what its last run made in its one step (`doc.begin {outputs}`, `Session.ScriptOutputs.cs`): delete, restore where unchanged since, run, the old GlobalIds given again per class in order (`History.Reuse`); hand-edited outputs asked about (Replace them / Keep mine / Stop the run); `replace`/`append` per cell (`NotebookCell.runMode`); Run all runs its cells one after the other in one step, each element attributed to its cell (`doc.cell`); `LapinScriptOutputs` saved in the package for project scripts, session only for the others, never in IFC; Select / Delete what this cell made. Left: `key=` pairing on create commands; *Made by script X, cell Y* in Properties (the `scripting.madeBy` query exists, the panel line does not); relationship-only edits (an element moved to another storey) are not seen as hand edits; an element of the user's hosted in a generated one goes with it when it is replaced, as with Delete. Details in `docs/python.md` (A notebook cell run again replaces what it made).

**Status of stage 4 (15.12.2026): built** on branch `feat/notebook-stage4`. `# %% [result] id="…"` cells (the marker only), `lapin.out` (`value`, `table`, `md`, `chart`, `view`, `to`, `items`; `python/lapinbim/_out.py`) collected per cell by the kernel and sent before the commit as `scripting.writeResults`, in the run's one step (Undo brings the previous result back); each run of a cell clears and refills what it wrote. One `LapinNotebookResult` entity per notebook and result (`NotebookResults.cs`) with its provenance (cell, time, code SHA-256, Lapin's version, the model's fingerprint); saved for project scripts, with a readable copy `results/<script>#<id>.json` in the package (not the `results/<notebook>/<id>.json` folder of §1.4: a package text part is one file name in its folder), session only for others, never in IFC. A view's picture is an SVG the engine draws (`ViewPictures`, shared with the HTML export's page layout), not a raster. Stale on ask (`scripting.results`/`scripting.result`): the cell's code (the window's cells, or a project script's own) or the model's content fingerprint. `ResultCell.tsx` shows values (a length in metres in the project's units), tables with totals, Markdown, small SVG charts, view pictures, provenance on hover, a Stale mark, Clear; a missing result cell is added under the cell that wrote it; a result's summary goes into the prompt transcript. Left: the browser edition shows no notebook (results are readable there through `scripting.results`, used by stage 5); a result id renamed in the `.py` orphans the stored result until the cell runs again; no chart axes' labels or legends beyond series names; a picture of a 3D view.

**Status of stage 7 (15.12.2026): built** on branch `feat/notebook-stage7` (decision 3506, §5.1). Units in the formula language, opt-in: `CalcLines.cs` (a tree parser with the formulas' operators, precedence and functions, so a line is shown with its values put in) and `CalcUnits.cs` (dimensions, SI and the building and structural units, unit products shown as `kNm`, `kN/m²`, `W/(m·K)`); sums and comparisons of different kinds fail naming both, a value is held in SI and shown in the unit it was made of or one asked for (`| kNm`, `-> MPa 0.00`). Parameter formulas, live text and schedules go through `Expr` unchanged (a formula with a unit still fails there); the same unit-less cases give the same numbers through both. `calc.evaluate {source, inputs}` (core, so the browser engine has it) gives each line's value, unit, rendered parts and error with its column. The `# %% [calc]` cell (`calc.ts`, `CalcCell.tsx`), commented like Markdown in the `.py`; Run computes it in the kernel when Python is started (`lapin.calc.run`, `python/lapinbim/_calc.py`: the namespace's numbers in, the names out as floats in SI, `lapin.calc.values` with their units), else in the engine alone with the calc cells above; Run all runs it in its place. Shown in the Note view, written by Make a document as a paragraph per line, summarised in a prompt's context. Left: model fields (`{Wall.Length}`) are not read by calc lines; values are not shown in the project's length unit nor with the document's decimal mark; no LaTeX/KaTeX rendering (names in italics, subscripts and superscripts in HTML); the browser edition shows no notebook (its engine answers `calc.evaluate`); no guide scene.

**Status of stage 6 (15.12.2026): built** on branch `feat/notebook-stage5-6` (decision 3513). **Note view** in the notebook's bar (`NoteView.tsx`, `note.ts` `noteItems`): Markdown rendered, code cells folded to their first line with Show code, reference cells as a short list (name, kind, count, part), result cells in full, prompts hidden. **Make a document** (a project's notebook only) sends the cells (prompts left out) to `document.fromNotebook` (`Lapin.Platform/Documents/NotebookNote.cs`): Markdown cells become the document's headings, paragraphs and lists through the same `DocMarkdown` as a result's text, result cells become `result` blocks (stage 5, with their provenance line); the document opens in the editor, and prints and exports through the documents' one path. Each generated block carries its cell's id and a hash of what was made (`nb`, `nbHash`); made again, the document keeps its id, the blocks the user added after the cell they followed (at the end when the cell is gone), and a cell's blocks the user edited (said in the notice); a duplicate is the user's own, and Update from template on a note says to make it again from its notebook. Left: no code in the document (it has no code block; the code stays in the notebook); the reference cells are not written into the document; a note's page is A4 with the page number in the footer, its style changed in the document's Style tab; no guide scene.

**Status of stage 5 (15.12.2026): built** on branch `feat/notebook-stage5-6`. The document block `{"kind": "result", "source": "script:<script>#<id>", "show"?, "provenance"?}` (`Lapin.Platform/Documents/DocumentResults.cs`, filled in `DocumentFill`, checked by `DocumentBlocks`): values with their units (a length or an area as the documents write them, other units as given, the document's decimal mark), tables as the document's tables with their total row, Markdown as the document's headings, paragraphs and lists (`DocMarkdown`, read literally: no fields), charts as pictures laid out number for number as the panel's (`ResultCharts`, ported from `results.ts`, the same cases tested on both sides), views drawn again by the engine at their scale, then a provenance line; PDF vector, DOCX and ODT through the pictures the interface makes from the pens, as every document picture. A stale result is shown as saved with a `stale:<source>` mark, a missing or session-only one with `result:<source>`; both are listed in To complete and at export. The documents read `NotebookResults` in the platform, so they need no scripting module (without it a project keeps no results); the model's fingerprint now leaves out the written documents, so editing a document never makes a result stale. Editor: Insert → Notebook result… (`scripting.results`, the session's own greyed), the block's settings (Result, What it shows, Provenance line) and Update on the block, which opens the notebook on the project's script and runs the cell that writes the result through the platform's `notebookBridge` (the trust prompt as for any project script; a notebook with unsaved edits is never replaced). Left: the saved picture of a view is not what a document prints (it is drawn again; the same while the result is fresh); no guide scene; Update for a result written by a Run all runs only its cell.

**Status of stage 8 (15.12.2026): built** on branch `feat/notebook-stage8` (decision 3507). `lapinbim.easy` (`python/lapinbim/easy.py`): `wall slab column beam door window room` with their usual arguments by position, the current storey by default (the window now tells the engine which, `script.selected {ids, storey}` / `script.selection`, `ScriptHost.cs`; else the ground floor) or `storey=` as a name, an elevation or an element, `type=` by name, every other argument of the command as a keyword; `walls slabs columns beams doors windows rooms elements selected storey storeys use_storey`; units as plain SI floats (`m cm mm km … kN MPa deg`). The creators' table is written from the catalogue by `scripts/python-easy.mjs` (`_easy_gen.py`, `easy.pyi`, `easyApi.generated.ts`; `--check`, failing when a command or argument it names is gone). Pre-bound in the notebook's kernel namespace (and hidden from the variables the assistant is told about), not in a plain `import lapinbim`. The assistant: the system prompt and the context pack (a Short API block, recipes in the short form) prefer it; the validator checks a short call's keywords and positional count. Tests: `test_easy.py` (26, four against a real engine), `validate.test.ts` (2), `contextPack.test.ts` (1). Left: no short names for roofs, stairs, MEP or the other modules (the full calls); a door or window on a wall made in the same `lapin.batch()` needs `lapin.step()` (a batch cannot pass an id on); the notebook's calc cells (stage 7) share the unit names but not yet the values; hovering a short call in the editor shows its signature only through the stubs (`easy.pyi`); not tried in the running app.

**Status of stage 3 (15.12.2026): built** on branch `feat/notebook-stage3`. `lapin.ref.elements/edge/face/point/parts` in `lapinbim` (`_ref.py`), a gone element failing with its name and count; the engine's `elements.parts`, `elements.part`, `elements.partAt` (`ElementParts.cs`, `IElementParts` served by `ArchitectureParts` and `StructureParts`): walls (axis, exterior, interior, top, bottom, start, end), floors (top, bottom, outline, sides), beams and columns (axis, faces), pitched roofs (ridge, eave, top, outline), footings by their named faces, any element's raw `face:n` / `edge:n` marked fragile; the `# %% [refs]` cell kind with chips (lit in the views on hover, red with Re-pick when gone), Pick (Ctrl+Shift+R) with Elements / Point / Part modes and Use selection, the name proposed and the line written at the cursor or into the refs cell; references described in the prompt's transcript. Left: curtain walls, doors and windows, stairs, railings, Studio solids, MEP and flat roofs or vaults have no named parts beyond an outline (raw faces only); the elements' openings are not listed in the prompt's description (the model reads them through `lapin`); hovering a `lapin.ref.*` line in the editor does not light it (the chips do); the guide's scene for picking is not made. Details in `docs/python.md` (References picked in the model).

## 0. What exists (15.12.2026)

- `ui/src/modules/scripting/notebook.ts`: cells `code`, `markdown`, `prompt`; ids `c1, c2…` made per session (not saved); outputs per session only.
- A prompt cell writes the code cell right after it (`targetCodeCellIndex`); its context is the code of the cells above (`codeContextAbove`, 4000 characters), the kernel's names, the model and the selection (`contextPack.ts`). Markdown and earlier prompts are not sent.
- Each Run is one engine step (`doc.begin`/`doc.commit` in `ScriptHost.cs`); a second Run of the same cell adds a second copy of what it creates.
- Python reads the window's selection (`lapin.selection()`, `script.selection`), and `lapin.ui.element(...)` asks the user to pick, but nothing picked is written into the code.

## 1. Decisions proposed

### 1.1 Stable cell ids, kept in the file (3500)

A cell's id is written on its marker, as Jupytext writes cell metadata: `# %% id="k7f2"`, `# %% [markdown] id="intro"`. An id is made once (4 characters, unique in the notebook) and never changes; the user may rename it (`loads`, `check-beams`). A file without ids gets them when the notebook first saves it; a plain `.py` without markers still saves byte for byte. Everything below (replacement, results, document links) is keyed on these ids, so they must survive moving, editing and reopening a cell.

### 1.2 The context of a prompt (3501)

A prompt cell's context is **everything above it, in order**, as one short transcript:

- markdown cells: as notes (headings kept whole);
- each earlier prompt with the code cell it wrote: as a request and its answer (the best few-shot examples a small model can get: the user's own words and the code they kept);
- other code cells: as code;
- result cells: their summary (§1.4), never the whole table;
- reference cells (§1.5): names, classes and what each holds;
- then, as today, the kernel's names, the matching catalogue commands, the recipes and the model.

A budget per model (small models ~3000 tokens): the nearest cells are kept whole, older ones shrink to their first line (prompts and headings) and then drop, with the count of what was left out. A cell can be left out by hand (**Not in context**, `# %% nocontext`). Cells *below* the prompt are never sent.

A prompt may answer with more than one cell (the model separates them with `# %%` markers): a markdown cell explaining, the code, a result cell. They replace the cells the same prompt wrote last time (the prompt remembers their ids); Ctrl+Z in the notebook brings the earlier text back. The model is the assistant's (`codeModel`, Ollama today); when the assistant gains other providers, the notebook uses the same setting.

### 1.3 Run again replaces (3502)

The engine keeps, per notebook and cell, **what the cell's last run made**: the GlobalIds it created and, for the elements it changed but did not create, their values before the run (an inverse diff). Run on a cell then does, inside its one step:

1. delete what the last run created (still in the model);
2. put back the values it changed on other elements, where nobody changed them since;
3. run the cell;
4. **give the new elements the old GlobalIds** in the order they come (same IFC class, n-th created gets the n-th old id; `key=` on a create command pairs them exactly). Tags, dimensions, sheets, schedules and links that point at the old elements keep working: the standing rule that what is regenerated keeps its ids.

Ctrl+Z undoes the whole re-run and brings the previous result back. What cannot be done cleanly is said, not guessed: an element the cell made and the user moved by hand since (asked once: replace / keep mine / stop), a value changed by someone else since (kept, listed). Elements the cell deleted are not restored (the user re-runs from a state where they exist, or Undo).

- **Per cell**: `# %% replace` (the default for cells that create) or `# %% append` (each run adds: a cell meant to place one more column).
- **Run all** replaces every cell's output, still one step. **Restart and run all** too.
- **Select what this cell made** and **Delete what this cell made** on the cell's menu; an element's Properties show *Made by script X, cell `loads`*.
- Where it is kept: a project entity `LapinScriptOutputs` (notebook key, cell id, GlobalIds, inverse diff, the run's code SHA-256), saved in the `.lapin` package, **not** a property set on the elements (IFC exports stay clean). A loose `.py` outside the project gets it for the session only.

The ownership is recorded by the engine from the step's own diff (what was created and changed between `doc.begin` and `doc.commit`), so no `lapinbim` call has to cooperate, and code from a terminal works the same once it passes a cell id.

### 1.4 Result cells (3503)

A new kind, `# %% [result] id="loads"`: a panel of what a code cell produced, for reading and for documents. A code cell writes into it with `lapin.out` (`lapinbim`):

```python
lapin.out.value("A_slab", 84.2, "m²", label="Floor area")
lapin.out.table(rows, columns=["Mark", "Length", "Volume"], total=True)
lapin.out.md("All 12 beams pass: utilisation ≤ 0.87")
lapin.out.chart(x=spans, y=moments, kind="line", title="M_max per span")
lapin.out.view("Plan Ground floor", scale=100)      # a picture of a view, drawn by the engine
lapin.out.to("loads")                               # which result cell (default: the cell right below)
```

- A result is **saved with the project**, unlike printed output: values, tables, the picture, and its **provenance** (notebook, cell, run time, the code's SHA-256, Lapin's version, the model's revision), as EngineeringPAD saves `results.json` (its PLAN-v2 §3.5). It opens instantly and can be read without Python (the browser edition, a colleague without Python).
- It is **stale** when its cell's code or the model changed since (shown on the panel and wherever it is used), never silently out of date.
- Its summary (first line, numbers with units, table size) is what prompts below it see (§1.2).
- In the `.py` the result cell is only its marker; the content lives in the project (`results/<notebook>/<id>.json` in the package).

### 1.5 References picked in the model (3504)

A **reference cell** (`# %% [refs]`) is Python written by the interface, so it still runs from a terminal:

```python
# %% [refs]
north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")
ridge       = lapin.ref.edge("3Bx…", "ridge")          # a named part of an element
roof_face   = lapin.ref.face("0Kq…", "top")
p_entry     = lapin.ref.point(12.40, 3.05, 0.00, storey="Ground floor")
```

- **Pick**: a button on a code or reference cell (and Ctrl+Shift+R) starts picking in the plan or the 3D view: elements, or with the snaps a point, an edge, a face. Enter ends; the reference is inserted at the cursor (or added to the refs cell) under a name the user types (proposed from the class: `walls`, `beam_1`). **Use selection** turns the current selection into one.
- Geometry is named by what it **means** where Lapin knows it (a wall's `axis`, `exterior`, `interior`, `top`; a slab's `top`, `bottom`; a beam's `axis`; a roof plane's `ridge`, `eave`), so it survives the element being rebuilt; a raw face or edge index is the fallback, marked as fragile.
- Hovering a reference highlights it in the views; a reference whose element is gone fails its cell with a clear line ("`north_walls`: 1 of 2 walls no longer exists"), and **Re-pick** fixes it.
- References are part of a prompt's context (§1.2): "make a lintel over each opening of `north_walls`" works because the model sees the walls, their class and openings.

### 1.6 Results in documents (3505)

A document block `{ "kind": "result", "source": "script:<notebook>#<result id>", "show": ["values", "table", "chart", "view"]? }`. **Insert → Notebook result…** in the document editor lists every result in the project (notebook, cell, when, stale or not). The document shows the saved result as it is; a stale one is marked in the preview and listed at export, like an empty field. **Update** opens the notebook and runs that cell (trust asked as for any project script); a document never runs Python by itself. The PDF and DOCX exports print values with their units, tables as the document's tables, charts and views as pictures.

## 2. From EngineeringPAD

EngineeringPAD is a calculation document (text, formulas with units, tables, geometry, beams, charts, references and traceability), in TypeScript. What the notebook takes from it:

- **Now (in §1.4)**: results saved with provenance and the stale mark; one name per block, the id kept separately from its shown name.
- **Calculation-note view** (stage 6): the notebook shown as a document: code folded away, markdown, formulas and results printed, ready for a dossier.
- **Later, to decide**: EngineeringPAD's blocks (Math with units and LaTeX with substituted values, Table, Beam) as cell kinds in the notebook, their names shared with the Python namespace. This needs EngineeringPAD's kernel published as a package and its licence settled (its `package.json` has none today); it should not be copied in.

## 3. Stages

| Stage | What | Where | Model |
|---|---|---|---|
| **1. Ids and context** | ids on the markers (§1.1), the prompt's context from every cell above with a budget, multi-cell answers replacing the prompt's earlier cells, Not in context | `notebook.ts`, `ai.ts`, `contextPack.ts`, `ScriptPanel.tsx` | Sonnet |
| **2. Re-run replaces** | the step's diff kept per cell, delete + restore + run + GlobalIds reused, conflicts asked, replace/append, Select/Delete what this cell made, `LapinScriptOutputs` saved and upgraded | `ScriptHost.cs`, `Lapin.Platform` (session, diffs), `Lapin.Package`, `store.ts` | Opus |
| **3. References** | `lapin.ref` in `lapinbim`, named element parts in the engine, picking in plan and 3D, refs cell, highlight, Re-pick | `python/lapinbim`, engine element parts, `ScriptPanel.tsx`, the views' pick tool | Opus (engine), Sonnet (UI) |
| **4. Result cells** | `lapin.out`, the result entity with provenance and stale, the panel (values, table, chart, view picture), summaries for prompts | `python/lapinbim`, `ScriptHost.cs`, `Lapin.Package`, `ResultCell.tsx` | Opus (engine), Sonnet (UI) |
| **5. Results in documents** | the `result` block, Insert → Notebook result…, stale at export, Update | `Lapin.Platform/Documents`, the document editor | Opus (engine), Sonnet (UI) |
| **6. Calculation note** | the notebook as a document, printable | `ScriptPanel.tsx`, the document export | Sonnet |

Each stage: tests (vitest, `python/tests`, xUnit), the strings in every language, `docs/user/python.md` and `docs/user/ro/python.md` with their scenes (the AI scenes need Ollama on the machine making the guide), `node scripts/command-catalogue.mjs --check` for the new `script.*` commands.

**Status.** Stage 1 built on 15.12.2026 (branch `feat/notebook-stage1`): ids, `nocontext`, `replace`/`append` and `wrote` on the markers (unknown metadata kept), the transcript context with a per-model budget (`promptContext`, `contextBudgetFor`: models up to 9B get half of ~12,000 characters), multi-cell answers replacing the cells the prompt wrote (`applyAnswer`), the id label and Not in context on the cell bar. Left: result and refs cells in the transcript (stages 3 and 4), Ctrl+Z over a regenerated answer in the notebook.

## 4. Questions for the user

1. **Replacement when the user changed a generated element by hand**: ask each time (proposed), or always regenerate, or always keep the user's change?
2. **Ownership on the elements**: in the project only (proposed, clean IFC), or also a `Lapin_Script` property set exported to IFC?
3. **Results of a loose `.py`** (not a project script): session only (proposed), or a sidecar file next to it?
4. **A document's Update**: only open the notebook and run the cell (proposed), or allowed to run it in the background when the script is trusted?
5. **EngineeringPAD**: stay separate with ideas taken (proposed), or become the notebook's calculation cells, and under which licence?

**Answers (15.12.2026):** the user agreed with every proposal: 1. ask each time; 2. in the project only, no property set; 3. session only; 4. Update only opens the notebook and runs the cell; 5. EngineeringPAD stays separate, ideas taken.

## 5. Recommendations: a simpler way to write (15.12.2026)

The user asked whether Python's syntax could be simplified, or Lapin get a language of its own with a simple syntax. Recommended answer, recorded at the user's request as recommendations for after stages 1–2 (decisions 3506–3507, proposed):

**No new general language, and no preprocessor over Python.** The assistant's local models write Python well and would invent mistakes in a language they never saw; a language of Lapin's own needs its parser, errors, editor, debugger and documentation kept forever; what users learn would be useful nowhere else. A preprocessor (`5 m` for `5*m`) would make the file no longer Python: it would not run from a terminal or open cleanly in other editors, and would confuse the models. Simplicity comes from two places instead.

### 5.1 Calculation cells on Lapin's formula language (3506)

A new cell kind `# %% [calc]`, one assignment per line, as in CalcPAD and EngineeringPAD:

```
# %% [calc] id="beam"
# L = 6.0 m
# q = 12 kN/m
# M = q·L²/8
```

shown as `M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm`.

- The language is the one Lapin already has (`engine/src/Platform/Lapin.Platform/Expressions.cs`, used by parameter formulas, live text `{= …}` and schedules), extended with **units** (checked, converted, shown in the project's units) and the rendered form with values substituted. One expression language for the whole application, not a second one.
- The names it defines are seen by the Python cells below (as plain floats in SI, or values with units) and it reads the Python namespace's numbers and the model's fields (`{Wall.Length}` as in formulas). No loops, no conditions beyond what formulas have: what needs logic is a Python cell.
- Evaluated by the engine, so a calc cell works without Python and in the browser edition; it is what the calculation-note view (stage 6) prints.
- EngineeringPAD stays separate (answer 5); its unit rules and rendered form are the reference, rewritten, not copied.

### 5.2 A shorter Python API over `lapinbim` (3507)

Python's syntax is already simple; what is long is the calls. A thin layer, `lapinbim.easy` (pre-imported in the notebook as plain names), over the unchanged `lapinbim`:

| Today | Shorter |
|---|---|
| `lapin.architecture.create_wall(storey_id=s, start=[0,0], end=[5,0], height=3.0)` | `wall((0, 0), (5, 0), h=3)` |
| filtering `lapin.elements()` by class and storey | `for w in walls(storey="Ground floor"):` |
| a storey id looked up first | the current storey by default, a name or an elevation accepted |
| numbers in metres only | units as values: `30*cm`, `5*m`, `12*kN/m` (converted to SI) |
| `lapin.selection()` | `selected()`, `selected(walls)` |

- Generated from the command catalogue where it can be (short name, the usual arguments positional, defaults from the current storey and type), plus a few hand-written helpers; documented in `docs/python.md` and fed to the assistant's context pack, so prompts produce the short form.
- `lapinbim` and every script written so far stay valid; the short names are an extra, the full calls the reference.

### 5.3 Stages

| Stage | What | Model |
|---|---|---|
| **7. Calc cells** | units in `Expressions.cs`, `calc.evaluate` (rendered lines), the cell, names shared with the kernel | Opus (engine), Sonnet (UI) |
| **8. Short API** | `lapinbim.easy`, units, generation from the catalogue, the context pack's recipes in the short form | Sonnet (Python), Opus if the engine changes |
