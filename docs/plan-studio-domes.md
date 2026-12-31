# Studio: domes and panelled shells (geodesic, Goldberg, lamella, Voronoi), planar panels: plan

Decision 1138 (05.12.2026). Stage 1 is built (branch `r1205/domes`); the later stages are proposed.

## 1. What the user asked

> "I'd also like algorithms for domes and Voronoi (there are examples in BubbleBIM Standalone), but with a **planarity correction** that turns the dome into **planar segments**; I think it belongs in **Studio**; and from the configuration the cells should be **filled with glass or opaque panels**."

In Standalone (`src/lib/dome/`) the dome is a membrane inflated over a contour, cut into Voronoi cells in plan and lifted onto the surface; the ribs follow the curved surface and each glass panel is flattened onto its best-fit plane with its deviation reported, so the panels are **not** planar where the cells are large or the shell steep. That is what this plan corrects: the cells are made planar by construction (or by an iterative solver), and the report says by how much the result differs from the ideal shell instead.

## 2. What exists

- Nothing in Lapin made domes. Studio had primitives (a sphere), SubD and revolve; a dome could only be drawn as a solid, never as members and panels.
- `Lapin.Analysis/Solver/Tributary.cs` has a plan Voronoi (the corners' tributary areas of a slab piece). It is 2D, clipped to a polygon, and lives in the open `analysis` module Studio does not require: it is not reused. The dome's cells are a 3D construction (§4.1) that needs no Voronoi diagram at all.
- Standalone's `voronoi.ts` (half-plane cells, dart-throwing seeds, Lloyd relaxation on the lifted surface, mulberry32), `membrane.ts` (Poisson membrane over any contour), `entrance.ts` (a vault that overlaps the dome) and `panels.ts` (best-fit plane per cell) are the user's own code: their ideas are rewritten in C# where they serve (seeding, relaxation, the deterministic generator); the membrane and the vault entrance are stage 2.
- The curtain systems plan (`docs/plan-curtain-systems.md`, decision 1000) gives the vocabulary for members, panels and their IFC classes; the dome follows it.

## 3. Shells

One surface covers stage 1: an **ellipsoid cut by its base plane** (a sphere scaled along x, y and z), in the dome's own frame, the base's middle at the origin (`DomeShell`).

| Shell | Settings | As an ellipsoid |
|---|---|---|
| Hemisphere | span (and span across, for an elliptic plan) | A = span/2, B = span across/2, C = span/2, centre on the base |
| Spherical cap | span, rise (≤ 0.9 span) | R = (s²/4 + h²)/2h; A = C = R, B = R·(span across/span), centre h − R above the base |
| Half-ellipsoid | span, span across, rise | A = span/2, B = span across/2, C = rise |

Because every shell is the affine image of the unit sphere, every tessellation is made once on the sphere and mapped; planes stay planes under the map, so a cell planar on the sphere stays planar on the ellipsoid. The shell is convex, which the tangent-plane construction needs.

Later shells (stage 2 and 3): Standalone's **membrane** over any closed contour (a Poisson height field, bulge exponent; not convex on a concave plan, so only the iterative planarizer applies), a **barrel vault** and a **torus segment** (planar-quad translational surfaces), and a shell taken from a **SubD or Studio surface** (docs/plan-studio-freeform.md).

## 4. Tessellations and planarity

### 4.1 Nets

| Net | Cells | Ids (stable for the same settings) | Planar? |
|---|---|---|---|
| Geodesic, class I, frequency 1–8 | triangles of the icosahedron (vertex on the axis), each face cut into f² | `g{face}.{n}` | always |
| Goldberg (dual of the geodesic) | a hexagon round each geodesic node, a pentagon at the six five-fold nodes above the base | `h{node}` | by tangent planes |
| Ribbed | quads between meridians and rings, triangles round the apex | `q{ring}.{i}`, `a{i}` | yes (isosceles trapezoids on a surface of revolution; the affine map keeps them planar) |
| Schwedler | the ribbed quads halved by a diagonal | `q{ring}.{i}a/b` | always |
| Lamella | diamonds (each ring turned half a bay), triangles at the base and round the apex | `d{ring}.{i}`, `b{i}`, `t{i}`, `a{i}` | no: kites off their plane by centimetres; iterative |
| Voronoi | cells round seeds spread by dart throwing (count, seed, a density gradient), relaxed by Lloyd passes on the shell | `v{i}` | by tangent planes |
| Honeycomb | cells round a triangular lattice laid along the shell's arcs | `c{i}.{j}` | by tangent planes |

The geodesic cut keeps every triangle reaching above the base and slides the nodes under it up their meridian onto the base ring: 2V and 4V hemispheres are cut at their equator as they are (26/65/40 and 91/250/160 nodes/edges/cells); 3V has no equator, so it is the 3V 5/8 net (61/165/105) with its lowest ring of 15 lifted onto the base.

### 4.2 Planarity correction

**(a) Tangent planes (exact, for seeds).** Each cell is the piece of the tangent plane at its seed that the other seeds' tangent planes and the base plane leave: the faces of the convex polyhedron those half-spaces bound. Every cell is planar by construction; three cells meet at each node (valence 3), as a Goldberg or Voronoi frame should. *Balanced* moves each plane in by half its cell's gap off the shell, so the polyhedron straddles the shell instead of lying wholly outside it. Measured (stage 1 tests): a 12 m Voronoi hemisphere of 60 cells, 55.8 mm off-plane as the cells lie on the shell, **under 0.00005 mm** after; the polyhedron within 155 mm of the shell (2.6 % of the radius); 400 cells on 20 m: 15.8 mm → 0, within 37 mm. A 3V Goldberg hemisphere: 11.8 mm → 0, 7 distinct panel shapes for 46 cells.

**(b) Iterative (any net).** After the projection solvers (ShapeOp, Kangaroo): each cell's corners projected onto its plane (centroid, Newell normal; for a quad the plane halfway between its diagonals), each node moved to the mean of its projections and of its point on the shell weighted by *closeness*; the base nodes held. When planarity and the shell pull against each other past 400 iterations, closeness halves, so the result is planar first and as close to the shell as that allows. Measured: a 10 m lamella hemisphere (12 meridians, 6 rings) 63.9 mm → **0.63 mm** under a 1 mm tolerance in 1 210 iterations, the nodes within 12.4 mm of the shell; a 60-cell Voronoi left on the shell and solved this way 40.8 → 0.88 mm, within 22 mm.

**(c) The report.** Per cell its deviation before (as it lies on the shell) and after (mm), the largest of each, the largest distance of a node from the shell, the iterations; a cell over the tolerance is listed and drawn orange (*Mark panels off their plane*, on by default). Triangulated nets say they are planar already; ribbed quads say so too.

## 5. Fill

Each cell gets **glass**, **opaque**, **open** (no panel) or **vent** (a glass panel marked operable; the type's `ventOpen`, 0–75°, stands every vent open, turned out about its highest side as a top-hung sash, its foot along the shell's outward normal; decision 4806), from, in order:

1. the cells picked (`setDomeCells`: cell ids → fill; kept on the element by id, so a pick survives a new span, rise or material; a pick whose cell is gone is kept and does nothing);
2. the entrance (its cells open);
3. the type's rule: **all one kind**; **alternating** (by cell order); **random share** (a hash of the cell's id and the seed, so a cell keeps its draw when others come or go); **by height** (cells whose middle is below a height); **by orientation** (cells whose normal faces a compass direction within ± an angle, the project's true north applied, the top cells, |n_z| > 0.97, never).

## 6. Type and element

`LapinDomeType.spec` holds the system: net and its numbers, planarity method, tolerance and closeness, member section and material, nodes, panel thickness, inset and materials, the off-plane mark, the fill rule. `LapinDome` holds `at`, `rotation`, `baseOffset` and its own `spec`: shell, span, span across, rise, entrance, picked cells. The configurator edits one flat spec; `updateDome` writes each key where it belongs (one undo step), so a type change moves every dome of the type. Nothing derived is stored: the net, panels, members and numbers are worked out on every ask and kept a moment by their settings.

## 7. Members, nodes, base, entrance

- **Members** run straight from node to node (planar cells make straight members natural), their section square to the shell: a **tube** (diameter and wall, the chord rule), a **rectangle** (width × depth) or a **library profile** by name (the built-in EN profiles, `CHS 88.9×4`). A member whose cells are all the entrance's is left out.
- **Nodes**: a sphere, a plate square to the shell, or none.
- **Base**: on the dome's storey plus its base offset; the base ring is the members on the base. Terrain supports (the dome on a site's ground, foundations under the base nodes) are stage 2.
- **Entrance** (stage 1, simple): a width, a height and a facing; the cells whose middle falls inside it are open and their members out. Stage 2: Standalone's vault (a tunnel shell joined to the dome, the doorway arch as a member).

