# Wall editing: corner grips, join capture, join groups, grips, reverse direction, door sides (forum topic 366)

Decision 1074 (04.12.2026). Forum topic 366 (Leo9idas) makes six suggestions about walls drawn with a remembered reference line on
their exterior face, at L corners and T junctions. This plan says what exists for each, what Lapin does, in which stage, and what is
left for the user to decide. Stages R1 (point 5), C1 (point 2) and G1 (point 1) are built with it; report #210 (decision 1078) came in
the same series.

## 1. One grip at the wall corner (decision 1077)

**What exists.** A wall's end grips sit on its reference line (decision 685) or its axis. At an L corner of walls that keep their
exterior face, the two end grips sit on two different lines, short of the outer corner; at a T, the ending wall's grip lies inside the
through wall, on its axis. Dragging either moves the joined corner (the engine's `Joins.MoveEnds` brings the other wall's joined end
to the crossing of the axes), so the corner lands where the axes meet, not under the grip. The Wall axis snap offers the projected ends
and the line, not the meeting of the reference lines.

**What Lapin does.**
- G1 (built): at an L corner of two straight walls joined end to end, one more grip, **Corner**, at the crossing of the two walls'
  reference lines (their axes when they keep none). Dragging it moves the corner so that the reference lines meet where the grip is
  dropped; both walls turn about their far ends (`architecture.updateWall` with the joined end carried, one undo step). The axis
  corner is found from the reference-line point by a few fixed-point steps (the lines are offsets of the axes). The per-wall end grips
  stay, to stretch one wall along its own line. The corner is also a snap point (**Wall corner**), so a dimension, Move or the next
  wall can pick it up.
- G2: at a T, a grip where the ending wall's reference line meets the through wall's face it stops on; dragging it slides the ending
  wall's end along that face (its direction kept), the through wall untouched. The same point as a snap.
- G3: a corner of three walls or more (a node) gets one grip too, moving every end there.

## 2. Join capture without a hidden radius (decision 1076)

**What exists.** `WallJoins.Compute` takes an end into a join when it is within a tolerance of where the two axes cross; the tolerance
was never shown and defaulted to twice the thicker wall's thickness (0.50 m for a 25 cm wall, 0.70 m for 35 cm: the 0.50–0.70 the
user measured). Every automatic join (drawing, dragging an end, moving a wall) and every join worked out again used it. **Don't join at
this end** (decision 546) switches an end off for good, beforehand.

**What Lapin does (C1, built).**
- A **capture distance** on the project (`joinCapture`, metres): an end is taken by a join only where its axis tip touches the other
  wall's body, or comes within that distance of it, measured along its own axis (Archicad's rule: walls join where they meet). A wall
  run 10 cm past another's outer face stays there: the other wall stops on it as a T instead of the corner being pulled back. In line,
  the two tips within the distance of each other.
