# A wall's profile: sketch mode, halftone, and editing it in 3D

Forum topic 392 (benlungu, with an addition by Leo9idas), decisions 1217–1219. What was asked:

1. Entering a wall's profile, every other element turns halftone and cannot be selected, but stays to snap to.
2. The profile's lines in a distinct, high-contrast colour (magenta, as BIM sketch modes do); a project-wide setting for how light
   halftone is (Revit's Halftone/Underlay).
3. The profile edited in the 3D view too; ideally the wall reshaped in place, with grips on its profile's edges and vertices in
   elevation and 3D and the wall following the drag, the sketch staying for typed dimensions, openings and complex loops. The
   same editing model for slab and roof outlines, openings, curtain grids, stairs and railing paths.

## 1. What existed before

- **The profile on a board** (decision 646, `docs/plan-sketch-canvas.md` §6): **Profile…** in a wall's (or curtain wall's)
  properties runs `studio.editWallProfile`, a reference plane standing on the wall's axis (x along the wall, y up from its base),
  marked `wallProfileOf`, the wall hidden there. The top is one drafted polyline; Draft's tools, snaps, grips, constraints and
  dimensions work on it; the side form keeps Gable / Slope / Steps, the table of points and Flat top. **Finish sketch** writes
  `topProfile` in one undo step through `architecture.setWallProfile` / `setCurtainWallProfile`. A curved curtain wall and a
  product without Studio keep the old dialog (`WallProfileDialog`).
- **Boards over the 3D view** (`viewport/sketch/board.ts`, `Draft3D.tsx`, `studio/Board3D.tsx`, `SketchGrips3D`): a part's
  sketch and Studio's sketch on a face already open on their plane in 3D, with the same bar, the CAD commands and grips there.
  The wall profile's board was 2D only (its bar had no way to 3D).
- **Edit scopes** (`platform/scope.ts`): a group, an array, a part, a finish painter or an MEP system isolate what they work on:
  the rest faded in 3D (18 %) and not picked in plans and 3D, still snapped to. Drawings (sections, elevations, reference planes)
  did not respect a scope's picking.
- **Halftone** everywhere was one fixed grey, `#9ca3af` (`Links.Halftone`), and 35 % opacity in 3D; a view with a subject and
  `context: faded` (element views, decision 579) already drew everything else halftone.

## 2. Stage 1, built (decisions 1217–1218)

- **Sketch mode on the board.** `studio.editWallProfile` gives the board view the wall as its subject with `context: faded`
  (everything else halftone in its drawing, on screen and if printed) and `sketch: true`. The board's own lines (drafts with no
  colour, no role or `profile`, not construction lines) draw in the project's sketch colour, flat (`Drafts.Marks`) and in 3D
  (`Drafts.Geometry3d`, `Board3D`).
