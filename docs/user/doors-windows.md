---
title: Doors and windows
order: 30
summary: Place doors and windows in walls, move them, design their types in the configurator, make them bay, bow or box windows, and shade them.
---

<!-- video doors-windows -->

## Placing a door or a window

Every opening starts from one tool, **Architecture → Opening**. Its first choice, in the command line's bar and at the head of the properties panel, is what to put: in a wall a **Door**, a **Window**, a **Bay window**, a **Corner window** or an **Opening of a shape** with nothing in it; in a floor a **Floor opening**; in a roof a **Roof window** or a **Dormer**. Each kind is placed as this page and [Floors and roofs](floors-roofs.md) describe. The letters of the old tools start it already set: <kbd>DR</kbd> a door, <kbd>WN</kbd> a window, <kbd>BW</kbd> a bay window, <kbd>WO</kbd> an opening in a wall, <kbd>SH</kbd> an opening in a floor; quick slots and My tools holding the old tools keep working.

![The Opening tool: what it puts, chosen by host, and the door type it places](shots/opening-tool.webp)

For a door or a window, set **Opening** to **Door** (<kbd>DR</kbd>) or **Window** (<kbd>WN</kbd>), then click a wall where you want the opening. Lapin cuts the opening in every layer of the wall and adds the lintel the wall type asks for.

While Door or Window is on, the properties panel shows the type it will place, with its size: choose another there before you click the wall.

