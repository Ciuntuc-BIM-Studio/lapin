---
title: Parts
order: 87
summary: The Parts editor makes a part from sketches and bodies driven by named parameters and formulas; every object of the part follows, and the Library keeps the parts to reuse.
---

<!-- video studio-parts -->

## What a part is

A **part** is a Studio object with a definition behind it: sketches, the bodies drawn from them, the steps done to them (fillets, shells…) and **parameters** that drive all of it. A part is placed as many times as you need, and each object keeps its own parameter values. Revit calls it a family and Inventor a part with iParts; here it is one thing, edited in the **Parts editor**.

**Families are parts.** A project saved with families opens with the same objects as parts, with the same names, values and ids. **Studio → Parts…** manages them (the Families page describes it).

## Make a part, step by step

A plate with a slot and a hole, whose slot length is a parameter.

1. **Start.** In the project browser open **Library**, choose **Parts** and press **New part…**: the Parts editor window opens on the new part (see [A new part](#a-new-part-one-editor-for-every-kind)). **New in place**, beside it, opens the new part here in the project's view instead; the steps are the same in both, and the pictures below show it in place. The part starts as a box with the parameters **W** (width), **D** (depth) and **H** (height); the box is its driving body, a blue reference to make panels from (see [Panels from a driving body](#panels-from-a-driving-body)). Nothing is placed in your model: in the window the project gets the part when you press **Load into project**; in place, the part is edited on a temporary object that goes when you finish.

   ![The Parts editor on a new part: the browser on the left, Parameters on the right, the tools over the view](shots/parts-editor-empty.webp)

2. **Sketch.** Press **Sketch** on the bar, choose a plane (and, if you want, how far the sketch stands from it) and press **+ Sketch**. The camera turns square to the plane. Draw with the Draft tools on the bar: a **Rectangle**, and a **Circle** inside it.

3. **Name a dimension.** Choose a dimension tool, pick the rectangle's bottom side, press Enter and type `Slot = 400`. The part now has a parameter **Slot** of 400 mm, and the dimension is bound to it: change the parameter and the sketch follows. The name is the key used in formulas.

   ![A dimension typed as Slot = 400 in the part's sketch](shots/studio-part-sketch-named.webp)

   ![The same sketch with the dimension made: the part has a parameter Slot](shots/studio-part-sketch-named-done.webp)

4. **Finish the sketch** with **Esc** (or **Finish sketch** on its bar). You are back in the editor.

5. **Extrude.** Press **Extrude**, type a depth (`50 mm`, or a formula such as `=Slot / 8`) and press **Add**. The circle inside the outline becomes a **hole**: leave **Holes from inner outlines** on. The plate is the part now, so remove the starting box (the driving body) with the **×** on its row in the browser (a part keeps at least one body).

   ![The Extrude form: the sketch, New, the depth](shots/parts-editor-extrude.webp)

6. **Cut.** Make a second sketch on another plane, draw a rectangle, then **Extrude** it with **Operation: Cut**: it takes its shape away from the first body. **Both ways from the sketch** cuts to both sides of the sketch's plane.

   ![The Cut form, and the cut in the part](shots/parts-editor-cut.webp)

   ![The part with the cut made](shots/studio-part-cut.webp)

7. **Formulas.** In **Parameters**, press **+ Parameter** and, in the new row's **Formula** column, type `Slot / 2`. The parameter is derived: its value is worked out on every ask.

   ![Parameters: Slot, and a parameter worked out from it](shots/studio-part-params-formula.webp)

8. **Finish.** Press **Finish part** (or Tab, or Esc). The part is in the Library, ready to place.

## Special shapes

A part is not only boxes and extrusions. A sketch can have a free curve, an extrusion can lean in or turn, a sweep can climb like a stair rail, and a body can be shaped by hand like clay. All of it still follows the part's parameters.

### A free outline with Spline

A kidney-shaped table top, 40 mm thick, one of its dimensions a parameter.

1. In the Parts editor press **Sketch**, choose the plane and press **+ Sketch**. On the sketch's bar choose **Spline** (or **Draft → Spline**, or type `SPL`).
2. Click the points the curve must pass through, one after another. The curve is smooth through every point. <kbd>U</kbd> takes back the last point, <kbd>C</kbd> closes the curve into an outline (three points or more), <kbd>Enter</kbd> leaves it open.
3. Choose the dimension tool, pick two of its points and type `Span = 730`: the part has a parameter **Span**, and the dimension holds. Drag a point afterwards: the curve follows and the dimension stays.

   ![A closed spline in a part's sketch, two of its points dimensioned as Span](shots/parts-shapes-spline.webp)

4. Finish the sketch and **Extrude** it. A closed spline is an outline like any other, so it can have holes inside it.

   ![The spline extruded 40 mm: a table top](shots/parts-shapes-spline-body.webp)

A spline's points take constraints and dimensions; the curve between them does not. **Ellipse** is in the same bar: its centre and the ends of its two half axes take constraints, and the half axes take dimensions.

### Taper and twist

A square column that turns by 90 degrees over its height and gets slightly slimmer towards the top.

1. Draw the square in a sketch and press **Extrude**.
2. Type the depth, open **More** and fill **Taper (°)** and **Twist (°)**. Taper leans the sides in by that angle (a negative angle leans them out). Twist turns the section by that angle by the far end, about its middle. Both take a value or a formula such as `=A`. **Size at the end** grows or shrinks the section by the far end (`0.5`: half as big). **Turns about u** and **Turns about v** give the point it turns and grows about, on the sketch: `0` and `0` turns a wedge drawn off the origin round it, a helicoid ramp winding round a newel. Leave both empty to turn about the middle of the outline. A twist is made as finely as every curve in Lapin, by how far its corners go round; **Twist steps** sets the number of steps yourself (fewer for a lighter model).

   ![Extrude with Taper and Twist under More](shots/parts-shapes-twist-form.webp)

3. Press **Add**.

   ![The twisted column](shots/parts-shapes-twist.webp)

### A spiral handrail

A circle that climbs, with a round rail along it.

1. Sketch a circle on the top plane for the path, and another sketch on the front plane with a small circle where the path starts (the rail's section).
2. Press **Sweep**, choose the small circle as **Sketch** and the big one as **Path sketch**.
3. Under **More** type **Rise** `=H` (how far the path climbs) and **Turns** `3`. A circle that rises is a spiral. **Twist** turns the section along the path and **Size at the end** makes it bigger or smaller by the end. **Path: Points in space** takes a path given as points instead of a sketch.

   ![Sweep with Rise and Turns under More](shots/parts-shapes-spiral-form.webp)

   ![The part placed in the model: a spiral rail](shots/parts-shapes-spiral.webp)

### Lofts: ruled surfaces, corner to corner

A straight **Loft** runs each point of a profile straight to its own on the next. A side whose corners do not lie on one plane is a warped, ruled face (a hyperbolic paraboloid between two lines leaning across each other), and Lapin lays it in pieces as fine as every curve is made, so it follows the surface; flat sides stay as they are.

- **Profiles matched**, under the loft's sketches, says how the profiles are lined up. **Corner to corner** joins corner 1 of each profile to corner 1 of the next, and so on, as they are drawn: every profile needs as many corners, drawn the same way round. Two equal polygons, the top one turned, make a ruled hyperboloid this way, and thin bands leaning across each other (a hyperbolic paraboloid, a roof of many bands) come out as drawn. **By length** makes the profiles' points meet at the same share of each outline's length, counted from where a line east of its middle crosses it, for profiles of different corners. **Auto**, the default, is corner to corner when every profile has as many corners drawn the same way round, and by length otherwise (and for a smooth loft through three profiles or more, so it stays its exact surface). A project saved by an older Lapin keeps its lofts as they were: they open set to **By length**.
- A profile written in the part's definition (`profiles: [{points, plane, offset}]`) stands at the body's own offset plus its `offset`: its offset is from the body's, not from the part's origin. So is a profile sketch's.
- The profiles go one after another along the loft. A loft whose profiles cross each other or fold back over one another is refused, and Lapin says at which profile, rather than building it open.

### A free-form body

A cushion that stays as wide and deep as the part says, raised in the middle.

1. Press **Free form**. **Start from** a **Box** (also a **Cylinder**, a **Plane** with a thickness, or **A solid of the model**). The sizes start as `=W`, `=D` and `=H`: the body follows the part's width, depth and height. Here the height is `=H / 6`.

   ![The Free form form](shots/parts-shapes-free-form.webp)

2. Press **Add and shape**. The cage opens over the body, as for a SubD solid (the Studio page tells the cage's tools). Pick a point.
3. In the bar's **X**, **Y** and **Z** type a length or a formula of the parameters: `=H / 2` in **Z** lifts the middle of the top to half the height, whatever the part's size. The smooth body follows its cage loosely: a point moved alone moves the surface under it by less than half as much, so move it well past where you want the surface (or move several points together) for a shape that shows. A coordinate held by a formula says so and is not moved by dragging. **Symmetry** shapes one half and the other follows; **Level** says how smooth the body is; **Thickness** gives an open surface a body.

   ![The cage of a cushion, its top point held by =H / 2](shots/parts-shapes-free-cage.webp)

4. Press **Done**. Change **Width** in Parameters, or the width of one placed object: the whole shape stretches, the held point stays at its formula. **Edit shape** under the body in the browser goes back to the cage.

   ![The same cushion placed twice, one of them 1.6 m wide](shots/parts-shapes-free-wide.webp)

The **Make a part** button on a SubD solid's card (Studio page) does the same from a body you already shaped in the model.

### Round bodies: Sphere and Torus

A bulb, a bauble, a wreath: **Sphere** and **Torus** in the editor's tools add a round body with no sketch. A sphere has its **Radius**; a torus its **Ring radius** (to the middle of its tube), its **Tube radius** and its **Axis** (upright: lying flat, or along x or y: standing). **Centre x**, **y** and **z** place it from the part's origin. Each number takes a length or a formula of the parameters (`=R`), and the body joins, cuts or intersects the others as any body does. Both are as fine as every other curve of the model, and closed.

## The Parts editor

A part is edited in one of two ways:

- **Edit part** opens it in the **Parts editor window**, apart from the project (next section). It is in **Studio → Parts**, in a placed part's Properties, on the part's card in the Library and in the Parts dialog.
- **Edit in place** edits it here, in the project's view, with the model around it. Select a Studio solid or a placed part in 3D and press **Tab**, **double-click** it, or use **Edit in place** in **Studio → Parts** or in its Properties. **New in place** in the Library opens a new part this way, with no object chosen.

The editor is the same in both, with the same tools; what differs is where the changes go. In place, every change goes straight into the project. In the window, the project does not change until you press **Load into project**.

![A table in the model, selected](shots/studio-part-model.webp)

![The Parts editor: the browser on the left, the tools and the part over the view, Parameters on the right](shots/studio-part-edit.webp)

- The **browser** takes the project browser's place on the left (next section).
- **Parameters** take the properties' place on the right: **Name | Value | Formula**, as Revit's Family Types.
- The **bar** over the 3D view has the part's name (rename it there), **Show model**, **Save to library** and **Finish part**, and under them the tools.

The rest of the model fades and cannot be selected, but you can snap to it; **Show model** turns it off altogether (it starts off for a part opened from the Library). Every change is one undo step. To leave, press **Finish part**, **Tab** or **Esc**. Tab does nothing special while a text field has the focus, while a dialog is open or while a tool is running.

### The Parts editor window

**Edit part** opens the part in a window of its own (in the browser, a tab of its own). The window holds only the part: one object of it at the origin, on a level called **Ref. Level**, with the values of the object you opened it from. Your walls, rooms and other objects are not there, and nothing you do in the window reaches the project until you load it. The window has its own undo, so undoing there never undoes the project's work, and its own recovery: if the app stops, the part's unloaded changes are kept.

![The Parts editor window: the part alone, the browser on the left, Parameters on the right, Load into project in the bar](shots/parts-window.webp)

The bar over the view says whether the part has **Changes not loaded into the project**. Its buttons:

- **Load into project** puts the part into the project: every placed object of it follows and keeps its id, in one undo step of the project. The window stays open for more changes.
- **Load and close** does the same, then closes the window.
- **Save to library** keeps the part on this computer as a `.lapinpart` file, which the **Library** offers in every project. It does not change the project.
- **Close** closes the window. If the part has changes neither loaded nor saved, it asks first: **Load into project**, **Save to library**, **Discard** (the changes are lost) or **Cancel**.

![Back in the project after Load into project: both desks have the new height](shots/parts-window-loaded.webp)

#### What Load into project does to the placed objects

The part is found in the project by its identity, not its name: a part renamed in the window still updates its own placed objects. Each placed object keeps its own values and its size, and follows what you did in the window:

- a parameter **renamed** carries each object's own value to the new name (*Renamed: Depth → D, 14 values followed*);
- a parameter **removed** drops the objects' own values of it, and so does one made a formula or a type parameter;
- a size **renamed** follows to the objects that name it; a size **removed** lets them go back to the part's defaults (their own values kept);
- a value outside a parameter's new minimum or maximum is kept, not clamped, and listed; an object that would not build with its values is listed with the reason.

The materials, wall types and layer sets the part names (its members' types, its bodies' materials) go back into the project without copies: the project's own are used when they are the same. One the project has under the same name but made otherwise is listed, and you choose: **Keep the project's** (the default) or **Bring the part's as a copy** (it comes in as *Oak (2)*, and the part uses that one).

When anything would be lost, or a resource needs a choice, **Load into project** first shows what it will do: how many placed objects change, the values followed and dropped, the sizes renamed or removed and the objects that would not build. **Load into project** goes on, **Cancel** changes nothing. With nothing lost it loads at once. Afterwards the project's window says what was loaded.

![Load into project's report: a parameter renamed, one removed and a size removed, before loading](shots/parts-window-report.webp)

If the part was changed in the project meanwhile (edited in place, or loaded from another window), **Load into project** asks what to do: **Overwrite** the project's part with this one, **Load as a new part** (the project's part stays as it is, and this one comes in beside it under a free name), or **Cancel**; the same report shows what overwriting would do. If the part was deleted from the project, it offers to load it as a new part.

![Load into project, when the project's part was changed meanwhile: Overwrite, Load as a new part or Cancel](shots/parts-window-conflict.webp)

Opening a part that already has a window brings that window to the front. The window needs the desktop app, or a browser on an engine running on your computer; in the web edition, and for a guest of a shared session, **Edit part** opens the part in place. While a part's window is open, the project's window shows a chip for it beside the tabs (a dot when it has changes not loaded); a click brings the window forward. **Ctrl+S** (Cmd+S) in the part's window is **Save to library**, and on a Mac the menu bar is the window's in front, so Cmd+Z undoes the part there, never the project. If the app stopped with a part's changes neither loaded nor saved, the start screen lists it under **Unsaved work** (**Part: Desk**): **Recover** opens its window again with its changes, the trash button throws them away.

#### A new part: one editor for every kind

**New part…** (in the Library's **Parts**, in **Studio → Parts** and in the Parts dialog) opens the Parts editor window on a new part: a box with **W**, **D** and **H**, as above. There are no templates to choose from and nothing to set up first: the editor has every tool (sketches, bodies, steps, panels, free forms, members, parameters) whatever the part is, a table, a column, a lamp or a door. The project has nothing of the new part until you press **Load into project**, which adds it; after that, each **Load into project** updates that same part. A part you want to start from is a part in the library: **Duplicate** it.

What the part is, you choose in **Parameters** with nothing selected: its **IFC class**, its **predefined type** (the list of its class's types in IFC, **None** to leave it out) and, below them, its **category**, which follows the class (Furniture, Columns, Doors…: what Visibility / Graphics and the drawings' line styles go by). Each change is one undo step of the part, and reaches every placed object of it when you load it into the project; the IFC export writes each of them with that class and predefined type.

![A new part in the Parts editor window: no template, every tool; with nothing selected, Parameters has the part's class](shots/parts-window-new.webp)

![The part's class in Parameters: a door, a gate, in the Doors category; hosted placing comes in a later stage](shots/parts-window-class.webp)

A door or a window sits in a wall, and a basin or a lamp often hangs on one: for those classes Parameters says that placing the part in a host comes in a later stage. For now such a part is placed free, where you put it, and cuts nothing. Lapin's own doors and windows (the **Door** and **Window** tools) are not parts and stay as they are.

In the web edition, and for a guest of a shared session, **New part…** makes the part in the project and opens it in place.

#### A part with no project

A part does not need a project. On the start screen, **Open part…** opens a `.lapinpart` file (or an older `.lapinfamily`) in the Parts editor window, and **New part** makes a new one there; **File → Open…** takes a part file too, and on the desktop a double click on a `.lapinpart` in your file manager opens it in Lapin the same way. The start screen, or the project open in the main window, stays as it is: a part never replaces the project.

![The start screen: Open part… and New part, beside the projects' buttons](shots/parts-start.webp)

In the window the part is edited as any other, with its own undo and recovery. The bar has **Save**: it writes the part back to the file it came from (the first time, for a part with no file yet, it is **Save as…** and asks where; in a browser the file is a download). **Ctrl+S** (Cmd+S) saves the file too, for a part that has one; for a part opened from a project it is still **Save to library**. **Save to library** keeps a copy in the Library, as before.

![A part opened from its file, with no project behind it: the part's own tabs only, its reference planes named](shots/parts-window-file.webp)

While no project is open, **Load into project** waits: the bar says *No project open*. Open or start a project in the main window (the start screen's buttons, **File → Open…**) and the button comes on: it loads the part into that project, found there by its identity (a part renamed since still updates its own placed objects), else by its name, else as a new part, with the same report and choices as above. A part opened from one project and loaded after another was opened goes into the new one the same way. On closing, a part with unsaved changes asks **Save** (or **Save to library**), **Discard** or **Cancel**, and **Load into project** while a project is open.

The window's ribbon has the part's tabs only: **Draft** and **Studio**, the tabs whose tools make a part's members (**Architecture**, **Interior**, **Structure**), **Annotate**, **View** and **Manage**. The project's own tabs (**Site**, **MEP**, **Construction**, **Render**, steel, timber and rebar) are not there. The reference planes' names in the 3D view keep the same size on screen at any zoom.

In the web edition a part file opened this way comes into the project (a new one, when none is open) and opens in place, as **Edit part** does there.

#### Views and reference planes

The part's window opens with the views of a family editor, listed at the top of its browser: **Ref. Level** (the plan of the part's level), **Front**, **Right**, **Back**, **Left** (elevations on the part's own origin) and **{3D}**. Each shows the part's **reference planes** as dashed lines with their names: the three origin planes (**Ref. Level**, **Center (Front/Back)**, **Center (Left/Right)**), which stay where they are, and the planes you add.

![The part's reference planes in the Front elevation: a dimension between two of them labelled W](shots/parts-window-planes.webp)

Under **Reference planes** in the browser, **+ Plane** adds one, parallel to the level (xy), the front (xz) or a side (yz), at a distance you type. Each plane can be renamed, moved (its distance, measured from its origin plane or from another parallel plane you choose), **locked** (it does not move) or removed (not while a sketch or body stands on it). In the views, a plane is picked, dragged, pinned (locked) and renamed as any reference plane.

**Label** (the tag button) binds the dimension from the plane it is measured from to the plane to a parameter, as in Revit: pick one of the part's lengths, or type a new name and **Make** (the parameter is made with the distance now). From then on the plane stands where the parameter puts it, the dimension is drawn in the views labelled with the parameter, and changing the parameter in **Parameters** moves the plane and everything sketched on it. A labelled plane is not moved by hand; the **×** beside its label takes the label off and leaves the plane where it is.

A new sketch (**+ Sketch**) may be put on one of these planes instead of an origin plane: it is drawn on the plane and moves with it. A part's planes go with it into the project and into its `.lapinpart` file; a part made before has none and stays as it was.

#### Family Types and Flex

**Family Types…** in the window's bar opens the part's sizes side by side, as Revit's Family Types dialog: a row for each parameter, a column for the part's **Defaults** and one for each size. A size's cell holds the value it sets; an empty one takes the Defaults' value, shown faint. A formula's row shows its formula and, in every column, the value it works out to for that size: it is read, not typed. A type parameter (one value for the whole part) is set in the Defaults column only. In a size's head, the pencil renames it (or a double click on its name), the copy button duplicates it (**Large 2**, with the same values), the bin deletes it; **Add size** adds an empty one. Each change is one undo step of the part, undone with Ctrl+Z in the window.

![Family Types: the part's sizes as columns, the Test column on the left, a formula's row worked out for each size](shots/parts-window-types.webp)

The **Test** column is **Flex** in the window: the values the part is shown with there. Its select chooses the size it takes (or the Defaults), and its cells take values of its own; the part is rebuilt at once in every view. A value that does not give a part is refused and said under the table, with the engine's reason: a value outside a parameter's minimum or maximum, a body that no longer builds, or a labelled reference plane driven onto or past another (*With these values the plane „Right” crosses „Left”…*). **Reset** puts the test values back to the part's defaults. The test values stay in the window: they are not the part, and Load into project does not take them.

**Flex all sizes** builds the part once with each size, on a copy, and marks each column **OK** or **Does not build**, listing each that fails with its reason; nothing is changed. An edit of the part that would break a size or a placed part is refused as before, naming it; a size that already did not build (as a file may bring one) no longer holds up other edits, so the sizes Flex all sizes lists can be put right one at a time.

![Flex all sizes: each size marked OK or Does not build, the one that fails listed with its reason](shots/parts-window-flex-all.webp)

The sizes go with the part: **Save to library** keeps them in its `.lapinpart`, and **Load into project** puts them into the project's part, where every placed object keeps the size it names.

### The tools

| Tool | What it does |
|---|---|
| **Sketch** | A sketch on a plane of the part's origin, with an optional offset (a length or `=formula`). |
| **Extrude**, **Revolve**, **Sweep**, **Loft** | A body from a sketch: along a depth (or both ways), around an axis by an angle, along a path sketch, or through several sketches. Each has **Operation**: **New**, **Join** (unite it with the body before it, or the one you choose), **Cut** (take it away from them) or **Intersect** (keep only what it shares with it). **Holes from inner outlines** turns every closed outline inside the body's own into a hole, also one drawn later. A body may have its own **Material**. |
| **Fillet**, **Chamfer**, **Push/Pull**, **Shell**, **Mirror**, **Array** | Studio's 3D tools. In the Parts editor what they make is a **step of the part**, so every object of the part has it and it follows the parameters. |
| **Sphere**, **Torus** | A round body with no sketch: its radius (a torus' ring and tube radii and axis) and its centre, each a length or `=formula`. See [Round bodies](#round-bodies-sphere-and-torus). |
| **Panel from face**, **Vertical panel**, **Horizontal panel**, **Frontal panel** | Panels made from the faces of the driving body: see [Panels from a driving body](#panels-from-a-driving-body). |

Depth, angle and offsets accept a value in the project's unit or a formula of the parameters, with or without the leading `=` (`=W / 2` and `W / 2` are the same); so do the corners of a part written by hand or by a script.

**The same commands as in the model.** EXTRUDE, REVOLVE, SWEEP and LOFT, typed or from the Studio tab, ask in the Parts editor what they ask in the model, and make a body of the part. Open a sketch of the part, draw the closed profile, and run the command: pick the profile, then type the depth (or pick the axis, the path, the other sketches). The sketch is finished for you and the body added, in one undo step. With no sketch open, the command asks for one of the part's sketches by its name (**S1**, **S2**…). Type **NEW**, **J** (**Join**), **CUT** or **INT** (**Intersect**) at any prompt to choose the operation; it starts as New. A revolution may turn about the sketch's own **U** or **V** axis, a sweep run along another sketch of the part, and a loft go through the part's other sketches in order. The Booleans do the same to the part's bodies: click a body in the 3D view, then **SUBTRACT**, **UNION** or **INTERSECT** (or **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) makes it cut, join or intersect the body before it, as a solid does in the model. A body is the same size whichever way it was made.

**One body from several.** A body that a later body intersects (a column's section turned one way and the other, the two kept only where they overlap) cannot simply be joined to the one before it: the intersection would then cut that one too. **UNION** on such a body adds a **Union** step of the part instead, after all the bodies are made, and the bodies come out as one closed body; more bodies united with the same one go into the same step. A union step names the bodies it unites, or all the part's bodies when it names none; the first one named keeps its material.

![The Parts editor: a profile drawn on the part's sketch, EXTRUDE on the command line with its New/Join/Cut/Intersect keywords](shots/parts-editor-commands.webp)

**Several regions of the sketch.** One sketch may hold the lines of several bodies, as in Inventor: draw it once, then make each body from the regions it needs. At the first prompt of EXTRUDE, REVOLVE, SWEEP or LOFT type **RE** (**REgions**) and click inside the regions: Shift or Ctrl+click adds one or takes a picked one off, Ctrl+Shift+click only takes off, **U** takes off the last and **C** clears. Regions that touch become one outline; a region inside another stays a hole unless you pick it too. Enter goes on to the depth (or the axis and the angle, the path, the loft's other sketches), where **NEW**, **J**, **CUT**, **INT** or **EACH** (**A solid each**: a body for each separate outline, for EXTRUDE and REVOLVE) chooses what they make; a sweep and a loft take the regions picked, merged, as their profile; Join, Cut and Intersect act on the body before, as the part's other bodies do. The body remembers its regions by the sketch's lines round them, not by their outlines: change a dimension of the sketch and the body follows. When a change leaves a region with no lines closing round it, the body is not built and the part's Problems name it, so nothing changes without your knowing; pick its regions again.

![A part's sketch with the regions picked filled, on the command line EXTRUDE's REgions](shots/part-regions-pick.webp)

### The browser

![The browser: origin, bodies with their sketches, steps](shots/studio-part-tree.webp)

- **Origin**: the part's three planes, top (xy), front (xz) and right (yz). Point at one to see it in 3D, or click it to keep it shown.
- **Bodies**, in order, each with its sketch under it. The buttons of a body change it (operation, depth, material, name), move it earlier or later or remove it. A body made only when a condition holds shows it (*made when HasShelf*) and is greyed while it is off. Click a sketch to draw in it again; beside it are its offset, rename and remove. Click a body's name, or the body itself in the 3D view, to select it alone: it lights up in the view and its row is marked; click it again to go back to the whole part. (In a plan or a section the part is one drawing: bodies are picked in 3D or in the browser.)
- **Steps**: what the 3D tools did. Switch one off or on, move or remove it; its numbers are edited in its row.
- **Elements**: what the part holds (below).

## Parameters

![Parameters: groups, a value, a derived parameter with its formula](shots/studio-part-params.webp)

Each row has a **Name** (the label and, beside it, the key used in formulas), a **Value** and a **Formula**.

- **Value** is the part's own value, which every object starts from. Type a number (a length in the project's unit, or with one: `1600`, `1.6m`).
- **Formula** makes the parameter **derived**: type a formula of the other parameters (`W / 2`) and the value is worked out on every ask, never stored. Empty the formula to take it away.
- `Slot = 400` typed in a sketch's dimension makes the parameter and binds the dimension to it, as in the steps above.
- The **⋯** menu of a row opens the rest: **Instance** (each object may have its own value) or type (the part's value for all), **Published** (shown in the object's Properties in the model), **Measure as** (below), the key, label, description, group, minimum and maximum, kind and unit, **Move up**, **Move down** and **Delete**. The engine refuses a **Delete** while a formula or a dimension still uses the parameter, and says where.
- **+ Parameter** adds one of the kind beside it: length, number, angle, yes/no, text or whole number. The **IFC class** above the rows is what the part is in IFC, with its **predefined type** and its **category** (see [A new part](#a-new-part-one-editor-for-every-kind)); changing them reaches the objects already placed. A part placed with a class (a window, say) is that class everywhere: in schedules and filters, the standard property sets it offers (Pset_WindowCommon), the assistant's and the MCP connection's lists, and the IFC export. A placed part is drawn as copies of one body, so the cut order leaves it whole: a wall, a column, a floor or a part classed as a roof that stands in it does not cut it, and every copy stays the same body (only a cutter or an opening of its own takes something from it). To have the elements ranked over it cut it, tick **Cut by elements ranked over it** in a copy's properties, **Copies cut by elements ranked over them** on its part type, or **Cut placed parts** in **Manage → Project settings… → Cut order** for every part; a copy's own setting comes first, then its type's, then the project's. A project made before keeps its parts cut, as it drew them, with **Cut placed parts** on. A copy so cut is a body of its own, says in its properties which elements cut it, and stays closed: a cut that would leave it open is not made, and it says so. A placed part standing in a wall's opening is not cut by the wall even then: an opening is empty, so only the wall around it cuts what it reaches. One that the cut order cuts away whole says so in its properties.

**The values of one object** are not edited here: select the object in the model and set them in Properties (next section). When the object being edited has a value of its own, its row says *here* and the value, with an × to let it follow the part again.

### Sizes

A **size** is a named set of values (Revit's family types, Inventor's iPart rows). Above the rows, **Size** chooses what the Value column shows and edits: **Defaults** (the part's own values) or a size, whose values the column then edits. **+** adds a size, starting from the current values, and the pencil and the bin rename and delete it. The table button shows every size's values side by side, to edit them there. A placed object picks its size with the **Size** select in its Properties (and in the bar while placing); it takes the size's values, and values of its own go over the size's.

## Flex

**Flex** (the switch at the top of Parameters) lets you try values without changing the part. While it is on, changing a value only asks the engine for a **preview**: the part with those values is drawn as a dashed **ghost** over the part in 3D, with its **volume** under the table. A value that does not give a part (a depth that is not positive, a formula that fails) shows the engine's reason instead of a ghost.

**Keep** makes the flexed values the part's new defaults, in one undo step. **Put back** forgets them; turning Flex off, does the same.

![Flex: Width changed to 2 m, the ghost drawn dashed over the table, the volume under the table](shots/studio-part-flex.webp)


## In the model: the published parameters

Back in the model, a placed part's Properties show **only its published parameters**. An instance parameter is a field to edit for this object (an empty field is the part's value); a type parameter is read-only, with a *type* badge; a derived one is read-only with a *formula* badge and its formula on hover. **Edit part** and **Edit in place (Tab)**, in the **Part** section at the head of Properties, go into the editor, where the rest is set up. With several objects of a part selected, a value is set on all of them. If the part has sizes, a **Size** select there picks one for the object.

## A part's values in schedules, filters and the estimate

A placed part's **published parameters**, derived ones too, are fields of the element, named by their keys: a field schedule's column **L** lists each placed part's length, **N** its derived count of posts, a formula column `= L * N` works them out, a filter's rule *L is greater than 10* takes the longer ones, and a tag or live text writes `{L}` (in the project's unit). They are worked out on every ask from the part and the object's own values, so a schedule follows a value you change at once; nothing is stored on the element. In the field picker they are among **Its parameters**, in the set `Lapin_PartParameters` (`Lapin_PartParameters.L` names one when another field has the same name). An unpublished parameter is no field.

A parameter marked **Measure as** in its row menu is also a **quantity** of the placed part, in Lapin's own set `Lapin_PartQuantities` (`Lapin_PartQuantities.L` in a schedule, the quantities' group in the field picker). The estimate's articles on the part (**Construction → Map articles…**, the part is a type like any other) read it first: a fence part whose **L** is marked Length, priced by an article in metres, costs 20 m for a fence of L = 20 m, not its volume; a whole number **N** marked Count, priced by the piece, gives N pieces per placed part. An article by a measure the part has not marked reads the part's body as before (its volume, its surface). IFC export writes the marked parameters as the element's `Lapin_PartQuantities` quantity set, beside its base quantities.


## The Library's parts

The browser's **Library** tab (it was called Catalog) lists the parts under the **Parts** chip, each as a card with a small picture of the part.

![The Library's parts: the project's parts as cards](shots/parts-library.webp)

- **New part…** makes one and opens it in the Parts editor window; **New in place** opens it here, in the project's view.
- On a card: **Place** (also a click on the card) puts it in hand to place, **Edit part** edits it in the Parts editor window, **Duplicate** makes a copy to change, and **Save to library** keeps it on this computer as a `.lapinpart` file. **Delete** takes the part out of the project; a part in use (objects of it, or a device type drawn with it) asks for another part to take its place, and its objects keep their ids. **Purge unused**, beside **New part**, deletes at once every part nothing uses. Each is one undo step.
- Under **From the libraries**, the kept parts (and those of the firm's folders and of extensions) have the same picture and a **Place** button: the part is added to the project and put in hand at once.

A part nobody placed is edited on a **temporary object**, which goes when the editor closes; the part stays.

## Grain, part type and the part list

A part's bodies are its **boards** when you make furniture: a carcass's sides, bottom, top and back. Each board has a **grain** and a **part type**, and the part list counts them.

- **Grain**: which way the wood's grain runs on the board. **Along the longest side** is what every board has until you set something else. **Vertical** runs up a standing board and front to back on a lying one (a shelf, a top); **Horizontal** runs across a standing board and across the cabinet on a lying one; a **Drawn direction** is three numbers in the part's own axes (x, y, z), laid on each board's face.
- **Part type**: a word for what the board is (Carcass side, Shelf, Back, Door, Drawer front…). Lapin suggests a few; any word of yours is kept.

Set them for one board in the Parts editor: the body's form has **Grain** and **Part type**, so every placed copy of the part has them. Set them for a placed part (or any Studio solid) in its **Board** section in Properties: its grain there goes for all its boards and wins over its part's. The section also lists its boards as Lapin measures them, length along the grain × width × thickness. A board with a grain set shows its material's texture laid along it in 3D; a board with none is drawn as it always was.

![The Board section of a cabinet carcass: its grain vertical, its part type, its five boards measured](shots/woodworking-board.webp)

### Rotate grain: turn a board's grain with a click

**Studio → Parts → Rotate grain** (also **Interior → Boards → Rotate grain**, or type **GRAIN** on the command line) turns a board's grain by 90° with one click:

1. Start the tool and move over a board in the 3D view. Its face lights up with an arrow along its grain now, and beside the cursor what a click makes of it (*Left side: Longest side → Horizontal*).
2. Click. The grain turns a quarter: **Vertical** becomes **Horizontal** and back; **Along the longest side** becomes the direction across it; a drawn direction turns square to itself on the board's face. The texture in 3D follows at once, and the part list measures the board's new length and width the next time it is shown.
3. Click more boards, or the same one again. Each click is one undo step. **Esc** leaves the tool.

On a placed part with several boards (a carcass, a kit), only the board you click turns: the others keep their grain. To turn many boards at once, select them first and click one of them, or select them and type **GRAIN**: every board of every selected part turns. Choosing a grain in the **Board** section sets it for the whole part again and replaces the turns made board by board.

![Rotate grain over a carcass's side: its grain arrow and what a click makes of it](shots/rotate-grain-hover.webp)

![The Board section after one click: the left side 560 long, its grain across](shots/rotate-grain-board.webp)

**Studio → Parts → Part list** (and **Interior → Part list**) makes a schedule of every board of the placed parts, and of the Studio solids that are furniture or have a grain or part type of their own: its assembly (the group it stands in), part, board, part type, material, length along the grain, width and thickness in millimetres, grain, and how many. Equal boards are one row with their count, as the casework's cut list has them. The sizes are measured on each board as it is built, so a thicker panel or a board cut by a cutter lists its real size. Export it to CSV or XLSX as any schedule.

![The part list: two carcasses, one with thicker panels, their boards grouped](shots/woodworking-part-list.webp)

To send the boards to a CNC program, export them as STEP by property: see [STEP by property](import-export.md#step-by-property).

## Panels from a driving body

Furniture is quicker to build around a volume than board by board. A **driving body** is that volume: a reference the part is built round, never a body of the part itself. It has no material, volume, quantities, IFC or place in the part list; it is drawn as a blue outline (blue also while its part is selected), with a **triangle on its front face pointing up** so you always see which side is the front (the part's −Y) and which way is up. A new part's box is its driving body; to make any body one, or to make the box a solid again, change its **Operation** to **Driving body (reference)** or back to **New**.

![A new carcass part in the Parts editor: its driving box in blue, the triangle on its front](shots/studio-panels-driving.webp)

Its faces are where **panels** come from. The panel tools are at the end of the Parts editor's tools (and in **Studio → Parts → Panels**):

| Tool | What you click, then what you set |
|---|---|
| **Panel from face** | Any face of the driving body. The panel is previewed as a dashed outline on it; drag or type its **thickness**: positive goes in, negative stands outside the face. The chip's **Centred** centres it on the face. |
| **Vertical panel** | The driving body's left or right face. The plane moves in from it as you drag; type the **shift** (`300`) and press Enter: a divider stands there. |
| **Horizontal panel** | Its bottom or top face: a shelf, the shift up or down from it. |
| **Frontal panel** | Its front or back face: a back or a front set in. |

You click through the blue outline: Lapin finds the face of the driving body under the cursor, even behind panels already made. The vertical, horizontal and frontal panels are 18 mm thick, or as thick as the part's **T** (or **Thickness**) parameter when it has one.

A panel **stops at the panels made before it** that it meets: make the sides first, then the bottom and top go between them, and a back between all four. That is the corner joint, a butt joint where the earlier panel runs past.

![A carcass dressed with sides, bottom, top, a back set in 10 mm and a divider](shots/studio-panels-carcass.webp)

Change a panel with the pencil on its row in the browser:

- **Thickness**, and how it **Stands**: inside the face, centred on it, or outside it (a door).
- **Shift**: how far in from its face it stands (`10 mm` for a back set in; negative goes out).
- **Stops at**: the panels it butts into. To flip a joint, untick the side here and tick this panel on the side's form. At any angle the end lies on the other panel's face through the whole thickness, and the panel that runs past closes the corner, at a sloped corner or an inner (concave) one too.
- **Mitre with**: the panels it meets in a mitre: both are cut on the plane halfway between them, at any angle and with different thicknesses. Ticking it sets the mitre on both panels at once (one undo step) and drops their butt joint.
- **Edges set in**: left, right, front, back, bottom, top, each a length or `=formula` (a shelf `20 mm` back from the front).
- **Active**: off, the panel is left out of the part, its lists and IFC; **Made when** takes a formula of the parameters (`HasShelf`), so one part can be a cabinet or a drawer box.
- **Grain along**: the edge of the panel its grain runs along (its left, right, front, back, bottom or top edge). It stays on that edge when the part's sizes change, the wood texture follows it, and the part list measures the panel's length along it. In the part list's **Grain** column the panel reads *Along its bottom edge* (or whichever edge you chose). Empty: the grain as set on any board (Rotate grain, the **Board** section).
- **Material** and the name. The part type is set as on any board.

**Panel grain** (with the panel tools) picks the grain's edge in 3D: move over a panel of a placed part, a thick amber arrow on a dark rim runs along the edge nearest the cursor, drawn over everything so it shows on any panel colour; click to make the grain run along it. Each click is one undo step; **Esc** leaves the tool.

![A panel's form: its thickness, shift, the panels it stops at and its edges set in](shots/studio-panels-form.webp)

Every number can be a formula, and every panel is worked out again from the driving body, so changing **W**, **D** or **H** (or a placed copy's values) moves every panel with it. If the face a panel was made from is gone (the driving outline lost a side), the rest of the part is still built and the panel is named under the part's problems: pick another face for it or remove it. A driving body with panels made from it cannot be removed; switch it off or remove its panels first. Panels are real boards: they have material, IFC, quantities, a grain, and they are on the part list.

## Constrain part: a part's own sketches


A part whose bodies are written as corners (`[W, D]`, `[W - L, L]`…) can be turned into one with **sketches of its own**. In the browser, press **Constrain part** under Bodies. Each body's outline becomes a sketch on its plane, each corner held by horizontal and vertical dimensions that carry the same formulas, so the part keeps exactly the shape and volume it had. The browser then lists those sketches, with how free each one is, and the button goes away. It is one undo step.

![The browser after Constrain part: the sketches of the part, each fully constrained](shots/studio-part-constrained.webp)


## Editing a part's sketch

A part's sketch opens on the **same sketch canvas as every other sketch in Lapin**:

- the 3D camera turns to look straight at the sketch's plane, and goes back when you leave;
- the rest of the part stays faded, and the sketch is drawn on its plane: its shapes coloured by how free they are (blue free, dark fully held, red in conflict), its constraint glyphs and its dimensions;
- the bar at the foot of the view, one row over the tool's prompt, tells how many **degrees of freedom** the sketch still has and holds the Draft tools, **Finish sketch** and **Cancel**; what does not fit in the row (the constraint tools, the sketch's name, **Open in 2D**) is under its **⋯** button;
- the sketch is the **part's**, so every object of it follows when you finish. It is shown with the part's **default** values: when this object has values of its own, a note says *Editing the part: values shown are its defaults*.

![A part's sketch on the sketch canvas: the camera square to its plane, the shapes, the glyphs and the bar](shots/studio-part-sketch.webp)

- **Draw and edit** with Draft's commands: **Line**, **Polyline**, **Spline**, **Rectangle**, **Circle**, **Arc**, **Ellipse**, **Offset**, **Trim**, **Extend**, **Fillet**, **Chamfer**, **Erase**, and Move, Copy, Rotate, Mirror. A point placed on an existing one stays **coincident** with it (hold Ctrl to place it free). A part's sketch takes lines, polylines, splines, circles, arcs and ellipses: a hatch, a text or a construction line is refused when you finish.
- **Constraints**: the same tools as in a plan's sketch. Double-click a dimension to change its value, or type `=` and a formula of the parameters (`=W - 2*L`), or `Name = value` to make a parameter. See [Sketch constraints](sketch-constraints.md).
- **Open in 2D** shows the same sketch flat; **Back to 3D** returns.

![A line drawn with Draft's Line on the part's sketch](shots/studio-part-sketch-line.webp)

**Finish sketch** (or **Esc** with no command running) writes the sketch into the part in **one undo step**: every object of the part follows, and the shapes already there keep their identity. If the sketch cannot be kept (it does not solve, a body loses its outline) Lapin says why and the sketch stays open. **Cancel** drops what was drawn.

## Elements a part holds

A part can hold **native elements**: walls, slabs, furniture, MEP equipment and whatever else stands on a storey. Make a bench, put the wall behind it into the part, and every object of the part has its own wall.

1. Place an object of the part and draw or place the elements next to it, on the same storey.
2. Select the placed part together with the elements and choose **Studio → Add to part**. Without a placed part and other elements selected, a notice says what to select.
3. The elements are the part's now: every other object of the part gets its own copy, placed the way the part is.

![A bench with a wall behind it, the second object turned and wider](shots/part-members-3d.webp)

**Editing.** Open the Parts editor (**Edit part**, or **Tab** in place) and the elements can be picked and edited there, with any command: change the wall's thickness, move it, give it a type. The change is written back to the part and reaches every placed part. Outside the editor, a click on an element of a part picks the part; its Properties say which part holds it, with **Parts editor**.

**Elements in the browser.** The browser has an **Elements** section listing each element with its class. **Select** picks it, and **Let go** frees it: it stays in this object as a plain element and goes from the other objects.

**Drives.** An element's attribute can follow a formula of the part's parameters: choose the attribute (a wall's `length` or `height`, for instance), type the formula (`W`, `H / 2`) and press **Set**; the trash button stops it. With `length = W` the wall is as long as the bench is wide, in each object, whatever its width. A driven value follows its formula.

![The browser: the wall under Elements, its length driven by W](shots/part-members-tree.webp)

**What moves with the part.** Moving, turning, mirroring, copying and deleting an object of the part takes its elements along. A part of elements only needs no body of its own.

**In IFC.** The elements are written as their own classes (an IfcWall stays an IfcWall). Each is a part of the placed part through an aggregation relation (`IfcRelAggregates`), and a part of elements only is written as an `IfcElementAssembly`. Quantities are counted once, on the elements, not again on the part.

**Limits.** Joins to walls outside the part are not kept when the part is rebuilt. An element that came from a file, a Studio solid, an opening of a wall (choose its wall, which brings it) or a placed part cannot be added.

## Save as part and Explode part

You do not have to start in the Parts editor. Model in place, with solids, sketches and elements, then **save what you made as a part**: a bracket drawn as a plate, an upright and a hole becomes one placed part that you can place again, change by its parameters and schedule.

1. Select what makes the part: Studio solids (with the live booleans that cut them), closed drafts, and native elements.
2. Press **Studio → Parts → Save as part**, choose **Save as part…** in the right-click menu, or type **SAVEPART** (Rhino's **Block**).
3. Lapin asks for the part's **origin**: click a point, or press <kbd>Enter</kbd> for the lowest corner of the selection, at its storey's level. The part's axes are the model's.
4. The **Save as part** dialog asks the **name** and the **IFC class** (the first solid's), and lists everything selected with what it becomes. **Keep the originals** leaves them where they are and places the part over them. Press **Save as part**.

![The Save as part dialog: the name Bracket, its class, and a plate, an upright, a cut and a hole listed with what each becomes](shots/save-as-part-dialog.webp)

One placed part stands where the selection was, and it is selected. The whole step is **one undo step**.

![The bracket as a placed part: one object in the model, selected](shots/save-as-part-3d.webp)

**What becomes what.**

- A **Studio solid** becomes a **body** of the part. An extrusion or a revolution keeps its recipe: its sketch is copied into the part with its constraints, with its depth or angle and its steps (fillets, shells); a box and a cylinder become the extruded sketch they are. Lapin keeps a recipe only when the part comes out with the solid's volume, within 1 mm³. A **live boolean** becomes the part's **Join**, **Cut** or **Intersect** of the body it acted on.
- A **closed draft** with the role **Hole** becomes a body that cuts. Any other closed draft becomes a body pushed 0.5 m.
- A **native element** (a wall, a slab, furniture) becomes a **member** of the part, as with Add to part; a door or window comes with its wall. Dimensions and texts are left out.
- Any other solid (a mesh, a SubD, a sweep, a loft, a sphere, a solid sketched on a sloping plane) is kept as a **fixed body** of its triangles: it keeps its shape, but no parameter drives it. Lapin names these when it is done.

**GlobalIds.** The placed part takes **the first solid's GlobalId** (the solid the others cut or join), so it stays the same object for schedules and IFC. Members keep theirs. The other solids are gone, as shapes merged by Add are. With **Keep the originals** the part gets a new one.

**Refused, naming the element.** A placed part (open it in the Parts editor instead), an element on another storey than the rest, a boolean with something not selected, an open draft, a door without its wall: Lapin says which and changes nothing.

**Part from sketch** and **Add to part** stay, for habit and scripts: on the ribbon they sit under the arrow of **Save as part**, and **Part from sketch** is still on the Draft tab.

### Explode part

**Studio → Parts → Explode part** (or **EXPLODEPART**, Rhino's **ExplodeBlock**, or <kbd>EXPLODE</kbd> with only placed parts selected) gives the part back as plain things: its bodies become **Studio solids** with their sketches on reference planes where the part had them, and its members become ordinary elements. The part itself stays in the project (**Studio → Parts…**), ready to place again. It is **one undo step**.

![The part exploded: the plate, the upright, the cut and the hole are solids again, each selected](shots/save-as-part-exploded.webp)

## Parts that follow a plan's lines

**Draft → Part → Parts from regions** (or **MPR**) makes parts from the regions of a plan's lines and keeps them linked to those lines, as Inventor's *Make Components* from a skeleton sketch does. Draw the layout once on a plan (a table top split into its boards, a slab into its bays), run the command and click inside the regions, by the same rule as Push/Pull: Shift or Ctrl+click adds one or takes a picked one off, Ctrl+Shift+click only takes off, **U** takes off the last, **C** clears; **G** starts a new group. Enter goes on to the depth, where you choose what they make:

- **EACH** (the default): a part for each separate outline (regions that touch become one);
- **ONE**: one part with a body for each outline;
- **GROUPS**: a part for each group you gathered with **G**;
- **INTO**: with a placed part selected, the regions become more bodies of it.

**PUB** (**PUBlish**) makes the plan's driving dimensions the parts' parameters (**D1**, **D2**…, renamed in the Parts editor if you like), read from the plan, so a depth typed as `=D1 / 4` follows a dimension too. Each new part is placed where its regions are.

Move a line of the plan, or change one of its dimensions, and every linked part is built again in the same undo step, still the same parts with the same ids (schedules, tags and links keep finding them). When a change leaves a part's region with no lines closing round it, the part says so in its Problems: select it and run **Re-pick regions** (**REPICK**) to click its regions again. **Unlink from master** lets a part go: its sketch is its own from then on, as one made with **Part from sketch**.

![Three parts made from one plan's regions; one line moved, all three follow](shots/parts-from-regions.webp)

## Sculptural modelling & CNC output

The **Parts editor** includes a **Sculptural & CNC** tool group for ornamental and CNC-ready parts:

- **Braid**: generates multi-strand twisted ropes, flat braids, or tubular basket weaves along any 3D curve or sketch, with formula-driven pitch, amplitude, profile and hand (S/Z). **Tube sides** sets how many sides a round strand has: left empty, Lapin's one rule for curves decides (24 for a thin cord), as before; a smaller count (8, say) makes a long rope round a whole building three times lighter, a larger one makes a short cord rounder. Every braid comes out as one closed solid, however long its path, and keeps its waves smooth with 16 rings a pitch; only a very long one (beyond some 500 pitches with the rule's sides) is held to a limit, which fewer tube sides raise.
- **Carve**: sweeps a V-bit, ball-nose, flat endmill or gouge profile with variable depth (smooth ramp-in / ramp-out) to carve flutes and ornaments, plus optional 2.5D CNC dogbone/T-bone corner reliefs on extruded sketches.
- **Relief**: turns any PNG heightmap (8-bit or 16-bit) into a watertight planar or cylindrical bas-relief with border fade and smoothing. When a depth-map extension is installed (`@lapin/sdk` `addDepthProvider`), a **Generate depth map** button turns a photograph into a heightmap locally.
- **Deform** (`Bend`, `Twist`, `Taper`) and **Flow** (`Flow along curve`): deform or wrap any sculptural body along a curve while preserving watertightness.
- **Trace**: traces closed contours from a reference PNG directly into an editable part sketch.
- **CNC**: checks 3-axis vertical (`-Z`) undercuts, tight internal corners, thin walls and stock waste; exports binary **STL**, **3MF** (millimetres, Z-up, G54 origin) and **16-bit PNG heightmaps**; splits oversized parts into bed-sized **tiles with alignment pin holes**; or **slices** a solid into 2.5D sheet layers as a nested **DXF**.

## Light strings

A string of bulbs along an eave, scallops along a fence, a garland round a tree: select a placed part (a bulb made with **Sphere**), then **Studio → Modify → Arrays ▾ → Light string**.

![A garland spiralling up a tree and a string scalloped along a fence, with its cable](shots/light-strings-3d.webp)

![The Light string dialog](shots/light-strings-dialog.webp)

- **Line**: **Points clicked in a plan** (at the **Height of the points** above the part's level; Enter ends them), **Along a line clicked in a plan** (a line, polyline, arc, wall or 3D path: a 3D path's heights are kept, so a string climbs a gable), or **A spiral round an upright axis** (its centre, **Bottom height**, **Spiral height**, **Turns**, and a **Radius at the bottom** and **at the top**: a cone for a tree).
- **Copies given by** their **Spacing** (measured along the string) or their **Count** (shared out from end to end).
- **Sag between the points**: how far the string hangs at the middle of each span, as a real cable does (**A catenary**) or as **A parabola**. **Hooks every** hangs it from more points along each straight run: a fence's scallops between its posts.
- **Cable radius**: a thin closed cable along the string, made again with it (0: none).

The string is one undo step and stays one arrangement: the selected bulb is its first copy, and every copy is the same part, drawn as instances of its one body however many there are. Change it in **Properties → Array**, or move the path it follows: the copies go to their new places and keep their identities (and their GlobalIds in IFC). Several parts alternating along one string (red, gold, green, blue) are made by a script with `typeIds`.

## Where to go next

The Studio page tells how to model solids, and the Families page how the Parts manager, placing and Make part from sketch work. Sketches in a part are held with **constraints** and dimensions: see [Sketch constraints](sketch-constraints.md).
