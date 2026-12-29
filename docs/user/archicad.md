---
title: Archicad
order: 128
summary: Take the model of a running Archicad into Lapin through the free Tapir add-on, as native elements where Lapin rebuilds Archicad's own bodies and as references for the rest, and send Archicad's IFC to your project's Atrium server.
---

**File → Collaborate → Archicad: Receive…** brings the elements of an Archicad that is running on the same computer into the project, live, with no IFC file in between. **Get latest from Archicad** then brings only what changed in Archicad since, and the status bar says when it changed. **Archicad: Send to Atrium…** has Archicad save an IFC and puts it on the project's server as a reference model. Both are in the desktop app, not in Lapin for the browser, and both need Archicad to be running. **File → Import → Archicad library part…** needs no Archicad: it reads library parts (`.gsm`) and makes their doors, windows, columns and beams the project's types ([Library parts](#library-parts)).

## Setting up

Lapin talks to Archicad through **Tapir**, a free add-on (MIT licence) that adds commands to Archicad's own JSON API.

1. Download Tapir from its [releases page](https://github.com/ENZYME-APD/tapir-archicad-automation/releases): version 2.0 or newer, for your Archicad (25 to 30), on Mac or Windows. Install it as its page says.
2. Open Archicad with the project you want to take.
3. In Lapin, choose **File → Collaborate → Archicad: Receive…**. Lapin looks for Archicads on ports 19723 to 19744 (a second Archicad takes the next port) and lists each one with its project, its version and its port.

An Archicad without Tapir, or with a version too old, is listed with what is wrong, and cannot be received from until it is fixed. If none is found, the dialog says so and links this page.

## Receive

Pick the Archicad, and the dialog reads its model and says what a receive would do: the elements by type, the storeys, how many would be added, updated or removed, and what is left out. Then choose:

- **Storeys**: **Make the missing storeys** (the default) makes a Lapin storey for each Archicad story the project lacks and puts each element on its own; **Only the project's storeys** puts everything on the storeys the project already has.
- **Origin**: **Archicad's project origin** (the default) or **Archicad's survey point**, where the coordinates start.
- **Recognise elements** (on by default): walls (curved and slanted ones too), slabs, roofs, columns, beams, openings and zones become native Lapin elements where they match Archicad's own 3D body within 1 mm or 0.5 %; the rest come in as references. Turn it off to receive everything as references.
- **Georeference the project from Archicad's location** (on by default): see [Georeferencing](#georeferencing).
- **Draw Archicad's 2D on each storey's plan** (on by default): see [The 2D drawing](#the-2d-drawing).
- **Receive as a copy**, shown only when the Archicad model was itself sent from this project: the elements come in with ids of their own, beside the elements already here, which are never touched.

**Receive** runs as one undo step, with its progress and a Cancel button. The report says how many elements came in native and how many as references, what was added, updated, unchanged and removed, which storeys were made, and why elements stayed references (for example, a wall Lapin could not rebuild within the tolerance).

To keep the received model on the server: receive it, then **File → Collaborate → Save to server**.

### The project information

A receive also reads Archicad's **Project Info** (File → Info → Project Info…) and puts it into Lapin's project information (**Manage → Project information…**), in the same undo step:

- An **empty** field of the project is filled: the project's name from *Project Name*, its number from *Project Number* (else *Project Code*, else *Project ID*), the phase from *Project Status* when it is one of Lapin's phases (DTAC, PT…; otherwise it is the phase name), the client and their address, the site's address (the full address, else its lines, town, county, postcode and country joined), the designer (Archicad's *Company*) with their address, registration number, phone and e-mail, the project manager (the company's contact) and who drew it (*CAD Technician*).
- A field the project **already has** with another value is **never overwritten**. The report lists it with both values (In Lapin, In Archicad); tick the ones to take and click **Take the ticked values** (one more undo step).
- What Archicad says that no field takes (the project's description, keywords, the site's name, custom autotexts…) is kept apart, read-only: Project information shows it under **From Archicad**. It is replaced at each receive.

Before you receive, the dialog says how many fields Archicad would fill and how many differ. If Archicad has a dialog open (for example the Project Info dialog), Archicad answers nothing until it is closed: Lapin says that Archicad is busy, and which dialog is open; close it and try again.

Lapin and Atrium Server map Archicad's fields with the same table, so a value lands under the same field on both sides.

### Georeferencing

When the project has no georeference yet (**Manage → Location**), a receive takes Archicad's location (Options → Project Preferences → Location Settings in Archicad):

- Archicad's **survey point**, when it is set (map coordinates, or a coordinate system named), ties the project to the map: its eastings, northings and elevation, the coordinate system when Lapin knows it (Stereo 70, UTM, Lambert-93…; another one keeps the coordinates with no system, and the report says so), and the angle of the project's X axis to the map as the angle to true north. A survey point turned against the project origin is taken with its turn.
- Otherwise, Archicad's **latitude and longitude** place the project's base point.
- Archicad's **untouched default** is never taken: a new Archicad project stands in Budapest (longitude 19.05477, latitude 47.5597) with its survey point at the origin and no coordinate system, which says nothing of your model.

A project georeferenced already keeps its own. The dialog says before the receive what it would do with Archicad's location; untick **Georeference the project from Archicad's location** to leave the project's location alone. **Origin: Archicad's survey point** moves the model to the survey point only when it is not turned; with a turned one, receive from the project origin (the project's location then carries the turn).

### What becomes native

- **Walls**: straight walls, basic and composite; **curved** walls (on their arc, Lapin's axis the concentric arc through the middle of the core) and **slanted** walls (leaning as their body does), when they have no doors or windows. A wall Archicad **trims under a roof** keeps its top as Archicad's body has it: its own top planes, sloping along it (a gable) or across it (under an eave), each skin of a composite under its own, cut across its thickness as Archicad cuts it; it keeps its height, and the planes take off what is over them. Walls come in **joined where they meet** as Archicad leaves them: a wall butted onto another's face is joined to it with every skin ending where the join cuts the whole wall (Archicad's own bodies end so, square at the other wall's face), and walls drawn end to end at a corner are joined as Archicad turns the corner (one running on to the corner, the other stopping at its face); a composite drawn end to end, whose skins Archicad turns each its own way (the brick out to the corner, the plaster short of it), keeps each skin's ends as Archicad's body has them, without a join. A curved wall is compared with Archicad's body as two facetings of one arc: Archicad draws the arc in flat facets, Lapin in its own finer ones, and the check allows for what the facets of Archicad's body stray from the arc (a body that does not follow the arc gets no allowance). A wall slanted differently on its two faces (Archicad's Trapez profile), a polygonal or a complex-profile wall stays a reference. A composite wall becomes a wall type with its skins. The type keeps the composite's Archicad GUID: a later receive finds it by it, and when the composite changed in Archicad (its skins, their materials, its name), the type is updated in place and its walls are rebuilt on it and measured again, rather than a second type being made. A building material renamed in Archicad renames its Lapin material the same way.
- **Slabs**: with their holes; a composite slab becomes a slab type. Where walls stand in a slab, the higher building-material priority cuts the lower, as in Archicad: a slab whose top skin ranks under the walls' materials (a floor finish under brick) is cut by the walls standing in it.
- **Roofs**: a multi-plane roof of one level becomes a Lapin roof: its pivot polygon the roof's outline, each edge's slope and overhang its own (an eave, or a gable), the eaves cut plumb or square to the slope as Archicad's edges are (Vertical or Perpendicular), its skins its layers, with no framing, gutters or snow guards (nothing Archicad did not draw). A single-plane roof becomes a mono-pitch roof when its low edge runs along its pivot line. A roof of several levels, with holes or curved edges, or with an edge cut at another angle stays a reference.
- **Columns and beams** with rectangular or round sections (a beam runs through the columns as Archicad's does). One of a profile or of several segments is read from its body, and is native when Lapin has its section.
- **Doors and windows**: their openings become native, in their host walls, at their sill over the wall's base as Archicad measures it, whatever the sill or head is linked to (a window in a wall set below its storey stands where Archicad shows it), and as deep as Archicad's hole: a door on the finished floor in a partition standing in the slab has its hole down to the partition's base, as Archicad cuts it. The door or window itself is read from its body: Lapin finds its frame, its sash or leaf and its glass, and makes a door or window of its own configurator, opening as its library part's parameters say (side-hung, tilt-turn, fixed, top-hung…, with its hand and its handle; Archicad's GDL parameters are kept among its properties), with the same frame (width, depth, how far in from the wall's face), the sash standing where Archicad's does (off the frame's centre and over its edge, if Archicad's is), the same glass and no handle the body does not have. It becomes native when each of those parts stands within 1 mm of Archicad's; the finer profiles may differ, and the receive's report says by how much the volume does. A door's lining through the wall, its architraves on either face and a glass panel set in more at the bottom than at the sides come too, and so do a window's boards inside and outside (as thick and as low as Archicad's), architraves on its jambs and head only where Archicad has no piece under the window, a door's threshold with its leaf standing on it, and panels slid or folded open beside a window on the facade (Lapin's shutters, of planks, as wide and as high as Archicad's). A handle's rose on the far face is hardware, not an architrave. Where a part is not one Lapin makes, the door or window stays a reference in its native opening, and the report names the part.
- **Objects** and **lamps** (furniture, fixtures, equipment, light fixtures): each becomes a piece of Lapin's own furniture, made from its body: a furniture model of the project's own (listed with your models), a furniture type of it at its size, and the piece where Archicad has it, turned as it is, at its height. Objects of one library part with the same shape share one model and one type. They move, copy and change type as any piece of furniture does, and an IFC export writes them as Archicad's IFC class (IfcFurnishingElement, or whichever class Archicad gives it; a lamp IfcLightFixture). A product without furniture keeps them references.
- **Morphs** (closed ones): each becomes a Studio solid of your own: a plain box standing upright as Studio's box (its width, length, height and turn, editable as any box), an extrusion (an L, a frame with a hole, a sloped bar, a lying prism, or one with its sides tapered alike) as Studio's extrusion, its outline and holes drawn on a level plane of their own named "Sketches – <storey>" (under Reference planes) when it stands upright, else on a plane square to it named "Sketch – <name>" (edit them there, and its depth and taper, as any extrusion's), a shape turned about an axis, upright or tilted, a whole turn or part of one (a vase, a cone, a curved bench), as Studio's revolution of that angle, its profile and axis drawn on a plane through the axis named "Sketch – <name>" (Lapin turns it smoothly, so one of few facets whose volume differs by more than 0.5 % stays a reference), any other shape as a solid of its body, which Studio's steps, booleans and push and pull then edit. It keeps Archicad's building material and IFC class, and is native when it stands within 1 mm of Archicad's body. Needs the Studio module.
- **Curtain walls** (straight and plumb): Lapin's curtain wall with Archicad's grid (the lines its frames stand on), a section for its boundary frames, its mullions and its transoms (each as wide and deep as Archicad's and standing as far off the panels), and its panels as thick and running as far into the frames. It becomes native when its panels and frames stand within 1 mm of Archicad's; how the members meet at a crossing is each program's own.
- **Stairs** (straight, one flight, a concrete slab under it): Lapin's concrete stair with Archicad's risers, tread, width, height and slab, clad as Archicad's: tread boards with their nosing, riser boards, the beds between them and the concrete, and a last tread at the top floor. It becomes native when its slab, its treads and its risers each stand within 1 mm of Archicad's, as many as Archicad's.
- **Zones** become rooms.
- **Railings** (straight, one segment, standing on the floor): Lapin's railing built of Archicad's parts: its top rail, handrail (beside it, on brackets) and bottom rail with their sizes and heights, the rails running past the ends as Archicad's do, posts and balusters as thick and as far apart. It becomes native when each kind of part stands within 1 mm of Archicad's, as many posts and balusters as Archicad's; the brackets are Lapin's own.
- Everything else comes in as references, with Archicad's surfaces as materials.

Where Lapin's cut order takes more out of an element than Archicad does (a roof ranked over walls takes the skins Archicad runs up into it), the element is measured against Archicad's body cut the same way, so the model counts what the two share once, in the one ranked higher.

A wall, slab, column, beam or roof that stays a reference **cuts the native elements it overlaps as its Archicad body stands**. Archicad settles where its elements meet, skin by skin by the priorities of their building materials, so its bodies never overlap: a footing that takes a wall's insulation down to it, or a slab that takes the top of a wall's brick, does the same to the native wall in Lapin, even while the footing or the slab itself is still Archicad's. Elements that may cut walls (roofs, slabs, beams, columns) are measured first, so a wall is measured as it stands among them; an element measured before something it is joined to or overlaps went back to a reference is measured again, so what the report says native is native in the received model. Objects, stairs, doors and windows cut nothing. Between native elements, Lapin cuts **by layers** with **Archicad's building-material priorities** (a receive copies them into **Manage → Project settings… → Cut order** and turns **Cut by layers** on): a slab's concrete takes a wall's foot and the wall takes the slab's screed and finish, each skin and layer as Archicad cuts it. A wall that runs on into a junction in Archicad (through the other wall, or into its corner) runs on in Lapin too, its ends read from its body at every height, and the other elements take from it what Archicad takes; when a wall it was joined to stays Archicad's, its end goes back to where its own body ends.

The elements keep **Archicad's own IFC ids** as their GlobalIds, so they are the same ids as in Archicad's IFC export. Receiving again leaves what did not change as it is, updates in place what changed (it keeps its GlobalId, and is measured again), and removes what is gone from Archicad. Each element keeps its Archicad guid, layer and ID in the **Archicad** property set, Archicad's custom properties in sets named as their groups, the IFC property sets Archicad maps to it under their IFC names, and its classification.

### The 2D drawing

With **Draw Archicad's 2D on each storey's plan** ticked, Archicad's 2D elements become Lapin's own drafting on the plan of their storey, editable as anything drawn in Lapin:

| Archicad | Lapin |
|---|---|
| Line, polyline, arc, circle, ellipse | line, polyline (its curved segments as arcs), arc, circle, ellipse |
| Fill (hatch) | a hatch of the project's nearest pattern by the fill's name (brick, concrete, insulation, earth…; a solid fill solid; otherwise 45° lines), its contour when Archicad draws one |
| Text | a text, its height on paper and its alignment kept |
| Label with a text | its text and its leader |
| Linear dimension | a dimension through its witness points |

Each keeps its **pen's colour and width** and its **line type** (the nearest of Lapin's: continuous, dashed, dotted, dash-dot). Archicad's **layers** become drafting layers of the same names, and each element keeps its Archicad layer in its properties. Splines (Tapir gives their points, not the curve Archicad draws through them), symbol labels, and radial, angle and level dimensions are left out and counted in the report. Get latest from Archicad updates the 2D in place by its Archicad guid too, and removes what was deleted.

### How cuts are drawn

A receive brings Archicad's cut drawing of walls and slabs with it, from the **pen set active for model views** in Archicad:

| Archicad | Lapin |
|---|---|
| A building material's cut fill | its material's cut hatch (**Manage → Materials → 2D graphics**, *Section*): the project's pattern nearest to the fill's name, as for 2D fills above (a pattern of the project with the fill's own name wins; a solid fill solid; an empty fill no hatch); a name that names no pattern leaves the hatch the material's name gives |
| Its foreground pen | the hatch's colour and weight |
| Its background pen | the fill colour under the hatch |
| Its fill orientation | where the hatch starts: project origin → the view, element origin → the element, fit to skin → the layer |
| A composite's outside and inside contour lines | the wall or slab type's first and last layers' cut lines (pen colour, weight, line type) |
| A composite's separator lines | the layers' separator lines (each layer takes the heavier of the separators either side of it: Lapin's layer lines are per layer, not per boundary) |
| A middle skin's end lines pen | that layer's cut line |

**Your own settings win.** A material or wall type you restyle in Lapin keeps your graphics on a later receive and on Get latest; one you never touched follows Archicad when its fill or pens change there (Get latest restyles it even when no element changed). A material your project had already styled before the first receive keeps its style. **Reset** a material (Manage → Materials) and the next receive styles it from Archicad again.

Not carried, because Tapir does not give them: the pen set of a particular view (a view map entry's own pen set: the model pen set is used), a fill's own line pattern (Lapin draws its nearest pattern by name; make a project pattern with the fill's name to match it exactly), the skins' end line types, and cover fills and the uncut lines' settings.

## Get latest from Archicad

After a receive, Lapin keeps a mark of Archicad's state with the project (in its history, never in the model or a commit). **File → Collaborate → Get latest from Archicad** asks Archicad what changed since that mark, and reads only the elements created or modified since (with a wall's doors and windows, and a door's or window's wall), removes the ones deleted in Archicad, and updates the rest in place, keeping their GlobalIds, measured by the same fidelity gate as a receive. It is one undo step. Elements that did not change are not touched. Moving a wall in Archicad usually changes the walls joined to it and the windows in it too; Lapin reads those again and leaves them as they are when nothing in them changed.

Get latest reads the whole model and compares each element instead when it cannot ask what changed: Archicad was restarted or the project closed and opened again (Archicad forgets its marks then), the model was received before this version, or the project changed here since (an undo of a receive or of an update). If the Archicad project open is not the one received (none of its elements are), it refuses and says so: open that project in Archicad, or receive this one as a copy.

While the project is linked to an Archicad model and the window is visible, the status bar asks Archicad every 10 seconds whether the model changed, without reading any element, and shows **Archicad model changed (N)** when it did (N elements created, modified or deleted). A click on it runs Get latest from Archicad. Nothing shows while Archicad is closed or busy with a dialog, nor while a receive or an update runs.

## Send to Atrium

**Archicad: Send to Atrium…** needs the project to be connected to a server, and you to be signed in to it (**File → Collaborate…**). Choose the Archicad and:

- the **IFC translator**, one of Archicad's own (the one made for previews is offered first);
- the **title** of the model (the Archicad project's name by default);
- the **folder** on the server, by default the reference models' folder;
- the **discipline**, if you want one;
- the **file name**.

Lapin has Archicad save the IFC with the translator, puts the file in the project's store on the server, makes its reference document there (a model, received) and updates the project's register of reference documents. With **Also propose the project information** (on by default), Archicad's Project Info then goes to the server as a **proposal** for the project's information: an owner applies it, in part or whole, in **Publishing → Project information** ([CDE server](cde-server.md#project-information)); nothing on the server changes until then. When Archicad says nothing the server lacks, nothing is proposed. The dialog tells each step and, at the end, where the model is. A copy of Archicad that cannot save (a demo or education copy may refuse; Archicad 29's demo did save IFC when this was tested) gives Archicad's own message, and the dialog offers the other route: receive the model, then **File → Collaborate → Save to server**.

## Library parts

**File → Import → Archicad library part…** reads one or more Archicad library parts (`.gsm`, as Archicad saves them or a maker publishes them) without Archicad, and shows what each would become in Lapin:

- a **door** or **window** becomes a door or window type of Lapin's configurator: its width (A) and height (B), its frame's width and depth, its sash's, its leaf's thickness and its glass, read from the part's parameters through the name map (below); it opens as the part's opening type says (Graphisoft's Side Hung, Top Hung, Tilt-Turn…, and the opening side), with no handle when the part has none;
- a **column** or **beam** becomes a column or beam type: of the catalogue profile the part names (IPE 300, HEA 200…), else of its sizes (a column A × B, a beam B × ZZYZX). A profile Lapin's catalogue does not have is skipped and said;
- an **object** (furniture, equipment), a macro, a label or a marker is listed with why it is not made: an object's body is drawn by its GDL 3D script, which Lapin does not run. Its elements come in with Archicad's own bodies when you receive the model from Archicad, or by IFC.

![The Archicad library parts dialog: a window, a door, a column and a beam that become Lapin types, a chair listed with why, and the window's formulas in Lapin's language](shots/archicad-library-parts.webp)

Click a part to see its formulas: the parameters its master and parameter scripts work out (`PARAMETERS clearWidth = A - 2 * gs_frame_width`), each in Lapin's formula language when it can be said safely (arithmetic, comparisons, `AND`, `OR`, `NOT`, `IF … THEN … ELSE … ENDIF`, `SIN`, `COS`, `SQRT`, `MIN`, `MAX`, `INT`, `ROUND_INT`…), else its GDL with why (it reads an Archicad global such as `WALL_THICKNESS`, asks Archicad with `REQUEST`, runs in a loop or a subroutine, or sets the parameter only under a condition). **Add library parts…** adds more; **Load into the project's types** makes every type Lapin can, in one undo step. Each type has the part's visible parameters (named as in GDL; a text with a list of values becomes a choice) with its formulas, so changing the frame's width of a window type made from a part moves its clear width as in Archicad. Hidden parameters, Archicad's attribute numbers (surfaces, pens, fills, line types) and arrays stay out, counted in the dialog.

**The name map.** A library part is its maker's: Graphisoft's frame depth is `gs_frame_thk`, another maker's may be `FrameDepth`. Lapin reads the parts through a name map, a JSON file of the names each field may have, Graphisoft's standard library built in. **Name map…** chooses a map of yours, read before Lapin's:

```json
{ "format": "lapin-archicad-name-map", "version": 1,
  "joinery": { "frameDepth": ["FrameDepth"], "frameWidth": ["FrameWidth"] },
  "windowOperations": [{ "parameter": "OpenType", "equals": "Kipp", "operation": "bottom-hung" }] }
```

Its fields: `joinery` (width, height, frameWidth, frameDepth, sashWidth, sashDepth, leafThickness, glassThickness, windowOperation, doorOperation, hand, windowHandle, doorHandle), `column` (width, depth, height, profile, diameter), `beam` (length, width, depth, profile), and rules for the opening (`windowOperations`, `doorOperations`: a parameter, `equals` or `contains`, and the configurator's operation, such as `side-left`, `tilt-turn-right`, `top-hung`, `swing-left`). Receiving from Archicad asks Tapir for the same names.

## Limits

- Open morphs (surfaces) and shells stay references, and so do railings of several segments, curved, slanted or rising along a stair, and so do stairs of several flights, with landings, winders, curves or stringers, and so do curved, polygonal and slanted curtain walls, and so do the doors and windows themselves whose parts Lapin's configurator does not make where Archicad's stand (their openings are native). See [What becomes native](#what-becomes-native).
- Curved and slanted walls with doors or windows, walls slanted differently on their two faces (Trapez), polygonal and complex-profile walls, and roofs of several levels, with holes or curved edges stay references.
- Of the 2D, splines, symbol labels, and radial, angle and level dimensions are left out (counted in the report); markers and drawings are not received.
- Hotlinked modules are flattened: their elements come in as the project's own.
- Receive, Get latest and Send to Atrium need Archicad running, on the same computer, with Tapir installed; library parts do not.
- Library parts: objects are listed, not made (Lapin does not run GDL's scripts); profiles not in Lapin's catalogue are skipped; dictionaries' defaults are not read; parts stored inside a `.pla` archive or an `.lcf` container are not read (save them as `.gsm` first).
- It is in the desktop app only.
