# Silhouette (contour) lines of curved surfaces: plan

Asked in the in-app report #245 (07.12.2026, Lapin 0.1.2830, the browser on Linux): *"Thanks for hiding the tangent lines
between surfaces with the same material! It is almost perfect… The one thing that is missing (and probably your kernel doesn't
allow this) is to show the contour line of the curved geometry. When you make an elevation showing the tangent without a wall at
the end, the line is missing."* His screenshot: the 3D view, orthographic, looking from the south at a straight wall that
goes on tangentially into a quarter-circle wall turning away from the eye; the wall's top and bottom are drawn, its right end,
where the curve turns out of sight, is not. From above, the same wall shows no line down the curve either.

**Status: proposed 07.12.2026 (decision 1568); S0 and S1 built 08.12.2026 (in-app report #254, decisions 1770 and 1773), S2 and S3
left (§7).** The kernel allows it: every curve is made of flats by one rule
(`Lapin.Geometry/Chords`, at most 1 mm from the true curve), and a silhouette is where those flats turn from the eye.

## 1. What exists today

- **The tangent rule** (in-app report #212, decision 1071): no line between two faces of one material meeting tangentially,
  in 3D (`Seams.Edges`, `Lapin.Geometry/Seams.cs`) and in drawings (`HiddenLines.Draw`, `Projection.cs`). The seams between a
  curve's chords are found by `HiddenLines.ChordSeams` (gentle folds, under the 3D's crease angle `Tessellator.CreaseDeg` =
  20°, parallel to a like neighbour); a fold someone drew keeps its line.
- **Drawings already draw the silhouette.** In `HiddenLines.Draw` a chord seam whose two faces both face the eye draws
  nothing; when one faces the eye and the other turns away, the edge is kept: it is the outline. Members' fillets at LOD 400
  (`smooth`) and free-form bodies (decision 1154) the same. Tests: `SmoothFacetDrawingTests` (*a round column seen from the
  side draws its two outlines*, *a cylinder in elevation draws its outline only*, *the arc where it turns away half way*).
  Elevations, sections, 3D views on sheets (`View3dDrawings`) and their PDF all go through `Lapin.Drawing/Views/Generator.cs`,
  which calls `HiddenLines.Draw(…, chords: true)`; drawings are cached per view and revision.
- **The 3D viewport does not.** Its edges are worked out **once per part, whatever the camera**: the tessellator's crease
  edges (`TriMesh.Edges`, a fold over 20°) trimmed by `Seams.Edges` where a coplanar or tangent neighbour of the same
  material goes on (`Session.cs`, the `Edges` of each `RenderPart`), drawn by one `LineSegments` material (`EDGES` in
  `ui/src/viewport/Viewport3D.tsx`, `instancing.ts` for instanced parts, `lod.ts` for the coarser screen levels). A curved
  surface's seams are under the crease, so they are never edges, and no edge is ever added where the surface turns from the
  camera. That is report #245: a 3D view, not an engine elevation.

## 2. The request mapped

| Report #245 | Where it goes |
|---|---|
| The contour of a curved wall missing in the 3D view (orthographic, from the south) | S1: silhouettes in the 3D viewport, per camera |
| *"When you make an elevation"* | S0: his case checked in an engine elevation and a 3D view on a sheet (drawn today by the tests' rule), fixed if not |
| Exact enough for drawings | The silhouette lies on the chords' seams, so within `Chords.Tolerance` (1 mm) of the true contour, the same parts the model, quantities and exports use (the standing principle: no coarser copy for drawings) |
| A switch | S2: the view style's *Silhouettes* (on by default) and their weight in drawings |

## 3. Design

**The rule, one for drawings and screen.** A *soft edge* is an edge between two faces of one solid that turn by less than
the crease (20°) and more than coplanar (0.5°): a chord seam, a smooth member's fillet flat, a free-form body's facet edge.
A soft edge is a **silhouette** for an eye looking along *d* when one of its faces faces the eye and the other turns away:
`sign(nA · d) ≠ sign(nB · d)` (for a perspective camera, *d* from the eye to the edge's middle). Hard edges (folds over 20°,
open edges) stay as today; the tangent rule between solids stays as today.

**Drawings** (S0). The rule is `HiddenLines.Draw`'s already. S0 adds his geometry as a test (a straight wall going on
tangentially into a 90° arc wall, the same material; elevation from the south; a 3D view on a sheet from the south-west),
expecting the end outline and nothing at the tangent. Any difference found is fixed in `HiddenLines.Draw`, not beside it.
A face exactly edge-on (normal ⟂ view) counts as turned away, so the outline is the edge between it and the last face
turned to the eye, drawn once.

**The 3D viewport** (S1), per frame on the graphics card, nothing recomputed when the camera moves:

- The engine sends, per render part and per screen level, its soft edges with both faces' normals: `soft: Float32Array`,
  12 floats a segment (A, B, nA, nB), worked out where the crease edges are (`Tessellator`, with `ChordSeams`'s welded body
  so a barrel roof's strips count as one surface) and trimmed by the same tangent rule as the hard edges (`Seams.Edges`'s
  neighbours, so a curved wall going on into a straight one gets no silhouette at the tangent). Only parts that have soft
  edges carry the array; its size is measured against the web build's budget (a curved wall: tens of segments; a free-form
  body: its facet edges at the coarser screen levels only).
