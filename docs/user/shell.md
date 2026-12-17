---
title: Shell
order: 46.5
summary: Model a building's body once, by storeys, from a parametric part, cut it into cells with knives that keep their references (an axis, an offset, a notebook value), and build it into walls, floors and rooms with the same IDs every time.
---

The **shell** (*Anvelopă*) is the building's body before its rooms: one footprint per storey, cut from a parametric part at each storey's plan cut height. It is kept in the project only, never written to IFC; the walls, floors and rooms it builds are ordinary elements and are exported as usual.

What works now: the body, its storeys, setbacks, steps and cantilevers, knives that cut each storey into cells, rooms made of cells, the boundaries' roles, needs and checks, Adjust on the knives, styles, the body in 3D, the body's own sketch in the Parts editor, the notebook's layout cells drawn from a shell, and building it all.

## Start a shell

**Architecture → Room → Building shell** (<kbd>AV</kbd>). The first time, Lapin makes a shell over the project's grid (from its first to its last axis each way; 12 × 9 m when there is no grid) and opens it in **edit mode**.

The body is a parametric part with a *Width* and a *Depth*, from the ground floor to the top of the highest storey. Its height is given by the project: add a storey, or make one higher or lower, and the shell follows. Nothing is copied.

## Edit mode

Edit mode works like Blender's: you edit the abstract model, and the model changes only when you leave.

- The plan fades, and the shell's footprint on the chosen storey is drawn over it, with the storey below as a dashed ghost.
- A tab of its own, **Shell**, appears in the ribbon for as long as edit mode is open. It holds the steps, *Reset to below*, *Built model*, *Build*, *Apply* and *Cancel*.
- **What the shell built is hidden** in plan, sections and 3D while you edit, so only the schema (body, cells, knives, rooms) shows, over the rest of the model faded as before. Nothing is deleted or saved, and it comes back when you leave edit mode. **Built model → Fade built** shows it faded behind the schema instead; **Hide built** hides it again. The choice is kept for the session.
- The panel on the right shows the steps (Body, Knives, Rooms, Roles, Adjust, Style, Build, Roof), the storey tabs, the footprint's area and the part's parameters.
- *Reset to below* in the ribbon is live only on a storey with edits of its own, and follows each edit at once.

**Move a side:** drag a side of the footprint. It snaps to the grid's axes, else to 10 cm. You can also click the side and type how far to move it (positive is outward). The move applies to that storey only; hold <kbd>Shift</kbd> while dragging, or press *And above*, to apply it to every storey above too.

**Move part of a side:** <kbd>Alt</kbd>-click a side where it should split; the point snaps to an axis, else to 10 cm, and is marked across the side. Split it once more and drag the part between the two points: only that part moves, and the footprint gets a step. A part at a corner needs one split only. Click a part to pick it, and type how far to move it as for a whole side; *Whole side* goes back to the whole side.

![The south side split twice and its middle part pushed in 1.50 m: a step in the ground floor](shots/shell-step.webp)

**As below:** a storey with no changes of its own takes those of the storey below (a link icon on its tab). Once you change a storey, the one above keeps what it had. *Reset to below* gives a storey back its link.

**Terraces and cantilevers:** where a storey is set back, the roof left over below is shown in green as a terrace; where it goes beyond the storey below, in red as a cantilever, for the structure.

**Parameters:** type a new *Width* or *Depth*. Your changes follow, because each one remembers which way its side faces.

**Edit body…** opens the body in Studio's **Parts editor**: its sketch with its constraints, its steps and its parameters, as for any part. A body kept inside the shell (as a new shell's is) first becomes a part of the project, named after the shell (*Shell 1 body*), in one undo step with what you had changed; from then on the shell reads that part. Edit the sketch, add a step (a push/pull, a boolean), change a default, then *Finish part*: the shell's edit mode comes back, read again from the part. The part is listed with the project's parts, so it can be exported or used again.

