---
title: Shell
order: 46.5
summary: Model a building's body once, by storeys, from a parametric part, in three steps (Shape, Rooms, Look); split it into rooms with lines that keep their references, name them with a click, choose the walls between them, and see it built live into walls, floors and rooms with the same IDs every time.
---

The **shell** (*Anvelopă*) is the building's body before its rooms: one footprint per storey, cut from a parametric part at each storey's plan cut height. It is kept in the project only, never written to IFC; the walls, floors and rooms it builds are ordinary elements and are exported as usual.

Edit mode has three steps: **Shape** (the body by storeys), **Rooms** (split, name and join rooms, the walls between them) and **Look** (style and roof), with the checks always shown under them; the house is built live as you edit.

## Start a shell

**Architecture → Room → Building shell** (<kbd>AV</kbd>). The first time, Lapin makes a shell over the project's grid (from its first to its last axis each way; 12 × 9 m when there is no grid) and opens it in **edit mode**.

The body is a parametric part with a *Width* and a *Depth*, from the ground floor to the top of the highest storey. Its height is given by the project: add a storey, or make one higher or lower, and the shell follows. Nothing is copied.

## Edit mode

Edit mode works like Blender's: you edit the abstract model (the schema), and the house follows it.

- The plan fades, and the shell's footprint on the chosen storey is drawn over it, with the storey below as a dashed ghost. A tab of its own, **Shell**, appears in the ribbon: the three steps, *Reset to below*, *Built model*, **Done** and **Cancel**.
- **Three steps:** **Shape** (the body by storeys), **Rooms** (split the storeys into rooms, name them, choose the walls between them) and **Look** (the style and the roof). Under them, always shown, the **checks**.
- **The house follows live.** A moment after each change, the house is built again from the schema, with the same IDs. **What the shell built is hidden** while you edit; **Built model → Fade built** shows it faded behind the schema, following each change.
- **Done** (in the ribbon or on the bar over the plan, or <kbd>Tab</kbd>, <kbd>Esc</kbd>) leaves edit mode and keeps everything you changed as **one undo step**. **Cancel** puts the house back as it was, with the same IDs. Inside edit mode, <kbd>Ctrl</kbd>+<kbd>Z</kbd> and <kbd>Ctrl</kbd>+<kbd>Y</kbd> step back and forward through your changes.

## Shape

**Move a side:** drag a side of the footprint. It snaps to the grid's axes, else to 10 cm. Or click the side and type how far to move it (positive is outward). The move applies to that storey only; hold <kbd>Shift</kbd> while dragging, or press *And above*, for every storey above too.

**Move part of a side:** <kbd>Alt</kbd>-click a side where it should split (on an axis, else on 10 cm), split it once more, and drag the part between the two points: only that part moves, a step in the footprint. *Whole side* goes back to the whole side.

![The south side split twice and its middle part pushed in 1.50 m: a step in the ground floor](shots/shell-step.webp)

**As below:** a storey with no changes of its own takes those of the storey below (a link icon on its tab). *Reset to below* gives a storey back its link. Where a storey is set back, the roof left below is shown in green as a **terrace**; where it goes beyond the storey below, in red as a **cantilever**.

**Add storey above** (in the panel, and in the Shell tab's *Storey* group) makes a new storey on top of the shell's highest, as high as it, and copies that storey's plan onto it: its footprint as below (still linked: a side moved below with *And above* moves it too), its lines with their references (to an axis, an offset, a padlock), its rooms as rooms of their own on the same areas (the same function, name and target; their ids end in `_2`, `_3`…, the storey's place), the walls chosen between them, and the **stair**, which goes on up: the house is built with a stair from the storey below, arriving on the copied hall. Name the new rooms as you like; a line moved on one storey moves there only. Double heights and needs are not copied. The storey is named after the one below: *First floor* over *Ground floor*, *Second floor* over *First floor*, *Etaj 1* over *Parter*, *Etaj 3* over *Etaj 2*, *Level 4* over *Level 3*; a name with no such pattern gives the name *New level above* in the project browser gives (*Level N*). The Rooms step lists the rooms of the storey shown, and those not painted yet, so each name appears once. **Cancel** takes it away with the rest; **Done** keeps it in the same undo step. *Remove top storey* takes away the one added in this session.

![Add storey above: the ground floor copied onto a new storey, its hall, rooms and the stair going on up](shots/shell-add-storey.webp)

**Exact distances:** a selected side shows its **temporary dimensions** to the nearest axis or line on each side. Click a value and type the distance: the side moves there exactly.

