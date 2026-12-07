# Area plans

Asked on the forum (topic 385, ferduman, 05.12.2026): area plans in Revit's sense, but smarter. Building permits are checked
against areas that are not net room areas: a gross floor area per storey to the outside face of the envelope (marking shared,
apartment and open areas within it) and a floor area ratio (FAR) area, the gross less what the code exempts (stairs, lift and
service shafts, shelters, plant rooms, some basement uses), the exempt total itself capped at a share of the FAR area, voids
counted in some cases and not in others. The two sets overlap on the same storey and neither follows the rooms. Decision 1192.

## What existed

- **Rooms** (`IfcSpace`, docs/rooms.md): found from the walls round a click (`RoomBounds`, `FreeSpace`) or drawn, measured to
  the wall faces and to the finishes (`Qto_SpaceBaseQuantities`), stamped, scheduled (`RoomSchedule`), exported as IfcSpace
  SPACE aggregated into the storey. One outline per room: a room cannot be measured to two faces at once.
- **Room colour schemes** (`ColorSchemes`): fills by a room field per plan view (`colorScheme`), a `LEGEND` annotation.
- **Schedules**: `IScheduleSource` tables (rooms, takeoffs, field schedules), formulas `{= …}` and `Expr` (decision 550).
- **Apartment types** (docs/plan-units.md): components holding rooms; a room's `department` and own parameters.
- **Area rounding** (decision 471): one rule (`AreaRounding`) every shown area follows.
- **IFC**: `IfcSpaceTypeEnum` (IFC4) has SPACE, PARKING, **GFA** (gross floor area), INTERNAL, EXTERNAL, USERDEFINED;
  `IfcZone` groups spaces (`IfcRelAssignsToGroup`); Revit exports areas as IfcSpace and area schemes as zones.

Nothing for areas independent of rooms, so stage 1 below is new.

## The model (stage 1, built)

- **Area schemes** on the project (`areaSchemes`; until one is changed the defaults): `{id, name, gross, tag, types, checks}`.
  Defaults: **Gross floor area** (`gross`: Gross and Shared counted, Open excluded; IFC GFA) and **FAR area** (`far`:
  Counted; Exempt: stair, lift shaft, service shaft, plant room, shelter; Void excluded; the check `exempt <= 0.3 * counted`).
- **Area types** per scheme: `{name, category, color, hatch, hatchScale, hatchColor}`, `category` counted, exempt or excluded.
- **Areas**: class `LapinArea` (kind annotation: not built, not costed, not clashed, not in 3D), contained in their storey,
  `scheme`, `areaType`, `number`, name (its type's until named). Outline: drawn (`contour`, `auto: false`) or **from walls**
  (`auto: true`, `seed`, `face`: outside / centre / inside, optional `walls`), found again whenever the walls change
  (`AreaPlans.FromWalls`, through a `RevisionCache`, so the views and quantities follow) and stored as `contour` for when the
  walls go (then it says so, its tag red):
  - *outside*: the smallest loop round the walls' material holding the point (the storey's room bounds, or the walls named);
  - *inside*: the free space round the point between the outer walls only (those reaching that outer loop, or the walls
    named), so partitions do not split it;
  - *centre*: the same between each outer wall's outer half (centreline to the face away from the inside), each run past
    its ends by its thickness so the halves close at any join. Curved walls count whole there (a limit of stage 1).
