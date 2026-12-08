---
title: Drafting and the command line
order: 80
summary: Type commands as in CAD, snap to points, move and copy, draw lines, and annotate with dimensions, text and tags.
---

## The command line

Type a tool's letters anywhere in the window, then press <kbd>Enter</kbd>. For example, type <kbd>WA</kbd> for a wall, <kbd>CO</kbd> to copy, <kbd>M</kbd> to move, or <kbd>L</kbd> for a line. The command line at the bottom shows what the tool needs next. You can click a point or type a length, an angle or coordinates.

**Prompt history (F2).** <kbd>F2</kbd> opens a window with the command line's whole history, as AutoCAD's and BricsCAD's: each command started, each prompt with what you typed or that you clicked, and what the command answered. Select lines with the mouse and copy them, or copy it all with the button at its top; <kbd>F2</kbd> again, <kbd>Esc</kbd> or its × closes it. The key can be changed in the shortcuts (**Command line: Prompt history**). The line under the view still shows the last two lines.

![The prompt history (F2): the commands, their prompts and what was typed or clicked](shots/prompt-history.webp)

Typed coordinates are in the project's unit, as the lengths beside the cursor are: in a project in millimetres, `@4000,4000` after the first corner of a rectangle makes it 4 m by 4 m, and `4000<90` is 4 m straight up.

![Copying a wall: after the base point, the command line and the live input show the length and angle to the mouse](shots/command-line.webp)

**The box by the cursor.** While a segment is drawn, the small box beside the cursor shows its **L**ength and **∠** angle, and you can type into it without clicking anywhere: the digits (with a unit, if you like: `240cm`, `2.4m`) go to the focused field, <kbd>Tab</kbd> moves to the other, <kbd>Enter</kbd> takes the point and <kbd>Esc</kbd> clears what you typed. From the second point of a line, a polyline, a wall or a beam (or from a first point on a wall or beam) a third field, **∡**, is the angle to the previous segment (or to that wall or beam), drawn as an arc at the segment's start; <kbd>Tab</kbd> reaches it, and the angle typed there sets the direction on the side the cursor is (see [Angular temporary dimensions](walls.md#angular-temporary-dimensions)). For a rectangle (the drafting **Rectangle**, a floor or any other tool that is drawn as one) the box opens on the **W**idth and **H**eight, like `@2000,1500` on the command line: after the first corner, type the width, <kbd>Tab</kbd> (or a comma), the height, <kbd>Enter</kbd>. Press <kbd>Space</kbd> (or click the mode button in the bar over the view) to switch to *Length ∠ Angle* and back. In *Width × Height*, <kbd>Tab</kbd> or a comma goes from the width to the height, and the values are signed as on the command line: a negative width puts the rectangle to the left of the first corner, a negative height below it. A field left empty follows the mouse. Each rectangle tool remembers its own mode. A click takes what is typed, as <kbd>Enter</kbd> does: type `145` after the first point of a copy, then click, and the copy lands 145 away along the direction of the click (the click gives only the direction; with width and height, only the sign of an empty field).

**Coordinates in the box.** Type `#` in the box for absolute coordinates: its fields become **X** and **Y** (marked ABS), the point's place in the plan, or in the UCS when one is set. Type `@` for relative ones, **ΔX** and **ΔY** from the last point (marked REL). A comma goes from the first field to the second, so `4000,2500` typed into a fresh box (a length, then a comma) is the absolute point (4000, 2500), as on the command line, where `#4000,2500` reads the same. While measuring, or with an end kept on its line, the comma stays a decimal comma (`1,5`). After the point is taken, the box goes back to length and angle. **DYN** in the command line's bar (<kbd>F12</kbd>, *Dynamic input*) shows or hides the box: off, what you type goes straight to the command line, and anything typed in the box is dropped. **CEN** (in plans and drawings) shows the centres of arcs and circles all the time, the curved walls', beams', railings' and drafted ones'; off, they show for what is selected or under the cursor. The centre, quadrant, tangent and perpendicular snaps take curved elements as they take drafted arcs.

