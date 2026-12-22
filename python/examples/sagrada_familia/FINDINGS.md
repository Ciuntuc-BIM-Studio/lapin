# The Sagrada Família: what the model found in Lapin's geometry

The example is a stress test of Lapin's own engine (the user's request of 22.12.2026): every surface is made with Lapin's
commands (native walls, slabs and footings, Studio solids, parametric parts with twisted extrusions, intersections,
revolves, lofts, cutters and arrays, curtain walls), with no imported mesh and no outside kernel. What failed, was slow,
was not closed or lacked an option is written here with a minimal repro, ranked by how much it matters. Nothing in the
engine was changed: the fixes come later, one at a time.

## The run (22.12.2026, origin/main 678fd49de)

Release engine (`dotnet build -c Release`, the desktop app's garbage collector settings), M1 Max, a new project, the
notebook run as the Script panel's Run all (`script.run` with the cells, source `project:sagrada_familia.py`), twice:

| Stage | Elements | Run 1 | Run 2 | Triangles |
|---|---:|---:|---:|---:|
| S01 site, grid, storeys | 2 | 0.2 s | 0.0 s | 28 |
| S02 walls, footings, floors, chapels | 40 | 4.0 s | 0.2 s | 21,422 |
| S03 columns (4 part types, 49 copies, 49 pads) | 98 | 22.8 s | 8.6 s | 1,596,160 |
| S04 hyperboloid vaults (5 part types, 30 copies) | 35 | 5.4 s | 2.1 s | 348,928 |
| S05 hypars and helicoids (4 types, 41 copies) | 41 | 5.4 s | 4.3 s | 588,140 |
| S06 towers (8 types, 18 copies) | 18 | 10.8 s | 4.0 s | 357,720 |
| S07 facades (portals, Passion columns, stained glass) | 21 | 8.4 s | 5.4 s | 21,012 |
| S08 Schools | 3 | 0.3 s | 0.1 s | 5,958 |

(Each stage's time includes asking the engine for its bodies, so a stage's building is counted in it.)

- **Run all: 80 s; again 50 s, all 258 GlobalIds kept.** 258 elements (55 IfcColumn, 39 IfcSlab, 61 IfcFooting, 36
  IfcStair, 27 IfcWall, 22 proxies, 6 curtain walls, 6 openings, 5 IfcRoof, the grid); 28 part types placed 162 times.
- **Triangles: 2,942,713** counting every copy, **556,878** counting each part type once (what instancing has to draw). A
  column is 26,000–41,500 triangles (porphyry 41,498), a helicoid stair 144,992, a tower 18,600–24,700, a vault bay
  8,800–14,900, the apse's hyperboloid 28,644.
- **Every body closed**: 618 bodies checked (one copy of each part type), 0 open edges. The double twist, the knots'
  doubling stars, the cut hyperboloids, the towers' 64–144 arrayed openings: all watertight.
- **Memory**: a new engine 166 MB; 3.19 GB working set (2.60 GB managed heap) after the first Run all, 3.32 GB after the
  second; 2.0–3.3 GB inside a run. The project saved is 136 kB (parts are kept as definitions).
- The app (Vite, Chrome) opened the engine's project and drew it in 3D within 15 s.

## The second pass's run (22.12.2026, origin/main fac7ed38a)

The second pass made the model read as the building (the roofs, the vaults over everything, the branches ending in them,
the facades, the tower cluster, the finials, the cloister: DIMENSIONS.md, "Second pass"). The same Release engine and
runner, a new engine, Run all three times (the third with only two labels changed):

| Stage | Elements | Run 1 | Run 2 | Triangles |
|---|---:|---:|---:|---:|
| S01 site, grid, storeys | 2 | 0.1 s | 0.0 s | 28 |
| S02 walls, clerestory, footings, floors, galleries, chapels | 53 | 2.5 s | 0.2 s | 29,250 |
| S03 columns (23 part types, 49 copies, 49 pads) | 98 | 30.4 s | 11.8 s | 1,336,352 |
| S04 vaults over the whole basilica (5 part types, 47 copies) | 47 | 7.8 s | 3.2 s | 455,774 |
| S05 hypars and helicoids | 41 | 7.5 s | 5.4 s | 588,140 |
| S06 towers, finials, symbols, stepped base, bridges | 39 | 16.8 s | 6.8 s | 638,044 |
| S07 facades (portals, cypress, Passion portico and pediment, Glory portico) | 62 | 5.4 s | 4.5 s | 300,525 |
| S09 roofs, gables, windows, cloister | 116 | 9.2 s | 6.3 s | 56,004 |
| S08 Schools | 3 | 0.2 s | 0.3 s | 5,958 |

- **Run all: 120 s on a new engine; 74 s and 80 s again** (other agents' builds shared the machine; the first pass's 80 s was
  timed on a quieter one). 461 elements (76 proxies, 80 IfcColumn, 44 curtain walls, 61 IfcFooting, the grid, 51 openings,
  21 IfcRoof, 55 IfcSlab, 36 IfcStair, 36 IfcWall); 84 part types placed 269 times, only the Schools' wall type with
  copies that differ (finding 1).
- **Triangles: 3,419,848** counting every copy, **1,356,386** counting each part type once (the first pass: 2.94 million and
  557,000). The columns are 23 part types now, one per order and set of branch heights, so instancing draws 2.4 times as
  much as before for a forest whose every branch ends in a vault (204 branches on 49 columns).
- **Every body closed**: 2,250 bodies checked (one copy of each part type), 0 open edges.
- **Memory**: a new engine 150 MB; 2.82 GB working set (2.23 GB managed heap) after the first Run all, 3.20 GB after the
  second, 3.33 GB after the third (finding 3: it still grows). The project saved is 226 kB.
- **GlobalIds**: all 461 kept by the second Run all; the third gave 20 of the 51 wall openings each other's ids and kept
  every other element's (finding 13).

## What failed or lacked an option, and the workaround taken

### 1. Overlapping elements cut a placed part where it stands: its copies stop being instances, and the cut can open it (high)

A part classed `IfcBuildingElementProxy` is cut, without a word, by an `IfcColumn` or `IfcWall` it overlaps: its body is
built again for that copy alone. In the model 5 of the 28 part types have copies whose bodies differ (two of the Passion
towers' types, one of the Glory's, the Evangelists' with 3 bodies for 4 copies, the Schools' wall), so they are no longer drawn as instances, and the
engine builds every copy (`session.memory`: 257 builds, 493 MB of build data, for 162 copies of 28 types). When the
Passion narthex's leaning columns (smooth lofts, `IfcColumn`) stood inside the Passion towers, the towers' shells came
back **open: 9, 19 and 10 open edges** on the three copies cut; deleting the column closed the tower again.

- Repro: a part `tube` (one body `{op: "revolve", plane: "xz", points: [[4,0],[4,30],[3.4,30],[3.4,0]], axis: {at: [0,0], dir: [0,1]}}`)
  and a part `bone` (one body `{op: "loft", smooth: true, points: <12-gon 1.04 × 0.9 m>, profiles: <six more 12-gons
  scaled 0.75, 0.55, 0.5, 0.55, 0.75, 1.0 at z = 3.33 … 20 m>, origin: [0,0,0], rotate: [0,-8,0]}`), placed at (x, 0) and
  (x − 1, 3.6). Both `IfcColumn`, or both proxies: the tube has 846 triangles. Tube a proxy, bone an `IfcColumn`: the
  tube has 2,893 triangles (cut). With the tower of section 7 (`tower_part("…107.4 m", 4, 107.4, 48.3)` with its
  pinnacle) in place of the tube, the cut tower has 9 open edges.
- Expected: a part's copies stay copies of one body (cut, if at all, by an explicit cutter or opening), and a cut keeps
  the body closed.
- Workaround: the narthex's columns stand in front of the towers (x = −39.5 m), not in them. The towers that walls or
  the columns' branches still cut stay cut (listed by section 11 of the notebook).

### 2. A sweep along a helix folds when the profile is wider than the path's pieces are long (high)

The helicoid stairs could not be swept: `studio.createPart` with a body `{op: "sweep", plane: "xz", points:
[[-0.55,0],[0.55,0],[0.55,0.2],[-0.55,0.2]], path: {points: <a helix of radius 0.9 m, 48 points a turn, rising 3.2 m a
turn, 6 turns>}}` is refused: *"Helicoid: The section folds on the side of the path from (0.9, 0, 0) to (0.892, 0.117,
0.067) (0.135 m): it reaches farther into the bends at its ends than the side is long, by 0.128 m."* Follow Me's mitre
rule treats a smooth helix as a chain of sharp corners; the swept surface itself (a helicoid with its inner edge at
r = 0.35 m) does not fold. Finer path points make it worse (shorter sides).

