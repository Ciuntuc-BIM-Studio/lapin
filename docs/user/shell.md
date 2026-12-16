---
title: Shell
order: 46.5
summary: Model a building's body once, by storeys, from a parametric part: each storey's footprint is cut at its plan height, follows the storeys' levels, inherits the storey below until you set a façade back or out, and builds into walls, floors and a room per storey.
---

The **shell** (*Anvelopă*) is the building's body before its rooms: one footprint per storey, cut from a parametric part at each storey's plan cut height. It is kept in the project only, never written to IFC; the walls, floors and rooms it builds are ordinary elements and are exported as usual.

This is the first part of a larger tool. What works now: the body, its storeys, setbacks and cantilevers, and building it with one room per storey. Cutting the body into rooms with knives, assigning the rooms, Adjust and styles come in the next stages; their steps are already shown, greyed out.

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

## Apply, build, cancel

- **Apply**, **Done**, <kbd>Tab</kbd> or <kbd>Esc</kbd> leave edit mode and apply what you changed in **one undo step**. The shell builds walls on its footprints, a floor on each storey and one room per storey, through the same build as the [space layout](space-layout.md). Built again, every element keeps its ID. When nothing changed since the last build, nothing is rebuilt.
- **Build** applies and builds now, and stays in edit mode.
- **Cancel** leaves without applying anything.

To come back, select any element the shell built and press <kbd>Tab</kbd>, or use the tool again.

## What is not there yet

- Knives, rooms, roles, needs, Adjust and styles: the next stages. For now each storey builds as one room. To split rooms, use the [space layout](space-layout.md).
- Only orthogonal footprints are built. A leaning side is read and reported, but that storey is not built.
- A side moves as a whole: you cannot yet move part of a side.
- Push and pull in 3D, sloped tops (attics) and double heights come later.
- The body's own sketch is edited through its parameters only. Editing it in the Parts editor comes later.

In Python, `lapin.shell.get("Shell 1")` reads the footprints per storey; see [Python scripts](python.md).
