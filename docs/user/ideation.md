---
title: Ideation board
order: 46.4
summary: Sketch a house's rooms as polygons on a board of their own, with notes, decisions and connectors; see who touches whom, then build the shell from the rooms in one step.
---

An **ideation board** is a sheet for the first idea of a plan: rooms drawn roughly as polygons, sticky notes, decision cards and steps, and arrows between them. Lapin reads the rooms as a plan: the outline, the sides two rooms share, who touches whom and the areas. When the idea holds, **Build shell** sends the rooms to the [Shell](shell.md), which builds the walls, floors and rooms. The board is a sketch in front of the Shell, not a second Shell: everything after that is edited in the Shell.

A board is kept in the project only. Nothing on it is drawn in the plans or in 3D, and nothing on it goes to IFC. What the Shell builds from it is exported as usual.

## Opening a board

**Architecture → Ideation board** opens the board beside the view you are in. The first time, it makes a new board on the active level. The project browser lists the boards under **Ideation boards** (in **All** and **Other**). A click opens a board, and **+** makes a new one. In the board's bar, the list picks a board and **+** makes another.

![An ideation board: four rooms that touch, a decision card and two connectors](shots/ideation-board.webp)

## Drawing

The bar's tools:

- **Select and move**: click an item to select it and drag it to move it. A drag on an empty part of the board pans it, and the wheel zooms. <kbd>Delete</kbd> removes what is selected.
- **Pan**: drag to move the board.
- **Room**: draws a **Rectangle** by default. Click one corner and then the opposite one, or drag from one to the other. After the first corner you can type the width and the depth instead, as in the drafting tools: `4000,3000` and <kbd>Enter</kbd> (in the project's unit, here millimetres; a comma goes on to the depth, <kbd>Tab</kbd> too). The list beside the tool switches to **Polygon**: click the corners, then click the first corner again, double-click or press <kbd>Enter</kbd> to close it. A length typed while drawing a polygon (`3500` <kbd>Enter</kbd>) makes that side exactly as long, in the direction of the pointer. <kbd>Backspace</kbd> takes the last corner back, and <kbd>Esc</kbd> drops the room. Corners snap to the 10 cm grid and to the corners of the rooms already drawn, so rooms meet exactly. While you draw, the sizes show beside the room as temporary dimensions and in the box at the pointer.
- **Note**, **Decision** and **Step**: click where the card goes.
- **Connect**: click two rooms or notes. The list beside the tool sets what the arrow means: **Next to**, **Door between**, **Depends on** or **Decision**. A connector joins two items of the same board only.

Rooms that touch share a side. A side that is shared is drawn thin and the outline is drawn thick. Rooms whose corners are within a millimetre of each other count as touching, even when one stops along another's side, as in a T. Two rooms that overlap are listed under the board's fields, to be drawn side by side.

Each gesture is one step that **Undo** takes back. Removing a room or a note also removes its connectors. **Delete board** removes the board and everything on it, and the shell built from it stays.

## Changing a room's shape

Select a room with **Select and move** to see its grips: a band along each side, a dot on each corner and, on a side that is an arc, a diamond at its middle. Each grip's gesture is one step that **Undo** takes back. While a grip is dragged, the room's sides show their lengths as temporary dimensions, a pushed side shows how far it is from the side across from it, and the box at the pointer shows the distance moved. Type a value while dragging and press <kbd>Enter</kbd> to move it by exactly that much, in the project's unit (`1250`, or `1.25m`). <kbd>Tab</kbd> holds the grip, so it follows the pointer without the button: click to put it down, or type a value and press <kbd>Enter</kbd>. <kbd>Esc</kbd> leaves the room as it was.

- **Push or pull a side**: drag a side. It moves straight out or in, and the sides next to it stretch along their own lines, so a rectangle stays a rectangle and an orthogonal room stays orthogonal and closed. The side snaps to the 10 cm grid and to the other rooms' corners.
- **An L, a notch or a bump**: hold <kbd>Alt</kbd> while you drag a side. Only the part from the pointer to the nearer corner moves, which makes an L. To move a part in the middle, double-click the side to split it there (a corner on the side, waiting), split it again, and drag the part between the two splits: out makes a bump, in makes a notch. **Split the side here** in the side's right-click menu does the same.
- **Move a corner**: drag a corner. A square corner stays square: both of its sides move parallel to themselves. Hold <kbd>Shift</kbd> to move the corner freely. Double-click a corner, or right-click it and choose **Remove the corner**, to take it away.
- **Arc sides**: right-click a side and choose **Make an arc**. Drag the diamond at its middle to set how far it bulges (its sagitta), out or in, or type the value. **Make it straight** in the same menu turns it back. An arc side is pushed whole and cannot be split.
- **Type a side's length**: with the room selected, click a side's temporary dimension and type a new length. The side's end moves, and the side after it moves with it, staying square. On an arc side the dimension is its sagitta.

After each change, corners left on one line with their sides, and sides of no length, are taken away, so no junk corners stay. A split you made yourself stays until you drag one of its parts. A change that would make the room cross itself or vanish is refused, and the message says why.

The area of a room with arc sides is worked out exactly. Two rooms whose sides are the same arc count as touching along it.

![A room changed by its grips: a side pushed, an L, an arc side, the temporary dimensions of its sides](shots/ideation-shape.webp)

## A room's fields

Select a room to see its fields beside the board: its **Name**, its **Function** (Living, Kitchen, Bedroom, … and the outdoor kinds Terrace, Balcony, Loggia, Porch), its **Status** (Draft, Proposed, Approved, Locked), its **Target area** and its area as drawn. A note has its **Title** and **Text**.

![A room selected: its name, function, status and target area](shots/ideation-room.webp)

## Build shell

**Build shell** (**Update shell** once it is built) turns the rooms into a shell, in one undo step:

- the shell's body is the rooms' outline, on the board's **Level**, as high as that level;
- each room becomes a room of the Shell, with its name and function. A terrace, balcony, loggia or porch becomes an outdoor space, and a stair becomes the stair;
- a line is drawn along each shared side, so the walls stand between rooms. Two pieces of one room have no wall between them;
- from the connectors between rooms, **Next to** becomes a requirement that the two rooms touch and **Door between** a requirement for a door between them. Both are checked in the Shell's **Checks**.

The plan of the level then comes in front with the house. Double-click it to edit it in the Shell, as any shell. Building again after the board changed rewrites the same shell. Its walls and rooms keep their IDs, and what you set in the Shell (the style, the rules, the requirements you added) stays. Edits made in the Shell to the body or the lines are replaced by the board's at the next **Update shell**.

What carries over from a room: its name, function, the target area, and a minimum width and a largest proportion when a script set them. A room marked Locked stays locked in the Shell. Doors and windows by side and finishes set on a board's room by a script do not carry over: the Shell's rules place the doors and windows, and finishes are set on the rooms it builds.

The rooms must make one outline: rooms apart from each other, or overlapping, are refused with a message. A courtyard left inside the rooms is filled by the body and stays unassigned. Draw it as an outdoor room.

An arc side on the outline goes to the Shell in short straight pieces, no more than 1 mm off the arc, so its walls are straight pieces along the arc. The Shell's body has straight sides only for now. A side that two rooms share cannot be an arc when you build, because the Shell's lines between rooms are straight. **Build shell** says which rooms these are. Make that side straight first, or keep arcs on the outline.

![The shell built from the board: its walls and rooms in the plan](shots/ideation-shell.webp)

## The log

**Keep a log of authors and decisions** is off on every new board. Turned on, the board keeps who did what and when: who added, changed, moved, connected or removed an item, with the decision text a script gives. The author is the person running Lapin: your computer's user name, or in a [shared session](sharing.md) the guest who made the change. Nobody can type it in for someone else. **The names and times are stored in the project's file**, so turn it on only when the people working on the project agree.

The log keeps the newest 500 entries. Older ones drop off by themselves, and **Clear the log** empties it. A removed room's entries stay in the board's log.

## For the assistant and scripts

**Copy summary** copies the board as a short text (rooms, areas, who touches whom, notes, decisions, connectors, and the log when it is on), to paste to an assistant. The same summary and every command of the board (`ideation.create`, `ideation.addCell`, `ideation.connect`, `ideation.buildShell`…) are in the command catalogue that the assistant, Python scripts and [MCP](mcp.md) use.

A room's shape has its own commands, one undo step each. They take the room's `id`, and sides and corners are counted anticlockwise from the first corner that `ideation.read` gives:

- `ideation.addCell` takes `rect: [x, y, width, depth]` in place of `polygon`, and `arcs`, a rise for each side (positive to the left of the way the side runs, as for floors);
- `ideation.pushEdge {edge, by, from?, to?}` pushes a side by `by` metres (outwards positive). With `from` and `to` (metres along the side) it pushes only that part;
- `ideation.splitEdge {edge, at}`, `ideation.moveCorner {corner, to | by, free?}` and `ideation.removeCorner {corner}`;
- `ideation.setArc {edge, sagitta}` sets the outward bulge in metres, and `0` makes the side straight;
- `ideation.setSideLength {edge, length}` does what typing a temporary dimension does.