- Expected: a smooth path (a helix, a spline) is swept along rotation-minimising frames, not mitres; folding is judged
  against the path's curvature radius, not its pieces' length.
- Workaround: a twisted extrusion is a helicoid: each horizontal slice of `{op: "extrude", twist: 360 × turns}` of a narrow
  wedge is the wedge turned by its height. See 4 for why it needed two wedges.

### 3. The engine's memory grows run after run (high; also found by the Trei Ierarhi example)

On the engine used while the notebook was written (about ten Run alls, most of them rolled back by a failing cell), the
working set reached 4.5 GB and the managed heap 4.0 GB, against 3.2 / 2.6 GB after one Run all on a new engine; a
rolled-back run's first stage already started at 1.4–2.8 GB. Each Run all replaces 258 elements (162 placed parts):
replaced and rolled-back bodies seem to be kept. Repro: a new engine, `script.run` the notebook five times,
`session.memory` after each.

### 4. A twist turns about the outline's middle only (medium)

A part body's `twist` turns each section about the middle of its outline's box (`PartBodies`, `Solids.ExtrudeChanging`);
there is no centre or axis to give. A single wedge of the helicoid, standing off the axis, would turn about its own middle.

- Workaround: two opposite wedges joined by a strip through the core (one outline, its middle on the axis): two ramps
  winding round each other, a double helix (`double_wedge` in section 6).
