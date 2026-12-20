---
title: Design options
order: 112.5
summary: Keep alternatives of a part of the design in one project (two kitchen layouts, two massings), each view showing the one it chooses, only the primary written to IFC.
---

# Design options

A design option is an alternative of one part of the design: a kitchen laid out with an island or as a galley, a facade with two kinds of windows, two massings of an extension. Instead of saving the project as "option 1" and "option 2", you keep both in one project, see them side by side on one sheet, and decide later.

The options of one part make an **option set** ("Kitchen layout"). Only one option of a set is ever built: it is the set's **primary** option, the design as it stands. What is not in any option is the **main model**, shared by every option: the outer walls, the floors, the stairs.

## Making a set and drawing its options

**Manage → Design options…** (also in the **Project** menu) lists the project's sets. **New option set** makes one with two options, *Option 1* and *Option 2*, the first primary. Each set has its options in order: rename one in its row, **Add option**, **Duplicate option** (a new option holding a copy of every element of that one, to change from there) or **Delete option** (with its elements, asked first). The radio button makes an option the primary.

![Manage → Design options…: the Kitchen layout set with its two options, Island primary](shots/design-options-dialog.webp)

To draw an option, choose it under **Editing** in the dialog, or click the pencil on its row. While an option is edited, the status bar says so, and everything you draw goes into it: walls, doors, rooms, furniture, solids. The plans and the 3D on *Automatic* show that option. Click the cross beside the status bar's chip, or choose **Main model**, to draw the main model again.

Elements already drawn go into an option with **Move to option…** on the right-click menu of a selection, or with the **Design option** field of their properties; **Move to main model** takes them out. An element keeps its identity (its GlobalId) when it moves into or out of an option.

A door or a window follows its wall: in a wall of an option it is in that option, and it cannot be put anywhere else. In a wall of the main model it may be in any option (a new door in an existing wall).

## Options kept apart

The options of one set never meet, since only one of them is built:

- their walls do not join each other, but each joins the main model's walls it meets;
- a room in an option is bounded by the main model and by its own option's walls; a room of the main model by the main model and the primary options, so its area is the design as it stands;
- a clash test does not test an option against another option of its set.

Options of two different sets (a kitchen layout and a facade) meet as any elements do.

## What each view shows

A view shows, for each set, its **primary** option (*Automatic*, the default) or one option you choose: select the view and open the **Design options** table in its Properties, under *2D / View*. Two plans of one storey, one per option, on one sheet, is the usual way of showing a client two layouts: duplicate the plan and choose the other option in the copy.

![A plan on Automatic shows the primary option, Island](shots/design-options-plan-a.webp)

![The Design options table of a plan, set to Galley](shots/design-options-view.webp)

![The same storey with the Galley option](shots/design-options-plan-b.webp)

Making another option primary changes every view on *Automatic*, the rooms of the main model, and the IFC export at once.

## IFC and other exports

The IFC export writes the main model and each set's primary option only, so other programs receive the design as it stands. The 3D exports of the whole model (GLB, OBJ) do the same; an export made from a view follows what the view shows.
