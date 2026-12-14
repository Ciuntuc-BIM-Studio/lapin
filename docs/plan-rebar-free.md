# Free-form 3D rebar in the open `rebar` module: plan

Asked on GitHub #169 (buildsmart888, "native 3D free-form rebar with editable centerlines and IFC export"). **Decided by the user on 30.11.2026: free-form 3D bars move from the premium side into the free, open product** (decision 928, which supersedes the premium part of decision 402). Analysis: `docs/plan-backlog-2026-11-30.md` (round C, #169).

**Status (07.12.2026, decisions 1420–1426): S1–S6 and S8 built (S2's ghost is the gesture's, not yet the engine's body; S5 writes BF2D for planar bars, 3D bars flagged, BF3D not written for want of a public specification); S7 as a set by spacing along a direction or a path (copies translated, not turned); recognising imported swept-disk bars not built.** 13.12.2026 (decisions 3402–3374, a bridge script's mail): a script's or a reference's stored body hosts bars (cover against its faces); sets along a path may turn their copies with it; a bar may carry its own area or mass per metre. Stages S1–S8 below, tests first. 14.12.2026 (checked for docs/plan-rebar-symbolic.md): S4's labels and balloons are built (key `model`, the `bars` style), but not a set's dimension string, its step in the text, a style of the bar's own, nor a symbolic display (every copy is drawn): those are that plan's S1–S3.

## What exists today (checked on origin/main 61df71e32)

- `engine/src/Modules/Structure/Lapin.Rebar`: bars drawn on a view (`LapinRebar`, `LapinRebarRun`, `LapinRebarSet`, `Kind: annotation`, in the view's coordinates). `RebarShapes` holds the shapes, `Nominal`, `Segments` (filleted), `Length` (nominal + hooks), `TrueLength` (developed), `BendRadius(d) = (mandrel + d) / 2`; `RebarRuleSection` holds the steels (labels: B500C, B500B, BST 500S, PC52, OB37), diameters, mandrel factors and hook tails from the rules pack; `RebarSchedule` is the schedule by mark; `RebarBvbs` the BVBS export.
- `Rebar3D.Bars` lays a drawn bar in space on the view plane at depths from the host's cover; `RebarBodies` (`rebar.bodies {view}`) sweeps hexagonal tubes along it for the 3D view. By decision 402 these are **screen drawings**: not picked, not cut, not exported (repeated in `docs/user/rebar.md`).
- IFC: linked or imported `IfcReinforcingBar` (`IfcSweptDiskSolid` bodies) are references in the Rebar category (decision 402). The exporter writes `IfcIndexedPolyCurve` for 2D axes (`Lapin.Ifc/IfcExport.cs`), but no `IfcSweptDiskSolid` and no native `IfcReinforcingBar`.
- Studio: Sweep (SW) along a drafted path with `exportAs: IfcReinforcingBar` gives a body classed as a bar, planar, with no diameter, steel, mandrel or mark, outside the schedule. Studio has a 3D grip layer (`docs/plan-studio-editor.md`).

## What the user decided (30.11.2026)

1. A bar as a **model element of its own**, with an editable 3D centreline, is **free and open**, in the open `rebar` module (MIT, this repository). No dependency on `rebar-pro`.
2. Decision 402's boundary moves by one step: **option A** (answer of 30.11.2026, § "What stays premium").
3. The bar is an **`IfcReinforcingBar` directly** (Q2), model bars are drawn in plans and sections **from LOD 300** (Q3), and **`rebar.toModel` replaces the drawn bar** (Q4).

## The element

`IfcReinforcingBar` directly (decided 30.11.2026, IFC-native rule): a Lapin model element (`Kind: element`, not an annotation) whose class is the IFC class, with no Lapin class name in between; its type `IfcReinforcingBarType` later.

| Attribute | Meaning |
|---|---|
| `points: [[x,y,z]…]` | the control polygon in model coordinates (m), 2 to 200 points; the **nominal** centreline (vertices at the intersection of the axes, as the 2D bars) |
| `diameter` | m, one of the rules' diameters (a free value warned, not refused) |
| `steel` | a label from the rules' `steels` (national packs: plan-national-packs.md N9 links it to fyk) |
| `bendRadius` | per vertex or one for the bar; `null` = the rules' mandrel (`RebarRuleSection.BendRadius`) |
| `hooks {start, end: {angle, length, plane?}}` | as `LapinRebar`; `plane` is the hook's bend direction in 3D (default: in the plane of the last two segments, or the host's inward normal) |
| `mark`, `markPrefix`, `partition` | as the 2D bars (`RebarMarks`, decision 729): one numbering for drawn and model bars |
| `count`, `set?` | 1 by default; a set (S7) owns its bars |
| `host?` | a concrete element (beam, slab, wall, column, stair, footing) for the schedule partition, visibility and (S8) cover |
| `storey` | from the host or the lowest point |
| `excludeSchedule` | as now |

