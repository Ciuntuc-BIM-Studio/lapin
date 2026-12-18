# Layer extents (forum topic 89)

A tester (benlungu) asked to "unlock" the layers of an assembly and edit them at the element's edges: a floor modelled to the
edge of a foundation or a wall whose finish should go on 2 cm over that edge; and, when a layer is extended, to say whether it
cuts the element it runs into or not. In Revit the workaround is to model two floors and split the wall into two or three
walls; doing it on the layers keeps one element. (The reply on the forum showed another workaround: an offset wall and join
priorities, or a wall sweep.)

## The model

- The element keeps its type's layer set and its usage (`IfcMaterialLayerSetUsage`); nothing changes on the type.
- **An extent** is the element's own design intent, in its attribute `layerExtents` (carried in `Lapin_Intent` like every
  attribute, so a Lapin IFC file brings it back): `{layer, edge, index?, offset, cuts?}`.
  - `layer`: the layer's index in the layer set (as the type lists it, whichever way the wall is flipped).
  - `edge`: a **wall**'s `start`, `end` (along its axis, whatever ends there: a free end or a join), `bottom` or `top`;
    a **floor**'s `outline` (all round) or `edge` with `index`, its contour's edge from corner `index` to the next (an edge's
    own extent wins over the outline's).
  - `offset`: metres; positive past the edge, negative short of it; at most 1 m either way. 0 takes the extent away.
  - `cuts`: whether the piece past the edge is taken out of the walls and floors it meets. Off (the default) it overlaps
    them: both keep their volumes and the quantities count it twice, as asked.
- An element without extents (every element made before) builds exactly as it did; nothing to upgrade.

## What it builds (derived on every ask)

- **Short of an edge**: the layer is built shorter where it is built (`Walls.Geometry`'s reach and `LayerSpan`, the floor's
  contour moved in by `Polygon2.Offset`, per edge).
- **Past an edge**: a piece of its own (`Walls.ExtentPieces`, `Slabs.ExtentPieces`), added *after* the cut priorities (which
  would take it back: a floor outranks a wall), cut by the openings, and joined in one body with the part of its layer it goes
  on from (`LayerExtents.AddJoined`), so a section draws no seam. A wall's strip past an end runs the layer's whole height
  (each of its height pieces in its material, a zoned core's zones); under its base and over its top, its footprint as the
  joins leave it. A floor's piece is its layer's outline moved out less the outline it is built to.
- **Cuts**: every wall and floor takes out of itself the pieces past the edges, set to cut, of the walls and floors round it
  (`LayerExtents.CutBy`). They are read under a narrow key (`LayerExtentReads`, `extents:<class>`, touched when an element
  gets, changes or loses extents; stamped as the class for undo), so an edit of an ordinary wall rebuilds nothing more.
- So **plans** (a wall's cut runs on past its ends; a floor draws each layer's own outline once), **sections** (the engine
  cuts the bodies), **3D**, **quantities** (net volumes of the parts) and **IFC** (bodies as built, layer sets kept) follow.
- GlobalIds stay: the element is the same entity, its parts keep their keys.
- **A floor's contour edited** (`updateSlab`): an edge's extent follows its edge (the new edge along the old line, its own
  index first); one whose edge is gone goes with it.
- **Refused** (each with a message): a reference (its body is its file's); a layer of no thickness; an edge the
  element does not have; a layer stopping short of both ends (or bottom and top) by more than it is long (high); a floor
  layer's outline that would cross itself.
- **IFC import**: nothing is added to imported elements; an extent is only set by the user.

## Editing (stage 1)

Properties → **Layer extents** on a straight wall or a floor: a row per extent — the layer, the edge, the offset, **Cuts
others** — and **Add a layer extent** (the first free place, 2 cm past). Each change is one command, one undo step
(`architecture.setLayerExtent`; a change of layer or edge is the old one taken away and the new one set, one `edit.batch`);
`architecture.clearLayerExtents` takes them all away. Both are in the command catalogue; a guest editor may run them (every
`doc.execute` an editor may).

## Stage 2 (decision 578)

- **Edit layers** (Architecture → Edit layers, or the button under the rows): an edit scope (kind `Layers`, walls and floors
  kept, the rest faded, the selection kept). The one wall or floor selected shows each layer's outline, dashed, and a grip on
  each edge of each layer (`layerEdit.ts`, `LayerEditOverlays.tsx`). The engine says where the edges are as built
  (`architecture.layerEdges {id}` → `{layers: [{layer, name, footprint, z0, z1}], grips: [{layer, name, edge, index?, line,
  dir, offset, own}]}`, model coordinates; `LayerExtents.Edges`); the interface places them in the view: in a plan the edges
  that move sideways (a wall's ends, a floor's edges), at their middle; in a section those moving in its plane, where the cut
  crosses their line (a wall's base and top, a floor's edges), or, for an edge lying along the cut, where the cut runs
  through its layer (a wall's end, the section along the wall); in an elevation the nearest of the edges seen at one point.
  A developed section shows none. A grip is kept on its way (`constrain`), snaps as every grip does (the view's `aim`), takes a
  typed distance while dragged (the live input); its drop is one `architecture.setLayerExtent` (its cut left as it is), one
  undo step. The views lend a section's frame and kind to the grips (`GripView.frame`, `kind`, `developed`), and a module whose
  grips change without the model changing bumps them (`bumpGrips`, `useGripRev`). Through an inset view the grips are not
  mapped: the source's frame is not the host's (the inset's mapping is a plan's; left).
- **Curved walls**: start, end, bottom and top, as straight ones. Short of an end, along the arc (`PathCurve.Band` with the
  stations moved); past an end, on along the end's tangent, as the wall's own body is past its axis (`PathCurve.PointAt`), one
  rule for curves (`Chords` through `PathCurve.Stations`). `Walls.ExtentFrame` gives straight and curved walls one shape for the
  pieces and the grips (the axis as a `PathCurve`, where each band ends, the footprints, the roof).
- **Under a roof**: a layer going up to the roof (no top of its own under the wall's) takes its top extent by following the
  roof: its body built that much higher and cut along the roof's line moved by it (`Walls.RoofShift`, `HeightExtents`), so
  10 cm under the roof or 5 cm into it; a layer with its own top keeps its extent from it. A zoned core's gable goes up with it,
  and its strip past an end now includes the gable over the ring beam.
- **Roofs' layer sets**: roofs have none (their covering, deck and framing are parts of their own, `RoofCoverings`,
  `RoofParts`); the user decided (14.11.2026) that roofs stay as they are, with no layer set, so no roof extents; the guide says so.
- **Type defaults**: a wall type's or a floor type's own `layerExtents` (a floor type's all round only), set with the same
  command on the type. An element builds with `LayerExtents.Effective`: its type's, each one it sets at the same place replaced
  (an own 0 keeps the layer at that edge, stored only where the type has one), then its own; `inherit: true` gives the place
  back to the type. The holders of cutting extents include the elements of types that have them (`LayerExtentReads.Holders`
  notes those types and their typing relations), the `extents:<class>` key is touched by a type's change and stamped with the
  type class's stamp too. Properties → Layer extents shows on types, and an element's rows from its type marked *From the type*
  (↺ back to the type's). A Lapin IFC file carries the type's in its Lapin_Intent.
- **Cutting columns, beams and footings**: the platform's `ILayerExtentCuts`, provided by architecture, applied by structure's
  columns, beams, strip footings and pads after their cut priorities (`LayerExtentCuts.Apply`).
- **The cut order**: `cuts: "order"` (Properties: Overlaps / Cuts others / By cut order) cuts only the elements its element
  outranks by the cut order (`ICutters.PriorityOf`): a floor's finish cuts the wall, a wall's plaster going down leaves the
  floor whole.
- Saved projects open unchanged: nothing is stored differently (`cuts` may now also be `"order"`; types may hold the
  attribute); no upgrade. IFC import adds nothing.

## What is left

- Edit layers through an inset view (the source view's frame lent to the inset's grips) and in a developed section.
- The grips in 3D: a wall's and floor's grips are placed as in a plan there (at the storey's height); grips of its own in 3D
  (on the faces, the finish painter's way) would be better.
- Roofs' layer sets: not done, by the user's decision (14.11.2026: roofs stay as they are).
- Per-face extents of a wall's end (the imported `layerEnds` does it for free ends).
- Extents follow the layer's index: a type changed for one with other layers keeps the indices (those past the last layer are
  ignored).
- A cutting piece under a roof's line (a layer going into the roof) does not cut the roof: roofs are not cut by layers.

## Proposed: forum topic 460 (benlungu, 10.12.2026; decision 2588)

- **Wall height grip (built 10.12.2026, decision 2590).** In Edit layers, a section or elevation seeing the wall square on shows an orange triangle (`kind: 'height'`, `wallHeightGrip.ts`) on the middle of its top, kept vertical; its drop is `wallTopStep` (the height, or the offset from the storey), one undo step. Not offered for a wall with a top of its own (its profile grips) or in a developed view. The original proposal: A grip on a selected wall's top (and base) that drags the whole assembly's height, in sections and
  elevations, one `setAttribute` height step, with the live typed distance. Coloured differently from a layer's grip (a layer's
  edit keeps its colour), so the user sees whether a drag moves one layer or the whole element. Reuses `GripLayer` and
  `layerEdit`'s placement for bottom/top.
- **Membrane line justification.** A layer of category Membrane (or any layer) gets a line alignment (`left`, `centre`, `right`
  of its thickness) and a line weight in the view style, so a membrane drawn on an existing contour sits on the contour's side.
  The engine draws it (`VisibilityGraphics`, one resolver); the default stays the centre, with today's output. Part of the
  material graphics plan (`docs/material-graphics-plan.md`).
- **Question to the user who asked:** which line of the slab remains at a wall/slab junction (the layer and the view)? Not
  reproduced yet; may be a missing join rule or a bug.
- Edit layers is reachable only from Architecture → Edit layers: the reply points to it.


## A layer past a wall's faces (forum topic 508, Leo9idas, 14.12.2026; decision 3709; stage 1 built, decision PLACEHOLDER-LAYERPROJ)

**Stage 1, built (18.12.2026).** `edge: "exterior" | "interior"`, positive only, never cutting, on the type or the wall, the
outermost layer with a thickness on that side only; straight, plumb walls of one thickness (`WallFaceExtents.Unsupported`).
`Walls.AddFacePieces` builds the piece: the strip between the face and the face moved by the offset, cut at each end — free:
square where the layer ends; joined (L, node): on the line from the corner of the two faces to where the two outer lines meet,
each face moved by its own projection at that height (`WallFaceExtents.Of` of the neighbour), so two projections mitre and one
stops flush with a wall that does not project — and, for the walls meeting its run on that side (a T's stem; both at a crossing),
less the slab between their outer lines (the stem's projections included; at a crossing only the relating wall's is stopped by
the other's projections). Built in heights where a neighbour's projection starts or stops, in the layer's pieces in height, cut
by the roof, the bodies under it and the top planes widened past the faces, and by the openings' voids made through the widened
frame (`Openings.Cutter`); recesses leave it whole. The IFC void (`Openings.CutterIn`) reaches past the faces by
`WallFaceExtents.Reach`. Joined to its layer (`LayerExtents.AddJoined`), and in plan merged into the layer's cut outline when they
share the face edge (`WallFaceExtents.Merged`; a separate outline otherwise). The faces' readers keep the bands: rooms, hosted
elements, dimensions, snaps, finishes and sweeps do not see the projection, which is what a cap should do. Tests:
`LayerFaceExtentTests`. Left: negative offsets (a recessed finish), a layer outermost only by its height range (the design below),
curved and leaning walls, face grips in Edit layers, walls touching the projection without a join, and the decision on IFC parts
(`IfcBuildingElementPart`) if a receiving tool needs the projection apart.

### The design and the risks (16.12.2026, decision 3709)

The ask: a wall type whose layer projects past the wall's faces (a coping over a thinner wall, a plinth, projecting
cladding, a recessed finish), as AutoCAD Architecture's signed *edge offset* per component does, priority settling the
overlaps. Not built: what follows is the design and what stops it today.

**The design that fits.** It is a layer extent across the thickness, beside the four edges a wall's layer already has:
`edge: "exterior"` (the face of the first layer) and `"interior"` (the last layer's face), offset signed (positive past the
face, negative short of it, at most 1 m), on the type (every wall of it) or the wall (its own over its type's), as
`LayerExtents.Effective` merges them now. Only the outermost layer on that side (or a layer whose height range, From/To,
puts it outermost where it stands) can move past its face; a negative offset only short of the next layer's face. A cap is
then the top layer range (From 2.40 m, say) of the exterior and interior finishes with +30 mm on both faces; a plinth the
same at the bottom. An element without such an extent builds as now (nothing stored changes), so old projects open
unchanged.

**What it would build.** A piece of its own, as a piece past an end is (`Walls.ExtentPieces`): the layer's band widened by
the offset, over its height range, along the wall as the joins leave the layer, added after the cut priorities and joined in
one body with its layer (`LayerExtents.AddJoined`), so sections draw no seam and quantities count it in the layer's volume.

**What stops it now (the risks the admin named).**
- **Corners and T-junctions.** The joins (`WallJoins`, clean-room) mitre and butt bands that lie within the wall's thickness,
  from the usage. A piece past the face is outside every band: at an L corner the two walls' projecting pieces would leave a
  notch of offset × offset at the outer corner and overlap at the inner one; at a T the stem's projection would run into the
  through wall's face. Sound corners need the join solver to take each layer's own outer line (the face plus its extent) in
  its mitre and its priority, for the height range where the layer projects: a change to the join core, with its own tests
  ported first, not a piece added after it.
- **Openings.** A door or window's void is made as deep as the wall's layers; a plinth projecting past it would stay uncut
  across the doorway. The void (and reveals, sills, lintels) would have to reach the projected faces.
- **What reads the faces.** Rooms' boundaries, hosted elements and face snaps, temporary dimensions, finish zones and the wall
  sweeps' profiles all take the wall's faces from its bands' outer lines. A projecting layer must not move them (a cap does
  not shrink the room), so each would need to keep reading the core build-up: every reader has to be checked.
- **IFC.** `IfcMaterialLayerSetUsage` describes layers through a constant thickness; a layer wider than the wall is not
  expressible there. The export would write the body as built and the extent in `Lapin_Intent` (as the end extents are), or
  the projecting part as an `IfcBuildingElementPart` of the wall: to be decided with the user.
- **Plans.** A wall's cut in plan is drawn band by band from its footprint; the projected band (only within its height
  range, so only when the cut plane falls in it) is one more case of `Walls.Geometry`'s plan items.

**Until then.** A coping or a plinth is a wall sweep (Architecture → Wall types → Sweeps and reveals): measured and
scheduled, outside the layers' priorities and joins. The longer-term ideas in the topic (Archicad-like complex profiles; two
wall types in one wall; a kitchen run divided by a grid like a curtain wall's) are not planned.
