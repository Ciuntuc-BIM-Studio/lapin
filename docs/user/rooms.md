---
title: Rooms and room colours
order: 45
summary: Place rooms with a click inside walls, name and number them, and colour or hatch them on a plan by function or department, with a legend.
---

## Placing a room

Choose **Architecture → Room** (<kbd>RM</kbd>) and click inside a space closed by walls. Lapin finds the room's outline between the faces of the walls, curtain walls and columns around the point. Doors do not open the room: it closes across them. A column standing in the room is left out of its area.

The room keeps up with its walls. Move a wall and the room grows or shrinks with it. If a wall is deleted and nothing closes round the room any more, it keeps the outline it had, and its stamp turns red. **Architecture → Update rooms** stores the outlines the rooms find now.

On a plan with [plan regions](views.md#plan-regions), the Room tool's bar shows **Within region**: choose a region (the selected one comes first) and a click places a room only inside its outline, on what the region draws: on the other storey the region shows, or among the walls its own cut meets (a mezzanine's room over the room below). **Fill the region** places a room in every space the walls close inside the region that has none yet, in one undo step. A room that would reach past the outline is refused rather than cut.

For a space without walls all round, such as a terrace or one end of an open-plan area, use **Room by outline** and click its corners. That room keeps the outline you draw.

![A plan with two rooms coloured by function and a colour legend](shots/rooms-plan.webp)

A drawn room's edges can be curved, as a floor's: the **Room by outline** bar draws a **Polygon** whose edges may be arcs (**Arcs (Space)**), a **Rectangle** or a **Circle**, and the selected room's right-click offers **Make arc**, **Make straight**, **Fillet corner…** and **Chamfer corner…**. Its area and perimeter are measured on the true arcs, and in IFC its space's profile is the true curve. A room found from its walls follows them, so its outline is not edited this way.

**Modify → Split element** cuts a drawn room in two along a line of two points: the part you click keeps the room, the other is a new room with the storey's next number, and their areas add up. **Modify → Trim/Extend elements** trims it by a straight boundary. A room found from its walls is divided by a room separation line instead.

![A drawn room with a curved edge and a rounded corner, a round room and a balcony with a curved front](shots/rooms-curved.webp)

## Room separation lines

An open-plan kitchen and living room, the two ends of a hall, a gallery's landing: spaces with no wall between them that should still be rooms of their own. **Architecture → Room separation** (<kbd>LS</kbd> for a line) draws a line that bounds rooms as a wall would, with no body: a **line** (chained, each click the start of the next; set to **Arc** in the command line's bar it is an arc: its start, its end, a point it passes through), a **polyline** (its corners, then <kbd>Enter</kbd>), a **rectangle** (two opposite corners: the zone inside it becomes a room of its own), or a **circle** (its centre, a point on it). Draw it from wall to wall; an end a hair short of a wall's face still closes on it.

![An open-plan kitchen and living room parted by a room separation line, each room with its own area](shots/room-dividers.webp)

The rooms around it find their outlines again at once, with no **Update rooms**: a 6 × 4 m room split by a line down its middle is two rooms of 3 × 4 m, each with its own area, stamp and finish; place a room on the other side with **Room**. Select the line and drag its grips (a line's ends, a polyline's corners and sides, a circle's centre and radius, an arc's ends and middle), or delete it, and the rooms follow: deleted, the room is whole again. The rooms on either side meet exactly on the line, so their areas add up to the whole room. A line that stops in the middle of a room bounds nothing and changes nothing.

![The separation line selected, its east end dragged a metre south: the kitchen and the living room follow](shots/room-divider-grips.webp)

A separation line bounds the floor but is not a wall: a room's **wall finish** and its **skirting** stop where they meet it and run along the walls only, and the finish's quantities (plaster, tiles, paint) leave the line's length out. The floor finish still covers the whole room up to the line.

On plans of its storey it is drawn as a thin dashed line; it has no body, so the 3D view, sections and quantities of the building leave it out (its length is in its quantities). Drafted linework becomes room separation lines too: **Draft → Convert → Convert to…**, **Room separation lines**. In IFC it is an **IfcVirtualElement** (BOUNDARY in IFC 4.3) with its line as a FootPrint curve, which Lapin reads back as a room separation line.

## A room's properties

Select a room by clicking its stamp or anywhere inside it. In the properties panel:

- **Name** and **Number.** New rooms are numbered by level: 101, 102… on the ground floor. A room's name is its function's until you give it one of your own; emptied, it goes back to the function.
- **Function**, **Department** and **Floor finish.** Type anything, or pick a value other rooms already have.
  Left empty, a finished room's **Floor finish** is its finish's floor (the material of its top layer, shown greyed in the field): its tag, its formulas and documents read `{finishFloor}` as that until you type one of your own.
- **Usable**: whether the room counts in the [building summary](#building-summary)'s usable floor area. Empty, it goes by its function: technical rooms, shafts and circulation are not usable unless you say **yes**; any other room is, unless you say **no**.
- **Height.** Empty means the level's height.
- **Ceiling**: what the room's ceiling is. **the slab above** (the default) measures it to the slab, under its finish's ceiling layers. **the false ceiling** takes the false ceiling over the room, when it has one ([False ceilings](ceilings.md)): the room's **Finished ceiling height** is the false ceiling's underside over its finished floor, its volume goes up to it, and its walls' finish set to go up to the ceiling stops under it (the finish's own ceiling layers stay under the slab, in the plenum).
- **Own colour** and **Own hatch** override the colour scheme for this one room, and **Own opacity** its colour's opacity (empty: as its scheme).

