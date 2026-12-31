---
title: Import and export
order: 110
summary: Exchange the model as IFC, bring in DXF drawings, link files, and export 3D models for rendering and AR.
---

Everything that goes in or out is in the **File** menu, under its **Import**, **Export** and **Collaborate** submenus.

![The File menu](shots/file-menu.webp)

## IFC and Fragments

**Export IFC, Fragments or BOS…** writes the model as IFC. Every wall, floor, door and roof is a real IFC element with its layers, its type and its properties, so the file opens as a model in other BIM tools. Doors and windows say how they open: the hand of each leaf and sash, which way it swings, and the panels, the way IFC defines them, so other programs draw the same swings. Each door and window also carries its material per part (Frame, Sash, Glazing, Panel…), and every material its rendering style under its own name (see [Materials](materials.md#materials-for-rendering)); glass in an imported IFC stays see-through.

The export asks for the schema (**IFC4**, read everywhere, or **IFC4X3**), the detail (parts as elements of their own, or one body per element), the phase, and how the bodies are written. **Geometry** is a **faceted B-rep** (exact, what other programs expect most often) or **face sets**: the same faces in a much smaller file. **Simplify** writes fewer triangles where a body is a fine mesh, such as the ducts and pipes of another program's file, never further from it than the **tolerance** you type (2 mm to start with). Bodies Lapin builds itself (walls, floors, doors) keep their exact faces, and simplifying changes only the shape of a body, never its properties.

![Export IFC](shots/export-ifc.webp)

**Exact surfaces.** Tick **Exact surfaces: Studio solids as advanced B-rep on their exact surfaces** and the Studio solids Lapin knows exactly are written as *IfcAdvancedBrep* on their true surfaces instead of facets: a cylinder on a cylindrical surface, a sphere on a spherical one, a revolution on planes, cylinders, cones, spheres and tori, a smooth loft on the B-spline surface it is made of, a closed SubD on bicubic B-spline patches (its faces round the star points as its facets). Primitives, extrusions of lines and arcs (not tapered, not up to a face), revolutions, push/pull prisms, smooth lofts of three profiles or more and closed SubDs are exact; a solid with steps (fillets, shells, push/pull on it), one cut by another element, a sweep, a Follow Me or a body made from a mesh stays as its facets. Lapin checks each exact body against the one it draws, so nothing is written that the model is not. Unticked (the default), every body is written as before; IFC4 and IFC4X3 both have advanced B-reps.

**STEP** in the same dialog writes the bodies as solids for CAD programs (FreeCAD, Inventor, SolidWorks, Fusion): an AP214 file in millimetres, each element a part of its own named after it, in its colour, on its exact surfaces where Lapin knows them (as above) and on the planes of its facets otherwise. The kinds, storeys and what the 3D view hides are chosen as for IFC.

### STEP by property

Many woodworkers send STEP to their CNC programs one material and thickness at a time. With **STEP** chosen, the dialog offers:

- **Boards: each board a part of its own**: each body of a placed part (the part list's rows) a part of the file, named after its part and board, instead of each element one part with all its bodies.
- **Placed**: **as in the model** (the default: where they stand, on their exact surfaces) or **laid flat, side by side**: each board flat at the origin, its grain along X and its thickness up, in a row 50 mm apart, as a nesting program wants them (written by their facets).
- **Only**: conditions each board must hold: its **Material**, **Thickness**, **Length** and **Width** (in millimetres), **Part type**, **Grain**, **Part**, **Board** or **Assembly**, or **Another field…** of its element (a parameter, a property such as `Pset_….Name`). **Add a condition** adds one; all must hold.
- **One file per**: **Material**, **Thickness**, **Part type**, **Assembly** or another field typed: a file for each combination of their values, named after them (`House_Oak_18.step`, `House_MDF_8.step`), with names any system accepts. On the desktop you choose a folder and the files go into it; in a browser they come as one zip.

Nothing of this chosen, the STEP export is as it always was. Grain and part types are set as [Grain, part type and the part list](studio-parts.md#grain-part-type-and-the-part-list) shows.

![STEP by property: each board laid flat, only the 18 mm boards, one file per material](shots/export-step-boards.webp)

Beams, columns and steel members are written by their parametric profile, named, with its mechanical values ([Profile libraries](profiles.md)).

**Import IFC…** reads another program's IFC. Before anything comes in, Lapin reads the file and shows what it holds: its elements by discipline (architecture, structure, MEP, furniture and equipment, site), each discipline by kind with how many there are, and its storeys with how many elements stand on each. Untick what you do not need, for example MEP and furniture when you work on the structure, or keep only the storeys you work on. **How** brings the elements recognised as Lapin elements, all of them as references, or linked. While the file is read and imported, Lapin shows what it is doing and how far along it is; a large file takes a while.

![Import IFC](shots/import-ifc.webp)

Some files carry 2D besides their model: plan symbols, footprints, hatches and texts drawn for an element, or elements drawn only in 2D (lines, texts, symbols with no body). When a file has them, the dialog counts them under **Drawn in 2D**. Untick **the elements' own 2D** and a plan draws those elements by their cut, as it does Lapin's; untick **elements drawn only in 2D** and they stay out. Both come in unless you untick them.

![Drawn in 2D](shots/import-ifc-2d.webp)

**Clean-up and optimisation** holds the import's rules, the same for any file, kept as your own for the next import. **Keep a repeated body once** (on unless you untick it) keeps a body the file repeats under other names (a bolt, a flange, a support) once, its elements sharing it, nothing lost. The others leave out, when ticked, what another program brought along: **flat bodies** (texts, lines and hatches turned into triangles), **elements further from the rest** than the distance you type (a drawing's texts, a title block), **duplicates** in the same place, and **ports and openings written as objects**. **Simplify meshes** writes fewer triangles within the tolerance you type; **read numbers written as text** turns `DoubleLength:0,01` into 0.01 m and `1.15395 kg` into a mass (a whole number alone, a code, stays text). Under **What to bring**, **Property sets** lists the file's sets with how many elements carry each; the **technical** ones (Navisworks' transform, internal ids, geometry statistics) are left out unless you tick them. The import's message says what each rule did.

![Clean-up and optimisation](shots/import-ifc-rules.webp)

What the file places comes in as one group named after it, which you can open and clear up, or bring in loose by unticking **As one group** (see [Groups and clearing up](groups.md)).

**Storeys.** An import's storeys are the file's: they replace your project's. Each storey of the file comes in with its name, its GlobalId and its level as the file gives it, read in the file's unit (millimetres or metres). A storey of your project at the level of one of the file's (within 5 cm) is merged into it: its elements stay where they are, and its views, its plan and what is drafted on it go to the file's storey, which keeps the file's name. A storey of yours at none of the file's levels is removed when it holds nothing (no element, nothing drafted on its plan), its views going to the file's nearest storey; one that holds something stays, and the import's message says which. A new project's Foundations, Ground floor and First floor thus give way to the file's own. All of it is one undo step with the import. A link keeps its storeys to itself and changes none of yours. When the import is done, the 3D view frames the model, unless you moved the camera while it came in.

**Everything editable**, a choice of **How**, goes further than recognition: whatever stays a reference becomes a Studio solid of its own triangles, the same element with its class, properties, storey and group, which takes push/pull, fillets and booleans at once (see [Studio](studio.md)). A body of more than 5,000 triangles, such as a finely meshed pump or fitting, stays a reference, and the import's message says how many and why. **Import Fragments…** has the same **How**: a Fragments file holds only triangles, yet its walls (with their doors and windows), slabs and columns are recognised from them as Lapin elements, the rest kept as references or, with **Everything editable**, made Studio solids. An IFC file's elements that recognition could not read from the file (a wall with its openings cut into its body) are tried from their triangles too. **Import mesh** asks **As: editable**. References brought in before are converted with Modify → **Convert to native** (NV): recognised where they can be, the rest made Studio solids, a selected group being its members. A reference brought in before is made editable one at a time with Studio → **Make Studio solid**, which keeps it in its group and on its storey.

Lapin recognises the walls, floors, columns, beams, footings, doors and windows and turns them into Lapin elements you can edit. Whatever it cannot recognise comes in as a reference, drawn as the file gives it: its shape cannot be edited, but it moves, turns, mirrors, is copied and arrayed like any element. An element becomes a Lapin element only when it is the file's own: Lapin measures each one it recognises against the body the file gives it, and one that differs by more than 1 mm or 0.5 % of its volume (a column whose top the file slopes, a wall end the file notches, which a Lapin element would square), or whose shape stands more than 1 mm off the file's anywhere (a face leaning the other way, a step or a recess in another place, with the same volume and outline), comes in as the reference it was; the import's message says how many, and why. Doors and windows come in opening the way the file says: their hand, the side they open to and, for windows, how each panel opens. A pair of doors (IFC's DOUBLE_DOOR_… operations, or two leaves side by side) comes in with its two leaves meeting and no mullion between them, since an IFC door has none; a leaf beside a fixed pane keeps its mullion. A floor keeps the openings the file cuts through it: a void that goes vertically through its whole depth (a stair shaft, a lift hole) comes in as an opening of the floor, under the file's GlobalId and name, so a floor with a hole is a floor you edit, export and measure with its hole, and Export IFC writes the opening back under the same GlobalId. Other openings cannot come with the floor: a recess, a sloped or clipped void, a void one contour cannot describe or whose shape Lapin reads only in part, a voiding feature or a standard-case opening (IfcVoidingFeature, IfcOpeningStandardCase), and an opening with a door or window in it. A floor that has openings of both kinds stays a reference, with all its openings and what fills them. A floor whose only openings are of the second kind is judged by the check alone: it stays a reference when it differs from the file by more than 1 mm or 0.5 % of its volume, and otherwise comes in without those openings and without the doors or windows in them. A flat roof from another program comes in as a Lapin roof when its IfcRoof is made of two or more slabs stacked one on the other, or of one body with a layer set: the top slab (or layer) is its covering, with its material and thickness, the ones under it its deck, of the thickest one's material; the outline is the deck's, with no overhang, at the deck's underside. A sloped roof, or a roof of one slab without layers, stays as it came. A round footing deeper than it is wide (a drilled pier, as Revit exports its Structural Foundations) comes in as a Lapin pile where the file has it; a round one wider than it is deep stays a reference. A round column or pile the file gives as flat facets (Revit's 32) becomes Lapin's circle, which Lapin draws of its own chords: the check lets the two stand as far apart in plan as two facetings of one circle do (about 1.5 mm for a 600 mm pier), as it does for a curved wall, and no further. Recognised elements get only what the file has: no lintels, window boards, thresholds or reveals of Lapin's own, and each opening the size the file gives it; switch them on in the element's types if you want them.

Finishes another program exported as walls of their own (a 2.5 cm render on a facade, a plaster inside) become a layer of the wall they cover, when they lie against its face, as high as it and along it: the wall gets a type with that layer (*Masonry 350 + Lime render*), its own layers where they were, and the import's message says how many. A finish that stands off its wall, or covers only part of it, stays a thin wall. A column the file gives as a body cut at its top by a slope (under a sloping beam or roof) comes in as a column of its section, up to its highest point. A wall another program modelled as separate solids, one per layer (SketchUp's usual way), stays as those solids, references or Studio solids; select them and choose **Architecture → Wall from solids** (<kbd>WFS</kbd>) to make one layered wall of them, its openings and doors and windows with it (see [A layered wall from solids](walls.md#a-layered-wall-from-solids)). The import never does it by itself.

**Map imported types** (Manage) lists the types an import made (wall, floor, door, window, column, beam and footing types), each with its file and how many elements it has. Choose one of the project's own types of the same kind under **Becomes** and press **Map**: its elements take the project's type, a wall keeping its core where it was, and the imported type goes. With **Remember** ticked, a later import of a type of that kind and name takes the project's at once, and its message says so. The remembered choices are listed in the dialog, each with **Forget**.

![Map imported types](shots/map-types.webp)

The file's spaces (from Revit, ArchiCAD and others) come in as Lapin rooms, each on its own level, with their outline, number, name, height, function, department and floor finish: see [Rooms](rooms.md#rooms-from-an-ifc-file). Everything an imported element had in the file (its property sets and quantities) is kept and shown under **IFC properties** in its properties. A reference leaves **Export IFC…** as it came in: with the same GlobalId, class and attributes (description, tag, predefined type), its property sets and quantities with every value typed as the file had it, and its type, material, ports, connections and system, each with its GlobalId. Bring only the MEP of a file and export it, and the new file carries it whole.

**Import Fragments…** opens the same panel for a That Open `.frag` file: its elements by discipline and kind, its storeys, and **As one group**. A file exported from this very project brings nothing new when imported back into it: its elements are already here.

![Import Fragments](shots/import-frag.webp)

**Import Fragments…** brings a `.frag` file in: every item with geometry becomes a reference drawn from its body, in the class the file names, on the storey the file puts it (the file's storeys replace yours: see **Storeys** above), with the file's attributes under **IFC properties**. Items with the same body (the same shape, placed in many places) share it. Importing the same file again updates what it brought before. What is recognised from its triangles is up to **How**, as above. Its property and quantity sets, its type and its materials come in with the attributes; glass stays see-through; a file made by That Open's own converter lands where its IFC would, and its faces with holes (a wall around its window) keep them.

**Export IFC, Fragments or BOS…** writes the model as IFC, as Fragments or as BIM Open Schema, chosen as an import is: the elements by discipline and kind, the storeys, the phase, and only what the 3D view shows. IFC goes out in IFC4 or IFC4X3, a layered element's parts under it or one body each; Fragments from the project base point, the internal origin or the survey point. A Fragments file carries what an IFC viewer shows: each element's type, its quantities, your parameters, its materials and the map coordinates, as That Open's converter writes them. A project tied to the map (a survey point, or the base point's latitude and longitude in **Manage → Location**) goes out georeferenced: IFC writes IfcMapConversion and IfcProjectedCRS (EPSG:3844…) and the site's latitude and longitude, so a GIS program places the model where it is (see [Real coordinates](site.md#real-coordinates)).

**Storeys.** The **Storeys** list shows every storey of the project with how many elements stand on it, the empty ones too (a *Foundations* storey with nothing on it yet). An empty storey starts unticked. A storey you untick is not written to the IFC at all, nor anything on it: its elements, its rooms and areas, the doors and windows of its walls. The grids go on the lowest storey written. Some programs make a floor of every storey in the file (CYPECAD MEP makes a floor group of each), so an empty storey left unticked does not show up there. Tick it to write it anyway.

Your parameters keep their IFC types in any property set, a standard one or your own: yes or no as *IfcBoolean*, a length as *IfcLengthMeasure* in metres, an area as *IfcAreaMeasure*, an angle as *IfcPlaneAngleMeasure* in radians (the file's angle unit; Lapin shows degrees), a number as *IfcReal*, a text as a label or text. A type's parameters go on the type, which IFC readers pass on to its elements; a type's instance defaults go on each element instead (see [Walls](walls.md)). An element with phases gets its *Status* in its common set (*Pset_WallCommon* and the others): NEW, EXISTING (created in an existing phase, or before the phase exported), DEMOLISH or TEMPORARY (built and struck in one phase); a *Status* you set yourself wins.

Some programs read only the element and not its type (CYPECAD MEP takes a wall without *IsExternal* on the wall itself for part of the outer envelope). For them, tick **Type properties: Also write type properties on each occurrence** in **Export IFC, Fragments or BOS…**: every property of a type (*Pset_WallCommon.IsExternal*, your own sets, *Lapin_Parameters*) is then written on each of its elements too, in the set of the same name, and a value the element has of its own wins over its type's. The type keeps its sets as before. Unticked (the default), the file is as it always was.

**Floors of parts.** A beam-and-block floor (and a timber or CLT one) is written as an IfcSlab over its parts: the joists, the blocks and the concrete each have a body, the slab none, and some programs (CYPECAD MEP is one) then skip the floor. Tick **Floors of parts: also a plain body: the outline extruded by the floor's depth** in **Export IFC, Fragments or BOS…** (with **Parts: grouped under their element**) and the slab also gets a body of its own, its outline (its arcs and holes too) extruded from its underside by its whole depth (a SweptSolid), its parts kept as they are. Lapin's own import reads the parts and leaves that body. Unticked (the default), the file is as it always was.

**Floors of parts: edge beams.** With **Floors of parts** ticked, a second tick appears: **Edge beams: the plain body covers the floor's edge beams (it overlaps them)**. Beams drawn round a floor, outside its outline (edge beams round a beam-and-block floor, so the joists' ends do not run into the walls), are separate IfcBeams, and the floor's plain body ends at their inner faces, so a program that takes the floor by its plain body (CYPECAD MEP) shows it smaller than it is. Ticked, the plain body reaches the beams' outer faces: a beam counts when its body stands outside the floor with a side face on one of the floor's straight edges (within 5 mm, along it for 5 cm or more) and at least half the floor's depth in its height. The plain body then overlaps those beams in the file; the floor's parts, the beams, the floor's and the beams' quantities (Qto_SlabBaseQuantities, Qto_BeamBaseQuantities) and the model stay as they are, and the export's notes say how many floors were grown. Unticked (the default), the plain body is the floor's own outline.

**Owner history.** Tick **Owner history: write IfcOwnerHistory (Lapin and its version)** and the file gets one IfcOwnerHistory that every object, type, relationship and property set refers to: the owning user is **Drawn by** and **Designer** from **Manage → Project information…** (empty names when they are not filled in), the application Lapin with its version, and the time of the export; the GlobalIds stay the same. IFC4 leaves the owner history optional, so Lapin writes none by default, but some programs need it: CYPECAD MEP 2027.a closes on a file with spaces that has none. The choice is kept with the project: the next export starts ticked, and saving the project keeps it. Unticked (the default), the file is as it always was.

**What an unticked yes or no writes.** A yes-or-no parameter added in the properties or in a type starts unticked, and unticked is a value: the export writes it as *IfcBoolean* `.F.` (false), ticked as `.T.` (true). It is the same for a type and for an element: a type's parameter is written `.F.` on the type (and on its elements too when **Also write type properties on each occurrence** is ticked), an element's on the element, and a type's instance default on each element. Only a parameter with no value at all writes nothing, such as one a script set without a value or a formula that gives none. To leave *IsExternal* unsaid, remove the parameter (its ×) rather than untick it.

With **Parts** set to **grouped under their element**, a wall whose layers are cut by a lintel, a zone or a ring beam goes out as a wall over its parts (*IfcBuildingElementPart*, *IfcBeam* LINTEL), and the wall keeps a body of its own as well, made of its parts' faces, so programs that colour or measure the wall itself find it whole. Its quantities are written once, and Lapin reads such a file back without anything twice: its walls are rebuilt, or, as references, taken from their parts.

A lintel goes out with its own quantities: its *Qto_BeamBaseQuantities* (length, cross-section area, net volume) is on the lintel's *IfcBeam*, not on the wall (a lintel of several pieces gives each piece its share of the volume). A lintel made of a beam type is of that type (*IfcBeamType* LINTEL). Tick **Lintels: Lintels as their own beams** in **Export IFC, Fragments or BOS…** for programs that want every lintel typed and on its own: a lintel of no beam type is then of a generic *IfcBeamType* LINTEL named by the lintel and its material (such as *Lintel (precast) · Reinforced concrete*), and with **Parts** set to **one body each** the lintels still go out as *IfcBeam* LINTEL under their wall, with their quantities, the wall's body being the rest. Unticked (the default), the file is as before: in one body each, the lintel is in the wall's body and its quantities on the wall. Lapin reads either back with the lintel on its wall, and makes no beam type of the generic one.

**Doors and windows: their types and the mirrored ones.** A door's or window's type parameters (your own sets, such as a catalogue code, and the standard ones) go on its *IfcDoorType* or *IfcWindowType*, and on each door or window too with **Also write type properties on each occurrence**. A door flipped on one axis is, by default, an occurrence of its type's mirror image, a type of its own named *… (mirrored)* with the same parameters, which Lapin reads back as the type itself. Tick **Mirrored doors and windows: Mirrored doors keep the same type (the hand only in OperationType)** and a flipped door or window is an occurrence of its own type instead: its hand is said only by its own *OperationType* (SINGLE_SWING_RIGHT) and panels. Lapin reads both files back the same, the door flipped.

A reference keeps the openings its file cut into it, with the doors and windows filling them: **Export IFC, Fragments or BOS…** writes them back with the file's GlobalIds, and a reference moved, turned, mirrored or copied takes its doors and windows with it (a copy gets openings of its own, filled by copies of them). Deleting a reference deletes the doors and windows in it, as with a Lapin wall; a door deleted on its own, or moved away, leaves the opening empty.

**Spaces.** Some programs fail on the extruded profile an IfcSpace is written with (CYPECAD MEP is one). Tick **Spaces: export as faceted B-rep (instead of SweptSolid)** in **Export IFC, Fragments or BOS…** and each space is written as a faceted B-rep of its own geometry instead. Unticked (the default), the file is as it always was.

**Spaces.** Some programs fail on the extruded profile an IfcSpace is written with (CYPECAD MEP is one). Tick **Spaces: export as faceted B-rep (instead of SweptSolid)** in **Export IFC, Fragments or BOS…** and each space is written as a faceted B-rep of its own geometry instead. Unticked (the default), the file is as it always was.

**Roofs: one slab per slope.** A sloped roof's covering is written as one IfcSlab ROOF holding all its slopes. Some programs fit one plane to each slab (CYPECAD MEP is one), so a gable roof comes in as a mono-pitch. Tick **Roofs: one slab per slope** in **Export IFC, Fragments or BOS…** and the covering (and the deck of a roof without framing, and your own layers) is written as one IfcSlab ROOF per slope, each a part of the IfcRoof, with a GlobalId that stays the same from one export to the next; the timber, gutters, downpipes and snow guards are written as before, and the roof is written over its slopes even with **one body each**. A barrel vault stays one curved slab. Unticked (the default), the file is as it always was. Lapin reads such a file back as the one roof.

On the desktop, **Bonsai drawing styles** (in **Export IFC, Fragments or BOS…**) writes beside the IFC a stylesheet (`name.css`) and its hatches (`name-patterns.svg`) for Bonsai (BlenderBIM), whose drawings are styled by CSS: each material's cut hatch, fill and elevation hatch, the cut and seen lines of your object styles and the text of your drafting standards. The IFC names both files, so a drawing you create in Bonsai from it takes them.

![Export IFC, Fragments or BOS](shots/export-exchange.webp)

### Export selected objects (WBLOCK)

Only part of the model, for a consultant or another program: select the objects, then type **WBLOCK** on the command line, or choose **File → Export → Export selected objects…** (also in the right-click menu of a selection). Both ask the same and write the same file.

- **On the command line**: *Export format [IFC/DXF] <IFC>*: Enter takes IFC, `DXF` (or `D`) takes DXF. Then *File name or path <…>* shows the file suggested: Enter writes it, a name typed goes in the same folder, a whole path goes there.
- **In the dialog**: the format, the file's name and its folder (**Browse…**), and how many objects are selected. For IFC, **Options** shows the same options as **Export IFC, Fragments or BOS…** (schema, parts, geometry, type properties, mirrored doors and windows, lintels, load-bearing, spaces, roofs one slab per slope, floors of parts and their edge beams, owner history, exact surfaces, simplify), so part of the model goes out with the same settings as the whole of it. Bonsai's drawing styles and the structural analysis view belong to the whole project's file and are not offered.

Both dialogs start from the options you used last in this session, and owner history from the project's setting; the command line's WBLOCK takes those same options.

![Export selected objects](shots/export-selection.webp)

The file is named after the project, `House_Export_001.ifc`, the number one past the exports already in the folder (IFC and DXF counted together), in the project's own folder. A project not saved yet asks for a folder first (type one, or `B` for the folder dialog). A file of that name already there is never replaced unasked: the command line asks *File exists. Overwrite? [Yes/No] <No>* (Enter or `N` asks for the name again, `Y` writes over it), the dialog asks you to confirm. In the browser the file is downloaded under the name you give.

What goes with the selection: a group's members; a wall's doors and windows (its openings always cut it); a curtain wall's or a part's own pieces. A door or window selected without its wall goes alone, without the opening (the opening is the wall's), and Lapin says so.

- **IFC** keeps what the whole project's export writes, for those elements only: their classes and GlobalIds, their types, property sets, quantities, materials and layer sets, their classifications, under the project, site and building, on the storeys they stand on (the other storeys are left out). Grids (unless selected), the work schedule and the estimate stay in the project. Opened in Lapin or another program, the elements keep their GlobalIds.
- **DXF** keeps the geometry: each body as 3D faces, in millimetres from the internal origin, z up, on a layer per IFC class (`IfcWall`, `IfcDoor`…), in its parts' colours. Drafted lines are not part of it: a plan's **DXF** button exports the drawing.

The project does not change: there is nothing to undo.

### BIM Open Schema

[BIM Open Schema](https://github.com/ara3d/bim-open-schema) (`.bos`) is an open format by Ara 3D: a zip of Apache Parquet tables (entities, their parameters and relations, and the triangles placed by instances), easy to query with data tools such as DuckDB, pandas or Power BI, and read by Ara 3D's web viewers.

**Import BIM Open Schema…** opens the same panel as an IFC or Fragments import: the elements by discipline and kind, the storeys, **How** and **As one group**. Every element with visible geometry becomes a reference drawn from its body, in the IFC class its category names (a Revit category such as *Walls* or *Doors* is read as its IFC class), on its storey (the one it is contained in, or for a file from Revit its level), the file's storeys replacing yours (see **Storeys** above). Its parameters come in as property sets (its IFC attributes under **Attributes**, its type and materials with them); elements that share a shape share one body; glass stays see-through. Spaces and whatever else the file marks hidden are left out. Importing the same file again updates what it brought before.

![Import BIM Open Schema](shots/import-bos.webp)

![The imported house in 3D](shots/import-bos-3d.webp)

**Export IFC, Fragments or BOS…** with **BIM Open Schema** ticked writes the model as Ara 3D's IFC converter writes a file: the project, site, building and storeys, each element under its IFC class with its GlobalId, type, materials, IFC attributes, property and quantity sets and your parameters, contained in its storey; its triangles in tenths of a millimetre, a shape used many times (a column type, a window) stored once. Openings go out as the converter writes them: an opening element for each door, window and bare opening, cutting its wall and filled by its door or window, with its sizes. Its body is hidden in viewers but kept for clash tools. Point clouds are not part of the format and stay out.

### SDNF (steel detailing)

SDNF, the Steel Detailing Neutral File, is the text format steel detailing programs exchange a structure in (Tekla Structures, Advance Steel, SDS2, ProStructures, E3D): each member a line with its profile, its grade, the point of its section the line runs through and its turn; plates; grids. Lapin writes version 3.0 and reads 3.0 and 2.0, in editions with the steel module.

**Export IFC, Fragments or BOS…** with **SDNF** ticked writes the columns and beams (of any material) and the steel members of the storeys and kinds chosen, the plates of their steel connections and the grids, in millimetres. Each member keeps its profile's name (IPE 300, HEA 240, a profile of your own library), its grade and a number tied to its id, so the file can come back. Curved beams go as curved members, and the holes of plates and members as holes, the connections' bolt and anchor holes among them.

![Export SDNF](shots/export-sdnf.webp)

**Import SDNF…** brings a file in as Lapin's own elements, in one step you can undo: an upright column as a column, a level beam as a beam, anything else (a brace, a rafter, a sloping member) as a steel member, each on its storey, its profile taken from your project's profiles and Lapin's library; its plates and grids come in too. A profile no library has (W12X50, when you have no AISC table) keeps its name on a placeholder section and is listed, until you give its type a profile. Importing a file Lapin wrote, or the same file again after the detailer changed it, updates the elements it came from instead of adding new ones. A level curved member comes in as a curved beam (one arching in another plane is left out and said); holes are cut in the plates and members they go through, and replaced, not doubled, when the file comes again. SDNF carries no bolts, so only their holes come; end releases and loads are not brought in.

![The hall read back from SDNF](shots/import-sdnf-3d.webp)

While a file comes in, a window shows what Lapin is doing (reading the file, bringing the members in, the plates, the holes, building the model), how far it is and the time so far; **Cancel** (or <kbd>Esc</kbd>) stops it while it reads the file and makes the elements, and nothing of the file is kept. In the browser **Cancel** stops the engine itself, which cannot be reached while it works, and starts it again with your project as it was before the import (from the recovery journal Lapin keeps of every edit); it takes a few seconds, and the window says so meanwhile. A frame of ten thousand members takes well under a minute. When it ends, the **SDNF import** window is its protocol: what came in, the **sections in the file** (each profile as the file names it, most used first, with how many members have it, how many came in, their total length and grades, a profile no library knows marked with ?, then the plates by thickness: so you see at a glance that the file is HEA300 ×100 and IPE400 ×200, or that half its members have a misnamed profile), each packet of the file with how many items it holds and how many were imported, what was left out and why (a member shorter than a millimetre, one in the file twice, a curved member Lapin cannot make, a recess, a hole naming no plate), each with its number and its line in the file, what was changed, the profiles no library has, the notes and the time. ![The SDNF import's protocol](shots/import-sdnf-report.webp)

**Copy** puts the protocol on the clipboard as text and **Save…** writes it to a file, to send to whoever made the SDNF. A file Lapin cannot read is not imported at all: the window says why and where, for example *Line 1234, packet 10, member 57 of 3000: its start's x is „12,5”, not a number*.

## JG Structures (structural analysis)

**Export JG Structures (JSON)…** writes the project's analytical model in the exchange file of JG Structures, a structural analysis program: a JSON file after its contract (version 1.0.0). Lapin derives the model from what you drew. Columns, beams and steel members become frames on their axes; load-bearing walls (Pset_WallCommon.LoadBearing on the wall or its type; a wall that says nothing when it is of masonry or concrete with a core of 10 cm or more) and floors become shells on the middle of their core layer, finishes left out. They share their nodes: a beam that carries a floor lies in the floor's mid-plane, column and wall ends meet the beam or floor at their head and foot, a floor's corners move onto the columns and walls under them, and a floor is split along the beams that cross it. The feet of columns and walls on a footing are fixed; a steel column base is pinned or fixed as its connection says.

Choose the storeys, the kinds of members and the units: the contract's centimetres and kilogram-force, or SI (metres and kilonewtons). Materials take their values from their data (Manage → Materials → Data: Young's modulus E in MPa, or Pset_MaterialMechanical in pascals) or from the strength class in their name, C25/30 or S355, by the Eurocodes (a steel whose name gives no grade takes E = 210 000 MPa, the same for every structural steel, but no yield strength fy until you give it); a section's area, inertias, moduli and torsion constant are worked out from its geometry. What Lapin does not know stays empty (null) in the file, never zero. Before you export, the report counts what goes in, checks the file against the contract's rules and lists what an analysis still needs: a material without a class, a column that stands on nothing.

Where members do not meet on their axes (a purlin on a rafter, a rail on a column, a brace on its gusset plate, rafters on a wall plate), Lapin puts the node on the supporting member and keeps the distance as the member's end offset, so the secondary steel of a hall is connected too. Walls keep their doors, windows and openings, and floors their openings: since the contract's shells have no holes, they are cut into pieces round them, and an L-shaped floor into convex pieces along the beams under it. A wall under a roof rises to it, and the roof is exported too: its deck as shells, or the rafters, purlins and wall plates of a timber roof as frames of its timber class (C24 by EN 338). Angles and other unsymmetric sections are given about their principal axes. **Feet on footings** sets how the feet of columns and walls on a footing are held: fixed (the default) or pinned. A steel column base keeps its own connection.

![Export JG Structures](shots/export-jg.webp)

## Energy model (OpenStudio, EnergyPlus)

**File → Export → Energy model…** writes the project's rooms as a thermal model for energy simulation: **gbXML** (version 0.37, what OpenStudio, and most energy tools, import) or an **EnergyPlus IDF** with the geometry and the constructions. Lapin writes the files itself, after their public specifications; EnergyPlus and OpenStudio are programs you install, and you add the schedules, loads, systems and the weather file there.

Each room becomes a space, from its floor up to the floor of the room above it (or its own height under a roof). Lapin works out its boundaries the way energy tools want them (second-level space boundaries): each wall, floor and roof is split where what is on the other side changes. A wall face with another room behind it is one interior surface the two rooms share; with nothing behind it, an exterior wall (a wall whose thermal case is *against the ground* is an underground wall); two rooms on a room separation line share an open side. The floor shared with a room below is one interior floor; the rest of a floor lies on the ground (on the lowest rooms, or on a base slab) or over outside air, and the rest of the top is a roof. Every polygon runs counter-clockwise seen from outside its room, so its normal points out. Windows and doors go on the wall surface they are in, at their hole's size.

The constructions come from the layers of the wall, floor or roof the surface lies on, from outside to inside: the outside is the side away from the room, or the other room. Each layer takes its material's thermal conductivity λ (as in the Thermal section of the properties), its density ρ and specific heat c from the material's data (Pset_MaterialCommon.MassDensity, Pset_MaterialThermal.SpecificHeatCapacity), and its resistance R. Where a material has none, Lapin's indicative values by its name stand in and are marked (typical values after EN ISO 10456, not normative); an unventilated air layer takes its R from EN ISO 6946. Each construction carries its U-value with the surface resistances of its case. Windows take the U-value and g-value from their data (Door and window data); without them, Lapin's indicative 1.3 W/m²K and 0.6 are written and said. A door's U-value (indicative 2.0 W/m²K) becomes one layer of that resistance.

Before you export, the check counts the spaces, surfaces, openings and constructions and lists what to put right first: rooms that are not closed, surfaces without materials (a wall with no layers, a room with no floor under it or nothing over it), layers with no λ (their U-value is not given; the IDF leaves their conductivity empty), materials without density or specific heat (written as layers without thermal mass) and the indicative values used. Choose the storeys to export and the format.

![Export energy model](shots/export-energy.webp)

What is not exported yet: curved walls are followed by their room's chords, curtain walls are written as opaque walls, a floor or roof with an island is written whole, and a pitched roof over a room is written as a flat roof at the room's top with the roof's build-up.

## Optimize an IFC file

**Optimize IFC…** (in File, or on the start screen: no project needs to be open) makes a lighter copy of one or more IFC files without changing what they say. The copy keeps every GlobalId, name, property set, quantity, type, material and relationship exactly as the file wrote them, and its header too; nothing of Lapin's is added. Only the geometry changes: meshes (face sets, faceted B-reps of plain faces) are cleaned (duplicate vertices welded, degenerate and repeated triangles and unused coordinates dropped) and simplified, never further from the original than the **Precision** (Fast 5 mm, Balanced 1 mm, Precise 0.1 mm, or your own), measured both ways; identical bodies are written once and shared by their products; and what nothing references (unused points, styles, empty representations) goes. Extrusions, booleans and other exact bodies stay as they are. Rounding the coordinates, B-reps written as face sets (IFC4 and IFC4X3 only) and a zipped `.ifczip` are there when you want them.

![Optimize IFC](shots/optimize-ifc.webp)

The copy is written next to the original, or in a folder you choose, under the original's name with an **Ending** (`.optimized` to start with): `house.ifc` gives `house.optimized.ifc`. The original is never written, and when the copy is already there Lapin asks before replacing it. For each file the report gives the size, entities and triangles before and after, the bodies shared, the orphans removed, the largest deviation measured and the time taken; **Open folder** shows the copy and **Open in Lapin** opens it in another window. In the browser the copy is downloaded. A file already in the project keeps its way back: **Optimize the source file…** on an imported IFC's group (in its properties) or on a link (Manage → Links) does the same to the file it came from, while that file is still on disk.

![The report](shots/optimize-ifc-report.webp)

## DXF and DWG

**Import DXF or DWG…** brings a CAD drawing into the view in front, with its layers, hatches, texts and dimensions. It comes in as drafting you can snap to and edit. A DXF is read as text (a binary DXF: save it again as text). While the dialog reads a big file it counts the seconds; a file it cannot read (a binary DXF, a DWG of a version Lapin does not read, a drawing whose blocks unfold into more than 2,000,000 entities) is named in the dialog with the reason. A PDF or an image comes in to trace over with **File → Import → Import PDF or image…** or **Draft → PDF or image**: a vector PDF's lines as drafting at the scale it was drawn to, its pictures and any PNG or JPEG as see-through images (see [Drafting](drafting.md)). Into a plan, **Placed: by the map's coordinates** lays a drawing in real coordinates (a cadastral plan in Stereo 70) where the map puts it (see [Site](site.md)); a DXF names no coordinate system, so **Import** first asks which one its coordinates are in, offering the project's own (see [Site](site.md), *The file's coordinate system, said before it comes in*). **Units** says what the file's $INSUNITS says (*the file says mm*), or that it says nothing (*unitless: guessed mm*, from the drawing's size), or that its size reads otherwise (*the file says mm, its size reads as m*); choose another unit before importing if it is wrong. **Size** below it gives the drawing's size in metres in the units chosen, so a plan that would come in a kilometre wide shows before you import it. Left as the file says, the import is the same as it always was. **Text size** says how the drawing's texts follow the view's scale: **as in the file** keeps an annotative text (AutoCAD's and BricsCAD's) on the paper, with the same printed height at any scale, and puts the others in the model, growing and shrinking with the drawing when the scale changes, as the CAD program draws them; **all in the model** or **all on the paper (annotative)** takes every text one way. A text's **Size** in its properties changes it afterwards (see [Drafting](drafting.md)).

![The Import DXF dialog: Units says what the file's $INSUNITS says, and Size the drawing's size in the units chosen](shots/dxf-import-units.webp)

**A DWG** goes through the same dialog, with the same options, and comes in exactly as the same drawing saved as DXF would. Lapin reads DWG files saved by AutoCAD 2004 to 2018 (the DWG 2004, 2010, 2013 and 2018 formats, which the newer AutoCAD versions still write, and which BricsCAD, DraftSight and the other CAD programs save too): their layers and line types, lines, circles, arcs, polylines with their arcs, texts and multiline texts, points and blocks with their inserts. The dialog's **File** row names the format (*DWG 2018 (AC1032)*). What a DWG holds that is not read yet (hatches, dimensions, ellipses, splines, attributes, old-style polylines, leaders) is listed under the layers, and **Not brought in** counts it: for those, save the drawing as DXF in your CAD program (**Save As → DXF**) and import that, which brings them. A DWG saved in another version (R14, 2000 or 2007) is refused with its version named: save it as DWG 2010 or later, or as DXF. **File → Import → Link DXF or DWG…** links a DWG as it links a DXF.

![Import DWG: the File row names the DWG format, the options are the DXF import's](shots/dwg-import.webp)

A DXF's 3D surfaces come into the model, not the drawing: its **3D faces** (3DFACE), its polyface and polygon meshes and its MESH entities. The dialog counts them (**3D surfaces: 3D faces: N, Meshes: N**) and brings them **into the model** unless you untick it. The 3D faces of a layer become one element named after the layer (a terrain of 100,000 faces is one), each mesh an element of its own while there are a few hundred, all on the level of the plan you import into, in their layer's colour. Select, move, hide or schedule them like any imported mesh, see them in 3D and in the plans, and turn one into an editable solid with **Studio → Make Studio solid**. They stand at the heights the file gives them, placed by the same units, origin, rotation and scale as the drawing. 3D solids (3DSOLID, BODY, REGION) are not read: the import says how many it left out; save them as meshes in your CAD program (MESHSMOOTH, or export to OBJ or STL and use **File → Import mesh (OBJ, STL, glTF, PLY, DAE)…**).

Surfaces inside blocks stand at the height of the block's insert and follow its Z scale (a negative one mirrors them in height). With **Blocks → keep as symbols**, the surfaces inside the blocks are left out: a symbol is a 2D drawing.

**A terrain from 3D faces.** Where the edition has the site tools, the 3D surfaces row offers **Model reference (proxy)** (the default, as above) or **Terrain**. With **Terrain**, each layer's 3D faces and meshes become a terrain named after the layer, in the same undo step as the drawing, so its contours, platforms and cut and fill work as on any terrain (see [Site](site.md)). When the faces are a ground's surface (none stands vertical, none lies over another, one height at each point in plan), they are the terrain's triangles as the file has them, holes and a concave edge kept. Otherwise the terrain is triangulated from their corners, a point met at several heights taking the highest, and the import says why for that layer. A terrain already in the project is left as it was: the new one stands beside it, on the same datum. A linked DXF always brings its surfaces as model references.

**A DXF Lapin wrote.** The import dialog recognises a file exported by Lapin (see [DXF export profiles](#dxf-export-profiles)) and says so under **Made by Lapin**: the profile and layer map it was written with (or, from another program, the map whose layers it holds), how many of this project's elements it holds by their GlobalIds, how many are another project's, and which of its blocks match the project's door, window or furniture types. Its layer map read backwards fills **Convert layers…** (`IfcWall` or `Walls` or `A-WALL` to walls, `IfcSlab` to floors, columns, beams, roofs, stairs, railings, rooms), which is ticked to open after the import: check the proposals there before converting. Nothing in the model changes by itself: the elements found by GlobalId are only reported, and each drafted line the import makes keeps the GlobalId of the element it was drawn for (`dxfGuid`, in its properties' data).

![Import DXF with a file Lapin wrote: its profile, its elements, the conversions proposed](shots/dxf-import-lapin.webp)

A DXF's blocks can come in as symbols (**Blocks → keep as symbols**) instead of exploded lines, and **convert its layers to elements…** turns its layers into walls, columns or bars straight after the import: see [Drafting](drafting.md#dxf-blocks-as-symbols) and [Converting drafting to elements](drafting.md#converting-drafting-to-elements).

The drawing also lies in the **3D view**, on the plane of the view it came into: on a plan at its storey's level, on a section or an elevation on that view's plane, in its layers' colours, its hatches faint, as thin lines that never hide the model. A layer turned off in **Draft → Layers** stays off in 3D. **View → DXF in 3D** (also in **Preferences → Drawing**) shows or hides every import; one import is switched by **In 3D** in the properties of any of its shapes or of its blocks kept as symbols, a linked DXF by **3D** in **Manage → Links**. Drawing in 3D on that level, with Draft's tools or Studio's Sketch, snaps to its lines, so you can trace over it in 3D as on the plan. Lines the file gave heights stand in space at those heights, as before.

![A site DXF in the 3D view, on the ground floor's level](shots/dxf-3d.webp)

An imported DXF is part of the project: **File → Save** keeps it in the `.lapin` file with its layers, hatches, texts and any group you made of it, and it is there when the project opens again, on the level's plan. The plan view it came into is the level's plan from then on, the one the project browser lists, and what was drawn on the level before goes onto it. Lapin asks to save before it closes on unsaved changes. To keep the drawing as a file of its own instead, tick **As a link** in the import dialog: it stays linked, read-only, and **Manage → Links** reloads it when the file changes.

### DXF export profiles

A plan's **DXF** button and a sheet's **DXF** button write the file with an **export profile**: which layers the drawing goes on, how entities carry their colours and weights, whether hatches stay hatches, and whether each element says what it is. The plan's menu has **DXF profile** under the three choices of coordinates: pick a profile there and the menu opens again to choose the coordinates. A sheet's **DXF** lists the profiles and writes the sheet with the one you click. The last profile chosen is remembered on this computer.

![The plan's DXF menu and its profiles](shots/dxf-export-profiles.webp)

- **Lapin (classic)**: the DXF Lapin has always written, the default. The model's lines go on `CUT`, `SEEN`, `HIDDEN`, `OVERHEAD`, `BEYOND`, `HATCH` and `FILL`, the annotations on `DIMENSION`, `TAG`, `ROOM-TAG`, `TEXT` and so on, and the materials' hatches are lines.
- **Clean plot**: the classic layers, but every entity is **ByLayer** (no colour or weight of its own), so a CAD office's plot style (CTB) plots it from the layers. The materials' cut hatches and fills are written as real **HATCH** entities, with their pattern, scale and angle.
- **Consultant coordination**: a layer per kind of element (`Walls`, `Doors`, `Windows`, `Slabs`, `Columns`…), with **Dimensions** (their texts with them), **Tags** and **Annotations** on layers of their own; ByLayer, hatches as HATCH, doors, windows and furniture as blocks.
- **Fabrication**: the model's lines alone at 1:1, by kind of element: no annotations, texts, hatches or fills.
- **BIM round-trip**: a layer per IFC class (`IfcWall`, `IfcDoor`…), hatches as HATCH, doors, windows and furniture as blocks, each element's entities as a **group** (an unnamed DXF GROUP described by the element's name and GlobalId, so a click in CAD picks the whole wall), and on every entity drawn for an element its **IFC class, type, name and GlobalId** as extended data (XDATA of the application `LAPIN`), so another program, a script or a later import can tell which element a line belongs to.

**Dimensions.** *Clean plot*, *Consultant coordination* and *BIM round-trip* write each segment of a linear dimension as a **DIMENSION** entity (a rotated dimension: its two measured points, its line, its value as Lapin shows it), whose block holds exactly what the view draws for it, its piece of the line, its extension lines, ticks and value; a CAD program measures and edits it as its own. A chain of three segments is three DIMENSIONs. A dimension a viewport or a crop cuts stays lines, as do angular, radial and level marks. A profile of your own chooses with **Dimensions as DIMENSION entities**.

**Blocks.** In a plan, a profile with blocks writes each door, window and piece of furniture as an INSERT of a BLOCK. Elements that draw the same (a type at one size) share one block, whatever their turn: a door of the other hand is the same block mirrored. A block is named after the type and, for a door or window, its size in millimetres (`Single_door_900x2100`); a different drawing of the same name gets `_2`, `_3`. Its insertion point is the middle of the opening on the wall's axis, or the furniture's own placing point. Each INSERT carries the element's **MARK** and **TYPE** as invisible attributes, which a CAD program's attribute extraction lists, and, in BIM round-trip, its XDATA. Texts stay out of the blocks, and an element cut by a viewport gets a block of its own.

The same goes for the hatches the views lay themselves: a floor seen from above (`FLOOR-HATCH`), a room's floor or ceiling finish (`FINISH-HATCH`), a terrace's or pavement's paving (`HARDSCAPE-HATCH`) and an elevation's or section's surface hatches (`SURFACE-HATCH`, a face seen at a slant excepted). A material hatch whose outline is not a simple closed shape, and a batt or tile pattern (which DXF cannot describe), stays as lines. A publish set keeps a profile with its formats (**DXF profile** under **Each as a DXF**, see [Sheets](sheets.md)), and a CDE issue takes one for its sheets' DXFs; without one they write the classic DXF.

**Layer maps.** Each profile names a layer map: an ordered table whose first matching row names the layer. A row matches on the classic layer (`CUT`, `HATCH`, `DIMENSION`, a prefix such as `ROOM-TAG*`), on the kind (`model` or `annotation`), the element's category or IFC class, or, for a text, the layer it came with (a dimension's value: `DIMENSION`). It names the layer with live text: `{Category}`, `{ifcClass}`, `{role}` (*Cut*, *Projection*, *Hatch*…), `{layer}`, or a code from one of the map's own tables. A layered wall, floor or roof is drawn band by band: a row can match a band's **material** (`material`, `materialCategory`, `component` for its number) and name its layer with `{material}`, `{materialCategory}` or `{component}`, so *Element and presentation* puts a wall's insulation hatch on `Walls-Insulation-Hatch` and its brick on `Walls-Masonry-Hatch` (the material's category, from **Manage → Materials**). Besides *Element*, *IFC class* and *Element and presentation* (`Walls-Cut`, `Walls-Hatch`), Lapin has two maps after standards, both marked **indicative**: **AIA / NCS** (`A-WALL`, `A-WALL-PATT`, `A-DOOR`, `S-COLS`, `A-ANNO-DIMS`, `A-AREA-IDEN`…) and **ISO 13567** (the mandatory fields agent, element and presentation, padded with `-`: `A-21----E-` for a wall's lines, `A-21----H-` for its hatch). Check them against the standard you work to.

**Your own profiles and maps.** **Manage → Project settings… → DXF export profiles** lists Lapin's profiles and layer maps (marked *Lapin*, read-only) and the project's own. **Copy to project** makes an editable copy. A profile's form chooses its layer map, how colours and weights are written (on the entity where it differs from its layer, ByLayer, or on every entity), hatches as HATCH or as lines, everything or the model's lines alone, which categories become blocks, whether each element is a group, and the element data as XDATA. A map's table has one row per rule: its conditions (an empty cell matches anything; several values separated by commas; `ROOM-TAG*` a prefix), its **DXF layer** (a name or a template, or fixed-width fields written `agent={agent}:2 | element={element}:6 | presentation=E:2`), a colour and a weight; arrows reorder the rows, the first that matches wins. **Code tables** hold the codes a template reads, as `[code]` and then `walls = A-WALL` lines. **Save** keeps it in the project (one undo step); a map whose ISO fields are too long or hold other characters than A–Z, 0–9 and `-` is refused, its row and field named. **Save as file…** writes a `.lapinmapping` file (a profile carries its own map with it), and **Open file…** brings one into another project, so an office keeps its standard in one file. Scripts can do the same with the `view.dxfStandards` command.

![Manage → Project settings… → DXF export profiles, a copy of the AIA / NCS map being edited](shots/dxf-standards-dialog.webp)

## Links

**Link IFC…** keeps another file linked instead of importing it (a scan: **Link point cloud…**, below). It is read-only and reloaded when it changes. This works for a DXF too. **Manage → Links** shows, reloads, converts or removes the links. A linked DXF lies in 3D as an imported one does; its **3D** box in **Manage → Links** turns that off. **Visibility / Graphics** (<kbd>VV</kbd>) hides a link, halftones it or gives it its own categories in one view alone (*Sections, elevations and 3D*, Visibility / Graphics).

A linked IFC keeps what its file says of its elements' materials. Walls, floors and roofs with layer sets are drawn in their layers even as references, so an engineer hides the architectural link's finishes (**Walls ▸ Finishes**, **Slabs ▸ Finishes**) and a structural view style draws only their cores; a linked structural model's bars are in the **Rebar** category, which every 3D view leaves out until it is shown. A link made with an older version gets its walls' layers when it is reloaded (its floors' at once).

### Linking a DXF without importing it

**File → Import → Link DXF or DWG…** links a DXF (or a DWG) onto the level of the plan in front, the way Archicad and AutoCAD link an XREF: nothing of it enters the project. A big drawing (a survey or an old project of a few hundred thousand objects) stays light: every edit is as fast as without it, because the drawing is never redrawn or sent again. The dialog is the import's: its units (or a guess), where its origin lands (or by the map's coordinates), its turn, a scale factor, and which layers are shown. **Link** reads it once. Placed by the map's coordinates, it asks first which coordinate system the drawing is in, in the same box as the import (a DXF names none; see [Site](site.md), *The file's coordinate system, said before it comes in*): the project's own is offered, and a drawing that would land more than 50 km from the survey point is said so before it is linked. The system chosen is kept with the link, so reloading it, changing its other settings or **Import it now** lay it in the same place; turned to **by the map's coordinates** later, in **Manage → Links** or its properties, it asks the same. Placed by its origin, it asks nothing. The project must be tied to the map first (**Manage → Location**).

![Link DXF by the map's coordinates: the drawing's coordinate system asked in the same box as the import](shots/dxf-link-crs-confirm.webp)

- The plan draws it under everything else, in its colours, and the object snaps (endpoint, midpoint, intersection, perpendicular, nearest…) take its lines, so you can sketch walls and lines straight over it. Zoomed out, its smallest pieces are left out on screen only; zoomed in, all of it is there.
- It is read-only and is never written to. When the CAD program saves the file again, Lapin reads it again when its window comes back to the front, or with the reload button.
- In **Manage → Links**, its row (kind **XREF**) places it again (unit, origin, turn, factor), turns its layers on and off, prints it on sheets or not, reloads it, chooses its file again when it moved, and **Import it now** makes it the project's own drafting, exactly as **Import DXF or DWG…** would (one undo step); the link goes. **Shown**, **Halftone** and **3D** work as for any link (3D is off at first: a big drawing is many lines for the 3D view).
- Sheets and their PDF print it at full detail under the model, unless **Printed on sheets** is off.
- A click on one of its lines in the plan selects it as one object, framed by a dashed box. Its properties hold its level, how it is placed (by its origin or by the map), its units, **Position X** and **Y**, **Rotation**, **Scale factor**, **Display** (Visible, Grey, Invisible), **In 3D**, its layers and whether sheets print it, with **Reload**, **Choose file…**, **Import it now** and **Unlink**. **Move**, **Rotate**, **Copy** and **Delete** work on it as on any object: a copy is another link to the same file with its own placement, and all of them follow the file when it is read again. A link placed by the map's coordinates stays where the map puts it, and none is mirrored. The DXF file itself is never changed.
- The project keeps its path, and the path relative to the project: moved together to another folder or computer, the project finds the file beside it. Linked in a browser, the file has no path: in another session, choose it again.

### Linking another Lapin project

**File → Import → Link Lapin project…** places another `.lapin` file in this project as a read-only module, as a hotlink does in ArchiCAD. Say where it goes (**Placed at x**, **Placed at y**, **Turned**) and whether it is **Mirrored**, left and right swapped, as for the apartment on the other side of a staircase. Its walls, doors and floors come in as Lapin elements, with their plan symbols, and you can link the same project as many times as you want, each placement apart: a typical apartment or a repeated block, drawn in one file.

**Height** says how high it stands. **Keep its altitude**, the default, puts the linked project's ±0.00 at its own altitude: the elevation of its base point (**Manage → Location**) less this project's. A project at +5.00 m linked into one at +1.00 m stands 4.00 m up, its storeys at their altitudes (+0.30 there shows as +4.30 here, +5.30 as an altitude); while either project has no elevation it is placed origin to origin. **Raised by the value below** takes the height you type instead (0: origin to origin). **Manage → Links** shows each link's height under its file (**z +4.00 m, its altitude kept**), and the move button changes it. A storey of the link at the same height as one of this project's shares it; the others come as the link's own storeys and go with it. Linking never changes this project's location, name or storeys.

To change it, edit its own file: **Open separately** in **Manage → Links** opens it in another window. When that file changes, Lapin tells you as you come back, and **Manage → Links** says **The source changed: read it again**; a click brings in the new version, in the same places. The move button there places a link somewhere else or mirrors it, with no need to link it again. The link's other tools work as for any link: show, halftone, convert to native, unlink. In the browser the page has no path to the file, so reading it again or placing it elsewhere asks you for the file. What the source links itself comes along and moves with it, unless it is hidden there, and so do the references it brought from other files.

![The same project linked twice, the second turned](shots/hotlink-plan.webp)

![Manage → Links with both placements](shots/hotlink-links.webp)

#### Held apart

The link's box ends with **Hold apart (lighter)**, off for now. Turned on, the linked project is not brought into this one: Lapin reads it once and keeps it beside the project as a model of its own, however many times it is placed, so linking it is quick, the project stays light, and undo and saving hold only the link. A house type placed forty times in a village is held once. It still shows in the 3D view, in the plans of the storeys at its heights, and in sections and elevations, drawn by the linked project itself with this project's cut, on sheets and in the PDF as on the screen.

Its elements are named by the link and their GlobalId, the same ids an imported link gives them. A click in the 3D view, in a plan, a section or an elevation selects one (hovering lights it first, and a selection box takes them too), and **Properties** shows what it is, its storey, its link and its file, read-only (**Select the link** goes to the link itself). The object snaps take its lines in plans. A tag can name it and keeps naming it when the link is read again. Only the selection and **Tag** take linked elements: every other tool (Move, Join, Split, a door's wall, a dimension's element…) passes over them, as if they were not there, though you can still snap to their lines while you draw. A field schedule lists the linked elements too when **Linked elements** is ticked in its dialog, each row with its link in the **link** field. **Visibility / Graphics** has a row for the link in each view: hidden or halftone there, and, displayed **custom**, its own categories and classes hidden or drawn otherwise.

Held apart, a link is changed in its own file, as any link; **Convert to native** brings its elements in under the same ids. Later versions make it the default and turn the links of older projects into held-apart ones when their files are found.

**Manage → Links** lists the projects held apart under **Held apart**: each file once, however many links place it, with how many links, elements and storeys it has and what it takes in memory; a held link's **Elements** column counts its source's.

## Point clouds

**File → Import → Link point cloud…** links a laser scan or a photogrammetry cloud, in the open formats only: **LAS** (1.0–1.4, every point format), **LAZ** (compressed LAS), **E57**, **PLY** (ASCII and binary) and points as text, **XYZ**, **PTS** and **CSV**. Proprietary formats (Autodesk ReCap's RCP and RCS, FARO's FLS, Leica's LGS) are not read: export the scan from its program as E57 or LAS first.

Lapin asks where the cloud stands and in what unit:

- **by the project's map coordinates**: the file's x and y are eastings and northings, placed through the survey point and the angle to north of **Manage → Location**, its heights above the survey point's elevation. Lapin suggests it when the file names a coordinate system or its coordinates are far from zero and the project has a location;
- **origin to origin**: the file's origin on the project's;
- **centred on the project's origin**: its middle on the origin, its lowest point at ±0.00;
- **its unit**: as the file says (LAS and E57 say it), else metres; centimetres, millimetres, feet, US survey feet and inches are offered. When the cloud comes out unlikely for a building or a site (under 20 cm across or over 50 km), or the file says another unit, Lapin warns.

The cloud stays in its file. It is not copied into the project: the project keeps only the link (the file's path, where the cloud stands, how it is drawn). Lapin indexes it once, in the background, into an octree of tiles in its own folder on this computer (not beside the project), and **Manage → Links** shows how far it is. Then the 3D view streams the tiles the camera needs, nearest first and finer as you come closer, within a budget of points set by **View → Display quality** (1.5, 3 or 6 million points drawn at once), so a scan of a hundred million points turns as smoothly as a small one.

![A scan of the house linked as a point cloud, in the 3D view](shots/point-cloud-3d.webp)

In **Manage → Links** a cloud has its own row: its points, how far its index is, **Shown**, **Halftone**, **3D**, what colours its points (**RGB**, **Intensity**, **Elevation** or **Classification**, by the ASPRS classes: ground, vegetation, building, water…) and the **Size** of a point in pixels. The pin button places it again (by the map, origin to origin or centred, its unit, moved along x, y and z, turned); the reload button reads its file again and indexes it again only if it changed. **Unlink** removes the link; the index stays in Lapin's folder and serves the cloud again if it is linked again.

![Manage → Links with a point cloud](shots/point-cloud-links.webp)

A cloud is never exported with the model: IFC and Fragments carry the model, not the scan, and **Export 3D…** takes a sample of it as points in GLB and glTF only when asked. Plans, sections and elevations draw it too (*Sections, elevations and 3D*, Point clouds in views). In the browser a cloud of up to 160 MB can be linked; it is indexed in the page and has to be linked again after the page is reloaded. Larger clouds need the desktop app.

### Gaussian splats

A Gaussian splat capture (a scene trained from photos or a video by Postshot, Polycam, Luma, Lichtfeld Studio, Brush or the original 3D Gaussian splatting code) is linked the same way: **File → Import → Link point cloud…** takes a **3DGS PLY** (the layout the trainers write: each splat's centre, colour, opacity, size and rotation), SuperSplat's **compressed PLY** (`.compressed.ply`), Niantic's **SPZ** (versions 1–4) and PlayCanvas's **SOG** (a `.sog` file, as SuperSplat and SplatTransform write it; on the desktop also a SOG folder, by its `meta.json`). Manage → Links names each file's format under its kind (**SOG v3 · SH 3**: the format, then the degree of its colour by direction). A splat file is a point cloud with more to it, and Manage → Links names its kind **Gaussian splats**:

- its splats' centres are indexed as the cloud's points, coloured by their base colour, the nearly transparent ones left out. So everything a point cloud does works on it: plans and sections draw its slice as dots, the snaps in 2D and 3D find its points, and **Visibility / Graphics** shows, hides and halftones it;
- a 3D view draws its splats: each one an ellipse that faces the camera, blended back to front, as the capture looks in its own viewer. Within the budget of **View → Display quality** (1, 2 or 4 million splats at once, half in a browser), the largest and most opaque splats are drawn first;
- splats come from reconstructions, whose axes are not a building's: an SPZ has y up, a 3DGS PLY, a compressed PLY and a SOG y down. Lapin stands the capture up by that when it is linked. If a file was written otherwise, the pin button in Manage → Links places it again and asks for its **Up axis** (z, y or −y), beside its unit, its move and its turn.

![A Gaussian splat capture of a garden pavilion in the 3D view](shots/gaussian-splat-3d.webp)

In Manage → Links a splat cloud's row has a **Display** list: **Splats** (its Gaussians) or **Points** (their centres, as any cloud, coloured and sized the same way). **Visibility / Graphics → Point clouds** has a **Drawn as** column that sets it for one view (**as its link**, **Splats** or **Points**). A point view is lighter and reads the shape better when tracing over it; a splat view shows the place as it was photographed.

![Manage → Links with a Gaussian splat capture](shots/gaussian-splat-links.webp)

![The same capture drawn as points](shots/gaussian-splat-points.webp)

Splats are not exported with the model. Plans and sections draw a capture's slice as dots; a **3D view or a camera view placed on a sheet** prints its splats as a picture: see below.

#### Splats on sheets

A saved 3D view or camera view that draws a capture as splats (its **Drawn as** in Visibility / Graphics → Point clouds, or the link's Display) prints them on its sheet and in the PDF. Lapin draws them itself, the way the 3D view does (each splat's ellipse from the same projection, back to front, blended the same way), as a picture at 300 dpi on the paper at the view's scale, in the view's colour (Full or Base colour) and halftone, inside its section box and the link's crop box. The picture lies under the view's lines and under the notes and dimensions on the sheet, and the model's own elements hide the part of the capture behind them, as in 3D: a wall built in front of a scanned façade covers it. The sheet on the screen shows the same picture as the PDF. A big capture takes a moment the first time (about two seconds for a million splats over a whole A3 sheet); after that the sheet keeps the picture until the view, its camera, the capture or the model in view changes. A capture drawn as points in that view is not printed in 3D.

![A camera view of the pavilion's capture on an A3 sheet: the splats under the garden wall's lines, a note and a dimension on the paper](shots/gaussian-splat-sheet.webp)

#### Full colour and base colour

A trained capture's colour changes with the side it is seen from: a shine on a car, a window that reflects the sky from one side and shows the room from the other. The file keeps that change as each splat's *spherical harmonics* (degrees 1 to 3, over its base colour). A 3D view draws it: in **Full colour** a splat's colour is worked out for the direction you look at it from, as the capture's own viewer does, whatever the link's turn and up axis. **Base colour** draws each splat in its base colour alone, the same from every side, with less memory and a quicker load. The list beside **Display** on the cloud's row in Manage → Links sets it for the link; **Visibility / Graphics → Point clouds** has a **Splat colour** column that sets it for one view (**as its link**, **Full colour** or **Base colour**).

Full colour follows **View → Display quality**: **Fast** draws the first degree (the broad change), **Balanced** and **Precise** all three. When the splats drawn are many, Lapin lowers the degree until their colours fit in memory (96 MB on the desktop, 48 MB in a browser): at Balanced's 2 million splats every degree fits; at Precise's 4 million, two.

![The pavilion as a SOG: its back wall warm seen from the garden, in full colour](shots/gaussian-splat-sh-front.webp)

![The same wall from behind: cool](shots/gaussian-splat-sh-back.webp)

![Manage → Links: the capture's format, SOG v3 with its first degree, and its colour set to Base colour](shots/gaussian-splat-sh-links.webp)

![The wall from the garden in its base colour](shots/gaussian-splat-sh-base.webp)

### Scale, crop and measure a capture

A capture trained from photos has no true size: its unit is whatever the reconstruction chose. **Calibrate scale** makes it true, for any point cloud, splats or not. Start it from the ruler button on the cloud's row in **Manage → Links**, or right-click near the cloud in the 3D view and choose **Calibrate scale…**. Click two points on the cloud a known distance apart (they snap to its points, a splat's centre) and type their true distance at the cursor, or click the second point and Lapin asks for it. The cloud grows or shrinks about the first point; its points, splats, slices, snaps and exports all follow, and one undo takes it back. The factor is shown as **Scale factor** in the place dialog (the pin button), beside the unit, where it can also be typed; the size check counts it.

![Calibrate scale: two splats' centres picked in 3D, their distance shown before the true one is typed](shots/gaussian-splat-calibrate.webp)

![The place dialog with the capture's scale factor](shots/gaussian-splat-place.webp)

A capture carries floaters round its subject and the neighbours' gardens; a scan, the street. The crop button on the cloud's row (or **Crop point cloud…** on the 3D view's right-click near it) opens its **crop box**: **Fit to cloud** makes a box round where the cloud is dense, along the link's own turn and rounded to a tidy step, so a capture's floaters (sky, far background) are left out at once; **Whole cloud** makes it round all of it instead, outliers included. Then its middle, its sizes and its turn shrink it to what you keep, each change one undo step, and **Reset** takes it off. What is outside is hidden everywhere: in 3D (points and splats), in plans and sections, from the snaps and from the exports. The cloud's file and its index stay as they are.

The 3D view's **Fit** frames a cloud the same way: where its points are dense, inside its crop when it has one, so a capture whose floaters reach hundreds of metres is framed on its subject. The ground grid lies under a capture as under a model: the capture hides it where it stands in front of it.

![The crop box on a capture's row in Manage → Links](shots/gaussian-splat-crop-links.webp)

![The capture cropped: the tree at its edge cut away](shots/gaussian-splat-crop.webp)

**Measure** (<kbd>ME</kbd>) works on a capture in the 3D view as on the model: its points snap to the cloud's points and the splats' centres, and stay at the height they were picked. Its bar has two modes: **Distance**, a chain of legs with its running total shown in the tool's chip, and **Area**, a closed outline of snapped points whose area and perimeter, in the plane that best fits them, are shown as you pick them (a facade's patch, a roof's slope) and said again at the end, with the plane's tilt.

![Measure, Area: the capture's back wall measured on its splats](shots/gaussian-splat-area.webp)

A PLY that holds faces (a mesh, such as MeshSplatting's output) is not a point cloud: **Link point cloud…** says so and offers to import it as a 3D mesh instead, or to link its vertices as points.

### Check a model against a scan

**Manage → Check against scan** measures how far the selected elements lie from the point clouds shown: select the elements (walls, slabs, columns, any element with a body), then press it. For each element Lapin takes the scanned points within 10 cm of it and measures each one's distance to the element's exact surface. The **Scan deviation** dialog, docked at the right so the 3D view stays in sight, gives one row per element:

- **Points**: the scanned points near it;
- **Mean**, **Median**, **P95** and **Max**: their distances to its surface, in millimetres (P95: 95 % of the points lie this close or closer);
- **Within**: the share of the points within the tolerance;
- **Coverage**: the share of its surface that has scanned points on it, so an element the scanner barely saw is not taken for a good fit. Only the faces a scanner can reach count: a face another element touches (a wall's end against the wall it meets, its bottom on the floor, its top under a slab) is left out, so a wall scanned well on both sides shows close to 100 %. A small line under the element's name gives the coverage face by face (for a wall its exterior side, interior side and top; for other elements their top, bottom and sides) and names the faces touching other elements; a note says when a wall was scanned from one side only;
- **Verdict**: a tick when 95 % of its points are within the tolerance, **Check against scan** in amber when they are not, and **No scan points** in grey when the scan does not reach it. A row's arrow unfolds its notes (no cloud shown, a cloud still being indexed, a reading thinned on a very dense scan).

Click a row to select its element. The **Tolerance** is the project's, 20 mm by default: type another (in millimetres) and the elements are measured again; **Default** puts it back. Changing it is one undo step. The figures are worked out on every check and never stored in the model.

![The Scan deviation dialog: a wall to check, one within the tolerance, one without scan points](shots/scan-deviation-dialog.webp)

**Show** on a row draws that element's scanned points in the 3D view, coloured by their distance to it: green within the tolerance, orange to red where the scan stands outside the element, light to dark blue where it is inside, the colours going as far as three tolerances. The card at the left of the view gives the element, the tolerance and the scale; **Stop** takes the colours off. A patch of render that bulges, a wall out of plumb or a slab that sags shows at once.

![The colour map: the patch bulging out of the wall in red, the rest of the wall green](shots/scan-deviation-map.webp)

While an element checked in this session is selected, the properties panel shows its **Scan** section: its mean, P95, coverage (and its coverage by face) and verdict, with **Check again** to measure it once more after it is moved or the scan is placed again.

![The Scan section in the properties panel](shots/scan-deviation-properties.webp)

### Detect walls, slabs, doors and windows from a scan

**Manage → Scan → Detect from scan…** (enabled with a point cloud linked) finds the walls, floors and ceilings in the scan, the doors, windows and bare openings in its walls, its columns, beams, stairs and ramps, and (when asked) its pipes and ducts, and offers them as **candidates**; nothing is made until you accept. It opens the **Scan candidates** panel at the right.

1. Choose the **Zone**: the **Whole cloud**, the **Current storey band** (the active storey from its floor to the next one's), or the **Crop box** of a cropped cloud. A building is meant to be detected a zone at a time: a whole house of tens of millions of points takes a minute or two, a room a few seconds.
2. Tick what to look for: **Walls**, **Slabs**, **Doors**, **Windows**, **Openings**, **Columns**, **Beams**, **Stairs** (stairs and ramps) and **Pipes and ducts** (off by default: see below), and **Manhattan** when the building is square: walls within 5° of its two main directions are turned onto them.
3. Press **Detect**. Lapin reads the points of the zone, fits planes to them, finds the floors and ceilings (the levels), pairs the faces of walls, looks for holes in the walls' faces and measures each candidate. The same zone always gives the same candidates.

![The Scan candidates panel: the walls found in a room scan, one seen from one side only](shots/scan-detect-panel.webp)

Each candidate is a row with its measured values (a wall's length × thickness × height; a slab's area and level), its **confidence**, and a verdict: **Fits** when the scanned points lie within the project's tolerance of its faces, **Check** (with its notes) when they do not. Click a row to highlight the candidate in the views: the plan and the 3D view draw every candidate as a translucent ghost (outline and axis of a wall, outline of a slab), the clicked one in orange, accepted ones faded in green. The ghosts are on screen only and are never printed. In the plan they are drawn over the slice of the scan, on the plan of the storey they were found on.

![The ghosts over the plan's slice of the scan](shots/scan-detect-plan.webp)

For each wall you can pick the **wall type** it is made in; by default it is the project's nearest in thickness. **Create a type when none matches** lets Lapin make a type of the measured size when no type of the project is within the tolerance (the new types are named "Scanned wall 200", "Scanned door 900×2100", "Scanned window 1200×1500"). Slabs take the **Floor type** chosen under them.

An exterior wall is often scanned from one side only. When the batch has such walls, the panel asks once, **exterior walls seen from one side only. Their thickness?**; the answer is used for all of them in the batch, and Accept stays disabled until it is given. Until then the row of such a wall says **thickness to give** where its thickness would be.

#### Doors, windows and openings

A door, a window or a passage is a hole in a wall's scanned face: the scanner sees through it, or sees its frame set back in the wall. Lapin lays each face of a wall on a grid of a few centimetres, finds the holes that are rectangular and at least 25 cm each way, and measures their edges on the points round them, so a hole's width, height and sill come out within a centimetre or two of the scan. A wall scanned from both sides must have the hole on both faces (a niche or a recess has it on one only); a hole hidden behind furniture is a shadow, not an opening. What Lapin finds inside the hole decides what it is:

- points of a frame along its sides and head, or of a leaf in its middle, and it reaches the floor: a **door**;
- the same, with a sill above the floor: a **window** (glass is seldom scanned, since the scanner's light goes through it, so a window is known by its frame);
- nothing but its reveals: a bare **opening** (a passage, or a door or window the scan did not catch).

![The door and the window found in the room scan, the window's row clicked](shots/scan-detect-openings.webp)

They are listed under **Doors**, **Windows** and **Openings** with their width × height, a window's **Sill**, the confidence and the verdict, which here says how well the hole's edges agree with each other (its sides measured over its lower and upper halves, the two faces of the wall against each other). Clicking a row shows where its frame was scanned (**Frame from the interior face**) and how deep its reveals are (**Reveal depth**); for a wall seen from one side the reveals are the only hint of its thickness. Each row has a select to say what it really is (**Door**, **Window** or **Opening**: an empty frame the scan took for a door can be made a bare opening), and for a door or a window the **type** it is made in: by default the project's nearest in size; when that type is within the tolerance the door takes the type's own size, else its measured size, or a new type of that size with **Create a type when none matches**.

On the plan and in 3D a door, a window or an opening is drawn in violet over its wall, as a box through the wall's thickness.

![The door and the window drawn over their walls on the plan](shots/scan-detect-openings-plan.webp)

A door or a window goes into its wall. Tick its wall in the same batch (the walls are made first, then the openings in them), or accept the wall before; an opening found in a wall the model already has (drawn by hand, or accepted earlier) goes straight into that wall. When the batch has openings whose walls are in none of these, the panel says so and **Tick their walls** ticks them for you; Accept stays disabled until then.

**Accept selected** makes the ticked candidates in one undo step: walls on the measured line with their ends carried to where they meet and joined, floors from the outline, doors and windows in their walls with their frames where the scan has them, bare openings as openings in the wall, each measured against the scan as **Check against scan** does, so the new elements are selected and carry their deviation (their **Scan** section in the properties panel). The list updates: accepted rows fade. **Reject** drops the ticked candidates from the list. Candidates live in the session, never in the model; the walls, doors and windows need the architecture module.

![The room's walls, its door and its window made from the candidates](shots/scan-detect-accepted.webp)

#### Columns, beams, stairs and pipes

With **Columns**, **Beams** and **Stairs** ticked (and **Pipes and ducts** when you want them), Detect also looks for what stands, spans and climbs in the room:

- **Round columns**: a vertical cylinder at least 15 cm across and 1.5 m tall. Lapin fits cylinders to the points no flat face took (their axis from the points' normals, their circle by least squares), and keeps one only where its points really turn round an axis, so the edge where a tread meets its riser, or a skirting, is not taken for one.
- **Rectangular columns**: two narrow vertical faces facing each other, with one or both faces across their ends, and nothing scanned inside. A column standing against a wall, seen on three faces, is found too; its fourth face is where the other two end. Without **Columns** ticked, the two long faces of such a column would be listed as a short thick wall; with it, they are the column's and no wall is proposed there.
- **Beams**: a long narrow underside with a side face rising from its edge up to a ceiling the scan found. Its width is measured between its sides (or across its underside when only one side was scanned), its depth from its underside to the ceiling.
- **Ducts**: the same box with both sides scanned, but stopping under the ceiling: a rectangular duct, not a beam.
- **Pipes**: any other cylinder, level, sloping or upright, with its diameter and its fall. An upright pipe (a riser) is listed but not made from the scan yet: draw it by hand.
- **Stairs**: at least three small level surfaces stepping regularly in height and in plan (risers 10–23 cm, goings 18–50 cm, each step within a couple of centimetres of the others) are a straight flight: its number of risers, the riser height, the going, the width, its foot (the middle of the first riser), the way it climbs, and whether a floor or a landing was found at its foot and top. A landing or a turn ends a flight: each flight is a stair of its own.
- **Ramps**: a surface sloping steadily between 2° and 1:8, 0.6 to 5 m wide, leading from a floor or to one, with its slope, width and length.

![Columns, a beam, a stair and a pipe found in a room scan](shots/scan-detect-structure.webp)

Each is listed with its measured sizes (a column's Ø or width × depth and height, a beam's length and section, a pipe's Ø and length, a stair's risers × riser height and tread, a ramp's slope), its confidence and its fit, and drawn as a ghost: a column's section and a beam's band in red, a pipe or a duct in green (in 3D a tube along its axis), a stair's flight with its treads (in 3D as steps).

![The ghosts of the columns, the beam, the stair and the pipe over the plan's slice](shots/scan-detect-structure-plan.webp)

A column or a beam is made in the **type** chosen on its row, by default the project's nearest in section (a rectangular column either way round); with **Create a type when none matches** a type of the measured section is made ("Scanned column Ø300", "Scanned beam 250×400"). The column stands as tall as it was scanned; the beam's top is where the scan has it. A stair is made through the stair configurator's own command, with the project's straight stair type (or the type chosen; without one, Lapin's concrete stair), its risers and tread as measured, its foot and direction; it climbs to the storey whose level its top reaches, else a rise of its own. A ramp is made the same way with a ramp type and its slope.

**Pipes and ducts** are off by default: the scan cannot say what a pipe carries, and Lapin never guesses it. When the batch has pipes or ducts, the panel asks **Which system do the pipes and ducts go in?**: pick one of the project's systems, or, with **New system…**, the service of a new system made for them (*Scanned pipes*, *Scanned ducts*); Accept stays disabled until you choose. Each pipe is made as a run of that system along its axis, at its diameter and at its own levels (a drain keeps its fall); a rectangular duct goes in an air system (supply or extract air).

Columns and beams need the structure module, stairs and ramps the architecture module, pipes and ducts the MEP module: in an edition without one, its kind is refused with the module's name. Everything ticked is made in one undo step and measured against the scan, as for walls.

![The columns, the beam, the stair and the pipe made from the scan](shots/scan-detect-structure-3d.webp)

#### Ask the assistant to detect from a scan

In the desktop app the [model assistant](assistant.md) can run the same detection in a conversation. Once a point cloud is linked it has the scan's tools: ask, for example, *Detect the walls, floors, doors and windows of this storey from the scan*, or *only this room* after selecting the room (it can also take the 3D section box or the cloud's crop box as the zone). It tells you what the engine found and asks what the scan cannot decide:

- the type for each group of walls, with the project's nearest type: *11 walls about 25 cm thick, 3 about 12 cm: use Brick 250 and Partition 125?*;
- the thickness of the walls seen from one side, once for the batch; it reuses your answer;
- whether an opening with no frame in the scan is a door, a window or a bare opening;
- before making new types, and which candidates fit the scan worse than the tolerance.

The candidates are drawn as ghosts in the plan and in 3D while you talk, and the table under its answer lists them all. Steer it in words: *walls are 30 cm here*, *that one is a door*, *use Partition 125 for the thin ones*, *that is a column, not a wall* (it drops the wall and looks for a column in the same place; what it finds is added to the list for you to accept). Ask it for *the columns, beams and stairs of this storey* too: it groups the columns by section with the project's nearest type, tells each stair's risers, riser height and going, and asks which system the pipes belong to (it never guesses the service). The sizes always come from Lapin's measurement, never from the model.

When you agree, it **proposes** the elements: they wait under **Proposed changes** as **Elements from the scan**, one ticked row per element with its size. Click a row to highlight its ghost, untick what you do not want, and **Apply** makes them in one undo step, as **Accept selected** does. The assistant never makes anything by itself.

![The assistant: the walls found in a room scan, its questions, and the elements proposed for approval](shots/scan-assistant.webp)

#### Vision hints (optional)

A scan measures sizes well but cannot say what a hole or a box is: a hole down to the floor may be a door or a fireplace, a narrow box a column or a cupboard. If you have a local model that **sees pictures**, Lapin can show it pictures of a candidate and ask. Its answer is a **hint**: shown beside the candidate, never applied by itself.

- **What you need.** The desktop app, [Ollama](assistant.md#set-it-up) and a model with vision installed in it, for example `ollama pull gemma3:12b` (about 8 GB) or `ollama pull qwen2.5vl:7b` (about 6 GB). In the assistant's settings (the gear button), choose it as the **Vision model**. With **None** (the default) there are no vision hints: nothing is asked and nothing is sent. A model Ollama does not list as seeing pictures is refused with a note. Lapin ships no model.
- **Look.** In **Scan candidates**, click a row and **Look at it**, or tick a few and **Look at the ticked** (four at most at a time). Lapin draws two pictures of the candidate from the points round it (straight on from the room and at an angle for a wall or an opening, at an angle from two sides for anything else), the candidate outlined in magenta, and sends them with what was measured to the vision model. It answers with one label from a fixed list (door, window, cupboard or wardrobe, radiator, fireplace, column, pilaster, stair, pipe, duct, furniture, equipment, other, unknown), its confidence and a short reason.
- **The hint** shows on the row: *Looks like: Fireplace 0.70 (hint)*; hover it for the model's reason. When the hint disagrees with what the engine found and the model is fairly sure (0.6 or more), the row offers a suggestion, **Untick it** or **Make it a window**; nothing changes until you click it. The sizes are always the scan's: a number the model writes is never read.

![What the vision model is shown: two pictures of the door drawn from the scan, the candidate outlined in magenta](shots/scan-vision-pictures.webp)

![The door and the window in Scan candidates, each with the vision model's hint](shots/scan-vision-hints.webp)

The assistant can use the same hints in a conversation: with a vision model chosen it can **look** at candidates you ask about (*look at the door and the window*, *what is the hole at floor level?*) and tell you what the pictures suggest, for example *the hole at floor level looks like a fireplace, not a door: reject it?*. It asks before rejecting or changing anything; the hints are listed with the candidates it reads.

![The assistant looking at the door and the window with the vision model](shots/scan-vision-chat.webp)

Everything stays on your computer: the points come from Lapin's engine, the pictures are drawn by Lapin, and Ollama runs locally. Each look takes a few seconds per candidate (it depends on your computer and the model) and some memory for the model. The pictures are drawn from the points' colours (a cloud without colours in grey); for Gaussian splats their centres and colours are used, and photo-like pictures from the splats themselves are a later refinement. Placing furniture from the library from what the model recognises is planned for later.


## 3D models

**Export 3D (glTF, USD, DAE)…** writes the model as surfaces for rendering, visualisation and augmented reality (AR):

| Format | For |
|---|---|
| GLB, glTF | Blender, three.js, web viewers. Your materials' own images are included, and so are the model's lights (panel lights as spots) and the saved 3D views' cameras, named after the views. |
| USDZ | Apple's AR Quick Look, Reality Composer, Omniverse. Images included. |
| USDA | OpenUSD as text, one file. |
| DAE | COLLADA, for SketchUp and older tools. |
| OBJ + MTL | A .zip for Twinmotion, Lumion, 3ds Max and any renderer. Images included. |

An extension from the store may add a format of its own (FBX for D5 Render, for one): it appears in the list under its name. An option the chosen format does not carry, such as the edges in OBJ, is greyed.

To keep a Twinmotion or D5 Render scene in step with the model, with one file rewritten at each save, see [Send to Twinmotion or D5](send-to-renderer.md). For Blender there is **Send to Blender…**, which does the same with a folder and Blender's Lapin LiveSync add-on: see [Send to Blender](send-to-renderer.md#send-to-blender).

**Import mesh (OBJ, STL, glTF, PLY, DAE)…** brings in a mesh from another 3D program (OBJ, STL, glTF, GLB, PLY, or COLLADA as .dae or zipped as .zae) as references on the active level, standing on that level: the file's height 0 is the level's, so a chair imported on the first floor stands on the first floor's floor. glTF and COLLADA say their unit and which way is up; for OBJ, STL and PLY Lapin asks. A COLLADA file (SketchUp, Rhino, 3ds Max and older tools write it) comes in with its node hierarchy placed as the file places it, one reference per placed object, its parts by material; Lapin keeps each material's colour and transparency (a see-through material becomes a project material with its transparency), not its textures, and leaves out lines, animations, skinned meshes, cameras and lights, which the import's message counts. A PLY mesh coloured by vertex (as MeshSplatting and photogrammetry programs write it) comes in as one element whose colours are gathered into a few hundred parts; for a capture trained with 3D Gaussian splatting choose **−y** as its up. A piece of furniture or decoration brought this way is placed like any element: **Move**, **Copy**, **Rotate**, **Mirror** and **Array** in Modify, **Move 3D** in Studio for its height, **Move to storey** (Modify) to put it, or its whole group, on another level with the level. Its copies share its triangles, so a row of chairs weighs what one does. Studio's **Make Studio solid** makes a reference's shape editable (see [Studio](studio.md)).

![Six chairs from an OBJ file round a table, made with Modify → Array](shots/reference-array.webp)

![Export 3D](shots/export-3d.webp)

You choose what to export, which phase, and the origin. **What** is **everything**, or the model **as the view shows it**: the 3D view in front, without its hidden elements and categories and the storeys it does not show, with the layers it shows (without finishes, or the cores only). When that view is cut (the cut above the storeys shown, a section shown in 3D, the section box), **Cut** cuts the export there too and closes each cut in its materials, so the file looks like the screen. A 3D view that leaves anything out is exported as it shows it unless you choose otherwise. Every element keeps its IFC class, type and GlobalId. To exchange the model itself rather than its surfaces, use **Export IFC**.

**Repeated shapes** (GLB, glTF, USD and COLLADA) writes the elements of the same shape once: one mesh, and each element a node moved to its place, with its own name, class, type and GlobalId. A building of many equal windows, columns or chairs makes a much smaller file, which Blender, Omniverse and the web viewers read as copies of one object. Copies turned differently from one another stay separate meshes. Unticked (the default), every element has its own mesh, as before.

With the section box on, **What** also offers **only what is inside the section box**: the model cut at the box's six faces and each cut closed in its materials, whatever else the view leaves out, so a program that needs only that piece (a thermal bridge study, a detail for a FEM program) gets a closed solid of each layer and no more. **Export IFC, Fragments or BOS…** has the same choice, **Section box: only what is inside the section box**, for IFC, STEP, Fragments and BOS: there the elements any of whose body is inside the box go whole and as they are (their type, layers, axis, quantities and GlobalId kept), and the rest are left out; an element only touching the box from outside is left out. A model exchange keeps its elements whole because a cut wall would carry the wrong quantities and no longer be the wall it was; to have the cut solids, use **Export 3D**. Unticked (the default), both exports are as before.

## Speckle

**File → Collaborate → Speckle: Send…** sends the model to a [Speckle](https://speckle.systems) server, from where Revit, Rhino and Grasshopper, Power BI, Blender and Speckle's web viewer take it, with no IFC between them. It is in the desktop app, not in Lapin for the browser.

![Send to Speckle: the account](shots/speckle-sign-in.webp)

The first time, Lapin asks for your account:

- **Server**: Speckle's own, `https://app.speckle.systems`, or the one your firm hosts.
- **Token**: a personal access token you make in Speckle, under your profile: **Developer settings → Access tokens → New token**, with these scopes ticked:
  - on `app.speckle.systems` and other newer servers (Speckle 2026.12 and later): **Read your profile** (`user.profile.read`) to sign in; **Read your projects, and the models, versions and objects inside them** (`project.core.read`) and **Read versions in your projects' models** (`project.version.read`) to list and receive; and to send, **Create and edit your projects, and the models, versions and objects inside them** (`project.core.write`), **Create and edit models in your projects** (`project.model.write`), **Create and edit versions in your projects' models** (`project.version.write`) and **Create and edit model data ingestion in your projects** (`project.modelIngestion.write`). **Read the email address you registered with** (`user.email.read`) is optional: without it Lapin shows only your name;
  - on older servers (a firm's self-hosted Speckle 2.x): `profile:read`, `streams:read` and `streams:write`.

  If the server refuses the token, Lapin says what the server answered and which of these scopes that server names, so you can make a new token with them.
- **Remember**: the token is kept in your computer's secure store (Keychain on macOS, Credential Manager on Windows, the Secret Service, GNOME Keyring or KWallet, on Linux), so Lapin signs you in by itself next time. It is never written into the project, Lapin's settings or a report. **Sign out** forgets it.

Signed in, you choose the **Project** (one of yours on that server), the **Model** to send to, or **a new model…** with its name, a **Message** for the version, and **What** goes:

- **the whole model**;
- **as the 3D view shows it**: the 3D view in front, without its hidden elements, categories and storeys, cut as it is cut, as **Export 3D** takes it;
- **the selection**.

**Send** shows how far it is (converting the model, uploading, making the version); **Cancel** stops it. On `app.speckle.systems` and other newer servers each send uploads the whole model and Lapin waits until Speckle has made the version, so a second send of the same model is as complete as the first. When it is done, **Open the version in Speckle** opens it in your browser.

What arrives is a tree Project → Building → Storey → IFC class, with the site's elements beside the building. Each element is a Speckle object with:

- its **GlobalId** as its id in Speckle, so the next send makes a new version of the *same* objects (Speckle shows what changed between them);
- its surfaces, the same as **Export 3D** writes, in metres, in its materials' colours and transparency;
- its properties: IFC class, name, type, storey, phase, its materials and layers (each with its thickness), its property sets and its quantities, each with its unit.

The storeys go as Speckle levels, so Revit receives the elements on their levels. The materials' images (textures) and the elements' edges are not sent; a copy (a row of the same chairs) goes with its own surfaces.

### Receiving from Speckle

**File → Collaborate → Speckle: Receive…** brings a version of a Speckle model into the open project, whichever program sent it (Revit, Rhino, Archicad, another Lapin). It signs in with the same account as **Send…**. You choose the **Project**, the **Model** and the **Version** (**the latest** by default, or one from its list, by its message, date and the program that sent it), then:

- **Storeys**:
  - **by the version's levels, creating the missing ones** (the default): each level of the version finds the project's storey at its elevation (within 5 cm), else the one with its name; a level no storey matches becomes a new storey, with the level's name and elevation. Each object goes on its level's storey, whether it comes in as a reference or as a recognised wall or slab.
  - **by the version's levels, only the project's storeys**: no storey is made; an object whose level no storey matches goes on the storey below it.
  - **all on the current storey**.
- **Origin**: **the project base point** (Send writes the model from there, so a model sent from Lapin comes back where it was) or **the internal origin**.
- **Recognition**: **Recognise elements** (on by default) makes the walls, floors, columns, beams, footings, doors and windows native Lapin elements where they really are; see below.

**Receive** downloads the version (**Cancel** stops it) and brings it in as one step: one **Undo** takes it all out. The objects come in as **references**, as an imported mesh or IFC file does: shown, measured and snapped to, not edited. Each keeps:

- its surfaces in metres, whatever unit the version was in, in the colours of its render materials (a see-through one as a material of its own);
- its IFC class when the version names one (Revit's categories: walls, floors, roofs, doors, windows, columns, beams… as their IFC classes), else a building element proxy;
- its properties under **IFC properties**: the set **Speckle** (its applicationId, its Speckle id and type, the collections it stands in) and one set per group of its properties (**Speckle · Parameters**…);
- where it came from: the server, project, model and version.

The objects of one model come in as one group named after it. Copies of a block or family (Speckle's instances) share one body, as an imported Fragments file's do. Lines, polylines, arcs and circles that are an object by themselves are drawn in plan; points, texts and objects with no geometry are left out, and the dialog says how many of each.

**Receiving a newer version** of the same model updates what came before in place: each object is found again by its applicationId (else by its Speckle id) and keeps its GlobalId, its group and anything that names it; an object that did not change is left as it is; new ones are added to the model's group; those the version no longer has are removed, as a link's reload removes what its file no longer holds. The dialog shows how many were added, updated, unchanged and removed.

**Recognising elements.** With **Recognise elements** ticked, each wall and floor that came in is read as an IFC import reads a reference: its triangles as an upright prism, a wall with its openings, a floor by its outline and thickness. It becomes a native wall or slab only when the native element's body is the received one within 1 mm or 0.5 %, its shape nowhere more than 1 mm off (the same check as an IFC import's): anything that differs more stays a reference. A wall's own parameters are checked against its body too (Revit's width and location line, a floor's thickness; Lapin's layers): if they disagree, the body wins and the object stays a reference. **Curtain walls, railings, stairs and roofs** are read by what their bodies say: a curtain wall Revit sends with no body of its own, its mullions and panels as objects of their own, becomes one Lapin curtain wall of their grid and sections; a railing comes in with its top rail and handrails (sent apart by Revit) as one Lapin railing of its rails, posts and balusters; a straight monolithic stair becomes Lapin's concrete stair; a roof Lapin's roof of its planes. A glass door in a curtain wall's cell (Revit's "Doors_Sgl_Glass_No_Frame") comes in as a Lapin curtain wall door in that cell, filling it and standing on the bottom member as Revit's does, of a frameless glass type as thick as its glass, its fittings not modelled; it keeps its own GlobalId and is measured by its glass, as a door is. A double door of framed leaves with no frame (Revit's storefront "Doors_Dbl_Glass") comes in as a curtain wall door of a [type with no frame](doors-windows.md#no-frame), its leaves and glass as Revit's, measured by them and their shape; a storefront whose transoms stand over some bays only, or whose top member runs over the end mullion, comes in with [those segments left out and that corner joined](walls.md#editing-the-grid-generate-then-unlock). Each is measured by its parts against what came in, and stays references when it differs or when Lapin cannot make it yet (a curtain wall with a window in a cell, a door in a frame, a grid line with members over part of a bay, or bottom and top members of another section; a railing of several runs or with glass panels; a stair with a landing; a flat roof whose layers did not come). Walls, floors and roofs take the layers of their Revit type (Revit's **Structure**: each layer's material, thickness and function, the core where Revit says Structure), with a wall's exterior on the side Revit's is; a curved wall comes in along its Revit arc; a flat roof comes in as a deck under its covering. A recess in a wall (a beam pocket, even at the wall's end) comes in as an opening of its own outline in plan, cut from its sill to its head, not a hole through the wall. A wall whose top steps through its whole thickness comes in with its own top along its length (as you would set it in Lapin), and a notch open at the top or at an end through part of its thickness (a ledge along one face, a beam seat) as such a recess, from its floor up to the top. A wall that tapers (thinner at its top than at its base, one face upright and the other leaning: Revit's tapered walls, a retaining wall) comes in as Lapin's tapered wall: its base the body's, its **Thickness at top** the body's, its upright face the one that stays plumb; a step down through its whole thickness at its top comes in as a recess from there up, as a tapered wall has one top. A wall whose upper part runs on past its foot at an end (a corbel at its end) comes in with its whole upper outline and an opening from the floor where the foot is missing, tapered or plumb, stepped at the top or not; a plumb wall running into a tapered wall's leaning face comes in joined to it, its end on that face. Revit's **bar joists** (K-Series and LH-Series) are recognised too, as native open-web joists, with their webs as the lines Revit sent ([Steel](steel.md#open-web-joists)). A recognised element keeps its GlobalId, its group, its storey and its **Speckle** properties, and Lapin adds nothing of its own to it: no lintels, no reveals, no joins; a recognised floor cuts no wall, as the walls came. The dialog says how many objects were recognised, how many stayed references, and why.

Columns, beams and footings are read the same way, after the walls and floors, under the same check. A column is an upright prism: a rectangle, a regular polygon or a circle becomes a column of that section; any other section (a steel profile, a shaped concrete one) becomes a column of the section its body has, or of its type's catalogue profile (IPE 300, HEA 200…) when that is the body's to 2 mm. A beam is a prism lying along its axis, its section read the same way. A round foundation deeper than it is wide (Revit's drilled piers, sent as Structural Foundations) comes in as a native pile, read and checked as the IFC import reads a round one. A recognised column or footing cuts nothing it meets, as the elements came.

A door or window in a recognised wall becomes an opening in the native wall. The door or window itself becomes native only if a Lapin configurator makes its body as it came, within the same check; otherwise it stays a reference standing in the wall's native opening, and the dialog says so. The wall still has to pass with its opening: its body from Revit already has the hole.

Received again, a recognised element whose object did not change is left as it is; one whose object changed is recognised again in place, with the same GlobalId, or turns back into a reference (with the same GlobalId) if it no longer passes; one the version no longer has is removed.

**Storeys made from the levels.** A storey made this way is as high as the gap to the storey above it. The levels' elevations are read the way the version's geometry is, from the **Origin** chosen: from the project base point, its elevation is added to them. When most of the objects stand the same height off their levels (Revit can give its levels from the survey point and its geometry from the internal origin), the storeys are placed by the objects, and the dialog says by how much. A newer version renames and moves only the storeys it made, and only while nothing else stands on them: a storey with your own elements on it, or a recognised wall, keeps its name and elevation, and the dialog says so. A storey whose level is gone from the version is removed if it is empty, and kept if anything stands on it. A storey the project had is never renamed, moved or removed.

**A version sent from this project** (its objects are this project's own elements, by their GlobalIds) is not received over them: Lapin says so and offers **Receive as a copy**, which brings its objects in as references with ids of their own, beside the elements, which stay as they are. Received in another project, a model sent from Lapin keeps its elements' GlobalIds.

Not received yet: textures, the objects' edges, sloping or curved beams and curved walls as native ones.

## Lapin for the browser

**File → Export → Lapin for the browser (.html)…** writes the project as one web page, a single .html file you can send to anyone. It opens with a double-click in any browser (Chrome, Edge, Safari, Firefox), on any computer, with no internet and nothing to install:

- **3D**: the model as the 3D view shows it. Drag to turn it, right-drag to pan, the wheel to zoom; **Fit** shows it all. Pick a storey alone or with those below it; click an element to select it (Shift adds to the selection), then **Isolate** it or **Hide** it; **Show all** brings everything back.
- **Drawings**: the plans, sections, elevations and sheets you ticked, drawn as Lapin prints them, as sharp at any zoom. Drag to pan, the wheel to zoom, **Print** to print the one shown. Click an element on a drawing to select it: it is the same element in 3D.
- **Estimate**, when the project has one: its chapters and lines, the totals, marked *indicative* when it uses Lapin's own rough values. Click a column's heading to sort, type in **Filter** to find a line, click a line to select its elements.
- **Properties**: whatever is selected, with its class, type, storey, material, its properties and quantities.

![File → Export → Lapin for the browser](shots/html-export-dialog.webp)

In the dialog you choose which drawings go in (by default every one that shows an element of the model; a plan with only grids or marks is listed unticked, marked *(no element)*, and goes in if you tick it), the 3D model, the estimate, and **the project itself**. The page shows its size before it is written. The page speaks the language Lapin speaks when you export it.

![The page in a browser: the 3D model](shots/html-export-3d.webp)

![A plan in the page, a wall clicked showing its properties](shots/html-export-drawing.webp)

![The estimate in the page](shots/html-export-costs.webp)

With the project inside, the page is also the project: **File → Open** in Lapin takes the .html and opens the project it holds, unsaved; **Save** asks where to keep it as a .lapin, and never writes over the page. Without the project the page only shows the model, and Lapin does not open it. A web page that Lapin did not write is refused.

The page is a snapshot: what it shows is the project when it was exported, and nothing a reader does in it changes the project. It is as large as its parts: the project, the 3D model (about the size of a GLB export) and the drawings, with about 0.6 MB for the viewer itself.
