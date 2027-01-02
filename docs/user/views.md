---
title: Sections, elevations and 3D
order: 70
summary: Make sections and elevations, open 3D views, and set what each view shows and how.
---

All the views are in the project browser, filed under their discipline: Architecture, Structure or MEP. Double-click a view to open it in a tab. A small blue square before a view's name says it is placed on a sheet (hover it for which). In a long browser, right-click in an open view or on its tab and choose **Find in project browser**: the browser unfolds, opens the view's group, scrolls to it and lights it. **Place on sheet…** in the same menu puts the view on a sheet you pick, or on a new one (see Sheets). A view on a sheet cannot be deleted until it is taken off the sheet.

**Rename a view.** Right-click its row in the project browser and choose **Rename**, or select the row and press **F2**: the name becomes a field in place. Enter keeps the name, Esc leaves the old one, and so does clicking away on an empty or unchanged name. It works for every plan, section, elevation, detail, 3D view, sheet and schedule (a sheet's number stays, only its name is typed); double-click a view's tab to rename it there. One undo step. The built-in **3D** has no view of its own to rename: right-click it and choose **Save as 3D view…** to save the camera as a view and name it at once. A level's own plan (First floor, Ground floor…) has no view of its own, so its name is the level's: **Rename** on its row renames the level. The right-click menu also holds the two ways to copy a view (**Duplicate**, and **Duplicate with detailing**, which takes the dimensions, texts and line edits along); the row itself shows one copy button.

![The project browser with a section and an elevation](shots/browser.webp)

Above the tree, the **Project** tab has a row of six buttons: **All | Model | Views | Layouts | Publish | Other**. **All** is the whole browser and is what you see until you choose another. **Model** shows the levels and the site; **Views** the plans, sections, elevations, details and 3D views of each set; **Layouts** the sheets and schedules; **Other** the documents. **Publish** has the **Publish…** and **Issue…** buttons (the same as in Manage). The choice only hides what the other buttons own: nothing moves, and Lapin remembers the button you last used. Arrow keys move between the buttons; hover one to see what it holds. The tabs and this row stay at the top of the browser while a long list scrolls beneath them.

## Sections

Choose **View → Section** (<kbd>SE</kbd>), or click **+** next to **Sections** in the browser. Then draw the cut line in a plan with two clicks, and click a third time on the side the section looks to: after the second click, arrows at both ends of the line show that side as you move the pointer. The section is drawn from the model and stays up to date as you change it.

![The third click: the arrows show the side the section will look to](shots/section-direction.webp)

![Section A-A through the house](shots/section-view.webp)

**Flip direction.** To turn a section round later, select it in a plan and click its flip arrow beside the middle of its line, or click **Flip direction** in its settings (**View → View settings**, or its properties). It looks the other way from the same line, its heads stay where they were, and it is one step to undo. A section that follows an element looks the way the element runs, so it has no flip; a section across a beam or a column flips the same way.

A section need not be one straight line. **Jogged section** (<kbd>SJ</kbd>) draws it as a polyline, click after click, and <kbd>Enter</kbd> finishes. It is drawn **projected** by default, as in Revit: the pieces parallel to the first one cut the model, each seeing only its own stretch, the jogs between them cut nothing and add no width, and everything is drawn in one frame along the first piece, so a grid line or a column stands in the section exactly where it crosses in plan. A piece within 1° of the first counts as parallel; any other piece is a jog, and where it runs at an angle the cut moves from one parallel piece to the next at its middle. Set **Jogged** to **Developed** in the view's settings to cut along every piece instead, the jogs too, each seeing only between its own ends, drawn side by side at their real lengths with a fine dashed line marking each jog (a line that turns back over itself is always drawn developed). **Curved section** (<kbd>SV</kbd>) draws an arc through three points (its start, its end, a point on it) and unrolls it the same way, so a curved facade reads at its true length. **Section along** (<kbd>SA</kbd>) picks an element with a line in plan, a road or a path, a ditch, a retaining wall, a wall, a beam, a footing or a drafted polyline, and follows it as it is now; it writes the stations along the bottom (0+020, every tenth of the scale, or the step you set under **Stations** in the view's settings). In the plan, a section's points are grips: drag one, drag a piece's middle to add a jog, Ctrl/⌘-click a point to take it out. Shown in 3D, a jogged or developed section cuts the model along its first piece and lays its drawing piece by piece, each on its own plane.

![A jogged section through the house, projected: the two pieces parallel to the first cut, the jog between them cuts nothing](shots/section-jogged.webp)