![The shell's body in the Parts editor: its sketch fully constrained, its parameters](shots/shell-body-part.webp)

## The body in 3D

Open the 3D view while edit mode is on: the body is drawn by storeys, translucent, outlined at each storey's level where it is cut, the knives as vertical planes, and the storey you are editing brighter. What the shell has built is hidden, as in plan (or faded, with *Built model → Fade built*).

In the *Body* step you also see the **body itself before it is cut**: the part as it is built, in grey-blue, translucent with its edges, and inside it each storey's slice in red at its plan cut, where the footprint is read. A sloped top (a gable or a hipped body) is drawn whole, above the cuts. It follows every change: a value in the panel, the part's sketch edited in the Parts editor, a storey's height that moves the top, or a script's edits while it is shown.

![The Body step in 3D: a gable body whole, the storeys' slices inside it at their plan cuts](shots/shell-source-3d.webp)

In the *Body* step, drag a façade face: it moves along its normal on that storey's band only, snapped as in plan (axes, else 10 cm), and the storey above keeps what it had. Hold <kbd>Shift</kbd> when you let go to move it on this storey and every one above. A click on a face picks its storey and side in the panel.

<kbd>Alt</kbd>-click a face to split it where you clicked, as in plan (on an axis nearby, else on the 10 cm module): a thin vertical line shows the split. Drag one part and only that part moves, making a step in the façade; the splits are the plan's, so you can split in one view and drag in the other.

![The ground floor's north face split twice in 3D and its middle part pulled out alone](shots/shell-hand-3d.webp)

![The upper storey's south face pulled out 1.50 m in 3D: the storey highlighted, its cantilever said in the panel](shots/shell-3d.webp)

## Knives

A **knife** is a vertical cut through the body, drawn in plan as a line. The knives cut each storey's footprint into **cells**, and each cell becomes a room with walls on the knives. Choose **Knives** in the panel's steps or in the *Shell* tab.

- **The grid's axes cut every storey by themselves.** They are the structure, drawn once. A storey over a grid of two bays by two starts as four cells. Untick *The grid's axes cut every storey* to work without them.
- **Draw a knife:** drag a line across the footprint. Near an axis, the knife is placed on the axis and keeps it; elsewhere it is free, on the 10 cm module. An end that stops on another knife makes a **T**: the knife runs only as far as that knife, like a partition that stops at the corridor. Otherwise it runs across the whole footprint.
- **On which storeys:** a new knife cuts the storey you are editing. Tick *New knives on every storey*, or press *Every storey* on a selected knife, to cut every storey.
- **Its reference:** every knife remembers what it is measured from, never a loose coordinate:

| Reference | Shown as | When the reference moves |
|---|---|---|
| An axis | B | the knife stays on the axis |
| An axis and an offset | B + 1.20 | it follows the axis and keeps the distance |
| A notebook value | B + hall_w | Run all in the notebook moves it |
| Free | 5.40 | it stays where it is; Adjust may move it |

![A knife at an offset from axis 2: the dimension to its axis is shown under the plan](shots/shell-knife-offset.webp)

- **Select and move:** click a knife to select it. Its dimension to its axis is shown under the plan, and the panel shows its reference, offset, storeys and ends. Drag the selected knife to move it: a knife on an axis keeps the axis and changes its offset; a free one moves on the 10 cm module. Hold <kbd>Alt</kbd> while dragging to detach it from its axis; drop it on an axis to bind it there. A stroke that starts on a knife that is not selected draws a new knife from it.
- **Type it:** in the panel, choose the axis (or *Free*), type the offset or the position, or name a **notebook value** (`hall_w`). Until the notebook runs, type the value's number beside it.
- **Cells:** each cell is labelled with its ID and area. The ID names what bounds its south-west corner, for example `2.A` (east of axis 2, north of axis A) or `k1.k2`. It stays the same while knives move without crossing each other.

![Knives cut the ground floor into seven cells: the axes, a knife at an offset from axis 2 and a T stopping at it](shots/shell-knives.webp)

**Adjust** proposes better places for the knives, toward the rooms' target areas, widths and proportions, as the [space layout's Adjust](space-layout.md) does. Only free knives and knives at an offset move. A knife on an axis, a knife at a notebook value and the footprint's sides stay where they are. The knives that would move are listed with where they go, and drawn dashed in green. *Accept* keeps them in the draft, and *Discard* drops them.

## Leaning façades and diagonal knives

A footprint with a leaning side (a façade at an angle) is cut into **polygon cells**: each cell takes the shape the façade and the knives give it. A stroke drawn more than 15° off both axes draws a **diagonal knife** through its two ends, on the 10 cm module; an end on another knife stops it there, as a T. A storey with a diagonal knife is cut into polygons too.

![A leaning east façade, a knife across x and a diagonal knife stopping at it: three cut cells](shots/shell-cut.webp)

**Move a diagonal knife:** select it, then drag one of its ends (the round grips) or its body. The ends stay on the 10 cm module; an end dropped on another knife goes onto its line and stops there, a T. Dragging the body moves both ends together.

![A diagonal knife's end dropped on the axis at x 6, then its body moved half a metre](shots/shell-diagonal.webp)

Cut cells take rooms, needs and styles as the others do. They are built by the shell itself, and get what the grid's storeys get:

- a wall on each side of the footprint (the leaning one too) where a room is inside, a wall where two rooms meet (on an axis a structural one, else a partition), a shell wall between a room and an outdoor space, a railing round a double height;
- the floor out to the outer face of the shell walls' core, with a void over each double height and over the stair coming up from below;
- the rooms' doors and windows by function, or as the rules or a style ask (`toward` a room, or on a `facade`: a leaning side faces the way nearest to it);
- the stair through to the storey above, fitted in its cell;
- outdoor spaces with their floors and edges (a parapet or a railing on their open sides), and the terraces a setback leaves when the rules build them;
- **Adjust**: the free knives and those at an offset from an axis move on the 10 cm module toward the rooms' targets (never further than Adjust's limit); a diagonal knife stays through its two points.

![Built: the leaning wall, the diagonal partition and a room per cell](shots/shell-cut-built.webp)

## Rooms

Choose **Rooms** to give the cells to the rooms you want. The panel holds the **programme** as a palette: each room with its colour, its area on this storey and its target.

- **Add a room:** choose *Room* and its function (Living, Bedroom, Bath…), *Stair* or *Outdoor space*, type a target area if you have one, and press *Add*. The new room becomes the brush.
- **Give it cells:** click a cell, or drag across several. Cells of one room make one room, with no wall between them, so two cells make an L. A click on a cell the room already has frees it. The *Eraser* frees every cell you paint.
- **Unassigned cells** are hatched in red and listed under the palette, with their area. The checks say it too (*27.0 m² unassigned on Ground floor*). When you build, each one is still a room of its own, so the footprint stays whole.
- **Outdoor space:** a cell given to an outdoor space (a terrace, a loggia) is left out of the heated outline. The shell walls go round it.
- **Needs:** type requirements, one per line, as in the [space layout](space-layout.md#requirements): `kitchen ~ living`, `bed1 facade S`, `bath over bath`. The checks under them show ✓ or ✗ after each change, with the targets and Lapin's indicative minimums.

![The Rooms step: the programme as a palette, the living room on two cells, the unassigned cells hatched, the needs checked](shots/shell-rooms.webp)

Once a room is given cells, the build places its doors and windows by function, through the room configurator, as the space layout does. A stair in the programme is built as a stair.

## Roles

The **Roles** step is the [space layout's segment brush](space-layout.md) on the shell. The boundaries are drawn in the plan's line styles of their roles: a thick line for the shell, grey for structural, thin for a partition, dashed for open (no wall), blue and double for glazed, ticked for a railing. By default the shell's outline is a shell wall, a line on an axis structural and the others partitions.

- Pick a role: *Shell wall*, *Structural*, *Partition*, *Open (no wall)*, *Glazed* or *Railing*, then click a boundary: that piece takes it.
- Hold <kbd>Shift</kbd> to give it to the whole boundary between the two rooms (or cells) on either side.
- *From code* takes a piece's own role away. A piece with a role of its own has a dot in its middle.

The roles are kept in the shell and built: a glazed boundary becomes a curtain wall, a railing a railing, an open one a room separation line.

On a storey cut by a leaning side or a diagonal knife the brush works the same way, along the leaning lines too: click a piece of the leaning façade or of a diagonal knife and that stretch takes the role (a glazed stretch of a leaning façade is built as a curtain wall between two leaning walls).

![On a storey cut by a diagonal knife, a piece of the knife glazed](shots/shell-roles-cut.webp)

![The Roles step: a piece glazed, and with Shift the whole boundary between two rooms open](shots/shell-roles.webp)

## Attics, roofs and double heights

**Attic.** When the body's top slopes over a storey (a body modelled with a gable, a hip or a shed), each cell's **clear height** is read from the body: the lowest and the highest are shown on the cell, and the Rooms step counts the storey's area in bands: at 2.20 m or more, between 1.80 and 2.20 m, and under 1.80 m. These are Lapin's indicative values, not a norm: type your own limits beside them (the arrow puts Lapin's back). The checks say the three areas too. The areas are exact: each cell is cut by the body's faces and by the lines where each face is at the two limits.

**What a room's area counts.** A room built under a sloped top leaves the band under the lower limit out of its **net area** (Lapin's indicative rule: the low band counts 0, the band between the limits in full). Its stamp, its schedule, the usable area and its IFC quantities (`NetFloorArea`, with the three bands and the area left out in Lapin's own `Lapin_SpaceClearHeightQuantities`) read that same number.

In the Rooms step each room of the programme on an attic storey shows its own three bands and what its net area counts, and the storey says what its rooms count in all. Under the limits, the **share each band counts** is yours to set (0 to 1: under the lower limit, between the limits); the panel says whether it is Lapin's indicative rule or yours, and the arrow puts Lapin's back. Check your local rule. In Python: `.attic_counts(low=0, reduced=0.5)`.

A room you draw by hand on an attic storey, under the body, is measured under the same sloped top: its net area, stamp and quantities count by the same bands and rule.

![An attic under a gable body: the areas by clear height, and the west cell opened as a double height](shots/shell-attic.webp)

**Roof.** The **Roof** step shows the roof the body's sloped faces propose: a shed when they face one way, a gable for two, hipped for more, with their mean pitch. *Use the body's roof* writes it into the shell's rules, and Build makes it on the top storey through the roof tool. A style or the rules may ask for another.

![The roof the body proposes](shots/shell-roof.webp)

**Double height.** In the Rooms step of an upper storey, the *Double height (void)* brush opens cells to the room below: the storey's floor gets a void over them, with a railing toward the rooms beside it. Paint the same cells again to close them.

## Styles

A **style** is a set of build rules with a name, kept in the project: wall types by role, the slab, doors and windows by function, the stair, outdoor spaces, the roof. Choose **Style** in the steps, pick one for the shell, or press *Edit styles…* to make and change them.

![The Layout styles dialog: a style's name and its rules](shots/shell-styles.webp)

The rules are written as in a notebook's build (see [Python scripts](python.md)), for example:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

The shell's own rules win over its style, key by key. Change a style and every shell that uses it is out of date: applying it builds again. A room can carry a style of its own on its programme line (`living = room Living 25 style=glazed-south`): it takes that style's doors and windows.

### The Modern style

Lapin ships one style of its own, **Modern**, listed under the project's styles (marked *built-in*). Pick it for the shell and the same rooms build as a contemporary house:

- a **flat roof behind a parapet**: the top storey's outer walls rise 0.60 m past the roof;
- walls of 380 mm thermal blocks in a **light render**;
- the living room glazed **floor to ceiling** with sliding panoramic windows on its south side (else the first of west, east, north it has), the kitchen a wide window over the worktop, the bedrooms and offices **tall narrow windows** with a fixed pane below as their guard, the baths a strip window high up;
- a double height's outer walls in **glass**, a wall over the glass carrying the parapet;
- the terraces the upper storey leaves are built, with **glass railings**, and so are the railings round a double height;
- an entrance door 1.20 × 2.40 with an oak leaf under a flat **canopy**; dark anthracite frames.

![A house built from the shell in the Modern style: a flat roof behind a parapet, the living room glazed toward the garden, a glazed double height, glass railings on the terrace](shots/shell-modern.webp)

Its rules are shown in *Edit styles…*: to change them, save it there (it becomes the project's own copy, of the same name, which wins over the built-in one) or save it under another name. In a notebook, `casa.style("Modern")`, or a variant: `lapin.styles.save("Modern, mine", lapin.styles("Modern", roof={"parapet": 0.9}))`. The sizes and shares are indicative.

## In a notebook

A notebook's **layout cell** can be drawn from the shell. Its first line names it, and the cell holds only what it adds: rooms, which cells they take, needs and roles. The knives stay the shell's.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` names a storey (its name, or `L1`, `L2`… from the shell's lowest storey), a room and its cells. The cell is drawn read-only; *Edit shell* beside it opens the shell's edit mode. A knife at a notebook value (`hall_w`) takes the notebook's number on Run all. Building the cell writes its rooms and needs into the shell and builds the shell, with the same IDs: the shell is the link between the project and the notebook.

![A notebook's layout cell drawn from the shell, its rooms given by assign lines](shots/shell-notebook.webp)

In code, `style("Brick house", roof={"pitch": 30})` gives a project style with a local change, and `lapin.styles.save(name, rules)` writes one.

**Watch the script build it.** In a Python notebook, `body.show("knives")` (or `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) opens the shell in the window as edit mode shows it, on that step and storey, and keeps following it: each edit the next cells make (a side pushed, a knife, rooms given cells) is drawn by itself in plan, in 3D and in the panel, while the script goes on. In 3D the **Body** step shows each storey's slice of the body at its plan cut, where its footprint is read, and every step shows the knives on each floor, so you see the cells. The panel says *Following the script*. <kbd>Esc</kbd> or **Done** leaves it and applies nothing. If you change the shell yourself while it follows, your changes are kept and it stops following until you apply or cancel them.

![The shell followed while a script cuts it: the knife the script made drawn by itself](shots/shell-show.webp)

![The Body step in 3D: each storey's slice of the body at its plan cut, the knives on each floor](shots/shell-show-3d.webp)

## Apply, build, cancel

- **Apply**, **Done**, <kbd>Tab</kbd> or <kbd>Esc</kbd> leave edit mode and apply what you changed in **one undo step**. The shell builds walls on its footprints and its knives (on an axis a structural wall, elsewhere a partition), a floor on each storey and a room per cell, through the same build as the [space layout](space-layout.md). Built again, every element keeps its ID. When nothing changed since the last build, nothing is rebuilt.
- **Build** applies and builds now, and stays in edit mode.
- **Cancel** leaves without applying anything.

![Built: walls on the footprint and the knives, a room per cell](shots/shell-built.webp)

**One group.** Everything the shell builds (walls, floors, rooms, doors, windows, stairs, roofs, a terrace's floor and railings) is one group, named after the shell, and stays the same group at every build. A click on any of it selects the group; **double-click** it (or select it and press <kbd>Tab</kbd>, or use the tool again) to come back to edit mode. To pick its elements one by one, right-click → **Edit group** (or the group's properties); each element knows what it was built for: a wall its knife or side, a room its cells.

The group belongs to the shell: its elements cannot be put in another group, taken out of it one by one or made a component, nothing else goes into it, and it is not moved as one (the shell places it: move the body in edit mode). A copy of one of its elements is a plain element of yours.

**Explode.** Right-click → **Explode** (or *Explode* in the group's properties) makes its elements plain Lapin elements with no tie to the shell, in one undo step, after asking. The shell stays in the project, unbuilt: building it again makes new elements in a new group, so move or delete the exploded ones first (they would stand where the new ones go). Deleting the shell leaves its elements plain the same way. The IFC export always writes the shell's elements as plain elements: no group and nothing of the shell.

![The shell's group selected: Edit shell, Edit group and Explode in its properties](shots/shell-group.webp)

**Changed by hand:** if you edit an element the shell built (rename a wall, change its type), the next build asks first, as a notebook's cells do:

- *Replace* builds it again from the shell, with the same ID; your edit is lost.
- *Keep mine* keeps it as it is, and every later build leaves it alone.
- *Esc* stops: nothing is applied.

![A wall changed by hand: the shell asks before building it again](shots/shell-conflict.webp)

**Moved by hand:** a wall the shell built on a knife and only moved (nothing else changed) goes back into the shell instead of asking:

- a wall on a free knife moves the knife (on the 10 cm module, unless you keep it exact: below);
- a wall on a knife at an offset from an axis changes the offset (`B + 1.20` becomes `B + 1.70`);
- a wall on a diagonal knife moves the knife's two points;
- a wall on the footprint's side pushes the side, on that storey only: the whole side when you moved the whole wall, else only the stretch the moved wall ran along (a step);
- a wall on an axis asks: *Move the axis* (the grid axis moves, and everything on it with it) or *Keep the wall* where you put it.

The question comes in one box when you apply or build: one line per axis with a wall moved on it, *Replace* / *Keep mine* for anything else changed by hand, and, listed above them, the walls that will follow their knives or push their sides by themselves, so you see what changes before it does.

![Build after moving walls by hand: the wall on axis B asks, the knife that follows by itself is listed](shots/shell-hand-axis.webp)

**Exact or on the module.** When a free knife's wall was moved by a distance that is not a whole number of 10 cm, you are asked whether to *Round to 10 cm* (the default) or keep the knife *Exactly where the walls are*, to the millimetre. A knife kept exact is marked so (*Exact (not on the 10 cm module)* in the Knives step, where you can untick it to put it back on the module), and later moves keep it exact without asking.

![Edit mode opened after a wall was moved 0.37 m: keep the knife exact or round it](shots/shell-hand-exact.webp)

**Edit mode** opened after walls were moved takes the moves into the abstract model at once, so the knives and sides you see are where the walls are. A notebook's layout cell drawn from the shell takes the moves back the same way when you build it, instead of asking.

Walls only stretched along their own line beside it are built again with it. A wall on a knife at a notebook's value, a wall on a leaning side, or a wall changed in any other way still asks *Replace* / *Keep mine*.

## What is not there yet

- Adjust on a layout cell drawn from a shell is refused: adjust the shell's knives in its edit mode or with `.adjust()`.
- In 3D a face moves on its own storey's band (or with <kbd>Shift</kbd>, this storey and those above); several storeys' faces are not dragged at once.

In Python, `lapin.shell.get("Shell 1")` reads the footprints, knives and cells per storey; `.knife("x", axis="B", offset=1.2)` adds a knife, `.inputs(hall_w=1.5)` gives the notebook's values, and `.room("living", "Living", 28)` and `.assign("Ground floor", ["1.A", "1.B"], "living")` give cells to a room, `.needs("kitchen ~ living")` sets the requirements, `.build(on_conflict="keep")` answers the question, and `lapin.layout_from_shell("Shell 1")` returns the space layout's text the shell builds from; see [Python scripts](python.md).
