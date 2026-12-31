---
title: Python scripts
order: 127
summary: Drive Lapin with Python from the Script panel, a developer extra: a notebook of Python, Markdown and AI cells that runs your own Python, each run one undo step.
---

<!-- video python-automation -->

## Choose your Python

Lapin can be driven with Python: every tool is a command, and a script sends the same commands. The **Script** panel is on from the start: the **Script** button is on **View → Developer** and in the quick tools rail at the window's left edge (after the nine numbered tools, beside **Graphs**), and it needs no switch. **Developer extras** on **General** in **File → Preferences…** can turn it off, and back on. Choose the Python on the **Python** page (**Python…** under the switch opens it).

![Preferences → Advanced: the Pythons found on this computer](shots/python-preferences.webp)

- **Python**: the Python the panel runs, your own, **3.11 or newer**; Lapin does not install Python nor any package. The page lists the Pythons found on this computer, each with its version: `python3`, python.org's and Homebrew's, the environments of **conda**, **mamba** and **micromamba** (`miniconda3`, `anaconda3`, `miniforge3`, `micromamba`), pyenv's versions, virtual environments, and those used before. One older than 3.11 is listed but cannot be chosen. Pick one, keep **Found automatically**, or type a path or a command under **Other** (a virtual environment's `python`, for example); **Look again** looks once more after you install one. Get Python from [python.org](https://www.python.org/downloads/) if you have none.
- **External editor**: the editor **Open in external editor** uses, as a command (`code` for Visual Studio Code). Empty, the system's text editor.

Python runs in the desktop app only: in Lapin for the browser the panel says so.

## The Script panel: a notebook

Open **View → Script**. The notebook opens as a view beside the plan or the 3D, the window split in two; it can be moved to a window of its own like any view. Its header says which Python it found, or why it found none.

![The Script panel after a run: four walls, one undo step](shots/python-panel.webp)

- **Mine** and **Project's**, on the left (the first button of the header shows or hides them): your own scripts and notebooks, plain `.py` files kept in Lapin's folder on this computer, and the project's own. Click one to open it; **New notebook** starts from an example.
- **The cells**, in the middle. A notebook is a list of cells, each with its own buttons:
  - **Python**: code, with its colours and indentation. Type `lapin.` and it offers what Lapin has (the commands of every module of your edition, and its own calls); `lapin.architecture.` offers the architecture commands with their arguments. Only the cell you click is edited; the others show their code. A long cell grows to about two thirds of the window and then scrolls inside; drag its bottom right corner to make it taller or shorter.
  - **Markdown**: notes, headings, lists, tables and code, shown formatted; **Edit** (or a double click) writes them, **Preview** or **Shift+Enter** shows them again.
  - **AI prompt → Python**: a request in your words, which a model of your own Ollama turns into Python in the cell below it (see *AI cells* below).
  
  **+ Code**, **+ Text** and **+ AI prompt** under the last cell add one; the arrows move a cell up or down, the bin deletes it.
- **The terminal**, at the bottom (drag its top edge to make it taller, **Show or hide the terminal** in the header): **Terminal**, what every run prints, the errors with their line, and a line to type Python in (**Enter** runs it, **Shift+Enter** starts a new line, **Up** and **Down** bring back the lines typed before), and **Recorder**.

A notebook is saved as one `.py` file, its cells marked by `# %%` lines (`# %% [markdown]` for notes, `# %% [prompt]` for a request), the way Jupytext and Visual Studio Code write them. A script without those lines opens as one Python cell and is saved as it was, so every script written before works as it did; what the cells printed is not saved in the file. Give the notebook a name and **Save** it in Mine; **Open in external editor** opens its file in your editor, and what you save there comes back into the panel.

In the panel, `lapin` is the `lapinbim` package already there, and every cell, the terminal's line and the next run share the same names. The same script runs from a terminal with `import lapinbim as lapin`, while Lapin is open.

```python
# %%
storey = next(s.id for s in lapin.model.storeys if s.elevation == 0)
corners = [(0, 0), (8, 0), (8, 6), (0, 6)]
for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
    lapin.architecture.add_wall(storey_id=storey, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
len(lapin.model.walls)
```

The last line of a cell, when it is a value, is shown under the cell, as in Jupyter. Lengths are in metres and angles in degrees, whatever unit the project shows.

## Run, Stop, Restart, Undo

- **Run** on a cell (**Shift+Enter** or **Ctrl+Enter** in it) runs that cell. Everything it does is **one undo step**: one **Undo** takes all of it away. What it prints shows under it, and its number (`[1]`, `[2]`…) says in which order the cells ran; a cell changed since its run is marked `•`.
- **Run all** runs every Python cell, from the top, as **one undo step** named after the notebook.

  ![One Undo took the run's four walls away](shots/python-undo.webp)

- While a script runs, the model is the script's: a tool you use in the window is refused with *A script is editing the model*; views, selection and schedules go on.
- A run that fails keeps **nothing** of what it did: the model is as it was before it, and the cell shows the error with its line marked.
- **Stop** stops the run; nothing it did is kept. A script that does not stop within two seconds has its Python ended.
- **Restart** starts Python again: the names the cells and the terminal kept are forgotten. **Restart and run all** does both, the way to check that the notebook runs from the top on its own.

### Run again replaces what the cell made

A cell run a second time does not add a second copy: in its one undo step it first takes away what its last run made, puts back the values it had changed on other elements, runs, and gives what it makes now the **same ids** as before (the first new wall takes the first old wall's id, and so on), so tags, dimensions, sheets and schedules that pointed at the old elements keep working. **Undo** brings the previous result back whole. **Run all** does the same for every cell, still as one undo step.

- A cell meant to add each time (one more column per run) is marked `# %% append`: its runs add up.
- A cell that builds a house through a [shell](shell.md) keeps its house when run again: the shell and what it built are the shell's, not the cell's, so they are not taken away; the cell that gets the shell by its name (`lapin.shell.get`, else `create`) finds it, and `build()` updates the house in place with the same ids.
- If you changed by hand an element the cell made (moved, renamed, edited), the run asks first: **Replace them** (the cell's new result), **Keep mine** (your element stays and is yours from then on), or **Stop the run**.
- A value the cell changed on one of your elements that someone changed again since is kept as it is, and the terminal says so.
- On a code cell, **Select what this cell made** selects its elements in the views, and **Delete what this cell made** deletes them (one undo step).
- An element a cell's last run made says so in its **Properties**, under **Notebook**: *Made by the notebook* and the cell; **Open** shows that notebook with the cell in front (a notebook with unsaved changes is never replaced). Run again, that cell replaces it.
- What each cell made is kept in the project for its own scripts (saved with the file, never written on the elements or into an IFC export); for a notebook from your folder or a new one, for this session only.

### Result cells

A cell can show what it worked out in a **result cell** under it: values with their units, tables, notes, small charts and pictures of views, written with `lapin.out`:

```python
lapin.out.value("A_slab", 84.2, "m²", label="Floor area")
lapin.out.table(rows, columns=["Mark", "Length", "Volume"], total=True)
lapin.out.md("All 12 beams pass")
lapin.out.chart(x=spans, y=moments, kind="bar", title="M_max per span")
lapin.out.view("Ground floor", scale=100)       # a picture of the view, drawn by Lapin as it prints
```

- The first run makes the result cell under the code cell; each run after clears it and fills it again, in the cell's one undo step, so **Undo** brings back the result before. `lapin.out.to("loads")` writes into another result cell.
- A length in metres (unit `m`) is shown in the project's units; other units as you write them.
- Hover the result's bar to see which cell made it, when, with which Lapin and which code. **Stale** marks a result whose cell's code or model changed since it was made: run the cell again.
- A project's notebook keeps its results with the project (saved in the file, readable without Python, never in an IFC export); a notebook from your folder or a new one keeps them for this session only.
- An AI prompt below a result cell sees its summary (its first line, its values with units, the size of its tables), never the whole table.
- **Clear the result** takes it away (one undo step); the cell stays, empty, until the next run.
- A project's result can be shown in a written document: **Insert → Notebook result…** in the document editor ([Notebook results in a document](documents.md#notebook-results-in-a-document)). The document shows it as saved, marks it when stale, and its **Update** opens this notebook and runs the cell.

### Calculation cells

**+ Calculation** adds a cell of calculation lines with units, one per line, as on paper:

```
# Beam B1
L = 6.0 m
q = 12 kN/m        # from the slab
M = q·L²/8 | kNm
```

Run it (**Run** or **Shift+Enter**) and each line is shown with its values put in: `M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm`. Double-click the lines to edit them.

- **Units**: lengths (m, cm, mm, km), areas and volumes (`m²`, `m³`), second moments (`cm⁴`, `mm⁴`), masses (kg, t), forces (N, kN, MN), stresses (Pa, kPa, MPa, GPa, `N/mm²`), moments (kNm, `kN·m`), loads (`kN/m`, `kN/m²`, `kN/m³`), times (s, min, h), angles (°, rad) and `%`. Write `²` or `^2`, `·` or `*`, `√x` or `sqrt(x)`.
- **Checked**: adding a length to a force is an error that says so; the line is marked in red with where, and the lines after it go on.
- **Shown in a sensible unit**: a result takes the unit of what made it (`kN/m · m²` gives `kNm`); ask for another after a bar: `σ = F/A | MPa`, or a number of decimals: `| kNm 0.00`.
- A line starting with `#` is a note; `#` after a formula is its comment; a line without `=` is shown with its value.
- **No Python needed**: Lapin computes the lines itself, so a calculation cell works without Python too. A calculation cell reads the names of the calculation cells above it.
- **With Python**: in **Run all** (and Run, once Python is started) the names it defines become Python numbers in SI for the cells below (`M` is `54000.0`, in N·m); `lapin.calc.values["M"]` holds its unit and how it is shown. It reads numbers from the Python cells above it; a Python number has no unit, so give it one in the line: `L = span · m`.
- The formulas are those of parameters and live text, with units added; units work in calculation cells only.
- The **Note view** shows the lines with their values, and **Make a document** writes each line into the document as it is shown. An AI prompt below a calculation cell sees its lines and values.

### Space layout cells

**+ Layout** adds a cell that holds a house's plan as a short text: the structure's axes, the rooms you want, and for each storey how its outline is cut into rooms. A small AI model writes such a text well, and you read it at a glance:

```
x: A=0, B=+4.20, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20

living  = room Living 16 "Living room"
kitchen = room Kitchen 13
hall    = room Circulation 7 "Hall"
stair   = stair
terrace = outdoor terrace

P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
P edge kitchen|living: open
E: x@B [ y@2 [bed1, terrace], y@2.40,4.80 [bath, hall, stair] ]
```

- **Axes**: `x:` the vertical axes, `y:` the horizontal ones; `+4.20` is 4.20 m after the axis before. A name from a calculation cell above may be used: `B=+bay`.
- **The programme**: one line per space, `id = room Function area "Name"`; `stair` for the stair, `outdoor terrace` (or `loggia`, `balcony`, `porch`) for an outdoor space. A space you only name in a storey is guessed from its id (`bed2`, `wc`, `hall`).
- **A storey's cuts**: `x@B [a, b]` cuts at axis B into a west and an east part; `y@2.40,4.80 [a, b, c]` cuts twice into three parts, south to north. A position is an axis, metres (snapped to 10 cm) or `B+1.20`. `.` leaves a part empty.
- **Blocks**: `E + terrace: A..B, 1..2` gives a rectangle to a space (an L is two blocks); `E - …` empties one.
- **Edges**: lines between rooms on an axis become structural walls, others partitions, the outline the exterior walls; `P edge kitchen|living: open` leaves no wall there (a room separation line), `glazed` makes a curtain wall, `railing` a railing.

**Run** draws it under the cell: each storey (tabs **P**, **E**) with its rooms coloured, their names and areas against their targets, the walls by role, the outline of the building, what the floor above leaves uncovered (a terrace) dashed. Errors are shown with their line. With Python started, the cell's id (`house` here) holds the layout for the cells below. The drawing is also an editor, with the same tools as Architecture → Space layout (see Rooms): cut, move a line, paint, place a block, swap, lock, the lines' roles, storeys; each gesture rewrites the cell's text, **Undo** under the drawing steps back, **Text** opens the text to edit it by hand.

**Adjust** straightens a rough layout: it moves the lines between the rooms toward each room's target area (its **net** area, inside the walls, as the build will make it), keeping which rooms touch which. Walls on the axes stay on their axes, the other lines go onto 10 cm steps; rooms keep a sensible least width and proportion for their function (the defaults are indicative: write `width=2.70` or `ratio=1.8` on a room's programme line to set your own) and a door's width on their wall with the hall; a room marked `locked` on its line does not move, and the stair stays in the same place on every storey. The proposal is drawn dashed over your layout, with each room's area before, after and its target, and what could not be met and why. **Accept** writes it into the cell; **Cancel** leaves your layout as it was. In code, `adjust(house, rules)` gives the same proposal (`["text"]`, `["layout"]`) without changing anything. It aims at the requirements too (a door's 0.90 m, a width, an area: those moving lines can meet) and never breaks one that is met; `["checks"]` says how many fail before and after, which it fixes (`["fixed"]`) and which still fail, and `["unmet"]` why: `"cut"` when it needs a different cut (rooms that touch and should not, or the reverse), `"role"` when a side needs another role.

A code cell below builds it, one undo step:

```python
for s in shell(house):          # each storey's outline, terraces proposed, overhangs flagged
    print(s["storey"], s["area"], s["terraces"])
built = build(house, {
    "types": {"shell": 0.38, "structural": 0.25, "partition": 0.10},   # thicknesses, or wall type names
    "slab": 0.20,
    "openings": {"living": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "S", "glazing": True}]},
    "entrance": "E",                                                   # the entrance door on the hall's east side
    "outdoor": {"terrace": {"edge": "parapet", "fall": 1.5}},
    "roof": {"kind": "hipped", "pitch": 30, "overhang": 0.6},
})
```

It makes the walls (their axis on the layout's lines, the exterior walls facing out), a floor on each storey with the stair's opening, the rooms found in their walls with their names and functions, the terrace as an **outdoor space** (an exterior space in IFC, counted apart from the usable area) with its own floor and parapet, the stair, the roof, and the doors and windows. Run it again after changing an axis or a cut: the house is rebuilt and its elements keep their IDs. The example `python/examples/house_p1e.py` builds a two-storey house this way, step by step: the axes and thicknesses in a calculation, the brief in a prompt, the layout with its requirements, Adjust, the build with its rules and a result cell with the net areas, the glazing and the requirements ([Space layout](space-layout.md#in-a-notebook-from-a-brief-to-a-house)). The example `python/examples/shell_house.py` does the same with the [Shell](shell.md) in code: the axes, the set-back storey, the knives, the rooms, the roles, the style and the build, each step shown in the Shell's window, and a changed parameter rebuilds the house with the same IDs.

**Doors and windows** come from each room's function unless the rules list the room (by its id, or `"E/bed1"` for one storey) or its function (`"bedroom"`): a bedroom gets a door toward the hall and windows on its outside walls until their area is at least an eighth of its floor; a living room windows on its façades and a door to the hall (none where it is open to the kitchen or the hall); a bathroom or a WC a door and, only on an outside wall, a small window high up (an inner bathroom has none); the ground floor's hall the entrance door, on the side `entrance` names. An item says `toward` a room (or a list, the first it touches, or `outside`) or a `facade` (N, S, E, W, any), its `type` by name, `offset` from the middle of the side or `from` its start or end, a `count`, `glazing: True` for as many windows as the eighth asks. The share is indicative: set yours with `"glazing": 0.10`. `"openingDefaults": False` keeps only the rooms you list. They are the room's [own doors and windows](rooms.md#doors-and-windows-from-the-room): the room's properties show them. A door you moved or flipped by hand stays where you put it when the house is rebuilt, a window you added there stays, and a door you placed in a wall with the ordinary tool stays while that wall does (the result's `warnings` say when one had to go).

**The stair** block becomes a stair from its storey to the next, fitted inside its walls: straight in a long, narrow block, a dog-leg (two flights and a landing) otherwise; `"stair": {"shape": "straight", "width": 0.9}` or a stair type's name, `False` for none. **The roof** goes on the top storey's outline, its eaves past the walls (`hipped`, `gable`, `shed` or `flat`, a `pitch` in degrees, an `overhang` in metres); an L-shaped floor gets its valley from the roof engine, and gable walls rise to it. A part of the floor below left uncovered is listed in `built["terraces"]`; `"terraces": "build"` makes it an outdoor terrace with its floor and parapet. An outdoor space's settings are in its [properties](rooms.md#outdoor-spaces), or in `"outdoor"` by its id or its kind.

#### Requirements: what the layout must meet

Lines starting with `need` say what you want of the plan; Lapin checks each one every time the cell runs and lists them beside the drawing, ✓ met or ✗ not, with why:

```
need kitchen ~ living: open     the kitchen and the living share a side, with no wall
need bed1 !~ kitchen            the bedroom shares no side with the kitchen
need wc door hall               the WC has a side on the hall a door fits in (0.90 m)
need living facade S            the living has an outside side facing south
need bath over bath             the bathroom upstairs is over the one below
need hall width 1.20            at least 1.20 m wide at its narrowest, inside the walls
need living area 25..30         its net area (inside the walls) between 25 and 30 m²
need bed1 ratio 1.5             its long side at most 1.5 times its short one
```

Instead of a room's id you may write its function, for all such rooms: `need bedroom door hall`, `need bedroom facade S,E` (either). South is down the plan unless the project's true north (Manage → Location) says otherwise. Sizes are net: each wall takes half its thickness from the room (exterior 0.30, structural 0.25, partitions 0.10 m unless the build's thicknesses are given). The list also holds each room's target area (met within 10 %), the stair in the same place on every storey, and, marked **indicative**, the sizes a room falls short of by Lapin's own rough minimums (a bedroom 2.40 m wide and 8 m², a living 3.00 m and 16 m², a bathroom 1.50 m and 3.5 m²…): these are only warnings, never a norm, and a `need` line of yours replaces them. Hover a line to light its rooms in the drawing.

In Python: `lapin.layout.checks(house)` gives the same list (`failing=True` only those not met; `walls={"shell": 0.38}` counts with your thicknesses).

#### Asking for a layout

A prompt cell can write the layout for you. Describe the house: *a P+1E house for 4, three bedrooms upstairs, living to the south*. The answer is a layout cell (axes, the rooms with their areas, requirements, a first cut of each storey) and a code cell that builds it; Lapin reads the layout before keeping it and, if a line does not read, asks the model once to correct it. First the model sums the brief up in `brief` lines at the top of the layout cell (`brief E: 3 bedroom, bath, hall, stair`: what each storey must hold), and the requirements start with the brief's checks; a layout that misses them is asked for once more, told what the brief asked and what the layout has ([the brief, checked](space-layout.md#the-brief-checked)). Below a layout, a prompt such as *fix the failing checks* rewrites that layout cell in place, keeping its requirements. Check the result: a small model's first cut is a start, which you then move by hand.

### A calculation note

**Note view**, at the top of the notebook, shows it as a reviewer reads it: the text cells rendered, each code cell folded to its first line (**Show code** opens it), the reference cells as a short list of their names, the calculation and result cells in full, the AI prompts hidden. **Note view** again brings the cells back.

**Make a document** turns a notebook saved in the project into a written document, opened in the document editor (Manage → Documents…): its text cells become the document's headings, paragraphs and lists, its calculation cells a paragraph per line with the values put in, its result cells [result blocks](documents.md#notebook-results-in-a-document) with the line saying which cell made each one and when. From there it prints and exports to PDF, DOCX and ODT as any document. The code and the prompts stay in the notebook.

Press **Make a document** again after changing the notebook and the same document is made again: what you added to it by hand (a table of contents, a paragraph, a picture) stays after the part it followed, and a part you rewrote in the document keeps your text (Lapin says which). A copy of the document (Duplicate) is yours alone and is not made again.

## AI cells

An **AI prompt** cell asks a model of **Ollama** on this computer for the Python of the cell below it: write what it should do (*six columns 4 m apart along X on the ground floor*), then **Generate** (**Shift+Enter**). The code is written into the cell below as it comes; it is **never run by itself**: read it, then run it. **Stop** stops the model.

- The model is given what it needs to write Lapin's calls right: the commands of your edition that fit the request (from the command catalogue), the project's storeys, types and selection, the cells above, and the names Python holds now. What it writes is checked against the catalogue, and a command or an argument that does not exist is sent back once to be corrected.
- A Python cell that failed has **Fix with AI**: the model is given the code and the error, and writes the corrected cell.
- The model is chosen in the notebook's header, among those Ollama has; the first time, the first coding model installed is taken. Which models count as coding models, best first, is the **Coding models** field of the assistant's settings (**View → Assistant**, the settings button); empty, it is Lapin's own list (`qwen3-coder:30b`, `qwen2.5-coder`, `deepseek-coder-v2`, `gemma4:12b`). Ollama's address is the assistant's too ([The assistant](assistant.md)).

- **Everything above the prompt is its context**, in order: your notes, each earlier request together with the cells it wrote (the best examples a model can get), and the code cells. Cells below the prompt are never sent. The nearest cells go whole; when the model's budget runs short, older ones shrink to their first line and then drop, and the model is told how many. The eye button on a cell's bar is **Not in context**: the cell is left out of what the prompts below see (`# %% nocontext` in the file).
- **A request may be answered with several cells** (a note, the code, another step). The prompt remembers the cells it wrote (`wrote="…"` on its marker), and **Generate** again replaces exactly those. Nothing is ever run by itself.
- **Cell ids.** Each cell has a short id (`k7f2`), shown on its bar and written on its marker (`# %% id="k7f2"`), made once and kept when the cell moves or changes. Click it to give the cell a name of your own (`loads`: letters, digits, `_` and `-`, not used by another cell). A notebook without ids gets them the first time it is saved; a plain script without `# %%` lines is still saved as it was.

Nothing leaves this computer: Ollama runs on it. Without Ollama the AI cells say so, and the rest of the notebook works as before.

## A cell as a graph

**To graph** on a Python cell makes a visual graph of it ([Visual graphs](graphs.md)) and opens it in the **Graphs** panel, saved in the project. Its numbers, texts and points become parameter nodes, `range(…)` a range, arithmetic a formula, and each `lapin.<module>.<command>(…)` that command's node, wired to what it uses. A graph runs in Lapin itself, so it works in the browser too.

A cell with lines that have no node (an `if`, a library of its own) says which: **Open the partial graph** opens what could be made, and **Convert with Ollama** asks the model for the whole graph, checked by Lapin before it is saved.

## Record what you do as a script

The **Recorder** tab of the terminal, beside **Terminal**, writes what you do in the window as Python, one line per step.

1. Click **Record**. A red dot on the tab shows it is recording.
2. Work as usual: draw walls, change a property, delete something. Each step shows at once as a line, for example `wall1 = lapin.architecture.add_wall(storey_id=storey1, x1=0, y1=0, x2=5, y2=0)`.
3. Click **Stop**, then **Insert as cell** (a new Python cell under the one you are on), **Copy** (to paste the script elsewhere) or **Save as script** (it goes into Mine and opens in the editor).

![The recorder after drawing two walls](shots/python-recorder.webp)

The script is written so it works on another project too:
- what a step made is kept in a variable (`wall1`), and later steps use it (`wall1.id`);
- the storey you drew on is found by its name, else by its elevation (`lapin.model.storey("Ground floor", 0)`), and a type by its name (`lapin.model.find("IfcWallType", "Brick 250")`);
- another element that was already in the project is named by its id (`lapin.model["…"]`), so that line works only in this project;
- with **Selection as lapin.selection()** ticked, a command on what you had selected is written `lapin.selection()`: the script then works on what is selected when you run it.

An **Undo** while recording takes the last step out of the script, and **Redo** puts it back, so the script holds what you did in the end. What a script does is never recorded, nor are questions that change nothing (a schedule read, a measurement).

![The recorded script run in a new project: the same two walls](shots/python-recorder-new.webp)

## The project's scripts

A script can be kept **in the project**, so it travels with the file: open or write it in the editor and click **Save in the project**. It shows under **Project's**, on the left. Saving, renaming and deleting a project's script are each one undo step, and the project's versions keep its scripts. In the `.lapin` file each one is also a plain text file, `scripts/<name>.py`, so it can be read without Lapin.

**A project's script never runs by itself**, not when the project opens nor when it is saved. The first time you run it, and again whenever its code has changed, Lapin asks:
- **Run once**: it runs this time, and the next run asks again;
- **Trust**: it runs, and this code is remembered as trusted on this computer (a change to it asks again);
- **Cancel**: nothing runs.

A script you save in the project yourself is trusted as you save it. Your own scripts (Mine) never ask.

## The short way to write

The notebook knows a shorter way to write the usual things, so a cell reads almost like what you want done:

```python
wall((0, 0), (5, 0), h=3)                        # a wall, 3 m high, on the current storey
slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=20*cm)  # a 20 cm slab
column((2, 3), h=2.8)
beam((0, 0), (5, 0))
w = walls()[0]                                   # the first wall
door(w, at=1.2)                                  # a door 1.2 m along it
window(w, at=3.5, sill=0.9, width=1.2, height=1.2)
room([(0, 0), (4, 0), (4, 3), (0, 3)], name="Kitchen")

for c in columns(storey="Ground floor"):
    print(c.name)
selected(walls)                                  # what is selected, only the walls
```

- **The storey** is the one you are drawing on, unless you say `storey="First floor"` (its name, or its elevation as a number). **The type** is the default one of its kind unless you say `type="Brick 250"`.
- **Units are numbers**: `30*cm` is 0.3, `5*m` is 5, `12*kN/m` is 12000. Everything is in metres, newtons and pascals. Available: `m cm mm km m2 m3 deg rad N kN kg t Pa kPa MPa GPa`.
- `walls() slabs() columns() beams() doors() windows() rooms()` list those elements (the whole model, or one storey with `storey=`); `elements("IfcWall", where=lambda e: e.height > 3)`, `storey("Ground floor")` and `storeys()` help to find more.
- The AI cells write in this form too. The long calls (`lapin.architecture.add_wall(...)`) still work, and are the way for what has no short name.
- Outside the notebook, put `from lapinbim.easy import *` at the top of the script.

## What is selected

`lapin.selection()` gives what is selected in the window, as elements:

```python
for e in lapin.selection():
    print(e.name, e.type)
```

An element's fields read by their names and change by assignment: `wall.height = 3` changes the wall (one undo step, or part of the Run). `with lapin.step("Name"):` makes several commands one undo step while each still answers at once, so a later one can use what an earlier one made.

## References picked in the model

A script can name what you pick with the mouse instead of ids typed by hand. On a code cell, **Pick** (or Ctrl+Shift+R in the cell) starts picking in the plan or the 3D view; the bar over the notebook says what you pick:

- **Elements**: click them (Shift adds), then **Done** or Enter;
- **Point**: click a point, with the snaps;
- **Part**: hover an element and its named part under the cursor lights up (a wall's axis or exterior face, a roof's ridge); click it. The dialog that follows lists the element's other parts too.

Esc cancels. Lapin then proposes a name from what you picked (`walls`, `beam_1`, `roof_ridge`, `p1`), which you may change, and writes the line at the cursor:

```python
north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")
ridge = lapin.ref.edge("3Bx…", "ridge")
roof_top = lapin.ref.face("0Kq…", "top")
p1 = lapin.ref.point(12.400, 3.050, 0.000, storey="Ground floor")
```

**+ Reference** under the cells, or **Pick** on it, puts the line into the notebook's **references cell** instead (`# %% [refs]`, made at the top the first time): Python like any other cell, which runs from a terminal too, shown with a chip for each reference. **Use selection** turns what is selected now into a reference.

- `north_walls` is a list of the elements, as `lapin.selection()` gives them. `ridge.points`, `ridge.start`, `ridge.length` give an edge; `roof_top.outline`, `.normal`, `.plane`, `.area` a face; a point is `(x, y, z)` in metres, z over its storey.
- A part is named by what it means: a wall's `axis`, `exterior`, `interior`, `top`, `bottom`, `start`, `end`; a floor's `top`, `bottom`, `outline`, `side[0]`…; a beam's `axis`, `top`, `left`…; a column's `axis`, `top`, `side[0]`…; a pitched roof's `ridge`, `eave`, `top`. So it is still the same part after the element is changed. Where no name fits, the pick takes a raw face (`face:3`), marked fragile: its number changes when the element is rebuilt.
- Hover a chip and what the reference holds lights up in the views. A reference whose element was deleted shows red, with **Re-pick**; run, its cell says which name and how many are gone (`north_walls: 1 of 2 walls no longer exists`).
- An AI prompt below the references cell sees what each name holds (class, count, the elements' main fields), so it can say *a lintel over each opening of `north_walls`*.

## A script as a tool

A script can be a **tool**: a button in **My tools** that runs it, for anyone, with Developer extras on or off. Say it in the script's first lines, its *header*:

```python
# lapin: name="Perimeter walls", version="1.0.0", tool="Perimeter walls", icon="square", run="perimeter"
# lapin: tooltip="Four walls round a rectangle, one undo step"

def perimeter():
    v = lapin.ui.ask("Perimeter walls", {
        "width": lapin.ui.number(8.0, unit="m", min=0.5),
        "depth": lapin.ui.number(6.0, unit="m", min=0.5),
        "storey": lapin.ui.storey(),
    })
    if v is None:          # Cancel
        return
    w, d = v["width"], v["depth"]
    corners = [(0, 0), (w, 0), (w, d), (0, d)]
    for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
        lapin.architecture.add_wall(storey_id=v["storey"].id, x1=x1, y1=y1, x2=x2, y2=y2)
```

- **tool**: the button's name; **run**: the function it calls (without it the whole script runs); **icon**: one of Lapin's icons (`wall`, `door`, `stair`…) or a common one (`square`, `ruler`, `layers`, `grid`, `star`…), else a letter (`icon="P"`, or the name's first); **tooltip**: what the button says when you hover it.
- Save the script in **Mine** (or in the project): its tool appears in **My tools**, in a group **Scripts**, without the script being run. Move it, make it small or take it out like any tool; **Commands…** (Ctrl+K) finds it too.

![My tools with a script's tool](shots/python-tools-tab.webp)

A click runs the script as one **Run**: everything it does is **one undo step**, named after the tool. `lapin.ui.ask` shows a dialog of Lapin's own, made from the fields the script names: a number with its unit, a text, a choice, a checkbox, an element (the one you select in the model meanwhile: **Use selection**), a storey, a type. **OK** gives the script the values; **Cancel** gives it nothing.

![The tool's question: the sizes and the storey](shots/python-tools-ask.webp)

![The tool's four walls; one Undo takes them away](shots/python-tools-walls.webp)

A script can also make tools as it runs: `@lapin.ui.tool("Name", icon="ruler")` above a function, run once from the panel, puts that tool in My tools.

Where tools come from:
- **Mine**: always;
- **the project's scripts**: only when you have trusted their code on this computer, so a project from someone else never puts a button in your ribbon; **Forget trust** in the panel takes them out;
- **Lapin Extensions**: a script you install shows its tool; the first click asks **Run once / Trust / Cancel**, and **Run script** in **Extensions → Installed** runs it too.

A script deleted, uninstalled or no longer trusted takes its tools out of My tools.

### Panels, menus and palettes

A script can lay out its own part of **My tools**, all from code, and Lapin draws it; run the script once from the Script panel and what it registers appears:

```python
with lapin.ui.panel("Walls"):                      # a group of My tools named Walls
    @lapin.ui.tool("Perimeter", icon="square", size="small")
    def perimeter(): ...

    with lapin.ui.menu("Openings", icon="door"):   # one button with a list of tools
        lapin.ui.tool("Door here", run=door)
        lapin.ui.tool("Window here", run=window)

    p = lapin.ui.palette("Wall tools", icon="wall")
    p.heading("New wall")
    p.field("length", lapin.ui.number(5.0, unit="m", min=0.5))
    p.field("height", lapin.ui.number(2.8, unit="m"))
    p.field("storey", lapin.ui.storey())

    @p.button("Make wall", icon="hammer")
    def make(v):                                   # v holds the palette's values
        lapin.architecture.add_wall(storey_id=v["storey"].id, x1=0, y1=0, x2=v["length"], y2=0, height=v["height"])
```

- **A panel** is a group of My tools with the script's name for it: its tools go there instead of **Scripts**, the first time they appear. In the header, `panel="Walls"` does the same for the header's tool.
- **size="small"** puts a tool small: a line with its icon, three stacked one above the other.
- **A menu** is one button that opens a list of its tools. Each of them is still a tool of its own: **Commands…** finds it and **Customize My tools…** can place it alone.
- **A palette** is a small floating panel that its button in My tools opens and closes: headings, texts, separators, fields (the same as in a question) and buttons (`with p.row():` puts buttons side by side). Move it by its title; it stays open while you work, and remembers where it was and what you typed. A button is one **Run**, one undo step named after the button; its function gets the palette's values when it takes a parameter. The buttons wait while a script runs.

![A script's own group in My tools: a menu and a palette](shots/python-tools-panel.webp)

![The menu's list of tools](shots/python-tools-menu.webp)

![The palette: its fields and its button](shots/python-tools-palette.webp)

As for any tool, you can move them, make them small or take them out; once taken out, a tool stays out.

### Show a picture or a page

A script can show what it made — a diagram, a chart, a small report — in a dialog of the same kind:

```python
lapin.ui.show("Beam 6 m, 10 kN/m", svg=svg, text="Shear force and bending moment.")
```

`svg=` takes an SVG's text, `image=` a PNG's bytes (`open("chart.png", "rb").read()`), `html=` a page. The dialog has one button, **Close**, and the script waits until you close it, as it waits for an answer. In a question, `lapin.ui.image(svg)` puts a picture among the fields (`lapin.ui.image(png_bytes, "image/png")` for a PNG); it gives the script no value.

![A script's beam diagrams in its dialog](shots/python-show.webp)

What a script shows cannot act in Lapin: a picture is shown as an image (an SVG's scripts never run and nothing it links to is loaded), a page in a closed frame with no scripts. Text in any language is drawn as written. To place a picture in a view or save it, the script saves it as a file of its own.

## Messages

At the bottom of the Script panel, a Messages strip keeps one row per run: started, done with how long it took, stopped, or failed with the error's last line and, when Python's traceback gives them, the script's name and line (`Walls:12`). Click a failed row to open that script in the editor at that line, when it is the one open, one of Mine or one of the project's. It also records the runs started from My tools and from palette buttons, even while the panel is closed, so a tool that failed is reported when you open it. Open it with its arrow, filter by Errors, Warnings or All, copy the rows as plain text, or clear them. The terminal is unchanged: it still shows everything a script prints.

## Shapes made by a script

A script, or a program on your computer such as a Python script in VS Code, can make elements whose shape it computes: a truss over a room, a facade panel, a form another tool designs. They are ordinary elements: they show in plans, sections and 3D, are measured in schedules, exported to IFC, and you move, rotate, copy, hide or delete them as any other. Properties says **Made by a script:** and which one. Their shape belongs to the script: what would reshape one here is refused (*This shape is made by a script; change it in the script, or move, rotate or cut it here.*).

A script can say what its shape is made of and what it is in IFC. Each part may name its material (a pier's concrete, its bearing's elastomer); a part that names none is of the element's material. Plans, sections and elevations then hatch, fill and join its cut by those materials, as they do a wall's, and the IFC export writes them. A material's **Draws as** (Manage → Materials) sets what it draws as whatever language its name is in, so an Italian *Conglomerato bituminoso* is asphalt, not a membrane; a script can set it too when it makes the material. The script can also give the element its IFC predefined type and object type (a beam that is a pier cap), and the IFC 4.3 bridge part it stands in (a pier, the deck, the superstructure); those, and nothing of its shape, can also be changed later. Properties shows the element's material and its parts', read only, and the script's own values.

A script can follow what it is built from. Run from outside Lapin, it updates its elements itself when you change the room or wall it watches. A project's script that watches elements is run again by Lapin after your change, only if you trust it on this computer, as an undo step of its own named *“<script> regenerated”*: Ctrl+Z takes back the regeneration alone. A script that is not trusted is not run; the Script panel says so.

## Using topologicpy

[topologicpy](https://github.com/wassimj/topologicpy) works with space as cells that share faces: which rooms touch, graphs of a building, energy and spatial analysis. Lapin works with it, but it is **yours to install**: Lapin does not ship it.

1. Install it in a Python of its own. It runs on PythonOCC, which comes from conda-forge, so a conda environment is the easy way:

   ```sh
   conda create -n topology -c conda-forge python=3.11 pythonocc-core
   conda run -n topology python -m pip install topologicpy
   ```

2. In **Preferences → Advanced**, choose that environment (*conda: topology*).
3. In the Script panel, `lapin` has three helpers:
   - `lapin.from_topologic(shape, "IfcBuildingElementProxy", name="…")` puts a shape topologicpy made into the model as an element: a Cell as one element, a CellComplex as one element with a part per cell, a list or a Cluster as one element each. Its dictionary goes with it as the script's values (Properties shows them). Give it a `global_id` made with `lapin.global_id("my-shape", "my-script")` and running the script again updates the same element, its shape and its values, instead of adding another.
   - `lapin.to_topologic(elements)` gives topologicpy Cells of Lapin's elements (walls, slabs, rooms…), each with its GlobalId, class and name in its dictionary; `kind="cellcomplex"` joins them in one CellComplex where touching faces are shared.
   - `lapin.topologic_adjacency(cellcomplex)` says which cells share a face.

```python
from topologicpy.Cell import Cell
from topologicpy.Vertex import Vertex

prism = Cell.Prism(origin=Vertex.ByCoordinates(5, 5, 1.5), width=2, length=3, height=3)
lapin.from_topologic(prism, name="Prism", global_id=lapin.global_id("prism", "my-script"))

rooms = lapin.model.of("IfcSpace")
cc = lapin.to_topologic([*rooms, *lapin.model.walls], kind="cellcomplex")
lapin.topologic_adjacency(cc)
```

Rooms end at the walls' faces, so two rooms with a wall between them do not touch: put the walls in the CellComplex too.

### Which rooms are next to which

To know which rooms are neighbours you do not need topologicpy: `lapin.room_adjacency()` says, for every room, the rooms beside it and the walls between them, and the rooms above and below it and the floor between them.

```python
names = {e.id: e.name for e in lapin.model}
for room, near in lapin.room_adjacency().items():
    for n in near:
        print(names[room], "→", names[n["room"]], [names[x] for x in n["through"]], n["direction"])
```

Each neighbour comes with `through` (the walls, slabs or roofs between the two; empty when the rooms touch, across a room divider), `area` (how many m² of them face each other) and `direction` (`horizontal`, `up` or `down`). Give it rooms or a storey to look at only those (`lapin.room_adjacency(lapin.model.storey())`). A wall or floor thicker than 1 m is not looked through (`max_gap=1.5` to change it).

The example `topologic_bridge.py` (in `python/examples` of Lapin's repository) prints each room's neighbours and the walls between them, makes the same rooms and walls a topologicpy CellComplex, and puts an L-shaped shape made by topologicpy beside them.

The example `bridge_rebar.py` (in `python/examples` of Lapin's repository) builds a small road bridge from nothing: two spans of 14 m, a deck 10 m wide with an edge beam on each side, two abutments and a pier with its cap, each a body the script computes and hosts bars in. It then fills it with free bars, about 4,700 sets (about 14,000 bars counting the copies of each set of three): bottom and top bars of the deck, shear links, stirrups, hoops, U bars with 135° hooks and the mats of the footings, all with the steel, diameters and bend radius of the project's rules. The bars go in a few batches (one undo step each, with progress), and the script prints the time of each, the developed length and the mass. `--dry-run` counts the bars without an engine, `--no-bars` makes the concrete alone and `--density 0.05` makes a thinner model (about 1,200 bars). The whole bridge opens in a window: the copies of a set travel as one shape and a placement each, and its plan draws in seconds. The bars continue into the neighbouring member as a detailer draws them: the column's bars stand on the footing's mat in an L bar and end in the cap in a 135° hook, the abutment wall's bars are L bars on their footing's mat and end in a hook at the top, and the bottom bars of the deck's end lengths turn down into the abutment wall, 40 diameters deep. Such a bar belongs to the member it reinforces and is anchored into the others (`anchorHosts`, see [Anchored into](rebar.md#free-bars-in-the-model)): each of its points is checked against the member it lies in, with that member's cover, so the run's closing check ("none flagged") is a real one for these bars too, and it lists the length each has in the members it is anchored into. Every bar follows its member: move a column and its bars go with it, while the footing's stay. `--group 40` makes sets of up to 40 copies, whole layers, instead of sets of three (about 430 sets for the same bars), so that a plan or a section can show a set by a few of its bars (see [Shown bars](rebar.md#shown-bars-and-the-strings-ends)).

When a script imports a package its Python does not have, the panel says so: *topologicpy is not installed in the Python Lapin uses (…). Install it there, or choose another Python in Preferences → Advanced.*, with how to install it when Lapin knows, and **Choose another Python…** opens that page. The same goes for any package (numpy, ifcopenshell…).

## Safety

A script can do anything you can do on this computer: it runs in your own Python, with your rights. Run scripts you wrote or trust; a project's script and an installed one ask first.

A guest of a shared session cannot run scripts on your computer, nor put one in your project, nor delete, rename or move one of the project's scripts; a script connects only to the Lapin on its own computer, and its questions are asked in your window only.

Only you, at the Lapin window, can give consent: trust a project's script, answer a script's question, install or turn on an extension, let a website connect, or start sharing. A script, an AI agent or any other program on this computer is refused those, even when it drives Lapin (*Only the person at the Lapin window can trust scripts, install extensions or let others in.*); it may still forget trust, turn an extension off or stop sharing.

## For developers

What `lapin` offers (the commands, queries, batches, the model, events) is described in the developer guide, *Lapin from Python* (`docs/python.md` in Lapin's repository); the package is on PyPI as `lapinbim`.

A program on your computer finds Lapin on port **14912**; a second Lapin open at the same time takes 14913, and so on. With several open, the program asks which one (`lapin.connect(project="House")`); to force one, set `LAPIN_PORT`.

### Jupyter notebooks

A notebook outside Lapin can drive the Lapin that is open, with no Script panel: `pip install lapinbim` in the notebook's Python (3.11 or newer), then

```python
import lapinbim as lapin
lapin.info().product.name
with lapin.batch("From the notebook"):
    lapin.execute("architecture.addWall", {"x1": 0, "y1": 0, "x2": 3, "y2": 0})
```

The walls show at once in the window and the batch is one undo step. It works in a Jupyter kernel as in any program (tested with ipykernel). It works with the desktop app only, not Lapin in the browser, and the notebook's Python has your rights, as the safety note above says.

A long batch (thousands of bars, say) shows in the window as it runs: an overlay, "A script is editing the model", with its steps done of all, gone when it ends. In the script, `lapin.batch("Bars", progress=True)` prints the same count, and `idle=60` stops waiting only if Lapin says nothing for a minute (a batch that runs sends a sign of life every few seconds).