**Parameters:** type a new *Width* or *Depth*; your changes follow. **Edit body…** opens the body in Studio's **Parts editor** (its sketch, constraints, steps and parameters). A body kept inside the shell first becomes a part of the project (*Shell 1 body*), in one undo step; *Finish part* brings you back to the shell, read again from the part.

![The shell's body in the Parts editor: its sketch fully constrained, its parameters](shots/shell-body-part.webp)

**In 3D** the body is drawn by storeys, translucent, the rooms' lines as vertical planes and the storey you edit brighter. In *Shape* you also see the **body itself before it is cut**, in grey-blue, with each storey's slice in red at its plan cut, where the footprint is read; a sloped top is drawn whole.

![The Shape step in 3D: a gable body whole, the storeys' slices inside it at their plan cuts](shots/shell-source-3d.webp)

Drag a façade face in 3D: it moves along its normal on its storey's band only, snapped as in plan (<kbd>Shift</kbd> when you let go: this storey and every one above). <kbd>Alt</kbd>-click a face to split it as in plan, and drag one part alone.

![The ground floor's north face split twice in 3D and its middle part pulled out alone](shots/shell-hand-3d.webp)

![The upper storey's south face pulled out 1.50 m in 3D: the storey highlighted, its cantilever said in the panel](shots/shell-3d.webp)

## Rooms

The storey is shown as **rooms**: coloured areas with their name, their area on this storey and their target with ✓ or ✗. An area not given to a room yet is hatched in red and says *unnamed*.

- **Split a room:** draw a line across it. Near an axis the line takes the axis; elsewhere it is free, on the 10 cm module. An end that stops on another line makes a **T**, so a line drawn from wall to wall splits that room alone. A stroke more than 15° off both axes draws a **diagonal** line; a leaning façade gives polygon areas, which work like the others.
- **Name an area:** click it. A small box opens there: its **function** (or *Stair*, *Outdoor space*), a **name** and a **target area**; *Name it* makes the room. On a named area the same box changes its room, *Unname* frees it, and the list under it gives the area to another room. On an upper storey, *Double height (void)* opens the area to the room below (a void in the floor, a railing round it).
- **Join areas:** drag from inside one area into another: they become one room, with no wall between (two areas make an L). Two unnamed areas joined open the name box for both. While you drag, Lapin shows what will happen: both areas light up with **Join areas** when the drag started inside an area and is now well inside another one (even close to a line), and a line is drawn when it started on a line or outside the footprint. While you drag, Lapin shows what will happen: both areas light up with **Join areas** when the drag started inside an area and is now well inside another one (even close to a line), and a line when it started on a line or outside the footprint.
- **Move a line:** click it to select it, then drag it: it snaps to the axes, else to 10 cm (on an axis it keeps the axis and changes its offset). <kbd>Alt</kbd> while dragging detaches it; dropped on an axis it is bound there. *Delete line* (in the panel or the boundary menu) takes it away.
- **Exact distances:** a selected line shows its **temporary dimensions**, as Revit does: to the nearest axis, line or façade on each side, chosen for you. Click a value and type it: the line moves there exactly, never rounded. The **padlock** on a dimension keeps that distance for good: the line now follows that axis, line or façade (*1.50 from the hall's line*, *0.90 from the north face*), so moving it moves the line too. A line kept from a façade follows each storey's own façade, also where an upper storey steps back. Click a shut padlock to let the line go free where it stands. A loop (two lines following each other) is refused and named. Delete a line others follow and they stay where they are, measured from what it followed.

![The bath's line typed 1.37 from the hall's line, its padlock shut: it follows the hall's line from now on](shots/shell-dims.webp)

![A line drawn from a line to the façade: it stops there, a T](shots/shell-split.webp)

![The name box over an area: its function, name and target area, and the rooms it can be given to](shots/shell-name-box.webp)

![Rooms named and joined: the living room on two areas, each room with its area and target, an area not named yet hatched, the needs checked](shots/shell-rooms.webp)

**The walls between rooms.** A click on the line between two rooms (or a room and the outside) opens a small menu: **Wall**, **Open (no wall)**, **Glass** (a curtain wall) and **Railing**. Hold <kbd>Shift</kbd> to give the choice to the whole boundary between the two rooms. *Wall* is the wall Lapin works out: a shell wall on the outline, structural on an axis, a partition elsewhere; *Wall kind* in the menu sets it yourself. A boundary with a choice of its own is drawn in its style with a dot in its middle.

![The boundary menu on the first floor: a piece glazed, and with Shift the whole boundary between two rooms](shots/shell-roles.webp)

![On a storey split by a diagonal line, a piece of it glazed](shots/shell-roles-cut.webp)

![A leaning east façade, a line across x and a diagonal line stopping at it: three areas](shots/shell-cut.webp)

![A diagonal line's end dropped on the axis at x 6, then its body moved half a metre](shots/shell-diagonal.webp)

![Built: the leaning wall, the diagonal partition and a room per area](shots/shell-cut-built.webp)

An **outdoor space** (a terrace, a loggia) stays out of the heated outline; the shell walls go round it. The panel lists the programme: each room with its colour and its area on this storey against its target.

**Advanced.** Underneath, the lines are **knives** (vertical cuts through the body) and the areas are made of **cells**. *Show cells and lines* labels each cell with its ID (`2.A`: what bounds its south-west corner, as notebooks' `assign` lines name it) and lists the knives with their references: an axis (`B`), an axis and an offset (`B + 1.20`, it follows the axis), a notebook value (`B + hall_w`, Run all moves it), or free (`5.40`). A selected knife's reference, offset or position, storeys and ends can be typed there; a knife kept by a padlock reads `k1 + 1.50` or `N face − 0.90`. A position a padlock gives is kept exact, off the 10 cm module if need be, and the checks list it as information. *The grid's axes cut every storey* (the axes cut each storey by themselves), *New knives on every storey* and *Add a room to the programme* (a room with no area yet) are there too.

![A line at an offset from axis 2: the dimension to its axis is shown under the plan](shots/shell-knife-offset.webp)

![Show cells and lines: the cells' IDs and the knives' list with their references](shots/shell-knives.webp)

Once a room has cells, the build places its doors and windows by function, as the [space layout](space-layout.md) does. A stair in the programme is built as a stair.

## Checks and Improve

Under the steps, always shown, the **checks** say ✓ or ✗ after each change: the needs, said as sentences (*Kitchen next to Living room*), each room's target area (net, within 10 %), the stair in one place on every storey, Lapin's indicative minimums when a room misses them, the areas of the storey not named yet, and on an attic its areas by clear height.

- **Add a need…** picks two rooms and how they relate: next to, open to, apart from, has a door to, above, or faces a compass point. The × beside a need removes it. Under **Advanced**, the needs are the [space layout's](space-layout.md#requirements) text lines (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, a width, an area).
- **Improve** proposes better places for the lines drawn free and those at an offset, toward the rooms' targets, widths and proportions (a line on an axis, at a notebook value, and the footprint's sides stay). The lines that would move are listed and drawn dashed in green; *Accept* keeps them, *Discard* drops them.

## Attics, roofs and double heights

**Attic.** When the body's top slopes over a storey, each cell's **clear height** is read from the body and the checks count the storey's area in three bands: at 2.20 m or more, between 1.80 and 2.20 m, under 1.80 m. These are Lapin's indicative values, not a norm: type your own limits beside them (the arrow puts Lapin's back). A room's **net area** leaves the low band out and counts the middle band in full (Lapin's indicative rule; the share of each band is yours to set, 0 to 1). Its stamp, schedules and IFC quantities (`NetFloorArea`, the bands in `Lapin_SpaceClearHeightQuantities`) read that number. In Python: `.attic_counts(low=0, reduced=0.5)`.

![An attic under a gable body: the areas by clear height, and the west area opened as a double height](shots/shell-attic.webp)

## Look

**Roof.** Look shows the roof the body's sloped faces propose (shed, gable or hipped, with their mean pitch); *Use the body's roof* writes it into the shell's rules, and the house gets it on its top storey.

![The roof the body proposes](shots/shell-roof.webp)

**Style.** The styles are **cards**, each with a picture drawn from its rules: **Modern**, **Traditional** (rendered clay blocks, a gable roof, white frames), **Brick** (facing brick, a hipped roof, dark brown frames), and the project's own; *Lapin's defaults* builds without one. Click a card and the house is built in it. Under the chosen card, three fields: **Wall thickness** (the outer walls; a wall with layers keeps them, its core takes the difference), **Roof** (flat with a parapet, gable, hipped, none) and **Frames' colour** (windows and outside doors). Changing one saves the project's own copy of the style, which wins over Lapin's. The values Lapin ships are indicative.

![The Look step: the styles as cards, Traditional chosen with its three fields](shots/shell-style-cards.webp)

**Advanced → Edit styles…** shows and changes a style's rules in full: wall types by role, the slab, doors and windows by function, the stair, outdoor spaces, the roof.

![The Layout styles dialog: a style's name and its rules](shots/shell-styles.webp)

The rules are written as in a notebook's build (see [Python scripts](python.md)), for example:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

The shell's own rules win over its style, key by key. A room can carry a style of its own on its programme line (`living = room Living 25 style=glazed-south`).

**Modern**, Lapin's own style (marked *built-in*), builds the same rooms as a contemporary house: a flat roof behind a 0.60 m parapet, 380 mm thermal blocks in a light render, the living room glazed floor to ceiling with sliding panoramic windows toward the south, tall narrow windows in bedrooms and offices, a double height's outer walls in glass, the terraces with glass railings, an oak entrance door under a flat canopy, anthracite frames. To change it, save it in *Edit styles…* (the project's copy wins) or under another name; in a notebook, `casa.style("Modern")`. The sizes and shares are indicative.

![A house built from the shell in the Modern style: a flat roof behind a parapet, the living room glazed toward the garden, a glazed double height, glass railings on the terrace](shots/shell-modern.webp)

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

The lines' references and dimensions are in Python too: `body.knife("x", ref="k1", offset=1.5)` (1.50 from another line), `body.knife("y", ref="face:N", offset=-0.9)` (0.90 inside each storey's north face), `body.dims("k2", "Ground floor")` (the temporary dimensions as data), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` and `body.unlock("k2")`.

**Watch the script build it.** In a Python notebook, `body.show("knives")` (or `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) opens the shell in the window as edit mode shows it, on that step and storey, and keeps following it: each edit the next cells make is drawn by itself in plan, in 3D and in the panel. The old step names open the new steps: `body` opens Shape, `knives` Rooms with its cells and lines shown, `rooms` and `roles` Rooms, `style` and `roof` Look. The panel says *Following the script*; <kbd>Esc</kbd> or **Done** leaves it and applies nothing. If you change the shell yourself while it follows, your changes are kept and it stops following until you press Done or Cancel.

![The shell followed while a script cuts it: the knife the script made drawn by itself](shots/shell-show.webp)

![The Shape step in 3D: each storey's slice of the body at its plan cut, the knives on each floor](shots/shell-show-3d.webp)

## The built house

The shell builds walls on its footprints and its knives (on an axis a structural wall, elsewhere a partition), a floor on each storey and a room per cell, through the same build as the [space layout](space-layout.md). Built again, every element keeps its ID; when nothing changed, nothing is rebuilt.

![Built: walls on the footprint and the knives, a room per cell](shots/shell-built.webp)

**One group, changed through the shell.** Everything the shell builds (walls, floors, rooms, doors, windows, stairs, roofs, a terrace's floor and railings) is one group, named after the shell, the same group at every build. A click on any of it selects the group; **double-click** it (or select it and press <kbd>Tab</kbd>, or use the tool again) to come back to edit mode. Its elements are changed only through the shell: moving, renaming, retyping or deleting one of them is refused with a message that says where to go (double-click the house, or Explode). Right-click → **Edit group** still lets you pick them one by one to read their properties; each knows what it was built for: a wall its knife or side, a room its cells. A copy of one of them is a plain element of yours.

**Explode.** Right-click → **Explode** (or *Explode* in the group's properties) makes its elements plain Lapin elements with no tie to the shell, in one undo step, after asking. The shell stays in the project, unbuilt: building it again makes new elements in a new group, so move or delete the exploded ones first (they would stand where the new ones go). **Delete shell, keep what it built** (right-click the group, or in its properties) does both at once, after asking: the shell goes, and its elements stay as plain elements out of its group; **Undo** brings the shell back. The IFC export always writes the shell's elements as plain elements: no group and nothing of the shell.

![The shell's group selected: Edit shell, Edit group and Explode in its properties](shots/shell-group.webp)

**Older projects.** A shell built before this rule may hold walls you moved by hand. The first time you open its edit mode, they are taken in as they are: a knife goes exactly where its wall is, a side is pushed to its wall, and a wall moved off an axis, or anything else you changed by hand, is kept as it is. Nothing is asked, and the house builds the same.

## What is not there yet

- Improve (Adjust) on a layout cell drawn from a shell is refused: use Improve in the shell's edit mode or `.adjust()`.
- The boundary menu is in plan only; in 3D the boundaries are drawn but not clicked.
- In 3D a face moves on its own storey's band (or with <kbd>Shift</kbd>, this storey and those above); several storeys' faces are not dragged at once.

In Python, `lapin.shell.get("Shell 1")` reads the footprints, knives and cells per storey; `.knife("x", axis="B", offset=1.2)` adds a knife, `.inputs(hall_w=1.5)` gives the notebook's values, and `.room("living", "Living", 28)` and `.assign("Ground floor", ["1.A", "1.B"], "living")` give cells to a room, `.needs("kitchen ~ living")` sets the requirements, `.build()` builds it, and `lapin.layout_from_shell("Shell 1")` returns the space layout's text the shell builds from; see [Python scripts](python.md).