- The viewport draws them as one `LineSegments` per part with a small shader on the shared edges material: each vertex
  carries its segment's two normals (and middle point); the vertex shader transforms them by the model (or instance)
  matrix, compares their facing with the camera's direction, and collapses the segment when both face the same way. Depth
  test and the edges' polygon offset as today, so a silhouette behind a wall is hidden as any edge is. Instancing
  (`instancing.ts`) passes the instance matrix the same way; coarser levels (`lod.ts`) use their own soft edges, made from
  their own mesh (`MeshSimplify`), so the far outline is the screen's coarser one, as the faces are.
- Selection, hover and highlights take the same lines; picking ignores them (as edges today).
- Displays: Shaded with edges, White model, Diagram and the X-ray draw them in the edges' colour; Realistic and Render do not
  draw edges, so no silhouettes.

**The switch** (S2), on the view style (`ViewStyles.cs`, `ui/src/modules/core/viewStyles.ts`), so it reaches every view
that style draws, 3D included:

- `silhouettes`: on (default in every style, and in a project made before: it adds only lines that are true) or off;
- `silhouetteWeight`: null (as the projection lines, today's drawings) or a pen of the project's (a heavier profile line,
  the classic "outline heavier than the surface edges"); in drawings the silhouettes become their own line role
  (`LineRole.Silhouette`, a layer `SILHOUETTE` in DXF), so Object styles and Visibility / Graphics can weight them.
- A 3D view keeps the style's setting; View settings may override it per view, as other style items.

**User-configurable** (docs/plan-user-extensibility.md): the pen and the on/off are the user's; the rule itself is coded, the
same for every view, with today's output (drawings) as the default.

## 4. Stages

| Stage | What | Test |
|---|---|---|
| **S0** | His case in drawings: elevation, section, 3D view on a sheet; fix if anything is missing | the end outline drawn, no line at the tangent, no line per chord; a cylinder still draws two outlines |
| **S1** | Soft edges with normals in the render parts (and their screen levels); the shader on the edges material, instanced too; on always | engine: a quarter-circle wall's soft edges, trimmed at the tangent with a straight wall; UI (vitest): the facing test on a segment for an orthographic and a perspective camera; the payload size of Bloc-P-4 and testLapin before and after |
| **S2** | The view style's *Silhouettes* and *Silhouette weight*; the drawings' line role and DXF layer; View settings override | a style with silhouettes off: the 3D and the elevation lose the outline, keep the hard edges; a heavier pen prints in the PDF |
| **S3** | Guide: docs/user/materials.md beside *Draw joints* (the tangent rule) and docs/user/views.md (*What a view shows*), in English and Romanian; scene `silhouette` in scripts/user-docs/scenes.mjs: his wall in the 3D view from the south (orthographic), then its elevation, both showing the end outline | the scene finds the view style field and the outline in both shots |

S1 is the fix he asked for; S0 is small and comes first so the drawings are known to agree.

## 5. IFC and quantities

None: silhouettes are drawing and display, worked out on every ask, never stored or exported as geometry. A DXF or PDF of a
drawing carries them as lines (S2's layer); an IFC export carries the bodies as today.

## 6. Open questions, with recommended answers

1. *Silhouettes computed exactly on the true surface (where the analytic normal is perpendicular to the view) rather than on
   the chord seams?* Recommended: **on the seams**: the drawings must show the parts the model uses (one rule, `Chords`), and
   the seam is within 1 mm of the true contour; an exact contour would sit between the drawn faces.
2. *On by default in 3D, including in old projects?* Recommended: yes; they add only lines that are the surface's outline,
   which every other modeller shows.
3. *A heavier pen by default in drawings?* Recommended: no, as today's projection lines (nothing changes in printed sets);
   the weight is the user's choice in the style.
4. *Silhouettes of hidden parts dashed in sections that show hidden lines?* Recommended: yes, they follow the hidden-line
   setting as every edge does (`HiddenLines.Draw(hidden: true)` already returns them).
5. *Terrain and point clouds?* Recommended: terrain meshes are left out (their soft edges would draw contour-like lines
   everywhere in 3D; terrain has its contour lines of its own); point clouds have no faces.
6. *Free-form meshes with very many soft edges (SubD, imported meshes)?* Recommended: carried at the coarser screen levels
   only past a size (measured in S1), the nearest level keeping all; drawings always use the parts.

## 7. What was built (08.12.2026, in-app report #254)

The same tester asked again (report #254, Lapin 0.1.2851): the coplanar and tangent joints between one material, hidden in 3D,
still showed on sheets, and the curve's outline showed on sheets but not in 3D.

- **S0, the drawings (decision 1770).** His case drawn as a 3D view on a sheet, seen at an angle, orthographic and in perspective,
  showed the joint lines: seen obliquely, a wall's end face buried against the next wall's end turns to the eye too, and
  `HiddenLines.Draw` tested the seam only when exactly one face of the edge faced the eye. Now each face of the edge that faces the
  eye is tested (as `Seams.Edges` tests each face for the 3D view), and a neighbour that is a seam for either hides nothing of the
  edge. Test: `SeamTests.A_3D_view_on_a_sheet_seen_at_an_angle_draws_no_line_between_walls_that_go_on_in_one_surface` (two straight
  walls in line and a half circle going on tangentially; the free end keeps its line; *Draw joints* brings the joint back).
- **S1, the 3D view (decision 1773).** `Lapin.Geometry/Silhouettes.Soft`: a part's soft edges (between coplanar and the crease, on
  the welded body), 12 floats a segment with both normals, sent as `RenderPart.Soft` (`Session.SoftOf`: none for a body read as
  triangles, the terrain and the site's long bodies, §6.5; none past 20 000 faces, §6.6). The interface
  (`ui/src/viewport/silhouettes.ts`) draws them as one line set per part with a shared shader material: the vertex shader collapses a
  segment unless its faces turn differently from the camera (orthographic: the view axis; perspective: the eye to the segment's
  middle), clipped by the section planes, in the edges' colour (the diagram's too), shown and hidden with the edges by the visual
  style. Tests: `SilhouetteTests` (a curved wall's outline seen along it, none face on, none for a straight wall),
  `ui/src/viewport/silhouettes.test.ts` (the facing test orthographic and in perspective, the geometry, not merged).

- **The coarser screen levels (GitHub #201, in-app report #254, decision 2150).** A curved wall drawn far enough off (or raised
  a little, nearer the threshold) showed the joint the seams hide, lost its outline and, zoomed out, showed its flats as lines: the
  view drew a coarser copy (`MeshSimplify`) with the copy's own folds past 40° as edges, untouched by the seams, and no silhouettes.
  A model solid's copies now send no edges (`RenderLod.KeepsEdges`, as the terrain's `LodKeepsEdges`): each draws the part's own,
  as the seams left them, and its silhouettes (`lod.ts` `copyArrays`, `Viewport3D.meshOf`, one GPU buffer for every level), held
  by the copy within its error, under a pixel. A body read as triangles keeps its copies' lighter edges. Test:
  `SeamTests.A_curved_walls_coarser_copies_draw_its_own_edges_as_the_seams_left_them_raised_or_not`, `lod.test.ts`.

**Left from S1:** instanced parts (`instancing.ts`: shared meshes send no soft edges yet), the merged drawing (an element with silhouettes is drawn as itself, not merged: measure on a
model with many curved elements), and the payload measured on Bloc-P-4 and testLapin. S2 (the view style's *Silhouettes* switch and
weight, the drawings' line role and DXF layer) and S3 (the guide's scene) as in §4.