![A jogged section's settings: Jogged, projected or developed](shots/section-jogged-setting.webp)

![The same section developed: its three pieces side by side, the jogs marked](shots/section-jogged-developed.webp)

Select the section in the browser to set its scale, its depth, its discipline and its style in the properties panel.

### How wide a section sees

A straight section is **limited to its ends**: it cuts and sees only the strip between the two ends of its line, its length, across its whole depth. A long terrain, a road or the building next door reaching past its ends is not drawn there, so a 10 m section through a wall is 10 m wide even on a 70 m site. A new section has **Limit to its ends** ticked in the view's settings. Untick it to draw everything the section's plane crosses, however wide. A section saved before this option came opens with it unticked, drawn exactly as it was; tick it when you want it. Each change is one step to undo. Selected in a plan, a limited section shows the strip it sees: its two sides, from its ends out to its far line (out to its far grip when it sees without end). Grid lines and other sections' markers beyond its ends are left out of it, and sheets, the PDF and the DXF print what the view shows. A jogged, curved or following section has no such box: each of its pieces always sees only between its own ends.

![Section E-E limited to its ends: the wall and the terrain between the two ends of its line](shots/section-limit-ends.webp)

![The section's settings: Limit to its ends](shots/section-limit-ends-setting.webp)

![The same section without it: the terrain drawn over its whole width, the wall small in the middle](shots/section-limit-ends-off.webp)

![The section selected in plan: the strip it sees, from its line out to its far line](shots/section-limit-ends-plan.webp)

### How far a section sees

A section draws what its plane cuts and, behind it, everything it sees up to its **depth**. Empty, the depth has no end. Set it under **Depth** in the view's settings (**View → View settings**, or the section's properties). You can also drag it in a plan: select the section, and a grip stands on its far line, at the middle. Drag the grip towards the cut or away from it. A dashed line shows where the section stops seeing. A section without a depth has the grip out in front of its line, ready to drag in. Ctrl/⌘-click the grip and the section sees without end again. Each change is one step to undo.

**Beyond the cut** in the view's settings says what the section draws up to its depth:

- **Full depth**: everything it sees, in the seen pen. This is the default, and how sections were drawn before.
- **Cut + near**: what lies within **Near depth** of the cut (1 m unless you set it) is drawn as usual. An element lying wholly farther away is drawn in the background pen, thin and grey, with its surface hatches greyed too, like ArchiCAD's marked distant area. Use it to keep the cut readable with the building in the background.
- **Cut only**: only what the section plane cuts, with nothing seen beyond it. Use it for details. Walls, slabs and beams keep their cut hatches. Nothing farther is drawn: no surface hatches, shadows, silhouettes or voids.

A view style says it for all its views (**Manage → View styles**: the **Beyond the cut** and **Near depth** columns), and a view can set its own over its style. The button beside the field puts the view back on its style. The background lines are on their own layer (*BEYOND*). **Manage → Object styles** can give them another pen or colour. Sheets, the PDF and the DXF print exactly what the view shows. **Show in 3D** cuts the model and keeps to the section's depth.

An elevation has the same settings. Its **Depth** is measured from the front of the model, or from its marker's line once the marker is moved into the building. Once it has a depth, its far line has a grip in the plan as well. **Cut + near** puts what lies farther than the near depth in the background. **Cut only** applies only when the marker has been moved into the building, so that the elevation cuts. An elevation outside the building cuts nothing and draws everything.

![A section's settings: Beyond the cut set to Cut + near, its near depth and its depth](shots/section-depth-settings.webp)

![Cut + near: the cut walls drawn as usual, the north wall 6 m away in the thin grey background pen](shots/section-depth.webp)

![Cut only: the same section with only what its plane cuts](shots/section-cut-only.webp)

![A section selected in plan: its far line dashed, with the grip that drags its depth](shots/section-far-grip.webp)

**The view's scale.** At the top of a plan, a section or an elevation, beside the zoom (its size on screen against paper; a plan zooms in to at least 7000 % of paper size), the scale picker shows the view's scale and changes it: one of the project's standard scales, or **Custom…** for one of your own (1:75; in a project in feet also `1/4" = 1'-0"`, see [Units](getting-started.md#scales-areas-and-volumes-in-feet)), in one step to undo. On a sheet, pick a view and its scale shows there too; changing it changes the view, on every sheet that shows it. **Default scales…** opens **Manage → Drafting standards → Project**: **Standard scales** are the scales the picker offers, and **New plans at 1:**, **New sections at 1:** and **New elevations at 1:** the scale each new view takes (empty: 1:100). A level's plan with no view of its own draws at the plan scale.

![The scale picker at the top of a section, beside the zoom](shots/view-scale.webp)

### Where a section is marked

A section's line is drawn in every plan, and the section is marked in every other section and elevation its plane crosses: a fine dashed line where the plane cuts the view, with the section's name and an arrow looking the way the section looks at its top, the same size on paper as in a plan. A section is never marked in itself. Click a marker to select the section, double-click it to open it.

**Marker size.** **Manage → Drafting standards → Project** sets how large the markers are drawn, in paper millimetres, for sections and elevations apart: **Section marker size** (a section's arrows are 0.7 of it) and **Section marker text**, **Elevation marker size** (the elevation's circle across) and **Elevation marker text**; 10 mm and the Standard text style's height until you set them. A project that had one marker size keeps it for both. A section or an elevation of its own size has **Marker size (mm)** and **Marker text (mm)** in its properties; empty, it takes the project's. The engine draws the markers, so plans, the sections they cross, sheets, the PDF and the DXF all follow.

**The marker's text.** Lapin's own section head, and the marker in the sections and elevations it crosses, write the section's name (*Section 1* for a new one). To change it, select the section and type in **Mark**, under **Marker symbol** in its properties: the field shows greyed what the marker writes now, and what you type is written instead, on both heads, in every view, on sheets, in the PDF and the DXF, while the section keeps its name in the project browser and on its sheet's title. Empty **Mark** again and the marker is automatic as before. Renaming the section (at the top of the properties panel, or in the project browser) changes the automatic text. With a head symbol (**Marker symbol**, for example Lapin's *Section head (bubble and arrow)*), the symbol writes the section's number on the sheet it is placed on (`{mark.number}`) and that sheet's number: the **Mark** goes before that number, also in callouts and view titles that write it. An elevation has the same **Mark** for its marker. One step to undo.

![A section's Mark in its properties, under its marker symbol](shots/section-mark.webp)

**Moving a section.** Select the section in a plan and move it with **Move** (or drag it by its line): as in Revit, it cuts where you put it, and turned or mirrored it looks the turned or mirrored way. Each head (its arrow and name) has a grip of its own: drag it to move the head off the line's end, for example clear of a dimension, and a fine leader joins it back; the section cuts the same. <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-click the grip to put the head back. A section across or along an element follows the element and is moved with it.

**Moving a section's mark in a section or an elevation.** Where another section crosses a section or an elevation, its mark there (a dashed line, its arrow and name at the top) can be moved clear of the grids and the other annotations, in that view alone. Select the mark: its top and bottom ends have grips; drag one along the line to draw it longer or shorter there. The grip on its arrow moves the head off the top end, a fine leader joining it back. <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-click a grip to put that part back as drawn. Only the mark moves, never the section's cut, and the other views draw the mark as before. Each drag is one undo step, and sheets, the PDF and the DXF print the mark where the view shows it.

Each section sits on a **marker layer** (**Sections** at first; **Marker layer** in the section's properties changes it), and each view chooses what it marks. **View → Sections…** lists the project's sections by layer for the view in front, with a checkbox per layer and per section for this view alone, the layer of each section (an existing one, or **New layer…**), and in how many views each is hidden. A sheet marks what its views mark.

**Where a section's marker shows, for every view at once.** A section made for one drawing (a shop drawing's detail, say) need not be marked on every plan. **Marker shown in** in the section's properties says where its marker goes: **all** (every plan, and every section and elevation it crosses, as before), **views** (only the views it lists) or **none**. Select the section's marker in a plan, a section or an elevation and right-click it: **Show the marker only in this view** lists that view alone (the level's plan stands for that level's floor plan), **Hide the marker in every view** sets **none**, and **Show the marker in every view** puts it back everywhere. **Hide in view** on the same menu hides the selected marker in that view alone, and **Section marks** in **Visibility / Graphics** (<kbd>VV</kbd>) hides every section's marker in a view. A view's own hiding still applies over the section's setting. Each is one undo step, and sheets, the PDF and the DXF mark what the views mark.

**A section's heads and its cut line.** A section can be marked at one end only, its line drawn whole, as short heavy segments at its ends, or not at all, as GB/T 50001 marks a detail cut on one side (fig. 7.2.2). Select the section and, in its properties under **Marker symbol**, **Heads** puts them **At both ends** (as always), **At the start**, **At the end** or **None**, and **Cut line** draws it **Drawn whole**, **Its ends only** or **Not drawn**; **Cut line ends (mm)** says how long those ends are on paper, 10 mm until set, in the heavy pen of the line's ends. With its ends only, an end without a head drops its segment too, so one head leaves one short cut; with no head, both ends keep theirs. **Start head** and **End head** give each end a symbol of its own over the section's **Section head** (**Project's choice**: the section's head, then the project's **Section head at the start** or **at the end**, then its **Section head**). **Project's choice** takes **Manage → Drafting standards → Project**: **Section heads**, **Section cut line** and **Section cut line ends** set every section that says nothing (and, under **Marker symbols**, **Section head at the start** and **Section head at the end**). A view can draw a section its own way too: right-click its marker → **Section marker in this view** or **Every section marker in this view** (**Head at the start**, **Head at the end**, **Heads at both ends**, **No head**, **Cut line drawn whole**, **Cut line at its ends only**, **No cut line**, **As drawn by default**), over the section's. Where a section is marked in another section or an elevation, its mark keeps its head at the top unless the section has no head at all; that view's own choice counts from the bottom (**Head at the bottom**) to the top. A head keeps its grip and its fine leader, a symbol's `{mark.number}` and `{mark.sheet}` stay live, and a double-click still opens the section. A marker with no head and no line is refused: **Marker shown in** **none** hides it. Each change is one undo step, and sheets, the PDF and the DXF print what the view shows.

To draw the GB/T one-sided detail mark: make a symbol of the detail index (a fine leader along the cut, a circle with `{mark.number}` over `{mark.sheet}`) as in [Marks of the views](drafting.md#marks-of-the-views), choose it as the section's **End head**, set **Heads** to **At the end**, **Cut line** to **Its ends only** and **Cut line ends (mm)** to 6–10, then drag the head's grip a little off the end to the side the section looks to.

![A section marked at one end, as GB/T 50001 fig. 7.2.2: a short heavy cut, the detail index drawn by a symbol of the user's with the section's number over its sheet's](shots/section-one-sided.webp)

![The section's Start head and End head, its Heads, its Cut line and its ends' length, in its properties](shots/section-ends-properties.webp)

**Grids and levels drawn in part.** A view can show only part of a grid axis or of a level's mark. Select an axis or a level's mark in a plan, a section or an elevation and right-click it: **Axis in this view** (or **Level in this view**) chooses **Bubble at the start**, **Bubble at the end**, **Bubbles at both ends** or **No bubble** (for a level: its marker **on the left**, **on the right**, **on both sides** or **No marker**), and **Line drawn** draws the line or leaves it out, so a level can show only its triangle and its text, or an axis a bubble at one end. **Every axis in this view** and **Every level in this view** set the same for all of them in the view, and the axis or level's own choice goes over it. **As drawn by default** puts it back. In a section or an elevation, an axis starts at the bottom and a level on the left; in a plan, an axis starts where it was drawn from, and levels are not drawn. A mark keeps an end or its line: to hide it whole, use **Hide in view**. Nothing set, a view draws them as before: in a plan the axis' own **Bubbles**, in a section or an elevation the bubble at the top and the level's marker on the right. Each change is one undo step, and sheets, the PDF and the DXF print what the view shows.

A section cut across a beam or a column (**Section here**, **Section across** on the Simple rebar tab) has grips in plan too: drag either end along the line to give that side more or less margin, drag the middle along the element to move the station it cuts at. The section's window follows.

![View → Sections… for the south elevation](shots/sections-dialog.webp)

## Elevations

<!-- video elevations-entourage -->

**+** next to **Elevations** makes the four elevations of the building at once.

![The south elevation](shots/elevation-view.webp)

Every plan marks each elevation in front of the building, clear of the sections' heads there: a fine chain line across the way it looks, and in its middle a circle whose black arrow points at the building, with the elevation's name behind it. Click the marker to select the elevation, double-click it to open it. **Elevation marks** in **Visibility / Graphics** (<kbd>VV</kbd>) hides them in a view.

**How far an elevation reaches.** Select the elevation in a plan: its line has a grip at each end. Drag one along the line to stretch or shorten the elevation on that side; the elevation then draws only what lies between the two ends, and its sheets and PDF follow. Each drag is one undo step. Until you drag them, the line spans the whole building and grows with it.

**Moving an elevation's marker.** Drag the circle's grip, or select the elevation and use **Move**: the marker goes where you put it, further out from the building or along its line, in one undo step. As in Revit, the marker's line is where the elevation starts seeing. Left outside the building, where a new elevation's marker stands, it sees the whole building. Moved into the building, it shows only what lies beyond its line, and what the line cuts is drawn cut, with the materials' cut hatches, as in a section: an interior elevation. Its reach along the line keeps its own grips. An elevation is not turned or mirrored by Move: it looks north, south, east or west, or at an angle of its own (below). A pinned elevation or section (**Modify → Pin**) is not moved until it is unpinned.

![The south elevation's marker moved into the house: the elevation from there, the inner wall cut](shots/elevation-clipped.webp)

![An elevation's marker in plan, moved out from the house, its line shortened, a section's head moved off its end](shots/elevation-marker.webp)

### Free elevations

**View → Free elevation** (<kbd>E</kbd> <kbd>F</kbd>) makes an elevation that looks at any angle, for a wing at a slant or a facade that faces no compass point. It is drawn in a plan as a section is: click its marker line's start, its end, then a point on the side it looks to; arrows show that side as the pointer moves. The elevation opens, and in the plan its marker stands on the line you drew and reaches as far as it, with the same grips as any elevation's: its ends stretch or shorten it, its circle moves it. Drawn in front of the building, it sees the whole of it; drawn across the building, it starts seeing at its line, as a marker moved inside does. One undo step.

![A free elevation drawn in front of the house at a slant: its marker on the line, a grip at each end](shots/free-elevation-plan.webp)

![The free elevation: the south facade seen a little from the east, the east wall's window at the edge](shots/free-elevation.webp)

**Direction.** Select an elevation: its **Direction** (2D / View tab) is **North**, **South**, **East**, **West** or **Custom**. Custom adds **Looks at (°)**, the direction the elevation looks in, in degrees anticlockwise from +X (east): 90 looks north, as a south elevation does. A free elevation reads Custom with the angle it was drawn at. Changing the direction is one undo step; a marker on a line of its own (moved, its reach set, or drawn with the tool) turns about the line's middle and keeps its reach, any other stands in front of the building again. The key plan's arrow shows the way it looks.

![An elevation's Direction: Custom, looking at 96.52°](shots/elevation-direction.webp)

### Sun shadows

A floor plan, an elevation, a section or a site plan can draw the shadows the sun casts on what it sees, filled under its lines, so they print on sheets and in PDF and DXF. Choose them in the view's properties, under **Sun shadows**:

- **own sun**: a sun of the view's own. By default the drawing convention: the sun over your left shoulder, its rays along a cube's diagonal (from 45°, 35.26° high), so a shadow is as deep as what casts it stands out. **Sun from** and **Sun altitude** turn it; **Drawing convention** brings it back.
- **project sun**: the sun of the project's place (Manage → Location) on a day and at an hour of the view's own. **As in Sun and shadows** takes the day and hour of View → Sun and shadows.

A section casts and receives only what lies beyond its cut. A floor plan receives shadows on what lies below its cut plane, down to the bottom of its view range, as its lines do: nothing below that bottom receives a shadow, and a sloped floor, ramp or terrain that crosses it is shaded only down to it. What it cuts casts with its whole body, as it stands in the building: a wall 3 m high throws the shadow of its top, not of the cut, so the shadow is as long as the sun makes it. What stands wholly above the cut (the roof, a slab overhead, the storey above) casts none. Turned on in a storey's own plan, the plan is kept as a view of its own. A reflected ceiling plan (looking up) draws no shadows.

![The south elevation with the roof's shadow](shots/elevation-shadows.webp)

![A view's sun shadows](shots/view-shadows.webp)

### Surface hatches

An elevation or a section hatches each face it sees with its material's **Elevation** hatch (**Manage → Materials**, the **2D graphics** tab): its pattern, scale, angle, pen and fill. Only the part of a face no nearer element hides is hatched, so a facade's render or brick shows round its doors and windows, and a section hatches what it sees beyond its cut, not behind the elements it cuts. A layered wall shows its outermost layer's material. The hatch is drawn under the lines, so it prints on sheets and in PDF and DXF (layers SURFACE-HATCH and SURFACE-FILL).

With **Alignment** *view* the pattern runs on from one face to the next; with *layer* it lies on the face itself, along its level line from its bottom corner, and a face seen at a slant shows it foreshortened. One material going on in one plane across several elements is hatched as one, unless the view style's **Join materials** is off.

Until you choose one, a material's elevation hatch comes **from the name**, as its section hatch does, and **Manage → Materials** shows which (*from the name (BRICK)*): brick and masonry BRICK, stone STONE, timber BOARDS, metal cladding VERTICAL, roof tiles, shingles and slates HORIZONTAL, tiles TILES, gravel and earth as in sections. Insulation, membranes, plaster, render, paint and concrete get none: insulation's BATT is a section's hatch, never suggested for a surface (chosen by hand, it is drawn). Choose **none** to draw nothing. A jogged, curved or along-an-element section hatches each of its pieces between the piece's ends, and draws their sun shadows the same way. The view style's **Surface hatches** (**View → View settings**, **Manage → View styles**) turns them off for whole views: on in Architectural, off in Structural, MEP and Coordination. Plans keep their own cut and plan hatches. A roof's covering is hatched by its covering material, so a tiled roof shows its courses on the slopes the view sees, and none on those turned away.

Plans hatch the floors they see the same way: the top of a floor below the cut takes its top layer's surface pattern, under the walls and what the plan cuts, on the layer FLOOR-HATCH. The view style's **Floor surface hatches** turns it off for whole views: on in Architectural, off in Structural, MEP and Coordination, and off in every style of a project made before. See [Floors](floors-roofs.md#floors). Under furniture and sanitary fixtures both hatches stop at the piece's outline when the style's **Mask under furniture** is on (on in every style of a new project, off in a project made before); see [Furniture](furniture.md).

![The south elevation, its facing brick hatched as its name suggests](shots/elevation-surface-hatch.webp)

![A jogged section hatching the garden wall its last piece sees](shots/section-developed-surface-hatch.webp)

![Surface hatches in the view's settings](shots/view-surface-hatch.webp)

## 3D views

<!-- video section-3d -->

Double-click **3D** to open the 3D view. Drag with the left button to orbit around the model. The key plan at the top right shows where you are looking from. **Plan**, **Persp** and **Fit** change the camera. The zoom is where it is in every view, at the bottom right: **Fit** (and <kbd>ZE</kbd>) frames the model, and the **Zoom** menu beside it holds *Zoom to fit*, *Zoom to the selection* (<kbd>Shift</kbd>+<kbd>Z</kbd>, ZS), *Zoom region*, *Zoom in* and *Zoom out* (<kbd>+</kbd> and <kbd>-</kbd>) and *Zoom before* (ZP takes back the camera before the last zoom). A plan, a section and an elevation have the same two controls, with *Paper size* added. **Display**, at the top, beside the mode and level card, gathers the 3D look: the visual style (*Shaded*, *Shaded with edges*, *Hidden line*, *Wireframe*), **X-ray** (turning it off returns to the style it was switched on over), **Fog**, then under *Look* the **White model** (every element a light white-grey; the Diagram look), **Sky and landscape** and **Sun and shadows**, and apart, under *This computer*, **Display quality…** (how hard this computer works for the look). A plan, a section and an elevation have a **Display** button at the same place, with *Visibility / Graphics…*, *View settings…*, *Object styles…* and, for a plan, *View range…* and *Storeys shown…*. The ribbon's buttons for them stay.

![The 3D Display menu](shots/display-menu-3d.webp)

![A plan's Display menu](shots/display-menu-plan.webp)

**Zoom to area.** To look closely at one part of the model, choose **View → Zoom region** or type <kbd>ZW</kbd> (or ZOOM, as in a plan) and drag a box over the screen around what you want to see, or click its two corners. The camera flies to it so the box fills the view: in perspective it turns to the middle of the box and moves toward the model under it, and in the orthographic view (**Persp** off) it slides across and narrows. The view never zooms out this way, and stops short of passing through what is under the box. <kbd>Esc</kbd> cancels, and ZP takes the camera back to before. To keep a camera, duplicate the 3D view.

**Two-point perspective.** In perspective, the **2P** button beside **Persp** in the key plan (and on the ViewCube, when it is shown) keeps vertical edges vertical, as an architect's camera with a shift lens does: the camera looks level from where it stands and its picture is shifted up or down so the point it orbits round stays in the middle. Orbit, zoom and pan work as before; only the picture is taken level. **2P** again goes back to the ordinary perspective; the orthographic view has no vanishing points and does not need it. A 3D view saved with **2P** on keeps it, and its drawing on a sheet and in the PDF is the same two-point picture. Looking down or up steeper than 60°, the picture shifts no further, so the point orbited leaves the middle. The command **Two-point perspective (3D)** in the keyboard shortcuts switches it too.

![The same view in two-point perspective: its vertical edges stay vertical](shots/two-point.webp)

The mouse wheel zooms to the point of the model under the cursor, which stays where it is on the screen; the zoom stops just short of that point and never passes through it. A drag with the left button turns the view round the selected elements' middle, which stays where it is on the screen, so you can look at them from every side; with nothing selected it turns round the point of the model under the cursor where the drag starts, and round the middle of the view if the cursor is over empty space. **View → Zoom to cursor** and **View → Orbit around selection** turn each off (the wheel then zooms to the middle of the view, and the view turns round its middle), and so do the checkboxes in a 3D view's properties. The choice is kept on this computer.

**Orbit speed.** **File → Preferences → Mouse and navigation → Orbit speed** sets how far a drag across the 3D view's height turns it: 180° by default (Lapin turned 360° before), from 90° to 720°. **Slower close up**, on by default, turns more gently when the point the view turns about is within 10 m of the camera, down to a third of the speed at a metre or less, so a close view of a wall or a detail does not spin out of sight. Kept on this computer.

### A 3D mouse (3Dconnexion SpaceMouse)

In Chrome and Edge, Lapin reads a 3D mouse itself, through the browser (WebHID), with no 3Dconnexion software needed. **File → Preferences → Mouse and navigation → 3D mouse → Connect a 3D mouse…** opens the browser's list of devices: choose yours once, and Lapin opens it by itself on the next visits. Other browsers cannot read the device, and the desktop app has not been tried with one yet.

- **In the 3D view:** twist the cap to turn round the vertical, tilt it forward and back to look up and down, both about the point under the cursor; push and pull it to zoom, move it sideways and up and down to pan.
- **Settings:** **Speed** (0.25× to 4×), **Turn round** for an axis that goes the wrong way (devices and drivers do not agree on the signs), and **One axis at a time**, which follows only the strongest movement. While the device is connected, the line under them shows the axes as it sends them. Kept on this computer.
- **Buttons.** **Assign a button…** waits for a button on the device: press it, then choose what it does: a view (top, front, back, left, right, an isometric corner), turning the view 90°, a fit, plan or isometric, perspective or orthographic, Escape, or any command. By default button 1 is **Fit: the whole model** and button 2 **Plan or isometric**. A button shows in the list once it has been pressed. The 3DxWare driver may keep some buttons for itself (its menu, for one): give them nothing in the driver's settings for Chrome, or quit the driver, and Lapin sees them.
- While the device moves, the wheel turns the 3DxWare driver makes of push and pull are ignored, so the zoom is not doubled.
- Plans, sections and sheets are not moved by the device yet. There, and in a browser without WebHID, the driver still turns push and pull into the mouse wheel, and in its settings a button can be given one of Lapin's keys: <kbd>+</kbd> and <kbd>-</kbd> (zoom in and out), <kbd>Shift</kbd> <kbd>Z</kbd> (zoom to the selection) and the letters <kbd>ZE</kbd> (frame everything).
- **Extensions** can drive every view from a device through its maker's own driver (the extension SDK's navigation providers, version 1.6). While one does, Lapin's own reading of the device steps aside, so nothing moves twice.

### X-ray, or a see-through view

View → **Visual style** goes round shaded, shaded with edges, **X-ray**, wireframe and **hidden line**; View → **X-ray** switches X-ray on and off directly. In X-ray every surface of the model is drawn see-through, its edges kept, so you can see through walls and floors to what is behind them. What is selected stays solid and highlighted, and a click still picks the element under the cursor. The style is the 3D view's, for looking only: it changes nothing in the model, the drawings or the exports. To make only some categories see-through (the roof, the slabs, the walls), set their transparency per category in **Visibility / Graphics** (<kbd>VV</kbd>); that one also reaches sheets and exports.

![A house in X-ray, one wall selected](shots/view-xray.webp)

### Hidden line

**Hidden line** is the 3D view's drawing-like style, as in Revit's Hidden Line: every face white, every visible edge black, the edges behind a face hidden, and no shading, no shadows and no sky. Choose it in the **Display** menu at the top left of the 3D view (**Visual style → Hidden line**), or step to it with View → **Visual style** (it follows wireframe). It is a look for the screen only, like the others: the model, the drawings and the exports are unchanged, and the **Display quality** you chose comes back when you pick another style. A colour set in **Visibility / Graphics** does not show in it (every face is white); a hidden element stays hidden.

![A house in the Hidden line style](shots/view-hidden-line.webp)

### A section in 3D

Right-click a section in the browser and choose **Show in 3D**. The 3D view cuts the model along the section's line. It keeps the side the section looks at, up to the section's depth if it has one. Every cut element is closed where it is cut, layer by layer, each layer in its own material: a wall shows its brick core and its plaster, as solid as the wall is. **Hatches** on the chip at the bottom of the 3D view lays the section's drawing on the cut instead, with the cut fills and hatches a sheet prints. The section's dimensions, level marks, tags and texts lie on the same plane, the same size and in the same place as in the section. Lines keep their pen weights and their full dash patterns. Those drawn beside the building stand in the air beside the cut. **Annotations** on the chip at the bottom of the 3D view hides them or shows them again. An elevation's **Show in 3D** turns the camera to look the way the elevation does.

![The section's right-click menu in the browser](shots/section-3d-menu.webp)

![Section B-B seen in 3D](shots/section-3d.webp)

To see the whole model again, click the **×** on the **Section** chip at the bottom of the 3D view, or choose **Show in 3D** again.

![Section B-B with Hatches on: the cut as the sheet prints it](shots/section-3d-hatches.webp)

### The section box

**View → Section box** (shortcut BX) cuts the 3D view to a box. The box starts round the whole model. Each face has an arrow in its middle: drag it to move that face. Every element the box cuts is closed on that face, layer by layer, in its materials, and the faces meet cleanly at the box's edges. A click on such a cut face selects the element it closes, and the cursor over it lights that element, as on the element's own faces. **Cut at plan** sets the box's top at the active level's plan cut (its view range), so the level reads in 3D as its plan cuts it. **Fit** puts the box back round the whole model; **Fit to selection** (also in the command palette, *Section box: fit to selection*) puts it round the selected elements with a small margin, one undo step like every box change, and turns the box on if it was off. To turn the box, drag the round handle past its top corner (by the degree; hold Shift for 15° steps), or select a wall and click **Align**: the box turns the way the wall runs. **Hatches** draws the box's cuts as a sheet does, instead of the materials: a level face (the box's top or bottom) with each material's **Cut (plan)** fill and hatch, as a plan draws it, and an upright face with its **Cut (section)** ones. A saved 3D view keeps its section box: save the view with the box on, or open a saved view and set its box, and the box is there each time the view opens. **Hide box** on the **Section box** chip hides the box's frame and handles so they do not stand in the picture, while the cut stays active; **Show box** brings them back (the choice is not saved with a view). The **×** on the chip turns the box off.

**Views from the box.** Right-click a face's arrow for a 2D view made from that side of the box: **Create section here** on a side face (a section on the face, looking into the box, as deep as the box, its crop region the face), **Create elevation here** on a side face that looks north, south, east or west (the elevation of that side, its marker on the face, as far as the face reaches and as deep as the box; turn the box square to the compass first, else use a section), **Create floor plan here** on the top face (a plan of the storey the face stands in, cut at the face and seeing down to the box's bottom) and **Create ceiling plan here** on the bottom face (cut there, seeing up to the top). A plan is turned the way the box is, so its crop region is the box's outline. Each is one undo step and opens at once; it is an ordinary view, with its line, depth, view range and crop region edited as any other's, and it never becomes the storey's own plan. Moving the box afterwards does not move the view.

![A section box face's right-click: Create section here, Create elevation here](shots/section-box-views-menu.webp)

![The section box cut at the ground floor's plan, its east face dragged in](shots/section-box.webp)

![The same box with Hatches on: the cuts as a sheet draws them](shots/section-box-hatches.webp)

### One storey at a time

To look inside the building, show only some of its storeys. Right-click a level in the project browser and choose **Show only this level in 3D**, or **Show this level and below in 3D** to see the building cut at that level. The level becomes the active one, and the 3D view follows the active level: click another level in the browser to go up or down a floor.

![The level's right-click menu in the browser](shots/storeys-3d-menu.webp)

![The ground floor alone in 3D](shots/storeys-3d.webp)

**View → Storeys shown**, or the 3D view's properties, sets the rest:

- **Show**: every storey, the storeys ticked, the active storey only, or the active storey and those below.
- **On no storey**: what stands on no storey (the site, the terrain, linked files) is shown or hidden.
- **Cut above its level**: the model is cut that far above the highest storey shown, 1.20 m at first, as a plan cuts it. Every element cut there is closed on the cut, layer by layer, in its materials, as a section shown in 3D is.

![The ground floor cut at 1.20 m: its walls closed, layer by layer](shots/storeys-3d-cut.webp)

The storeys hidden are not drawn, and you cannot select them, fit to them or walk on them. What a cut takes away (the cut above the storeys shown, a section shown in 3D, the section box) is not there for a walk either: you walk past a wall's upper part the cut has removed, and the caps on the cut close what it opens. **File → Export 3D…** takes the 3D view as it shows it (see [Import and export](import-export.md)). A saved 3D view keeps its own choice. The **Storeys** chip at the bottom of the 3D view says what is shown; its **×** shows every storey again.

### Without finishes, or the cores only

A 3D view can show the structure of the building alone, as a structural plan does. In the 3D view's properties (with nothing selected), or in **View → View settings** with the 3D view in front, **Partial structure display** shows:

- **Entire model**: the walls, floors and footings as they are built;
- **Without finishes**: without the layers whose material is a finish (plaster, render, paint, tiles, boards, floor coverings, or a material whose category is Finish in Manage → Materials); the insulation stays;
- **Core only**: only the layer marked as the core (the brick, the concrete slab);
- **Core of load-bearing elements only**: the cores of the load-bearing elements alone (see [Partial structure display](#partial-structure-display)).

![A house in 3D with the core only: the walls are their brick, the floors their slab](shots/layers-3d-core.webp)

Each layer kept stays a closed solid in its own material, so a cut or the section box closes it as before. Doors and windows stay in their openings; a reveal lined in a finish goes with the wall's finishes. A 3D view takes its layers from its style, like a plan: set its **Discipline** to Structure and it shows the cores only; set **Partial structure display** to choose otherwise, and the button beside it goes back to the style's. The **Layers shown** chip at the bottom of the 3D view says what is left out; its **×** shows every layer again. The layers hidden are not selected or walked against, and **File → Export 3D…** as the view shows it exports the same layers.

### Walking into a room

In a plan, right-click inside a room and choose **Walk in 3D**. The 3D view puts you inside the room, 1.60 m above its floor, looking along its longest side.

![A room's right-click menu in the plan](shots/room-walk-menu.webp)

![Standing in the living room](shots/room-walk.webp)

- Drag with the left button to look around.
- <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> or the arrow keys walk. Hold <kbd>Shift</kbd> to run. <kbd>Space</kbd> jumps.
- The mouse wheel steps forward and back.

You walk as a person would. Walls, columns, furniture and closed windows stop you, and you slide along them. You stand on floors, walk up and down stairs and ramps, and fall if you walk off an edge. Doors are open for you: walk through their openings. Only what the 3D view draws stops you: hidden elements, the storeys it does not show and what its cuts take away are not in your way.

![Walking to the bedroom's door](shots/room-walk-door.webp)

![Up the stair](shots/room-walk-stair.webp)

**Fly** in the walk's chip, or <kbd>F</kbd>, lets you fly instead: no gravity, and you pass through walls and floors. <kbd>E</kbd> and <kbd>Q</kbd> go up and down. Press <kbd>F</kbd> again to walk; you drop onto the floor under you.

The walk's keys (<kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd>, <kbd>Q</kbd>, <kbd>E</kbd>, <kbd>F</kbd>) go by their place on the keyboard, as in games, not by the letter printed on them: on a QWERTZ keyboard they are the same keys, on AZERTY they are <kbd>Z</kbd> <kbd>Q</kbd> <kbd>S</kbd> <kbd>D</kbd> to walk and <kbd>A</kbd> and <kbd>E</kbd> to fly up and down.

<kbd>Esc</kbd> or **Exit walk** brings back the camera you had before.

### Realistic, with the sun

View → **Display quality** sets how the 3D view renders, on this computer:

- **Drawing**: the sheet’s palette and an even light, as Lapin always drew. Quick on any computer.
- **Medium**: the sun’s shadows, shade in the corners where faces meet, and light from the sky.
- **Realistic**: the sky behind the model and a ground under it (where the project has no terrain), and glass the light comes through. For presenting, on a good graphics card.
- **Diagram**: soft volumes like a card model, with the sun’s soft shadows and thin light-grey edges on a light background. For massing and volume studies (see *Diagram display* below).

In every display, the 3D view draws the elements that look alike together: the faces of one material and the edges of a few storeys are sent to the graphics card at once, not element by element, and so are the outlines of curved furniture and the glass of windows, doors and furniture, whatever its tint. A tower of thirty storeys shown whole turns as smoothly as a house. Nothing changes in what you see or select: an element you select, hover, hide or move is drawn on its own while you work on it, and joins the others again a moment later.

Seen from far away, the same displays also leave out what you could not make out anyway: the edges of small elements (windows, doors, furniture) once they are a few millimetres on screen, and elements only a few pixels big. Walls, floors and facades keep their edges, so the building keeps its outline and its storeys. Come closer and everything is drawn again; what you select or hover always keeps all its edges, and while elements are isolated or the view is cut by a section box nothing is left out. **Display precision** (Project settings → **Project**, or the button in View → **Display quality**) decides how much: **Fast** leaves out a little more, **Balanced** (the default) as described, **Precise** draws everything at any distance.

In **Medium** and **Realistic** the sun's shadows reach over the whole site: View → **Display quality** → **Sun shadows** is **Automatic** by default, which draws them in two maps, a sharp one round what you look at (as before) and a coarser one over the rest of the model, so the far buildings of a large site cast their shadows too instead of none. Turning round the model keeps both where they are, so they are not drawn again as you turn. **Sharp cascades** makes both sharper, for a good graphics card; **Near the camera only** keeps the single map round what you look at. A weak graphics chip keeps the single map unless you choose cascades. Kept on this computer.

![A tower and its neighbours in the realistic view, every building casting its shadow](shots/view-sun-cascades.webp)

While the camera moves, a view that has many pixels to fill (Medium and Realistic, with shadows, shade in corners and reflections, on a large or Retina screen) may draw fewer of them, so it keeps turning smoothly: View → **Display quality** → *Resolution while moving* is **Automatic** by default. The view is then a little softer while it turns, orbits, pans, zooms or walks, only when its frames come slowly, down to half the screen's density at most; as soon as the camera stops it is drawn once more at the full resolution. Where the view already turns smoothly nothing changes. A still view, pictures, renders, videos and exports are always at the full resolution. Choose **Off** to keep the full resolution while moving too. Kept on this computer.

A large model (a tower of many storeys, thousands of elements) may be held back by what the view sends the graphics card each frame rather than by its pixels: View → **Display quality** → *Effects while moving* is **Automatic** by default. While the camera moves, the view leaves out the shade in corners and the glow, and the reflections and the light bounced in the rooms wait (the pictures already made are kept); when the frames still take long to make, it also draws the small elements far away as the **Fast** precision does. As soon as the camera stops it draws everything again, so a still view is the same picture as with the setting **Off**. Kept on this computer.

A large window no longer fills the graphics memory: View → **Display quality** → *Memory on large windows* is **Automatic** by default. The 3D view keeps its buffers (the canvas with its samples and, in Medium, Realistic and Diagram, the shade in corners and the glow) at the window's size in pixels, so a very large window on a Retina screen could take more than a gigabyte of memory whatever the model. On such a window the view is now drawn at a little less than the screen's density, so that its memory stays about 1 GB; up to a window of about 2000 × 1200 points it is drawn at the full density, and the Drawing view, which costs less, almost always is. **Full density** draws always at the screen's density. Sheets, renders and exports are never drawn at a lower density. Kept on this computer.

A slow view can be measured instead of guessed at: View → **Display quality** → *Performance status* → **Show the performance status in the 3D view** puts a small panel in the corner of the 3D view with the frames a second, the time between frames (average and the slowest 5 %), the time the page takes to draw a frame (*CPU*), the time the graphics card takes (*GPU*, where the browser offers its timer; otherwise it says n/a: it runs from the frame's first command on the card to its last, the time the card waits for the commands included, so a frame of many draw calls reads close to *CPU*, and it is the card's own work only when it is well below *CPU*; its tooltip says so), the draw calls, triangles, lines and points drawn, the geometries and textures held, how many elements the project has, how many of them are merged and how many drawn as instances, the *long frames* (over 100 ms among the last 120, and how many of them were mostly spent outside the drawing: other work on the page, pauses to collect memory among it, which *CPU* does not count) and, in the desktop app and Chromium browsers, the page's *JS heap*. It is kept on this computer, measures only while it is on, and costs nothing when it is off. The view draws on demand, so the figures follow the camera: turn the model to see them. **Export performance log** (in the panel, in that dialog and in Help → About) saves a small JSON file with the graphics, the system, the display settings, the counts and the statistics of the last 300 frames (with the time of each spent outside the drawing, the long frames, and the page's memory with the collections seen): nothing of you or your project (no names, paths or ids). Attach it to a report about a slow view.

The pieces of a furniture type, and the doors and windows that are built the same (one type, size, hand and wall), are drawn as copies of one shape: Lapin sends the shape once and each element's place, and the 3D view draws all the copies of a material at once. A tower's furniture, doors and windows open faster and turn lighter for it; each is still picked, selected, hidden, coloured and moved on its own, and plans, sections, schedules and exports still build each where it stands. A texture on a piece, a door leaf or a frame lies on the element itself and turns with it, as it does on a placed part. A door or window in a leaning or curved wall is drawn as itself.

![A house in the realistic view](shots/view-realistic.webp)

#### Diagram display

Choose **Diagram** in View → **Display quality**, then how it colours:

- **White model**: every element a light white-grey, like a card model.
- **Pastel by category**: walls, slabs and floors, roofs, columns and beams, doors and windows, terrain and site, vegetation and furniture, and everything else each get a muted pastel.

![A house as a white model](shots/view-diagram-white.webp)

![The same house in pastel by category](shots/view-diagram-pastel.webp)

![Pastel by category at noon](shots/view-diagram-noon.webp)

The 3D display changes the screen only: drawings, sheets, the PDF, exports and the model keep their own colours, unless a view is drawn as a diagram itself (below). A colour you set for an element in **Visibility/Graphics** still wins, so you can accent a few things (the site in green, one building highlighted); glass stays see-through and the selection is still lit. Edit the pastels in **Preferences → Appearance → Diagram colours** (one colour a category, **Default colours** puts them back; each change is one step to undo). The pastels are kept in the project, so plans, sections and elevations drawn as diagrams (below) print the same colours on any computer; the choice of White model or Pastel for the 3D is kept on this computer. The light is neutral and even, so a face turned from the sun stays light and the shadows stay soft; the display has no textures (a terrain’s photo, a material’s picture), only the flat colours, and a cut-out figure keeps its outline in its colour. It has no lamps and no night, and it does not offer Render.

#### The diagram look in plans, sections and elevations

A plan, a section or an elevation can be drawn in the same look, for presentations and client documents that match the 3D: in **View → View settings** (or the view's properties), set **Diagram** to **White model** or **Pastel by category**. It is chosen view by view, so a plan can stay a technical drawing while its elevations are diagrams; a view style can say it for all its views (**Manage → View styles**, the **Diagram** column), and the button beside the field puts a view back on its style.

- What the view cuts is filled with its category's colour (the white model's light grey, or the pastel), each element one soft area: its layers merged, no hatch, no membrane line.
- What it sees is filled the same way: an elevation's or a section's faces beyond the cut, and the floors, terrain and other elements a plan sees below its cut, where nothing nearer hides them.
- The outlines are thin and light: the cut 0.25 mm in mid grey, what is seen 0.13 mm in light grey. The project's **Object styles** (the technical drawing's pens) do not apply.
- The surface hatches, the floors' hatches and the rooms' floor finish hatches are off: the fills replace them. Tick them in the view's own settings to draw them over the fills.
- A colour you set for the view in **Visibility/Graphics** wins over the palette: a category's fill or line colour, a filter's colour, an element's own graphics, a phase's colour. Rooms, annotations, dimensions and tags are drawn as before.

Sheets, the PDF, SVG and DXF print exactly what the view shows. A view set to **off** (the default) draws exactly as before.

The sun is the 3D view’s: where it stands for the project’s place (Manage → **Location**) on the view’s day at its hour. View → **Sun and shadows** sets the day (the equinox and the solstices are a click away) and the hour of the 3D view in front, plays the day through, and turns the sun on in the drawing view too. Each saved 3D view keeps its own sun with it in the project, as in Revit and Archicad: a morning view and an evening view of the same model. A view that has not chosen a day or an hour shows the project’s default, set in Project settings → **Project** → **Sun defaults** (or with **Make these the project’s defaults** in Sun and shadows); with none, today at 14:00. A played day is only shown: the hour it stops at is kept. Without a coordinate system and a survey point, the place is Bucharest. The time zone follows the place’s longitude, with European summer time in Europe.

![Sun and shadows](shots/sun-dialog.webp)

#### Sky and landscape

In the Realistic view, and in its renders, the sky can have clouds and the horizon a landscape. Choose them under **Sky and landscape** in View → **Sun and shadows** (or in View → **Display quality** with Realistic chosen):

- **Sky**: **Clear sky** (as before), **Scattered clouds**, **Cloudy**, **Overcast**, or **Own picture**. The clouds follow the sun: their sunlit sides are bright, their undersides grey, and the sun's disc dims behind them. They dim the sun's light too, so the shadows soften as the sky closes; an overcast sky leaves nearly none, and the exposure opens a little as a camera's would. The button beside the list draws other clouds of the same cover.
- **Horizon**: **None**, **Hills**, **Forest edge** or **Mountains**, drawn by Lapin (the button beside the list draws another of the same kind), or **Own picture**. **Haze** fades the far ridges into the sky's colour; **Rotation** turns the landscape round the horizon.

The landscape is far away: it stays put as you walk round the model, as real hills do. It is not part of the model: it cannot be selected, a section does not cut it, and exports, drawings and quantities leave it out. Your own picture can be a panorama (2 : 1 for a whole sky; 4 : 1 or wider for a landscape all round the horizon) or a photo, PNG or JPEG; a narrower photo is repeated round the horizon, mirrored so it joins itself, and its top fades into the sky. A landscape with its sky cut out (a transparent PNG) fits best. The pictures are kept in the project, and so is the choice, so everyone who opens the project sees the same sky; a project that never chose keeps the clear sky and no landscape. The reflections and the render show the same clouds and hills. Drawing, Medium and Diagram never show them.

![Scattered clouds over the hills in the realistic view](shots/sky-scattered-hills.webp)

![An overcast sky over a forest edge: soft light, nearly no shadows](shots/sky-overcast-forest.webp)

![The same house rendered under scattered clouds, with mountains on the horizon](shots/sky-render.webp)

![Sky and landscape in Sun and shadows](shots/sky-dialog.webp)

A material with a **texture set** or maps of its own (Manage → **Materials** → 3D appearance, see [Texture sets](materials.md#texture-sets)) shows its relief, its glossy and matt parts and the shade in its joints in the Medium and Realistic views. A low sun along a wall shows it best: the mortar joints fall into shade and the bricks catch the light. The same wall, first with the brick texture Lapin draws by itself, then with the **Red brick** set:

![A brick wall under a low evening sun, with Lapin's drawn brick texture](shots/texture-wall-before.webp)

![The same wall with the Red brick texture set: relief, roughness and shade in the joints](shots/texture-wall-after.webp)

The realistic view takes some of its numbers (the shade in corners, the shadows' quality, the sun's colour) from [BimGo](https://github.com/aussieBIMguru/BimGo), by Aussie BIM Guru (MIT-0).

### Lights and the night

In the Medium and Realistic views the light fixtures light the model: an MEP **light** (see [MEP](mep.md#nodes)), a lamp from the furniture library once you give it light data, and anything made of a material that **Lights** (Manage → **Materials** → 3D appearance, next to **Glows**). Select one and its **Light** section in the properties says what it gives off:

- **Kind**: a **point** that lights every way (a bare lamp), a **spot** with its **Beam angle** (full light inside it) and **Field angle** (no light past it), or a **panel** that lights out of its face, its size its own or the fixture's.
- **Luminous flux** in lumens, as the maker states it, and **Colour temperature** in kelvin (2700 K a warm lamp, 4000 K neutral, 6500 K daylight); the swatch shows the colour.
- **Distribution**: the kind's own, one of Lapin's five (narrow and medium downlights, a wide flood, a wall washer, a pendant that lights up and down), or a maker's **IES file** (LM-63, type C) brought in with the button beside it; the file is kept in the project.
- **From** (under the fixture, its middle, near its top as in a lamp shade) and **Aimed** (down or up), and **On**.

On a fixture with a type the data are the type's, so every fixture of the type lights alike; **On** is each fixture's own. A light placed from the MEP tab starts at 1000 lm and 3500 K; fixtures placed in older projects, and anything without data, give no light until you give them some (**Make it a light**). IFC exports carry the data as **Lapin_Light** and as IFC light sources.

![A light's Light section](shots/light-properties.webp)

#### Lights placed for rendering

A light does not need a fixture. The **Render** tab's *Lighting* group has, beside **Sun and shadows**, a light button whose menu holds a **Point light** (one click: it lights every way), a **Spot light** (click where it is, then the point it lights; in 3D the second click takes the height of what you click on) and an **Area light** (a 0.6 × 0.6 m panel facing down, one click). The bar sets their **Height**, **Luminous flux** and **Colour temperature** before you click. **Aim light** points one already placed: pick it, then the point it is to light. Such a light is not an MEP element and not exported to IFC: plans draw it as a symbol (a circle with a cross, a circle with its aim, or the panel's outline), in the **Lights for rendering** category of Visibility/Graphics, the 3D view as a few lines, and the live view, renders and GLB exports use it like any fixture. Its **Light** section has the same fields, with its **Rotation** and **Tilt below the horizontal** (90°: straight down) in the properties; it moves, turns and is copied as any element.

![A spot light placed for rendering, aimed at a table](shots/light-placed.webp)

**A glowing part.** To make only the bulb of an imported lamp shine, give that part a material that **Lights**: set **Selection level** to **Part** (or click the lamp in 3D and press <kbd>Alt</kbd>+<kbd>↓</kbd>), and choose the material in the part's **Material** field (**Its own** puts it back). The rest of the lamp keeps its material, and only that lamp changes, even when others share its body. In Manage → **Materials**, **Shines** says how a material that lights gives off its light: **Down** and **Up** (the default, from a point of the part), **Sideways** (along the element's rotation), **Along its face** (the way the part's faces look, for a flat panel), or **From its whole surface**: the lumens are spread over the part's faces, so a render shows the bulb itself as the light, and the live view lights from its middle. A small bulb lit from its whole surface takes a render longer to clear of grain than a point.

**EULUMDAT.** The button beside **Distribution** also reads a maker's **EULUMDAT** file (`.ldt`, the European format): its intensities, all four symmetries, its lumens and its colour temperature, which it sets.

Set an hour after sunset in View → **Sun and shadows** and the view shows the night: the sky turns dark blue with its stars, the sun goes out and the exposure opens, so the rooms are lit by their lamps. By day the same lamps are faint beside the daylight, as they are.

![A living room at night, lit by two ceiling lights, a pendant and a spot on the far corner](shots/lights-night.webp)

![The same room at 13:00](shots/lights-day.webp)

View → **Display quality** has, for the Medium and Realistic views, the camera's **Exposure** (stops brighter or darker than the automatic exposure) and its **White balance** (automatic: daylight by day and 4000 K at night, so warm lamps stay warm; or a colour temperature of your own), **Glow** (a soft halo round lamps at night, the sun and its glints, as a camera's lens gives; never round a sunlit wall or the sky) and **Bounced light**: **From the lamps** (the default), **From the sun, the sky and the lamps**, or **Off**. All are kept on this computer.

The view draws the lights nearest to you and to what you look at first, a few of them with shadows, the others without, and none farther than 30 m (Medium) or 60 m (Realistic); its lower right corner says how many (*12 / 48 lights, 4 with shadows*). A light drawn without shadows lights only the room it stands in (the rooms placed in the model, see Rooms): it does not light the next room through the wall, nor the floor above. A lamp outside every room, or in a model without rooms, lights as far as it reaches.

With **Bounced light** on, the light that the floors, walls and ceilings throw back lights the room too: a ceiling above downlights is no longer dark, and the light fixtures themselves shine. Lapin measures it at a few points in each room near you (about one every 1.5 m), a few at a time, when the light or the model changes, never as you move, so the picture stays still. **From the lamps** adds only the lamps' bounced light, so a project without lamps looks as it always did; **From the sun, the sky and the lamps** also takes the daylight through the windows, so a room is lit by its windows and darker away from them, instead of as much as the sky outside. It needs rooms; a weak graphics chip gets fewer, coarser points. A [render](render.md) still traces every light exactly, each with its shadow, bouncing as often as it does.

![A living room at night: the ceiling lit by the light the floor throws back, the fixtures glowing](shots/live-light-night.webp)

![The same room with Glow and Bounced light off](shots/live-light-before.webp)

### Reflections

In the Medium and Realistic views a glossy floor, a polished worktop or a metal reflects the room it is in: its windows where the windows are, the furniture, the light patches of the sun, the lamps at night. What counts as glossy is a material whose **Roughness** is under 0.3, or whose **Metalness** is over 0.3 (Manage → **Materials** → 3D appearance); with a texture set the roughness multiplies the set's own map, so a lacquered oak floor is the oak set with a roughness of about 0.15. Glass keeps its own look. A project whose materials are all matt looks as it always did.

The reflection comes from the project's [rooms](rooms.md): each room that holds something glossy gets a *probe*, the room seen from 1.70 m over its floor, and a room longer than 12 m one every 8 m. Reflections are fitted to the room's box, so a window is reflected in the floor in front of it rather than somewhere in the sky, and they blend across a wall or a doorway into the next room's over about a metre. A glossy face outside every room (a terrace, a model without rooms) reflects a soft studio, as before. The probes are made from the model as it is, never saved: a few frames after you open the view, change the model, move the sun or switch a light, the reflections are drawn again, the nearest room first; until then the old ones stay.

![The living room with its oak floor matt](shots/reflections-before.webp)

![The same floor lacquered (roughness 0.15): it reflects the room, the sun patches shine](shots/reflections-after.webp)

![The same room at dusk under its lamps, its probe made again for the night](shots/reflections-dusk.webp)

Each probe is drawn with the view's own lights, sun and sky, and holds up to 10 rooms near you at a time (6 in Medium; fewer and smaller on a weak graphics chip). They are live approximations: a reflection is exact only on the room's walls, and a glossy face does not reflect the other glossy faces. A [render](render.md) traces every reflection exactly, mirrors and glass included.

## Modelling in 3D

The 3D view is a place to model in, not only to look: elements are moved and copied there as in a plan, snapped to the other elements' corners, edges and faces.

### Moving and copying in 3D

Select the elements, then **Move** (M) or **Copy** (CO) with the 3D view in front. Click the base point: a corner, an edge or a face of what you move. The cursor says what it snaps to: **Endpoint**, **Midpoint**, **On edge**, **On face**, or **On level** in empty space; what lies behind the face under the cursor is not taken. The lines of an imported DXF shown in 3D are snapped to as well, and so are the grid's axes and the tape measure's guide lines (**On guide**), with their crossings with each other and with the elements' edges (**Intersection**). Then click where it goes, for example the corner of a floor: the selection follows the cursor in 3D, up and down too, and is placed there. From the base point the red, green and blue axes are inferred when the cursor runs along one; → ← ↑ lock the red, green or blue axis (the same key lets go), and Shift holds the axis inferred. With an axis locked, a corner hovered is brought onto the axis, to line the move up with it without going there.

Type a value at any time, without clicking a box: a length goes along the way the cursor points (1200), and dx,dy or dx,dy,dz is the displacement itself (0,0,450 lifts by 450 mm). Enter applies it, Esc cancels. Copy goes on copying from the same base point until Enter or Esc. <kbd>Ctrl</kbd>, pressed and let go alone, switches a move to a copy and back, as in SketchUp. After a copy, type `*5` (or `5x`) and press Enter for five copies in all in a row at that spacing, or `/5` for five spread evenly up to the copy: one undo step.

What has a height of its own goes up or down with the move: a wall's, a column's or an object's base, a stair's base and top (its rise kept), a beam's top, a floor's top offset, a roof's wall plate; a Studio solid takes a move step. A door or a window slides along its wall.

What stands on its level (a wall, a stair, a column, a floor, a beam, a railing, a roof, furniture, a door or a window) keeps its level when the move snaps from one point to another: it goes there in plan only, so a stair moved by its top corner onto a floor's corner does not climb the few centimetres between the stair's structure and the floor's finish (a stair's top already lands flush with the finish of the level it climbs to). To move it up or down, follow or lock the blue axis (↑), or type dx,dy,dz; the chip says when the level is kept. With nothing selected, Move and Copy ask for the elements: click them in 3D, then press Enter.

A drag in 3D always orbits the view, even when the cursor is on an element. To move a selected element by dragging it, press on it and hold still for a moment (the cursor turns into a move cursor), then drag: it moves the same way, from the point you pressed, snapped, and is placed where you let go. **View → Drag to move in 3D** turns this off, so that a drag on the selection orbits the view even after the hold.

#### The gizmo

A gizmo stands on the selection in 3D, in the middle of what is selected. It is an addition: grips, Move and Rotate stay as they are. **Where it shows** is your choice, in **View → Gizmo** (the first entry, **Gizmo: next mode**, goes through them; also **Preferences → Mouse**), or with the **Gizmo** button beside **Display** on the 3D view's bar, which says the mode and goes to the next at each click:

- **In Studio** (the default): on the Studio tab, when every element selected is a Studio solid, and on a picked edge or corner.
- **Always**: on every selection in 3D.
- **Off**: never on a selection. **Move**, **Copy** and **Rotate** still show their own handles (below).

A gizmo shown before this choice existed and turned on stays **Always**; one that was off reads as **In Studio**. **Gizmo: next mode** (View → Gizmo) has no key by default: give it one in **Keyboard shortcuts**.

- The **red, green and blue arrows** move the selection along X, Y or Z; the **squares** between two arrows move it in their plane. A corner, a middle or a crossing of the model near the cursor gives the move its point, otherwise the grid's snap step rounds it.
- The **rings** turn it. The blue ring (about the upright) turns any element, as Rotate does; the red and green rings, and the **small white cubes** that scale it (along one axis, or every way with the cube between the red and green arrows), are there when every element selected is a Studio solid: each turn or scale becomes a step of the solid (**Rotate**, **Scale**), listed with its other steps and redone when its sketch changes. Hold <kbd>Shift</kbd> to keep a turn to 15° and a scale to tenths.
- **Drag an arrow** (or a square) to move along it, live, with the snaps; let go and it is done, one undo step, and **Adjust last operation** opens with the distance. **While you drag, type a value** (as in Blender): `500`, `-1.2`, `50cm`, `1.5 m` for an arrow, `a, b` for a square. It shows beside the gizmo and sets the exact distance along the arrow (a negative one goes the other way), whatever side the mouse is on. <kbd>Enter</kbd> makes the move, <kbd>Backspace</kbd> edits the value, <kbd>Esc</kbd> or a right click cancels and puts everything back. The box shows the unit the bare number means, the project's own (`mm`, `m`, `ft`), `°` for a ring and `×` for a scale, so `1.5` in a millimetre project reads `1.5 mm`; type your own unit after the number (`1.5m`, `150 cm`, `1500mm`, `2'6"`) and the shown one goes.
- **Click an arrow** without dragging and it becomes the **active axis**: it is drawn bright, its axis long and dashed through the pivot, the others dim, and it stays so. Now type a distance and <kbd>Enter</kbd> to move along it, or start **Move** (<kbd>M</kbd>, the ribbon's Move): Move begins already held on that axis, so the value you type goes along it. Click the same arrow again, or <kbd>Esc</kbd>, to let it go. A square works the same way with two values, `a, b`.
- For a ring or a scale cube, click it without dragging and type in the box that opens: degrees for a ring (`90` lays a Studio solid on its side), a factor or a percentage for a scale (`2`, `150%`). <kbd>Enter</kbd> applies it, <kbd>Esc</kbd> drops it.
- The arrows are easy to catch: a band about 18 pixels wide along each one and a round tip take the click, over the model; while the pointer is on the gizmo, nothing under it lights or gets picked.
- Hold <kbd>Ctrl</kbd> as you let go to leave the original where it was and make a copy (moves and turns about the upright).
- Drag the **white dot** in the middle to put the pivot on a point of the model (a corner to turn about, for example) without moving anything; a double click puts it back in the middle.
- **World**, **Local** and **Plane** under the gizmo turn it along the model's axes, along the first element's own run (a wall's line, an object's rotation), or onto the Studio work plane when one is active (Sketch on face, a reference plane).

Each drag is one undo step.

**Move, Copy and Rotate use it too.** Start **Move** (M), **Copy** (CO) or **Rotate** (RO) in the 3D view with something selected, and the gizmo stands on it with that command's handles only, whatever the mode: the arrows and squares for Move and Copy, the rings for Rotate (the red and green ones where the element can be turned that way, as above). The prompt says *Pick an arrow, a plane or a ring, or type X, Y or Z; or click a base point*.

- **Pick the direction:** click an arrow, a square or a ring; or press <kbd>X</kbd>, <kbd>Y</kbd> or <kbd>Z</kbd> to hold that axis (<kbd>Shift</kbd>+<kbd>X</kbd>, <kbd>Y</kbd>, <kbd>Z</kbd> holds the plane without that axis). The same key again holds the gizmo's **Local** axis, a third time lets go. The held direction is drawn long and bright through the pivot, the others dim.
- **Give the value:** move the mouse and the selection follows along the held direction, with the model's snaps, and a click does it; or type a distance (`a, b` in a plane, an angle for a ring) and press <kbd>Enter</kbd>. Hold <kbd>Ctrl</kbd> at the click to leave a copy. In **Copy**, `*5` or `/5` typed after a copy makes a row, as ever.
- The letters are the gizmo's only while the box and the command line are empty, so a word you type (such as the **C** of Move's Copy) or a coordinate keeps its letters.
- Clicking a point of the model instead is the command's base point, exactly as before. Plans, sections and sheets have no gizmo; their commands are unchanged.

Each one is a single undo step, and **Adjust last operation** (Shift+F9) opens with the same distance or angle.

![An arrow clicked: the active axis, a value typed beside the gizmo](shots/gizmo-3d-active-axis.webp)

![Move held on the red axis: the arrows only, the held axis drawn long](shots/gizmo-3d-move-held.webp)

![Rotate held on the upright ring](shots/gizmo-3d-rotate-held.webp)

![A stair moved in 3D by its top step's corner onto the floor's corner](shots/model-3d-move.webp)

### Placing elements in 3D

Every tool that takes points in a plan works in the 3D view too: walls, curtain walls, floors, roofs, ceilings, floor openings, rooms, columns, beams, footings, railings, skirtings, furniture, elevators, roads, plants and the rest. The points go on the active level: the cursor snaps to the model as a move does (a floor's corner, a beam's end, the middle of an edge, a DXF's lines) and the point is taken straight below it on the level, a dashed line showing where when it snaps above or below. The points and the outline they make are drawn on the level as you go: a wall's line, a floor's outline closing back to its first point, an arc through its third point. From the last point the red and green axes are inferred; → and ← lock them.

Type a value at any time: a length goes from the last point the way the cursor points (3000, or 3000<30 with an angle), a rectangle's width,height from its first corner. Enter applies it, closes a floor or ends a railing; Backspace takes the last point back; Esc drops the points, and again ends the tool. A drag still turns the view, so you can turn round the model between two clicks. The chip at the bottom says which level the points go on.

Doors and windows go where you click a wall's face in 3D, at the place along the wall you clicked.

![A wall started on the floor's corner in 3D, the green axis inferred from its start](shots/model-3d-wall.webp)

### Grips and components in 3D

A selected element's grips (a wall's ends, a floor's corners) are dragged in 3D as in a plan, and snap as Move does: a corner first, then a middle, then an edge within reach, then the red and green axes through the grip's start, then a face. The point is marked and named at the cursor and taken at the grip's own height. Type a length or an angle while dragging, as in a plan; Enter puts the grip there.

Some grips are in 3D only, each with a small double arrow showing the way it moves:

- a selected wall's **top** (in the middle of its top edge): drag it up or down. A wall whose top goes to a storey changes its **Top offset**; an unconnected wall changes its height.
- a selected wall's two **faces** (half way up each side): drag across the wall to move it sideways; the walls joined to it follow. On a curved wall, the face grip changes the radius and keeps the centre.
- a selected floor's **top**: drag it up or down to change its offset from the storey (its thickness comes from its type).
- a selected roof's **eave**: drag it up or down to change its wall plate over the storey's top.

These grips snap to the corners, middles and edges of other elements, and the face grips to their faces too, so a wall's top can be taken to another element's height, or its face lined up with another face. While dragging, type a distance and press <kbd>Enter</kbd>; letting go is one undo step. Shift-drag an outline's edge middle to offset the whole outline (see [Floors](floors-roofs.md)).

![A wall's top dragged in 3D, its face grips on either side](shots/grips-3d-wall.webp)

Drag a card from the **Library** or a tool from the ribbon onto the 3D view: its tool starts with that type. A tool placed by one click (a column, a pad footing, furniture, an elevator, a plant) is placed at once where you drop it, snapped to the model. Dropped, or clicked, on a floor of another storey, the element goes on that storey: a table set on the first floor's slab belongs to the first floor, whatever level is active.

## Rotating a plan

A plan can be turned so that a wall at an angle lies along the screen, as AutoCAD's **PLAN**, Revit's rotated crop and ArchiCAD's **Set Orientation** do. The plan's **Rotate view** button (the turning arrow in its bar) offers:

- **North up (not rotated)**: the plan as drawn, its X axis to the right.
- **Rotate view…**: the direction to show horizontal, in degrees from the X axis (30 turns a wall drawn at 30° level).
- **Rotate view to align with an edge**: click two points, a wall's two corners for example; their direction becomes horizontal, turning the plan by at most 90°.
- **Follow the UCS**: the plan's horizontal is the UCS's X axis, and follows it when the UCS changes (see [Snaps and helpers](drafting.md#snaps-and-helpers)).
- **True north up**, when the project is turned from true north. A plan's **north arrow** turns it too: see below.

On the command line, **PLAN** asks for **Current UCS** (Enter), **World** (north up again), **Angle**, **Edge** or **True north**. Each change is one undo step. A level's default plan becomes its plan view when it is turned, with what was drawn on it.

**By its north arrow.** Select a north arrow on a plan (**Annotate → North arrow**; a site plan has its own) and drag the grip at its tip to where north is to point on the screen: the line from the arrow says the angle the plan will be turned by, and letting go turns it. Near north up, or near the plan as it was drawn and its quarter turns, the drag stops there by itself; hold **Shift** for any angle. Double-click the arrow to go between true north up and the plan as drawn. Only the view turns, on screen and on its sheets: the model and its coordinates stay as they are, and the arrow always points to the project's true north.

**Saying where north is, and correcting it.** A project tied to the map (a georeferenced survey, a latitude and longitude) knows its true north, and an arrow placed on it points there by itself. So does one whose true north was set in **Manage → Location**. Where nobody has said it yet, the first arrow you place does: click where the arrow goes, then towards north. Everything else is in the arrow's right-click menu: **True north up** and **View as drawn** turn the plan; **Rotate view…** takes an angle; **Correct true north: show it with two clicks** takes the direction from the first click to the second as north, for example along a wall that runs from south to north or along the north arrow of a map laid under the plan; **Correct true north: type the angle…** takes its degrees, anticlockwise from the top of the drawing; **Arrow size…** its size on paper. What every element's menu has is under **More**. A correction is one undo step, turns every north arrow of the project, and plans shown north up stay north up. When true north comes from a survey or from the map, Lapin asks before changing it, because every map coordinate turns with it.

![Rotate view in the plan's bar](shots/plan-orientation-menu.webp)

The orientation belongs to the view: it is kept with the project and the view's sheets, its PDF and its DXF (in the plan's own coordinates) print it as the screen shows it. The DXF from the base point or in map coordinates stays in those systems. Everything else keeps working turned: pan and zoom, grips, snaps, the selection window and crossing, temporary dimensions, the key plan (which shows the turned screen on a north-up map) and the north arrow. Ortho, polar tracking and the grid follow the screen's axes, or the UCS's when one is set; typed coordinates stay in the UCS. Texts, tags, dimensions and room names turn with the plan and stay readable: a text that would read upside down is turned over where it stands, as drafting has it (upright within ±90°). Hatches turn as the drawing draws them.

**Adjust annotations**, near the end of the Rotate view menu, keeps a turned plan's ordinary labels level on the screen: texts written at 0°, tags that neither follow their element nor have a turn of their own, room stamps (a stamp drawn by your own symbol too) and area tags. It works on the labels already there and on new ones, follows the plan when you turn it again, and is one undo step; turn it off to have them turn with the plan again. Dimensions, a text or tag you turned on purpose, a tag aligned to its element, section and elevation markers and the north arrow keep their place in the drawing. Nothing in the model moves: the sheet, the PDF and the DXF in the plan's coordinates print the labels level, the DXF from the base point or in map coordinates stays exactly as it was. It is offered on a saved plan view: turn the plan first (a level's default plan becomes its plan view when it is turned).

**Move overlapping labels apart**, below it and on with it, keeps the levelled labels from lying over each other: a label that comes to overlap another is nudged clear of it, by the smallest step that frees it (at most about one and a half times its height), and stays where it is when no free spot lies that near. Only labels nobody placed by hand move: a text or tag you dragged, and a room stamp or area tag you moved, stays exactly where you put it, and the others keep clear of it. Which label gives way is always the same (the first by its id stays), so the drawing does not change from one opening to the next. The nudge is worked out when the drawing is made, never written into the model, so the screen, the sheet, the PDF and the DXF in the plan's coordinates show the same; switch it off in the same menu to see every label at its own point again. A text or tag you placed by hand and want back among the others: select it (or several) and choose **Let it move with the others** in the right-click menu, or the button beside **Placed by hand** under its **Position** in the properties. Its point stays where it is, and a levelled plan nudges it clear of overlapping labels again as any label; one step to undo.

![A house at 30° turned so its front wall lies along the screen](shots/plan-orientation.webp)

![The same plan with Adjust annotations: its room names level on the screen](shots/plan-orientation-level.webp)

![A note written over the living room's name, nudged clear of it by Move overlapping labels apart](shots/plan-orientation-nudge.webp)

![A note moved by hand selected: Placed by hand under its Position in Properties, with Let it move with the others](shots/label-placed-by-hand.webp)

![The same plan on its sheet, printed as it shows](shots/plan-orientation-sheet.webp)

Only plans turn (floor, ceiling, foundation, site and location plans); a section or an elevation looks where its line or side says. A view boundary stays square to the plan's axes: on a sheet, a plan turned by other than a quarter turn shows the box round it, and the boundary is cropped in the view.

## Crop region

A plan, a section, an elevation or a reference plane can be cut to a rectangle, as Revit's **Crop view** does. In the view's **View settings** (in its properties, or **View → View settings**):

- **Crop view** turns the crop on or off. Turned on the first time, the region is drawn round what the view shows, with half a metre to spare. Only what lies inside it is drawn, the walls' and floors' lines and hatches cut at its edge; turned off, the view draws everything again and keeps the region for next time.
- **Crop region visible** draws the region's frame, on the screen and on sheets. Click the frame to select the view: its corners and edges have grips to drag, and its middle moves it whole. Hidden, the frame is not drawn or printed, and the view stays cropped.
- **Crop region** shows its corners (left, bottom, right, top) to type exactly, and its size.
- **Annotation crop** adds a second rectangle round the region, wider by the **Annotation offsets** (millimetres on paper: left, bottom, right, top; 10 mm each by default). An annotation (a dimension, a tag, a text, a symbol) wholly outside it is not drawn; one across its edge is cut there. Without it, annotations are drawn wherever they are. A room's name and area go with its room: when the room is partly inside the region and its usual point is not, they stand in the part inside; a room wholly outside the region shows neither.

Each change is one undo step. A level's default plan becomes its plan view when it is cropped, with what was drawn on it. The engine cuts the drawing, so the view's sheets, its PDF and its DXF print what the screen shows; on a sheet, the viewport is the crop region (the annotation crop when it is on), with no margin. A turned plan's region stays square to the screen. A cropped plan opens framed on its region, and **Fit** (ZE) frames the region too. The 3D view keeps its section box instead.

![A plan cropped to the west wing, its frame shown; the dimension outside the annotation crop is left out](shots/view-crop.webp)

![Crop view in View settings](shots/view-crop-settings.webp)

## View range

A plan's **View range** (the layers button in the plan's bar, **View → View range**, or **View settings → View range…**) sets what the plan draws: the **Cut plane**, above the level; above it, up to **Top**, what is overhead is drawn dashed; from the cut down to **Bottom**, what is seen; below Bottom, down to the **View depth**, faint (beyond). Each of Top, Bottom and View depth is a level and an offset above it. The level is **this level**, **the level above**, **the level below** or **unlimited** (the first choices, and the default: Top on the level above, Bottom and View depth on this level), or any storey of the project, listed under **Storeys** with its elevation, the highest first, so a tall building's plan can reach up to its roof or down to its basement whatever lies between. The **At** column shows where each edge lands. A range out of order (Top under the cut, say) is drawn as set and said under the table. If the storey an edge is set on is deleted, the plan does not break: Top falls back to the level above and Bottom and View depth to this level, each with its offset, and the dialog says so; undoing the deletion brings the storey back and the range reaches it again. Each change is one undo step; **Back to the default** puts the default range back.

![The View range dialog, Top set on the roof terrace from the list of storeys](shots/view-range-storeys.webp)

![The roof terrace deleted: the dialog says Top falls back to the level above](shots/view-range-storey-deleted.webp)

## Plan regions

A mezzanine 1.5 m up, a split level, a part of the storey sunk into a sloping site: one cut height does not fit the whole plan. A **plan region** is a part of a plan drawn with a view range of its own, as Revit's Plan Region, on floor plans and reflected ceiling plans.

- **Draw one.** **View → Plan region** (or type **PR**), then draw its outline as the bar says: a **Polygon** (its corners, its edges arcs with Space), a **Rectangle**, a **Rotated rectangle** or a **Circle**; or take one with a click: **Inside walls**, **From drawn shape**, **From room**.
- **From a drafted shape.** **Plan region from shape** (in the same button's list): click inside a closed polyline, rectangle or circle drafted on the plan; the region takes its outline, its arcs kept. Tick **Remove the shape** in the bar to delete the shape in the same step.
- **From a room.** **Plan region from room**: click inside a room. By default the region reaches **to the walls' outer faces**, so the walls round the room are drawn at the region's height too; the bar offers **to the walls' centres** and **the room's inside**. For several rooms, **Shift-click** each of them (the bar counts them, a cross marks each, **Clear** starts again), then click the last one without Shift: one region round all of them, in one step.
- **Its range.** Select the region (click its dashed outline): in its properties set its **Cut height** and its **Top**, **Bottom** and **View depth**, each on this level, the level above or below, unlimited, or any storey of the project (listed under **Storeys**), with an offset, as in the plan's View range (a storey deleted later falls back, and the region says so); what is wrong with them (Top under the cut, say) is shown under them. A new region starts with the plan's range and the cut height you give it. These are the first rows of its properties, on the **Model (3D)** tab Properties opens with; a region belongs to its plan, so it has no list moving it to another plan.
- **Another floor in a region.** A region's range may reach down: give it a **Cut height** under zero (−1.8 m on a plan whose floor is 3 m over the one below cuts 1.2 m over that floor) and its **Bottom** and **View depth** on the **level below**, and inside its outline the plan shows the floor below, seen from above, as a split level or a double-height space is drawn; outside it the plan shows its own floor.
- **Another storey in a region.** Or pick it: **Shows level** in the region's properties draws another storey inside its outline (the floor below, or the floor above: a mezzanine's own level, an upper storey's overhang), cut at that storey's own plan cut, as its floor plan cuts it (change the cut there; the region reads it every time). Inside the outline the plan's own floor gives way to it. **Graphics** says how it looks: **halftone** (the default) greys it, as a storey shown under the plan; **its own plan's** draws it as that storey's floor plan does, with its visibility, graphics and style. **View style** draws the region in another view style (a view template), whichever storey it shows. Sheets, the PDF and DXF print it as the screen shows it. **Shows level** back to **this plan's level** gives the region its own range again.
- **Its outline.** Drag its corners and edges' middles, or its middle to move it; a curved edge bends. Regions of one plan may touch but never overlap: Lapin refuses one drawn or moved over another (two levels of detail in one spot are a callout's job).

The plan is drawn as before with the regions cut out of it, and each region drawn by its own range inside its outline, as one drawing: a wall across the outline is cut on each side by that side's range, and the outline itself draws no line on the model. What lies under the model comes from each side's own range too: the floors' surface hatches, the sun's shadows and the masks under furniture inside a region are the region's, outside it the plan's. The outline is dashed on the screen and not printed; tick **Print plan regions** in the plan's View settings to print it on its sheets, PDF and DXF, or tick it for a whole view style in **Manage → View styles** (its plans print theirs, as a view template; a plan's own tick wins, its reset arrow goes back to the style's). Visibility / Graphics hides the outlines with **Plan regions**. Each region, and each change to it, is one undo step; delete one as anything else. A site plan has no range, so no regions.

![A plan with a mezzanine drawn by its own plan region, cut at 2 m](shots/plan-region.webp)

![A plan region showing the storey above in halftone inside its outline](shots/plan-region-storey.webp)

**Annotating and editing through a region.** Annotations are never cut by a region: they read the drawing the plan shows, regions and all. A dimension placed on a wall the region cuts holds on that wall's faces and follows it when it moves; a tag points at what the region draws of its element (a window of the storey below seen through a region reaching down, say); a spot level or a slope tag inside a region reads what the region sees at its cut, and a stair inside one is broken at the region's cut. What a region shows is picked, snapped to and edited as anything else in the plan; what it does not show is not. Sheets, the PDF and DXF print the plan as it shows. **Duplicate with detailing** (the project browser's menu on a view) copies a plan's regions with its annotations; a plain duplicate starts without them.

![Two rooms taken by Shift-click into one plan region, a dimension on the mezzanine wall the region cuts](shots/plan-region-rooms.webp)

**Tools kept to a region.** Rooms, room dimensions, exterior dimensions and Tag by category can work inside one region only, on what that region draws: its own cut, or the other storey it shows. Select the region: under **Inside the region** in its properties, **Rooms** places a room in every space the walls close inside the outline that has none yet, **Room dimensions** dimensions the rooms inside it, **Exterior dimensions** dimensions the facades the region draws, cut where they leave the outline, and **Tag by category…** opens the dialog for that region. The same choice is in the tools themselves: **Architecture → Room** shows **Within region** in its bar on a plan with regions (the selected region first), and its **Fill the region** button does what **Rooms** does; **Annotate → Room dimensions** and **Exterior dimensions** keep to a plan region when one is selected; **Tag by category…** has its own **Within region** list. A room clicked in a region that shows another storey goes on that storey; in a region cut at a height of its own over a mezzanine, the room is found among the walls the region cuts there, so the mezzanine has its room over the one below. A room that would reach past the outline is refused, not cut: close it inside the region, or draw it. Everything these tools make is an ordinary annotation of the plan, and each run is one undo step. Scripts and the MCP bridge give the same `region` (the region's id) to `architecture.addRoom`, `architecture.addRooms`, `drafting.dimensionRooms`, `drafting.exteriorDimensions` and `view.tagByCategory`.

![Rooms and their dimensions made inside a plan region only, the rest of the plan left as it was](shots/plan-region-tools.webp)

## Inset views

A detail often needs another view beside it at its own scale: a wall's section next to the plan, a node at 1:5 in a section at 1:50, a stair's plan in its section. **View → Inset view** (or type **IV**) draws any other view inside the one you are in, live: click where it goes, then choose the view in the list (every plan, section, elevation and reference plane's view, and each level's own plan). It is drawn there round your click, at the shown view's own scale, so it is the size it has on its own sheet, in a thin frame with its name and scale under it.

- **It follows the model.** The inset is the other view drawn as it is now: change a wall and both views change. An inset does not show the insets of the view it shows.
- **Draw over it, and it goes on that view.** A dimension, a text, a line, a rectangle or a bar drawn over an inset is put on the view the inset shows, in its own coordinates, so it fits what is drawn there and shows on that view too. In a plan, the annotation tools (Draft, Annotate, Simple rebar) do this; the model's tools (walls, floors) stay on the plan.
- **Edit through it.** What is drafted on the shown view is selected through the inset; its grips are where the inset shows them, and dragging one, or the shape itself, changes it on its own view, at its own size.
- **Move it** by its grip (its point), or with Move.
- **Its properties** (select its frame): **View shown** changes the view; **Scale 1:** gives it a scale of its own (empty: the shown view's); **Framed** draws or hides its frame and title; **Pen weight**, **Line colour** and **Line type** draw its frame as you choose (any of the project's line types, a dash-dot one too; **default** is the project's, see below); **Crop** cuts it to a part of the shown view: drag the crop's corners in the view. The shown view's own crop region is kept too.

Each change is one undo step. The engine draws the inset with the view, so sheets, PDF and DXF print it as the screen shows it, its lines cut to its crop, and what the shown view keeps for the screen (its reference planes) is left out on paper. Visibility / Graphics shows or hides insets with the callouts.

![A plan with its wall's section inset at 1:20, cropped, a dimension drawn over it](shots/inset-view.webp)

## Detail callouts

<!-- video detail-callouts -->

A foundation, an eave, a window's head: some parts need drawing again larger, with all their dimensions and notes. **View → Detail callout** (or type **DC**) calls out an area of a plan, a section or an elevation, as Revit's and ArchiCAD's callouts do: draw a rectangle round it (two opposite corners). The tool's bar draws a **Circle** (its centre, then a point on it) or a **Polygon** (its corners, then Enter) instead.

Lapin makes a **detail view** of it: a view of the same kind, with the settings of the view it was called from, cropped to the area, at a larger scale (1:20, or the project's next standard scale under the view's; choose another in the bar) and at the finest level of development. It is listed in the project browser under **Details**, named Detail 1, Detail 2 and so on (rename it as any view).

- **It is a real view.** Dimensions, texts, tags, drafted lines and hatches drawn in it stay in it, and its Visibility / Graphics is its own. Its model stays live: change a wall and the detail shows it. When the view it was called from changes its cut, its range or its line (a section moved), the detail follows; its scale, crop and graphics stay its own.
- **The callout mark.** The view you drew in shows the boundary, a leader and a head with the detail's number and its sheet: "3 / A-501" once the detail is placed on a sheet, "–" before. It changes by itself when the detail is placed, moved to another sheet or renumbered. Choose your own head in its **Marker symbol** (the Callout head slot, also for the whole project in Drafting standards); Lapin's Callout bubble writes the number over the sheet.
- **Open the detail.** Double-click the callout, or select it and right-click → **Open view**, or **Open view** in its properties.
- **Reshape it.** Select the callout: drag its corners, edges or middle (a circle's centre and radius, a polygon's corners) and the detail is cropped again; drag its head to move it off the boundary. Changing the detail's own crop in its View settings moves a rectangle callout with it.
- **Refer to a view that is there.** Choose a view in the bar's **Refer to** list (a drafting view, another detail) before drawing, or in the callout's properties: the callout points at it and makes no view, as Revit's reference callouts. The head writes that view's number and sheet.
- **Delete it.** Deleting a callout asks whether its detail view goes too, or stays. Deleting the detail view from the project browser takes its callouts with it.
- **Its boundary's line.** In the callout's properties, **Pen weight**, **Line colour** and **Line type** draw its boundary as you choose: a 0.5 pen, red, dash-dot, or one of the project's own line types (Drafting standards → Line types). **default** takes the project's.

The project's own default for both is in **Manage → Drafting standards → Project**: **Detail callout boundary** and **Inset view frame**, each its pen weight, colour and line type. A field left empty there is Lapin's own: a callout's boundary 0.35 black (grey and dashed while it refers to no view), an inset's frame 0.18 grey. A callout's or an inset's own choice goes before the project's; the head, its leader and the inset's title keep their colour. A standards file (.lapinstandards) carries the defaults, brought in with the project's options.

Each change is one undo step: drawing a callout makes it and its detail view in one. The engine draws the mark with the view, so sheets, PDF and DXF print it as the screen shows it; Visibility / Graphics shows or hides it with the **Callouts**. A circle or a polygon crops the detail to the rectangle round it.

![A plan with a detail callout on a wall's corner, and the detail at 1:20 beside it](shots/callout.webp)

## Drafting views

Some drawings belong to no level: a typical wall section, a stair's nosing, a parapet's flashing, a standard note. A **drafting view** is a drawing space of its own for them, apart from every level and from the model, as Revit's drafting views: what you draw in it is all it shows. Make one with **+** beside **Drafting views** in the project browser (under each set), or **View → Drafting view**: it is named *Drafting view 1*, *Drafting view 2*… (rename it as any view, F2 or right-click → **Rename**), drawn at 1:20 until you choose another scale, and opens at once.

- **Draw in it.** Every Draft and Annotate tool works there as in a plan: lines, polylines, arcs, hatches and fills, texts, dimensions, symbols and tables. **File → Import** brings a DXF, a PDF or a picture into it, to trace over or to keep as it is.
- **Its scale.** The scale picker at the top of the view sets it, as for any view; texts, dimensions and line types follow it, and so does the sheet it is on.
- **On a sheet.** Drag it from the project browser onto a sheet, or right-click it → **Place on sheet…**: it takes a viewport, a title and a number like any view (see [Sheets](sheets.md)). The engine draws it, so the sheet, its PDF and its DXF print it as the view shows it.
- **Point a callout at it.** A detail callout's **Refer to** list offers the drafting views: the callout's head then writes the drafting view's number and sheet (see [Detail callouts](#detail-callouts)).
- **Copy or delete it.** Right-click → **Duplicate with detailing** (the project browser's menu on a view) copies it with everything drawn in it; **Duplicate the view (its settings)** makes an empty one with its settings. Deleting it takes what was drawn in it along, in one undo step; a drafting view on a sheet is taken off the sheet first, as any view.

Making one is one undo step. Drafting views are kept apart from **References** (drawings shown under or over plans): those stay in their own group of the project browser.

## What a view shows

The **View** tab sets what the view in front shows and how it looks.

**Grid** (<kbd>F7</kbd>) hides or shows the plan's background grid, and **THIN** in the command line's bar (<kbd>TL</kbd>, *Thin lines*) draws every line one pixel thick, to read a dense drawing. Both are for the screen only: sheets (on screen and printed), PDF and DXF keep their pens, and snapping to the grid stays. The 3D view's ground grid follows the same switch.

![The View tab](shots/ribbon-view.webp)

- **View settings.** The view's discipline and style, its range (the cut height and depth), and its graphics.
  A tall element that rises through the plan's cut from another storey (a column from the ground floor up to the roof, a wall two storeys high, a foundation wall rising past the ground floor's cut, a sloped beam or a frame's member, a wall of the storey above set down below its level) is cut by the plan as one of its own storey is, whatever storey it belongs to: no need to split it at each level. It is drawn once, in the plan's own pens, even when the view also lists its storey halftone; sheets and the PDF print it the same. What of the other storeys stays under or over the cut shows only when the view lists their storey.
- **View styles.** (Each also sets the minimum hatch spacing, the small-scale cut and the material graphics set: see [Material graphics](material-graphics.md).) Architectural, Structural (the cores only), MEP or your own. Each style chooses the layers drawn (its partial structure display, for plans, sections and 3D views apart) and how materials join.
- **IFC 2D symbols.** Elements imported or linked from an IFC file that bring their own plan drawing (a footprint, a door's swing, a fixture's symbol, with the file's colours, fills and texts) draw it in plans instead of their cut. Untick it in View settings (or in a view style) to draw their 3D cut instead.
- **Visibility** (<kbd>VV</kbd>) and **Graphics** (<kbd>VG</kbd>). They show or hide categories and set their pens, line types and fills; a category's subcategories and the filters also set cut hatch and fill ([Material graphics](material-graphics.md)).
- **Split** and **Window.** They show two views side by side, or open a view in a separate window.
- **Display quality.** How the 3D view renders (**Drawing**, **Medium**, **Realistic** or **Diagram**, kept on this computer: see *Realistic, with the sun*), and its resolution and effects while moving, all kept on this computer. **Display precision** (a button in it, and in Project settings → **Project**) is how the 3D view draws parts of many triangles (an imported plant, furniture, pipes) when they are far away. **Balanced** draws a far part coarser only where the difference is under a pixel. **Fast** lets it stray up to 3 pixels, for large models and slower computers. **Precise** draws every part as it is. The precision belongs to the project. The model, its drawings, exports and quantities are never coarsened: a curve is made of straight pieces that stray at most a millimetre from it.
- **Sun and shadows.** The 3D view’s sun on a day at an hour, lighting it with its shadows, saved with the view (see *Realistic, with the sun*).

![Display quality](shots/display-quality.webp)

### Partial structure display

Each view says which layers of walls, floors and roofs it draws, as ArchiCAD's partial structure display does. **Partial structure display** offers four presets:

- **Entire model**: every layer, as built;
- **Without finishes**: the finish layers left out (plasters, renders, floor finishes and screeds whose **Category** is **Finish**), and with them the finishes laid as elements of their own: a room's floor, wall and ceiling finishes, skirtings, a covering that is a flooring, a cladding or a ceiling, and a linked element made all of a finish material; the insulation, the membranes and the structure are drawn;
- **Core only**: the cores alone, between their boundaries; the insulation goes too, and so does an element made all of insulation or of a membrane;
- **Core of load-bearing elements only**: the cores of the load-bearing elements alone. An element that bears no load (a partition, a covering, a room's finishes) is not drawn at all, and the doors, windows and openings of a wall left out go with it. A wall bears load unless **LoadBearing** is unticked in its properties (Pset_WallCommon), on it or on its type, or its IFC type is a partition (PARTITIONING): so a wall that says nothing is drawn, and the preset is of use before every wall is marked. Untick **LoadBearing** on your partition types. Columns, beams, footings, floors and roofs bear load unless they say they do not. The structural analysis keeps its own rule: there a wall that says nothing bears load only when it is of masonry or concrete with a core of 10 cm or more, and the others are partitions whose weight goes onto the floors (see [Structural analysis](analysis.md)).

A finish is a layer whose own **Category** in its type is **Finish**, else whose material's category is (**Manage → Materials**). In a new project, plans are drawn without finishes, and sections, elevations and 3D views show the entire model, the classic set for architectural sheets: the plasters left out of plans while the thermal insulation shows, sections and details with everything. A project made before draws as it did.

**Manage → View styles** sets it for each style apart: **Structure in plans**, **Structure in sections** (sections and elevations) and **Structure in 3D** (3D views and the rest), so every view of the style follows. A view sets its own in **View settings**, and the button beside it takes the style's again. It is also at the top of a plan, a section or an elevation, beside the scale: pick another preset there, in one step to undo. On a sheet, pick a placed drawing and its preset shows there too, so each drawing on a sheet says its own. A level's plan with no view of its own becomes the level's plan view with it.

A plan applies it to what its cut plane cuts: a floor seen under the cut shows as it is, with its finish on top, and so do a room's floor finish and its skirtings, while the rooms' wall finishes the plane cuts are left out. Sheets, PDF, DXF and the snaps follow what is drawn: a plan without the wall finishes snaps to the cores' faces. The model is unchanged: quantities and IFC keep every layer and every finish. A project made before draws its rooms' finishes and skirtings as it did: tick **Finish elements** in **Manage → View styles** to leave them out with the finish layers, as a new project does.

![Manage → View styles: the partial structure display of plans, sections and 3D views](shots/view-styles-structure.webp)

![The partial structure display at the top of a plan, beside the scale](shots/structure-picker.webp)

![A plan with the core only: the walls are their brick](shots/structure-plan-core.webp)

![A section with the entire model: the walls' plaster and the floor's finish and screed](shots/finishes-section.webp)

**By element kind.** Under the preset, **View settings** of a plan, a section or an elevation has **Wall finishes** and **Floor finishes**, and **Manage → View styles** has **Wall finishes in plans**, **Floor finishes in plans**, **Wall finishes in sections** and **Floor finishes in sections**: unticked, the view also leaves out the walls' or the floors' finish layers (and the rooms' wall or floor finishes) whatever its preset. All are ticked by default. Polish drawings, for example, are printed with plans without any finishes and sections with the floors' finishes but not the walls': plans **Without finishes**, sections **Entire model** with **Wall finishes in sections** unticked.

### Visibility / Graphics

**Visibility** (<kbd>VV</kbd>) or **Graphics** (<kbd>VG</kbd>) opens the view in front's Visibility / Graphics, for a plan, a section, an elevation or a 3D view. What it hides is hidden on the view's sheets, in its PDF and DXF, and in a 3D export too.

- **Model categories.** Each category is shown or hidden, with its line colour, line weight, fill and cut hatch. The arrow beside a category opens its subcategories: a wall's, a floor's or a roof's **Core**, **Finishes**, **Insulation**, **Membranes** and **Other layers** (by each layer's material and its category in Manage → Materials), a roof's **Roof framing** (rafters, purlins, trusses, plates) and **Roof covering** (the covering and the deck), a door's or a window's **Reveals**. Untick **Finishes** under **Walls** and the plaster goes, the brick stays. Untick **Roof covering** in a plan looking down on a roof and its framing is drawn: a roof framing plan, the roof kept whole. A reflected ceiling plan draws a roof over it as seen from below, its framing and the underside of its deck. Rebar, room finishes (Coverings), formwork, scaffolds, MEP, steel connections, elevators and sunshades are categories of their own.
- **Layer lines.** The lines drawn between the layers of a cut element (a wall's plaster and brick, a floor's screed and slab) have their own **pen** (from the pen table), **line type** and **colour**, in the **Layer lines** column of a category; the contour keeps the cut lines. Left empty they draw as before: thinner than the contour, or as the category's cut lines when those are set (× sets them back). For the whole project, **Manage → Object styles** has a **Layer lines** column beside **Cut** and **Projection**; a view's setting wins over it. A material's own lines (**Manage → Materials → 2D graphics**) and a wall type's layer's **Pens by scale** ([Wall types](walls.md#wall-types)) win over both, at the view's scale.
- **Overhead lines, and all categories at once.** What lies above a plan's cut (a beam, the flight of a stair over the cut, a slab's edge over a void) draws in the **Overhead** lines: dashed and grey by default. Their pen, colour and line type are set per category in **Manage → Object styles**, and its first row, **All categories**, sets them for every category whose own row leaves them empty. Where overhead structures are drawn dash-dot (as in Finland), choose **dashdot** in the **Overhead** column of **All categories**: stairs, beams, slabs and everything else above the cut follow, on screen, on sheets, in the PDF and DXF. A category's own row and a view's Visibility / Graphics still win over it.
- **Annotation categories.** Dimensions, texts, tags, room tags, grids, levels, section and elevation marks, callouts, reference planes, view boundaries and legends, each shown or hidden in this view, and **North arrows and scale bars**. **Supports (analysis)** hides the structural analysis' support symbols in this view (the placed supports and those it finds under the foundations, such as a pad's "PF 180×180" with its ground hatch), even while the Support tool or the results would show them; the Support tool's snap markers stay, so you can still place a support there. These symbols are drawn on the screen only: sheets and the PDF never carry them. **Only this view's own annotations** leaves out what comes from elsewhere (the grids, the levels' marks, the rooms' stamps, other views' section, elevation and callout marks) and keeps the view's own texts, dimensions, tags, symbols, north arrow and scale bar. A room's stamp and a section's mark are drawn by the room and the section, not by the view, so they go too: a plan with nothing drawn on it shows no annotation at all. To hide one annotation alone, select it and choose **Hide in view**.
- **Sort A–Z.** The box at the end of the tabs lists the model and annotation categories in alphabetical order, in the interface's language; a category's subcategories stay under it. Off, they are in Lapin's own order. Lapin remembers the choice.
- **Imported categories.** Each DXF imported into the view, by its file: shown, halftone, and its layers one by one (the arrow beside it). A PDF or an image traced over the view is shown or hidden here too.
- **Filters.** Rule-based, as in Revit: **New filter**, then its rules, in the editor Quick select uses (see [Quick select](interface.md#quick-select)): an element's IFC class, category, type, name, material, storey, group, linked file, phase created or demolished, predefined type, a parameter as text, such as *Fire rating* or *Pset_WallCommon.IsExternal*, or any field of the project; is, contains, starts with, is greater than, is between, is one of, has a value…; all of them or any. The view uses the filters in its list, in order; the first that takes an element decides whether it is shown. **Manage → View filters** opens this tab.
- **Links.** Every linked file, with **Shown** and **Halftone** for this view alone. **Display** is **By host view** (the link takes this view's categories) or **Custom**: then **Categories…** gives the link its own categories, subcategories and IFC classes in this view. An architect's plan hides the structural link's rebar; an engineer's hides the architectural link's finishes.
- **IFC classes.** The classes of the project's own elements, shown or hidden.
- **Graphic overrides.** A category also takes a **Pattern** for its cut and projection lines, **Halftone** and a **Transparency** (in 3D, 0 opaque to 95); an annotation category a **Colour** and **Halftone**; a filter a **Colour**, a **Pattern**, **Halftone** and a **Transparency** for what it takes, the first filter in the list giving each. **Detail level** is the next item.
- **Level of development.** A way of viewing, never taken from the scale: a view draws at the level its style gives it (Manage → View styles: 350, a structural style 400) or at its own (View → View settings, or the head of Visibility / Graphics, a 3D view's too). **LOD 100** (massing) draws walls, floors and roofs as one outline hatched as their core, steel members as a single line on their axis, and a door or a window as its opening and its swing; **LOD 200** (layers) adds the layers, and the frames and sashes of doors and windows simplified (no glazing bars, no hardware); **LOD 300** (details) their full profiles and their details (reveals, sills, surrounds, thresholds, window boards, hardware, shutters, grilles) and the openings' linings; **LOD 350** (connections) the steel connections' plates, bolts and anchors; **LOD 400** (fabrication) a linked structural model's reinforcing bars and the real section of steel members: root fillets, toe radii, sloping flanges. A project made before keeps how its views drew: each view gets the level its scale gave it then (1:50 LOD 400, 1:100 LOD 200, 1:200 LOD 100), a 3D view LOD 400. A linked or imported IFC's walls and floors split by the layer sets their file gives them, so their **Finishes**, **Insulation** and **Core** hide as a native wall's and the Structural style's cores-only drawing reaches them; a wall's plaster brought as a part of its own, or a covering of one finish, goes with **Finishes**. Every 3D view leaves **Rebar** out until it is shown.

The settings belong to the view, or to a named set that several views share (**Save as a set…**). A view style can name a set (Manage → View styles): a view with no settings of its own takes its style's set, as Revit's view templates do; **Make them this view's own** starts its own from it. Give a view another style and it takes the new style's set, even if it had taken a set itself; only graphics really changed in the view stay its own. **Reset to style** (shown when the style names a set and the view does not follow it) drops the view's own settings and set, and the view follows its style's set again.

While a view follows a set that other views use too, a notice at the top of the dialog says so, with the number of views that use it: unticking a category or changing a row there changes the set in every one of them. **Make them this view's own** keeps the change to this view; **Keep editing the shared set** closes the notice and leaves a slim reminder.

![Visibility / Graphics: a set shared by two views](shots/vg-shared-set.webp)

![Visibility / Graphics: a wall's finishes off](shots/vg-categories.webp)

![A linked structure displayed custom in one view](shots/vg-links.webp)

![A filter hiding what its rules take](shots/vg-filters.webp)

![Annotation categories](shots/vg-annotations.webp)

![A DXF import by its layers](shots/vg-imports.webp)

![A filter's colour and pattern in the plan](shots/vg-overrides.webp)

![The plan with its filter](shots/vg-plan.webp)

![A plan at its style's LOD 350: the walls' layers and the window's details](shots/detail-fine.webp)

![The same plan at LOD 100: one outline hatched as the core](shots/detail-coarse.webp)

### Graphics in this view

**Graphics in this view…** sets how one element draws in one view, as Revit's *Override Graphics in View → By Element*. Select one or more elements (a strip foundation, a column, a wall, a floor, any element) and right-click in a plan, a section or an elevation, then **Graphics in this view…**; or, in **Properties**, open the group **Graphics in view** and press **Graphics in this view…**. That group also says whether the element has graphics of its own in the view in front, and its reset button takes them away.

![The Graphics in view group in Properties](shots/element-graphics-properties.webp)

The dialog sets, for the selected elements in the view in front:

- **Cut** (plans, sections): the **pattern** (as the material, none, or a pattern), its **scale** (1 is the pattern's own size), its **angle** and the **fill** (as the material, none, or a colour).
- **Seen faces** (elevations): the same four, for the faces an elevation sees. Set the pattern to **none** and a hatched elevation is drawn plain.
- **Hatch**: the hatch's **colour** and **halftone**.
- **Cut lines** and **Projection lines**: **colour**, **weight** in mm and **line type**.
- **Halftone**: the whole element drawn grey.
- **Apply to**: **this view**, or **every plan, section and elevation**.

![The Graphics in this view dialog: the wall's cut unhatched and filled black](shots/element-graphics-dialog.webp)

**Apply** is one undo step. **Reset** takes the selected elements back to their material's graphics and the view's.

This is the strongest level: it wins over the material's graphics (Manage → Materials → 2D graphics, see [Material graphics](material-graphics.md)) and over the view's Visibility / Graphics, its categories, subcategories and filters. It stays with the view, not with a graphics set or a view style. Drawings, sheets, PDF and DXF print what it sets.

**Copies keep it.** A copied element takes its original's graphics in every view that has them, the 3D's too: Copy (and its repeat, `*5`), Array, Copy to storeys, Offset, a door or window copied along its wall or with its wall, a group or a component copied. It is part of the copy's one undo step. **Match properties** (<kbd>MA</kbd>) carries them as well, under **Graphics in views**.

![A plan with one wall's cut unhatched and filled black](shots/element-graphics-plan.webp)

### Point clouds in views

A linked point cloud (*Import and export*, Point clouds) shows in every view. A **plan** draws the slice its cut takes, 10 cm round the cut plane, as dots under the walls; a **section** the slice just behind its plane; an **elevation** every point it faces, the nearest in front. The dots are the scan's own colours, darkened to read on paper, and they print on sheets and in the PDF as the screen shows them. Their points are snaps: draw walls over a scan's slice and they land on its faces. In the **3D view** the placing tools and Move snap to the cloud's points as they do to corners. A new plan opens framed on the model, or on the cloud's slice when it has nothing else; only the part of the slice on the screen is drawn, so a scan of a whole district stays quick zoomed in on one building.

**Visibility / Graphics** (<kbd>VV</kbd>) has a **Point clouds** tab: per cloud, for this view alone, **Shown**, **Halftone**, its **Colours** (as its link, RGB, intensity, elevation or classification), the **Slice** a plan or a section draws (cm, up to 100 m: an airborne scan's facades need a thick slice), and **Classes…**: the ASPRS classes its points have (ground, vegetation, building, noise…), each shown or hidden. A 3D view's tab rules what the 3D draws. **Export 3D…** takes a sample of the clouds shown (at most 5 million points) as points in GLB and glTF when **Point clouds** is ticked; no other export carries them.

![A scan's slice in the plan, one wall traced over it](shots/point-cloud-plan.webp)

![Visibility / Graphics: a cloud's vegetation hidden in one view](shots/point-cloud-vg.webp)
