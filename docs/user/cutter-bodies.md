---
title: Cutter bodies
order: 88
summary: A cutter is a negative body that drills, grooves or notches the other parts of its assembly, as a door cuts its wall. An adjustable shelf inserted into a cabinet drills its own shelf pin holes, and they follow the cabinet's sizes.
---

## What a cutter is

A **cutter** is a body that takes material away. It cuts the other parts of **its assembly**, which is the group it stands in (a component's instance is a group too). It cuts only the parts it reaches and never anything outside its group. A door cuts its opening in its wall the same way.

- A part can have **cutter bodies**: shelf pin holes, a groove for a back panel, a notch, a hole for a hinge cup.
- A whole Studio solid or placed part can be made a cutter, from its Properties.
- A cutter also cuts a **wall, floor, roof, column, beam or foundation** of its group, but only when you tick it under **Only**: a niche or a hole of any shape, blind or right through. The wall stays a wall, with its layers, its quantities and its plan, where the niche shows in the cut; IFC writes it as an opening in the wall. Unticked, these elements are never cut, so a cabinet grouped with its wall leaves the wall whole.
- The cut is worked out again whenever something changes. Move the cabinet, change its height or its panels' thickness, or delete the cutter, and the panels follow. The panels keep their identity (their GlobalIds).
- A cutter is drawn as a **ghost**: its orange edges, with no faces, seen through the panels it cuts in every display quality. **View → Cutters** hides the ghosts in 3D and shows them again; hidden, they still cut, and nothing is deleted. It is not counted in quantities, clashes or the model's weight, and it is not exported as an element.

## Lapin's cabinet parts

The Library has three parts and a kit, ready to use. Their sizes are indicative (the 32 mm system: holes 5 mm across and 12 mm deep, 37 mm in from the front and back edges, 32 mm apart). Change them to your own.

| Part | What it is |
|---|---|
| **Cabinet carcass** | Two sides, a bottom and a top between them, a back set between the sides. Width, depth, height, panel thickness and back thickness are parameters. |
| **Shelf pin holes** | A cutter: two rows of holes up each side of the carcass it is inserted into, from the first hole height to the last hole under the top, every hole spacing. |
| **Adjustable shelf** | A shelf on four pins between the sides, with its pin holes: the full 32 mm rows, or only its own four. |
| **Cabinet with adjustable shelf** | A kit: the carcass, placed with an adjustable shelf already inserted. |

The shelf pin holes and the adjustable shelf **follow the carcass**: their width, depth, height and panel thickness are the carcass's, so the holes are always in the sides, whatever size the cabinet is.

## A cabinet with an adjustable shelf, step by step

1. Open the project browser's **Library** tab, choose **From the libraries**, and type `shelf` in the search box (or choose the **Lapin** source).

   ![Lapin's cabinet parts in the Library](shots/cutter-library.webp)

2. Press the pin button (**Place**) on **Cabinet with adjustable shelf**. Lapin adds the carcass and the shelf to the project and puts the carcass in your hand. **R** turns it a quarter and **M** mirrors it.
3. Click in the plan (or on the ground in 3D) where the cabinet's front left corner goes. The carcass is placed with its shelf inserted, in one step. Press **Ctrl+Z** once to take both away.
4. Look at it in 3D. The pin holes go up the inside of both sides, and the shelf sits on the hole nearest its height. The holes are drilled into the sides only, never into the bottom, the top or the back.

   ![The cabinet with its adjustable shelf: the pin holes drilled into both sides](shots/cutter-cabinet.webp)

   Close up, each hole is cut into the side, with the cutter's orange ghost round it:

   ![The holes in the right side, close up](shots/cutter-holes.webp)

   ![The holes in the left side, close up](shots/cutter-holes-left.webp)

5. Select the carcass and change its **Height** (H) or its **Panel thickness** (T) in Properties. The rows of holes grow or shrink with the height and move with the inner faces of the sides. The shelf gets narrower as the sides get thicker.

   ![The same cabinet taller, with thicker panels: the holes followed](shots/cutter-cabinet-taller.webp)

6. Select the shelf (double-click the cabinet to open its group, then click the shelf). Its Properties have **Shelf height**. On full rows the shelf jumps to the nearest hole, 32 mm at a time. Turn **Full rows (32 mm system)** off to drill only the four holes under the shelf.

   ![The shelf's Properties: its Cutter section, what it cuts and what it follows](shots/cutter-properties.webp)

## Insert a shelf or pin holes into a cabinet

An insert is a part with a cutter body, or a part that follows a carcass. It goes into a cabinet the way a door goes into a wall:

1. In the Library, press **Place** on **Adjustable shelf** (or **Shelf pin holes**).
2. Click **inside** the cabinet's outline in the plan. The shelf takes the cabinet's place, turn and sizes, joins its group, and drills its holes. A click outside every cabinet places it on its own, and Lapin tells you so.

Add as many shelves as you want: each one drills its own holes. To move a shelf that is already placed into another cabinet, use **Insert into** in its Properties.

## The Cutter section in Properties

Every Studio solid and placed part has a **Cutter** section:

- **Make it a cutter** / **Cuts its assembly**: the whole object becomes a cutter, or stops being one. A part whose bodies are cutters says *Its part's cutter bodies cut its assembly*.
- **Assembly**: the group it cuts in, and how many parts the group has.
- **Cuts**: what it cuts now. **Cut by**: on a cut part, its cutters, each with a button to select it.
- **Only**: the parts of the assembly it may cut. With nothing ticked, it cuts every Studio part it reaches; a wall, floor, roof, column, beam or foundation is cut only when ticked. A cutter told to cut something outside its group says so in its warnings instead of leaving it whole silently. So does a cutter that reaches a body it cannot cut (a body that is not closed, such as a mesh with a hole in it, or a cut that fails): the body stays whole, and both its warnings and the cutter's name it. A cutter that only touches a face, with a corner or an edge (a pointed window whose apex reaches the top of a band), cuts it and leaves it closed.
- **Bodies named**: a word that the bodies it cuts must have in their name, their part's name, their material's name or their class. Lapin's pin holes cut only the bodies named *side*.
- **Follows**: the values an insert takes from its carcass.
- **Insert into**: the carcasses this insert can go into.

## Your own cutters

In the **Parts editor**, any body can be a cutter. Choose **Operation: Cutter (cuts the assembly)** when you extrude, revolve, sweep or loft it. The browser marks it *Cutter*, and the part's own volume does not count it. Steps work on it like on any body. Lapin's pin holes are a single circle extruded as a cutter, then arrayed up the side, across to the other side and to the back row.

To make an insert follow its carcass, open a parameter's **⋯** menu and turn on **Follows the assembly**. Give the parameter the same key as the carcass's parameter (W, D, H, T). When the placed part stands in a group, it takes that value from the first placed part of the group that follows nothing itself. A value you type on the placed part still wins.

Ordinary Studio solids work too. Draw a cylinder, group it with the panels it should drill, and tick **Make it a cutter**.

## In IFC

Each part a cutter cuts is written whole. Each cut becomes an **IfcOpeningElement** that voids the part (IfcRelVoidsElement), as a wall is voided by its door's opening. Its GlobalId is the same at every export. The cutter itself is not written. A shelf with pin holes is written as its board only.

## Limits

- Only Studio solids and placed parts are cut: walls, slabs and Interior's casework are not.
- Groups do not nest, so an insert joins the carcass's group instead of keeping a group of its own.
- Moving the carcass alone, inside its group, leaves the shelves where they were. Move the whole group.
- The ghost of a part that has a body of its own (the shelf's holes) cannot be hidden on its own yet: View → Cutters hides every cutter's ghost at once.
