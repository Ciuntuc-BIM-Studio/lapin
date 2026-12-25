---
title: Space layout
order: 46
summary: Sketch a house's rooms on the structure's axes with cuts, blocks and a brush, check them against your requirements, straighten them toward their target areas, then build walls, floors, rooms, doors, windows, the stair and the roof in one step.
---

A space layout is a house's plan before any wall exists: the structure's axes, the rooms you want with their target areas, and each storey's outline cut into rooms. You draw it roughly, as with blocks; Lapin reads who touches whom, checks it against your requirements, straightens it on request, and builds it. The layout is kept as a short text, the same in the plan tool and in a notebook's layout cell, so a local AI model can write a first one for you.

It works in two places:

- **Architecture → Space layout** (<kbd>SY</kbd>) in a plan view, to draw with the mouse;
- a **layout cell** of the Python notebook, where the same drawing sits under its text, next to calculations and code (see [Python scripts](python.md#space-layout-cells)).

## Drawing the rooms

**Architecture → Space layout** fades the plan and puts the layout's controls in place of Properties; **Done** (or <kbd>Esc</kbd>) leaves it. **New layout** starts from three bays by two (axes A–D, 1–3), a small house's programme and the ground floor as one room to cut. Every gesture is one step that **Undo** takes back. **Delete layout** takes the layout shown out of the project, after asking: what it built stays, as walls, floors and rooms of their own, and **Undo** brings the layout back.

![The space layout tool: a two-storey house on its axes, the programme and the requirements beside it](shots/space-layout-tool.webp)

- **Cut**: draw a line across a room. It snaps to the nearest axis or to the 10 cm module and splits the room; the smaller part becomes the room chosen in the programme (choose *Kitchen*, then cut it off the living room) or a new room.
- **Arrange**: drag a line between two rooms to move it (one grows, the other shrinks, and it stops where a third room begins); drag a room onto another of similar size to swap them; click a room to select it.
- **Paint** and **Erase**: brush squares of 0.30 to 1.20 m into the selected room or out of every room, for L and T shapes.
- **Place**: the square button beside a programme entry places its block, sized to its target area, on the free cells where you click; its sides snap to an axis or a room's line close by. A terrace beside the house is placed this way.
- **Lock**: the padlock keeps a room where it is: no gesture moves it, nor does Adjust.
- **Storeys**: a tab per storey; **+ Storey** adds one on top with the stair where it is and the rest one room to cut. The storey below shows as a dashed ghost, to stack bathrooms and walls. The stair is one block through every storey: moved on one, it moves on all.

![The upper floor drawn over the ground floor's ghost; the terrace is an outdoor space](shots/space-layout-storeys.webp)

## Lines and their roles

The lines between rooms are the walls' reference lines. Each piece of line has a role, which the build turns into an element:

| Role | Drawn | Becomes |
|---|---|---|
| Shell wall | thick, black | an exterior wall, its insulation outward |
| Structural | thick, grey | an interior load-bearing wall |
| Partition | thin | a partition |
| Open | dotted | no wall: a room separation line (kitchen and living) |
| Glazed | double, blue | a curtain wall |
| Railing | with ticks | a railing |

By default the building's outline (its **silhouette**) is shell, a line on an axis structural, the others partitions. **Lines** paints the exceptions: choose a role, click a line (with <kbd>Shift</kbd>, the whole boundary between its two rooms); *From code* gives it back its default.

## Requirements

Below the programme, **Requirements** lists what the plan must meet, ✓ met or ✗ not with why, after every gesture. Hover one to light its rooms in the drawing.

![A requirement hovered: the bathroom upstairs over the shower room below](shots/space-layout-checks.webp)

The list holds the `need` lines of the layout's text (a kitchen open to the living room, a bedroom with a door on the hall, the living room facing south, the bathroom over the one below, a least width, an area range: see [Python scripts](python.md#requirements-what-the-layout-must-meet)), each room's target area (met within 10 %, counted **net**, inside the walls), the stair in the same place on every storey, and, marked *indicative*, the sizes a room falls short of by Lapin's own rough minimums: these are only warnings, never a norm. When the layout has `brief` lines (a notebook's prompt writes them: see [below](#the-brief-checked)), the list starts with the brief's checks, tagged *brief*.

## Adjust

**Adjust** straightens a rough drawing. It moves the lines toward each room's target net area, keeping who touches whom: walls on axes stay on their axes, the other lines go onto 10 cm steps, rooms keep a sensible least width and proportion and a door's width on their wall with the hall, locked rooms stay put. The proposal is drawn dashed orange over your layout, the lines that move thicker, with what could not be met and why. **Accept** writes it into the layout; **Discard** leaves it as it was.

Adjust also aims at the **requirements** that moving lines can meet: a door's 0.90 m between two rooms (`need wc door hall`), a least width (read on each part of an L-shaped room, so a narrow leg is widened too), an area range, a proportion, a shared side kept long enough to use, a façade side, a room kept over the one below; and at each room's target within 10 % and Lapin's indicative minimums. Under the proposal it says how many requirements fail as drawn and with the proposal, which ones it fixes, and, for each it cannot meet, why: **Needs a different cut** (two rooms that should not touch, or should and do not, a room with no side on the façade asked for: moving lines keeps who touches whom, so cut again or move a block), **Needs another role on a side** (an `edge` line gives it), or **Held by the other requirements**. A requirement met as drawn is never broken by the proposal.

![Adjust's proposal over the ground floor: the line between the kitchen and the living room moved toward their targets](shots/space-layout-adjust.webp)

## Build

**Build** makes the house in one undo step:

- the walls by role, their axis on the layout's lines, the exterior walls facing out;
- a floor on each storey on the shell's outline, with the stair's opening;
- the rooms in their walls, with their names and functions;
- the stair in its block, from its storey to the next: straight in a long, narrow block, a dog-leg otherwise;
- the doors and windows from each room's function, as the room's [own doors and windows](rooms.md#doors-and-windows-from-the-room): a bedroom a door on the hall and windows on its outside walls until they reach an eighth of its floor, a living room windows on its façades, a bathroom a narrow door and a small high window, the hall the entrance;
- outdoor spaces (a terrace, a loggia, a balcony, a porch) as [outdoor spaces](rooms.md#outdoor-spaces), with their own floor and a parapet or railing on their open sides;
- the roof, chosen beside Build (*No roof*, hipped, gable, shed or flat), on the top storey's outline.

![The house built: walls, floors, rooms, doors, windows, the stair and the terrace](shots/space-layout-built.webp)

Each storey of the layout is built on a storey of the project. One named like a project storey (`U1`, `Plan 2`) is built on it; the others follow in the layout's order, up from the one before and down from the one after. Without such a name, the first storey is built at ±0.00. A `ground: P1` line says which storey stands at ±0.00: the ones written before it go down into the basements (made under it when the project has none), the ones after it go up. Storeys the project lacks above are made on top.

Change the layout and **Build** again: the house is rebuilt and its elements keep their IDs, so schedules, tags and links to them stay. A door you moved or flipped by hand stays where you put it.

![The same house in 3D, under its hipped roof](shots/space-layout-3d.webp)

The shares, heights and build-ups the build uses are indicative: check them against your own norm. From a notebook the build takes rules (wall types and thicknesses, which room gets which door or window, the entrance's side, the stair's shape, the terrace's parapet and fall, the roof's pitch and overhang): see [Python scripts](python.md#space-layout-cells).

## Turned, slanted and curved

A house need not stand square to the project. A `frame:` line places the layout's grid: `frame: 60, 0, 23.5` puts its origin at x = 60 m, y = 0 and turns it 23.5° anticlockwise; `frame: ucs` follows the project's user coordinate system. The plan tool draws it turned, and Build places every wall, floor, room, door and window and the stair by it. Façades (`need living facade S`) and windows asked on a side are still counted from true north.

A room need not be a rectangle either. A **polygon block** lists its corners, and `arc` before a point bends the side through it:

```
P + living: poly A,1  C,1  C,3  A+2,3  A,1+2      a cut corner
P + tower:  poly C,1  arc C+2,2  C,3              a half-round bay on the east façade
P - poly A,1  A+1.5,1  A,1+1.5                    a corner cut off
```

Corners are positions as anywhere else (an axis, metres, `B+1.20`), kept as written: a measured corner is not snapped to the module. Where the axes are named with numbers, a number in a position is an axis (`2+3` is axis 2 plus axis 3), so write metres alone (`12.04`) or after a lettered axis. The rooms' areas are exact, the arcs' too; the sides between rooms take their roles as on the grid (a partition, structural on an axis, the shell outside), and `edge` lines change them. Build makes slanted walls and curved walls, floors that follow the arcs and rooms in them. A storey with polygon blocks is changed in the text: the drawing's gestures and Adjust leave it.

The programme's function words are English (Bedroom, Bath, Circulation…). Give your own with `function` lines, read wherever a function, an id or a brief's word is:

```
function soverom = Bedroom
function bad = Bath
function trapp = stair
sov1 = room soverom 12
brief E: 2 soverom, bad, trapp
```

## In a notebook: from a brief to a house

The example notebook `python/examples/house_p1e.py` goes the whole way for a ground floor, one floor and a roof (P+1E):

1. a **calculation** cell with the axes' bays, the storey height and the walls' thicknesses;
2. a **prompt** cell with the brief; **Generate** asks a local Ollama model for a layout cell and a cell that builds it (`gemma4:12b` wrote the best layouts in our trials);
3. the **layout** cell: the programme, the requirements and each storey's cut tree, drawn under it with the same tools as the plan tool;
4. **Adjust**, in the cell or in code;
5. the **build** with its rules;
6. a **result** cell with the net areas against their targets, the glazing of each room and the requirements, kept with the project.

### The brief, checked

A small local model can write a layout that reads well and still ignores the brief: the bedrooms downstairs, no stair, a room taken from Lapin's own example. So before it writes the layout, the model sums the brief up in a few `brief` lines, one per storey, and Lapin checks the layout against them:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

An item is a count (when more than one), a room's function (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) and, when the brief gives one, an area in m². Where the brief states a number plainly (P+1E, a single-storey house, three bedrooms, *trei dormitoare*), Lapin corrects the summary with it, and it adds the stair and a hall to every storey of a house with several. The lines go at the top of the layout cell, where you read and edit them like any other line.

The requirements list then starts with the brief's checks, tagged *brief*: the storeys, each room the brief asks for on its storey (and its net area within 15 % when the brief gives one), nothing on a storey that the brief did not ask for (halls aside), and the stair on every storey. Hover one to light the rooms it is about. When the model's layout misses them, Lapin asks it once more, telling it what the brief asked and what the layout has ("the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2"), and keeps the answer that misses fewer. Small models still miss some: fix the cut trees by hand, or write a prompt below that asks to fix the failing checks.

![The example's layout cell: the ground floor drawn under its text, the requirements met](shots/space-layout-cell.webp)

Change an axis or a thickness in the calculation, **Run all**, and the house follows, keeping its IDs.

![The result cell: net areas against their targets, glazing, requirements](shots/space-layout-result.webp)
