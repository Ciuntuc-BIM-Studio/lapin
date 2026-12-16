---
title: Shell
order: 46.5
summary: Model a building's body once, by storeys, from a parametric part, cut it into cells with knives that keep their references (an axis, an offset, a notebook value), and build it into walls, floors and rooms with the same IDs every time.
---

The **shell** (*Anvelopă*) is the building's body before its rooms: one footprint per storey, cut from a parametric part at each storey's plan cut height. It is kept in the project only, never written to IFC; the walls, floors and rooms it builds are ordinary elements and are exported as usual.

What works now: the body, its storeys, setbacks and cantilevers, knives that cut each storey into cells, rooms made of cells, needs and checks, Adjust on the knives, and building it all. The steps still to come are shown greyed out.

## Start a shell

**Architecture → Room → Building shell** (<kbd>AV</kbd>). The first time, Lapin makes a shell over the project's grid (from its first to its last axis each way; 12 × 9 m when there is no grid) and opens it in **edit mode**.

The body is a parametric part with a *Width* and a *Depth*, from the ground floor to the top of the highest storey. Its height is given by the project: add a storey, or make one higher or lower, and the shell follows. Nothing is copied.

## Edit mode

Edit mode works like Blender's: you edit the abstract model, and the model changes only when you leave.

- The plan fades, and the shell's footprint on the chosen storey is drawn over it, with the storey below as a dashed ghost.
- A tab of its own, **Shell**, appears in the ribbon for as long as edit mode is open. It holds the steps, *Reset to below*, *Build*, *Apply* and *Cancel*.
- The panel on the right shows the steps (Body, Knives, Rooms, Adjust, Style, Build, Roof), the storey tabs, the footprint's area and the part's parameters.

**Move a side:** drag a side of the footprint. It snaps to the grid's axes, else to 10 cm. You can also click the side and type how far to move it (positive is outward). The move applies to that storey only; hold <kbd>Shift</kbd> while dragging, or press *And above*, to apply it to every storey above too.

**As below:** a storey with no changes of its own takes those of the storey below (a link icon on its tab). Once you change a storey, the one above keeps what it had. *Reset to below* gives a storey back its link.

**Terraces and cantilevers:** where a storey is set back, the roof left over below is shown in green as a terrace; where it goes beyond the storey below, in red as a cantilever, for the structure.

**Parameters:** type a new *Width* or *Depth*. Your changes follow, because each one remembers which way its side faces.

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

## Rooms

Choose **Rooms** to give the cells to the rooms you want. The panel holds the **programme** as a palette: each room with its colour, its area on this storey and its target.

- **Add a room:** choose *Room* and its function (Living, Bedroom, Bath…), *Stair* or *Outdoor space*, type a target area if you have one, and press *Add*. The new room becomes the brush.
- **Give it cells:** click a cell, or drag across several. Cells of one room make one room, with no wall between them, so two cells make an L. A click on a cell the room already has frees it. The *Eraser* frees every cell you paint.
- **Unassigned cells** are hatched in red and listed under the palette, with their area. The checks say it too (*27.0 m² unassigned on Ground floor*). When you build, each one is still a room of its own, so the footprint stays whole.
- **Outdoor space:** a cell given to an outdoor space (a terrace, a loggia) is left out of the heated outline. The shell walls go round it.
- **Needs:** type requirements, one per line, as in the [space layout](space-layout.md#requirements): `kitchen ~ living`, `bed1 facade S`, `bath over bath`. The checks under them show ✓ or ✗ after each change, with the targets and Lapin's indicative minimums.

![The Rooms step: the programme as a palette, the living room on two cells, the unassigned cells hatched, the needs checked](shots/shell-rooms.webp)

Once a room is given cells, the build places its doors and windows by function, through the room configurator, as the space layout does. A stair in the programme is built as a stair.

## Apply, build, cancel

- **Apply**, **Done**, <kbd>Tab</kbd> or <kbd>Esc</kbd> leave edit mode and apply what you changed in **one undo step**. The shell builds walls on its footprints and its knives (on an axis a structural wall, elsewhere a partition), a floor on each storey and a room per cell, through the same build as the [space layout](space-layout.md). Built again, every element keeps its ID. When nothing changed since the last build, nothing is rebuilt.
- **Build** applies and builds now, and stays in edit mode.
- **Cancel** leaves without applying anything.

![Built: walls on the footprint and the knives, a room per cell](shots/shell-built.webp)

To come back, select any element the shell built and press <kbd>Tab</kbd>, or use the tool again. Each element knows what it was built for: a wall its knife or side, a room its cells.

**Changed by hand:** if you edit an element the shell built (rename a wall, change its type), the next build asks first, as a notebook's cells do:

- *Replace* builds it again from the shell, with the same ID; your edit is lost.
- *Keep mine* keeps it as it is, and every later build leaves it alone.
- *Esc* stops: nothing is applied.

![A wall changed by hand: the shell asks before building it again](shots/shell-conflict.webp)

## What is not there yet

- Roles (open, glazed) are set in Python only for now (`edge`); styles come in the next stage.
- A wall moved by hand is kept or replaced; it does not move its knife yet.
- Knives run along x or y only.
- Only orthogonal footprints are built. A leaning side is read and reported, but that storey is not built.
- A side moves as a whole: you cannot yet move part of a side.
- Push and pull in 3D, sloped tops (attics) and double heights come later.
- The body's own sketch is edited through its parameters only. Editing it in the Parts editor comes later.

In Python, `lapin.shell.get("Shell 1")` reads the footprints, knives and cells per storey; `.knife("x", axis="B", offset=1.2)` adds a knife, `.inputs(hall_w=1.5)` gives the notebook's values, and `.room("living", "Living", 28)` and `.assign("Ground floor", ["1.A", "1.B"], "living")` give cells to a room, `.needs("kitchen ~ living")` sets the requirements, `.build(on_conflict="keep")` answers the question, and `lapin.layout_from_shell("Shell 1")` returns the space layout's text the shell builds from; see [Python scripts](python.md).
