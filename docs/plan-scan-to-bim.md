# Scan to BIM: native elements from point clouds and Gaussian splats

Asked by the user on 08.12.2026: "could Gemma or another local AI model read point clouds or Gaussian splats in Lapin, identify scanned areas and convert them into BIM elements, even guided by a person who asks questions and works with it in a chat, using the conversion algorithms that exist too?" Proposed; decision 1691 in `docs/decisions-pending.md`, with the user's answers at the end of this plan. Built: S0's engine half (decision 1693) and its interface (decision 1694), below.

## The answer in one paragraph

Yes, but the work is split. **Algorithms find the geometry**: planes, slices, gaps, cylinders. They run in Lapin's engine over the point cloud index and measure to the millimetre. **A local language model runs the conversation.** It asks what the algorithms cannot decide, chooses the project's types, explains what it found, and proposes; it never reads raw points or measures. **An optional local vision model names things** on pictures rendered from the cloud or splat: a door, a radiator, a stair. **The person decides.** Every element is a proposal shown as a ghost preview, accepted, corrected or refused, and applied as one undo step. Each accepted element is checked against the cloud, and what departs from it beyond a tolerance stays marked, never hidden.

## What Lapin has already

- **Point clouds as links** (decision 395 and following, `docs/plan-visibility-graphics.md` stage D): LAS, LAZ, E57, PLY and XYZ/PTS/CSV read by `engine/src/Platform/Lapin.PointClouds`, indexed in the background into an octree (`Indexer`, `PointStore`: position, colour, intensity and ASPRS class per point), crop box, calibration by two points, slices drawn in plans and sections, snapping in 2D and 3D, Measure. The points never enter the model.
- **Gaussian splats** (`docs/plan-gaussian-splats.md`, decision 812 and following): 3DGS PLY, SPZ and SOG linked as point clouds. Their centres go through the same index with their colour, so everything built here for clouds works on splats from the first day.
- **The model assistant** (`docs/plan-assistant.md`, decision 171): a local model in Ollama (`qwen3-coder:30b` or `gemma4:12b` by default), a tool loop in the interface (`ui/src/assistant/`), never invented data, proposals only, a changeset the user ticks and applies in one undo step.
- **The command catalogue** (`engine/src/Platform/Lapin.Protocol/catalogue.json`), shared with the MCP bridge and Python (`lapinbim`), so the same detection can be driven from a script or an outside agent.
- **Ghost previews** built by the engine (configurators, visual graphs), and the IFC import's fidelity rule (`RecognitionFidelity`), whose spirit this plan takes: what does not match its source within a tolerance is said so.

## Principles

- **Native elements, not meshes.** The result is IfcWall with its type and layer set, IfcSlab, IfcDoor and IfcWindow from the configurators, IfcColumn and IfcBeam with their profiles. A mesh of the scan is not the goal; Lapin already draws the cloud itself.
- **Proposals, never silent changes.** Every detection writes nothing to the model. It returns candidates with their measured values and a confidence. The user accepts them in the panel, the chat or the 3D view, and each acceptance is one transaction (one undo step), listed in `EngineDispatcher.AllowedRemote` so a guest of a shared session can do it too.
- **Measured, then checked.** Each accepted element keeps its deviation from the cloud: the mean and 95th percentile distance of the points it covers, and the share of its faces the scan supports. Beyond the project's tolerance (default 2 cm, the user's), the element is flagged "check against scan" in the properties panel and in a list, and a deviation colour map shows where.
- **The person stays in charge of meaning.** Algorithms say "a vertical plane 3.1 × 2.7 m"; the person (helped by the chat) says "an interior wall, 12 cm brick". Types are chosen from the project's own; a new type is created only when the person agrees.
- **Lapin's own code.** Detection is written in C# in the engine after published methods, with no dependency, managed only, so the browser engine has it too. Nothing GPL or LGPL; no network model or dataset with non-commercial terms shipped with Lapin.
- **Local AI only, optional.** As for the assistant: the model runs on the user's machine (Ollama), nothing about the project leaves it, and every stage works without any model at all. The AI makes the work faster to steer, never necessary.
- **Work by zones.** A scan of hundreds of millions of points is processed inside a crop box or a storey's band, a room at a time if the user wants, in the background with progress and Stop.

## The algorithms (engine)

All of them read the octree's points within a box, at a chosen density (a level of the octree or a voxel grid of 1–2 cm), so a zone of a few million points runs in seconds.

