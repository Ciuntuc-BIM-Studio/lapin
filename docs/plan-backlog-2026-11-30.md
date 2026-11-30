# Backlog triage, 30.11.2026 (round C): analyses

Thirteen requests read in full and checked against the code on `origin/main` (61df71e32, after release 0.1.2322 = 210b8aa83). For each: whether it is already possible (with the steps), what to build, effort (S ≤ 1 day, M a few days, L a week or more), options and a recommendation, the decisions it touches, and a draft reply (in the final report of the triage, not here). Only one item was changed in code: #196 (a real gap, decision 930).

| Item | Request | Verdict | Effort |
|---|---|---|---|
| GitHub #169 | Free-form 3D rebar, editable centerlines, IFC | Missing; premium side of decision 402 | L |
| GitHub #161, #170 | India and Thailand packs, modular | Half exists as data today; three engine pieces missing | S–M each piece |
| Forum 315 | Mouse buttons configurator | Already possible without the middle button; a custom style is missing | S–M |
| Forum 313 | Style Manager for doors and windows | Types, marks, data exist; separate 2D/3D representations missing | L (staged) |
| Forum 294 | Mask for furniture in plan | Missing (finish hatches show through furniture) | M |
| Forum 319 | Blender LiveSync | Planned (S6, decisions 785/920), not built; the user's add-on reads `.lapin` itself | M–L |
| App #184 | Move a false ceiling's grid, outline kept | Engine has it (`origin`, `gridRotation`); no UI | S |
| App #186 | Dimensions follow drafted lines | Done (3b0090841, shipped in 0.1.2058); the user's questions unanswered | – |
| App #190 | Real altitudes, ±0.00 tied to an altitude | Done (decision 867, shipped in 0.1.2322) | – |
| App #191 | Variable thickness / leaning walls | Lean and top/bottom taper done (shipped in 0.1.2322); taper along the length (L3) not | L for L3 |
| App #196 | Drag in Autodesk colour books | Drop worked, but only Adobe's binary .acb was read; AutoCAD's XML .acb gave "no colours". Fixed | S, done |

---

## GitHub #169: native 3D free-form rebar

