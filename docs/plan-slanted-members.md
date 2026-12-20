# Slanted columns and beams: plan

Decisions 3778–3784 (17.12.2026). Forum topic 544 "Slanted columns, beams":

- **euch** (post 1): "please add support for slanted columns and beams", with a picture of a portal frame: two leaning
  columns on pad footings and a sloped beam across their tops.
- **Victor1** (post 2): "We need slanted beams for French roofs and attics. Many new houses have roofs with timber rafters
  and slanted and horizontal concrete beams underneath. Modern attics have concrete slanted frames and timber rafters for
  increased rigidity and fire protection."

The user asked for a plan only. **Status: S1 built (decisions 3809–3810, 17.12.2026); Ionuț approved the proposed answers to §9 on 17.12.2026; S2 built (decisions 3980–3981, 19.12.2026, §10); S3 built (decisions 4080–4081, 19.12.2026, §11); S4 and S5 built (decisions 4160–4163, 20.12.2026, §12); S6–S8 proposed.**

## 1. The capability

- **A sloped beam**: the structure module's own beam (IfcBeam), concrete first, its two ends at different heights. Its
  section is square to its axis, its ends cut plumb by default; it joins other beams in plan as today, stops at the faces
  of the columns it meets, carries rebar, is analysed, scheduled by its true length and exported as an IfcBeam with a 3D
  axis.
- **A leaning column**: the structure module's own column (IfcColumn), its axis tilted by an angle towards a direction in
  plan, its base on its footing, its ends level (or attached to what is above, as today), with the same derived
  behaviour.
- Together they make euch's portal frame (two leaning columns, a sloped beam over them, pad footings under them) and
  Victor1's attic frame (concrete raking beams and ring beams under a roof's timber rafters).

Every beam and column made before stays exactly as it is: the new attributes are absent, and absent means level/plumb.

## 2. What exists, and what is reused

All checked in the code on 17.12.2026.

