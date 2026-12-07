# Curtain systems: horizontal and sloped curtain grids (pergolas, louvres, skylights): plan

Asked on the forum, topic 345 (Leo9idas, 03.12.2026): *"Horizontal / Sloped Curtain Grid Tool for Parametric Pergolas, Louvers & Skylights."*

**Status: designed 03.12.2026 (decision 1000); S0–S4 built 07.12.2026 (decisions 1460–1465) with the recommended answers to questions 1–5, 7 and 8, open to Ionuț's change. As built: the curtain wall code was left as it was (its layout already worked in its own 2D frame), the system calls the same grid engine (`CurtainWalls.Axis`); the quantity set is `Lapin_CurtainSystemQuantities`, since `Qto_` is IFC's prefix; the IFC class is derived at every export through `IIfcExportKind`. S5 and S6 built 07.12.2026 (decisions 1466–1467, 1490–1493): the slope arrow off the members, the grid's angle and origin (laid from the origin both ways, a fixed spacing's rest at the far ends, the box's ends labelled `lo` / `hi`), posts every n-th line with sloped tops, members' own styles (by command; no dialog yet), holes and arcs, on a picked face (copied once, question 6). Left: S7, S8, VG subcategories, a members dialog.**

## What the user asks

- Draw a **closed boundary in plan** (a pergola, a canopy, a skylight footprint), give it a **pitch** (0 for flat), and get the curtain wall's parametric grid on that plane: spacing, mullion and transom profiles, panels including **empty** ones.
- Change spacing, member sizes, pitch and footprint in seconds, without rebuilding geometry.
- **Clean IFC classes**: a glazed roof, a canopy or a louvre screen exported as a roof or a shading device, not as a vertical IfcCurtainWall, so takeoffs do not count it as a wall.
- An alternative he names: let curtain walls be tilted (Rotate 3D refuses them today).
- Today he models pergolas in Studio, beam by beam, with arrays and rotations: static geometry, no grid controls.

## What exists today

- **Curtain walls** (`Lapin.Architecture/CurtainWalls.cs`, `CurtainCells.cs`).
  - `CurtainSpec` (on the `IfcCurtainWallType`): two grids `U` and `V` (`CurtainGrid`: `count`, `spacing` + justify, `max`, `offsets`), mullion, transom and optional boundary sections (`CurtainSection`: width, depth, a library profile, `MemberPlace` turn/mirror/align/move, `Offset` across the plane, `Engage`), edge members on or off, panel thickness and kind, materials.
  - `Layout(spec, length, height, top)` already works in the wall's **own 2D frame** (u along, v up): `CurtainPiece` holds lines, insets, heights and an optional `Outline` polygon (`Profiled` clips panels and head members to a sloped top). Only `Geometry`, `Footprint`, `Outlined` and `Member` place pieces in the world through `PathCurve`.
  - Per-cell panel types (`CurtainCells`: glass, solid, framed, **empty**), doors in cells, per-member styles (`memberStyles`, by key `mullion:3` or by role), library and drawn profiles (decision 417, `MemberOutline`; `studio.editProfile` on the sketch canvas).
  - IFC: the IfcCurtainWall has no body of its own; each piece is an aggregated part, IfcMember `MULLION` / `USERDEFINED TRANSOM`, IfcPlate `CURTAIN_PANEL`, GlobalIds derived from the wall id and the piece key.
  - Quantities: `Qto_CurtainWallQuantities` and `Lapin_CurtainWallParts` (members by count and length, panel area; empty cells left out).
  - Strictly vertical: `Prism.ExtrudeFootprint` up from the base, plan symbols as footprints at the cut height.
- **Sunshades** (`Sunshades.cs`, decision 348): `IfcShadingDevice` hosted on a window or a façade, kinds with parameters (canopy, fins, horizontal louvres, egg-crate, perforated screen); one geometry producer per IFC class (`IModuleRegistry.Geometry(class, …)`).
- **Roofs** (`Roofs/`): `IfcRoof` drawn by a boundary with a slope per edge, solved into planes (`RoofSolver`, `RoofTop`); roof windows as roof openings (decision 106); `roofpanels` replaces a plane's covering by panels.
- **Leaning walls** (`WallLean.cs`, L1): a straight wall leaning about its axis; curtain walls do not lean.
- **Curtain walls attached to roofs** (decision 964, `docs/plan-curtain-wall-attach.md`): a vertical wall whose top follows a roof; not this request.
- **IFC import**: sloped curtain walls from Archicad stay references ("curtain walls not plumb in one plane", `docs/plan-bim-bridge.md`).

