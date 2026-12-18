---
name: plan-to-shell
description: Turn a drawing of a house plan (PNG, JPG, PDF, a photo of a sketch, or a DXF) into a Lapin model through the Shell (Anvelopă) - read the plan, confirm the reading with the user, write and run a notebook that builds the body, lines, rooms, roles, storeys and style in the open Lapin, then compare the result with the drawing. Use when the user gives a plan, drawing, sketch or floor plan and wants the house modelled in Lapin - "plan", "desen", "schiță", "releveu", "plan parter", "anvelopă", "shell", "casă din plan", "modelează casa din desen", "fă casa după planul ăsta", "from this plan", "model this house".
---

# Plan → shell: a house in Lapin from a drawing

The user gives a drawing of a house plan; you build it in the **Lapin that is open** through its **Shell** (Anvelopă):
a body cut by storeys, split by lines into rooms, built into walls, floors, rooms, doors, windows, a stair and a roof
as **one group** that keeps its GlobalIds on every rebuild. The work is a **notebook** (a `.py` in percent format) the
user keeps, re-runs and edits in Lapin's Script panel; you run it from the terminal and the window shows each step.

Files beside this one:

| File | What |
|---|---|
| `reading-checklist.md` | How to read a plan: the scale, the body, axes, rooms, gross/net, the interpretation table. Read it before step 1. |
| `notebook-template.py` | The notebook to start from: parameters, setup, body, knives, rooms, roles, upper storey, style, build, compare. |
| `run_notebook.py` | Runs a notebook against the open Lapin from a terminal (`--help`). |
| `examples/` | Two tested drawings and their notebooks: `house-a-plan.png` → `house-a-shell.py` (dimensioned, P+1 identical, English); `house-b-sketch.png` → `house-b-shell.py` (a sketch with one dimension, Romanian). |

Answer the user in their language (Romanian when they write Romanian); Lapin's names (Shell, Add storey above, Explode)
in the language of their interface when you know it.

## 0. Before anything: is Lapin there?

```sh
python3 <this folder>/run_notebook.py --help          # the runner; it finds the lapinbim package by itself on macOS
python3 -m lapinbim engines                           # (with lapinbim importable) the open Lapins: port, product, project
```

- Lapin must be **open** (the desktop app, or `pnpm dev` from the source; not the browser version). Several open: ask
  which, then pass `--port N` or `--project NAME` to every run.
- The runner takes `lapinbim` from: `--package DIR`, `LAPINBIM_PATH`, a lapin-pro checkout it sits in, then the macOS
  app (`/Applications/Lapin.app/Contents/Resources/resources/python`). On Windows or Linux the folder is the
  `python` beside the `lapin-mcp.mjs` path that **? → Connect an AI agent** shows. If it warns that `Shell.show`,
  `add_storey` or `lock` are missing, the app is too old for this skill: ask the user to update it.
- The MCP tools (`lapin_query`, `lapin_execute`, `lapin_overview`) are optional and useful for reading back; the
  building is done by the notebook so the user keeps it.
- Ask before using the open project: the notebook adds a grid, styles and a shell to it. An empty project is best
  (**File → New**). Never run `--new-project` unless the user asks (it discards what is open). Never write into an
  existing IFC file; a DXF is read with Lapin's DXF import into a view, never changed.

## 1. Read the drawing

Read the image (the Read tool shows it; a PDF by its pages; a DXF: import it with Lapin's DXF import and read its
lines and texts with `lapin_query`, or ask for a PNG). Follow `reading-checklist.md`:

- **The scale first, never invented**: a written dimension (check two against each other), a scale bar, a known door
  (0.90 m), or the user's overall size. No scale: ask for one dimension, and stop.
- The **axes** (bays), the outline and its steps (setbacks), the **storeys** (which repeat: "identical first floor"),
  every **room** (function, side, size, the written area, gross or net), the **hall**, the **stair** (where, entered from
  where), **open** boundaries (dashed: kitchen–living, hall–stair), **glazed** walls, the **entrance**.
