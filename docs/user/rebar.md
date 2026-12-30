---
title: Simple rebar
order: 52
summary: Reinforcement drawn on sections and plans, bars along an element's edges, your own bar shapes, cross-sections cut where you click, the bar bending schedule by your standard and BVBS.
---

The **Simple rebar** tab draws reinforcement the way a bar list is made: bars as shapes with their dimensions, stirrups spread along a beam, marks in balloons, and a schedule that sums them up. It works on any view: a section, a plan, an elevation.

![The Simple rebar tab](shots/ribbon-rebar.webp)

## A section where you work

Reinforcement needs the cross-section beside the longitudinal one. **Section here** does both: pick a beam, a column or a wall in the view you are in, and where you click a section is cut *across* it, perpendicular to its axis, and drawn beside your click, in the same view, with half a metre of what surrounds it (the slab, the column). A column is cut horizontally at the height you clicked. Click inside the element's cut, not only on its edge: in a section or an elevation, as in a plan, the click takes the element whose cut holds it.

The inset view follows the element: move the beam and the section moves with it. Drag the inset by its grip; its properties give it a scale factor and a frame. **Section across** makes the same section as a view of its own, and **Inset view** puts any existing view into the one you are in, at real size and the host's scale, so the bars you draw over it fit its concrete. Inset views are not only rebar's: **View → Inset view** works in any plan, section or elevation, with a scale and a crop of its own (see [Inset views](views.md#inset-views)).

![A beam's longitudinal section with its cross-section inset and its reinforcement](shots/rebar-section.webp)

## Bars

**Straight bar**, **L bar**, **U bar**, **Stirrup**, **Tie** and **Polyline bar** are placed with a click (the polyline by its vertices). Each is a shape with parameters: drag a grip and the dimension it stands for follows; type it in the properties panel in millimetres. The bars are drawn as thick as they are, in a colour for each diameter (Rebar settings), and bent at the radius SR EN 1992-1-1 asks: a mandrel of 4Ø up to Ø16, 7Ø over.

Hooks are set on each end: 90°, 135° or 180°, their straight length by practice (12Ø, 10Ø, 5Ø, never under 50 mm), on the other side when asked. A stirrup is born with two 135° hooks turned inside.

**Anchor grips.** A selected bar seen from the front shows, beside its grips, orange diamonds standing *outside* it by the **cover**: one at its origin and one at each free end (an end with a hook has none). They stand for the formwork face: drag one onto the element's cut — its corner, its face; the drawing snaps there — and the bar stops the cover inside it. The end's anchor sets the bar's length and, on an L or U bar, brings its last leg the cover inside the face it runs along, so dropped on the formwork's corner the leg ends the cover inside both faces; the origin's moves the whole bar. The cover is the bar's own, typed in the **Cover** field of its properties (clear it to go back), else the stirrup cover of its host's type plus the stirrup, else the one in Rebar settings; the field says which as a hint. Typing another cover keeps the anchors where they are, as the formwork stays: the bar comes in (or goes out) so the new cover is kept square to each face, a U caught on a wall's corner keeping its anchors on the corner while its back and legs get shorter.

**Bar in section** is a bar seen end on: a dot of its diameter, with the length it has along the bar. **Same bar in section** puts the selected bar as a dot elsewhere, without counting it twice. An **Array** in the properties repeats a bar every so many millimetres, as the bars of a row in a cross-section.

The mark's balloon shows the mark number and what the bar is: `4Ø12 L=2450`. Drag the balloon where it reads best. Drag the leader's own grip (its middle, or its elbow once it bends) and the leader moves with its balloon; hold **Alt** to bend the leader alone, the balloon staying where it is.

The **label**'s style says what it writes and where it stands: its parts in order (count, diameter, step, length, mark, steel, free text), the balloon, whether the text runs horizontal, along the bars or at an angle, the side of the bars it stands on and how far off them, the leader. It is set in **Rebar settings** for each kind (bars, stirrups on the type, column bars, distributions), on a type beside its stirrups, and on a bar in its properties, the most specific winning. A balloon is never drawn without a mark. The labels of a type's stirrups, of a column's bars and of a bar seen in another view have grips too: drag one and it keeps that place on that view (**Put the label back** in the properties undoes it); until then, labels that would meet stack under one another in the order of their marks.

A **distribution** — stirrups on a type, stirrups along a path — is marked as a **dimension string** without values: a line parallel to the bars outside them, a short tick where each bar crosses it and at both ends, the label above the line along it, the balloon touching its start. Drag the balloon where it reads best; drag the string's middle to move it off the bars. **Marked by** in the label's style turns the string off and leaves the text and balloon beside the bars. The **leader** may be none, one line, or a line to each bar seen as a dot (the default for bars in a cross-section: one bar, one line; over sixteen, only the ends and the middle one). Drag the middle of a leader to bend it there; the elbow then has its own grip, and Ctrl/⌘-click on it takes it away.

**A label's place is the view's.** The same bar is labelled in every view that shows it, and each label is placed and turned there alone. A selected label has a round **turn grip** past the end of its text: drag it round and the text turns in this view only, snapping to horizontal and to the bars' direction (Ctrl/⌘-click on it gives the text back the bar's **Text runs**, which stays the default for every view where you have not turned it). So a bar's text can run horizontally in the plan and along the bar in the section. On a dimension string, the text has a grip of its own: drag it along the string to slide it there (past the string's end, the string is drawn on under it), or off the string to put it beside it, horizontal, on a short shoulder with a leader back to the string. Labels that crowd a thin wall's section can so be slid apart or moved out into the free paper. Drag it back onto the string to put it on the string again. A script places them with `rebar.placeLabel {viewId, owner, key, direction, slide, text}` (a bar's own with `rebar.update {label: {direction, slide, text}}`).

