---
title: Structure
order: 50
summary: Columns, beams and footings, their types, and how they meet.
---

The **Structure** tab holds the frame and the foundations.

![The Structure tab](shots/ribbon-structure.webp)

## Frame

- **Column** (<kbd>CL</kbd>): click where it stands. A column goes up to its **Top**, as a wall does: **Storey above** (the default: the top of its own level, where the level above starts), a storey of the project, or **Unconnected height** (a height of its own). **Base offset** in the tool's bar sets, before you place, where the base of the columns stands from their level: 0 stands it on the level, a negative value lowers it (into a footing, say); it is the same field as **Base offset** in Properties, takes the project's units and is kept on this computer. Beside it, **Top: as the type** (the storey above, unless the column type has a height of its own), **Top: storey above**, a storey of the project, or **Top: unconnected height** with its **Height**; and **Top offset**, where the top stands from that level: 0 keeps it on the level, a negative value lowers it, whatever the base offset. On a column that goes to a level, its height follows that level when the storeys change ([Levels](levels.md)). The same fields are in Properties (**Dimensions**: **Top**, **Top offset**, and **Height (own)** when it is unconnected); choosing **Unconnected height** keeps the height the column had, and typing a **Height (own)** on a column that goes to a level lets it go at that height. A top at or under the base is refused, naming the column. A top attached to a slab, a roof or a beam still follows that. Columns from projects saved before keep the heights they had.
- **Tool Properties** (the tab that opens with the tool): while **Column** or **Beam** is on, it shows what the next one gets: its **Type** (the project's default, or one of its types, with **Edit types…** beside it), a column's **Base offset**, **Top** and **Top offset**, a beam's **Top offset**, **End top** and **Slope**. They are the same fields as the command line's bar, so a change in one shows in the other.
- **Beam** (<kbd>BM</kbd>): click its two ends; with **Arc** in the command line's bar (**Line** / **Arc**), click its two ends, then a point the arc passes through. **Curved beam** (<kbd>BC</kbd>) starts the Beam tool already set to **Arc**. **Top offset** in the tool's bar sets, before you place, where the top of the beams stands from the top of their level (where the level above starts): 0 puts it there, a negative value lowers it; it is the same field as **Top offset** in Properties, takes the project's units and is kept on this computer.
  A beam hangs from the level above: its top is at the top of its level (the level's **Top level**, where the level above starts). **Properties → Placement → Top offset (from the level above)** moves it from there: 0 keeps its top on the level above, −50 lowers it 50 mm; **Top elevation** shows where its top is above ±0.00, and you can type that instead. If a beam is not where you expect, check the heights of the levels first ([Levels](levels.md)).
- **Columns at grid** places a column at every crossing of the grid axes. To draw the axes, use **Annotate → Grid axis** (<kbd>GR</kbd>).

![A column's Top (a storey of the project) and Top offset in Properties, its base 0.5 m under its level](shots/structure-column-top-offset-properties.webp)

![The Column tool's Base offset, Top and Top offset](shots/structure-column-top-offset-tool.webp)

**Changing a column's or a beam's type and size.** Select it: **Properties → Model (3D) → Structure** has its **Type** (several selected change together) and its material. Its section's size belongs to its type: **Structure types…** beside the list changes it for every element of the type, or makes a new type for this one.

## Sloped beams

A beam may slope: give its end a top of its own. Raking concrete beams under a roof's rafters, an attic's frame, a portal's sloped beam are drawn with the same **Beam** tool, in plan.

- **In the tool's bar**: **End top** is the top of the beam's end (your second click), measured as **Top offset** is, from the top of its level; blank keeps the beam level. Or type its **Slope**, in % or ° (`25%`, `14°`): the end's top is worked out for each beam you draw, rising from the first click to the second (a negative slope falls). Setting one clears the other; both are kept on this computer.
- **In Properties** (select the beam: **Properties → Model (3D) → Dimensions**): **Top offset** is the start's, **Top offset (end)** the end's, both measured from the top of the beam's level (on a level beam **Top offset (end)** is blank: type a value to slope it, empty it to make the beam level again); **Slope** shows the slope worked out from the two and its length in plan, and takes a new one in % or °: each selected beam takes its own end top from its own length, in one undo step. **Reference line** says which line of the section the heights give: its **top** (the usual), its **center** or its **bottom** (handy when the beam sits on a sloped soffit).
- **From a script or an AI agent** (Python, the MCP server): `structure.addBeam` takes the ends' heights in the model as `z1` and `z2` (or `topOffset` and `topOffsetEnd` from the top of the level), and `structure.setBeamEnds` changes an existing beam's: `{"ids": [...], "z1": 3.0, "z2": 4.5}` sets the start's and the end's heights in the model, either one alone keeps the other, in one undo step; `structure.setBeamSlope` takes a slope (`0.25` is 25 %).
- **The section stays square to the beam**, as a cast raking beam is: a 250 × 400 beam is 400 deep across its slope, so it is deeper measured plumb (400 / cos α). Its sides stay plumb, and **its ends are cut plumb**: two halves meeting at a ridge meet on a vertical face, and corners and T joins with other beams in plan work as for level beams.
- **Columns**: a sloped beam stops at the face of a column it meets at its own height there, as a level beam does.
- **Quantities** take the **true length** along the slope: a beam 6 m long in plan rising 1.5 m is 6.185 m long, and its volume is its section times that length.
- **IFC**: the beam is an IfcBeam whose axis runs in space (a 3D line through its two ends) and whose body is its profile swept along the slope and cut plumb at its ends; its end top travels in its `Lapin_Intent` set, so Lapin reads it back as the same sloped beam.
- Not yet: a **curved** beam cannot slope (it stays level at its start's height, and Properties says why), and a steel beam's taper is not built on a sloped beam (its steel ends and holes are). A beam that follows its roof when the roof changes comes next.

![Two raking beams meeting at a ridge between two columns](shots/structure-sloped-beam-3d.webp)

![A sloped beam's Slope in Properties](shots/structure-sloped-beam-properties.webp)

![The Beam tool's End top and Slope](shots/structure-sloped-beam-tool.webp)

### Beams in sections, elevations and 3D

- **On a section, an elevation or a reference plane** the **Beam** tool draws where you click: its two clicks are the beam's ends in the model, at their heights, so a portal's beam or an attic's raking beam is drawn as it is seen. The beam goes on the level holding its lower end (a top on a level belongs to the level under it). **Reference line** in the tool's bar says which line of the beam your clicks give: its **Top**, its **Centre** or its **Bottom** (draw it along its soffit, say, under a sloped ceiling). Snap to what the view shows: a column's top, another beam's end, a roof's underside.
- **In the 3D view** an end you snap to something off the level (a column's top corner, a beam's end, a roof's corner) takes that height; an end clicked on the level takes the bar's **Top offset** or **End top**, as in a plan.
- **Under the roof**: tick it in the tool's bar and each beam you place goes under the roof over it: both its tops on the roof's underside at its ends (the lowest across its width, so no edge pokes through), less the offset typed beside it. For beams already drawn, select them and right-click: **Put under the roof** does the same, in one undo step (**…, with an offset…** asks how far under); with a roof or a slab selected with them it reads **Put under the selected roof or slab**. It is done once: if the roof changes later, the beam stays where it is.
- **Drag the ends' heights**: select a straight beam and drag the grip at either end up or down, in 3D or in a section or an elevation that sees it along; each drag is one undo step.
- **End cuts**: in **Properties**, **Start cut** and **End cut** say how a sloped beam's free end is cut: **plumb** (blank, the usual: a vertical face), **square** to the beam, or **level** (a horizontal face, the beam lying on a bearing at that height, or under a level slab at its top). The cut passes through the end's point on the reference line. A joined end keeps the join's cut, and an end stopping at a column's face stops there; a level end on a slope so shallow it would run more than half the beam past its point is cut plumb, and Properties says why. Quantities follow: the length is the beam's centre line between its two end faces, so the volume is still its section times its length.
- **Convert to…** on a section or an elevation (draw the lines with **Draft**, select them, **Convert to… → Beams**): each straight piece becomes a beam between its two ends, sloped when they differ in height; **Line drawn** says which line of the beam the lines are, and a piece steeper than **Steepest piece made a beam** (60° by default) is left as drawn.
- **Steel beams**: a sloped beam of a steel profile takes its steel ends (cut, extension, cope) and holes along its slope.

![A portal's two raking beams drawn on a section, one selected with its end height grips](shots/structure-beam-in-section.webp)

![The Beam tool's Reference line and Under the roof](shots/structure-beam-tool-place.webp)

![Beams placed under a roof in 3D, one with a level end](shots/structure-beam-under-roof.webp)

![A level beam selected: its right-click offers Put under the roof](shots/structure-beam-under-roof-menu.webp)

## Leaning columns

A column may lean: a portal frame's two columns leaning in towards a sloped beam over them, a raking post under a canopy.

- **In the Column tool's bar** (and in **Tool Properties**): **Lean** is how far the column leans from vertical, in degrees (0 to 60; blank for a plumb column), and **Towards** the direction it leans to in plan, in degrees from the x axis (0 east, 90 north). The column leans from its **base point**, the point you click: its base stays on its footing. While you place it, the plan shows it as it will stand: its cut at the base, its cut at the top moved by its lean, and the lean arrow between them.
- **Top by click** in the same bar: the tool takes two clicks, the base point, then where the top stands in plan; the lean and its direction are worked out from the column's height (its type's, else the storey's), and the plan shows the column leaning to the cursor before the second click.
- **In Properties** (select the column: **Properties → Model (3D) → Dimensions**): **Lean**, **Lean towards**, **Base cut** and **Top cut**. Several columns selected change together. **Lean towards** is absolute: turning the column's section with **Rotation** does not swing its lean; rotating or mirroring the column in the model turns its lean with it.
- **Its height stays vertical**: a 3 m column leaning 10° still runs from its level to the level above; its top stands 3 · tan 10° = 0.529 m off its base point, and its **true length** is 3 / cos 10° = 3.046 m.
- **Its section stays square to its axis**, turned about it by its rotation, as a cast raking column is.
- **Its ends are level** by default (it stands on its pad and under its slab); **Base cut** and **Top cut** may make either **square** to the axis. An end **attached** to a slab, a roof or a beam follows it along the tilted axis, as a plumb column's does.
- **Beams** stop at a leaning column's face at their own height, as at a plumb column's.
- **From a script or an AI agent**: `structure.addColumn` takes `lean` and `leanToward`, or the top's plan point `topX`, `topY` (worked out from the column's height), and `baseCut`, `topCut`.
- **Convert to…** on a section or an elevation (draw the lines with **Draft**, select them, **Convert to… → Columns**): each straight piece steeper than 45° becomes a column standing on its lower end, as tall as its rise, leaning towards its upper end; a piece within **Plumb pieces within** (1° by default) of vertical stands plumb, and a flatter piece is left as drawn (make it a beam).
- **In plan** the column is cut where the plan cuts it, and its symbol shows a **lean arrow** from its base point towards its top.
- **Quantities** take the true length; the volume is its section times that length. **IFC**: an IfcColumn whose axis runs in space (a 3D line from its base to its top) and whose body is its profile swept along the axis and clipped by its end planes; its lean travels in its `Lapin_Intent` set, so Lapin reads it back as the same leaning column.
- Not yet: a column with a **capital or a drop panel**, with **finish layers** or with **steel ends** stands plumb (its lean is kept, and Properties says why); the analysis takes its tilted axis (see [Analysis](analysis.md#what-is-analysed)), and its type's stirrups and bars follow the axis (see [Rebar](rebar.md#stirrups-on-the-beams-or-columns-type)).

![A portal frame: two leaning columns on pad footings and a sloped beam over them](shots/structure-portal-frame.webp)

![A leaning column's Lean, Lean towards and end cuts in Properties](shots/structure-leaning-column-properties.webp)

![The Column tool's Lean and Towards](shots/structure-leaning-column-tool.webp)

## Trusses and frames from lines

Draw a truss (or any frame of members: bracing, a lattice girder, a pergola's frame) as lines, give the lines profiles, and Lapin makes it one element.

1. Open a **section**, an **elevation** or a **reference plane** where the truss stands (a plan works too, for a horizontal frame), and draw each member's axis with the **Draft** tools: lines or polylines, meeting at their ends or ending on another member's line. To give lines a profile as you draw, put them on a layer named after it: `45x195 mm`, `45x95 mm`, `IPE 200`, `RHS 100×100×5`.
2. Select the lines and click **Structure → Truss from lines** (also on the **Wood** tab). **Convert to…** opens on **Member frame (truss)**: choose the chords' and the webs' profile (timber sizes or steel profiles), the grade, whether a layer named as a profile gives its lines that profile, and the kind (truss, braced frame, girder…). The list shows what will be made; **Convert** makes it, one step to undo.

Each line becomes a member. Lines on the outline are **chords** (top and bottom) or end **posts**; lines inside are **webs** (upright ones posts). At each node the members are cut: chords meeting chords are mitred (in line, cut square), a web stops against a chord's face, a post under the apex stops against both top chords. The whole truss is one element; its members are listed in its Properties with their **cutting lengths**.

**Properties → Members** of a truss:

- **Type**: the truss's lines and profiles belong to its type, so every truss of the type follows a change. **Edit the type** opens it (material, grade, kind for IFC).
- The **members' table**: each member's role, profile and grade (empty: the type's grade). A change is one step and every truss of the type follows.
- **Repeat**: a spacing and a count make copies along the truss's normal (a run of trusses along the building, at 600 mm say), each its own element of the same type; **Reversed** goes the other way. **Move**, **Copy**, **Rotate** and **Array** work on trusses too, so an array along the ridge's line places them along it.
- **Edit lines**: with a section or reference plane through the truss in front, its lines are drawn there as drafted lines on layers named after their profiles. Move, add or delete lines with the Draft tools, select the truss and the new lines together and click **Structure → Replace frame lines** (under **Truss from lines**). A line where a member was stays that member (its profile and its IFC id); a new line is a new member.

Timber trusses are listed in **Wood → Timber schedule** (frame, member, section, grade, length, pieces, volume; repeats add their pieces). **Structure → Member frames schedule** lists every frame, timber or steel. In IFC a truss is an IfcElementAssembly (TRUSS, or the kind chosen) of IfcMembers (CHORD, POST, MEMBER…), each with its role, section, grade and length in `Lapin_FrameMember`.

Not yet: lap joints and gusset or nail plates, a single-line symbol in framing plans, trusses that follow a roof's slopes on their own, and parametric templates (span and height as formulas).

## Temporary dimensions

Select one column in a plan and Lapin draws its **temporary dimensions**, along each of its own axes, to the nearest parallel wall face, column or grid axis on each side; select one straight beam and they run across it to the parallel beams, walls and grid axes either side, and from each free end along it to the beam or wall it runs toward, as a [wall's](walls.md#temporary-dimensions) do.

Where they start and end follows your [dimension reference](walls.md#dimension-reference-core-face-to-core-face) (**Annotate → Temporary dimensions…**): with **Faces of core** a column measures from its section's face (its [finish layers](#finish-layers-on-columns) left out) to the wall's core face, with **Faces** from its plaster to the wall's finish, with **Centrelines** from its centre, with **Centre of core** from the middle of its section (its centre, unless the section is off its insertion point). A beam's core faces are its sides. A selected straight beam that meets another beam or a wall at an angle shows that angle too, typed to turn it, as a [wall's](walls.md#angular-temporary-dimensions) does. Click a value, type a distance and press <kbd>Enter</kbd>: the column moves square to the line measured, the beam square to itself (as when you drag it: the beams and walls joined to it follow) or its end along it, one step to undo. The dots and the padlock work as on walls.

While you place a column, the dimensions show, read only, from the column under the cursor (its type's section and finish layers); while you draw a beam, from the line drawn. The **Temporary dimensions** list in the Column and Beam tools' bars chooses the reference.

![A column's temporary dimensions, core face to core face](shots/column-temp-dimensions.webp)

## Foundations

- **Strip footing** (<kbd>SF</kbd>) runs under walls. Its outer layers are mitred at the corners.
  Like the beam, it has **Line** / **Arc** in the bar; **Curved strip footing** (<kbd>CF</kbd>) starts it set to **Arc**.
- **Pad footing** (<kbd>PF</kbd>): click under a column. While the tool is on, it snaps to the centres of the columns of the plan's level and of the level above.
- **Pad footings under columns** puts a pad footing under each selected column that has none, at its centre and turned with it. With no column selected, it takes the columns of the plan's level (in a foundation plan, those of the level above).
- **Foundations under walls** (under **Strip footing**'s arrow) puts a strip footing under each selected wall, else under every wall of the active level. Its axis is on the centre of the wall's load-bearing core, whatever the wall's reference line, so the footing and its stem stand right under the core; the cores' lines, straight or curved, are met at corners and T's (a curved wall's footing stays on its circle), so the footings join there. They go on the level you choose, by default the one under the walls' level, and their top is at the wall's base (the footing's **Offset from level** makes up the difference). Run it again after moving walls: each wall's footing moves under it and keeps its identity.

  ![Strip footings under the ground floor's walls](shots/footings-under-walls.webp)

Draw foundations on the **Foundations** level, or give them a plan of their own.

**A strip footing is the concrete alone** unless you ask for the wall. While **Strip footing** is on, the command line's bar offers **Footing alone** (the default: a 600 × 400 mm concrete footing, a profile type made the first time) or **With wall** (the stem of a strip type on it, with its layers), and which strip type with a wall to use. The choice is kept. A footing already drawn changes with its type in **Structure types**.

![The strip footing tool's option in the command line: footing alone or with a wall](shots/structure-strip-option.webp)

**In the plans.** A footing lies under the floor, so a plan draws it dashed in the plan of the level it stands on, as a plan of a building shows what is under it. To see it cut and seen, use a **foundation plan**: in the project browser, the **+** beside **Floor plans** makes one for the active level (cut 0.50 m under it, seeing 2.50 m down).

**Drawing in a foundation plan.** It shows the level under it too, and what you draw there with a floor, wall, column or beam tool goes on that level (the Foundations of a new project, at −1.50); the footing tools keep the plan's own level. A pad footing drawn there under a column rises to the column's base; a strip footing's bottom is its type's under the level.

**A pad footing rises to its column.** A pad footing whose point lies within a column's section (to a millimetre) has its top on the column's base: the column's level plus its **Base offset**, the steps under it. Move the column, change its level or its base offset, and the pad follows. Under columns standing on one another it follows the lowest; of two as low, the one whose centre is nearest. A pad with no column over it stands on its own level, its type's **Bottom** under it. **Pad footings under columns** puts each pad in the highest level at or under its bottom (the Foundations of a new project), else in the lowest. A pad footing imported from an IFC file stays where the file puts it.

In **Properties** a pad footing shows its **Top** and **Bottom** as elevations and the column it follows. Type a **Top** to give it its own: it no longer follows the column. **At the column's base** links it back.

![A pad footing's level in Properties: at the base of its column](shots/structure-pad-level.webp)

![Columns, beams and pad footings in 3D](shots/structure-3d.webp)

Beams and strip footings are cut and moved with the same tools as walls (see [Trimming, extending, splitting and offsetting walls](walls.md)): **Modify → Split element** cuts one where you click it into two, **Modify → Trim/Extend elements** trims it back to a boundary or carries it on to one (a curved strip footing goes on round its circle; brought to another beam's axis, the two are joined), and **Modify → Offset element** copies it parallel, by its axis or between its faces.

## Piles and pile caps

Three tools in the **Foundation** group place piles (IFC's *IfcPile*):

- **Pile** (<kbd>PI</kbd>): click where it stands. The bar offers the pile type and a **Top offset (no footing)**.
- **Pile cap** (<kbd>PK</kbd>): click where the cap's centre goes. It places a pile cap (an *IfcFooting* PILE_CAP) on piles along × across (**Piles**, 2 × 2 by default), **Cap depth** deep (800 mm), its top on the level. The piles stand apart as NP 123 9.3.1 asks, three widths for driven piles and two widths plus a hundredth of their length for the others, and their axes in from the cap's sides by half a width plus one width or 25 cm, whichever is more, so a pile's face is at least one width and 25 cm from the edge (NP 123 9.4.3); one step to undo. Like the pad footing tool, it snaps to the columns of the plan's level and of the level above.
- **Piles under footings**: select pad footings or pile caps, run it, and give the piles along and across: each footing that has no piles yet gets that pattern under its lowest step, turned with it, its piles as far in from the sides as the Pile cap tool puts them. The last numbers are kept.

**A pile carries the footing over it.** A pile placed under a pile cap, a pad or a strip footing carries it: its intact concrete head goes into the footing as NP 123 9.4.4 says for its type's **Head in the footing**: 5 cm for a **Pinned** head (compression, small horizontal forces), 15 cm for a **Fixed** one (uplift, large horizontal forces). These are indicative: the type's own **Into the footing**, or the pile's own in Properties, goes before them, and emptying the pile's field gives it back its type's. Its top follows the footing when the footing changes level, and the piles go with their footing when it is moved, turned or mirrored (by dragging, its grips, its properties, Move, Rotate or Mirror), in the same undo step: a mirrored footing takes its piles across the line, turned as it is. A footing copied (Copy, Array, or Mirror keeping the original) takes copies of its piles under the copy; its toe is its length lower. A pile under no footing hangs from its level: its top is the level plus its **Top offset**. In **Properties** a pile shows its **Top elevation** and **Toe elevation**, its **Head in the footing** and how far its head is **embedded** (and whose value that is), the least anchorage of its bars into the footing (NP 123 9.4.4: at least 25 cm for a pinned head; for a fixed one by calculation, EN 1992-1-1 8.4.4, but at least 20 Ø; with the Rebar module, the type's **Bars** lay a pile cage by it, see [Rebar](rebar.md)), the footing it carries, and **Free from the footing**, which makes it hang from its level instead. **Length (own)** gives one pile a length other than its type's. Drag a pile's grip to move it, the round one to turn it.

**Pile types** are in **Structure types → Piles**: a round or rectangular section (or one from a profile library), the **Pile length**, the **Kind** (IFC's PredefinedType: bored, driven, jet grouting, cohesion, friction, support) the **Construction** (IFC's ConstructionType: cast in place, composite, precast concrete, prefabricated steel), the **Head in the footing** (pinned or fixed) and **Into the footing**, left empty for NP 123's 5 or 15 cm. A round pile can have a **Bell**, an enlarged base at its toe: its diameter, the height of the cone that widens to it, and its foot. With the Rebar module, the type also takes its **Bars**, the pile cage (see [Rebar](rebar.md#pile-cages)). The preview beside the fields draws a pile of the type under a pile cap, as the drawings draw it.

![Structure types: a bored pile type with a bell](shots/structure-types-piles.webp)

**The soil under a pile.** The type's **Soil** says what the geotechnical study gives for the pile's give, which the structural analysis takes for its axial spring (see [Analysis](analysis.md)):

- **None: the pile body alone (E·A/L)**, the default: the pile shortens as a concrete or steel bar, the soil taken as rigid, the stiffest it can be.
- **Soil stiffness k (geotechnical study)**: the soil's axial stiffness under the pile in kN/m (shaft friction and base together), as the study gives it. It is taken in series with the body: 1/k = 1/(E·A/L) + 1/k soil.
- **Static load test (Q, s)**: a test's load **Q** in kN and the **Settlement s** of the pile's head under it in mm (SR EN 1997-1 7.5 and 7.6.4, NP 123 ch. 7). Q/s is the head's stiffness as it is: the body's shortening is already in the settlement.

Saved with **Save type** (or **Create type**). A pile can have its own in **Properties → Soil**, a load test made on that pile for instance; **As its type** gives it back its type's. These values are yours, from your study: Lapin gives none of its own.

- **Plans.** A pile lies under the floor: the plan of its level draws it dashed, as it draws footings, its outline crossed corner to corner; a bell shows as a dashed circle. A foundation plan cuts it.
- **Quantities.** *Qto_PileBaseQuantities*: length, cross-section area, outer and gross surface, gross and net volume (the bell measured as its true cone).
- **IFC.** A pile goes out as an *IfcPile* typed by its *IfcPileType*, with its kind and construction; a pile cap as an *IfcFooting* PILE_CAP. An imported IFC file's piles come in as native piles where the file gives their shape.

![A pile cap on four piles in 3D](shots/pile-cap-3d.webp)

## Types and corners

**Structure types** sets the sections of columns, beams and footings: concrete sections and steel profiles. A column's **Section** is a **Rectangle**, a **Circle** or a **Polygon**, a regular one given by its **Sides** and its **Diameter** across the corners (an octagonal post, as an imported IFC may have it). Click a type in the list to change its size or its name, then **Save type**: every element of that type follows; **New type** goes back to making one. A type made without a name is named after its size in the project's units (**Manage → Drafting standards → Project → Units**): a 400 × 400 column is *Column 400×400* in millimetres, *Column 40×40* in centimetres; a type still named after its size takes the new size's name when its size changes, and changing the units renames nothing.

**Material** is what the type's elements are made of: reinforced concrete for a new type, or the profile's own material for one from a profile library (steel, timber, aluminium), until you choose another. Pick one of the project's materials, or **New material…** to make one. Their colour, hatch, joins, quantities and IFC export follow it. A strip type's is the **Footing material** (its stem keeps its layers); a pad footing's is its steps'. **Properties** shows a column's, beam's or footing's material under its type; **Change in type…** opens the type here.

**Duplicate** beside the name copies the type as „Name 2” („IPE 300 (2)” when the name ends in a number), and **↑** **↓** move it up and down the lists of its types, as in [Wall types](walls.md#wall-types).

Beams and footings join by themselves where they meet, a corner as a mitre. A beam drawn from column axis to column axis stops at the columns' faces; its length, volume and stirrups count the clear span between them. **Mitre**, **Butt** and **Swap** (the **Joins** group, the same one that serves walls) change how two beams or two footings meet; a mitre cuts both beams on the line halving the corner, at any angle and whatever their section (a concrete rectangle or a steel profile, hollow ones included), in 3D, in plans and in sections. **Match properties** (<kbd>MA</kbd>) copies one element's type and settings to others, and **Create similar** (<kbd>CS</kbd>) starts drawing another element of the same type.

![Two IPE beams mitred at a 60° corner](shots/structure-beam-mitre-3d.webp)

Any other profile comes from the libraries: **From a profile library…** searches them all (see [Profile libraries](profiles.md)).

## Types from a table

**Import…** under the list of column and beam types reads a CSV or an Excel workbook, one row a type: its name, its kind (beam, column or lintel), its profile, or its height h and width b for a rectangle, its material and mark, and for a lintel its bearing, manufacturer, code and the lengths it is made in. Lapin guesses each column from its heading, in English, Romanian, German, French or Czech (*Název*, *Výška*, *Šířka*, *Uložení*…), and reads a producer's export with columns such as *height.value* and *height.unit*; the dialog shows what it took, and you can give a field another column or another unit. A profile is looked for in the project, in your profile libraries and in Lapin's catalogue (IPE 300, HEA 240…); a row whose profile no library has is shown as not read. Rows that say no kind are what you choose (beams, columns or precast lintels). **One type for the lengths of one section** makes the rows of one section, material and maker whose names differ only by their length one type with all their stock lengths and the code of each (*KP 7 - 100*, *KP 7 - 125*… become *KP 7* with 1000 and 1250); Lapin ticks it when the file has such rows.

The preview lists each type as **New**, **Already in the project** (left as it is) or **Differs**, with what differs (*section*, *lengths*, *material*…); for these you choose, as for the wall types, **Update the project's** (its elements and the lintels that use it follow), **Keep both** (*Name (2)*) or **Skip**. The import is one step to undo. **Export CSV** writes the types in the same columns, so a list can go to a spreadsheet and come back.

![Structure types: a precast lintel type imported from a producer's table, its mark, bearing and stock lengths](shots/structure-types-lintel.webp)

## Finish layers on columns

A column type has **Finish layers, outward** in **Structure types** (the **Columns** tab): plaster, fire boards or insulation round the core. Each row is a **material**, a **thickness** and the **faces** it covers: **+X**, **−X**, **+Y** and **−Y**, the section's own axes (X along its width, Y along its length). All ticked is all round; untick a face that stands against a wall. **Add layer** adds a row, the bin removes one, and the first row is the innermost.

![Structure types: a column type with a plaster layer all round and a fire board on one face](shots/column-layers-types.webp)

- **Steel sections.** A steel I or H section is boxed round its outline, as fire boards are.
- **Plans and sections.** Each layer is drawn round the core with its own material's hatch ([Material graphics](material-graphics.md)).
- **Visibility / Graphics.** The layers fall under the column category's subcategories (core, finishes, insulation…) and obey the view styles' layers modes as a wall's layers do. A new project's plans leave finishes out by default, as they do the walls' plaster.
- **3D.** The layers show in 3D.
- **Quantities.** They are measured per layer in the column's quantities (*Lapin_ColumnLayerQuantities*): width, side area and volume.
- **IFC.** A column with layers goes out with an *IfcMaterialConstituentSet*: *Core* and one constituent per layer.
- **Walls.** A wall that meets a column stops at its outermost layer.

![A plan with two columns cut, their layers hatched round the core](shots/column-layers-plan.webp)

## Capitals and drop panels

A column type of a rectangular, round or polygonal section can carry a **Capital** and a **Drop panel** (**Structure types → Columns**, **Capital and drop panel**). A capital is **Flared**, its sides running straight out from the column's section to its top, or **Stepped**, a block; give its length and width (a round column's: its diameter) and its height. A drop panel is a plate at the column's top, under the slab: its length, width and thickness. A capital is at least as large as the column's section, and a drop panel at least as large as the capital's top. A column of a profile from a library takes neither.

![Structure types: a column type with a flared capital and a drop panel](shots/column-capital-types.webp)

The column's top stays where it was (under the slab): the drop panel sits under it, the capital under the drop panel, and the shaft stops under them. Every column of the type follows.

- **Quantities.** The shaft keeps the column's quantities; the capital and the drop panel are measured each in *Lapin_ColumnHeadQuantities* (volume and size).
- **IFC.** The column stays one *IfcColumn* whose body holds the shaft, the capital and the drop panel. An imported column whose body is a shaft with a stepped capital and a drop panel stacked as extrusions comes in as a native column with its head; a flared one from another program stays a reference.

![A column with a flared capital and a drop panel in 3D](shots/column-capital-3d.webp)

## Beam types as lintels

A beam type can be the product of a precast lintel. In **Wall types** or in a door's or window's configurator, **Lintels → Precast**, then the arrow, **Product** lists the **Beam types** first: the lintel takes the type's section (its width across the wall, its height), the shortest of its lengths that covers the opening and both bearings (a type with no lengths is cut to length), and its material unless the rule names one. Its bearing is the type's own: the bearing field shows it greyed, and a value typed there is the rule's own, until you clear it. Clicked in **Structure types**, a beam type shows its **Mark**, its **Bearing** and its **Stock lengths** (millimetres, separated by spaces or |) to change; the lintels follow the type. Importing a manufacturer's lintel catalogue (the button beside **Product**) makes each product a beam type too, so lintels and beam types are one list; products imported before still work.

![A wall type's lintels: precast, the beam type KP 7 as the product](shots/lintel-beam-type.webp)

The lintels stay parts of their wall, as before; in IFC each is an *IfcBeam* LINTEL typed by its *IfcBeamType*, and the lintel schedule lists them by the type's mark and name, with the code of the length each takes.

## Strip footing graphics in a view

A strip footing's hatch is its material's. To change it in one view (the hatch's scale or angle, no hatch, a colour), or to draw a hatched elevation of it plain, select the footing and choose **Graphics in this view…** (right-click in the plan, section or elevation, or **Properties → Graphics in view**): **Cut** sets what plans and sections hatch, **Seen faces** what an elevation hatches. See [Graphics in this view](views.md#graphics-in-this-view).

## Strip footing profile

A strip footing type is either the standard one, a stem with its layers on a footing, or any profile swept along the footing's axis, as with Revit's footing profiles. In **Structure types → Strip**, choose **Shape: Profile** and pick a profile: one of the catalogue's (rectangular, stepped in 2 or 3 steps, with a sloped top, eccentric with its stem at one edge, with a stem), made with its sizes, or one of the project's (**Manage → Profiles**, where you can also type its corners or read a drafted outline). The profile's insertion point goes on the footing's axis at the type's **Bottom** level.

Profile footings run straight or curved. Two of them meeting in a corner are mitred, and one ending against another's run goes on into it and is cut by its body, so each step meets the other's step. Plans, sections and elevations cut the swept body. The quantities give its length, cross-section area and volume, and its upright sides are the faces Site works forms. In IFC a straight one is an IfcFooting STRIP_FOOTING whose body is its profile extruded (an IfcArbitraryClosedProfileDef), cut by the corners' planes; a curved one goes as its faces. Choose **Standard** to go back to the stem on a footing.

![Stepped strip footings under a house, mitred at the corners](shots/footing-profile-3d.webp)

![A strip footing type of a profile](shots/footing-profile-type.webp)

## Structural or not

Every wall, floor, roof, column, beam and footing has **Structural (load-bearing)** in its **Properties**: ticked, it carries loads; cleared, it does not; unset, the rule decides and the box shows greyed, with where its value came from. The rule: a wall is structural unless it is a partition (its IFC type PARTITIONING), floors, roofs, columns, beams and footings are; coverings and room finishes never are. The analysis keeps its own rule for an unset wall: it takes one of masonry or concrete with a core of 10 cm or more (see [Structural analysis](analysis.md)).

![The Structural tick in Properties, set on the wall](shots/structural-usage-properties.webp)

- **Type structural**, under it, sets the tick on the elements' type: every element of the type that says nothing itself takes it.
- In **Wall types**, **Floor types** and **Structure types**, **Structural (load-bearing)** under the type's mark sets the tick on the type itself, at once and as one undo step: half-ticked and greyed while the rule decides, a click for structural, another for not structural, the arrow back to the rule.
- **Structural wall** and **Structural floor**, in the Structure tab's **Walls and floors** group, draw Architecture's walls and floors already ticked; untick **Structural** in the command line's bar to leave them to the rule. The Architecture tab's Wall and Floor leave it unset.
- **Modify → Structural** and **Not structural** set it on the selection.
- The tick is IFC's **Pset_…Common.LoadBearing**: a value typed there, or given by an imported IFC file, counts too (the tick wins over it, and Properties says when they disagree). The IFC export writes the tick into the common set; **Write derived LoadBearing** in the export's options writes the rule's value on the others too (a CDE issue and an IDS check always do).
- Filters, Quick select, clash sets and schedules read the field **Structural** (yes or no). **Visibility / Graphics → Filters → Structural usage** adds a filter of what is not structural, drawn halftone in the view.
- A floor, a roof, a column or a beam whose tick is cleared (or whose LoadBearing is false) leaves the analysis, and its report says so.

![The Structure tab's Structural wall, its tick in the command line's bar](shots/structural-usage-wall-tool.webp)

## A structural view

A view's discipline decides what it shows. A **Structure** view shows the load-bearing cores only, without the finishes. You choose the discipline in the view's properties. See [Views](views.md). With **Other disciplines halftone** on in its view settings, what is not structural (a partition, a wall whose tick is cleared) is drawn halftone with the other disciplines.

![A Structure plan: the partition halftone, the load-bearing walls in full](shots/structural-usage-plan.webp)

## Loads

The **Loads** group holds what a structural analysis needs: load cases, area, line and point loads, and the combinations. See [Loads](loads.md).
