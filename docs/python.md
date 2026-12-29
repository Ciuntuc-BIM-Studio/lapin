# Lapin from Python: the `lapinbim` package

Every Lapin tool is an engine command with JSON arguments and one undo step. `lapinbim` (in `python/`, MIT) sends those commands to the Lapin that is open on this computer, so what a script makes:
- shows at once in the window;
- undoes with Ctrl+Z, one step per command (or per batch).

It is stages 1–4 of `docs/plan-python-scripting.md` (decision 489): the client, the Script panel in the app, the recorder with the project's scripts, and scripts' tools and dialogs with the plug-in header (below).

- **Python 3.11 or newer**, the standard library only: its own WebSocket client over `socket`, the engine's LPF1 frames read with `struct` and `memoryview`, JSON-RPC.
- **127.0.0.1 only**: it drives the engine of this computer, never another's (decision 489, §7). A guest of a shared session has no way in.
- **No dependency**, and none to build it: the package has its own build backend (`python/build_backend/lapin_build.py`).

## Install

```sh
pip install lapinbim                 # from PyPI
pip install ./python                 # from a checkout of lapin-pro
pip install -e ./python              # the checkout's own code, as you edit it
```

## Connect

```python
import lapinbim as lapin

print(lapin.info().product.name)     # the module's own connection, made at the first call
```

### How a program finds Lapin

The desktop app's engine listens on **14912** (L A P I N, the letters' places in the alphabet: 12 1 16 9 14 → 1 4 9 1 2), on 127.0.0.1 only. When 14912 is taken (a second Lapin open, or another program), it takes the next free one: 14913, 14914, … up to 15011; all of those taken, a port the system gives, said on its stderr. `pnpm dev`'s engine stays on 47810 (the Vite proxy's), so a dev engine never takes 14912 from the app. The engine is started with `--port auto` (also no `--port`, or `--port 0`); `--port N` is N exactly, or an error when N is taken.

`lapinbim`, and the MCP bridge in the same way (docs/mcp.md), finds the engines in this order:

1. `LAPIN_PORT`, when set: that port and no other (the Script panel's Python is given its engine's);
2. the host files the engines write while they run: `<user-dir>/hosts/host-<pid>.json`, one per engine, and `<user-dir>/host.json`, the latest started (what older readers read), each `{"port", "pid", "product", "version", "started"}`, removed when the engine stops. A file whose process is gone (killed) is stale and skipped. The user folders: `~/Library/Application Support/ro.ciuntucbimstudio.lapin` on macOS, `~/.local/share/Lapin` on Linux, `%LOCALAPPDATA%\Lapin` on Windows (the repo's `.artifacts/user` under `pnpm dev`). `LAPIN_USER_DIR` names the one folder to read, and then nothing is probed;
3. the ports 14912–15011 and 47810–47819 (a second `pnpm dev` takes the next free one), probed: a fast connect and `GET /health` (half a second each, all at once).

Every port found is confirmed by asking it who it is: `GET /health` (only by a loopback name with the engine's port: `127.0.0.1:<port>` or `localhost:<port>` in the `Host` header; never for a page of another site, docs/plan-web-connect.md) and the WebSocket call `engine.hello` (answered at once, past the queue of calls) both answer

```json
{"engine": "lapin", "ok": true, "product": "lapin", "productName": "Lapin", "version": "0.1.900", "pid": 4242,
 "port": 14912, "project": "/Users/me/House.lapin", "modules": ["core", "architecture", "…"]}
```

so another program listening on 14913 is never taken for Lapin (`project` is null until the project is saved). An engine from before this answers `/health` with `{"ok", "product", "modules"}` and is still recognised.

`lapin.connect()` (and `Lapin()`) connects to the only Lapin open. With several open, it raises `LapinError` listing them (port, product, project) unless told which: `lapin.connect(project="House.lapin")` (the project's path, its file name, its name, or a part of its path), `lapin.connect(product="lapin")`, `lapin.connect(14913)`, or `LAPIN_PORT`. `lapin.engines()` (and `python -m lapinbim engines`) lists them, each as its engine says. `lapin.connect(port)` makes the module's connection to a given port; `lapin.Lapin(port)` makes another one (`with lapin.Lapin() as l: …` closes it).

## Calls

| Call | What it does |
|---|---|
| `lapin.architecture.add_wall(x1=0, y1=0, x2=5, y2=0, height=2.8)` | A command by its namespace and name, typed from the catalogue (below): one undo step. Returns what the command returns (often `{"id": …}`, read as `r.id`). |
| `lapin.execute("architecture.addWall", {"x1": 0, …})` | The same, by the engine's names. |
| `lapin.query("schedule.csv", {"id": …})` | A question that changes nothing; typed too: `lapin.schedule.csv(id=…)`. |
| `lapin.preview("architecture.addWall", {…})` | A command tried on a copy and given back (`doc.preview`): what would be created, changed or removed (`{changed, removed}`) or `{problem}`; nothing changes, no undo step. |
| `lapin.undo()`, `lapin.redo()` | One step back or forward. |
| `lapin.save()`, `lapin.save("/abs/path/house.lapin")` | The project saved, to its own file or to the path. |
| `lapin.info()` | `session.info`: the product, its modules, the commands (name, label), the classes and their fields. |
| `lapin.catalogue()` | The commands and queries with their arguments, and the classes (below). |
| `lapin.quantities(id)` | An element's quantity sets. |
| `lapin.snapshot()`, `lapin.state()` | The whole model as a window gets it (nodes, relations, render); the document's state (`undo_label`, `can_undo`, `dirty`, `path`). |
| `lapin.batch(label, progress=, idle=, timeout=)` | `with lapin.batch("Facades"):` the commands inside as one `edit.batch`: one undo step named `label`; `progress=True` prints its steps done, `idle` fails it when the engine says nothing that long. |
| `lapin.step(label)` | `with lapin.step("Facades"):` a step held open on the engine: one undo step, each command answered at once (below). |
| `lapin.selection()` | What the window has selected now, as elements (the desktop app with the scripting module). |
| `lapin.selected()` | The same, each with its GlobalId, IFC class, name, storey, assembly path and box. |
| `lapin.measure(name, query=… \| expr=…, id=…)`, `lapin.measure_value(name)` | A named measure the engine keeps and tells again (`measure` event) when what it reads changes. |
| `lapin.watch(ids, measures)`, `lapin.watch(ids, script="truss.py")`, `lapin.unwatch(…)` | The `watch` event when another's change touches them; or a project script Lapin runs again (trusted only). |
| `lapin.create_body(ifc_class, body, storey=…, global_id=…, owner=…)`, `lapin.set_body(id, body, attrs=…)` | An element whose body the script computes (`element.createBody`, `element.setBody`; below, *External geometry and live scripts*). |
| `lapin.room_adjacency(ids=None, through=…, max_gap=1.0)` | Each room's neighbours and the walls, slabs or roofs between them, beside and above or below, from the exact faces; no topologicpy (below, *Rooms and their neighbours*). |
| `lapin.bodies(ids, layers=None)` | The elements' bodies as the engine builds them, exact (`element.bodies`): each part's points and planar faces with their holes, never triangles; rooms too. Below, *Using topologicpy*. |
| `lapin.from_topologic(t, ifc_class, …)`, `lapin.to_topologic(ids, kind=…)`, `lapin.topologic_adjacency(cc)` | topologicpy's topologies into Lapin as elements, Lapin's elements out as Cells or a CellComplex (topologicpy is the user's own; below). |
| `lapin.on("diff", f)` | `f(diff)` for every change the engine sends (an edit, an undo, the window's own); returns what removes it. |
| `lapin.model` | The model's entities (below). |
| `lapin.export_mesh(path=None, ids=…, format="glb", …)` | The model as a 3D mesh (`project.exportMesh`, docs/plan-mesh-export.md): written to `path` (absolute), else its bytes in `data`. `ids` (GlobalIds or elements) takes only those, each node keeping its GlobalId in `extras`; a storey's, a building's or the site's id takes the elements it holds (their doors and windows with them). The reply's `unknown_ids` and `skipped_ids` name those the model lacks and those it did not carry (hidden, out of the phase, no body, a storey with nothing to export). Without `ids`, the file of the whole model, as before. Other options as the engine spells them (`view_id`, `phase`, `edges`, `origin`). |
| `lapin.call(method, params)` | Any protocol call (`doc.execute`, `project.new`, …). |

A refused command raises `lapinbim.LapinError` with the engine's own message (the one the user reads in the window); `e.name` is the command. What went wrong beside a call that still went through comes with its reply as `warnings` and is raised as a Python warning of the class `lapinbim.LapinWarning` (`warnings.simplefilter("error", lapinbim.LapinWarning)` makes it an error): a save that could not carry a damaged version part or issued file over from the file the project was read from, the recovery journal not written.

### Names, arguments and units

- A command's **namespace** is what comes before its first dot, in snake_case: `architecture.addWall` is `lapin.architecture.add_wall`, `cutOrder.reset` is `lapin.cut_order.reset`. `lapin.ns("cutOrder")` takes the engine's spelling, `lapin.command("architecture.addWall")` a full name.
- **Arguments** are named only, in snake_case (`storey_id`) or as the engine spells them (`storeyId`); a Python keyword takes a trailing `_` (`from_`). A top-level `None` is not sent (so a default stays the engine's); a dict passed first goes as it is, for what keywords cannot say: `lapin.element.update({"id": w, "attrs": {"name": None}})`.
- An `Element` passed as an argument goes as its id: `lapin.element.delete(ids=[wall])`.
- **Units** are the engine's: metres and degrees (decision 112); no conversion.
- A query named like a command of the same namespace takes `_query`: `lapin.project.location_query()`.

### The command catalogue

What arguments each command reads is not declared in C#: it is found in the engine's source when Lapin is built. `scripts/command-catalogue.mjs` reads every handler (`r.Command("addWall", "Wall", (ctx, a) => …)`): its `a["key"]`, `P(a, "x", "y")`, and the keys of the helpers it hands `a` to (`Args.Ids(a)`, `WallsAlong.Add(ctx, a, …)`, two levels deep), with a type guessed from how each is read (`(string?)` → str, `Json.Number` → float, `TryGetValue<bool>` → bool, `as JsonArray` → list, `as JsonObject` → dict). It writes `engine/src/Platform/Lapin.Protocol/catalogue.json`, which the Lapin.Protocol build regenerates before compiling (when node is there) and embeds.

The engine serves it as **`session.catalogue`** (`CommandCatalogue.cs`): the product's own commands with their label and module, and its queries, each with the arguments from the file. So an installed app, with no source, still has them. The classes and their fields come from `session.info`. The MCP bridge reads the same catalogue (docs/mcp.md).

Keys read further away than the catalogue looks are not listed; the command still takes them (`**kwargs` go as they are), and its error names what is missing. A premium module built elsewhere has its commands listed with no arguments. A command added to the engine shows here after the next build; `CommandCatalogueTests` fails when a registered command is missing from the file.

An argument that holds more than its name and type say carries a note (`// catalogue <key>: …` lines beside the code that reads it, served as the argument's `doc`), which is in the call's docstring and the stubs: `help(lapin.architecture.update_roof)` tells what `attrs.layers` takes. What a command or query gives back, where its source says (`// catalogue returns: …` lines; the scan module's say it for all of theirs), is the entry's `returns`, at the end of the docstring: `help(lapin.scan.detect)`.

What a command or query does, where its source says it (`// catalogue description: …` on the lines just above its registration), is its `description`, at the head of its docstring and in the MCP bridge's `lapin_describe`.

### Commands without a button

Some commands and queries have no place in the interface: they are kept for scripts, notebooks, visual graphs and the MCP bridge (the command triage of 24.12.2026). Each is described in the catalogue and tested; by module:

- **analysis**: `analysis.strutAndTie`, a plane strut-and-tie model you give (nodes, struts, ties) checked to EN 1992-1-1 6.5.
- **architecture**
  - `architecture.buildShell`: a shell's elements built again, changed or not (the interface's Build goes through `applyShell {build}`).
  - `architecture.createCurtainDoorType`, `architecture.createCurtainWindowType`: a door or window type for curtain walls from its leaves or lights, operation and size.
  - `architecture.shellElement`: what of its shell an element was built for.
  - `architecture.noonShade`: the projection a sunshade needs for full shade at noon on 21 June, without setting it (`architecture.shadeAtNoon` sets it).
  - `architecture.stairSketch`, `architecture.stairSketchCheck`: a stair's plan sketch, and what a sketch would make before it is made (the stair sketch board asks both).
- **civil**
  - `civil.addTerrainPoint`, `civil.removeTerrainPoint`: one survey point added to a terrain or taken off it (the interface edits the whole list).
  - `civil.setEdgeArc`: one edge of a civil outline bent into an arc, by its number.
  - `civil.gradingShape`: a grading's edges in space, boundary, rulings, strips and notes.
  - `civil.hardscapeEdges`: a hardscape's top edges at model heights.
- **core**
  - `browser.sets`: the project browser's sets, and whether they are the project's own.
  - `cde.remarks`: a sheet's remarks from reviewed PDFs.
  - `classification.addItems`: items added to a classification system in one step, or changed, by code.
  - `element.features`, `element.frame`: an element's holes, notches and cut ends, and its own frame.
  - `fields.setAlias`, `fields.removeAlias`: one field alias made, changed or removed by name (the dialog writes the whole list, `fields.setAliases`).
  - `fields.importAliases`: field aliases from a file or from a list, `keep` leaving the project's as they are (`library.import` takes the file alone).
  - `library.formats`: every kind of library file Lapin reads and writes.
  - `params.scopes`: the scopes a formula may read on an element.
  - `profiles.summaries`: profiles given, each with its area and mass worked out.
  - `project.geo`: a plan point in map coordinates and longitude and latitude, or the other way.
  - `rules.import`: a `.lapinrules` file brought in and, with `activate: true`, used at once (`library.import` only brings it in).
  - `types.order`, `types.ordered`: a class's whole type order, set or read.
  - `view.hidden3d`: what the 3D view leaves out.
  - `view.planRegions`: a plan's regions.
- **cost**: `cost.estimates`, the project's estimates.
- **ideation**: `ideation.analyze`, a cell complex checked before `ideation.buildShell`.
- **mep**: `mep.electrical`, `mep.heating`, `mep.plumbing`, `mep.ventilation` (every system's result, or one's: `systemId`), `mep.heatLoss` and `mep.airRooms` (every room's); the interface asks per element (`mep.electricalOf`, …).
- **planning**: `planning.stateAt`, each element's state on a day.
- **roofpanels**: `roofpanels.createProfile`, a roof panel profile made from its fields.
- **scripting**: `scripting.cellConflicts`, what a notebook cell made that was changed since (the question before a run that replaces it).
- **structure**: `structure.placeFrame`, another frame of a member-frame type at a point (the interface repeats frames, `structure.repeatFrame`).
- **studio**
  - `studio.partPanelJoints`: a part's panel joints.
  - `studio.partSketchDrag`, `studio.partSketchDragPreview`, `studio.partSketchUpdateConstraint`, `studio.partSketchRemoveConstraint`: a part's stored sketch edited without opening a board, as `studio.partSketchAddConstraint` and `studio.partSketchSetShapes` do (the interface edits it on a board: `studio.editPartSketch`).

### Old names kept for one release

These names still run, as what replaced them, until the release after 0.1.4048; the catalogue lists them with `deprecated: true` and `use`, their docstring starts with "Deprecated", and the visual graphs' node list and the MCP search leave them out. Use instead:

| Old name | Use |
|---|---|
| `studio.createFamily`, `studio.updateFamily`, `studio.deleteFamily` | `studio.createPart`, `studio.updatePart`, `studio.deletePart` |
| `studio.placeFamily {familyId, …}` | `studio.placePart {typeId, …}` |
| `studio.setFamilyValues` | `studio.setPartValues` |
| `studio.familyPreview` | `studio.partPreview` (values that do not build answer `{ok: false, reason}` instead of an error) |
| `studio.exportFamily` | `studio.exportPart` (a `.lapinpart`; `.lapinfamily` files still come in) |
| `studio.importFamily`, `studio.importPart`, `roofpanels.importProfiles` | `library.import {text}` (every library file) |
| `architecture.setBeamBlock {id, spec}` | `architecture.updateSlabType {id, beamBlock}` (`beamBlock: null`: a layered floor again) |
| `architecture.duplicateSunshadeType` | `types.duplicate` |

Removed with no old name kept (nothing maps onto the replacement's arguments): `architecture.setRailingArc` (use `architecture.updateRailing {id, points, arcs}`), `architecture.wallLines` (`view.dimLines {storeyId | id, kinds: ["wall"]}`, curved walls too), `cde.pdfRemarks` (the host's `cde.readPdf {data, name}`), `cde.setIssueVersion` (`cde.issue` records the version itself), `drafting.titleBlockBoard` (`drafting.finishTitleBlock` refuses for the same reasons), `steel.readSketch` (Convert to… says what an outline makes), `studio.outlineSketchView` and `studio.partSketchView` (`studio.editOutline`, `studio.editPartSketch` answer the board already open), `studio.partTypes` (the session's `catalogs["studio.partTypes"]`).

### Editor completion

The published package carries `__init__.pyi` and `catalogue.json` for the Lapin it was made with: an editor completes `lapin.architecture.add_wall(` with its arguments and their types, and `lapin.model.walls`. For the Lapin open now (newer, or an edition with more modules):

```sh
python -m lapinbim stubs                     # beside the installed package (--out DIR elsewhere)
python -m lapinbim catalogue --out c.json    # the catalogue itself
python -m lapinbim info                      # what the open Lapin has
```

## The model

```python
lapin.model.walls                    # IfcWall: a class by the plural of its label (lapin.model.classes lists them)
lapin.model.floors                   # IfcSlab ("Floor")
lapin.model.of("IfcWall", "IfcCurtainWall")
lapin.model[id]                      # one entity; KeyError when the model has none
lapin.model.storey("Ground floor", 0) # a storey by its name, else its elevation (1 mm), else (no arguments) the ground floor
lapin.model.find("IfcWallType", "Brick 250")   # the first entity of a class with that name
len(lapin.model), list(lapin.model)
```

The entities are read from `doc.nodes` (the entities and relationships as `doc.snapshot` gives them, with nothing built: a snapshot builds every element again; docs/plan-boolean-cache.md; an engine without it is read by `doc.snapshot`) once and kept until the engine sends a diff; then the next read asks again. An `Element` has `id` (its GlobalId), `type` (its IFC class), `name`, `storey` (the storey's id), `module`, `parent` and `attrs`; its attributes read by name too (`wall.height`, `wall.type_id`), and an assignment changes one through `element.update` (`wall.height = 3`: one undo step, or part of the batch or step it is in; the engine refuses a field the class lacks or keeps read-only). It is what the model was when read (an assignment updates its own copy); `refresh()` reads it again, `fields` names its class's fields.

| On an element | What it does |
|---|---|
| `quantities()` | Its quantity sets, as the properties panel shows them. |
| `quantity("NetVolume")` | One quantity's value by its IFC name. |
| `update(height=3)` | `element.update`: its fields changed, one undo step. |
| `rename(name)`, `set_param(name, value, kind=None, pset=None)`, `delete()` | `element.rename`, `element.setParam`, `element.delete`. |

## Batches: one undo step for many commands

```python
with lapin.batch("Facades") as b:
    for x in range(0, 30, 6):
        lapin.architecture.add_wall(x1=x, y1=0, x2=x + 6, y2=0)
print(b.results)                     # each command's result, in order
```

- The commands go together as one `edit.batch {steps, label}` when the block ends: one undo step named by the label (the engine's own "Edit" without one), all or nothing (a step refused, none is kept).
- Inside the block a command returns a `Deferred`, filled when the block ends (`d.id` before then raises). A step cannot use an id made by an earlier step of the same batch; queries go at once and see the model before the batch.
- An exception in the block sends nothing. A batch inside a batch joins the outer one. `undo` and `redo` are refused inside.
- Thousands of single commands are thousands of undo steps and a few seconds; a batch is one call.
- A long batch says how far it is (decision 3402): `lapin.batch("Bars", progress=True)` prints its steps done of all on stderr (`Bars: Running the batch 1200 / 4800`); `progress=f` calls `f(stage, done, total)` (on the reader's thread: keep it short) for every progress the engine sends the call, from the moment its request goes out, the first steps of a short batch too (decision 4387). The engine sends the `progress` event (`{stage: "Running the batch", done, total}`) at most ten times a second, and to the app's window too, which shows its overlay with the count ("A script is editing the model"). While any call runs, the engine sends its caller a `heartbeat` event (`{seconds}`) every 5 s, so `idle=60` fails a batch only when the engine says nothing for a minute, however long the batch takes; `timeout` bounds the whole call. `lapin.call(method, params, timeout, idle=, progress=)` takes the same for any call. `cancel.long` (the overlay's Cancel) stops a batch between two steps, nothing of it kept.

## Steps: one undo step, each command answered at once

```python
with lapin.step("Room") as s:
    w = lapin.architecture.add_wall(x1=0, y1=0, x2=5, y2=0)
    lapin.element.rename(id=w.id, name="South")     # the id is there at once, unlike in a batch
print(s.kept)
```

- `doc.begin {label}` as the block starts, `doc.commit` when it ends well, `doc.rollback` when it raises (the exception goes on): the model as it was. The engine's side is below (`doc.begin`, `doc.commit`, `doc.rollback`).
- While it is open no other connection edits (*A script is editing the model…*); undo and redo are refused inside it.
- A step inside a step joins it (`doc.begin` answers `{joined: true}`; `s.joined`): only the outermost commit or rollback ends it, so an inner step whose exception the script catches keeps what it did in the outer one. A Run in the Script panel is a step, so `lapin.step` inside a script joins its Run.
- A batch may go inside a step; a step inside a batch is refused.

## Events

```python
off = lapin.on("diff", lambda d: print(len(d.nodes), "changed,", len(d.removed_nodes), "removed"))
lapin.on("*", lambda name, data: print(name))      # every event: diff, progress, presence, delivery, selection, measure, watch
off()
```

Handlers run one at a time, on a thread of their own (so they may call the engine). A diff carries the window's meshes too: its arrays are `memoryview`s on the frame (`numpy.frombuffer(part.positions, numpy.float32)` takes one as it is).

## Examples

Four walls round a room, one undo step:

```python
import lapinbim as lapin

storey = next(s.id for s in lapin.model.storeys if s.elevation == 0)
corners = [(0, 0), (10, 0), (10, 8), (0, 8)]
with lapin.batch("Room walls"):
    for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
        lapin.architecture.add_wall(storey_id=storey, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
```

The volume of every wall, and the total:

```python
total = 0.0
for wall in lapin.model.walls:
    v = wall.quantity("NetVolume") or 0
    total += v
    print(f"{wall.name:20} {v:8.3f} m³")
print(f"{'total':20} {total:8.3f} m³")
```

A door schedule, and its CSV written to a file:

```python
sched = lapin.architecture.create_schedule(kind="door")        # door, window, all, lintel, or a module's table
open("/tmp/doors.csv", "w", encoding="utf-8").write(lapin.schedule.csv(id=sched.id))
```

A flat roof's own build-up, bottom to top (`attrs.layers`: each `{material, thickness, role?, name?}`, thickness in metres, role one of structure, insulation, sheathing, membrane, finish, screed, drainage, filter, substrate, vegetation, ballast; the list replaces the roof's layers whole, `[]` goes back to its covering; a material not in the project is made):

```python
roof = lapin.model.of("IfcRoof")[0]
lapin.architecture.update_roof(id=roof, attrs={"layers": [
    {"material": "OSB", "thickness": 0.022, "role": "sheathing"},
    {"material": "Mineral wool", "thickness": 0.2, "role": "insulation"},
    {"material": "EPDM", "thickness": 0.002, "role": "membrane"},
]})
```

Every wall 20 cm higher, one undo step:

```python
with lapin.batch("Walls +20 cm"):
    for w in lapin.model.walls:
        w.update(height=w.height + 0.2)
```

Every wall of the ground floor's top attached to a body over it (a roof, a slab, a Studio solid; `element.attachTo`, one undo step), then what each one's top is attached to:

```python
roof = lapin.model.of("IfcRoof")[0]
ground = lapin.model.storey()
walls = [w for w in lapin.model.of("IfcWall") if w.storey == ground.id]
lapin.element.attach_to(ids=walls, end="top", targets=[roof])
for row in lapin.element.attachments(ids=walls)["elements"]:
    top = row["ends"][0]
    print(row["name"], [t["name"] for t in top["targets"]], top["result"].get("built"), top["problems"])
```

Columns attach both ends, with a mode (`both`, `extend` only, `trim` only) and a gap: every column of the ground floor trimmed under the floor above, then each one's length as built:

```python
floor = lapin.model.of("IfcSlab")[0]
columns = [c for c in lapin.model.of("IfcColumn") if c.storey == ground.id]
lapin.element.attach_to(ids=columns, end="top", targets=[floor], mode="trim")
for row in lapin.element.attachments(ids=columns)["elements"]:
    top = next(e for e in row["ends"] if e["end"] == "top")
    print(row["name"], top["result"]["built"], top["result"]["path"], top["problems"])
```

Scan to BIM (docs/plan-scan-to-bim.md): the ground floor's walls, floors, doors and windows detected in the linked point clouds, the ones that fit the scan within the tolerance accepted in one undo step, the walls seen from one side given 25 cm, then each new element's deviation. These are the same `scan.*` commands and queries the assistant's scan tools use; `help(lapin.scan.detect)` and `help(lapin.scan.accept)` give their arguments and what they return, from the catalogue:

```python
ground = lapin.model.storey()
found = lapin.scan.detect(storey=ground.id, kinds=["wall", "slab", "door", "window", "opening"])
fits = [c for c in found["candidates"] if c["deviation"]["verdict"] == "ok"]
for c in fits:
    print(c["id"], c["kind"], c.get("length") or c.get("width"), c.get("thickness"), f"{c['confidence']:.2f}")
made = lapin.scan.accept(candidates=[c["id"] for c in fits], exterior_thickness=0.25, create_types=False)
for e in made["elements"]:
    print(e["kind"], e["id"], e["deviation"]["p95"], e["deviation"]["verdict"])
print(made["notes"])   # the types used where none matched, the walls laid behind the face scanned
```

## External geometry and live scripts

A program that computes geometry (a generator, a DSL's compiler, a parametric script) works with Lapin through this package, never inside it: it gives Lapin bodies, Lapin keeps them as elements, and each side tells the other what changed. The contract, the four steps (decisions 541–542) and what Lapin deliberately does not do are in `docs/plan-external-geometry.md`.

### Bodies a program computes

```python
import lapinbim as lapin

r = lapin.create_body("IfcMember", {"positions": [...], "indices": [...]},       # a triangle mesh, metres
                      storey="Ground floor", name="Truss T1",
                      global_id=lapin.global_id("truss:t1", "my-generator"),      # stable across runs
                      owner="script:my-generator", attrs={"span": 6.0})
lapin.set_body(r.id, new_body)                                                     # the same element, a new shape
lapin.set_body(r.id, new_body, attrs={"span": 6.5})                                # and its own values set again
```

| Argument | What it is |
|---|---|
| `ifc_class` | Any IfcElement subtype of IFC4 or IFC 4.3 (`IfcMember`, `IfcSlab`, `IfcPump`, …; a standard case is its class); another name makes an `IfcBuildingElementProxy` and the result's `notes` say so. |
| `body` | `{"positions", "indices"}` (each flat, or rows of three: `vertices` and `faces`/`triangles` as numpy N×3 and M×3 arrays come out of manifold3d, trimesh or ifcopenshell), `{"faces": [{"outer": [[x, y, z], …], "holes": [...]}]}` (planar polygons, holes allowed), or `{"parts": [{"name", "color": "#rrggbb", "material", …one of those}]}`. A part's `material` is what it is made of (as `material` below): kept with the part, it hatches, fills and joins the part's cut in plans, sections and elevations and goes into the IFC (one material, or an `IfcMaterialConstituentSet` of the parts'); a part with none is of the element's `material`. |
| `units` | `"m"` (default), `"cm"` or `"mm"`: a program working in integer millimetres sends its numbers as they are. |
| `placement` | A 4×4 matrix (row major) or `{"at": [x, y, z], "angle": degrees}`; the body is then in its own coordinates, so the same body placed many times is stored once. |
| `global_id` | The element's IFC GlobalId (22 characters), refused when the model has it. `lapin.global_id(name, namespace)` makes one from a name (UUID 5, compressed as IFC writes it), the same at every run. |
| `owner`, `attrs` | Who made it (`"script:<id>"` or free text; Properties shows *Made by a script: …*) and the program's own values; both go into the IFC's `Lapin_Intent` and come back on import. |
| `storey`, `name`, `type`, `material` | The storey (id or name; else the lowest), the name, a type's id (`IfcRelDefinesByType`: a definition placed many times), a material: an id or a name (the project's material of that name, made when there is none), or `{"name", "color": "#rrggbb", "category": "Structure", "drawsAs": "asphalt"}`. `drawsAs` says what the material draws as whatever language its name is in (`concrete`, `reinforcedConcrete`, `masonry`, `block`, `aeratedBlock`, `stone`, `steel`, `timber`, `engineeredWood`, `rigidInsulation`, `insulation`, `membrane`, `glass`, `plaster`, `tile`, `sand`, `gravel`, `earth`, `asphalt`, `elastomer`, `none`), so *Conglomerato bituminoso* is not taken for a membrane. A new material takes the colour, category and `drawsAs` given; one the project has keeps its own and the result's `notes` say so. |
| `predefined_type`, `object_type` | The IFC PredefinedType (`"PIERCAP"`, `"ELASTOMERIC"`) and ObjectType, checked against the class as the export writes it: a type the class has in IFC4 or IFC 4.3 is written as it is; one it lacks is written `USERDEFINED`, named by `object_type` (else by the type), and `notes` say so; `USERDEFINED` needs an `object_type`. |
| `ifc_bridge_part`, `ifc_bridge_part_name` | The IFC 4.3 bridge part it stands in (`ABUTMENT`, `DECK`, `DECK_SEGMENT`, `FOUNDATION`, `PIER`, `PIER_SEGMENT`, `PYLON`, `SUBSTRUCTURE`, `SUPERSTRUCTURE`, `SURFACESTRUCTURE`; another word is written `USERDEFINED`), under the project's `IfcBridge`. Elements giving the same kind and `ifc_bridge_part_name` (a pier's stem and cap, `"Pier 2"`) stand in one part; without a name each has its own. IFC4 has no bridge: the element stays on its storey. |
| `ifc_bridge`, `ifc_bridge_type` | The bridge it stands in, by name (decision 3406): a project with two bridges writes one `IfcBridge` each, named so, the elements naming none in the project's „Bridge” as before; its PredefinedType the first of its elements' `ifc_bridge_type` (`ARCHED`, `CABLE_STAYED`, `CANTILEVER`, `CULVERT`, `FRAMEWORK`, `GIRDER`, `SUSPENSION`, `TRUSS`; another word `USERDEFINED`, named by it), else `NOTDEFINED`. Only with an `ifc_bridge_part`, IFC 4.3 only. `IfcLinearPlacement` (placing along an alignment) is not written. |

`set_body(id, body, placement=…, units=…, attrs=…)`: `attrs` (a dict) replaces the program's own values with the body, `None` takes them off, not given they stay (decision 1030); one undo step for both.

A part of the body may say `"smooth": true` (decision 3406): its flats stand for a smooth surface (a varying-depth box girder's webs, folding 1–2° between triangles), so plans, sections and elevations draw its outline and real edges, not the folds; per part, so a pile or a round pier given without it keeps its lines. It is part of the body's content (the same triangles not smooth are another shared body). `IfcTendon` takes `BAR`, `COATED`, `STRAND`, `WIRE` and is written as an IfcTendon (before: a proxy naming it); `IfcDiscreteAccessory` takes IFC 4.3's types (`EXPANSION_JOINT_DEVICE`, `RAILPAD`, `ELASTIC_CUSHION`…), written as they are in IFC 4.3 and `USERDEFINED`, named by them, in IFC4.

The result: `id`, `shared` (the shared body's id: one per distinct content, by SHA-256), `closed`, `triangles`, `notes`. Each call is one undo step (inside `lapin.step` or `lapin.batch`, part of it). The checks: finite numbers, indices in range, at most 2 000 000 triangles and 10 km from the origin, polygon faces planar within 1 mm; a body that is not closed is accepted and reported (its volume is not measured).

A script's element hosts free bars (`rebar.addBar {host: id}` or `host: "auto"`, decision 3403): its box is taken in the frame its placement turns it to (the body's own longest plan direction within it), the bars keep their distance to the nearest face when `element.setBody` or a move changes it, in the same undo step, and their cover is checked against its triangles (inside by three rays, distance to the nearest face; a body of more than 50,000 triangles falls back to its box).

A free bar set along a path (`rebar.addBar {points, count, spacing, path, alignToPath: true}`, decision 3404) turns each copy with the path's direction where it stands (heading and grade, no roll; a path of points on a curve by the curve, a corner over 15° by its pieces), so a curved deck (R 500 m) takes a set per stretch instead of a bar per position. Without `alignToPath` (the default) the copies are moved only, as before. Each copy is a part of its own (`bar:k`); the 3D view draws the turned copies from the first's render turned (`SolidBuilder.Turned`, `Session.TurnedPart`).

A free bar may carry its own `area` (mm²) or `massPerMetre` (kg/m; before the area) in `rebar.addBar` / `rebar.updateBar` (decision 3405; null takes it off): its mass, the quantities, the schedules, the bending schedule and IFC's CrossSectionArea use it, its body stays the nominal `diameter`'s. A 15.7 mm strand: `{"diameter": 0.0157, "area": 150}`, 1.1775 kg/m. `rebar.describeBar` reads back `area`, `massPerMetre` and `ownMass`.

`element.update` may change, on such an element, these alone: `predefinedType`, `objectType`, `ifcBridgePart`, `ifcBridgePartName`, `ifcBridge`, `ifcBridgeType` (a null takes one off), one undo step; any other field is refused.

In Lapin it is an ordinary element: drawn and cut in plans and sections, in 3D, picked, measured (`BaseQuantities`: `NetVolume` of a closed body, `NetSurfaceArea`, `Length`, `Width`, `Height`), in schedules, phases and Visibility/Graphics by its class, moved, rotated, copied (sharing its body, a new GlobalId), hidden and deleted. Its shape is the program's: `element.update`, *Make Studio solid* and *Convert to native* refuse it. The IFC export writes it with its class where Lapin's writer knows the class's attributes, else as a proxy naming it; Lapin reads its own IFC back as the same element, its predefined type, object type and bridge part with it (never made a native wall or slab from its triangles). Properties shows its material and its parts' (read only) and the script's `attrs`. Placing it along an alignment (`IfcLinearPlacement`) is not done yet: its placement is Cartesian.

### The selection, measures and watches

```python
lapin.on("selection", lambda s: print([i["ifcClass"] for i in s["items"]]))
lapin.selected()                         # [{id, globalId, ifcClass, name, storey, path, bbox}, …]

lapin.measure(f"wall.{wall_id}.top")                                  # a built-in
lapin.measure("ridge", id=roof_id, expr="bbox.zmax")                  # a formula over one element
lapin.measure("deps", query="core.dependents", args={"id": wall_id})  # a catalogue query's result
lapin.on("measure", lambda m: print(m["name"], m["was"], "→", m["value"]))

w = lapin.watch([room_id], ["storey.Ground floor.elevation"])
lapin.on("watch", lambda e: rebuild(e["ids"], e["measures"]))
lapin.unwatch(w.watch)
```

- **`selection`**: the window's selection, sent to every connection of this computer whenever it changes (on the desktop; the window tells the host), each element with its GlobalId, IFC class, name, storey, assembly path (outermost first, itself last) and the box of its body.
- **Measures** (`measure.define`, `measure.get`, `measure.remove`, `measure.list`): built-ins `storey.<name or id>.elevation`, `storey.<…>.height`, `element.<id>.bbox` (`[[xmin, ymin, zmin], [xmax, ymax, zmax]]`), `wall.<id>.top`; a formula in Lapin's `Expr` over one element (`attr.<field>`, `qty.<Quantity>`, `bbox.xmin` … `bbox.zmax`); or a catalogue query and its arguments. After each change the host recomputes only the measures that read an element it touched (a query naming no element: every time) and sends `measure {name, value, was, error?}` when the value changed. They are this connection's, gone when it closes; never in the model.
- **Watches** (`script.watch`, `script.unwatch`): the `watch` event `{watch, ids, measures}` after a change by **another** connection (the window, an undo, another program) touching one of the elements (an attribute, or its body rebuilt) or changing one of the measures. Your own edits never fire your watch, so updating your bodies on the event cannot loop.
- **A project script's watch**: `lapin.watch(ids, measures, script="truss.py")` keeps it in the project (`scripting.watch`, one undo step; built-in measures only). After a change it touches, Lapin runs that script again in the Script panel's Python, only when it is trusted on this computer, as its own undo step *“truss regenerated”* right after the change; what a script run changes never sets off a project script; 300 ms after the last change; 60 s at most; a run going on puts it off. Why it was not run shows in the Script panel.

### Examples

- `python/examples/truss_over_room.py`: takes the selected room (or the first), builds a Warren truss over its short side at its ceiling as one `IfcMember` body (owner `script:truss_over_room`, its GlobalId from the room's), watches the room and builds it again with `set_body` when the room changes. `python python/examples/truss_over_room.py` against `pnpm dev` or the app; `--once` builds and stops. `python/tests/test_live.py` runs it against a test engine.
- `python/examples/topologic_bridge.py`: each room's neighbours of a storey printed with the walls between them (`room_adjacency`), the rooms and walls as a topologicpy CellComplex, and an L made by topologicpy pushed into Lapin (below, *Using topologicpy*).
- `python/examples/litestep_bridge.py` (optional, a sketch): a [Lite-STEP](https://github.com/ginnung-tech/lite-step) model (MIT; a Python DSL compiling to IFC4X3 with ifcopenshell) compiled by its own compiler, each product meshed by ifcopenshell and pushed with `create_body`/`set_body` in one step, GlobalIds from the products' names, removed products deleted; `--watch` pushes again at every save. It imports `lite_step` and `ifcopenshell` only when it runs: `lapinbim` depends on neither.

## Using topologicpy

[topologicpy](https://github.com/wassimj/topologicpy) (LGPL-3.0) models space as non-manifold topology: Cells, CellComplexes whose cells share faces, Graphs of what touches what, energy and spatial analysis. It is **the user's own**: installed in the Python the Script panel runs (or any Python a script runs in), never shipped with Lapin, never a dependency of `lapinbim` (decision 1029). `lapinbim` imports it only when one of the helpers below is called; without it they raise `ModuleNotFoundError` naming the running Python and how to install topologicpy there.

topologicpy 0.9.80 runs on PythonOCC (`pythonocc-core`, from conda-forge), else on `topologic_core`. A conda environment is the usual way:

```sh
conda create -n topology -c conda-forge python=3.11 pythonocc-core
conda run -n topology python -m pip install topologicpy
```

Then **Preferences → Python** lists that environment (below) and the Script panel runs it.

```python
import lapinbim as lapin
from topologicpy.Cell import Cell
from topologicpy.Vertex import Vertex

# topologicpy → Lapin: one element; run again, the same element is updated.
prism = Cell.Prism(origin=Vertex.ByCoordinates(5, 5, 1.5), width=2, length=3, height=3)   # Cell.Prism is centred on its origin
r = lapin.from_topologic(prism, "IfcBuildingElementProxy", storey="Ground floor", name="Prism",
                         global_id=lapin.global_id("prism", "my-script"))

# Lapin → topologicpy: rooms and the walls between them as one CellComplex; who touches whom.
rooms = lapin.model.of("IfcSpace")
cc = lapin.to_topologic([*rooms, *lapin.model.walls], kind="cellcomplex")
print(lapin.topologic_adjacency(cc))          # {room or wall GlobalId: [GlobalIds of the cells it shares a face with]}
```

**`lapin.from_topologic(topology, ifc_class="IfcBuildingElementProxy", *, storey, name, global_id, attrs, material, owner="script:topologic", as_parts=False, **create_body options)`** makes an element through `create_body`:

- A **Face, Shell or Cell** is one element. Each face goes as topologicpy has it, an outer loop and its holes (`{"faces": [{"outer", "holes"}]}`); a face not planar within 0.5 mm (a curved face) goes as its triangles (`Face.Triangulate`). Faces are turned so each edge is met once each way, all facing out, when they close: Lapin then measures the volume.
- A **CellComplex** is one element with **a part per cell**, each named by its cell's dictionary (`name`), else *Cell 1*, *Cell 2*…
- A **list or a Cluster** is **one element per member** (a list of results). `as_parts=True` makes it one element with a part per member. `name` and `global_id` may then be lists; one `global_id` is a namespace each member's stable id is made in (`lapin.global_id(str(i), global_id)`); a member's dictionary `name` names it.
- The topology's **dictionary** goes with the element as its `attrs` (written to IFC's `Lapin_Intent`, shown in Properties); `attrs` given here win. Its `name` names the element when `name` is not given.
- A **`global_id` the model already has** (an earlier run's): its body is set again (`set_body`, one undo step), its GlobalId kept, renamed if `name` differs, its `attrs` set again from the topology's dictionary and `attrs` (decision 1030). So a script run again updates what it made instead of adding a copy.

**`lapin.to_topologic(ids, kind="cells", *, layers=None, tolerance=0.0001)`** reads the elements through `element.bodies` and builds topologies:

- `ids`: GlobalIds, elements, or a storey's id (what it contains, an assembly with its parts). Each element is a **Cell** when its body closes; several parts (a wall's layers, a window's frame and glass) one Cell of their outside (their CellComplex's external boundary), else a Cluster of them; a body that does not close a Shell or a Cluster of faces.
- Each carries the dictionary `IFC_global_id`, `IFC_name`, `IFC_type` (topologicpy's own keys for IFC elements, so its tools read them) and `lapin_storey`.
- `kind="cells"`: a list, one per element. `kind="cellcomplex"`: one **CellComplex** of the Cells (`CellComplex.ByCells`), the faces where they touch shared, each cell given its element's dictionary back (`Topology.TransferDictionariesBySelectors`, by a vertex inside each). `kind="cluster"`: a Cluster.
- `layers="core"` or `"noFinishes"`: layered elements without their finishes, as the mesh export takes them.
- **Rooms** (`IfcSpace`) come as their volume of air, which the mesh export leaves out. They are bounded by the walls' faces, so two rooms with a wall between them do not touch: put the walls in the CellComplex too; a room and a wall then share a face, and two rooms are neighbours when their faces on a wall lie on its two sides, one across from the other. Which rooms are neighbours, and through what, `lapin.room_adjacency` says without topologicpy (below).

**`lapin.topologic_adjacency(cellcomplex)`**: each cell (by its `IFC_global_id`) and the cells it shares a face with (`Topology.AdjacentTopologies`).

**`element.bodies {ids, layers?}`** (the query under `to_topologic`, `lapin.bodies(ids)` in Python; `ElementBodies.cs`): for each element, in order, `{id, ifcClass, name, storey, parts: [{name, key, material, vertices: [[x, y, z], …], faces: [{outer: [i, …], holes: [[i, …]]}]}]}`, model coordinates in metres, each face counter-clockwise seen from outside: the B-rep the engine builds, polygons rather than the triangles a mesh export writes. `unknownIds` and `skippedIds` (no body) as `export_mesh` names them. At most 2 000 000 points an answer. A door or window a storey's id brings only when the storey contains it (one hosted by a wall: ask for its id).

### Rooms and their neighbours

```python
for room, near in lapin.room_adjacency().items():          # every room of the model; or rooms, or a storey's id
    for n in near:
        print(room, "→", n["room"], n["through"], n["area"], n["direction"])
```

**`lapin.room_adjacency(ids=None, *, through=None, max_gap=1.0, min_area=0.1, tolerance=0.002)`** (`python/lapinbim/_adjacency.py`, decision 1030) answers `{room GlobalId: [{"room", "through", "area", "direction"}, …]}` for every room asked for (rooms, a storey's id: its rooms; `None`: every room), each neighbour once on both sides: `through` the GlobalIds of what stands between the two (a wall, a slab; none: they touch, across a room divider), `area` the m² of their faces across from each other, `direction` `horizontal`, `up` or `down` (the neighbour above or below, through a floor).

It needs **no topologicpy** (the user's choice was "without if it can"): everything comes from `element.bodies`, with the standard library.
- Two rooms are neighbours where a face of one looks at a face of the other: parallel, facing each other, at most `max_gap` apart along their normal (the thickest wall or floor that counts), overlapping, seen through one another, by at least `min_area` (outlines clipped as triangles of each: their holes and a room's islands are not taken out).
- Lapin's rooms stop at the walls' faces, so across a wall the gap is its thickness. A room's top reaches its storey's height, into the floor above, so the room over it meets it with no gap: those touch at the slab's top.
- What stands between them: the elements of `through` (default `IfcWall`, `IfcWallStandardCase`, `IfcCurtainWall`, `IfcSlab`, `IfcRoof`, `IfcCovering`; `[]`: any element but rooms) that hold points of the gap: a few points in each piece of the overlap, at a quarter, a half and three quarters across the gap, or 5 cm either side where there is no gap. A point is inside a body when a ray from it crosses its faces an odd number of times, a face's holes let through, so a door in the wall leaves the wall found beside it.
- Rooms are compared by their boxes first; the `through` elements' bodies are read 200 at a time. A very large model: ask for a storey's rooms.

topologicpy remains the way for what it does beyond (graphs, energy, its own analysis): `to_topologic(…, kind="cellcomplex")` and `topologic_adjacency`.

### Preferences → Python

The page lists the Pythons on this computer to pick from (`script.pythons {refresh?}`, the host's, refused to a guest; `PythonFinder.cs`): `LAPIN_PYTHON`, `python3` and `python` on the PATH, python.org's, Homebrew's and the system's; the Pythons a Run used before (`<user-dir>/pythons-used.json`, the newest twenty: a virtual environment named once stays listed); the bases and environments of conda, mamba and micromamba (`~/miniconda3`, `~/anaconda3`, `~/miniforge3`, `~/mambaforge`, `~/micromamba`, `~/.local/share/mamba`, `/opt/…`, each `envs/*`), the prefixes in `~/.conda/environments.txt`, and what `conda env list --json` says when conda is on the PATH; pyenv's versions, `~/.virtualenvs/*` and Poetry's environments. Each is asked only its version (`python -I -c "import sys; print(sys.version_info, sys.executable)"`, five seconds at most, eight at once), each listed once by the executable it says it is, 3.11 or newer usable; nothing else is run. The list is kept until **Look again**. *Found automatically* (no preference) is the search above (`ScriptHost.FindPython`); **Other** takes a path or a command. Choosing another while Python is started and idle starts it again with the new one.

### A module the Python lacks

A run that ends on an `import` its Python cannot satisfy (`ModuleNotFoundError`) says so: the kernel's `done` carries `missing: {module, python, hint}` (`kernel._missing`; `hint` from `INSTALL_HINTS` in `_topologic.py` when Lapin knows the package: topologicpy, OCC, ifcopenshell, cv2, PIL, yaml, sklearn), and the panel shows *X is not installed in the Python Lapin uses (path). Install it there, or choose another Python in Preferences → Python.* with **Choose another Python…**, which opens that page; the messages strip's row opens it too.

## The Script panel (stage 2)

The open module `scripting` (in the free edition, `products/lapin.json`) puts Python in the desktop app, behind **Preferences → Developer extras** (off by default; user guide: `docs/user/python.md`). Its engine half is the host's (`engine/src/Host/Lapin.Host/ScriptHost.cs`), its interface half `ui/src/modules/scripting` (the panel, CodeMirror 6 fetched with it on first open).

- **Python is the user's own**, 3.11 or newer: the one chosen in Preferences → Python (among those found on this computer, conda's environments too, or a path or a command; above, *Preferences → Python*), else the first that answers of `LAPIN_PYTHON`, `py -3` (Windows), `python3`, `python`, and the usual places (python.org's, Homebrew's, pyenv's; a GUI app on macOS has a short PATH). Each is asked its version; an older one is named in the message. Lapin ships no Python and downloads none.
- **The kernel**: `python -I -B -u -c "<bootstrap>" <package dir>`, started at the first Run, one per engine, kept between runs (the console's names stay) until Restart. Isolated (no current folder, no `PYTHON*` variables; the user's own site-packages are put back, so `pip install --user` packages import), no bytecode written (the app's resources are signed). The package is `python/lapinbim`, copied by `build:product` to `resources/python/lapinbim` where the product has `scripting` (so no `pip install` is needed), and found by the host beside its modules, else up from the engine (a checkout's `python/`: `pnpm dev`, the guide's scenes, the tests); `--python-dir` names another. The kernel binds `lapin` to it, sets `LAPIN_PORT` to the engine's and connects back over the protocol like any script: what a script does is ordinary commands.
- **Kernel protocol** (`python/lapinbim/kernel.py`), one JSON object a line: in, `{"op": "run", "id", "code", "name", "console"}`, `{"op": "interrupt"}`, `{"op": "exit"}`; out, `ready` (versions), `out`/`err` (what the code prints, with its run's id), `done` (`ok`, `interrupted`, `kept`, `error`, `line`, `traceback` with the kernel's frames left out, `seconds`). A console run shows its last expression's value. `input()` is refused rather than hanging.
- **Host methods**, the host's own (refused to a guest: `Only the host can do that.`), answered past the call queue so Stop reaches a script whose commands hold it: `script.run {code, name?, console?, echo?, python?}` (one run at a time; `echo`, a notebook cell's, shows its last expression's value as the console does), `script.inspect` (the names the kernel keeps, `{alive, busy, vars: [{name, type, len?, preview}]}`, for the notebook's AI cells; never starts Python, answers `busy` while a run is on; decision 901), `script.stop` (an interrupt, a real SIGINT on macOS and Linux, `interrupt_main` on Windows; the process killed after 2 s), `script.restart`, `script.status {python?, refresh?}`, and Mine: `script.files`, `script.load {name}`, `script.save {name, code}`, `script.delete {name}`, `script.reveal {name, editor?}` (plain `.py` files in `<user-dir>/scripts`, a name never a path; the external editor named, else `open -t`, Notepad or xdg-open, never the system's action for `.py`, which may run it). The kernel's lines go to the computer's own windows as the event `script.output`. An edition without `scripting` refuses them (`script.status` says so).

### One Run, one undo step: `doc.begin`, `doc.commit`, `doc.rollback`

The kernel opens a step on the engine round each run: `doc.begin {label: <the script's name>}`, then `doc.commit` when the code ends well, `doc.rollback` when it raises or is stopped. Any client may use them (`lapin.call("doc.begin", {"label": "…"})`); the step is its connection's (`Session.Step.cs`):

- its commands (a batch too) join one transaction (`History.Begin/Commit/Rollback`): one undo step named by the label, journalled once at the commit; nothing changed, no step;
- each command's diff still goes to every window as it is made, so the window shows the script at work;
- while it is open, another connection's edit, undo or redo, a new or opened project, a save, is refused with *A script is editing the model: wait for it to finish, or stop it.*; reads go on; the step's own connection cannot undo, redo, save or open another project inside it either; a module's background results wait for it to end;
- a command refused inside it takes back only itself; the step stays open;
- the connection lost (the kernel killed, crashed, a terminal script closed) rolls it back, and every window gets the diff;
- a guest cannot open one (`doc.begin`, `doc.commit` and `doc.rollback` are not in `AllowedRemote`).

A step begun by the connection that holds one joins it (only the outermost ends it; above).

### A notebook cell run again replaces what it made (decision 3502)

docs/plan-python-notebook-2.md §1.3. The Script panel's `script.run` takes, besides `code`, `name`, `echo` and `source` (the notebook's key: `project:<name>`, `mine:<name>`; a notebook saved nowhere is `new:`):

- `cell` (the cell's id) and `mode` (`replace`, the default, or `append`), or, for **Run all**, `cells: [{id, code, mode?}]`: the kernel then runs the cells one after the other in the one step, calling `doc.cell {cell}` before each;
- `confirm`: absent, the host first asks the session for the elements the cells' last runs made that were changed since (`scripting.cellConflicts`); if there are any, the call answers `{run: null, conflicts: [{id, class, name, cell}]}` and runs nothing; the window asks and calls again with `confirm: "replace"` or `"keep"`.

The host passes `outputs: {source, cells: [{id, mode, sha256}], keep?}` to the kernel, which opens its step with `doc.begin {label, outputs}` (`Session.BeginCells`, `Session.ScriptOutputs.cs`). Inside the step, before the code runs:

1. what each replacing cell's last run created and is still in the model is deleted, as `element.delete` deletes it; the types and resources it made (a default wall type, its materials) only when nothing else uses them, and what a kept one uses is kept too, a material it names by its name (a door type's frame, glass and leaf) as one it names by id, a type the run puts back by its values after that, and a cell's `material.create` of a kept material's name, direct or a step of a batch, gets that material, as a new one of the call would be, and keeps it as the cell's own (the cells' own records do not count as a use, decision 3978; decision 4401); with `keep`, elements changed since are left alone and leave the record;
2. the values it changed on elements it did not create are put back where their hash is still the one the run left; the others are kept and listed (`kept` in `doc.begin`'s answer, which the kernel says as an `outputs` event);
3. the code runs;
4. each entity the run creates takes an old id of its class, in order (`History.Reuse`, `IdReuse`, `TransactionBuilder.Reuse`): the n-th new wall the n-th old wall's id, its relationships and every attribute that named it rewritten in the same edit, the command's result too, so the script reads the old ids back. The class is the one the entity had when the command that made it ended, as the record keeps it (decision 3959): a Studio solid made a proxy and classed `IfcMember` later in the run takes back its own id. There is no `key=` pairing yet.

`doc.commit` then records, from the step's own changes, what each cell created and the values it changed (with what they were before any of the cell's runs and a hash of each as left), as one `LapinScriptOutputs` entity per notebook and cell (`ScriptOutputs`), written in the step: Undo brings back the previous elements and their record together. A record is a project resource of the `scripting` module, saved in the `.lapin` (`model/scripting/LapinScriptOutputs/…`), never exported to IFC and not a property set on the elements; a notebook that is not a project script gets `sessionOnly: true`, which `LapinPackage.Build` leaves out. Older projects simply have none.

In a Run all, each element is the cell's in which it was first touched (after its `doc.cell` mark); an old id taken again is the cell's that took it. A client that sends several cells without marks has everything attributed to the first.

Queries and a command of the `scripting` module, for the panel and for any script: `scripting.cellOutputs {source, cell}` → `{ids, gone, edited, changed, sha256, at, mode}` (Select what this cell made); `scripting.madeBy {id}` → `{source, cell, script}` or null; `scripting.cellConflicts {source, cells}`; `scripting.deleteCellOutputs {source, cell}` (Delete what this cell made, one undo step; host-only like every `scripting.*` command). `doc.cell` is not in `AllowedRemote`.

### Result cells and `lapin.out` (decision 3503)

docs/plan-python-notebook-2.md §1.4. A notebook's `# %% [result] id="loads"` cell is only its marker in the `.py`; what fills it is kept by the engine. A code cell writes into it with `lapin.out` (`python/lapinbim/_out.py`):

```python
lapin.out.value("A_slab", 84.2, "m²", label="Floor area")      # a named number with its unit
lapin.out.table(rows, columns=["Mark", "Length", "Volume"], total=True)   # rows as lists or dicts; total: the numeric columns' sums
lapin.out.md("All 12 beams pass: utilisation ≤ 0.87")
lapin.out.chart(x=spans, y=moments, kind="line", title="M_max per span")  # y: one series, or a list of series (series=[names])
lapin.out.view("Plan Ground floor", scale=100)               # a view (name, id, or a level's name for its plan), drawn by the engine
lapin.out.to("loads")                                        # what follows goes into the result cell "loads"
lapin.out.items()                                            # what was written so far
```

- **Where it goes.** By default into the result cell right below the running cell; with none, `<cell>-out` (`script.run`'s `result`, or `cells[].result` in a Run all: the window's choice, `results.ts` `defaultResultId`), and the window adds a result cell with that id under the cell once the run has written it. `lapin.out.to(id)` sends what follows elsewhere; a result id is `[A-Za-z0-9_-]`, at most 100 characters.
- **When it is kept.** The kernel collects each cell's items during the run and, before `doc.commit`, sends them in the run's one step: `scripting.writeResults {source, cells: [{id, sha256, results: [{id, items}]}]}`. Each result named is written again whole; the results a cell of the run wrote before and did not write now go (each run of a cell clears its result and fills it again). The kernel then says `{type: "results", id, source, results: [id], cells: {result: cell}}`. A run that fails or is stopped is rolled back with its results. Outside the panel (a terminal, no cell) each item is printed as a line and nothing is kept.
- **What is kept.** One `LapinNotebookResult` entity per notebook and result (`Lapin.Platform/NotebookResults.cs`): `source`, `result`, `cell` (the cell that wrote it), `at`, `sha256` (the cell's code, as `script.run` hashed it), `lapin` (Lapin's version), `model` (the model's fingerprint at the run) and `items`. The engine checks the items (at most 200; a table 5000 rows × 50 columns; a chart 5000 points, 12 series; 8 MB a result) and draws a view's picture itself (`ViewPictures.Svg`: the view rendered as it prints, laid on paper as the HTML export lays it, written by `SvgWriter`; a 3D view is refused, 4 MB at most), so the item becomes `{kind: "view", view, name, scale, svg, w, h}`.
- **Saved.** For a project's script (`project:<name>`) the entity is saved in the `.lapin` like any resource of the `scripting` module, and a readable copy is written as `results/<script>#<id>.json` (a text folder of the package, as `scripts/`); for any other notebook (`mine:`, `new:`) it is marked `sessionOnly` and not written (the user's answer of 15.12.2026). Never in an IFC export. A run's records of what cells made (`LapinScriptOutputs`) leave results out: they are not elements a cell made.
- **Stale, worked out when asked.** `scripting.results {source?, codes?, items?}` lists a notebook's results (the project's, without `source`), each `{id, entity, source, script, cell, at, sha256, lapin, model, sessionOnly, stale, why, count | items}`; `scripting.result {source, id, codes?}` gives one with its items. `why` holds `code` (the cell's code is not the code that made it), `cell` (the notebook has no such code cell now) and `model` (the model's fingerprint differs). `codes` is `{cellId: code}` as the window has it; without it, a project script's cells are read from the project (`NotebookResults.CodeCells`, the panel's own reading of the markers), and other notebooks' code is not compared. The fingerprint (`NotebookResults.Fingerprint`) sums each entity's and relationship's SHA-256 (id, class, name, type, attributes in canonical JSON), leaving out results, cell records, scripts and what the session keeps for itself: the same after a save and reopen, back to the same after an undo, each part hashed once (entities are immutable) and the whole kept per model revision. `scripting.deleteResult {source, id}` clears one (one undo step).
- **In documents (decision 3505).** A document's block `{"kind": "result", "source": "script:<script>#<id>", "show"?: ["values", "table", "chart", "view", "md"], "provenance"?: false}` shows a project's result as saved (`Lapin.Platform/Documents/DocumentResults.cs`): it reads the entity and asks `NotebookResults.Describe` whether it is stale, never runs Python, and marks a stale one `stale:<source>` and a missing or session-only one `result:<source>` among the document's fields to complete. A chart is laid out by `ResultCharts.Layout`, a port of `results.ts` `chartDrawing` kept to the same numbers (`DocumentResultsTests` and `results.test.ts` share their cases): change both together. The model's fingerprint leaves the written documents (`LapinDocument`) out.
- **A calculation note (decision 3513).** `document.fromNotebook {source: "project:<script>", cells: [{kind, id, source}], name?, lang?}` (core, `Lapin.Platform/Documents/NotebookNote.cs`) makes the notebook a document: Markdown cells through `DocMarkdown`, result cells as `result` blocks, the other kinds left out; each generated block carries `nb` (the cell's id) and `nbHash` (a hash of what was made, its keys sorted). The document keeps `notebook` (the source); called again for the same notebook it merges (`NotebookNote.Merge`): new blocks for unedited cells, the old ones for a cell whose block's hash no longer matches, the user's own blocks after the cell they followed. Returns `{id, created, added, kept}`. A loose notebook (`mine:`, `new:`) is refused: its results are the session's only.

### Calculation cells: `[calc]` and `lapin.calc` (decision 3506)

docs/plan-python-notebook-2.md §5.1, stage 7. A `# %% [calc] id="beam"` cell is lines of Lapin's formula language with units, commented in the `.py` like Markdown (`# L = 6.0 m`) so the file stays Python:

```python
# %% [calc] id="beam"
# # Loads
# L = 6.0 m
# q = 12 kN/m          # from the slab
# M = q·L²/8 | kNm
```

- **The language** is the formulas' (`Expr`: operators, precedence, functions, a plain number's angles in degrees) with units, in `Lapin.Platform/CalcLines.cs` (the parser builds a tree, so a line can be shown with its values put in) and `CalcUnits.cs` (`Dim`: exponents of length, mass, time, current, temperature and angle; `UnitDef`; `UnitProduct`: how a value is shown; `UnitValue`: SI value, dimension, shown unit). Units: m, km, dm, cm, mm, µm; ha; kg, g, t; s, min, h; N, daN, kN, MN, kgf, tf; Pa, kPa, MPa, GPa, bar; Nm, kNm, MNm, J, kJ, MJ, Wh, kWh; W, kW, MW; Hz; K, °C (differences); rad, °, deg; %, ‰; with exponents (`m²`, `m^2`, `m2`, `cm⁴`) and products (`kN/m²`, `N/mm²`, `kN·m`, `W/(m·K)`; what follows `/` is all under it). A unit binds to the number before it (`6.0 m`, `30°`, `5 %`); a `/` or `·` belongs to the unit only when written tight (`12 kN/m`; `12 kN / h` divides by `h`); `%` with a value after it is the remainder, as in formulas. A word that names no value but is a unit is one of it (`Lp · m`). Unicode and ASCII both read: `·` `×` `*`, `÷`, `−`, `²`, `√x`/`sqrt(x)`, `≤ ≥ ≠`, `π`.
- **Checked**: `+`, `-`, comparisons, `min`, `max`, `clamp`, `sum`, `average`, `%` and `atan2` need one kind (`Adding a length (m) and a force (kN): the units do not match.`); an exponent is a plain number; `sin`/`cos`/`tan` take an angle or a plain number of degrees. An angle times another quantity drops its angle (θ·L is a length). `round`, `floor`, `ceil` work in the unit shown (`round(54.06 kNm; 1)` is 54.1 kNm).
- **Shown**: a value is held in SI; its unit is derived from what made it (`UnitProduct.Times`: the same symbol adds exponents, another of the same dimension is written as the first one, `m · cm` → m², what cancels goes, `%` stays only alone), else the SI one (`CalcUnits.SiUnit`: N, Pa, Nm, m⁴, N/m…); a force times metres is written together (`kNm`). After a bar, `-> ` or `→`: a unit (checked) and/or a number format (`| kNm 0.00`). Numbers: four significant digits, one decimal at least under 1000 for a value with a unit (`54.0 kNm`, a plain whole number as it is), a power of ten past 10⁶ or under 10⁻⁴.
- **Lines**: `name = formula`, a bare formula (shown with its value), `#` or a quote: a note, `# …` after a formula: its comment, blank lines kept. A failing line is said with its column, the next lines go on, a name it would have defined fails where it is read.
- **`calc.evaluate {source | lines, inputs?}`** (core query, also in the browser engine) → `{lines: [{line, kind: assign|expr|text|blank|error, text, name?, si?, value?, unit?, display?, parts?: [{t: name|num|unit|op|fn|paren|sup|text, s}], comment?, error?: {message, column}}], values: {name: {si, unit, value, display}}, errors}`. `text` is the line as shown (`M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm`, exponents as superscripts); `parts` lets the window set names in italics, subscripts after `_` and exponents raised. `inputs`: `{name: number}` (a plain number: Python's, SI) or `{name: {si, unit}}` / `{name: {value, unit}}`.
- **Elsewhere**: units are the calculation cells' only. Parameter formulas, live text `{= …}`, schedules and drafting tables read formulas through `Expr` as before (a formula with a unit fails there as it always did); a formula without units gives in a calc cell what it gives there (`CalcLinesTests` runs the same cases through both). `Expr.EvalQuantity` is the opt-in entry for code that wants units. Model fields (`{Wall.Length}`) are not read by calc lines yet.
- **With Python**: a Run all runs a calc cell in its place as `lapin.calc.run("beam", source)` (`python/lapinbim/_calc.py`): the namespace's numbers are sent (a name a calc cell defined, still holding the value it gave, with its unit), each name the lines define comes back as a `float` in SI (`M` is `54000.0`, N·m), `lapin.calc.values[name]` keeps `{si, unit, value, display, cell}`, and the kernel sends the window `{"type": "calc", "id", "cell", "result", "inputs"}` before a failing line raises `lapin.calc.CalcError` (the Run all stops there). Run on one calc cell goes through the kernel when Python is started and idle; otherwise the window asks `calc.evaluate` itself, with the values of the calc cells above it (with their units) and the kernel's numbers when it can read them (`script.inspect`). From Python a number has no unit: give it one in the line (`L = Lp · m`).
- **In the window**: `calc.ts` (`calcPython`, `calcInputsAbove`, `kernelNumbers`, `calcSummary`), `CalcCell.tsx` (the text while editing, the lines as evaluated otherwise); a cell's result and the Python values it read are kept on the cell, never in the file. `promptContext` gives a prompt below the cell's lines with their values and says its names are Python floats in SI. The Note view shows the lines; `document.fromNotebook` takes calc cells (`{kind: "calc", id, source, inputs?}`), evaluates them in order (each reading the calc cells above) and writes a paragraph per line (`NotebookNote.CalcBlocks`): a note's text, a formula as shown with its comment after a dash, a failing line as a note saying why.

### Space layouts: `lapin.layout` and the `[layout]` cell (decisions 3581–3592)

`docs/plan-space-layout.md`, stages 1, 3 and 5. A house from a short text: the structure's axes, a 10 cm module for everything else, a programme of spaces, and per storey a cut tree and/or blocks. The engine reads it (`architecture.readLayout {text, inputs?}`; `architecture.layoutText {text, form: "tree" | "blocks"}` writes it back) and builds it (`architecture.buildLayout {text, inputs?, rules?, name?}`); the code is `Lapin.Architecture/SpaceLayout/` (`LayoutText` the text, `LayoutPlan` cells, pieces, roles, runs, silhouette and storeys compared, `LayoutBuild` the build), Lapin's own (MIT).

```
x: A=0, B=+4.20, C=+3.60          # axes across x (vertical lines): from 0, then +4.20 after A, +3.60 after B
y: 1=0, 2=+3.60, 3=+4.20          # axes across y (horizontal lines)
module: 0.10                       # metres snap to it (10 cm, the default); axes stay exact

living  = room Living 16 "Living room"   # id = kind (room, stair, outdoor) function, target net m², "name"
kitchen = room Kitchen 13
stair   = stair
terrace = outdoor terrace                # terrace, loggia, balcony or porch

P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]   # a storey's cut tree
P edge kitchen|living: open              # the pieces between two spaces (or a space and outside) given a role
P edge x=A 1..2: glazed                  # the pieces on a line between two positions
E (A..C, 2..3): x@B [bed1, y@4.80 [hall, stair]]                 # a region other than the axes' extent
E + terrace: A..B, 1..2                  # a block: the rectangle's cells given to a space (L and T shapes are several)
E - C..C+1.20, 1..2                      # the rectangle's cells left empty
```

- **Cuts.** `x@B,C [a, b, c]` cuts its part with vertical lines at x = B and x = C into three parts, west to east; `y@…` with horizontal lines, south to north (one position less than parts); `.` leaves a part empty. A tree may run over several lines while a bracket is open.
- **Positions.** An axis's name, metres, a number of the notebook (`B=+bay`, the namespace's numbers as a calculation cell's), or a sum (`B+1.20`, `2-0.90`, `2*bay`); a leading `+`/`-` measures from the start/end of the part being cut (in an axis line, from the axis before). A bare number that is an axis's name on that direction is the axis (`y@2`); write `2.0` for 2 m. Metres snap to the module, axes do not.
- **Spaces named only in a storey** are taken by their ids (`bed2` a bedroom, `wc`, `hall` circulation, `stair`, `terrace` an outdoor space), with a warning.
- **Errors** say their line (`line 3: x@1 cuts in 2 parts, but 3 are given …`); a text with errors builds nothing.
- **Roles** (decision 3582): a piece between a room and the outside or an outdoor space is **shell**; between two rooms on an axis **structural**, else **partition**; between an outdoor space and the outside **none**. `edge` statements set `open`, `glazed`, `railing`, `none` or any role. Pieces join into **runs** (one wall each) along a line while the role stays (and for the shell, the side the building is on).
- **The silhouette** (decision 3584): the union of the storey's rooms and stair (outdoor spaces left out), as loops (outer counter-clockwise, holes clockwise; parts touching at a corner stay apart), with its T-junctions; each storey compared with the one below: the parts it leaves uncovered (a terrace or flat roof proposed, with the outdoor spaces drawn on them) and its parts beyond (cantilevers, flagged, not built).

`architecture.buildLayout`, one undo step, through the module's own commands:

| What | Built |
|---|---|
| shell, structural, partition runs | walls of the role's type (`rules.types`: a type's name, a thickness, or `{name?, thickness?, material?}` / `{name, layers}`; defaults 0.30, 0.25, 0.10, types named `Exterior wall 300`, `Structural wall 250`, `Partition 100`, found again by name), the axis on the layout's line (the core), a shell wall with the building on its left so its exterior (the first layer) faces out; shell and structural ticked structural; height the storey's |
| glazed, open, railing runs | a curtain wall; a room separation line; a railing and a separation line; the railing in `rules.railing` when given (`{style, height, profile, barSize, postSize, postSpacing, balusterSpacing}`, as Properties checks them; decision 3812), else as the tool makes one |
| a double height's shell sides (decision 3812) | with `rules.doubleHeights: {facade: "glazed"}`, the stretches of a shell run in front of a double height (a shell's void, or a space of the function Void) curtain walls, the rest of the run walls (the first keeps the run's key; `\|glazed#n`, `#n` for the others); without it the run is one wall as before |
| each storey's silhouette | a floor (`rules.slab`: a type's name or a thickness, default `Floor 200`) out to the shell's core exterior face, its holes as holes; the stair's void where the stair goes on from the storey below, inside the walls' faces |
| rooms and the stair | `IfcSpace` placed by a point in its walls (it then follows them), named, with its function; drawn on its outline inside the walls' faces when no walls close round it (said in `warnings`) |
| outdoor spaces | `IfcSpace` drawn inside the shell walls' faces, `PredefinedType = EXTERNAL`, `outdoor` = its kind (in `Lapin_Intent`); IFC: `.EXTERNAL.` and `IsExternal`; left out of the documents' usable area |
| outdoor spaces' parts (stage 5) | their settings on the `IfcSpace` (so in `Lapin_Intent`; `OutdoorSpaces.cs`): `outdoor` (terrace, loggia, balcony, porch), `outdoorCovered`, `outdoorSlab` (`building` the storey's floor type, `own` an `Outdoor floor` tiles + screed to falls + 150 RC, `roof` a `Roof terrace` tiles + screed + membrane + XPS + 180 RC, `none`), `outdoorFall` (%: the screed sculpted to a drain 0.30 m in from the middle of its longest open side, `docs/plan-floor-slopes.md`; a floor with nothing above its core stays flat), `outdoorEdge` (`railing`, `parapet` walls of `Parapet 200`, `none`) on its open sides (toward the outside, cut at the storey's grid; not toward rooms or another outdoor space), `outdoorEdgeHeight`; defaults by kind and place (a terrace over a room: `roof` + `parapet`; on the ground: `own`, none; a loggia `building` + railing, covered; a balcony `own` + railing; a porch none), from `rules.outdoor` by id or kind (`{kind, covered, slab, fall, edge, edgeHeight}`), else what the user set in Properties before (a value other than the default it was built with, `outdoorDefaults`), else the defaults; where its floor and open sides lie kept on it (`outdoorPlan`); its parts carry `outdoorOf` and `outdoorPart` and are made again, ids kept, when a setting changes through `element.update` (an `IElementUpdate`) or the layout is built again; parts of a space gone are removed; `rules.railing` (decision 3812) is kept on the space as `outdoorRailing` and gives its railings their look (else a bar railing) |
| doors and windows (stage 5) | through `architecture.setRoomOpenings`, so the room configurator shows and edits them. By function in code unless `rules.openings` names the room (`"E/bed1"`, `"bed1"`) or its function (`"bedroom"`, any case): a bedroom, office or dining room a door toward the hall (circulation; else the living or dining room, else any room) and windows on its shell sides, the longest first, until their area (the type's width × height) is at least `rules.glazing` (default 1/8, indicative) of its net floor; a living room windows on its façades one in turn and a door to the hall unless open to it (else to the kitchen unless open to it); a kitchen a door to the hall unless open to the hall or the living room; a bath or WC a `Door 800×2100` toward the hall (else a bedroom) and a `Window 600×600` (sill 1.50) on its longest shell side, none when inner; a store, technical room or garage a door; the first circulation room of the lowest storey the entrance (`Entrance door 1000×2100`) on its shell side facing `rules.entrance` (N, S, E, W, or `{facade, type, room}`; else its longest shell side; `false`: none). Types by name or id (`rules.doorType`, `windowType`, `entranceType`, `smallWindowType`; the built-in names are made on first use). An item: `kind`, `type`, `toward` (a space, `outside`, or a list: the first it touches) or `facade` (N, S, E, W, `any`), `offset` from the side's middle or with `from: "start" \| "end"` from that end, `count` (spread evenly), `glazing` (true or a share: as many windows as the share asks, on the façade given or all shell sides), `sill`, `key`. Each is checked against its wall first; one that does not fit is left out and said. `rules.openingDefaults: false` (or `openings: false`) keeps only the rooms listed. The result's `glazing` lists each habitable room's `{net, share, needed, glazed, ok}`. Decision 3812: an item `{defaults: true}` puts the function's own entries among the stated ones (`"doors"`: its doors only, the entrance and the `need … door` doors with them), so a list can change the windows and keep the doors; a glazing item's `facade` may be a list (`["S", "W", "E", "N"]`: those façades' sides filled in that order, the longest first on each); the built-in style's types (`Panoramic sliding window 3000×2500`, `Horizontal window 2400×1200`, `Tall window 1000×2300`, `Strip window 1200×500`, `Entrance door 1200×2400` with a canopy; anthracite frames, indicative) are made on first use like the defaults' |
| the stair (stage 5) | on each storey whose stair block goes on to the next, an `IfcStair` from it to the next (`topStoreyId`), `noOpening` (the block's void is the opening), fitted inside the block's walls' faces: straight (the library's `Concrete stair 100`) when the block's long side is at least twice its short one, else a dog-leg (`Dog-leg stair`); the other when the first does not fit, a width down to 0.80 m before that, else the first and a warning; along the block's long side, centred. `rules.stair`: `false`, or `{shape: auto \| straight \| dogleg, width, type}`. The result's `stairs`: type, width, footprint, block, fits |
| terraces (stage 5) | the storey comparison's uncovered parts listed in the result's `terraces` (`{storey, below, area, outdoor, points, built}`); `rules.terraces: "build"`: each with no outdoor space drawn on it made an outdoor terrace (`IfcSpace` EXTERNAL, its floor `roof`, parapets on its open sides) |
| the roof (stage 5) | `rules.roof` (`"hipped"`, or `{kind: hipped \| gable \| shed \| flat, pitch, overhang, gableOverhang, type, style}`): one `architecture.addRoof` per outer loop of the top storey's silhouette (the walls' line; outdoor spaces left out), then `updateRoof` with the shape, pitch and overhangs (a flat roof in the `modern_minimalist` style); the roof engine works out hips, ridges and valleys, the walls under it follow it (`roofTop` auto: gable walls rise). A courtyard is covered (said). A flat roof's `parapet` (m, decision 3812): the top storey's shell walls raised to the roof's top plus that much (a wall of the shell type over a glazed double height's glass from the storey's top); none without it |

Storeys: `rules.storeys` (`{"P": "Ground floor"}`), else the model's storey of the same name, else the model's storeys from the ground floor up in order (never the foundations), else new ones (`rules.heights` / `rules.height`, 3 m). It answers `{storeys, types, counts, rooms (storey/id → room id), areas ([{storey, space, name, target, axes, net}]), roomArea, outdoorArea, glazing, stairs, roofs, terraces, replaced, keptIds, keptOpenings, warnings}`. Everything it makes carries `spaceLayout {layout, key}`; built again (the same `name`, default the title or `layout`), the last build's elements are removed and each new one takes the GlobalId of the old one with the same key (the spaces a wall lies between, a room's id; a moved cut keeps them), else a leftover of its class; in a notebook cell run again the notebook's own replacement (decision 3502) does the same. Stage 5: the doors and windows keep their ids too (keyed `storey|space|room|opening|entry`; made by the configurator, then given the old ids and marks, `LayoutBuild.RenameElement`); before the old build goes, each room's entries are read as they stand, so a door moved along its wall (compared along the wall, as the configurator does), flipped, retyped or raised by hand keeps it when its entry is made again (a move only while it is still on the side its rule chose), and an entry the user added in the configurator (a key the rules did not make, `spaceLayoutOpenings` on the room lists theirs) is made again where it stood; a door, window or opening placed by hand with the ordinary tools in a wall or floor the layout made is taken off it, put back in the same element rebuilt (same key, so same id) at the same point in plan, or removed and said when that element is gone or it no longer fits. In a notebook, the notebook's own replacement runs first (decision 3502), so these hand edits are carried only by a build outside a notebook (or what the notebook keeps).

Python: `lapin.layout.from_text(text, name=None, **values)` (the caller's numbers are its values), `.cell(id, text)` (a `[layout]` cell's Run: the layout bound to the cell's id, `layout_<id>` when the id is not a Python name; `LayoutError` with the lines when it does not read), `.shell(layout, storey=None)`, `.build(layout, rules=None, name=None)`; a `Layout` has `.read()`, `.ok`, `.errors`, `.warnings`, `.storeys`, `.spaces(storey)`. The short API: `layout_from_text`, `shell`, `build`. The cell `# %% [layout] id="house"` keeps the text commented like `[calc]`; Run reads it in the engine and draws it read-only (cells by space with names and areas, boundaries by role, the silhouette, terraces below dashed, the axes; storey tabs), with Python started also runs `lapin.layout.cell`; a prompt below sees its text, its name and its spaces' areas; the context pack has a recipe. The example `python/examples/house_p1e.py` (`[calc]` axes and thicknesses, a `[layout]` P and E with a stair and a terrace, the shell and the build with rules for doors and windows, the entrance, the stair, the terrace and a hipped roof) is run against a real engine by `python/tests/test_layout.py`. Tests: `SpaceLayoutTests` (28 cases), `SpaceLayoutRulesTests` (15, stage 5), `test_layout.py` (6), `layout.test.ts` (4).

#### Adjust: the numeric finish (decision 3588, stage 3)

`architecture.adjustLayout {text, inputs?, rules?, options?}` (`LayoutAdjust.cs`, Lapin's own, MIT) moves a layout's lines toward each space's **target net area** and answers a proposal, never applied: `{ok, errors, text, spaces: [{storey, id, name, kind, function, target, before, after, width: {before, after, min}, ratio: {before, after, max}, locked}], unmet: [{storey, space, kind, message, need?}], moved: [{storey, dir, from, to}], score: {before, after}, sameTopology, checks: {before: {passed, failed}, after: {passed, failed}, fixed, stillFailing, broken}, ms}` (`north?`: true north for the façade needs, else the project's). Applying is writing `text` (the `[layout]` cell's Accept, the plan tool, or Python).

- **Kept**: each storey's grid of cells and their owners, so who shares a segment with whom, through which role, is the same after (`sameTopology`, checked on the proposal). Lines only move, in order, at least a module apart.
- **Where lines go**: a line carrying a shell or structural piece stays on its axis (`allowAxisChange`: another axis within `maxMove`); one drawn on no axis goes to an axis when it can, else to the module, and is said (`unmet` kind `axis`). Every other line goes onto the module (10 cm) or an axis, within `maxMove` (1.5 m). A locked space's lines stay (`locked` on its programme line, or `options.locked`); the stair's lines are one through every storey it is on (so it stays one block), and the stair keeps its size unless much is gained.
- **Net area** as `buildLayout` makes it: the cells' area less half the wall's thickness along each boundary piece by role (`rules.types` or `options.types`/`thickness`: numbers, `{thickness}`, `{layers}` or a wall type's name; defaults shell 0.30, structural 0.25, partition 0.10; open, glazed, railing none), each corner's square given back (convex) or taken (concave); checked against the built rooms' net areas in the tests.
- **The score**: per space the square of its error to its target (no target: its change, kept small), its least net width under the minimum and its long-to-short ratio over the maximum of its function, a room's widest wall with a circulation space (a hall, the stair) under `door` (0.90 m, ends of 5 cm each) or with the spaces named in `access`, and how far lines moved. Minimums cost a linear and a steep square term, so they hold unless impossible.
- **Defaults by function** (indicative, not a norm; `width=` and `ratio=` on the programme line or `options.spaces {id: {target, width, ratio, locked}}` override them): Living 3.0 m / 2.5, Kitchen 2.1 / 3.0, Dining 2.7 / 2.5, Bedroom 2.4 / 2.0, Bath 1.5 / 3.0, WC 0.9 / 3.5, Circulation 1.0, Storage 0.8, Office 2.2 / 2.5, Garage 2.8 / 3.0, Technical 1.2 / 4.0, another room 2.0 / 3.0, the stair 0.9, an outdoor space 1.2. The width is the space's narrowest net run (each row and column of its cells, as the checks read it: an L's narrow leg counts), the ratio the worst of its rectangles.
- **The search**: each line's candidate places, then coordinate descent (each line to its best place, the others held) and pair moves (two neighbouring lines at once: a space moved or grown) until nothing improves; deterministic. The P+1E house of `python/examples/house_p1e.py`: about 50–100 ms (Debug build), the test asks under 200 ms.
- **The requirements** (`need` lines, stage 4; `LayoutAdjust.Needs.cs`) moving lines can meet are terms of the score, measured as `LayoutChecks` measures them and nearly hard (a step for missing, then steep): `a door b` (the longest side a shares with b at least 0.90 m on the lines, and on a wall the clear between the walls it meets aimed at too, as for the circulation doors: `access` stays for pairs not written as needs), `a ~ b` where they already touch (the shared side kept at least the module, and not shrunk under 0.90 m or what was drawn), `a facade S` where a has an outside side that way (at least 0.90 m of it), `a over b` where they already overlap (the overlap kept), `a width w` (the narrowest run), `a area lo..hi` (net), `a ratio r` (the box on the lines). Each programme target's 10 % band and Lapin's indicative minimums per function (where no need line speaks; not over a space's own `width=` when missed as drawn) are softer pulls, but any check met as drawn is held nearly hard, so the proposal breaks none (`checks.broken`, listed when it does). What moving lines cannot change is said in `unmet` with the requirement (`need`): kind `cut` (`a !~ b` where they touch, `a ~ b` where they do not, a façade or a stacking the space lacks: "needs a different cut"), `role` (they touch, not through the role named: an `edge` line), `need` (held by the rest, or its walls held). After the search the layout's checks are run on the proposal and compared with the drawing's (`AdjustChecks`: by level and text). The P+1E example with its six needs: about 15 ms median (Debug, warm), the test asks under 300 ms.
- **What is not met** is said with why: `area` (its walls all held; its lines at `maxMove`; or its neighbours' own targets, widths or doors), `width`, `ratio`, `door`, `axis`, `stair` (not in the same place on two storeys: its lines adjusted apart), `storey` (the targets add to more or less than the storey holds between its fixed lines).

The programme line takes `width=2.70`, `ratio=1.8` and `locked` (`bed1 = room Bedroom 13 width=2.70 locked "Bedroom 1"`), written back the same. The proposal's text is the layout written the one way (`LayoutText.Write`, comments not kept): a position whose line did not move is kept as written (an axis, a notebook name, a relative offset), a moved one is written as an axis's name or metres.

Python: `lapin.layout.adjust(layout, rules=None, **options)` and the short API's `adjust(layout, rules)`; options `allow_axis_change`, `max_move`, `door`, `locked`, `spaces`, `access`, `thickness`. It returns the answer with `layout`, the proposal as a `Layout` (the same values and name), to build or to write into the cell; `LayoutError` when the text does not read. In the `[layout]` cell, **Adjust** draws the proposal's lines dashed orange over the drawing (those that moved thicker; `layout.ts` `ghostLines`), lists each space's net area before, after and its target and what could not be met; **Accept** writes the proposal's text into the cell and runs it, **Cancel** drops it; editing the text drops it too. Tests: `SpaceLayoutAdjustTests` (12), `test_layout.py` (+2), `layout.test.ts` (+3).

**Requirements and prompts (stage 4, decision 3587).** A `need` line in the text is a requirement, never an input to draw (`LayoutNeed`, read and written back in the text's order after the programme; errors with their lines): `need a ~ b` (they share a side on some storey), `need a ~ b: open` (… a piece of that role), `need a !~ b` (no side), `need a door b` (a wall, open or glazed piece of at least 0.90 m, indicative), `need a facade S` (an outside side, toward outside or an outdoor space, whose outward bearing is within 45° of S; `S,W` either; N NE E SE S SW W NW), `need a over b` (on every storey above another, `a` overlaps `b` on the storey below; the text's storeys are bottom to top), `need a width 1.20` (narrowest net width: over the space's cells, the shorter of the row and column runs through each, less the walls), `need a area 25..30` (`25` at least, `..12` at most; net), `need a ratio 1.5` (bounding box). `a`/`b` is an id, `outside`, or a function word (`bedroom`, `bath`, `wc`) for every such space; a name matching nothing fails its check and adds nothing to the programme. `LayoutChecks.Of(plan, northAngle, walls)` (`Lapin.Architecture/SpaceLayout/LayoutChecks.cs`) evaluates them, then each programme target (net area within 10 % on each storey the space is on), the stair in one place (`level: "stair"`), and the indicative minimums (`IndicativeMinimum`: width and area per function, only listed when missed, `level: "indicative"`, skipped where a need line or a target speaks for the space). Net sizes: each piece takes half its role's thickness from the space (`walls`, else the build's defaults 0.30 / 0.25 / 0.10, glazed 0.10), the outline inset with its corners counted once (an L's inner corner taken back); they match the built rooms' net areas within 0.05 m² (`test_layout_checks.py`). Façades turn with the project's true north (`Location.Base(...).NorthAngle`, degrees anticlockwise; north is +y at 0). `architecture.readLayout` takes `north?` and `walls?` (`{role: t}` or `{role: {thickness}}`, as `rules.types`) and answers `needs` and `checks: [{need, kind, ok, why, spaces, storeys, line, level}]` (`[]` when the text does not read). Python: `lapin.layout.checks(layout_or_text, walls=None, north=None, failing=False)` and `Layout.checks`. `need a door b` lines are honoured by the build's default openings: a room of `a` with no door toward `b` gets one (`LayoutBuild.Openings.cs` `NeedDoors`, key `need-door-<b>`); a room with stated `rules.openings` keeps its own.

The space layout editor's panel lists the checks, in the notebook's `[layout]` cell and in the plan tool (`ui/src/modules/architecture/spaceLayout/LayoutChecks.tsx`, logic in `checks.ts`; `EditorState.lit`): ✓ met, ✗ failed, ⚠ indicative; hovering one lights its spaces on the storey shown. A prompt below sees the count and every failing check with why (`layoutSummary` → `checksSummary`). A layout's prompt (`layoutPrompt.ts` `isLayoutPrompt`: a house, a floor plan, bedrooms, P+1E, a layout, in English or Romanian; or the checks of a layout above) adds `LAYOUT_SYSTEM_RULES` to the system prompt and the grammar with a worked example (`LAYOUT_EXAMPLE`, a P+1E for 3 whose 17 checks pass, read by `SpaceLayoutChecksTests`) first in the context pack; the answer is a `# %% [layout] id="house"` cell then a build cell (`AnswerPart` keeps `layout` and its id: a free id is taken, so the build cell finds the name; the id of a layout cell above rewrites that cell in place; a layout a prompt wrote is told to the prompts below as a layout cell is, with its failing checks). Before it stays each layout cell is read by the engine (`generateCellCode`'s `checkLayout`); when one does not read, one repair round with the errors and the grammar, kept only when it reads better. The notebook then draws the layout cells it wrote and says how many checks are met. Tests: `SpaceLayoutChecksTests` (24 cases), `test_layout_checks.py` (4), `layoutNeeds.test.ts` (6, the logic in `spaceLayout/checks.ts`), `layoutPrompt.test.ts` (8).

### Shells: `lapin.shell` (decisions 3668–3676)

A shell (*Anvelopă*, `docs/plan-shell-volume.md`) is a building's body kept in the project only: a parametric part cut at the project's storeys into one footprint per storey, read at each storey's plan cut. `lapin.shell.get(name)` (or by id) gives a `Shell`: `.storeys` (lowest first, each with its `rings`, `segments` `{id, a, b, facing, length, axis}`, `own` or `from` the storey below, `terraces`, `cantilevers`, and `built`: the walls each side made), `.footprints` (`{storey name: [[(x, y), …], …]}`), `.footprint(storey)`, `.area(storey)`, `.segments(storey)`, `.walls(storey)`, `.params` (the source's values, `Top` given by the project), `.problems`. Edits are one undo step each (`architecture.editShell`): `.push(storey, side, by, above=False)` (a side id `l0s2` or a facing `"S"`; negative sets it back), `.outline(storey, loops)`, `.reset(storey)` (back to "as below"), `.set(W=14)`; `.build()` applies and builds (`architecture.applyShell`: walls, floors and one room per storey through the space layout's build, the same GlobalIds; nothing rebuilt when unchanged). `lapin.shell.list()`, `lapin.shell.create(name, footprint=… | rectangle=(x1, y1, x2, y2))`. Tests: `ShellTests` (7), `test_shell.py` (4). What a build makes is one group named as the shell, the same at every build (decision 3811): the build's answer has its id as `group`, so does `.group`; `.explode()` ungroups it, its elements made plain (no `spaceLayout` left, so a script counting what the shell built by `attrs.spaceLayout` no longer sees them) and the shell left unbuilt, one undo step.


**Knives, rooms, roles and walls moved by hand** (decisions 3743–3775). `.knife(dir, at=…, axis=…, offset=…, value=…, storey=…, a=…, b=…, exact=False)` adds a knife (`exact=True`: a free knife kept to the millimetre, not on the 10 cm module), `.knives(storey)`, `.cells(storey)`; `.room(id, function, target)`, `.assign(storey, cells, space)`, `.needs(...)`; `.attic(storey)`, `.attic_limits(low, high)`, `.attic_counts(low, reduced)`; `.void(storey, cells)`. `.edge(storey, a, b, role)` gives the whole boundary between two spaces (or a space and `outside`) a role; `.edge(storey, role=…, dir="x", at=6.0, from_=0.0, to=4.5)` a piece of a line on the axes; `.edge(storey, role=…, p=(12, 2.25), q=(10.5, 6.75))` a piece of a leaning line on a cut storey; `role=None` takes the edge away.

**References, temporary dimensions and the padlock** (decision 3848). `.knife("x", ref="k1", offset=1.5)` places a knife 1.50 from another, `.knife("y", ref="face:N", offset=-0.9)` 0.90 inside each storey's own north face (`ref="side:l0s2"`: that side); it follows its reference when it moves, and a loop is refused naming it. `.dims("k2", storey)` answers the temporary dimensions edit mode shows (`[{to, kind, name, side, at, value, parent, locked}]`; a side's id, `"l0s1"`, for a façade); `.set_dim("k2", to="k1", value=1.37, storey=…)` types into one (exact; a side is pushed); `.lock("k2", to="k1")` makes it the knife's reference for good, `.unlock("k2")` frees it where it stands. `.knives(storey)` gives each knife's `parent`, `parentAt` and `locked`.

`.build(on_conflict="replace", axes=None, follow=True, exact=None)` applies and builds. Since decision 3841 what a shell builds cannot be edited by hand (a command aimed at one of its elements is refused: change the shell, or `.explode()`), so the answers below matter only for a project saved before then (legacy, kept working as they were). Walls the last build made and only moved by hand since go back into the shell first: a free knife's wall moves the knife, an offset knife's its offset, a diagonal knife's its points, a wall on the footprint's side pushes the side (the whole of it, or the stretch the moved walls ran along). A wall on an axis is answered by `axes={"B": "move"}` (the grid axis moves, what is on it follows) or `{"B": "keep"}` (the wall kept as it was put, for good). `exact=True` keeps free knives exactly where their walls were put, `exact=False` rounds them to the module (unsaid: rounded). `follow=False` takes nothing back. With `on_conflict="ask"` nothing is built while something is still to answer; the result is then `{"conflict": [{id, class, name}], "axes": [moves on an axis], "follows": [moves taken by themselves], "offModule": bool}`, else the build's result with `followed` and `axesMoved`. `.moved()` reads the same without building: `{"follows", "axes", "offModule"}`, each move `{wall, storeyId, kind (free, offset, diagonal, axis, side), by, knife | side, axis | facing}`; on a shell built since decision 3841 it answers nothing moved. `.edited()` lists what else was changed by hand. Edit mode's own build sends `conflict: "auto"` (decision 3842): nothing asked, an older project's hand edits taken in exactly.

**Shown in the window** (decision 3776). `.show(step=None, storey=None)` (or `lapin.shell.show(name_or_shell, step, storey)`) shows the shell as its edit mode does, on a step (`body`, `knives`, `rooms`, `roles`, `style`, `roof`; `lapinbim._shell.SHOW_STEPS`) and a storey (its name or id), and the window then follows it: every edit the script makes is drawn by itself in plan, in 3D and in the panel. It never waits (the host's `script.show` is answered at once and tells this computer's windows a `script.output` event `{type: "show", what: "shell", id, step?, storey?}`); Esc or Done leaves it applying nothing; a draft the user has not applied is never replaced. It returns the shell, so `lapin.shell.create("Body", rectangle=(0, 0, 12, 9)).show("body")` opens it as it is made. `.body()` (decision 3785) gives the source solid before it is cut, as the engine builds the part (`architecture.shellBody`): `{ok, key, volume, bodies: [{positions, indices, edges, volume}]}` in metres in the project's frame, `volume` in m³; `ok` false with a `message` when the source builds nothing; `key` is the read's `bodyKey` and changes only when the solid does.

```python
# An older project (before decision 3841): walls moved by hand then, taken back.
body = lapin.shell.get("Shell 1")
m = body.moved()
if m["axes"]:
    body.build(axes={mv["axis"]: "move" for mv in m["axes"]}, exact=m["offModule"])
else:
    body.build()
```

### References picked in the model: `lapin.ref` (decision 3504)

docs/plan-python-notebook-2.md §1.5. `lapinbim._ref` (`lapin.ref`, a `Refs` over the module's connection; `Refs(lambda: client)` for another):

- `lapin.ref.elements(*ids)` → `ElementsRef`, a list of `Element` in the order given (`.ids`, `.name`); ids, Elements or lists of them.
- `lapin.ref.edge(id, part)` → `EdgeRef`: `points` (`(x, y, z)` tuples, metres, model coordinates), `start`, `end`, `length`, `closed`, `normal`, `element`, `fragile`.
- `lapin.ref.face(id, part)` → `FaceRef`: `outline` (counter-clockwise seen from outside), `holes`, `normal` (outward, unit), `plane` (`(origin, normal)`), `area` (holes taken out), `centre`.
- `lapin.ref.point(x, y, z=0, storey=None)` → `PointRef`, a tuple `(x, y, z)` with `storey` (its name, id or Element; z is then over its elevation) and `world`.
- `lapin.ref.parts(id)`: the element's parts as the engine lists them.

A reference is read when it is made. An element that is gone raises a `LapinError` naming the variable the line assigns (read from the caller's source line) and the count: `north_walls: 1 of 2 walls no longer exists: 1hOS…. Pick it again (Re-pick).`; an edge asked of a face part (or the reverse) says which call to use.

The engine's queries (core, `ElementParts.cs`; listed in the command catalogue):

- `elements.parts {id}` (or `{ids}`: a list) → `{id, ifcClass, name, parts: [part…], faces, edges}`, `faces`/`edges` the counts of the raw ones;
- `elements.part {id, part}` → one part: `{name, label, kind: "edge"|"face", points, closed, normal?, length | area, plane?, holes?, fragile, id, ifcClass}`; an unknown name is refused, naming the parts the element has; null for an element the model lacks;
- `elements.partAt {id, point, normal?}` → the part a pick lands on (an edge within 5 cm in 3D, 8 cm in plan; else the named face, `ElementFaces.At`; else the nearest raw face), with `role` and `outline` as `core.faceAt` answers, so a face tool given `query: "elements.partAt"` lights it.

A module names its classes' parts with an `IElementParts` service (`ArchitectureParts`: walls, floors, roofs; `StructureParts`: beams, columns), built on the named faces of `IElementFaces` and on the elements' attributes, never on the body, so a part survives a rebuild. Walls: `axis` (on the core, at the base; a curved wall's chorded by `PathCurve.Line`), `exterior` (the right side, the first layers'), `interior`, `top`, `bottom`, `start`, `end`. Floors: `top`, `bottom`, `outline` (closed, at the top), `side[i]`. Beams: `axis` (at the bottom, the clear span), `top`, `bottom`, `left`, `right`, `start`, `end`, `bottom_left`, `bottom_right`. Columns: `axis` (bottom centre to top centre), `top`, `bottom`, `side[i]`. Pitched roofs: `ridge` and `eave` (the longest; `ridge[i]`, `eave[i]` each when several), `top` (the largest slope; `top[i]` each), lifted plumb by the roof's thickness, and `outline` (in plan, at the wall plates). A class covered by named faces only (footings) gets them under their roles in lower case (`top`, `step[0].side[1]`). Not covered: flat roofs and vaults beyond their outline, curtain walls, doors and windows, stairs, railings, Studio solids, MEP, foreign (IFC) elements without Lapin's attributes — they have their raw `face:n` and `edge:n` only, numbered in the body's order and marked `fragile`.

In the notebook, `# %% [refs]` is a cell kind of its own (`notebook.ts`, runnable like code); `refs.ts` reads and writes its lines (`parseRefs`, `refLine`, `upsertRef`, `insertAtCursor`, `proposeName`, `describeRefs`) and `refPick.ts` runs the pick: elements through the window's selection, a point through a point tool (`scripting.refPoint`), a part through a face tool asking `elements.partAt` (`scripting.refPart`), both off the ribbon (`legacyTools`). A chip hovered lights the reference's parts (or its elements' bodies, `element.bodies`) through the module's plan and 3D overlays (`RefHighlight.tsx`). `promptContext` takes a lookup of the model's elements and describes each reference (`describeRefs`).

### The short API: `lapinbim.easy` (decision 3507)

docs/plan-python-notebook-2.md §5.2. A thin layer over the unchanged `lapinbim`: every call is one `lapin.<module>.<command>` call or a read of `lapin.model`, so the full calls and every script written so far stay valid. The notebook has the short names ready (the kernel binds `lapinbim.easy.exports()` in its namespaces beside `lapin`, and leaves them out of the variables the assistant is told about); anywhere else, `from lapinbim.easy import *` (a plain `import lapinbim` brings none of them; `lapinbim.easy` is also what `from lapinbim import easy` finds).

```python
wall((0, 0), (5, 0), h=3)                       # architecture.addWall on the current storey
slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=20*cm) # a slab type of that thickness is found ("Floor 200") or made
column((2, 3), h=2.8)                           # structure.addColumn, then its own height
beam((0, 0), (5, 0))
w = walls()[0]
door(w, at=1.2, width=0.9)                      # at: metres along the wall
window(w, at=3.5, sill=0.9, width=1.2, height=1.2)
room([(0, 0), (4, 0), (4, 3), (0, 3)], name="Kitchen")
for c in columns(storey="Ground floor"): ...
selected(walls)                                 # the selection, only the walls
q = 12*kN/m                                     # 12000.0
```

| Creator | Runs | Positional | Keyword arguments |
|---|---|---|---|
| `wall` | `architecture.addWall` | `start, end, h` | `storey`, `type`, `base`, `top`, `join`, `flip`… (every other argument the command reads, in snake_case; `height`, `base_offset`, `top_offset` are accepted too) |
| `slab` | `architecture.addSlab` | `points, t` | `storey`, `type`, `offset`, `arcs` |
| `column` | `structure.addColumn` | `at, h` | `storey`, `type`, `rotation`, `section`, `base` |
| `beam` | `structure.addBeam` | `start, end` | `storey`, `type`, `top`… |
| `door`, `window` | `architecture.addDoor`, `addWindow` | `wall, at` | `type`, `sill`, `width`, `height`, `flip_hand`, `flip_side`… |
| `room` | `architecture.addRoom` | `points` | `storey`, `name`, `number`, `height`, `function`… |

- **The storey** is the current one unless `storey=` names another: its name, its elevation (a number) or the storey. The current storey is the one the window draws on (the window tells the engine with `script.selected {ids, storey}`, read back by `script.selection` as `storey`), else, as the assistant's old rule said, the ground floor: the lowest at or above ±0.00, never the foundations. `use_storey("First floor")` sets it for the run, `use_storey()` clears it. A door or window goes where its wall is.
- **The type** is the class's default unless `type=` is given: a type's name (the class's types are searched, a near name is suggested) or the type itself.
- **They return** the new `Element` (read from the model), or, inside `with lapin.batch():`, a `Deferred` (a later command of the same batch cannot use its id: a door on a wall made in the same batch needs `lapin.step()` instead). A wrong keyword, a missing argument or too many positional ones raise `TypeError` naming the creator and the nearest right name; `slab` with `t` and `type` both is refused.
- **Queries**: `walls() slabs() columns() beams() doors() windows() rooms()` (`IfcWall`, `IfcSlab`, `IfcColumn`, `IfcBeam`, `IfcDoor`, `IfcWindow`, `IfcSpace`), each with `storey=` and `where=` (a function of the element, or a dict `{"name": "W1"}`); `elements(cls, storey=, where=)` (a class name, one of these queries or a list; without a class every element); `selected()` and `selected(walls)` (elements of the window's selection, filtered by class); `storey(name)` (a name, an elevation, an element; no argument: the current one) and `storeys()` (lowest first). The queries read the whole model by default, not the current storey.
- **Units** are plain floats in SI, no library: `m cm mm km inch ft m2 cm2 mm2 ha m3 cm3 mm3 litre deg rad N kN MN kg t Pa kPa MPa GPa Nm kNm s`. `30*cm == 0.3`, `12*kN/m == 12000.0`, `length/cm` reads in centimetres. The names are those the notebook's calculation cells use (stage 7).

The creators' table is written from the command catalogue by `scripts/python-easy.mjs` (`node scripts/python-easy.mjs`; `--check` fails when `python/lapinbim/_easy_gen.py`, `python/lapinbim/easy.pyi` or `ui/src/modules/scripting/easyApi.generated.ts` is not what the catalogue makes, and the script fails when a command or an argument its table names is gone): which command each short name runs and how its usual arguments are placed (a segment, a polygon, a point, a host wall) are the table in the script, every other argument the command reads becomes a keyword. The queries, the storey and type lookups and the units are `python/lapinbim/easy.py`. The assistant writes the short form: the system prompt (`ai.ts`) and the context pack's recipes and Short API block (`contextPack.ts`) use it, and the validator (`validate.ts`) checks a short call's keywords and positional count against `easyApi.generated.ts`. Tests: `python/tests/test_easy.py` (26, the last four against a real engine), `validate.test.ts`, `contextPack.test.ts`.

### The kernel's own connections (stage 3)

The engine gives each kernel it starts a token of its own (32 random bytes, `LAPIN_SCRIPT_TOKEN` in its environment, new with each Python process). `lapinbim` takes it out of the environment as it loads (a process the script starts does not inherit it) and every connection it opens to that engine shows it: `script.join {token}` (the host's, refused to a guest). The hub then gives that connection the kernel's step key (`EngineHub.Client.StepKey`, `ScriptHost.KernelKey`), the connection the session sees (`Session.Connection`): so the module's own connection (`lapin`) and any a script opens itself (`lapinbim.Lapin()`, `l.joined` is true) edit in the run's step, and every other connection (a terminal script, the MCP bridge, the window) is still refused while it is open. A wrong token, or a kernel's from before a Restart, is refused (*That is not the Script panel's Python…*) and the connection stays its own. The step is rolled back when the last connection of its key goes.

### The project's scripts, trust, the selection (stage 3)

- **`LapinScript`**, the open engine module `scripting` (`engine/src/Modules/Scripting/Lapin.Scripting`): a resource with its name (a file name ending `.py`, unique whatever its case), `code`, `language` (`python`), `description` and `sha256` (of the code, UTF-8, lowercase hex). Commands, one undo step each: `scripting.save {id?, name, code, description?}` (new, or by id changed and maybe renamed), `scripting.rename {id, name}`, `scripting.delete {id}`; queries `scripting.list` (no code), `scripting.get {id | name}`. The core's own edits (`element.update`, `element.rename`, `setParam`, moves) are refused on a script (its code and hash change together); `element.delete` takes it like any content, the host's only. A guest is refused every `scripting.*` command, alone or in a batch (`EngineDispatcher.HostOnlyCommands`), and every generic command on a script (delete, rename, group, copy, move; stage 4).
- **In the .lapin**: each script is also written as `scripts/<name>` (UTF-8), a part listed in the manifest with `module: "scripting"` (`IPackageTexts`, `LapinPackage.TextFolders`); Lapin reads the entity, never the text. Another tool's files in `scripts/` are foreign parts, kept byte for byte beside them (decision 345); a project script named as one of them is what the package holds from then on. An edition without the module keeps the entities (decision 484) and writes their `scripts/` parts back as they came (`PackageForeign.ModuleParts`). Versions keep the scripts with the model.
- **Trust** (`docs/plan-python-scripting.md` §7): a project's script never runs as it opens; the panel asks before its first run and after its code changed (Run once / Trust / Cancel). Trust is kept on this computer by the code's SHA-256 in `<user-dir>/scripting-trust.json`: `script.trusted {sha256}`, `script.trust {sha256}`, `script.untrust {sha256}`. Code the user saves into the project is trusted as it is saved.
- **Consent is the window's** (decision 4800, after Rust3D's "agents cannot give that consent"): `script.trust`, `script.answer`, `extensions.install`, `extensions.installLocal`, `extensions.enable`, `pair.answer`, `sites.set`, `share.start` and `share.setRole` (`EngineHub.ConsentMethods`) are answered only on the app's own window's connection. The engine makes a window token for each run (32 random bytes) and says it on its ready line (`LAPIN_HOST_READY {"port":…,"window":…}`) to the shell that started it; the shell's windows connect to `/ws?window=<token>` (the desktop's `engine_url`; `pnpm dev` and the guide name it with `LAPIN_WINDOW_TOKEN`, taken out of the engine's environment so the Script panel's Python never inherits it; the desktop's log keeps the ready line without it). Any other connection of this computer, `lapinbim.Lapin()`, the kernel's own, the MCP bridge, is refused: *Only the person at the Lapin window can trust scripts, install extensions or let others in.* Taking consent back and reading stay open to them: `script.untrust`, `script.trusted`, `extensions.disable`, `uninstall`, `modules`, `sites.revoke`, `share.stop`, `share.kick`. `script.run` is not gated: a program on this computer runs its own code anyway, and a project script runs again by itself only when its code is trusted.
- **The selection**: the window tells the host what it has selected as it changes (`script.selected {ids}`, a call with no id; on the desktop always, since decision 540, so a program in a terminal or VS Code has it too); `script.selection` answers it, `lapin.selection()` reads it as elements, `lapin.selected()` with what each is (`script.selection {details: true}`), and every connection of this computer gets it as the `selection` event (below, *External geometry and live scripts*).

## The recorder (stage 3)

The Script panel's **Recorder** tab (`ui/src/modules/scripting/recorder.ts`) hears every call the window makes (`EngineClient.onCall`, where every tool's edit passes, overridden or not) and writes each `doc.execute` as one line from the catalogue: `wall1 = lapin.architecture.add_wall(storey_id=storey1, x1=0, …)`.

- What a command made is bound to a variable (`{id}` → `wall1`, then `wall1.id`; `{ids}` → `walls1.ids[0]`); a storey is looked up by name and elevation (`storey1 = lapin.model.storey("Ground floor", 0)`), a type or resource by class and name (`lapin.model.find(…)`), another element by its id (`lapin.model["…"]`); with *Selection as lapin.selection()*, an `ids` that is the window's selection is `lapin.selection()`.
- An `edit.batch` is a `with lapin.batch("…"):` block. An Undo takes the last recorded step back out of the script and a Redo puts it back, so the script holds the end result and runs as one undo step in the panel; an Undo of what came before the recording is `lapin.undo()`.
- Keywords where lapinbim maps them back to the engine's key (`camel(snake(k)) == k`); other keys, and a `None` (which a keyword would leave out), go in the dict passed first. A command the catalogue lacks is `lapin.execute("…", {…})`; a namespace named as one of the module's own names is `lapin.ns("…")`.
- Not recorded: queries, the panel's own `scripting.*`, what a script does (its own connection's).
- Record / Stop, Copy, Save as script (into Mine, opened in the editor). `python/tests/fixtures/recorded_walls.py` is what `recorder.test.ts` makes of a session and what `python/tests/test_steps.py` runs on a new project.

## Tools and dialogs (stage 4)

### `lapin.ui.ask`: a question to the user

```python
v = lapin.ui.ask("Perimeter walls", {
    "width": lapin.ui.number(8.0, unit="m", min=0.5),      # a number, its unit written beside it
    "count": 4,                                            # plain values: an int, a float, a str, a bool, a list (a choice)
    "kind": lapin.ui.choice({"b": "Brick", "c": "Concrete"}),
    "closed": lapin.ui.checkbox(True),
    "wall": lapin.ui.element("IfcWall"),                   # picked in the model (the selection; Use selection)
    "walls": lapin.ui.element("IfcWall", multiple=True),
    "storey": lapin.ui.storey(),                           # the active storey first
    "type": lapin.ui.type_of("IfcWallType"),
}, text="Four walls round a rectangle.")
if v is None: ...                                          # Cancel
```

- A dict of the values in the fields' order, or `None` when the user cancels. Numbers are floats (`integer=True` or a plain `int`: ints), an element, a storey or a type an `Element` read from the model (a list with `multiple=True`); `required=False` lets one be empty (`None`).
- The dialog is the window's own (`ui/src/modules/scripting/AskDialog.tsx`, its logic `ask.ts`): only the kinds above, drawn from their JSON; nothing of the script is run in the window (no HTML, no JavaScript). It floats without a backdrop, so the user selects in the model while it is open.
- Protocol: the host method **`script.ask {title, fields, text?, ok?}`** (the host's, refused to a guest), checked (1 to 64 fields, each key once, a kind of `number`, `text`, `choice`, `bool`, `element`, `storey`, `type`, `image`) and sent to this computer's windows as a `script.output` event `{type: "ask", ask, title, fields…}`; the first window to answer **`script.answer {ask, values}`** (or `{ask, cancel: true}`) ends it, and the others get `{type: "asked", ask}` and close theirs. The asking connection's reply comes when it is answered; its other calls go on meanwhile (`EngineHub.ReplyWhenAnswered`), so a Stop's rollback is never held up. A Stop of the panel answers the kernel's questions `{cancelled, stopped}`, on which lapinbim raises `KeyboardInterrupt` (the script never goes on as if the user had cancelled); a connection lost takes its questions away.
- It works from a terminal too (any local connection asks; the window answers).

### `lapin.ui.image` and `lapin.ui.show`: what a script made, in a dialog (forum topic 340)

A script shows a picture or a page it made (a diagram, a chart, a report) in the same dialog:

```python
import lapinbim as lapin

# A simply supported beam under a uniform load: its shear force and bending moment diagrams, as SVG.
L, q = 6.0, 10.0                                   # m, kN/m
xs = [L * i / 60 for i in range(61)]
V = [q * L / 2 - q * x for x in xs]                # kN
M = [q * x * (L - x) / 2 for x in xs]              # kNm

def plot(values, y0, scale, colour):
    pts = " ".join(f"{20 + x / L * 360:.1f},{y0 - v * scale:.1f}" for x, v in zip(xs, values))
    return (f'<polyline points="20,{y0} {pts} 380,{y0}" fill="{colour}" fill-opacity="0.25" stroke="{colour}"/>'
            f'<line x1="20" y1="{y0}" x2="380" y2="{y0}" stroke="#333"/>')

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="400" height="260" font-family="sans-serif" font-size="12">
  <text x="20" y="16">V (kN): {max(V):.1f} … {min(V):.1f}</text>{plot(V, 70, 1.5, "#2b6cb0")}
  <text x="20" y="146">M (kNm): max {max(M):.1f}</text>{plot(M, 160, -1.8, "#c05621")}
</svg>'''

lapin.ui.show("Beam 6 m, 10 kN/m", svg=svg, text="Shear force and bending moment.")
```

- `lapin.ui.image(content, mime="image/svg+xml", *, label=None, width=None, height=None)` is a field of `ask` that only shows: `content` an SVG's or an HTML page's text (`mime="text/html"`), or a picture's bytes (`mime="image/png"`, `image/jpeg`, `image/gif`, `image/webp`; bytes of an SVG or a page are read as UTF-8). It has **no value** in `ask`'s answer (a question of only images answers `{}`), it has no label unless given one, and a palette never takes it (`ValueError`). `width`, `height`: pixels; a picture without them keeps its own size, a page is 480×320; never wider than the window.
- `lapin.ui.show(title, *, svg= | image= (bytes; mime=, else PNG) | html=, text=None, label=None, width=None, height=None)` is `ask` with only that field (key `output`); its dialog has one button, Close (Escape too), and it returns `None`.
- **Modal for the script, as `ask` is**: the call waits until the dialog is closed (a Stop of the panel takes it away and stops the script). The window goes on meanwhile; the dialog floats without a backdrop, as wide as its pictures, and scrolls when they are tall.
- **Nothing of the script runs in the window**: an SVG or a raster picture is drawn as an `<img>` from a `data:` URL (an SVG's scripts never run in an image, what it links to never loads, its text keeps its Unicode: Thai labels draw as written, with the fonts of the system); a page goes into an `<iframe srcdoc>` with `sandbox=""` (no scripts, no forms, no origin of its own, no way to the window), under the app's own CSP. Nothing is ever put into the window's own page (`ui/src/shell/askFields.ts`, `imageSource`; `AskField.tsx`, `ImageField`).
- Protocol: a field `{key, kind: "image", mime, content | base64, label?, width?, height?}`. The host checks it (`ScriptHost.CheckImage`: a type of `ImageMimes`, text only for SVG and HTML, valid base64, at most 8 M characters) and refuses the question otherwise; the window keeps only what it draws (`readField(…, images: true)`, never for a palette or a graph). Not built (stage 1): placing the picture in a view, saving it from the dialog.

### `lapin.ui.tool`: a tool in My tools

```python
@lapin.ui.tool("Perimeter walls", icon="square", tooltip="Four walls round a rectangle")
def perimeter():
    ...

lapin.ui.tool("Whole script", icon="W")          # bare: the tool runs the whole script
lapin.ui.tool("By name", run=some_function)
```

When the Script panel runs a saved script (Run), the kernel says back the tools it registered (`{type: "tools", source, tools}`) and the window keeps them (`lapin.scriptTools.registered` in the browser's storage) until the next Run of that script says otherwise. From a terminal `lapin.ui.tool` only gives the function back, so the script runs there unchanged.

A tool's click is one Run, one undo step named after the tool: `script.run {code, name, tool: {name, call, main}, source}`. The kernel runs the script in a namespace of its own, as `__main__` when the tool is the whole script, else as a module (`__name__ == "__lapin_tool__"`, so code under `if __name__ == "__main__":` does not run), then calls the tool's function: `call`, a function of the script by its name, else the one `lapin.ui.tool` registered under the tool's name as the script loaded. The console's names are left alone.

### Panels, sizes, menus and palettes (decision 528)

```python
with lapin.ui.panel("Walls"):                                # a group of My tools of the script's own
    @lapin.ui.tool("Perimeter", icon="square", size="small")  # small: a line, three stacked
    def perimeter(): ...

    with lapin.ui.menu("Openings", icon="door"):             # one button, a pulldown of its tools
        lapin.ui.tool("Door", run=add_door)
        lapin.ui.tool("Window", run=add_window)

    p = lapin.ui.palette("Wall tools", icon="wall")          # a floating panel, opened by its button
    p.heading("New wall")
    p.text("Drawn on the active storey.")
    p.field("height", lapin.ui.number(2.8, unit="m", min=0.1))
    p.field("kind", lapin.ui.choice({"b": "Brick", "c": "Concrete"}))
    p.separator()

    @p.button("Make", icon="hammer")
    def make(v):                                             # v: {"height": 2.8, "kind": "b"}, as ask gives them
        ...

    with p.row():                                            # buttons side by side
        p.button("Short", run=short)                         # a function with no parameter is called without the values
        p.button("Long", run=long)
```

- **Panels**: `lapin.ui.panel(name)` registers nothing alone; the tools, menus and palettes made inside its `with` block (or with `p.tool(…)`, `p.menu(…)`, `p.palette(…)`, or `panel="Walls"`) go, the first time they are seen, into a My tools group of that name (an existing one of that name, else one made among the script's other panels in their order) instead of **Scripts**. The same rule as before: put in once; a tool the user moves or takes out stays where they put it. `panel(name, icon=…)` takes an icon for later; groups show none now.
- **Sizes**: `size="small"` (tools, menus, palettes) puts it small the first time; the band stacks small ones by three.
- **Menus**: `lapin.ui.menu(name, icon, tooltip, size, panel)` is one button whose pulldown lists its tools (`with m:`, `m.tool(…)`, `@m.tool(…)`). Each of them is still a tool of its own (`script:<source>#<name>`: Commands… finds it, Customize My tools… can place it alone), but it is not put in My tools by itself. A menu with no tool is not shown. Generic: `ToolDef.items` (`ui/src/platform/module.ts`) is a pulldown for any module; the ribbon's and My tools' bands open it under the button (`ui/src/shell/pulldown.ts`, the right-click menu's look), anywhere else its `run` opens it at the pointer.
- **Palettes**: `lapin.ui.palette(name, icon, tooltip, size, panel)` is a button in My tools opening or closing a small floating panel of the window's own (`ui/src/modules/scripting/PaletteWindow.tsx`, its logic `palette.ts`): non-modal, no backdrop, moved by its title bar; where it floats and what its fields hold are kept per palette in the browser's storage (`lapin.scriptPalette.<id>`). Rows, in order: `heading(text)`, `text(text)`, `separator()`, `field(key, value or lapin.ui field)` (the kinds `ask` has, drawn by the same code) and `button(name, run=f, icon, tooltip)` / `@p.button(name)`; `with p.row():` puts the buttons made inside side by side. Limits: 200 rows, 64 fields, 50 buttons (8 in a row), texts of 2000 characters; the window reads the rows again and keeps only what it draws.
- A palette's button is **one Run, one undo step named after the button**, exactly like a tool, and the buttons wait while a script runs: `script.run {code, name: <button>, tool: {name: <button>, call, palette: <palette>, values}, source}`. The window checks the fields first (as the dialog does); the host's `ToolOf` lets `values` through as an object of at most 64 keys and 64 KB of JSON (else a `CommandException`). The kernel loads the script as a module, finds the palette and the button registered under their names (`_ui.press`), and calls its function with the values converted as `ask` converts its answer (numbers, elements read from the model…) when it takes a parameter, else with none.
- What the kernel says back: each entry of `{type: "tools"}` may carry `panel`, `size` and a tool's `menu`; menus are `{kind: "menu", name, icon, tooltip, panel?, size?}`, palettes `{kind: "palette", name, icon, tooltip, panel?, size?, rows}`. Entries kept by older builds (no `kind`) read as tools.
- An extension's script (Lapin Extensions) runs from its header only: it takes `panel=` and `size=` there, and has no menus or palettes. Trust is unchanged: Mine always, a project's script only when trusted here. Desktop only, as tools.

### The plug-in header

```python
# lapin: name="Perimeter walls", version="1.1.0", requires="scripting, lapin>=0.1.900"
# lapin: tool="Perimeter walls", icon="square", tooltip="Four walls round a rectangle", run="perimeter"
# lapin: panel="Walls", size="small"
```

`# lapin:` lines among the comments at the top of the script (before its code), each `key=value` pairs (quoted, or bare up to the next comma), read without running anything (`ui/src/modules/scripting/header.ts`; `script.files` gives each script of Mine's first 4 KB and hash for it):
- `tool`: the tool's name (`tool=yes`: the script's `name`); `run`: the function it calls (a Python name; none: the whole script as `__main__`); `icon`: one of Lapin's icons (`ui/src/icons/icons.json`: `wall`, `door`, `stair`…) or of a set of lucide's (`square`, `ruler`, `layers`, `grid`, `star`, `wrench`…: `ui/src/shell/toolIcons.tsx`), else a letter (`icon="P"`, else the name's first); `tooltip`;
- `name`, `version`, `description`; `requires`: modules the edition must have and `lapin>=0.1.N` — a tool whose script needs what this Lapin lacks is not offered;
- `panel`: the group of My tools the tool goes in (else Scripts); `size="small"`: put small (decision 528).

### Where tools come from, and trust

`ui/src/modules/scripting/tools.ts` (pure) and `scriptTools.ts` (the store): each tool is `script:<source>#<name>` among every tool (`ui/src/platform/extraTools.ts`, so in `allTools`, Customize My tools…, the quick tools and Commands…), and a tool seen the first time goes into My tools' group **Scripts**, once.
- **Mine**: the header's tool and the registered ones.
- **The project's scripts**: only when their code is trusted on this computer (`script.trusted`): an untrusted project never puts a button in the user's ribbon. `script.untrust {sha256}` (the panel's Forget trust) takes it back.
- **Lapin Extensions** (the `script` kind, decision 499): the installed script's header tool shows; its first click asks Run once / Trust / Cancel by the code's SHA-256, like a project's script; Extensions → Installed → **Run script** runs it (its tool, else the whole script).
- Tools work with Developer extras off; a run that fails says so in a notice when the panel is not open.
- A guest of a shared session never deletes, renames, groups, copies or moves a project's script through the generic commands, alone or in a batch (`ScriptingModule.Before`, refused when `HostFiles.GuestCall`), besides `scripting.*` (`EngineDispatcher.HostOnlyCommands`).

## Tests

`pnpm test:python` (`scripts/test-python.mjs`, part of `pnpm test`) runs `python/tests` with the standard library's `unittest` on the oldest Python found from 3.11 and the newest, each against an engine of its own: the built Debug host on a free port with a temporary user folder (`python/tests/engine.py`), as `scripts/lapin-mcp-check.mjs` starts it, never the engine of `pnpm dev`. They cover the WebSocket client against a small server of the test's own (fragments, ping, a 64-bit length, masking, close, a wrong handshake), the LPF1 reader, names and arguments, and against the engine: connecting by `LAPIN_PORT` and by its host files, its `/health` and `engine.hello`; how a program finds Lapin against fake engines of the test's own (`test_discovery.py`: a probe finding a live one and skipping a listener that is not Lapin, a refused or silent one, stale host files, choosing among several, an engine from before `engine.hello`), typed commands, a batch as one named undo step (and all or nothing), undo and redo, a refused command, binary frames, quantities, element edits, diff events, saving, the module's own connection, the catalogue and the stubs; `test_topologic.py`: `from_topologic` and `to_topologic` with a stand-in for topologicpy (holes, faces turned outwards, a non-planar face as triangles, a CellComplex as parts, a Cluster as elements with stable ids, a run again setting the same body and its values, cells and a CellComplex with their dictionaries); `test_adjacency.py`: `room_adjacency` on stand-in bodies (through a wall, through a slab up and down, touching, only the rooms asked for, `through` and `max_gap`) and on a real model (a wall with a door, a room divider, a floor between two storeys, a storey's rooms), and `set_body`'s `attrs` (kept, replaced, taken off, one undo step), lapinbim importing no topologicpy, the kernel's `missing`, and, when a Python with topologicpy is found (a conda or mamba environment under the home folder, or `LAPINBIM_TOPOLOGIC_PYTHON`), a round trip through the engine run by that Python (a prism in and updated, two rooms and the wall between them as a CellComplex and their adjacency); and (`test_live.py`) bodies made and set in metres and millimetres, stable GlobalIds, measures and the selection, a connection's watch, a trusted project script run again by the real Python as its own undo step, and `examples/truss_over_room.py` run against the engine, built and following its room. No Python 3.11 or newer: the run says so and passes; no built engine, no dotnet or no node: the engine's tests are skipped, saying why. `--all` runs every Python found.

## Publishing on PyPI

`lapinbim` is published on PyPI **only with an app release** (the user's decision, 12.11.2026): when a build of Lapin is published for users (`scripts/publish-update.mjs`), the same commit's package is built and uploaded, so a version on PyPI always matches an app users have; never between releases. The release steps: publish the app; then `pnpm build:engine` and `node scripts/publish-python.mjs --upload` from the same commit.

The package's version is Lapin's build version, `0.1.<commit count>`, the desktop app's: a published `lapinbim` carries the catalogue and the stubs of the Lapin built from the same commit. A newer Lapin still works with it (it reads the open engine's catalogue); an engine from before `session.catalogue` uses the copy the package carries.

```sh
pnpm build:engine
node scripts/publish-python.mjs                  # build/python/dist: the sdist and the wheel, with their SHA-256; nothing uploaded
python3 -m pip install --user twine              # once
node scripts/publish-python.mjs --upload         # the same, then twine uploads them (it asks for the PyPI token)
node scripts/publish-python.mjs --upload --test  # to TestPyPI first
```

The script stages a copy of `python/` with the version written in, starts an engine of its own to write `lapinbim/catalogue.json` and `lapinbim/__init__.pyi`, builds the sdist and the wheel with the package's own backend, checks that the wheel imports with its version, stubs and catalogue, and with `--upload` runs `python3 -m twine upload`. The token is the user's own (in `~/.pypirc` as `__token__`, the keyring, or typed when twine asks); it never goes through the script or the repo. `--python <cmd>` picks the Python, `--product <id>` the edition whose catalogue it carries (`lapin` by default).

## A premium module's commands

A module built in another repository (`../lapin-mep`, `../lapin-urban`, …; docs/overrides.md) is not in Lapin's catalogue, which is made from this repository's source. Its repository makes its own and embeds it in its module:

```sh
node ../lapin-pro/scripts/command-catalogue.mjs --root engine/src --out engine/src/Modules/<Group>/Lapin.<X>/catalogue.json
```

```xml
<ItemGroup>
  <EmbeddedResource Include="catalogue.json" LogicalName="Lapin.catalogue.json" />
</ItemGroup>
```

`session.catalogue` reads `Lapin.catalogue.json` from every loaded module's assembly (`CommandCatalogue.ModuleResource`) and fills in the commands and queries Lapin's own catalogue does not have; Lapin's own entries win. The Python package, the panel's completion and the MCP bridge then have that module's arguments, in an installed app too. Run it again when the module's commands change (a step in its build, as Lapin.Protocol's is here).