## 8. Quantities (indicative)

`Lapin_DomeQuantities`: cells and the count of each fill, glass and opaque areas, members and their total length (per section), nodes (and, in the report, by valence), **distinct panels** (cells compared by sides to the millimetre and corners to 0.1°, whichever corner they start from and either way round: what fabrication cuts), footprint (the nodes' convex hull in plan), surface area, enclosed volume (the cells' fans against the base's middle). Each panel carries `Lapin_DomePanel` (cell, fill, operable, area, planarity), each member `Lapin_DomeMember` (section, length, role).

## 9. IFC

The dome is an **IfcElementAssembly** `USERDEFINED` "Dome", its parts aggregated: **IfcMember** `MEMBER` (frame and base ring), **IfcPlate** `CURTAIN_PANEL` (glass and opaque infill, the material telling them apart), **IfcDiscreteAccessory** `USERDEFINED` "Node". Why not IfcRoof `DOME_ROOF`: a dome greenhouse or pavilion is the whole envelope, walls included, and an IfcRoof's parts are expected to be slabs and coverings; IfcCurtainWall is read as a vertical facade by most tools. An assembly is what IFC4 offers for a structure of members and plates (it is how trusses and space frames travel), and stage 2 offers IfcRoof `DOME_ROOF` as an export choice for a dome that is only a roof. Each part's GlobalId comes from the dome's id and the part's key (`dome-panel:<cell>`, `dome-member:<cell>|<cell>`, `dome-node:<cells>`), so a change that keeps the cells (a new span, rise, section or material) keeps every GlobalId (tested).

## 10. Drawings

Plan: the base outline, the net above the cut as overhead lines. Sections and elevations cut the members and panels as solids (the standing rule: the engine draws). Stage 2: a dome's own symbol in plan (apex, ring) and a cutting list sheet (panels by shape with their counts, members by length).

## 11. Reuse: the garden's greenhouses

The garden extension (`../lapin-garden`, polytunnels and greenhouses, being built at the same time) can offer a **geodesic dome greenhouse** by calling `studio.addDome` with its own preset (2V or 3V, glass or polycarbonate, vents by orientation), not a second implementation: an extension's catalogue entry naming a dome type. Not built here.

## 12. Stages

| Stage | What | State |
|---|---|---|
| **S1** | Shells (cap, hemisphere, half-ellipsoid, elliptic plan); nets (geodesic, Goldberg, ribbed, Schwedler, lamella, Voronoi, honeycomb); planarity by tangent planes and iteratively, with the report; fill rules and picked cells; members, nodes, panels; entrance (cells open); quantities; IFC; the configurator with the engine's preview; the card; guide and scene | **done** (decision 1138) |
| S2 | Membrane shell over any drawn contour (Standalone's), Standalone's vault entrance, supports on terrain and foundations under the base nodes, IfcRoof DOME_ROOF on export, member profiles from the project's profile library and drawn profiles (extensibility rule), panel thickness per kind, a cutting-list sheet | proposed |
| S3 | Barrel vaults and torus segments (planar-quad translational nets), a shell from a SubD/Studio surface, circle-packing and conical meshes (offset-ready nodes), node detailing (plates with member ends cut to them) | proposed |
| S4 | Garden greenhouse presets through the extension (§11); structural export of the frame to the FEM module (members as bars, nodes as joints) | proposed |

## 13. Open questions, with recommended answers

**Answered (Ionuț, 05.12.2026): every recommended answer below is taken.**

1. **Should the dome stay in Studio or move to a module of its own?** Recommended: Studio (as the user said); it is a configurator's element, like a box, and needs nothing Studio does not have. A `domes` module only if editions want it without Studio.
2. **Tangent cells lie off the shell (up to ~2.6 % of the radius for 60 cells): is "balanced" the right default?** Recommended: yes; "touching" (wholly outside) for a shell that must clear an inner one. The report shows the distance either way.
3. **3V on a hemisphere: keep the 5/8 net with its lowest ring lifted (61/165/105), or cut at the row above (a shallower dome)?** Recommended: keep it (the full hemisphere's height and a level base); a "3/8" choice in S2 for those who prefer equal bottom triangles.
4. **Vents: a glass plate marked operable, or an IfcWindow `SKYLIGHT`?** Recommended: IfcWindow SKYLIGHT on export in S2 (operable glazing is a window to energy and facility tools); a plate now.
5. **North for the orientation rule: the project's true north (as now) or the plan's up?** Recommended: true north (what the sun sees), as Sun studies use.
6. **Iterative planarizer for non-convex shells (the membrane): hold the base nodes or let them slide along the base?** Recommended: slide along the base contour (a level base stays level, the cells find room); fixed only at the entrance's jambs.
7. **Glass thickness per fill and opaque build-ups (insulated sandwich, polycarbonate)?** Recommended: per fill kind in S2, each a material layer set like a curtain wall panel's, so quantities split by material.
