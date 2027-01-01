---
title: Studio
order: 85
summary: Model free-form solids, sketched on any face or plane, then push, pull, round, hollow, split and repeat them in 3D.
---

## The Studio tab

The **Studio** tab makes solids that no other tab builds: a bench, a canopy, a handrail, a fountain, a plinth on a facade. Each solid starts from a sketch or a primitive. You then change it in 3D with steps, and every step stays editable.

![The Studio tab](shots/ribbon-studio.webp)

Its tools stand in seven groups: **Sketch** (lines, rectangles, circles, the **Arcs** ▾, offset, and under it sketching on a face or a plane, the **Sketch edits** ▾, the **Work planes** ▾ and the **On face** ▾), **Constraints** (the **Geometric** ▾ and **Dimensions** ▾ lists), **Solids** (extrude, sweep, revolve, loft, edit sketch, the **Thick** ▾ and **Primitives** ▾), **Parts** (placing and editing parts), **Modify** (push/pull, fillet, chamfer, shell, split, the **Arrays** ▾ and **Move, rotate, mirror** ▾), **BIM** (**Classify and convert**) and **Boolean**. A button with ▾ opens its list; each tool keeps its letters, and **Commands…** and **My tools** find it as before.

A Studio solid has an IFC class, like any element. Choose it in its properties: a member, a plate, a covering, a railing, a slab, a door, a window or any other. Its quantities and its export follow that class.

## Where you sketch

You sketch a solid's outline with the **Draft** tools, as closed polylines, rectangles and circles. Lines and arcs that meet end to end also make a closed outline. A closed shape inside the outline is a hole.

You can sketch on four kinds of view:

- **A plan** draws on its storey's level.
- **A section** draws on its cut line, upright.
- **An elevation** or **a reference plane**: see *Reference planes* below.

### Drawing on a facade, step by step

Lapin has no global work plane (UCS) that you set and reset afterwards. Each sketch takes its own plane. When you leave the sketch, the tools go back to the storey's level, so there is nothing to reset. There are three ways to draw a solid on a facade:

1. **On the elevation itself.** Open the elevation from the project browser and draw a closed outline with the **Draft** tools. Then run **Studio → Extrude**, pick the outline and type the depth: a positive depth comes towards you, a negative one goes into the building. The elevation's plane sits at the front of the model. To move it, and its solids, change **Sketch plane depth** in the elevation's properties.
2. **A temporary work plane on a face, in 3D.** This is the closest to a CAD UCS.
   - Run **Sketch on face** (KF) and click the facade. It lights up as the work plane.
   - Run **Look at plane** (KP) to see it square.
   - Draw with **Line**, **Rectangle** or **Circle**, or type the commands. The coordinates are the plane's: x runs to the right, y runs up the face, so `@1500,0` goes 1.5 m to the right.
   - Run **Finish sketch** (<kbd>Enter</kbd>) and drag the push/pull arrow, or type a distance.
   - Press <kbd>Esc</kbd> to leave the sketch. This is your return to "World". See *Sketching in 3D* below.
3. **A reference plane you keep.** Under **Studio → Work planes** ▾ choose **Plane from view** (parallel to the elevation, at the offset you type), **Plane on face** or **Plane by 3 points**. The plane opens in its own view, where you draw and extrude as on an elevation. In 3D, use **Sketch on plane** with the plane selected. The plane stays under **Reference planes** in the project browser. What is drawn on it moves with it. See *Reference planes* below.

## Making a solid

