---
title: False ceilings
order: 41
summary: Hang a false ceiling in a room, choose a tile grid or continuous plasterboard, put light panels and air diffusers in its cells, and count them.
---

A false ceiling hangs under the slab above, at a height you set. It is drawn over an outline or over a room, and its **type** says how it is built: tiles laid on an exposed grid, or a continuous plasterboard. Light panels and air diffusers sit in the cells of the grid, and the quantities count them.

## Drawing a ceiling

The tools are in **Interior → Ceiling**:

- **Ceiling** (<kbd>CG</kbd>) draws a ceiling over an outline: click its corners, then the first one again, or press <kbd>Enter</kbd>.
- **Ceiling in a room** fills the room you click, following its outline between the walls' faces as it is now: a room separation line bounds it as a wall would, so a ceiling clicked in one of two rooms divided by a line covers only that room. There has to be a room there ([Rooms](rooms.md)); with none, Lapin says so.

While either tool is on, the properties panel shows **New element** with the ceiling type to lay, to choose before the click. The ceiling goes on the active level and hangs as its type places it: by default just under the slab above (its type's **Plenum depth** below it), or 2700 mm over the level where there is no slab above. Select the ceiling and its properties show its **Ceiling type** and its **Height** over the level; both change there, and the grips on its corners reshape the outline.

**Measured from.** A ceiling placed in a room can be measured from the room's finished floor instead of the level: **the room's finished floor** in its properties. Its height is then over the room's floor, as a room finish's walls' **Height** is, so with a room raised by its **Base offset** both read from the same floor.

A room can take its false ceiling as its ceiling (its finished ceiling height, its volume, its walls' finish up to the ceiling): set the room's **Ceiling** to **the false ceiling** ([Rooms](rooms.md#a-rooms-properties)).


**Moving or turning the grid.** The grid starts, by default, half a cell from the middle of the outline, so the cut tiles at the edges come out even. To lay it elsewhere without touching the outline, select the ceiling: in a plan a grip sits on the grid's origin (a corner of its cells) and another a cell along the grid. Drag the first and the grid moves with it; drag the second round the first and the grid turns about it. Its properties hold the same as numbers, **Grid origin X**, **Grid origin Y** and **Grid turn** (degrees, on top of the type's rotation); **Centre the grid** puts the origin back where it was by default and **Grid as the type turns it** takes its own turn off. Each change is one undo step, and the light panels and air diffusers stay in their cells.

![A ceiling's grid moved by its origin's grip, its outline unchanged](shots/ceiling-grid-origin.webp)

A ceiling follows nothing once drawn: if you move a wall, move the ceiling's corners too.

## Ceiling types

**Interior → Ceiling types** (or **Ceiling types…** in a ceiling's properties) lists the project's types on the left, with how many ceilings use each. Choose one to edit it, or start from **New grid ceiling** or **New plasterboard ceiling**. **Save type** changes every ceiling of the type at once; **Place with it** makes the tools lay it from now on. A project gets its first type, a grid ceiling, when you draw the first ceiling.

![The ceiling types dialog: a grid ceiling's tile, grid and hangers](shots/ceilings-types.webp)

The **System** chooses what is built:

- **Tiles on an exposed grid.** The default, **Grid ceiling 600×600**: lay-in tiles on a grid of tees.
  - **Tile width** and **Tile length** (600 × 600), **Thickness** (15 mm), the tile's **Material** and **Colour**.
  - **Grid**: the **Face width** (24 mm) and **Depth** (38 mm) of the tees, a **Rotation (°)** of the whole grid, the **Grid material** and **Grid colour**. The tees run along both ways at every cell line, with an angle round the edge of the ceiling.
  - **Hangers up to the structure**, at the **Hanger spacing** (1200 mm): rods from the tees up to the top of the storey.
- **Plasterboard, continuous.** The default, **Plasterboard ceiling**, is one board of the ceiling's outline, 12.5 mm thick, with no grid and no hangers. Its module width and length still make the cells the fixtures use.
  - Its **Thickness** goes up to 1000 mm (it stopped at 100 mm before), so a deep board or a thick insulation fits in one ceiling.
  - **Layers** gives it a build-up instead of a single board: insulation over the board, say. The layers are listed from the top down, the last one being the ceiling's underside, each with its **Material**, **Thickness**, **Core** (the layer that carries the ceiling, the board by default) and **Category**; **Layer** adds one on top, the arrows move one and the bin takes one away. The **Total** is the ceiling's thickness, up to 1000 mm. Each layer is its own body in 3D, cut and hatched by its material in sections, and measured on its own (area and volume) in schedules and quantities; IFC carries the type's layer set and each ceiling's usage of it. Untick **Layers** to go back to a single board.

**Placed** sets where a new ceiling of the type hangs when you place it: **Under the slab above**, its top a **Plenum depth** below the slab's underside (0: just under it), else at **Height with no slab above** (2700) over the level; or **Over the finished floor**, at its **Height over the finished floor**, measured from the floor of the room it is placed in. A ceiling keeps its height once placed: change it in its properties.

**In the cells** chooses the colours of the light panels and the air diffusers.

The grid is centred on the ceiling, so the tiles cut at the edges come out equal on both sides. Turn the grid by its **Rotation (°)** and the cells turn about the middle of the ceiling.

## Light panels and air diffusers

**Light panel** and **Air diffuser**, beside the ceiling tools, put one in the cell you click. A fixture takes a whole cell: the tile there gives way, a light panel fills it and a diffuser is a plate with its square neck. A cell the ceiling's edge cuts takes none (Lapin says so). Clicking a cell that has a fixture with the other tool changes it.

To fill a ceiling in one go, select it and, under **Lay out** in its properties, set **Every** *n* **cells** and press **Light panels** or **Air diffusers**. Each puts one fixture of its kind in every *n*-th whole cell, both ways, and replaces the ones of that kind laid before. The light panels start one cell in from the corner and the diffusers at the corner, so with the same *n* they fall in different cells. **Clear** takes all the fixtures away.

The properties panel counts the light panels and the air diffusers.

![A ceiling's properties: its type, height and fixtures](shots/ceiling-properties.webp)

![Grid ceilings with light panels and air diffusers, in 3D](shots/ceilings-3d.webp)

Seen from below in 3D, a 600 × 1200 grid ceiling with a light panel and a diffuser every third cell, and a plasterboard ceiling with light panels in the next room:

![A tile grid ceiling seen from below, with light panels and diffusers](shots/ceilings-grid-3d.webp)

## On plans

On a plan, a ceiling is drawn as the outline of what lies above the cut, as other overhead elements are, if the view's style shows overhead (**View → View settings**). To see the ceilings from below, set the plan's **Seen from** to **below (ceiling plan)** in **View → View settings**: a reflected ceiling plan. See [Views](views.md).

**Selecting a ceiling in a plan.** In a ceiling plan, a click anywhere inside a ceiling's outline selects the ceiling, not only its edge: what is cut or drawn over it (a wall, a column, a light panel's symbol) is taken first, and a room's area or the floor slab under it comes after the ceiling. In a floor plan the ceiling's area is the last thing a click takes, so a click in a room selects the room; to take the ceiling there, press <kbd>Tab</kbd> with the pointer over it (it lights the next element under the pointer, <kbd>Shift</kbd> <kbd>Tab</kbd> the one before, and a click selects the lit one: see [Interface](interface.md)).

![The ceilings in a reflected ceiling plan](shots/ceilings-plan.webp)

## Quantities and IFC

Select a ceiling and its **Quantities** list:

- the **gross** and **net area** (the outline's) and the thickness, as IFC's covering quantities;
- the **perimeter**;
- the **whole tiles** (a grid ceiling's whole cells, less those a fixture takes; cut tiles are not counted);
- the **light panels** and the **air diffusers**.

**Construction → Quantity takeoff** adds the ceilings up by type, and the estimate sorts them under finishes ([Schedules](schedules.md), [Cost](cost.md)).

In IFC a ceiling is an **IfcCovering** of predefined type **CEILING**, of an **IfcCoveringType** (its ceiling type), with its tiles, grid, hangers, light panels and diffusers as the covering's shape. The fixtures are not separate IFC elements.

A room's **ceiling finish** ([Rooms](rooms.md)) is another thing: layers lined under the slab. A false ceiling is for a hung system with fixtures; use the finish when a coat is all there is.
