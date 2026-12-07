# Curtain walls attached to roofs: plan

Asked on the forum, topic 332: *"Will there be an option to attach the top of curtain walls to the roof?"*

**Status: designed 02.12.2026; C1, C3 and the parts of C2 that keep every key (the host wall's cut under the boundary, quantities) built 07.12.2026 (decisions 1494–1495) with the recommended answers to questions 1–4 (open to Ionuț's change). C2's stable bend keys and their `IProjectUpgrade` built 07.12.2026 (decisions 1556–1557, question 6 agreed by Ionuț), with the existing GlobalIds kept rather than changed once: the upgrade records each renamed piece's former label (`idLabels`) and the IFC export derives its GlobalId from it. Not done: the snapped profile capped by the true one, C4–C6. Quantities read the roofs only (no services there), not other bodies; the attach messages still say "wall(s)".** This is stage A9 of docs/plan-attach-to.md ("curtain walls following `WallTops.Profile` live", 1.5 days there). The estimate there covered only the profile. This plan also covers what the grid, the keys, the host-wall cut and the tools need.

## What exists today

- **Walls.**
  - `architecture.attachToRoof` / `detachFromRoof` (`ArchitectureModule.cs` ~1508) write `roofTop` (`auto` | `attach` | `none`) and `roofIds`, and refuse anything but `IfcWall` (`Spatial.Require(…, IfcClass.Wall)`).
  - `WallTops.Profile(wall, RoofTop.WallAxis, m, services)` derives the top on every ask (it is never stored). It is a polyline `(u along the axis, v over the base)`:
    - Lapin roofs come in by their solved planes (`RoofTop.Profile`, cached per roof and revision).
    - Any other body named (a Studio solid, a slab, a beam, an imported element) comes in by its underside (`BodySampler.Underside` along the axis).
    - A wall's own `topProfile` is merged in, and the lower wins.
    - A recognised IFC wall is capped at its file height.
  - `WallAttach : IAttachable` makes `element.attachTo {end: top}` write the same attributes. `AttachedLinks` (deletion follower) takes deleted targets out of `roofIds`. `WallTops.Problem` reports targets that are gone and attachment cycles.
  - Walls have no bottom attach yet (A8).
