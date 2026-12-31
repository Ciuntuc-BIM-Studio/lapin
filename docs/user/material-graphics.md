---
title: Material graphics
order: 91
summary: Set how each material is hatched, filled and outlined in cuts, plans and elevations, at real size and by scale; choose, edit and share material standards; graphics sets per view style; hatch patterns you draw yourself.
---

A drawing is only as good as the way its materials look. Each material says how it is drawn, and a **material standard** says it for all the materials that say nothing: the hatch of brick, the speckle of concrete, the loops of insulation. You can set all of it by hand, pick a standard, or do both.

## The three kinds of view

Every material has its graphics three times, in **Manage → Materials → 2D graphics**:

- **Cut (section)**: what a section, and a wall's or floor's cut layers anywhere, show.
- **Cut (plan)**: the same in a plan. It starts from the section's and changes only the fields you set.
- **Elevation**: the faces an elevation or a section sees beyond the cut.

![The graphics of a material: the three kinds of view, the preview and the hatch](shots/material-graphics-hatch.webp)

What you leave unset comes from the material's standard, then from its name, as before. A field you set has a bold label and an arrow to take it back to the default; the default shows as the field's grey text.

![A wall type cut in a section: brick hatched at 0.35 mm, a second pattern under it](shots/material-graphics-section.webp)

## Hatch