Derived on every ask, never stored (standing principle): the filleted centreline (lines + arcs), the nominal length (sum of the control polygon + hooks), the developed length (filleted, `TrueLength` rule), the mass (π d²/4 · 7850), the bend check, the body.

**Body.** A swept disk on the filleted centreline, built by the geometry kernel, arcs divided by `Lapin.Geometry/Chords` (one rule for every curve; the hexagonal tubes of `RebarBodies` stay a screen copy only for the 2D-drawn bars). In IFC4: `IfcSweptDiskSolid` with an `IfcIndexedPolyCurve` (3D `IfcCartesianPointList3D`, `IfcLineIndex` and `IfcArcIndex` segments), `Radius` = d/2; IFC2x3: `IfcSweptDiskSolid` on an `IfcPolyline` of the chords (no arcs in 2x3). An `Axis` representation (`Curve3D`) carries the control polygon, the design intent BubbleBIM and Lapin read back.

**Bend check.** A vertex whose two segments cannot take the fillet of the bar's bend radius (the tangent length `r · tan(θ/2)` longer than either neighbouring segment, shared between consecutive bends) or a radius below the mandrel's: listed in the health list and `rebar.describeBar {issues}`; the command still accepts the shape (checks list, never refuse, as the rules' checks), except a degenerate polygon (coincident points, a zero segment), which is refused.

**Fabrication.** `RebarBvbs` writes `BF2D` for a planar bar and `BF3D` for a non-planar one; the schedule marks a bar a format cannot hold ("not in BVBS 2D", "BF3D only"), as #169 asked.

## Relation to what exists

- **Rebar3D (decision 402) stays** as it is: the 2D bars of Rebar 2D are annotations, drawn on sheets, placed in space as a picture. A command **`rebar.toModel {id}`** (S6) turns a drawn bar into a model bar with the same mark, shape and count (its `Rebar3D` positions as control polygons) and **replaces it** (decided 30.11.2026): the drawn bar is deleted in the same undo step, the model bar keeps its mark and schedule row, and the view it was drawn on shows the model bar by projection (S4) with the same label style, so the sheet keeps its picture. The reverse is not offered.
- **Studio sweep stays** a general solid. It is not the bar's engine: the bar's body is built by the rebar module from its own attributes, so the reinforcement identity never depends on a Studio body. "Bar from a path" (S2) accepts a Studio sketch edge or a drafted curve as input and copies its points; it does not keep a link.
- **The schedule** (`RebarSchedule`): one schedule for drawn bars, type stirrups and model bars, by mark; a mark used by a drawn and a model bar with different Ø or length is the same conflict as today.
- **Visibility**: the Rebar category and its subcategories (decision 728, `longitudinal`, `stirrups`, `sets`) govern model bars too, with a new subcategory `free` if the user wants it apart; hidden by default in 3D (decision 403). LOD: model bars are drawn in plans and sections **from LOD 300** (decided 30.11.2026); linked bars keep 400 (decision 404), so a view at LOD 300 shows the project's own model bars but not a linked model's.
- **IFC import**: an imported `IfcReinforcingBar` whose body is a swept disk on a polyline or indexed polycurve can be **recognised** as a native bar (an `IIfcRecognizer` for bars) when its geometry is reproduced within 1 mm (`RecognitionFidelity`); otherwise it stays a reference, as today (S8, optional).

## Stages (tests first in each)

| Stage | Content | Tests written first | Effort |
|---|---|---|---|
| S1 | **The element and its geometry** (engine only): `IfcReinforcingBar` model element, `rebar.addBar {points, diameter, steel?, hooks?, mark?, host?}`, `rebar.updateBar`, `element.delete`; the filleted centreline in 3D, nominal and developed lengths, mass, bend check, the swept-disk body on Chords; save/reopen in `.lapin` (an Arrow table of its own, `points` as a list column); one undo step per command; GlobalIds stable on update | `FreeBarTests`: #169's example (4 Ø16 at 120 mm, arch on a 4.50 m chord with 0.50 m rise as 9 control points; one point moved 0.15 m out of the plane): lengths nominal vs developed against hand values, the out-of-plane bend radius ≥ mandrel 4Ø, a too-short segment listed, coincident points refused, save/reopen identical, undo | M |
| S2 | **Creating in 3D** (UI + engine query): tool "Free bar" in Rebar → Bars: points clicked in 3D on snaps (faces, edges, the work plane), typed coordinates, or "from a path" (a drafted polyline/arc, a Studio sketch edge, an element's axis offset by cover); the ghost is the engine's body (`rebar.previewBar`, same code) | `freeBar.test.ts` (the tool's state), engine preview = body | M |
| S3 | **Editing in 3D**: grips at control points and at segment midpoints (insert a point) on the 3D grip layer; drag constrained to an axis or a plane (Tab), typed distances; properties panel: Ø, steel, bend radius, hooks, mark, host; delete a point | grips round trip, a drag gives one undo step, typed move | M |
| S4 | **Views**: model bars cut and seen in plans, sections and elevations like any body (the hidden-line drawing), labels and balloons by the existing `labelStyle` (bars seen along as lines, cut bars as dots), on sheets and the PDF; selection in 3D and 2D | `FreeBarViewTests`: the arch cut by a section across it shows 4 dots of Ø16, a section along it the curved line; plan by storey range | M |
| S5 | **Schedule and fabrication**: rows in `RebarSchedule` (nominal length as now, developed beside it), BVBS `BF2D`/`BF3D`, "not representable" flag | schedule totals on #169's example; BVBS lines | S |
| S6 | **IFC export** (and the round trip): `IfcReinforcingBar` with `IfcSweptDiskSolid` + `IfcIndexedPolyCurve` (IFC4) or polyline (2x3), `Axis` Curve3D, attributes `NominalDiameter`, `BarLength`, `SteelGrade` (2x3) / type `IfcReinforcingBarType` with `BarSurface`, `Pset_ReinforcingBarCommon`, Lapin's own `Lapin_Rebar` set (mark, steel, bend radius, hooks, developed length); `rebar.toModel` for drawn bars | `FreeBarIfcTests`: export #169's example, read it back with Lapin's reader: same points, radius, length, GlobalIds; schema validity of the entities written | M |
| S7 | **Bar sets along a path or a surface**: a set owning N bars (count or spacing, as `Runs.Positions`), offset along a guide curve or across a surface (curved beams, ramps, stair flights); regenerated with stable GlobalIds | set of 4 at 120 = S1's bars; regenerate keeps ids | M–L |
| S8 | **Host and cover** (optional, #169's "could follow"): bar points as offsets from a host face/edge at the cover, updated when the host moves or changes thickness; recognition of imported swept-disk bars | host moved → bars follow; cover check | L |

**First stage to implement: S1** (engine only, Opus), with #169's example as the golden test. S1 + S5 + S6 already answer the issue's acceptance check (editable non-planar bar, schedule, save/reopen, IFC identity) if S2–S3 are reduced to typed points and a minimal grip; S4 next.

## What stays premium

**Decided 30.11.2026: option A.** The options as they were put:

- **A.** Everything about single bars and sets is free (S1–S8); premium keeps only the **generation from types** (beams, slabs, footings, stairs reinforced from their type's parameters and regenerated), the **optimisers** (cut lengths, waste) and the **section configurators**. Closest to decision 402 with the line moved by one step. *Recommended.*
- **B.** S1–S6 free; S7 (sets on surfaces) and S8 (host-driven cover) premium, with generation, optimisers and configurators.
- **C.** All reinforcement modelling free; premium only for fabrication outputs beyond BVBS (machine formats, bending-shop integrations) and the optimisers.

## The user's answers (30.11.2026)

- Q1. **A**: single bars and sets (S1–S8) free and open; premium keeps only generation from types, the optimisers and the section configurators.
- Q2. **`IfcReinforcingBar` directly.**
- Q3. **From LOD 300.**
- Q4. **`rebar.toModel` replaces the drawn bar** (the view keeps a projection of the model bar).

Tests these answers add: S4 `FreeBarViewTests` a view at LOD 200 draws no model bar and one at 300 draws them; S6 `rebar.toModel` leaves no drawn bar, one undo step restores it, the schedule's row count is unchanged.

## Docs and i18n

`docs/user/rebar.md` (EN and RO): the sentence "Bars of their own in the model … are for the premium Rebar BIM" changes when S1–S6 ship; a section "Free-form bars"; a scene in `scripts/user-docs/scenes.mjs` (the arch, one point moved, the section across); new strings in every language of `ui/src/i18n`; the command catalogue (`node scripts/command-catalogue.mjs`) for `rebar.addBar`, `rebar.updateBar`, `rebar.describeBar`, `rebar.toModel`; `EngineDispatcher.AllowedRemote` for the editing commands.
