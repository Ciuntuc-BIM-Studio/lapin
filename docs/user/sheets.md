---
title: Sheets, PDF and DXF
order: 100
summary: Lay views out on sheets with a title block, and print them to PDF or DXF.
---

<!-- video sheets -->

## Making a sheet

Click **+** next to **Sheets** in the project browser. To place a view, drag it from the browser onto the sheet, or choose it in **Place view…** in the sheet's bar. Each view keeps its own scale and stays linked to the model, so the sheet changes when the model does. On the sheet, drag a view to move it: the view goes alone, with its title, while the frame, the title block and the other views stay; it snaps to the frame's edges and middle and to the other views, and the arrow keys nudge it by 1 mm (10 mm with Shift).

**A view's title.** Click a view on the sheet: its title shows two grips. Drag the square one to move the title anywhere on the paper, the round one to turn it about its start (in 15° steps; hold Shift to turn it freely). Right-click the view for **Hide the title** (and **Show the title** to bring it back) and, once moved or turned, **Title back in its place**. The title is kept on the view's place on the sheet, so it moves with the view, a pinned view's title moves too, and the screen, Print, the PDF and the DXF all show it as it is. Each change is one undo step.

![A view's title moved and turned on its sheet, with its two grips](shots/sheet-view-title.webp)

![An A3 sheet with a plan and a section](shots/sheet.webp)

**Align views by what they draw.** Click **Align** in the sheet's bar, then a corner or a straight line in one view (a square marks a corner, a line is highlighted along its length), then the corner or line in another view that must line up with it. The second view moves: two corners meet, two horizontal lines share their height, two vertical lines their position, and a corner against a line lines up that line's direction only. Use it for the plan and the elevation of a piece of furniture, or a detail beside the view it comes from. A horizontal line cannot line up with a vertical one, a pinned view does not move (pick it first and move the other), and <kbd>Esc</kbd> cancels. It is one undo step.
**Place on sheet… from the view itself.** Without opening the sheet first: right-click in an open plan, section, elevation or 3D view (or on its tab, or on the view in the project browser) and choose **Place on sheet…**. A small list of the project's sheets opens: type a few letters of a sheet's number or name to narrow it, then click the sheet (<kbd>Enter</kbd> takes the first one). **New sheet…** at the top makes a new sheet named after the view, on the same paper as your last sheet (A3 when there is none), with the view on it, in one undo step. The view goes where a view placed from **Place view…** goes, in the middle of the paper left of the title block, and the sheet opens so you can move it into place (the view stays a tab away); clear **Open the sheet after placing** to stay in the view while you place several. A view goes on one sheet: one that is on a sheet already says which, and offers to open that sheet instead. Dragged from the project browser onto another sheet, it offers **Place a copy here** (the view duplicated with its annotations, and the copy placed where you dropped it, one undo step) or **Open sheet …**. To show a view twice you can also place it again at another scale (right-click it: **Place again at 1:…**) or draw a **View boundary** round each part to place. The command is also in the command palette (**Commands…**), where you can give it a shortcut.

![Place on sheet…: the sheets narrowed by what is typed, New sheet… above them](shots/place-on-sheet.webp)

**Place the part shown on sheet….** To put just the part of a plan, section or elevation you are looking at on a sheet, zoom and pan to it, right-click in the view and choose **Place the part shown on sheet…**: the same list of sheets opens, and the part on the screen goes on the sheet you pick (or a new one), cropped to it, at the view's scale. It becomes a **View boundary** of the view (named *Boundary 1*, *Boundary 2*…), made and placed in one undo step, so the same floor can go on several sheets, one part each, and the view itself can be on a sheet already. Drag the boundary's edges in the view later and the viewport follows. In a turned plan, the part placed is the box round what the screen shows.

**Which views are on sheets.** In the project browser, a small blue square before a view's name says it is on a sheet; hover it to read which (*On sheet A-101 · Plans*). Right-click such a view in the browser for **Open sheet A-101 · Plans**. Right-click in a view or on its tab and choose **Find in project browser** to find it in a long browser: the browser unfolds if it is folded, opens its set and its group, scrolls the view's row into the middle and lights it a moment, and the view is selected so its properties show. It works for a sheet too (right-click its tab), and from the command palette.

![The project browser with the views placed on sheets marked, one found](shots/browser-on-sheet.webp)

**A view on a sheet is not deleted.** Deleting a view that is on a sheet (from the browser, with <kbd>Delete</kbd>, from a script) is refused, and the message names the sheet: take the view off the sheet first (see below), then delete it. When several things are deleted together and one of them is such a view, nothing is deleted. Deleting the sheet itself is always allowed; its views stay in the project.

A saved **3D view** goes on a sheet the same way. It is drawn in lines, as an elevation is, from the camera the view keeps (the camera button beside it in the project browser, **Keep the camera as it is now**, saves the camera as it is). An orthographic camera shows the whole model seen from that side, an axonometric at the view's scale (1:100 until you set another). A perspective camera shows what its field of view takes in, at its true size where the camera looks. The drawing follows the view's Visibility / Graphics, the elements hidden in it, the storeys it shows and its section box, and prints the same in the PDF. A Gaussian splat capture the view draws as splats is printed as a picture under its lines, hidden behind the model where the 3D view hides it (see [Gaussian splats](import-export.md#splats-on-sheets)). A 3D view saved without a camera is seen from the south-west, from above. Double-click it on the sheet, or click ✎, to open it in 3D with its camera.

**In colour.** A 3D view's **On sheets** setting (its view settings in the properties panel) says how it is drawn: **Lines only** (as above), **Material colours** (each face filled with its material's colour, as the 3D shows it, under its lines) or **Shaded colours** (the same, darker as the faces turn from the light, which comes from your upper left). A 3D view saved from the 3D (**Save the camera as a 3D view** beside it in the project browser) takes **Shaded colours** while the 3D is shaded (with or without edges), **Lines only** in X-ray or wireframe. The sheet, its PDF and DXF print the colours. Material tags go on it too: right-click the view in the project browser, **Open as drawing (tag, sheets)**, then tag its faces (see [Material tag](drafting.md#material-tag)); the tags show on every sheet that shows the view.

![A 3D view on a sheet in shaded colours, with its material tags](shots/material-tag-3d-sheet.webp)

Select the sheet to fill in its **title block** in the properties panel: the project, the client, who drew it, who checked it, the date and the revision. Its number, paper and orientation are set there too. The paper is an A size (A0 to A4), one of ISO's long sheets (A0×2, A1×3, A2×3, A3×3, A3×4, A4×3), a North American size (Letter, Tabloid, ARCH D, ARCH E), or **custom**, with its **Paper width** and **Paper height** in millimetres. Left empty, the project field shows the project's name: the name given to the project, else its file's name.

## What a view shows

A view on a sheet shows what you choose, without dragging it blind:

- **Crop it on the sheet.** Click a view: handles appear at its corners and edges. Drag them and the box takes more or less of the view, while the drawing stays where it is on the paper. **Shift**-drag inside the view to slide the drawing within its box.
- **Draw its boundary in the view.** **Annotate → View boundary** (<kbd>VB</kbd>): draw a rectangle on a plan, section or elevation and give it a name, unique in the project. In **Place view…** the view is then offered with each of its boundaries ("Ground floor plan › East wing"), and a view placed that way shows exactly that rectangle and follows it when you move or resize it in the view. The same view can go on several sheets, one boundary each. A placed view switches between its boundaries, or to a free crop, in the list on its box. Boundaries show on the screen only, never on paper.
- **Pin it.** The pin on a view's box keeps it where it is: it is still picked, but not moved, nudged or cropped by mistake.
- **Place it again at another scale.** Right-click a view on the sheet and choose **Place again at 1:25…** (the project's other standard scales are offered), then drag a rectangle round the part to show, or just click to keep the whole view as it is cropped (the bar says so). Lapin duplicates the view with its annotations, gives the copy that scale, crops it to the part and places it on the same sheet beside the original, to its right if there is room (else left, below or above), in one undo step: a plan at 1:100 and its corner at 1:25 on one sheet. The copy is named after the view and its scale ("Ground floor 1:25"). In the project browser, right-click a view that is on a sheet for the same, with the view as it is cropped; its sheet opens.
- **Crop it to a shape.** Right-click a view on the sheet and choose **Crop to a shape**: its box becomes a polygon of four nodes. Drag a node to move it; drag the round handle in the middle of a side to add a node there; double-click a node to take it off (three stay at least). The view is cut to the polygon (an L, a corner cut off, the outline of a detail), lines, fills and texts alike, on the screen, in the PDF and in the DXF, and the drawing stays where it is on the paper. Moved, the shape goes with the view; **Rectangular crop** in the same menu, or a crop handle dragged, gives it its box back. A view showing a named boundary keeps the boundary's rectangle: choose **Free crop** first.
- **Place a detail.** A detail view made by a callout (View → Detail callout, see Views) goes on a sheet like any view. The callout's head in the view it was called from then writes the detail's number on the sheet and the sheet's number ("3 / A-501"), on the screen and on paper; before it is placed it shows "–". Its number is its place among the sheet's views; moved to another sheet, the head follows.
- **Take a view off the sheet.** Click a view and press <kbd>Delete</kbd> (or <kbd>Backspace</kbd>): the view comes off the sheet, and only the view; the model, the view itself and the sheet stay. <kbd>Ctrl</kbd>-click (<kbd>⌘</kbd>-click on a Mac) more views first to take several off together; it is one undo step. The × on a view's box does the same for that view. A sheet is deleted from the project browser: its trash button, beside the sheet's name.

![A section placed again at 1:50 beside itself on its sheet](shots/sheet-place-again.webp)

A symbol placed with **Place symbol…** (see Drafting) is picked like a view: it lights under the pointer, a click selects it and shows its properties, a drag moves it (one undo step) and <kbd>Delete</kbd> deletes it.

![A north arrow placed on a sheet, selected, with its frame](shots/sheet-symbol-selected.webp)

The frame and the title block belong to the paper. They are never picked or moved, and a click picks the smallest view under the pointer, so a view placed over the title block can always be selected.

![A view picked on a sheet: its crop handles, its boundary, the pin](shots/sheet-view-boundary.webp)

![A plan on a sheet cropped to a shape of five nodes](shots/sheet-view-shape.webp)

To dimension or write on a placed view, double-click it (or its ✎): the view opens, and what you draw there is the view's, so it shows on every sheet the view is on, cut to its crop. What you draw on the sheet's paper around it (double-click outside the views) belongs to the sheet. A detail drawn at a larger scale is a view of its own: a **Detail callout** (View → Detail callout) makes one, with its own annotations and drafting, placed on a sheet like any view.

## Your own title block

**Manage → Project settings… → Title blocks…** lists the title blocks: Lapin's own (**Lapin standard**, the one every sheet had so far, the Romanian **cartuș** and an **ISO 7200** block), this project's, and this computer's library, which every project on this computer offers. Click one to see it with the project's values. **Duplicate into the project** makes an editable copy, **New** an empty one; **Set as project default** gives it to every sheet that does not choose its own, and a sheet chooses its own under **Title block** in its properties.

![Title blocks: Lapin's, the project's and this computer's, the chosen one with the project's values](shots/title-blocks.webp)

**Edit…** opens the title block on a board: a drawing view of its own in paper millimetres, with the block's box dashed. The block is a box in a corner of the frame, so the same block fits A4 to A0, portrait or landscape. Draw it with the same **Draft** tools as on any view (Line, Polyline, Rectangle, Circle, Arc, Text, Hatch and the Modify tools); snaps and grips work as usual. Texts keep their live fields as typed, `{project.name}`, `{sheet.number}`. A polyline keeps its arc sides: they print as arcs on the sheet and go to DXF as a polyline with bulges (a circle or an arc drawn alone is kept as its points). The logo is a picture: **Logo or image…** in the panel, or **Draft → Import image**. The revision table shows as its box; move or resize it. A panel beside the board holds the **Name**, the width and height of the box (mm), the corner of the sheet, **Frame round the sheet**, where the revision table goes, and the fields to copy. **Finish sketch** writes the title block in one undo step and its sheets follow; unchanged, it stays exactly as it was. **Cancel** drops the edit.

The **Fields** list holds the live text: the project's (name, number, client, site, permit, designer, people, and your own parameters), the sheet's (number, name, scale, paper, revision, status, date, drawn, checked and approved by, phase, sheet x of y) and the system's (date of print, file name). A click copies a field, to paste into a text written with **Text**; a text can mix words and fields, `Project: {project.name}`. A field Lapin does not know prints as `<field>` and **Manage → Check** reports it.

A sheet field of your own needs no list: write it in a text as `{sheet.` and a name, `{sheet.drawingType}` or `{sheet.muutos}`, and every sheet with this title block shows it in its properties, under the usual fields, to type its own value; until then it prints empty. Named as a field of **Project information** or one of your parameters (`{sheet.designer}`, `{sheet.address}`), it prints the project's value until a sheet types its own. In a sheet's properties an empty field shows greyed what prints instead: the project's drawn by, checked by, client and phase, its name, today's date.

![The title block on its board: its dashed box, the drawing and the panel with the fields to copy](shots/title-block-designer.webp)

The sheets, their PDF, Print and the issue draw it with each sheet's values. In DXF it is a block with attributes, one for each live text (`PROJECT_NAME`, `SHEET_NUMBER`…), as AutoCAD's own title blocks are. **Export…** saves a title block as a `.json` file, its images inside, and **Import…** reads one into the project or the library, so an office passes its title blocks from one computer to the next. Old projects keep Lapin standard and draw exactly as before.

![The sheet with its own title block](shots/sheet-title-block.webp)

**A blank sheet.** To draw your own frame and title block on a sheet rather than use one, choose **None (blank sheet)** under **Title block** in the sheet's properties. The sheet is then only its paper: no frame, no title block and no revision table, on screen, in the PDF, in Print and in DXF alike, and a view may go anywhere on it. Click **Annotate** in the sheet's bar to draw the frame, the block and its texts on the paper, live fields included (`{sheet.number}`, `{project.name}`). **Project default** gives the sheet back the project's title block; a sheet that never chose stays on the default, as before.

In the desktop app, **Title blocks** also has a **Firm folders** block: the `.lapintitleblock` files in your firm's folders, one click adding a block to the project, and **Save to firm folder…** writing the chosen block into a writable folder, so every drawing office project starts from the same blocks.

![Title blocks: the firm folder's file](shots/title-blocks-firm-folder.webp)

## Drawing on the sheet

Notes, marks and keys that belong to the sheet rather than to one of its views are drawn on the sheet itself. Click **Annotate** in the sheet's bar, or double-click the paper outside the views (**Annotate → Annotate sheet** does the same). The sheet opens in the drawing pane as its paper, at 1:1, with the views, the frame and the title block under it, and the bar says *drawing on the sheet*. Every **Draft** and **Annotate** tool works there as on a view, in paper millimetres: type 50 and a line is 50 mm long on paper, and a text's height is its height on paper. Points snap to the frame, the title block, the views' boxes (dashed blue) and what the views draw. **Sheet** in the bar goes back to arranging the views.

- **Texts** may hold live fields, as a title block's do: `Sheet {sheet.number} of {sheet.count}`, `{project.name}`, `{sheet.date}`. On a view, a text reads as typed.
- **Leader note** (Annotate → Text): click where the arrow points, then where the text goes, and type it. Moved, the note takes its arrow with it; **Leader → remove** in its properties takes the arrow off. Selected, its arrow's tip and each bend have grips of their own: drag one to move it alone.
- **Lines, polylines, rectangles, circles, arcs, hatches, symbols and pictures** are the Draft tools' own, with their grips, layers and Modify tools. A north arrow is one of Lapin's symbols (**Annotate → Symbol**). Symbols placed with **Place symbol…** in the sheet's bar are taken by a click here too, and move in paper millimetres.
- **Revision cloud** (Draft → Draw, Annotate → Sheets, or REVCLOUD in the command line): two corners, or **P** for a polygon closed with Enter. **Revision cloud** in the properties of any closed polyline or circle turns it into a cloud or back, and sets its scallop on paper.
- **Legend** (Annotate → Sheets): a live list of what the sheet's views draw: the materials their cuts are hatched and filled with or, with **Lists** in its properties, their lines by role, type and width. It changes as the views and the model do, and its title takes fields too. Its own words (the heading, the lines' roles and types) are written in the language the interface had when it was placed; **Language** in its properties changes them. With MEP, **Lists** offers **MEP symbols and lines** too: the services' lines and the devices' symbols the views draw ([MEP legend](mep.md#mep-legend)).
  A material legend's **Materials** says which: **of the cut areas** (as it always did), **what the views show** (their cut areas and the faces they see, so an elevation's render, brick and cladding are listed), or **those tagged with a key** (only the materials the views' [material key tags](drafting.md#material-key-tag) read). The last two key their rows: each row starts with its material's key in a circle, then its swatch and `name — description` (the first line of the material's description), in the keys' order, as a facade's finish schedule. **Keys** turns that on or off for any of the three, and **Row** writes a row of your own: `{key}`, `{name}`, `{description}`, `{category}` or any parameter of the material (`{name} — {Finish}`); a part between dashes that comes out empty is left out. A material a keyed legend lists is numbered for good when the legend is placed or changed, so its key stays.

  ![A keyed legend of the elevation's finishes: each key, its material's name and description](shots/material-key-legend.webp)
- **Scale bar** (Annotate → Sheets): at the scale of the sheet's first view, a round length about 80 mm long or one you set. Type a **Scale 1:** in its properties and it is redrawn at that scale at once, even when it followed one of the sheet's views; empty the field and it follows the view again. On a plan, section or elevation a scale bar takes the view's scale: its properties show it under **Drawn at**, and to change it you change the view's scale (the bar follows). **North arrow** (same group): click its middle on the sheet; it points as the viewport lays out the plan.

What is drawn on the sheet prints on it, over the views, exactly as shown: in its PDF, in Print and in its DXF. It belongs to the sheet: **Duplicate the sheet** (its button in the project browser) copies it, with the symbols placed on the sheet, and deleting the sheet deletes it. Each drawing is one undo step. Sheets made before have nothing drawn on them and print as they did. An issue counts it too: a sheet changed only by what is drawn on its paper or by its symbols is told changed since its last issue (Manage → Check, CDE).

![Drawing on a sheet: a leader note, a revision cloud, a live text, a legend of the plan's materials and a scale bar](shots/sheet-annotations.webp)

![The same sheet, as it prints](shots/sheet-annotated.webp)

## Printing

The **PDF** and **DXF** buttons in the sheet's bar export the sheet. A PDF is ready to print or send. A DXF opens in AutoCAD and other CAD programs with its layers, lines and hatches; circles, arcs and ellipses (drafted, or the curved edges of floors and other outlines on a plan) are written as real CIRCLE, ARC and ELLIPSE entities, not short lines, and come back as curves when the DXF is imported again. **Print** sends the sheet to a printer or plotter at its own paper size, at 1:1, as vector lines: choose the plotter and the paper in the print dialog. On a smaller printer, choose fit to page.

### Publish sets

**Manage → Publish…** (Issue group) exports several sheets and views in one go. A **publish set** is a named choice of sheets and views, kept in the project: it is saved with it, and each change is one undo step.

![Publish: a set of sheets and views, its formats](shots/publish-sets.webp)

- **Publish set** opens a set you saved. **Save set** keeps your changes to it, **Save as new set** keeps what is ticked as a new set, and the bin deletes the set. The sheets and views stay in the project.
- The sheets are listed by number. The views are grouped by kind: floor plans, site, sections, elevations, reference planes and 3D views. Each group has **All** and **None**.
- Choose the formats: **Each as a PDF**, **All in one PDF** (every sheet, then every view, named after the set) and **Each as a DXF**, with its **DXF profile** (see [DXF export profiles](import-export.md#dxf-export-profiles); kept with the set). The dialog says how many files that makes.
- A view exported on its own gets a page as large as its drawing at its scale, with a 10 mm margin and its name and scale under it. Its crop region counts.
- A sheet's file is named after its number and name (*A-101 Ground floor.pdf*), a view's after the view. Two files with the same name are numbered *(2)*.
- **Export…** on the desktop writes into a folder you pick. In a browser one file comes as itself, and more than one come as a single zip named after the set.

A sheet or view deleted since the set was saved drops out of it, and the dialog says how many are no longer in the project.

Exporting records nothing. To issue the sheets with a revision, a status and checks, use **Manage → Issue…**, which can start from a set's sheets (see [Issuing](cde.md#issuing)).
