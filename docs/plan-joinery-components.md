# Door and window components: plan cuts, overrides, opening angles, profiles: plan

Asked on the forum (topic 313, post #5, Leo9idas, 30.11.2026), after the door and window styles (decisions 943 and 957; the order of what was left, decision 945). Docs only; nothing built. The user's answers to §11 decide the stages.

His points, in short:

1. A plan symbol of the user's for a whole type works poorly, because Lapin has no plan representation of the separate components (frame, sash, glass) with custom profiles, and the cut components do not get the fill of their materials in plan.
2. Each component should have its own plan representation. By default the component's cut takes its material's fill or hatch. An override replaces one component's representation with a symbol of the user's (its own hatches) or a detailed profile in the right place. The representation follows the open or closed state, with more opening angles defined per type. With components a whole-door symbol is no longer needed: replace only the door frame, keep Lapin's sash.
3. Profiles: 2D cross-sections per component (drawn in Lapin or brought from a DXF) for 1:5 and 1:10 section cuts, given to the head, the sill or threshold, the jambs (mirrored), the transoms and the mullions.

## 1. What Lapin has today (checked on main, 35b7e7596)

- **The body.** `Joinery.Boxes(spec, open)` builds every piece as a `JoineryBox` {Role, Min, Max, Profile?, Holes?} with `Member` (a library profile's outline, decision 417), `Leaf` and `Underfloor`. Roles: `frame`, `sash`, `leaf`, `glass`, `muntin`, `board`, `handle`, `hardware`. **A box knows its role, not its position**: the jambs, the head, the sill, the rail under a sash in a door (forum topic 34) and the grid's mullions and transoms (`Bars`) are all `frame`. A sash's or leaf's stiles and rails are one ring per panel.
- **Materials per role.** `JoineryMaterials` {Frame, Glass, Leaf, Hardware, Board, Sash}; `Openings.BodyParts` groups the boxes by role, one `GeometryPart` per role with its material. So 3D, quantities and IFC (`JoineryConstituents`: Frame, Sash, Glazing, Panel, Board, Hardware in an `IfcMaterialConstituentSet`) already know the components by role.
- **Sections already cut the body.** `Generator.Draw` cuts every part of a door or window in a section or elevation (`DrawPart` with its material), so `MaterialDrawing` hatches and fills the frame, the sash and the leaf there, and a library profile's real outline shows (decision 417).
- **Plans never cut it.** `IfcDoor` and `IfcWindow` are in `Generator.SymbolicInPlan`: a plan draws only the element's `PlanItem`s, made by `Openings.Symbol` from `JoinerySymbols.Plan(spec, level, …)`. A `JStroke` is {points, weight cut/outline/thin, closed, dashed}: it carries **no role and no material**, and `Views.Gather` turns `cut` into a heavy line (`LineRole.Cut`), never into a cut area. That is point 1 of the post, confirmed: no fill or hatch on a cut frame, sash or leaf in any plan, at any scale.
- **Levels of development** (decision 405): the plan symbol is emitted once per level (`PlanDetail.Coarse/Medium/Fine`, chosen by `PlanDetail.SymbolsOf` from the view's LOD): LOD 100 the opening and the swing, 200 the frame and a line for the glass, 300+ every frame, sash and glass piece cut.
- **A user's whole-type plan symbol** (decision 943, `JoinerySpec.Representations.Plan`, per LOD 100/200/300, `fit` along the width). `JoineryTaxonomy.SymbolStrokes` renders the saved `LapinSymbol` but keeps only its strokes, turns its fills into outlines and **drops its hatches and texts** (`SymbolDrawing.Hatches` is never read). So a symbol the user drew with hatches prints without them: the second half of point 1, confirmed.
- **Profiles** (decisions 370, 417, 442). The profile system (`JoineryProfile`: rebate, overlap, beads, drip) shapes boxes. `JoinerySpec.FrameSection` and `SashSection` hold one library profile each (a copy of the section's JSON, so Update from library follows): **the same profile for both jambs, the head and the sill** (`WithSection(box, s.FrameSection, upright, inward)`, the jambs mirrored by `Inward`). The grid's mullions and transoms, the door leaf, curved heads and round windows stay boxes or bands. Curtain walls are further on: `MemberPlace` (rotate, mirror, align across and along, offsets) and `memberStyles` by member key or role (decision 442), the precedent for this plan. Profiles come from the libraries, the section editor (decision 442), a drawn outline (`profiles.fromOutline`) or a DXF (`profiles.fromDxf`: closed polylines and circles, holes inside).
- **Open or closed** (issue #40): the element's `openMode` (`auto`: plan open, 3D closed; `open`; `closed`), set by `architecture.setJoineryOpen`. Open is always **90°** for a hinged leaf (`Joinery.OpenPanelBoxes`) and nearly the whole pane for a sliding one; the plan arc is a quarter. The only angle stored anywhere is a frameless door's floor spring `HoldOpen` (60–180°, written to IFC as `HoldOpenAngle`).
- **Material graphics** (`docs/plan-material-graphics.md`, decisions 678–680): a material's cut hatch, fill and pen per kind of view, its steps by scale (`ByScale`), the view style's small-scale cut (`smallScaleCut`: as material, solid, outline, core only), one resolver (`VisibilityGraphics` with `MaterialGraphics`). Visibility / Graphics subcategories: doors and windows have only `reveals`.
- **IFC.** `IfcDoor`/`IfcWindow` and their types with `IfcDoorLiningProperties`/`IfcDoorPanelProperties` and `IfcWindowLiningProperties`/`IfcWindowPanelProperties` (`JoineryIfc.cs`), the body as B-rep with the real profile shape. A native door or window writes **no plan representation**; only references write back the 2D they came with (`Plan2d`, `IfcExport.Plan2dOf`).

## 2. What a component is

A **component** is one piece of the body: a role (as today) and a **position**. The position is new, derived on every build, never stored:

| Role | Positions |
|---|---|
| `frame` | `jamb` (left and right, one position, the right one mirrored), `head`, `sill`, `threshold` (a door's bottom member or threshold profile), `mullion`, `transom`, `rail` (under a sash in a door) |
| `sash` | `stile` (left and right), `head`, `bottom`, `meeting` (the stile at a pair's meeting, decision 466) |
| `leaf` | `leaf` (a door leaf whole); later `stile`, `rail` for framed leaves |
| `glass`, `muntin`, `board`, `handle`, `hardware` | one position each; the profile system's beads (decision 370), today boxes of the sash's or frame's role, get the position `bead` |

The key of a piece is `role.position` plus, where there are several, its index and panel: `frame.jamb:L`, `frame.mullion:1`, `sash.stile:2:R`, `glass:2`. `JoineryBox` gains a `Piece` init property set where `Boxes` makes each box (`WithSection`, `Bars`, `Ring`, `Sheet`); it changes no geometry, so every existing body, drawing and export stays byte for byte the same (a test hashes them).

**What is matched.** A setting names a position (`frame.mullion`: every mullion) or one key (`frame.mullion:1`). Keys follow the grid, so a key with an index can lose its piece when columns change; the setting then stays, unused, and the type manager lists it as "not found" (decision 442 has the same limit, with the role kept).

## 3. The plan cut per component (the default)

The engine draws it; one resolver decides how it looks.

- `JoinerySymbols.Plan` returns, beside its strokes, the **cut loops of each piece** crossing the cut height: the box's span (`JoineryShapes.Spans`) or the library profile's outline with its chambers (`JoineryBox.Member`), each with its piece key. `Openings.Symbol` maps them to the wall's frame (mirrored with the element, as today) as `PlanItem("cut", closed: true, …, level, level, Sub: role)` with a new init field `Material` (the piece's IfcMaterial id: the component's own, §4, else `JoineryMaterials.Of(role)`).
- `Views.Gather`, for a symbolic class's `cut` item with a material, adds a **`DPolygon`** (loops even-odd, element, class, key = piece, material) to the drawing's cuts instead of a heavy line. `MaterialDrawing` then fills and hatches it as it does a wall's layer: the material's cut graphics for plans, its step by scale (decision 680), the style's small-scale cut, the graphics set, filters, the element's own overrides, all through `VisibilityGraphics`. The canvas's drawing mode, sheets, PDF and DXF get the same drawing, since they all come from the engine.
- **Subcategories.** Doors and windows gain `frame`, `sashes`, `panels` (leaves and opaque panes) and `glass` beside `reveals`, so Visibility / Graphics and the graphics sets can hide or override one component's cut (cut hatch, fill colour, line colour and weight, halftone: `SubGraphicsFields`) without touching the material.
- **By level of development** (the view's LOD, as decision 405):
  - LOD 100: no cut areas; the opening and the swing, as today.
  - LOD 200: the frame and the leaf as cut areas; the glass a line; no sashes (as today).
  - LOD 300+: every piece. A library profile's chambers stay empty (even-odd).
  The scale changes only how the material draws (its `ByScale` step, `smallScaleCut`), never which pieces: the rule `docs/plan-material-graphics.md` set.
- **Glass**: its material's cut graphics (Lapin's "Glass" has none, so it stays a thin outline); its outline keeps the thin pen, not the cut pen.
- **A user's whole-type symbol wins** at the levels it names (decision 943): no component cuts there. Stage J1 makes such a symbol keep its own fills and hatches (`SymFill`, `SymHatch` become `fill` items and hatched areas in the type frame, mirrored and fitted with the strokes).
- **Existing projects**: see §9; a view style field `joineryCuts` (`material` | `outline`) says whether cut pieces are filled.

## 4. Overriding one component

`JoinerySpec.Components` (new, optional), a list of `JoineryComponent`:

```
{ piece: "frame.jamb",            // a position or a key (§2)
  plan?: { symbol: "<LapinSymbol id>" | null, lods: [200, 300], fit: "box" | "size", hidden?: bool },
  material?: "<material name>" }   // this piece's material instead of the role's
```

- **A symbol per piece.** A saved symbol (Manage → Symbols, Save as symbol from a drafting selection, or a DXF brought into a drafting view and saved; user-configurable by drawing) replaces that piece's cut at the levels it names. It is laid in the **piece's frame**, the profiles' convention (decision 417): origin at the piece's centre, +x towards the glass, +y to the exterior; the right jamb's mirrored; `fit: "box"` stretches it to the piece's plan box, `size` keeps the drawn size. Its strokes, fills and hatches all draw (J1's renderer), at the symbol's pens; its hatches are drawing hatches (they do not follow the material).
- **A leaf's symbol** stands in the leaf's frame (x from the hinge along the leaf, y its thickness) and turns with the leaf to its opening angle (§5).
- **Hidden** leaves the piece out of the plan (a frame drawn by the wall's detail instead).
- **A component's material** (a thermal-break threshold in aluminium in a wooden door; a different glass in the fanlight) goes to 3D, sections, quantities and IFC as well: the body's parts are grouped by role and material, and the IFC constituents keep their role's name (Frame, Glazing…), one constituent per material.
- **What stays Lapin's**: the swing arcs, the opening line at LOD 100, the jambs across the wall, sills, thresholds and dressings seen under the cut; a symbol replaces a piece's cut, never the symbol engine's annotation.
- **The order**: the type's whole symbol at a level (943) → the piece's symbol at that level → the piece's cut with its profile and material (§3). So "replace only the frame, keep the default sash" is a `frame.jamb` entry (and `frame.mullion` if there are mullions) and nothing else.
- **Detailed profile in the right place** is not a separate mode: it is §6's profile on that position, whose cut §3 already draws with its material. A symbol is for what the model does not hold (a jamb with its insulation and fixings drawn, a manufacturer's drawing).

## 5. Opening states and angles

- **On the type**, `JoinerySpec.Opening` (new, optional): `{ angles: [90], plan: 90, model: 90, slide: 0.9 }`: the angles the type offers (degrees, 0–180; a double-acting leaf ± ), the default angle a plan draws an open leaf at, the angle 3D shows when open, a sliding leaf's open fraction. Absent: 90°, 90°, today's slide: the same output.
- **On the element**, `openAngle` (an attribute, null: the type's), set with `architecture.setJoineryOpen {ids, mode, angle?}` (one undo step). `openMode` keeps its meaning (auto: plan open, 3D closed; open; closed); the angle says how far "open" is.
- **Plan**: the leaf at the angle, its arc that far; a window's sash swing (`windowSwing`) the same. **3D**: `OpenPanelBoxes` turns the leaf by the angle about its hinge instead of 90°, slides by the fraction. Leaf components (§4) turn with it.
- **Second swing** (Leo's "extra opening angles"): a type may name one more angle drawn dashed in plan (`Opening.extra`, e.g. 180° for a door folded back against the wall); see §11.
- No check of a leaf against walls or furniture in this plan (listed as later).

## 6. Profiles per position, for sections at 1:5 and 1:10

`JoinerySpec.MemberSections` (new, optional): per position, `{ section: <a profile's JSON, as FrameSection>, place?: MemberPlace }` for `jamb`, `head`, `sill`, `threshold`, `mullion`, `transom`, `rail`, and for the sash `stile`, `head`, `bottom`, `meeting`.

- **Fallbacks, so nothing changes**: a frame position without its own takes `FrameSection` (as today), a sash position `SashSection`; mullions and transoms without one stay boxes (today's limit lifted only when a profile is given).
- **Orientation** as decision 417: x across the member towards the glass, y to the exterior; the jambs mirrored left to right; `MemberPlace` (decision 442: rotate, mirror, align, offsets) for a profile drawn another way, with the same preview as the curtain wall's Members… dialog. A mullion's and transom's x is symmetric (centred on the grid line unless placed otherwise).
- **Corners** as today: jambs full height, head and sill between them, cut straight; mullions between head and sill, transoms between mullions. Mitred corners are an open question (§11).
- **Drawings**: sections and detail callouts (decision 594, LOD 400) already cut the 3D body, so they show each position's real profile, hatched by its material, once 3D has it; the plan's jamb and mullion cuts (§3) show theirs; the schedule's card and the configurator's section (`JoinerySymbols.Section`) draw the head and sill they cut.
- **Getting a profile in**: from a library, drawn (section editor, or a closed polyline in a drafting view, `profiles.fromOutline`), or **from a DXF** (`profiles.fromDxf`, the existing path: closed polylines and circles, holes inside, centred), then `profiles.use` copies it into the project. The type manager's component row offers these three and assigns the result to the position in one undo step.
- **Not in this plan**: profiles of several materials (a thermal break; PVC with its steel core) as one 3D piece: the profile is one material; a component symbol (§4) draws the regions in plan, and a section shows the one material. Insulated glass units as panes and spacer at LOD 400 (§11).

## 7. IFC

- **Unchanged**: classes, types, lining and panel properties, B-rep body with the real shape, constituents by role.
- **Materials**: a component's own material (§4) is one more constituent of its role's name, its items styled by it.
- **Design intent** in `Lapin_Joinery` on the type, so BubbleBIM and a later import can rebuild: `JambProfile`, `HeadProfile`, `SillProfile`, `ThresholdProfile`, `MullionProfile`, `TransomProfile`, `SashProfile` (the profile's name, only those set), `OpenAngles` (list as text), `PlanOpenAngle`; on the element `OpenAngle` when its own. IFC has no standard property for an opening angle (checked: `Pset_DoorCommon`, `Pset_WindowCommon`, the panel properties); `HoldOpenAngle` stays the frameless door's.
- **The body exported closed** whatever the element's state (to confirm; §11): a file should not carry a door open at 30°.
- **A plan representation** (later stage, optional): the type's fine plan as an `IfcRepresentationMap` in a `Plan`/`Annotation`/`PLAN_VIEW` subcontext (curves, `IfcAnnotationFillArea` with an `IfcFillAreaStyleHatching` per component), mapped by each element; Lapin's own reader (`IfcPlan2d`) already reads this form, so the round trip can be tested. Writing it changes no native element on import: recognition still draws the native symbol (fidelity rule unchanged).
- **Import**: a recognised door gets its type's components as any native one; a reference keeps its own 2D or is cut as a body, as today.

## 8. Performance on big models

- The cut loops come from the same boxes the strokes do; the plan symbol is already emitted once per level and cached with the element's geometry. **Memoise `JoinerySymbols.Plan` per type** (spec instance, level, open mode, angle, window swing, sills apart): a model with 2,000 windows of 20 types builds 60 symbols, not 6,000.
- The new cost is hatching thousands of small areas. `MaterialDrawing` already skips hatches denser than `minHatchSpacing` on paper; at 1:100 a 60 mm frame is 0.6 mm and draws as fill or outline by the material's scale step.
- Budget: a plan of a generated project with 2,000 windows and 400 doors (and the reference model `modele/testLapin.lapin`) draws within **+10 %** of today's time at 1:100 and 1:50, Release build; measured in the stage's tests and written in its history paragraph.

## 9. Existing projects: extend, never break

- Every new field is optional; a type without them builds, draws and exports as today (hashed bodies, plan items and IFC in the tests). `FrameSection`/`SashSection` keep their meaning as the fallbacks; no stored value changes meaning.
- The plan fills are the one visible change. New projects draw cut pieces with their materials (`joineryCuts: material` on the built-in view styles). **For projects saved before**, an `IProjectUpgrade` sets `joineryCuts: outline` on their view styles once, so their plans print as they did (decision 404's `LevelUpgrade` is the precedent); the user switches it in Manage → View styles or a view's settings. To confirm (§11).
- The whole-type symbols keeping their hatches (J1) is a fix: a symbol drawn with hatches now prints them.

## 10. Stages, tests first

| Stage | Content | Effort |
|---|---|---|
| J1 | A user's whole-type plan symbol keeps its fills and hatches (`SymbolStrokes` → strokes, `fill` items, hatched areas). Tests: `JoineryClassificationTests` + a symbol with a hatch and a fill draws both in the plan drawing, mirrored with Hand; a symbol of strokes only draws as before (golden). | S |
| J2 | Piece keys on the boxes; the plan's cut pieces as `DPolygon`s with their materials; subcategories `frame`, `sashes`, `panels`, `glass`; `joineryCuts` on view styles and its upgrade; per-type memo; type manager preview filled. Tests first, `JoineryPlanCutTests`: every existing body, plan item and IFC hash unchanged by `Piece`; a 1200 × 1500 window with an oak frame (cut hatch) at 1:50 LOD 300 gives two jamb polygons and the mullion's with the oak id, the sash's with the sash material, glass with none; LOD 200 the frame only; LOD 100 none; a library jamb's chambers empty; a V/G override on `frame` beats the material; a `ByScale` step at 1:100 applies; Hand and Side mirror the polygons; `openMode: closed` cuts the leaf in its material; a type with a whole symbol at LOD 300 has no cuts there; an upgraded project's plan identical to before; timing as §8. | M |
| J3 | `JoinerySpec.Components`: a symbol, hidden or a material per position or key; `architecture.setJoineryComponents`, query `architecture.joineryPieces {id}` (keys, boxes, what each draws); the type manager's Components rows (pick a piece in the preview, Symbol…, Material, Hidden). Tests first, `JoineryComponentTests`: a jamb symbol replaces both jambs' cuts, the right one mirrored, at the levels named; `fit: box` stretches to a 70 and a 90 mm frame; a mullion key survives a column added on the right and is reported "not found" when its mullion goes; a component material shows in 3D, quantities and as an IFC constituent; the sash stays Lapin's; a deleted symbol falls back to the cut. vitest `joineryComponents.test.ts`. | M |
| J4 | Opening angles: `JoinerySpec.Opening`, element `openAngle`, plan arc and 3D turn, sliding fraction, the extra dashed swing if wanted. Tests first, `JoineryOpenAngleTests`: 90° gives today's plan and body (hash); 30° and 180° leaves and arcs; a leaf component symbol turns with the leaf; double-acting −90°; tilt-and-turn sash swing; out of range refused; IFC body closed, `Lapin_Joinery.OpenAngle`. | M |
| J5 | Profiles per position (`MemberSections`): jamb, head, sill, threshold, mullion, transom, rail, sash positions; `MemberPlace` on each; mullions and transoms through profiles; the component row's From library / Draw / From DXF… Tests first, `JoineryPositionProfileTests`: `FrameSection` alone gives today's body (hash); a head profile different from the jamb's, a section through the window shows each at its place; a DXF profile (generated test file) assigned to the sill; a mullion profile centred, its plan cut the profile's; `MemberPlace` rotate and mirror; quantities by the real areas; Update from library changes every position using it. | L |
| J6 | Details at 1:5 and 1:10: a callout through a head and a sill at LOD 400 checked end to end; the schedule card's section per position; Lapin_Joinery profile names. Tests: a golden 1:5 section of a window with three positions' profiles and two materials; sheet PDF equal to the view. | S |
| J7 | IFC plan representation (optional, if wanted): the type's fine plan as a `PLAN_VIEW` representation map with hatched fill areas. Tests: written, read back by `IfcPlan2d` equal within 0.1 mm; a native import still draws the native symbol; files validated as the other IFC tests are. | M |

Each stage on its own branch, engine first with its tests (Opus), then the interface (Sonnet); the command catalogue refreshed (`node scripts/command-catalogue.mjs --check`); new commands checked against `EngineDispatcher.AllowedRemote`; strings in every language of `ui/src/i18n`.

**Guide and scenes.** `docs/user/doors-windows.md` and `docs/user/ro/doors-windows.md` (components, opening angles), `material-graphics.md` (door and window cuts, the `joineryCuts` switch), `profiles.md` (profiles per position, from a DXF), each in both languages. Scenes in `scripts/user-docs/scenes.mjs`: new `joinery-plan-cuts` (a plan at 1:20 LOD 300 with a hatched timber frame), `joinery-components` (the Components rows with a jamb symbol), `joinery-open-angle`, `joinery-position-profiles` (a 1:5 section through head and sill); `joinery-style-manager` and `profile-shapes` updated. The forum answer to topic 313 after J2 and J3, drafted for the user's approval.

## 11. Questions for the user

1. **Existing projects**: keep their plans unfilled through an upgrade (recommended), or fill cut pieces everywhere at once since it is closer to what a drawing should show?
2. **LOD 200**: frame and leaf cut by their materials (as walls are), or always solid / outline whatever the material?
3. **Glass in plan at LOD 300+**: one thin outline (today), or two lines for a double unit and three for a triple (needs the glazing build-up on the type)?
4. **Opening angles**: may an element take any angle, or only one from its type's list? Draw a second, dashed swing (e.g. 180°)?
5. **IFC**: always export the body closed, whatever is shown?
6. **Corners**: keep jambs full and the head and sill between (today), or offer mitred corners for timber and aluminium?
7. **Profiles of several materials** (thermal breaks, PVC with steel): is a component symbol in plan enough for now, or do you want profile regions with materials (3D, sections, IFC constituents)?
8. **Door leaves**: framed leaves with stiles, rails and panels as positions with profiles, in this plan or later?
9. **Overrides**: by position only (every mullion alike, simpler) or also by a single piece?
10. **IFC plan representation (J7)**: wanted now, later, or not at all?
11. **Order**: J1 → J2 → J3 first (what the post asks most), then J4, J5–J6; and where in decision 945's order (pocket doors, the 3D switch, the choice by view, hardware) should they go?
