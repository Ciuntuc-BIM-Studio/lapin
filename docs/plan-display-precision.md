# Precision against display speed (decision 203)

Asked for on 31.10.2026, after the analysis of where geometry should live (CPU or GPU): the geometry stays in the engine, on the CPU, in double precision; the GPU only draws. What the user cares about is precision against display speed, managed from the engine. Three steps, all done.

## 1. One rule for curves: the chord's error, not a fixed angle

Lapin's bodies are polyhedral (manifold's booleans work on meshes), so a curve becomes straight pieces when its body is built. Each place used to pick its own fixed step: arcs of walls and beams every 5°, drafted arcs and Studio profiles every 5.6° or 7.5°, revolutions every 10°, fillets in 12 steps, IFC circles in 24 sides, pipes in 12, Studio primitives in 32. A fixed angle is wrong both ways: a 10 m curved wall at 5° strays 12 mm from its arc; a 50 mm pipe at 5.6° has 64 sides.

`Lapin.Geometry/Chords` is now the one rule: a chord strays at most `Tolerance` (1 mm) from its arc; a step turns at most `MaxStep` (15°, under `Tessellator.CreaseDeg`, so a round surface draws no line between its facets: a circle has at least 24 sides) and at least `MinStep` (0.5°, reached past a radius of about 105 m). It is used by:

- `PathCurve.Stations` (curved walls, beams, footings, curtain walls: their plan, body and IFC axis);
- `Shapes.Polylines` (drafted circles and arcs, the outlines and paths Studio builds on; an explicit `maxAngle` keeps the old behaviour for a caller that asks);
- Studio's revolutions (at the profile's point farthest from the axis), primitives (round ones at their largest radius; a shell's inside takes its outside's sides, so its walls stay even) and fillets (`Features`);
- IFC import: circle and ellipse profiles, circles, trimmed arcs, three-point arcs, revolved areas, cylindrical surfaces and edges of advanced B-reps; swept disks (bars, pipes) by the rule too but at least 8 sides and up to 45° a step (a rebar cage is thousands of them);
- MEP pipes, risers, tees and bends; roof downpipes, snow guard tubes and half-round gutters; round columns and beams (`Frames`); `Prism.Cylinder` when no count is given.

Left as they were, on purpose: the barrel roof's strips (7.5°: each is a roof plane with its own covering, not a tessellation), symbols drawn in plan (trees, fixtures' details, markers), loft resampling and sweep stations (twist and growth, not curvature), road stations.

The rule is a constant, not a setting: the same project gives the same geometry on any machine at any time, so undo, sessions shared with guests, booleans, GlobalIds and quantities stay stable.

**A small body's tighter rule (31.12.2026).** A flat 1 mm is coarse for a small part: SolidCraft's leaves, flat ellipsoids 124 × 46 × 8 mm, came in 5.9 % short, their nearly flat sides cut by one chord sagging up to a millimetre against a 4 mm half-thickness. So a body's curves are laid by `Chords.ForBody(smallestExtent)`: a chord strays at most min(1 mm, 1/100 of the body's smallest extent), never under `Chords.Floor` (0.01 mm, so a degenerate body cannot make its curves endless); `MaxStep` and `MinStep` hold as before. The tolerance in force is `Chords.Current`, held per flow of work (async-local: parallel builds never see each other's, work started inside a scope inherits it), and a scope never loosens a tighter one already in force. A body whose smallest extent is 100 mm or more keeps exactly 1 mm, its points bit for bit as before (walls, slabs, pipes, beams are unchanged). A round part gains no sides: a circle of a radius up to half its body is already at the 15° step under either tolerance, so a 2 mm pin keeps its 24 sides; what gets finer is a curve flatter than its body (a leaf's sides, a shallow dome on a small part), at most down to `MinStep`. Applied to IFC's advanced B-reps and so to STEP's solids (`IfcModel.AdvancedBody`: the body's box read from its vertices, its curves' and NURBS surfaces' control points and its spheres' and tori's boxes, before a curve is laid; each edge's points cached by edge and tolerance). Not applied to surface models (no thickness to measure), to Studio's solids and parts (their round primitives are already at the 15° step; their profiles are laid before the body's size is known) nor to the other IFC solids (extrusions, revolutions, swept disks: their curves are profiles and circles, at the 15° step at that size). Measured on SolidCraft's samples (`StepTessellationTests`): the leaves from −5.9 % to −0.38 % (6 084 triangles each to 13 358), the loft from −1.14 % to −0.28 %, the chamfered holder from +2.13 % to +1.48 %; round pins, rings and the lid unchanged; every body of 100 mm or more (the room's sofa, cushions, pot) bit for bit the same.

What it changes: a 10 m radius wall gets 223 sides a circle (it had 72) and is within the millimetre; a 50 mm pipe gets 24 (it had 12, folding 30°, with a line drawn between each facet); a 0.5 m Studio cylinder is within 0.3 % of the true volume (32 sides lost 0.6 %). An IFC file whose curves are already triangles (most exported models) is unchanged.