- Work in metres, x to the east and y to the north from the south-west corner, rounded to 5 cm (10 cm on a sketch).

## 2. Show the interpretation, then WAIT

Show the user a table (the checklist's §5): the scale and its source, the body, the axes, each room with its side,
size and area, storeys, open and glazed boundaries, the entrance, the stair; every assumption marked **?**; then
numbered questions, each with your default. **Build nothing until the user confirms or corrects.** Their answers go
into the notebook's first cell.

## 3. Write the notebook

Copy `notebook-template.py` to a file named after the house (`casa-popescu.py`) in the current folder and fill it, cell
by cell, keeping its structure (`examples/house-a-shell.py` is a complete one):

1. `start` (markdown): the drawing's name and the confirmed table.
2. `params` (`[calc]`): **every number from the drawing**, with units (`hall_w = 1.50 m`); the cells use only these.
3. `setup`: storeys, a grid from the bays (only when the drawing has axes), `show()`, `cell_at()`, `knife()`.
4. `body`: `lapin.shell.create(name)` over the grid (or `rectangle=(0, 0, W, D)`); `set(Top=…)` to the ground floor
   when only one storey is drawn or the upper floor comes by Add storey above; setbacks with `reset(E).push(E, "S", -d)`.
5. `knives`: each room boundary as a line **with its reference**, as the drawing dimensions it: on an axis
   (`axis="B"`), at a distance from one bound to a parameter (`axis="B", value="hall_w"` with `casa.inputs(hall_w=…)`: the
   way to go for every number of the drawing), at a fixed offset (`axis="2", offset=1.20`), from another line or a facade (`ref="hall", offset=1.40`, `ref="face:N", offset=-0.90`;
   these are padlocked), free only when nothing else fits (`at=7.20`). Stop lines where the drawing stops them
   (`to="ax.B"`, `from_="hall"`: a T). Give each an `id`.
6. `rooms`: `casa.room(id, function, name=…)` (a `target=` net area only when the drawing writes net areas);
   `kind="stair"` for the stair, `kind="outdoor"` for terraces; `casa.assign(storey, cell_at(storey, x, y), id)` (cells
   found by a point, never by their ids); a list of cells makes one room without walls between them;
   `casa.needs("kitchen ~ living: open", "bedroom door hall", "living facade S", "hall width 1.20", …)` from what the
   drawing shows (its doors become `door` needs).
7. `roles`: `casa.edge(storey, "kitchen", "living", "open")`, `edge(storey, "hall", "stair", "open")`, glazed pieces
   `edge(storey, role="glazed", dir="y", at=0.0, from_=0.6, to=6.9)`.
8. `upper`: an identical upper floor: `casa.add_storey()` once (guard `len(casa.storeys) == 1`); otherwise each storey
   its own lines (`storey=E`), rooms, voids (`casa.void(E, cells)`), setbacks.
9. `style`: `lapin.styles("Modern", slab=…, entrance="E", stair={"shape": "auto"}, types={…})`, saved and set;
   the roof from the drawing or the user's answer.
10. `build`: `casa.build()`; print its counts and **its warnings** (they name lines and rooms that do not meet).
11. `compare`: the template's cell, with the drawing's areas.

Every cell must be **safe to run again**: get-or-create the shell, add lines only if their id is missing, `reset`
before `push`, Add storey only once. Then Run all rebuilds the same house with the same GlobalIds.

## 4. Run it where the user watches

```sh
python3 <this folder>/run_notebook.py casa-popescu.py --save mine          # every cell; saved into the Script panel's Mine
python3 <this folder>/run_notebook.py casa-popescu.py --from rooms         # parameters and setup, then from "rooms" on
python3 <this folder>/run_notebook.py casa-popescu.py --only compare       # just the comparison
```

- Each cell is one undo step; a failing cell is rolled back and the run stops there with the traceback: fix the cell,
  run again (`--from <cell>`).
- `show(step)` opens the shell in the window on that step and follows each edit; the window never waits. `--pause 0`
  runs without the pauses.
- `--save mine` writes the notebook into the user's scripts (the Script panel's **Mine**: `<user folder>/scripts`, which is
  the repo's `.artifacts/user/scripts/` under `pnpm dev`); `--save project` keeps it in the project (`scripting.save`).
  Save it once it runs, so the user can open it, change a parameter and Run all.
- Reading back without Python: `lapin_query architecture.shells {}` and `architecture.readShell {id}` (storeys, cells,
  knives, roles, programme, checks), `lapin_overview`. Edits through MCP are `lapin_execute architecture.editShell
  {id, op: {op: "knife" | "room" | "assign" | "needs" | "edge" | "push" | …}}`, `architecture.shellAddStorey {id}` and
  `architecture.applyShell {id}`: the same ops as `python/lapinbim/_shell.py` sends. Prefer changing the notebook, so the
  user's copy stays the truth.

## 5. Compare with the drawing, propose, iterate

The `compare` cell prints, per storey: each room's area from the shell's cells (gross, axis to axis) and the built
room's net area, against the drawing (±10 %, on the kind the drawing writes); the checks ✓/✗ with why; walls per storey;
the stair (from / to storey) and whether the stair | hall boundary is open. Report to the user:

- a short table of what matches and **every difference** (an area off by more than 10 %, a room that does not touch the
  hall, a check ✗, a warning of the build, an indicative minimum missed: say *indicative, not a norm*);
- for each difference, one to three fixes (move a line by its parameter, a different need, a role, a door need);
- apply a fix **only after the user chooses it**: change the parameters or cells, run again, compare again; the output's
  last line must say the built elements were **kept** (same GlobalIds), not new.

## 6. End

Tell the user: the house is **one group** named after the shell; a click selects it, a **double-click** (or Tab)
opens the shell's edit mode to change it (lines, rooms, roles, Add storey above, style); **Explode** (right-click) makes
plain Lapin elements, after which the shell no longer updates them; **File → Export IFC** writes them as plain IFC
elements (no group, nothing of the shell; Lapin's own data in `Lapin_*` property sets). The notebook is in Mine (or
the project): change a parameter, Run all, and the house follows with the same GlobalIds.

## Pitfalls (each seen in testing)

- **The stair arrives in the hall only through an open boundary** (`edge(…, "hall", "stair", "open")`) or a door
  need; otherwise it lands in a closed room.
- **On a single storey a stair room is a plain room**: the stair is built only once a storey above exists (Add storey
  above, or the project's next storey inside the shell's `Top`).
- **A new project has two storeys** (Ground floor, First floor) and the shell reaches both: `set(Top=…)` to the
  ground floor's height for a one-storey house, or before `add_storey()`.
- **Add storey above copies the top storey** as it is then (lines with their references, rooms with ids `_2`, roles,
  the stair going up); needs and voids are not copied; run it after the ground floor is finished, and only once.
  A storey already in the project at that level is taken, not doubled.
- **Cell ids are internal** (`2.A`, `kitchen.A`) and change when a line is added: assign by a point (`cell_at`).
- **Bind every line a parameter places with `value=`** (`axis="2", value="bath_from_2"` and `casa.inputs(…)`), not
  `offset=`: a line added with a fixed offset keeps it on a re-run (the guard skips it), and Add storey above copies
  each line with its reference, so an upper floor's copy follows a value but not a changed offset. `follow=True` in
  `knife()` resets an offset on the storey it was made on only.
- **Edits to built elements are refused** ("built by the shell … change it in the shell, or Explode"): change the
  shell (notebook or edit mode), never the walls.
- **Positions derived from references are exact; drags in the window snap to 10 cm.** Free lines go on the 10 cm
  module unless `exact=True`.
- **The drawing's areas**: multiply its dimensions first; axis-to-axis areas are gross, compare them with the cells;
  net areas compare with the built rooms (they lose half of each wall: about 10–15 % on small rooms).
- **A room reachable only through another** shows as a failed `door hall` check: report it, do not hide it.
- Never write into an existing IFC file; Lapin's own property sets never start with `Pset_` (the build's data goes
  into `Lapin_*` sets by itself: add none by hand).
