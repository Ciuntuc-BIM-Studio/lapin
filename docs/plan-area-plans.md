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
