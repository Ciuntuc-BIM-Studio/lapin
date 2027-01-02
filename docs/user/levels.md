---
title: Levels and plans
order: 60
summary: Add levels, set their heights, and see another level under the plan you draw on.
---

<!-- video levels -->

## Levels

The project browser lists the levels at the top, the highest first. **+** next to **Levels** adds a level above the highest one. The arrow before **Levels** folds the list away and opens it again (kept on this computer, as the browser's other sections); from thirteen levels up the open list scrolls on its own, about twelve rows high, so the views and sheets below stay in reach, and the level you work on is kept in sight.

**Several levels at once.** The button beside **+** (or **Annotate → Datum → New levels…**) opens **New levels**. Type the **Storey heights** bottom up, separated by spaces, as the Axis grid's spacings are typed: `3*3000 2800` makes four storeys, three 3000 high and one 2800. The first stands on the **Base level** (the top of the highest level, unless you type another); each next one stands on the one below. **Names** is a pattern where `{n}` is the number, counted from **First number**: `Level {n}` from 3 gives Level 3, Level 4…. The list beside shows each new level with its elevation. The levels already there are left as they are, and the new ones are one undo step.

![New levels: four storeys from their heights](shots/new-levels.webp)

**Renaming levels.** Right-click a level in the project browser and choose **Rename**, or focus its row and press <kbd>F2</kbd>; type the name and press <kbd>Enter</kbd> (<kbd>Esc</kbd> keeps the old one). A double-click still just opens the level.

**Deleting a level.** Click the trash button at the end of its row in the project browser, or right-click the level and choose **Delete the level**; Lapin asks first (<kbd>Delete</kbd> on a focused row does the same). Its plan views go with it, in one undo step (<kbd>Ctrl</kbd>+<kbd>Z</kbd> brings it all back). A level that still has elements on it is not deleted: Lapin says so, and you move or delete the elements first. **Delete** in the level's Properties and the trash in the selection toolbar do the same.

**All the levels in one table.** The **Levels…** button beside **+** (also **Manage → Settings → Levels…**, **Manage → Project settings…**, or `LEVELS` on the command line) opens a table of every level, the highest first: **Name**, **Base level**, **Height**, the **Top level** worked out from them, and the level's plan range: **Top**, **Cut plane**, **Bottom** and **View depth**. Click a cell and type; <kbd>Enter</kbd> keeps the change and moves to the cell below, so a whole column of names can be typed in a run. Each edit is one undo step and does what the same field does elsewhere: names as in the browser, base level and height as in the level's properties (moving the base keeps the top where it is), the range as in **View → View range**. Top, Bottom and View depth are offsets from the level the View range dialog sets them on (a column's tooltip names it); a level without a plan of its own shows the default range and gets its plan when you first set a range on it. If the project refuses a value, the reason is shown under the table. Two levels may share a name; the table says so beside them.

Select a level to see its **base level** and **top level**. Either can be above or below ±0.00. Its height is the distance between them. When you move the base, the top stays where it is. A new project starts with Foundations, Ground floor and First floor. A level is at most 100 m high and lies within ±10 km of ±0.00: a value typed in the wrong unit is refused. A stair that would climb more than 50 m to the level above stops there and says why.

![A level's properties: base level, top level and height](shots/level-properties.webp)

Each level has its own plan under **Floor plans**. Double-click a plan to draw on that level. The level you draw on is shown in the box at the top left of the view.

In sections and elevations every level is marked at the right with its name and elevation. Click a level's line there to select it, then drag it up or down (or use **Move**, <kbd>M</kbd>): the level and everything on it go up or down by that much, its height kept, and the storey under it keeps its top on it, in one undo step. A level only moves up or down; to copy one, use the duplicate button beside it in the project browser. **Manage → Object styles → Hidden lines** also sets the **level marker**: an open triangle, a triangle with its left half black (as the Romanian standard draws it), a black triangle or a tick, and its size on paper.

**Typing a level's elevation in a section or an elevation.** A level selected there shows its temporary distances: to the level below and to the level above, in the view's units. Click one, type the distance and press <kbd>Enter</kbd>: the level moves so that it is that far from its neighbour. A click on the level marker's number (its elevation, +3.00) asks for the new elevation instead. Either way the level moves between its neighbours, which keep their places: the storey under it keeps its top on it (its height follows), and the level itself keeps its top where it is. A click on the dot at the end of a distance makes the levels above move with this one (click it again to keep them where they are), and the box opened from the marker's number has the same choice, **The levels above**: **stay where they are** or **move with it**. Moving with it, the levels above go up or down by as much and every storey keeps its height; the distance to the level above then moves the levels above, this one staying. A level is moved only between its neighbours (or, shifting the ones above, never under the one below): a move that would take it past another is refused, and so is one that would leave an element with no height, which names the element.

**What the elements do when a level moves.** Everything that refers to the level follows it. What stands on the level (walls, floors, columns, doors) keeps its base offset and moves with it. A wall or a column whose top is on that level (its **Top** is **Storey above**, or that storey) stretches or shrinks, its top offset kept; so do the beams under it. A wall or a column with a height of its own (**Unconnected height**) keeps its height. Each move is one undo step and the elements keep their ids.

![A level selected in a section: its distances to the levels below and above, and its marker's number](shots/level-move-section.webp)

![The first floor typed to +3.30: the ground floor's walls and column went up with it](shots/level-move-section-after.webp)

**Reviewing a level move in 3D.** Before a level moves (its **base level**, **top level** or height typed, or its line dragged or moved in a section or an elevation), Lapin works out what the change would do to the model and, when it matters, shows it in the 3D view first. Everything the change does not touch is faded. **Red** is what would be removed or left with a problem (a wall whose top would end up under its base, say). **Green** is what would be extended or made: the walls going up to the level you raise grow, and a coloured box shows where each would reach. **Amber** is what would otherwise change in height or offset, such as the walls on a level whose top stays while its base rises. What only goes up or down with its level keeps its own colours. A bar at the top of the view counts each colour. Press <kbd>Enter</kbd> or **Confirm** to make the change, in one undo step; <kbd>Esc</kbd> or **Cancel** leaves the model as it is. **File → Preferences → General → Level changes** says when: **When it removes, breaks or reshapes many elements** (the default: something removed or broken, or ten or more elements that change shape), **Always**, or **Never**.

![The first floor raised 400 mm: the walls going up to it in green, the rest faded, and the bar to confirm](shots/level-move-review.webp)


Elevations are written in the project's units: in metres (+3.00) in a metric project, as drawings write levels, and in feet and inches (+9'-10 1/8") in an imperial one. The browser, the box at the top left of the view, the level marks in sections and elevations, and level dimensions all follow.

## Relative or absolute levels

Levels are written relative to ±0.00 unless you say otherwise. **Manage → Location → Levels** sets how the whole project writes them:

- **Levels written as**: **Relative to ±0.00** (+3.00, the default), **Altitudes (absolute)** (+653.00, the height above the sea, as a building permit's connection section shows it) or **Both** (+3.00 (+653.00)).
- **Zero storey**: the storey whose level is ±0.00 on drawings (the ground floor, say). **None** keeps the model's 0.00. The model does not move.
- **±0.00 =**: the altitude of ±0.00. Type 650.00 and the base point's elevation is set so that ±0.00 stands at 650.00; the model does not move. Beside it, the tie note as drawings write it: ±0.00 = +650.00.

![Manage → Location → Levels: both, ±0.00 = 650.00, and the notation](shots/level-datum.webp)

The altitude is always the base point's elevation; the survey point's elevation is only informational. Every level follows: the level marks in sections and elevations, level dimensions, spot levels, platforms, contour labels, channel inverts, the bottoms of voids, the level tokens of symbols, documents and title blocks.

![A section whose level marks read +0.00 (+650.00)](shots/level-datum-section.webp)

A view can say its own: **Levels** in the view's properties (as the project's, relative, absolute or both). On a sheet, **Levels in its views** sets every view placed on it at once, and each view keeps it. A single level dimension says its own in **Written as**, and so do a terrain's spot levels: **Written as** beside **Spot levels** in the terrain's properties sets all of them (as the view's, relative, absolute or both). The legend of a terrain's elevation analysis writes its levels as the view in front writes them.

**In schedules.** A field schedule's column of levels (a storey's elevation, `storey.elevation`, or any other height in the model) takes a level format in its row (the list after **Format**): **not a level** writes its number as before; **as the project's**, **relative to ±0.00**, **absolute (altitudes)** or **both** write it as the drawings write levels. A level column lists its values and is never added up in the totals line.

**The notation.** Under **Levels**, the **Notation** block sets the texts: the relative level `{level}`, the altitude `{altitude}`, both `{level} ({altitude})`, the tie note `{level} = {altitude}`, the zero sign ±, the plus, the minus, and the plus before an altitude. The presets are indicative, to check against the practice you work to: **France (NGF)** writes 653.00 NGF, without the plus; **Romania (MN75)** +653.00 MN75; **Germany (NHN)** 653.00 ü. NHN. A symbol or a title block reads `{level.altitude}`, `{level.relative}`, `{level.tie}`, `{project.altitude}` and `{project.levelTie}`; a document `{{project.altitude}}`, `{{project.levelTie}}` and, for each storey, `{{storey.altitude}}` and `{{storey.level}}`.

**In IFC.** The export writes the altitude as IfcBuilding's ElevationOfRefHeight (and, as before, IfcSite's RefElevation and the map conversion's height); the storeys' elevations stay the model's. The mode and the zero storey go with Lapin's own data and come back when Lapin reads the file. An IFC from another program with no map conversion gives a project without an altitude its own, from ElevationOfRefHeight, else from RefElevation.

Nothing is stored until you change something: a project made by an older build writes its levels as before.

## Seeing the level below

To see another level while you draw, choose it in **Underlay** in the plan's bar. That level's plan is drawn beneath, faded and grey, as its plan view shows it: what is drafted on it and a DXF imported into it too. Only its elements come, not its annotations: its grids, level marks, dimensions, tags, texts, rooms' names and section marks stay on their own plan, so a grid shared by both levels is drawn once, by the plan you are in (a DXF imported on that level still comes whole, its texts too). You can snap to it, but you cannot select it.

To check that walls and openings line up, tint the underlay: beside the **Underlay** list, the colour button paints it in one colour (the **×** beside it goes back to grey) and the slider sets how strong it is, from 5 to 100 %. Each change is one undo step. The look is the plan view's own, saved with the project, so it comes back on another computer and for the people you share the project with. A level's plan that has no view of its own yet becomes its plan view when you change the look, with the level chosen in **Underlay**. A look this computer remembered for a plan from an earlier version is still shown, and goes into the view the first time you change it.

![The first floor drawn over the ground floor, shown as an underlay](shots/underlay.webp)

**Trace** in the plan's bar (<kbd>Alt</kbd>+<kbd>T</kbd>) hides the underlay and shows it again with one click, without changing the project, as Archicad's Trace does; the arrows button beside it (<kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>T</kbd>) steps the underlay to the level below, the level above and none. The **Underlay** list also offers **Views and references**: any other plan view (a reflected ceiling plan, another plan of a level with its own view range) or a reference (below) can be the underlay, one at a time.

**Lock view between plans** (File → Preferences → Mouse and navigation, off by default) keeps the same point of the building at the centre of the screen, at the same zoom, when you switch from one plan to another, whether another floor or another plan of the same floor. Only plans take part: sections, elevations, drafting views, sheets and 3D keep their own camera. Plans open side by side (Split View) follow each other as you pan and zoom one of them. With the switch on, the plan's bar shows **Locked**; click it to make that plan keep its own zoom and position (a detail plan), and click again to bring it back.

The underlay only helps you draw; it is not printed. To print other levels' elements on a plan, open the plan view's properties and choose them in **Storeys shown**. You can show some levels or all of them, in halftone if you want. Their doors, windows, stairs, furniture and the other elements a plan draws by a symbol draw that symbol, as on their own level's plan (in halftone too when chosen), and the plan's own floor does not hide them. A plan whose view range reaches below its own level (**View range**: **Bottom** or **View depth** on the level below, or unlimited) also draws whatever lies in that range, whatever level it stands on, seen from above as a section draws what its range holds; with its range on its own floor (the default) it shows its own level only. Stairs, doors, windows, furniture and the other elements a plan draws by a symbol keep that symbol there, at the plan's level of detail, as on their own level's plan (a stair whole, with its walking line and handrails, since all of it lies under the cut); when only the view range shows them, they are hidden where something the plan sees lies over them, such as a floor in between or the wall over a door. Walls, floors and the other elements are drawn by their outlines as seen from above.

## References

The project browser's **References** keep drawings apart from every view: a survey, a site plan, a scanned or PDF drawing you trace over. They never clutter a plan's own drafting, and each plan remembers which it shows.

- **+** makes a reference and opens it. Import a PDF, an image or a DXF into it (**File → Import**), or draw in it, as in any drafting view; its coordinates are the plan's. **Backdrop** in its bar puts a level's plan, or a plan view, faded behind it, to place the drawing against it; you can snap to the backdrop. The plan you made it from shows it at once.
- In the list, each row acts on the plan in front: the eye shows or hides it there, the slider sets its opacity, **U**/**O** draws it under or over the plan, and the printer prints it on that plan's sheets (off at first: a reference stays on screen until you ask). A double-click, or **Edit reference** in its right-click menu, opens it; **Not in this plan** and **Delete reference** are there too.
- A plan snaps to the references it shows; they are never selected in it.
- A linked DXF (**File → Import → Link DXF or DWG…**) is listed too: its eye, opacity and **U**/**O** work the same, plan by plan, and its printer is the link's own **Printed on sheets**.
- References are working drawings, not building elements: they are not written to IFC and are never counted.

## Copying to other levels

To repeat walls, floors or a whole layout on other levels, select it (walls with their doors and windows, floors, rooms, a group…) and choose **Modify → Copy to storeys**. You can also type `COPYSTOREY` on the command line, or right-click the selection in a plan or in the 3D view. Tick the levels to copy to. **All above** and **All below** tick every level over or under the selection's, and a Shift-click ticks every level between it and the last one you clicked. The level the selection stands on cannot be ticked.

![Copy to storeys: two levels ticked, and the options](shots/copy-to-storeys.webp)

- **Relative** (the default): each copy stands at the same height over its new level as the original over its own. A wall drawn on the ground floor stands on the first floor.
- **Absolute**: each copy stays where the original is in space, on the new level. Its base offset makes up the difference.
- **Hosted elements too**: doors and windows go with their walls, and openings with what they cut. The tags and dimensions of the copied elements go from their level's plan to the new level's plan. A room takes its finishes and a stair the space under it. Untick it to copy the walls without their doors and windows.
- **Rebuild relations among the copies**: walls joined at a corner or a T are joined the same way on each new level. A wall attached to a floor or a roof that is copied with it is attached to that copy. A group becomes a group of the copies, and an assembly is copied whole. A stair climbs to the level above its new one and cuts its own opening in the floor there.
- **Skip duplicates**: a level that already has the same element in the same place does not get a second one. The message at the bottom says how many were skipped.

The copies use the same types as the originals and get new IFC GlobalIds. All the copies are one step to undo, and they stay selected afterwards, so you can move or change them together. In a shared session, a guest's copies are undone only by that guest.

![The ground floor's walls and floor copied to the two levels above, in 3D](shots/copy-to-storeys-3d.webp)

To move the selection to another level instead, choose **Modify → Move to storey**. It keeps the elements' heights over the new level, or keeps them where they are in space.

## An element's elevation

An element on a level stands at the level's elevation and an offset from it. **Properties → Placement** shows its **Storey**, its **Offset from level** and its **Elevation** above ±0.00: the base of a wall or column, the top of a floor or beam (a beam's offset is from the level's top, where the level above starts, so it is shown as **Top offset (from the level above)**), the bottom of a footing (its type's bottom level under the level, plus the offset). Type either figure and the other follows: the element moves in every view, in one undo step. To put an element on another level, change its **Storey**. What you draw in a plan stands on that plan's level.