## 2. Coarser copies for the screen

`Lapin.Geometry/MeshSimplify` makes coarser copies of a heavy part (256 triangles or more): Garland and Heckbert's edge collapse by quadric error, the vertices welded, the error measured as the mean squared distance to the planes of the triangles merged (by their area), collapses that would fold a triangle or join two sheets refused (the link condition), open edges held by a plane across them. One pass makes every level: it collapses up to 1/400, 1/100 and 1/25 of the part's box diagonal, each level kept only when it has at most 60 % of the triangles of the last one kept. The error a copy says it has is then measured, not the target: every original corner's distance to the copy's triangles round the vertex it went into (the quadric's error is a mean, and a chord sagging across a curve strays more than the corners moved; the measure is about 1.7 times the target on a sphere). A copy travels as three corners a triangle and its edges (open, or folded past 40°), with no normals or indices: half the weight. A model solid's copy (and a terrain's) travels with no edges: it draws the part's own, as the seams left them, and its silhouettes, which it holds within its error (GitHub #201, decision 2150: a copy's own folds drew a curved wall's flats far off and the joints the seams hide).

`Session` adds them to every render part it sends (`RenderPart.Lods`: `RenderLod` {error, positions, normals, indices, edges}), shared meshes included. A sphere of 1 m in 4,828 triangles gets copies of 814, 202 and 42 triangles, straying 15 mm, 61 mm and 221 mm (`DisplayPrecisionTests`).

The interface (`ui/src/viewport/lod.ts`) numbers a copy's corners and shades it smooth across folds under 40° (`creasedNormals`): shaded flat, a copy showed its facets in the light even where its outline was within a pixel. It draws, for each part, the coarsest copy whose error, at the part's nearest distance (perspective) or at the view's scale (orthographic), covers at most the quality's pixels. An element drawn on its own has a group per copy and shows one; an instance of a shared mesh is written into the InstancedMesh of its copy and is nothing in the others (`instancing.ts`; chosen again at most every 150 ms while the camera moves, and once more when it stops). Copies are never picked: a click and the face tools meet the part itself (an instance far away is picked on its copy, its id the same). The walker, exports, drawings and quantities use the part itself.

## 3. Display quality, the project's

View → Display quality: **Fast** (3 pixels), **Balanced** (1 pixel, the default) or **Precise** (every part as it is). Kept on the project (`displayQuality`, `project.setDisplayQuality`, one undo step); it changes only what the screen draws.

## Measured

Release, the IFC benchmark (`LAPIN_IFC_BENCH`, `IfcBenchmarkTests`), before (7685835) and after; timings on this machine vary by a factor of two from run to run (the plant's import took 16.6 s to 28.3 s before, 17.7 s and 18.1 s after), so the triangles and frames are the measure. "Drawn" counts every instance; "from afar" is every part at its coarsest copy, what a view of the whole model draws.

| Model | Triangles sent | Coarser copies | Drawn near / from afar | Frame |
|---|---|---|---|---|
| Bloc-P-4 (58 k triangles, no curves) | 58,108 → 58,108 | | | 7 MB → 7 MB |
| BURKWIL (ArchiCAD, small parts) | 438,668 → 438,668 | 6,642 | 472,166 / 429,474 | 35 MB → 36 MB |
| An industrial plant (78 MB IFC, 15,110 elements) | 1,842,462 → 1,842,462 | 518,440 | 3,185,978 / 1,340,394 (−58 %) | 193 MB → 224 MB |

An architectural model is many small parts: the copies change little there, and what limits its frame rate is the number of objects drawn, not their triangles (merging them by material is the next step if a model asks for it). The copies pay off on heavy parts: imported plants, machines, furniture and fittings in great numbers.

## Not done

- Curves are not re-tessellated when zooming: after a boolean a body no longer knows which faces came from which cylinder. Keeping exact surfaces through booleans would be a kernel of its own.
- No GPU picking, no merging of small objects into batches, no WebGPU: the analysis lists them as the next steps for very large models, each to be measured first.

## 4. Resolution while moving (decision 1229)

A view held back by the pixels it fills (Medium and Realistic: shadows, shade in corners, glow, reflections, anti-aliasing, on a Retina or 4K screen) turns faster with fewer pixels; a view held back by what it draws (many objects, the CPU's draw calls) does not. While the camera moves, the 3D view now lowers its resolution when, and only when, that helps; a still view is always at the full resolution.

**How.** `ui/src/viewport/dynamicResolution.ts` holds the controller (pure logic, `dynamicResolution.test.ts`), `Viewport3D.tsx` applies it:

- A move is the orbit controls' `change` (orbit, pan, zoom, walk, fly, an animated fit). A frame counts as moving when a move is not drawn yet or the last one is less than the idle time ago: 150 ms, or 2.5 times the last frame when frames are slow (at most 1 s), so a slow drag is not drawn at full resolution between two of its moves.
- A moving frame's time is from when it was asked for (or the last frame's end, if later) to the end of its drawing: what the screen waited, the graphics chip's back-pressure included (WKWebView has no GPU timer queries).
- The mean of the last 8 moving frames, the slowest left out (a merge or a shader compiled does not decide alone); with slow frames, 3 frames that took 600 ms together are enough. Over 25 ms: one step down (1, 0.8, 0.65, 0.5 of `devicePixelRatio`; 0.5 is the floor). Under 18 ms (a 60 Hz screen's rate): one step up, unless that step was found slow in the last 5 s (no going back and forth). A step down that made the frames less than 10 % quicker is undone and not tried again for 20 s: the view is held back by something else.
- The step chosen while moving is kept for the next move; it is never used while still. The renderer's pixel ratio and the composer's (`Realism.resize`) change only when the step does, and the point clouds' point size follows (a uniform, no program rebuilt). The idle frame is drawn by a timer re-armed by every move and every moving frame.
- Never while the path tracer draws or a still is made; `snapshot`, `canvas` and `readLive` (pictures, remarks' viewpoints, videos, panoramas) draw at the full resolution first; the render dialog's size reads `devicePixelRatio`. Picking, the distance levels and fat lines work in CSS pixels and are unaffected.
- View → Display quality → *Resolution while moving*: **Automatic** (default) or **Off**, kept on this computer (`lapin.render3d.dynRes`). `localStorage lapin.dynRes` = '0' / '1' forces it off / on for testing. The view's element shows `data-dynres` = scale / step / last mean (ms).

**The guard.** `scripts/render-guard.mjs` gained a *moved* check on the 25 cases seen whole: the controller's step forced to the floor, the camera turned 8 frames (the canvas measured at half size), put back and left still; the view must be drawn again at the full size by itself and be the same picture as before the move (tolerance 0.05 % of pixels, block 4). 42/42 within tolerance, every moved picture identical to the still one (0 pixels changed): Automatic is the default.

**Measured** (`scripts/perf-3d-view.mjs`, new `--drag` (the camera moved every frame), `--size`, `--dpr`, `LAPIN_DYNRES`; median frame of the last half, Apple M1 Max, ANGLE on Metal, shaded; the tower is the 28-storey one of decision 1206, the block 3 storeys):

| Case | Canvas | Off | Automatic | Scale chosen |
|---|---|---|---|---|
| Block, Realistic | 3916 × 2702 (2560 × 1440 @2) | 36.7 ms (27 fps) | 24.9 ms (40 fps) | 0.8 |
| Block, Medium | 3916 × 2702 | 22.8 ms | 22.8 ms | 1 (under 25 ms: untouched) |
| Block, Medium / Realistic | 1996 × 1622 (1600 × 900 @2) | 16.9 / 17.5 ms | 16.9 / 17.1 ms | 1 |
| Tower, Drawing | 1996 × 1622 | 16.5 ms | 16.6 ms | 1 |
| Tower, Medium | 1996 × 1622 | 43.6 ms | 44.5 ms | 0.8 tried, undone (no gain) |
| Tower, Realistic | 1996 × 1622 | 89.5 ms | 82.3 ms | 0.8 tried, undone (within noise) |

The tower in Medium and Realistic is held back by the main thread (42–48 ms of JavaScript and draw calls a frame on this machine), not by its pixels: fewer pixels do not help it, and the controller sees that and goes back to the full resolution. SwiftShader (the guard's software renderer, as a slow chip) was measured too but is not a fair stand-in: on the tower it is bound by its vertices (2.6 s a frame, no gain at 0.5), and on a loaded machine its timings varied by a factor of two between identical runs, so its numbers are not quoted.

**What it cannot help.** A view held back by its draw calls or by the main thread (the tower in Medium and Realistic, a model with thousands of objects not merged), the shadow maps and probes (their size does not follow the screen), and the first frames of a move (8 frames, or about 0.6 s of slow ones, before the first step).

### Open questions, with recommended answers

1. **Thresholds.** 25 ms down, 18 ms up, floor 0.5. On a 120 Hz screen frames under 18 ms are already reached at full resolution, so the view would never step down for 40–60 fps. *Recommended:* keep them; revisit with a user's ProMotion or 144 Hz report.
2. **The shadow maps and the occlusion's samples while moving.** They cost the same at any resolution. *Recommended:* not now; if a fill-bound report shows shadows dominating, a lighter shadow pass while moving is the next step, behind the same setting.
3. **A per-project or per-display memory of the step.** It is kept per view, while the app runs. *Recommended:* no; it is found again within a second.
4. **SwiftShader as a slow-chip stand-in.** It measures vertices more than pixels. *Recommended:* measure on a real integrated chip (an Intel laptop, Windows) before tuning further.