A door or a window in a curtain wall's cell is put there from the curtain wall: select it, **Panels, doors and windows…**, choose the cells and **Door** or **Window** (see [A curtain wall's boundary and members](walls.md#a-curtain-walls-boundary-and-members)). Its type is a door or window type like any other, edited here in the configurator.

The plan shows the door or window before you click. **The side of the wall your cursor is on is the side it opens to**, and the cursor can stand beside the wall as well as on it, so a thin wall is easy to place on. **Space** moves the hinges to the other jamb and stays that way until you press it again. In the 3D view, the face of the wall you click decides the side, and Space works the same, without the preview. You can still change both afterwards with **Hand** and **Side**.

![A door shown before the click, opening to the side the cursor is on](shots/fill-ghost.webp)

![The next one, outside the wall, in its other hand after Space](shots/fill-ghost-other.webp)

![Both doors placed as they were shown](shots/fill-placed.webp)

![A plan with a door and windows](shots/openings-plan.webp)

To move a door or window along its wall, select it and drag it. To change it, use the properties panel: its type, its sill height, and which side it opens to (**Side**). With several doors and windows selected, **Hand**, **Side**, the sill and the type change all of them in one step, and so does a flip arrow in the plan.

**Sill measured from.** A sill height is measured from the wall's **structural level** (its base) or from the **finished floor** above it, whichever you work in. Select a door, window or opening and choose **Sill measured from** in the properties panel (also in **Edit the opening…** and in the Opening tool's options before you place one). Choosing it alone keeps the element where it is and re-reads the sill number from the new reference; typing a new sill moves it. The finished floor over a wall's base is the wall's **Finished floor above base** (0 to 1 m, in the wall's properties), else its wall type's (in **Wall types…**), else 0: until one is set, "Finished floor" gives the same heights as "Structural level", and a note says so. New doors, windows and openings take the project's default, set in **Manage → Drafting standards → Project** under **Door and window sills measured from**; each keeps its own afterwards. Imported IFC elements are measured from the structural level, as the file states them.

**Opening down to the structure.** A door or window measured from the finished floor leaves, by default, a strip of wall under it as high as that floor, its opening starting where it does. Tick **Down to the structure** (under **Sill measured from**, shown when it is **Finished floor**) and its wall opening goes down to the wall's base, so the screed and the flooring run under the door and the wall's quantities lose the strip; the door or window stays on the finished floor, and its sill keeps its value.

**One type, many sizes.** A door's or window's **Width** and **Height** in the properties panel are its own: a type holds the construction (frame, sashes, profiles, materials, data) and the size new ones are placed at, so one type serves every size of the same window, 1200 × 1200, 900 × 1500 and 1800 × 1200 alike. Type a width or a height, or drag either jamb of the selected door or window in the plan, the other jamb staying put: the opening, the plan symbol, the 3D, the quantities, the tags and the IFC export (its OverallWidth and OverallHeight) follow, and it must fit its wall as a moved one must. It stays of its type: a change to the type (its profiles, its panes, its materials) reaches it, and a change of the type's size reaches only those still at the type's size. **Type's size** gives its own size up. The schedules list a type once per size used.

For an exact distance, use **Move** (<kbd>M</kbd>) or **Copy** (<kbd>CO</kbd>) on the command line, as for any element: select the door, window or wall opening, click a base point, then type the distance (`500`) or click a second point. Only the part of the move along the wall counts: the opening slides along its wall and keeps its sill. Moved into another wall of the same storey, it goes into that wall and still opens the same way in the room. Dragging works the same way: drag a selected door or window (<kbd>Ctrl</kbd>/<kbd>⌘</kbd>-drag for a copy) and let go over another wall, and it goes into that wall, even when you took a door by its leaf or its swing rather than in the wall. A copy is a new door or window of the same type, with the next number. If it would not fit (past the wall's end, or over another opening), nothing moves. **Rotate** and **Mirror** place it the same way, and a mirror changes its hand.

![A door's properties](shots/door-properties.webp)

**Open or closed.** A door or window's **State** in the properties panel (when it is editable) chooses how it is shown: **Default (plan open, 3D closed)**, **Open (plan & 3D)** or **Closed (plan & 3D)**; with several selected, it sets them all. Open, a hinged leaf stands turned a quarter turn to the inside in 3D and a sliding one is pushed aside, nearly the whole width of its pane; the frame stays. In plan, **Open** draws the leaf open, with its swing, and **Closed** draws it shut, with no swing.

**Sliding windows.** The sashes of a sliding window, when a row has more than one, run on two tracks: every other sash on the inner one and the rest on the outer one, so they pass each other and stand on different planes in 3D, section and plan.

**Open or closed.** A door or window's **State** in the properties panel (when it is editable) chooses how it is shown: **Default (plan open, 3D closed)**, **Open (plan & 3D)** or **Closed (plan & 3D)**; with several selected, it sets them all. Open, a hinged leaf stands turned a quarter turn to the inside in 3D and a sliding one is pushed aside, nearly the whole width of its pane; the frame stays. In plan, **Open** draws the leaf open, with its swing, and **Closed** draws it shut, with no swing.

**Sliding windows.** The sashes of a sliding window, when a row has more than one, run on two tracks: every other sash on the inner one and the rest on the outer one, so they pass each other and stand on different planes in 3D, section and plan.

### Temporary dimensions

Select one door, window or wall opening in a plan and Lapin draws **temporary dimensions** along its wall, on the face the walls meeting it come in to: from each of its edges to the nearest face of a wall that meets or crosses its wall (or to the wall's own end), and, when another opening of the same wall is nearer, a second, dashed one to that opening. They follow the opening while you drag it, and they are shown while you place one with **Door** or **Window**, before the click.

- **Click a value** to type it, in the project's unit (sums such as `1200+300` work), and press **Enter**: the opening slides along its wall until the dimension reads it, the other end staying where it is. One undo step. **Escape** leaves it as it was. If the opening would no longer fit (past the wall's end, or over another opening), nothing moves and the notice says why.
- **Where they start** is a setting of yours, as Revit's: **Annotate → Temporary dimensions…** → **Doors and windows**: **Openings** (the default) measures from the opening's edges, **Centrelines** from its centre, to another opening's centre. Their ends on a wall follow the **Walls** choice of the same dialog: the wall's face, its core face (**Faces of core**), the centre of its core or its axis; with **Reference line** (the default) on the other wall's near face (see [Dimension reference](walls.md#dimension-reference-core-face-to-core-face)).
- **Click the dot on the opening's end** to measure from its centre instead of its edge (or from its edge, with **Centrelines**).
- **Click the dot on the other end** to measure to the next thing there: a wall's near face, its far face, its core's faces (a layered wall), its axis, the centre of its core (when it is off the axis); another opening's near edge, its centre, its far edge.
- **Click the padlock** beside a value to keep it as a permanent dimension of the plan, held on what its ends lie on, like one drawn with **Annotate → Dimension**. It does not lock the distance: the opening can still be moved.

So "this window's corner 1500 from that wall's face" is: select the window, click the value towards the wall, type `1500`, Enter. "This window's axis 2500 from the other window's axis" is: click the dot on the window's end and the dot on the other window's end until both measure centres, then type `2500`.

In a **curved wall** they run round the arc, concentric with it, and read the length along the face they are drawn on (the outer face is longer than the inner one); a value typed moves the opening round the arc. Their padlock makes an arc-length dimension of the plan, which keeps its value as drawn: it does not follow the wall.

In a **section or an elevation** that sees the opening's wall face-on (the wall running along the view, within 10°), the opening selected has its dimensions along the wall over its head, to the same walls and openings, on the face the view sees, and two up its side: from the storey's level to its bottom (its **sill height**) and to its top (its **head height**). Typing either moves the opening up or down; the other follows. A wall cut obliquely or seen edge-on, a curved wall and a jogged or curved section show none.

![A selected window measured to the corner's inner face and to the next window](shots/temp-dims.webp)

![After 1500 typed: its corner 1500 from the wall's face](shots/temp-dims-typed.webp)

![The other window's axis 2500 from the first one's](shots/temp-dims-axes.webp)

![A window in a curved wall measured round the arc, 1000 from the crossing wall's face](shots/temp-dims-curved.webp)

![A window selected in the south elevation: along the wall, and its sill and head heights](shots/temp-dims-elevation.webp)

### Along the wall: host snaps, EQ, Center on host

A door, a window or an opening **has its wall as its host**, so moving one takes its places from the wall (the same as for an outlet, a wall cabinet or a wall-hung WC on a wall's face). Select it and move it (**Move**, or drag it), or place one with **Door** or **Window**: the **Host** snap offers, along the wall, the wall's middle, the middle of the **clear span** it is in (between the faces of the walls meeting it, a T-junction splitting the wall into two spans), its edge against the span's ends, the span's divisions, a distance from the ends (the **Divisions** and **Distance from an end** you set for the snaps), its edge against a neighbouring opening's, and the place that makes the gaps either side **equal**. The marker says why: *host: midpoint*, *host: clear span*, *host: end*, *host: division*, *host: distance*, *host: neighbour*, *host: equal gaps*. The Host snap goes before the others; untick **Host** in the SNAP menu to turn it off, or type <kbd>HOS</kbd> for one point.

- **EQ**: with one door, window or opening selected, a small **EQ** sits between its two temporary dimensions; a click moves it so that the two read the same (the references staying where they are). One undo step; nothing is stored, so moving a wall later does not keep them equal. Once they are equal the EQ is dimmed.
- **Center on host** (right-click menu, or **Modify → Element**): each selected door, window, opening, device or wall-hung piece goes to the middle of the clear span it is in. One undo step.
- **Align and distribute** on several of them along walls has host modes: **Space evenly**, **Distribute centres**, **Align sills**, **Align heads**, **Align centres**, **Match offset** and **Center on host** (see [Align and distribute](walls.md#lining-up-and-spreading-the-selection)).

![A window moved along its wall: the Host snap's marker says host: clear span](shots/host-snaps.webp)

![EQ between a window's two temporary dimensions](shots/host-eq.webp)

## Openings without a door or window

**Architecture → Opening** set to **Opening of a shape** (<kbd>WO</kbd>) cuts an opening alone through a wall where you click it: a passage, a hatch, a hole for a door that comes later. Set its width, height and sill in the properties panel before the click. Selected, its size, its place along the wall and its sill are changed there; like a door, it must fit in the wall and stay clear of the wall's other openings. In IFC it is an opening voiding the wall, with nothing filling it.

As with a door or window, the plan shows the opening before the click: its jambs across the wall and the wall's faces between them, following the curve of a curved wall. The selector in the command line's bar (or <kbd>F4</kbd>) puts its left edge, its centre or its right edge at the cursor, and it moves along the wall by the grid step.

Selected, an opening has grips like a window: drag its middle to slide it along the wall, or a jamb to make it wider or narrower while the other jamb stays put; the length beside the mouse can be typed, as when you draw. It is picked by a click in its gap in the plan, or in its hole in the 3D view, where its outline lights up. **Move** (<kbd>M</kbd>) slides it along the wall by a typed distance, and its height and sill are in the properties panel.

**Along the wall** in the properties panel (of an opening, a door or a window) is a distance with two choices beside it: **Measured from** (the wall's start, the face of the nearest wall meeting it, or that wall's core face) and **Measured to** (the opening's start, centre or end). Typing a value moves the opening so that this distance reads it, the reference staying put, in one undo step. The choices only change how the same position is read, so nothing is stored in the model; Lapin remembers your last choice.

![A window's Along the wall in the properties: the distance, measured from and to](shots/along-field.webp)

**Head** shapes its top: **Rectangle**, **Segmental arch** (a shallow arc), **Elliptical arch** (a half ellipse, a quarter of the width high unless you say), **Pointed arch** (two arcs meeting at a point, a gothic window's head; equilateral, about 0.87 of the width high, unless you say), **Semicircle**, **Radiused corners** (a flat head with its top corners rounded), or **Circle** (a round hole, for a pipe or a porthole). **Rise of the head** sets how high a segmental, elliptical or pointed head rises (a pointed head higher than half the width is a lancet, lower a flatter one), **Corner radius** how round the corners are (150 mm unless you say, never more than half the width); empty, the kind's own. The wall's opening follows the outline in 3D, in elevations and sections and in IFC; a plan shows its jambs as before.

**Reveal finish** lines its jambs and head inside the hole: **Plaster** (15 mm unless you say) or a **Lining** (20 mm of timber), with its **Finish thickness** and **Finish material**; an opening above the floor is finished under it too. The finish is part of the wall's body, in 3D, elevations, sections and quantities, and the clear opening is what it leaves. **Lintel** is **The wall’s rule** (the lintel the wall type asks for, as over a door) or **None**. Several openings selected change together, in one undo step.

**Lines in a plan's openings.** A plan draws nothing across a door's gap: the wall's and the floor's edges at floor level there are left out, as in Revit, and a lintel, which lies above the cut, is not drawn. To show the lintels, set **Lintels in plan** in the view's settings (or in its view style, Manage → View styles, the **Lintels in plan** column): **full outline** draws each lintel dashed, into the wall over its bearings, as other parts above the cut; **only inside the opening** draws just its two lines from jamb to jamb. **not drawn** is the default, in new projects and in projects made before. A threshold is drawn only when the door type has **Threshold drawn in plan** ticked.

**Edit the opening…** opens its configurator: the same fields over a picture of the opening in its wall, applied together. **Change to door…** and **Change to window…** fill it with a door or window of a type you choose, where it is: its place, its sill and its GlobalId stay, and **Fit the type to the opening** gives it a type of its size and head (the project's of that size, else one made from the type chosen and named by its size). The other way, a selected door's or window's **Change to opening** takes it out and leaves its hole as an opening of the same size and head. Each is one undo step.

**A door in a portal.** Tick **Keep the hole as it is** before **Change** and the opening keeps its own hole: its size, its head (a pointed or arched one too) or its own outline, its reveal finish and its lintel. The door or window stands at its type's size (with **Fit the type to the opening**, the hole's clear size and head) in the middle of the hole, on its sill, and fills it as its filling (IfcRelFillsElement in IFC). What the door leaves open, the pointed head over a rectangular door, stays open, as the hole is. The type's own dressing round its outline (reveal finishes, sills, linings, architraves, surrounds) is left out there; its threshold stays. A door or window that does not lie inside the hole is refused, saying both sizes; choose a smaller type. Resizing or reshaping the opening afterwards changes the hole, never the door. **Change to opening** gives the portal back as it was.

![A pointed portal about to be filled by a door, its hole kept as it is](shots/wall-opening-keep-hole.webp)

![A wall opening in its configurator: a semicircular head, the reveal plastered](shots/wall-opening-dialog.webp)

An opening can also have **its own outline**, any shape: draw it closed on a section or an elevation that looks at the wall square on (**Draft**: a polyline, a rectangle, a circle, arcs), select it and choose **Draft → Convert to… → Wall opening**. The opening goes in the straight wall behind the shape, its width, height, place along the wall and sill taken from the outline's bounds, the outline itself cut through the wall (its arcs along the true curve). Resized, it stretches with its box; another head chosen in its properties replaces the outline. In IFC it is an IfcOpeningElement of that shape, and comes back as it was.

![A wall opening of its own outline, drafted on a section](shots/wall-opening-outline.webp)

### Openings through several walls

A door, a window or an opening cuts every wall its hole passes through, not only the wall it is in: a wall stacked on it (a door that starts in a 1 m reinforced concrete wall and goes on up through the masonry on it), a wall under it, or a lining against its face. Each wall that lies along the opening's wall — parallel to it, touching or overlapping it — is cut where the hole reaches into it, through its whole thickness, in 3D, plans, sections, elevations and quantities, and the lintel goes into the wall the head is in. Nothing is stored for it: move the opening, or move the walls, and the cut follows; a wall the hole no longer reaches is whole again. So a door may run out of its own wall into the walls it cuts, but not into nothing.

**Cut also the walls it passes through**, in the properties panel of a door, a window or an opening, is on unless you turn it off; off, it cuts its own wall alone and must fit in it again. In IFC each wall cut gets an opening element of its own. Walls imported from an IFC file from another program keep the file's holes and are not cut this way. Walls meeting at a corner, curved walls, floors, beams and columns are not cut by it; for one window round a corner, cutting both walls, see [Corner windows](#corner-windows).

## The configurator

**Architecture → Doors & windows** opens the configurator. Every door and window type of the project is listed on the left. You can change:

- the type's name and mark (the letter in the tags);
- its width and height;
- the frame's depth and width;
- its columns and rows of panels, and how each panel opens;
- the reveal finish, the surround on the facade, the threshold, and the colours.

With **View → Interface… → Use the new dialog frame** ticked, the configurator opens in a new frame instead (see [Interface](interface.md)): the same fields, in the tabs **Geometry** (the type, its shape, the frame, the sash, the panels and the glass), **Look** (materials, colours, hardware), **Facade items** (lintel, reveal and linings, sills, architraves, wings, surround, threshold, shutters and the rest), **2D** (what the plan draws) and **Data**. The list of types and the **New…** buttons are at the left, the engine's drawings (elevation, plan, section and 3D) at the right.

In a **curved wall** the reveal finish, the sills, the surround and the threshold follow the wall. The door or window stands flat, on the wall's tangent at its middle; the finish's jambs lie on the lines across the wall through the hole's sides (towards the arc's centre), and its head and the sills run round the arc, from the frame to the wall's real faces, from its layers, as in a straight wall; the surround follows the facade. They are part of the body in 3D, plans, elevations, sections, quantities (the reveal's area as it stands, the sills' lengths along the face they are laid on) and IFC, and the clear opening is what they leave. Shutters, grilles, window boxes, canopies and the surround of an arched or round window are flat pieces and are left off a curved wall. The hole of an arched or round door or window, or of an opening with a shaped head (segmental, round, elliptical, radiused, pointed, gable, a circle, or an outline of its own), is its outline laid on the wall's face and carried across the wall towards the arc's centre, so it follows the curve; changing the head changes the hole. An outline of its own that a line up the face crosses more than once still cuts its bounding rectangle.

A door's threshold lies under the plan's cut, so plans do not draw it. Tick **Threshold drawn in plan** on a door type to draw it, seen from above (at LOD 200 and up): the detailed threshold across the wall when the type has one, else the frame's bottom member between the jambs. Sections cut the threshold as the door has it, ticked or not.

**How a window is drawn in plan.** The wall is cut at its full weight; the window inside it a pen lighter, as architectural plans draw joinery (0.35 mm against the walls' 0.5 unless **Manage → Object styles** gives Windows' cut lines another pen). What it shows follows the view's level of development: at **LOD 100** the frame's outline across the opening, as deep as the frame stands in the wall, with the glass as a line along its middle; at **LOD 200** the frame, its jambs and mullions cut, with one glass line running from member to member; at **LOD 300 and up** the frame and the sashes cut, the glass as the faces of its glazing unit (two thin lines for double or triple glazing, one for a single pane: see **Glazing build-up**) and the sills seen below. No line is drawn across the wall at the hole's edges: the wall's cut draws the jambs with their reveals. At scales smaller than 1:50 (1:100, 1:200) a plan draws its windows at most as at LOD 200, the simple symbol plans at those scales use, since the sashes' and the glass's lines would run together on paper; a view that sets its own level of development draws that level whatever its scale. The list under the configurator's drawings sets it for the whole project: **Windows in plan: simple under 1:50** (the default) or **Windows in plan: by level of development** (every scale as its level, as plans drew them before).

A window's **sills** also lie under the plan's cut. Plans at LOD 300 and up draw them seen from above where the window has them: the **Interior sill** from the frame into the room past the wall's face, the **Exterior sill** past the facade, each as long as the opening within the wall and, past the face, as long as the sill with its overhang beyond the jambs; a type without detailed sills shows its plain boards. At LOD 200 plans leave them out, as the other details; tick **Sills drawn in plan at LOD 200** on a window type to draw them there too. Sheets, the PDF and the exports draw what the view shows.

A sill hides what lies under it: in plans at LOD 300 and up, the lines of the parapet's layers seen under the cut (the render's and the insulation's edges under an exterior sill, the plaster's under an interior one) are not drawn inside the sill's outline, nor under a type's plain boards. The reveal's finish is cut in plans at LOD 300 and up that draw every layer of the walls, as the wall is (a plan showing the walls without their finishes leaves it out with theirs): lined in the wall's face material (the wall's finish layers, or **A material** that is the same as the wall's face layer), it joins the wall's layer with no line between them, as layers of one material do elsewhere; a closure's returns show at the jambs. In 3D the reveal's texture lies as its wall's does, so a render's or a tile's pattern runs on round the corner into the reveal, also where many doors or windows of one type are drawn as copies.

A door's **Threshold** (under **Threshold height** and **Threshold material**) also has a **Threshold width**: how far it runs across the wall, as a window's sill has its projection. Empty, it runs across the whole wall, as before. With a width it is centred on the frame; **Threshold offset** moves it towards the exterior (+) or the interior (−), and it never runs past the wall's faces. Set to the frame's depth, it lies between the jambs only; a 200 mm threshold with a 50 mm offset in a 300 mm wall with the frame on its middle reaches the exterior face. The plan, sections and 3D follow it; its length in the schedules stays the opening's width. In plan the threshold runs between the frame's jambs, where they stand on it, and the opening's width beside the frame.

The drawings on the right show the type as it will be drawn in elevation, plan and section, while you change it. Under them, a **3D preview** shows the type standing in a piece of wall of the project's first wall type, with its reveal, sills, lining and materials, as you change it (a bay, bow or box window too): drag to turn it, use the wheel to zoom, right-drag to pan. It starts from outside.

**Left and right.** A door's swing is named the way architects name it: look from the handle towards the hinges; a leaf that opens to the left of that line is a left swing, one that opens to the right a right swing. The configurator's choices for a leaf say it so, with the side of its hinges in a pane's **Opens**, seen from outside, the side the panels are pushed from: *Swing right (hinges at left)*. An IFC file names the hand its own way (the hinges as seen looking the way the leaf opens), so the same door is written there as SINGLE_SWING_LEFT; Lapin turns one into the other when it writes and reads IFC. A window's left and right are seen from inside, the side its sashes open to: *Side hung right (hinges at left)* in the configurator, whose panes are seen from outside. IFC writes the same window as left-handed. The elevation is seen from inside, the side the panels open to, unless **From outside** is ticked; like the plan, it shows the door as it stands in the model. A door flipped to the other hand (**Hand**, or a flip arrow along the wall) is the mirror image of its type; the schedules list it on its own card (see [Schedules](schedules.md)).

![The configurator for doors and windows](shots/joinery-configurator.webp)

**Save type** keeps your changes. Every door or window of that type follows them. **Place with it** closes the configurator and starts placing that type.

### Panes, mullions and profiles

A door or a window is a grid of panes. Every pane chooses how it opens and what fills it, so one type can hold a pair of leaves with side lights and a transom over them, or a window with a solid panel under a sash.

**Columns (relative)** and **Rows (relative)** divide the opening quickly: `1 1` is two equal panes, `1 1 1` three, `2 1` a wide one beside a narrow one. Rows count from the bottom up.

**Column widths** and **Row heights** give the same sizes in millimetres. Type one and the last takes up the rest. In the elevation you can also drag a mullion or a transom; the distance shows as you drag.

**Mullion width** and **Transom width** are their own sizes, apart from **Frame width**. A frame of 50 mm with mullions of 50 mm reads as 50 mm everywhere.

**Panes** lists every pane. Click one, in the list or in the elevation, to edit it:

- **Opens**: fixed, a sash (side-hung, tilt-and-turn, bottom-hung, top-hung, pivoting, sliding) or, on a door, a leaf.
- **Infill**: **Glass** or **Solid panel**. A door's leaves and side panels can be solid, and so can a window's pane (a panel under a sash, an opaque light).
- **Split**: **Into columns** or **Into rows**, at a distance in millimetres from the pane's left or bottom edge (half by default). Split across, a door leaf keeps its lower part and the upper part becomes a fixed glazed fanlight.
- **Merge**: with the pane beside it, above it or below it, when they share a whole edge. Mullions and transoms no pane needs any more go.

![A shop door in one type: two leaves, side lights and a transom across](shots/joinery-panes.webp)

**Width of one mullion or transom.** Click a mullion or a transom in the elevation (a click, not a drag) and it is picked: its **Width** appears, with **No mullion** (**No transom**) to take it away so the two panes meet, and **Default (frame's)** to give it the common **Mullion width** again. Each one keeps its own width when you add, split or merge columns and rows.

### Double doors and meeting leaves

**New double door** starts a pair of leaves with no mullion between them (1500 × 2100 mm). Any two door leaves, one hinged left and one hinged right, meet when the mullion between them is 0; the side lights next to them keep their mullions.

Where two leaves meet, **Leaves meeting** says how:

- **Butt**: the leaves simply touch.
- **Rebated**: a meeting stile, the active leaf lapping over the passive one by the **Rebate overlap**.
- **Cover strip**: a strip (astragal) over the joint, with its **width** and **thickness**.

The **Active leaf** (**Left** or **Right**, as the grid reads, the left one hinged on the left, seen from outside) opens first and has the handle; **Flush bolts on the passive leaf** puts bolts in the other one. One setting serves every pair of the type, and leaves that swing both ways always meet butt. A type made before this keeps its leaves butting, both with handles. **Gap between the leaves** leaves that much clear between them, each leaf stopping half of it short of the meeting line, and then the leaves run over the frame (**Leaf over the frame**) at their outer edges only; empty, they touch, as before. A door's **Leaf over the frame** may be under 0: the leaf stands that far inside the frame's inner edge (a clearance). A double door received from Speckle comes with these as its body has them.

![A double door: no mullion between the leaves, rebated, the right leaf active](shots/joinery-double-door.webp)

### Doors and windows in one frame

Door leaves and window sashes can share one frame: a balcony door with its window, an entrance door with side lights and a transom, a lift-and-slide portal. In **Opens**, the list is grouped into **Door leaves**, **Window sashes**, **Louvres** and, on a door, **Garage doors**, and every pane of a door or a window may take any of them. It stays one object with one mark and one line in the schedule:

- With at least one door leaf it is a **door** (an IfcDoor). A new window type given a leaf becomes a door; the line under the drawings says which, **IfcDoor** or **IfcWindow**.
- With window sashes and no leaf it is a **window**. A pane that is only fixed keeps what it was made as.
- A saved type keeps its class: a window type cannot take a leaf in place. **Create as a new type** makes the door (or the window) beside it.

A sash in a door's bottom row stands on a **bottom rail**, the frame's width over the threshold, as a window's sash does; the leaves keep the threshold. The window boards (**Interior sill over the parapet**, **Exterior sill over the parapet**) run only over a **solid panel** at the bottom of a door's column (the parapet under its window part), on the transom over it; where the glass or a leaf reaches the floor there are none. A sash in a door has a window handle; the leaves keep the door's.

The presets: **New balcony door + window** (a glazed leaf, and beside it a tilt-and-turn sash over a solid parapet panel, PVC, 4-16-4), **New door with sidelights and transom**, **New lift-and-slide (HS) portal** and **New French window** (two side-hung sashes to the floor, no boards; a window).

**Lift & slide (HS)** and **Tilt & slide (PSK)** leaves run on the frame's inner track, over the fixed pane beside them on the outer one; their long handle is on the stile you pull. They stand on the threshold, so they go in the bottom row; the HS portal's threshold is flush. Their elevation symbol is the arrow of the way they run, with the lift (HS) or the tilt (PSK). Nothing stands in the leaf's way: the mullion between the leaf and the fixed pane is the fixed pane's frame, on the outer track only, and the leaf reaches over it, so their meeting stiles overlap, as the makers draw it, in plans, sections, 3D and the configurator's preview. A sliding window's sashes pass each other the same way: the mullion between two sashes on their two tracks stays out of both tracks.

![A balcony door and its window in one frame: a leaf, a tilt-and-turn sash over a parapet panel, glazed 4-16-4](shots/joinery-balcony-door.webp)

![A lift-and-slide portal: the leaf on the inner track runs left over the fixed pane](shots/joinery-lift-slide.webp)

**The glass.** Under **Glass**, **Glazing build-up** is the glass as the makers write it: panes and cavities in millimetres, from outside in, `4-16-4` double, `4-12-4-12-4` triple, `33.1-16-4` with a laminated pane outside (33.1 is two 3 mm sheets and one interlayer). It sets the glass's thickness in 3D, in sections and in plans, shown beside it; without one, type a **Glass thickness**. A build-up thicker than the sash and frame can hold is refused. The U-value, g-value and safety glass are the type's [Data](#data-u-value-fire-rating-fittings).

**Sashes' swings in plan.** French windows and balcony doors are often drawn with their sashes' sweep, dashed. The list under the drawings sets it for the whole project: **Sash swings: dashed to the floor** (the default: side-hung and tilt-and-turn sashes whose bottom is within 150 mm of the floor), **none**, **all dashed** or **all solid**. A door leaf's arc is always drawn; sliding sashes keep their arrow.

![A French window: its sashes' swings dashed in the plan](shots/joinery-french-window.webp)

In IFC the element is an IfcDoor whose OperationType is the nearest IFC has (a single swing door, a swing door with a fixed side pane, a sliding door for a lift-and-slide portal), and every pane is an IfcDoorPanelProperties: a leaf's own operation, a fixed pane FIXEDPANEL, a sash USERDEFINED. What IFC cannot say goes in the type's `Lapin_Joinery` set: **PanelOperations** (each pane in IFC's window terms, SIDEHUNGRIGHTHAND, TILTANDTURNLEFTHAND…, or LIFTANDSLIDE), **Opening** (lift-and-slide) and **Glazing** (the build-up); the glass is also in `Pset_DoorWindowGlazingType` (the panes, their thicknesses, laminated or not). Lapin reads its own file back whole, and the panes' own operations from `Lapin_Joinery` in a file from elsewhere.

**Profile system** starts the type from a **PVC**, **Aluminium**, **Timber** or **Steel (slim)** profile: it sets the frame, mullion, transom and sash sizes and gives the profiles their finer shapes. The frame has a **Rebate** the sash closes on, the sash laps over the frame by its **Sash overlap**, **Glazing beads** hold the glass, and a window has a drip under its bottom rail. Every size stays editable. **Simple (plain profiles)** keeps plain rectangular members, as before.

**Frame from a library** and **Sash from a library** take a profile from your [profile libraries](profiles.md) (an aluminium or PVC section read from a DXF, say): straight frame and sash members then have its real outline, holes included, in 3D, in sections and in plans, with its width and depth. It replaces what it is the real shape of, the system's stop, lip and drips; glazing beads stay. Curved heads and round windows keep a plain band, and so do this grid's mullions and transoms. **Plain** goes back to a rectangle of that size.

![A PVC window: the sashes lapping over the frame, the beads, a solid panel under a fixed light](shots/joinery-profiles-3d.webp)

Under **Details**, **Interior sill** and **Exterior sill** switch the sills on and off, and **Jamb linings** switches the reveal's finish on the jambs and head. Where sills and linings are not used, untick them.

**Frame wings over the wall** runs the frame's jambs on past the opening over the wall's face, one piece with the frame and of its material (as some doors' frames, Revit's fire-exit door's among them): on the **Exterior** or **Interior** face, **Wings past the opening**, **Wings proud of the face**, **Wings over the opening** (how far they reach in), and **Wings across the head** to run them over the head too; **Wings height** stops them that high from the bottom (a frame's feet). **Leaf over the head** gives the leaf a lap over the head of its own when it is not its lap at the sides; **Leaf along the wall** moves it along the wall off the frame's centre. A door received from Speckle whose frame is one piece brings its frame's own section as the type's frame profile (shown under **Frame from a library**, its threshold a plain bar). **Leaf off the floor** (under the leaf's settings) stands a door's leaf that far off the floor or its threshold; empty, it stands on it. Neither changes a door that does not use it.

**Lining boards in the opening** lines the opening's sides and head with boards of the **Lining thickness**, from the frame's faces to the wall's faces, inside the opening (a window's bottom too), as a door's lining behind its frame. **Architrave inside** and **Architrave outside** put a moulding around the opening on the wall's interior or exterior face: its **Architrave width**, its **Architrave thickness** (how far it stands proud) and **Architrave over the opening** (how far it reaches in over the frame or lining); a door's stops at the floor. Each has its material. Above, by the frame's sizes, **Sash off the frame's centre** (a door's **Leaf off the frame's centre**) moves the sash or leaf across the wall, + towards the exterior, and **Sash over the frame** (**Leaf over the frame**) lets it run over the frame's inner edge, a door's at its sides and head; a glazed door leaf's glass can be **set in at the bottom** and **at the top** more than at the sides, its rails filled. Empty, each keeps the plain shape. Doors and windows read from an Archicad model come with these set as their bodies have them ([Archicad](archicad.md)).

### Shutters, grilles, window boxes and canopies

<!-- video window-dressings -->

Under **On the facade**, a window type can have:

- **Shutters**: louvred, panel or planks, one or two leaves, shown open (folded against the wall beside the window) or closed over it;
- a **Safety grille**: in the reveal on the room's side (the default, where safety grilles usually go), in the reveal on the street's side, on the facade or on the interior face, with horizontal or vertical bars or both, their size and spacing;
- a **Window box** under the window;
- a **Canopy** over it, with its projection and slope.

Each one sits by the wall's real faces where the window is, from the wall's layers, so it stays right on any wall type. When the window has a surround, what is on the facade stands off the surround. You can move each one by hand: **From the wall face** sets how far it stands off the wall (for a grille in the reveal, **Set back from the face** sets how far in it sits), **From the window's axis** moves it along the wall, and **Up or down** moves it in height. They show in 3D, in plans, elevations and sections, and the schedules measure them.

![Shutters, a grille, a window box and a canopy in the configurator](shots/joinery-dressings.webp)

![The windows dressed, in 3D](shots/window-dressings-3d.webp)

### Shapes, styles and ornaments

**Shape** gives a door or window an arched head (**Round arch**, **Segmental arch**, **Elliptical arch**, **Radiused corners**, **Pointed arch**, **Triangular head**) or makes it a **Round or oval** window (round when the width and height are equal). An arched type keeps its panes under a transom at the spring line, and above it a fixed fanlight that follows the head, with bars if you want them: a **Sunburst**, **The mullions carried up** or a **Cross**. **Rise of the head** sets how high a segmental, elliptical, pointed or triangular head rises, **Corner radius** how round a radiused head's corners are. The wall's opening, the frame, the glass, the surround and the drawings all follow the outline.

**Transom at the springing**, ticked by default, keeps that transom and the fixed fanlight over it. Untick it for an arched casement: the top row of panes reaches into the head, and the frame, the sash, its glass, the glazing bars and the opening symbol follow the arch all round, with no bar across under it. The pane opens as you set it (side-hung, tilt-and-turn, fixed), mullions run up to the arch, and plans, sections, elevations, the 3D preview and IFC show it so. The **Arched casement** style sets a segmental head with one side-hung sash at once.

![An arched casement: one side-hung sash following a segmental arch, no transom under it](shots/joinery-arched-casement.webp)

For a saved **window** type, **Draw outline…** (under **Shape** in the configurator) opens the type's elevation on a board: seen from outside, its bottom on the sill line, the current outline as one closed polyline, the frame's inner line dashed. Draw one closed outline (a polyline, a circle, an ellipse, or lines and arcs meeting end to end; construction lines may stay) and choose **Finish sketch**. The type takes that outline in one undo step: its width and height are the outline's bounds, a frame follows it all round and one fixed light sits inside. Every window of the type follows, and the **Shape** list then says **Drawn outline**. Drawing a rectangle gives the rectangle back. Doors keep the rectangle and the head shapes. The grid of the form stays the default way.

![The board of a window outline drawn in the configurator](shots/joinery-outline-board.webp)

![Windows of that outline in 3D](shots/joinery-outline-3d.webp)

### No frame

**No frame (the leaves carry their own)** makes a door without a frame round its opening: its leaves fill the opening from side to side and from the floor to the head, with no jambs, head or threshold, each glazed leaf framed by its own stiles and rails round its glass (Revit's storefront doors in curtain walls). The frame's depth and place across the wall stay, as where the leaves stand. It takes a rectangle of leaves in one row meeting with no mullion between them (one leaf or a double door); a fixed pane, a sash, a head shape or a frame profile is refused, saying why. **Gap between the leaves** and **Leaf over the frame** (under 0, a clearance to the opening's sides) work as for any door. A double door of framed leaves in a curtain wall's cell received from Speckle comes in so, measured by its leaves, its glass and their shape.

![A new door with No frame ticked in the configurator](shots/joinery-no-frame.webp)

### Frameless glass

**Frameless glass** makes a door or window of toughened glass alone, with no frame and no sash; the **Frameless glass** style sets it at once, with one leaf on pivots. For a door, **Fixing** says what holds a leaf: **Pivots and patch fittings** (a floor spring and a top pivot, a fitting at each corner on the hinge side and a lock patch at the bottom opposite) or **Glass hinges** (two, three on a leaf taller than 2.30 m, clamped to the glass and fixed to the jamb or the pane beside it), or **None (fittings not modelled)**: the glass and its handle alone, no fittings, channels or track, as a model that leaves them out has it (a Revit glass door received from Speckle comes in so). **Glass thickness** is 6 to 25 mm (12 mm by default), **Gap round the glass** is the clearance to the opening and between the panes, **Gap under the leaf** the one over the floor. A leaf swings, swings both ways or slides; a pane beside or over it is fixed, standing in a channel on the floor and under the head. A sliding leaf hangs from a track across the head, in front of the fixed panes towards the room, and runs 50 mm past them, as a glass partition's or a shower screen's. The handle is a pull bar on both faces unless you choose another. A frameless window is fixed glazing. Plans draw a leaf open as its glass, elevations the fittings and the track; in IFC the type has no lining (its thickness is the glass's).

![A frameless glass door on pivots with patch fittings, in the configurator](shots/joinery-frameless-door.webp)

**Floor spring (floor hinge)** hangs a swinging leaf on a floor spring let into the floor under its pivot, with a top pivot and a patch fitting over it; **New frameless door on floor spring** starts one (1000 × 2100, double acting, held open at 90°). **Floor spring** picks the model by the heaviest and widest leaf it carries and its closing force (EN 1154); **Automatic (the lightest that carries the leaf)** chooses for you (12 mm glass weighs 30 kg/m²), and a model too light for the leaf is refused. **Opening action** is **Single action** or **Double action (swings both ways)**, both swings drawn in plan; **Pivot from the edge** is 55 mm by default (30 to 150 mm); **Bottom fitting** is a **Bottom patch fitting** or a **Heel strap**; **Hold-open** is none, 80°, 90°, 105° or 120°. The spring's box lies under the floor finish: plans draw its cover plate and swing the leaf about its pivot, elevations draw the box dashed and the pivot's axis. The door schedule names the hanging, and IFC writes it in the set `Lapin_FloorSpring` (the model, the leaf's weight, the pivot's offset, the fittings, the hold-open angle). The models are indicative: check the maker's data.

![A frameless glass door on a floor spring, double acting, with a heel strap, in the configurator](shots/joinery-floor-spring.webp)

**Glazing bars** divide the panes: **Grid (colonial)** with its lites across and up, **Prairie** with bars near the edges, or a **Diamond lattice**.

On the facade, besides the surround, a window can have a **Keystone**, a **Crown over the opening** (a **Cornice**, a **Pediment**, a **Segmental pediment**, or a **Hood mould** that follows an arched head) and an **Apron under the sill** with its consoles.

**Apply a style…** sets the shape, the glazing bars and the ornaments at once: Modern, Classical, Georgian, Victorian, Romanesque, Baroque, Gothic, Tudor, Prairie, Traditional, or a round window. Everything it sets stays editable. The select then shows the style the type has; once you change something the style set it reads *Georgian (modified)*, and picking the style again applies it again.

![A baroque window: a round arch with a sunburst, a keystone and a segmental pediment](shots/joinery-styles.webp)

![Arched windows in 3D](shots/window-styles-3d.webp)

### Garage doors

**New garage door** starts a sectional overhead door, 2400 × 2100, the kind a steel sectional panel lift door is. Under **Garage door**, **Kind** makes it a **Sectional overhead** door (horizontal panels running up and back under the ceiling on two tracks), a **Roller** door (a curtain of slats rolling onto a drum in a box over the head), an **Up-and-over** door (one panel tilting up) or a **Side-sliding sectional** door running to the left or to the right (vertical panels running round the corner along a side wall). **Common size** offers Australia's 2400, 2700, 3000, 4800 and 5400 × 2100 and Europe's 2375 × 2000 and 2500, 3000 and 5000 × 2125; any other is typed in **Width** and **Height**. **Finish** is **Ribbed**, **Flat**, **V-groove** or a **Glazed top panel**; **Panels** comes from the door's height (about 610 mm each) unless you type it. A sectional door has a **Track** (**Standard**, **Low headroom**, or **High lift** rising an **Extra lift** first) and may have a **Wicket door** (600 to 1200 mm wide, on the left, in the centre or on the right seen from inside); a roller door's **Roll box** is **Inside** or **Outside**; an up-and-over door's **Mechanism** is a **Canopy** (part of it stays outside, open) or **Retractable** (it runs back on tracks). **Headroom over the opening**, **Backroom** (how deep into the garage it reaches, from the wall) and **Sideroom** are worked out from the kind; type the maker's own, and **Auto** gives them back. **Tracks in 3D** shows or hides the tracks' bodies.

A garage door hangs behind its opening: its frame's inner face on the wall's interior finish (**Position in the wall** → **From the interior finish**). Plans draw it as CAD libraries do: the curtain at the opening, and dashed overhead a sectional door's two tracks back to the backroom with the door open under the ceiling, a roller's box, an up-and-over door's open panel, a side-sliding door's track round the corner and the door parked along the side wall. Elevations draw the panel joints, the ribs, the windows and the wicket; sections the curtain cut and the tracks seen. The door schedule names the operation and, in its Hanging row, the panels, finish, track or box and the room the door needs; the quantities add the set `Lapin_GarageDoor` (the curtain's area, the panels, the headroom, backroom and sideroom). In IFC it is an IfcDoor whose OperationType is the best each schema has: ROLLINGUP for a roller door in both; LIFTING_HORIZONTAL for a sectional or up-and-over door in IFC4X3, USERDEFINED with SECTIONAL_OVERHEAD or UP_AND_OVER in IFC4; USERDEFINED with SECTIONAL_SIDE_LEFT or …_RIGHT for a side-sliding one. Lapin reads its own file back whole, and a foreign file's rolling or lifting door as a garage door. **New side-hinged garage doors** makes a pair of leaves of a garage's size (2400 × 2100) meeting rebated. The sizes and clearances are indicative: check the maker's.

![A sectional garage door, 2700 × 2100 with a wicket door, in the configurator](shots/joinery-garage-door.webp)

![The garage door in plan: the tracks dashed back to the backroom](shots/garage-door-plan.webp)

![The sectional garage door in 3D](shots/garage-door-3d.webp)

### Louvred (jalousie) windows

**New louvred window** starts a window of one louvre bank, 600 × 1200: glass blades 152 mm wide lapping 12 mm, in an aluminium frame, shown closed. Any pane of any window can be a bank: in **Opens**, the group **Louvres** has **Louvre (jalousie)** (the blades turn together on a lever or a crank) and **Fixed louvre** (a ventilation panel), so a bank can stand under a fixed light, beside a casement or two side by side. Under **Louvres**: **Blades** (**Glass**, **Aluminium** or **Timber**), **Blade width** (102, 127 and 152 mm are the makers' usual), **Blade thickness** (6 mm glass, 12 mm aluminium, 18 mm timber unless typed), **Overlap** when closed, **Blade count** (empty: as many as fit at the width less the overlap; typed: spread over the bank, the overlap following), **Angle** (the blades as the type shows them, 0° closed) and **Largest angle** (85° unless typed), and the **Operator** (a lever on the left or the right seen from inside, a crank at the bottom, or none). Under them the engine says how many blades fit, their spacing and the free ventilation area; a glass blade longer than 1 m (1.5 m for aluminium or timber) gets a note: a mullion shortens it. **Blade material** names the blades' material (glass blades are the type's glass otherwise). The values are indicative: check the maker's.

The blades are built by the same code everywhere: in 3D and in the configurator's preview each blade is its true section at its angle between two carriers, closed they lap as shingles (the upper blade's lower edge outside the lower one's upper edge, so rain runs off outside). Plans at LOD 300 cut the blade the plan's height crosses through its true section (thin for glass), at LOD 200 the front and back of the blades' sweep; elevations draw the jalousie's symbol, a line at each blade's edge between the carriers; sections each blade cut at its angle. The schedule names the operation **louvre** and, in its Hanging row, the blades (how many, of what, how wide) and the largest angle; the quantities add the set `Lapin_Louvre` (blade count, blade length, total length and area, the free ventilation area at the largest angle and at the angle shown). The classification is **W-73 Louvre**. In IFC it is an IfcWindow whose louvre panels are OTHEROPERATION (IFC has no louvre term); `Lapin_Joinery` says LOUVRE or LOUVREFIXED per panel and the blades' settings, the blades are the constituent `Blade` of its material set, and Lapin reads its own file back whole.

For a façade of turned fins rather than a window, a curtain wall type's **Mullion profile: place** (in **Curtain walls…**) turns its mullions by a **Rotation**, plain ones too; **Members…** turns chosen ones. The sunshade **Louvres (brise-soleil)** stays the fixed louvre outside a window.

![A louvred window in the configurator: glass blades at 45°](shots/joinery-louvre-window.webp)

![The louvred window in 3D](shots/louvre-window-3d.webp)

### Bay, bow and box windows

A window type can project from its wall. In the configurator, **Projects** makes it a **Bay** (a centre and two sides at an angle to the wall), a **Bow** (equal panels on an arc) or a **Box** (sides square to the wall), and **New bay window** starts a new type as a 45° bay. The window still fills one opening in the wall, as wide and high as the type: it is placed, moved, copied, flipped, numbered and scheduled like any window. **Architecture → Opening** set to **Bay window** (<kbd>BW</kbd>) puts one in the wall you click: the type picked in the configurator when it projects, else the project's first bay, else a 45° bay.

The grid's columns are its faces. A bay's and a box's first and last columns are its sides and the columns between them its centre; a bow has one face per column, their widths sharing the arc. Each pane opens as its **Opens** says, so a bay can have its sides opening and its centre fixed. Then:

- **Projection**, from the wall's exterior face to the frames' outer face, and for a bay the **Sides to the wall** angle (15° to 90°);
- **Sides**: a box's sides glazed or solid, with their material;
- **Seat inside**: the board at the sill, how far it runs into the room, its material;
- **Sill outside** under the faces;
- **Base**: none (hung on the wall), **walls down to the floor**, **a projecting slab**, or **a slab on corbels**, with its thickness, how far it runs past the faces and its material;
- **Head**: a **hipped**, **lean-to** or **flat roof**, or a **slab**, its thickness at the eaves, its overhang, its pitch and material, and a **flashing against the wall**.

The frames, sashes, glass and handles are the type's, so its materials and handles apply to every face. **Bay style** sets everything at once: a 45° or shallow 30° bay, a canted bay on the floor, a bow of five or four panels, a box with glazed or solid sides, an oriel on corbels. Like **Apply a style…**, the select shows the bay style the window has, *(modified)* once you change what it set. **Save as bay style…** keeps the one you configured as a style of the project, offered next to Lapin's; rename or delete it in the list under the fields.

In a plan the faces are cut, the seat, sill and base are drawn below the cut and the roof dashed over them; elevations, sections and 3D show the whole body. The windows schedule has one card for the type, its faces unfolded, with a **Projecting** row (kind, projection, faces); its area is the glazed faces' and its details measure the roof, the seat and the base. In IFC it is one IfcWindow of a user-defined partitioning (*Bay 45°, projection 600, 3 faces, 4 panels*) whose body is the whole bay, its panels listed face by face; Lapin reads the bay back from it.

![A bow window in the configurator](shots/bay-configurator.webp)

![Bay, bow, box and oriel windows in plan](shots/bay-plan.webp)

![Bay, bow, box and oriel windows in 3D](shots/bay-3d.webp)

### Corner windows

A **corner window** wraps the corner where two walls meet in an L: one window with a leg in each wall, cutting both walls to the corner. **Architecture → Opening** set to **Corner window** (<kbd>WK</kbd>) puts one: click near the corner, and **Leg A** goes in the wall nearer your click, **Leg B** in the other. Its window type is the one chosen in **Doors & windows** (else the project's first).

- **Leg A** and **Leg B** are measured from the **outer corner**, where the two walls' exterior faces meet, along each wall's exterior face to the leg's far jamb: the sizes you dimension on the facade. Set them in Tool Properties before you click, then in the window's properties.
- **Corner post**: **None**, where the two legs' frames meet at the corner (leg A's frame runs to the corner, leg B's stops against it), or **A post** of its **Post size**, square in plan, flush with both frames' outer faces, from the sill to the head. A post is at least as deep as the frames.
- **Height** and **Sill** are both legs'. **Width** in a leg's properties is that leg's window; the leg from the corner follows. A grip on each leg's far jamb sets that leg.

Each leg is a window of the type at its own width, so frames, sashes, glass, profiles and plan symbols are the type's. Each leg's hole runs through its wall's whole thickness on to the outer corner, so no wall is left inside the window's box, whichever way the walls are joined, in 3D, plans, sections and quantities. The corner window stays at its corner: move or turn a wall, change its type or its thickness, and the legs follow. A change that leaves no right-angled L there (the walls parted, turned off square), or runs a leg past a wall's end or over another opening, is refused with the reason. Deleting either leg, or either wall, deletes the whole corner window. **Along the wall**, **Hand**, **Side** and **Change to opening** are not offered for it.

A corner window goes only where two straight walls end at a right angle: a T, a crossing, curved walls or another angle are refused, and so are bay, frameless, shaped window types and doors.

The windows schedule has one row for it (*type* corner 1200+900×1500, its width both legs), and tags mark it once. Its quantities add **Lapin_CornerWindow**: both legs, the post, the area and the glass of both legs. In IFC each leg is an IfcWindow filling an opening in its own wall (IFC fills one opening with one window), the part of the hole at the corner an opening element of its own, the pair named in each leg's Lapin_Intent.

![Two corner windows in plan: 1200 and 900 from the outer corner with no post (bottom left), 1500 and 1000 with a 100 mm post (top right)](shots/corner-window-plan.webp)

![The corner window with no post from outside, in 3D: both walls cut to the corner, one lintel over both legs](shots/corner-window-3d.webp)

### Handles

**Handle** picks the handle of the type: a **Lever**, a **Knob**, a **Pull bar** or a **Window handle**, or **None**. By default a door has a lever and a window a window handle. A door has its handle on both faces, at the **Handle height** you set; **Handle colour** sets its colour. Handles show in 3D, in sections and elevations, and in the configurator's drawings when **Hardware** is ticked.

### Frame position and sills

**Position in the wall** sets where the frame sits across the wall as a value, not only centred: choose **From the exterior finish**, **From the core** or **From the wall’s centre**, and **Set back**, how far the frame’s outer face is behind that reference (from the centre, how far the frame’s centre is). *From the exterior finish* and 50 mm puts the frame 50 mm behind the render. The frame, the reveals, the sills and the opening symbols move with it, in plans, sections, 3D and IFC. A type made without a position stays **Centred in the wall**. In the properties panel a door or window has **Frame in the wall** to give itself its own position (**As the type** gives it up) and **Set back** for its distance.

![The configurator with the frame 50 mm back from the exterior finish](shots/joinery-position.webp)

A sill's depth is set in one of two ways, under **Depth measured from**: **The wall's face** (the default) takes **Projection**, how far the sill stands past the wall's face, so one window type fits walls of any thickness (a 40 mm projection in a 300 mm and in a 400 mm wall); **The frame** takes **Depth**, the sill's whole depth from the frame's face, the same in every wall (a sill bought to a fixed size). A depth that stops short of the facade ends at it. A type with the plain boards shows their depth from the frame, so editing a field keeps the sill where it is.

The **Exterior sill** has a **Slope** in degrees (5° to start; 15° for a metal sill). A sloped sill falls away from the frame and takes everything over it out of the wall: the render, the core and the plaster are cut to its sloping top face, in 3D, in sections and elevations, and in the quantities.

**Tagging and scheduling the sills.** A window's interior and exterior sills (its detailed sills, else its type's plain boards) stay part of the window, and can be tagged and listed on their own, for the sills' supplier:

- **Architecture → Window sill schedule** makes a field schedule from the shipped **Window sills** template: a row for each kind of sill (side, material, length, depth across the wall, thickness, slope), how many there are, the windows' marks, the total length and the area. **Configure…** changes it like any field schedule; its rows are the **Window sills** parts (**Rows** in the editor), each with its fields: **sillSide**, **sillMaterial**, **sillLength**, **sillDepth**, **sillProjection** (past the wall's face), **sillThickness**, **sillOverhang** (past each jamb), **sillSlope**, **sillArea**, **sillCount**.
- **Annotate → Tag** on a sill: click the sill in a plan or a section, or choose **A window's interior sill** or **A window's exterior sill** in the Tag tool's bar and click the window. The tag says the sill in a few words (*Exterior sill 1260 × 120 · Granite*), its leader points at the sill, and **Shows** or **Text** in its properties read the sill's fields (`{sillMaterial}`, `{sillLength}`) as well as the window's (`{mark}`). Its properties name the **Tagged part**.
- A window's own fields read its sills too, for its tags and schedules: **sillInteriorMaterial**, **sillInteriorLength**, **sillInteriorDepth**, **sillInteriorThickness** and the same for **sillExterior…** (lengths in millimetres).

In IFC the sills stay inside the window, as before: its body, their lengths in its quantities (SillInsideLength, SillOutsideLength) and its board material. IFC4 has no element meant for a window's sill (IfcCovering's kinds have none), and writing them as elements of their own would give them twice to a program reading the file back.

![The window sill schedule: each kind of sill, its count and its windows](shots/window-sill-schedule.webp)

### Opening closures: the wall's layers at the jambs and head

By default the reveal of a door or window is finished as its type says (the jamb linings: each side's finish layers of the wall, each up to 25 mm, or a material of its own). With the wall's finish layers, every finish layer of a face turns into the reveal, nested from the face inwards, each in its own material: a skim over a plaster both return, the skim over the plaster's end, and the wall's layers give way for them. A layer counts as a finish by its **Category** in the wall type, else by its material's (plaster, render, skim, boards and the like). The outer layer always turns, as before; an insulation behind a render does not, nor the core. A face with one finish layer builds as it always did. An **opening closure** says instead what each of the wall's layers does at the opening, layer by layer, on the exterior and interior sides. **Architecture → Building element types → Opening closures** lists Lapin's closures (indicative: **Wall finish (Lapin)**, which builds what the default builds, **ETICS, insulation over the frame**, **ETICS, insulation return**, **Fair-faced outside, plaster inside**) and the project's own. On each side the layers are counted from that face (1 is the outermost layer with a thickness), so one closure fits every wall type built the same way:

![A window in a wall plastered and skimmed inside: the skim and the plaster both turn into the reveal, the render outside](shots/reveal-finish-layers.webp)

- **Return** with a thickness: the layer turns into the reveal and lines, up to the frame's face, the ends of the layers between it and the frame, which give way by its thickness. A return can be thinner than its layer (150 mm insulation, a 30 mm return). Returns nest from the face inwards: the render's return wraps the end of the insulation's return or overlap.
- **Overlap over the frame** with a distance: the layer goes past the opening's edge, over the frame's face (exterior insulation over a frame set on the core: put the frame **From the core**, under **Frame in the wall**). Only a layer wholly outside the frame's face can do it.
- **Flush**, and any layer not named: cut at the opening.

A value is a length in millimetres, or a formula in metres starting with = (`= min(0.025, layer.thickness)`), which can read `layer.thickness`, `wall.thickness`, `frame.depth` and `frame.offset`. **Save as new** copies one of Lapin's closures to change it; a closure changed changes every door and window using it.

Give a closure to a wall type (**Openings' closure** in Wall types: every door and window in its walls), or to a door or window (**Closure** in its Properties, several at once; empty gives it back to its wall type). A door's or window's own closure wins; a wall type's reaches only doors and windows whose type finishes the reveal from the wall (not **material** or **none**, which an IFC import's have). The pieces are parts of the door or window, each in its layer's material (**Reveal (outside)**, **Reveal (inside)**), so 3D, plans, sections, quantities and IFC show them, and the wall's layers are cut back where they line them; the wall's IFC layer set does not change and the closure goes to IFC in the door's or window's intent. A rule that cannot be built (an overlap of a layer behind the frame, a layer the wall does not have) is left flush and the Problems panel says why. The rules apply to the jambs, the head and, when it is given one, the sill; curved walls and arched or round openings keep the reveal's default for now.

The dialog's **Preview** shows the closure as you edit it, built by the engine as a placed window is: the left jamb in plan (outside down), the head and the sill in section (outside left), on a piece of the wall type you choose (the project's first by default), with its frame from the core, the exterior finish or the wall's centre, with or without sills.

Under **Installation joint and rebate** a closure can also give the **Installation joint** round the frame (its width, and its material by name, PU foam when left empty): the hole grows by it at the jambs, the head and a window's sill while the frame keeps its size, the joint is drawn and measured in its material, and the window's quantities give its length (**InstallationJointLength**, for the foam or the tape). With a closure, the window's details also measure its pieces by material (**RevealVolume Render**, **RevealVolume EPS**…) and in all (**RevealVolume**). The **Rebate** (a depth and a width) makes the core in front of the frame stand that far into the opening on the exterior, shielding the frame; put the frame **From the core**, set back by at least the rebate's depth, or the Problems panel says it has no room. In plan the wall's layers are never drawn inside the opening, under a sill or not, so nothing of the wall shows under an exterior sill.

Each edge of a door or window can also have a closure of its own: under **Closure** in its Properties, **Left jamb**, **Right jamb**, **Head edge** and **Sill edge** (left and right as the type is drawn, so they follow the door's or window's hand; select several to set them all). An edge left as **As the whole** takes the door's or window's closure, its wall type's, or the reveal's default. The sill edge is **Left open** (nothing lines the top of the parapet, as before) until it is given a closure; then its returns line the parapet too, the corners closing with the jambs. Where a window has an exterior sill or an interior board, that side's bottom is the sill's: an **Under the sill** rule on the sill edge lays one layer under it instead (30 mm of the exterior insulation under the exterior sill, say), and the wall gives way for it. A door has no sill edge: its bottom is its threshold's.

![Opening closures: Lapin's ETICS closure, the render returned and the insulation over the frame](shots/opening-closures-dialog.webp)

### Data: U-value, fire rating, fittings

**Data…**, under the type in the configurator (and in the properties panel, for the doors and windows selected), opens a box of free text: **U-value**, **g-value**, **Safety glass** (laminated inside, tempered both sides…), **Fire rating** (EI 30, EI2 60-C5…) and **Fittings**; **More data** adds any of your own, such as *Sauna window* or *Frosted glass*. Nothing is chosen from a list. A door or window’s own value wins over its type’s; an empty field falls back to the type’s (shown greyed).

![The data box of a window type](shots/joinery-data.webp)

They are the type’s parameters: the door and window schedules show each as a row, tags read them as `{U-value}`, `{g-value}`, `{Safety glass}`, `{Fire rating}` and `{Fittings}`, and IFC keeps them. The fire rating is `FireRating` of `Pset_WindowCommon` or `Pset_DoorCommon`; a U-value that reads as a number (0.9, or *0,9 W/m²K*) is `ThermalTransmittance` there too, with `GlazingAreaFraction` for a window; the rest is in the set `Lapin_Joinery`.

![A window’s own data in the properties panel](shots/joinery-data-properties.webp)

### Parameters

**Parameters · in schedules**, at the bottom of the configurator, holds the type's own parameters: **+ Fire rating** (kept in IFC's Pset_DoorCommon or Pset_WindowCommon as FireRating), **+ Manufacturer**, **+ Product code**, **+ Website**, or any parameter you name. The type's doors and windows inherit them, and each one becomes a row of the joinery schedules: see [Schedules and charts](schedules.md).

### Door and window styles: classification and plan symbols

**Architecture → Types → Building element types → Door & window styles** (or **Styles…** beside the mark in the configurator) lists the project's door and window types by **Category** (door, window, assembly, curtain wall) and **Type** (hinged and swinging, pivot, sliding, pocket, folding, specialty, opening for doors; fixed, casement, awning, hopper, sliding, pivot, double hung, specialty, opening for windows). For the type you pick:

- **Classification**: its category, type, **Subtype** (a code such as D-01 *Single swing*, D-24 *Multi-panel sliding*, W-12 *Tilt-and-turn*) and **Operation** (manual or automatic / motorised). A type you have not classified is worked out from its panels (a door with one swinging leaf is D-01, a garage door D-51, the default window W-12), and follows them when they change. Once you choose a field the classification is the type's own: changing the panels later does not change it. **Work it out from the panels** gives it back. What does not apply to a type is not shown: a door opening or a fixed window has no operation, and the configurator offers a type of its own classification only its family's panel operations (a sliding door's leaves, no swinging ones), keeping those its panels already have.
- **Plan symbols**: Lapin draws its own symbol at every level of development. **Add plan symbol** names one of your saved symbols (**Lapin's symbol** for none) and the levels it is for: **LOD 100**, **LOD 200**, **LOD 300+** (300 stands for 350 and 400 too). A view at that level draws your symbol at each door or window of the type, at the opening's middle on the wall's centre line, the symbol's top towards the side the door opens to, mirrored with the element's hand and side; **Fit to width** stretches it along the wall to the opening. Nothing is remodelled: set a view's level of development (View → View settings, or the head of Visibility / Graphics) and its plans switch. A symbol you delete leaves Lapin's in its place.
- The preview draws the plan the engine makes at LOD 100, 200 and 300 as the type is saved.

**Apply** saves the classification and the symbols in one undo step; **Edit geometry…** opens the type in the configurator.

**The classification and the panels.** The plan and the 3D always draw the type's panels, never its code. When the code or type you chose is not what the panels make (D-02 *Double swing* on a type with one leaf, a fixed window whose sash opens), the dialog says so in an orange note, **Panels make** beside **Chosen**, and the list marks the type with a warning sign; nothing is changed. You choose which way to go:

- **Apply its geometry** rebuilds the type's panels to the chosen code, in one undo step: D-02 gives two equal leaves meeting in the middle with their swings, across the type's width. The size, the frame, the details, the hardware, the materials, the plan symbols and the classification stay, and every door or window of the type is rebuilt, as after any change to the type. A door keeps its hand and its leaf's infill, and a fanlight over the leaves stays, as one light across them; sidelights go. It is offered for the codes whose geometry is plain: doors D-01, D-02, D-20, D-40, D-41; windows W-01, W-10, W-11, W-12, W-20, W-30, W-40, W-50, W-51, W-60, W-61. The other codes leave a choice (how uneven a leaf-and-a-half is, how many panels slide or fold, where a fixed light goes, a revolving or garage door's settings), so the dialog says *This code has no one geometry to apply*: draw it with **Edit geometry…**.
- **Work it out from the panels** goes the other way: the classification follows the panels again.

Glazing alone is not a mismatch (two glazed equal leaves are still a D-02), and codes the panels cannot tell apart (a centre pivot, a revolving door, an assembly) are only checked against their family's panels.

The dialog keeps one size whatever you pick: the list of types, the form and the preview each scroll in their own pane.

![Door and window styles: a door classified D-05, its plan at LOD 100 drawn by the user's symbol](shots/joinery-style-manager.webp)

In IFC a type you classified carries `Category`, `Family`, `ClassificationCode` and `OperationMode` in `Lapin_Joinery`, and its doors and windows `HasDrive` in `Pset_DoorCommon` or `Pset_WindowCommon` (true when automatic); a revolving door (D-50) is written with the OperationType `REVOLVING`. A type left to be worked out exports as before.

## Sunshades

**Architecture → Sunshade** (<kbd>SN</kbd>) puts a sunshade on the door or window you click: sized to its opening, past its jambs, over its head or across it, and it follows the window when it moves. **Sunshade along a facade** takes two points: on a wall it runs along that wall's exterior face, anywhere else along the line, out to its right. The bar of both tools picks the type, or a style a new type is made from. While either tool is on, **Properties** shows what it will put down before you click, as a wall's or a floor's tool does: the type (or the style, with **Make the type now**), the type's parameters (a change there goes to the type, so every sunshade of it follows), and this sunshade's own values: **On the other face**, its own **Projection**, a shutter's or blind's **Lowered**, and along a facade its **Height**; **Type's values** clears them, **Edit types…** opens the types.

The kinds:

- **Canopy**: a slab, louvred or glass, with its projection, thickness, tilt and a fascia, on brackets, tie rods or posts;
- **Vertical fins**: their depth, thickness, spacing and angle, rails top and bottom;
- **Louvres (brise-soleil)**: horizontal blades, flat, aerofoil or box, their depth, spacing and angle, off the wall, between end plates;
- **Egg-crate**: horizontal and vertical plates together;
- **Perforated screen**: a plate off the wall, with round or square holes or slots, their size and pitch;
- **Awning**: fabric on a slope, a valance, a cassette and folding arms;
- **Pergola**: rafters, a beam, slats on top and posts to the floor;
- **External venetian blind**: slats, how far it is lowered, its head box and guide rails; its slats turn up to 90°, closed. A negative **Off the wall (negative: into the reveal)** sets it into the reveal, between the jambs, its box at the top of the opening;
- **Roller shutter**: a box, a curtain of slats (PVC or aluminium) in its guide rails and a bottom slat. **Box** says where the box is: **Monoblock (over the window, in the wall)**, the usual one in new buildings, an insulated box on top of the window frame inside the wall's thickness, behind the lintel and the facade's finish; the wall's opening grows by the box's height, the window stays where it stood and the lintel goes over the box; **On the facade**, square or rounded, over the opening, its rails beside the jambs (for an existing window); **In the reveal**, at the opening's top. Its box height and depth, how far it is set into the reveal, the rails' width and depth, the slats' height and thickness, the bottom slat, the box's U-value and sound reduction Rw (indicative values: set your manufacturer's), and the materials of the curtain, the box and the rails. A monoblock box set into the reveal has the wall in front of it (**Wall in front of the box**, on by default): over the box's height the wall's outer layers run on across the opening as deep as the box is set back, closing the recess, so from outside only the slats and the guide rails show: the facade's finish, and the brick too when the box sits deeper than the finish. Plans cut through the box, sections, 3D, the wall's faces and its quantities all show it; untick it to leave the recess open. Under that covering the facade's finish returns, from the face back to the box's front, as the window's reveal does at a head (**Finish returned under the box**, on by default: the box's front piece is only an inspection cover); untick it to leave the covering's underside bare. The reveal never runs into the box, and a box with no wall in front of it has no head finish on its side.

**Sunshade types** (in Types) edits a type: its kind and every parameter of it, its materials, beside the drawing of it from outside, in section and in plan. Changes wait in the dialog until **Save type** (one undo step; every sunshade of the type follows), as in **Floor types**; leaving a type or the dialog with changes not saved asks first. Beside it, **Duplicate** and the arrows that move the type in its list, **Save to library** (a type pack for other projects), **Delete type** (refused while sunshades use it) and **Draw with it** (the sunshade tools put it down from then on). A new type starts from a style: a concrete canopy, a timber canopy on brackets, a glass canopy on tie rods, a louvred canopy, a tiled hood, a brise-soleil, vertical fins, a concrete egg-crate, a perforated Corten screen, a fabric awning, a timber pergola, an external venetian blind, a roller shutter with a monoblock box, on the facade or in the reveal; **Save as style…** keeps a type as a style of the project.

![A canopy's properties after the noon helper](shots/sunshade-properties.webp)

Selected, a sunshade shows its type, what it stands on and its own **Projection** (empty: its type's). A roller shutter or a blind shows **Lowered**: 0 up (open), 1 down (closed), anything between partly lowered, for this one only; **Up** and **Down** set it at once, **Type's state** gives it back to its type, whose **Lowered (0–1)** every one of it follows. **Full shade at noon, 21 June** works out, for a canopy, an awning or a pergola over a window, how far it must project so that the whole window is in shade when the sun is highest on the longest day, at the project's place (**Manage → Location**; Bucharest until one is set), and sets it. On a south facade at 45° N the sun is 68.4° high then: a window 1.5 m high under a canopy 150 mm over its head needs 650 mm. Its grips drag its ends along the wall or line and its projection.

![The sunshade types: louvres, from outside, in section and in plan](shots/sunshade-types.webp)

Plans draw a sunshade over the cut dashed, one crossing it cut (fins, a screen) and one under it seen; elevations, sections and 3D show its body, with the hatch of its material, and it casts its shadow with the rest (**View → Sun and shadows**). **Sunshade schedule** lists them by type with where they stand, their length and projection, how many and the area they shade; their quantities (length, projection, area, volume) take the cost articles of their type. **Roller shutter schedule** lists the roller shutters by type and size, with their box, the windows they are on, how many, the box's length, the curtain's area (between the rails, down to the sill), the guide rails' length and the box's U-value; a window's or door's **Roller shutter** field names its shutter in the joinery schedules. In IFC they are IfcShadingDevice of an IfcShadingDeviceType: an awning AWNING, an external blind JALOUSIE, a roller shutter SHUTTER (written over its parts, the box, the curtain, the guide rails and the bottom slat, the box with its U-value and Rw in `Lapin_RollerShutterBox`), louvres LOUVER in IFC 4.3 (user-defined in IFC4), the others user-defined (Canopy, Fins, Egg-crate, Screen, Pergola); Lapin reads them back as they were.

![Sunshades in plan](shots/sunshades-plan.webp)

![A canopy, louvres, fins, an awning, a pergola and a blind in 3D](shots/sunshades-3d.webp)

![Roller shutters: a monoblock box over the window in the wall, a box on the facade, a box in the reveal](shots/roller-shutters.webp)

## Tags in plan

**Annotate → Door & window tags** puts a marker on each door and window of a plan: a line across the wall, the mark outside, and the size and sill inside. To change how the tags look, go to **Manage → Drafting standards → Tags**.

### Sizes a tag can write

A marker's texts (**Text (outside)**, **Inside**) read these sizes of the door or window, in the tag type's unit:

- `{width}`, `{height}`: the door's or window's size, as before.
- `{openingWidth}`, `{openingHeight}`: the wall opening, the hole the door or window fills (the hole an imported file cuts round it, where that differs).
- `{clearWidth}`, `{clearHeight}`: the clear opening inside the frame, as Polish and Czech drawings give it (door 800/1970). The width is the width less the frame's face on both jambs; the height is the height less the head's frame and, at the bottom, a door's threshold or a window's bottom frame. For an arched head the height runs to the inner top in the middle; a round window takes the ring's inside. A 900 × 2100 door with a 60 mm frame and a 20 mm threshold is 780 × 2020 clear. Where the local rule leaves the threshold in (the Czech one: the void less the frame only, 2050 with a 50 mm frame is 2000), untick **Manage → Drafting standards → Project → Door clear height less the threshold**: the same door is then 780 × 2040, in tags, rules, schedules and formulas alike. A window's bottom frame is taken off either way.
- `{sill}`: the sill over what it is measured from; `{sillFinished}`: over the wall's finished floor, whatever the sill is measured from.
- `{frameWidth}`, `{frameDepth}`: the frame's face width (what each jamb and the head take off the opening) and its depth across the wall. Frameless glass has no face (0) and is as deep as its glass. A formula takes the frame off a size: `{= openingHeight - frameWidth}` writes 2040 for a 2100 door with a 60 mm frame.

The tag type's **Unit** is **mm**, **cm**, **dm**, **m**, **ft-in**, **in** or **as the project**. Decimetres write the sizes as Nordic drawings give them: a 900 × 2100 door is *9×21*, a 1000 × 1300 window *10×13*. Each window's own sill goes in the same text: an **Inside** of `W{width}×{height}/{sillFinished}` in decimetres writes *W10×13/8* for a window whose sill is 800 mm over the finished floor, and each window of the type writes its own sill.

A symbol drawn as the marker reads them too. Tag rules read them in metres (`clearWidth < 0.8`). Elsewhere (box tags, labels, schedules, formulas) `clearWidth`, `clearHeight`, `openingWidth`, `openingHeight`, `sillFinished`, `frameWidth` and `frameDepth` are worked-out fields in millimetres, listed in the field pickers.

### Built-in markers and the bubble layout

In **Manage → Drafting standards → Tags**, **+ Built-in marker…** adds a ready-made marker after a national convention, as a tag type of your own to change:

- **Door marker (Polish: bubble, clear opening)**: a line from the middle of the frame, 60 cm out, to a 30 cm bubble holding the mark. The clear width goes over the line and the clear height under it, the width always on top whichever way the door turns. The fire rating (`{FireRating}`) goes at the middle of the frame, only on doors that have one.
- **Window marker (Polish: bubble, wall opening, sill)**: the same line, also running into the room to 10 cm past the wall's interior face. The wall opening's width goes over the line and its height under it, and the sill over the finished floor sits at the line's interior end.
- **Door marker (Czech: clear opening 800/1970)**: the usual marker, its mark outside and the clear size in millimetres inside.

Choose the type in **Annotate → Door & window tags**, or by a tag rule. Adding one again makes a numbered copy. The markers a project starts with stay as they were.

![Polish door and window markers: lines from the frames to bubbles with the marks, the clear and wall opening sizes over and under them, the sills inside](shots/tag-bubble-markers.webp)

**Marker…** beside an opening's tag type sets its layout: **line across the wall** (the usual one) or **line to a bubble**. For a bubble, it sets the text **Over the line**, **Under the line** and **At the origin**, and the lengths in the building's centimetres (the drawing scales them): **Line length**, **Line origin offset** (out of the building +, into it −), **Line inside past the wall** (empty: the line starts at its origin), **Bubble diameter** (0: the mark alone), **Origin text offset** and **Inner text offset**. **Text (outside)** goes in the bubble and **Inside** at the line's interior end. Every text keeps its grips in the plan.

![Marker… for the Polish door marker: the bubble layout, its texts and lengths](shots/tag-marker-editor.webp)

### Editing a marker on screen

Each marker can be laid out by hand, part by part. Click its line or one of its texts to select it: every text then has a square grip (drag it to move the text) and a round one past its end (drag it to turn the text), and each end of the line has a grip (drag it to lengthen or shorten the line; the text at that end goes with it). Ctrl/⌘-click a grip to put that part back as it was. Each drag is one step to undo. With several markers of the same plan selected, a part dragged on one changes the same part of all of them.

![A door's marker selected: a grip for each text, its turning grip, and one at each end of the line](shots/marker-grips.webp)

![The mark moved and turned, the outer end of the line drawn out](shots/marker-edited.webp)

The edits belong to the marker, and so to that plan: the same door can be laid out differently in another plan. They are kept along and across the wall, so they follow the door when it moves, turns or flips to the other side. In the marker's properties, **Marker** lists its parts: type a text's turn in degrees or an end's reach in paper millimetres, put one part back with ↺, or all of them with **Put the label back**. The engine draws markers as edited, so sheets, PDF and DXF print them the same.

![A marker's parts in its properties](shots/marker-properties.webp)

Whether the texts lie across the marker's line (along the wall, as by default) or along it is set for each tag type, in **Manage → Drafting standards → Tags**, column **Text direction**: **perpendicular to the tag line** or **along the tag line**. Either way they are drawn upright, never upside down; a text turned by hand is kept upright too.

![The door marker's texts along the tag line](shots/marker-along.webp)
