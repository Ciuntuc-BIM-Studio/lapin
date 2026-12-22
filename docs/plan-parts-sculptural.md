# Parts Editor: Sculptural Modelling & CNC-Ready Output

Status: **Implemented on `feat/parts-sculptural` (S1–S8)** (19.12.2026). Delivered stage by stage from simplest to most complex.

Goal: extend Lapin's **Parts editor** (`Studio → Parts…`) so users can model complex, sculptural, ornamental objects — braids/weaves, carved/fluted details, bas-reliefs, ornaments wrapped onto curved architecture, and forms derived from reference images — while keeping them **parametric, watertight, and CNC-ready**.

---

## 0. Standing rules & constraints

- **MIT stays clean**: all core geometry (`Braids.cs`, `Deform.cs`, `Relief.cs`, `Carve.cs`, `Flow.cs`, `CncCheck.cs`, `StlExport.cs`, `ThreeMfExport.cs`) is written in C# from public mathematics and public file specs, zero GPL/commercial dependencies.
- **AI stays behind an open SDK hook**: photo-to-depth / photo-to-3D models (ONNX weights, etc.) live in an optional extension, never bundled in the core.
- **Watertight & Manifold**: every sculptural body outputs a closed `Lapin.Geometry.Solid` compatible with `ManifoldBooleans`, sections, quantities, IFC export, and CNC/CAM.
- **One chord rule & performance**: `Chords.Tolerance` drives curve/surface sampling; dense relief meshes use `MeshSimplify.cs` and stay within `pnpm perf:guard` budgets.
- **Undo & GlobalIds**: every command is one undo step; editing a sculptural parameter keeps the part's and placed objects' GlobalIds.
- **Formulas everywhere**: every numeric input (depth, pitch, strand count, bend angle, tool radius, bed size) accepts a literal or a part `=formula`.

---

## 1. What Lapin already has

| Capability | Where | Reuse in this plan |
|---|---|---|
| Parametric parts, formulas, Flex, Sizes | `Lapin.Studio/Parts.cs`, `PartBodies.cs`, `PartParams.cs` | All new operations become part bodies (`op`) or part steps (`step`). |
| Watertight booleans | `Lapin.Booleans/ManifoldBooleans.cs` | Join/Cut for braids, carvings, reliefs, tiling splits, pin holes. |
| SubD (Catmull–Clark) + creases + formulas | `Lapin.Geometry/SubD.cs`, `Lapin.Studio/PartSubD.cs` | Base organic forms and target surfaces for `Relief` and `Flow`. |
| Exact B-spline curves & surfaces | `Lapin.Geometry/BSpline.cs`, `Exact.cs` | Smooth 3D paths, Bishop frames, UV surface mapping for `Flow`. |
| Sweep (Rise, Turns, Twist, Scale) & Loft | `Lapin.Studio/Solids.cs`, `PartPaths.cs` | Core sweep engine extended for multi-strand braids and tool-profile carving. |
| Mesh simplification | `Lapin.Geometry/MeshSimplify.cs` | Keeps high-res reliefs light in the 3D viewport and IFC export. |
| STEP AP214 & STEP by property | `Lapin.Ifc/StepExport.cs` | Already exports laid-flat boards for CNC; joined by STL/3MF/16-bit PNG. |

---

## 2. Stages (ordered simple → complex)

Each stage is self-contained, ships with xUnit engine tests (`Lapin.Engine.Tests`), UI tests, i18n strings, and user docs updates (`docs/user/studio-parts.md`).