- **Extrude** (EXTRUDE) pushes the outline straight out. Type S for both ways from the sketch, T for a taper that leans the sides in, TW for a twist (the section turns by that angle by the far end, about its middle) and SC for its size at the far end, and Cut to make it cut the elements you selected before. To run it up to another element's face, use **Up to → a face…** in its properties, or **Extrude up to face**. The depth, the heights and the thicknesses are typed in the project's unit, as the prompt says (`Depth (mm)`: `2000` is 2 m). **Twist (°)** and **Scale at the end** are in the solid's properties afterwards; it twists exactly as a part's extrusion does, made as finely as every curve.
- **Sweep** (SWEEP) runs a profile along a path. TWist turns the section on the way, SCale grows it, and RIse lifts it. A circle that rises becomes a helix, going round TUrns times.
  - **Along the edges of another element**: at *Pick the path* type **E** (**Edges**), then click the edges in the 3D view one after another, on a face near the edge. The edge a click would take is lit under the cursor, dashed, and each edge picked is drawn strong and numbered. The command line names each edge and its length; **U** takes the last one back. Press <kbd>Enter</kbd>.
  - **The profile**: click the closed profile in the 3D view, on whatever plane it was drawn; it lights up under the cursor. Or type **PR** (**Profile**), then the name of a project profile or a steel section (`IPE 200`), and press <kbd>Enter</kbd>.
    - A profile drawn where the sweep starts (on the slab's end face, with the auto work plane) is swept from where it stands.
    - A profile drawn in a section across the element, away from its end, is slid along the edges to their start. It runs the whole length, where the section shows it.
    - A profile drawn anywhere else (another view, a plan) is placed square to the edges at their start, by its lower left corner, as a library profile is.
    - **D**, **SL** and **SQ** choose among the three (as drawn, slid, square). **T** turns the profile, **MI** mirrors it, **AC** and **UP** move it across the path (to its left) and up.
    - Afterwards, the solid's properties hold the same: **Profile at the path's start**, **Profile turned (°)**, **Profile mirrored**, **Profile moved across** and **Profile moved up**.
  - The sweep **follows** the element: lengthen the slab, move it, raise it or make the wall taller and the nosing or coping runs along the edge again, in the same undo step. Type **C** (**Copy**) before you pick the profile to sweep along a 3D path of its own instead, which stays where it is. **Let go** (DISSOCIATE) turns a sweep that follows into one along its own 3D path, where it is now. If the element is deleted, the sweep keeps its last path and says so.

  ![SWEEP → Edges: the edge picked drawn strong and numbered, the next one lit under the cursor](shots/studio-sweep-edges-picking.webp)

  ![A nosing swept along the slab's top edge, clicked in 3D with SWEEP → Edges](shots/studio-sweep-edges.webp)

  ![The slab made 8 m long: the nosing runs along the whole edge again](shots/studio-sweep-edges-follow.webp)

  ![A coping drawn in a section across the middle of the slab, slid along the edge: it runs the whole edge](shots/studio-sweep-edges-slid.webp)

- **Loft** (LOFT) joins profiles drawn on different views. Type S to make it smooth through them: through three profiles or more it is one B-spline surface passing exactly through each, its arcs kept as arcs, which an IFC or STEP export can write as it is ([Exact surfaces](import-export.md#ifc-and-fragments)). A line selected with the role *rail* bends it as a guide. When every profile has as many corners, drawn the same way round, corner 1 of each meets corner 1 of the next as they are drawn: two equal polygons, the top one turned, make a ruled hyperboloid. Otherwise the profiles' points meet at the same share of each outline's length. Type C (**Corners**) to ask for corner to corner (every profile with as many corners), or L (**Length**) for the shares of length whatever the corners; the solid's **Profiles matched** in Properties changes it later (**auto**, **index**, **length**). Lofts of a project saved by an older Lapin open set to **length**, so they keep their shapes. A straight loft follows a warped side (a hyperbolic paraboloid between two lines leaning across each other) in pieces as fine as every curve is made; profiles that cross or fold back over each other are refused, and Lapin says where.
- **Revolve** (REVOLVE) turns a profile about an axis line.
- **The same commands in the Parts editor.** Extrude, Revolve, Sweep and Loft ask the same in the Parts editor, and what they make is a body of the part, not a solid in the model: draw the profile on the part's sketch and run the command ([The Parts editor](studio-parts.md#the-parts-editor)). The Booleans work on its bodies too.
- **Primitives** place a box, cylinder, sphere, cone, torus, wedge or pyramid with one click. Change their sizes and position in their properties.

![A handrail swept along a circle that rises 3 m in two turns](shots/studio-helix.webp)

Each solid stays tied to its sketch. Change the shape and the solid follows, with the same GlobalId. Select a solid to change its IFC class, its predefined type and its type in the properties panel. **Edit sketch** opens the view the sketch lies on.

A solid just made is selected, so it lights up with its sketch's grips. In a plan, a section or an elevation, where the view cuts a solid its cut is filled white: the sketch's lines become a shape you can see is solid. A material with its own fill or hatch draws it in that instead.

**Material.** Pick a solid's material under **Material** in the properties panel, from the project's materials, or make a new one with **New material…**; with several solids selected, it goes to all of them. The material colours the solid in 3D, gives its cut the material's hatch and fill, and is what the quantity takeoff, the cost and the cut order by material go by; the IFC export associates it with the element. A solid type has a **Material** too: the solids of that type that have none of their own take it, and follow it when it changes. A solid's own material always wins over its type's; choose **none** to go back to the type's. On a placed part, its own **Material** is used for all of its bodies; the part type's **Material** is used for the bodies that have no material in the part's definition.

## Ring, Box and Wall strip

These three tools give a drafted shape a thickness in its own plane, then a height away from that plane:

- **Ring** (<kbd>RING</kbd>) takes a circle, an arc or a closed outline and makes a ring or a tube. Its thickness lies **inside**, **outside** or **centred** on the shape.
- **Box** (<kbd>BOX</kbd>) takes a rectangle, a closed polyline or a circle and makes the walls round it. A **bottom** and a **top** are optional, each with its own thickness.
- **Wall strip** (<kbd>TWALL</kbd>) takes a line, a polyline or an arc and makes a strip of wall. Its thickness lies **left**, **right** or **centred**, seen walking along the line as you drew it. Its corners are mitred.

Start the tool and click the shape. The command line offers the options as letters: <kbd>I</kbd>, <kbd>O</kbd> and <kbd>C</kbd> (or <kbd>L</kbd>, <kbd>R</kbd> and <kbd>C</kbd>) for where the thickness lies, and for a box <kbd>B</kbd> and <kbd>T</kbd> to switch the bottom and the top on or off. Then type the thickness and the height, in metres, or press <kbd>Enter</kbd> to keep the value shown.

**On a plan**, the tools make native walls by default, of the wall type chosen in **Architecture**. A closed shape becomes a loop of walls joined at its corners, a polyline a chain of walls, and an arc or a circle curved walls. Where the thickness lies decides where the walls stand: the wall type's whole thickness goes on the side you chose. A box's bottom and top become floors. Type <kbd>S</kbd> before you pick the shape to make a Studio solid instead.

**On a section, an elevation or a reference plane**, the tools make a Studio solid of the IFC class IfcWall; a box's bottom and top are separate slabs (IfcSlab). The height goes along the plane's normal, towards you; a negative height goes away from you, as with **Extrude**. To give such a wall a type, select it and pick or make one under **Type** in the properties panel.

![A ring of native curved walls round a circle, a box with its bottom and top, and a wall strip, on the ground floor plan](shots/studio-thick-plan.webp)

Everything stays parametric. Select the solid and change its **Thickness**, **Height** and **Thickness lies** in the properties panel. For a box, tick **Bottom** or **Top** and set their thicknesses: Lapin adds or removes the slabs. A box with a bottom or a top is grouped with them in an assembly (IfcElementAssembly). Drag the shape's grips, or edit it on its view, and the solid is rebuilt.

![A box's properties: its thickness, height, bottom and top](shots/studio-box-properties.webp)

## Reference planes

A reference plane is a plane anywhere in the model with a view of its own. You draw on it with Draft, as on a section, and Studio makes solids on it. Make one from the **Studio** tab:

- **Plane from view** (<kbd>REFPLANE</kbd>) lies parallel to the plan, section, elevation or plane in front of you. Type how far it is towards you (a negative value goes away).
- **Plane on face**: in the 3D view, click a face of any element. The plane lies on the face, facing out of it.
- **Plane by 3 points**: in the 3D view, click three points on the model. The plane passes through them.

The new plane opens at once. It is listed under **Reference planes** in the project browser. Its drawing is a section on the plane, looking against the side it faces.

In the 3D view every reference plane is drawn as a translucent pane with its name, as large as the model is on it (or its **Drawn width (3D)** and **Drawn height (3D)**, 2 × 2 m at least), lit up under the cursor. Click it to select the plane, double-click it to open its view. With the plane selected, drag the arrow at its middle to move it along its normal: the offset reads beside the arrow, and what is drawn on the plane goes with it. **View → Reference planes** hides and shows the panes; they never go into exports, renders or pictures. In plans, sections and elevations, a plane that cuts the view is drawn as a dashed line with its name, across the view's extent: click it to select the plane, double-click it to open it. A plane parallel to the view is not drawn there (it cuts nothing of it). These lines are for the screen only: sheets never print them.

![A reference plane on the south facade, with a ring drawn on it](shots/studio-plane.webp)

Select the plane in the browser to move it. **Origin x**, **y** and **z** place it. **Faces** is the plan direction it faces, **Tilt** how far it leans back (90° lies flat, facing up) and **Spin** turns its drawing about its normal. **Move along its normal…** and **Turn about the vertical…** do the same in one step. What is drawn on the plane, and every solid made from it, moves with it.

![A reference plane's properties](shots/studio-plane-properties.webp)

Sections and elevations are planes too. A solid sketched on a section stands on its cut line, and follows the line when you move it. On a developed section, it stands on the piece it is drawn on. An elevation takes a plane of its own the first time you make a solid on it: at the front of the model, with its x as it is drawn now. Change its **Sketch plane depth** in the elevation's properties to move the plane, and its solids, along the view.

![The house with its Studio solids in 3D](shots/studio-3d.webp)

In IFC, a ring, a box's walls and a wall strip are IfcWall elements, a box's bottom and top IfcSlab elements, and a box with them an IfcElementAssembly with IfcRelAggregates; their types are written as IfcWallType and IfcSlabType. Every 3D export (IFC, Fragments, glTF, USD, COLLADA) writes a Studio solid where it stands in the model, whichever plane it was sketched on, with its holes; an assembly is a group node over its parts. Opening Lapin's own IFC again brings the solids back as references, in place, under their class, type and assembly, but no longer editable (their sketches are not in the file). The history of each solid is kept in Lapin's own property set, Lapin_Intent. Studio solids take simple types only, without layers: that is the loose modelling they are for; walls with layers are Lapin's native walls.
## Changing a solid in 3D

These tools work on the faces and edges of the body as it is built now. The face under the mouse lights up.

**Push/Pull**, **Split**, **Slice** and **Move 3D** are handled on the model itself. Click a face, and an arrow stands on it: the mouse moves the face along the arrow, and what the step will make is drawn as you go. Push/pull draws in green what it adds and in red what it takes away; a split or a slice draws its plane in yellow. The distance reads beside the arrow. Type a value to set it exactly, such as 500 or -250. Click or press <kbd>Enter</kbd> to apply it, or press <kbd>Esc</kbd> to drop it; the tool stays on for the next face. <kbd>Enter</kbd> with nothing moved or typed repeats the last distance. A drag goes by the centimetre, or by 10 cm with <kbd>Shift</kbd>. Over a corner, the middle of an edge or a crossing of the model (a column's bottom corner, say), the distance is taken to that point along the arrow, a dashed line showing from where; <kbd>Shift</kbd> lets go of it. The right and the middle button still turn and move the view. The other tools ask for their value in a small box beside the cursor.

- **Push/Pull** (PU) moves a face out, or in when the distance is negative. On an extrusion, its end changes the depth and its side moves the sketch's edge under it. On a wall or any other element, pulling adds a solid in the face's material, and pushing cuts into the element. A shape drawn on a face that reaches past it (a rectangle from one column's top across to the next) is not cut into the face when pushed in: it becomes a solid of its own going down, a beam between the columns. A solid turned in plan or tilted in 3D (**Rotate 3D**, or the 3D view's gizmo turning it about red or green) still moves each face along its own direction: a box tilted 30° gets thicker across its tilted top, and a side moves that side, with the turn kept as a step after it.
- **A new solid with Ctrl.** Hold <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) when you click or press <kbd>Enter</kbd> to apply **Push/Pull**, or switch on **New solid** in its bar: the face becomes a new solid of its own, and the element it came from stays exactly as it was. The new solid is drawn in blue while you drag. It goes the way you drag, out of the face or into the element (it then overlaps it and cuts nothing). It takes the face's material and is written to IFC as its source's class (a slab's extension is a slab), and it does not follow the element when that moves: it is a separate object, as when you extend an existing slab with a new one.
- **Extrude new solid (DME)** (DME, in **Modify**) does the same as a command of its own, as BricsCAD's Direct Modeling Extrude: click a face, drag or type the distance, click or press <kbd>Enter</kbd>. Where the edition has phases, the bar offers **Phase**: choose the one the new solid is created in (*New construction* beside an *Existing* slab, say); the choice is kept for the next one. Its distance, class and phase are then in its properties, as any element's.
- **Closed outlines on the level.** Lines, rectangles, circles and arcs drawn on the level (Studio's **Rectangle** in empty space, or the drafting tools in 3D) make closed regions where they meet: a rectangle is a region, a line drawn across it splits it in two, and a closed loop inside a region is its hole (and a region of its own). With **Push/Pull** or **Extrude new solid (DME)**, click inside a region where no face is under the cursor: the arrow stands on that region alone, and it becomes a new solid of its own. Nothing is changed, because a region is not a solid yet: the lines stay as you drew them. Lines that stop short of the others close nothing.
- **Fillet edge** (FE) rounds the edge nearest your click, and **Chamfer edge** (CE) bevels it. Choose *all round the face* to do every edge of the face at once.
- **Shell** hollows the selected solids, with walls as thick as you type. It can stay closed, or be left open at its end, at its sketch or at both.
- **Split** cuts a solid in two by a plane parallel to the face you pick, as far into the face as you drag or type. Both parts keep the sketch. **Slice** keeps one side only: choose **Keep behind** or **Keep in front** in the bar at the bottom of the view.
- **Array** repeats the solid in a row, or in a grid when **Rows** is more than one (the copies are then its columns, the row step goes from one row to the next), and **Polar array** repeats it round an upright. With anything else selected (a reference, a group, a wall), they make copies of it instead, as **Modify → Array** does: **In a row**, a step along x, y and z, or **Round a centre**, the angle the copies fill (360° shares a full turn out). Copies that meet, face to face, along an edge or only at a corner (arches round a square), become one closed body, which cutters and other solid operations take.
- **Rotate 3D** turns the solid about an edge you pick. **Mirror 3D** mirrors it in a face's plane. **Move 3D** puts arrows along x, y and z on the selection (solids, references, groups or any element): drag one, or type a distance for the axis shown beside the value (<kbd>Tab</kbd> goes to the next axis).

![Push/pull: the top face pulled up, what it adds drawn in green, and the distance beside the arrow](shots/studio-push-pull.webp)

![Ctrl + Push/Pull: a new solid pulled from the block's top, drawn in blue, the block unchanged](shots/direct-new-solid.webp)

![Extrude new solid (DME): the block's east side extruded into a new solid, its phase chosen in the bar](shots/direct-dme.webp)

![Push/Pull inside a region of the level: a rectangle split by a line, the larger part pulled up into a new solid](shots/direct-region.webp)

**Several regions at once.** **Push/Pull** and **Extrude new solid (DME)** take several regions (or faces) of one plane together, as Inventor's and Fusion's profiles do. A plain click still takes the region under it alone, at once. <kbd>Shift</kbd>+click or <kbd>Ctrl</kbd>+click (<kbd>⌘</kbd> on a Mac) adds a region; on a region already picked it takes it off again. <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+click only takes off, never adds, for a dense sketch. A box dragged with <kbd>Shift</kbd> adds every region wholly inside it, with <kbd>Ctrl</kbd>+<kbd>Shift</kbd> takes them off. The picked regions are filled, the one under the cursor lighter, with a **+** or **−** beside the cursor saying what a click would do; the chip at the bottom says how many and their area (*3 regions, 12.40 m²*), with **Extrude** and **Clear**. <kbd>Backspace</kbd> takes off the last one picked, <kbd>Esc</kbd> clears them (a second <kbd>Esc</kbd> ends the tool), and <kbd>Enter</kbd> (or a right click) goes on to the distance. Regions that touch become one outline (two halves of a rectangle make one block, not two touching ones), regions apart stay apart, and an island inside a picked region stays a hole unless you pick it too. The bar then chooses what they become: **Join** (added to the solid they lie on, or the one selected), **Cut** (taken away from it), **Intersect** (only what they share with it is kept), **New solid** (one solid of them all) or **A solid each** (one for each separate outline); **Push/Pull** on a face starts with **Out adds, in cuts**. Type its keyword in the distance's box instead of a number to choose it: J, CUT, INT, NEW, EACH. It is one step to undo, and **Adjust last operation** offers the distance and the choice afterwards. Join, Cut and Intersect stay live operations of the solid, as [Booleans](#booleans) are. In the selection filter, <kbd>Shift</kbd>-click adds faces and regions of one plane the same way, and the chip's **Push/Pull** and **Extrude new solid (DME)** take them all. **Extrude** (EXTRUDE) takes them too: type RE (*REgions*) at its first prompt, click inside the regions (the same keys add and take off; U takes off the last, C clears), then <kbd>Enter</kbd> and the depth, with NEW, EACH, J, CUT or INT.

![Several regions of a sketch picked with Shift, filled, the count and area in the chip](shots/sketch-regions-pick.webp)

**Faces, edges and boundaries as a selection.** **Select faces and edges** (in **Modify**) opens the selection filter, a small strip on the view's left edge (over the command line, so the middle of the view stays free) with four modes, each on or off by itself: **Faces**, **Edges**, **Vertices** and **Boundaries**. With a mode on and no tool running, what it takes lights up under the mouse instead of the whole object: an edge within a few pixels of the cursor, else the face (or the region of it, where lines split it), else a closed region of the outlines drawn on the level. A click picks it, and a chip names it with what you can do: **Push/Pull** and **Extrude new solid (DME)** on a face or a region (the arrow stands on it at once), **Fillet edge** and **Chamfer edge** on a Studio solid's edge, **Move** on an edge, a corner or a line across a face ([Moving edges and vertices](#moving-edges-and-vertices)). <kbd>Esc</kbd> lets it go. Turn the modes off, or close the bar, and a click selects whole objects again. **Ctrl** in the strip (it picks faces and edges) makes <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) do it for a moment: with the modes off, hold it over the model to light the face or edge under the cursor, and click to pick it; let go, and the hover is the object again. It is off until you switch it on, because <kbd>Ctrl</kbd>-click otherwise adds to the selection or takes from it. The bar and its choices are kept on this computer.

![The selection filter over the 3D view: Faces on, the block's top face picked, its chip offering Push/Pull and DME](shots/direct-select-faces.webp)

![The edge filleted: the round follows the block when its depth changes](shots/studio-fillet.webp)

## Drawing on a face

In the 3D view you can draw right on a face and push or pull what you drew. **Studio → Work plane → On face** ▾ has **Rectangle on face** (FRE), **Circle on face** (FCI) and **Polygon on face** (FPL).

1. Click a face of any element: a Studio solid, a wall, a slab or a column. The click is the first point: a rectangle's corner, a circle's centre or a polygon's first corner. The face is outlined while you draw.
2. Move the mouse. The shape follows it on the face, with its size beside it. Points snap to the face's corners, the middles of its edges and its middle; otherwise they go by the centimetre, or by 10 cm with <kbd>Shift</kbd>. Click the opposite corner, or a point on the circle. You can also type the size: a rectangle's width and height as `1200, 600`, or a circle's radius. A polygon takes a click at each corner, or a typed length along the mouse's direction. Click its first corner or press <kbd>Enter</kbd> to close it; <kbd>Backspace</kbd> takes the last corner back.
3. As soon as the shape is closed, an arrow stands on it, as with **Push/Pull**. Pull it out and it becomes a solid standing on the face, in the face's material. Push it in and it becomes a cut into the element: a niche, a pocket, or a hole when it goes right through. A shape that reaches past the face, pushed in, is a solid of its own going that way (a beam drawn from one column's top to the next), unless it is pushed right through the element: then it cuts what it covers, so a triangle drawn over a wall's end, past it, and pushed through the wall takes the corner off. Click or press <kbd>Enter</kbd> to apply. <kbd>Esc</kbd>, or a distance of 0, leaves the shape on the face as a sketch, to extrude later.

The shape is a sketch on a reference plane lying on the face. The plane is named after the element and the face, such as *Extrude 1, north face*, and shapes drawn on the same face share it. The 3D view doesn't draw these planes, because the face already shows where they are. Open one from the project browser to change the sketch in 2D; the solid or the cut follows it. **Push/Pull** on the solid's end changes its depth. **Push/Pull** on a pocket's floor makes the cut deeper or shallower, rather than adding to the element.

![A rectangle drawn on the side of a block, its size beside the cursor](shots/studio-on-face.webp)

## Sketching in 3D

The **Draw** and **Work plane** groups of the **Studio** tab draw lines and shapes right in the 3D view, in two ways that store the same thing: a sketch on the face's reference plane, as above.

The buttons are the commands of the Draft tab: **Line**, **Rectangle**, **Circle**, **Offset** and **Polyline** start the same LINE, RECTANGLE, CIRCLE, OFFSET and PLINE you type, in the view in front of you, and answer Rhino's names too ([Commands and the command line's words](commands.md)). **Direct input** (beside them) is the switch between the two ways of drawing them in 3D: on, which it is in the 3D view until you switch it off, Line, Rectangle, Circle and Offset draw the direct, SketchUp way below, whether you press the button, type the word or press KL; off, they are the CAD commands, on the work plane ([Direct input](commands.md#direct-input)).

**Straight on the face, as in SketchUp.** With Direct input on and no sketch open, **Line** (KL), **Rectangle** (KR) and **Circle** (KC) draw on a level face under the cursor (a floor's or a box's top), which lights up as you pass over it; in empty space, or over a wall's or a column's side, you draw on the active storey's level, so a layout on the floor never turns up the side of a column by itself. To draw on a side or on a sloping roof, hover over it and press <kbd>↓</kbd> or <kbd>Shift</kbd> before the first click: that face's plane is locked and lit, whatever its slope. <kbd>↑</kbd> locks the level instead; the same key again lets go. The first click fixes the plane.

- The cursor infers what it is on, and says so beside it: **Endpoint**, **Midpoint**, **On edge**, **Intersection**, **On face**. From the last point it follows the model's axes that lie on the face, drawn in their colours (red x, green y, blue z), and runs **Parallel to edge** or **Perpendicular to edge** in magenta.
- The grid's axes, the guide lines and the edges of the other bodies lying in the plane are snapped to from the first point on, and so is where they cross one another or the face's edges (**Intersection**): a rectangle starts on a grid crossing, or where a guide line meets a box's edge.
- After the first point, <kbd>→</kbd> or <kbd>X</kbd> locks red, <kbd>←</kbd> or <kbd>Y</kbd> green, <kbd>↑</kbd> or <kbd>Z</kbd> blue (SketchUp's arrows and Blender's letters, both kept; a letter only while nothing is typed, so `5x` stays a value), <kbd>↓</kbd> the way of the edge last inferred; the same key lets go. Hold <kbd>Shift</kbd> to keep the direction inferred now. **Move** and **Copy** in 3D take the same letters. The chip offers only the keys that work where you draw.
- **Upright, from the level.** On the level, a floor or a sloping roof blue does not lie in the plane, so after the first point <kbd>↑</kbd> or <kbd>Z</kbd> stands the plane up instead: a vertical plane through that point, along red or green, whichever faces you more. **Line** and the tape measure then go up blue at once; **Rectangle**, **Circle** and **Arc** are drawn standing in that plane (a rectangle typed as `width,height` is as wide and as high). The same key again lays it back down while only the first point is placed. What you draw there is kept on a reference plane made at that place (listed under **Reference planes**, found again for the next shape there), and a closed shape gets the push/pull arrow as usual.
- With **Line**, <kbd>Ctrl</kbd>+click on an edge (before the first point) makes the whole edge a line; <kbd>Ctrl</kbd>+click on a face makes its boundary a closed polyline on it, kept as a sketch to push, pull or draw over. Lock a wall's side first with <kbd>Shift</kbd> or <kbd>↓</kbd> to take its edges.
- Type a value at any time, without clicking a box, and press <kbd>Enter</kbd>: `1200` is the next segment's length along the way the mouse points (`1000<30` at 30°), `1200,600` a rectangle's width and height, `300` or `r300` a circle's radius.
- A line goes on point by point. Back on its first point the loop closes and the push/pull arrow stands on it at once; <kbd>Esc</kbd> keeps it a sketch. <kbd>Enter</kbd> or <kbd>Esc</kbd> before that leaves the line open, as a sketch on the face. <kbd>Backspace</kbd> takes the last point back. The tool stays on for the next shape; <kbd>Esc</kbd> with nothing drawn ends it.

![A rectangle drawn upright: its first corner on the level, ↑ stood the plane up](shots/studio-sketch-upright.webp)

![A line drawn on the side of a block, the red axis inferred from its last point](shots/studio-sketch-3d.webp)

**On a work plane, as in CAD.** **Sketch on face** (KF) and a click on a face make that face the active work plane: it is lit, and the sketch bar says *Sketching on* the face: the same bar as every sketch in Lapin (a floor's Edit sketch, a part's sketch), with Draft's tools (Line, Polyline, Rectangle, Circle, Arc, Ellipse, Offset, Trim, Extend, Fillet, Chamfer, Erase), **Finish sketch**, **Cancel** (what you drew since the sketch began goes, in one undo step), **Look at plane** and **Open in 2D** (the plane's own view, the same sketch). **Sketch on plane** does the same with the reference plane you selected. While it is active, **Line**, **Rectangle** and **Circle** start the command line's own LINE, RECTANGLE and CIRCLE on it (a sketch open keeps them the CAD commands whatever Direct input says, so its constraints are recorded), and every Draft command you type works on it in the plane's own coordinates, with the object snaps, ortho and tracking of a plan, the face's edges among them. **Finish sketch** (KE, or <kbd>Enter</kbd> with no command running) welds the lines drawn and puts the push/pull arrow on the closed shape drawn last; <kbd>Esc</kbd> lets the selection go, then leaves the sketch, and what you drew stays. **Look at plane** (KP) turns the view square to the plane. On a face, the plane's x runs left to right as you see the face from outside, level, and its y runs up the face (on a top face x is east and y north), so `@1500,0` goes to the right and the typed sizes of both ways read the same.

The two arcs each do one thing, sketch or no sketch: **2-point arc** (KA) is SketchUp's (below), **3-point arc** runs the command line's ARC through three points, on the work plane when one is active, else on the storey's level.

![Sketch on face: the top of a block lit as the work plane, a rectangle drawn on it with the command line](shots/studio-sketch-plane.webp)

**Lines split faces.** A line drawn across a face, from edge to edge (or a closed loop of lines and arcs inside it), splits it into regions. The face lights up region by region under the cursor, and **Push/Pull** on a region pushes or pulls that region alone: a solid of its own on the face, or a cut into it. Lines that stop short of an edge split nothing. A closed loop drawn inside a face (or a region) is a hole of it, as in SketchUp: **Push/Pull** on the face round it leaves the loop out, and the loop is pushed or pulled on its own. A box drawn on the level with **Rectangle** and pulled keeps its outline as its sketch on the plan: the 3D view doesn't draw it, so a box moved up leaves nothing behind on the level, and deleting the box deletes its outline too (unless another solid is made from it). The outline of a region pushed or pulled is kept as the solid's sketch on the face's plane, where you edit it (from that plane's view or the project browser); the 3D view does not draw it, so nothing is left hanging over a part pushed away. The lines you drew stay drawn.

- **2-point arc** (KA) draws on the face under the cursor, SketchUp's way: click the start, the end, then how far it bulges (or type the chord's length, then the bulge).
- **Offset** (KO) clicks a face, or a region of it, and draws its outline again inward or outward through the cursor, or by the distance you type; the closed shape gets the push/pull arrow at once.
- With a sketch open, **Offset**, **Trim**, **Extend** and **Fillet** run the command line's own OFFSET, TRIM, EXTEND and FILLET on the work plane.
- A shape drafted on a reference plane, selected in the 3D view, shows its points there. Drag one: it moves on the plane, snapping as the sketch tools do, and the solid made from the sketch follows.
- Both ways also snap to the edges of other elements lying in the plane, such as a neighbouring block's side flush with the face.

![A line across the side of a block splits it: the region below it is pulled out on its own](shots/studio-sketch-region.webp)

**Tape measure, guides and Follow Me.**

- **Tape measure** (KM) measures and leaves guides, as SketchUp's. Click an edge, move away from it and click: a guide line runs parallel to the edge through that point, or at the distance you type. Click a point instead, and the second click shows the distance and leaves a guide point there. Guides are dashed, both ways of sketching snap to them (and to where they cross the face), and so do **Move**, **Copy** and the tools that place points in 3D (**On guide**, and **Intersection** where a guide crosses an edge, a grid axis or another guide); they are kept with the project, and they are never exported or printed. To measure on a wall's side, hover over it and press <kbd>Shift</kbd> (or <kbd>↓</kbd>) before the first click: the tape measure's plane is locked to it. **Erase guides** takes them all away.
- **Follow Me** (FM) sweeps a profile along a path, for what has no tool of its own: a roof flashing, a spiral rail, a bent downpipe, a duct. Its bar chooses the **Profile**: **A face picked** (click the face, or a region of it split by lines: it is swept where it stands), **A closed sketch picked** (a drafted closed outline on any view), or **From the profile library** (a profile of **Manage → Profiles…**, or a steel section typed by its name, *IPE 200*, *HEA 160*; it is placed square to the path at its start, upright, turned by **Turn (°)**). And the **Path**: **A line, spline, 3D path or face picked** (a drafted line, polyline, arc, circle or spline, a 3D path, or another face whose edges it follows round, such as a top face for a cornice), **Edges of the model** (click the edges one after another, again to unpick one, then <kbd>Enter</kbd>: they are joined end to end into a 3D path, in any order), or **Drawn in 3D** (the 3D polyline, below). Corners are mitred, the inside corners of a closed path too, with the profile on either side of the path or across it. A corner the profile cannot turn (it reaches farther into a bend than the side next to it is long, as in a notch narrower than the profile is deep) is refused: the message names that side and by how much it is short, rather than making a solid that folds over itself. Along a path in space (a helix, a 3D curve) the profile is carried as it stands to the path, so an upright band on a helix makes a helicoid (a spiral stair's or ramp's), each point of it going round at its own radius; a profile reaching past the centre the path turns about (across a helix's axis) is refused, saying so. A profile whose back goes a little into the walls (a band set into a facade) is cut by them, as any Studio solid, and stays one closed body where two walls meet end to end. **Keep the profile upright** keeps the section's up the world's up all along, so a path that turns and climbs never twists it; **Hide the path** leaves the path out of plans and 3D, shown only while the solid is selected. Both are in the solid's properties afterwards. The result is one Studio solid that follows its profile and its path: edit either and it is built again.
- **3D polyline** (K3) draws a line or polyline in space, one click a point, snapping as **Move** does (ends, middles, edges, faces, the axes from the last point); <kbd>→</kbd> <kbd>←</kbd> <kbd>↑</kbd> or <kbd>X</kbd> <kbd>Y</kbd> <kbd>Z</kbd> lock an axis, a typed length goes along the pointer's way (or `dx,dy,dz`), <kbd>Ctrl</kbd>+click on an edge adds the whole edge, **Smooth curve** makes it a smooth curve through the points, and a click back on the first point closes it. <kbd>Enter</kbd> or <kbd>Esc</kbd> ends it. It is a *3D path*: drawn in 3D, its shadow dashed in plan, exported to IFC as an annotation curve, and what Follow Me sweeps along.
  A 3D path selected has a grip on each point: in plan a point moves across the plan, its height kept; in 3D up or down and across the path (<kbd>Shift</kbd>: across only). **Closed** and **Smooth curve through the points** are in its Properties. A solid swept along it follows, each change one step to undo.

![An IPE section swept with Follow Me along a 3D path that turns and climbs, kept upright, its hidden path shown while it is selected; the Follow Me bar](shots/studio-follow-path.webp)
- **SketchUp shortcuts** switches SketchUp's one-letter keys on in the 3D view, for this computer: <kbd>L</kbd> line, <kbd>R</kbd> rectangle, <kbd>C</kbd> circle, <kbd>A</kbd> arc, <kbd>P</kbd> push/pull, <kbd>F</kbd> offset, <kbd>T</kbd> tape measure, <kbd>M</kbd> move, <kbd>E</kbd> erase, <kbd>Space</kbd> select. They are off by default because they would take the place of Lapin's two-letter shortcuts that start with those letters in the 3D view; the two-letter shortcuts and the command line work as before everywhere else.

![A guide line at a typed distance from the block's edge, and a cornice swept round the top with Follow Me](shots/studio-sketch-follow.webp)

## Moving edges and vertices

Pick an edge, a corner or a line drawn across a face of a Studio solid and move it: the faces round it follow, as in SketchUp. A box becomes a gable house when you raise a line drawn across its top; a block changes shape when you drag one of its corners.

**Drawing the line.** In the 3D view, take **Line** (**Studio → Draw**), click on one edge of the top and then on the opposite edge, and press <kbd>Esc</kbd>: the line lies on the top as a sketch, ready to be picked. A click right on the edge takes the face the line can lie on (the top), even where the pointer touches the side by a pixel, so the line never drops to the ground below.

![A line drawn across the top of a box, raised 2 m: the ridge of a gable house, its end faces gables](shots/studio-move-line.webp)

**Picking.** **Select faces and edges** (**Studio → Modify**) opens the selection filter; switch **Edges** or **Vertices** on (or both). Over a Studio solid, a corner within a few pixels of the cursor lights as a dot, else an edge as a thick line, else the face. A line drawn across a face from edge to edge is picked as a line: it splits the face, so it lights as an edge would. Click to pick; the chip names it (**Vertex**, **Edge**, **Line across the face**) and has **Move**. **Move** is grey when what you picked cannot be moved, and its tip says why.

**Moving.** **Move** on the chip, **MOVE** (<kbd>M</kbd>) with an edge or a corner picked, or **MOVEEDGE** / **MOVEVERTEX** (Rhino's **MoveEdge** and **MoveVertex**: with nothing picked they open the filter, and the move begins as soon as you pick). The move starts from the pick; the faces round it follow the pointer, and a click ends it. As when moving the points of a SubD cage:

- <kbd>→</kbd> holds the red axis, <kbd>←</kbd> the green one, <kbd>↑</kbd> the blue one; the same key lets go. <kbd>Tab</kbd> holds the move without the button.
- A distance typed and <kbd>Enter</kbd> goes along the way the pointer points; `dx,dy,dz` is the move itself. After the click, a distance typed and <kbd>Enter</kbd> makes the same move that long instead, still one undo step; the hint that says so goes at the next click or pick, with <kbd>Esc</kbd>, or when another tool starts or the selection changes, as after a SubD cage's drag.
- The model's snaps (ends, middles, edges, the axes) work as for **Move**, and one more: **In the plane of** a neighbouring face. Over a side you see more face-on than the level, the corner is dragged on that side's plane, up and down as on it; near a side's plane, the point is brought into it. Either way the side lights magenta and stays flat; between two such faces, the point runs along the line where they meet.
- The faces are drawn as they will be while you move; a face that has to fold shows its fold line dashed. <kbd>Alt</kbd> (<kbd>⌥</kbd> on a Mac) folds it along the other diagonal.

**What stays flat and what folds.** A face stays one flat face whenever the move keeps it flat: a box's top edge raised straight up leaves the top one sloping face and the two ends flat. A face that cannot stay flat is folded, never warped: one corner moved off it cuts off the triangle at that corner, two (an edge) fold the strip between them along one diagonal. Fold lines are real edges of the solid: they cut in sections, count in quantities and go to IFC.

**A line across a face.** Draw a line across the top of a box, from edge to edge (Studio's **Line**), pick it and move it up: the line becomes the ridge, the top folds into two roof slopes and the end faces become gables. The line is taken into the solid (it is no longer a drawn line; **Undo** brings both back). Moved within the face's own plane, it only slides there and splits the face anew. A line that stops short of the face's edges moves nothing.

**Several at once.** <kbd>Shift</kbd>-click adds another edge, corner or line of the same solid to what is picked, or takes it off; the chip says how many are picked, and **Move** moves them all together, in one undo step. Two opposite top edges of a box raised together lift its whole top, flat; a box's front edge raised and its back edge lowered tilt it.

**A ridge with hips.** Draw the ridge inside the top and a line from each of its ends to the top's corners (each line on its own, in any order). With **Vertices** on, the ridge's ends light as corners though they are not the box's yet: pick one, <kbd>Shift</kbd>-click the other and move them up. The lines meeting there are taken into the solid, the two ends rise, and the top becomes four flat slopes: a hip roof. Only the points you picked move; the hips' feet stay on the corners. With **Line** it is drawn by clicking: a top corner, the ridge's two ends (<kbd>→</kbd> holds the ridge along red), the next corner, <kbd>Esc</kbd>; then each of the two other corners and the ridge's end it runs to, <kbd>Esc</kbd>. A line begun on a corner stays on the top even where the pointer passes just beside the box, and a line's end snaps to the ends of the lines already drawn on the face, so the hips meet the ridge exactly; ends within a millimetre of a corner or of one another count as the same point.

![A hip roof: the ridge's two ends picked with Shift-click and raised, the top in four flat slopes](shots/studio-move-hip.webp)

**A loop raised as a plateau.** A closed shape drawn inside a face (a circle, a rectangle, a polyline), clear of its edges, is picked as a loop. Moved off the face, it rises as a plateau standing on it, its sides one flat face for each side of the loop (a circle makes a cylinder, its facets those of the circle drawn); moved into the face, it sinks as a pocket; moved at a slant, it leans. Moved within the face, it slides there.

![A circle drawn on the top of a block, raised: a cylinder standing on it](shots/studio-move-plateau.webp)

**A curved edge whole.** A cylinder's rim, or the edge an arc drawn across a face made, is picked whole: it lights along all of it and moves as one, all its points by the same vector, so its pieces stay those of the same curve. A cylinder's top circle moved sideways makes an oblique cylinder whose sides are still flat.

**The gizmo.** On a picked edge, corner, line across a face or face, unless **View → Gizmo** is off, the red, green and blue arrows stand at the middle of what is picked. Drag an arrow to move it along that axis only, with the same preview and refusals as **Move**, the distance shown beside the pointer; let go, and the move is made (one undo step; **Adjust last operation** then offers the displacement again). While you drag, type a distance, as in Blender: it sets the exact distance along the arrow, signed (`500`, `-0.3`, `50cm`), <kbd>Enter</kbd> makes it, <kbd>Esc</kbd> or a right click cancels. A click on an arrow (a small wobble of the hand still counts as a click) makes it the **active axis**: drawn bright with its axis dashed through the pivot, it stays chosen and the pick stays picked. Type a distance and <kbd>Enter</kbd> to move exactly that far the way the arrow points, or the other way for a negative distance (the faces follow as you type), or start **Move** (<kbd>M</kbd>, the chip's **Move**) on an edge, corner or line: it begins held on that axis. Click the same arrow again, or <kbd>Esc</kbd>, to let it go.

![The blue arrow clicked: the active axis, drawn bright and dashed through the pivot; the corner stays picked](shots/studio-gizmo-active.webp)

**A face moved.** A face picked (**Faces** in the filter) moves whole by the gizmo's arrows, its neighbours following as they do for an edge: along its own direction it is pushed out or in (the blue arrow on a box's top raises the top), across it the face slides and the sides beside it lean, still flat. A face of a curved surface (one facet of a cylinder's side) is not moved alone. **Push/Pull** and **Move** on the chip work as before.

![A block's top picked and moved 1 m along the red arrow: the top slid, the sides beside it leaning](shots/studio-move-face.webp)

![A corner of a block dragged up and out on its side with the In the plane of inference: that side lit and kept flat, the top and the side it leaves folded](shots/studio-move-vertex.webp)

**What is refused.** A move that would break the solid is refused, the preview turns red and the chip says why before you click: a corner brought onto another, a face closed up, turned over or crossing itself, the solid crossing itself (a corner pushed through the bottom). Nothing is changed. While the pointer sweeps freely, the refusal waits for it to rest, so a position it only passes does not flash red; with an axis held, a distance typed or <kbd>Tab</kbd>, it shows at once, and a click where the move is refused never makes it.

![A corner pushed through the bottom of the block: the preview red, and the chip saying why](shots/studio-move-refused.webp)

**Steps and plain bodies.** On a Studio solid with a history (an extrusion, a sweep, a loft, a primitive…), a move is a step, **Move edge**, **Move vertex**, **Move line**, **Move curved edge** or **Move 2 edges** (several picks) with its distance: change the sketch or the depth and it is done again on the new body (a box made 20 cm deeper keeps its gable, the ridge 20 cm higher). In the step's card you change its distance or its `x`, `y`, `z`; moves of the same corners one after the other are one step. **Make plain body**, in the solid's properties, keeps its body as it is now and drops its sketch and steps (its id, material and layer stay; one undo step): its moves then change the body itself.

**What is not moved this way.** Walls, slabs, roofs, stairs, beams, columns and the other native elements are changed with their grips, their profile or their properties; **Make a Studio solid** of one to edit its body freely. A SubD solid's points, edges and faces are moved in its cage (<kbd>Tab</kbd>). Ring, Box and Wall strip keep their own tools, a placed part is changed in the Parts editor, and references from a file are never edited. Corners and edges inside a curved face (a cylinder's facets) are not offered, and a corner of a curved edge is not moved alone: a curve's pieces are the chord rule's, so a curve moves whole.

## The steps

The properties of a Studio solid list its steps in order. Each step can be switched off, moved earlier or later, changed or removed. Change the sketch, and each step is done again on the new body. A step that can no longer find its face or edge says so under **Problems**.

![A cylinder hollowed into a pipe and repeated three times: its two steps in its properties](shots/studio-steps.webp)

A polyline's properties list its sides. Type a side's length, and its end moves along it. The sides after it follow, up to the next side that runs the same way, so a rectangle stays a rectangle. A solid drawn on it follows too.

## SubD solids

A **SubD solid** is a smooth, free-form body shaped from a coarse **cage** of points, edges and faces (Catmull–Clark subdivision). Pull a few points of the cage, and the whole body follows in a smooth curve. It is a Studio solid like the others: it takes booleans, fillets, quantities and IFC export, and it keeps its identity when you edit it.

*Inspiration:* the free-form tools in Studio owe ideas to [blender-nurbs](https://github.com/cekuhnen/blender-nurbs) by cekuhnen, a NURBS modelling add-on for Blender. Lapin's code is its own: only the ideas were taken, not the code.

**Studio → Solids → SubD** offers **SubD box**, **SubD cylinder** and **SubD plane** (an open surface, 4 × 4 quads): click on the plan or on the ground in 3D to place one. **SubD from solid** turns the faces of the selected Studio solid into the cage of a new SubD solid (the source stays; small bodies only).

### Editing the cage

Select a SubD solid in 3D and press **Tab**, double-click it, or click **Edit cage** on its card. The cage is drawn over the smooth body as a wireframe: its points, its edges, creased edges thicker and coloured (orange for semi-sharp, red for sharp), the border of an open surface dashed.

- Choose what you pick with the **Vertex**, **Edge** and **Face** buttons on the bar, or the keys **1**, **2** and **3**.
- Click to pick, **Shift**-click to add or take off. A click on empty space lets go.
- Drag what is picked: it snaps to the endpoints, midpoints and edges of the model and to the other cage points, and the arrows lock an axis (right for red, left for green, up for blue), exactly as in Move 3D. Type a distance, or `dx,dy,dz`, and press Enter. Letting go is one undo step; the smooth body is redrawn then. After you let go, a distance typed and Enter change that move along the same direction (still one undo step); a click elsewhere or Esc keeps it as it is. <kbd>Tab</kbd> during the drag is autohold: the points follow the pointer without the button, and a click or Enter puts them down.
- **Scale** and **Turn (°)** on the bar work on the picked points about their middle: type a value and press Enter.
- **Extrude** pushes the picked faces out by the distance beside it (negative: in). **Insert loop** cuts an edge loop across the ring of quads the picked edge starts. **Delete faces** opens the cage there. **Crease** gives the picked edges a sharpness: Smooth takes a crease off, Semi-sharp 1 to 3 rounds it off after that many subdivisions, Sharp stays sharp.
- **Esc** or **Done** leaves the mode. Leaving is not an undo step.

![A SubD plane in 3D with its cage drawn over it and a point picked](shots/studio-subd-cage.webp)

### Its card

The SubD card lists the cage's points and faces and whether it is open or closed, the **Level** the body is made at and its **Deviation** from the limit surface (the body is subdivided until it lies within the tolerance, at most **SubD levels (at most)**, set in the Studio fields), and:

- **Thickness** and **Side** (Out, In, Centre): an open surface becomes a solid of that thickness. A closed cage is already a solid, so these only matter for open surfaces.
- **Symmetry** (None, x, y, z): edit one half, and the other follows. If a face crosses the plane, Lapin says so: insert a loop, or make the cage with more segments, and try again.

![The card of a SubD solid](shots/studio-subd-properties.webp)

**Make a part.** **Make a part** on the card turns the body into a part with the width, depth and height as its parameters and opens it in the Parts editor. A part can also hold a free-form body from the start: its **Free form** tool starts from a box, a cylinder, a plane or a SubD solid, follows the parameters (`=W`, `=D`, `=H`), and lets the cage's points be held by formulas. See [Parts](studio-parts.md#special-shapes).

## Domes and panelled shells

**Studio → Solids → Domes → Dome…** opens the configurator of a dome or a panelled shell: its settings on the right, the engine's own preview of it (plan, section, 3D) beside them, and its numbers on the left. **Place…** closes it and places the dome with a click: the middle of its base, on the active storey.

- **Shape** (**Shell form**): a **Hemisphere**, a **Spherical cap** (its **Span** and **Dome rise**) or a **Half-ellipsoid**; a **Span across** different from the span makes the plan an ellipse.
- **Net**: **Geodesic** (triangles, frequency 1 to 8), **Goldberg** (hexagons and six pentagons, the geodesic net's dual), **Ribbed** (quads between meridians and rings), **Schwedler** (those quads halved), **Lamella** (diamonds), **Voronoi** (cells grown from seeds: how many, the seed number, relaxation passes for even cells, denser at the base or the top) and **Honeycomb** (a cell size).
- **Planarity**: glass is flat, and a cell drawn on a curved shell is not. **Tangent planes (exact)** makes each Goldberg, Voronoi or honeycomb cell the piece of the tangent plane at its seed that the neighbouring planes leave, so every panel is exactly flat; **Straddling the shell** moves the planes in so the panels lie both sides of the shell. **Iterative** moves the nodes until every cell is flat within the **Tolerance** (quads, diamonds, any net), keeping them as close to the shell as **Closeness** asks. **None** leaves the cells on the shell. Triangles are always flat, and so are ribbed quads.
- **Members** (a tube, a rectangle or a profile of the library, its material), **Nodes** (spheres, plates or none), **Panels** (thickness, inset from the members' centreline, glass and opaque materials). Panels that stay off their plane by more than the tolerance are drawn orange, unless you clear **Mark panels off their plane**.
- **Fill**: each cell is **Glass**, **Opaque**, **Open (no panel)** or a **Vent**, by a rule: all one kind, alternating, a random share (the same each time for the same seed), by height (the cells below a height) or by orientation (the cells facing a direction, 0° north, as the project's true north gives it). **Vents open (°)** (under Panels) stands the vents open by that angle, each turned out about its highest side as a top-hung sash, so a kinetic façade reads in 3D and in renders (0, the default: shut).
- **Entrance**: a width, a height and the direction it faces: the cells there are left open, and their members out.

The numbers: cells by fill, glass and opaque areas, members and their length, nodes by how many members meet there, **Distinct panels** (how many different shapes there are to cut), footprint, surface, enclosed volume, the planarity before and after, and how far the dome lies off its shell at most. They are indicative.

A dome's settings for its system (net, planarity, members, panels, fill) are its **type**'s, shared by the domes of that type; its shell, size, entrance and picked cells are its own. Select a dome: its card shows its numbers, **Configure…** opens the configurator on it (**Apply** changes it in place), and **Pick cells** gives the cell you click the fill chosen beside it (**Next fill** steps through glass, opaque, open and vent; **As the rule says** gives the cell back to the rule). Each click is one undo step, and a picked cell keeps its fill when the dome is rebuilt.

In IFC a dome is an IfcElementAssembly of its members (IfcMember), panels (IfcPlate) and nodes; each keeps its GlobalId when a change keeps the cells (a new span or rise).

![The dome configurator: a geodesic hemisphere, its preview and its numbers](shots/studio-dome-dialog.webp)

![A Voronoi dome with flat panels, the cells facing north opaque](shots/studio-dome-3d.webp)

![A dome's card](shots/studio-dome-properties.webp)

## Meshes from other programs

**File → Import → Import mesh (OBJ, STL, glTF, PLY, DAE)…** brings in a mesh as references you can see and snap to. An OBJ, STL or PLY file does not say its unit or which way is up, so Lapin asks. A reference moves, turns, mirrors and is copied as it is, like any element. To change its shape, select it and click **Make Studio solid**. It then takes push/pull, fillets, booleans and the other steps. The same tool works on walls, slabs, roofs and elements from IFC files. An element made of pieces that touch (a roof's slopes along its ridges and hips, its covering on its rafters, a wall's layers) becomes one closed solid, of the same volume, so a cutter cuts it. So does a mesh whose bodies meet only along an edge or at a corner: each stays closed there. A mesh is drawn as its file has it: where a modeller's boolean left triangles lying over one another in one plane (common in models exported from Blender), those triangles are drawn as they are, never joined into a face that would reach across an opening.

## STEP files from CAD programs

**File → Import → Import STEP…** brings in the solids of a STEP file (`.step` or `.stp`, AP203, AP214 or AP242, as FreeCAD, Inventor, SolidWorks, Fusion and most CAD programs write it) as Studio solids you can push, pull, fillet and cut at once. Each solid lands where the file places it: a part used several times in an assembly comes in once for each place, turned as the assembly turns it. The file's own unit is read (millimetres, metres, inches…), so nothing is asked. The solids go on the level in front, as one group named after the file, in one undo step, each named after its part and in its colour.

STEP describes faces on exact surfaces: planes, cylinders, cones, spheres, tori and B-spline surfaces are read, the curved ones as fine as any curve of the model: an edge is cut into the same pieces for both faces beside it, so every solid comes in closed. Like every curve in Lapin, a round face's pieces have their corners on the curve, so a round part comes in slightly smaller than the file's exact one (about 1 % for a small cylinder, up to about 2 % for a small ball or torus, much less for large ones) and a rounded hollow slightly larger; it comes in all the same. Each face faces the way the file says, so a pocket or a hollow takes its volume away; a file whose faces disagree with one another is turned to face outward. When the import is done, Lapin says what it read: how many faces, how many read as the file has them, those drawn only approximately (an edge on a curve Lapin does not read is drawn straight) and those left out, each with the reason. As for an IFC file, a solid Lapin cannot reproduce whole (a face left out, or more than 50,000 triangles) stays a reference: you see it and snap to it, and **Make Studio solid** makes it editable when you want. Choose **As: references** in the box to keep every solid a reference. Lapin only reads the file; to send solids the other way, use **STEP** in **Export IFC, Fragments or BOS…** (see [Import and export](import-export.md)).

![Import STEP: a plate, four posts and a ball from a STEP file, as Studio solids](shots/studio-step-import.webp)

## From 3D to BIM

Model freely first, and say what each solid is afterwards. Select Studio solids, imported meshes or other programs' bodies (a group or a component selected is one unit, classed as one element) and click **Studio → BIM → Classify and convert** (letters BF). Lapin reads each one by its shape:

- a **plate**, thin both ways across its two larger sides: **standing**, a wall; **lying**, a slab; **leaning**, a roof;
- a **bar**, at least twice as long as it is wide or deep: **upright**, a column; **level**, a beam; **leaning**, a member (a brace, a rafter);
- anything else is a **block**: a proxy, its shape says nothing.

A thin plate standing inside a wall (a selected wall-shaped solid, or a native wall) is read as a **door** when it stands on the wall's base, else as a **window**.

Each row shows the class suggested and how sure Lapin is: the share of its box the solid fills, how clearly it is thin or long, and how square it stands. A row under 60 % starts unticked, for you to look at first. A solid already classed (by you, or by its file) keeps its class. Change any class in the list: a door, a window, a footing, a covering and the other classes of a Studio solid are offered too.

A group or a component is one row, its pieces read together: several pieces making a block, or filling little of their box (a desk's top on its sides), are suggested as **Furniture**. **Classify** gives the group its class, so schedules and IFC take it as one element of that class (see [A group as one element](groups.md#a-group-as-one-element-its-ifc-class)). A group is never made native.

![Classify and convert, each box with the class its shape suggests](shots/studio-bimify-dialog.webp)

**Classify** gives each ticked solid its class: its quantities, cut priority and IFC export follow it. Where **Native** is ticked, a wall, slab, roof, column or beam is also made a native Lapin element, editable as one drawn with its own tool, with the same GlobalId. A leaning plate classed as a roof becomes a roof of one plane: its pitch, its eave on the plate's low edge, its high end and eave cut square to the slope as the plate's are, one layer as thick as the plate, in its material; a plate leaning two ways, or one that is no box, stays a classed solid. A door or window becomes a real one: a hole is cut through the native wall it stands in (one made native in the same click, or one already there), as wide and as high as the solid, from its underside, and filled with the project's first door or window type at that size, with the solid's GlobalId. One that stands in no straight native wall, or does not fit in it, stays a classed solid, saying why. It is made only when the native element is the solid within 1 mm and 0.5 % of its volume, as an imported IFC element is; otherwise the solid stays, classed, and the result says why (a tapered edge, a body that is no prism). A solid in a boolean, a placed part and a box's walls are classed but not made native. A sketch on a plan only the solid used goes with it. Everything is one undo step.

![What was classified and made native](shots/studio-bimify-result.webp)

### Layers by IFC class

Tick **Put them on layers named by their IFC class** in the dialog and each classified element also goes to the layer of its class: walls to **Walls**, slabs to **Slabs**, doors to **Doors**, windows to **Windows**, roofs to **Roofs**, columns to **Columns**, beams to **Beams**, and so on. The layers missing are made. It is off by default: keep it off when your layers are by building, floor or trade.

**Manage → Project settings… → Layers by IFC class** (also under **Studio → BIM**) holds the mapping. Change a layer's name in the table, add a class, or **Import CSV…** a file of `IfcClass,Layer name` lines, one per class (a Swedish office's `IfcWall,Väggar`, `IfcSlab,Bjälklag`); **Export CSV…** writes the project's mapping to share it. **Apply to the selection** or **Apply to every element** moves elements already classified, imported ones too: only their layer changes, never their class or anything else. A class the mapping does not list keeps its layer. **Lapin's mapping** brings the defaults back.

![Layers by IFC class, the mapping and the elements moved](shots/class-layers-dialog.webp)

An element's layer is also in its properties (**Layer**). These are the project's layers, the ones of **Draft → Layers**: switch a layer off there and its elements are hidden in every view. The IFC export writes each layer as an IfcPresentationLayerAssignment, and an IFC import reads another program's layers onto its elements.

## Booleans

**Subtract**, **Union** and **Intersect** combine any elements, with the first one selected as the target. The tools stay editable, and the result follows them. **Show operands** shows the hidden tools of a union for editing. **Remove operation** separates the elements again.

With nothing selected, type `SUBTRACT` and click the element to cut (a solid, or a wall), then the elements to cut it with, in 3D or in a plan, and press <kbd>Enter</kbd>.

**Copy keeps what you see.** A solid copied without the solid that cuts it (Copy, Mirror with a copy, an array, Copy to storeys) is cut the same: the copy takes a copy of the cutting solid along that only cuts and is not drawn, so the copy looks like the original and no longer needs the original cutting solid. Select the cut solid and its **Operations** in Properties list it. Copy the cutting solid with it and its copy stays a solid of its own, as the original.

**Apply operation** (**Modify → Solid operations**, or the link beside **Remove operation** in Properties) keeps a solid's result as it is now: its operations go, and it becomes a solid of its body, with its id, name, class and material. A solid that cut it stays and can be deleted; the hidden tools of a union go with the operation. Its steps and sketch can no longer be edited, so apply only when the shape is final. A wall or another building element keeps its operations live, so it stays a wall.

## Parts and families

A **part** (what used to be a **family**) is a solid of your own with parameters, placed as many times as you need, from **Studio → Parts…**. See the Families page for the manager and the Parts page: select an object of one and press Tab to edit it in place.

## Parts

Select a solid or a placed part in 3D and press **Tab**, double-click it, or use **Studio → Parts → Parts editor**: the rest of the model fades, the browser lists the part's origin, bodies, sketches and steps, Parameters take the properties' place and a bar with the sketch, extrude, fillet and other tools stands over the view. See the Parts page.
