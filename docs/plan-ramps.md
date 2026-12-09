# Ramps: curved and free-form, slope and width that vary along the run, garage ramps: plan

Asked in the in-app report #260 (a user on 0.1.2686, 08.12.2026): "It is not possible to create a garage ramp with varying slopes and widths without modeling them. It would be great to have an option for garage ramps." The screenshot is a basement plan: a ramp that turns through a quarter circle between two curved walls, a slope tag "PENDIENTE 12%", spot levels +0.20 at the top and -1.05 at the foot, and drains across the ramp (a channel, a grating). Decisions 2210 (this plan). This is a plan; nothing in `engine/` or `ui/` was changed for it. Dates and sizes are not promised.

## What the user needs

- A ramp that is **not straight**: an arc (the picture), an S, a helix between storeys, a straight run that turns.
- A **slope** that is not one number: steeper in the middle, easing out at the top and the foot (a transition so a car's underside does not scrape), a flat landing where the ramp turns or meets a gate.
- A **width** that varies: wider on a bend (a car's tracks sweep wider), narrower at a gate, a lane plus a kerb or a pedestrian strip on one side.
- Checks that say what a garage ramp needs: the driving lane width, the inner radius, the slope and its transitions, the headroom underneath the slab above.
- Not to model it by hand with slabs and Studio solids.

## 1. What exists today (verified on main at 24d583cbd)

- **Ramps from the stair configurator** (decision 252, `engine/src/Modules/Architecture/Lapin.Architecture/Stairs/Ramps.cs`, `docs/spec-stairs.md`): a type of kind ramp (`IfcRampType`), placed as `IfcRamp`. The solver (`RampSolver.Resolve`) takes a height, **one slope** and **one width** (from the type, or fixed on the instance), works out the run (height over slope), splits it into flights no longer than the type's longest run and joins them by landings. Shapes: **straight**, **L** (a square corner landing) and **U** or switchback (lanes side by side). Each flight is a sloping slab (or a solid down to the ramp's base), with a finish on top and handrails along both edges. Checks: slope against `rules.MaxSlope` (8 % by default, accessible), width against the minimum, flight length, landing length. Quantities: `Qto_RampFlightBaseQuantities`.
- **Not in it:** an arc, a clothoid or a helix; a slope or a width that changes along a flight; a transition at the foot or the top; a lane and kerb vocabulary; a headroom check; a ramp that follows a drawn path. Walls, a curved slab edge or a sketch can follow a curve, but the ramp's solver only knows straight flights.
- **Floor slopes** (`docs/plan-floor-slopes.md`, decision 805): a slab bent on its core plane, a per-edge slope, a falls-to-drain layer. It makes one plane (or a few), meant for falls; the plan itself says "a ramp stays an IfcRamp; a floor's slope is for falls, not for circulation". A curved ramp cannot be made of planes.
- **Terrain and corridors** (`engine/src/Modules/Civil`, `docs/spec-terrain.md`, `docs/plan-urban.md`): `Corridors`, `CorridorKinds`, `CorridorPieces` sweep a cross-section of lanes, courses and slopes along an alignment; `engine/src/Geometry/Lapin.Alignments` holds the horizontal geometry (lines, arcs, clothoids: `Horizontal.cs`, `Transitions.cs`) and the **vertical profile** with grades and vertical curves (`Vertical.cs`, `VerticalProfile.cs`), stationing, and the chords rule. This is the machinery a free ramp needs, built for roads and rail on terrain, not for a ramp inside a building or between two storeys.
- **Drafting:** slope tags and spot levels (`Standards.FormatLevel`), a slope dimension is planned (`docs/plan-direct-editing.md` E7). The ramp's plan draws its flights and a slope arrow.

So the user is right: today a garage ramp that is curved or eases in and out has to be modelled by hand.

## 2. The gap, in the user's terms

| Need | Today |
|---|---|
| Straight ramp, one slope, with landings | yes (straight, L, U) |
| Curved ramp (arc), helical ramp | no |
| Follows a drawn path (line, arc, clothoid, spline of those) | no |
| Slope changes along the run (a transition at the foot and the top, a steeper middle) | no |
| Width changes along the run (wider on the bend, narrower at the gate) | no |
| A lane, a kerb, a pedestrian strip, a guard wall, as named parts | handrails only |
| Max slope and transition checks with the limit shown | slope and width only |
| Headroom under the slab above | no |
| Drains, a channel across the foot (the picture) | no (a separate element) |
| Quantities, schedule, IFC, plan and section drawings | yes for straight ramps |

## 3. Proposed design

One idea: **a ramp is a path, a profile and a width, swept**, using the engine's alignment code, with the ramp configurator's types, checks and parts around it. The straight, L and U ramps stay as they are, the built-in default with the same output (extend, never break); they become presets of the same path.

### 3.1 The path (plan)

- A **ramp path** is a chain of line and arc segments (and clothoids as an option), the centre line of the ramp, drawn in plan with the Ramp tool in a new mode **Path** (the same gesture as drawing a wall: points, an arc by a third point, live length, angle and radius; the live input of `docs/plan-direct-editing.md` E5). It can be **picked from an existing line**: a drafted polyline, a wall's axis, a road's alignment. A path is kept as `IfcPolyline` / `IfcIndexedPolyCurve` with arcs in the ramp's representation (`Axis` rep, like a wall).
- Preset shapes are paths: straight, L, U, and new ones: **quarter arc**, **half turn**, **helix** (a radius, a turn angle, a direction, a rise per turn).
- Grips: the path's vertices and arc midpoints in plan (E1, E3 of the direct editing plan), the foot and the top (their levels typed or taken from the storeys).

### 3.2 The profile (slope along the run)

- The ramp has a **foot level** and a **top level** (storeys, spot levels, or typed offsets from the storey, as for stairs: `baseOffset`, `topOffset`, `topStorey`).
- The **profile** is a table of grade segments along the path, in stations: `[station, slope]` pairs with a constant-slope default (the rise divided by the length when the user has fixed nothing else, as today). Between segments a **vertical curve** is inserted, from the code of `Lapin.Alignments.Vertical`, or a **transition** of a given length and slope (the usual garage rule: an easing slope over a few metres at the foot and the top). A flat **landing** is a segment with slope 0 and a length.
- Two ways to say it, as in the stair configurator: give the **slope** and let the length follow, or give the **length** (the plan's path) and let the slope follow. When the levels, the path and a profile table disagree, the one the user typed last wins and the others turn to computed values (shown, not stored: derived on every ask).
- The slope can be shown as %, ° or 1:n (decision for E7, Q8 of the direct editing plan): ramps default to %.

### 3.3 The width

- A **width table** along the path: `[station, width]`, linear between stations by default, with a smooth option. A constant width is one number as today.
- **Lanes and edges** (the garage vocabulary): the cross-section is a list of strips left to right: a **driving lane** (its minimum width is the check), a **kerb** or **upstand** (height, width), a **pedestrian strip**, a **guard wall or rail**, a **drainage channel**. Each strip takes a material and goes out as its own part (`IfcRampFlight` for the slab, `IfcCovering` for the finish, `IfcRailing` for the rail, `IfcKerb` is not in the schema: a kerb is an `IfcBuildingElementProxy` with a Lapin class or an `IfcSlab` upstand, to be settled).
- A **bend widening** option: the lane's width grows on the inside of an arc below a given radius by a formula in the type, one the user can edit (a formula, live text: the standing rule of user-configurable values), with no norm hard-coded.

### 3.4 Geometry and parts

- The body is a sweep of the cross-section along the path with the profile's heights: a loft of sections at the chords' positions (`Lapin.Geometry/Chords`, one rule for every curve), a solid slab of the type's thickness, or a solid down to the ramp's base. The same code builds the preview in the configurator and the element (a configurator's preview is the engine's).
- Pieces: the slab or solid, the finish, the kerbs, the rails, the landings as flat segments, so the existing parts and `Qto_RampFlightBaseQuantities` apply. Quantities are exact from the parts, not from the path.
- Drawings: the plan draws the outline, the centre line, the slope arrow with the slope tag, a hatch for the strips; sections and elevations come from the solid; the slope tags along the run give each segment's slope (`PENDIENTE 12%` in the report's picture is a slope tag on a curved run).
- GlobalIds stay stable on a rebuild; IFC export is `IfcRamp` with `IfcRampFlight` parts, with the path as an `Axis` and the profile and widths in a `Lapin_Intent` property set so a round trip keeps the design.

### 3.5 Checks

Each value with a limit is shown with its limit and coloured when it passes it; nothing is refused (the rule of the stair configurator):

- maximum slope and maximum slope with the transitions; the transition length;
- the driving lane's minimum width, and on a bend the widening;
- the inner radius at the lane's inner edge;
- the flat length at a landing or a gate;
- the **headroom**: the clear height along the path against the slab, beams and ducts above (the stair configurator's headroom check, `docs/spec-stairs.md`, extended along a path).

The limits are the user's own profile values, a garage preset ships **marked indicative** (norms and prices are the user's own); no code text is copied.

### 3.6 Neighbours

- A ramp in a **site**: the same ramp, its top and foot levels on terrain; a **platform** (`civil`) and a cut under the ramp from the terrain's cut/fill; the corridors of `Lapin.Civil` stay for roads. A later stage may let a corridor's lane become a ramp (and the reverse), through one alignment.
- A ramp between two **storeys**: the slab above gets its opening from the ramp, as stairs do (`docs/spec-stairs.md`, the opening above).

## 4. Stages

| Stage | What | Size |
|---|---|---|
| R1 | Path ramps with a constant slope and width: arc, S and helix from the Ramp tool, the preview in the configurator, the quarter and half turn as presets; the quantities, the plan, IFC; tests ported from the straight ramp's cases with the same numbers | medium (engine, geometry) |
| R2 | The profile: foot and top transitions, grade segments, landings; the slope tags along the run; the checks for slope and transition | medium |
| R3 | The width table and the lanes: driving lane, kerb, pedestrian strip, guard; bend widening as a formula | medium |
| R4 | Headroom and the opening above; a ramp between two storeys cuts its slab | small to medium |
| R5 | Picking a path from drafted lines, walls and alignments; a garage ramp preset (a type with strips and indicative limits); drains as a strip kind | small |
| R6 | Grips in plan and in section (the profile's points dragged), the user guide, a scene, a video | small |

R1 and R2 answer the report; R3 the widths. Nothing in the order depends on a premium module; the code is open and in `architecture`, using the open `Lapin.Alignments` (the geometry kernel is already in the repo).

## 5. Questions for the user, with the recommended answer

1. **Is a ramp a path with a profile, with the straight, L and U presets kept as they are?** Recommended: yes; a project with a straight ramp opens and draws the same.
2. **Where does it live: the Ramp tool of `architecture` (an `IfcRamp`), or a Civil corridor lane?** Recommended: `architecture`, an `IfcRamp` over `Lapin.Alignments`, so a ramp is a building element with the stairs' checks, schedule and IFC; corridors stay for roads on terrain.
3. **Clothoids (easing curves) on the plan path, or only lines and arcs at first?** Recommended: lines and arcs in R1, clothoids with the road code later.
4. **The garage preset: which limits ship?** Recommended: a slope limit, a transition length, a minimum lane width and an inner radius as **indicative defaults you can change** in the type, each named as indicative; no norm text. Which values do you want as defaults (your own office's)?
5. **Width on a bend: a formula in the type (the user's own), or a fixed table?** Recommended: both: the table is the truth, the formula fills it.
6. **A kerb and a guard wall: parts of the ramp (one object), or separate elements the ramp makes and keeps in step?** Recommended: parts of the ramp, like handrails of a stair.
7. **Drains and channels across the ramp (the picture): a strip of the cross-section, or the separate drainage element?** Recommended: the separate element, with a snap on the ramp's surface; a strip kind later.
8. **A ramp between a basement and the street, at the site's boundary: should it cut the terrain by itself?** Recommended: not in R1; the terrain's platform tool stays the way; a later stage offers "Cut the terrain under this ramp".
9. **A helix between storeys: in R1 or later?** Recommended: R1 only if the arc's code gives it for free (a path with a constant radius and a rising profile); otherwise R3.
