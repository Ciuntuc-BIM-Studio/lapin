# The shell's knife engine: references, dimensions, constraints, oblique and polyline knives (proposed)

Asked by the user on 17.12.2026 (in Romanian), after the shell's stages 1–7 and their gaps (`docs/plan-shell-volume.md`): *"We need a method of fine control of the shell and of the cut lines (knives) that are not on axes. In effect we are building an engine dedicated to this workflow in shell mode."* Of the four ways offered, the user chose **all four**:

1. **Editable dimensions**: on any knife or body face, temporary dimensions to the nearest references (an axis, another knife, a body face); type a value and it moves (Revit's temporary dimensions); *make permanent* turns one into a constraint.
2. **References between knives**: a knife may be referenced to another knife or to a body face, not only to an axis ("1.50 from the hall's knife", "0.90 from the north face"); moving the reference moves it. A dependency graph; cycles refused.
3. **Constraints with a solver**: parallel, perpendicular, distance, equal (two rooms equally wide), angle, an end on an end or on a line; a 2D solve per storey, with **the Studio sketch solver reused**, not a second one.
4. **Oblique and polyline knives**: knives at any angle, polylines, ends stopping on another knife or on the body (T, L), each end and angle with its own reference.

This note proposes decisions **3825–3837** (`docs/decisions-pending.md`) and stages S1–S7. It is grounded in what is built on main (1882ae4b9b): the shell's knives (decision 3743), cut cells and diagonal knives (3746), the cut storeys' parity (3754), the hand edits that go back (3756, 3770), the sketch solver (decision 517, C0–C3) and the temporary dimensions (693, 733, 738).

## 0. In short

- **The knife becomes a small parametric sketch, one per storey.** Its geometry is a polyline (one segment for today's knives). Each knife, each vertex and each segment's angle can have a **reference**, which is a directed parent: an axis, another knife, a body side, the origin or a notebook value, with an offset or an angle. **Constraints** are kept on the shell. They are the undirected relations: parallel, perpendicular, equal widths, angle, an end on a line.
- **One solver.** `Lapin.Geometry/Constraints` (`SketchSolver`, Levenberg–Marquardt, rank, DOF, conflicts, clusters, drag goals) already exists, and it is in `Lapin.Geometry`, which Architecture uses without Studio. The shell gets its own small adapter (`ShellSketch`), the same way Studio has `SketchConstraints.Solve.cs`. The solver needs **one new kind**, `equalDistance` (two rooms equally wide). Nothing else in it changes.
- **References are evaluated in closed form, the solver only where constraints are.** A shell with references and no constraints (every shell today) never enters the solver, so its output is today's to the millimetre.
- **Cells:** grid storeys stay as they are, cut tree and all. A knife with oblique segments makes its storey a **cut storey**, as a diagonal knife does today. A cut storey's cells come from a **planar arrangement** of the footprint and the knives' segments, which replaces today's knife-by-knife half-plane split and handles polylines, T and L ends. They are built through the path the cut storeys already use (`rules.raw`, `LayoutBuild.Raw.cs`). **The layout's text needs no new syntax.**
- **The interface reuses what exists.** Temporary dimensions come from `viewport/lineDims.ts` and `angleDims.ts`. Constraint glyphs, DOF colouring and dimension text come from `viewport/cad/constraints.ts`. Live dragging uses the solver's drag goals, as `studio.dragPreview` does.
- **Extend, never break.** Today's knives are read as they are. An `IProjectUpgrade` writes them in the new form, with an identical read, the same cells and ids, the same layout text and the same build hash, so nothing is rebuilt and every GlobalId stays.

## 1. What exists (read in the code on 17.12.2026)

| Piece | Where | What it does today | What it lacks for this request |
|---|---|---|---|
| Knife in the spec | `Shell/ShellKnives.cs` (`On`, `Check`, `Snap`) | `{id, dir: x\|y\|d, axis?, offset?, value?, at?, a?, b?, storeys, from?, to?, exact?}`. Kinds: `axis`, `offset`, `value`, `free`. `from`/`to` name the knives it stops at (a T). | A reference to another knife or to a body side. An oblique knife with references (a `d` knife is two free points). Polylines. An end on a body side (an L). |
| Grid cells | `ShellKnives.Cells` | The footprint on the grid of corners and knife lines (with extents). The id comes from what bounds the south-west square (`B.1`, `k1.k2`). | — (kept). |
| Cut cells | `Shell/ShellPolygons.cs` | The footprint split knife by knife by half-planes (`RegionBooleans`), Ts after full knives. The id comes from the lowest corner's two neighbours. | A bend in a knife: a half-plane split needs a straight line through the cell. |
| Layout text | `Shell/ShellLayout.cs` | Grid storeys become a guillotine cut tree on the references (`x@B,B+1.2`), or blocks. Cut storeys become `rules.raw` (`Shell/ShellRaw.cs`), built by `LayoutBuild.Raw.cs` (walls at any angle, `RawSides`, the stair by `FitIn` in any cell shape). | — (oblique and polyline cells already have their build path). |
| Adjust | `Shell/ShellAdjust.cs`, `SpaceLayout/LayoutAdjust.cs` | Moves free knives on the module and offset knives by their offset. Axes, value knives and the footprint are `FixedLines`. `Cut` adjusts cut storeys. | Knowing about constraints (moving only free DOFs). |
| Hand edits back | `Shell/ShellFollow.cs` | A wall moved by hand moves its free or offset knife, both points of a diagonal, or pushes a side. On an axis it asks. `exact` knives. | A knife referenced to a knife or side, a polyline segment, a constrained knife. |
| Solver | `Lapin.Geometry/Constraints` (`SketchModel.cs`, `SketchSystem.cs`, `SketchSolver.cs`) | Points, lines, circles, arcs. Kinds: coincident, pointOn, horizontal, vertical, parallel, perpendicular, tangent, equal (lengths, radii), symmetric, midpoint, fix, distance (P–P, P–L sided, length), distanceX/Y (signed), radius, diameter, angle. Driving or driven. LM least-movement from the current geometry, drag goals (weight 1000), clusters, rank by Cholesky on the rows, DOF, free unknowns per point, redundant, conflicting, measured values. Deterministic, no threads. | An equal-distance kind (two pairs of parallel lines equally far apart). |
| Studio's adapter | `Lapin.Studio/SketchConstraints*.cs` | Stores constraints as `{id, kind, refs: [{shape, part}], value?, formula?, driving, place?}`, solves inside the command, writes moved shapes back in the same undo step, refuses conflicts, `studio.dragPreview`. | It is Studio's (Architecture does not require Studio). The shell copies its **form**, not its code. |
| Temporary dimensions | `ui/src/viewport/lineDims.ts`, `LineTempDims.tsx` (`TempDimSet`), `TempDimMarks.tsx`, `angleDims.ts`, `AngleTempDims.tsx` | Pure. From a host line, across to the nearest parallel line on each side and along to what its ends run into. A typed value moves the host. Angles at an element's ends. | Hosts and lines from the shell (knife segments, body sides, axes) instead of `view.dimLines`. A lock. |
| Constraint UI | `ui/src/viewport/cad/constraints.ts` | Pure. Pick patterns, `measure`, `glyphAnchor`/`GLYPHS`/`spreadGlyphs`, `dimensionDraw`, `autoPlace`, `shapeStates` (DOF colouring), `chipOf` (the sketch's status chip), `parseDimensionInput` (value or formula). | Fed with the shell's constraints as `ConstraintDto`s. |

## 2. Decisions proposed

### 2.1 One engine for the shell's knives (3825)

The knives of a shell become **parametric geometry with references and constraints, solved per storey in the engine**. Every edit is a pure function of the shell's spec (`architecture.shellOp`, a query on a draft, as today), and edits outside edit mode are one undo step each (`editShell`). In edit mode, each gesture is one step of the **draft's own history**: Ctrl+Z inside edit mode steps back through the draft, as the `[layout]` cell's Undo does. Apply is one project undo step. The build is unchanged: the same layout build, the same GlobalIds by key, the same group (3811). The shell stays in the project only (3668).

Why an engine and not more panel fields: the four asks depend on each other. A dimension made permanent is a reference or a constraint. An oblique knife needs a reference for its angle. Equal widths need a solver. A polyline's vertex needs all three. Making the knife one sketch-like object per storey answers them with one model.

### 2.2 Knife geometry: a polyline with stable vertices and ends that stop (3826)

A knife is stored as:

```json
{ "id": "k3", "storeys": "all" | ["L1", ...], "exact": false,
  "pts": [ {"id": "v1", "x": 4.20, "y": 0.0}, {"id": "v2", "x": 4.20, "y": 3.60}, {"id": "v3", "x": 6.00, "y": 5.40} ],
  "start": {"on": "side:l0s0"} | {"on": "k1"} | {"on": "ax.2"} | null,
  "end":   {"on": "k5"} | null,
  "refs":  [ ... §2.3 ... ] }
```

- **The geometry** is 1..n segments through the vertices. Today's x and y knives are one vertical or horizontal segment. Today's diagonal is one segment through `a` and `b`. Vertex ids are stable (`v1`, `v2`…, never renumbered), so a vertex inserted or removed does not change the ids of the segments around it. A segment is named by its first vertex (`k3/v2`). Walls are keyed by segment, so their GlobalIds survive an edit.
- **The stored coordinates are the solve's start**, not the truth. The truth is derived on every ask from the references and the constraints (the standing principle: what can be worked out is derived, not stored). A command that solves writes the solved coordinates back in the same step, so the next solve starts close by (as Studio does).
- **The ends.** An end with `on` stops on what it names. An end on a knife is a **T**. An end on a body side or on another knife's end is an **L** (the corner of a step). An end on an axis stops at the axis. An end without `on` runs on in the direction of its segment to the footprint, as today's knives do. An end that names something it no longer meets runs to the footprint, and this is said (today's rule for `from`/`to`). A free end that stops inside the body (a dangling end) does not split a cell. It is said, and the segment still makes its wall when its role is a wall (see the open questions).
- **What a storey is.** A storey stays a **grid storey** when every knife segment on it is vertical or horizontal (within 1e-6) and its footprint has no leaning side. An orthogonal polyline (an L-shaped or stepped knife) decomposes into x and y segments with extents, which the grid cells already handle (`ShellKnives.Cells` takes Ts). The layout text writes such a storey as blocks where it is no guillotine cut (`ShellLayout` already does). A segment at any other angle makes the storey a **cut storey**, as a diagonal knife does today (3746, 3754).
- **Refused, saying why:** a polyline that crosses itself, two consecutive vertices closer than 1 mm, and a segment shorter than 5 cm.

### 2.3 References: a directed graph, cycles refused (3827)

A **reference** says where something is *from* what. It is directed: when the parent moves, the child follows. A knife's `refs` is a list, each item one degree of freedom:

| Target (what is placed) | Parent | Value | Example |
|---|---|---|---|
| `knife` (an orthogonal knife, its whole line), `segment` (`k3/v1`, its line, keeping its direction) | `ax.B`, a knife or a knife's segment (`k1`, `k1/v2`), a body side (`side:l0s2`, or `face:N`), `origin` | `offset` (m, signed: positive toward +x/+y, or to the left of the parent's direction for an oblique parent), or `value` (a notebook name) ± `offset` | `B + 1.20`; `1.50 from k1`; `0.90 from the north face`; `hall_w from A` |
| `vertex` (`k3/v2`), in x, in y, or along a parent | the same, plus another knife's vertex | `dx`, `dy` or `along` | "this corner 2.40 from axis 1 and 0.60 from the façade" |
| `angle` of a segment | `x` (the plan's x axis), a knife or segment, a body side | degrees, counter-clockwise | "30° from the south face"; "perpendicular to k1" is a constraint, not an angle reference (§2.4) |

- **Today's fields are references.** `axis` + `offset` is `{target: knife, parent: ax.B, offset}`. `value` is `{parent: ax.B | origin, value}`. `at` is `{parent: origin, offset: at}` with the knife free (no reference: Adjust may move it, as today). §2.11 says how they are written in the new form.
- **A body side** is named by its id (`l{ring}s{side}`, canonical since stage 1) and by its facing. It is found again the way a push finds its side: by its id while it still faces that way, else by its facing nearest to where it was (`ShellFootprints`). `face:N` means "the side facing north nearest the knife" and resolves to a side id when the reference is made. **Per storey:** a knife on several storeys that is referenced to a body side resolves that side on each storey. Under a setback, "0.90 from the north face" stays 0.90 from that storey's own north face (see the open questions).
- **The graph.** Its nodes are knives, segments, vertices, axes, body sides and notebook values. Its edges are references. Axes, body sides and values are roots: inputs, never moved by a knife. **A reference that would close a cycle is refused**, naming the loop ("k3 → k5 → k3: a knife cannot follow what follows it"). It is evaluated in **topological order, in closed form** (a line moved parallel by an offset, a point by dx/dy, a direction turned by an angle), deterministically: ties are ordered by id.
- **A parent deleted.** Its children keep their place, measured, as a reference to the parent's own parent (`k5` was `1.50 from k3`, `k3` was `B + 1.20`, and after the delete `k5` is `B + 2.70`), or as free when the parent had none. This is said. It is the same rule as today's "an axis given to a knife keeps it where it is, as an offset".
- **What a reference shows:** its label as today (`B + 1.20`, `k1 + 1.50`, `N face − 0.90`, `∠ 30° to S face`), and its dimension in plan, drawn in the reference's colour (§2.8).

### 2.4 Constraints: kept on the shell, in Studio's form (3828)

The relations that are not "follow your parent" are **constraints**, kept in the spec as Studio keeps a sketch's (C0), so the solver adapter, the interface helpers and Python read one shape:

```json
"constraints": [ {"id": "c4", "kind": "equalDistance", "storeys": ["L1"],
                  "refs": [{"shape": "k1"}, {"shape": "k2"}, {"shape": "k2"}, {"shape": "k3"}],
                  "value": null, "formula": null, "driving": true} ]
```

- **Kinds** (the user's list, in the solver's names): `parallel`, `perpendicular` (two segments, or a segment and a body side or axis), `distance` (a vertex to a vertex, a vertex or segment to a line: an axis, a knife, a body side), `distanceX`/`distanceY`, `angle` (two segments, or a segment to x), `coincident` (an end on an end), `pointOn` (an end or vertex on a line), `horizontal`/`vertical`, `symmetric` (two vertices about a line), `midpoint`, `fix`, and the new `equalDistance` ("two rooms equally wide": the distance between one pair of parallel lines equals the distance between another pair). `equal` keeps its meaning: equal segment lengths.
- **Refs** name knives (`k3`), segments (`k3/v2`), vertices (`k3/v2:pt`), ends (`k3:start`, `k3:end`), axes (`ax.B`) and body sides (`side:l0s2`). Axes and sides are fixed for the solve: inputs, never moved by the knives.
- **Per storey.** A constraint applies on each storey where everything it names exists, or on its `storeys` list. A constraint naming a knife that is not on a storey is silent there. A constraint whose refs are gone is dropped and said, as Studio's `dropped`.
- **Driving or driven.** A driven dimension is a measurement shown in parentheses (Studio's C3). A `formula` names the notebook's values (the spec's `inputs`, as value knives do), so Run all drives a dimension.
- **Constraints have no direction.** A reference says who follows whom. A constraint says what must hold. The two together are the classic CAD model: references for the design intent ("the bathroom is 2.40 from the hall's wall"), constraints for the rules ("the two bedrooms are equally wide", "this partition is perpendicular to the oblique façade").

### 2.5 One solver: what is reused and what is added (3829)

**Reused as it is**, from `Lapin.Geometry/Constraints`:

- `Sketch`, `SketchPoint` (with `Fixed`), `SketchLine` (with `Fixed`), `SketchConstraint` and its factory methods;
- the kinds above except `equalDistance`;
- `SketchSolver.Solve` with `SolverOptions.DragGoals` (live drag) and `Tolerance`;
- `SolveResult`: `Status` (Solved, Underconstrained, Redundant, Conflicting, NotConverged), `DegreesOfFreedom`, `FreeUnknowns`, `PointIsFree`/`EntityIsFree` (the DOF colouring), `Redundant`, `Conflicting`, `Values` (driven dimensions and the temporary dimensions' readings), the cluster split and the determinism;
- `SketchSolver.JacobianError` for the new kind's derivative test.

**Added in the solver** (`Lapin.Geometry`, Opus):

- `ConstraintKind.EqualDistance` `[P, L, P, L]`: d(P₁, L₁) − d(P₂, L₂) = 0, sided as the solver's point-to-line distance is, with analytic derivatives in `SketchSystem.Eval`. It comes with a `SketchSolverTests` case (two rooms between three parallel lines made equal, a conflict with a fixed width, `JacobianError` < 1e-6). This is the only change to the solver.

**Added in Architecture** (`Shell/ShellSketch.cs`, new, Opus), the shell's adapter, the counterpart of Studio's `SketchConstraints.Solve.cs` (its form, not its code):

- **Building the sketch** for one storey. Each knife vertex becomes a point and each segment a line, with shared vertices as shared point indices (joined without a constraint, as the solver allows). Axes and body sides become fixed lines. Each knife's **references** become driving constraints (an offset becomes a sided `distance` from the parent line, with the start placed on the offset's side; an angle becomes `angle`; dx/dy become `distanceX`/`distanceY`). T and L ends become `pointOn` or `coincident`. An orthogonal knife's segment gets `vertical`/`horizontal`.
- **Gauge pins.** An end that runs to the footprint can slide along its own line without changing anything. The adapter pins that slide with a `distanceX`/`distanceY` that it does not report, so the DOF count is the user's DOF.
- **The closed-form fast path (§2.6).** Only knives that a constraint touches enter the solver, and the knives placed by references alone are fixed points for it.
- **Write-back.** The solved coordinates are written into the spec's `pts` in the same step.
- **Reporting.** Per storey, `{status, dof, free: [refs], redundant: [ids], conflicting: [ids]}`, the constraints as `ConstraintDto`s with each ref resolved and each dimension's `measured`, so `viewport/cad/constraints.ts` draws them as it draws a sketch's.

**Not added:** inequalities (a minimum width, a maximum area). The solver holds equalities. Minimums stay the job of the checks and of Adjust's score, as today.

### 2.6 How a storey is solved (3830)

1. **The inputs:** the storey's footprint (after its own edits), the grid's axes, the notebook's values (`inputs`).
2. **References, in topological order, in closed form.** Each knife, segment, vertex and angle with a reference is placed from its parent. A shell without constraints stops here, so **today's shells never run the solver** and read exactly as today: positions rounded as today (`R6`), free knives snapped to the module unless `exact`.
3. **Constraints.** The knives they touch, and those knives' references, go into one `Sketch` with the placed knives as fixed. The solver splits it into clusters and solves from the stored geometry with the least movement.
4. **Cells** (§2.7), then the layout text and raw storeys, as today.

The rules:

- **Deterministic.** The start is the stored geometry, orders are fixed and there is no randomness, so the same spec gives the same knives (a test solves the same spec twice and twice in reverse storey order).
- **The module.** The 10 cm module applies to what the **user** puts: a drag's goal, a typed free position. A position derived from a reference or a constraint is exact (an offset of 1.25 from a knife at 4.37 is 5.62). A knife that lands off the module is shown with a small tick, and the checks list it as information, not a warning (see the open questions).
- **A conflict from a shell edit is refused**, naming the constraints ("c4 (equal widths) and c7 (distance 3.00) cannot both hold"), and the draft is unchanged, as Studio refuses a conflicting command.
- **A conflict from outside** (an axis moved in Draft, a storey's body changed by a parameter, a notebook value) is not refused, because another module's command cannot be refused for a shell. The storey keeps its knives where they were last solved, the read says the conflict (a `constraints` check at level `shell`, with a link that selects the constraints), and **Apply and Build hold that storey** until it is resolved. Nothing is half-built. A quick fix in the panel: *Make c7 driven* or *Delete c7*.
- **Not converged** is treated as a conflict, saying the iterations ran out.
- **Redundant** constraints are allowed and shown in the redundant colour, as in Studio.

**Dragging, live.** A drag sends `architecture.shellDrag {spec, storeyId, what: knife | segment | vertex | end, id, to}`, a query. Its answer is the storey's solved knives, cells and dimensions. **The dragged item's ancestors in the reference graph are held fixed** for the drag, and its own reference becomes driven (it is what the drag changes). So dragging a child changes its offset and never moves its parent, while dragging a parent carries its children. That is the user's "moving the reference moves it", one way. The solver's drag goal pulls the dragged point, and the constraints still hold. A drag that cannot be met stops where the constraints allow. Alt drags free, dropping the constraints in the way and saying which (the unified modelling plan's rule, 3804). On release, one `shellOp` (one draft step) writes the new offset or the new free position.

### 2.7 Cells from a planar arrangement on cut storeys (3831)

- **Grid storeys: unchanged** (`ShellKnives.Cells`, the cut tree, the ids). An orthogonal polyline is several segments with extents, which the grid already takes.
- **Cut storeys: one arrangement** (`Shell/ShellArrangement.cs`, new, replacing the body of `ShellPolygons.Cells`). The footprint's rings and every knife segment (clipped to its extent: ends, Ts, Ls) are noded at their crossings within 1e-7 into a planar graph. Its bounded faces inside the footprint are the cells, with holes where a courtyard lies. A segment with a dangling end is a "bridge" with one side, so it splits nothing (said). This handles today's straight knives, oblique knives, polylines with bends, a T from a polyline, and an L closing on a body side, with one algorithm and no special cases.
- **Ids.** The rule stays: what the cell's lowest corner lies between (a knife or segment, an axis, a footprint side), with `~2` for repeats. A polyline segment names itself `k3/v2` (`k3` for a one-segment knife, so today's ids stay). **A test holds every cut-storey id of `ShellCutTests`, `ShellCutParityTests` and `ShellCutGapsTests` unchanged** under the new arrangement.
- **The build.** It goes through the existing cut-storey path (`ShellRaw` → `rules.raw` → `LayoutBuild.Raw.cs`). Walls go between cells of different spaces, so a polyline knife makes one wall per segment, joined at its bends as the raw build joins the footprint's corners. A segment's wall is keyed `knife:k3/v2`, so its GlobalId survives other vertices being moved, inserted or deleted. Doors and windows (`RawSides`), the stair in any cell shape (`FitIn`), voids, terraces and roles (`{p, q}` pieces) work as they do on cut storeys today.
- **Mapping both ways.** `readShell`'s `built.knives` gives each segment's walls, and `shellElement` answers the segment (`k3/v2`). `ShellFollow` learns:
  - a wall on a segment referenced to a knife or a side, only moved across its line, changes that reference's offset;
  - on a free segment of a polyline, it moves the segment's two vertices;
  - on a segment fixed by constraints, it asks, as an axis does today;
  - an angle change of a wall (rotated by hand) asks.
- **The layout's text: no new syntax.** A `[layout]` cell with `shell:` names cells (`assign P living: k3/v2.B`) and needs, never knives. Knives and constraints are edited in the shell or from Python. A grid storey's text is as today. A cut storey is not in the text (as today: `rules.raw`).

### 2.8 Temporary dimensions on knives and body faces; Lock makes them permanent (3832)

In the Knives step, **the selected knife, segment, vertex or body side shows temporary dimensions**, Revit's way:

- **Across:** to the nearest parallel reference on each side that runs beside it: an axis, a knife segment or a body side (`lineDims` with the shell's lines as `DimLineInfo`s, faces `[0, 0]`, and the grid's axes as `AxisLine`s).
- **Along**, for a vertex or an end: to the nearest reference in x and y, or along its segment to the next crossing.
- **Angle**, for an oblique segment: to its reference, else to the nearest body side or the x axis (`angleDims`).
- **A body side selected** shows its distance to the nearest axis and knives. Typing pushes the side (today's `push`, or a part with `from`/`to`).

How they behave:

- A **click on a witness end** cycles it to the next reference beyond. **Dragging a witness end** takes it to any reference under the pointer (`docs/plan-modelling-workflow-421.md` §10, T1, built here for the shell's lines first).
- **A value typed moves.** When the dimension is to the item's own parent, the reference's offset is set. Otherwise the item moves so that the distance becomes the value (a drag goal through §2.6, so children and constraints follow), and its reference keeps its parent, measured again. The input takes a length, a notebook name or a formula (`parseDimensionInput`).
- **The lock** (a padlock on each temporary dimension, as Revit's) makes it permanent. When the item has no reference in that direction and the other end is not its descendant, the dimension becomes **its reference** (directed). Otherwise it becomes a **`distance` constraint** (or `angle`). Unlocking takes it away. The item stays where it is.
- **Permanent dimensions** are drawn in edit mode as the sketch's are (`dimensionDraw`, `autoPlace`, their `place` kept as Studio's). A reference dimension is drawn in the reference colour, a driving constraint in ink, a driven one in parentheses. They are edited in place by a double-click.

### 2.9 Adjust moves only what is free (3833)

- **What Adjust may move:**
  - free DOFs (`FreeUnknowns` of the storey's solve, or a knife with no reference in that direction when there is no solve);
  - references marked `adjustable`: today's axis + offset knives stay adjustable, so Adjust behaves as today;
  - **nothing else.** References made by a lock and driving constraints are held.
- **Grid storeys.** References and linear constraints between orthogonal knives (distance, equalDistance) are **ties**: lines that move together, as Adjust already ties the stair's lines through the storeys. Adjust's search moves a tie as one line.
- **Cut storeys and anything non-linear.** Each candidate move from `ShellAdjust.Cut` (and from the grid search when a constraint is not a tie) is **projected** through the solver: the candidate is a drag goal, and the solve gives where everything lands. A candidate that conflicts is dropped. The search stays deterministic.
- **The proposal says what it held.** `adjustShell`'s answer lists `held: [{id, why: "locked reference" | "constraint c4"}]` beside `knives`, so the user sees why a room could not reach its target ("k5 is held by c4 (equal widths)").

### 2.10 The interface: the Knives step becomes a sketcher (3834)

All of it is in edit mode's Knives step, in plan. 3D shows the result: knife planes per segment, as `Shell3D` draws knives today.

- **A tool bar for the step** (a group in the contextual *Shell* tab, and the same buttons in the panel):
  - **Knife** (a stroke: straight, snapped to axes, knives and sides);
  - **Polyline knife** (click the vertices; Enter or a click on a knife or side ends it, which makes a T or an L);
  - **Reference** (pick the item, then its parent);
  - **Constraints**: Parallel, Perpendicular, Equal widths, Distance, Angle, On line, Coincident, Fix;
  - **Show dimensions** (all permanent dimensions, or the selection's only).
  
  Its words are the unified modelling plan's (3800–3808), so the same names mean the same thing in Studio and in the shell.
- **Selection in three levels:** a click selects the knife, a second click the segment, and a vertex grip the vertex. A body side is selected by a click on it (as today in the Body step, so the same click works in both steps).
- **Grips:** a vertex grip moves the vertex, a segment's middle grip moves the segment parallel to itself, end grips move the ends and snap onto a knife or side (T, L), and a **rotate** grip turns an oblique segment about its other end.
- **Constraint glyphs** (`GLYPHS`, `glyphAnchor`, `spreadGlyphs`) beside what they bind. Hovering one lights its refs, and a click selects it (Delete, Make driven).
- **DOF colouring** (`shapeStates`): free segments in blue, fully placed ones in ink, conflicting in red, redundant in orange. **The storey's chip** (`chipOf`): "2 DOF free", "Fully placed", "Conflict: c4, c7".
- **The panel** (the selected item): its references as rows (the parent, the value, adjustable, a link to the parent), its constraints, its storeys, Exact and Delete. The cells keep their id and area labels, live while dragging.
- **The draft's history:** Ctrl+Z and Ctrl+Y inside edit mode go through the draft's steps. Cancel throws the draft away, and Apply is one project undo step (as today).
- **Strings** go in all of `ui/src/i18n`'s languages, with the translation context `envelope`, as the shell's strings have.

### 2.11 Python mirrors every gesture (3835)

`lapinbim/_shell.py` (`Shell`), each method one op (and one undo step outside edit mode):

```python
body.knife("x", axis="B", offset=1.20)                      # as today
body.knife("x", ref="k1", offset=1.50, name="bath")         # 1.50 from the hall's knife
body.knife("y", ref="face:N", offset=-0.90)                 # 0.90 inside the north face, on each storey's own
body.knife(points=[(4.2, 0), (4.2, 3.6), (6.0, 5.4)],       # a polyline from the south side to k5
           start="side:l0s0", end="k5")
body.knife("d", a=(0, 2), b=(6, 5))                         # as today
body.ref("k3/v2", parent="ax.2", dx=0.60)                   # a vertex's reference
body.ref("k3/v2", angle=30, parent="side:l0s1")             # an oblique segment's angle
body.constrain("equalDistance", "k1", "k2", "k2", "k3", storey="E")
body.constrain("perpendicular", "k4", "side:l0s3")
body.constrain("distance", "k6", "k7", value="bath_w")      # a notebook value drives it
body.unconstrain("c4")
body.dims("k3", storey="P")      # the temporary dimensions as data: [{to, value, kind, lockable}]
body.set_dim("k3", to="k1", value=1.60, storey="P")         # typing into a temporary dimension
body.lock("k3", to="k1", storey="P")                        # making it permanent
body.move_vertex("k3/v2", (4.5, 3.6)); body.insert_vertex("k3", after="v2", at=(5, 4.5)); body.delete_vertex("k3/v3")
body.solve_status("E")           # {status, dof, free, redundant, conflicting}
```

`knives()` answers the new form and, for one-segment orthogonal knives, today's fields too (`axis`, `offset`, `at`, `kind`, `label`), so notebooks that read them keep working. `docs/python.md` documents the new methods with an example. The command catalogue is refreshed (`node scripts/command-catalogue.mjs`).

### 2.12 Today's knives upgraded with nothing changed (3836)

- **`ShellKnivesUpgrade`** (an `IProjectUpgrade`, in `ArchitectureModule` beside `RoomNameUpgrade`) rewrites each shell's knives into the form of §2.2–2.3 when an older project opens:
  - `axis` + `offset` → a `knife` reference to `ax.B`, `adjustable: true`;
  - `value` → a reference with `value`;
  - `at` → a free knife with its `pts`;
  - `a`/`b` → two `pts`;
  - `from`/`to` → `start`/`end` `on`;
  - `exact` kept.
- **Nothing it touches changes what is built.** The read (cells and their ids, the layout text, the raw storeys) is identical, and so is the build hash, which is over what is built, not the spec's words. So nothing is rebuilt and every GlobalId stays. A test runs every `Shell*Tests` fixture and the example notebooks through the upgrade and compares.
- **The old fields stay readable forever.** `ShellKnives.Normalize` is the same function that the upgrade applies once, and it runs on every spec read: a spec pasted from an old notebook, or written by an older `lapinbim`, works.

### 2.13 Checks, performance, tests (3837)

**The shell's checks** (`readShell`'s `checks`, level `shell`, listed in the panel as today):

- `constraints`: a storey's status when it is not solved or underconstrained, naming the constraints;
- `dangling`: a knife end that stops in a cell;
- `offModule`: knives a reference or constraint put off the 10 cm module (information only);
- `narrow`: a cell narrower than its function's indicative minimum at its narrowest, which an oblique knife can make;
- `acute`: two walls meeting under 30° (indicative: a corner hard to build), the user's own value in the rules.

**Performance:**

- references in closed form: microseconds;
- the solver only for constrained knives, per storey and per cluster, with dense algebra under 2,000 unknowns (a block of flats' storey: about 300 knives, about 1,200 unknowns at most);
- the arrangement over tens to hundreds of segments: under a millisecond;
- targets (in a test, Release): a house's drag frame under 5 ms, a 300-knife storey's under 30 ms;
- the interface sends one `shellDrag` at a time (the latest wins) and draws on each answer;
- a storey's solve is cached by a hash of its inputs (footprint, axes, values, its knives and constraints), so a read of an unchanged storey does not solve again;
- 3D: knife planes per segment, built in edit mode only and only when the read changes. The model's merged batches are untouched; run `perf:guard` when S4 touches `Shell3D`.

**Tests, written first** (the cases and numbers are the specification):

- `SketchSolverTests` (+): `equalDistance` (two rooms 3.6 and 4.8 between three lines, made equal at 4.2 with the outer lines fixed; with one width fixed to 3.0 it conflicts; `JacobianError` < 1e-6).
- `ShellRefsTests` (S1):
  - a knife 1.50 from `k1` follows `k1` moved by 0.30;
  - a knife 0.90 from the north face follows a setback on E only;
  - a cycle k3 → k5 → k3 is refused with its loop named;
  - a parent deleted leaves the child at `B + 2.70`;
  - Adjust moves an adjustable offset and holds a locked one.
- `ShellKnivesUpgradeTests` (S1): every fixture's read and build hash are identical after the upgrade, and an old spec given to `shellOp` is read the same.
- `ShellDimsTests` (S2):
  - the temporary dimensions of a knife between two axes and a body side (values and parents);
  - a typed value moves the knife, and moves its own offset when the dimension is to its parent;
  - Lock gives a reference, and Lock on a knife that already has one gives a constraint.
- `ShellObliqueTests` (S3):
  - a knife at 30° from the south face through a point 2.00 from axis A, which follows the axis and the face;
  - its end on `k1` (a T);
  - built with an oblique wall and its GlobalId kept after an angle change.
- `ShellPolylineTests` (S4):
  - a three-vertex knife from the south side to `k5` splits a cell into two;
  - a vertex inserted keeps the other segments' wall ids;
  - a dangling end is said;
  - an L on a body side;
  - a self-crossing polyline is refused;
  - every existing cut-storey id is unchanged under the arrangement;
  - a wall moved by hand on a free segment moves its two vertices.
- `ShellConstraintsTests` (S5):
  - two bedrooms made equally wide (3.90 and 3.90 from 3.60 and 4.20, the outer knives referenced);
  - a partition perpendicular to an oblique façade, following the façade's angle when the body's parameter changes it;
  - a conflict from a shell edit refused with both ids;
  - a conflict from an axis moved in Draft held at Build with the check;
  - determinism (the same spec solved twice and in reverse storey order);
  - drag: a child dragged changes its offset and its parent does not move.
- UI (vitest): `knifeDims.test.ts` (the shell's lines fed to `lineDims`), `constraintsShell.test.ts` (DTOs to glyphs and states), `edit.test.ts` (+: polyline drawing, vertex grips, the draft's history).
- `test_shell.py` (+, one live): every method of §2.11.
- Guide scenes: `shell-knives-dims`, `shell-oblique`, `shell-constraints`.

## 3. Stages

**Postponed by `docs/plan-shell-simple.md` (17.12.2026, decision 3848):** S1 and S2 become that plan's item 4 (precision by temporary dimensions with automatic references and a padlock); **S3–S7 are postponed** until a concrete need. This plan stays their design.

**S1 and S2 built (18.12.2026) as `docs/plan-shell-simple.md` stage D (§5d), for knives across x and y:** references to another knife or a body side (`ref`, `face:N` per storey, `side:l0s2`), cycles refused naming the loop, a parent deleted leaving its children measured from the grandparent, Adjust holding locked references; temporary dimensions (`lineDims` fed with the shell's lines), a typed value exact, the padlock (`lock` / `unlock`), `architecture.shellDims`; Python `knife(ref=…)`, `dims`, `set_dim`, `lock`, `unlock`. Differences from §2: the knife keeps its older fields instead of `pts` / `refs` (decision 3878: no `ShellKnivesUpgrade`, nothing rewritten, the old fields being the graph already); a lock on a knife that already has a reference replaces it rather than adding a `distance` constraint (no constraints without S5); no witness cycling or dragging (the reference is the nearest, chosen for the user); no vertex or angle references (S3).

Each stage is shippable alone. Each comes with its tests first, the guide page sections (EN, RO) and their scene, translations, `docs/history.md` and the decisions' status.

| Stage | What | What the user sees after it | Models |
|---|---|---|---|
| **S1** References between knives and to body faces (**built**, stage D of plan-shell-simple) | The new knife form, `ShellKnivesUpgrade`, `Normalize`; references to a knife, a segment or a body side (orthogonal knives) in a DAG, cycles refused, closed form; `ShellFollow` for the new references; Adjust's `adjustable`; Python `knife(ref=…)`, `ref()`; the panel's reference row with a parent picker (Axis / Knife / Body side). | In the Knives step a knife can be "1.50 from k1" or "0.90 from the north face". Moving `k1`, or setting back the north face on one storey, moves it there. A loop is refused with its explanation. Old projects open unchanged. | Opus (engine), Sonnet (UI) |
| **S2** Temporary dimensions and Lock (**built**, stage D) | `lineDims`/`angleDims` fed with knives, sides and axes; witness ends cycled and dragged to another reference; typed values (lengths, notebook names); Lock → reference or `distance` constraint (stored, drawn, not yet solved: S2's constraints are only references' distances, which need no solver); permanent dimensions drawn; Python `dims`, `set_dim`, `lock`. | Selecting a knife or a façade shows its distances to the nearest axes, knives and faces. Typing a value moves it, and the padlock keeps the distance for good. | Sonnet (UI), Opus (engine part) |
| **S3** Oblique knives with references | Today's diagonal gains references: a point (vertex references) and an angle (to x, a knife or a body side); ends on knives and sides (T, L); the rotate grip; angle temporary dimensions; `ShellFollow` for a rotated wall (asks). | A partition at 30° to the façade, through a point 2.00 from axis A, follows both. Its end stops on a knife. Built as today's diagonal walls, with ids kept. | Opus + Sonnet |
| **S4** Polyline knives and the arrangement | `ShellArrangement` for cut storeys (today's ids held); polylines with stable vertex ids; walls per segment; mapping and `ShellFollow` per segment; the polyline tool, vertex and segment grips, insert and delete a vertex; the draft's history in edit mode; 3D planes per segment (`perf:guard`). | A stepped or bent partition is drawn as one knife, ends on a knife or the façade. Its rooms and walls build, and moving one vertex keeps the other walls' ids. Ctrl+Z works inside edit mode. | Opus (engine), Sonnet (UI) |
| **S5** The solver behind constraints | `EqualDistance` in the solver; `ShellSketch` (the adapter, gauge pins, fast path, write-back, reporting); per-storey solve with conflicts refused or held; `shellDrag` with ancestors held; Python `constrain`, `unconstrain`, `solve_status`. | From Python and the panel's constraint list: two bedrooms equally wide, a partition perpendicular to the oblique façade, a distance driven by a notebook value. Conflicts are named and refused, and the storey's status is shown. | Opus |
| **S6** The sketcher in plan | The Knives step's tool bar (constraint tools by picks, `constraints.ts` patterns); glyphs; DOF colouring and the chip; live drag through `shellDrag`; Alt to drag free; the held-at-Build check with its quick fixes. | The Knives step behaves like Studio's sketch: constraints added by clicking, glyphs beside what they bind, blue for what is still free, and dragging a knife solves live. | Sonnet (UI), Opus for `shellDrag` |
| **S7** Adjust and the checks with constraints | Ties on grid storeys; projection through the solver on cut storeys; `held` in the proposal; the checks `constraints`, `dangling`, `offModule`, `narrow`, `acute`; the guide pages and scenes; `docs/python.md`. | Adjust respects the user's locks and constraints and says what held a room back. The checks list off-module knives, narrow cells and sharp corners. | Opus (engine), Sonnet (docs) |

Order: S1 → S2 → S3 → S4 → S5 → S6 → S7. S2 and S3 may run in parallel after S1. S5 needs S1's form only, so it may start beside S3.

## 4. Risks

- **Two ideas of "held"** (references and constraints) may confuse users. The mitigation is one visual language: a reference is a dimension in the reference colour with an arrow from the parent, and a constraint is a glyph or an ink dimension. The panel says "follows k1" or "kept by c4" in words.
- **Cell ids under the new arrangement.** A different noding could rename cut cells, which would move assignments. This is held by the test of §2.13 before S4 merges.
- **Conflicts from outside** (an axis moved elsewhere) holding a build could surprise users. The check says it at once, with its quick fixes, and the rest of the shell still builds.
- **Off-module positions** from constraints may produce 4.37 m rooms where an office expects 10 cm steps. This is shown and listed. The open question below decides the default.

## 5. The user's answers (17.12.2026)

All four proposals were taken, as asked below: each storey's own face; derived positions exact, off-module ones listed; a conflict from outside holds that storey's build; a free end builds its wall without splitting the cell. The plan is approved; S1 starts.

The questions as they were asked:

1. **A knife on several storeys referenced to a body face that steps back** (a setback on E): should it follow **each storey's own face** (proposed: "0.90 from the north face" holds on every storey, and the walls are not stacked where the face steps), or stay **one straight plane** taken from the lowest storey (walls stacked; the upper storey's distance differs)?
2. **The 10 cm module for derived positions:** keep them **exact** and list them as information (proposed), or **round** them to the module after the solve, which may then break the constraint by up to 5 cm?
3. **A conflict that comes from outside** (an axis moved in Draft breaks the shell's equal widths): **hold the shell's build** until it is resolved (proposed), or **drop the newest constraint by itself** and say so?
4. **A knife end that stops inside a cell** (a free-standing wall, a partial partition): build its wall without splitting the cell (proposed), or refuse it until the end reaches a knife or the body?