![The rectangle's box in Width × Height: 2000 wide and 1500 below the first corner](shots/rectangle-box.webp)

**Rotate.** The ribbon's **Rotate** (and **Modify → Rotate**) works with three clicks: the **hinge**, a **reference point** (where the thing points now: click on the edge you want to straighten) and a **target point** (where it must point). The selection turns in the preview as you move, the angle shows at the cursor, and snapping and polar tracking help you aim. The turn is the difference between the two directions, whatever the UCS. At any step you can type instead: an angle at the reference step is the turn itself (`30`), and an angle at the target step is the new direction, measured from the UCS's X axis. <kbd>C</kbd> turns a copy and leaves the original. Typing **ROTATE** (or <kbd>RO</kbd>) on the command line gives AutoCAD's: the base point, then the angle (typed, or a point measured from X), with **[Reference/Copy]**; <kbd>R</kbd> there is the same reference flow.

Every tool shows its letters in its tooltip; you can change them in **View → Keyboard shortcuts…** (see [The interface and shortcuts](interface.md)). These are the ones used most:

| Model | | Draft | |
|---|---|---|---|
| Wall | <kbd>WA</kbd> | Line | <kbd>L</kbd> |
| Opening as a door, a window | <kbd>DR</kbd>, <kbd>WN</kbd> | Polyline | <kbd>PL</kbd> |
| Floor | <kbd>SB</kbd> | Rectangle, circle, arc | <kbd>REC</kbd>, <kbd>C</kbd>, <kbd>A</kbd> |
| Roof | <kbd>RF</kbd> | Move, copy | <kbd>M</kbd>, <kbd>CO</kbd> |
| Stair, room | <kbd>ST</kbd>, <kbd>RM</kbd> | Rotate, mirror, scale | <kbd>RO</kbd>, <kbd>MI</kbd>, <kbd>SC</kbd> |
| Column, beam | <kbd>CL</kbd>, <kbd>BM</kbd> | Offset, trim, extend | <kbd>O</kbd>, <kbd>TR</kbd>, <kbd>EX</kbd> |
| Section | <kbd>SE</kbd> | Fillet, chamfer | <kbd>F</kbd>, <kbd>CHA</kbd> |
| Measure | <kbd>ME</kbd> | Hatch, text | <kbd>H</kbd>, <kbd>T</kbd> |
| Fit everything | <kbd>ZE</kbd> | Erase | <kbd>E</kbd> |

## Measuring

**Measure** (<kbd>ME</kbd>, the second quick tool, or **MEASURE** or **DIST** on the command line) measures without drawing anything: click points in a plan, a section or an elevation, snapping as you go, and press <kbd>Enter</kbd>. While you click, the live input shows each leg's length and angle; at the end the notice gives the total length, each leg (for one leg, its Δx, Δy and angle) and, from three points on, the area they enclose. In the 3D view the points snap to the model's corners, edges and faces, and to a point cloud's points; when they are at different heights the notice gives the true length in space, with Δz. Its bar has two modes: **Distance** (the chain, its running total shown in the 3D view's chip) and **Area** (a closed outline: its area and perimeter in the plane that best fits its points, the plane's tilt from level said at the end).

While you measure a distance, in a plan, a section, an elevation or the 3D view alike, each leg you have placed has its length written at its middle and the running total stands beside the cursor. The chain's first point is a snap: click back on it (from the fourth point on) and the chain closes there; the total then says the loop's area too ("Total 14.00 m · closed, area 12.00 m²"), while the pointer is on the first point and in the notice at the end.

![Measure in a plan: each leg's length, and the loop's area back on its first point](shots/measure-plan-loop.webp)

The angle at every corner where two legs meet stays written inside the corner while you go on, not only the last one. Once a loop is closed it stays drawn until your next click or <kbd>Esc</kbd>: the outline shaded, each leg's length, each corner's inside angle (a re-entrant corner's over 180°) and, in the middle of the loop, its area with its perimeter (Σ) under it, easier to read than the notice. That click only lets the loop go; the next one starts a new measure, and <kbd>Esc</kbd> keeps the tool on.

![Measure: a closed loop held with its legs, its corners' angles and its area in the middle](shots/measure-loop-held.webp)

## Snaps and helpers

Lapin snaps to the ends, middles and intersections of what is drawn, and to the grid. <kbd>F3</kbd> turns snapping on or off, <kbd>F8</kbd> ortho and <kbd>F10</kbd> polar tracking. Their state shows at the bottom right of the view. Snaps take only what the view shows: an element its Visibility / Graphics hides (its category, a filter, a link, a phase) or that lies outside its view range draws nothing, so it offers no point to snap to, in plans, sections, elevations and 3D. With the modelling lines shown instead of the drawing (the pen button at the top of the plan), every line on the screen snaps.

**Which snaps.** A right click on **SNAP** (or the ▾ beside it) lists the object snaps: **Endpoint**, **Midpoint**, **Intersection**, **Centre**, **Quadrant**, **Perpendicular**, **Tangent**, **Nearest**, **Wall axis** and **Grid axis**, each on or off, then **Snap to the grid** and the polar tracking angle (every 5°, 10°, 15°, 22.5°, 30°, 45° or 90°). The same choices are in **File → Preferences… → Grid and snaps**, and they are kept for the next start.

![The snap menu under the plan](shots/snap-menu.webp)

**Wall axis.** In a plan the cursor snaps to a wall's axis, the line the wall is placed by (the dash-dot line shown on a selected wall): anywhere along it, marked *wall axis*, and to its two ends and its middle (on a curved wall, the middle of the arc). It helps to start a wall, a dimension or a line from the middle of another wall's thickness. A wall that keeps a reference line (a face, or an offset: see [The line you draw on](walls.md)) lends that line too, with its ends. The ends and crossings of the drawn lines still go first: where a corner and the axis are both under the cursor, the corner is taken. Along a line, the nearer of the axis and the wall's face wins.

**Grid axes and Grid only.** The axes of a grid (IfcGrid) now snap in plans, as the **Grid axis** snap (in the SNAP menu and the override menu, on at first): the **ends** of an axis, the **crossing** of two axes (an axis counts as reaching 0.5 m past its end), the foot of the **perpendicular** from the previous point, and anywhere **along** an axis. For drawing a building on its grid there is also a lasting mode, **Grid only**: the **GRID** button beside SNAP (or *Grid only* in the SNAP menu) turns every other snap off, whatever the menu has on, even SNAP itself, so only the grid's axes, their crossings and their ends snap; the guide lines and the snap-to-grid are off too, while ortho and polar stay yours. <kbd>Esc</kbd> turns it off once no command is running (while one is, Esc cancels the command first). Typing <kbd>GRID</kbd> while a point is asked is the one-point override, like <kbd>END</kbd> or <kbd>AXI</kbd>. A snap override (Ctrl + right click) for one point still wins over Grid only, and *No snap* too.

**Tangent.** While drawing a line, a polyline or a wall from a point, bring the cursor near a circle, an arc or an ellipse: it snaps to the point where the line from the previous point just touches the curve, marked *tangent*. Drafted curves, curved walls (their faces and axis) and the curved edges of floors, ceilings and roofs are touched exactly, not their drawn segments.

**Which snap goes first.** Endpoint, then Intersection, Wall axis (its ends and middle), Midpoint, Tangent, Centre, Quadrant and Perpendicular; last a point along a line (Nearest or along a wall axis, the nearer one). Both new snaps are on at first; turn either off in the snap menu or in Preferences.

**Snap override for one point.** While a tool or a command waits for a point in a plan, section, elevation or drafting view, hold <kbd>Ctrl</kbd> and right-click (<kbd>Cmd</kbd> + right click works too, and on a Mac a <kbd>Ctrl</kbd> + click is a right click already) to open a small menu at the pointer with the same snaps as the SNAP menu (Endpoint, Midpoint, Intersection, Centre, Quadrant, Perpendicular, Tangent, Nearest, Wall axis, Grid axis), **No snap (for this point)** and **Snap settings…**. The one you choose is the only snap the **next** point takes, even if SNAP is off or the snap is off in Preferences; a note beside the cursor reads *Snap: Midpoint · Esc cancels*. Once the point is taken, or when you press <kbd>Esc</kbd> (the command goes on), your running snaps return. A plain right click keeps its meaning (finish a step, the context menu). The AutoCAD way works too: while a point is asked, type a snap's code on the command line and press <kbd>Enter</kbd>: <kbd>END</kbd>, <kbd>MID</kbd>, <kbd>INT</kbd>, <kbd>CEN</kbd>, <kbd>QUA</kbd>, <kbd>PER</kbd>, <kbd>TAN</kbd>, <kbd>NEA</kbd>, <kbd>AXI</kbd> (wall axis), <kbd>GRID</kbd> (grid axis) or <kbd>NON</kbd> (no snap); a keyword of the command itself with the same letters goes first. Ortho, polar tracking and the grid still apply to a point taken with *No snap*. The 3D view's inference has no override.

**The grid.** The plan's grid is **adaptive** at first: its step follows the zoom. In **Preferences → Grid and snaps** choose **Fixed** and type its step (for example 100 mm or 1 m) and every how many lines one is drawn heavier. The grid then keeps that step at every zoom, and the cursor snaps to it where no object snap takes the point. Where the **Nearest** snap holds the cursor on a line or curve and the grid is on, the point slides along it to the nearest grid line, so one coordinate comes from the object and the other from the grid (no values like 1016.18). When the step is too fine for the zoom, only its heavier lines are drawn. The 3D view's ground grid takes the same step.

**The grid step in use.** The chip beside **GRID** under the view (a number such as *50 mm*) is the step the cursor snaps to **now**: with the adaptive grid it changes as you zoom (50 mm zoomed in, 500 mm zoomed out), with a fixed grid it stays. Click it to snap to the grid or not, to follow the zoom, or to pick one fixed step (10, 25, 50, 100, 250, 500 mm or 1 m; **Other step…** opens Preferences). A door or window placed along a wall also goes to this step, measured from the wall's start.

![The grid step chip and its menu](shots/precision-grid-step.webp)

**Divisions and distance from an end.** Two more object snaps, off until you tick them (SNAP menu or Preferences → Grid and snaps), add points along every edge, drawn line and wall axis: **Divisions** cuts it into equal parts (3 and 4 at first: thirds and quarters; type others, such as `5, 6`, in Preferences), and **Distance from an end** puts a point a set distance in from each end (500 mm at first, any value in Preferences). Type <kbd>DIV</kbd> or <kbd>DIS</kbd> for one point only. The middle stays the Midpoint's.

**Extension.** As in AutoCAD, rest the pointer on the end of a line, an arc, an open polyline or a wall's axis for a moment (its Endpoint marker showing): the end is acquired, marked with a small cross. Move away past the end and the pointer holds on its continuation, drawn dotted: straight on for a line, round the same circle for an arc or an arc side. The marker says **extension**. It is how you lengthen an arc at its radius (drag its end grip onto its own extension) or put a point exactly in line with an edge. Up to four ends stay acquired until the command ends. It is on by default; untick **Extension** in the SNAP menu or Preferences to turn it off, or type <kbd>EXT</kbd> for one point. It works in the 3D view too, on the bodies' straight edges.

**Horizontal and vertical.** While you draw a wall, a line or any segment from a point, or drag an end grip, bring the pointer close to making the segment exactly horizontal or vertical: a dashed guide runs from the point it starts at (the previous point, a dragged end's other end, either neighbour of an outline's corner) and an **H** or a **V** shows beside the cursor. Click or let go there and the point lands exactly on that line. It goes before a nearby snap that lies just off the line (an end 3 cm too high no longer pulls the wall crooked): the snap still wins when the pointer is closer to it than to the line, and a snap near the line gives its own position along it, so the end is horizontal and in line with that point. With a UCS set, horizontal and vertical follow its axes. Ortho (<kbd>F8</kbd>) still holds every point square; this works without it.

![The Extension snap: an arc's end acquired, the pointer held on the dotted continuation of its circle](shots/snap-extension.webp)

**Insertion anchor.** Which point of a column sits at the cursor: pick one of the nine points of its box (corners, edge middles, centre) in the small 3×3 selector in the Column tool's bar, or press <kbd>F4</kbd> (<kbd>Shift</kbd>+<kbd>F4</kbd> for the previous one). The ghost shows the column where it will stand, with a cross at the anchor. A door or window has three along the wall: its left edge, its centre or its right edge (as you see them on the screen). On an object snap (a wall's midpoint, an end, an intersection), the anchor goes exactly on the snapped point, so a window with its centre anchor clicked on a wall's midpoint is centred on the wall; with no object snap it moves along the wall by the grid step. Each tool remembers its choice. The anchor only helps placing: nothing of it is stored in the element.

![The Column tool with its anchor selector: the bottom left corner at the cursor](shots/precision-anchor-column.webp)

![The Window tool: its left edge at the cursor](shots/precision-anchor-window.webp)

![The bar under the view with the Column tool: its anchor selector, its options and the snap switches](shots/precision-bar-column.webp)

![The bar with the Window tool at a narrow width: it wraps onto a second row](shots/precision-bar-window-1280.webp)

![Measure in a section: its length and angle read at the cursor](shots/precision-measure-section.webp)

**A temporary reference point.** While a drawing or placing tool waits for a point, point at a corner (a snap) and press <kbd>F6</kbd>: that spot becomes a temporary 0,0. Beside the cursor the box now reads **ΔX** and **ΔY** from it; type them (<kbd>Tab</kbd> goes to the next, <kbd>Enter</kbd> takes the point), or just click. <kbd>F6</kbd> again on the same spot, <kbd>Esc</kbd> or the next click drops it. It works in plans and in sections and elevations.

![ΔX 2000 and ΔY 1500 typed from a corner](shots/precision-datum.webp)

**A crosshair across the view.** Preferences → Grid and snaps → Cursor: lines through the aimed point across the whole view, as in AutoCAD, to see its alignment with walls and grid lines. Off at first.

**UCS.** A user coordinate system, as in AutoCAD: type **UCS** on the command line, click its origin, then a point on its X axis (<kbd>Enter</kbd> keeps the angle). **W** goes back to the plan's own axes (World), **B** puts it on the project base point, **S** on the survey point with its axes east and north, and **R** turns it by an angle you type. The **UCS** chip beside SNAP shows when one is set, and its menu offers the same. In a UCS, typed coordinates (`x,y`, `@dx,dy`, `d<angle`), ortho, polar tracking and the grid follow its axes, and its icon (X red, Y green) stands at its origin. The UCS is kept in the project, and setting it is one undo step.

![A UCS turned 30°: its icon and the grid along its axes](shots/ucs.webp)

## Selecting

Click an element to select it; <kbd>Shift</kbd>-click adds to the selection. To select several at once, drag with the left button where nothing is selected. Dragged to the right, the box is blue and takes what lies wholly inside it (a window); dragged to the left, it is green and dashed and takes everything it touches (crossing), as in AutoCAD. Press <kbd>Space</kbd> while you drag and the box becomes a lasso that follows the mouse, keeping the mode the box had; <kbd>Space</kbd> again goes back to the box. On the command line, while a command asks you to select objects, type **WP** or **CP** and click the corners of a polygon, then <kbd>Enter</kbd>: a window polygon or a crossing polygon.

![A lasso in the plan: the box dragged to the right, then Space, and the loop round the two walls it takes](shots/select-lasso.webp)

## Copying and moving

A drafted line's end dragged with <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) held stays on the line's own angle, as a wall's end does ([Walls](walls.md#keep-its-angle-while-you-stretch)).

To copy, select the element and type <kbd>CO</kbd>. Click a base point, then a second point. Lapin keeps copying until you press <kbd>Enter</kbd> or <kbd>Esc</kbd>. **Move** (<kbd>M</kbd>) works the same way.

While you move or copy, a marker stays on the base point and a dashed line runs from it to the mouse, with a faded outline of what you move left where it was until you click or press <kbd>Esc</kbd>. The line and the marker change colour with the snap: green on a snapped point, blue when ortho or polar tracking holds the direction, the accent colour on a tracking line, grey when free. Next to the mouse, Lapin shows how far you have moved: Δx, Δy, the distance and the angle, in the project's units. You can type the distance and the angle there, as when you draw. In the Compact interface, these values are in the status line. Dragging a grip shows the same, and so does dragging a selected element itself, from the point where you pressed; press <kbd>Esc</kbd> before you let go and the element stays where it was.

![Moving a wall: the marker on the base point, the dashed line to the mouse, the wall's ghost where it was and the offset at the mouse](shots/move-trace.webp)

You can also drag instead. Drag the cross in the middle of a selected element to move it. Hold <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) while you drag to leave a copy.

**Nudge with the arrow keys.** Select elements in a plan, a section, an elevation, a drawing or the 3D view and press an arrow key: they move one small step that way, as in Revit. <kbd>Shift</kbd> with an arrow moves them ten times as far; <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) with an arrow does the same as the arrow alone. The step follows the zoom (about four pixels on the screen, rounded to 1, 2 or 5 × 10ⁿ mm, never under 1 mm or over 1 m), so it is fine when you are zoomed in and coarse when you are zoomed out; in **File → Preferences → Grid and snaps → Nudge** you can choose one fixed step (1, 5, 10, 50 or 100 mm) instead. In a plan the arrows go along the screen's axes, so a plan turned on the screen is nudged the way you see it. With a **UCS** set (the **UCS** chip under the view reads UCS, not WCS) they go along the UCS's axes, the axis nearest to the arrow's way, so a building at an angle is nudged along its own walls; in 3D they go along the UCS's axes too, or the world's with none, the ones nearest to the way the camera looks (up is away from you). In a section or an elevation the arrows move along the view and up and down. This is **Move** with a typed distance: a pinned element does not move (and the message says so), a door or window slides along its wall, joins are worked out again, and the temporary dimensions follow as you press. Each press is one undo step (<kbd>Ctrl</kbd>+<kbd>Z</kbd>); the presses of a key held down while the model is still answering are added into one move, so holding an arrow is one step, not dozens. The arrows are the nudge's only when elements are selected and nothing else wants them: not while a tool or command is running, a value is being typed, a field, a list or a tree has the focus, a dialog is open or you are walking in 3D. On a sheet the arrows nudge the selected view's box (1 mm, 10 mm with <kbd>Shift</kbd>). All eight (arrow, <kbd>Shift</kbd>+arrow, each way) are in **Keyboard shortcuts…** (File → Preferences…) under Modify, and can be given other keys.

![A wall nudged with the arrow key in a UCS turned 30°: it moved along the UCS's X axis, and the angle it makes with the wall it joins is read live](shots/nudge-ucs.webp)

A door, a window or a wall opening moves and copies along its wall: only the part of the move along the wall counts, so typing `500` after the base point slides it 500 along the wall; moved into another wall, it goes into that wall. With its wall selected too, it goes with the wall.

A grid axis moves, copies, rotates and mirrors on its own, or together with other elements. A copy is a new axis of the same grid, named after the last axis that runs its way: with axes 1, 2 and 3, a copy of any of them is 4.

**Array** (**Draft → Modify → Array**, or `ARRAY`) copies drafted shapes, texts and symbols in a row, in a grid, round a centre or along a path, and keeps them an arrangement you change in their properties: see [Arrays of drafting](groups.md#arrays-of-drafting).

### In sections and elevations

**Move** (<kbd>M</kbd>), **Copy** (<kbd>CO</kbd>) and dragging a selected element work in a section or an elevation too, in the view's plane. Along the view, the element moves in plan along the section's line; up or down, it rises or drops by its offset from its level (a wall's or column's base offset, a beam's top offset, a floor's offset). While you drag, its **Offset from level** in the properties follows (a beam's **Top offset (from the level above)**). A door or a window still slides along its wall, and lines drafted on the view move in the view. **Mirror** there takes a vertical line and mirrors the elements across the plane through it, square to the view. Elements do not **Rotate** in a section or an elevation, as that would tip them over: turn them in a plan or in 3D. Drafted lines rotate and mirror any way. A pinned element stays where it is.

![A beam dragged up in the south elevation: its ghost where it was, the offset at the mouse and its offset from the level following in the properties](shots/section-drag.webp)

### Pinning

Pin what must not move by mistake: an imported model, the grid, a survey drawing. Select it and choose **Modify → Pin**, or tick **Pinned** under **Placement** in its properties. A pinned element is not moved, rotated, mirrored, raised, sent to another storey or deleted, and it shows no grips. Its other fields still change: its type, height or material. It can still be copied, and the copy is not pinned. A wall joined to it that moves keeps the pinned wall's ends where they are. Pinning a group pins its members; a group with a pinned member does not move. **Modify → Unpin** (<kbd>UP</kbd>) lets it go again. Any element can be pinned: a wall, a reference from an imported file, a drafted line.

**Linked to.** When the project has a grid or a reference plane, a pinned element's properties also hold **Linked to** (beside **Pinned**): **None**, an axis (**Axis A**) or a reference plane (**Ref plane · its name**). A linked element follows its axis or plane: when you move the axis or the plane, the element moves or stretches with it, though it is pinned. Choosing an axis or a plane pins the element; **None** cuts the link and keeps the pin, and unpinning cuts it too. With several elements selected, the choice applies to all of them. A copy of an axis does not drag the elements linked to the original.

**Elements.** TRIM and EXTEND also take a wall clicked in a plan: trimmed at the walls that cross it, or carried on to the first wall ahead. OFFSET takes elements too: a wall, a beam or a strip footing (a parallel copy, by its axis or between its faces). Two command-line words work on elements: **TRIMEXTEND** (**TE**, Modify → Trim/Extend elements), which trims or extends walls, beams, strip footings, railings, MEP runs, paths and roads, floors, ceilings, roofs, drawn rooms, platforms and the parcel against a boundary you pick first (an element, a grid axis or a drafted line, its line run on past its ends; drafted lines are brought to it too, a line to a wall's face, say), and **SPLITELEMENT** (**SPLIT**, Modify → Split element), which cuts one of them in two where you click (the parcel excepted). See [Trimming, extending, splitting and offsetting walls](walls.md).

**The result before the click.** **Trim**, **Extend**, **Fillet** and **Chamfer**, and **Trim/Extend elements**, show in halftone what a click would make before you click: the line as it would be after the cut or the extension, the fillet's arc with both lines brought to it, a wall's new end with its faces, the curved wall a wall fillet adds. What changes is drawn under it dashed in red, so the piece a trim takes away reads as going. The engine works the result out by running the same command on a copy of the model, so what you see is what the click does; where the command would refuse (nothing crosses the line there), nothing is shown.

## Drafting

The **Draft** tab draws lines, polylines, splines, rectangles, circles, arcs and ellipses. It edits them with offset, trim, extend, fillet, chamfer and join, fills areas with hatches, and organises them on **Layers**. **Import DXF** brings a CAD drawing in as lines you can snap to and edit.

![The Draft tab](shots/ribbon-draft.webp)

**Layers.** A project has one list of drafting layers, whichever way you make them: **Draft → Layers**, the `layer` command, a DXF import, or **Manage → Drafting standards → Layers**. Each layer has a colour, a pen (in paper mm), a line type, **On** and **Lock**; a line drawn by layer takes its colour, pen and line type, so change them in either place and the lines follow. In Drafting standards a layer can also go in a **group**, which shows or locks all its layers at once. Renaming a layer moves its lines with it; removing one moves them to layer **0**, which always stays. Projects from older versions that had layers of their own in Drafting standards get them added to the list when they open; a layer both lists had keeps the drafting layer's values.

**A line's own line type and pen.** Select a drafted line, polyline, rectangle, circle or arc: **Properties** shows its **Line type** and **Pen** (in paper mm), *by layer* until you choose one of its own, which goes before its layer's; **by layer** beside the pen, or *by layer* in the line type's list, takes it back. Each change is one undo step, and views, sheets, the PDF and the DXF draw it (in the DXF the line keeps its layer, with its own line weight and line type). Among Lapin's line types, **dashdotdot** is the dash dot dot of section lines and phantom lines; **Manage → Drafting standards → Line types** lists each with what it is for.

**Rectangle** (<kbd>REC</kbd>) draws by two opposite corners, or turned (**Rotated**, <kbd>R</kbd> at the first point, or the **Rotated rectangle** button in the command line's bar or the methods palette) by three clicks: the start of its first side, a point giving that side's direction and length (or its length and angle typed in the box by the cursor), then the width: a point (its distance from the first side) or the width typed, on the side the cursor is. The preview follows each step. <kbd>C</kbd> (or **Rectangle** in the bar) goes back to two corners; the way chosen stays for the next rectangle. A rotated rectangle is a closed polyline like the other, one undo step.

**Ellipse** (<kbd>ELL</kbd>) draws a true ellipse: its centre, the end of one semi-axis, then the other semi-axis (a point, or its length typed); the longer one is its major axis. Type <kbd>A</kbd> at the last step for an elliptical arc, then click its start and its end (anticlockwise). It stays an ellipse, laid within a millimetre like every curve, and snaps at its centre and its axes' four ends; its grips move it (centre), turn and stretch it (the major axis's ends) or set its other semi-axis. **Trim** cuts it into elliptical arcs, and a line meets it exactly (**Trim** by it, **Extend** to it). **Offset** gives a polyline, not an ellipse (the curve at a distance from an ellipse is no ellipse), laid within a millimetre of that curve; inwards by as much as its tightest bend it is refused. **Extend** carries an elliptical arc on round its ellipse, and **Fillet** joins a line and an ellipse with an arc touching both (a whole ellipse stays whole; **Chamfer** takes lines only). A DXF's ELLIPSE comes in as an ellipse, and a DXF export writes it back as an ELLIPSE, as it writes circles and arcs as CIRCLE and ARC. In **Edit sketch** elliptical arcs are not constrained yet. **Convert to…** makes a whole ellipse into an elliptical floor or ceiling.

**Spline** (<kbd>SPL</kbd>) draws one smooth curve through the points you click, one after another, its preview following the cursor. <kbd>C</kbd> closes it (three points or more), <kbd>U</kbd> takes back the last point, <kbd>Enter</kbd> finishes it open. It is a drafted shape like the others: it can be offset, trimmed, moved, mirrored, filled or hatched, open or closed, and drawn in every view, and a DXF export writes it as a polyline of its chords. The sketch of a Studio part takes splines and ellipses, and holds their points with constraints and dimensions (see [Parts](studio-parts.md#special-shapes)).

**Finishing with a double-click.** Whatever <kbd>Enter</kbd> finishes while you click points one after another, a **double-click** finishes too, as in Vectorworks: **Polyline**, **Spline**, a chain of **Line**s, a dimension string, **Copy**'s next copies, and the tools that draw an outline, a polyline or a chain (a floor's outline, a wall chain, a room's outline). The double-click's second click places nothing of its own: the last point is where you double-clicked, and no tiny extra side is added. A right-click finishes as before.

**Add, Subtract, Intersect and Merge shapes.** **Draft → Shapes** combines closed drafted shapes into new outlines, as Vectorworks's Add, Clip and Intersect Surface do: polylines (their arc sides too), rectangles, circles, ellipses and splines, closed or not (an open one closes with a straight line back to its start, as its fill does). A fill is not needed: an outline with no fill works the same, and the result keeps the first shape's layer, pen, line type, colour and fill, each still changed on its own in **Properties**. The result is a polyline you edit as any other: arcs of the shapes stay **arc sides** (a circle's piece is one arc side, not many short lines), straight sides in line become one side, and an ellipse's or a spline's piece is laid in short straight sides within a millimetre. Select the shapes, then:
- **Add shapes** (`UNION`, `UNI`): one outline round them all. The shapes must overlap or touch.
- **Subtract shapes** (`SUBTRACT`, `SU`): the **first shape you select** is cut by the others, which stay (with nothing selected it asks for the shape to cut, then the shapes to cut it with, <kbd>Enter</kbd> to subtract). A shape cut in two gives two shapes; a shape inside it leaves a **hole**: the result is still one polyline, its hole joined to its outline by a cut whose two sides are hidden, so the fill leaves the hole empty.
- **Intersect shapes** (`INTERSECT`, `IN`): a new shape of the area they all share; the shapes stay.
- **Merge shapes** (`MERGESHAPES`, `MERGE`): takes lines and arcs too, and draws the outline round every area they close together: four lines crossing at the corners of a room become its closed outline, the ends that stick out left away.

Each is one undo step. With two shapes or more selected, the right-click menu offers the same four.

**Create similar.** Select a drafted line, polyline, rectangle, spline, circle, arc, ellipse or hatch and press <kbd>C</kbd> <kbd>S</kbd>, or choose **Create similar** in the right-click menu or the Modify group: its own command starts (a rectangle turned or not as it is), on its layer, with its fill and its own colour, pen and line type, so the shapes you draw match it until another command starts. A hatch starts **Hatch** with its pattern and scale, a text the **Text** tool in its text style, a dimension the **Dimension** tool at its kind. The right-click menu offers **Create similar** for a selected wall, door, slab or any element a tool places too.

![Draft → Shapes: two overlapping shapes added into one polyline that keeps the circle's arc, and a circle subtracted from a filled rectangle](shots/draft-shape-booleans.webp)

**Offset** (<kbd>O</kbd>) copies a line, a polyline, a rectangle, a circle or an arc at a distance. Type the distance in the project's unit (in a project in millimetres `500` is half a metre; `2m` or `1'6"` say their own unit), click the shape, then the side it goes to; it asks for the next shape until you press <kbd>Enter</kbd> or <kbd>Esc</kbd>. Type **T** (Through) instead and each copy passes through the point you click. A polyline's corners stay sharp (mitred), as in CAD. Offset works in plans, sections, elevations, on reference planes and in the 3D view.

**Explode** (<kbd>X</kbd>, or **EXPLODE**) is the way back from **Join**: select polylines or rectangles and each becomes its lines, one for every side (an arc side becomes its arc), on the same layer with the same pen and colour and in the same group, in one undo step. Circles, arcs, hatches and dimension strings are left as they are, and a selection with nothing to split says so. It works in plans, sections, elevations, on reference planes and on the work plane in the 3D view.

**Hatches and fills.** **Hatch** (<kbd>H</kbd>) fills the closed outline around the point you click. Select a hatch to change its **Pattern**, **Units**, **Scale**, **Angle**, **Background** and **Origin**: the origin is where the pattern starts, X and Y in the view (empty: the view's origin), so a custom pattern can be lined up with the object. A selected hatch also shows a **hatch origin grip** (on its origin, else on its outline's first corner): drag it to where the pattern should start. Moving, copying, rotating or mirroring a hatch takes its pattern with it, origin and angle, so it never slides inside its outline.

**A hatch follows its outline.** A hatch made by clicking inside an area remembers the drafted shapes it was taken from, its outline and its islands: drag a corner of the polyline, stretch the rectangle or change the circle and the hatch fills the new outline. Move or copy the hatch together with its outline and it goes on following it (the copy follows the copied outline); move the hatch alone and it lets go of the outline and stays where you put it. A hatch inside the cut of a wall or a floor, or a shape that is deleted, keeps the outline it was made with.

**A hatch drawn by its points.** **Hatch by points** (**Draft → Fill**, or **HATCHDRAW**; <kbd>D</kbd> while **Hatch** asks for an area) draws the hatch directly, with no shape to fill first: click its corners one after another, then <kbd>Enter</kbd> or <kbd>C</kbd> closes it (<kbd>U</kbd> takes back the last point). It is a closed polyline carrying the hatch as its own fill, its sides hidden, so it is selected, reshaped by its grips (add a corner, make a side an arc) and changed in **Properties** like any filled polyline; **Edges** there shows its outline when you want one. While **Hatch** runs, <kbd>U</kbd> (**Units**) chooses the size of the next hatches: the pattern's own, **Drafting** (the same on paper at every scale) or **Real size** (following the view's scale, so a hatch keeps its proportion to the drawing when you change the scale from 1:100 to 1:50).

![A hatch that followed its rectangle made wider, round the circle in it; a hatch drawn by its points; an open spline filled back to its start](shots/draft-hatch-follows.webp)

**A shape with its own fill.** A closed polyline, a rectangle, a circle or a whole ellipse can carry its own fill or hatch, kept with its outline as one object: select it and set **Fill** in its properties to *solid* or *hatch*, then choose the pattern, scale, angle, background and origin as for a hatch (**remove** takes the fill off). Its grips reshape the outline and the fill follows; moving or turning it carries the pattern along; **Explode** gives back plain lines and arcs. A DXF export writes it as two standard objects on its layer: the outline as one polyline (LWPOLYLINE, with its arc sides as bulges) and a **HATCH** with the same boundary and the pattern's lines (or a solid fill), so it opens in AutoCAD, Vectorworks or BricsCAD as a polyline and a hatch. Drafted hatches are written as HATCH objects too (a hatch that a sheet's viewport cuts stays as lines).

![A polyline with an arc side carrying its own hatch, its hatch origin grip, and a square with a solid fill](shots/draft-filled-shape.webp)

![The Fill fields of a selected shape: pattern, units, scale, angle, background and origin](shots/draft-filled-shape-panel.webp)

**A fill chosen before drawing.** While **Polyline**, **Rectangle**, **Circle**, **Ellipse** or **Spline** runs, the command bar has **Fill**: *none*, *solid* or *hatch*. For a hatch choose its pattern, its units (the pattern's own, **Drafting**: the same on paper at every scale, or **Real size**: following the view's scale, so it keeps its proportion when the drawing's scale changes), scale and angle; **Colour** gives a solid fill a colour of its own (else it takes the line's), **Mask** gives a hatch an opaque background. Every shape you draw from then on takes that fill, in the same undo step as the shape, as Vectorworks' default attributes do; it stays for the session, like the current layer, until you set **Fill** back to *none*. Lines, arcs and the shapes drawn for a role (a Studio profile, a path) take none.

**Open polylines and splines can be filled too.** An open polyline of three points or more (or with an arc side), or an open spline of three points or more, takes a fill like a closed one (so a spline finished with <kbd>Enter</kbd> is filled as one closed with <kbd>C</kbd>): the fill closes with an imaginary straight line from its end back to its start, and the polyline itself stays open, nothing added to it. Its properties say the fill is *closed back to its start* and show its **Fill area**; a DXF export writes the polyline open and the HATCH on the closed boundary.

**Hiding single edges.** Each side of a polyline or a rectangle can be hidden or shown on its own while its fill stays whole, for a fill whose outline is drawn only where it meets other lines. Right-click the grip in the middle of a side and choose **Hide edge** (or **Show edge** to bring it back), or click the side's number under **Edges** in its properties (pressed: drawn; **show all** shows them again). Hidden sides are left out of the view, sheets, PDF and DXF: the sides left are written as open polylines and the fill as its own HATCH on the whole outline. A corner moved keeps the same sides hidden; a vertex added on a hidden side leaves both halves hidden, and a vertex taken out between two hidden sides leaves the joined side hidden. **Explode** leaves the hidden sides out, so you get the lines you saw.

![The command bar's Fill while a rectangle is drawn: none, solid or hatch, its pattern, scale, angle and background](shots/draft-fill-bar.webp)

![A hatched rectangle with one side hidden, and an open polyline whose fill closes back to its start](shots/draft-fill-edges.webp)

**Polylines with arc sides.** A polyline's side can be an arc, as in AutoCAD or Archicad. **Join** (<kbd>J</kbd>) welds lines, arcs and open polylines that meet end to end into one polyline, and an arc stays an arc: its centre and radius are kept, whichever way round it was drawn, and it is not cut into many short lines. So a window frame or jamb profile from a manufacturer's DXF, drawn with lines and arcs, joins into one clean closed outline. Ends within half a millimetre meet; with very small pieces (a profile of a few millimetres) the gap allowed is a hundredth of the shortest piece, so the result does not depend on the units the DXF came in. A DXF polyline whose sides are bulged (LWPOLYLINE with arcs) comes in as one polyline with its arcs, no longer as lines and arcs apart. An arc side snaps at its middle and its centre; **Properties** shows how many **Arc sides** it has and its length and area with the arcs as arcs. Its grips work as AutoCAD's three-point arc: a vertex moves alone, and an arc side on either side keeps its other end and its middle, drawn again through the three (its radius and length change); hold <kbd>Ctrl</kbd>/<kbd>⌘</kbd> *while dragging* to keep the arc side's radius instead, only its length changing; the middle of an arc side draws it through the point you drop it on, its ends staying; <kbd>Ctrl</kbd>/<kbd>⌘</kbd> on a middle adds a vertex there (an arc is halved), on a vertex takes it out. **Offset** moves straight sides square to themselves and arcs about their centres; **Hatch** fills the curved outline; **Explode** gives back the lines and arcs. **Trim** cuts an arc side where lines, arcs or other polylines cross it and what is left of it stays an arc of the same circle; **Extend** carries an arc side on round its circle to the next boundary (a straight end runs on along its line, the arcs elsewhere kept), and **Trim/Extend elements** (<kbd>TE</kbd>) brings an arc end to a boundary either way along its circle. A DXF export writes a drafted polyline as one polyline (LWPOLYLINE) with its arc sides as bulges, so it comes back into Lapin, or opens in AutoCAD, as the same polyline. Ends a little further apart still join if you say so: while **Join** asks for the pieces, type a **Tolerance** in the command bar (empty, it shows the default: half a millimetre, or a hundredth of the shortest piece), or type a length at its prompt (0 goes back to the default); it is kept for the next **Join**, and the command line says the tolerance used. A right-click on a straight side's middle grip offers **Make arc** (it bends out by an eighth of its length; then drag its middle through any point, snapped like any grip), on an arc side's **Make straight**; on a corner, **Fillet corner…** and **Chamfer corner…**, the radius or distance typed. **Convert to…** follows the arc sides: walls along them are curved walls (left, right or centred on the line, the arcs about their centres), and floors, ceilings, floor and wall openings, rooms, railings and curtain walls keep them as arcs; a roof, a balcony, a stair or a skirting, whose edges are straight, takes the arc in short straight pieces laid by the one rule for curves, as do beams, footings and steel members.

**An arc's grips.** A drafted arc has four grips, as AutoCAD's: its centre moves it; each end moves alone, the other end and the arc's middle staying, and the arc is drawn again through the three, so its radius and its length change (dragged onto the other end, it closes into a circle); the middle draws the arc through the point you drop it on, its ends staying. Hold <kbd>Ctrl</kbd>/<kbd>⌘</kbd> *while dragging* an end to keep the radius: the end slides round the same circle, only the length changes (as it does when you drop it on the arc's [Extension](#snaps-and-helpers)); held on the middle, it keeps the centre and changes the radius. Curved walls, curtain walls, beams, strip footings, railings and the curved edges of floors, ceilings and openings have the same grips.

![A drafted arc's end grip dragged: the arc drawn again through its other end and its middle](shots/arc-grips.webp)

**Arcs while drawing a polyline.** In **Polyline** (<kbd>PL</kbd>) type <kbd>A</kbd>, or click **Arc** in the command bar, and each point you click ends an arc that goes on tangent to the side before (from the first point, tangent to the line or arc drawn last when the polyline starts at its end); type <kbd>L</kbd> or click **Line** for straight sides again. **Close** (<kbd>C</kbd>) in arc mode closes the polyline with a tangent arc. A point straight behind the arc's tangent has no such arc and is refused. In arc mode, as in AutoCAD, <kbd>S</kbd> (**Second point**) draws the next arc through a point you click and on to its end; <kbd>R</kbd> (**Radius**) asks its radius (typed, or the distance to a click) and then its end, the shorter way round and turning the way the polyline is heading; <kbd>CE</kbd> (**Centre**) asks its centre, then a point the arc's end lies toward; <kbd>A</kbd> (**Angle**: in arc mode A no longer switches to arcs, they are on) asks the arc's included angle in degrees, anticlockwise when positive, then its end; <kbd>D</kbd> (**Direction**) asks the direction the arc leaves in (a click, or degrees from X), then its end, the arc tangent to that direction rather than to the side before. The command bar has the same options as buttons while arc mode is on. After each, the next point goes on with a tangent arc again.

![PLINE in arc mode: the command bar with Line, Arc and the arc's options Angle, Direction, Second point, Radius and Centre](shots/pline-arc-options.webp)

**Fillet and chamfer on a polyline.** **Fillet** (<kbd>F</kbd>) with both clicks on one polyline, on two sides that meet, rounds that corner with an arc side of the radius you typed, in the same polyline (no separate arc), as AutoCAD does; either side may be an arc side, kept on its circle. **Chamfer** puts a straight side there instead (straight sides only). Fillet also joins a line, an arc or an open polyline's end side (straight or an arc) to another one: each is cut or carried on to where the fillet's arc touches it, an arc side staying on its circle. Each is one undo step. **Chamfer** also cuts a corner with an arc side, its distance measured along the arc. To round or cut every corner of a polyline at once, as AutoCAD's FILLET P, type <kbd>P</kbd> (**Polyline**) at Fillet's or Chamfer's first prompt and click the polyline: each corner gets its arc side (or straight one); a corner whose sides are too short for the radius (or the distance), after the corners before it, is skipped, and the command line says how many were done and how many skipped. Corners already rounded are left as they are. It is one undo step.

![Three lines and a half-circle arc joined into one closed polyline: the arc stays an arc side, with a grip at its middle](shots/polyline-arcs.webp)

![The same polyline with its bottom left corner filleted: an arc side of its own between the two straight sides](shots/polyline-fillet.webp)

![A right-click on a straight side's middle grip: Make arc](shots/polyline-make-arc.webp)

**The edge palette.** A click (not a drag) on a selected polyline's side, its middle grip or the side itself, opens a palette of icons beside it: **Insert new node** (a vertex where you clicked; on an arc side, the arc split into two of the same circle), **Curve edge** (an arc through the cursor), **Edit segment using tangent** (an arc tangent to the side before or after it), **Make straight**, **Offset edge** and, on a closed polyline, **Offset all edges** (its arcs kept as arcs). A click on a vertex offers **Move point**, **Fillet**, **Chamfer**, **Remove point** and **Offset all edges**. A Studio sketch's profile is drawn with the same shapes and takes the same palette. Each choice is one undo step (see *Floors and roofs → The edge palette*).

![FILLET P: every corner of the thin rectangle rounded at once](shots/polyline-fillet-all.webp)

![JOIN with its Tolerance typed in the command bar](shots/join-tolerance.webp)

**Heights on arc sides.** A polyline that carries heights (a DXF's 3D polyline, or a contour at its elevation) keeps them on its arc sides: between the two ends of an arc side the height goes up or down evenly along the arc's length. The 3D view draws it so, **Convert to…** → **Terrain** and the civil tools (roads, tracks, breaklines) read those heights, and a DXF polyline with bulges and an elevation now comes in with its heights. **Explode** gives the straight pieces their heights; an arc piece is flat, so it has none.

Every length the command line asks for is in the project's unit, and the prompt says which: `Depth (mm)`, `Height (ft-in)`. Angles, factors and counts are plain numbers: `90` after **Rotate** is 90° whatever the unit.

### Tracing over a PDF or an image

**File → Import → Import PDF or image…**, or **Draft → PDF or image**, brings a drawing in to trace over: a scanned plan, a photo of a facade, a PDF from another office. It goes into the plan, section or elevation in front, under its drawing.

- **A PDF**: choose the **Page** and the scale its drawing was made to (**Drawn at 1:**). A paper millimetre then measures that many millimetres here, so a 1:100 plan comes in at its true size. The page's lines come in as drafting you can snap to, edit and trace, and its pictures (a scan inside the PDF) as images under them. Either can be left out. The page comes in as one group named after the file, so **Move**, **Rotate** and **Scale** take it whole; double-click it to work on its parts.
- **An image** (PNG or JPEG): give its **Width**; its height follows its pixels. It need not be right: the next step sets it exactly.

**Scaling to a known distance.** With **Then scale it to a known distance** ticked (the default), the import goes straight on to scaling: the image or the PDF's group is selected, and you click two points on it a known distance apart, the two ends of a dimension or of the graphic scale. While you pick the second point, the box by the cursor shows how far apart they are now (↔); type their true distance there (`2400`, `50m`, `3000+250`; the project's unit unless you write one) and click, or press **Enter**. It grows or shrinks about the first point, and the whole PDF, lines and pictures, goes with it. **Esc** leaves it as it came in. Clicked without typing, the distance is asked for after. It is one undo step.

The same tool is there later, whenever you need it: **Draft → Scale image**, **Scale to a known distance…** on the right-click menu of a selected image or PDF, or the button of the same name in its properties.

![Scaling an imported image: the distance between the two points shown at the cursor, the true one typed beside it](shots/trace-scale.webp)

An image is see-through (its **Opacity**, 0.5 by default, in its properties) and is never part of the model: it does not print on sheets unless you leave it in the view.

![A plan printed to PDF, brought into another level to trace over](shots/trace-pdf.webp)

### Drafting in the 3D view

**Line**, **Polyline**, **Rectangle**, **Circle**, **Arc** and the Draft edits work in the 3D view too, with the command line at the bottom. While a command runs, the chip at the top says where you draw: on the active storey's level, or on the reference plane you selected. **Pick a face** in the chip, then a click on a face of the model, makes a reference plane on that face and draws on it. Points snap as on a plan: to the plan's cut lines (the walls' corners and faces) and to what is drafted on the same plane, with ortho and the tracking guides. What you draw is the same drafted element as one drawn on the plan, and shows there too.

![Drafting in the 3D view: the chip says the plane, the line follows the mouse on the storey's level](shots/draft-3d.webp)

### Drafts in the 3D view

What you draft on a plan (lines, polylines, rectangles, circles, arcs) also stands in the 3D view, as lines at its storey's level (the level itself, not the plan's cut height); what you draft on a reference plane, a section or an elevation stands on that plane. Click one in 3D to select it, then move, copy, offset or delete it. **View → Drafts in 3D**, also in **View → View settings** of a 3D view, shows or hides them all; it is on unless you turn it off. Dimensions, texts, tags, hatches and construction lines (the role draft) stay on their views. A DXF brought onto a view lies in 3D too, on that view's plane, with a switch of its own (see [Import and export](import-export.md)).

### Draw order

Where drafted elements overlap, the one drawn later lies on top. To change it, select them (lines, polylines, rectangles, circles, arcs, hatches and fills, texts, dimensions, tags, a DXF's shapes), right-click and choose **Bring to front**, **Bring forward**, **Send backward** or **Send to back**; **Draft → Order** and **Annotate → Order** have the same, with <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>]</kbd>, <kbd>Ctrl</kbd>+<kbd>]</kbd>, <kbd>Ctrl</kbd>+<kbd>[</kbd> and <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>[</kbd> (⌘ on a Mac). Forward and backward step past the next element the selection overlaps. Drafting draws over the model's own drawing; **Send behind the model** puts it under the walls' cut and the seen lines (a hatch under a wall), and a click there then takes the wall; **Bring to front** or **Send to back** bring it over the model again. On the command line, **DRAWORDER** (**DRO**) asks for the objects, then **Above objects** or **Under objects** (click the elements they go above or under, then <kbd>Enter</kbd>), **Front**, **Back** or behind **Model**. The order belongs to the view, is one step to undo, and sheets, the PDF and the DXF print it as you see it; what you draw afterwards comes on top.

A shape with a fill covers what lies under it, its outline included: a solid fill (**Colour**) or a hatch with a background (**Mask**) hides the fills and the edges of the shapes behind it, as in Vectorworks. A hatch without a background stays transparent: only its lines are drawn over what is under it. Two overlapping fills of the same colour make one area, with no gap where they overlap. Sheets and the PDF draw it the same way, and the DXF writes the entities in that order.

![Two fills of one colour overlapping as one area; a green fill covering the edges under it; a hatch without a background showing its lines only; a Mask covering what is under it](shots/draw-order-fills.webp)

![Right-click on a selected fill: the draw order](shots/draw-order-menu.webp)

![Brought to the front, the grey fill covers the text](shots/draw-order-front.webp)

## Annotating

The **Annotate** tab has the dimensions, text, grid axes, levels and tags. A dimension reads the model, so it updates when a wall moves. How text, dimensions, axes and tags look is set in **Manage → Drafting standards**.

**Text** (Annotate → Text): click where the text starts (a **Text box**: drag its box; a **Leader note**: the arrow's point, then the text's) and type the words in the box that opens beside the cursor. <kbd>Enter</kbd> starts a new line; <kbd>Ctrl</kbd>/<kbd>⌘</kbd>+<kbd>Enter</kbd> or **OK** places the text, <kbd>Esc</kbd> or **Cancel** places nothing.

**TEXT on the command line.** `TEXT` (or `T`, `DT`) asks for the start point and then the words, as before; at its first prompt it also takes, as AutoCAD's does:

- **J** (Justify), or the justification typed straight away: **L**eft, **C**enter and **R**ight put the point at the start, middle or end of the first line's baseline; **M**iddle and **TL**, **TC**, **TR**, **ML**, **MC**, **MR**, **BL**, **BC**, **BR** put that point of the text's box on it (the text's **Anchor** in its properties).
- **S** (Style): a text style of the project by its name; **?** lists them.
- **A** (Align): two points on the baseline; the text runs from the first to the second, turned along them, its height made to fit.
- **F** (Fit): two points and a height on paper (<kbd>Enter</kbd>: the style's); the text is turned along them and centred between them, made lower if it is longer than they are apart (Lapin's texts have no width factor to stretch them).

The justification and the style stay for the next TEXT, and the prompt shows them.

**A text's properties.** Select a text to change it in the properties panel: its **Text**, its **Text style** (the project's text styles by name, from **Manage → Drafting standards → Text**; **default** is the Standard one), its **Alignment** (**Left**, **Centre** or **Right**), its **Angle** and its **Width**. Without a width, the text's point is where its lines start, their middle or their end, by its alignment; with a width, the lines wrap at it and are aligned in that box, which stays where you drew it (a **Text box** has its width from the start). Empty the width to stop wrapping. A leader note's **Leader** can be taken off there too (**remove**). With several texts selected, the style, alignment, angle and width go to all of them. Each change is one step to undo, and sheets, the PDF and the DXF print the text as you see it.

![A text's properties: its style, alignment, angle and width](shots/text-properties.webp)

**A text's box and formatting.** Below the alignment, **Anchor** shows the nine points of the text's box (top, middle, bottom × left, centre, right): click one and that point of the box stands on the text's point, the lines justified to its side (an alignment chosen afterwards justifies them otherwise); click it again to go back to the text as it was drawn, hung from its first line. **Format** makes the text **B**old or *I*talic over its style, and draws a line under, over or through its words (**U**, **O**, **S**); **Text height** gives it a height of its own on the paper. **Border** draws a frame round the text, in a colour and a pen of its own (0.25 mm by default); **Background** → **Mask** puts an opaque fill behind it (white; pick another colour beside it) that hides the lines under the text, a hatch or a wall's lines; **Margin** is the space between the lines and the border or the background (1 mm by default). The engine draws all of it, so the screen, sheets, the PDF and the DXF show the same; in the DXF a text of several lines is one MTEXT, its frame and lines as lines. The formatting is the whole text's: a word bold inside a text is not there yet.

![A text anchored by its middle, bold and underlined, with a frame and a mask](shots/text-box.webp)

A **Leader note** (Annotate → Text) is a text with an arrow: click where the arrow points, then where the text goes, and type it. A **Revision cloud** (Draft → Draw, or REVCLOUD) draws a rectangle or a polygon as scallops; **Revision cloud** in the properties of a closed polyline or circle turns it into one or back. A **Scale bar** (Annotate → Sheets) is drawn at the view's scale. A **North arrow** (Annotate → Sheets) is placed with a click on its middle, on a plan or on a sheet's paper; on a sheet it points as its viewport lays out the plan, a rotated plan too. On a view, a north arrow or a scale bar stands *by itself* (arrow right of the drawing's top, bar under its bottom left, following the drawing) until you move it by its grip; **Put it back by itself** in its properties returns it. The arrow has a **Size** (mm, 14 by default) and a **Marker symbol**; the bar a **Look**, **Length**, **Divisions** and **Scale**. They work on every view and on sheets, where a legend of the views and live fields in texts join them (see Sheets).

### The Dimension tool

**Annotate → Dimension** (<kbd>DI</kbd>, or type **DIM**) is one tool for every kind of dimension. It starts *smart* and takes the kind from what you click:

- **Two points** make an aligned dimension (or a linear one, horizontal or vertical, when the bar's second list says **Linear**), then the click for where its line goes.
- **A drafted line** clicked away from its ends and middle is measured end to end (a polyline's side too). Click **a second line** instead of the dimension line's place and you get **the angle** between them; the next click places its arc.
- **A circle or an arc** gets its radius, or its diameter or arc length when the bar's **Arcs** says so.
- **A level's line** clicked in a section or an elevation writes its spot elevation there (no Enter needed); **Enter after the first point** writes any point's level.
- **A point on an element in a plan** (a floor, a stair, a slab, a table) writes that element's top there: its offset from the level and its slopes, not the storey's level. The spot stays on it: raise the floor or change its offset and the level changes with it. Its properties name the element under **On element**; **Free it** writes the storey's level instead (a spot whose element moved off its point turns red and offers the same). A level typed after the first point is written as it is. **Written as** in its properties writes it relative to ±0.00, as an altitude (±0.00 = the altitude set in **Manage → Location**) or both. The spot takes what the plan shows at the point: an element the plan's cut runs through writes its top (a box 1.48 m high cut at 1.20 m writes +1.48, a wall its top), a stair writes the tread or landing under the point even over the cut (+1.50 on a landing), and a roof or anything else the plan sees from a level above (its view range reaching down to it) writes its height there, +5.15 on a ridge. Spot levels placed before this keep the storey's level: place them again.
- **A slope in a plan** (Slope in the bar's first list, then two points) on a roof plane, a sloping floor or a ramp reads that element's slope under its first point and draws its arrow pointing downhill, whichever way you drew it: 28.0° on a roof's slope, 2.0 % on a floor's fall. It stays on the element and follows it; moved off it, it turns red, and **Free it** makes it measure its own line again. A slope drawn on a plan before this reads the element under its first point now.

![A spot level on a floor set 10 cm below its level: the floor's top, relative and as an altitude](shots/spot-level-on-element.webp)

**A spot level's mark.** A spot level is drawn with an open triangle unless you choose otherwise. **Mark** in its properties chooses its own: *Open triangle*, *Filled triangle*, *Half-filled triangle* or *A symbol…*, which lists the symbols with their previews: Lapin's (the **Spot level** symbol) or one of yours, drawn standing on the point, its `{point.elevation}` writing the level. *As the standards* takes the mark from **Manage → Drafting standards → Project → Spot level marks**, which gives one mark **On a finish** and one **On the structure**; **Polish practice** sets them as the Polish standard has it, an open triangle on finished surfaces and a filled one on structures. **Reads** in the spot's properties says what it stands on. *finish (top)* writes the top of the element; *structure (core's top)* writes, on a floor with layers, the top of its core layer, the finish layers over it taken off (tiles and screed 70 mm thick over the slab: 70 mm lower); *automatic* takes the finish on a floor with layers over its core, furniture and stairs, and the structure on a slab without finishes, a beam or a column. In a section or an elevation a spot level measures the point you put it on, and **Reads** only chooses its mark. Until you choose a mark, every spot level stays an open triangle.

![Spot levels on a tiled floor: an open triangle on its finish, a filled one on its structure, the slab's top 70 mm lower](shots/spot-level-marks.webp)

The bar under the view (the command line's) holds the rest. Its first list chooses a kind outright: Aligned, Linear, Angle, Radius, Diameter, Arc length, Ordinate, Slope, Level or Spot coordinate; each asks for its points in the command line, and the tool asks for the next one. The **One by one / Chain / Baseline (from the first)** list says how a dimension goes on after its first two points: one at a time, as a chain on one line (the old **Continuous**, also **C**), or as a **baseline**, where each next point is measured from the first one, as a dimension of its own on a line one step (7 mm on the paper) further out (**B**). **Rooms** and **Exterior** make the room and exterior dimensions, **Add points** and **Remove points** edit a string, **Rules…** opens the dimension rules. Typing a kind's first letters at the first point (**AN** angle, **RA** radius, **LE** level…) switches to it.

![The Dimension tool's bar: the kind, two points, arcs, the string's mode and the generated dimensions](shots/dimension-tool-bar.webp)

![What the smart tool made: a line measured end to end, the angle between two lines, a circle's radius, two points](shots/dimension-smart.webp)

The old buttons are gone from the ribbon but still work: a quick slot, My tools, a shortcut or the letters of Linear, Angle, Radius, Diameter, Arc length, Slope, Ordinate and Spot coordinate start the Dimension tool at that kind, and **Datum → Level** (<kbd>LL</kbd>) starts it at Level. The typed commands (**DIMALIGNED**, **DIMLINEAR**, **DIMANGULAR**, **DIMRADIUS**…) are unchanged.

**How a value reads.** A dimension's value reads from the bottom or from the right of the drawing (ISO 129-1): left to right on a level dimension, bottom to top on a vertical one, whichever way you drew it, and a slanted one never upside down. Sheets, the PDF and the DXF print it so, and the temporary dimensions read the same way.

An aligned or linear dimension is a single one by default: click its two points, then where its line goes, and the command asks for the next. **Esc** leaves. Choose **Chain** in the command bar (or type **C**; it is remembered) and it goes on as a string instead: after the first two points and its line, each click adds the next point on the same line, with each segment's value shown as you draw. To finish the string, press **Enter**, right-click, click the bar's **Finish string** button, or click the last point again (a double-click does). **U** takes the last point back. **Esc**, another tool or another command keeps the string drawn so far and says so; undo removes it. A linear dimension keeps the direction it was given (horizontal or vertical, by which side of the two points you put the line) until you are clearly on the other side; **Tab** flips it, and the bar shows which it is. A string behaves like a polyline: a click selects all of it, and it moves, copies and deletes as one. A string that measures walls, edges or grid axes stays on them: dragged or moved on its own, only its dimension line slides, square to the string, so a slip of the mouse never leaves it measuring empty space; moved together with what it measures, it goes with them. Its grips sit on each measured point (drag to move it, Alt-click or Ctrl/⌘-click to take it out), in the middle of each segment (drag to move the dimension line through the point; Ctrl/⌘-drag to add a point where you drop it, Ctrl/⌘-click to add one halfway) and at the ends of the dimension line (drag to move the line; Ctrl/⌘-click to go on: the next clicks add points beyond that end, like continuing a chain in Revit, until **Enter** or **Esc**). To put more points into a string, as in ArchiCAD, select it and click **Annotate → Add points** (or type **DIMADD**, or **Add points** in its properties): each point you click goes into the string where it falls along its line, between the points around it or beyond an end as the new end, and holds on the wall, edge or axis it lands on; **Enter** or **Esc** finishes. To take points out, Ctrl/⌘-click their grips, or click **Annotate → Remove points** (**DIMDEL**, or **Remove points** in its properties) and click near each point; the segments either side become one. Each segment's value has a grip too: drag it to move the value off its place where segments are short and values would overlap; once it stands off its segment, a thin leader ties it back, stopping a little short of the value so it never runs through the digits, whether the value went above the line, below it or beside the segment. Ctrl/⌘-click the grip, or **Texts back on the line** in the properties, puts it back. A moved value stays with its segment when points move, and turns with the string. Double-click a segment to type its value: the element it measures moves, and so does everything after it in the string. The properties show each segment's value and text, split a string into single dimensions, and join single dimensions that continue one another on one line. A right-click on selected dimensions offers the same: **Split into single dimensions**, and with several selected **Join selected dimensions** and **Align selected dimensions**, which puts each string parallel to the first one on the first one's dimension line (the others are left as they are), in one undo step.

**Stacked dimension lines.** Drag a dimension line (by the grip in a segment's middle or at an end of its line) near a parallel dimension beside it, and it snaps at the spacing of **Annotate → Dimension rules… → Spacing** (the exterior dimensions') from that one's line, on either side (7 mm on the paper when the project sets none), as the generated strings are spaced; a dashed guide runs along the line it keeps its distance from, with the spacing beside the cursor. Hold <kbd>Shift</kbd> to place it freely.

![Values dragged off their place: each leader stops short of its value](shots/dimension-text-leader.webp)

Annotations on a plan (dimensions, texts, drafted lines, tags) can go to another plan where they are, since plans share their coordinates: select them and choose the plan in their properties, under **View** to move them or **Copy to** to copy them. This also brings dimensions made on a site plan to the level's floor plan. A dimension's points then hold on what the new plan cuts at that place: walls, edges, axes.

**Locked angles.** An angle dimension held on two walls or beams (made from the padlock of their [angular temporary dimension](walls.md#angular-temporary-dimensions)) is locked: when either element turns, by any command, the other turns about where they meet so the angle stays, in the same step to undo. Select it to see its padlock beside the arc: click it, or right-click → **Lock the angle** / **Unlock the angle**, or tick **Locked** in its properties. Typing its value turns the second element and keeps the lock at the new value. A change that would break a lock (the element that must turn is pinned, or locks in a loop disagree) is refused with the reason.

**Opening heights.** A segment of a dimension string that goes from one jamb of a door, window or bare opening to the other writes the width over the line and the opening's height under it, as Romanian and European drawings do. It is read from the model each time, so it follows the opening when it is resized, moved or given another type; a segment you typed a text over writes none. **Manage → Drafting standards → Dimensions → Opening height** sets it for each dimension style: off, `150`, `h=150`, `h=150` over the sill `p=90` (stacked), `150/90`, `h=150, p=90` on one line (it keeps clear of other annotations better), or *custom*, in the style's unit. With *custom*, the style's **Opening text** field holds your own format, prefixes and all: `{h}` is the height, `{p}` the sill, `|` starts a new line, and what stands in `[ ]` is written only when there is a sill (a door has none). `H {h}[, S {p}]` writes `H 150, S 90` under a window and `H 210` under a door; `vys. {h}|par. {p}` writes two lines of your own. Typing an opening text sets **Opening height** to *custom*; left empty, *custom* writes the stacked form. Each choice writes exactly what it wrote before, so existing drawings keep their look. It works in plans, sections and elevations, and sheets, the PDF and the DXF print it. New projects have it on (the height alone); a project made before keeps its dimensions as they were until you turn it on there.

![The door's and the window's heights under their segments](shots/dimension-opening-height.webp)

![Opening height in the dimension styles](shots/dimension-opening-height-style.webp)

![The heights stacked, h= over p=](shots/dimension-opening-height-stacked.webp)

![The same on one line, with the style's own prefixes: H {h}[, S {p}]](shots/dimension-opening-height-line.webp)

**Trailing zeros.** A dimension with three decimals writes `2.500` and `3.000`. Tick **Manage → Drafting standards → Project → Suppress trailing zeros** and every dimension drops them instead: `2.5` and `3`, as CAD programs do. Each dimension style can also choose for itself with its **Trailing zeros**, under **Decimals** in **Text and value**: *as the project* (the default), *keep (2.500)* or *suppress (2.5)*. It applies to the values of linear, aligned, radius, diameter, arc-length and ordinate dimensions and to the opening heights under them, on screen, on sheets and in the PDF and the DXF; feet and inches, written in fractions, have none to drop. It is off until you turn it on, so existing drawings keep their look.

**Rounding.** A value is rounded half up on its last written digit: `0.285` with two decimals is `0.29`, `2.125` is `2.13`, and with no decimals 12.5 mm is `13`. Equal lengths always write alike, however they were measured: the tiny differences a computer's arithmetic leaves far below the last digit (0.28499999 or 0.28500001) are dropped first. The same rule writes levels, angles, slopes and coordinates, and feet and inches to their fraction, on screen, on sheets and in the PDF and the DXF.

**Extension lines and the dimension line.** As in AutoCAD's dimension styles, each style in **Manage → Drafting standards → Dimensions** says how its extension lines and its dimension line are drawn. **Extension lines off** leaves out a string's first extension line, its last (*second off*) or both, where a wall's face or another dimension already shows the point; a dimension can choose for itself in its properties, under **Extension lines off** (*as the style* when empty, or *all shown* to bring them back on a style that leaves them out). **Fixed extension mm** gives every extension line one length on the paper, measured back from the dimension line towards the point, so a string far from the wall does not draw long lines across the plan; a point nearer its line than that keeps its line from the gap, as before, and empty means from the gap. **Extension pen mm**, **Extension colour** and **Extension line**, and **Dimension line pen mm**, **Dimension line colour** and **Dimension line**, give each its own pen, colour and line type (a dashed extension line, a heavier dimension line); the arrows and ticks take the dimension line's colour. Empty, they draw as before: a 0.13 mm pen, the style's colour, continuous, so existing drawings keep their look. They apply to linear, aligned, angular and arc-length dimensions; the engine draws them, so the plan, sheets, the PDF and the DXF show them alike, and a saved standards file carries them.

![A string with its end extension lines left out and the others at a fixed length, in their own pen](shots/dimension-extension-lines.webp)

![A dimension style's extension lines and dimension line, in their groups](shots/dimension-extension-lines-style.webp)

**The values' colour.** A dimension writes its values in the colour of the text style its dimension style names (**Text style** in the Dimensions tab): give that text style a **Colour** in the **Text** tab and the values take it, while the lines keep theirs. **Text colour**, under **Text and value** in the Dimensions tab, gives the dimension style's values a colour of their own over the text style's; **×** beside it clears it. With neither, the values are the style's colour, black, as before. A dimension's own colour (a DXF's dimension brings one) goes before all of them. Linear, aligned, angular, radius, diameter, arc-length and ordinate dimensions follow it, on screen, on sheets and in the PDF and the DXF.

**Fonts.** A text style's **Font** (**Manage → Drafting standards → Text**) is **sans**, **serif** or **mono**, Lapin's own (all three print in Lapin Sans, as before), or any font installed on your computer: type its name, or pick it from the list that opens in the field. Texts in that style, and the dimensions, grid axes, tags, title blocks and symbols that use it, are drawn in that font on screen, measured by its own letter widths, embedded in the PDF (only the letters used, so the PDF opens the same on any computer) and named in the DXF (a text style of that font, so a CAD program uses the same one). A letter the font does not have prints in Lapin Sans. A font whose licence does not allow embedding, or one that is not installed on the computer that opens the project, prints in Lapin Sans: a warning sign beside the font says why, and the project keeps the name, so the font comes back on a computer that has it. In the web app, every font prints in Lapin Sans for now.

**The Dimensions tab.** The dimension styles are listed on the left (**New** under them adds one; the bin removes the one picked, never Standard), and the style picked shows its settings on the right in five groups: **Text and value** (name, text style, text colour, where the value sits, unit, decimals, trailing zeros), **Arrows and extension lines**, **Dimension line**, **Values that do not fit** (text placement and its leader) and **Openings** (opening height and text). Point at a label to read what it does. The groups stand side by side when the dialog is wide and one under another when it is narrow; drag its bottom right corner to make it larger or smaller.

**A value on the line.** With the value set **centered** (where the value sits, in **Text and value**), the dimension line breaks around each value, the style's text gap clear on either side, so the line never runs through the digits; a value moved off the line leaves the line whole under it. The engine draws it, so the plan, sheets and the PDF show it alike.

**Edit style….** In a dimension's properties, **Edit style…** beside **Dimension style** opens **Manage → Drafting standards** on the **Dimensions** tab with the dimension's style picked out (the Standard one when it has none). A text's properties have it beside **Text style** (the **Text** tab), a tag's beside **Tag type** (the **Tags** tab).

**Levels.** Levels are written in metres with two decimals: `+3.00`, `−0.15`, `±0.00`. **Manage → Drafting standards → Project** sets how many with **Level decimals** (0 to 4: `+3`, `+3.0`, `+3.00`, `+3.000`, `+3.0000`) and whether they drop their trailing zeros with **Level trailing zeros**: *as the project* (the default, so they follow **Suppress trailing zeros**), *keep (+3.150)* or *suppress (+3.15)*. With three decimals a level reads `+3.150`, suppressed `+3.15`, and a whole `+3.000` becomes `+3`. It applies wherever a drawing prints a level: the level marks across sections and elevations (Lapin's own and a level symbol of yours, its `{level.elevation}`), spot levels (`{point.elevation}`), level dimensions, the base and survey points and the terrain's levels. A level dimension placed by a script can carry its own (`decimals`, `zeros`). In an imperial project levels stay in feet and inches.

**Floor slope marks and the drawing language.** **Floor slope marks** (same tab) says down to which scale a floor's fall arrows and levels are drawn in plans: *at 1:50 and larger* by default, or 1:20, 1:100, 1:200, every scale. **Drawing language** is the language of the few words Lapin writes on drawings by itself, such as a drainage channel's *IL* (its invert level) and *Low point*: English by default, so drawings stay as they were; a legend keeps the language it was placed in.

**Dimensions on a line.** A dimension point clicked on a grid axis or on a wall's centre line holds on the line, not on a point of it. Drag the axis's end along itself to make its head fit the view, or make the wall longer or shorter: the dimension keeps measuring where you put it and its line does not turn. If the axis or the wall moves across, the point goes with it, at the same place along. A dimension on a wall's face likewise stays where it measured when the wall is stretched along itself. Dimensions made before attach to a grid axis the same way; one on a wall's centre line is attached anew by clicking its point again.

**What a dimension follows.** A dimension's point clicked on an element holds on it, and follows it when the element is moved, turned or edited: a wall's face or centre line, a door's, window's or opening's jamb, a grid axis, a column, and what the plan does not cut: a stair's outline (its sides, its flights' and its landing's edges), a beam seen overhead, a floor's or a ceiling's edge, a piece of furniture, a railing, a Studio solid seen below. The point is kept in the element's own frame, so a stair moved or turned takes the dimensions on its corners with it, and made wider, the dimension on its side follows the side. A point clicked on a drafted line's or polyline's end or corner holds on that point: move the point by its grip, or move or turn the line, and the dimension follows it; typing the dimension's value moves that end of the line. A point on nothing, or along a drafted line away from its points, stays where it was clicked. Dimensions made before on a turned stair, column or piece of furniture follow it from the moment the project opens. A point on a door's or window's jamb follows the door when it slides along its wall or gets wider, and the string measures again. A wall copied together with its doors, their tags and their dimensions gives copies that follow the copied doors.

### Exterior dimensions and dimension rules

**Annotate → Exterior dimensions** (<kbd>ED</kbd>, or type **EXTDIM**) dimensions the outside of the building on a plan at once. Each straight exterior facade gets parallel dimension strings outside it, one beside the other, in the order set by the dimension rules, starting at the wall. The points hold on the walls, like any dimension's.

- With walls selected, only their facades are dimensioned. With nothing selected, every exterior wall of the plan's level is.
- Asked on a site plan, the strings go to the level's floor plan instead.
- Run it again and the strings it made on the plan are replaced, not doubled. Strings you drew yourself are kept.

**Annotate → Dimension rules…** opens the settings of Exterior dimensions and of Room dimensions, in two tabs. They belong to the project and travel with the drafting standards (**Manage → Drafting standards**, with the options). Each string has a tick and **↑ ↓** buttons to put the strings in order: for the exterior from the wall outward, for rooms from the side inward.

| String | What it measures |
| --- | --- |
| Details | every feature on the facade: corners and the openings' jambs |
| Openings | from the facade's start to each door's and window's centre, and to its end |
| Axes | from the start to each grid axis crossing the facade, and to the end |
| Rooms | the thicknesses of the walls meeting the facade from inside, and the distances between them |
| Overall | the whole facade |

Room dimensions have only **Details** (the side, with the openings' jambs) and **Overall** (the side's whole length). Besides the strings:

- **Offset** is the distance in millimetres on the paper from the wall's face (or the room's side) to the first string, and **Spacing** the distance between strings.
- **Dimension style** is one of the project's dimension styles; the default style when empty.
- **Measure to** (exterior only) says what corners and partitions are measured to: the walls' faces, their core's faces or their axes.
- **Skip openings narrower than** leaves out the openings under that width, in metres.
- **Reset to defaults** brings the dialog back to the built-in rules; nothing changes until **OK**, which is one undo step.

**Automatic text placement.** Where segments are short, a 10 cm reveal next to a 2.40 m window, the value does not fit between its witness lines. Lapin moves it for you: just outside its segment on the free side (the end of the string, or a neighbour wide enough to keep its own value), and where both sides are taken, a row above the line or under it, in turn, so close values are staggered. A value never goes over another value or across another dimension line of the view, so the strings of an exterior dimension, or of a room's, keep clear of one another. Moved further than a set distance, it gets a thin leader back to its segment. Values that fit stay exactly where they always were, and a value you dragged by its grip keeps its own place (**Texts back on the line** hands it back to the automatic placement). The setting is under **Text placement** at the bottom of **Annotate → Dimension rules…**: **Automatic text placement** (on in every project, new or old) and **Leader when moved beyond**, in millimetres on the paper (5 by default). Each dimension style can choose for itself in **Manage → Drafting standards → Dimensions**: **Text placement** *as the project*, *on* or *off*, and **Leader beyond mm** (empty: as the project). The engine places the values, so the screen, sheets, the PDF and the DXF show them alike; they count in paper millimetres, so the same string at 1:50 needs fewer moves than at 1:100.

![An exterior dimension whose short segments' values stand outside them and staggered](shots/dimension-text-placement.webp)

### Tags

**Annotate → Tag** (<kbd>TG</kbd>) puts a box on a view with what an element says of itself, and a leader to it. It is one tool for every kind of tag: the first list of the bar under the view says what it tags.

- **Element**: the mark, name, class or type, **Fire rating**, **Acoustic rating**, **Thermal transmittance**, or **Another parameter…** by its name; or a tag type of the drafting standards. **ALL DOORS & WINDOWS** tags every door and window of the plan at once (as **Annotate → Door & window tags**).
- **Room**: click inside a room for its name, number, area, function, height or floor finish. **ROOM STAMPS…** opens what every room's stamp shows (the same as **Room tag…**).
- **Parameter**: type the parameter's name in the bar (**Fire rating**, `Pset_WallCommon.FireRating`). **Annotate → Tag a parameter**, off the ribbon now, still starts the tool here.
- **Material / layers**: a [build-up tag](#build-up-tag) type; **TAG TYPES…** opens their editor.
- **Material tag**: click a face in a 3D view opened as a drawing, an elevation, a section or a plan, and the tag writes the name of the material seen there in a box (the wall's render, not its core), with a leader to the point clicked, as Revit's material tags; the list beside it writes its **Material description** or **Material key** instead. See [Material tag](#material-tag).
- **Material key**: click a face in an elevation, a section or a plan, and the tag writes the key of the material seen there in a circle (the wall's render, not its core), with a leader to the point clicked; see [Material key tag](#material-key-tag). **KEY FORMAT…** opens the keys' format.
- **Keynote**: the element's classification code (or its title), see [Classifications](classifications.md).
- **Free text**: your own words. Click the element, then where the tag goes; a box asks for the text (several lines: Enter is a new line, Ctrl/⌘+Enter or **OK** is done). **{…}** fields of the element are live: `{mark}`, `{FireRating}`, `{storey.name}`, `{= formulas}`. It has the same leader, box or shoulder and styles as any tag (a tag type chosen in the bar gives its look) and follows its element. **Text tag** in its properties edits the words; double-click the tag in the view to be asked again.

**A window's sill.** For the **Element**, **Parameter** and **Free text** sources, the last list of the bar chooses what of a door or window is tagged: **The element**, **A window's interior sill** or **A window's exterior sill**. With **The element**, a click on a sill in a plan or a section tags the sill all the same. A sill's tag says it in a few words and reads its fields (`{sillMaterial}`, `{sillLength}`, `{sillSide}`); see [Doors and windows](doors-windows.md#frame-position-and-sills).

**LEADER** turns the leader on or off. Click the element, then where the tag goes (type **E** first to bend the leader at an elbow). Typed at the element's prompt, **ELEMENT**, **ROOM**, **PARAMETER**, **MATERIAL**, **MATERIALTAG**, **MATERIALKEY** and **KEYNOTE** choose the source too.

![The Tag tool at its Room source: the room's area](shots/tag-sources.webp)

![A text tag on a wall: two lines, one a live field](shots/tag-free-text.webp)

![A text tag's properties](shots/tag-free-text-properties.webp)

![The Tag tool's bar under the view](shots/tag-options.webp)

A tag reads any parameter: the element's own, its type's (then every element of the type shows it), a standard property such as `Pset_WallCommon.FireRating`, or one an imported element came with. A name is found without its spaces, so **Fire rating** and `FireRating` are the same. To fill one in, use **Parameters** in the element's or its type's properties: type a name (Fire rating, Sound rating, Moisture resistance and Thermal resistance are offered), or choose **Add a standard property…** for the IFC properties of its class. The tag follows as soon as there is a value, and lengths are written in the project's units.

A selected tag has grips. Drag the box to move the tag: the leader keeps pointing where it did. A tag goes with its element: when the element is moved, turned, mirrored or reshaped by its grips, its tag follows it, keeping its place beside it, and the leader stays on it; a tag you moved keeps the offset you gave it. Drag the leader's middle to bend it at an elbow (Ctrl/⌘-click the elbow to straighten it again), and its end to point it at another spot (Ctrl/⌘-click: back on the element's middle). The properties change what the tag **Shows**, give it a **Text** of its own (`{mark}|{FireRating}` writes two lines), a **Tag type**, or turn the **Leader** off. The engine draws tags, so sheets and PDFs print them as you see them. The tag types in **Manage → Drafting standards → Tags** read the same fields in their templates; a new project has Fire rating, Acoustic rating and Thermal transmittance among them.

**Tag texts built as marks.** In **Manage → Drafting standards → Tags**, a tag type's text is built as a mark is (see [Mark rules](walls.md#wall-types)): a **Prefix** written before it, the template — fields and formulas, `{mark}`, `{width}`, `{= n | 00}`, `{storey.code}` — and a **Suffix** written after it (the prefix opens the first line, the suffix closes the last). **+ Field…** beside a type adds any field of the project to its template, as the title blocks' fields are picked. So a door marker of prefix `D-` and template `{mark}` writes *D-D1* once the doors' rule is `{type.mark}{n}`. The built-in tag types have neither, and write as before.


**Leaders as ArchiCAD's labels.** By default a tag's leader is an *elbow*: an oblique line from the element to a knee, then a shoulder that runs under the text and underlines its first row, with no box round the text. After you click the element, the next click is the knee and the text goes beside it. Drag the knee's grip: the oblique line keeps to 30°, 45°, 60° or 90° from its end (hold <kbd>Shift</kbd> for any angle), and dragged past the end the text moves to that side, aligned towards the knee. Drag the text to move it with its knee. In **Manage → Drafting standards → Tags**, **Leader…** on a tag type (and the build-up editor) sets its **Leader shape** (an elbow, or straight from a box), what the shoulder underlines (**Underline**: the first row, each row, the last row, or nothing, when it stops at the text's side) and **Extension mm**, how much further the shoulder reaches from the text, beside the engine's preview. With a leader per layer, each ends under its own row, their knees one column; dragging the knee moves the column. **Leader shape** in a tag's properties overrides its type's; a tag whose leader was bent at a free elbow keeps its straight leader. Tags in projects made before keep their straight leader in a box.

![A tag's leader bent at its elbow, with its grips](shots/tag-leader.webp)

![A tag's properties](shots/tag-properties.webp)

A door's or window's marker is edited part by part, each text moved or turned and each end of its line drawn out: see [Doors and windows](doors-windows.md).

**Turning a tag.** In a tag's properties, **Rotation** turns its text and its shoulder or box by an angle in degrees from level, and **Align to element** makes it follow the direction of the element it tags (a wall's or beam's axis, the longest edge of anything else), turning with it when the element turns; the rotation is then added to that direction. A tag is always drawn upright, never upside down. A selected tag has a turning grip over its text: drag it in steps of 15° (45° and 90° among them; hold <kbd>Shift</kbd> for any angle), and Ctrl/⌘-click puts the text level again. The leader still reaches the element. Plain and build-up tags turn alike, in plans, sections and elevations, and sheets, the PDF and the DXF print them as you see them.

**What a tag tags.** While the **Tag** tool waits for an element, the one under the cursor is highlighted in the accent colour; hover a placed tag, or select it, and the element it tags is highlighted.

![A tag aligned to its wall, with its turning grip, and the wall it tags highlighted](shots/tag-rotate.webp)

**Other elements' fields.** A tag's text may read beyond its element, with a scope before a dot: `{storey.code}` (its storey's parameter), `{project.number}`, `{host.FireRating}` (a door's wall), `{room.name}`, a door's `{fromRoom.number}` and `{toRoom.number}`, and the project's own parameters by their key alone. A field may be a formula too: `{= upper(storey.code) & "." & number}`, `{= area * 1.1 | 0.00}`. The **Shows** list in a tag's properties groups them by where they come from (its storey, the project, its host, its room). See [Parameters worked out by formulas](interface.md#parameters-worked-out-by-formulas).

#### A tag drawn by a symbol

A tag type, or the room stamp, can be a drawing of your own instead of a text. Draw the tag as a [symbol](#symbols) (**Manage → Symbols…**): its lines, boxes and circles as it should look, and a text wherever a value goes, each holding fields as a template does — for a room, `{storey.code}.{Hall}.{Flat}.{number}` in one box, `{name}` beside it, `{area}` and `{Floor finish}` under them. The **Fields** list of the symbol editor offers the tagged element's fields and your storeys' parameters. Then, in **Manage → Drafting standards → Tags**, choose the symbol beside the tag type (**Text only** is the plain text), or in **Room tag…**, **Drawn as**. Every tag of that type, every room's stamp, is drawn as the symbol at its point, its texts filled from its element; they follow the element and what it reads (a storey's code changed changes every stamp). A tag still has its leader, drawn from the symbol's box; the symbol's own fields (`{view.scale}`, `{attr.…}`) keep working. A symbol deleted leaves the type's text.

![A room stamp drawn by a symbol of one's own: K1.1 | Living / 24.5 m² | Oak](shots/room-tag-symbol.webp)

A door's or window's marker (**Annotate → Door & window tags**) can be drawn by a symbol too: choose it beside the marker's type (**Door marker**, **Window marker**). The marker keeps its line across the wall and its inner text (width/height, the sill), and the symbol stands beyond the line's exterior end instead of the outer text, turned as the texts lie (along the wall, or along the line). Its texts read the door or window: `{mark}`, `{width}`, `{height}` and `{sill}` as the marker writes them (in the type's unit), the clear and wall opening sizes too ([Sizes a tag can write](doors-windows.md#sizes-a-tag-can-write)), any parameter, formulas. In the plan the symbol has the outer text's grips: drag it to move it, turn it by its grip; Ctrl/⌘-click puts it back. Without a symbol the marker is drawn as before.

**Tag by category.** **Annotate → Tag by category…** (or type **TAGCAT**) tags every element of the categories you tick that the plan shows, in one undo step, as Revit's Tag by Category: **Slopes** puts a slope tag on each roof plane, sloping floor and ramp the plan sees from above; **Levels** a spot level on the top of each roof (the middle of its ridge) and on each floor; **Doors** and **Windows** a marker on each of the plan's level, as **Door & window tags** does; **Materials** (in a plan, a section, an elevation or a saved 3D view) a [material tag](#material-tag) on each material the view shows, where it shows most, its name in a box. An element with such a tag in the plan already is left alone, so running it again only tags what is new. The tags are ordinary annotations: drag one to move it, delete it, or hide it as any annotation; each reads its element on every drawing, so it follows the roof or the floor when it changes. A plan whose roofs get slope tags turns their generated slope arrows off (**Roof slope arrows** in the plan's view settings turns them back on).

![Tag by category: slopes and levels ticked for a roof plan](shots/tag-by-category.webp)

![Door markers drawn by a symbol of one's own, and a fire door given its own marker by a tag rule](shots/tag-marker-symbol.webp)

#### Tag rules

Under the tag types, **Tag rules** chooses a tag's type by what its element is. A rule has a **Class** (IfcDoor, IfcWindow, IfcSpace…), a **Condition** and the **Tag type** it gives. The condition is a formula over the element's fields, as `{= …}` reads them, written bare or in braces: `width > 1.2` (a door's or window's `width`, `height` and `sill` in metres), `FireRating != ""`, `IsExternal`, `storey.code == "P"`. It holds when it is true (a number other than 0, a text not empty). For each class the rules are tried in their order and the first that holds wins; the arrows move a rule up or down among its class's, the bin removes it, **New rule** adds one. A rule that holds gives its type to every tag of the element's class over the one the tag was made with, door and window markers and room stamps included, on every drawing, so a door made wider takes the wide door's marker. With no rule, or none that holds, each tag keeps its own type. A tag type removed takes its rules with it. The rules travel with the standards (**Export standards…**, a `.lapinstandards` file, where each rule is an entry of the import preview) and in the project.

![The tag rules under the tag types](shots/tag-rules.webp)

A tag can still have its own type: choose a **Tag type** in its properties (a marker's among the marker types) and the rules leave it so; **By the rules** gives it back to them. Untick **Shown** to switch one tag off: it prints nowhere (sheets, PDF, DXF) and stays on screen as a faint outline, so you can select it and switch it on again.

#### Build-up tag

A build-up tag writes an element's layers as an architectural note: a header (*EXTERIOR*), a line for each layer, a footer (*INTERIOR*). A new project has **Build-up (exterior → interior)**: each line is the material's description (its name when it has none), its λ when it has one, and the layer's thickness in mm. Choose it in the **Tag** tool's bar and click a wall, a floor, a roof or a room's finish; other elements get the field instead. The text is read from the model each time it is drawn: change a layer, a material's description or its λ, and the tag follows.

![Two build-up tags on a facade wall: one leader, and one leader per layer](shots/buildup-tag.webp)

Its form is set in **Manage → Drafting standards → Tags**: make a tag type's **Shape** *build-up*, or click **Build-up…** on one, to edit it beside a preview on one of the project's wall or floor types.

- **Header text** and **Footer**: written above and under the layers (empty: none; `|` starts a new line).
- **Each layer**: the line written once per layer. It reads the layer's fields, `{description}`, `{material}`, `{thickness}` (in the unit chosen under **Thickness in**), `{note}` (the layer's note in its type), `{function}` (core, finish, insulation…) and `{index}`; any parameter of the material by its name or its symbol, `{λ}`, `{μ}`, `{ρ}`, `{Reaction to fire}` (see the material's [Data](materials.md#data-description-parameters-how-it-is-measured)); and the element's, `{name}`, `{type}`, `{mark}`. **Insert a field…** puts one where the cursor is and lists the parameters the project's materials have.
- **Square brackets** make a part optional: `[, λ = {λ} W/mK]` is written only where the material has a λ; a part is left out whole when a field in it is empty. **[ ]** makes the selection such a part. To write a bracket itself, type `\[` or `\]`.
- **Order**: from the exterior to the interior of a wall (its first layer's side is its exterior, so a flipped wall still starts there), from the top to the bottom of a floor or a roof; or the other way. Choose the order that runs as the layers lie beside the note, so leaders per layer never cross.
- **Layers of no thickness** (membranes, foils, paint) are written unless you untick **shown**. A layer that changes material up its height writes a line for each material.
- **Leaders**: one, to the element, or **one per layer**, each from its line to a point inside its own layer, where the view can tell the layers apart (a wall in plans and sections, a floor in sections; elsewhere the tag keeps one). Drag the leader's end along the element to cross it elsewhere.
- **Lines start with** a bullet, a dash, their number or nothing; they wrap at **Width mm** on paper, hanging after the bullet, and a value stays with its symbol and unit (`λ = 0.035 W/mK`).

![A build-up tag type's editor beside its preview](shots/buildup-tag-type.webp)

Like any tag, a build-up tag follows its element, and sheets and PDFs print it as you see it, λ, μ and ρ included. A **Text** of its own in its properties replaces the line per layer for that tag alone.

#### Material tag

A material tag says which material a face is, as Revit's material tags: "Lime render", "Facing brick", "Black paint".

1. Open the view. A saved 3D view is tagged on its drawing, the one its sheets print: right-click it in the project browser and choose **Open as drawing (tag, sheets)**. An elevation, a section or a plan opens as usual.
2. Choose **Annotate → Tag**, then **Material tag** in the first list of the bar. The list beside it says what it writes: **Material name** (the default), **Material description** or **Material key**.
3. Click the face: a wall's render or paint, a floor's finish, a roof's covering, a beam of one material. The tag reads the material seen at that point, the finish layer the drawing shows there, not the element's core; an element of one material reads that one.
4. Click where the tag goes. Its words are drawn in a box, with a straight leader to the point clicked.

The tag is live: rename the material, or give the wall another finish, and it follows; it follows its element when it moves, in a 3D view as the camera sees the move. Your own words are a **Free text** tag clicked on the face: `{materialName}`, `{materialDescription}` and `{materialKey}` in it read the material where its leader points (`{materialName} — {materialDescription}`). **Annotate → Tag by category…** with **Materials** ticked tags every material the view shows at once, each where it shows most. Sheets and the PDF print the tags with the view.

![A 3D view in shaded colours, opened as a drawing, its materials tagged](shots/material-tag-3d.webp)

#### Material key tag

A material key tag numbers the finishes of a facade, as keynotes do: 1, 2, 3, or F1, F2, F3, with a legend on the sheet saying what each number is.

1. Open an elevation (or a section, or a plan) and choose **Annotate → Tag**, then **Material key** in the first list of the bar.
2. Click the face to key: the render of a wall, its brick plinth, the cladding of a gable. The tag reads the material seen at that point, the finish layer the drawing shows there, not the wall's core.
3. Click where the tag goes. The key is drawn in a circle, with a straight leader to the point clicked.

The tag is live: give the wall another finish, or the material another key, and the tag follows. It follows its wall when it moves, as any tag does. In its properties, **Shows** can also read **Material name** or **Material description**, a **Text** of its own may mix them with other fields (`{materialKey} · {materialName}`), **Around the text** draws a circle or a box, and **On the element** points the leader at the wall's middle again.

**The keys.** Each material has one key in the whole project. By default it is a number: the first material keyed on a drawing is 1, the next 2, and so on, in the order they are first keyed. A number is given once and kept: a material added later takes the next one, a material deleted leaves its number unused, so a sheet already issued never changes its keys. **Manage → Materials → Data** shows a material's key and its number; type a code of its own in **Key** (`F1`, `RF-02`) to use it instead, or leave it empty for the number. **Number it** gives a material its number before it is keyed. **Manage → Drafting standards → Project → Material key format** writes the numbers: `{n}` for the number alone (the default), `F{n}` for F1, F2, `M-{n:00}` for M-01, M-02. A material's own code goes before the format. Two materials never share a key: a code another material has is refused.

On a sheet, a [legend](sheets.md#drawing-on-the-sheet) set to **what the views show** or **those tagged with a key** lists each key with its material's name and description, in the keys' order.

![Material key tags on a facade: the render and the plinth, each with its key](shots/material-key-tag.webp)

Sheets, the PDF and the DXF print the tags as the view shows them. A tag is an IfcAnnotation in IFC, as any tag; a material's key stays Lapin's own and goes into no property set.

### Tables

<!-- video drafting-tables -->

**Annotate → Table** (TT) puts a table of your own on a plan, a section, a drafting view or a sheet's paper: set its **rows**, **columns** and look in the command bar (**Header row**, **Grid lines**, **Minimal**, **No lines**), then click where its top-left corner goes. Its editor opens; double-click the table, or **Edit table…** in its properties, to open it again.

- **Cells** hold text, on several lines (Shift+Enter in a cell). Type in a cell, or double-click it; Enter keeps the text and goes down, Tab goes right, Esc leaves it as it was. Cells copied from a spreadsheet paste as they are.
- **Formulas** are written as in a title block, `{= …}`, and read the table's cells by their address: `{= B2 * C2}`, `{= sum(D2:D9)}`, `{= average(B2:B5) | 0.0}` (a format after the bar), `{= count(A2:A20)}`. A text cell that starts with a number counts as that number. Put a row or a column in, or take one out, and the formulas follow, as a spreadsheet's do; a formula that reads its own cell, or a cell taken out, shows `<…>` and the editor says why. On a sheet a cell reads the sheet's fields too: `{sheet.number}`, `{project.name}`.
- **Other tables.** Give a table a name of one word in its editor (**Areas**, at the top), and any table reads its cells by that name: `{= table.Areas.B4 * 2}`, `{= sum(table.Areas.B2:B9)}`, or `{table.Areas.A1}` to show a cell as it reads. **Another table**, under the grid, shows the other tables: click a cell (shift-click for a range) and **Insert reference** puts it into the selected cell where the cursor was in the bar, inside a formula as it is, elsewhere as a field or as a total. A name is looked for on the same sheet first, so a sheet duplicated with its tables reads its own. Rename a table and what reads it follows; delete it and what read it shows `REF`; rows and columns put into it or taken out move the references other tables make to it, as in a spreadsheet. A formula that comes back to its own cell through another table shows `<…>`, and both tables say why.
- **From the model.** **Link elements…** hides the editor behind a bar: select elements in any view, then link them **To the selected cells**, **A row each** (from the first selected row: rows are added as needed and the first row's texts are copied down, so a row written once lists them all) or to **The whole table**; **Unlink** takes the links off. A linked cell reads its element by `el.`: `{el.name}`, `{el.FireRating}`, `{el.storey.name}` show a field as a tag writes it, `{= el.Area * 1.1 | 0.00}` reads it as a number (m², m, m³), with every field a schedule can list. Measures read by their common names on any element: **Area**, **NetArea**, **GrossArea**, **Perimeter**, **Volume**, **Weight** are a room's net floor area, perimeter and volume, a wall's net side area, a slab's net area, a door's or a window's area, as its quantities name them (`{el.NetFloorArea}`, `{el.NetSideArea}` read those too). **Insert a field…** under the bar lists the element's fields with their values now, its quantities and their common names among them. A cell also reads a schedule by its name, `{= schedule.Doors.count}`, `{schedule.Rooms.total.Area}` (its totals line), `{= schedule.Rooms.sum.Area}` (or `average`, `min`, `max`), `{schedule.Rooms.B3}` (a cell as printed, row 1 its headings), and a view filter of **Visibility / Graphics**, `{= filter.BearingWalls.count}`, `{= filter.BearingWalls.sum.Length | 0.0}`; write a name that has spaces without them ("Bearing walls": `BearingWalls`). Nothing is copied: the table reads the model every time it is drawn, so it follows every change. If a linked element is deleted, its cells show `<el.…>` and the editor says so; undo brings the value back.
- **Suggestions while typing.** After `{` or `{=`, in a cell or in the bar above the grid, a list offers what fits where you type: the functions with how they are called (`round(x; decimals)`, `if(condition; then; else)`, `sum(A1:A9; …)`), then `el.` and the linked element's fields with their values, `schedule.` and the project's schedules, then `count`, `total.`, `sum.`… and their columns, `filter.` and the view filters, `table.` and the other tables with their cells as they read. Typing narrows it; ↑ ↓ choose, Enter or Tab takes the one marked, Esc closes the list. The engine makes the list, so what it offers reads. A half-typed formula is not marked wrong at every key: the cell's errors show once you stop typing for a moment, or when you keep its text.
- **AutoSum.** **Σ** (or Alt+=, as in a spreadsheet) with one empty cell selected writes `{= sum(…)}` of the numbers right above it, up to a header row, an empty cell or a text, else of those right left of it; with several cells selected, it puts a total under each of their columns in the first empty row below them, adding a row when there is none. The list beside **Σ** does the same with **Average**, **Count**, **Min** or **Max**. A total follows the rows: rows put in right above it, or linked **A row each** later, are added in, since the rows a link adds go in above the first row that holds a text of its own (the total) rather than over it. One undo step.
- **Merge** the selected cells (the first one's text stays), or **split** them again; insert rows above or below and columns left or right, or delete the selected ones.
- **Widths and heights** are in paper millimetres, so a table reads the same at any scale. A row fits its text by default, never shorter than its height; tick **fit to text** for columns as wide as their widest text (wrapped text stays in a column of its own width).
- **Turned text and padding.** **Text up (90°)** or **text down (270°)** turns the selected cells' text to read along the row's height, and a row that fits its text grows to its length (a column heading over narrow columns); in a row of a height of its own the text wraps at it. **Padding** sets the space round a cell's text (empty: the table's).
- **Table styles.** **Save as style…** keeps the table's look in the project's drafting standards: its lines, its cells' colours, alignment and turns, its columns' widths and rows' heights and its **header rows** (tick **header row** for the selected rows). Asked to keep its cells too, the style is a template: a new table made in it starts as a copy. Your styles are offered beside the built-in looks when you make a table and in the editor's list, where choosing one restyles a table (its texts and widths stay). **Manage → Drafting standards → Tables** renames or removes them, and a standards file (**Export…**, **Import…**) carries them to other projects. The built-in looks stay as they were.
- **Long tables.** **Break after** a number of rows, **or at** a height on paper, and the table goes on in parts beside it (**parts to the right** or **parts below**), each with the header rows again (tick **header row** for the rows it repeats); a merged cell is never cut in two. **Place a part…** puts a part on another sheet or view: click where its top-left corner goes. It reads the table as it is now, moves with the Modify tools, and deleted it comes back beside the table.
- **CSV and Excel.** **Load CSV/XLSX…** brings the cells of a CSV file or of a workbook's first sheet into the table from the selected cell on, adding rows and columns as needed, in one undo step; **CSV** and **XLSX** save the cells as they read.
- **Grips.** Select a table in the view: the grips along its top edge set its columns' widths, those along its left edge its rows' heights (a row given a height stops fitting its text).
- **Bold**, **italic**, alignment, text height, **text colour**, **background** and its **opacity** apply to the selected cells; **Borders** draws all lines, the outside, the inside, one side or none, at a width and in a colour.

Each change is one undo step. The engine draws the table, so the view, the sheet, its PDF and its DXF show the same thing; it moves, copies and turns with the Modify tools.

![A table on a sheet: a header row, merged cells and a total worked out by a formula](shots/drafting-table.webp)

![The table editor: a formula's total, two cells merged, the header shaded](shots/drafting-table-editor.webp)

![A table reading another: the picker under the grid shows the other table's cells, and the summary reads its total and a room's name](shots/drafting-table-refs.webp)

![Column headings turned to read up their row, the table about to be saved as a style](shots/drafting-table-styles.webp)

![A table whose rows read the walls they are linked to: names, lengths and a fire rating, live](shots/drafting-table-model.webp)

![Typing a formula in a cell: the list offers the linked room's fields with their values; the total under the rooms made by AutoSum](shots/drafting-table-suggest.webp)

![A room box drawn as a table in a symbol: each copy fits its own name and area](shots/drafting-table-model-plan.webp)

![A long table broken after four rooms, each part with its header again, the second placed on a sheet of its own](shots/drafting-table-long.webp)

### Grid axes

**Annotate → Grid axis** (<kbd>GR</kbd>) draws one axis by its two ends; it takes the next label of its direction. **Annotate → Axis grid…** lays a whole grid at once: the spacings **Across** (the numbered axes, left to right) and **Along** (the lettered axes, bottom to top) in the project's units, as `6000 6000 4500` or `3*6000`; the **Origin** where the first axes cross, an **Angle**, how far the axes run **Past the grid**, the **First labels**, their **Order** (the numbered axes left to right or right to left, the lettered ones bottom to top or top to bottom) and **Counting** (**ascending** from the first label, or **descending** from it: choosing descending turns a first label of 1 or A into the one that ends the family on it, 4 for four axes), and the **Axis type**. With **replace the grid's axes** ticked, the axes drawn so far go.

**Typing the spacings.** Spans are separated by spaces: each makes the next axis at that distance. `N*span` stands for N equal spans, and the two mix in one field: `100 2*300 200` is 100, 300, 300 and 200. A span takes a comma or a dot for its decimals (`5,4` or `5.4`) and may name its own unit (`6m`, `20'`). A span that does not read is named under the fields (**Not a length: 2\*abc**), and the grid waits until it does. Hover the **?** beside a field for the same in short.

**Labels.** The axes count on from the **First labels**: a number at the end counts up (1, 2… 10; A1, A2), letters at the end run through the alphabet (A… Z, AA; a, b), and any other label takes a 1 after it (A- gives A-1). **Prefix** and **Suffix** put text of your own before and after each label of one family, never counted: a prefix `X-` across gives X-1, X-2…, a suffix `'` along gives A', B'…. Each family has its own. **Labels** shows the ones the axes will take.

![The Axis grid dialog](shots/grid-dialog.webp)

Click an axis to select it. Its properties show its **Start** and **End**, **Length**, **Angle**, and its spacing from the parallel axis before it (↔). Type a new spacing and the axis moves; the axes beyond it move too, unless you untick **the axes beyond move too**. **Bubbles** chooses which ends carry a bubble. **Axis styles…** opens **Drafting standards → Grid axes**, where the bubble, its size, the line type and the first label are set. Select the whole grid to list its axes and their spacings.

**Temporary dimensions.** A selected axis shows, in the plan, its distances to the parallel axes on either side, as a door's or a window's temporary dimensions do. They stand near the point where you clicked the axis (kept within the stretch it shares with its neighbours), so on a long axis they are where you work; selected from the project browser, they stand at the middle of that stretch. Click a value and type a new distance (in the project's units; sums like `3000+150` too), then **Enter**: the selected axis moves so the dimension reads it, the other axis stays, and dimensions held on the axes follow, in one undo step; **Esc** leaves it as it was. With **move the axes beyond too** ticked, beside the dimensions (the same tick as in its properties), the axes past it, on the far side from the axis you measured to, move with it, so their spacings stay. The padlock makes the distance a dimension of the plan, held on both axes. An axis of a radial grid, whose axes start from one centre, shows the angles to its neighbours instead; type an angle in degrees and the axis turns about the centre.

![A selected axis's temporary dimensions to its neighbours](shots/grid-temp-dimensions.webp)

**Line up the axes** makes the parallel axes start and end on the same lines, taking the axis selected as the reference: with several axes selected, only those line up with it; with one, all the grid's axes that run parallel to it.

**Renumber axes…** (in **Annotate**, beside **Axis grid…**, in an axis's or the grid's properties, or **RENUMBER…** in the axis tool's bar) labels the axes again in order across them, however they were drawn: the axes running up the plan from left to right, or those running across it from bottom to top, or only the axes selected (Ctrl/⌘-click several). **Order** runs them the other way when you want it: right to left, or top to bottom. Choose **numbers** or **letters** (**leave out I and O** is ticked, so H is followed by J), the **Start** (1, 01, 101, A…) and an optional **Prefix** (S1, S2…). **Counting** **descending** counts the labels down from the **Start** (10, 9, 8…; E, D, C…); left empty, they end on 1 or A. A start too low for the axes (2 for four axes) is refused. An axis whose new label another axis keeps is refused, so start after it or give a prefix. Dimensions on the axes keep measuring them, under their new labels, and so does an axis renamed by hand in its properties. It is one undo step.

![A grid axis's properties](shots/axis-properties.webp)

Every length here follows the project's units. In feet and inches, the ends and spacings read 19'-8 1/4", and the levels are written in feet and inches too.

![The same axis in feet and inches](shots/axis-properties-imperial.webp)

![The Annotate tab](shots/ribbon-annotate.webp)

## Symbols

<!-- video sketch-canvas -->

A symbol is a small drawing you reuse: a pile mark, a north arrow, a revision cloud's tag, a fire door's key. It is made of lines, polylines, rectangles, circles, arcs, fills, hatches and texts, and each copy placed in a view is one element that you can move, turn, flip, copy and delete. Change the symbol and every copy follows.

A symbol has a **scale**. An **annotation** symbol keeps its size on paper (a north arrow is 12 mm high at 1:50 and at 1:200); a **model** symbol has real size in metres (a toilet, a car), so it grows and shrinks with the view's scale. The symbol's drawing is in millimetres on paper for the first and in metres for the second.

### Making a symbol from drafting

Draw the symbol in a plan, section or drafting view with the ordinary tools (lines, circles, texts). Where a text should change from copy to copy, write a live token in it, such as `{attr.no}`. Select the drawing, then choose **Draft → Symbol → Save as symbol…** (or type **SAVESYMBOL**, or right-click → **Save as symbol…**). Click the **insertion point** (the point that lands where you click when you place it), then click a point along the symbol's direction (its +x axis, which a section head follows when it turns), or press **Enter** for 0°. A small dialog asks for the **Name**, the **Category** and the **Scale** (annotation or model). With **Replace the drafting with the symbol** ticked, your drawing becomes one placed symbol where it was; one step of undo brings the lines back.

![Save as symbol in the Draft tab](shots/symbol-save-ribbon.webp)

![The Save as symbol dialog](shots/symbol-save.webp)

### The symbol editor

**Manage → Symbols…** lists the symbols (below). **New**, **Edit…** and **Duplicate** of a built-in symbol open the symbol on a board: a drawing view of its own, in the symbol's millimetres at 1:1, with the insertion point as a red cross and an arrow along +x, the symbol's direction. The sketch bar at the top has the **Draft** tools (Line, Polyline, Rectangle, Circle, Arc, Ellipse, Text, Hatch; Offset, Trim, Extend, Fillet, Chamfer, Erase; Move, Copy, Rotate, Mirror, Scale, Stretch), the sketch constraints and dimensions, **Finish sketch** and **Cancel**. Snaps and grips work as on any view, and so do the ribbon's **Draft** tab and the command line. A panel beside the board keeps the symbol's fields: **Name**, **Scale** (paper size / model size), **Category**, the layer new items go on (when the symbol has layers), a turned or flipped preview made by the engine, the attributes table and the fields. **Finish sketch** writes the symbol in one undo step: every placed copy follows, and what you did not touch stays exactly as it was. A polyline keeps its arc sides as arcs (drawn by the one rule for curves wherever the symbol lands, written to DXF as a polyline with bulges, and an arc side again when the symbol is exploded); an ellipse becomes its points (symbols have no ellipses); construction lines are helpers only and are not kept; a dimension or other annotation on the board must be deleted before **Finish sketch**. **Cancel** drops the edit. Symbols of this computer's library are edited the same way.

![The symbol on its board: its drawing at 1:1, the insertion point's cross and the panel with the fields](shots/symbol-editor.webp)

**Tables in a symbol.** **Annotate → Table** on the board puts a table into the symbol (and **Save as symbol** takes tables among the drafting). Its cells read each placed copy's values, `{attr.name}`, `{= attr.area | 0.00} m²`, and in a tag's symbol the element's fields, `{number}`, `{= area | 0.00}`: each copy lays its own columns and rows, so a room tag drawn as a table grows with its name. **Explode** turns it into lines and texts.

**Attributes** are the values asked for when a symbol is placed. Give each a key (`no`), a label and a default; a text that says `{attr.no}` then shows the value of each copy. They are filled in the command line's bar while placing and changed later in Properties.

**Layers.** The board's panel, under **Layers**, holds the symbol's own layers: **Add layer** and **Remove layer**; a click on a layer's name makes it the active one, and what you draw new goes on it (what was there keeps its layer). Each layer has a **Visibility** and an **Opacity** that take a number (0–100; a visibility above 0 shows), true or false, an attribute (`{attr.show}`) or a formula (`{= attr.w * 10}`). They are worked out for every placed copy from its own attribute values, so one symbol can show or hide its parts: a door symbol whose swing shows only when its `swing` attribute says yes, a note drawn at half strength. Plans, sections, sheets, the PDF and the SVG draw each copy as its values make it.

**Folders of layers.** **Add folder** puts a folder among the layers, and each layer's list (*No folder* or a folder's name) puts it in one; folders go in folders too, and the panel shows each folder with what it holds under it. A folder has a **Visibility** and an **Opacity** of its own, written the same way (a number, true or false, an attribute or a formula): when a copy's values hide the folder, everything in it is hidden whatever its own settings say, and the folder's opacity multiplies theirs. So one attribute (`{attr.details}`) can show or hide a whole group of layers. Removing a folder leaves what it held in the folder it was in.

**Constraints.** The board takes the sketch constraints and dimensions of Studio's sketches (coincident, horizontal, vertical, parallel, perpendicular, tangent, equal, symmetric, fix, and the driving distances, radii and angles), from the sketch bar or the command line, and the solver keeps the drawing to them as you edit it (see [Sketch constraints](sketch-constraints.md)). They are kept with the symbol: open it again and they are there on the same lines. A placed copy draws the symbol as it was finished.

**Controls.** Under **Controls**, **Add control** puts a clickable spot on every placed copy, like the arrows on a door: where it is (x and y in the symbol's millimetres from the insertion point, shown on the board as a small blue diamond), what it says beside it (**Label**) and what a click does: **Next value of an attribute** (the values it goes through, separated by commas), **Attribute on or off** (yes and no), **Turn** (by the angle you give, 90° by default), **Flip left ↔ right** or **Flip up ↔ down**. A selected copy shows its controls as blue dots with its grips; a click does it, one undo step. They are never printed. So a door symbol can open the other way with one click, and a furniture symbol cycle its sizes.

**Live text.** A text can show what the model knows, written in braces. The panel lists them (with a search box); a click copies one, to paste into a text written with **Text**, and texts show their fields as typed: for example `{view.scale}` (the view's scale), `{level.name}` and `{level.elevation}` (the level), `{point.elevation}` (the height of the point where the symbol stands: in a plan the level's, in a section or an elevation the height of that point), `{mark.name}` and `{mark.number}` (a view mark's). A **formula** starts with `=` and ends with an optional format after `|`: `{= attr.w * 2 | 0.00}` doubles the attribute `w` and writes two decimals. Formulas use numbers, the operators `+ - * / %`, comparisons, the functions `min`, `max`, `round`, `if`, `clamp`, `sin` and the like, and names; they never run code.

### Placing a symbol

Choose **Annotate → Symbols → Symbol** (or type **SYMBOL**, **SYM**) in a plan, a section, an elevation or a drafting view. A ghost of the symbol follows the cursor; click to place it, and keep clicking for more copies: placing goes on until you end it with **Enter**, **Esc** or a right-click in the view (there is no place-once setting). The banner over the view says so: *Click to place another · Space turns · Enter or Esc to finish*. The command line's bar has the symbol to place, the turn button, the two flip buttons and one box per attribute. **Space** turns the symbol a quarter (and so does the turn button); type **R** and **Enter** to turn it, **X** or **Y** and **Enter** to flip it left to right or top to bottom, or use the flip buttons. Whatever the turn or the flip, texts stay readable: left to right, or bottom to top when they have turned a quarter, never upside down or mirrored.

![Placing the symbol: its options in the command line](shots/symbol-place.webp)

![Three copies: placed as drawn, flipped, turned](shots/symbol-placed.webp)

A placed symbol is selected like any element. In **Properties → Symbol** you can swap it for another symbol, set its **Angle** and **Size factor**, **Flip X** and **Flip Y**, change each attribute's value, choose its layer and colour, **Edit symbol** (the symbol itself: every copy follows) and **Explode**, which replaces the copy with plain lines, shapes and texts that you can edit one by one. Move, Rotate, Mirror, Copy and the other drafting tools work on a symbol like on any drafted element. A symbol belongs to its view, like a dimension, and sheets, the PDF and the DXF print it as you see it (in DXF it is a block). In the **3D view** a symbol placed on a plan, a section or an elevation stands on that view's plane, as drafted lines do (its lines only, not its texts); **View → Drafts in 3D** shows or hides it with them.

![A placed symbol's properties](shots/symbol-properties.webp)

### Lapin's own symbols and yours

**Manage → Symbols…** opens the [Place catalogue](interface.md#the-place-catalogue) on the symbols, to place one; its **Symbols…** button opens the symbols' manager, which shows three places, by category. **Built-in** are Lapin's own: north arrows, the section head and the elevation mark with their numbers, the callout, the revision marker, the break line, the spot level, the level markers (half black and open) and grid bubbles. They cannot be changed, but **Duplicate** makes a copy of one in your project to change. **This project** holds what you made or imported; it travels in the project file. **This computer** is your library: **Save to this computer** puts a copy there, and every project you open on this computer can use it (**Add to the project** brings one in). Choose a symbol to see it large, and **Place on a view**, **Edit…**, **Rename**, **Duplicate** or **Delete** it (a symbol that is placed asks what to do with its copies).

![Manage → Symbols](shots/symbols-dialog.webp)

### Sharing symbols

**Export…** writes the symbol as a **.lapinsymbols** file; **Import…** reads one, into the project or into this computer's library (the box beside the button). Where the project already has a symbol of the same name drawn otherwise, the import preview lists it with a choice: **Keep both** (the default: the file's comes in as *Name (2)*), **Replace** (the copies placed follow) or **Skip**; see [Importing a library file](interface.md#importing-a-library-file-one-preview-the-same-choices).

### Marks of the views

Lapin draws the marks of the views itself: a section's head, an elevation's mark, a level's marker, a grid axis' bubble, a site plan's north arrow, a callout's head, a view's title on a sheet. You can have any of them drawn with a symbol of yours (or one of Lapin's own: a square grid bubble, a half-black level marker) and change them all at once.

In **Manage → Drafting standards → Project**, the **Marker symbols** list has one picker for each: **Section head**, **Elevation mark**, **Level marker**, **Grid bubble**, **North arrow (site plans)**, **Callout head** and **View title (on sheets)**. Open a picker to see the symbols with their pictures, those of the mark's own kind first (the grid bubbles for the grid bubble), then the others. **Lapin's own (default)** keeps the drawing Lapin made until now; nothing changes until you choose.

![Drafting standards, Project: a symbol for each mark](shots/standards-marker-symbols.webp)

A mark can have its own symbol. Select a section, an elevation, a level, a grid, a callout or a view and, in **Properties**, **Marker symbol** (a section also has **View title**) shows the project's choice; pick another symbol for this mark alone, or **Project's choice** to go back. Several marks of the same kind selected change together.

![The plan with the marks drawn by symbols](shots/marker-symbols-plan.webp)

![Properties of a section: its own marker symbol](shots/marker-symbol-properties.webp)

A symbol meant for a mark is made like any other (see above). Draw it with its **+y** pointing the way the mark points: a section head's arrow, an elevation's arrow, a level marker's triangle. It is laid along the section's or elevation's direction, on the grid's end, on the level line. The live texts of the mark fill it in: `{mark.name}` and `{mark.number}` (the view's number on its sheet), `{mark.sheet}` (that sheet's number), `{mark.scale}`, `{level.name}` and `{level.elevation}` for a level, `{grid.label}` for a grid axis; a symbol with the attributes `number`, `sheet` or `name` reads them from the mark. Lapin's built-in section head, elevation mark, callout, level markers and grid bubbles do.

### Symbols on sheets

On a sheet, **Place symbol…** in the toolbar lists the symbols; choose one and click where it goes on the paper (Esc cancels). It is drawn at its paper size whatever the scale of the views on the sheet, and it prints as you see it.

## Converting drafting to elements

Lines drawn in a plan, a drawing imported from DXF or traced from a PDF can become real elements. Lapin recognises what each shape is and makes it with the module that owns it.

**Draft → Convert → Convert to…** works on the selection in the view in front: select drafted lines, polylines, arcs or circles first (right-click → **Convert to…** does the same). It is the one place where drawn shapes become something else; the dialog lists what they can become in your edition, grouped by module:

- **Architecture**: **Walls** (along lines and outlines, joined; a closed shape can have a floor at its bottom and its top), **Floor** and **Ceiling** (a closed outline; a circle makes a round one, by its arcs), **Floor opening** (a closed outline, cut in the floor under it; a circle makes a round one), **Room** (a closed outline; a polyline's arc sides stay arcs), **Roof** (a closed outline, in the roof style you choose, its eaves along the outline's edges), **Balcony** (a closed outline), **Stair** (of the stair type you choose: a line or polyline is its path, the foot at its first point and climbing towards its second, turning the way the polyline turns; a closed outline's first edge is its foot and its width; the run and landings are the type's), **Room separation lines** (any line, polyline, arc or circle: see [Room separation lines](rooms.md#room-separation-lines)), **Railing** (an open line) and **Skirting** (a line or polyline, the board on the side away from the wall).
- **Structure** and **Reinforcement**: **Beams**, **Strip foundations**, **Pad footings** and **Columns** (a circle or an outline, turned along its longest side), and **Reinforcement bars** (a straight, L, U or stirrup shape recognised, else a polyline bar).
- **Steel**: **Steel members** (each straight piece, of the profile you choose, on the storey's top), **Steel columns** (where each circle or outline stands, of the profile you choose) and **Steel members from outlines** (a closed outline drawn as a band, as [Convert to member](steel.md#from-a-sketch-to-a-member) reads it).
- **Site**: **Terrain** (one terrain through all the shapes chosen: a DXF's contours bring their heights, and you give one for shapes drawn without), **Platform** (a closed outline, levelled into the terrain), **Parcel** (a closed outline, the boundary of the terrain under it, in place of the parcel it had; its arcs kept, a circle round), and **Road**, **Path** and **Breakline** (along lines that meet end to end, as [Road from linework](site.md) follows them).
- **A definition, in its own dialog**: **Symbol…**, **Part…** and **Profile…** hand the selection to Save as symbol, Make part from sketch and the Profiles dialog.

![Convert to… on a polyline: a stair of the type chosen, its foot at the first point, climbing towards the second and turning as the polyline turns](shots/convert-stair.webp)

A roof, a balcony, a skirting and a steel member have straight edges only: an arc or a circle is refused for them, with the reason, and stays as drawn. The options of the chosen conversion (a wall's type and height, a roof's style, a profile) are below it, and the dialog says how many shapes **can be converted** and how many **cannot**, with the reason (a floor needs a closed outline), and lists what each would become; a shape that is part of another's element (a terrain's contours, a road's lines) says **Made with row** and that row's number. Plans take the plan's storey; sections and elevations take bars and steel outlines. **Keep the drafting** leaves the shapes under the new elements as an underlay; without it they are replaced. One step of undo brings the drafting back.

The tools that made elements from drafting elsewhere now open this dialog on their target: **Steel → Convert to member** on *Steel members from outlines*, **Site → Road from linework** and **Breakline from linework** on *Road* and *Breakline*. Studio's **Ring**, **Box** and **Wall strip** on a plan make their walls through the same conversion, keeping the drafting.

![The Convert group of the Draft tab](shots/convert-ribbon.webp)

![Convert to…: what the shapes become](shots/convert-dialog.webp)

![Convert to…: an outline made a roof in the style chosen](shots/convert-roof.webp)

![Convert to…: a DXF's contours made one terrain](shots/convert-terrain.webp)

A drawing in layers is converted layer by layer: **Draft → Convert → Convert layers…** lists the layers of the view with their number of shapes and a **Becomes** choice for each: **A-WALL** to walls, **A-COLS** to columns, **A-BARS** to bars; **(leave as drafting)** keeps a layer as it is. The button beside a layer opens its conversion's options. The preview counts what will be made. Here the drafting is kept by default, as the underlay the elements were made from. The map is kept on this computer by layer name, so the next drawing from the same office is mapped already; **Export map…** and **Import map…** write it to a `.lapinmapping` file and read it back, to share with the office. After **Import DXF…** you can tick **convert its layers to elements…** to land in this dialog straight away.

![Convert layers…: each layer and what it becomes](shots/convert-layers.webp)

### DXF blocks as symbols

A DXF that has blocks (chairs, doors, a firm's symbols) can keep them: in the import dialog, **Blocks → keep as symbols**. Each block becomes a symbol of the project, at model scale, and each insert becomes one placed copy, turned and flipped as in the file; without it the blocks are exploded into lines. The blocks are then in **Manage → Symbols…** like any other symbol, where you can edit one and every copy follows, and a copy is selected, moved and counted as one element. The notice after the import counts the symbols and copies. In the 3D view the copies lie on the view's plane with the rest of the DXF's drawing, where the exploded blocks would lie: **In 3D** in a copy's properties switches the whole import, and **View → DXF in 3D** every import.

![Three inserts of one block, as placed symbols](shots/dxf-blocks.webp)

![The block in Manage → Symbols…](shots/dxf-blocks-symbols.webp)

## Line types

Dashed and dotted lines come from **line types**. **Manage → Drafting standards → Line types** lists Lapin's (continuous, dashed, centre, hidden…) and the project's own, each drawn as it prints. **New** makes one; choose it to change its **Name** and **Description** and its pattern, a **Dash mm** and a **Gap mm** repeated along the line, in paper millimetres, with a preview above. **Dash and gap** adds a pair, the cross beside a pair removes it, and you can also type them: `6 2 1 2` and **Enter** (a dash of 6, a gap of 2, a dot, a gap of 2). **Duplicate** copies a line type of Lapin's into the project to change. Renaming one renames it everywhere it is used: layers, grid axis styles, object styles, linework. **Remove** deletes it, and what used it draws continuous.

The project's line types are offered wherever a line type is chosen: drafting layers, the axes' and the object styles' line, linework.

![Drafting standards, Line types](shots/line-types.webp)

**Import .lin…** reads an AutoCAD line type file. The dialog lists its types with their patterns, **Dashes in the file are in** millimetres or inches, and a box for each to leave out. A type whose name the project already has with other dashes asks, as every library import: **Replace** (the default), **Keep both** (as *Name (2)*) or **Skip**, or **Apply to all…**. **Export .lin…** writes the project's own types for AutoCAD.

![Import .lin…: the types in the file, chosen before they come in](shots/line-types-import.webp)

### Texts, shapes and runs along a line

A line type can carry **elements** besides its dashes: a gas line's *GAS* written in its gaps, a mark repeated along it, or a zigzag, a wave, insulation batting or a waterproofing band in the line's place. Lapin has three of these among its own: **batting** (insulation: loops between two faces, drawn as the BATT hatch draws them), **zigzag** and **waterproofing** (a band of filled and empty strokes). A project's type of the same name is drawn instead of Lapin's.

In a type of the project's, **Elements** lists them in order, and **Add an element…** adds one:

- **Text** (its words, its height in **Size mm**), **Circle**, **Cross**, **Tick** and **Box** are *marks*: each is laid once per repeat of the pattern, **Place mm** along it, moved **Along** and **Across** the line (paper mm), turned by **Rotation** **With the line**, **Upright** or **From the paper**. A circle or a box may be filled. A text is always written to read from the bottom or the right, in the project's drafting font.
- **Zigzag**, **Wave**, **Batting** and **Waterproofing band** are *runs*: they take the line's place along its whole length, **Size mm** across, **Length mm** a cycle. A run follows the line round a polyline's corners and along an arc, and ends on a whole cycle at both ends, so a line of any length ends cleanly.

With marks, **Solid line under the marks** draws the line continuous under them (its **Repeat mm** then sets their spacing); otherwise the dashes and gaps are drawn and the marks sit at their places in the pattern. The preview draws the type round a bend, exactly as the engine lays it on plans, sections, drafting views, sheets and the PDF, in the line's own pen weight and colour.

![A line type of the project's with a text in its gap](shots/line-types-complex-editor.webp)

**Import .lin…** keeps a complex type's texts (`["GAS",STANDARD,S=2.54,R=0.0,X=-2.54,Y=-1.27]`: its height, its turn, R= with the line, A= from the paper, U= upright, and its offsets) and reads the shapes of AutoCAD's own *ltypeshp.shx* as Lapin's: **ZIG** a zigzag (AutoCAD's ZIGZAG), **BAT** batting (BATTING), **BOX** a box, **CIRC1** a circle, **TRACK1** a tick. A shape of another file is named in the list as *shapes left out*, and its type keeps its dashes. **Export .lin…** writes texts back in AutoCAD's syntax and each mark or run as the nearest shape of *ltypeshp.shx*, which every AutoCAD has (a wave as ZIG; a waterproofing band, which AutoCAD has no shape for, as dashes). A DXF export writes the laid lines, texts and fills themselves.

![acadiso.lin's GAS_LINE, BATTING and ZIGZAG read with their text and shapes](shots/line-types-complex-import.webp)

![Batting, waterproofing, GAS_LINE and ZIGZAG on drafted lines in a plan](shots/line-types-complex-plan.webp)

### The standards as a library

**Export standards…**, at the top right of Drafting standards, writes the project's styles, tag types, layers, line types, hatches and symbols as a **.lapinstandards** file: the office's standards, ready for another project or another computer. **Import standards…** reads one. What the project lacks is added; what it has but made otherwise is listed in the import preview, entry by entry, with the same choices as every library import (**Replace**, the default, **Keep both**, as *Name (2)*, **Skip**, and **Apply to all…**). The file's **options** (units, scales, marker sizes, object styles, the pen table, marker symbols) come only if you tick **Also the project's options…**. A notice counts what was added, updated, the same and skipped, and one step of undo takes it all back.

![Import standards…: what differs, entry by entry](shots/standards-import.webp)