## Options

| | Option | For | Against |
|---|---|---|---|
| A | **Tilt the curtain wall**: a `lean` (like `WallLean`) or a full 3D plane on IfcCurtainWall | Least new code; every dialog works | Still drawn as an axis + height, not a footprint in plan; a horizontal one has no "height"; stays an IfcCurtainWall in schedules and IFC, which is what he wants to avoid |
| B | **A new element, the curtain system**: a planar boundary (drawn in plan, or picked on a face) + a plane (base height, pitch, direction), filled by the **same grid engine**, its IFC class chosen by its **use** | Drawn the way he asks; one grid engine for walls and systems; clean classes; later the target for sloped curtain walls and skylights coming from Archicad and Revit | A new element (commands, tool, properties, drawings) |
| C | **Presets only** (a pergola kind, a louvre canopy kind under Sunshades) | Quick for the common cases | No free boundary, no slope, no cells; another parametric engine beside the curtain wall's |

## Recommendation

**Option B, with C's presets as shipped types of B**, and A's lean as a small later extra for leaning façades (S8).

- **One grid engine.** S0 lifts the curtain wall's layout out of `PathCurve` into a plane frame (`CurtainFrame`: origin, u, v, normal; a curtain wall is the vertical frame of each bay along its axis). Layout, cells, member styles, profiles and panel types are shared, so a fix to one is a fix to both.
- **A curtain system** (class `LapinCurtainSystem` in the model, type `LapinCurtainSystemType` holding the same `spec` JSON plus `use` and the system's own settings) is:
  - `boundary`: a closed polygon in plan (x, y) on its storey (arcs in chords by `Lapin.Geometry/Chords`), from S5 with holes;
  - the plane: `baseHeight` over the storey at the **reference edge** (`refEdge`, an index of the boundary), `pitch` (degrees; 0 flat), rising away from the reference edge (as a shed roof plane); the plane is the members' axis plane, the panels on it, as a curtain wall's axis;
  - the grid: `u` along the reference edge, `v` up the slope, both measured **in the plane** (true lengths), an optional `gridAngle` and `gridOrigin` (default the reference edge's start);
  - the members: **butted** (curtain wall: transoms between mullions, flush) or **stacked** (pergola: primary members along `v` under secondary members along `u`, each layer offset across the plane), with an optional **louvre turn** per role (`MemberPlace.Rotate` already turns a profile on its member);
  - optional **posts** (S3): at the boundary's corners and every n-th grid line, down to the storey floor or the element below.
- **Why its own class and not IfcCurtainWall, IfcRoof or IfcShadingDevice in the model**: each of those has one geometry producer already (curtain wall, roof, sunshade) and their own rules (wall joins, roof solving, window hosting). An own Lapin class exported as the class of its use is the precedent of `LapinKerb` and the rebar runs: the export writes the IFC class and `LapinClass` in `Lapin_Intent`, so a Lapin file comes back as it went. Question 1.
- **Presets** (shipped types, marked indicative): glazed roof / skylight, flat glass canopy, pergola (beams + rafters, open), louvred pergola (bioclimatic: fixed blades at an angle), brise-soleil canopy (blades only), timber slatted screen.

## IFC mapping

The system has no body of its own; its pieces are aggregated parts (`IfcRelAggregates`), as for curtain walls. The class follows the type's `use`:

| Use | Whole | Members | Infill | Posts |
|---|---|---|---|---|
| `glazing` (sloped glazing, skylight, glass canopy) | **IfcRoof** `FLAT_ROOF` (pitch < 2°) or `SHED_ROOF`; question 2 offers IfcCurtainWall `USERDEFINED` "SlopedGlazing" instead | IfcMember `MULLION` / `USERDEFINED` "TRANSOM" | IfcPlate `CURTAIN_PANEL` | IfcColumn `COLUMN` |
| `shading` (louvre canopy, brise-soleil) | **IfcShadingDevice** `LOUVER` (blades) or `AWNING` (closed canopy) | IfcMember `USERDEFINED` "LOUVRE" (blades), `MEMBER` (carriers) | IfcPlate `SHEET` | IfcColumn |
| `pergola` | **IfcShadingDevice** `USERDEFINED` "PERGOLA" (question 3: or IfcElementAssembly `USERDEFINED` "PERGOLA") | IfcBeam `BEAM` (primary), IfcMember `RAFTER` or `PURLIN` (secondary), `USERDEFINED` "LOUVRE" | IfcPlate `SHEET` | IfcColumn `COLUMN` |
| `screen` (a tilted or horizontal grid that is none of these) | IfcCurtainWall `USERDEFINED` | as `glazing` | as `glazing` | IfcColumn |

- **Types**: IfcRoofType / IfcShadingDeviceType / IfcCurtainWallType with the same predefined type, `RelDefinesByType` to the whole.
- **Design intent** in `Lapin_Intent` on the whole: boundary, `refEdge`, `baseHeight`, `pitch`, `gridAngle`, `use`, `LapinClass`; the spec on the type (as curtain wall types carry theirs). Parts keep **GlobalIds derived from the system id and piece key**, which are stable (below).
- **Materials**: `IfcMaterialProfileSetUsage` on members with a library profile (the profile's name and its `IfcArbitraryClosedProfileDef`), `IfcMaterial` on panels; a glass panel's `IfcMaterial` category "glass".
- **Import (S7)**: a foreign planar curtain wall not plumb, a sloped IfcRoof of members and plates, an IfcShadingDevice of parallel members are recognised as curtain systems only when the gate (`RecognitionFidelity`: each part within 1 mm) passes; otherwise they stay references.

## Configuring the grid, members and panels

- **The configurator is the curtain wall's** (`CurtainWallDialog`, `CurtainMembersDialog`, `CurtainCellsDialog`), opened in "system" mode: the preview is the engine's (`curtainSystemPreview`, a rectangle of the boundary's box unless the selection gives one), laid flat in plan.
- **New on the type**: `use`; `join`: `butt` | `stacked`; per role `layer` offset across the plane (`CurtainSection.Offset` exists); `louvre`: angle (degrees) and turn axis (the profile's centre, front or back edge) per role; `uOnly` / `vOnly` (a grid in one direction: louvres, rafters); `posts`: section, every n-th line, corners on/off, foot (storey floor, a level, the element below).
- **On the element**: boundary, `refEdge`, `baseHeight`, `pitch`, `gridAngle`, `gridOrigin`, member styles and cell panel types by key (as on curtain walls).
- **Stable keys under a free boundary**: a grid line is `u:i` / `v:j` counted from the grid origin (not from the boundary's edge), a member piece `mullion:i.k` (the k-th stretch of line i inside the boundary, counted along it), a cell `panel:i:j`, a boundary member `edge:e` (boundary edge e). Moving one vertex keeps every other key; the keys are what GlobalIds, styles and cell types are stored by.
- **A clipped cell** (the bay rectangle ∩ the boundary, any shape) becomes its `Outline` polygon, as `Profiled` already does for one sloped side; a cell under 20 mm across is dropped; boundary members follow the boundary's edges, mitred at corners.
- **User-drawn (extensibility rule, `docs/plan-user-extensibility.md`)**, beside the coded defaults with the same output:
  - **profiles**: any member, blade or post takes a library profile or one drawn on the sketch canvas (`studio.editProfile`), saved to the project or a library (decision 417); a louvre blade's aerofoil is drawn, not coded;
  - **the boundary**: drawn with the tool, or a drafted closed polyline turned into one (Convert to… → Curtain system, as `curtainWallsAlong` does for walls); edited later on the sketch canvas (edit in a view, as a wall's profile);
  - **the grid**: `offsets` mode as lines drawn on the plane in a sketch view; spacings and angles accept formulas (`{= …}`) where the user-extensibility plan has them;
  - **saved types**: a configured system saved as a type and shared through the type library like any other.

## Drawings

Made by the engine from the parts (the standing principle); `VisibilityGraphics` decides what is shown, with subcategories **members**, **louvres**, **panels**, **posts**, **boundary**.

- **Plan.** Usually above the cut plane: drawn as **overhead** (projection lines in the overhead style, dashed by default): the boundary, the members' outlines, glass panels as a light fill. Cut by the plan cut (a low pergola's posts): cut items as for curtain wall mullions. A **slope arrow** with the pitch (degrees or %, the project's choice) on the reference side, as roofs show theirs. In the reflected ceiling plan and the roof plan, the same in projection.
- **Sections and elevations.** Members cut show their **true profile** with the material's hatch (the blade's aerofoil, the beam's I or rectangle), panels as thin bands, posts cut where the section crosses them; beyond, projection lines.
- **Annotation.** A tag for the type (name, spacing, profile), dimensions snap to grid lines, a "louvre angle" label.

## Quantities

- On the whole (`Qto_CurtainSystemQuantities`, Lapin's own set since IFC has none for a curtain system): **plan area** (the boundary's), **true area** (in the plane), **perimeter**, **pitch**.
- Parts (`Lapin_CurtainSystemParts`): members per role **and per profile** (count, total length, cutting list by length), posts (count, length), panels per kind (count, area; empty cells left out), **open area ratio** (empty or louvred area over true area; a louvre's free area worked out from the blade angle and spacing).
- The IFC classes' own quantity sets on the whole where they exist (`Qto_RoofBaseQuantities` for `glazing`: GrossArea, ProjectedArea; `Qto_ShadingDeviceBaseQuantities`: Length, Width/Depth, ProjectedArea), so takeoffs by class see them.
- Schedules: a `curtain-systems` template (by type, use, area, pitch) and the parts as rows (the audit S1 pattern).

## Stages

| Stage | What | Tests |
|---|---|---|
| **S0** | `CurtainFrame`: the layout and the piece placement taken out of `PathCurve`; curtain walls keep exactly their geometry, keys and GlobalIds | every `CurtainWall*` test unchanged; a new test: a straight and an arced wall give byte-identical parts before and after |
| **S1** | `LapinCurtainSystem` + type; `architecture.addCurtainSystem {storeyId, boundary, refEdge, baseHeight, pitch, typeId}`, `updateCurtainSystem`; convex boundaries; butted grid clipped to the boundary; panels glass / opaque / empty; quantities; IFC export by `use` (`glazing`, `screen`) | a 4 × 3 m flat rectangle with a 1 m grid: 3 + 2 inner lines, 12 panels, plan area 12 m²; the same at 30°: true area 12 / cos 30°, the top edge at baseHeight + 3·tan 30°; a triangle: clipped panels' areas sum to the boundary's less the members; keys stable when one vertex moves; export: IfcRoof SHED_ROOF with IfcMember/IfcPlate parts, re-import gives the same element |
| **S2** | The tool (Architecture ribbon, next to Curtain wall): rectangle or polygon in plan, the reference edge picked, pitch typed; Convert to… → Curtain system; properties, grips on vertices, the configurator in system mode; i18n | UI tests of the tool's commands; the preview query |
| **S3** | Pergolas and louvres: `join: stacked`, layers, one-direction grids, louvre angle, posts; `use` `shading` and `pergola`; the presets as shipped types | a 3 × 4 m pergola: 2 beams under 9 rafters at 0.45 m, rafters' length, posts 4 at the corners to the floor; louvres at 45°: the open area ratio from the formula; export IfcShadingDevice LOUVER / USERDEFINED PERGOLA with IfcBeam, IfcMember, IfcColumn parts |
| **S4** | Drawings: overhead in plan, RCP and roof plan, slope arrow, sections with true profiles; VG subcategories | drawing tests: a section through louvres shows each blade's outline with its hatch; a flat pergola above the cut shows dashed in plan |
| **S5** | Concave boundaries, holes, arcs (Chords); per-cell panel types and per-member styles by the stable keys; doors none (a system holds no doors) | an L-shaped boundary: a line split into two stretches with keys `.0` and `.1`; a hole leaves its cells out |
| **S6** | On a face: pick a roof plane, a slab's top or a Studio planar face; the boundary and the plane copied from it (attached and live: question 6) | a roof plane at 35°: the system lies in it within 1 mm |
| **S7** | Import: sloped curtain walls (Archicad, Revit), skylights of members and plates, louvre shading devices recognised through the fidelity gate | Hillside House / a Revit sloped glazing sample: counted native vs reference before and after |
| **S8** | Leaning curtain walls (Option A as an extra, from `WallLean`) for façades sloped a few degrees; the user guide page and its scene (`scripts/user-docs/scenes.mjs`) | a curtain wall leaning 10°: mullions in the leaning plane, keys unchanged |

S0–S2 (about 5 days) give him the glazed roof and the flat or sloped grid he draws in plan; S3 (about 3 days) the pergolas and louvres; S4 the drawings he needs for a set.

## Open questions for the user

1. **The model class.** Recommended: an own `LapinCurtainSystem`, exported as IfcRoof / IfcShadingDevice / IfcCurtainWall by its use (the `LapinKerb` precedent). The alternative is to make it an IfcCurtainWall in the model, with a plane, exported by use: less code, but schedules and filters by class inside Lapin would list it with curtain walls.
2. **Sloped glazing in IFC**: IfcRoof (recommended, what he asks; a glass roof is a roof) or IfcCurtainWall `USERDEFINED` "SlopedGlazing" (what Archicad and Revit export)?
3. **A pergola in IFC**: IfcShadingDevice `USERDEFINED` "PERGOLA" (recommended: its job is shade) or IfcElementAssembly?
4. **The grid measured** in the plane (recommended: true lengths, the glass panel sizes) or in plan (a sloped louvre screen read from above)? Recommended: in the plane, with a per-type option later if asked.
5. **The plane's reference**: the members' axis plane (recommended, as curtain walls), or their top (a pergola is often set by its top) or bottom (a skylight by its kerb)? Recommended: the axis plane, with `planeAt: top | axis | bottom` on the type in S3.
6. **On a face (S6)**: copied once (recommended first) or attached and following the roof or face live (as decision 964 does for walls)?
7. **Posts**: part of the system (recommended, one element to move and schedule) or separate columns placed by the tool?
8. **Free version**: everything in the open `architecture` module (recommended: curtain walls and sunshades are there).
9. **Option A (tilting existing curtain walls, S8)**: wanted at all, since the system covers sloped glazing?

## Rule-based grid divisions (forum topic 401; proposed, decision 1253)

Asked by Leo9idas, forum topic 401, group C ("custom editing should behave by rules": the intent kept, not a fixed position), with screenshots of another program's grid dialog listing Horizontal, Vertical and Manual divisions. It belongs to the one grid engine this plan shares between curtain walls and curtain systems, so it is designed here; the per-wall editing it builds on is `docs/plan-curtain-unlock.md`.

**Built (06.12.2026, decision 1252): C1, an anchor for each line.** A line moved or added by the user keeps its place from the anchor chosen: **From the start / middle / end** along, **From the bottom / middle / top** up (`GridLineEdit.Anchor`, `at` the offset from it; from the middle, signed). Without a choice it is the edge it was nearer, as before. Dragging the line again changes only its offset. The Grid board shows the chosen line's anchor and offset, both editable; `moveCurtainGridLine` and `addCurtainGridLine` take `anchor` (and `offset` instead of `at`). A line kept from the middle stays centred when the wall's length changes, a door bay kept from the end keeps its width, a transom kept from the top stays under the head.

**Built (06.12.2026, decisions 1320–1323): C2 and C3, named divisions with start and end offsets** (stages D1–D4 below; what was built, after this design, is in the note at the end of this section).

- **Model.** A direction's grid on the type becomes a list of named divisions: `u: [{ name, rule, value, justify, start, end }]` (and `v`). `rule`: `distance` (a fixed spacing, `justify` start / centre / end), `count` (a fixed number of equal bays), `max` (the widest spacing; the fewest equal bays under it), `list` (offsets typed, today's `offsets`). `start` and `end`: where the division begins and ends, each an offset from an edge (or the middle) with its anchor, so a division can cover part of the wall only (the transoms of the shop front's lower 3 m, a tighter mullion rhythm over a door bay). Today's `CurtainGrid` (count, spacing + justify, max, offsets) is read as one division covering the whole extent, so every existing type lays exactly the grid it lays now and needs no project upgrade (extend, never break).
- **Labels and keys (stable GlobalIds).** The first division keeps today's labels (`1 … n`, the edges `0` and `n + 1`), so every existing key stays. A further division's lines are labelled by the division's id and their place in it (`b.1`, `b.2`…): adding, removing or changing one division never renames another's lines, and the wall's own edits (moves, removes, gaps, open segments, anchors) keep naming lines by those labels. Lines of two divisions closer than a member's width: the earlier division's wins, the later one's waits and is listed, as an edit that cannot stand does now.
- **Manual division.** The reference dialog's "Manual" division is the wall's own added lines (`add` edits, `a1`, `a2`…), each with its anchor: nothing new in the model.
- **On the type, and per wall.** Divisions live on the type (`IfcCurtainWallType`, `CurtainSpec`), so they are reused and saved with it and travel through the type library. A wall may take a copy of its type's divisions to change them on that wall alone (`curtainGrid.divisions`, only once unlocked); **Reset grid** gives it back the type's.
- **Members per division (later).** A division may name its mullion or transom section, so a shop front's lower transoms can be deeper: through `memberStyles` by a division key (`division:b`), as per-member styles work today.
- **Interface.** In **Curtain walls…** (the type), each direction gets a **Divisions** table: add, delete, rename, rule, value, justify, start and end offsets with their anchors; the preview is the engine's (`curtainWallPreview`). The Grid board lists the wall's divisions above the lines, and a line's tooltip names its division. New strings in every language; the guide's curtain wall section and its scene.
- **IFC.** The divisions are design intent: kept in the type's `Lapin_Intent` spec as the grid is today; the parts and their GlobalIds are what other programs see.

**Tests first.** One division equal to today's grid gives byte-identical parts and keys for every `CurtainWall*` test; a 9 m wall with a whole-length `max 1.5` division and a second `distance 0.6` division from 6 m to the end lays the second set's lines only over the last 3 m, labelled `b.1…`; lengthening the wall keeps the second set 3 m from the end (anchored to the end) and the first set's keys; a wall edit naming `b.2` survives a change of the first division's spacing; two coinciding lines: one stands, the other waits.

**Stages.** D1 the engine model and layout (about 1.5 days); D2 the type dialog's divisions table and its preview (1 day); D3 a wall's own copy of the divisions and the board's list (0.5 day); D4 members per division (0.5 day).

**Open questions** (taken with the recommended answers on 06.12.2026, decision 1320, open to Ionuț's change). (1) Should `start`/`end` of a division also accept "from the n-th line of another division" (Archicad's relations)? Recommended: not at first; anchors to the edges and the middle cover the cases asked. (2) A division's lines under a drawn boundary (a gable): laid like today's, the bend lines inserted among them? Recommended: yes, with the stable bend keys of `docs/plan-curtain-wall-attach.md` first. (3) A wall's copy of divisions: kept in sync with later changes to its type's divisions it did not touch? Recommended: no; a copy is the wall's, **Reset grid** gives the type's back.

**As built (decisions 1320–1323).** The JSON keeps today's names for the rules (`spacing` is the fixed distance, `offsets` the list): a type's `u` (and `v`) is the first division as before, with `name`, `start`, `end` (`{from: start | middle | end, at}`; up, `base` and `top` are read as start and end) and `divisions` (the further ones, each with its `id`, b to z without a, e and s) only when set, so a type of one division writes the JSON it always wrote. A division with a start or an end inside the wall marks it with a line (`b.s`, `b.e`; the first division's `s`, `e`); one where a line stands already is that line. A wall's edits name a further division's line by its label (`GridLineEdit.Line`). Under a boundary the stable bend keys (`i.1`, after the line before the bend) are used only for a wall whose grid has divisions (none existed before), so a gable wall of one division keeps its keys by place and no project upgrade is needed; the attach plan's C2 (stable bend keys for every profiled wall, with its upgrade) stays to do. The wall's copy is `curtainGrid.divisions {u, v}`, set by `architecture.setCurtainDivisions` once the whole grid is unlocked. D4: a further division's `member` (width, depth, optional profile) is its mullions' or transoms' section, and `memberStyles` takes `division:b`.