![A wall's four sets in its structural plan: one tag slid along its string, one put beside it on a shoulder, one turned](shots/rebar-label-places.webp)

Lengths are the nominal ones, measured on the bar's axis between its corners, hooks included; the developed length round the bends is told in the properties panel.

**Split bar** cuts a longitudinal bar that is longer than the stock it is delivered in (12 m, or 6 m, in **Rebar settings**). Where the two pieces overlap is your decision, not Lapin's: a bottom bar laps near the supports, a top bar away from them. So you give the lap zone yourself: click the bar at one end of the lap, then at the other; or click where the first bar ends and type the lap length (800 for 800 mm), measured along the bar; Enter or Escape after the first click ends the settings' **lap length** (50Ø unless set, or the diameters the settings give) at that click. In the bar's properties the same zone is typed as **Lap from … to …** in millimetres from the bar's start, with the lap length beside them (changing it keeps *to* and moves *from*); the first bar ends at *to*, the second starts at *from*, and the two lengths are shown while you type, before **Split the bar**. The first keeps the bar's mark and start hook, the second gets the next mark and the end hook, and the schedule counts them as two marks with their own lengths. The second piece is drawn a hair beside the first so the lap reads. A bar over the stock length is warned of in its properties, with **Cut at the stock length** ending the lap at the stock length, so the first piece is exactly that long.

## Bar shapes of your own

The shapes in the **Bars** group are the Eurocode's. A firm that follows another standard (BS 8666, ISO 4066, a German or an American one) or has its own list of shape codes makes them in **Simple rebar → Bar shapes…**. The dialog lists **This project's** shapes (with how many bars use each) and **Lapin's** own, and has **New**, **Import…** and **Export…**.

A shape has:

- a **Code**, as your standard names it (21, 11, 41…), a **Name** and the **Standard** it belongs to;
- **Parameters**: a key (A, B, C…), a label, a **Default** and a **Least**, in the project's length unit;
- **Legs**: each leg's **Length**, which is a parameter's key (`A`) or a formula (`A - 2 * R1`), and the **Turn** in degrees, counter-clockwise, from that leg to the next (the last has none);
- an optional **hook** at each end: 90°, 135° or 180°.

The **Preview** beside them is the engine's own drawing of the shape, redrawn as you type. If the definition cannot be read (a key that is not a parameter, a turn the engine cannot bend), it says why in red and **Save** waits. **Add to the project** (or **Save**) keeps it; **Delete** takes it away, and the bars of it keep their own copy.

![Bar shapes: BS 8666's shape 21 with its parameters, legs and drawing](shots/rebar-shapes.webp)

A shape is used with the **Bar of a shape** tool (under the small tools of the **Bars** group): choose the shape in the command line's bar and click where the bar goes. Its parameters are then in the bar's properties, in millimetres, like those of the other bars, and its grips drag them. A bar keeps its shape's definition and follows a change you make to the shape. Shapes travel in a **.lapinbarshapes** file: **Export…** writes one, and **Import…** adds the shapes the project lacks and updates those with the same code.

![The Bar of a shape tool's bar, with the shape chosen](shots/rebar-shape-tool.webp)

## Bars along an element's edges

**Bars along edges** (**Simple rebar → Bars**, under the small tools) lays a bar along the sides of an element's cut, where a section cuts it: the stirrup of a beam, the bars at its bottom face. Work in a section across the element (**Section here** and **Section across** make one). The command line's bar has:

- **Cover**, in millimetres: how far the bar stands in from the concrete face, to the edge of the bar (the engine brings the outline in by the cover and half the bar's diameter);
- **Diameter**, from the diameters of the project's rule pack (see **Rules** below), and **Steel**;
- **All round** or **Pick edges**;
- the **Partition** new bars go in, as for the other tools.

Click inside the element's cut, in the concrete, not on its edge, and press <kbd>Enter</kbd>. With **All round** the bar is a closed stirrup along the whole outline: a rectangle in a rectangular beam, any outline in any other. With **Pick edges** the first click only says which cut; each next click, near a side, picks that side or, clicked again, lets it go; <kbd>Enter</kbd> then lays an open bar along the sides picked. They have to follow one another round the outline (the bottom side alone, or the bottom and the two beside it). The bar stops at the cover from the faces it meets. It is laid in its host like any bar drawn in its cut, counted in the schedule and drawn as a dot in the other sections. One undo step takes it back.

![Beam cut across with a stirrup all round and a bar along the bottom side, and the tool's bar](shots/rebar-along-edges.webp)

![The command line's bar of Bars along edges](shots/rebar-along-edges-bar.webp)

## Stirrups on the beam's or column's type

Stirrups are not drawn one by one: they belong to the **type**. In Structure → Structure types, a rectangular beam or column type takes **Stirrups on this type**: their diameter, the concrete cover, and how they are laid — one step throughout, or **three zones**, each a share of the length (a third by default) at its own step, closer at the ends. Every element of the type then shows them in every section as the view lies to the axis: the rectangle inside the cover in a cross-section, a line for each stirrup in a longitudinal one, lines over the beam in a structural plan; with the label `41Ø8/150` and the mark's balloon. They are counted in the bar schedule under the type's mark. A **column's** stirrups may be the perimeter's alone, **with a diamond inside** (its corners at the sides' middles) or **with two inside, one each way**, each kind a mark of its own. A column is reinforced storey by storey, so its **longitudinal bars** are on its type too: so many on each face with the corners shared, their diameter, and the **starter bars** running past the top (1 m by default) for the column above; dots in its horizontal cut and in a structural plan, lines in a vertical section. **At the top** says how they end: **By the column above** (the default) runs them on as starter bars where a column stands on this one and, where none does (the top storey), stops them under the top, inside the cover, with a 90° hook (12Ø) bent inwards; **Starter bars past the top** and **90° hooks inside the top** choose one whatever stands above. A hooked bar is an L bar in the schedule, its hook counted in its length.

A beam's **longitudinal bars** are not on the type (they run over several spans): draw them in the longitudinal section or in the plan, with their hooks. A bar drawn inside a beam's cut belongs to that beam and stands in space: **Across the drawing** lays it so many times along the view's direction, **by the cover** (the first and the last at the faces, inside the cover and the stirrup, the rest spread evenly) or **at a step**. The cross-section then shows the bars as dots where they are, a structural plan as lines, and the schedule counts them all: `3Ø16 L=6400`. The same holds for a bar drawn in the cut of a column, a wall, a slab, a footing or a stair. In a stair the bars are laid between the concrete faces of its flights and landings, never its railings or finish.

**At a step by the cover.** The third choice of **Across the drawing** takes a step instead of a count: type 150 mm and Lapin lays as many bars as fit between the host's covers at no more than that step, spread evenly (the count is the span between the covers over the step, rounded up, plus one; so the step laid is the one typed or a little less, as a distribution's). The count is worked out from the host every time: make the wall lower or the beam narrower and the label, the schedule and 3D follow, with nothing to retype. It needs a host to measure, so it is offered for a bar drawn in an element.

**Along a line.** A bar can also be repeated along a line in its own drawing, not only across it: select the bar, take **Spread along a line** (Simple rebar → Bars) and draw the line, snapping to the host's edge, such as a wall's slanted end in a plan. The copies follow the line's direction, each standing as the bar does, by the same three choices: **by the covers** (a count, the first and the last copy the cover in from the line's ends), **at a step** (a count, from the bar as drawn) or **at a step by the covers** (the count worked out from the line's length). The line's ends have grips; **Remove** in the properties takes the line away. The schedule, the label and 3D count every copy, across the drawing and along the line alike.

![A U bar at a wall's end in its plan, at a step by the cover up the wall and spread along a line](shots/rebar-spread.webp)

![Across the drawing at a step by the cover, its count worked out, and Along a line](shots/rebar-spread-properties.webp)

**Where a bar stands across the drawing.** A bar, mirrored or not, stands in 3D where its view shows it, in the view's plane. Across the drawing, one bar **by the cover** stands in the middle of the host (half way up a wall drawn in a plan, not at the plan's cut), and every copy is laid straight along the view's direction. So in a wall whose end slants up its height (a corner cut off with Studio), a bar drawn against the end in the plan fits the end at the plan's cut only; higher up the end has moved and the bar stands out of the concrete. Draw such bars where they fit, at a step about the plan's cut (**at a step**), or with a bar for each part of the height.

**Bars in 3D** (View → Bars in 3D, or the button in this tab) shows or hides the 3D view's **Rebar** category, the same as its row in Visibility / Graphics (<kbd>VV</kbd>): every bar in space as a tube of its diameter swept along its bent shape, in its colour, the type's stirrups at their stations, the column's bars, the bars you drew with their copies. Every 3D view leaves the bars out until you show them, whatever its style; a hidden beam takes its stirrups with it. A linked or imported structural IFC's bars (IfcReinforcingBar) are in the same category: they show and hide with these, shared where they repeat so thousands turn smoothly, and plans and sections draw them only at LOD 400 (a structural style's). The bars of this tab are a picture for the screen, asked of the engine while they show: they are not picked, not exported, and past two million triangles only the first are drawn. Bars of their own in the model are the **free bars** below; generating them from the types, with optimisers and configurators, is for the premium Rebar BIM.

**Sloped beams and leaning columns.** A sloped beam's stirrups stand **square to its axis**, their width level and their depth across the slope, at the step measured **along its true length**; the first and last of each clear piece stand in by as much as the loop leans past the beam's plumb end, so no corner comes out of the concrete (half the loop's depth times the slope: 43 mm for a 400 mm beam rising 1 in 4). A leaning column's stirrups stand square to its tilted axis along its true length, the first and last in from its level ends by as much as their lowest or highest corner would dip past them; its **longitudinal bars** run parallel to the axis, from the base's level up to the top's and on by the starter length along the axis, or hooked under the top with the hook square to the bar. The schedule counts them with their true lengths; the shapes stay the type's, so the bending schedule is unchanged.

![A sloped beam's stirrups square to its axis and a leaning column's stirrups and bars along its axis, in a longitudinal section](shots/rebar-sloped-beam.webp)

## Pile cages

A pile's cage is on its **type**, as a column's bars are. In Structure → Structure types → Piles, a round or rectangular pile type takes its **Bars**: tick **A cage on this type**, then give the **Longitudinal bars** (how many, 4 to 60, and their diameter; 8 × Ø16 by default), the **Cover** (75 mm, a bored pile's), the **Steel** (B500C, B500B, BST 500S, PC52 or OB37, a plain bar) and how far the bars go **Into the footing**. A round pile has **a spiral round the bars** (Ø8 at a 200 mm pitch by default), a rectangular one **hoops** at that step; untick it for neither.

The bars run from the cover over the toe (above a bell, which takes none) up to the footing's underside, and on into the footing by their anchorage. Left empty, the anchorage follows NP 123 9.4.4 for the type's **Head in the footing** (indicative, yours to change):

- **Pinned** (9.4.4.1): at least 25 cm.
- **Fixed** (9.4.4.2): by calculation, the design anchorage length lbd of SR EN 1992-1-1 8.4.4 with the footing's concrete class (C25/30 when its material does not say), but at least 20 Ø for ribbed bars or 40 Ø for plain ones (OB37).

The field's note says which rule applies; a length typed in it is used instead. Select a pile: its **Pile cage** section in Properties says how many bars it has and how long each is, how far they go into the footing and by which rule (with lbd and the concrete's fck for a fixed head), and the spiral's length or the number of hoops. A pile whose type has no bars says so, with a button to the type.

The cage is drawn like a column's bars: dots and the spiral's ring in a plan's cut, lines up a section (the **longitudinal** and **stirrup** subcategories of Visibility / Graphics), tubes in **Bars in 3D**, and it is counted in the bar schedule under the type's marks: the bars as a *Straight bar*, the spiral as one *Spiral* of its developed length, hoops as *Stirrup*. Like a column's bars, it is not exported to IFC.

## Stirrups along a beam

**Stirrups along** takes the two ends of a path; the stirrups are spread so one stands at each end, at the step you set (150 mm by default). **Zones** change the step along the way: **Thirds** puts a step half as close at each end, as a seismic beam asks; the label says `25Ø8/100-200`. Show all of them, only the ends and the middle with a dashed line between, one, some in the middle or the ones you choose (see [Shown bars](#shown-bars-and-the-strings-ends)).

## The schedule

**Bar schedule** makes a schedule of every bar by mark: diameter, shape, number, length of one, total length and mass, with the totals by diameter. A mark whose bars differ in diameter or length is noted. It is a schedule like the others: on sheets, in CSV and XLSX.

## The bending schedule by the standard

**Bar schedule** (above) is the project's schedule of bars. **Bending schedule (standard)** writes the marks the way your standard's bar list does, one row for each mark: **mark**, **diameter**, **shape code**, the dimensions **A, B, C…** of the shape's parameters, the **number**, the **length**, the **total** and the **mass**. It lists the bars drawn from a shape (those of the **Bars** group and of your own shapes). The bars laid by a type (stirrups, column bars) have no drawn shape and are not in it.

**Export CSV…** writes the table for a spreadsheet (UTF-8, with the byte order mark so a spreadsheet opens it right). **Export BVBS (.abs)…**, here and in the tab's schedule group, writes the marks for the bending machine in BVBS, the German association's format (BF2D records, after the public guideline 3.1, with its checksum). The notice says how many records it made, and how many bars laid by types were left out.

![The bending schedule by the standard: marks, shape codes and dimensions](shots/rebar-bending-schedule.webp)

## Rules, and bars from drawn lines

The steels and diameters the tools offer, the default steel, and the mandrel and the hook tails new bars take come from the project's **rule pack** (**Manage → Project settings… → Rules…**; see [Rules](rules.md)): change a diameter there and every picker follows. Nothing is refused for a rule: Lapin proposes and warns.

Lines, polylines and circles drawn in a view, or imported from a DXF, can be made bars with **Convert drafting to…** (see [Drafting](drafting.md)): a straight line becomes a straight bar, a polyline a bar of the shape it has (an L, a U or a stirrup is recognised, else a polyline bar), laid in the view like any bar. **Convert layers…** does it for a whole drawing, choosing what each layer becomes.

## Partitions

A **partition** sorts bars into sets of their own, as in Revit: beam stirrups, beam longitudinal bars, wall bars, a storey. It is a text on each bar or distribution (**Partition** in Properties).

- **Drawing in one:** the drawing tools' bar has a **Partition** box. New bars go into the partition typed there, and it lists the ones the model already has.
- **Marks:** each partition numbers its bars from 1, so mark 1 can be in several.
- **On types:** stirrups and column bars set on a type have a partition each, in the Structure types dialog.
- **The schedule:** with partitions it gains a **Partition** column, lists each one's marks apart and adds its mass after them. Its toolbar shows all partitions or one.
- **Views:** a view filter with a parameter rule on **Partition** (Manage → View filters) hides or colours a partition's bars, like any other filter.

![The bar schedule with two partitions](shots/rebar-partitions.webp)

## Rebar in plans

A structural plan shows the reinforcement of **its own storey** only: a bar belongs to the storey of the footing, beam, slab or wall it sits in, and a bar with no host is shown by the plan's view range. Bars of the storey below stay out of the picture.

In **Visibility/Graphics** the **Rebar** category has three subcategories: **Longitudinal bars**, **Stirrups and ties** and **Rebar sets**. Untick one to hide those bars in that view alone. **Hide in view** on a footing or a beam hides its bars with it.

## Mark prefixes

Bar marks can start with letters by the shape of the bar, as bar lists are usually written: R1, R2 for straight bars, U1 for U bars, S1 for stirrups. In **Rebar settings → Marks**:

- **Mark pattern:** how a mark is written, `{prefix}{n}` as a rule. The tokens are `{prefix}`, `{n}`, `{partition}`, `{d}` (the diameter) and `{shape}`; a formula such as `{prefix}{= n | 00}` pads the number (R01, R02…). A pattern must hold the number.
- **A prefix for each group:** straight bars (and bars in section), L bars, U bars, stirrups, ties, polyline bars and other shapes (the project's own). Column bars take the straight bars' prefix. A prefix is up to eight characters.
- **Its own prefix:** a bar, a distribution or a rebar set has a **Mark prefix** in its properties; empty takes the one of its shape.

Marks are numbered apart in each prefix and partition: R1, R2… beside U1, U2…. Numbers already given never change by themselves; **Renumber marks** starts again from 1 in each partition and prefix, and says how many marks changed.

## Notation

The symbols bar lists are written with differ from one country to another: `5Ø12/200` in Romania, `5H12-200` in the UK, `5 #13 @ 200` in the US, `12 Ø 10 c/c 200` elsewhere. Lapin writes them its own way unless you change it, in **Rebar settings → Notation**, for the whole project:

![Rebar settings, Notation: the UK's preset, the texts with their examples](shots/rebar-notation.webp)

- **Preset:** a country's notation as a starting point (Romania and Eurocode, which is Lapin's own; the United Kingdom after BS 8666; the United States after ACI 318 with the metric bar sizes; spacing centre to centre). The presets are indicative: check them against the standard you work to.
- **Diameter symbol:** pick Ø, ⌀, φ, H, T, Y, R, B or #, or type your own.
- **Diameter, Count, Spacing, Length, Steel grade:** each a text with tokens in braces: `{symbol}{d}` writes Ø12, `/{step}` writes /200, `L={length}` writes L=2500, `{steel}` the steel. The Diameter's text reads the bar's steel too, so the symbol can follow the grade: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` writes RB9 for a plain SR24 bar and DB16 for the others (Thai practice), and `{symbol}{d} ({steel})` writes Ø16 (B500C). A text that should stand a space apart starts with a space (` @ {step}`). A formula works too: `{= round(d / 25.4; 2)}` writes the diameter in inches. A steel given its own symbol in the rules (Manage → Rules → Reinforcement) writes it instead of the notation's, with no formula.
- **Schedule:** the bar bending schedule's title, its column headings, its total row and the note on a mark that differs. The bending schedule by the standard takes the same headings.

A text you type goes over the preset; empty, it goes back to the preset's. **Back to Lapin's notation** puts everything back. The labels' parts still say what a label holds and in which order; the notation says how each part is written. Labels on drawings and sheets, the schedules and their exports all read the same notation.

![A section with the UK's notation: 3H16 L=4000 and 21H8-200](shots/rebar-notation-drawing.webp)

## Rebar sets

A **rebar set** lays the bars of a whole slab, footing or wall as a mat, from one click, and is drawn and counted from the host: change the slab and the bars follow. The **Sets** group of the Simple rebar tab has two tools:

- **Rebar set:** click a slab, a footing or a wall.
- **Rebar set in region:** in a plan, draw a polygon; the set covers that region of the slab under it.

The tool's bar chooses the **Layer**, the **Direction**, the **Diameter** and the **Spacing** new sets get; left on **Default**, a slab's first set is the bottom layer along x, and a second set takes the crossing direction.

**Layers.** A slab or a footing has **B1** and **B2** (bottom, the first along the layer's direction, the second across it) and **T1** and **T2** (top). A wall has **E1** and **E2** on its exterior face and **I1** and **I2** on the interior one.

**Direction.** A slab's set runs along x, along y or at an angle in plan; a wall's horizontal or vertical.

**Spacing or count.** Bars are laid at a spacing (30 mm to 2 m) or as a count, spread over the host. The **cover** is the settings' unless the set has its own. Openings in the slab stop the bars at the opening's edge, each with the cover. A wall's set lies in the wall as it really is: a corner cut off with Studio (**Sketch on face**, pushed through), a notch or a slanted end stops each bar the cover inside the face it meets, measured square to that face, so a bar meeting a slanted end is shorter the higher it lies; the set follows when the cut is made, changed or undone, in drawings, the schedule and **Bars in 3D** alike.

**Legs.** A length in **Legs** turns the bar's ends into the host, which makes it a U bar.

**At the top of a wall.** A wall's vertical set ends under the wall's top by default. **At the top** chooses otherwise, as a column's bars do: **By the wall above** runs the bars on into a wall standing on this one (a stair or lift shaft, a shear wall storey on storey), past its foot by the set's lap (staggered by 1.3 laps when **Staggered splices** is ticked), and, where no wall stands above, ends them under the top with a 90° hook (12Ø) turned towards the other face; **Starter bars past the top** always runs them past the top, by a length of their own or the lap; **90° hooks inside the top** always hooks them. The longer bars and the hooked ones are counted in the schedule under the set's mark, drawn as lines in a section and dots in a plan. Where the wall above has no vertical set with a bar at a starter bar's place, the properties say how many starter bars meet nothing, so every lap is complete.

![A section across a shaft wall on two storeys: the lower wall's vertical bars run on into the upper one by the lap, the upper one's hooked under its top](shots/rebar-wall-starters.webp)

![A wall set's At the top: By the wall above](shots/rebar-wall-starters-properties.webp)

**Lapped at the stock length.** A bar over the stock length of Rebar settings is cut with a lap (the settings' lap); untick it to keep one long bar. The set may have a **Lap** of its own, as a length or in diameters (40 for 40Ø), before the settings'; **Staggered splices** moves every other bar's splices along by 1.3 laps (EC2 counts laps closer than that as one section), so neighbouring laps do not stand side by side: those bars start with a piece shorter by that much. In Rebar settings the lap is a length or **In diameters** (50Ø unless you type another number). A script's `rebar.add` lays a drawn bar across its drawing at an `offset` too (`across: {count, mode, step, offset}`, metres off the drawing's plane).

**What plans and sections show.** **Shown** chooses which bars a plan draws: **One bar** with the tag (the middle one unless you choose another), **The ends**, **All bars**, **Bars in the middle** or **Chosen bars** (see [Shown bars](#shown-bars-and-the-strings-ends)). In a section across the host, the bars are the dots they are. A plan draws a wall's set as it sees the wall: the bars at its cut or under it; a bar standing wholly above the cut (past a slanted end that a Studio chamfer cut from the wall's foot) is left out, as that part of the wall is.

**The tag.** A set is tagged with its count, diameter, spacing and layer: `28Ø12/150 B1`, with its mark in a balloon and a string along the bars. Place and drag them with their grips; the string's grip slides it along the bars. The tag's style is the **Rebar sets** kind of the labels in Rebar settings (and the set's own).

![A slab with an opening and two sets, B1 along x and B2 along y, tagged in its structural plan](shots/rebar-sets.webp)

The set's properties give its lengths and mass:

![A rebar set's properties: layer, direction, spacing, cover, legs, mark, and its lengths and mass](shots/rebar-set-properties.webp)

**The schedules.** The bar schedule gets a row for each length of a set; the bending schedule by the standard numbers each length as a sub-mark of the set's (12a, 12b…). Sets are not exported to IFC by the free module. The top sets are what a concrete slab's punching check counts as its tension steel ρl: the top sets (T1, T2) at 0° along x and at 90° along y, in the column's strip (see [Design checks](analysis.md#design-checks)).

**Rebar settings** holds the project's choices: a colour for each diameter, the text and balloon sizes on paper, the steel, the cover, the segment lengths written along the bars, and the labels' style for each kind.

## Shown bars and the string's ends

A plan or a section of a slab with hundreds of bars reads better, and draws faster, when a distribution shows only a few of its bars, as a detailer draws it by hand: one bar or three in the middle, a string from the first bar to the last with a mark at each end, the tag and the balloon. Every distribution has its **Shown** in its properties: a distribution of stirrups along a path, a rebar set, and a set of free bars.

- **All bars**, **The ends** (the first, the middle and the last), **One bar** (the middle one, or the one you type in **Which**, counted from 1 at the start), **Bars in the middle** (as many as you type, about the middle) or **Chosen bars** (their numbers typed, `1 5 9`).
- **Pick in the view**, then click a bar of the distribution in a plan or a section: that bar is the one shown. **Add in the view** adds the bar you click to those shown (a second click on it takes it away).
- **Back to the project's** goes back to the project's choice, set for each kind in **Rebar settings → Shown by default** (distributions show all their bars, rebar sets one, free bar sets all, until you choose otherwise).

Only a view that sees the distribution face on draws fewer bars: a plan of a slab, a section along a wall. A section across the bars still cuts every one of them into its dot. The schedule, the quantities, the IFC export and 3D always count every bar. A set of free bars that shows only some of its bars leaves the others out of the drawing altogether, which makes a plan of thousands of bars quick to draw. A script may set a view of its own apart (`rebar.display {id, viewId, display}`).

**The string's ends.** A distribution's or a set's string is marked at its ends by a short tick, as a dimension is. In the label style (**Marked by: A dimension string**), **Ends** chooses the mark at the start and at the end: **Tick**, **Slash**, **Open arrow**, **Closed arrow**, **Dot**, **Nothing**, or one of **This project's symbols** (a symbol you drew and saved, laid pointing out of the string, at its own size when the size is left empty or 2 mm); then their size in mm on paper, their pen and their colour. Set it for the project in Rebar settings (each kind of label), or for one distribution in its properties.

![A set of twelve free bars in a structural plan showing its three middle bars, its string with closed arrowheads at its ends, the tag 12Ø12/200 and the mark's balloon](shots/rebar-symbolic.webp)

![The Shown block of a set's properties: the mode, Pick in the view and Add in the view](shots/rebar-shown-properties.webp)

## Free bars in the model

A **free bar** is a bar of the model, not of a drawing: an IFC reinforcing bar (IfcReinforcingBar) with a centreline in space that you shape point by point, flat or bent in 3D, as the reinforcement of a curved beam, a ramp, a stair or an arch needs. The **Free bars** group of the Simple rebar tab has two tools:

- **Free bar** (<kbd>FB</kbd>): click its points. In 3D they stand where you snap them, on a host's corners and edges at their heights; in a plan, at the **Height** of the tool's bar over the storey's level. <kbd>Enter</kbd> ends the bar.
- **Bar from a line:** draft a line, a polyline or an arc on any view (in a section it lies in the section's plane) and pick it: the bar takes its points. The line stays a line; the bar keeps no link to it.

The tool's bar chooses the **Diameter**, how many **Bars** (more than one makes a set, laid at the spacing given) and the partition. A set's bars are copies of the first, laid across its plane; give it a path instead (a script's `path`) and they follow the path. Along a path they are moved, each the same way round as the first; tick **Turned along the path** in its properties (a script's `alignToPath: true`) and each also turns with the path's direction where it stands (its heading and its grade, never rolled), so the transverse bars of a curved deck stay square to it: a few sets instead of thousands of single bars. A path given by points on a curve turns them with the curve itself, not chord by chord; at a corner of more than 15° each piece keeps its own direction.

The bar is bent at each point with the mandrel's radius of the project's rules (4Ø up to Ø16, 7Ø over, as Rebar 2D bends), unless you give it a **Bend radius** of its own. **Hooks** at its start and end (90°, 135° or 180°) bend into the bar's last bend, their tails from the rules.

**Editing.** Select the bar: in 3D each point has a grip that moves it out of the bar's plane and up (across, for a bar lying flat); in a plan, a section or an elevation, its points move across the view and the grip between two points adds one there; a point's right-click removes it. In the properties every point can be typed (x, y, z), added after another or removed.

**The bend check.** The properties say the bar's **shape** (straight, L, U or polyline when it is one and lies in a plane, **Free form** when it is bent in 3D), its **nominal length** (the polygon and the hooks, as the schedule counts) and its **developed** length (along the bends), its mass, and what does not fit: a bend with too little straight bar beside it for its radius, a radius under the mandrel's, a bar that turns back on itself. These are listed, never refused: the bar keeps the shape you gave it.

![Four Ø16 free bars on an arch, one point moved out of its plane, selected in 3D with their grips](shots/free-bars-3d.webp)

![A free bar's properties: shape, nominal and developed lengths, mass, diameter, steel, bend radius, hooks, set and points](shots/free-bar-properties.webp)

**In its host.** With **In its host** ticked in the tool's bar, a bar is hosted in the beam, column, slab, wall, footing or stair its first point lies in, and **follows** it: when the host moves, turns, gets longer or thicker, each point keeps its distance to the face it was nearest, so the cover stays and the ends follow the host's ends, in the same undo step as the host's change. The properties then check the **cover** (the bar's own, else the settings'): a point nearer a face than the cover, or outside the host, is listed. Untick **Follows its host** to keep the bar where it is. A body made by a script (a girder, a pier or a deck set with `element.createBody` / `element.setBody`) is a host too: its box is taken in the direction its placement turns it to, along its own longest plan direction, and the cover is measured to its faces themselves, so a round pier's bars are checked against its curved face, and the bars follow when the script sets its body again (moved, turned, deeper). A **sloped beam** or a **leaning column** keeps its box along its own axis, tilted with it: a bar laid 40 mm over a raking beam's soffit stays 40 mm off it, measured square to it, when the beam's end is raised or lowered, and the cover is checked square to its faces.

**Anchored into.** Reinforcement runs on into the members around it: a column's bars stand in the footing and end in the cap, a wall's bars stand in its footing, a deck's bars turn down into the abutment wall. Keep such a bar hosted by the member it belongs to and list the others under **Anchored into** in its properties: **Pick in the view** and click each member in a plan or in 3D (a second click takes it off; × does too). A point of the bar outside its host is then checked against the member it lies in, with the cover measured to *that* member's faces; a point in none of them is listed as outside. Beside each member the properties show the length of the bar inside it, its bends and hook tails included. Type an **Anchorage** to have a shorter one listed; left empty, the lengths are only shown (Lapin assumes no anchorage length of its own). The bar follows its host only: move the column and its bars go with it, their lengths in the footing and the cap measured again; move only the footing and the bars stay where they are, listed if they no longer lie in it, since moving them is your decision. Moved together, the column, the footing and the cap take the bars along once. In IFC each member is connected to the bar (IfcRelConnectsElements named *Anchorage*, the host's named *Host*).

![A column bar's properties: anchored into the footing and the cap, with the length it has in each](shots/free-bar-anchored.webp)

**Own area or mass.** A strand or a special bar is not the circle of its diameter: a 15.7 mm prestressing strand is 150 mm², not 194. Type its **Own area** (mm²) or **Own mass** (kg/m, before the area) in its properties (a script's `area` or `massPerMetre`): its mass, the quantities, the schedules and the IFC cross-section count it so, while it is still drawn and built at its diameter. Empty: the diameter's.

**Drawn bars to the model.** **Bar to the model** makes the bars selected in a drawing bars of the model: each keeps its mark, diameter, steel, hooks and host, its copies across its host or its array become its set, and the drawn bar (with its copies shown in other views) is replaced, in one undo step. The schedule keeps the same rows. Stirrups and ties stay drawn (their model bars come from the beam's or column's type).

**Drawings.** Free bars are model elements in the Rebar category: plans, sections and elevations cut and see them like any body from LOD 300 (a linked model's bars from LOD 400), labelled like the drawn bars (`1Ø16 L=5400`, its mark in a balloon; drag the label with its grips), and the 3D view shows them when it shows the Rebar category (placing one in 3D switches it on). A set of free bars is tagged as a rebar set is, by the **Free bar sets** kind of the labels: its count, diameter and spacing (`3Ø16/80`), and, seen face on, a string from its first bar to its last; it may show only some of its bars (see [Shown bars](#shown-bars-and-the-strings-ends)). The bar's own label style is in its properties.

![A beam's cross-section at LOD 300 cutting three model bars made from a drawn bar, labelled 3Ø16/80](shots/free-bars-section.webp)

**Schedules and fabrication.** The bar schedule lists free bars by their mark with their nominal length, the developed one in its note (written by the project's notation: Rebar settings → Notation); the bending schedule by the standard gives a bar lying in a plane its legs, and a bar bent in 3D the code **free** with no dimensions. The BVBS export writes a planar bar as a BF2D record; a bar bent in 3D cannot be written as BF2D and is left out, said so.

**IFC.** A free bar is exported as an IfcReinforcingBar whose body is a swept disk (IfcSweptDiskSolid) of its radius along its true centreline (lines and arcs, an IfcIndexedPolyCurve), one for each bar of its set, its points as its 3D axis, its steel, diameter and length, an IfcReinforcingBarType for each mark, and the Lapin_Rebar property set (mark, shape, lengths, mass). Lapin reads it back as the same bar, under the same GlobalId.
