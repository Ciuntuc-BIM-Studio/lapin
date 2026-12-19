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
- **Room**: click the corners of a room, then click the first corner again, double-click or press <kbd>Enter</kbd> to close it. <kbd>Backspace</kbd> takes the last corner back, and <kbd>Esc</kbd> drops the room. Corners snap to the 10 cm grid and to the corners of the rooms already drawn, so rooms meet exactly.
- **Note**, **Decision** and **Step**: click where the card goes.
- **Connect**: click two rooms or notes. The list beside the tool sets what the arrow means: **Next to**, **Door between**, **Depends on** or **Decision**. A connector joins two items of the same board only.

Rooms that touch share a side. A side that is shared is drawn thin and the outline is drawn thick. Rooms whose corners are within a millimetre of each other count as touching, even when one stops along another's side, as in a T. Two rooms that overlap are listed under the board's fields, to be drawn side by side.

Each gesture is one step that **Undo** takes back. Removing a room or a note also removes its connectors. **Delete board** removes the board and everything on it, and the shell built from it stays.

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

![The shell built from the board: its walls and rooms in the plan](shots/ideation-shell.webp)

## The log

**Keep a log of authors and decisions** is off on every new board. Turned on, the board keeps who did what and when: who added, changed, moved, connected or removed an item, with the decision text a script gives. The author is the person running Lapin: your computer's user name, or in a [shared session](sharing.md) the guest who made the change. Nobody can type it in for someone else. **The names and times are stored in the project's file**, so turn it on only when the people working on the project agree.

The log keeps the newest 500 entries. Older ones drop off by themselves, and **Clear the log** empties it. A removed room's entries stay in the board's log.

## For the assistant and scripts

**Copy summary** copies the board as a short text (rooms, areas, who touches whom, notes, decisions, connectors, and the log when it is on), to paste to an assistant. The same summary and every command of the board (`ideation.create`, `ideation.addCell`, `ideation.connect`, `ideation.buildShell`…) are in the command catalogue that the assistant, Python scripts and [MCP](mcp.md) use.
