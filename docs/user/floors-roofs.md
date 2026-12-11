---
title: Floors and roofs
order: 40
summary: Draw floors and roofs by their outline, choose a roof's shape and edges, and cut openings.
---

<!-- video outlines-editing -->

## Floors

Choose **Architecture → Floor** (<kbd>SB</kbd>), then click the corners of its outline. Close the outline on the first point, or press <kbd>Enter</kbd>. A floor is made of layers too, set in **Architecture → Floor types**. A layer of a floor type may have a thickness of 0 (a waterproofing, paint): it builds nothing, is drawn as a line in sections and is measured by the floor's area.

In **Floor types**, the layers run from the top down. The arrows at the end of a layer's row move it up or down one place (they are buttons, reachable with <kbd>Tab</kbd>), and **Reverse layers** runs the whole build-up the other way, so the top layer goes to the underside; it asks first, because every floor of the type turns over once the type is saved.

With **View → Interface… → Use the new dialog frame** ticked, **Floor types** opens in the dialog frame (see [Interface](interface.md)): the **Layers** tab has the **Kind** group (layered or beam and block, and **In IFC**) and the layers as a stack of rows, as in **Wall types** (the material with its **Pick…** list and hatches, the thickness, **Core**, the arrows and the bin; a chevron opens **Priority**, **Category** and **Note**), with **Total** and **Reverse layers** at its foot, and the **Data** tab the mark, the Structural tick and the parameters. Floor types have no preview in either layout.

![The layers of a floor type, with the arrows and Reverse layers](shots/floor-types.webp)

In **Floor types**, each layer has a **Priority** (0 to 100) and a **Category**, as a wall type's layers do. A wall layer that goes down into the floor (**Into floors** in **Wall types**) passes the floor's layers of a lower priority and stops on the first as high or higher. Empty, the priority is the material's in **Manage → Project settings… → Cut order**, else 50 for the core and 0 for the other layers. A layer marked **Finish** goes when a view leaves out the floors' finishes.

**What a floor is in IFC.** In **Floor types**, **In IFC** says what the type's floors are when written to IFC: **Floor (FLOOR)**, the default, **Ground floor slab (BASESLAB)**, **Roof slab (ROOF)** or **Landing (LANDING)**. It is the PredefinedType of each IfcSlab and of its IfcSlabType, and Lapin reads it back from the file, its own or another program's. A ground floor slab written BASESLAB is offered as a slab on the ground by programs such as CYPECAD MEP, and Lapin's thermal check takes it as a floor on the ground. A single floor can say its own: select it and pick **In IFC** in its properties (**The type's** goes back to its type's). Changing the type's choice changes every floor of the type that does not say its own; a floor given another type takes that type's, unless it says its own.

![In IFC in Floor types: a ground floor slab](shots/floor-type-ifc-kind.webp)