| Existing | Where | What it does now | Used as |
|---|---|---|---|
| Beam attributes | `StructureModule.cs:26` | `start`, `end` (2D), `topOffset` (below the level above), `PathCurve.Key` (arc rise), `cutPriority` | Kept. `topOffset` stays the start's (and the whole beam's while nothing else is given); one new key for the end (§3.1). |
| `structure.addBeam` | `StructureModule.cs:176-183` | Takes x1..y2 (and x3, y3 for an arc), `topOffset` | Gains `topOffsetEnd`, `insertion`, end cuts, or `z1`/`z2` converted to offsets (§4). |
| `Beams.Top` | `Members.cs:391` | `elevation + storeyHeight + topOffset`: one height for the whole beam | Becomes a height at a station along the axis (`TopAt(s)`); `Top` stays the start's for every reader that does not care. |
| `Beams.Geometry` | `Members.cs:417-473` | Concrete: `Prism.ExtrudeFootprint(fp, Top − depth, depth)`, a vertical prism over the plan footprint; steel profile: `Prism.Extrude` along a level axis; arc: `Lofts.Rings` | Sloped: the section square to the axis swept along it and cut by the end planes, `Prism.ExtrudeClipped` (`Lapin.Geometry/Prism.cs:82`). The level path is untouched. |
| `Beams.SpanOf` / `Solve` | `Members.cs:277-322` | Finds columns whose height overlaps the beam's `[top − depth, top]` and whose plan footprint the axis crosses (`NearReads`, report #148), trims at their faces (decision 225) | The overlap test is made per station (the beam's height where it crosses the column); for a leaning column, its section at that height (§3.3). |
| `Beams.Envelope` | `Members.cs:402-415` | A flat prism from `Top − depth`: what a beam cuts walls' heads with | Built from the same sloped body, so a wall under a raking beam is cut along the slope. |
| `Beams.Frame` → `JoinWall` | `Members.cs:393-399`, registered `StructureModule.cs:68` | Beams join in plan as walls do | Kept unchanged for sloped beams without roll: their side faces are vertical planes, so plan joins are exact (§3.3). |
| `Beams.Quantities` | `Members.cs:476-495` | `Qto_BeamBaseQuantities`, `Length` = clear length in plan | `Length` the true clear length along the axis; volumes follow the body. |
| Column attributes | `StructureModule.cs:24` | `at`, `rotation`, `baseOffset`, `height` (own) | Gain `lean` and `leanToward` (§3.2). |
| Column ends | `ColumnEnds.cs:9-26` (`ColumnPlane`), `:80` (`ColumnEnds.Of`), `:380` (`ColumnAttach`, docs/plan-attach-to.md) | A vertical column's ends flat, or under planes (exact, IFC clips) or cut by booleans | The same rules on a tilted axis: an end plane meets the axis at a point, the section clipped by the plane. |
| Column IFC body | `Members.cs:497-560` (`FrameIfcBodies`) | `Section.Sweep(origin, xDir, axis, depth, flipped)` (`Frames.cs:150`) with `Vec3.UnitZ`; clipped by `IfcClip` planes | Already takes any axis: the tilted axis passed in place of `UnitZ`; the level ends written as clips. |
| Steel `MemberAxis` | `Lapin.Steel/MemberAxis.cs:20-80` | A straight member in space: `Start`, `End` (3D), `Rotation` about the axis, `Insertion` (`center`/`top`/`bottom`), its frame U, V, W (V level, W up for a non-vertical member) | **The model for the frame maths.** The axis frame and the insertion are the same idea; the shared part (frame, insertion, end planes) moves into `Lapin.Structure` so steel and structure use one (steel requires structure: `Lapin.Steel/module.json`). Steel's members, ends and halls stay steel's. |
| Steel `addMember` | `SteelModule.cs:96-123` | Any 3D axis (x1..z2), `insertion` | Unchanged. A steel member is already slanted; this plan is for the structure module's concrete (and timber) beams and columns, which are what both posters asked for. |
| Wall lean | `Lapin.Architecture/WallLean.cs`, docs/plan-wall-lean-taper.md L1 | `lean` (degrees from vertical), `leanFrom`; stage 1 refuses what it cannot do with a Problem; no `IProjectUpgrade`; IFC oblique extrusion, `Lapin_Intent` | **The precedent** for the names, the refusals, the no-upgrade rule and the IFC route. |
| Taper | `Taper.cs` (decision 968) | A steel-profile beam or column of varying depth | Not combined with a slope in the first stages (a sloped tapered beam is refused with a Problem, §8). |
| Members from lines | docs/plan-members-from-lines.md, `MemberFrames.cs`, `MemberFrameCommands.cs:58` (`Views.PlaneOf`) | Lines drawn on a view's plane made IfcMembers of one assembly | Its way of mapping a view's 2D to the world is reused by the beam tool on sections and elevations and by Convert to… (§4). |
| Convert to… (structure) | `LineworkConverters.cs:15` (`Plan = ["plan"]`), `:56-58` (Beams) | Drafted plan lines → level beams | Gains the section and elevation views: a line there → a sloped beam or a leaning column (§4.3). |
| Elevation planes | `Views.ElevationPlaneNow` (decision 3777) | An elevation's plane at the moment, without storing it | What the converters and the tool read on an elevation whose plane was never fixed. |
| Analysis | `Analytical.cs:19-50`; `Lapin.Analysis/Solver/FrameElement.cs:148-158` | Beams as bars at `Top − depth/2`, local 2 `Vec3.UnitZ`; columns from base to top | The solver takes any orientation: `Build` projects local 2 off the bar's axis. Steel halls' sloped rafters are analysed today (`Lapin.Steel/Analytical.cs:19-35`). Only the producers change (§3.5). |
| Rebar | `TypeStirrups.cs:104-127` (beams), `:128-` (columns), `ColumnBars.cs`, `FreeBarHosts.cs:16` (`HostBox`), `:170` | Stirrups laid at one height `zc` with a level tangent; a host box turned in plan, z up | Stirrups and bars laid in the member's own frame (§3.4). |
| IFC export Axis | `IfcExport.cs:1926-1934` (`AxisOf`) | A path element's axis as `IfcPolyline` Curve2D | Curve3D for a sloped beam (§3.6). |
| IFC recognition | `ForeignMembers.cs:166` (column: vertical prism only), `:212-245` (beam: `Lying` prism, horizontal or vertical sweep), `:277` | A sloped beam or a leaning column is skipped ("a beam whose body is not one prism", "a column whose body is not one vertical prism") and **stays a reference** | Read natively when the rebuilt body passes `RecognitionFidelity` (§3.6). |
| Attach to | docs/plan-attach-to.md line 72 | "A sloped top is no longer a beam of constant section … Not in v1" | This plan answers that row: a sloped beam keeps a constant section, square to its axis. |

So there is no parallel element: the beam and the column stay the structure module's IfcBeam and IfcColumn, with a few
attributes more.

## 3. Decisions

### 3.1 A sloped beam's data (decision 3778)

Options weighed:

1. **3D end points** (`start`, `end` with z, as a steel member). Rejected: every reader of a beam's plan (joins, plan
   drawing, the span solver, rebar, the converters, the dimension lines `MemberDimLines.cs`) would change, and the beam
   would stop following its storey's height.
2. **A slope** (an angle or a ratio) and one height. Rejected as the stored form: the two ends are what the user knows
   (a ring beam's top and a ridge beam's bottom); the slope is shown, and can be typed, but is derived.
3. **One offset per end (chosen).** `topOffset` stays as it is and means the start's top (and the whole beam's when there is
   nothing else); a new `topOffsetEnd` is the end's, measured the same way (below the top of the beam's storey, the level
   above). Absent, or equal to `topOffset`: a level beam, today's prism, byte for byte.

Beside it:

- **`insertion`**: which line of the section the heights give: `top` (default, today's meaning), `center` or `bottom`
  (steel's vocabulary, `MemberAxis.Insertions`). A beam set on a sloped soffit is easiest drawn by its bottom line.
- **The section is square to the axis.** A cast raking beam has its true section across its length; its vertical depth
  is `depth / cos α`. Option: a plumb section (the depth measured vertically, a sheared body) is not offered in the first
  stages (open question 2).
- **No roll.** The section's x stays level (`V` of `MemberAxis.Frame`), so the beam's side faces are vertical planes. A
  roll about the axis (a hip beam square to a roof plane) is a later stage (§8, S8).
- **Straight only.** An arc beam with `topOffsetEnd` is refused with a Problem (a helix is a later question), as walls'
  L1 refuses curved walls.
- **Steel profiles.** A structure beam of a steel profile may slope (its body through the shared axis maths); its steel
  ends (`steelEnds`) are refused on a sloped beam until the steel module's ends are read on a 3D axis (S2). A slanted steel
  member is the steel module's member, as it is today.
- The **storey** is the one the beam was placed on; its ends may lie above the level above (an attic's raking beam rising
  to the ridge): an offset may be positive.

### 3.2 A leaning column's data (decision 3779)

Options weighed:

1. **A top point** (`topAt`, the top's plan offset from the base). Natural to click, but ambiguous once the top is
   attached (to a sloped beam, a roof): when the height changes, does the top's plan point stay (the angle changes) or the
   angle (the point moves)?
2. **A 3D axis**, as a steel member. Rejected for the reasons of §3.1 (the column stops following its storey and every
   reader of `at` changes).
3. **An angle and a direction (chosen).** `lean`: degrees from vertical (0 to 60; absent or 0: plumb). `leanToward`: the
   plan direction it leans to, degrees from +x, absolute (so turning the section by `rotation` in Properties does not swing
   the lean). The axis is a line through the base point; whatever fixes the top (its height, an attachment) finds the top
   on that line. The tool and Properties also take a top point and convert it.

Beside it:

- **The base stays put.** The base point (`at`, `baseOffset`) is on the footing; the column leans from there (wall lean's
  `leanFrom = base`). `leanFrom` (`top`, `axis`) is not offered at first (open question 5).
- **The section is square to the axis**, turned about it by `rotation` as today (its x at rotation 0 the axis's frame `V`
  turned so that, for a plumb column, it is world x as now).
- **The height stays vertical**: `height` (own, or the type's) is the vertical distance from base to top, so a leaning
  column still runs from its level to the level above. Its true length is `height / cos lean`.
- **Ends level by default** (a horizontal plane at the base and at the top), the usual cast column on a pad and under a
  slab; `square` (square to the axis) by choice; attached ends (`ColumnAttach`) work as today on the tilted axis.
- **Transforms**: `element.transform` turns `rotation` (`Placement.cs:198`); `leanToward` is turned and mirrored there too.
  A move up or down changes `baseOffset` only, as today (`StructureModule.cs:540-545`, `LevelsOf`; the beam's
  `topOffsetEnd` is added there beside `topOffset`).
- **Not in the first stage of columns** (each refused with a Problem, the column standing plumb, as wall lean L1 does):
  capitals and drop panels (`ColumnHeads.cs`), finish layers (`ColumnWraps.cs`), round sections faceted on a tilt are fine
  (one rule for every curve: `Chords`).

### 3.3 Ends, joins, and the body (decision 3780)

- **Beam ends: `startCut`, `endCut`** = `plumb` (default: a vertical plane, what a plan join already gives), `square` (square
  to the axis) or `level` (a horizontal plane at the end's top, the beam lying on a bearing). A join's cut wins over the
  end's own cut, as today.
- **Plan joins stay as they are.** Without roll, a sloped beam's side faces are vertical, so the plan's `JoinWall` corner
  and T solutions (`Joins.EndsOf`) are exact in 3D: a corner's mitre and a T's butt are vertical planes, and the beam's body
  is its section swept along the axis and kept between those planes (`Prism.ExtrudeClipped` with the two end half-spaces).
  Two collinear raking beams meeting at a ridge (the portal's two halves, or rafters) meet on a vertical plane: a plumb cut
  at the ridge (the rafters' rule in memory: rafters end in vertical faces at the ridge). Where their vertical depths
  differ (unequal slopes), the bottoms step, said in a Problem.
- **Beam on columns.** The span solver reads, per column found near the axis, the beam's height at the stations where the
  axis crosses its footprint (a leaning column's section at that height), and trims at its faces: a sloped beam still stops
  at a column's face (decision 225), the cut plane the column's face (vertical for a plumb column, tilted for a leaning
  one). The portal frame: the columns' tops attached to the beam's soffit (`ColumnAttach`, one plane each, exact) or ended
  level under it; the cycle rule of docs/plan-attach-to.md line 243 is kept (the beam's span reads columns as drawn).
- **Beam meeting a slab or a roof**: the cut priorities as today (footing 95, column 90, beam 80, `StructureModule.cs:62-65`),
  with the sloped envelope. A beam under a roof plane is placed by its top (§4.2), not cut by the roof.
- **Walls** under a sloped beam are cut by its sloped envelope (`Beams.Envelope`); a wall's top attached to the beam's
  soffit (docs/plan-attach-to.md) follows the slope.
- **Geometry**: one routine builds a straight member's body from its frame (U, V, W), insertion and end planes; the level
  beam keeps its present code path (identical output, checked by the existing tests), the sloped beam and the leaning
  column use the routine. Fine (LOD 400) sections and hollow ones as the level beam has them (`Members.cs:436-466`).

### 3.4 Rebar, analysis, drawings, quantities (decision 3781)

- **Rebar.** Type stirrups (`TypeStirrups.Of`) are laid in the member's frame: stations along the true clear length, each
  loop square to the axis (a beam's) or square to the tilted axis (a column's), the main bars along the axis; `RunZones`
  measured along it. Column starter bars and laps (`ColumnBars.cs`) follow the axis above the footing. `HostBox` (free bars,
  decision 1424) gains a tilt (the slope about its plan direction), so the cover is kept square to the faces and bars
  follow a host whose slope changes. The bending schedule (BVBS) is unchanged: shapes are local.
- **Analysis.** `StructureAnalytical` gives a sloped beam its two 3D points (each end's insertion line less half the
  vertical depth) and keeps local 2 `UnitZ` (the solver projects it square to the bar, `FrameElement.cs:153-157`); a
  leaning column its base and top on the tilted axis. Self weight along the true length; tributary loads from floors and
  roofs onto sloped bars as the roof loads already go (`LoadMapping.cs:314` scales by the slope). Buckling lengths
  (`BucklingLengths.cs`) are computed from the modes, so a leaning column's sway needs nothing new; to check: that
  `FrameLayout` connects a leaning column's top node with the sloped beam's end node within its tolerance (rigid arms where
  the axes miss each other by the insertion).
- **Drawings** are the engine's, from the bodies: a section or elevation cuts or projects the sloped body as it is. In plan:
  a sloped beam's outline is its footprint (exact without roll), with a slope arrow and its end heights in its tag
  (`{topStart}`, `{topEnd}`, `{slope}` tokens for the beam tag, local notation editable: "%" or "°"); a leaning column cut by
  the plan shows its section at the cut height, the rest above or below drawn as `VisibilityGraphics` says for beyond, and
  a lean arrow from the base point towards `leanToward`. Temporary dimensions (`MemberDimLines.cs`) measure the plan
  footprint.
- **Quantities and schedules.** `Qto_BeamBaseQuantities.Length` the true clear length; `Qto_ColumnBaseQuantities.Length` the
  true length along the axis; gross volume = area × true length, net from the body; formwork areas from the faces. New
  schedule fields: slope (beam), lean (column), end heights. The estimate (5D) reads these quantities as it does now.

### 3.5 IFC (decision 3782)

- **Export.** IfcBeam BEAM and IfcColumn COLUMN (IFC calls a beam "predominantly horizontal" and a column "predominantly
  vertical": a raking beam stays IfcBeam, as Revit and Archicad export it; open question 6 for a column leaning over 45°).
  - Axis: a sloped beam's `Axis` representation is Curve3D (`IfcPolyline` of its two 3D points on the insertion line),
    where `AxisOf` (`IfcExport.cs:1926-1934`) writes Curve2D now; a leaning column gets a Curve3D axis too.
  - Body: `IfcExtrudedAreaSolid` of the parametric profile along the axis (`FrameIfcBodies`, `Section.Sweep` with the 3D
    axis), clipped by the end planes (`IfcBooleanClippingResult`, the `IfcClip` route the attached columns use,
    `Members.cs:533-560`); a B-rep when cut by the cut order (as today).
  - `Lapin_Intent` carries `topOffsetEnd`, `insertion`, `startCut`, `endCut`, `lean`, `leanToward` (`IntentProperties`
    walks the attributes, `IfcExport.cs:2961`). GlobalIds unchanged.
- **Import.** `ForeignMembers` reads a prism swept along an inclined direction (`ShapePrism.Sweep` with both a plan and a
  z part, `Recognition.cs:17-18`) whose profile, read square to the sweep, is a rectangle (or a known section): a beam
  (IfcBeam, IfcMember) of `topOffset`/`topOffsetEnd` from its top line at its plan ends, a column (IfcColumn) of `lean` and
  `leanToward` from the sweep; its end cuts from the clipping planes (plumb, square, level), else a reference. Each must
  pass `RecognitionFidelity` (1 mm / 0.5 %) against the file's body, otherwise it stays the reference it is today. A file
  with `Lapin_Intent` is read back exactly. Archicad's `isSlanted` beams (`docs/plan-archicad.md` line 40) and the BIM
  bridge's beams take the same native beam.

### 3.6 Placement and interface (decision 3783)

See §4. One command per placement, one undo step; the beam tool works in plan as today and also on sections, elevations
and in 3D; a roof plane can be snapped to; Convert to… works on elevations and sections; Properties shows the new fields.

### 3.7 Rules kept (decision 3784)

- **Extend, never break.** Absent attributes give today's elements exactly; the level beam's and plumb column's code paths
  stay, so the existing tests pass unchanged.
- **No `IProjectUpgrade`**: nothing stored changes meaning; a project saved before opens the same (as wall lean).
- **GlobalIds**: only attributes are added; making a level beam sloped keeps its id; an import keeps the file's.
- **Large models.** A sloped beam's span and envelope stay in their `RevisionCache`s (`Members.cs:280-281`) and read columns
  through `NearReads.Candidates` (the plan box is unchanged by a slope); a leaning column's plan box grows by
  `height · tan lean`, the `ColumnReach` margin (`Members.cs:328`) widened by it for that column only. Their bodies are plain
  triangles of one material, so they merge in the 3D view (`ui/src/viewport/merged3d.ts`, `mergeable`); repeated raking
  beams of one type, length and slope are translations of one another, instance candidates. `pnpm perf:guard` before S1
  and S3 merge.
- **Commands, catalogue, Python, MCP.** New arguments regenerated into `engine/src/Platform/Lapin.Protocol/catalogue.json`
  (`node scripts/command-catalogue.mjs`, `--check` in CI), the Python easy specs (`beam(..., top_end=, insertion=)`,
  `column(..., lean=, lean_toward=)`), the MCP bridge reads the same catalogue. Commands a guest may run listed in
  `EngineDispatcher.AllowedRemote` as their level siblings are.
- **Strings** in all the languages of `ui/src/i18n` (da, de, el, es, fr, he, it, ja, lo, lt, pl, pt, pt-PT, ro, ru, sv, th,
  uk, zh, and English).
- **The user guide**: `docs/user/structure.md` and `docs/user/ro/structure.md` get a section "Sloped beams and leaning
  columns"; `rebar.md` and `analysis.md` (both languages) a paragraph each when S4 and S5 land; scenes in
  `scripts/user-docs/scenes.mjs` (§7).

## 4. Interface

### 4.1 Beam (plan)

- The **Beam** tool's bar (`ui/src/modules/structure/beamOptions.tsx`, today `Top offset`) gains **End top** (blank: the
  same as the start, a level beam) and a **Slope** readout that can be typed (% or °, the project's notation) to set the end
  from the start. Clicks as today (`ui/src/modules/structure/index.tsx:47-48`); with End top set the preview is the
  engine's sloped body.
- **Properties → Placement**: Top offset (start), Top offset (end), Slope (derived, editable), Reference line (Top / Centre
  / Bottom), Start cut, End cut (Plumb / Square / Level). Several beams selected change together.
- **Grips** in 3D and in sections: each end's height dragged, the slope shown.

### 4.2 Beam (section, elevation, 3D)

- The Beam tool on a **section or elevation**: click two points in the view's plane; the ends' plan points and heights come
  from the plane (`Views.PlaneOf`, `Views.ElevationPlaneNow`); the storey is the one under the lower end (or the active
  one when it holds both). It is the natural place for euch's portal and Victor1's attic frames.
- **Snap to a roof**: in a section, an elevation or 3D, an end snaps to a roof's underside planes (the roof's planes from
  `Lapin.Architecture/Roofs`, `RoofSolver`); with **Under the roof** on, the tool sets both ends' tops to the roof's
  underside (less an offset) at their plan points. A one-off placement in S2; a live attachment (the beam follows the roof)
  is S7.
- Snaps to column tops and to other beams' ends in 3D.

### 4.3 Column, and Convert to…

- The **Column** tool's bar gains **Lean** (°) and **Towards** (°); or a second click for the top point (shift-click: lean
  to there), converted to the two.
- **Properties → Placement**: Lean, Lean towards, Base and Top cut (Level / Square).
- **Convert to…** on a **section or elevation** (`LineworkConverters.cs:15`, today plan only): `Beams` makes each straight
  piece a beam with its two heights; `Columns` makes each piece steeper than 45° a leaning column standing on its lower
  end, its height the vertical rise (the converter's options: type, insertion, and "Plumb pieces within 1° stay plumb").
  One undo step for all, as now.

## 5. Commands (structure module)

| Command | New arguments | Notes |
|---|---|---|
| `structure.addBeam` | `topOffsetEnd`, `insertion`, `startCut`, `endCut`; or `z1`, `z2` (the reference line's heights in the model) in place of the offsets | `z1`/`z2` converted to offsets on the given storey; with `x3`/`y3` (an arc) a slope is refused. |
| `structure.addColumn` | `lean`, `leanToward`; or `topX`, `topY` (the top's plan point) | Converted to `lean`/`leanToward` from the column's height. |
| `structure.beamToPlanes` (S2) | `ids`, `targetId` (a roof, a slab, a beam), `offset` | One-off: sets each beam's two tops under the target's planes; one undo step. |
| `structure.attachBeamTop` (S7) | `ids`, `targetId`, `offset` | Live, through `IAttachable` (as `ColumnAttach`). |

Properties edits go through `element.update` as today.

## 6. Answer to the forum (after S1, and again after S3)

After S1: sloped concrete beams by their end heights, square section, plumb ends, joins, quantities, IFC. After S3: leaning
columns and euch's portal frame. The reply is drafted for the user's approval, in English.

## 7. Tests and scenes

- **Engine** (xUnit, `tests/Lapin.Engine.Tests`), for each stage: a level beam's and a plumb column's bodies byte-identical
  to now; a 6 m beam rising 1.5 m, 250×400: volume 0.25 × 0.40 × √(6² + 1.5²) less its plumb end wedges (worked out in the
  test), `Length` = 6.185 m; two raking beams meeting at a ridge with a plumb joint; a T into a sloped beam's side; a
  sloped beam stopping at a column's face; a column leaning 10° towards 90°, 3 m high: its top 0.529 m off in y, true length
  3.046 m, level ends; the portal frame (two leaning columns, a sloped beam, pad footings) analysed: nodes connected, a
  hand check of the horizontal thrust under a vertical load; IFC round trip (export, import: native, within the gate, same
  GlobalIds); a foreign sloped beam with a square end cut native, one with a roll a reference.
- **UI** (vitest): the options bar's End top and Slope fields, Properties' fields, the converter's options.
- **Scenes** (`scripts/user-docs/scenes.mjs`): `structure-sloped-beam` (S1), `structure-beam-in-section` and
  `structure-beam-under-roof` (S2), `structure-leaning-column` and `structure-portal-frame` (S3, euch's picture),
  `rebar-sloped-beam` (S4), `analysis-portal-frame` (S5), `structure-attic-frame` (S7, Victor1's attic).

## 8. Stages

Smallest useful first; each on its own branch, merged when its tests and `pnpm perf:guard` pass.

- **S1. Sloped beams by their end heights.** `topOffsetEnd`, `insertion`; the section square to the axis, plumb ends,
  plan joins unchanged; the sloped envelope; the span solver per station; quantities by true length; IFC export (Curve3D
  axis, clipped sweep, `Lapin_Intent`); the Beam tool's End top and Slope, Properties; refusals with a Problem (arc,
  taper, steel ends on a sloped beam); catalogue, Python, guide section and scene. Answers Victor1's raking beams drawn in
  plan.
- **S2. Placing in views, and end cuts.** The Beam tool on sections, elevations and 3D; snaps to roof planes and column tops;
  `structure.beamToPlanes`; grips for the end heights; `startCut`/`endCut` (square, level); Convert to… beams on sections and
  elevations; steel ends read on a sloped structure beam.
- **S3. Leaning columns.** `lean`, `leanToward`; the body, level and square ends, attached ends on a tilted axis; beams
  stopping at a leaning column's face; plan symbol and lean arrow; quantities; IFC export; the Column tool's Lean and top
  point; Convert to… columns from steep lines; the portal frame scene. Answers euch.
- **S4. Rebar on inclined hosts.** Type stirrups and main bars in the member's frame, column bars along the axis, `HostBox`
  tilt for free bars, the rebar guide page.
- **S5. Analysis.** The analytical producers' 3D points; loads on sloped bars; the portal frame checked against a hand
  calculation and a reference solver (docs/plan-fem.md's cross-checks).
- **S6. Import.** Sloped beams and leaning columns from IFC, Archicad (`isSlanted`) and the BIM bridge read natively within
  the fidelity gate.
- **S7. Roofs.** A beam's top attached live to a roof plane (`structure.attachBeamTop`, `IAttachable`); the attic frame:
  raking beams under chosen rafters and along hips and ridges, the roof framing's rafters bearing on them (docs/plan-roof-framing.md);
  the attic scene.
- **S8 (later).** A roll about the axis (a hip beam square to its roof plane: plan joins no longer exact, a 3D join solver
  needed), a plumb (sheared) section, a sloped tapered or haunched concrete beam, a sloped arc (helical) beam, a leaning
  column with a capital or finish layers.

Models (CLAUDE.md): every engine stage on Opus; UI, guide, scenes and translations on Sonnet; caller inventories (who reads
`Beams.Top`, `Columns.Spec`, `Place.Point` of a column) on Haiku.

## 9. Open questions for Ionuț

1. **End heights**: as offsets below the level above, the start's and the end's (`topOffset`, `topOffsetEnd`; proposed, today's
   meaning), or absolute heights from the beam's storey level?
2. **Section of a sloped beam**: square to the axis (proposed; a cast raking beam), or also a plumb section (the depth
   measured vertically) as a choice?
3. **Default end cut** of a sloped beam: plumb (proposed; plan joins exact, rafters' rule) or square?
4. **Lean of a column**: stored as an angle and a direction (proposed), or as the top's plan point?
5. **Where a leaning column pivots**: always its base (proposed), or also its top or middle, as walls' `leanFrom`?
6. **A column leaning more than 45°**: still IfcColumn, or should the tool offer a beam (or a steel member, a brace)?
7. **Roofs**: is a one-off snap under a roof enough at first (S2), or must the beam follow the roof live from the start?
8. **Steel**: should a sloped beam of a steel profile be sent to the steel module's member instead, keeping the structure
   module's sloped beams for concrete and timber?
9. **Victor1's attic**: a tool that makes the concrete frame under a roof (raking beams under chosen rafters, ring and ridge
   beams), or are the beam tool and the roof snap enough?
10. **Roll** about the axis (hip beams square to the roof): needed soon, or later (S8)?

## 10. S2 as built (decisions 3980–3981, 19.12.2026)

- **End cuts** (`startCut`, `endCut`: `plumb` absent, `square`, `level`; Properties' **Start cut** and **End cut**, `structure.addBeam`'s
  arguments). Each plane passes through the end's point on the beam's **reference line** (decision 3981: the plan's "a horizontal plane at
  the end's top" for the default top line, and wherever the heights were given for a centre or bottom line), so a level start is a
  bearing at the height given. Only a free end is cut: a joined end keeps the join's cut, an end stopping at a column's face stops
  there. A level end on a slope so shallow it would run more than half the run past its point is cut plumb with a Problem. A level
  beam ignores its cuts (byte-identical body). The concrete body is the footprint run on past the cut ends, clipped exactly
  (`Prism.ExtrudeClipped`, convex plumb sides); a steel profile's ends are taken off by the boolean library (its section is not
  convex). `Length` is the centre line between the two end planes (`Beams.CutShifts`), so `GrossVolume` = area × length equals the
  body for any planar cuts. The envelope that cuts walls is cut the same way. IFC: the sweep runs from the farthest point behind its
  start to the farthest beyond its end (measured on the ideal body, `Beams.IdealSloped`), clipped by the two end planes; checked
  against the body by volume and box as in S1; `Lapin_Intent` carries the cuts and Lapin reads them back.
- **Placing in views.** `structure.addBeam` takes `viewId` with `a`, `b` (the view's drawing points): through `Views.PlaneNow` they are
  the reference line's ends in the model (`z1`, `z2`); the storey is the asked one when it holds both heights (over its level, up to
  its top), else the one holding the lower end (`BeamPlacing.StoreyFor`). A plan view's points stay plan points; two points one over
  the other are refused. The Beam tool sends that on a section, an elevation or a reference plane; in 3D an end snapped off the level
  sends its height (`z1`/`z2`), an end on the level keeps the bar's offsets. The bar has **Reference line** (Top, Centre, Bottom).
  Snaps are the views' own (a section's drawn column tops and beam ends, a roof's underside lines; 3D corners, edges and faces).
- **Under a roof** (`structure.beamToPlanes {ids, targetId?, offset?}`, one step; `structure.addBeam`'s `under: "roof" | id` and
  `underOffset`, the same step as the beam; the bar's **Under the roof** with its offset). At each drawn end the body's top goes to
  the lowest face looking down over the axis point and the two corners of its width (so no edge pokes through), above the beam's
  level, less the offset; the reference line set under it by the insertion's raise of the vertical depth the new slope gives. Any
  target: a roof (its rafters and sheathing as built, uncut), a slab, another beam; without one, the lowest roof over both ends.
  Once (§9 q7): the live attachment is S7.
- **Grips**: a straight beam's two ends dragged up or down in 3D (`grips3d`) and in a section or an elevation that sees it along
  (not end-on, within 80°), each a `structure.setBeamEnds` step.
- **Convert to… → Beams** on sections, elevations and reference planes: each straight piece a beam between its ends (`z1`, `z2`) on
  the storey holding its lower end; options **Line drawn** (top, centre, bottom) and **Steepest piece made a beam** (60°); a curve
  or a steeper piece is left as drawn, said why.
- **Steel ends and holes** on a sloped structure beam: the steel module builds them along the sloped axis; a taper alone stays
  refused (S8).
- Not done in S2 (left for later): the engine's sloped ghost while drawing; a dedicated snap of the beam tool's ends to column
  centres in 3D (corners of the top face are snapped); the beam tool's own cut choices (set in Properties); Python's easy `beam()`
  takes no cuts.
- Tests: `SlopedBeamPlacingTests` (10), `SlopedBeamTests` (one changed: steel ends now built on a slope), `beamPlace.test.ts` (6).

## 11. S3 as built (decisions 4080–4081, 19.12.2026)

- **Data**: `lean` (degrees, 0–60; absent or 0 plumb, the column exactly as before), `leanToward` (degrees from +x, absolute), `baseCut`, `topCut`
  (`level` absent, `square`). `structure.addColumn` takes them, or `topX`/`topY` converted from the column's height, and now `height` (its
  own). §9 q4 and q5 as proposed: an angle and a direction, pivoting at the base.
- **Body** (`ColumnLean.cs`, `ColumnTilt`): the plumb column (today's prism over its placed section, its ends level, square or attached)
  carried by one affine map, a stretch of 1 / cos θ along the lean about the base point and a shear of tan θ per metre of height. Level
  planes stay level and planes stay planes, so every end is exact; a square end is one plane in plumb space; attached targets' triangles are
  read in plumb space (`ColumnEnds`, the attachment preview's outline mapped back). Volume = area × true length.
- **Readers**: the envelope it cuts with; a beam's span meets its level cut at the beam's centre line (the near-reads filter widened for that
  column by its own run, `ColumnLean.Reach`); faces; quantities by true length; the analytical frame's two ends on the tilted axis; IFC
  Curve3D axis (`IIfcAxes` now asked for non-path classes too) and the profile swept along the axis, clipped by its end planes; rotate and
  mirror turn `leanToward`. Plan: its level cut at its base and a lean arrow (plan items; drawings cut the body as it is).
- **Interface**: the Column tool's bar and Tool Properties, **Lean** and **Towards**; Properties shows **Lean**, **Lean towards**, **Base cut**,
  **Top cut** (the class's fields); Convert to… → Columns on sections, elevations and reference planes (each piece steeper than 45° a column
  on its lower end, as tall as its rise; **Plumb pieces within**, 1°).
- **Refused** (plumb, with a Problem): a capital or drop panel, finish layers, steel ends (S8).
- Not done in S3: the tool's second click or shift-click for the top point (the command takes `topX`/`topY`); a tilted ghost while placing;
  rebar along the axis (S4); the analysis checked on a portal frame (S5); import (S6).
- Tests: `LeaningColumnTests` (11).

## 12. S4 and S5 as built (decisions 4160–4163, 20.12.2026)

- **Type stirrups on a sloped beam** (`TypeStirrups.Sloped`): each loop square to the axis in space, its width level (`n`, the plan's
  perpendicular), its depth across the slope (`w = axis × n`); stations laid along the true length of each clear piece, the first and the
  last in by (b/2)·tan α (the loop's corner would otherwise lean past the plumb end). The stations stay plan stations along the curve;
  `Laid.Length` is the true length and `Laid.Along` (1 / cos α) turns plan stations into lengths for the label's string. A square or level
  end keeps the same inset (a few centimetres; the stirrups are not run on into the part a square or level cut adds past the plumb end).
- **A leaning column's stirrups and bars** (`TypeStirrups.Of`, `ColumnBars.Leaning`): laid by a rigid turn of the plumb column's
  offsets about the base (`ColumnTilt.Turn`, which `FrameIfcBodies.Tilted` now uses too), not by the body's stretch-and-shear map, so loops
  and bars keep their true sizes. Stirrups square to the axis along its true length, in from a level end by
  (|u·E|·a/2 + |v·E|·b/2)·tan θ, none at a square end; bars parallel to the axis from the base's level to the top's, then the lap along the
  axis (starter bars), or hooked: up to the cover under the top less what the hook rises, the hook square to the bar (a 90° L bar as before).
  "Is a column standing on it" reads the top's point on the tilted axis. The schedule takes the true lengths; BVBS unchanged.
- **HostBox tilt** (`FreeBarHosts.cs`): `Tilt` about local y; a sloped beam's `atan(rise)` along its plan direction, a leaning column's
  `−lean` with `Angle` = `leanToward`. Stored (`tilt`) only when not 0. A leaning column whose `rotation` is not a multiple of 90° from its
  `leanToward` gets a box turned to the lean, not tight round its section: the cover check reads that slightly larger box (a full 3D frame
  for such a host is left for later).
- **Analysis** (S5): no change in the producers (S1 and S3 gave the 3D points) or the solver. What was checked: a leaning column is not
  `Vertical` in `AnalyticalModel`, so its top and a beam's end meet through `JoinEnds` at the crossing of their axes (the knee on the beam's
  centre line, the column's analytical length its foot to the knee along the axis); its foot is held by its pad (`ApplySupports` reads the
  column kind). Self weight along true lengths; a plan line load goes onto a sloped bar per metre of plan (`LoadMapping.Curve`). The portal
  (`SlantedFrameAnalysisTests`): columns 40 × 40 leaning 10° in, 3 and 4 m, a beam 30 × 50 rising from 3 to 4 m; hinged so that it is
  determinate it matches the hand calculation to 1e-6; fixed, as `portal-leaning` in `SavDumpTests` and `scripts/fem-check`, it matches
  PyNite 3.3.0 to 1e-11 (displacements, reactions, end forces; run by hand on 20.12.2026, not in CI).
- **The Column tool** (S3's leftovers): the ghost while placing shows the base cut, the top cut moved by the lean and the arrow (the height
  the type's, else the active storey's, else 3 m); **Top by click** (a bar toggle instead of the plan's shift-click) makes the gesture two
  points and sends `topX`/`topY`.
- Not done: S6 (import), S7, S8; a free bar's box for a leaning column turned off its lean; the stirrups run on into a square or level end's
  extra length.
- Tests: `SlopedRebarTests` (7), `SlantedFrameAnalysisTests` (3), `beamOptions.test.ts` (2 new). Guide: rebar.md, analysis.md, structure.md
  (en, ro); scenes `rebar-sloped-beam`, `analysis-portal-frame`, `structure-leaning-column`.