| Stage | Name | Core value | Est. size |
|---|---|---|---|
| **S1** | CNC Export (STL / 3MF / Heightmap) & CNC Check | Immediately makes any Part CNC-ready and verifiable for 3-axis milling. | 2–3 days |
| **S2** | Body Deformers (`Bend`, `Twist`, `Taper`) | Bends/twists any sculptural body or assembly parametrically. | 2–3 days |
| **S3** | Multi-Strand Braids, Ropes & Weaves | Parametric twisted ropes, 3+ strand braids, basket weaves along any 3D curve. | 3–4 days |
| **S4** | Parametric Carving & Fluting (V-Carve / Gouge) | Variable-depth carved grooves, flutes, rosettes, plus 2.5D dogbone fillets. | 4–5 days |
| **S5** | Bas-Relief from Image (Heightmap → Solid / Cut) | Turns any grayscale image into a watertight parametric 3D relief. | 4–5 days |
| **S6** | Flow Along Curve & Flow Along Surface | Wraps flat braids, carvings, or reliefs onto arches, columns, and SubD surfaces. | 1 week |
| **S7** | CNC Tiling (Alignment Pins) & 2.5D Layer Slicing | Splits oversized sculptures for a CNC bed or slices them into 2.5D sheets. | 4–5 days |
| **S8** | Auto-Trace 2D + Optional AI Photo-to-Relief Hook | Reference image → sketch spline (core) + SDK hook for local ONNX depth maps. | 4–5 days |

*(Optional future stage **S9**: Voxel/SDF Remesh + basic sculpting brushes — Clay, Smooth, Crease, Alpha Stamp — only if users ask for freehand clay sculpting beyond SubD + Relief.)*

---

## 3. Stage specifications

### S1 — CNC Export & Manufacturability Check
**Engine:**
- `Lapin.Ifc/StlExport.cs`: binary STL writer (mm, Z-up, watertight manifold check, optional `layFlat` and `origin: corner | centre`). Command: `project.exportStl`.
- `Lapin.Ifc/ThreeMfExport.cs`: minimal 3MF zip/XML writer (mm, preserves separate bodies/materials). Command: `project.export3mf`.
- `Lapin.Geometry/CncCheck.cs`: pure analysis query `studio.cncCheck { partId, toolDiameterMm, draftAngleDeg, minWallMm, stockMarginMm }`:
  - **Undercuts (3-axis `-Z`)**: returns triangle indices whose outward normal has `nz < -sin(draftAngle)` and are shadowed from `+Z` by the body itself.
  - **Tight internal corners**: edges/concave regions sharper than `toolDiameter / 2`.
  - **Stock box**: bounding box + margin, volume of stock vs part (waste %).
  - **Watertight & self-intersection** verification via Manifold.

**UI (Parts Editor):**
- Toolbar button **CNC Check** (toggle overlay): red highlight for undercuts, amber for tight corners, wireframe stock box + `G54` origin triad, summary chip (stock size, undercut count, watertight badge).
- **Export for CNC…** in Parts Editor bar (STL, 3MF, STEP, and in S5: 16-bit PNG heightmap).

---

### S2 — Body Deformers (`Bend`, `Twist`, `Taper`)
**Engine:**
- `Lapin.Geometry/Deform.cs`:
  - Pre-subdivides long edges of the input `Solid` to `Chords.Tolerance` so planar faces curve smoothly.
  - `Bend(solid, axis, bendDir, angleDeg, radius?)`
  - `Twist(solid, axis, angleDeg, startT, endT)`
  - `Taper(solid, axis, scaleX, scaleY, startT, endT)`
- New Part step kind `step: "deform"` in `PartBodies.cs` / `Features.cs`, supporting `=formulas`.
- Command: `studio.addPartDeform { partId, body, kind: bend|twist|taper, axis, angle?, scaleX?, scaleY? }`.

**UI:**
- **Deform** ▾ in Parts Editor tools (`Bend`, `Twist`, `Taper`), live axis preview + step row in the browser.

---

### S3 — Multi-Strand Braids, Ropes & Weaves (`op: "braid"`)
**Engine:**
- `Lapin.Geometry/Braids.cs`:
  - Samples any guide curve (2D sketch, 3D polyline, or helix) with **Bishop (rotation-minimizing) frames** `(T, N, B)` to avoid Frenet twisting flips.
  - Generates `N` parametric strand centrelines:
    - `rope`: helical offset `(r·cos(θ + 2πk/N), r·sin(θ + 2πk/N))`
    - `flatBraid`: classic `N`-strand sinusoidal over/under braid (`x_k(s)`, `y_k(s)` phase-shifted)
    - `weave`: tubular basket weave (alternating clockwise/counter-clockwise helical strands with radial over/under wave)
  - Sweeps a profile (circle, ellipse, rounded rectangle, or library profile) along each strand; optionally unions strands via Manifold (`mergeStrands: true/false`).