**Cut by layers** in **Manage → Project settings… → Cut order** makes walls and floors meet layer by layer, as Archicad does: where a wall stands into a floor, each of the wall's skins and each of the floor's layers is cut only by the other's layers whose material ranks higher in the cut order's materials (a material without a priority there takes its element's rank; on equal ranks the floor cuts the wall). So a floor's concrete runs under a wall whose brick ranks lower and takes its foot, while the wall takes the floor's screed and finish. Off (the default), whole elements cut each other by their ranks, as before. A project received from Archicad has it on, with Archicad's building-material priorities.

To change the outline, select the floor and drag its corners. To add a corner, hold <kbd>Ctrl/⌘</kbd> and click the small diamond in the middle of an edge, or right-click the selected floor near an edge and choose **Add corner here**: the new corner goes where you clicked. To remove one, <kbd>Ctrl/⌘</kbd>-click it, or right-click it and choose **Remove corner** (an outline keeps three corners at least). Each is one undo step, and the same works on floor openings, roofs, rooms and balconies. **Floor opening** (<kbd>SH</kbd>) cuts a hole in a floor, for a stair or a shaft.

To grow or shrink the whole outline at once, every edge by the same distance (Archicad's *Offset all edges*), hold <kbd>Shift</kbd> and drag the diamond in the middle of any edge: the outline follows the cursor live, in a plan or in 3D, and the distance can be typed while dragging (<kbd>Enter</kbd> puts it there). Or right-click the selected floor and choose **Offset outline…**, then type the distance: positive goes outward, negative inward. Straight edges stay parallel and meet again at their corners; a curved edge stays an arc about its own centre, and where an arc meets another edge at a corner, growing rounds that corner. An offset that would make an edge vanish or the outline cross itself is refused, with the reason at the cursor. It works on floors, floor openings, ceilings, roofs (each edge keeps its eave or gable rule), rooms and balconies, and on several selected at once; each is one undo step.

![A floor's outline offset by Shift-dragging an edge's middle](shots/floor-offset-outline.webp)

### The edge palette

Click (don't drag) the diamond in the middle of a selected floor's edge, or anywhere along the edge itself, and a small palette of icons opens beside the point, as Archicad's pet palette does. For an **edge** it offers:

- **Insert new node**: a corner where you clicked.
- **Curve edge**: the edge becomes an arc through the cursor; click to set it, or type a length.
- **Edit segment using tangent**: an arc that stays tangent to the edge before or after it, at the end the cursor is nearer; click to set it.
- **Make straight** (on an arc edge).
- **Offset edge**: the edge moves parallel to itself, its ends sliding along their neighbours; click where it goes or type the distance.
- **Offset all edges**: the whole outline, as Shift-drag does; click or type the distance.

Click a **corner** instead and the palette offers **Move point** (click where it goes, or type the length and angle), **Fillet** and **Chamfer** (type the radius or distance; only where two straight edges meet), **Remove point** and **Offset all edges**. While a choice follows the cursor, <kbd>Esc</kbd> puts everything back; <kbd>Esc</kbd> or a click elsewhere closes the palette. Each choice is one undo step. The palette works the same on floors, floor openings, ceilings, roofs, rooms, balconies, platforms, hardscape and terrain outlines, and on drafted polylines (see *Drafting*). On a wall or a beam, click the grip in its middle or its axis: **Insert new node** splits it there, **Curve edge** bends it through the cursor, **Make straight** straightens it and **Offset edge** moves it parallel; a wall's end joined to another offers **Fillet** and **Chamfer** of the two walls.

A corner or a point with a height of its own (a hardscape's corner, a terrain's point, a corner of a terrain whose outline is its points) writes its number and its elevation at the palette's start and offers **Elevation**: type a new one, relative to ±0.00 or as an altitude. A hardscape's edge offers **Kerb on this edge**, drawn pressed while the edge has one (see [Site](site.md#hardscape)).

**The outline being edited.** While the cursor is on a corner or a side of a selected outline, while you drag it, and while its palette is open, that outline is drawn over in its own colour (magenta by default), only that one: a terrain's boundary and its parcel, or a floor and the room under it, are told apart at a glance. Its colour and thickness are yours in **Preferences → Appearance → Outline being edited**.

![The edge palette beside a floor's edge: Insert new node, Curve edge, Edit segment using tangent, Offset edge, Offset all edges](shots/edge-palette.webp)

### Curved edges, fillets and round floors

The **Floor** tool's bar, in the command line, draws the outline as a **Polygon** (its corners clicked), a **Rectangle** (two opposite corners), a **Rotated rectangle** (three clicks: the start of its first side, a point giving that side's direction and length, then the width, typed or clicked; the length and angle of the first side and the width can be typed in the box by the cursor), a **Circle** (its centre, then a point on it) or **Inside walls** (a click inside the walls that close round it; the floor goes up to their faces). In a polygon, **Lines (Space)** turns into **Arcs (Space)**: the next edges are arcs, each going on tangent from the edge before, until you press <kbd>Space</kbd> again. **Floor opening** and **Ceiling** have the same bar.

![A floor drawn as a rotated rectangle: the first side clicked, the width following the cursor](shots/rotated-rectangle.webp)

![The Floor tool drawing a circle beside a floor](shots/floor-shapes.webp)

The same bar serves every outline tool (floor, floor opening, ceiling, hole, room and balcony by outline, platform, parcel), and three of its choices take the whole outline with one click: **Inside walls** (the walls that close round the point), **From drawn shape** (the smallest closed drafted shape round the point: a closed polyline, a rectangle or a circle, a circle staying round) and **From room** (the room round the point, with its curved edges). Along a curved wall or curtain wall, **Inside walls** and **From room** give its face as one true arc edge, not as many short straight pieces: the floor's outline has an arc grip there, its area is the exact one, and a ceiling made by a click in a room keeps the arc too.

![The outline tools' bar, From drawn shape chosen](shots/outline-sources.webp)

### Trace building

To put one floor under the whole storey, choose **Trace building** in the **Floor** tool's bar and click anywhere on the plan (inside the building, or on one of its walls). Lapin finds the walls of the active storey that close round the building and puts the floor's outline on the **exterior face of their core**: the layers outside the core (insulation, render, cladding) are left out, and a wall type with no layer marked core uses its thickest layer. Walls that enclose nothing are left out too: a stub standing out from a wall, a fence, a garden wall standing free. Curved walls give curved edges, and walls of different thicknesses meet at the corners of their own cores. The floor is an ordinary floor of the type chosen in the tool, one undo step, edited afterwards like any other.

When the walls leave a gap (two wall ends less than 1.5 m apart, or a wall stopping short of another), nothing is made: the message names the gap and where it is, so you can close it or join the walls. A gap inside the building (a passage beside a partition) does not matter. With two buildings on one storey, the one you click inside is traced; a click outside both takes the larger. A courtyard closed by walls is not made a hole: it cannot be told from a room; cut it afterwards with **Hole in the outline**.

![A floor traced on an L-shaped building: the stub and the free-standing wall left out](shots/floor-trace-building.webp)

For a floor, a floor opening, a ceiling and a room by outline the bar also offers **Ellipse**: its centre, the end of one semi-axis, then the other. The outline's edges run along the true ellipse (four quarter edges), measured exactly; a corner moved off the ellipse turns its two edges straight, and a corner beside an elliptical edge is not filleted. IFC carries it as an IfcEllipse. **From drawn shape** takes a drafted ellipse the same way. A floor's or a ceiling's own hole (**Hole in the outline**) takes an ellipse too. Offsetting the whole outline (Shift-drag, **Offset outline…**) turns an elliptical edge into the true curve at that distance, laid in short straight edges (the curve at a distance from an ellipse is no ellipse); inwards it stops before the curve would fold at the ellipse's tightest bend.

![An elliptical floor being drawn beside a drafted ellipse](shots/ellipse-floor.webp)

An opening through a floor (a stairwell, a shaft) is **Architecture → Opening** set to **Floor opening** (<kbd>SH</kbd>): its outline drawn inside the floor, as a polygon whose edges may be arcs, a rectangle or a circle.

Any edge of a floor, a floor opening or a ceiling can be curved. Right-click the selected floor near an edge and choose **Make arc**: the edge bulges out by an eighth of its length, and a round grip appears at the middle of its arc. Drag that grip to bend the arc through the point you want (the diamond, now in the middle of the chord, still moves the edge). **Make straight** turns it back into a line. A corner between two straight edges can be rounded or cut: right-click it and choose **Fillet corner…** (type the radius) or **Chamfer corner…** (type how far back along each edge). The corner becomes two, where the arc or the cut meets its edges; a radius too large for the edges is refused. Each is one undo step.

![A floor with a curved edge and a rounded corner](shots/floor-curved-edge.webp)

The floor is built along its arcs, no chord more than 1 mm off them, in 3D, plans and sections; its area and perimeter are measured on the true arcs. A layer that goes past a curved edge (see [Layer extents](walls.md#layer-extents)) follows the arc. An opening can have curved edges too, and a curved floor can have openings. In IFC the floor carries its outline with its true arcs as its footprint (an IfcIndexedPolyCurve with arc segments), beside its body. A roof's edges can be curved too (see *Curved edges and rounded corners* under Roofs): each keeps its own eave or gable rule along the whole arc.

A floor or a ceiling can have **holes of its own**: islands cut out of its outline, part of the element, not openings of their own. Choose **Hole in the outline** in the **Opening** tool (under *In a floor*) and draw it inside the floor (or the floor or ceiling selected) with the same bar: a polygon whose edges may be arcs, a rectangle or a circle. Selected, the floor shows each hole's corners and edges as grips, with the same right-click (**Make arc**, **Fillet corner…**, **Chamfer corner…**); the cross in a hole's middle drags it, and its right-click offers **Remove hole**. The floor is built round its holes and its area leaves them out, measured on their true arcs; a hole must lie inside the outline, apart from the others, and an outline changed so that it no longer holds one is refused. In **Edit sketch** the holes are loops of the sketch too: draw another closed loop inside and **Finish sketch** makes it a hole (the largest loop is the outline). In IFC the holes are more curves of the floor's footprint, read back as holes. A platform (**Site → Hole in platform**) takes holes the same way: the ground inside a hole keeps its own levels.

![A floor with a rectangular and a round hole of its own, selected](shots/floor-holes.webp)

#### Edit sketch

For more than a corner or an arc, right-click the selected floor (or floor opening, or ceiling) and choose **Edit sketch** (also **Studio → Edit sketch**). Its outline opens as a sketch on a plan of its own, one line or arc per edge, its corners held together, the floor itself hidden there; a bar over the plan says whose sketch it is and holds Draft's tools and the constraint tools (the same bar as every sketch: a part's, a sketch on a face). Draw and change it with them or the **Draft** tab (Line, Arc, Fillet, Trim, Extend, Offset…), and constrain and dimension it with **Studio → Constraints** (see [Sketch constraints](sketch-constraints.md)): change a dimension and the outline follows. **Finish sketch** writes it back to the floor in one undo step, the floor keeping its identity (its GlobalId); **Cancel** leaves the floor as it was. The sketch must be one closed outline (its edges end to end, or a circle alone); otherwise Finish says what is open.

While the sketch is open it is in **sketch mode**, as a wall's profile is: the rest of the model is drawn halftone on the plan and faded in 3D, and cannot be picked or box-selected, so a click never takes a wall instead of the outline, but its lines stay to snap to; the outline draws in the project's sketch colour (magenta unless changed in **Manage → Object styles → Hidden lines**). **Show in 3D** on the bar puts the same sketch on its level in the 3D view, with the same tools and grips on its points; **Open in 2D** goes back to the plan. Gone to another view meanwhile, the bar over it says what you are editing and **Back to the sketch** returns. A stair's sketch and a part's own sketch work the same way.

![A floor's outline edited as a sketch: a fillet and a dimension](shots/floor-sketch-edit.webp)

The sketch, with its constraints and dimensions, stays on the floor (it goes to IFC with the floor's design intent, in Lapin_Intent), so **Edit sketch** opens it again as you left it. If the outline was changed since by its grips, the sketch starts again from the outline as it is, without its constraints. A floor recognised from an IFC file gets a sketch only when you edit it; one kept as a reference is not edited this way.

![The floor after Finish sketch](shots/floor-sketch-done.webp)

A floor drawn outside the walls, in front of a door, is a porch. For the steps up to it, see [Stairs](stairs.md).

A floor's layer can also go on past its outline, or stop short of it, all round or at one edge, typed in its properties or dragged in a plan or a section with **Edit layers**, and a floor type can give its floors their extents: see [Layer extents](walls.md#layer-extents). Roofs have no layer set yet (their covering, deck and framing are parts of their own), so they have no layer extents.

### A finish on a floor's edge

A floor's edge shows its layers, each in its own material, in 3D, sections and elevations. To give the edge a finish of its own (a paint, a render, a stone or metal cover over the slab's front), paint it with the **finish painter**: **Interior → Finish painter** (<kbd>FP</kbd>), choose a finish in the palette (a surface finish, a room finish's walls, or **A material** with its thickness and **Paint with it**), then click the floor's edge in the 3D view. With **Whole face** on, the brush paints the whole edge, corner to corner, top to bottom; otherwise it paints the part under the cursor, and **Split by line** or **Split by rectangle** on the edge divides it first (only the concrete band, say). Each edge of the outline is a face of its own. The finish is a body of its own material from the edge outward, drawn and hatched in sections and elevations, measured (its area and volume, in **Interior → Surface finishes schedule** and the estimate) and exported to IFC as an IfcCovering (CLADDING) related to the floor; each click is one undo step. It stays on its edge when the outline changes: a corner moved, added or taken away, an arc, a fillet, a split (each part along the painted edge keeps it). A curved edge (an arc, a rounded corner) is one edge: a click anywhere on it paints it whole, round the curve (with **Split by line** on it first, its parts are painted one by one). See [Finish painter](rooms.md#finish-painter).

![A floor's edges painted with a render of their own, in the finish painter](shots/floor-edge-finish.webp)

**Finish edges…: a balcony or an exposed slab finished like the walls.** Select the floor and choose **Finish edges…**: in its right-click menu (in 3D, right-click on the edge itself and that edge comes ticked), under **Edge finish** in its properties, or **Interior → Finish edges…**. The dialog lists the floor's edges, each with its length, the way it faces and what is on it now; tick the exposed ones (**All edges** or **None** to start from). Choose the **Edge finish**: the first in the list are the **Wall finishes**, each wall type's finish outside its core (**exterior**: a render, plasters, an ETICS) and inside it (**interior**), so the slab's front takes exactly the walls' build-up and follows the wall type when you change it; the project's surface finishes, a room finish's walls and the library come after. Tick **The underside (soffit) too** to plaster it as well, with a finish of its own (a ceiling's, or Lime plaster 25). **Finish edges** paints all of it in one undo step; **Clear finish** takes the finishes off the edges ticked (and the soffit, when ticked). Each edge is finished whole, from the bottom of the floor to its top; it comes down over the soffit's finish, so the render wraps the plaster's end as on site, and two finished edges meet in a mitre at a corner (outside or inside), so nothing is missing or doubled. A curved edge is one row in the list, its length the curve's: its finish runs round the curve without a break and carries on into the straight edges next to it when they are finished too; next to an edge left bare it ends square. To finish only part of an edge, split it in the finish painter. The finishes are the finish painter's own: drawn in sections and elevations, in 3D, measured in the surface finishes schedule and the estimate, and exported to IFC as IfcCovering (CLADDING on the edges, CEILING under the floor).

![Finish edges…: the front and the sides of a balcony slab ticked, the wall type's exterior finish, the soffit too](shots/floor-edge-finish-dialog.webp)

![The balcony's edges rendered like the facade, coming down over the soffit's plaster, mitred at the corners](shots/floor-edge-wrap.webp)

![A floor with a rounded corner: the ETICS on its edges runs round the curve and on into the straight edges without a break](shots/floor-edge-finish-curve.webp)


### Beam-and-block floors

A floor type can be of **beam and block** instead of plain layers: precast joists (a POT joist, say) laid side by side at a spacing, ceramic infill blocks (MIAKO) between them, and a cast concrete topping over them. In **Floor types**, set **Kind** to **Beam and block** and fill in:

- **Preset.** A few systems to start from (POT + MIAKO 19/62.5, 19/50, 23/62.5, 25/50, a self-supporting I-joist + block 25/70, and doubled I-joists + block 25/81). They are indicative: check the maker's tables and change any size; once a size is changed the preset reads **Own sizes**.
- **Joist**: the foot's **Width** and **Foot height**, the **Web width**, the joist's **Height**, its **Spacing** axis to axis and its **Material**. A self-supporting I-joist (the precast joists used with no formwork, for a ventilated ground floor) also has a **Top flange width** and **Top flange height** at its top: no wider than the foot, wider than the web; 0 (the default) is the inverted T.
- **Joists per rib**: 1, or 2 for heavy loads (a car park, say), the two joists laid side by side in each rib at a wider spacing. **Gap between joists** sets the distance between the two feet, cast in concrete; 0 (the default) lays them touching, as they usually are. The **Spacing** is then from rib to rib, and the blocks bear on the ribs' outer feet.
- **Infill block**: its **Height**, its **Length** along the joists and its **Material**. Its width is the gap between the joists' feet (with two joists a rib, between the ribs).
- **Topping**: its **Thickness**, its **Material**, and the **Mesh** in it (a name, measured by the floor's area; empty, none).
- **Span**: the joists run the short way of the floor, along x, along y or at an angle; the **Bearing** is how far they go into the supports past the floor's edge (125 mm by default), so draw the floor to the supports' faces.

The **Depth** is worked out: the block and the topping. It is the type's core, set by itself when the type is saved; the layers over it (a screed, a finish) stay as they are. Beside the fields the engine lays out a sample floor with an opening, in plan and in section, as it will build yours, and counts its joists and blocks (and its ribs, with two joists a rib).

![A beam-and-block floor type, with its plan and section](shots/beam-block-type.webp)

![Two joists a rib: the section shows them side by side](shots/beam-block-double.webp)

A floor of the type is built of its joists (each from edge to edge and into the supports), whole blocks from the start of each row and one cut at its end, and the cast concrete: the topping, the ribs over the joists' feet, the strips at the sides and, round an opening, the headers that take the joists stopped short of it. Its properties set its own **Span direction**: the type's, or across one of its edges (the edge the joists bear on). A plan draws the span arrow and, in a detail plan, each joist's axis; a section cuts the joists, the blocks and the concrete, each hatched by its material.

**Beam and block floors** in the schedules lists, per floor, the joists by their ordered length (rounded up to 250 mm; with two a rib, each joist counted), the whole and the cut blocks, the cast concrete and the mesh's area; the floor's quantities carry the same (**RibCount** too with two joists a rib; each joist's properties name its rib). IFC writes the floor as an IfcSlab whose parts are the joists (IfcBeam JOIST), the blocks and the concrete (IfcBuildingElementPart), each of its material; a part keeps its GlobalId when the floor is rebuilt. Its IFC quantities (Qto_SlabBaseQuantities) are the floor's own, within its outline: the joists' bearings in the supports are left out of NetVolume and NetArea, so they never exceed the gross ones; the floor's **Lapin_BeamBlockQuantities** keep all it builds, the bearings too. For programs that skip a floor with no body of its own, see **Floors of parts** in [Import and export](import-export.md).

Your own catalogue comes in from a spreadsheet: **Import catalogue…** reads a CSV (one row a system, sizes in millimetres; **CSV template** gives the columns) and makes a floor type of each row, or changes the type of the same name, in one step to undo.

**Modify → Split element** on a floor or a ceiling asks for two points of a split line: it runs on past them and must cross the outline exactly twice. The floor becomes two floors; the part you clicked keeps the id (its GlobalId in IFC), arcs on the edges stay arcs (a cut arc stays an arc), and a floor opening goes with the part it lies in. An opening the line crosses refuses. **Modify → Trim/Extend elements** takes a straight boundary (a wall, a beam or a drafted line) and cuts the floor or ceiling there, keeping the side you click.

![A floor with a curved edge split along a line: the part on the right selected](shots/floor-split.webp)

A floor's own holes go to the part they lie in; a layer that reaches past a curved edge keeps doing so on both parts; a false ceiling's grid stays where it was, each light or diffuser in the part its cell lies in. A floor with an elliptical edge is not cut by a line.

A **roof** is split and trimmed the same way. Each part keeps the rules of its edges (eave or gable, pitch, overhang), and the cut is a gable with no overhang; the cut is allowed only where it leaves the roof as it was, each part's slopes standing where the roof's stood, as across a gable roof's ridge or along it. Elsewhere it is refused (*would change its slopes*): a part's slopes would rise to new ridges. Roof windows, dormers, roof cut-outs and downpipes go to their part. A barrel roof is not cut.

![A gable roof split across its ridge: two roofs, the same slopes](shots/roof-split.webp)

**Floor hatch in plan.** A plan hatches the top of each floor it sees below its cut with the surface pattern of the material of the floor's top layer: the pattern **Manage → Materials** gives it for elevations (its hatch, scale, angle and pen), the one elevations draw on the faces they see. The hatch fills the floor's outline as the plan shows it, its openings left out, under the walls, columns and everything the plan cuts, and on its own layer (FLOOR-HATCH), so sheets, the PDF and DXF print it. A floor the plan cuts (its top above the cut plane) is not hatched this way, nor one hidden in the view. Where a room has a floor finish, the finish lies on the floor and its own hatch is drawn there instead (see [Rooms](rooms.md)). A material with no surface pattern (concrete, by default) draws none. The view style's **Floor surface hatches** (**View → View settings**, **Manage → View styles**) turns it on or off: on in Architectural, off in Structural, MEP and Coordination. A project made before keeps its plans as they were, every style with it off: tick it to hatch the floors.

![A plan with a parquet floor hatched by its material, under the walls, the stair opening left out](shots/floor-plan-hatch.webp)

### Slopes and falls

A floor can fall to a drain, slope from an edge to a gutter, or follow level points and lines, while it stays one floor with its type's layers. Select a floor: its **Slopes** section in the properties starts flat and offers the tools; they are also in **Architecture → Slopes**. Each click is one undo step, and **Make it flat again** takes it all away.

- **Floor drain**: click on the floor and type how far the drain sits below the floor round it (20 mm by default). The outline stays at the floor's level and the floor falls from every edge to the drain. In the properties a drain can get a **grate** (a square at the drain's depth).
- **Channel drain**: two clicks along it; the floor falls to it from both sides.
- **Edge slope**: click near an edge and type its slope (`1.5 %`, `1:50`). It falls away from the edge; type a minus (`-1.5 %`) and it falls towards the edge instead, which makes the edge a gutter line. In the properties a slope can stop at an offset (**to the far side** by default), then the floor stays level. Several edges falling away from themselves meet in valleys, several falling towards themselves in ridges. A limit acts near its own edge only: on the part of the floor its slope covers, up to the valley or ridge where it meets the next edge's slope. There the floor stops at the limit and stays level, then comes down to that valley (or up to that ridge) as the other slope comes to it, mirrored; the other edges' slopes are not cut short by it, and the valleys and ridges stay where they were. A terrace with two gutters keeps the limit of one by that gutter, while the other rises on from its own. An edge with a limit and no other slope beside it stays level beyond its limit everywhere.
- **Level point** and **Level line**: the floor passes through them, at an offset from the floor's top (`-20`) or at a level (`=3.18`, which stays where it is when the storey or the floor moves). A line is a ridge or a valley straight between its ends.
- **Floor slope arrow**: the whole top as one plane, from the high end to the low end.
- **Floor region**: an outline drawn inside the floor with its own offset (a sunk shower tray) and its own slopes and drains. It steps from the rest along its outline. A region must lie inside the floor; to give a part that runs to the floor's edge its own slope, split the floor (**Modify → Split element**): each part keeps the slopes on its side, a level line across the cut is cut there at its height.
- **Slope this room**: click in a room. The floor under it takes a region on the room's outline with a drain at its middle; the region follows the room when its walls move. A room that covers the whole floor shapes the floor itself.

![A bathroom falling to a drain: the arrows with their grades and the drain's level](shots/floor-slopes-bathroom-plan.webp)

![The same bathroom at 1:100: the drain and the region's outline, without the arrows and levels](shots/floor-slopes-bathroom-plan-100.webp)

**Made by** says how the floor follows its slopes:

- **Sculpting a layer** (the default when the type has a layer above its core): one layer takes the falls in its thickness, a screed to falls, and the layers above it follow at their own thickness; the core and what is under it stay level. The **Sculpted layer** is by default the screed above the core (else the layer just above it); any layer with a thickness can be chosen. Its **Minimum thickness** (30 mm for a screed, else 10 mm) is never gone below: where the falls would go lower, the layer stays at its minimum and the properties say over how much area (*Screed: held at its 30 mm minimum over 8.0 m²*).
- **Bending the whole floor**: every layer follows the slope at its own thickness, the underside too, as the core plane of a sloped slab. Thicknesses are measured plumb, so volumes stay area × thickness; at a few percent the difference from the thickness across the slope is under 0.05 %. A beam-and-block floor is not bent: sculpt its screed.

![A section through the bathroom's drain: the screed thinner towards the drain, the slab level under it](shots/floor-slopes-bathroom-section.webp)

The falls are exact: every fold where two planes meet is an edge of the floor's body, so sections cut the sculpted layer as a wedge, the 3D view shows the real top and the quantities are the solids' own. A plan of the floor's storey draws the drains and channels, the level lines and the regions' outlines, and at **1:50 and larger** an arrow down each plane with its grade and the levels of the drains, points and lines' ends (and the highest and lowest points of a sloped floor); at 1:100 and smaller the arrows and levels are left out. **Floor slope marks** in **Manage → Drafting standards** changes that scale (1:20, 1:50, 1:100, 1:200 or every scale). An arrow that would cover a room's stamp is moved clear of it.

![A terrace falling 1.5 % from the house to a gutter line](shots/floor-slopes-terrace.webp)

![A terrace with two gutters: the south slope stops 1 m out and stays level, the east one rises on from its own gutter to the ridge](shots/floor-slopes-two-gutters.webp)

The floor's quantities gain, per layer, its **Average thickness** (its volume over its plan area), **Least** and **Greatest thickness**, and for the floor the **Surface area (on the slope)**, the **Fall** (highest less lowest) and, for a single plane, its **Slope**; the gross volume is the shaped build-up's. In IFC the floor is still an IfcSlab with its IfcMaterialLayerSetUsage; its layers' bodies are the shaped solids, and its slopes travel in its `Lapin_Intent`, so Lapin reads them back as slopes.

![A floor's Slopes section: made by sculpting the screed, its minimum, a drain and an edge slope](shots/floor-slopes-properties.webp)

## Roofs

Choose **Architecture → Roof** (<kbd>RF</kbd>) and click the outline of the walls under it. Lapin builds the roof over that outline, at the top of its level.

![A house with a gable roof in the 3D view](shots/house-3d.webp)

Select the roof to change it in the properties panel:

- **Shape.** Hip, gable, shed, mansard, barrel or flat. A barrel roof is a curved vault between two gable ends; **Barrel: rise** sets how high it rises at the crown, at most half its span.
- **Pitch and overhang** for the whole roof.
- **Ridge direction (gable, shed)**: auto, x or y. A shed roof's ridge is its high side: on x it falls towards −y, on y towards −x; **Shed: flip the slope** makes it fall the other way.
- **Each edge** with its own kind (eave or gable), pitch and overhang. A mansard with gable edges is a gambrel.
- **Style.** The roof styles give a whole look in one choice: the covering, the eaves, the gutters and downpipes.
- **Covering material.** The covering is made of a project material, the covering's own by default (Clay tile, Metal sheet, Slate…), made in the covering's colour the first time a roof needs it. Pick another one in the properties or in the configurator's **Covering and drainage**; changing the covering changes it too, unless you chose one. Elevations and sections hatch the covering by that material (tiles, shingles and slates in level courses, metal sheet in vertical seams, unless you give it an **Elevation** hatch of its own), a section draws the cut covering with the material's section hatch, and IFC, the quantity takeoff and the estimate list the covering under its material.
- **Covering thickness.** Empty, the covering is as thick as the catalogue's (a membrane 2 cm, metal sheet 3 cm, tiles 5 cm…); type one to give it its own. A roof imported from another program keeps its file's.
- **Deck.** A flat roof, a barrel vault and a roof with **Structure** none have a deck under the covering, a part of its own: **Deck material** (Reinforced concrete by default, made the first time a roof needs it) and **Deck thickness** (16 cm by default), in the properties or in the configurator's **Framing**. The covering lies on it, so the roof stays as thick as the two together. A section draws two bands, each hatched by its material; roof windows go through both; a wall attached to a flat roof rises to the deck's underside; IFC writes the deck and the covering as two roof slabs of their materials, and the quantity takeoff and the estimate measure the deck (area and volume) and the covering (area) each under its material. The properties show these two fields only on a roof without framing, and the rafters' fields (sections, spacing, grade, purlins, tails) only on a framed one; a field that applies to one shape only (the mansard's, the vault's rise, the shed's flip) shows on that shape.

![A roof's properties](shots/roof-properties.webp)

**Metal tiles and panels.** A roof's **Panels** section covers it in a metal tile or panel profile: Lapin lays the panels on its slopes, says what to buy by length and draws them as the covering. See [Roof panels](roof-panels.md).

![A flat roof in section: the concrete deck and the covering over it, each hatched by its material](shots/roof-deck-section.webp)

**Roof configurator** (the button beside the style, or **Architecture → Roof configurator** with a roof selected) gathers everything in one place: the styles on the left, then the shape and its edges, the covering and drainage, the framing and the openings, over a plan of the roof (click an edge to make it auto, an eave or a gable) and, for the framing, a section across the ridge with the truss or couple at the middle. Pick a style to start from and change any field by hand; **Apply** makes it one undo step. **Save as style…** keeps the roof as it is configured as a style of the project, listed under **Project** above the catalogue's (and in the properties panel's list) for other roofs and new ones; **Update style** saves the changes into it again, and every roof of the style follows. A project style can be renamed or deleted; its roofs keep how they look.

**Roof types.** A roof can be of a type (an IfcRoofType), as a wall or a floor is: pick it in **Type** at the top of the roof's properties, or **No type**. **+** beside it makes a new type from the roof: it keeps the roof's build-up (the covering and its material, the deck, your own layers, the framing and its sections, the gutters and snow guards) but not its shape, pitches, overhangs or outline, which stay each roof's own. A roof given the type takes its build-up; after changing a roof, **Save** beside the type puts its build-up into the type again, and every roof of the type takes it. Under **Type parameters** in the properties go the parameters every roof of the type shares (Pset_RoofCommon's, such as IsExternal or FireRating, and your own sets, such as a code), so they are set once rather than on each roof. IFC writes the type as an IfcRoofType with its property sets and Lapin reads it back. The project's roof styles stay as they are, beside the types.

![The roof configurator](shots/roof-configurator.webp)

**Gutters and downpipes.** In the configurator's **Covering and drainage** the gutter takes its size, how far out of the eave and how far below the covering it hangs, its fall to the outlets (mm/m) and its end caps; the edges' table switches each eave's gutter on or off. The downpipes start as the roof's own, one every 10 m of gutter run, at the run's ends (a curved eave, and the straight eaves a rounded corner runs into, is one run; where two runs meet at a corner they share its downpipe); **Make them editable** turns them into elements, and **Architecture → Downpipe** adds one with a click on a gutter. A downpipe's grip slides it along its gutter only; its properties set its diameter, the shoe at its foot and its route, a chain of segments each with its length and its angle from the vertical (towards the wall), the last one down to the ground. In IFC a gutter is an IfcPipeSegment GUTTER and a downpipe a rigid segment named Downpipe.

**Mitred corners.** Gutters of eaves that meet at a corner at the same height are cut at the angle of the corner and joined, with no end caps there; a gutter that goes on in a straight line is one run.

The walls on the roof's level stop under it and rise to its gables by themselves, under a curved roof too. A wall on another level follows the roof after **Architecture → Attach to roof** (<kbd>AR</kbd>): select the walls, then click the roof. The same tool takes any other body over the walls: a Studio solid, a slab, a beam, an element imported from IFC. The walls rise to its underside and are cut along it, whatever its shape. **Detach from roof** undoes it.

**Where two roofs meet.** A roof under another one (a lean-to or a wing a storey lower) ends where it reaches the upper roof's soffit or fascia; where it stays below them, under a deep eave, it runs on to the wall, as it is built. Two roofs at the same height (an L-shaped house with two ridges) meet where their coverings cross: the higher one is kept, the other gives way, so the upper roof's eave stops at a wing it runs over. To run a lower ridge into a higher roof, draw the lower roof's outline on past the wall, into the higher roof: it ends on the valleys. The whole depth of the roof gives way (covering, deck, rafters, plates, gutters), and its areas and line lengths in the takeoff follow. A roof imported from IFC is never cut. To keep a roof apart from the others, untick **Meets other roofs** in its Properties (or in the Roof configurator's Shape tab): it then neither cuts the other roofs nor is cut by them, in plans, sections, 3D, the takeoff and IFC. A roof whose wall plate is lower by more than 5 cm is a roof under the other one, which only the lower roof gives way to.

**Architecture → Opening** set to **Roof window** or **Dormer** adds an opening to a roof: click on a slope. They belong to the roof. Select the roof, and each one shows its grips in plan. Drag the grip at its middle to move it on the roof. Drag a roof window's edge or corner grips to resize it on its slope (the opposite edge stays where it is; you can type the length as you drag). The width runs along the eave and the length up the slope, measured on the slope. A dormer has a grip at each side for its width. A change that would not fit on the roof is refused. To remove one, right-click its grip and choose **Remove roof window** (or **Remove dormer**), press **Delete** while the cursor is over its grip, or **Ctrl/⌘-click** its middle grip. The roof's properties list them too: type a window's width and length there, or click **×** to remove it. A dormer's roof is covered in the roof's covering material and measured with it: the roof's quantities list the **dormer covering** apart (the area of its slopes, the number of dormers), so the quantity takeoff by material, the estimate and a planning task on the covering count the roof's slopes (less the dormers' notches) and the dormers' roofs, each once.

![A roof window's grip on the selected roof](shots/roof-window-grip.webp)

### Roof cut-outs

A **roof cut-out** is a balcony recessed into a slope (a roof terrace, in German *Dacheinschnitt*). **Architecture → Opening** set to **Roof cut-out**, then a click on a slope: the click is the middle of its front line. The tool's Properties set what it is put with: a preset, its width and depth, its front and its guard. Like a roof window or a dormer it belongs to the roof, so it moves, turns, mirrors, copies, splits and goes to other storeys with it.

Its **width** runs along the eave, outside to outside of its side walls; its **depth** is measured in plan, from its front line up the slope to its back wall. Its **front** is either **set back up the slope**, where you clicked, leaving a strip of roof below it whose cut edge becomes its parapet, or **at the eave**, the slope opened down to the eave. The roof's covering, deck, layers, rafters, purlins and snow guards stop round it; the rafters it cuts stand on trimmers above and below it, and the timber schedule counts them.

The balcony is built with it: its **floor** (of a floor type, or a thickness of its own) falling towards the front (1.5 % unless you say), two **cheek walls** from the floor up to the roof's top, a **parapet** across the front, a **railing** where the parapet is lower than the guard's height (1 m), and the roof's covering returned over the walls' tops. The floor's level is either **under the roof at the front** (the parapet's height, 1 m to start with) or **over the storey** (from the top of the roof's storey; 0 for a cut-out at the eave, so its floor is the attic's). Its **back wall** is a real wall, on the storey at the floor's level, from the floor to the roof's underside: put a door or a window in it as in any wall. It follows its cut-out when the cut-out or the roof changes, and goes with it. Delete it, and the cut-out builds its back wall with the roof instead; change its type, and the cut-out's walls take that type. Part of the depth can stay under the roof (**Roof kept over the back**).

Select the roof: the cut-out shows a grip at its middle to move it, one on each side for its width and one on its back for its depth. The roof's properties list it with its width and depth; the gear button beside it (or **cut-out…** in the Roof configurator's **Openings** tab) opens its own settings, with presets and a section through its middle as the engine builds it. A cut-out that does not fit is refused with the reason: within 150 mm of the slope's edges (a ridge, a hip, a verge, a valley), over another opening, a floor over the roof at its front, under 1 m clear at its back wall (under 2 m it says so). The roof's quantities count the cut-outs, their floors, their walls and their railings; in IFC the roof is written cut, the floor is an IfcSlab, the walls IfcWall, the parapet an IfcWall PARAPET and the railing an IfcRailing, each with a GlobalId that stays as the cut-out is changed.

![A gable roof with a cut-out at the eave: its floor, its side walls, its railing and a door in its back wall](shots/roof-cutout-3d.webp)

![A roof cut-out's settings, with the section through its middle](shots/roof-cutout-dialog.webp)

### Slopes, curves and layers

**Slope markers.** Select a roof in plan and each edge shows a marker a little inside it: an arrow with the pitch (for example 30°) on an eave, a bar with **G** on a gable. Click a marker to turn that edge into a gable or an eave; click again to go back to the roof's automatic choice. A marker drawn in the accent colour is an edge you set by hand. A flat or barrel roof shows none.

**Curved edges and rounded corners.** A roof's outline takes arcs and rounded corners as a floor's does (see *Curved edges, fillets and round floors* above): drag the grips of its edges and corners, or type an **Arc** in the edges' table of the properties (the rise off the chord in m; empty or 0 is straight). Right-clicking an edge, or the diamond or round grip of an edge, offers **Make arc** or **Make straight**. The edge rules follow the edges, and so does what the roof carries: the wall plate along a curved eave and each row of purlins over it are one member following the curve, the rafters stand at most their spacing apart along the curve and round a rounded corner (where they close in up a convex curve, every other one ends early, as a jack rafter, so none comes closer than six tenths of the spacing to another), the creases between the slopes of one curve take no hip rafters (nor hip lines in plan), the gutter runs round the curve as one, always on the outer side of the eave, and its slope indicator stands on the arc.

**Layers.** In the configurator, the **Layers** tab builds the roof's covering as your own stack, from the inside to the top of the rafters or the base plane: each layer has a **Role** (structure, insulation, sheathing, membrane, finish, screed, drainage, filter, substrate, vegetation, ballast), a **Material** and a **Thickness**; move them up or down, remove one, or **Clear custom layers** to go back to the covering and structure of the style. The section beside shows them. Under **Unlocked layer extensions**, a layer can stop short of the overhang or reach past it: choose the layer, an edge (or **All round**) and the distance. The properties show the stack's size with an **Edit…** link.

**Terraces, green roofs and thatch.** The configurator's styles include ready-made roofs you pick as a whole, each with its build-up already set (the values are indicative, a starting point to check against your thermal calculation and waterproofing design; change any layer in **Layers**):

- **Walkable terrace** (under **flat**): a warm roof to walk on. From the bottom: a 15 cm concrete slab, a vapour barrier, 15 cm of EPS, a screed to falls (4 cm at its least), the waterproofing in two bitumen layers, a 4 cm protection screed, frost-resistant tiles.
- **Inverted terrace**: the insulation over the waterproofing. A slab, a screed to falls, two bitumen layers, 16 cm of XPS, a filter fleece, 5 cm of gravel ballast.
- **Green roof, extensive**: sedum on a thin substrate. A slab, a vapour barrier, 15 cm of EPS, a screed to falls, a root-resistant membrane, a protection and drainage board, a filter fleece, 10 cm of substrate, the sedum.
- **Green roof, intensive**: a roof garden. An 18 cm slab, a vapour barrier, 15 cm of XPS, a screed to falls, a root-resistant membrane, a 6 cm drainage board, a filter fleece, 30 cm of substrate, lawn and shrubs.
- **Thatched roof** (under **traditional**): a gable roof at 50° covered in 30 cm of reed thatch on battens over the rafters, with deep eaves and no gutters. Thatch wants 45° at the least.

![The roof configurator with the walkable terrace: its layers, the screed laid to falls in the section](shots/roof-terrace-falls.webp)

**Falls.** On a flat roof with its own layers, one layer is laid to falls so the water runs off: in **Layers**, under the table, choose **Falls**: **To the edges** (every edge low, the falls meeting in ridges, as a hip roof's slopes do; an L-shaped roof too), **Towards the middle** (the edges high, the falls meeting in valleys where the outlets go) or **To one edge** (one slope, to the **Low edge** you pick); then the **Grade (%)** (2 % by default) and the **Layer laid to falls** (by default the screed). That layer's thickness is its least, at the low points; it grows from there at the grade, and the layers over it keep their own thickness and follow it, while those under it stay level. The section beside shows it, and the summary says the falls and how much they rise. The 3D view, sections, what the roof cuts walls with, the quantities (the falls layer's least, greatest and average thickness and its true volume; the fall) and the roof plan (an arrow down each slope of the falls with its grade, at 1:200 and larger) all follow the same falls. **Level, no falls** lays the roof flat again. In IFC a flat roof with its own layers is written with its layer set (the falls layer at its least thickness, its falls said in its description).

**Templates for other projects.** **Save as template…** in the configurator keeps the roof as it is set, in this computer's library, apart from the project's styles: its shape, covering, drainage and framing with the sections of all its members, its own layers and their extensions, and its edges (each one's rule and arc). On a roof with as many corners as the one it was saved from the template sets the edges too; on any other roof it sets the rest, and a layer's extension named by edge stays out. A template saved by an older build sets what it set then. The templates are listed as **User templates** in the configurator, over the styles, and in the roof's style list; pick one to set it on the roof, and use the buttons beside it to rename, export to a JSON file, delete, or import templates from a file.

**Explode.** **Explode**, in the roof's properties and on its right-click menu, turns the roof into editable Studio solids, one per part (covering, rafters, plates and so on), with their names and materials, in one undo step. The roof is gone, with the downpipes it carried.

**Unfolded covering.** **Unfolded covering** in the roof's properties makes a drafting view of the covering laid flat at 1:50: each roof plane at its true size (a barrel roof unrolled), with its edge lengths, the openings cut out and the area of each plane and of the whole. It opens at once and stays in the project browser.

### Roof plan

A roof plan is the plan of a level above the roof, with its view range reaching down to the roof:

1. Add a level above the roof's top: **+** next to **Levels** in the project browser adds one above the highest. Its elevation, in the level's properties, must be above the ridge.
2. Open that level's plan, and click **View range** in the plan's bar (or **View → View settings → View range…**). Set **Bottom** to **the level below** (or **unlimited**), so the range reaches down to the roof.

The plan then draws the roof as seen from above, whatever level it stands on: the covering's outline, the eaves, ridges, hips and valleys as seen lines, and the gutters, roof windows, dormers and downpipes. The rafters and the rest of the framing stay hidden under the covering. Each slope gets an arrow pointing downhill with its pitch (for example 30°). A gutter with a fall gets an arrow beside it on each side of every downpipe, pointing towards the downpipe, with its fall (0.50 % for 5 mm/m). The arrows show at 1:200 and larger. The roof's lines are the drawing's own, so the **Dimension** tool snaps to the eaves, the ridge and the hips to dimension the overhangs and the plan, and a click on the roof selects it.

![A roof plan: the roof seen from above, a slope arrow with its pitch on each slope](shots/roof-plan.webp)

The plan draws everything else its range reaches the same way, as a section draws what its range holds: walls or a box of the ground floor beside the roof are drawn as seen from above, a stair, furniture, doors and windows by the same symbols as on their own level's plan, and what the roof covers stays hidden under it. A **Bottom** set to **unlimited** reaches as deep as the **View depth**, so with both unlimited every level under the plan is drawn as seen, not faint.

**Slope tags instead of the arrows.** The arrows are drawn by the roof. To place, move, hide or delete them one by one, use slope tags: **Annotate → Tag by category…** with **Slopes** ticked puts a slope tag on each roof plane where its arrow was and turns this plan's arrows off; **Levels** adds a spot level on each roof's ridge (+5.15). A slope tag placed by hand (**Dimension**, Slope, on the roof plane) reads the plane's pitch too. **Roof slope arrows** in the plan's view settings turns the generated arrows off or back on. The gutters' fall arrows stay drawn by the roof.

The roof's own level's plan, cut under the roof, still draws it dashed: its eave outline and its ridges and hips, as overhead lines. A plan of another level that shows the roof's level (**Storeys shown** in the plan's properties) draws the roof that way too when the roof stands over its cut.

### Timber framing

**Structure** sets how the roof is framed:

- **rafters**: rafters on purlins, with a ridge beam.
- **collar**: couples of rafters with a level collar tie at **Collar ties: share of the rise** (two thirds by default), no purlins.
- **trusses**: prefabricated trusses along the main ridge, at the **Rafter spacing**: top chords on the slopes, a bottom chord on the wall plates, W webs (a mono truss on a shed roof). A hip roof's ends keep their rafters.
- **none**: a deck, no timber.

**Rafters and chords** takes the old sections in cm or the Nordic ones in mm (45×95 to 45×245); **Truss webs** and **Timber grade** (C14 to C30, glulam) go with them. The rafters sit on the wall plate by a bird's mouth (**Rafter seat on the wall plate**) and end at the eave plumb or square (**Rafter tails**). The **Swedish truss roof** and **Nordic collar-tie roof** styles bring their framing with them.

**Sections of the other members.** The configurator's **Framing** tab also sets the **Purlin section**, the **Ridge beam section** and the **Wall plate section** (and the **Collar tie section** for collar roofs), each taken from the lists of sections. Beside each section a tick lays that member flat, turned 90° (**Wall plate laid flat**, **Ridge beam laid flat**, **Purlins laid flat**, **Collar ties laid flat**): a 45×145 mm wall plate is then 145 mm wide and 45 mm deep. The 3D, the cutting list, the analytical model and IFC take it as laid; a flat wall plate is lower, so the rafters sit lower on it by the difference (100 mm for that plate), and the ridge comes down with them. The ticks are off by default, and project styles and templates keep them. **Rafter tails** has six cuts: **plumb** (a vertical cut), **square** (cut square to the rafter), **level** (a small horizontal cut at the foot), **bevel** (a sloped chamfer under the end), **stepped** (two small steps) and **curved** (a rounded underside). The **Roof framing** tool in the **Wood** tab (select a roof first) and **Configure roof framing…** in a roof's **Wood** properties open the configurator on this tab.

**Where the wall plate goes.** Below the plate's section the **Framing** tab places it. **Wall plate past its gable ends** runs each plate on past the ends of its eave that no other eave shares (a gable's), by the length given (in m; less than zero, it stops short); **Wall plate to the verge** runs it first to the gable overhang's edge, under the verge, and the length then adds to that. Where two eaves meet, at a hip corner, the plates meet as before and are not lengthened. **Wall plate out from the wall line** moves the plates across their walls, outward (or inward below zero); the roof itself does not move, and the rafters' bird's mouths reach the plate's outer face. A plate with a horizontal top goes inward at most half its width, so the rafters still reach it. **Wall plate top** is **horizontal** (the rafters notched over it, as before) or **bevelled** to the roof's pitch: its top then lies in the rafters' underside, the rafters lie flat on it without a bird's mouth, and the ridge stays where it was. A bevelled plate is listed by its depth on its centre line; it is cut from a timber deeper by half its width times the pitch's slope. Under trusses the plate stays horizontal (their bottom chords lie on it). All four are off or zero by default; the 3D, the cutting list, the analytical model and IFC follow them, each change is one step to undo, and project styles, roof types and templates keep them.

**Purlins on top of the rafters.** **Purlin position** is **under** by default: the purlins carry the rafters, as above. Set to **over**, the purlins lie across the tops of the rafters (or of the couples or the trusses: it works under any framing), as for a metal or panel roof laid on purlins. Each row is level, its section square to the slope, its underside on the rafters' tops. **First purlin up from the eave** sets the first row (0.1 m by default) and **Purlin spacing (along the slope)** the distance between rows (1 m by default), both measured along the slope; one more row goes under the ridge when the last one stops short of it by more than a purlin's width. Each row runs from verge to verge, shortens up a hip end, and stops at roof windows, dormers and cut-outs. **Purlin section** and **Purlins laid flat** apply to them too (the list has small sections for this, such as 6×8 and 45×70 mm). The covering then lies on the purlins instead of the battens, so the roof is as thick as the rafters, the purlins and the covering together. Each purlin is a part of the roof: the cutting list, the quantities, the analytical model and IFC (IfcMember PURLIN) take it, and project styles, roof types and templates keep the three fields. **Purlins per slope** applies only to purlins under the rafters.

**Fascias, soffits and bargeboards.** Three more choices in the **Framing** tab close the overhangs of a framed roof; all are off by default. **Fascia boards at the eaves** runs a vertical board along every eave: its outer face is where the rafters ended, the rafters stop short by its thickness so their plumb tails rest against it, its top is level with the rafters' top, and two fascias meet in a mitre at a hip corner (the hip rafters stop inside them). **Bargeboards at the verges** runs a board up every verge of a gable, just outside the verge, from the eave to the ridge, where the two meet plumb. Both take **Fascia and bargeboard thickness** (25 mm by default), **Fascia and bargeboard height** (200 mm; a bargeboard's is measured square to the slope) and **Fascia and bargeboard material**. **Soffit under the overhangs** closes the underside: **horizontal** lays a level board under each eave, from the wall to the fascia (or the eave line without one), at the height of the rafters' lowest underside there; **sloped** lays it under the rafters, parallel to the slope. Under a gable's overhang the soffit always follows the slope, from the gable wall to the verge. **Soffit board thickness** (20 mm) and **Soffit board material** go with it. Each board is a part of the roof, drawn in the configurator's section and in 3D, sections and plans; the quantities list the fascias' and bargeboards' length and the soffits' area; IFC writes fascias and bargeboards as members (IfcMember, Fascia board, Bargeboard) and soffits as ceiling coverings (IfcCovering CEILING). Project styles, roof types and templates keep these fields. A roof without framing (flat, a vault, or **Structure** none) takes none of them.

Every member is a part of its own: the **Roof timber** schedule lists them as a cutting list (member, section, grade, length, pieces, volume), and IFC gets each as an IfcMember of its type, each truss as an IfcElementAssembly.

## Glazed roofs, canopies and pergolas (curtain systems)

A **curtain system** is a curtain wall's grid laid on a horizontal or sloped plane: a glazed roof or a skylight, a glass canopy, a pergola, a louvred canopy or a slatted screen. **Architecture → Curtain system** (CY) draws its outline in plan, corner by corner, then the first corner again or Enter. The bar sets the **Pitch** (0 for flat) and the **Base height** over the storey; the first edge you draw is the **reference edge**: the plane passes through it at the base height and rises away from it, into the outline. In its properties, **Pitch**, **Base height** and **Reference edge** change it, **Next reference edge** makes the plane rise from another edge, and the outline's corners and edges have grips as a floor's.

Its type is set in **Curtain systems…** (in the Types list, or the gear beside its type). The grid uses the same rules as a curtain wall's, measured in the plane (the real size of the glass): **Grid along the reference edge** and **Grid up the slope**, each by the **Widest spacing**, a **Fixed spacing** or a **Number of bays**. **Members meet** **Butted, flush** as a curtain wall's (the members up the slope run through, those across it stop at them) or **Stacked** as a pergola's (the members up the slope under the plane, those across it over them, each whole). **Members** may run in both directions or in one only (louvres, rafters). **Panels** are **Glass**, **Opaque** or **Empty (open)**; **Louvre angle** turns the members across the slope about their own axis; **Boundary members** frame the outline, mitred at its corners; **Posts at the corners** stand from the storey's floor up to the members. **From a preset** makes a type to start from: a glazed roof, a glass canopy, a timber pergola, a louvred pergola, a brise-soleil canopy and a timber slatted screen, their sizes indicative. The preview beside is the engine's layout of a 4 × 3 m outline in plan.

Members and panels are clipped to the outline, so a triangle or an L shape is filled too; a cell under 20 mm across is left out. Each piece keeps a stable name (`mullion:2`, `transom:1:3`, `panel:2:1`, `edge:0`, `post:3`), and so its IFC GlobalId, when a corner moves within its bay.

**Use** decides what it is in IFC: **Glazing** an IfcRoof (FLAT_ROOF under 2°, else SHED_ROOF), **Shading** an IfcShadingDevice (LOUVER; AWNING when its panels are closed and its members not turned), **Pergola** an IfcShadingDevice PERGOLA, **Screen** an IfcCurtainWall. Its parts are written over it: IfcMember (MULLION, TRANSOM, RAFTER, LOUVRE), IfcBeam for a pergola's beams, IfcPlate for the panels and IfcColumn for the posts. Its quantities give the plan area, the true area in the plane, the perimeter and the pitch; the members' count and length by role and by section, the panels' glass and opaque area, the posts, and the open area ratio (what neither a panel nor a member covers, a louvre blade covering its width turned). A glazed roof also has IFC's roof base quantities, a pergola the shading device's.

In plan it is drawn from its body: what the plan's cut crosses (a pergola's posts) as cut, what is above it as overhead, dashed, with an arrow up the slope and its pitch. Sections cut its members and panels as they are.

**The grid's own frame, holes, arcs, posts and members.** **Grid angle** in its properties turns the grid in the plane (90° runs the members up the slope along the reference edge instead); **Grid from the reference corner** counts the grid's lines from the reference edge's start, both ways (`mullion:0`, `mullion:-1`…), so a fixed spacing keeps its rhythm from that corner when the outline changes, and **Grid over the whole outline** lays it over the outline again. Its edges may be arcs (Space while drawing, or the grips), laid in chords by the one rule, their boundary members named by the edge (`edge:2`, `edge:2.1`…). **Hole in the outline** with the curtain system selected cuts a hole in it: the cells there are left out and the hole is framed by boundary members of its own. In **Curtain systems…**, beside **Posts at the corners**, a number puts posts also under the ends of the members on every n-th line up the slope; a post's top follows the slope. Chosen members take a profile or a place (a turn) of their own with `architecture.setCurtainSystemMembers` (Python and the MCP bridge), by their key or by role.

**On a face.** **Curtain system on a face** puts one on a face you click: a roof's plane, a floor's top, a solid's flat face. Its outline and holes are copied in plan, its pitch is the face's, its plane rises from the face's level edge, and its members sit on the face. It is copied once: it does not follow the face when that changes.

![A glazed roof laid on a gable roof's slope, picked](shots/curtain-system-on-face-3d.webp)

![Curtain systems…: a louvred pergola from its preset, its layout in plan](shots/curtain-system-dialog.webp)

![A glazed lean-to against the house and a louvred pergola, in 3D](shots/curtain-system-3d.webp)

![The same in plan: the pergola's posts cut, the rest overhead, the slope arrow](shots/curtain-system-plan.webp)

## Thermal resistance and U-value

A floor or a roof, and its type, shows its **R** and **U** in **Thermal** in its properties, worked out from its layers like a wall's (EN ISO 6946). The heat-flow case is **Floor over outside air** for a floor and **Roof** for a roof; choose **Floor on the ground**, **Floor over an unheated space** or **Ceiling under an unheated space** where it applies. See [Thermal resistance and U-value](walls.md#thermal-resistance-and-u-value) for λ, the surface resistances, the fields and the IFC export.

## False ceilings

**Interior → Ceiling** (<kbd>CG</kbd>) draws a false ceiling over an outline you click; **Ceiling in a room** fills the room you click, following its outline. A ceiling hangs just under the slab above (its type's **Plenum depth** below it), or at its **Height** over the storey (2700 mm) where there is no slab above, or over the finished floor when its type says so; its properties change it ([False ceilings](ceilings.md)).

Its type, in **Interior → Ceiling types**, sets the **System**: **Tiles on an exposed grid** (the tile's width, length and thickness, the grid's face width, depth and rotation, hangers up to the structure at their spacing) or **Plasterboard, continuous**. The grid is centred on the ceiling, so the cut tiles at the edges come out even.

**Light panel** and **Air diffuser** put one in the cell you click; click the cell again with the other tool to change it. In the properties panel, **Lay out** puts light panels or air diffusers every so many cells, and **Clear** takes them away. The schedules count the whole tiles, the light panels and the diffusers, and the ceiling goes to IFC as an IfcCovering of type CEILING.

![A ceiling's properties: its type, height and fixtures](shots/ceiling-properties.webp)

![Grid ceilings with light panels and air diffusers, in 3D](shots/ceilings-3d.webp)

## Skirtings

**Interior → Skirting in room** (<kbd>SK</kbd>) lays a skirting board round the room you click, along the walls' faces, broken at each door (any opening that comes down to the floor); clicked inside walls with no room, it follows them the same way. A room's skirting follows the room: move a wall or a door and the skirting goes with it. **Skirting** draws one along a line you click on a wall's face (Enter finishes); the board goes on the side away from the wall, and **Flip side** in its properties turns it over.

Its type, in **Interior → Skirting types**, sets the **Profile** — **Flush (square)**, **Bevelled (MDF)**, **Moulded (wooden)**, **Cove foot (metal)**, **Pencil round** or **Bullnose**, drawn beside it to scale — the **Height** (40 to 300 mm), the **Thickness** (5 to 40 mm), the **Material** and its colour. **From the library** brings ready-made types into the project: MDF 80 bevelled, Oak 70 moulded, Tile 80 flush, Aluminium 60 cove, Pencil 50 and Bullnose 70. While a skirting tool is on, the properties panel shows the type it lays, to choose before the click.

A skirting's properties hold its type, its **Base offset** over the floor (under Dimensions) and **Gaps at the doors** (off, it runs on across them). **Skirting schedule** (or **Skirtings** in the project browser's list of new schedules) lists them by type with their pieces and length, the doors' gaps left out. The board is mitred at the corners; a plan draws its front edge, and a skirting goes to IFC as an IfcCovering of type SKIRTINGBOARD, of an IfcCoveringType of the same.

Two more choices place the board: **Starts at** is the **Storey level** (as before) or the **Room's finished floor**, the level of the room it lies in (its **Base offset**, which the floor finish lies under), the skirting's own base offset added; **Stands against** is **The wall's face** (as before) or **The wall finish**, the face of the room's wall finish (the plaster, the tiles), so the board is not buried in the screed nor behind the plaster. A skirting drawn along a wall takes them from the room on the side its board lies on, so each side of a partition between two rooms of different floor build-ups gets its own.

![The skirting types: the profile drawn to scale, the library](shots/skirting-types.webp)

![A skirting's properties: its type, base offset and the gaps at the doors](shots/skirting-properties.webp)