1. **Normals and voxels.** A voxel grid (default 2 cm) thins the zone evenly. Each kept point gets a normal from PCA of its k nearest neighbours (k = 16), and a curvature. Normals are not stored in the index; they are worked out per zone and cached for the session.
2. **Planes.** Efficient RANSAC (Schnabel, Wahl and Klein, "Efficient RANSAC for Point-Cloud Shape Detection", Computer Graphics Forum 26(2), 2007) for planes, refined by region growing on normals (angle 10°, distance 1–2 cm), then least squares. Each plane keeps its points, its boundary (an alpha shape in its own 2D frame) and its holes.
3. **Levels.** A histogram of the heights of horizontal planes' points gives floors and ceilings; peaks become slab top and bottom faces, and proposals of storeys where the project has none.
4. **Walls.** Vertical planes paired face to face (parallel within 2°, 5–60 cm apart, overlapping in plan) give a wall's axis, thickness and height; a single face against the scan's edge is an exterior wall whose thickness the user gives. A Manhattan option snaps the walls of a building to its two main directions when they are within a few degrees. Ends meet by Lapin's own wall joins. The plan view's slice is the check a person reads: the proposed walls over the dots.
5. **Openings.** Holes in a wall plane's coverage, rectangular within tolerance and crossing its full thickness, become door or window proposals with width, height and sill; a hole reaching the floor is a door. Reveal depth and the frame's position come from the points inside the hole.
6. **Columns, beams, pipes.** Cylinders (RANSAC on normals) and boxes (two pairs of parallel planes) give round and rectangular columns, beams under slabs, and pipes and ducts for the MEP module.
7. **Stairs and ramps.** A regular sequence of small horizontal planes stepping in height becomes a stair proposal (rise, going, width) for the stair configurator.

## The conversation (assistant)

New tools for the assistant's loop, each one a command or query of the catalogue, so Python and MCP get them too:

- `scan.zones`: the links, their crop boxes and storeys, the points per zone.
- `scan.detect {link, box | storey, kinds}`: runs the detection and returns candidates (id, kind, measured values, confidence, deviation), never the points.
- `scan.preview {candidates}`: the ghost preview in the views.
- `scan.accept {candidate, type?, storey?, overrides?}` and `scan.reject`: one undo step each, or a batch as one.
- `scan.deviation {element}`: the element's deviation from the cloud.

The model's job is to turn the candidates into questions and a changeset: "I found 14 vertical planes on the ground floor. 11 pair up as walls about 25 cm thick, 3 as walls about 12 cm. Use the type *Brick 250* and *Partition 125*?" or "The 0.90 × 2.10 m opening in the north wall has no frame in the scan: a door or a bare opening?" It never invents a value; numbers come from the tools. Its answers end in the same changeset panel the assistant has today, so the person ticks and applies.

The person can steer in words or by pointing: "only this room" (a crop box drawn or a room picked), "ignore the furniture", "walls are 30 cm here", "that is a column, not a wall".

## Vision (optional)

A local multimodal model (Gemma 3/4 with vision, Qwen-VL, LLaVA through Ollama) sees pictures Lapin renders from the cloud or splat (a splat gives photo-like pictures) of a candidate and its surroundings, and names it: a door or a cupboard, a radiator, a window with or without bars. Its label is a hint with a confidence, shown beside the candidate, never applied alone. This is also where furniture and fixtures can be recognised and placed from the library, later.

## Licences

- Lapin's detection code: its own, MIT, after the published methods above.
- Open3D (MIT) and PCL (BSD) may be used as development cross-checks, as PyNite and OpenSees are for the FEM; never shipped. CloudCompare and its plugins are GPL: not used.
- Trained point cloud segmentation networks (PointNet++, Point Transformer, KPConv) are usually trained on S3DIS or ScanNet, whose terms are non-commercial: no such weights are shipped. A user may plug their own through the assistant's tools later.
- Local models are the user's: Lapin ships none, and Gemma's terms are Google's, accepted by the user when they install it.

## Stages