- New Part body `op: "braid"` with parameters: `pathSketch`, `pattern`, `strands`, `pitch`, `amplitude`, `profile`, `profileW`, `profileH`, `hand: S|Z`, `mergeStrands`, `sides` (a round tube's sides, 3–96; absent: the one rule for curves, decision 4296), `operation: new|join|cut`.
- Command: `studio.addPartBraid`.

**UI:**
- **Braid / Weave** tool in Parts Editor (pick path sketch → live preview with pattern selector and formula fields).

---

### S4 — Parametric Carving & Fluting (`op: "carve"`) + Dogbones
**Engine:**
- `Lapin.Geometry/Carve.cs`:
  - Sweeps a cutter profile (`vBit` with angle 60°/90°/custom, `ballNose`, `flat`, `gouge` arc, or custom profile) along one or more 2D/3D curves (or curves projected onto a target body's face).
  - Supports **variable depth** along each curve: `startDepth`, `midDepth`, `endDepth`, `rampLength` (smooth cosine/quadratic ramp-in & ramp-out so flutes/carvings taper cleanly like a real chisel/router bit).
  - Applies via `ManifoldBooleans` (`Cut` by default, or `Join` for raised beads/mouldings).
  - **2.5D Dogbone / T-bone helper** (`AddDogbones(polyline, toolRadius, style)`): optional checkbox on sketch extrude/cut for CNC-ready internal corners.
- New Part body `op: "carve"` + command `studio.addPartCarve`.

**UI:**
- **Carve / Flute** tool in Parts Editor: pick curves + target body/face, choose cutter shape & depth profile, live ghost preview of the carved groove.

---

### S5 — Bas-Relief from Image (`op: "relief"`)
**Engine:**
- `Lapin.Geometry/Relief.cs`:
  - Reads an embedded grayscale/RGB image (PNG/JPEG, including 16-bit PNG depth maps) stored as a project/part asset.
  - Builds a heightfield grid at `resolutionMm` (clamped by a configurable face budget, default 150k tris, with optional Laplacian smoothing and edge border fade `borderFadeMm`).
  - Supports **Planar** mapping (closed solid with `baseThickness` + `maxDepth`, or `Cut` into a face), **Cylindrical** wrap (for carved columns/vases), and **SubD surface** displacement (along limit normals).
  - Optional adaptive decimation (`MeshSimplify.cs`) on flat areas so viewport & IFC stay fast while carved edges stay crisp.
  - Exports **16-bit PNG heightmap** (`project.exportHeightmap`) for direct CAM import.
- New Part body `op: "relief"` + command `studio.addPartRelief`.

**UI:**
- **Relief from image** in Parts Editor: pick image file, choose target face/mode (Flat / Cylinder / SubD), sliders/formulas for `Max depth`, `Base thickness`, `Invert`, `Smooth`, `Border fade`, `Resolution`.

---

### S6 — Flow Along Curve & Flow Along Surface (`step: "flow"`)
**Engine:**
- `Lapin.Geometry/Flow.cs`:
  - `FlowAlongCurve(sourceSolid, baseLine, targetCurve, repeat?, stretch?)`: maps `(u, v, w)` local coordinates of the source solid along the target curve's Bishop frame.
  - `FlowAlongSurface(sourceSolid, baseRect, targetSurface, uRepeat, vRepeat, heightScale)`: maps onto any `BSplineSurface` or regular `SubD` patch (using `BSplineSurface.Evaluate` + normal).
  - Subdivides long source edges before mapping so straight ornaments curve smoothly.
- New Part step `step: "flow"` + command `studio.addPartFlow`.

**UI:**
- **Flow on curve** and **Flow on surface** tools in Parts Editor: pick source body → pick target curve or surface → set repeat & height scale.

---

### S7 — CNC Tiling (Alignment Pins) & 2.5D Layer Slicing
**Engine:**
- `Lapin.Geometry/CncSplit.cs`:
  - **Tiling**: splits a solid into a grid of tiles fitting `bedX × bedY × bedZ` (via Manifold planes), automatically drills matching **alignment pin holes** (`pinDiameter`, `pinDepth`, `pinCount`) on both sides of every cut seam, labels each tile `T(i,j,k)`.
  - **Layer / Waffle Slicing**: intersects the solid with parallel planes spaced by `sheetThickness` (or orthogonal X/Y waffle ribs with auto-notched slots of width `sheetThickness + clearance`), outputs 2D contours with alignment holes ready for DXF export & nesting.
- Commands: `studio.cncTile` (preview + batch export STL/3MF/STEP), `studio.cncSlice` (preview + DXF export).

**UI:**
- **Prepare for CNC…** dialog in Parts Editor with tabs: **Check**, **Tile for bed**, **Slice to sheets**, **Export**.

---

### S8 — 2D Auto-Trace & Optional AI Photo-to-Relief Extension Hook
**Core (MIT, zero external AI deps):**
- `Lapin.Geometry/ImageTrace.cs`: threshold/edge extraction + marching squares + Douglas–Peucker + cubic B-spline fitting → converts a reference image into editable sketch polylines/splines inside the Parts Editor (`studio.traceImageToSketch`).

**Extension SDK hook (open contract, similar to `addPlantProvider`):**
- `sdk.addDepthProvider({ id, name, estimateDepth(imageBytes, opts) → Promise<Uint16Array heightmap> })`
- `sdk.addImageTo3DProvider({ id, name, generateMesh(imageBytes, opts) → Promise<Mesh> })`
- When a user installs an optional extension (e.g. a local ONNX *Depth Anything V2 Small* extension, Apache-2.0), the **Relief from image** dialog shows a **"Generate depth map from photo"** button that runs locally and feeds the 16-bit heightmap straight into **S5**.

---

## 3b. Rules fixed by the review of PR 270

- **Flow along a surface as a step**: `{op: "flow", target: "surface", targetGrid: [[[x, y, z], …], …], rectOrigin, rectU, rectV, uRepeat, vRepeat, heightScale}`; the grid (at least 2 × 2, rows of equal length) is interpolated row by row and skinned. A flow that would do nothing (a base line of no length, a guide of one point, unstretched copies longer than the guide, a height scale of 0, copies that cannot be joined) is refused by `studio.addPartFlow`, not stored.
- **Deform** reads the form's `body` as the step's `on`; Scale X / Y of a taper go along world X / Y. A braid's unmerged strands answer to the braid's name.
- **Weave**: the two hands take opposite radial waves at least a profile apart, so crossings pass over and under; an odd strand count is made even.
- **Carving**: a V-bit stays within its diameter (straight sides past it); ball-nose and gouge arcs and the profile of a braid follow `Chords`. Dogbones and T-bones are the tool's circle through the corner, spliced where it meets the two edges, on the outline (into the part) and on every cutout (into the material round it); a corner whose edges are too short keeps its square.
- **CNC**: the check's origin is the point the STL / 3MF put at (0, 0, 0); watertight means one triangle on each side of every edge; a part too dense for the wall probe says `thinWallChecked: false`. Tile pins are kept only where their whole hole lies in material on both sides of the seam, and every tile's holes are checked drilled; a sheet's pins lie wholly in material; slicing refuses more than 2000 sheets; the DXF is R12 (POLYLINE / VERTEX / SEQEND). The heightmap export samples the part as built. STL and 3MF exports of a survey-origin scene add the survey coordinates back.
- **Images**: PNGs over 8 megapixels, interlaced or with incomplete image data are refused before anything large is allocated; the tracer chains contours through an index of segment ends.

## 4. Branch & PR workflow

1. Create branch `feat/parts-sculptural` from `main` (`git checkout -b feat/parts-sculptural`).
2. Implement strictly in order **S1 → S2 → S3 → S4 → S5 → S6 → S7 → S8**.
3. After each stage:
   - Write engine unit tests first (watertightness, volume/bounds, formula rebuild, undo, GlobalId stability).
   - Run `pnpm typecheck && pnpm test` and `pnpm perf:guard` (when 3D rendering or dense meshes are touched).
   - Commit cleanly by explicit paths (one or two focused commits per stage, no co-author trailer).
4. At the end of the target stages, update `docs/user/studio-parts.md`, `docs/user/ro/studio-parts.md`, `docs/history.md`, `docs/decisions-pending.md`, run `node scripts/command-catalogue.mjs --check`, and open the PR to `main`.