- **Area plans**: plan views with `areaScheme` (`createAreaPlan`; or set in a plan's properties). They draw that scheme's
  areas of their storey: a fill by type under the model, a boundary line (`AREA-BOUNDARY`), a tag (the scheme's template,
  `{name}|{area}` by default, with `{number}`, `{areaType}`, `{category}`, `{perimeter}`, `{scheme}`, formulas). Rooms are
  left out of an area plan unless it says `areaShowRooms`. Other plans draw no areas. Areas of several schemes overlap freely.
- **Area legend**: an `IfcAnnotation` `AREALEGEND` on an area plan: the types used with swatches and totals, the counted,
  exempt (with its share of counted) and excluded totals, and each check ✓ or ✗.
- **Area schedule**: schedule source `areas` (`createSchedule {kind: "areas", areaScheme}`): rows by storey and type, each
  storey's total, totals per type and per category, the exempt share, the checks (OK / NOT MET); names, numbers and types
  typed in it go into the areas. Areas rounded as rooms are (decision 471).
- **Checks** (built with stage 1): formulas of `counted`, `exempt`, `excluded` (`void`) and `total` (`Expr`), refused
  when they do not read; since stage 2 they read every name below.
- **IFC**: each area an IfcSpace aggregated into its storey, GFA for a scheme marked gross, USERDEFINED otherwise, ObjectType
  its type, Name its number (else its name), LongName its name; Pset_SpaceCommon (Reference, IsExternal),
  Qto_SpaceBaseQuantities (GrossFloorArea, NetFloorArea, GrossPerimeter) and Lapin's own set `Lapin_Area` (AreaScheme,
  AreaType, AreaCategory; never a `Pset_` name). Each scheme an IfcZone (ObjectType `AreaScheme`) grouping its areas, its
  GlobalId derived from the project and the scheme; an area's GlobalId is its id, so both stay the same from export to export.
- Commands (`architecture.*`, each one undo step): `createAreaScheme`, `updateAreaScheme`, `setAreaType` (rename: its areas
  follow), `deleteAreaScheme` (its areas go, its plans become ordinary plans), `createAreaPlan`, `addArea`, `updateArea`,
  `addAreaLegend`; query `areaSchemes`.
- Interface: Architecture → Area (`AA`, its bar: Outside face / Centreline / Inside face), Area by outline, Area schemes,
  Area legend; the area's and the plan's property sections; grips (the point, the drawn corners, a moved tag).
- Tests: `AreaPlanTests` (faces, following walls, refusals, overlap and plans, legend, schedule and checks, rename and
  undo, delete, IFC).

## Stage 2: site, coefficients, cap, totals and targets (built, decision 1205)

Answered by ferduman (forum topic 385, post 4, 06.12.2026): *don't hard-code either one; the scheme's formulas decide.*
These rules differ by country, by municipality and sometimes by plan note. Each scheme defines its own totals as formulas over
the area types and statuses; the base of any cap is whatever the check formula says. His real case (Turkey), which the generic
model must be able to express: some areas count toward FAR; some (balconies, shafts, gallery voids) are exempt, but only up to
a pool of 0.30 × the *permitted* FAR area, anything above the pool counting toward FAR (overflow); some (certain basement
uses) are in neither. Three statuses, a cap on one of them, an overflow rule. He also asked for site-based targets on the
scheme, there from the first day of a project, before any plan exists, and usable in reports for the client and municipality.