- **S0: test data and the fidelity measure.** Two or three public-domain (or CC0) scans of buildings (chosen: Rosedown, Redwood; see the answers) (a small house, an apartment, a hall), their source and licence noted, with a hand-made reference model for each; the deviation measure (`scan.deviation`) and its colour map first, since every later stage is judged by it.
  - **Done, the engine half (08.12.2026, decision 1693).** The open module `scan` (`engine/src/Modules/Survey/Lapin.Scan`, requires `core`, in the free edition). The project's tolerance: `scan.options`, `scan.setOptions {tolerance}` (m, 0.001–0.5, default 0.02; one undo step; kept on the project as `scanSettings`). `scan.deviation {ids, links?, radius?}`: per element the points within the search radius (default 0.10 m, at most 0.5, never under the tolerance) of the clouds shown (or those named), their mean, median, 95th percentile and largest distance to the element's exact surface (its parts' own triangles; the faces two parts share, a layered wall's layers against each other, left out), the share within the tolerance, the **coverage** (the surface sampled on a 5 cm grid, a sample supported when a point within the tolerance of the surface lies within the tolerance of it; area-weighted), the area, a verdict (`ok` when p95 ≤ tolerance, `check` above, `none` without points) and notes (no cloud linked or shown, a cloud still indexing, no points near, the reading thinned). The octree is read at full density in the box round the element taken back into each file by its link's placement, and the link's crop is kept; past 4 million points in the nodes reached, one in k is read evenly, and a note says so. `scan.deviationPoints {id, links?, radius?, max?}`: one element's points with their signed distance (outside +, inside −, by the nearest face's normal) for the colour map, base64 float32 arrays relative to an origin, thinned evenly to `max` (default 200 000). A million points round a wall are measured in about 0.7 s (distances 0.23 s). Tests: `ScanDeviationTests`. Left for S0: the public-domain scans and their reference models.
  - **Done, the interface (08.12.2026, decision 1694).** The UI module `scan` (`ui/src/modules/scan`, picked up by `scripts/product.mjs` beside the engine half). **Manage → Scan → Check against scan** (enabled with a selection and a point cloud linked) asks `scan.deviation` for the selected elements in batches of 500 and opens the **Scan deviation** dialog, docked at the right as clash detection: one row per element (name, points, mean, median, P95 and max in mm, within and coverage in %, the verdict: a tick, an amber "Check against scan", a grey "No scan points"), its notes folded under an arrow, a row clicked selects its element; the project's tolerance in mm (`scan.setOptions`, one undo step, **Default** back to 20 mm) measures them again. **Show** on a row fetches `scan.deviationPoints` and draws the points in the 3D view as one `THREE.Points` over the model (no depth test, so the points inside the element show too; they take no ray), coloured on a diverging scale clamped at three tolerances: green within the tolerance, orange to red outside, light to dark blue inside; the card at the left of the view (as the analysis results' card) gives the element, the tolerance, the scale and **Stop**; the 3D host carries `data-scan-deviation` (the points drawn) while it is shown. The properties panel's **Scan** section (for any class, shown when the element was checked in this session) gives the mean, P95, coverage and verdict with **Check again**; the figures live in a zustand store keyed by element id, never in the model (`refreshPropertySections` in `platform/modules.ts` lets a module ask the panel to read its sections' `shows` again). Every new string in the 16 languages. Tests: `scan.test.ts` (the colour scale, the base64 arrays, the batching, the verdicts). Guide: *Check a model against a scan* in `docs/user/import-export.md` and its Romanian page; the scene `scan-deviation` (three walls, two scanned as XYZ with a 45 mm bulge on one).
- **S1: walls and slabs, no AI.** Normals, planes, levels and walls for a zone, the candidates panel, ghost preview, accept and reject, deviation flags. Guide page and scene.
- **S2: openings.** Doors, windows and bare openings in accepted walls, through the configurators.
- **S3: the chat.** The `scan.*` tools in the assistant, the clarifying questions, the changeset; the same tools in the catalogue for Python and MCP.
- **S4: columns, beams, stairs, pipes.** Cylinders and boxes, the stair proposal, pipes and ducts handed to the `mep` module.
- **S5: vision hints.** Rendered pictures of candidates, the local multimodal model's labels, library objects later.

## The user's answers (08.12.2026)

1. **Test scans: public domain only, of buildings.** S0 chooses scans whose licence is public domain or CC0 (no attribution or non-commercial terms to carry), showing buildings, interior and exterior; each one's source and licence are written beside it. The user's own scans are not used in tests. On 08.12.2026 the user also accepted public-domain scans that ask for attribution: the set is Rosedown Plantation's `house.laz` and `dining-room.laz` (CC0, LSU Center for Computation and Technology, https://xyz.cct.lsu.edu/rosedown/) as the base, and the Bedroom and Loft lidar scans of the Redwood Indoor Lidar-RGBD dataset (public domain with attribution: Park, Zhou and Koltun, "Colored Point Cloud Registration Revisited", ICCV 2017, http://redwood-data.org/indoor_lidar_rgbd/) as extras. They are kept outside the repo, in `~/Documents/GitHub/_scan-data/`, each folder with a `SOURCE.md` giving its source and licence; tests that need them skip when they are absent.
2. **Tolerance: 2 cm** by default for "check against scan", editable per project.
3. **Exterior walls seen from one side: asked once per batch**, then the answer is reused for that batch.
4. **An open module `scan`**, MIT, in the free edition, like point clouds and splats.
5. **S1 starts from the plan view's slice**: the candidates are drawn over the slice's dots, where a person checks a wall; the 3D view shows the same candidates.