- Expected: a centre to turn about (`twistAbout: [u, v]`, or the sketch's origin), as `revolve` has its axis.

### 5. A Studio solid's extrusion takes no twist, and says nothing (medium)

`studio.extrude {profileId, depth: 3.5, twist: 15}` on a model sketch makes a straight prism: 50 faces for a 48-corner
star, the same as without `twist`. `twist`, `scaleEnd`, `rise` and `turns` are read only for sweeps
(`StudioModule.Create.cs`), but the catalogue lists them for `studio.extrude` and the key is not refused. A part body's
extrusion does twist.

- Workaround: every twisted column is a part.
- Expected: the model's extrusion twists as the part's does, or refuses the key.

### 6. A loft joins two profiles by flat triangles: a hyperbolic paraboloid comes out as two planes (medium)

A straight loft between two thin rectangles on skew lines (the hypar `z = 3·(x/3.75)·(y/3.75)`, one profile at x = 0,
the other at x = 3.75 m) splits each warped side once along a diagonal: **0.73 m off** the saddle at the middle of the
panel (1.48 m against 0.75 m), 0.47 m at a quarter. Through eleven exact sections it is still **0.12 m off** (each strip
split by one diagonal). The twisted extrusion, by contrast, lays its warped sides in pieces and is smooth.

- Repro: a part with `{op: "loft", plane: "yz", points: [[-3.75,-0.25],[3.75,-0.25],[3.75,0],[-3.75,0]], profiles:
  [{plane: "yz", points: [[-3.75,-3.25],[3.75,2.75],[3.75,3],[-3.75,-3]], offset: [3.75,0,0]}]}`; sample its top face at
  (1.875, 1.875).
- Expected: a straight loft is a ruled surface, cut by the one rule for curves (`Chords`) across and along the rulings.
- Workaround: eleven sections for the Glory narthex's four hypars (0.12 m is left; a smooth loft would be exact here and
  is worth trying).

### 7. A loft re-matches its profiles' corners, so a ruled hyperboloid cannot be lofted (medium)

Two 24-gons of radius 3 m, the top one turned: a ruled hyperboloid's waist would be R·cos(θ/2). The loft lines both rings
up again from the ray east of their middle (`Solids.Matched`), so the turn is lost or garbled: turned 7.5°, the rulings'
middle stands at 2.968 m; turned 37.5°, at **0.902 m** (2.841 m expected: the rulings join far corners and the body nearly
pinches); turned 67.5°, at 2.968 m (2.494 m expected).

- Repro: `{op: "loft", points: <24-gon r 3>, profiles: [{plane: "xy", points: <the same turned θ>, offset: [0,0,6]}]}`,
  θ = 37.5; measure the side edges' midpoints.
- Expected: an option to keep the corners as given (`match: "index"`), so a twisted ruled surface can be lofted.
- Workaround: every hyperboloid is a revolved hyperbola (exact, and closed).

### 8. A loft whose profiles fold back is built open without a word; inline profiles' offsets add to the body's (medium)

The Schools' roof first came out with **102 open edges** (60 with three profiles), not refused: its 25 inline profiles had
absolute offsets while the body had its own offset too, so they were placed at the body's offset plus theirs and the
loft went back over itself. That an inline profile's `offset` is relative to the body's is reasonable but nowhere said;
a loft whose stations cross each other should be refused as a sweep that folds is.

- Workaround: the profiles' offsets relative to the first (`x - secs[0][0]`): closed, 5,048 triangles.

### 9. A part's bodies cannot be united after an intersection (low)

Each shaft section is a pair of bodies, the second `mode: "intersect"` with the first; the next section starts a new body
(`mode: "new"`) because `join` would unite it with the section and the following `intersect` would then cut the section
away. So a column is six touching solids (base, three sections, knot, branches), each closed, not one body. A step that
unites a part's bodies (or `of` for what `join` unites with) would make it one.

### 10. Formulas in a part's definition take no `=` (low)