- **Curtain walls** (`CurtainWalls.cs`, `CurtainCells.cs`).
  - The boundary is `topProfile` (report #127, `setCurtainWallProfile`, stored, drawn in elevation; `height` is set to its highest point). `ProfileOf` reads it, clamped to the length and at least 0.05 m over the base.
  - `Layout(spec, length, height, top)` → `Profiled` already does the geometry a roof needs:
    - The grid along gains a line where the profile bends. A bend within 1.5 mullion widths of a grid line is snapped onto it.
    - Each bay keeps the transoms that fit under its lowest top (less the head member and 50 mm).
    - The panel above the last kept transom is clipped to the slope (`panel:i:top`, an `Outline` polygon).
    - A sloped head member (`transom:i:top`) follows the slope.
    - Mullions rise to the boundary, cut along it, with an apex or valley over a mullion followed.
    - Steps work.
    - It works on arcs too, with U along the arc (`CurtainWallProfileTests`, 4 tests).
  - Curtain walls have no `roofTop`: they never follow a roof.
  - `Envelope` (what a curtain wall cuts out of a host wall) is a box up to `height` that ignores the profile.
  - Quantities take the profile (gross side area under it, height at its highest point).
  - IFC: one part per member and panel, written as IfcMember and IfcPlate aggregated by the IfcCurtainWall. Each part's GlobalId is derived from the wall's id and the piece key (`Gid(e.Id, key)`: `mullion:3`, `transom:2:1`, `panel:2:top`). Per-cell panel types (`panelTypes`), per-member styles and the cell a curtain-wall door sits in (`cell`) are all **stored by those keys**.
- **UI.** `attachRoof` / `detachRoof` in `ui/src/modules/architecture/index.tsx` (~481) filter the selection to `IfcWall`.

## Design

### One profile, derived

- Curtain walls get the walls' attributes: `roofTop` and `roofIds`. **A missing `roofTop` means `none` for a curtain wall** (`auto` for a wall). Every existing curtain wall stays exactly as it is, and only an explicit attach changes one. Question 1 asks whether new curtain walls should default to `auto` like walls.
- `CurtainWalls.ProfileOf(m, w, services)` becomes the one place the boundary comes from, the way `WallTops.Profile` is for walls:
  - attached roofs and bodies, read through the same `WallTops.Profile` (generalised to take an element and its axis, not only an `IfcWall`);
  - merged with the curtain wall's own `topProfile`, the lower winning (as for walls);
  - nothing when neither exists.
  
  **Derived on every ask, never stored** (standing principle). `topProfile` stays the user's own drawn boundary, and attaching never writes it.
- A per-wall revision cache (as `RoofTop.ShapeOf`'s): the layout is asked for by the geometry, the quantities, `curtainMembers`, the cells dialog and doors, so the roof is not sampled five times per rebuild.
- **The height.** `height` stays the curtain wall's own (drawn) height. Attached, the wall rises to the underside and is cut by it, both ways, with no gap (as walls do; `Refuse` refuses an offset or a trim-only mode the same way). The built height is the profile's highest point.
- **Across the depth.** Walls take their top along the axis, level across their thickness. A curtain wall's mullions are often 150–250 mm deep. Under a slope running across the wall (an eave parallel to it), the underside differs from front to back by `depth·tanα` (200 mm at 45°). So the curtain wall's profile is sampled **along both faces of its deepest member and the lower is taken**: nothing goes through the roof, and the small wedge above is the flashing detail. A true 3D cut of each member by the roof's underside is optional stage C6. Question 4.
- **Snapping under a roof.** `Profiled` moves a bend within 1.5 mullion widths onto a grid line. With a stored profile that is harmless. Under a roof, moving a ridge sideways lifts one slope above the roof's underside. Attached, the snapped profile is used for the grid but every piece is cut to **min(snapped, true)**: the head members stay under the roof, with a short flat at the mullion.

### The grid under a roof

Most of the grid work is already done by `Profiled`. What attach adds:

- **Several slopes over one curtain wall** (a hip end, a valley, a dormer cheek, two roofs): the sampler's polyline has several bends. Each becomes a grid line (or is snapped), apexes and valleys over mullions are followed, and steps (a roof edge over the wall) are handled as in `topProfile`. Nothing new: the tests prove it with a hip roof and a valley.
- **Cells partly above the roof:** a transom that would not fit under the lowest top of its bay is dropped, and the panel below grows up to the slope (today's rule). A cell wholly above the roof does not exist.
- **Doors in cells** (`CurtainCells`): a door whose cell is no longer in the grid keeps today's problem ("Its cell is no longer in the curtain wall's grid"). The door is kept, never deleted.
- **A roof lower than the base**, or under the 50 mm minimum, at some stretch: the profile is clamped at 0.05 m (`ProfileOf`'s rule) and a problem names the stretch ("the roof comes down to the curtain wall's base between u = … and …"). The curtain wall is not shortened.
- **The grid up.** `Layout` lays the grid up over the built height. Under a live roof in `count` mode, raising the ridge would move every transom, including the one at the door head. Recommended: the grid up is laid over the curtain wall's **own** `height`, and above it lines continue at the same spacing up to the highest point. In `spacing` and `max` modes this gives exactly what it does today. Question 2.

### Stable keys and GlobalIds

Today a bend line takes an index among the grid lines, so every bay after it is renumbered (`panel:3:1` becomes `panel:4:1`). With a stored profile that rarely happens. With a live roof it happens whenever the roof moves. Then the GlobalIds of the IfcMember and IfcPlate parts change (standing principle: what is regenerated keeps its ids), and stored panel types, member styles and door cells silently move to another bay.

- **Recommended:** the type's grid lines keep their index (0 … n, counted without bend lines). A bend line between lines i and i+1 is keyed `i.1` (`i.2` for a second one), and the bay right of it is `i.1`: `mullion:3.1`, `panel:3.1:0`, `transom:3.1:top`. Keys left of a bend never change. A bend that moves within its bay keeps its key. A bend that snaps onto a line or vanishes takes its pieces with it, and their stored overrides then show today's "no longer in the grid" problem.
- An `IProjectUpgrade` rewrites the stored keys (`panelTypes`, member styles, doors' `cell`) of the curtain walls that already have a `topProfile` with an inserted line. Their exported GlobalIds change once, at this upgrade, and are stable from then on. It is the only stored change.

### Bases

- Walls have no bottom attach yet (plan-attach-to A8). The curtain wall's bottom follows when A8 is done, with the same contract (`IAttachable.Ends` adds `bottom`). The grid's first transom and the bottom cells are then clipped the same way from below. Not in this plan's first stages (C5). Question 5.

### The commands and tools

- `architecture.attachToRoof` and `detachFromRoof` accept `IfcCurtainWall` as well as `IfcWall`, with the same messages, `roofIds`, `GoneKey` and modes. `detachFromRoof {mode: auto}` is refused for a curtain wall while its default is `none` (question 1).
- **`CurtainWallAttach : IAttachable`** (top only):
  - `element.attachTo`, `element.detach` and the attachments panel work as for walls.
  - `Result` returns the profile and the top outline, so the tool's ghost shows the cut boundary before it is written.
  - `Refuse` refuses a wall as target, an offset, and a mode other than `both` (as `WallAttach` does), and a curved curtain wall until C4.
- **`AttachedLinks`** walks curtain walls too: a deleted target leaves `roofIds` in the same undo step. `WallTops.Problem` (gone targets, cycles) reports for curtain walls. `Attachments.CycleProblem` already works on any element.
- **UI:**
  - `attachRoof` and `detachRoof` keep `IfcCurtainWall` in their selection filter, and their messages say "wall(s) or curtain wall(s)".
  - The curtain wall's properties section gets "Top under a roof" (none / attach), the attached targets, and Detach.
  - The elevation profile editor shows the roof's boundary dashed, under the user's own `topProfile`, so the user sees which one wins.
  - New strings in every language of `ui/src/i18n`.
  - The guide's curtain wall section (docs/user/walls.md EN and RO) and a scene `curtain-wall-attach`.
  - The command catalogue is refreshed (`node scripts/command-catalogue.mjs`).

### The host wall's cut, plans and elevations

- **`Envelope`** (the cut through a host wall it is drawn in) becomes the elevation polygon under the profile, extruded across 0.7 m, instead of the box up to `height`. Today a profiled curtain wall in a wall leaves a hole above its sloped boundary. This fixes that for `topProfile` too.
- **Plans** use the one `VisibilityGraphics` resolver. Members cut at the plan's height are drawn cut. A curtain wall whose top is under the cut height (a knee wall under an attic slope) is drawn as seen from above (projection) where it is lower. Pieces are drawn individually, as today.
- **Elevations and sections** cut and project the real pieces, so the clipped panels and the sloped head show as built. Drawings are made by the engine, so sheets print what the view shows.
- **Quantities:** the gross side area under the profile (as for `topProfile`), the panel areas from their outlines, and the transom length including the sloped heads. These already work from the layout, so attach changes only the layout's input.

## IFC

- **Export:** IfcCurtainWall with its IfcMember and IfcPlate parts (IfcRelAggregates). Each part's body is the clipped geometry (`Outline` extruded), as for `topProfile` today. GlobalIds come from the stable keys above, so a roof edit changes only the shapes, never the ids. `roofTop` and `roofIds` travel in `Lapin_Intent` (as walls'). The roof's GlobalId is kept, so a re-import of Lapin's own file re-attaches.
- **Import:** a foreign curtain wall reproduces the file: its members and plates as they are, never attached (standing principle; recognised walls are not attached either: `ForeignElements` writes `roofTop: none` on a flat-topped one). A Lapin file's own curtain wall comes back attached through `Lapin_Intent`.

## Tests first (new specification; transfer.md has none for this)

`CurtainWallAttachTests`:

1. A 6 m curtain wall under a 30° gable roof, attached:
   - a grid line under the ridge;
   - the panels clipped to both slopes;
   - two sloped head members;
   - the mullions cut to the slope (the top of each at the underside, within 1 mm);
   - no piece above the underside (sampled on both faces).
2. The same roof raised by 0.5 m: the curtain wall follows on the next ask with nothing stored. The parts' GlobalIds and keys are unchanged, and only the shapes change.
3. A hip roof's end and a valley over one curtain wall: the polyline boundary, with apex and valley over mullions.
4. A lean-to slope across the wall's depth: the profile is taken on the lower face, and nothing passes through.
5. A ridge within 1.5 mullion widths of a grid line: snapped for the grid, but no head member above the true underside.
6. Attached to a Studio solid and to a slab: rises to the underside, and is cut.
7. An own `topProfile` lower than the roof wins, and a higher one is cut by the roof.
8. Grid up in `count` mode: the transoms under the drawn height stay put when the roof rises (question 2).
9. A bend line keyed `i.1`: a panel type and a member style set right of it stay on their pieces when the roof moves within the bay. A door's cell that leaves the grid gives the problem, and the door is kept.
10. The `IProjectUpgrade` rewrites the stored keys of a pre-upgrade profiled curtain wall. Its pieces keep their overrides.
11. Deleting the roof: `roofIds` emptied in the same undo step, the curtain wall back at its own height, the problem names the roof. An attachment cycle is refused.
12. Detach: back to the drawn height, and its own `topProfile` kept.
13. `element.attachTo` and `architecture.attachToRoof` write the same attributes. A curved curtain wall is refused until C4. Each command is one undo step.
14. The host wall's cut follows the boundary (the volume removed from the host wall equals the area under the profile × the cut's depth).
15. Quantities: the gross area under the profile, and the transom length with the sloped heads.
16. IFC: the clipped IfcPlate and IfcMember bodies, stable GlobalIds across a roof change, and a round trip of Lapin's own file re-attached.
17. Gate: a curtain wall with no `roofTop` is byte-identical to today, under a roof included.

The existing suites stay green unchanged: `CurtainWallProfileTests` 4, `CurtainWallTests` 4, `CurtainCellTests` 9, `CurtainCellBoundaryTests` 5, `AttachToTests` 11, `AttachDeletedTargetTests` 3, `WallTopTests` 10.

## Stages

| Stage | Content | Effort | Model |
|---|---|---|---|
| C1 | `roofTop`/`roofIds` on curtain walls (missing = none), `ProfileOf` derived from `WallTops.Profile` (generalised) merged with `topProfile`, both-face sampling, snapped profile capped by the true one, cache; `attachToRoof`/`detachFromRoof` accept IfcCurtainWall; `CurtainWallAttach`; `AttachedLinks` and problems; tests 1–8, 11–13, 17 | M | Opus |
| C2 | Stable keys for bend lines (`i.1`) and the `IProjectUpgrade` of stored keys; `Envelope` under the profile; quantities; IFC; tests 9, 10, 14–16 | M | Opus |
| C3 | UI: the tools accept curtain walls, the properties section, the roof's boundary in the profile editor, strings in every language, guide (walls.md EN and RO), scene `curtain-wall-attach`, catalogue | S | Sonnet |
| C4 | Curved curtain walls: the underside sampled along the arc, per bay chord (the bays are straight between mullions) | S–M | Opus |
| C5 | Bottom attach, after walls' A8 | M | Opus |
| C6 | Optional: each member and panel cut by the roof's underside in 3D (sloped across the depth), instead of level across it | M | Opus |

C1 to C3 answer forum 332: **M + M + S, about 4 days**. The answer to post on the forum, once C1–C3 ship: yes, Attach to roof now takes curtain walls, and the panels, mullions and a sloped head member follow the roof.

## Risks

- The keys change in C2 and the upgrade is the one moment a profiled curtain wall's part GlobalIds change. To be said in the release notes. A wall with no inserted bend line keeps every key.
- Performance: a big glazed façade under a complex roof samples the roof per curtain wall per revision. The cache and `RoofTop`'s per-roof cache keep it to one sample per change.
- A live boundary can make bays narrower than a mullion (a bend near a grid line, snapped). `Fit`'s "bays narrower than the mullions" turns into a problem, never a refused command, since the user did not edit the curtain wall.
- Framed roofs: walls stop under the wall plate at an eave. A curtain wall under an eave of a framed roof does the same (the same `RoofTop` rule), which is right for a glazed gable under rafters. Shown in the tests with a framed roof.

## Open questions for the user

1. **Default for new curtain walls:** `none` (attach explicitly; recommended, nothing changes for existing projects) or `auto` like walls (a curtain wall under its storey's gable rises to it by itself)?
2. **The grid up under a live roof:** laid over the curtain wall's own height, continuing at the same spacing above it (recommended: transoms at the door head and the floor stay put when the roof changes), or over the built height as `topProfile` does today?
3. **Bend lines:** a roof's ridge or hip adds a mullion where it bends (recommended, as `topProfile` does), or the head member bends inside a bay with no mullion under it (fewer members, a kinked head)?
4. **Across the depth:** the top is level across the depth at the lower face (recommended for C1), with the true 3D cut later (C6). Is C6 wanted at all?
5. **Bottom attach** (a curtain wall on a sloping slab, a stair or terrain): only after walls' A8 (recommended), or sooner?
6. **The key upgrade** (C2): accept that a profiled curtain wall's part GlobalIds change once, at the upgrade, so that they never change again when the roof moves? **Answered 07.12.2026: yes, and better: the upgrade keeps them (decision 1557).**