- **Not selectable, still snapped to.** Opening the board enters an edit scope that includes only the wall, the board and its
  drafts: plans and 3D already obeyed scopes; drawings now do too (`DrawingView`: click, Tab cycling and box selection through
  `inScope`), which also helps every other scope seen in a section. Snapping reads the drawing's lines, untouched. The scope has
  no Done (the board's Finish sketch / Cancel end it); seen from another view its bar offers **Back to the profile**. Undo of the
  board's opening drops the scope with it.
- **In 3D.** **Show in 3D** on the board's bar puts the same board on its plane over the wall (`setWorkPlane`): Draft's commands,
  grips on the top's points, constraints shown, **Open in 2D** back; the rest faded by the scope. The wall itself shows its last
  finished shape until **Finish sketch**.
- **Halftone and sketch colour per project** (Manage → Object styles → Hidden lines): `viewDefaults.halftone` 0–100 (50 = the grey
  Lapin always drew, so nothing changes until it is moved; 0 `#4b5563`, 100 `#e5e7eb`; 3D opacity 0.6 → 0.35 → 0.12) and
  `viewDefaults.sketchColor` (#e6007e by default), through `view.objectStyle` (one undo step) and `Halftones.cs`. Every halftone
  reads it: Visibility / Graphics (links, categories, filters, elements, disciplines, a view's subject), other storeys in plans,
  drafts of halftone links and DXF imports, underlays in 3D, property lines. The edit scopes' 3D fade follows it (18 % at 50).
  The background pen of sections (Cut + near) keeps its own grey: it is a pen, not a halftone.

## 3. Stage 2, built: grips on the wall itself (decisions 1219, 1350)

Built on 07.12.2026 as described below, with these choices: a flat wall shows only its top's two end points (beside its top grip,
which keeps its height or its offset from the storey); in 3D a point is dragged on the wall's plane (`Grip3D.across`) and points are
added and removed from the grips' right-click menu; the 3D ghost is the preview mesh's edges drawn over the view; in an elevation the
top is drawn as the drag would make it (`Grip.trace`). Snapping to the other elements' corners and edges, not to levels by name.


What Leo9idas asks is a direct edit, not a sketch: the wall selected in an elevation, a section or 3D shows grips on its top's
vertices and edges, and dragging one reshapes the wall as it moves, one undo step per drag.

1. **The grips** (UI only): for a selected straight wall with or without a `topProfile`, the top's points mapped to the wall's
   plane (`profileFrame` from its path and base, as the board's) and drawn as grips in 3D (`grips3d` / `SketchGrips3D` style) and
   in an elevation or section that sees the wall square on (its view direction within a few degrees of the wall's normal).
   Vertex grips move a point (Shift keeps its height, 10 mm steps, snapping to levels and the other elements' points); an edge's
   midpoint grip moves the edge up or down; a click on an edge with Ctrl adds a point; a right-click on a vertex removes it.
2. **Live preview**: the dragged top sent as a preview (`architecture.previewWallProfile {id, top}` returning the wall's body
   mesh without committing, the way `studio.dragPreview` serves sketches), drawn ghosted in 3D and as an outline in elevation; on
   release one `architecture.setWallProfile` (one undo step). Throttled to the frame rate; the preview is the engine's (same code
   as the element).
3. **Elevations and sections**: the grips need the view's frame; a developed or skewed section shows none.
4. **Same model elsewhere**: the slab and roof outlines and curtain grids already have grips in plan; the same direct way in 3D
   for outlines is the next candidate, reusing the board's 3D grips.

Estimate: stage 2 is about a week (the preview command and its mesh path in the engine, the 3D grip layer, the elevation
mapping, tests and the guide), so it was not built with stage 1.

## 4. Left after stage 1

- The wall does not change while its board's points are dragged, in 2D or in 3D: only Finish sketch writes it (the in-place grips of
  stage 2 preview it; the board itself does not).
- The board's sketch colour and halftone apply to the wall profile's board only; outline sketches (floors, roofs), a part's
  sketch and Studio's face sketches keep their look (one line each to opt in: `sketch: true` and a faded subject on their view).
- A board opened before this build (saved open, reopened) has no sketch mode until it is opened again.
- Revit's separate "underlay" brightness (another level shown under a plan) is the same halftone here; one setting serves both.

## 5. Open questions, with recommended answers

1. **Should the halftone setting be per project or per user?** Recommended: per project (as Revit), because sheets and PDFs must
   print the same for everyone; a per-user screen-only override can come later if someone asks.
2. **Sketch colour for every sketch mode (floor and roof outlines, part sketches)?** Recommended: yes, the same magenta and the
   same halftone round them, in a follow-up once the wall profile has been tried; it is one attribute per board.
3. **Stage 2 in-place grips: build next?** Recommended: yes, 3D first (the request's main gain), elevation second; slabs and
   roofs after, with the same grip layer.
4. **Should the edited wall show its new top live while the board is open (without the grips of stage 2)?** Recommended: only
   with stage 2's preview command, so the live shape is the engine's and not a UI approximation.