- **New projects get 20 mm.** Projects made before have no distance and keep the old rule (twice the thicker's thickness), so nothing
  an older project drew changes; **Architecture → Joins → Join capture distance…** sets it on any project. Written on the project at
  its creation (`INewProject`), so a later default never changes it.
- **Each end may have its own** (`joinCapture: {start, end}` on the wall, beams and strip footings too: `element.setJoinCapture`),
  as AutoCAD Architecture's start and end cleanup radius overrides. Command and engine are done; the properties panel's fields are C2.
- **The join target while dragging.** A wall's end grip shows, while dragged, what the end would join dropped there: a guide line to
  the joint and the kind of join (corner, T, in line, crossing), from the engine (`architecture.joinTarget`, one question at a time).
- **Alt for one drag.** Alt held at the drop: the end goes where it is dropped, nothing new is joined, and a join at that end that
  would take it elsewhere goes (`autoJoin: false` on `architecture.updateWall`). Alt still moves one wall of a shared grip, as before.
- C2: the per-end distances in the wall's properties (beside **Join automatically at start/end**), and the project's value in
  Manage's project settings once there is such a page.

## 3. Join groups (cleanup groups) and per-wall priority overrides

**What exists.** Layers meet by their priority (report #81, layer or material, the cut order); each end joins automatically or not
(decision 546); a material can stay out of joins altogether (forum topic 59, `Materials.Joins`). No grouping of walls.

**What Lapin does (planned, J1–J2).**
- J1: a **join group** on a wall (a name; empty: the default group). Walls of different groups do not join automatically and their
  layers do not run into each other where they touch: a cladding wall, a finish wall or a temporary partition stands against a
  structural wall untouched. The join tools still join two walls of different groups when asked (as Join walls does an end turned
  off). Stored as a wall attribute and its type's default; written in `Lapin_Intent`.
- J2: a **priority override** per wall and layer (AutoCAD Architecture's priority overrides): the wall's own priority for one of its
  type's layers, over the type's, for a one-off exception without a new type.

## 4. Grips and the wall's direction

**What exists.** Every grip of a selected wall looks alike (the ends, the arc's middle, the hatch origin's diamond); grips of several
walls overlap at a junction; the direction arrow and R/L show only on selected walls.

**What Lapin does (planned, V1).**
- End grips square, the arc (bend) grip round and smaller and offset a little off the axis so it is not taken at a junction, the hatch
  origin a diamond (already), the corner grip of G1 a larger square.
- Over a grip, the wall it moves is lit (its outline in the accent colour) and named in the hint, as a shared grip's owner already is.
- Several walls selected: each wall's grips tinted by the wall when they would overlap, the hovered wall's drawn on top.
- A view setting **Show wall direction** (off by default) draws the arrow and R/L on every wall in the plan, not only the selected ones.

## 5. Reverse direction (decision 1075)

**What exists.** **Flip** mirrors the wall across its axis: its ends stay, its layers change faces, and the body moves when the core is
off the middle of the wall (or, keeping a reference line, it turns round that line). **Reverse layers** in Wall types turns the type,
every wall of it.

**What Lapin does (R1, built).** **Reverse direction**, beside Flip in the wall's properties and in the right-click menu of selected
walls (`architecture.reverseWall`, one undo step for all of them): AutoCAD Architecture's Wall Reverse. The wall is drawn the other
way with its outline kept: its start and end change places, its layers come out mirrored across its body (the exterior layer on the
face that was the interior), and its axis, which stays on its core, is set across to where the core now is. Its joins stay (the
neighbours' ends slide along their own lines), its doors and windows stay where they are (turned end for end and side for side), its
own sweeps stay on their faces, and what it keeps by end or side is carried (automatic joining, capture distances, own cut angles,
layer extents, lean, the taper's plumb face, a top profile, the hatch origin). A kept reference line stays on its side: the exterior
face becomes the interior face, the same line.

## 6. Doors and windows on the wall's exterior side

**What exists.** A door or window opens to the side of the wall the cursor is on; its frame, finish and sill follow the opening side
(flipSide), the exterior face being the wall's right unless flipped. Walls are not marked external or internal beyond `IsExternal` in
`Pset_WallCommon`.

**What Lapin does (planned, D1).**
- D1: a tool option **Frame on the wall's exterior** (on by default for walls whose `IsExternal` is true, off for the others): the
  door's or window's exterior goes to the wall's exterior face (its first layer's), the cursor side choosing only the swing (in or
  out), as Revit does with the host's exterior. On internal walls nothing changes. Schedules and IFC then say the same side for every
  door of a facade.
- D2: after **Reverse direction** or **Flip** on an external wall, its doors and windows offered the same (a note, not an automatic
  change: they stay where they are, as point 5 asks).

## Report #210: reference line on the core's faces (decision 1078)

**What exists.** The core's exterior and interior faces were already reference lines: in the Wall tool's list (**Core, exterior
face**, **Core, interior face**) and in a wall's **Reference line** in Properties, which also offers the faces between layers. The
Wall tool now offers the faces between the current type's layers too (**Layer face: Insulation | Brick**), Space taking the face as
far from the interior. A wall type has no reference line of its own: the line is the wall's (as in Revit and Archicad).

## Stages

| Stage | What | State |
|---|---|---|
| R1 | Reverse direction | built (decision 1075) |
| C1 | Capture distance: project, per end (command), join target while dragging, Alt | built (decision 1076) |
| G1 | Corner grip and snap at an L corner | built (decision 1077) |
| #210 | Layer faces in the Wall tool | built (decision 1078) |
| C2 | Per-end capture distances in Properties | planned |
| G2, G3 | T grip on the face; node grip | planned |
| J1, J2 | Join groups; per-wall layer priority overrides | planned |
| V1 | Grip shapes, hovered wall lit, direction on every wall | planned |
| D1, D2 | Doors and windows on the wall's exterior | planned |

## Open questions, with recommended answers

1. **New projects' capture distance: 20 mm, or contact only (0)?** Recommended: 20 mm. A click a little short of a face (no snap)
   still joins, and 20 mm is far under any real wall's projection past a face; 0 would make every end drawn without a snap free.
2. **Should older projects switch to the new rule?** Recommended: no; they keep twice the thickness until the user sets a distance
   (Join capture distance…). Switching changes no existing join (their ends sit on the joint), only what the next drag or move joins.
3. **Reverse direction and a kept reference line: same line, or same name?** Built: the same line (the exterior face becomes the
   interior face). The alternative keeps the name and jumps the line to the other face. Recommended as built: nothing moves.
4. **Reverse direction and a type's sweeps: stay on their face, or follow the type?** Built: the wall's own sweeps stay on their face;
   a type's sweeps follow the type's faces (a cornice on the exterior goes with the exterior), as on a flipped wall. Recommended as built.
5. **Alt: also drop an existing join at the end?** Built: yes when the join would move the dropped end; a T where the end goes through
   stays. Recommended as built.
6. **Join groups (J1): by name or by a short list (structure, cladding, finish, temporary)?** Recommended: a free name with those four
   offered, the default empty.
7. **Doors on the exterior (D1): default from `IsExternal`, or from the wall's type?** Recommended: `IsExternal` of the wall (else its
   type's), as Revit's Function: Exterior.
8. **Corner grip at a T (G2): slide along the face only, or also leave the face?** Recommended: along the face only; leaving it is the
   end grip's job.