The quantities below show the room's net area (without the columns; with a finish, to the finish: see [Room finishes](#room-finishes)), its perimeter and its volume. Drag the grip on the stamp to move the stamp.

![A room's properties](shots/room-properties.webp)

## Doors and windows from the room

You can choose a room's doors and windows from the room itself. Tick **Doors and windows from the room** in its properties, which is off by default. A small plan numbers the room's sides. **Add door** or **Add window** adds a row where you pick the type, the side and the **Offset** from the middle of that side, and a window's **Sill**.

Each row makes an ordinary door or window in the wall on that side: it is selected, flipped, scheduled and exported like any other, and placing doors on walls works as before. A door opens into the room. Untick the option and the room takes its doors and windows away, keeping the list; tick it again and they come back. Only straight walls take them for now.

A [space layout](python.md#space-layout-cells) fills these lists from each room's function and its rules: change them here as for any room; when the house is rebuilt a door you moved or flipped keeps where you put it and a row you added stays.

In an [apartment type](groups.md) these doors and windows go with the room: every instance has its own in the wall on that side, whether that wall belongs to the apartment or to the building. Where no wall can take one, its row says so.

![A room's doors and windows, by type and side](shots/room-openings.webp)

![The door and the window in the plan: the door opens into the room](shots/room-openings-plan.webp)

## Outdoor spaces

A terrace, loggia, balcony or porch made by a [space layout](python.md#space-layout-cells) is an **outdoor space**: a room that is exterior in IFC and counted apart from the usable area. Its properties hold its own settings, and changing one remakes what it has, in one undo step:

- **Outdoor space**: terrace, loggia, balcony or porch.
- **Covered**: under the floor above (a loggia) or open to the sky.
- **Floor under it**: the building's floor type (*building*, a loggia), a floor of its own (*own*: tiles on a screed to falls over concrete, a porch or a balcony), a roof terrace (*roof*: over a room below, with waterproofing and insulation) or *none*.
- **Fall to the drain (%)**: its screed falls to a drain by its open side.
- **Open sides**: a *railing* or a *parapet* wall along the sides that face the outside (not those against the house), or *none*, at **Railing or parapet height**.

The build-ups and heights are indicative: check them against your own norm. Rebuilt, the house keeps what you set here unless the layout's rules say otherwise.

## Room tag

**Architecture → Room tag** (or **Room tag…** in a room's properties) sets what every room's stamp shows on plans, line by line: the name, number, function, department, area, gross area, perimeter, height, volume or floor finish, or a text of your own. The first line is bold. **Drafting standards → Tags** shows the same tag as text: `{name}|{number}|{area}`.

![The Room tag dialog](shots/room-tag.webp)

A line may also show the room's own parameters, its storey's and the project's: the list offers them under **Parameters**, **Its storey** and **The project** once a room has them. A storey's parameter is read by every room on it: give the storey a parameter *code* = K1 and a room's line `{storey.code}.{number}` writes *K1.1*; change it to K2 and every stamp follows. A room's parameter may be worked out by a formula from them (*Room index* = `{storey.code}.{Hall}.{Flat}.{number}`), and the room schedule has a column for each room parameter: see [Parameters worked out by formulas](interface.md#texts-worked-out).

**Compact stamps, decimals, scales and DXF layers.** Above the lines:
- **Line spacing**: from one line to the next, in text heights. Lapin draws 1.5; 1.0–1.2 gives a compact stamp.
- **Area decimals**: 0, 1 or 2 (*4 m²*, *4.3 m²*, *4.36 m²*). **As the project rounds areas** follows **Manage → Drafting standards → Project → Area rounding**, which rounds to 0.1, 0.5 or 1 m² first. Both together: the area is rounded to the step, then written with these decimals.
- **Decimal mark**: **Comma** writes *4,36 m²*, as the Nordic countries and most of Europe do. It changes the area, perimeter, height and volume of the stamp; a formula on the stamp still reads them as numbers.

Each line has its scales, **Shown from 1:** … **to 1:** (empty: any). For example: the number always, the name to 1:200, the area to 1:100. The stamp then shows the number alone at 1:500, the number and name at 1:200, and all three at 1:100 and larger, and it adapts as you change the view's scale. **Each line on its own DXF layer** puts each line's text on a layer named after its field: *ROOM-TAG-NUMBER*, *ROOM-TAG-NAME*, *ROOM-TAG-AREA* (*ROOM-TAG-LINE4* for a text of your own). A layer typed under **DXF layer** wins for that line. Without either, the texts stay on *TEXT*, as before. The screen, sheets, PDF and DXF all show the same stamp.

![Room tag: a compact stamp with the area to one decimal and a decimal comma](shots/room-tag-format.webp)

**Drawn as** a symbol of your own, the stamp looks as you drew it: boxes, lines, and texts that hold the fields (`{storey.code}.{number}`, `{name}`, `{area}`, `{Floor finish}`). Draw it in **Symbols…**, then choose it in **Drawn as**; **The lines below** goes back to the lines. See [A tag drawn by a symbol](drafting.md#a-tag-drawn-by-a-symbol).

![A room stamp drawn by a symbol of one's own](shots/room-tag-symbol.webp)

## Area rounding

Rooms show their area to the hundredth of a square metre. **Manage → Drafting standards → Project → Area rounding** rounds it instead to **0.1 m²**, **0.5 m²** or **1 m²**, half up, as the Nordic countries write room areas (12.27 m² becomes 12.5 m² at 0.5, and 12 m² at 1). It applies to every room area Lapin shows: the stamps on plans and sheets, the colour legend and the Room colours dialog, the room schedule, the floor areas in a room's quantities, and the areas a document fills in. Each room is rounded on its own and a total adds up the rounded rooms, so the schedule's column sums to its total. The model keeps the exact area: the IFC file, the volumes and the other quantities are never rounded. In a project in feet the step is in square feet.

## Room colours

**View → Room colours** colours the rooms of a plan. Pick a scheme, choose what it colours by (**Function**, **Name**, **Department**, **Number** or **Floor finish**), and set **This plan shows** to the scheme. Each value the rooms have gets a row with:

- a **Colour**, and its **Opacity** (0–100 %; empty is opaque): below 100 % the plan's lines show through it, which keeps a plan readable on the dark theme's background,
- a **Hatch** from the project's patterns, with its **Scale** and **Ink** colour,
- and a preview of how it looks.

**Fill missing colours** gives every value without a colour one from a soft palette. **New** and **Duplicate** make more schemes, for example one for a client presentation and one by department.

![The Room colours dialog](shots/room-colors.webp)

The colours are drawn under the walls, the furniture and the door swings, so the plan stays readable. They print on sheets and go into PDF and DXF exports; the PDF keeps their opacity, the DXF draws them opaque. A new plan shows no room colours until you choose a scheme for it, in **Room colours** or in the plan's properties.

## Colour legend

**Annotate → Colour legend**: click where the legend goes on the plan. It lists the colours the plan's rooms use, with their names, and follows any change to the scheme. Move it with **Move**.

## Area plans

Building permits are often checked against areas that are not the rooms' net areas: a gross floor area to the outside face of the walls, a floor area ratio (FAR) area with stairs and shafts left out. **Area plans** keep these as areas of their own, in **area schemes** that are independent of each other and of the rooms.

- **Architecture → Area schemes** lists the schemes. A new project has two: **Gross floor area** (types Gross, Shared, Open) and **FAR area** (Counted, Exempt: stair, Exempt: lift shaft, Exempt: service shaft, Exempt: plant room, Exempt: shelter, Void). **New** and **Duplicate** make more (Rentable, for example).
- Each scheme has its **types**. A type **counts as** Counted, Exempt or Excluded, and has its own colour and hatch. Rename a type and its areas follow.
- **New area plan** makes a plan of the current level that shows that scheme's areas (a plan per scheme and level). Rooms are not drawn in it. Any plan can become an area plan in its properties (**Area plan of**).

In an area plan:

- **Architecture → Area** (<kbd>AA</kbd>): click inside the building. The area's outline is found from the outer walls round the click, along the face chosen in the tool's bar: **Outside face**, **Centreline** or **Inside face**. The partitions inside do not split it. The area stays on the walls: move a wall and the area follows. If the walls are taken away, it keeps its last outline and its tag turns red.
- **Area by outline** draws an area corner by corner (a balcony, a void, an exempt shaft).
- Areas of different schemes may overlap; each plan shows only its own scheme. An area's type is chosen in its properties.
- Each area is filled in its type's colour and tagged with its name and area. The tag is the scheme's (**Tag** in Area schemes), with fields such as `{name}`, `{number}`, `{areaType}`, `{area}`, `{perimeter}` and formulas `{= …}`.
- **Area legend**: click where it goes. It lists the types used on the plan with their totals, then the counted, exempt and excluded totals (the exempt one as a share of the counted) and the scheme's checks, met (✓) or not (✗).

**Checks** are formulas of `counted`, `exempt`, `excluded` and `total` that must hold. The FAR area scheme starts with *Exempt areas up to 30 % of the counted area*: `exempt <= 0.3 * counted`. Edit them in Area schemes.

**Area schedule** (in Area schemes, or the project browser's new schedule list) lists a scheme's areas by level and type, with each level's total, the totals per type and per category, the exempt share and the checks. Names, numbers and types typed in it go into the areas. Areas are rounded as the project rounds room areas.

In an IFC export each area is an IfcSpace (GFA for a scheme marked **Gross floor area in IFC**, otherwise user-defined), with its quantities and the set Lapin_Area (scheme, type, category). Each scheme is an IfcZone grouping its areas.

![A FAR area plan: the counted area, an exempt stair, the legend with its check](shots/area-plan.webp)

![The Area schemes dialog](shots/area-schemes.webp)

### Site, coefficients and targets

Nothing in the rules is fixed: each scheme works out its own totals and targets with formulas you write, because the rules differ by country and municipality. You can set them up on the first day of a project, before any plan exists, and every change to the model is checked against them.

In **Area schemes**, under **Site and targets**:

- **Site area**: type it in, or pick a parcel drawn on a terrain (Site → Parcel). A scheme linked to a parcel follows it when the parcel changes.
- **Coefficients**: values of your own with a name the formulas use, such as `maxFar` 1.50, `exemptCap` 0.30 and `maxCoverage` 0.40.
- **Cap**: a pool on one status (usually Exempt), written as a formula such as `exemptCap * farArea`. The part of that status up to the pool is `within`; the part above it is `overflow`, which a total can count elsewhere.
- **Totals**: the scheme's own sums, such as `far = counted + overflow`.
- **Targets**: what is **allowed** and what is **used**, both formulas, such as *Max FAR area*: allowed `maxFar * site`, used `far`. The dialog shows each target met (✓) or not (✗), with what is left.
- **Footprint**: the building's outline on the ground floor, taken from the walls (a fence or a garden wall left out, as in the [Building summary](#building-summary)). If you tick **Footprint** on an area type, the areas of that type are used instead (for a cantilever, for example). The coverage ratio is then `footprint / site`.

Formulas can use `counted`, `exempt`, `excluded`, `total`, `areas` (how many), one type's total as `type.Exempt_stair` (the type's name with an underscore in place of spaces and signs), `site`, `footprint`, the coefficients, totals and targets by name (`farArea`, `farArea.used`, `farArea.remaining`), and, when the scheme has a cap, `pool`, `overflow` and `within`. A formula can be written plain or as `{= …}`. Checks can use the same names: `far <= farArea`. A formula that cannot be read, uses an unknown name or refers to itself is refused, and the message names it.

**From a preset…** makes a ready-made scheme. *FAR with an exempt pool (Turkey, indicative)* follows one real rule: balconies, shafts and gallery voids are exempt only up to 0.30 × the permitted FAR area, anything above that counts toward FAR, and some basement uses count toward neither. It is only an example: check its coefficients and formulas against your own regulations.

The **area schedule** gives the site area, the footprint, the coefficients, the pool and overflow, and the totals. For each target it shows used, **Allowed**, **Remaining** and **Status** (OK / NOT MET). An area legend adds the site area, the pool, the totals and each target (for example *✓ Max FAR area: 980.00 m² of 1500.00 m² (520.00 m² left)*). Targets and checks always cover the whole building. In IFC, the scheme's IfcZone carries the set Lapin_AreaScheme, with the site area, the footprint, the coefficients, the pool and overflow, the totals, and each target's allowed, used and remaining values and its status. The zone is written even before the scheme has any areas.

![Site and targets in Area schemes: the Turkish preset with its targets](shots/area-targets.webp)

### Walls by role, groups and adjustments

**Walls by role.** Regulations often measure each wall its own way: façades to the outside face, party or boundary walls to the centreline, fences and retaining walls not at all. Choose **By wall role** in the Area tool's bar (or as the area's **Wall face**): each outer wall round the click is then measured to the face its role gets in the scheme.

- A wall's **Area role** is in its properties: **External**, **Internal**, **Party or boundary** or **Site (fence, retaining wall)**. Left on automatic, it is worked out each time and shown as *Automatic (external)*: a wall whose IsExternal is set is external, a retaining wall or parapet, or a wall with open ground on both sides (a fence), is a site wall, a wall along the edge of the site's parcel is a party wall, a wall on the building's outer edge is external, the rest are internal. A wall type can carry a role for all its walls (a party-wall type, a fence type).
- In **Area schemes**, under **Walls by role**, the scheme says which face each role is measured to: Outside face, Centreline, Inside face or Ignored. By default external walls go to the outside face, party walls to the centreline, internal and site walls are ignored. Two regulations are two schemes; the walls stay as they are.
- An ignored wall closes nothing, so a fence touching two buildings no longer joins them into one area.
- To leave one wall out of every area search, whatever face the area follows, set its Area role to **Site**.

**Groups.** Each building on the ground storey is a group, numbered west to east (*Building 1*, *Building 2*); an area counts in the building it stands in, on any level. In Area schemes, under **Groups**, give a building a name of its own, or add groups such as *Garage* or a phase, and type one in an area's **Group** (in its properties or in the schedule's Group column; emptied, the area goes back to its building). When a scheme's areas fall in two groups or more, the **area schedule** lists them group by group, each level and type under it, with each group's totals and footprint, then the site's totals. Formulas read a group's totals beside the site's: `Building_1.counted`, `Building_2.footprint`, `Garage.type.Counted`; a target such as *max footprint of building 1* is allowed `300`, used `Building_1.footprint`. The site's FAR, coverage and targets stay the whole site's. In IFC the area's group is in Lapin_Area, and each group is an IfcZone inside its scheme's zone.

**Adjustments.** For the special cases, keep the automatic outline and adjust it: select the area, then **Add to area** (a cantilever that counts) or **Subtract from area** (a void, a shaft) and draw the region over or against its outline. The area's final outline is the automatic one with the regions added and without those taken out, and it still follows the walls. The area's properties show automatic + adjustment = final, with **Reset to automatic**. The tag adds a line *adjusted: …* (or use `{areaAuto}`, `{areaAdjust}` and `{adjusted}` in the scheme's tag), the schedule adds the **Automatic** and **Adjustment** columns, and totals, checks and targets use the final area. If the walls move so that a region no longer touches the outline, the area's tag turns red until you check it.

![An area adjusted by hand: a shaft taken out, its tag says so](shots/area-adjusted.webp)

## Building summary

**Project → Building summary** (also in **Architecture → Area**, under **Area schemes**) gathers the figures a building permit asks for, worked out from the model on every change and never stored. Each figure says how it was measured; type a value over one and it is marked **Typed** (empty it and the measured value is back). Rules differ by country: what counts where is yours to set, and the settings below the figures are only a starting point.

- **Footprint**: the vertical projection of the storeys above ground onto the ground, to the outside face of their walls (PN-ISO 9836). Parts below ground, outside steps and ramps, and open balconies are left out unless you tick them in. Beside it, the area schemes' footprint ([Site, coefficients and targets](#site-coefficients-and-targets)); **Coverage reads** chooses which one the coverage ratio uses. A fence or a garden wall drawn as walls is not the building: on a storey with rooms, a wall that encloses none of them is left out of the footprint and the gross area (both say so), and so is a wall whose area role is **site**; give a room-less annex's walls the role **external** to count them.
- **Gross floor area**: each storey to the outside face of its walls, summed, with each storey's own figure below it. Basements, attics and underground garages are in unless you untick them; terraces, balconies and loggias are out unless you tick them in. A storey more than half under the reference ground level is a basement; one named attic, loft, pod or mansardă is an attic; a basement whose rooms are mostly garages is an underground garage.
- **Usable floor area**: the rooms that are usable, to their finished faces. A room's **Usable** property says yes or no; left empty, its function decides, and **Not usable by function** lists the functions that are not usable (Technical, Circulation, Shaft to start with).
- **Outdoor areas**: terraces, balconies, loggias and porches ([outdoor spaces](#outdoor-spaces)) and the balconies you draw, apart from the usable area.
- **Gross volume**: each storey's outline up to the next storey (the top one to its own height, the one under a pitched roof up to the roof's wall plate), and the space under the pitched roofs' planes.
- **Heights** from the **Reference ground level**: a level you type (from ±0.00), or the foot of a door you pick (the main entrance). **Ridge height** goes to the highest point of the roofs, **Cornice height** to where a pitched roof meets the outside face of the walls (a flat roof's top), **Parapet height** to the top of the walls of type parapet; **The height goes to** chooses which one is the **Building height**.
- **Storeys above ground** and **below ground**, counted against the reference ground level.
- **Least** and **Greatest roof pitch**: each roof's eave pitches; a flat roof counts as 0°, and an imported roof is read from its faces.
- **Site area** (typed here, or a parcel; empty, the first area scheme's site, else the project's first parcel) and the **Coverage ratio**, footprint ÷ site.

**Building summary schedule** makes a schedule of the same figures (also in the project browser's list of new schedules): place it on a sheet or export it to CSV or a workbook as any schedule. A number typed in its **Value** column types the figure over. The area schemes' formulas read the figures as `building.` and the figure's name: `building.coverage <= maxCoverage`, `building.height <= maxHeight`, `building.footprint`, `building.grossArea`, `building.usableArea`, `building.volume`, `building.storeysAbove`. In an IFC export the IfcBuilding carries the set **Lapin_BuildingSummary** with every figure that has a value (angles in radians), which point the height goes to, and the names of the typed ones. An imported IFC's elements are read as they are; nothing is added to them.

![The building summary: the figures, how each is measured, the switches](shots/building-summary.webp)

## Space layout: rooms on the axes

**Architecture → Space layout** (SY) sketches a house's rooms before any wall exists, then builds them; [Space layout](space-layout.md) walks through it with pictures. The plan fades, the layout is drawn over it and its controls take the place of Properties; **Done** (or Esc) leaves it. **New layout** starts from three bays by two (axes A–D, 1–3) with a small house's programme and the ground floor as one room to cut. The layout is kept in the project as a short text (the same text as a notebook's layout cell, see Python): every gesture is one step that **Undo** takes back.

- **Arrange**: drag a line between two rooms to move it (one grows, the other shrinks; it stops where a third room begins); drag a room onto another of similar size to swap them; click a room to select it.
- **Cut**: draw a line across a room. It snaps to the nearest axis (a structural wall) or to the 10 cm module, and splits the room; the smaller part becomes the room chosen in the programme (choose *Kitchen*, then cut it off the living room) or a new room.
- **Paint** and **Erase**: brush squares (0.30 to 1.20 m) into the selected room or out of every room, for L and T shapes.
- **Lines**: click a line to give it a role (shell wall, structural, partition, open, glazed, railing); with Shift, the whole boundary between its two rooms; *From code* takes it back to the role the layout gives it (the outline a shell wall, a line on an axis structural, the others partitions).
- **The programme**: each room with its area between the lines against its target (red when more than 15 % off). The square button **places** its block: sized to its target area, it goes on the free cells where you click (a terrace beside the house). The padlock **locks** a room: no gesture moves it, nor does Adjust (the word `locked` on its line in the text).
- **Storeys**: a tab per storey; **+ Storey** adds one on top with the stair where it is and the rest one room to cut. The storey below shows as a dashed ghost, to stack bathrooms and walls. The stair is one block through all floors: moved on one, it moves on all.

Under the programme: the storey's room and outdoor areas, the silhouette (the building's outline), terraces the floor above leaves and cantilevers over the floor below, and the layout's warnings. **Build** makes the walls, floors, rooms and outdoor spaces, the stair, the doors and windows, and the roof chosen beside it (*No roof* unless you choose one); built again after a change, they keep their IDs. **Adjust** proposes the lines moved toward each room's target area, keeping who touches whom: the proposal is drawn dashed until you **Accept** or **Discard** it.

In a notebook, a layout cell shows the same drawing and the same tools: each gesture rewrites the cell's text, **Undo** under it steps back, **Text** opens the text.

## Room dimensions

**Annotate → Room dimensions** (<kbd>ID</kbd>) dimensions the inside of the rooms on a plan at once. Each side of a room gets an aligned dimension string just inside it. The string has a point at each corner of the side and at the jambs of each door and window in it.

- With rooms selected, only those are dimensioned. With a [plan region](views.md#plan-regions) selected, the rooms inside it are, and the others' strings stay as they are. With nothing selected, every room of the plan's level is.
- Asked on a site plan, which sees the whole model from above and cuts no wall, the strings go to the level's floor plan instead. A dimension's text height can be set on its own in Properties (**Text height**, mm on the paper; empty: its dimension style's). Text heights are on the paper, so on a 1:500 site plan the same text is five times larger in the model than on a 1:100 plan.
- The points hold on the walls, like any dimension's. Move a wall and the strings follow it.
- Run it again on a room to make its strings anew, for example after adding a door. The old strings are replaced, not doubled.
- Very short sides, under 30 cm, are left out. Edit or delete any string as you would one you drew.
- Rooms in a row can share one chain across the walls between them, carried through the exterior walls at its ends, and a length said twice (across a shared wall, or on a room's opposite side) is left out: **Chain rooms in a row**, **Wall thickness at the ends** and **No duplicate strings** in the dimension rules (the last one on in new projects).
- A finished room can be measured to its finishes instead of its walls: **Measure to → The finished faces** in the dimension rules' Room dimensions tab. Each side then reads as the room's area does, the walls' finish at the floor taken in (a 4 × 5 m room tiled 1.5 cm: 3.97 × 4.97); a room without a finish keeps the walls' faces.
- Which strings are made, their order, offset, spacing and style are set in **Annotate → Dimension rules…**; see [Exterior dimensions and dimension rules](drafting.md#exterior-dimensions-and-dimension-rules). The outside of the building has its own tool, **Exterior dimensions**.

![Two rooms dimensioned inside: a string for each length, the door and windows on it](shots/room-dimensions.webp)

## Room finishes

**Interior → Finish room** (<kbd>FR</kbd>) lays a finish in the room you click: its floor, its walls' finish and its ceiling, each following the room's outline as the room does. Move a wall and the finishes go with it. **Interior → Room finishes** edits the finishes; **From the library** brings in ready-made ones: Living room, Bedroom, Bathroom, Kitchen, Ground floor on slab and Technical room. While the tool is on, the properties panel shows the finish it lays, to choose before the click. A room's **Finish**, in its properties, lays another one or takes it off.

A finish has:

- **Floor**, its layers from the finished floor down (tiles, adhesive, screed…). The floor's openings in the room (a stairwell) are taken out. **Through the doors, to the wall's axis** carries the floor on under each door, so the next room's floor meets it at the wall's axis.
- **Walls**, its layers from the wall's face into the room, round the room's islands too. Each layer may change material up its height, as a wall type's layer does: in the Bathroom, paint above ceramic tiles up to 2100 (13 mm thick, tiles and adhesive); in the Kitchen, a band of tiles from 900 to 1500. A piece with no material leaves nothing there. The doors and windows of the walls round the room are cut out, and their reveals lined with the same layers, from the room's face to the frame (a bare opening's to the wall's axis); a window's bottom too, unless a sill board covers it on the room's side. A curved wall's doors and windows are cut too, their sides square to the arc as the wall's hole is (a door 900 wide on the wall's axis is a little narrower on the room's side of a round room), and the floor runs through its doors to the axis along the arc. **Height**: empty, up to the ceiling.
- **Ceiling**, its layers from the slab above the room down (from the room's height when there is no slab), its openings taken out.
- **Skirting**: a skirting type laid round the room, broken at its doors (see Skirtings, under Floors and roofs).
- **A structural slab under the floor**: a reinforced concrete floor of its own under the floor's layers, its thickness and how far past the room's outline it goes (under the walls). It is a floor like any other, in the structure, and its schedule.

**Save** changes the finish, and every room that has it is laid again. **Finish selected rooms** lays it in the rooms selected. **Duplicate** makes a copy of the finish to change (*Bathroom 2*), the arrows move it up and down the list, and **Save to library** keeps it in this computer's type packs (or a firm folder) to bring into other projects, as other types are ([Save to library](interface.md#save-to-library-at-a-type-configurator)).

**A type of its own for the floor, the walls and the ceiling.** By default a finish is one type for its three parts. Ticked, each part has a type of its own, named after the finish (*Bathroom · Floor*, *Bathroom · Walls*, *Bathroom · Ceiling*), so a schedule or another program tells the screed from the plaster; renaming the finish renames them, and unticking it shares the finish's type again (the parts' types and their parameters are kept). **Type parameters** lists the finish's parameters, and each part type's when they have their own, as any type's (a code, a fire rating, a property of IFC's standard sets).

**Plan hatch.** On plans, a finished room's floor is hatched as its finish says, under the walls, so sheets, the PDF and DXF print it (layer FINISH-HATCH). In the finish's **Floor**, **Plan hatch** chooses **from its material** (the default: the top layer's surface pattern, its hatch for elevations, where it is seen, in **Manage → Materials**, else one its name suggests: tiles, boards for parquet and laminate, a cross for carpet, lines for vinyl, speckles for a poured floor, else diagonal lines), an **own pattern** (any pattern of the project, with its scale, angle and colour) or **not hatched**; a scale and an angle apply to the material's pattern too. A plan seen from below (a reflected ceiling plan) hatches the ceilings instead, by the **Ceiling**'s **Plan hatch** the same way. A room's **Floor hatch**, in its properties, turns it off for that room. A view style's **Floor finish hatches** (**View → View settings**, **Manage → View styles**) turns it off for whole views: it is on in Architectural, off in Structural, MEP and Coordination. With room colours on the plan, the colour fills the room and the hatch is drawn over it. Where the view style's **Floor surface hatches** hatch the floors by their material ([Floors](floors-roofs.md#floors)), a finished room shows its finish's hatch alone: the finish lies on the floor.

**Where the tiles start.** Without more, a finish's hatch lies from the project's origin, so its first tile is cut wherever the room happens to be. To start whole tiles at a corner, select the room: **Hatch origin** in its properties takes two lengths, right (x) and up (y) from the lowest left corner of the room's outline (in the project's directions, a turned plan included), and **At the corner** puts it on the room's lowest left corner as the plan in front shows it. In a plan, the selected room also shows a **hatch origin grip**: drag it to where a tile should start, a joint or a door's threshold. The origin moves with the room when its walls move; the reset button beside it takes the hatch back to the project's origin. The same origin starts the ceiling's hatch in a plan seen from below. See also [Material graphics](material-graphics.md#hatch-origin).

![A plan with the bathroom's floor hatched as tiles and the living room's as boards](shots/room-finish-hatch.webp)

Each finish measures, by material, its **gross** area (the room's outline, nothing deducted: the floor's area, the walls' perimeter times each piece's height) and its **net** area (what is built: the doors, windows and floor openings taken out, the reveals and the floor through the doors added; the reveals' share is in the quantities, as RevealArea), and its volume. **Interior → Finishes schedule** lists every finished room by part and material, with the totals by material at the end; like any schedule it charts, exports and goes on a sheet. In IFC a finish is an IfcCovering: FLOORING, CLADDING or CEILING, each with its layers as an IfcMaterialLayerSet (each layer its material and thickness, as walls and floors have; a layer's pieces up the height, tiles to 2100, said in its description). A part with a type of its own carries the same layer set on its IfcCoveringType.

A finish lines what the room's walls already have: if the wall types carry their own plaster, give the room's walls only what goes over it (paint, tiles), or use wall types of the core only.

**A room's fields from its finish.** A tag, a schedule's formula or a symbol's text reads what the room's finish shows: `{finish.name}` the finish's name, `{finish.floor}` its floor's top layer (*Ceramic tiles*), `{finish.walls}` and `{finish.ceiling}` the layer facing the room. **Room tag** offers them as **Finish**, **Finish: floor**, **Finish: walls** and **Finish: ceiling**. They are worked out every time, never stored: lay another finish and the stamps follow. A door reads its room's through `{room.finish.floor}`.

**A finished room is measured to its finishes.** Its area, perimeter and volume, in its quantities, on its stamp, in the room schedule, the colour legend and a document's usable area, are measured to the finished face of its walls: the walls' finish at the floor (the tiles on the adhesive, say 1.5 cm) is taken in along every side, so a 4 × 5 m room finished so has 3.97 × 4.97 m. The volume goes up to the finished ceiling (the ceiling's layers under the slab above, else under the room's height). The doors' gaps are not the room's: the finished face runs on across them, even when the floor runs on through the doors. The measures to the walls stay in the quantities as the gross floor area, the perimeter and the gross volume. Change the finish or take it off and the room's area follows at once, with no **Update rooms**.

![The room finishes: the Bathroom's floor, walls with tiles up to 2100, and ceiling](shots/room-finishes.webp)

![A room's properties with its finish](shots/room-finish-properties.webp)

## Finish painter

Room finishes line rooms whole. The **finish painter** paints faces: a wall's sides, inside and **outside** (a facade's ETICS, a plinth of stone), a floor's top and its underside (a ceiling), a floor's edges, a column's sides, each whole or in parts you divide it into. **Interior → Finish painter** (<kbd>FP</kbd>), or **Finish painter…** in **Room finishes**, enters it as an edit mode: walls, floors, columns, beams and what is painted stay, the rest is faded, and **Done** (<kbd>Esc</kbd>) leaves it. Its panel holds the tools and the **palette**:

- **Surface finishes**: the project's own, each its layers from the face outward. The **Library** brings in ready-made ones (indicative build-ups): ETICS EPS 100 (adhesive, 10 cm EPS, render), ETICS mineral wool 100, Lime plaster 25, Wall tiles, Stone cladding 30, Paint, Floor tiles, Gypsum board ceiling. **+** beside the palette's filter (**New surface finish…**) makes one of your own: its name, what it is for (walls, floors, ceilings or any face, which only orders the palette) and its layers, one a line from the face outward, a material and its thickness in millimetres (*EPS insulation 100*). The pencil beside a finish of the project changes it the same way, and every face painted with it follows. Each is one step to undo.

  ![New surface finish…: its name, what it is for and its layers, one a line](shots/surface-finish-new.webp)
- **Room finishes**: each room finish of the project split into its walls, floor and ceiling (the floor's layers turned over, from the slab up). Change the room finish and the faces painted with it follow. Its pieces up the height (tiles to 2100) are not used on a face: split the face instead.
- **Wall finishes**: each wall type's finish outside its core (**exterior**) and inside it (**interior**), from the core outward, read from the type every time: a floor's edge or a parapet takes the facade's render and plasters, and follows the wall type when it changes. A floor's edges and soffit are finished all at once with **Finish edges…** (see [A finish on a floor's edge](floors-roofs.md#a-finish-on-a-floors-edge)).
- **A material**: one material and a thickness in millimetres, **Paint with it**.

The tools:

- **Brush**: click a face and the region under the cursor is painted with the finish chosen; in 3D the region lights up as the cursor moves over it. With **Whole face** on, the whole face is painted, replacing what was on it. A click on a finish already painted paints the face under it. In a plan the brush paints a wall's side (the one nearer the click) or a floor's top.
- **Split by rectangle**, **Split by line**: draw right on a face in 3D, as Studio's Rectangle and Line do (the same inferences, a typed size); the face is divided along it, and each part is painted on its own. A rectangle inside a face is a panel of its own, taken out of the part round it. A split drawn after painting divides what was painted: the region under the brush gets the new finish.
- **Eyedropper**: click a face and its finish is chosen in the palette.
- **Clear**: click a region and its finish is taken off (with **Whole face**, the face's; its splits stay).

Every click is one undo step. What is painted belongs to the face, kept in the face's own coordinates: move, lengthen or retype the wall and its finishes go with it; delete it and they go too. A flipped wall keeps its finishes on the same side of the building.

Each painted region is built: its layers are bodies of their own material from the face outward, the face's doors and windows cut out of them, so plans and sections cut and hatch them by material (a style that leaves the finishes out of plans leaves them out too), elevations and the 3D show them, and IFC exports each as an IfcCovering (CLADDING on a wall, FLOORING on a floor's top, CEILING under it) related to the element it covers (IfcRelCoversBldgElements). At a building's outer corner the layers of two facades are mitred and meet (right-angled corners). A curved wall's sides are painted the same way: the finish follows the curve (in the same facets as the wall itself), its doors and windows cut out, it is measured on the face itself (its length along the curve by its height), split at a height or by shapes drawn on it, and mitred where the wall meets another at an outer corner; a straight wall standing against a curved one divides its face there. A finish never stands outside its face: on a wall that rises to a roof's gable or is attached to a roof or another body, it follows the wall's top, slopes and steps included, and when the wall's top changes later (attached, detached, the roof changed) what was painted follows it; a split drawn past the wall's top paints only the part on the wall. Each measures, by layer and material, its net area (openings out), its gross area and volume; **Interior → Surface finishes schedule** lists them by element, face and material with the totals, and the cost estimate takes them as finishes.

A room keeps being measured to its room finish: a face painted inside it does not change its area.

![The finish painter: the facades painted with ETICS, the plinth split at 900 and clad in stone](shots/finish-painter.webp)

## Rooms in 3D and in IFC

Rooms are hidden in the 3D view, so they do not cover the building. **Visibility / Graphics** in the 3D view can show them.

In an IFC export each room is an IfcSpace, with its number, name, function, areas and volume.

## Rooms from an IFC file

**File → Import → Import IFC…** brings the file's spaces in as rooms, whichever program wrote them (Revit, ArchiCAD, Allplan, Bonsai…):

- each goes on **its own level**, the one the file puts it in;
- its **outline** comes from its shape (an extrusion, a B-rep or a mesh, or the footprint drawn beside it); it keeps that outline, it does not follow walls;
- its **name** is the space's long name and its **number** its name (as Revit and ArchiCAD write them); its **height**, and its **base offset** when it starts above its level (a gallery, a raised floor), come from its shape;
- its **function**, **department** and **floor finish** come from the file where it says them (the object type or the space category, a Department property, the floor covering), so a colour scheme by function or by department colours them at once;
- everything else the space had in the file, its property sets and quantities (Pset_SpaceCommon, BaseQuantities, the program's own sets), is kept and listed, read-only, under **IFC properties** in its properties, with a filter when there are many.

The import's message says how many rooms came in. Look for them on their levels' plans (each shows its stamp), in a **Rooms** schedule (**+** under Schedules in the browser) or in the browser's IFC tab; the 3D view hides rooms.

A space whose shape gives no outline still comes in, with its name and properties, as a room without an outline: it is listed in the schedule but drawn nowhere. Select it (the browser's IFC tab), open its level's plan, then **Find by a click** (click inside its walls) or **Draw outline** in its properties.
