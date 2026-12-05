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
- **Checks** (stage 2, built with stage 1): formulas of `counted`, `exempt`, `excluded` (`void`) and `total` (`Expr`), refused
  when they do not read.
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

1. *Should "Exempt" areas be subtracted inside the gross area automatically?* Recommended: no; schemes stay independent, as
   asked. A FAR scheme gets its counted area drawn (or, stage 2, generated by rules) on its own.
2. *Should the FAR area's centreline follow the core's centre rather than the full wall's?* Recommended: the full wall's
   centreline now (Revit's "wall centerline"); add "core centre" and "core face" as further faces if permits ask for them.
3. *The 30 % cap: against the counted area or the gross area?* Recommended: the formula decides; the default reads
   `exempt <= 0.3 * counted` as the forum post says ("the exempt total capped at a percentage of the FAR area"). Users write
   `exempt <= 0.3 * total` where their code says so.
4. *Should a check be per storey as well as per building?* Recommended: per building in stage 1; stage 3 adds `storey`
   checks (each storey's totals) when a code asks for it.
5. *Should rooms show in area plans?* Recommended: no by default (Revit's habit, and the plan reads better); `areaShowRooms`
   on the view puts them back; a property toggle in the interface in a later stage.
6. *Default scheme and type names in Romanian projects?* Recommended: the defaults stay English (they are data, not
   interface); a Romanian template renames them (Arie construită desfășurată / Arie CUT), as local notation is the user's.
