# Walls meeting near a corner, and walls of different thickness in line (forum topic 473)

Forum topic 473 (mxw, with Leo9idas): "walls fail to merge at junctions" and "finish layers are missing at openings", with a
sample project (`bug wall.lapin`). Decision 2724 fixed the join defects found in it; this note records what the sample showed,
with its numbers, what was fixed, and what a proper rule would be for what Lapin still cannot express.

## 1. The sample, measured in the engine

Walls (all with plaster 15 mm on both faces): WALL100, brick 100 (130 mm in all); WALL200, brick 200 (230 mm). The axis of a
Lapin wall is always the middle of its core, whatever its reference line (`WallReference`): joins are worked out on the axes,
so the reference line the walls were drawn with does not change how they join.

**Case 1 (Leo's numbering), the partition at x = 6.7021.** The top wall is two WALL100 walls nearly in line, `1lYR`
(4.9521, 9.4371)–(6.6186, 9.4503) and `2nDb` (6.6186, 9.4503)–(7.6624, 9.4818), mitred at 6.6186 (they differ by 1.3°). The
partition `3rAS` (WALL100) starts at (6.7021, 9.4536), on `2nDb`'s run 8.35 cm from that corner; its west face (6.6371) is
1.85 cm from the corner's tip, inside the project's capture distance (2 cm, decision 1076). The join worked out between them was
therefore a corner (L) at `2nDb`'s start, and that end was already joined to `1lYR`:

- drawn (`Joins.Auto`), the candidate was skipped (an end already joined is left alone), and so was `1lYR` (its end likewise),
  so `3rAS` stayed free: its finishes ran into `2nDb`'s, the lines the tester saw;
- with Join walls, the corner was made: `2nDb`'s start was moved 8.35 cm to (6.7021, 9.4528) while it stayed joined to `1lYR`,
  whose end did not move: one end joined at two points, the "join works partly and messes things up".

**Case 2, the three-way junction at x = 7.70.** `2FND` (WALL200, (7.7021, 9.4332) down to y = 7.3875) and `3N4V` (WALL200,
on to the right) make a mitred corner at (7.7021, 9.4332). `2nDb` (WALL100) arrives from the left with its exterior face flush
with `3N4V`'s (9.5480 against 9.5482), so its axis is 4.98 cm higher (9.4830 against 9.4332): the walls are parallel to
1.6·10⁻⁵ but not in line. Its end stops at x = 7.6624, 3.97 cm short of `2FND`'s axis and 7.5 cm inside `2FND`'s body (west face
7.5871). Its axis meets `2FND`'s at y = 9.4829, 4.97 cm past `2FND`'s axis start, where `2FND`'s body still is (its corner takes
its west face 11.16 cm past the axis end).

- `2nDb` with `3N4V`: no join can be made: parallel axes that are not in line are refused ("parallel but not in line"); at
  1.6·10⁻⁵ they count as not parallel, so the axes "cross" kilometres away and the refusal says the wall is too short.
- `2nDb` with `2FND`: a corner at `2FND`'s start, already joined to `3N4V`; drawn, left free; with Join walls, `2FND`'s start
  was moved 4.97 cm up, away from `3N4V`'s, and its end was cut as a node of three whose ends are not at one point.
- A T, `2nDb` stopping in `2FND`, was refused: a T needs the crossing on the run between the axis ends.

**Case 3, the opening.** The opening at the tester's mark 2 is a bare wall opening (`IfcOpeningElement` 0.70 × 2.10 m in
`0$7i`, WALL100), not a door. WALL100's type has Openings' closure *Fair-faced outside, plaster inside* (`lapin:fair-faced`: no
rule outside, the plaster returned inside) and Free ends *Wrapped*. Neither reaches a bare opening: closures are worked out for
doors and windows (`Openings.Dressing`; `docs/plan-opening-wraps.md`: bare openings not yet), and the free-end wrap is for a
wall's free ends. A bare opening's jambs are finished by its own **Reveal finish** (none by default; plaster or a lining),
which is what Leo set. On a door in that wall, *Fair-faced outside* leaves the outside half of the jambs as cut, by design; for
a partition plastered both sides the built-in *Wall finish (Lapin)* returns both plasters.

In Door and window styles, *Opening* is a family (D-60 under doors, W-80 under windows; the taxonomy of decision 943), a door
or window type with no leaf, not a category of its own. It is not the bare wall opening of the Opening tool.

## 2. Fixed (decision 2724)

The rule: a new corner or in-line join that would take an element's end already joined to a third element elsewhere (farther
than 1 cm, so not a node of three at one point) is made as a T instead: the other element stops in that one (`stopsOn`), which
keeps its corner. The T is taken where the crossing lies on the run, or past an axis end within the body that end's own joins
leave (`Joins.BodyPast`: the largest reach of its cut faces past the axis tip). Applied by Join walls (`Joins.Join`, only for a
pair not joined before), by drawing and editing (`Joins.Auto`, both orders: the new end on the run, or the run drawn past a free
end) and by `Joins.Stop`; the geometry of a stopping join reads the same reach (`Joins.Compute`). Where no such T exists, as before.

On the sample: Join walls on `2nDb` and `3rAS` gives a T, `2nDb` untouched; on `2nDb` and `2FND`, a T, `2nDb`'s body ending on
`2FND`'s west face (7.5871), its core on to `2FND`'s core (7.6021), `2FND`'s plaster interrupted there, the corner with `3N4V`
kept. Dragging `2nDb`'s end makes both Ts by itself. Walls already saved free stay free until edited or joined.

## 3. Proposed, not built

1. **Walls of different thickness end to end (a step in a façade).** Two parallel walls whose axes are set off by no more than
   half the difference of their thicknesses plus a tolerance, their facing tips within the capture distance: an in-line join
   (Butt) with a step. Each is cut square at the joint (the middle of the tips, measured along the axes); the thinner one's
   layers stop on the thicker one's end face, except the layers on the side where the faces are flush (within 1 mm), which run
   on as one face and meet their like on a straight line, as at an in-line join today. Stored as today
   (`IfcRelConnectsPathElements`, ATSTART/ATEND, kind `Butt`), with the offset not stored but derived. Nearly parallel axes
   (an angle under about 0.05°) are treated as parallel for this, so the axes do not "cross" kilometres away.
2. **A node of three whose ends are not at one point.** Today a node is three ends within 1 cm. With the T of §2 most of these
   are a corner plus a T; a true node of three ends a few centimetres apart (all three ends free) would take the point where
   the two thicker ones' axes cross as the node and cut the third as a fan to it, without moving its axis.
3. **Bare openings and the wall type's closure.** A bare opening with no reveal of its own in a wall whose type has a closure:
   its jambs and head finished by that closure's rules with the frame taken as nothing (each side's returns from the wall's face
   to the middle of the core, or to where the other side's return stops). Until then, the wall type's dialog should say the
   closure is for doors and windows, and the opening's properties that its Reveal finish is its own.
4. **Join walls on almost parallel walls** should say they are parallel and not in line, not that a wall is too short.