- **Three statuses** were there from stage 1 (counted, exempt, excluded); nothing about them is fixed but their names.
- **Scheme fields** (all optional, kept in the project's `areaSchemes`; older projects simply lack them, so no upgrade):
  `site {area?, parcel?}` (an area typed, or a terrain's parcel by id or `auto`, followed when the parcel changes),
  `coefficients [{name, label, value}]`, `cap {category, formula}` (the pool on one status), `totals [{name, label,
  formula}]`, `targets [{name, label, allowed, used}]`. Commands: `updateAreaScheme` takes each (null clears it);
  `createAreaScheme {preset}`; `setAreaType {footprint}`. Each one undo step.
- **Names a formula reads** (`Expr`, plain or `{= …}`), worked out on every ask, never stored: `counted`, `exempt`,
  `excluded` (`void`), `total`, `areas`; `type.<Name>` (a type's total, its name's letters and digits, `_` for the rest:
  `type.Exempt_stair`); `site`; `footprint`; each coefficient, total and target by its name (a target: its allowed;
  `name.used`, `name.remaining`); with a cap `pool`, `overflow` (= max(0, capped status − pool)) and `within`
  (= min(capped status, pool)). A formula that does not read, names something unknown or goes round in a circle is refused
  with its name; a coefficient, total or target cannot take a reserved name.
- **Footprint** (the site coverage ratio, TAKS / POT): the areas of the types marked *footprint* (any scheme), else the
  outline round the walls' and columns' material on the ground storey (the lowest at or above ±0.00), each outer loop once.
- **Targets**: allowed, used, remaining (allowed − used), OK while used ≤ allowed. A target that is a floor (a minimum
  green area) is written as a check for now.
- **Preset** (indicative, the norms are the user's): *FAR with an exempt pool (Turkey, indicative)*: types Counted, Exempt:
  balcony / shaft / gallery void / stair, Excluded: basement use; coefficients `maxFar` 1.5, `exemptCap` 0.30,
  `maxCoverage` 0.40; cap on exempt `exemptCap * farArea`; total `far = counted + overflow`; targets `farArea` (allowed
  `maxFar * site`, used `far`), `exemptPool` (`pool`, `within`), `footprintArea` (`maxCoverage * site`, `footprint`).
- **Shown**: the Area schemes dialog (Site and targets: site typed or parcel, footprint, coefficients, cap with pool and
  overflow, totals, targets with ✓/✗ and what is left; a Footprint column on the types; From a preset…); the area schedule
  (rows Site area, Footprint, Coefficient, Pool, Overflow, Total, Target; columns Allowed, Remaining, Status when a scheme has
  targets); the area legend (site, pool, totals, each target; the checks and targets are the whole building's, said so when
  the scheme has areas on other storeys). The schedule's and legend's checks are now the building's on every plan.
- **IFC**: the scheme's IfcZone carries `Lapin_AreaScheme` (SiteArea, Footprint, the coefficients, Pool, Overflow, the
  totals, `<target>.Allowed/.Used/.Remaining/.Status`, `Check: <name>`), and is written even with no area yet.
- Tests: `AreaTargetTests` (the Turkish rule with its overflow, targets before any area from a typed site and from a parcel
  followed, checks reading targets, the footprint from walls and from footprint areas, refusals and undo, legend and IFC).

## Walls measured by role, building groups and adjustments (R1, R3, R4 built, decision 1570; proposed in decision 1567)

Asked by Leo9idas (forum topic 385, post 6, 07.12.2026, *"Area plans: first feedback"*): the base is right; his points are
about walls, several buildings and special cases. *"The wall role fixes the geometry, the area group fixes the schedules and
totals, and the adjustment layer handles special cases."* Stages R1–R4 below; they sit beside the stages left (next
section), which keep their numbers.

### What is there today, against his points

- **The face is the area's**, chosen once (`face`: outside / centre / inside, `AreaPlans.FromWalls`); every outer wall of
  the area is measured the same way. Real regulations work per wall: façades to the outside face, party or property walls
  to the centreline, interior walls ignored, fences and retaining walls closing nothing.
- **Which walls count**: every `IfcWall` and `IfcCurtainWall` of the storey (`AreaPlans.Bounding`); *outside* takes the
  smallest loop round all their material holding the point, so a fence or garden wall touching two buildings can merge them
  into one enclosure. Interior walls already do not split an *inside* or *centre* area (only the walls reaching the outer
  loop count). A list of walls (`walls`) can be given to `addArea` / `updateArea` (the command, Python, MCP), which answers
  his second question (*"Is there a way today to exclude a wall from the outline search?"*): yes, by naming the walls
  that count, but not from the interface, and not by excluding one.
- **Several buildings**: the site, coefficients, totals and targets are the **scheme's, for the whole site** (stage 2):
  `counted`, `exempt`… sum every area of the scheme on every storey; the footprint is every outer loop of the ground
  storey's walls and columns added together (or the areas of the types marked footprint). Nothing is per building. That is
  the answer to his first question.
- **Manual edits**: an area is either found from the walls (`auto: true`, not editable but by its point and face) or drawn
  (`contour`); nothing between. A found area whose walls go keeps its last outline and its tag turns red.
- **Wall data there already**: `Pset_WallCommon.IsExternal` (a property the user sets), the wall's PredefinedType
  (`RETAININGWALL`, `PARAPET`…), IfcRailing `FENCE`; the parcel (`Site → Parcel`, `AreaSite.Parcel`).

### His points mapped

| # | Leo9idas | Stage |
|---|---|---|
| 1a | Each wall has a **role**: external, internal, party/boundary, site | R1 |
| 1b | The **scheme maps role → measuring face**: the wall holds the fact, the scheme the rule | R1 |
| 1c | A **per-wall override**, defaulting to *automatic from role* | R1 (the role on the wall), R2 (the face for one area) |
| 1d | **Site walls never close an area** (a fence between two buildings) | R1 |
| 1e | **Measure to the property line** from the parcel, not a fixed half-thickness | R2 |
| 2 | A **Group** on each area (Building 1, Garage, phase…), filled from the enclosure, names in the scheme; schedules Group → level → type with subtotals and a site total; formulas `Building_1.counted`; the group in `Lapin_Area` | R3 |
| 3 | **Adjustments** over the automatic outline: regions added (a cantilever) or subtracted (a void, a shaft); final = automatic + adjustments; *Reset to automatic*; tags and schedules show automatic, adjustment and final; flagged when the walls change under one | R4 |
| Q1 | Footprint, coverage and targets with two buildings | Answered above (site-wide today); per group in R3 |
| Q2 | Excluding a wall from the outline search | Answered above (`walls` by command); R1 gives *Role: site* or *Ignored by areas* on the wall |

### Design

- **Wall role** (R1), `areaRole` on a wall and on its type: `auto` (default) | `external` | `internal` | `party` | `site`.
  The instance's wins over the type's (a party-wall type, a fence type). `auto` is **derived on every ask, never stored**:
  `site` for a wall whose PredefinedType is RETAININGWALL or PARAPET, or which stands outside every enclosure of the storey
  (it reaches no loop that holds a floor or a room); `party` for a wall lying along the parcel's boundary (its face within
  its thickness of a parcel edge, when a parcel exists); `external` for a wall reaching the outer loop of the material
  (today's *envelope*), or whose `IsExternal` is true; `internal` otherwise. Shown on the wall's properties as *Area role:
  Automatic (external)*, so the derived one is never hidden.
- **The scheme's rule** (R1), `faces {external, party, internal, site}` on the area scheme: defaults `external: outside`,
  `party: centre`, `internal: ignore`, `site: ignore` (the gross scheme) and the same for FAR; values `outside`, `centre`,
  `inside`, `core-centre`, `core-face` (open question 2 of the stage-1 list), `property-line` (R2) and `ignore`. An `ignore`d
  wall is taken out **before** the loops are found, so it closes nothing and merges nothing (1d). The area's own `face`
  stays and becomes *By the scheme* (`face: "scheme"`, the default for new areas); an area made before keeps its face as it
  was (no upgrade: the old value is read as it always was).
- **The outline from per-wall faces** (R1): `FromWalls` already builds each wall's outer half for the centreline. It becomes
  one rule: each envelope wall contributes the band from its **measuring line** to its outside (outside face: the whole
  print; centreline: the outer half; inside face: nothing; core face / core centre: from that line; property line: up to the
  parcel's edge), each run past its ends by its thickness as today, and the area is the free space round the point among
  those bands. The three present faces give exactly today's outlines (the tests stay).
- **Per-wall override for one area** (R2): `wallFaces {wallId: face}` on an area, set in its properties (*Walls…* lists the
  walls bounding it with their role and face, each changeable) and by command. It replaces the scheme's face for that wall
  only. The same list offers *Not bounding* for one wall (Q2 from the interface).
- **Property line** (R2): for a `party` wall measured `property-line`, the boundary is the parcel's edge nearest the wall
  (within its thickness + 0.05 m), clipped to the wall's run; with no parcel or no edge near, the centreline, and the area's
  tag and the schedule say *property line not found: centreline used*.
- **Groups** (R3): `group` on an area; the scheme's `groups [{name, label}]`. When an area has none, it is **derived**: the
  enclosure (the ground storey's outer loop of material, then the same loop on every storey above by plan position) holding
  the area's point gives *Building 1*, *Building 2*… ordered west to east, renamed in the scheme by its seed; typed on the
  area, it is the area's own. Formulas read `<group>.counted`, `<group>.footprint`, `<group>.type.<Name>`… beside the site's;
  targets take an optional `group` (a max footprint per building). Schedules: rows Group → storey → type, a subtotal per
  group, the site total; the legend the same. IFC: `Lapin_Area.Group`; each group an IfcZone inside the scheme's zone
  (`IfcRelAssignsToGroup`), its GlobalId derived from the scheme and the group's name.
- **Adjustments** (R4): on a found area, `adjust [{op: add | subtract, contour}]`, regions drawn in the area plan (*Add to
  area*, *Subtract from area* on its bar; a region snapped to edges and walls). Final outline = automatic ∪ adds ∖ subtracts,
  worked out on every ask. *Reset to automatic* drops them. The tag's template gets `{areaAuto}`, `{areaAdjust}` (signed) and
  `{adjusted}`; the schedule columns *Automatic*, *Adjustment*, *Final* and an *Adjusted* mark, so a manual figure never
  looks automatic; checks and targets use the final. A region that no longer touches the automatic outline (the walls moved)
  is kept, and the area flagged as the tag already is when its walls go. This also covers stage 4's holes (courtyards,
  voids) for found areas; drawn holes on drawn areas stay stage 4's.

### Stages

| Stage | What | Test |
|---|---|---|
| **R1** | `areaRole` on walls and types (auto derived), the scheme's `faces`, the outline from per-wall faces, `ignore` before the loops, *By the scheme* face on areas; the wall's *Area role* field; the scheme dialog's *Walls by role* table | a building with façades (outside) and a party wall (centre): the area's outline along each; a fence touching two buildings: two areas, not one; the three old faces give today's outlines |
| **R2** | `property-line` from the parcel; an area's own `wallFaces` and *Not bounding*; the *Walls…* list in its properties | a party wall 0.3 m thick 0.1 m off the plot line: the area stops on the line; no parcel: centreline and the warning |
| **R3** | Groups: derived from enclosures, named in the scheme, typed on areas; formulas and targets per group; schedules and legend grouped; IFC zones per group | two buildings on one site: footprints and FAR per building and for the site; `Building_1.footprint <= 300` as a target |
| **R4** | Adjustments: add / subtract regions, *Reset to automatic*, automatic / adjustment / final in tags and schedules, flagged when the walls move under them | a cantilever added (+12 m²), a shaft subtracted (−2.4 m²): final, the schedule's three columns, undo |

### Built (stage 3, decision 1570)

- **R1** (`AreaRoles.cs`): `areaRole` on a wall and on its type (choice auto / external / internal / party / site; the instance's
  over the type's); the automatic one worked out on every ask, never stored (`RoleOf`, query `architecture.wallAreaRole`):
  IsExternal true (a parameter, or the set an imported file gave it) → external; PredefinedType RETAININGWALL / PARAPET, or
  open ground on both sides (neither side in a space closed by walls, `Freestanding`) → site; along a parcel's edge
  (parallel, its axis within its thickness + 5 cm of the edge) → party; reaching the outer edge of the storey's walls →
  external; else internal. The scheme's `faces {external, party, internal, site}` (values outside / centre / inside /
  ignore; default outside, centre, ignore, ignore). An area's face `scheme` (*By wall role* on the tool's bar and in its
  properties) finds its outline by `ByRoles`: walls whose role maps to ignore are taken out first, the envelope is what
  reaches the outer edge of the rest, each envelope wall contributes a band from its measuring line outwards (its thickness
  beyond its outer face, run past its ends by its thickness) and the area is the free space round the point among the bands;
  all outside gives the outer edge itself, all inside the inner free space. A wall whose role is set to `site` (on it or its
  type) is left out of every search, the three old faces included, so a wall can be excluded from the interface. The old
  faces are unchanged otherwise and stay the default for new areas. Limits: a curved or non-four-cornered wall counts whole
  (its inside face) in a mixed outline; the automatic role is not shown on the type; `areaRole` rides in Lapin_Intent like
  any attribute and is never written into an imported IFC file.
- **R3** (`AreaGroups.cs`): `group` on an area (typed, its own; empty: derived); the scheme's `groups [{name, label, at?}]`
  (`at` names the enclosure under the point). Enclosures: the ground storey's top-level outer loops of walls and columns,
  west to east, *Building 1…N*; an area's group is the enclosure holding its seed (or the middle of its outline), else one
  its outline overlaps, else none. Every evaluation works out each group's counted / exempt / excluded / total / areas /
  footprint (its footprint-type areas, else its enclosures' outlines) and per-type totals; formulas read
  `Group.counted`, `Group.footprint`, `Group.type.Name` (a group name's letters and digits, `Building_1`); a numbered
  building not there yet reads 0; a group named like a coefficient, total, target or reserved word is refused. Grouped (two
  groups or more, or groups named): the schedule gets a Group column (Group → storey → type, *Group total*, its statuses
  and footprint, then *Site* totals) and its Group cells write the area's group; the legend a line per group; IFC
  `Lapin_Area.Group`, an IfcZone per group (ObjectType `AreaGroup`) assigned to the scheme's zone, and the groups' totals in
  `Lapin_AreaScheme`. One building: everything as before. Site FAR, coverage and targets stay the site's.
- **R4** (`AreaAdjust.cs`): `adjust [{op: add | subtract, contour}]` on any area (found or drawn); commands
  `architecture.adjustArea {id, op, points}` (refused when the region misses the area or leaves nothing) and
  `architecture.resetArea {id}`, each one undo step; tools *Add to area* and *Subtract from area* (a polygon over the
  selected area). Final = (automatic ∪ adds) ∖ subtracts by `FreeSpace` (a region inside becomes an island, the largest
  piece is kept), worked out on every ask (`ShapeOf`); quantities, totals, checks, targets, footprint and IFC use the final.
  The plan draws the regions dashed (green added, red taken out); the tag adds *adjusted: automatic ±adjustment* unless the
  scheme's tag uses `{areaAuto}`, `{areaAdjust}` or `{adjusted}`; the schedule adds *Automatic* and *Adjustment* columns
  when an area is adjusted; the legend counts the adjusted areas. A region that no longer touches the automatic outline
  (the walls moved) flags the area: red boundary and tag, a diagnostic, *(check)* in the schedule.
- Interface: the area's properties (Group, Adjustments with automatic + adjustment = final and Reset to automatic), the
  wall's *Area role* section (*Automatic (external)*, *From its type (…)*), the Area schemes dialog's *Walls by role* and
  *Groups* (each building renamed, groups of one's own with their totals). Tests `AreaStage3Tests`, `areaAdjust.test.ts`.

### Next (R2): the property line and one area's own faces

Not built: `property-line` as a face (the party wall measured to the parcel's edge rather than its centreline), an area's own
`wallFaces {wallId: face}` and *Not bounding* for one wall on one area, the *Walls…* list in its properties. Questions:

1. *Property line with no parcel edge near the wall?* Recommended: the centreline, and the tag and schedule say so.
2. *A party wall straddling the line unevenly at its ends (a skewed plot)?* Recommended: the parcel edge clipped to the
   wall's run, the band between the edge and the wall's outer face.
3. *Should the per-area exceptions survive a wall replaced (a new id)?* Recommended: no; the area is flagged as when an
   adjustment misses it.

Guide: docs/user/rooms.md (or the area plans page, wherever stages 1 and 2 put it) and ro: *Walls by role*, *Groups*,
*Adjusting an area*; the `area-plans` scene in scripts/user-docs/scenes.mjs takes a second building and a fence (R1, R3)
and a subtracted shaft (R4).

### Open questions, with recommended answers

1. *The automatic role: derived from geometry, from `IsExternal`, or both?* Recommended: both, `IsExternal` set by the user
   winning over geometry, the type's role over both, the instance's over all; the derived value always shown.
2. *Is the override on the wall (one fact for every scheme) or on the area (one scheme's exception)?* Recommended: **both**,
   as he suggests: the role on the wall (a fact), the face for one wall on one area (a scheme's exception, R2).
3. *Groups derived from enclosures, or from several IfcBuilding?* Recommended: enclosures now (Lapin keeps one building per
   project); if several buildings come one day, the IfcBuilding wins.
4. *Should a group be a phase as well (he names phases)?* Recommended: a group is any name the user gives; phases stay the
   phases module's, and a schedule filter by phase can come with it. Question to Leo9idas in the reply.
5. *Adjustment regions in the area plan only, or a separate layer view?* Recommended: drawn in the area plan, shown in a
   distinct hatch on the area's fill (a *Show adjustments* toggle on the view), no separate view.
6. *Should FAR and coverage be per building by default?* Recommended: no, site-wide (as codes usually are, and as he says);
   per group only in targets that name a group.

## Stages left

2. **Rules generating areas (better than Revit).** Per scheme, user rules of the form *rooms where `{formula}` → area of
   type T*, read on every ask (never stored): by room name or function (`function == "Stair"` → Exempt: stair), storey
   (`storey.elevation < 0` → basement uses), apartment (`room.department`, a unit instance's name, docs/plan-units.md), and
   by the room's own parameters. An area made by a rule follows its room's outline (gross or to the walls' centreline)
   and keeps a GlobalId keyed by rule and room. Overrides per area win over the rule.
3. **Area values on areas**: own parameters (`params`, formulas) shown in the schedule; a per-type factor (balconies
   counted 50 %) in the totals; caps per storey as well as for the building.
4. **Courtyards and voids inside a gross area**: inner loops of the walls as holes; an area's own holes drawn.
5. **Area boundary lines** of one's own (as room separation lines) bounding areas from walls in open plans.
6. **Area plans on sheets with a key**: the legend's totals and checks as a table on a sheet; DXF layers per type.
7. **IFC import** of IfcSpace GFA / zoned spaces back into areas (today they come in as rooms).

## Open questions, with recommended answers

1. *Should "Exempt" areas be subtracted inside the gross area automatically?* **Answered by ferduman 06.12.2026: formulas,
   nothing hard-coded.** The scheme decides with its own totals (stage 2); schemes stay independent.
2. *Should the FAR area's centreline follow the core's centre rather than the full wall's?* Recommended: the full wall's
   centreline now (Revit's "wall centerline"); add "core centre" and "core face" as further faces if permits ask for them.
3. *The 30 % cap: against the counted area or the gross area?* **Answered by ferduman 06.12.2026: formulas, nothing
   hard-coded**: the base is whatever the cap or check formula says (`exempt <= 0.3 * counted`, a cap `exemptCap * farArea`).
4. *Should a check be per storey as well as per building?* Recommended: per building in stage 1; stage 3 adds `storey`
   checks (each storey's totals) when a code asks for it.
5. *Should rooms show in area plans?* Recommended: no by default (Revit's habit, and the plan reads better); `areaShowRooms`
   on the view puts them back; a property toggle in the interface in a later stage.
6. *Default scheme and type names in Romanian projects?* Recommended: the defaults stay English (they are data, not
   interface); a Romanian template renames them (Arie construită desfășurată / Arie CUT), as local notation is the user's.
7. *Targets that are minimums (a green area at least 30 % of the site)?* Recommended: a check today (`green >= 0.3 * site`);
   a target kind "at least" if users ask, remaining then read the other way.
8. *Should the site come from the IfcSite or a cadastral import as well as from a parcel?* Recommended: the parcel and a typed
   area now; a cadastral parcel imported becomes a parcel, so it follows.
9. *Per-storey targets (a basement cap)?* Recommended: with stage 3's per-storey checks (`storey.counted`).