- **Pattern**, **Scale** and **Angle**. **Align**: *With the element* (in a plan the hatch turns with each wall: a wall at 30° has its 45° lines at 75°, its courses along it, and the layers' hatches run on from one layer to the next), *Fixed to the view* (the hatch keeps its angle on the sheet whatever the wall's, and runs on from one element to the next) or *Each layer* (it starts at each band, along its longest edge). With *Each layer*, **Start on** picks where across the layer it starts: the band's **Longest edge** (as before), the **Exterior face** (the side toward the element's first layer: a wall's exterior, a floor's or a roof's top) or the **Interior face**. The pattern then lies from that face into the layer, so a real-size block pattern whose course is as high as the layer is thick fills it exactly, one course per layer, in plans and sections alike. A layer with no other layer beside it in the view (a wall of one layer) starts on its longest edge. The **Angle** turns it further. A project made since November 2026 aligns with the element unless a material says otherwise; a project saved before keeps its hatches fixed to the view, as it drew them, until you set a material to *With the element*. Slabs, columns and everything in a section have no axis in the view and draw *With the element* as *Fixed to the view*; a curved wall's hatch runs along its chord.
- **Insulation** (the BATT pattern) is the batt symbol of mineral wool: a chain of teardrops, one with its round head against one face of the layer, the next against the other face. The heads on each face touch one another, and each teardrop's two straight sides run across the layer to a sharp tip where the two heads on the other face meet, so the sides form a zigzag of parallel pairs. The heads are 0.4 of the layer wide, and the loop width is adjusted so a whole number of loops fills the layer from end to end, with no half loop at either end. Only whole loops are drawn. Where two walls' layers of the same insulation and thickness meet at a corner (mitred or butted, from a slight bend to a sharp 45° corner), the batt goes round it as one: each wall's chain runs to the inner corner, and the loops turn about it, their tips round the inner corner and their heads against the outer faces, each loop's sides parallel to its neighbours'. At a right angle that is one loop on the diagonal, its head filling the outer corner. Where a layer is cut by an opening, ends freely, meets another wall at a T, or meets a layer of another thickness or a sharper corner, its chain ends on a whole loop as close to the end as one fits. In a plan it runs along each wall's own axis, at any angle and round a curved wall (the heads follow the arc), between the layer's faces whatever its ends are cut to. The first head lies against the layer's left face, seen from the wall's start (on a band of its own, its top face, or its left face when it runs up the page); a hatch **angle** of 180 puts it on the other face (at a corner the turn decides which face the heads lie against), and the hatch **scale** makes the loops wider (up to 1.15) or narrower (down to 0.5). In IFC it is written as the nearest line hatching, named BATT, which Lapin reads back.
- **Other insulation** patterns can be chosen in the hatch list (none is given by a material's name; mineral wool stays BATT, EPS, XPS and PIR RIGID): FOAMBOARD (a grid of circles), REFLECTIVE (rows of zigzags), BLANKET (a close diamond lattice), FIBERGLASS (rows of scales), BLOWNIN (a honeycomb), RIGIDFOAM (rounded squares with small diamonds at their corners), ACOUSTIC (interlocking rows of pointed ovals), RIGIDFIBER (bands of lines crossing at shallow angles) and COTTONFIBER (a lattice of long lenses). Their scale sets their size, as any hatch's. FOAMBOARD's circles and RIGIDFOAM's squares and diamonds are drawn whole or not at all where a layer ends, never cut in half.
- **Colour**: automatic is the category's colour. On a **SOLID** pattern, a fill the view gives wins over it: the category's or a subcategory's **Fill** in **Visibility / Graphics**, or a filter's **Cut fill**; a filter's **Hatch colour** wins over both.
- **Weight, mm**: the hatch lines' width on paper, from the ISO series (0.13, 0.18, 0.25, 0.35, 0.5, 0.7, 1.0) or any value from 0.05 to 5. It wins over **Pen**.
- **Line type**: continuous, dashed, dotted or one of your own; **default** takes the material's own line type off again.
- **Opacity** and **Halftone**: the hatch as a lighter tone, as a background.

![Each layer, started on the exterior face](shots/material-graphics-layer-face.webp)

![A block wall in a section: one course of blocks across the layer, from its exterior face](shots/material-graphics-layer-face-section.webp)

![The background: fill and a second pattern](shots/material-graphics-background.webp)

## Background, outline and separators

- **Fill**: *none*, the *material colour* or a colour of your own, with its **opacity**. A fill with no hatch is a plain tone.
- **Second pattern**: a hatch under the first, with its own scale, angle, colour and weight, like Revit's background and foreground patterns.
- **Cut outline** and **Separator lines**: the colour, weight and line type of the line round a cut element, and of the line between two layers. Where two materials meet and both set a weight, the heavier wins.

![The cut outline and separator lines](shots/material-graphics-lines.webp)

The **preview** at the top draws the material between two plain neighbours (**Strip**) or as a band between layers (**Band**), at the scale you pick, by the same code as a view.

![The preview, at 1:50](shots/material-graphics-preview.webp)

## Several materials, and copying

Tick the boxes beside several materials and **Changes go to all** of them, in one undo step. **Copy graphics from…** takes another material's own graphics (section, plan and elevation) onto the material or the ticked ones.

![Two materials ticked: a change goes to both](shots/material-multi.webp)

![Copy graphics from another material](shots/material-copy-graphics.webp)

The same editor opens beside a layer's hatch swatch in **Wall types** and **Floor types**, so you can change a material where you choose it.

![The graphics editor beside a layer's swatch](shots/layer-swatch-graphics.webp)

## Real size and drafting patterns

A pattern is in **paper** millimetres (*Drafting*: the same spacing at every scale, as for a section's cut) or in **real** millimetres (*Real size*: a brick course is 63 mm tall at 1:20, 1:50 and 1:100, so it gets finer as the scale shrinks). **Units** in the material's graphics chooses; *pattern's own* follows the pattern. In real size, **Scale** 1 is the real object's size, 2 twice as large.

So a hatch that should keep its proportion to the drawing when the view's scale changes (set at 1:50, the same pattern on the object at 1:100 and 1:10) is a **Real size** one; a **Drafting** one keeps its look on paper instead, the same spacing in millimetres at every scale. A hatch you draft yourself (**Draft → Hatch**) has the same **Units** in its properties: choosing another keeps it looking as it does at its view's scale (scale 1 in drafting units at 1:50 becomes 50 in real size), and from then on it follows the scale as you chose.

Lapin ships real-size patterns: facing brick in three formats (240 × 63, 240 × 71 and 215 × 65), blocks, tiles 300 and 600 mm, boards, stone, roof tiles and a standing-seam metal roof. A new project's facades and floor finishes take them by the materials' names; a project made before keeps the drafting hatches it had.

**Min. hatch spacing** (**View settings**, **Manage → View styles**) stops a real-size hatch from turning into ink: lines closer than this on paper (default 0.7 mm) are not drawn, and the area shows as an outline with a plain fill. 0 draws every line.

### Hatch origin

A real-size pattern starts its courses at the element's base, so the bricks of one wall run on into the next. To start them elsewhere, select the element: **Hatch origin** in the properties panel (its **2D / View** tab) takes two lengths, along the element and up from its base, and **automatic** is the base.

![The hatch origin row in the properties panel](shots/hatch-origin-panel.webp)

In a plan, an elevation or a section, a selected element also shows a **hatch origin grip**: drag it to where a course should start.

The origin moves the cut hatch in a plan too: along a wall's axis when its hatch runs with the element, and, when the hatch is *Fixed to the view*, from the point the grip shows (along the axis and to its left for a wall or a beam, right and up from the lowest left corner for a column or a slab), so a custom pattern lines up with the element instead of the drawing's origin. In a section, and for a slab or a column in a plan, the same goes for a hatch *With the element*, which is laid from the view there: every layer of the element moves with the origin, your own patterns too. A hatch on *Each layer* moves along the layer from the origin and stays on its own edge or face across it. Without an origin the hatch is drawn as before.

**Textures start there too.** The element's textures in 3D, in the 3D exports and in the render start at its hatch origin, so the bricks and tiles of a facade start at the same point in the elevation, the 3D view and the render. **Texture follows the hatch**, under the origin, is ticked by default; while it is, typing a texture origin (a wall layer's, from the brush beside the layer) moves the hatch origin too, one origin for both. Untick it, or a layer's **Follows the hatch origin**, to keep a texture where it is. A project made before keeps its textures where they were; **Align texture to hatch** (shown when a texture keeps its own origin) starts them at the hatch origin, one step to undo. Without a hatch origin the texture lies as before.

![Texture follows the hatch, under the hatch origin](shots/texture-follows-hatch.webp)

A room has one too, for its floor finish's hatch in plan: right and up from the lowest left corner of its outline, with **At the corner** to start the tiles at its corner (see [Rooms](rooms.md#room-finishes)).

![The hatch origin grip on a selected wall](shots/hatch-origin-grip.webp)

## By scale

A drawing at 1:200 should not look like one at 1:20. **By scale** at the bottom of the graphics holds steps; each is a range (*from 1:*, *to 1:*) and the fields it changes. The first step that covers the view's scale wins and changes only the fields it sets. **Simplify at small scales** adds two steps (plain grey fill from 1:100, solid from 1:200) to edit. The eye on a step shows the preview at its scale. For the core's and the cladding's lines of one wall type apart, whatever their materials, a type's layer has its own **Pens by scale** in [Wall types](walls.md#wall-types).

![Steps by scale](shots/material-graphics-steps.webp)

### Small-scale cut

For a whole view, **Small-scale cut** in **View settings** (and each style in **View styles**) chooses what cut elements draw from a scale on (**from 1:**, default 1:200):

- **As material**: nothing changes.
- **Solid**: each element a single area in one colour.
- **Outline only**: no hatch, no fill, the element's outline.
- **Core only**: the core layer filled, the other layers empty, every line kept.

![The view settings: minimum hatch spacing, small-scale cut and material graphics set](shots/view-material-graphics.webp)

![The same in View styles](shots/view-styles-material-graphics.webp)

## Material standards

A standard is a list of rules, each matching material names (in several languages, or a category) and giving graphics. **Manage → Material standards…** (also **Materials → Material standards…**) lists them. A standard's description shows its first line; **More info** unfolds the rest. Opened from **Materials** or from **Drafting standards → Materials**, the dialog has **Back to Materials** (on the material you were on) or **Back to Drafting standards** beside its title, and like Materials it can be resized by its bottom right corner.

![The standards: Lapin's own and four norms](shots/material-standards.webp)

- **Built in:** *Lapin* (1.2, the default look, which reads Italian names too and keeps asphalt and elastomer bearings named in Italian, Spanish, French, German, Portuguese or Polish from being drawn as a membrane or as concrete; 1.0 is what projects made before 18.11.2026 keep), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* and *BS 8888 / BS 1192*. The norms are drawn by Lapin from their general principles and marked **Indicative**: check them against the standard your drawings must follow. A standard is never chosen for you by your language or country.
- **Choose at a new project:** **Material standard** on the start screen, and in **Preferences → Language and new projects → New projects** for every new project. A project made before draws as it did.

![Choosing the standard on the start screen](shots/material-standard-start.webp)

![In Preferences](shots/preferences-material-standard.webp)

- **Apply…** shows a preview: for each material the cut, plan and elevation looks before and after. Without **Overwrite graphics set by hand** a material with graphics of its own keeps them and the standard gives only the materials that have none. **Show only what changes** hides the rest. One undo step undoes it all.

![Applying a standard, with its preview](shots/material-standard-apply.webp)

- **Duplicate** a built-in standard to edit it (built-in ones are read-only). The editor lists the rules (the first that matches wins; drag, move up or down, duplicate, remove), each with its names per language, a category filter and the graphics it gives, with the same fields as a material. A standard also carries its own **.pat** patterns.

![A standard's rules](shots/material-standard-editor.webp)

- **Save the project's graphics as a standard…** makes a standard from what you set by hand on the project's materials.

![Saving the project's graphics as a standard](shots/material-standard-from-project.webp)

- **Export** and **Import…** move a standard as a file; the **.lapinstandards** file carries it with the office's other standards.
- **From the store**: search the catalogue by country and norm; **Preview** draws its reference sheet, **Install** keeps it on this computer, **Update** takes a newer version (the project does not change until you use it), **Use it** brings it into the project and opens the preview. **Publish to the store…** in a standard's editor saves the files and opens the author page.

![The store tab](shots/material-standard-store.webp)

## Graphics sets per view style

A **material graphics set** says how materials draw in the views that take it, over what the materials say themselves: concrete solid grey in a structural view, finishes without a hatch, insulation in halftone. **Manage → Material graphics sets** lists them. *Structure* and *MEP* are built in; make your own with **New set**, **Import…**, **Rename**, duplicate, export or delete.

![The material graphics sets](shots/material-graphics-sets.webp)

Each entry matches a material, a name expression or a category and gives graphics for the three kinds of view; the most particular entry wins. A view style names its set (**Material graphics** in **View styles**), and a view can name another or *none* (**View settings**). New projects' Structural and MEP styles use *Structure* and *MEP*.

## Subcategories and filters in Visibility / Graphics

In **Visibility / Graphics**, unfold a category (a wall) to see its **subcategories**: core, finishes, insulation, membranes and other layers. Each has **Line colour**, **Line weight**, **Fill**, **Cut hatch** and **Halftone**, so a view can draw the finishes without a hatch or the insulation lighter.

![A wall's subcategories with their graphics](shots/vg-subcategory-graphics.webp)

On the **Filters** tab a filter also sets **Cut hatch**, **Cut fill**, **Hatch colour**, **Hatch halftone**, **Cut line** and, for elevations, **Surface hatch** and **Surface fill**. The first filter in the list that takes an element gives each field.

![A filter that changes hatch and fill](shots/vg-filter-hatch.webp)

The strongest wins: an element's own, the view's filters, the subcategory, the view's graphics set, the small-scale cut, the wall or floor type's layer (its [pens by scale](walls.md#wall-types)), the material's step, the material, then the standard.

To change one element's hatch in one view only (a strip foundation's hatch scale, an elevation's hatching removed), select it and use **Graphics in this view…** (right-click, or Properties → **Graphics in view**): it is the strongest level of all. See [Graphics in this view](views.md#graphics-in-this-view).

## Hatch patterns

**Manage → Hatch patterns** lists the built-in patterns, **This project**'s own and **My patterns**. Besides **Import .pat** and **Export .pat**, **New pattern** makes one from its numbers: a family of lines is an **Angle**, an **Origin** (x, y), a **Delta** (x, y: the offset of the next line) and **Dashes** (**+ Dash**, **+ Gap**, **+ Dot**); **Add a family** crosses another. The preview and the real spacing show as you type, and **Units** and **Scale** say how it is laid. **Make pattern** saves it; renaming a pattern follows into every material, standard, set and filter that names it. A pattern in use is not deleted without asking.

![A pattern made from its numbers](shots/hatch-patterns-family.webp)

Click a pattern's name to open it. **This project**'s own patterns are edited in place: change the angle, origin, deltas and dashes, the name, the description or the units, then **Save**. The built-in ones are fixed (their fields are greyed out); to change one, use it as the start of your own:

- **Duplicate** (any pattern with lines or a tile, built in or your own) opens a new pattern that starts as a copy of it, named *NAME-COPY*; change it, then **Make pattern**. Nothing is saved before that.
- **New pattern → Start from** does the same from the list: choose the pattern to start from, or *Blank* for one line at 45°.

![A new pattern started from a built-in one](shots/hatch-patterns-start-from.webp)

**Delete** (in the editor, or the bin beside a project pattern in the list) removes a pattern of the project, after asking. A pattern in use says in how many places it is named: deleted anyway, materials, standards and sets lose that hatch, and drafted hatches take the 45° lines (*LINES45*); the elements themselves stay as they are, and **Undo** brings it all back in one step. The built-in patterns cannot be deleted.

### Save as hatch pattern

Draw the pattern with lines, polylines, arcs and circles in any view (a brick bond, a tile joint), select them and choose **Draft → Fill → Save as hatch pattern** (or type **SAVEHATCH**). Click two corners for the cell (or <kbd>Enter</kbd> for the drawing's bounds), then name it and choose **Drafting** or **Real size** units.

![Saving drawn lines as a pattern](shots/save-hatch.webp)

Straight lines and dots that repeat along the cell become exact line families, which a **.pat** file for another program carries. Arcs and circles make a tile pattern, which Lapin draws, DXF carries as lines and IFC as the nearest hatching.

![The pattern is in the project](shots/save-hatch-result.webp)

**Open in the editor** shows it, with its families.

![The saved pattern in the list](shots/hatch-patterns-saved.webp)

See also [Materials, textures and hatches](materials.md), [Views and sections](views.md) and [Drafting](drafting.md).
