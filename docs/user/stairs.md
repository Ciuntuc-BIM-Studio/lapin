---
title: Stairs and ramps
order: 42
summary: Place a stair or a ramp between storeys or up to any height, set it up in its type, and make the few steps up to a porch or a door.
---

<!-- video dogleg-stair -->

## Stairs

Choose **Architecture → Stair** (<kbd>ST</kbd>). Click the foot of the stair (the middle of its first riser), then a point in the direction it climbs. For an L or U stair, a third click left or right of the flight sets which way it turns. The stair climbs from its storey to the storey above. Lapin works out the number of risers, the riser and the tread from the height and the type's rules.

Select the stair to change it in the properties panel:

- **Stair type.** The shape, the rules, the construction and the railing come from the type, set up in **Architecture → Stair types**.
- **Width**, **Turn**, **Base offset** and **Top offset.**
- **Rise.** Leave it empty and the stair climbs to the storey above. A value gives the stair a rise of its own, whatever the storeys. Use it for a few steps between two levels on the same storey.
- **Fixed.** Risers, riser, tread and landing length, when you want them fixed. Leave them empty to let the rules decide.
- **Checks.** Each number against the type's rules, in green or red.
- **Own rules.** Open **Own rules** to give this stair rules of its own over its type's: the riser, tread, step, width, risers in a flight and headroom, the fields of the type's **Rules** tab. An empty field follows the type, whose value shows in grey; a number typed there is this stair's own, and **Use the type's rules** takes them all back. Each change is one undo step. The checks below measure the stair against the rules that apply. If the type's rules change so that the stair's own no longer fit (a least value above a most), the type's rules apply and a note says so; change the stair's rules or clear them.

![A stair's own rules: the type's values in grey, the least tread this stair gives](shots/stair-own-rules.webp)

![The type's rules changed under it: the note says the type's rules apply](shots/stair-own-rules-set-aside.webp)

A stair asks the floor above for an opening over itself. Untick **Opening in the floor above** if the floor should stay whole.

## Stair shapes and ready-made types

In **Architecture → Stair types**, the **Shape** tab offers: **Straight**, **Straight with landing**, **L shape** and **U shape** (each turning on a landing or with **winders**; a U with no gap is a dog-leg stair), **Spiral** (round a pole, or without one), **Curved**, **Split (bifurcated)**: a main flight up the middle to a landing, then two return flights on either side, and **Four flights (square well)**: four flights round a well, turning at three corners. For a spiral or curved stair, **Turns through (°)** sets how far round it goes; left empty, the risers and the tread decide, and given, the tread follows from it. Each stair can change it too in its properties.

With **View → Interface… → Use the new dialog frame** ticked, **Stair types** opens in the dialog frame (see [Interface](interface.md)): the list of types, the library's ready-made ones and the two **New…** entries are at the left, the name above the tabs, and the tabs are **Shape** (the shape, **In plan**, **Climbs**), **Rules**, **Construction** (the structure, the finish, the railing) and **Data** (the mark and the parameters), each with its groups that open and close and say in one line what is inside. At the right the engine's plan and section for the height to try, the numbers and the checks.

A **U shape** turned by **winders** sets each corner: **Winders at the first corner**, **Winders at the second corner** and **Straight treads between the corners**, the steps along the short side between them. With treads between, or a different count at each corner, each corner turns on its own and the well between the flights is as wide as those treads: winders, then a step or two, then winders. The library's **U stair with winders** has two in each corner and one tread between. Selected, a winder stair changes the same counts in its properties (**Winders, corner 1**, **Winders, corner 2**, **Treads between**; empty: the type's). The plan draws every riser, the winders and the walking line round both corners; the 3D, the quantities and IFC follow, an IfcStairFlight for each straight flight and the winders as one WINDER flight.

![A U stair with two winders in each corner and a straight tread between them](shots/stair-winder-u.webp)

![The winder U in plan: winders, the tread between, winders, the walking line round both corners](shots/stair-winder-u-plan.webp)

