# Plan: the general-purpose backlog (17.11.2026)

Sources: the open GitHub issues (#4, #13, #14, #23, #28–#40, #63, #67–#69, #71, #74, #81–#83) and the forum round of 16–17.11.2026 (topics 137, 140, 143, 144).
Selection rule: what any BIM modeller needs, in the IFC-native, desktop, MIT spirit of Lapin. Country-, vendor- or specialist-specific requests are out of the core (see "Left out").
Estimates are from the issue texts and a light look at the code; each package starts with a short check against the code and the docs named in it, and corrects this plan where it is wrong.

## Already in flight

| Item | State |
|---|---|
| Forum #140, one door/window type at many sizes | done on branch `feat/instance-joinery-size` (e295c2de), not merged; left: 3D grips, "Change to door" from a bare opening, optional named size variants on the type |
| Forum #143, easy image/PDF scaling | in progress on `feat/easy-image-scaling` |
| #82 (terrain) and #83 (axes) | filed from the forum, planned below |

## Order

Packages are ordered by effort and by what each one unlocks. Packages 1–4 are independent and can run in parallel in separate worktrees; 5 waits for the #140 merge; 6 and 9 share the stair generator; 8 comes before any energy work.

### 1. Housekeeping (#81, #23): hours
- #81: the two wall-clock tests (`RealignmentTests.Five_kilometres_with_five_curves_are_realigned_in_seconds`, `IfcRobustnessTests.Many_native_elements_import_in_linear_time`) measure work, not time: replace the limit with a count of operations or a ratio against a baseline measured in the same run, or move them to a serial collection.
- #23: a `.desktop` file inside the `.deb` and the AppImage (name, icon, categories, MIME for `.lapin`), and the GitHub Release as a mirror of each release (the user runs `gh release create`; Claude is refused it in auto mode). Document the steps in `docs/release-windows.md`'s Linux counterpart.
- Done when: the full suite passes twice in a row under load; a Linux build lists Lapin in a themed menu.

### 2. Type parameters and the IFC export (#30, #32, #31, #29): 2–3 days
- #30 (CYPECAD and any reader that looks only at occurrences): an export option "Also write type properties on each occurrence". The occurrence value wins when both exist. Default off, so exports do not change. Never touches an existing IFC file.
- #32: the type creation dialog takes type parameters (for example `IsExternal`), and every wall made with the type carries them from the start. One undo step; GlobalIds stable.
- #31: answer from the code (what an unchecked boolean writes, per type and per instance), put the answer in the user guide's IFC page and close the issue.
- #29 as an IFC defect, whoever reads it: with Parts "grouped under their element" a wall with openings must still carry its own body (the parts alone are not enough for readers that colour the wall). Test on a wall with an opening and one without; fix in `IfcExport`.
- Not done here: #28 (the CYPECAD reader crash with Space). It waits for a second reader that fails the same way; until then ask the reporter for the CYPE error log and the smallest model that fails.
- Models: engine change, Opus.

### 3. Axes and levels (#83): 1–2 days
- The axis grid field accepts a mix: `100 2*300 200`; a prefix and a suffix per axis group; a `?` hint under the field explaining spaces, `N*` and the accepted labels.
- Several levels at once from a list of heights (same field grammar, one undo step), named by a pattern (`Level {n}`).
- The parser lives in one place and is shared by axes and levels; tested with the cases of the forum thread.
- #37 (link a locked element to an axis or a reference plane) is a separate decision, not part of this package: it needs a dependency between elements, which Lapin does not have; see "Decisions for the user".

### 4. Types between projects (#74): 1–2 days
- File → Import types from a project…: pick a `.lapin`, preview its types with their materials, choose, import. Built on `TypePacks` and `LibraryImports` (same conflict rules as `.lapintypes`: same GlobalId means the same type, a name clash asks).
- Read-only on the source project. One undo step.

### 5. Joinery in plan and 3D (#40, #39): about 1 week, after the #140 merge
- #40: a per-element and per-view state "shown open" (angle or percentage), drawn in plan and 3D from the leaves' swing data in `Joinery.cs`; closed stays the default.
- #39: sliding leaves drawn in different planes in plan (standard sliding symbol), from the leaf kind.
- Use the engine's drawing, so sheets and the PDF match the view; the view's Visibility / Graphics decides what shows.
- #38 (monoblock shutters) is a product type: a candidate for the extensions store, not for the core.

### 6. Stairs (#35, #36): about 1 week
- #35: the upper floor plan shows the landing, the arrival steps and the tread numbers (what lies above the cut of the lower stair, numbered from the stair's own count); `AboveCut` stays as it is.
- #36: a landing placed after a chosen tread, with its own size (L- and U-shaped); the rule section gets the fields; `StairPlan` and `StairBuilder.FlightProfile` follow. The continuous-slab rules of `docs/spec-stairs.md` must keep holding (tested by rays and sampling).
- Start with the spec: `docs/spec-stairs.md` first, then tests, then code.

### 7. The wall tool (#63, #68): 1–2 weeks
- #63: change the location line of an existing wall (the wall keeps its geometry; its axis moves), and arcs drawn on any of the five lines, not only the core centre. Joins, openings and layers recompute; GlobalIds stay.
- #68: in the tool, rectangle, circle, ellipse and spline modes; pick a line or a shape (keep, remove or hide it); two lines and a wall between them.
- Reuse "Convert to… → Walls" for the shapes; one rule for every curve (`Chords`).

### 8. Thermal values (#67): 2–3 days
- A derived U-value (R = Σ d/λ + Rsi + Rse) on wall, slab and roof types: shown in Properties, schedules and tags, exported as `ThermalTransmittance`; surface resistances configurable. Derived on every ask, not stored.
- λ values in shipped materials are marked indicative; the user's own values win. No norm table inside the core.

### 9. Ramps (#4): 1–2 weeks, after package 6
- A parametric element like the stair: slope as ratio or percent with a warning past an accessible limit (a value the user sets), width, flights and landings (straight, L, U, switchback), handrails from the railing designs, plan symbol with the arrow and the slope, section cut. Escalators and walkways stay out of the first stage.

### 10. Terrain (#82): several weeks, in stages
Start from `docs/spec-terrain.md` and `docs/plan-site-works.md`, and mark what is already there.
- T1 irregular boundaries: terrain from any closed outline.
- T2 contour lines with exact elevations and numeric slopes.
- T3 vertical point editing in 3D (gizmo and a typed elevation), as one undo step.
- T4 roads, paths and pads that cut or follow the terrain; sub-regions for materials without changing geometry.
- T5 cut-and-fill volumes for a pad or a graded region.
- Each stage is a plan-and-test round of its own.

### 11. Symbols (#69, points 5–8): 1–2 weeks
- Folders of layers, the useful Draft/Annotate tools inside the editor, 2D constraints like Studio's sketches, clickable non-printing controls on placed symbols. Follows the "configurable by drawing or by formulas" rule.
- #71 (the drafting table): check against 0.1.1335, where Annotate → Table shipped with formulas, references, merging and borders; narrow the issue to what is missing, or close it.

### 12. Visualisation, the general parts (#14, #13)
- #14: shadows on storey plans (cast from the uncut bodies) and in developed sections; fix the even-odd overlap of coplanar shadow areas.
- #13: the user's own pictures as entourage kinds, kept in the project; variation and mirroring.
- Bloom and cascaded shadows (#15) wait for a user need.

### 13. Wall profiling (#34): first split
- The issue bundles several requests and a test model (attached zip). Read the model, split the issue into small ones (profile editing, top and bottom linking to physical elements, and so on), and plan each one separately.

## Left out of the core (and where each goes)
- #38 monoblock roller shutters: the extensions store, as a sunshade type published by an author.
- #25 energy export to OpenStudio/EnergyPlus: a separate module or extension, after #67 and the daylight work.
- #26 Eurocode member checks: a separate module; the norm values are the user's own, so the core only keeps the solver.
- #11 and #12 daylight studies: a free specialist module (`docs/plan-visualisation.md` §5), on request.
- #28 CYPECAD reader crash: see package 2.

## Decisions for the user
1. #37, linking a locked element to an axis or reference plane: do we want an element-to-element dependency in the model? It would be reused by many features, but it is an architecture decision and not small.
2. Named size variants on a window or door type (Rychlas' "subtypes"), on top of #140: yes or no.
3. #23, GitHub Releases: do you keep the manual mirroring, or do we add a script you run?
4. The order of the packages, and how many run in parallel.

## How each package is run
- Branch per package, made with `--no-track`; commit without a Claude co-author line, by explicit paths; no push without the user.
- Tests first: the cases come from the issue text and the forum thread.
- Engine changes, geometry and architecture: Opus. Interface, docs, translations, guide scenes: Sonnet. Searches: Haiku.
- A user-visible change updates `docs/user` and `docs/user/ro`, its scene in `scripts/user-docs/scenes.mjs`, all languages in `ui/src/i18n`, a paragraph in `docs/history.md` and a row in `docs/decisions-pending.md`; `node scripts/command-catalogue.mjs --check` when a command changes.