`{"points": [["=-W/2", "0"], …]}` is refused: *"Massing's corners: „=” cannot stand at 1."*, while the Parts editor asks for
formulas as `=W`. Without the `=` they work (the Nativity portal: one part, three copies with their own W and H).

### 11. Twisted extrusions are heavy (low)

A twisted extrusion takes a station every 5° of turn and lays each side in up to 48 pieces (`TwistSteps`, `TwistPieces`),
with no option: the double helicoid (2,160° over 19.2 m) is 144,992 triangles, more than six towers; a granite column is
35,397. The columns' 1.6 million triangles are the model's largest share (54 %).

### 12. Roofs cut placed parts too, and a wall's 0.1 m overlap cuts a tower (high; extends 1)

Finding 1 holds for `IfcRoof` parts as well: the second pass's lean-to roofs (parts classed `IfcRoof`) ran over the outer
walls' tops, where the bays' gables (proxies) stand, and cut them by a few hundredths: 14 copies of one gable part came back
as 5 different bodies (1,822–1,834 triangles), so not one instance. Two Evangelist towers whose shells came within 0.1 m of
a clerestory wall's end (its join reaching past the end) were cut by it: 4 copies, 2 bodies.

- Repro: the part `gable · side bay` of section 9 placed at (22.5, −41.25, 33.01) turned 90°, and the part `roof · lean-to`
  (W 15, L 30, R 2.5) at (8.1, −30.6, 33), both of the model's classes: with the roof stopping at the wall's inner face the gable
  has 1,822 triangles (every copy alike); with the roof running 1.2 m further, over the wall, its copies have 1,822–1,834.
- Workaround: every roof stops at the inner face of the wall it meets; the Evangelists stand 0.1 m clear of the clerestory.
  Only the Schools' walls (pass 1) are still cut.

### 13. Run all can hand wall openings each other's GlobalIds (high)

A cell run again gives what it makes the GlobalIds of what its last run made, "the n-th new entity of a class the n-th old
one's" (`IdReuse`, decision 3502), taken in the old entities' order in the model. Native wall openings are not kept in the
model in the order they were made, so every other Run all hands them round: in the model, 20 of 51 `IfcOpeningElement`s took
another opening's id (every id still there, on another opening), on alternate runs, whether or not the app had opened the
project in between. A tag, a dimension or a schedule row naming an opening would jump to another window.

- Repro (a new cell, run alone with `script.run` and `source`, three times): two walls A (200,200)–(220,200) and
  B (200,210)–(220,210), six openings `architecture.addWallOpening` at along 3, 9, 15 on A then B (or interleaved), each
  renamed `opening k`. The model keeps them as 1, 3, 5, 2, 4, 6 (interleaved: 1, 5, 4, 3, 2, 6); after the second run
  they are 1–6, and the third run gives opening 2 the id opening 3 had, and so on.
- Expected: an entity takes again the id of the old one made at the same step (its creation order, or its host and
  place), as walls, slabs and placed parts already do here.
- Workaround: none in the notebook; section 11 reports openings that swapped ids as this known limit and fails on any
  other change.

### 14. A bare opening has no pointed head (low)

`architecture.addWallOpening` takes `shape` rect, segmental, elliptical, round, radiused or circle (`Openings.BareKinds`);
Gaudí's windows are pointed parabolic arches, which a bare opening cannot be except through `profile`. The windows use
`elliptical` with a rise of 2.2 m.

## What the geometry itself showed

- The double twist works as Gaudí's law says, and closes: each order's three sections start from stars of n, 2n and 4n
  points, worked out exactly in Python (both turned stars are star-shaped about the axis, so their intersection's radius
  at each angle is the smaller of the two) and handed to the engine as the next section's outline.
- With rounded stars the doubling fades fast: the third section is round within 0.2–0.7 mm. Gaudí's own columns keep
  their flutes longer, so his points are sharper or his turns larger than the model's ±90°/n (the angle is not
  published: DIMENSIONS.md).

## What worked well

- Parametric parts as the unit of everything that repeats: 49 columns from 4 types, 30 vault bays from 5, 18 towers from 8,
  32 helicoid steps from one; placed in one call each, kept as definitions (the saved project is 136 kB).
- Twisted part extrusions intersected (`mode: "intersect"`) gave closed double-twist shafts in all four orders, with a
  polar array of tilted, double-twisted branches inside one body's own steps.
- Revolved hyperbolas with a revolved cutter (the skylights), a polar array of cutters in a half ring (the ambulatory), a
  polar array then a linear array of one cutter (64–144 openings a tower): all closed, fast.
- Native walls round a Latin cross with a curved apse wall (three points), strip footings under them, pad footings under
  49 columns, a floor and the choir galleries: right first time.
- `script.run` Run all twice: all 258 GlobalIds kept, parts and placed copies included.