![A winder stair's properties: the winders at each corner and the treads between](shots/stair-winder-u-properties.webp)

**Four flights (square well)** climbs round a well on four sides, a quarter turn at each of its three corners, the way a stair in a stairwell tower does. **Corners made as** turns all three on a **landing** or with **winders**; with winders, **Winders at the first corner**, **Winders at the second corner** and **Winders at the third corner** set each one (each corner is a square as wide as the stair, its winders fanning from the corner of the well). The risers are split evenly between the four flights, the first ones taking what does not divide; **Landing after step** gives the first flight its own count, the rest split evenly. Each side of the well is as long as the flights along it, and at least **Least side of the well**: a flight shorter than its side starts that much past its corner, the landing before it longer (after winders, a landing of its own between them and the flight). The last flight arrives beside the foot of the first. **Turn** (left or right) in the stair's properties sets which way it goes round, and a winder stair changes its corners there too (**Winders, corner 1**, **2** and **3**). The plan draws every riser, the landings or winders and the walking line round the three corners, cut and broken where the plan's cut crosses it; the railing runs round the well and along the outside. The opening it asks of the floor above goes round the well and over the flights within the headroom, but leaves the floor at the corner where the last flight arrives, so one steps off onto the floor. In IFC it is a THREE_QUARTER_TURN_STAIR (landings) or a THREE_QUARTER_WINDING_STAIR (winders): an IfcStairFlight for each of the four flights, the winders as one WINDER flight and each landing a LANDING slab. The library's **Four-flight stair (landings)** and **Four-flight stair (winders)** (three winders at each corner) are ready to place.

![Two four-flight stairs in plan: one turning on three landings, one with three winders at each corner](shots/stair-four-flights-plan.webp)

![The four-flight stairs in 3D](shots/stair-four-flights-3d.webp)

![The floor above the four-flight stairs in plan: each opening goes round the well and leaves the corner where the last flight arrives](shots/stair-four-flights-above.webp)

![The four-flight stair type: the corners made as winders, the winders at each corner, the well's least side](shots/stair-four-flights-type.webp)

![A four-flight winder stair's properties: the winders at each of its three corners](shots/stair-four-flights-properties.webp)

The library adds ready-made types to the project: a dog-leg stair, a winder stair, a U stair with winders, a spiral stair, a curved stair, a cantilever stair, a split stair and the two four-flight stairs.

On the **Construction** tab, **Built as** chooses a waist slab, solid steps on the ground, **Open treads (cantilevered, floating)** (each step a plate fixed into the wall) or **Treads on stringers**.

The **Railing** has its **Design**: **Posts and a handrail**, **Balusters** (at most the **Baluster spacing** apart), **Glass panels**, **Cables** or a **Solid balustrade**; a square or round **Handrail**, its height, **In from the edge**, how far it **Runs on past the ends**, and its colour. In the properties panel, **Railing** puts it on other sides than the type for one stair.

![The spiral stair's type, its steps numbered](shots/stair-spiral.webp)

### A spiral or curved stair: its size, its pole, its inner tread, its underside

**Sized by** on the **Shape** tab says which two sizes you give: **Inner radius and width** (as before), **Outer radius and width** (the inner radius is what is left; a stair given another width in its properties keeps its outer radius) or **Inner and outer radius** (the width is between them, and a width set in a stair's properties is not taken). The third size is written under the fields. A spiral's **Round a pole** is ticked by default; untick it for a spiral with no pole (its treads carried by a wall, a stringer or the slab): the 3D and the plan leave the pole out.

On the **Rules** tab, a spiral or curved stair has **Least tread on the inner side**: the narrowest tread allowed at the side near the centre, as some regulations ask. **Measured in from the inner edge** says where it is measured: 0 on the inner edge itself, or as far in from it as your regulations say. The check *Tread at the inner side* joins the others in the list and on the stair; 0 leaves it out.

On the **Construction** tab, a spiral or curved stair built as a **Waist slab under the steps** can have a **Smooth underside (a helical slab)**: the slab runs under the steps a waist below their inner corners, one helical surface, instead of each tread stepped under the next. It carries less concrete; the quantities measure it. Open treads and treads on stringers have no slab, so they have no such option.

### Railings, one by one

Each railing of a stair can be selected on its own: click it in a plan or in 3D. The properties panel then shows that railing alone: its **Side** (left or right as one climbs), its **Kind** (a **Balustrade**, or a **Handrail on the wall**: the handrail on brackets, with no posts, for the side along a wall), its **Height**, its **Design** and its **Handrail**. Left blank, each is the stair type's. **Delete** (or **Delete railing**) takes that side's railing off the stair and leaves the other; **Put it back** brings it back. **Select the stair** goes back to the whole stair.

The railing's height is measured upright from the treads' nosing line to the handrail's axis, and the handrail runs parallel to the pitch. At the foot it starts half a tread before the first nosing, still on the pitch, and drops there to its post on the floor; at the top it ends half a tread past the last nosing, level at its height over the floor. At a landing it runs level at its height over the landing, round the outside of the turn or straight across the well, and steps up onto the next flight half a tread before its first nosing: no gap, and never lower than its height. **Runs on past the ends** carries it on, level, beyond both ends.

![A dog-leg stair: a click on its right railing selects that railing alone](shots/stair-railing-properties.webp)

![The dog-leg in plan, the selected railing lit](shots/stair-dogleg-plan.webp)

![The dog-leg in 3D: the railing selected on its own, a handrail on the wall on the other side](shots/stair-dogleg-3d.webp)

### A dog-leg stair's slab

A concrete stair is one slab: each flight's waist runs into the landing, so the flight's soffit meets the landing's soffit in one line, with no notch at the landing's edge, no step and no concrete counted twice. On the **Construction** tab, **Footing under the first flight** stands the first flight's foot on a footing of its own (its **Footing depth** under the floor and its **Footing width** under the first tread, flush with the first riser), exported to IFC as an IfcFooting. In IFC each railing is an IfcRailing of the stair (BALUSTRADE, or HANDRAIL on the wall) with its side, kind and height, and keeps its GlobalId when the stair changes.

### The landing

On an L, U or split stair, and a straight stair with a landing, the landing's place is yours. **Landing after step** (in **Stair types**, on the **Shape** tab, and in a stair's own properties) says after which riser of the first flight the landing comes; empty, it comes halfway. On an **L shape** with a landing (not winders), **Landing width** sets how far the landing runs across the turn, on its own: empty or 0, it is as wide as the stair. **Landing length** keeps setting how far it runs along the first flight. A spiral and a curved stair have no landing, so they have neither field.

### The landing

On an L, U or split stair, and a straight stair with a landing, the landing's place is yours. **Landing after step** (in **Stair types**, on the **Shape** tab, and in a stair's own properties) says after which riser of the first flight the landing comes; empty, it comes halfway. On an **L shape** with a landing (not winders), **Landing width** sets how far the landing runs across the turn, on its own: empty or 0, it is as wide as the stair. **Landing length** keeps setting how far it runs along the first flight. A spiral and a curved stair have no landing, so they have neither field.

### The top tread

Where the upper floor has a thick build-up (underfloor heating, impact insulation) that cannot carry the last riser, the stair can end with a tread of its own at that floor's level. On the **Construction** tab, under **Tread finish**, tick **Top tread at the upper floor**: past the last riser comes one more tread, its top flush with the upper floor, of the same finish and thickness as the other treads, on the stair's concrete. The risers stay the same; the stair is one tread longer in plan, its arrival and the opening in the floor above one tread further on. The plan draws the tread and its back edge, where the floor starts; the last step's number stands on it. The quantities count it (one more tread in the flight, the run and the tread finish longer), and IFC's Pset_StairCommon has one more tread. It ends the last flight of a straight, L, U or split stair; a spiral, a curved stair and a stair by sketch have none.

![A stair type ending with a top tread at the upper floor](shots/stair-top-tread-type.webp)

![The stair in plan: the top tread past the last riser, the steps numbered under the cut, its label and a stair tag](shots/stair-top-tread-plan.webp)

### Nosing, riser finish and bedding

The stair's riser and going are measured on the finished steps, what people walk on. On the **Construction** tab you say how the finish is built, and the concrete follows:

- **Model the nosing on the tread finish**: each tread's finish runs past its riser line by the **Nosing**, so the board is the going plus the nosing deep (plus the next riser finish's thickness: the board stops at that finish's back face). Off, the nosing is only written in the properties, as before.
- **Riser finish**: a thickness and a material of its own (by default the tread's). Each riser's finish stands on the step below, its face on the riser line, up under its tread's finish.
- **Bedding (mortar or adhesive)**: a thickness (and a material, Mortar by default) under the tread finish and behind the riser finish, down to the concrete: the tread finish stops at the back of the riser finish standing on it, and the gap behind is bedding.

The concrete is set down by the tread finish and its bed, and back by the riser finish and its bed, so the finished steps keep the riser height and the going you see in the checks, from the first step on the floor to the last one onto the floor above. A landing's slab steps back where a flight arrives, its finish running over the last riser by the nosing. Sections and 3D show the layers; the plan draws each tread's front at its nose. The quantities add the tread finish's depth to make, the nosing, the riser finish's height and area, and the bedding's volume, apart from the concrete; IFC exports the riser finish as an IfcCovering (CLADDING), the bedding as an IfcCovering of its own, and the nosing in Pset_StairCommon. The riser finish is for concrete flights and landings (a waist slab or solid); winders, a spiral, a curved stair and a stair by sketch get the bedding under their tread finish only. Everything is off by default, so a stair drawn before stays as it was.

![A stair type with the nosing on the tread finish, a riser finish and a bed of mortar](shots/stair-finish-layers-type.webp)

![A section along the stair: the finished steps, the riser finish, the bedding and the concrete set back](shots/stair-finish-layers-section.webp)

### Tread and riser schedule

Treads and risers are made by the piece to fit the stair, not bought by the square metre. **Architecture → Tread and riser schedule** (under **Circulation**) makes a field schedule from the shipped **Treads and risers** template: for each stair (by its mark) a row for each kind of piece of one size and finish, the pieces as they are made: a tread as long as the flight is wide and as deep as the going plus the nosing modelled on it and the next riser finish's thickness it runs back under, a riser finish as high as the riser less the tread finish, the top tread, and the winders' and spirals' shaped treads (sized by the board they are cut from). Each row has the first and last step numbers it covers, as the plan numbers the steps, so a piece is found on the drawing; its thickness, nosing, finish, how many and their area. **Configure…** changes it like any field schedule; its rows are the **Stair treads and risers** parts (**Rows** in the editor), each with its fields: **stairPiece**, **stairPieceStep**, **stairPieceFlight**, **stairPieceLength**, **stairPieceDepth**, **stairPieceThickness**, **stairPieceMaterial**, **stairPieceNosing**, **stairPieceArea**, **stairPieceShaped**, **stairPieceCount** and **stairPieceRef** (the stair's mark and the step number, such as *ST1/7*). A stair with no tread finish lists none.

![The treads and risers to order, by stair, piece, size and finish](shots/stair-pieces-schedule.webp)

### Numbered steps

Under **In plan** on the **Shape** tab: **Number the steps** writes each step's number in a circle, from the first riser up; **Label** writes the risers, the riser and the tread, and the width by the foot; **"UP" at the foot of the arrow** marks where it starts. Plans and sheets show them. The arrow's words, **UP** at its foot and **DN** where a plan of the storey above sees it go down, are written in the project's drawing language (**Manage → Drafting standards → Drawing language**: **SUBE** and **BAJA** in Spanish, **URCĂ** and **COBOARĂ** in Romanian); type words of the type's own in **Word for up** and **Word for down** to write those instead, and leave them empty to follow the language. The numbers stand beside the walking line, never on it: on the right going up a straight stair, on the outer side of a turn, outwards on a spiral.

The **Label** writes what the project's **Stair** tag type says, by default `Risers {stairRisers} × {stairRiserHeight}|Tread {stairTread}|Width {stairWidth}`: the same lines as always. Change that template in **Manage → Drafting standards → Tags** and every stair's label follows. The same tag type tags a stair in any view: **Annotate → Tag**, **Stair** chosen in the bar's list, writes those lines in a box with a leader. Its fields are worked out from the stair as it is now: `{stairRisers}`, `{stairRiserHeight}`, `{stairTread}` (the going), `{stairTreads}`, `{stairWidth}` and `{stairHeight}`, lengths in millimetres; its fire rating is `{Pset_StairCommon.FireRating}` (or your own **Fire rating** parameter, `{FireRating}`), and any other parameter or formula reads as in any tag. A project whose tag types were changed before has no **Stair** tag type: add one for **IfcStair** with that template.

![Numbered steps in plan, a split stair and a cantilever stair](shots/stair-numbers-plan.webp)

![A spiral, a split and a cantilever stair in 3D](shots/stair-shapes-3d.webp)

### The stair in plan: cut at the cut plane

A plan cuts a stair where its cut plane crosses it (1.20 m above the storey, unless the view sets another cut height), as drawing standards do. The steps under the cut are drawn as seen; a break line crosses the flight, slanted, where the nosings reach the cut height; the steps above it are dashed, in the style of what lies over the cut. The walking line goes on to the top, dashed past the break, with its arrow at the top. Where the cut falls on winders or on a spiral, the break goes straight across the walking line there. A stair wholly under the cut (entrance steps) is drawn whole.

Under **In plan**, **Over the cut plane** chooses **Dashed**, **Not drawn** (the stair stops at the break line, the arrow on it, and the numbers above the cut are left out) or **Whole stair, no cut**; **Break line** is a **Zigzag** or **Two parallel lines**. With **Dashed** and numbered steps, untick **Number the steps over the cut plane too** to number only the steps under the cut: the steps over it are still drawn, dashed, with no numbers. The plan on screen, the sheets and their PDF are drawn by the same engine, so they show the same stair. **Flight from the lower storey in upper plans** says how a plan of the storey above draws a stair that comes up from below: the part under its own storey's cut (the flight before the break line, the one already drawn in the plan below) **Continuous** (as the rest, the whole stair as before), **Dashed** or **Halftone** (the project's halftone grey); the part over the break, the steps arriving at this storey, stays continuous, and the railings follow the same split. A new stair type is **Dashed**; stair types made before keep **Continuous**, so no plan changes by itself. **Apply to all stair types** sets the choice shown on every stair type of the project at once (ramps are left alone), one step to undo. Like the rest of the type, it goes with **Save to library**.

![The type numbering only the steps under the cut](shots/stair-numbers-under-cut-type.webp)

### The stair on the floor above

A plan of the floor a stair arrives at shows it too: the part of the stair that reaches that floor, as the plan cuts it, with the steps, the landing and the walking line, and the arrow ends in **DN** (down) at the top step in place of the **UP** at the foot. The **Label** of the stair's sizes is written only on the plan of the floor it starts from. Numbered steps and the other **In plan** choices follow the stair's type, as on its own floor. The floor hides what lies under it: the plan draws only the part of the stair seen through the opening in the floor, and leaves out the rest, under the slab. The opening a stair asks for holds only what comes within the headroom, so it is usually shorter than the stair.

### Where a stair meets a beam, a floor or a wall

A stair or a ramp gives way to the structure it runs into. Where its waist slab goes up into the beam that carries it, where a landing reaches into a floor, or where a flight runs into a wall or a column, the stair stops at that element's face: the beam, the floor or the wall stays whole. A section then draws the two concretes as one area when they are of the same material (no line between them, and the stair's sloped soffit stops at the beam), and keeps the line between them when the materials differ. The stair's concrete volume, in its quantities and in the estimate, leaves out what lies inside the beam or the floor, so it is counted once. Stairs and ramps rank 45 in **Manage → Project settings… → Cut order**, under walls (50), floors (60), beams (80) and columns (90), and they cut nothing themselves. A beam, floor or wall of a material whose **Joins with other elements** is unticked does not cut the stair.

![A section through a concrete stair running into the beam that carries it: one concrete, no line between them](shots/stair-meets-beam-section.webp)

## Stair by sketch

When no ready-made shape fits, draw the stair as Revit does. **Architecture → Circulation → Stair by sketch** (or type `STS`) opens a board of its own: a plan of the storey, with the stair's side form beside it. Draw with Draft's tools lines of four roles, picked with the buttons at the top of the side form:

- **Boundary** (drawn green): the stair's two sides, a line or arcs end to end on each side. A line with no role counts as a boundary.
- **Riser**: one line for each riser, from one side to the other. If you draw none, the type's rules decide how many there are, and they are spread evenly along the line midway between the sides.
- **Path**: only says which way the stair climbs, from the path's start. **Climbs the other way** turns it round.
- **Landing** (drawn blue): a closed outline, a rectangle for instance, round a landing, between the two risers at its ends. The tread inside it is a landing whatever its depth: a flat slab of the stair type's landing thickness, which sections cut as any landing. With no risers drawn, a riser comes at each end of the landing and the others are spread over the flights before and after it.

![The stair's board: two green boundary lines, the side form with the numbers they make](shots/stair-sketch-board.webp)

As you draw, the side form shows what the lines make: the risers (those drawn, and how many the height asks), the riser and the tread, the width and the landings, or what is wrong. A **Landing** outline, or a wide gap between two risers, becomes a **landing**; curved sides (arcs) give winders that fan round the curve. If some numbers fall outside the stair type's rules, the stair's **Checks** say which.

**Finish sketch** makes the stair in one undo step, or says why it cannot (the board stays open); **Cancel** drops the sketch. The stair is then like any other: its plan symbol is cut at the cut plane, it gets its railings, the opening in the floor above, its quantities and its IFC. Built as a **Waist slab under the steps** (its type's **Construction**), it stands on an inclined slab of the waist's thickness under the steps, as a flight of its type's shape does; its landings are flat slabs.

![The stair in plan](shots/stair-sketch-plan.webp)

![The stair in 3D](shots/stair-sketch-3d.webp)

To change it, select the stair and choose **Edit sketch** (right-click, or in the properties), which opens the board again with the stair's lines. For a stair of its type's shape, **Draw by sketch** starts a sketch there; **Use the type's shape** takes the sketch off the stair again. A stair drawn by sketch shows its risers, riser, tread and run in the properties instead of the type's fixed numbers.

![A stair drawn by sketch in the properties](shots/stair-sketch-properties.webp)

## Entrance steps (a porch)

The steps up to a front door have a rise of their own: from the ground, a few steps below the ground floor, up to ±0.00. Lapin has a ready-made stair type for them, **Entrance steps**: 2 m wide, three risers of 150 mm, solid concrete cast on the ground, with no railing.

![Entrance steps in front of a porch, in plan](shots/entrance-steps-plan.webp)

1. **The porch.** Draw the landing as a floor: choose **Architecture → Floor** (<kbd>SB</kbd>) and click its outline outside the wall, in front of the door. A floor's top is at its storey's level (±0.00 on the ground floor) and its type gives its thickness. To change the thickness, make a floor type for porches in **Architecture → Floor types**, for example 150 mm of concrete.
2. **The steps.** Choose **Architecture → Entrance steps**. Click the middle of the porch's edge, then click on the side the steps go out to. The steps come up to the porch edge and end at ±0.00. They start 450 mm lower: their **Base offset** is −450 mm.
3. **The height.** Select the steps. In **Rise**, type the real difference between the ground and the porch, for example 300. The top stays at the porch and the foot moves up: the base offset becomes −300 mm and the steps have two risers. **Width** makes them as wide as the porch, for example 2400.

![The entrance steps' properties: rise, base offset, levels](shots/entrance-steps-properties.webp)

**Levels** shows where the steps start and end, for example −0.45 → ±0.00. With one riser (a rise of 150 mm), the step is the porch edge itself and there is no tread to build. Give the steps two risers or more to have treads in front of the porch.

The type is added to the project the first time you use it. To change it, open **Architecture → Stair types** and pick **Entrance steps**:

- **Shape → Climbs → A height of its own.** The type's rise, climbed **Up to its storey's level, from below (an entrance)**; each stair can still change it with **Rise**.
- **Rules → Rule set → entrance steps.** Risers of 120–170 mm and treads of 300–400 mm, with a single riser allowed.
- **Construction → Built as.** **Solid, cast on the ground** fills the steps down to their base. **Waist slab under the steps** builds them like an indoor stair.

![The Entrance steps type in the stair configurator](shots/stair-types.webp)

To make any other stair type climb a height of its own, choose **Climbs → Up to → A height of its own** on its **Shape** tab (see the next section). To change a placed stair into entrance steps, pick **Entrance steps** as its **Stair type**: it moves down so that its top is at its storey's level.

![The house with its porch and entrance steps in 3D](shots/entrance-steps-3d.webp)

In IFC, the steps are an IfcStair of type STRAIGHT_RUN_STAIR. Its flight is an IfcStairFlight with its NumberOfRisers, NumberOfTreads, RiserHeight and TreadLength, and Pset_StairCommon carries the same numbers. The porch is an IfcSlab.

## A stair to any height

A stair does not have to go from one storey to the next. On a type's **Shape** tab, **Climbs → Up to** chooses **The storey above** or **A height of its own**, with its **Rise**, and **Starts** says where it starts:

- **Up to its storey's level, from below (an entrance).** It ends at the storey's level and starts the rise lower, as entrance steps do.
- **From its storey's level up (a terrace, a platform).** It starts at the storey's level and climbs the rise: 1.20 m up to a terrace or a loading dock, for example.

Each stair placed can climb another height: type it in **Rise** in its properties (empty: the type's). Climbing from the level, a new rise keeps the foot where it is; coming up from below, it keeps the top.

## The space under a stair

The space under a flight can be furnished: a storage cupboard, a closet office, a reading nook, an entry with a bench and coat hooks, a playhouse for small children or a dog's bed. Select a straight stair and click **Space under the stair…** at the bottom of its properties (or **Architecture → Under-stair space**).

![The under-stair configurator: the reading nook under the flight](shots/under-stair-dialog.webp)

The configurator lists the ready-made styles on the left: **Storage cupboard**, **Closet office**, **Reading nook**, **Entry and mudroom**, **Toddler playhouse** and **Dog bed house**, and your project's own styles above them. Pick one and change it in the middle:

- **Placement.** **Under flight** (on an L or U stair), the **Open side** (by default the side away from the turn), where it **Starts at** and **Ends at** along the flight (empty: from where the underside is 300 mm over the floor, to the last riser) and its **Depth** (empty: as wide as the stair).
- **The front.** The **Low part** closed by **Cupboard doors** (about the **Door width** each, with **Shelves behind the doors**), a **Closed panel**, or **Left open**; a **Bookcase at the high end**.
- **Feature.** A **Desk with a shelf** (and a light), a **Bench with cushions** (drawers in its front), a **Mudroom bench and coat hooks** (cubbies for shoes under it), a **Playhouse door** (and a **Window beside the door**) or a **Dog bed** behind a framed opening, each with its sizes.
- **Materials.** The **Board thickness** and the **Carcass**, **Fronts** and **Fabric** materials, from the project's.

On the right, the preview shows the space seen from its open side under the flight's soffit and from above, its length, depth and heights, and its parts. Every part is cut by the slope; a part with no room under it (a desk where the stair is too low) is left out and the preview says so. **Create** or **Apply** is one undo step. **Save as style…** keeps what fills the space as a style of the project; **Update style** saves it again, and every space of that style follows.

![Under-stair space in the properties panel](shots/under-stair-properties.webp)

The space is an element of its own, hosted by its stair. When the stair changes (width, rotation, risers, type), the space is built again under it, and it is deleted with the stair. Its placement fields are in the properties panel, and **Configure…** opens the configurator again.

![The six styles, under six stairs](shots/under-stair-3d.webp)

Plans, sections, elevations and sheets draw it like any other element: cut where the plan cuts it, seen below.

![The reading nook in plan, the others beside it](shots/under-stair-plan.webp)

![A section along the flight through the reading nook](shots/under-stair-section.webp)

**Architecture → Under-stair schedule** lists each space's parts, with their pieces, material and volume, and totals by material. In IFC, the space is an IfcElementAssembly ("Under-stair space") of IfcFurniture (shelves, desk, bench, cushions, bed), IfcDoor, IfcPlate, IfcDiscreteAccessory (handles, coat hooks) and IfcLightFixture, connected to its IfcStair.

## Ramps

Choose **Architecture → Ramp** (<kbd>RU</kbd>). Click the middle of the ramp's lower end, then a point in the direction it climbs; for an L or a switchback, a third click left or right of the flight sets which way it turns. The first time, the project gets the library's **Ramp 6 %**: 1.20 m wide at 6 %, in flights of at most 9 m with landings of 1.50 m between them, a slab of reinforced concrete under a finish, handrails on both sides. It climbs to the storey above unless its type or its **Rise** says otherwise.

**Architecture → Entrance ramp** is placed like entrance steps: click the middle of the porch edge, then the side the ramp goes out to. It comes up 450 mm from the ground to ±0.00, solid on the ground, and **Rise** changes it as it does the steps.

Ramp types are made in the same configurator, **Architecture → Stair types**, with **New ramp type**, or from the library's **Switchback ramp** and **Entrance ramp**:

- **Shape.** **Straight**, **Straight, with landings**, **L shape** or **Switchback (back and forth)** with its **Gap between flights**; the **Width**, the **Slope** in per cent, the **Longest flight** (longer, the ramp is split into flights of equal length with landings between them) and the **Landing length**. The run in plan is the height over the slope: 3 m at 6 % is 50 m. **Climbs** works as for stairs.
- **Rules.** **Steepest slope** (8 % by default), **Minimum width** and **Headroom**. The checks show in red a slope steeper than the rules allow, a flight longer than the longest, and a landing shorter than 1.50 m or the ramp's width.
- **Construction.** **A sloping slab of reinforced concrete** of its **Slab thickness**, or **Solid, cast on the ground**; the finish and the railing as for stairs.

![The switchback ramp in the configurator](shots/ramp-types.webp)

Select a ramp to see its type, **Width**, **Turn**, **Base offset** and **Rise**, a **Slope** and a **Landing length** of its own (empty: the type's), its flights' lengths and its checks. Plans draw its flights and landings, the arrow up, and the slope in per cent along each flight. A ramp that climbs to the storey above asks that floor for an opening, as a stair does.

![The switchback ramp and the entrance ramp in plan, the slope along each flight](shots/ramps-plan.webp)

![The ramps in 3D](shots/ramps-3d.webp)

In IFC a ramp is an IfcRamp (STRAIGHT_RUN_RAMP, TWO_STRAIGHT_RUN_RAMP, QUARTER_TURN_RAMP or HALF_TURN_RAMP) typed by an IfcRampType, made of IfcRampFlights, landings (IfcSlab LANDING) and IfcRailings.

## Railings

**Architecture → Railing** (<kbd>RL</kbd>) draws a railing of its own along a balcony's edge, a terrace or a gallery: click its points, Enter finishes. It takes the stair railings' designs (posts and a handrail, balusters, glass, cables or a solid panel), its height (1 m by default), base offset, handrail profile and sizes and post spacing in its properties; its points are dragged by their grips (Ctrl/⌘-click an edge's middle adds one). In IFC it is an IfcRailing (GUARDRAIL).

A railing's segments may be arcs. Right-click near a segment of a selected railing for **Make arc** (or **Make straight**), then drag the round grip at the arc's middle to bend it through a point; right-click a corner's grip for **Fillet corner…** or **Chamfer corner…**. **Fillet** and **Chamfer** (FILLET, CHAMFER) take railings too: click a railing on the two segments either side of a corner, or click two railings whose ends meet, or would meet carried on: they become one railing, the first one, round the arc. Its handrail, rails and glass follow the arc in short straight pieces no more than a millimetre off it, its posts and balusters are spaced along the arc as along a straight segment, and its length is the arc's own. **Draft → Convert → Railing** keeps a fillet's arc: lines, arcs and polylines that meet end to end become one railing (untick **One railing where they meet end to end** for one each). In IFC the true curve is its Axis. Stair and balcony railings follow their stair or balcony.

A railing is split, trimmed, extended and offset with the walls' tools: **Modify → Split element** cuts it in two where you click (an arc into two arcs of the same circle; the first keeps the id), **Modify → Trim/Extend elements** brings the end beyond a boundary back to it or carries the nearer end on along its end segment (an arc round its circle), and **Offset** copies it parallel, arcs concentric, its corners where the moved segments meet. Their lengths add up to the railing's.

**Continue path.** Right-click the grip on an end of a railing, an MEP run, a path, a road or a retaining wall → **Continue path** (or type **CONTINUE** with it selected and click near an end): the next clicks add points beyond that end, with typed lengths and angles as any point takes them, and **A** draws the next ones as arcs going on tangent to the line (**L** back to straight lines, **U** takes back the last point). **Enter** adds them all at once, one undo step; **Esc** drops them. The element keeps its identity: a railing's posts are laid along the whole line, a run's branches stay where they were along it (its end lets go of the port it was on), a path's stations go on (continued from its start, it starts earlier). Walls, beams and other elements of one segment are drawn on from an end with their own tool, as before.

![A railing with an arc split in two on its arc](shots/railing-split.webp)

![A railing with a rounded corner](shots/railing-fillet.webp)

## Balconies

**Architecture → Balcony** (<kbd>BY</kbd>) hangs a balcony on a wall: choose its style in the command line's bar and click outside the wall's face, where it goes; it stands on that side of the wall at the storey's floor level. A **Juliet balcony** clicked by a door or window centres on it, 200 mm wider. Where no wall is near, the balcony stands where you click. **Balcony by outline** draws any shape: click its corners, the first edge lies against the building. **Gallery edge** draws a mezzanine's edge over a double-height space with two points (the void on the left, the gallery on the right).

A drawn balcony's edges can be arcs too: **Balcony by outline** has the same shapes as the Floor tool's bar, and the selected balcony's corners and edges take **Fillet corner…**, **Chamfer corner…** and **Make arc** from the right-click; its slab is built along the arcs and its area measured on them. Its railing follows an arc edge (and a curved or rounded front) with its posts or balusters at the post spacing along the arc, as along a straight edge: at the corners, the ends and the spacing between, not at every short straight piece the curve is drawn in.

**Which edges of a drawn balcony carry the railing.** The first edge lies against the building and never has a railing. The edges next to it that run away from the building (more out than along) are its **sides**; the others are its **front**. So **Railing on** works as on any balcony: **front** leaves the side returns open, **all** rails them too. A slanted edge, such as a bay's 45° cheek, counts as front; where no edge is plainly the front (a triangle), the edges farthest from the building are. To choose the edges yourself, select the balcony in a plan: a small dot stands a little inside each edge but the first, marked **R** where the railing is and **–** where it is not; click a dot to put the railing on that edge or take it off (one undo step each). Once edges are picked by hand they stay so until **Railing edges as Railing on says** in the balcony's properties puts them back; drawing the outline again with another number of corners does the same.

![A balcony drawn by its outline: Railing on front leaves its side returns open; the dot on the right side was clicked, so that side has its railing too](shots/balcony-rail-edges.webp)

The built-in styles cover the kinds people ask for:

- **Juliet balcony**: a railing of balusters in front of a French door over a small stone ledge on two brackets.
- **Cantilevered slab, glass**: a concrete slab cantilevered from the floor through a thermal break, tiled to a fall, a drip under its edge, glass on three sides.
- **Stacked, on posts**: a slab on steel posts at its front, which stand on the balcony below (or the ground); repeated storey over storey.
- **On steel brackets**, **Hung from tie rods** (rods from the front corners up to the wall), **Rounded corners**, **Curved front** with a solid parapet.
- **Loggia**: recessed into the facade. It cuts its recess through its wall (an opening as wide as the loggia and as high as its **Recess height**), builds its side walls and a ceiling slab behind the face, and stands its own **Back wall** (of the wall's type, as high) the loggia's depth inside, where the door goes. The railing is at the face.
- **Corner balcony**: along the wall and round the building's corner, back along the side wall; clicked near a wall's end, it wraps that end.
- **Mezzanine gallery edge**: the gallery's slab behind its edge, a fascia over the edge and a bar railing.

![Balconies on the first floor: a Juliet balcony at the door, one on posts, a corner balcony, a loggia, a curved and a rounded one and one hung from rods; the second floor's balcony overhead, dashed](shots/balconies-plan.webp)

A plan draws a balcony's slab, finish and railing as it cuts or sees them, and the balconies of the storey above dashed, overhead. Sections and elevations draw its slab, railing, posts and brackets.

### The configurator

**Architecture → Balcony configurator** (or the gear beside **Style** in a balcony's properties) works as the roof configurator does: the styles on the left (the project's own, then the built-in ones), the balcony's fields in tabs on the right, over its plan or a section through its middle as the draft would build:

- **Shape**: the **Kind** (Juliet, cantilever, posts, brackets, loggia, corner, mezzanine), the **Outline** (rectangular, rounded corners with their **Corner radius**, a curved front with its **Front bulge**, or the polygon drawn), **Width** and **Depth**, a corner balcony's **Return along the side**, a gallery's slab and **Fascia height**.
- **Slab and finish**: the **Slab thickness** and material, the **Edge** (square, a **drip** under it, a **nosing** of the finish past it, or **tapered** to its **Edge thickness**), the finish's thickness and material and its **Fall (%)** to the front (the finish thicker at the wall), the **Soffit**, and the **Thermal break** (80 mm between the slab and the floor inside; the schedule and IFC say so).
- **Railing**: the railings' designs (posts and a handrail, balusters, glass, cables, a solid panel) or a **parapet** of its own thickness and material, or none; its height, on the front alone or the sides too, how far in from the edge, the handrail and posts, the colour.
- **Supports**: **Carried by** none (a cantilever), **posts** (round or square, their size and spacing), **brackets** (their depth, height and spacing) or **hangers** (the height the tie rods are fixed at above the slab), and their material.
- **Loggia**: the recess height, the side walls' thickness, the slab past the face, the ceiling slab and the back wall.

![The balcony configurator: the styles, the shape and the plan](shots/balcony-configurator.webp)

![Its supports, over a section through the balcony](shots/balcony-configurator-section.webp)

**Apply** changes the balcony in one step. **Save as style…** keeps it as one of the project's styles (a balcony type), which the tool's bar and the properties offer; **Update style** saves it again into its style, and every balcony of the style takes it; a style is renamed or deleted (its balconies keep how they are) beside its name. A style is a type: its cost articles (Construction → Map articles) measure its balconies.

![A balcony's properties: its style and every field of its kind](shots/balcony-properties.webp)

In the properties panel a balcony shows only the fields its kind uses (a loggia's recess, a bracket's depth only on brackets). Its grips drag it along its wall, its front's middle sets the depth (a loggia's: how deep the recess goes), its sides' middles the width; a drawn one is dragged by its corners. A loggia's recess and back wall follow it, and go when it is deleted.

**Stack on storeys above** (in the configurator, the properties or **Architecture → Stack on storeys above**) copies the balconies selected onto every storey above their own in one step, with Copy to storeys: a copy hangs on the wall of its storey that stands where its wall does, a stacked loggia cuts that storey's wall, posts stand on the balcony below.

![The south front in 3D: the Juliet balcony, the balconies stacked on posts, the corner balcony and the one hung from tie rods](shots/balconies-3d.webp)

![From the north: the loggia cut into the wall, the curved balcony with its parapet and the rounded one](shots/balconies-3d-north.webp)

**Architecture → Balcony schedule** lists each balcony with its storey, style, kind, width, depth, area, railing length and design, what carries it and its thermal break, with the totals. In IFC a balcony is an IfcElementAssembly (USERDEFINED, "Balcony") of an IfcElementAssemblyType, made of its parts: the slab an IfcSlab (FLOOR), the finish and soffit IfcCoverings (FLOORING, CEILING), the railing an IfcRailing (GUARDRAIL) or a parapet an IfcWall (PARAPET), posts IfcColumns, brackets IfcDiscreteAccessories (BRACKET), tie rods IfcMembers, the thermal break an IfcBuildingElementPart; a loggia's recess is an IfcOpeningElement in its wall. Lapin reads its own back as balconies.

The limits a stair is checked against (riser, tread, width, headroom, slope) are the project's **Stairs** rules: see [Rules](rules.md), where **Apply to stair types** copies a changed pack into the types already made.