**What exists.** The open `rebar` module (`engine/src/Modules/Structure/Lapin.Rebar`) draws bars as annotations on a view (`LapinRebar`, `LapinRebarRun`, `LapinRebarSet`), places them in space on demand (`Rebar3D.Bars`: the drawn shape laid on the view plane at depths from the host's cover) and shows them as swept tubes in 3D (`rebar.bodies`). By decision 402 these 3D bars are screen drawings: not selectable, not cut, not exported. `IfcReinforcingBar` from a linked or imported structural IFC are references with their bodies, free. The bars as model elements of their own (generated from types, cut in sections, exported as `IfcReinforcingBar`) are the premium `rebar-pro` (`docs/plan-rebar.md`, "Modulul rebar-pro"), which does not exist yet: there is no `../lapin-rebar` repository.

**Already possible, partly.** A bent bar as a Studio sweep exported as a reinforcing bar:

1. Draw the centreline as a drafted polyline or arc on a section or elevation view, and a circle of the bar's diameter on a view across it.
2. Studio → Sweep (SW): pick the path, then the circle.
3. In the solid's properties, IFC class `IfcReinforcingBar` (Studio writes it as `exportAs`).

It exports as an `IfcReinforcingBar` body, but the path is planar (drafted on one view), it has no diameter, grade, bend radius or mark as reinforcement properties, and it is not in the bar schedule. So the issue's acceptance check (non-planar edit, schedules, identity) is not met.

**What to build.** A `LapinFreeBar` (or `IfcReinforcingBar` native) element: a 3D polyline of control points (`points: [[x,y,z]…]`), `diameter`, `steel`, `bendRadius` (from the rules' mandrel by default), hooks, `mark`, optional `host`; the body a swept disk on the filleted centreline (`IfcSweptDiskSolid` with `IfcIndexedPolyCurve` arcs in IFC4); grips at the control points in 3D (the 3D grip layer exists for Studio); a check that refuses bends tighter than the mandrel; lengths nominal (control polygon + hooks) and developed (filleted) as `RebarShapes` already does in 2D; schedule rows by mark (the BVBS export says which shapes it cannot write: BVBS has no 3D shapes beyond `BF3D`); cut in plans and sections like any body; sets along a path or a surface later.

**Options.**
- A. Do it in the premium `rebar-pro`, as decision 402 drew the line (bars as model elements are premium). Coherent, but nothing exists yet and the user's priority decides when.
- B. A narrow open "free bar" now (single bars, editable 3D centreline, schedule, IFC), with types, generation, optimisers and configurators staying premium. Moves the line of decision 402 again.
- C. Studio route only: let a Studio sweep carry reinforcement properties and enter the schedule. Smallest, but mixes Studio with reinforcement and still planar.

**Recommendation.** A, unless the user wants the free edition to export reinforcement; then B with the boundary written down (single bars free, generated bars premium). Either way the first proof is the issue's own example (4 Ø16 at 120 on a 4.50 m chord, 0.50 m rise, one point moved out of plane, save/reopen, IFC round trip). Effort L.

**Conflicts.** Decision 402 (premium boundary); `docs/plan-rebar.md` ("IFC (premium)" in what is left). Needs the user's decision.

---

## GitHub #161 (India) and #170 (Thailand): modular national packs

**How it works today** (`docs/plan-national-packs.md`, decision 869, stages N0–N3 done):

- **Rules packs** (`.lapinrules`, `RulePacks.cs`): sections registered by modules (`stairs`, `rebar`, `roofs`, `bolts`, `loads`, `climate`, `accessibility`), metadata `country`, `edition`, `language`, `sources`. Duplicate Lapin's pack in Manage → Rules, edit, export, import. A missing value is filled from Lapin's (`Check` fills defaults), so a partial pack already works *per value*; a project uses **one** pack.
- **Store kinds** (`ui/src/platform/extensions/manifest.ts`, `lapin-extensions/tools/lib.mjs`): `rules` (always `"indicative": true`), `standards` (`.lapinstandards`: line types, text and dimension styles, layers, and material standards with hatches), `barShapes` (requires `rebar`), `profiles`, `hatches`, `symbols`, `types`, `parameters`, `mapping`… A manifest's `requires` hides it when the edition lacks the module (`runnable`). No `collection` kind.
- **Notation** (decision 864, `Notations.cs`, `RebarNotation.cs`, levels domain of decision 867): domains with presets written in code (rebar: ro, uk, us, cc; levels: NGF, MN75, NHN); the project's own values over a preset. Not yet in a pack (stage N6).
- **Reinforcement steel** is a label: `RebarRuleSection.steels` is a list of strings; the design's fyk is a separate analysis setting (`DesignSettings`, 500 MPa default). Diameters, mandrel and hook tails are pack data.
- **Loads** (N1): factor sets in the EN shape (γG,sup, γG,inf, γQ, ψ, ξ, 6.10/6.10a-b, γd). **Profiles**: `ProfileStandards.Known` groups "IS"; tables are imported by the user (profile libraries).

**What an India or Thailand pack can hold today, as data, with no code:**

| Part | Today | India | Thailand |
|---|---|---|---|
| Stairs, ramps | `stairs` section | NBC 2016 values | ministerial regulation values |
| Reinforcement steels, diameters, mandrel, hooks | `rebar` section (labels) | Fe415, Fe500, Fe500D, Fe550; IS 2502 hooks | SR24, SD30, SD40, SD50; RB6–RB9, DB10–DB32 |
| Imposed loads qk | `loads.imposed` | IS 875-2 | DPT/regulation values |
| Wind by city | `climate.regions` (vb0) | IS 875-3 Vb per city | DPT 1311-50 per province |
| Accessibility | `accessibility` | NBC / Harmonised Guidelines | Thai accessibility regulation |
| Material hatches | `.lapinstandards` (kind `standards`) | IS 962 drawn from its principles | Thai office practice |
| Rebar notation | project setting only (domain `rebar`: count, symbol, step templates) | `12 Ø @ 150 c/c` (preset `cc` close) | `4-DB16`, `RB9 @ 150` |

**What needs engine work (by size):**

1. **N6, notation presets in a pack** (S): a `notation` section in `.lapinrules` (or in `.lapinstandards`) holding `{domain: {key: template}}`, applied as a preset. Unblocks `in-notation` and `th-notation`.
2. **The symbol by steel** (S, #170's "RB/DB follow the bar"): today the diameter is written `RebarShapes.Dia(d, notation)` with tokens `symbol` and `d` only, so one symbol for every bar. Give the `diameter` template the `steel` token, so `{= if(steel == "SR24", "RB", "DB")}{d}` works, or (clearer for users) a per-steel symbol in the rules' `steels` (`[{name: "SR24", symbol: "RB"}, …]`, a plain string staying valid). The second is the one users can fill without formulas. Then `4-DB16` is count template `{count}-`, symbol `DB`.
3. **Explicit load combinations** (M, #161's IS 456 Table 18, and Thai WSD/USD): a `loads` set given as a list of combinations, a factor per action group (`[{name, factors: {G: 1.5, Q: 1.5}}, {G: 1.2, Q: 1.2, W: 1.2}…]`) beside the EN shape; golden `CombinationTests` keep EN and CR 0 unchanged.
4. **Stacked packs per project** (M): an ordered list (Lapin → country parts → office → project edits), each section read from the topmost pack that has it, Manage → Rules showing the source of each value; one pack today = a list of one, no upgrade. Needed for "take only what you need" with several parts at once.
5. **A collection manifest** (S–M, store and lapin-extensions): `kind: "collection"` listing part ids with checkboxes, or a `country-in` tag and a store filter. The tag needs no schema change and is enough at first.
6. **Steel grade linked to properties** (M, #170's question): a steel in the rules gets `fyk` (and `ductility`), and the concrete design takes fyk from the bar's steel when the project says so. Today the honest answer is: the grade is a modelling label; design uses its own fyk.

**Who writes the content.** As for Sweden (answer 2 of 25.11.2026): the country's user enters the values, Lapin supplies the structure, the template and the review. @parikshit99 offered to supply the Indian values; @buildsmart888 asked for a template and a contribution workflow. The workflow already exists: duplicate Lapin's pack, edit, export `.lapinrules`, pull request to `lapin-extensions` (manifest with `country`, `edition`, `sources`, `indicative: true`, licence CC0-1.0 or CC-BY-4.0); Claude reviews, the user approves, `tools/publish.mjs` signs. The guide already has it (`docs/user/rules.md`, "A pack for your country", stage N0); what is missing is a ready template: an `examples/national-pack/` folder in `lapin-extensions` (a manifest with `country`, `edition`, `sources`, and a `.lapinrules` with the sections empty and commented) (S).

**Licences.** BIS standards and the NBC are BIS copyright; TIS standards are TISI's, EIT 011008 is the Engineering Institute of Thailand's (sold); DPT standards are a government department's (public, but check their terms). Never copy text or tables; single values typed with their source named are facts; keep packs small, every value sourced, `indicative: true`. MoHUA's Harmonised Guidelines and Thai ministerial regulations (published in the Royal Gazette) are government publications and generally free to cite. IS 808 / TIS profile tables: not shipped; users import a producer's table they are licensed to use.

**Recommendation.** Answer both issues with the data parts they can contribute now (the table above), and build, in order: N6 notation in packs + the per-steel symbol (S+S, one branch, #170 phase 1 complete), then explicit combinations (M, #161's IS 456), then stacked packs (M) and the `country-*` tag; the steel-to-fyk link when someone asks for design with Thai or Indian steel. Effort: phase 1 S–M; all of it about two weeks. **Conflicts:** none; it continues decision 869 option A (extend `.lapinrules`, not a new bundle kind). The country-neutral base (#161's last point: Lapin's built-in values become neutral, Romania an optional part) changes what every new project gets and needs the user's decision.

---

## Forum 315: mouse buttons configurator

**Already possible.** Lapin has navigation styles (decision 516, `ui/src/app/navStyle.ts`), chosen from the status bar (bottom left) or File → Preferences. Two of them need no middle button:

- **Lapin** (the default): left drag orbits, right drag pans, the wheel zooms; Alt + left drag selects a region. In plans and sections any button but the left pans, so the right button pans there too.
- **Rhino-like**: right drag orbits, Shift + right drag pans, the wheel zooms.

Rychlas already pointed to it in the topic.

**What to build.** A **Custom** style: the same table as data (`drags`, `pan2d`, `clicks`, `wheel`), edited in Preferences → Navigation as rows "Orbit / Pan / Zoom / Region: button + Shift/Ctrl/Alt", started from any built-in style, kept in the preferences, refused when two rows are the same gesture or the left click with no modifier is taken from selection. Zoom by drag needs no new code (the Blender-like style has it). Strings in the 15 languages, guide page, a vitest on the conflicts. Effort S–M.

**Options.** A: Custom style as above (recommended: it is the user-configurable principle applied to data that is already a table). B: add one more preset ("No middle button": Ctrl + right orbits, right pans). Faster, but the next mouse will ask again. **Conflicts:** none (decision 516 said "only control mappings"; a custom mapping is the same thing).

---

## Forum 313: Style Manager for doors and windows

**What exists.** Joinery types (`IfcDoorType`, `IfcWindowType`) with the configurator (`JoineryDialog.tsx`, `Joinery.cs`): size, frame, sash, panels with operations (side-hung, tilt-turn, bottom/top-hung, pivots, sliding, folding, double-acting; doors swing, double-acting, sliding, folding), meeting leaves, boards, reveals, sills, surrounds, thresholds, materials per part including hardware, a **Mark** on the type, and data fields (U, g, safety glass, FireRating in `Pset_DoorCommon`/`Pset_WindowCommon`, fittings; `JoineryData.cs`). Schedules group by type and mark. Drawings: one procedural engine (`JoinerySymbols`: plan, elevation inside/outside with the makers' or DIN 1356 convention, section), plan detail by the view's level of development (`sillsInPlan`, LOD 200/300+), the configurator previews the engine's drawings and 3D. Types travel as `.lapintypes` and through the library. Frames already follow the wall (the opening is cut through the wall's section; reveals take the wall's finish).

**Missing.** (1) A classification separate from the geometry (category → family → kind, with fields shown per kind: no handing on a fixed light); (2) several 2D symbols and several 3D representations per type, chosen by the view or LOD without touching the element (`docs/plan-user-extensibility.md` §1.1 lists joinery symbols as "procedural, in code"; §3.5 did the same for furniture with `planSymbol`); (3) pocket doors (the leaf sliding into the wall: a cavity cut in the wall's core and a cassette frame); (4) hardware positioned on panels (today hardware is a material role, not placed parts); (5) performance and 4D/5D data on the style (fire and U exist; acoustic, operation automatic/manual, cost item not).

**What to build, in stages.**
1. Classification and fields (M): a `category`/`family` on the joinery type (codes after the attached taxonomy, e.g. Hinged & Swinging / Sliding / Pocket / Folding / Pivot), the configurator hiding fields that do not apply, a default mark pattern per family (`D-{n}`, `W-{n}`, through the notation mechanism).
2. Representation per type (M–L): `planSymbol` on a joinery type, as furniture has (a saved symbol of the user's, drawn at the opening, mirrored by handing), and a choice per LOD between Lapin's procedural symbol and the user's; same for a 3D model (a Studio family or a GLB replacing the body at a given LOD, the opening's cut unchanged). Lapin's symbols stay the default with the same output.
3. Pocket doors (M): a new door operation `pocket-left/right` with the wall cavity, plan symbol cutting the wall, IFC as a sliding door (`SLIDING_TO_LEFT`) with the cavity as an opening element.
4. Hardware as placed parts (M): handle, hinges, closer positioned on panels from a small catalogue, in 3D at LOD 350+.
5. The Style Manager dialog itself (M): browser of styles by category on the left, the configurator in the middle, the preview (plan, section, detail, 3D) attached, as the mockup shows. Much of it is the existing dialog reorganised.

**Recommendation.** Ask Leo9idas which hurts most today, then stages 1 and 2 first (they give the "define once, switch the symbol without remodelling" value), 3 next. Total L. **Conflicts:** none; stage 2 is the extensibility rule (extend, never break). The mockup and the taxonomies (zip attachment) should be read before stage 1 and kept with the plan.

---

## Forum 294: a mask for furniture in plan

**Checked.** Furniture draws its plan as lines (`FurnitureModule` → `ElementGeometry` plan items, or the user's `planSymbol`). A room's floor finish hatch is a `ViewMark` with `Under = true` (`Rooms.FinishHatchMark`): drawn under the model's pens but not clipped by anything over the floor, so the parquet or tile hatch runs through beds, tables and sanitary objects. The slabs' own floor hatch (`SurfaceHatches`, forum 259) is hidden by "anything seen nearer"; the finish hatch is not. No fill for furniture in plan exists; `entourageFill` (decision 341) fills people, cars and plants in elevations and sections only.

**Not possible today**, except turning the finish hatch off for a room (room properties, Finish hatch) or for the view style (Manage → View styles, Finish hatch).

**What to build.** A plan mask for furniture, equipment and sanitary objects: the outline of the piece's plan (its footprint, or the closed outer loop of its symbol) clipped out of the `Under` marks (finish and floor hatches, room fills), and an optional fill colour. Settings: per view style `furnitureMask` (on by default for new projects only; an old project draws as it did), per type a fill colour or none, overridable in Visibility/Graphics by category (fill as for other categories). Engine: a `PlanItem` kind `mask` (closed outlines), the plan renderer subtracting masks from `Under` marks before drawing (the PDF, DXF and sheets get it because the engine draws). Effort M. Tests: a room with parquet and a bed (no hatch segment inside the bed's outline), the fill, the default off for old projects.

**Options.** A: mask by default in new projects, fill optional (recommended). B: a fill colour only (white masks too), simpler but every type needs it set. **Conflicts:** none; the old look stays for existing projects (no upgrade, a default off when absent).

---

## Forum 319: Blender LiveSync

**What exists.**
- Mesh export (`project.exportMesh` over the protocol, File → Export mesh): GLB/glTF with each element's `globalId`, `ifcClass`, type and storey in `extras`, materials with PBR maps (S1), lights (S2), the 3D view's visibility; also USD, OBJ, DAE.
- IFC export (Blender's Bonsai reads it; `BonsaiStyles.cs` writes and reads Bonsai's styles).
- Speckle send and receive (`speckle` module, decisions 807/809, local server for now); Speckle has its own Blender connector.
- `lapinbim` (Python, standard library only, Python ≥ 3.11, MIT): runs inside Blender's Python, `lapin.connect()` finds the running Lapin, `lapin.call("project.exportMesh", …)` gets the GLB bytes, `lapin.on("diff", f)` reports every change.
- The plan: `docs/plan-render.md` S6, decisions 785 (a live link, glTF then the session's diffs, GlobalIds kept) and 920 (the return path for furniture; the add-on probably GPL, in its own repository; engine and protocol MIT). Not built.

**The user's add-on** (Lapin IFC Sync V29, `bl_info` Blender 5.3, by the poster): it opens the `.lapin` zip, reads the Arrow tables with `pyarrow` and rebuilds walls (mitres), roofs, rafters, gutters, members and openings in Blender itself, polling the file's mtime; IFC through IfcOpenShell as a fallback. It works, but it re-implements Lapin's geometry (it will drift from what Lapin draws: joins, layers, openings, curved walls, every new element), depends on format 3's internal tables (not a public interface), and installs `pyarrow` with `pip` silently on first load.

**Options.**
- A. **S6 as planned**: a Blender add-on on `lapinbim`: connect, fetch the GLB of the view (engine geometry, identical to Lapin's), keep objects by GlobalId, on each `diff` re-fetch only the changed elements. Engine: an `ids` option on `project.exportMesh` (S) so a diff costs only its elements. Add-on: M. Return path for furniture (decision 920 stage 2): M.
- B. Help the poster turn his add-on to option A: replace the Arrow reader and the geometry by `lapinbim` + GLB; Lapin provides the `ids` option and a small example (`python/examples/blender_sync.py`). Least work for Lapin, and his add-on stays his (GPL is then his choice, and decision 920's licence question goes away for Lapin).
- C. Speckle: Lapin → Speckle → Blender connector. Works without new code where the connector supports the server's version; not live per edit, and needs a Speckle server.

**Recommendation.** B now (answer the poster: the protocol and GLB are the stable interface, `.lapin` tables are not; offer the `ids` option), A as decision 920 already plans, built on the same pieces. Effort: the engine option S; an add-on of ours M–L. **Conflicts:** decision 920's licence question (GPL add-on in its own repository) is unchanged; reading `.lapin` directly is not forbidden but unsupported (format 3 may change).

---

## App #184: move a false ceiling's grid, keeping its outline

**Checked.** The engine already keeps a grid origin and a turn per ceiling: `architecture.updateCeiling {id, origin: [x, y]}` (null: centred again) and `{gridRotation: degrees}` (`Ceilings.cs` 177–179; the grid is laid from `origin`, by default the outline's middle less half a cell). The properties panel (`CeilingSection` in `ui/src/modules/architecture/Ceilings.tsx`) has no field or grip for either, so today it is reachable only from Python or MCP:

```python
import lapinbim as lapin
lapin.connect()
lapin.call("doc.execute", {"command": "architecture.updateCeiling", "args": {"id": "<ceiling id>", "origin": [2.15, 3.40]}})
```

**What to build** (S): a grid-origin grip (a cross at the origin, dragged with snaps: the grid moves, the outline stays), Grid offset X/Y and Grid turn fields in the ceiling's properties with "Centre the grid" to reset, the guide (ceilings section, EN and RO) and its scene, strings in 15 languages. Check that Move/Rotate of the ceiling carries the origin with it.

**Recommendation.** Build it: small, consistent with decision 192 and the audit's M4 (grid turn). No conflicts.

---

## App #186: dimensions follow drafted lines

Done: 3b0090841 (24.11.2026, decision 838), in 0.1.2058 and later. The user replied twice (25.11 and 26.11) asking whether suggestions in the app are visible on the forum and where to post them: unanswered. Only a reply is needed.

## App #190: real altitudes

Done: decision 867 (`docs/plan-level-datums.md`, S1–S6 and the leftovers), commit 1f256a18d, in 0.1.2322 (the user had 0.1.1958). Steps: Manage → Location → Levels: **Levels written as** (Relative, Altitudes, Both), **Zero storey**, **±0.00 =** 650.00; per view **Levels** in its properties; on a sheet **Levels in its views**; notation preset **France (NGF)**; IFC writes `IfcBuilding.ElevationOfRefHeight`. Guide: `docs/user/levels.md`, "Relative or absolute levels". Only a reply (in French).

## App #191: variable wall thickness or inclination

Done in part, after the first reply of 25.11: **Lean** (L1, L1b) and **Thickness at top** (L2), commits 4fa8a7b7f and d5d8a641b, in 0.1.2322. Steps: select a straight wall → Properties → **Lean** (degrees from vertical; **Lean from** Base/Top/Mid-height; **Openings in a leaning wall** Follow/Plumb); **Thickness at top**, **Face that stays plumb**, **Layer that tapers**; the same in Wall types and on the Wall tool's bar. Not yet: thickness varying **along the length** (L3, L: the join solver needs general face lines) and leaning curved walls, walls with a profile top or a roof top (L4, M). The earlier reply ("no tapered or leaning wall type yet") is out of date: a follow-up is due.

## App #196: Autodesk colour books

**Checked.** Decision 919 (in 0.1.2322) added "Import colours from a file…" and dropping a file on a palette (`ColourField.tsx`, `PaletteEditor`; the desktop window has `dragDropEnabled: false`, so HTML drops reach it). But `colourBooks.ts` read only Adobe's binary colour book ("8BCB"). AutoCAD's `.acb` is XML (`colorBook` → `colorPage` → `colorEntry` with `RGB8` red/green/blue), which fell through to the text reader and gave "No colours found". And the import button was shown only under the project's palette, though decision 919 says both.

**Fixed** (decision 930, branch `docs/triage-c`): `parseAutocadColourBook` reads the XML book (entries only, not `pageColor`; encrypted entries, `RGB8Encrypt`, left out: AutoCAD's licensed books are encrypted and cannot be read), and the button shows under every palette. vitest `colourBooks.test.ts` (+1); guide interface.md EN and RO. Not checked on Windows by hand: worth a real RAL CLASSIC.acb dropped in the next Windows test.

---

## What needs the user's decision

1. #169: free 3D bars stay premium (decision 402) or a narrow open free bar.
2. #161: a country-neutral base (Lapin's built-in values neutral, Romania an optional pack).
3. Order of work for the packs (proposed: N6 + per-steel symbol, then explicit combinations, then stacked packs).
4. 319: answer the add-on's author with option B (his add-on on `lapinbim` + GLB) and add the `ids` option to `project.exportMesh`.
5. 313: whether to start the joinery classification and representations now (L, staged).
6. 294: the furniture mask on by default for new projects.
