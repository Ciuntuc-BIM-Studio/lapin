# Sfinții Trei Ierarhi: what the model found in Lapin's geometry

The example is also a stress test of Lapin's engine and its advanced modelling functions (the user's request of
21.12.2026): the hard cases are built with the real functions, and what failed, was slow, was not closed or lacked an
option is written here with a minimal repro. The numbers come from the notebook's own log (section 13).

## The run (21.12.2026, origin/main bbb693f94)

Release engine (`dotnet build -c Release`), M1 Max, a new project, the notebook run as the Script panel's Run all
(`script.run` with the cells, source `project:trei_ierarhi.py`):

| Stage | Elements | Time | Triangles |
|---|---:|---:|---:|
| S01 site, grid, levels | 1 | 0.0 s | 0 |
| S02 walls, apses, niches, floor | 19 | 0.0 s | 2,244 |
| S03 buttresses | 14 | 0.1 s | 392 |
| S04 pillars and arcade | 5 | 0.0 s | 660 |
| S05 great arches, pendentives, oblique arches, tower bases | 22 | 0.2 s | 7,040 |
| S05 barrels and conches | 7 | 0.2 s | 10,434 |
| S06 main roof | 1 | 0.1 s | 10,868 |
| S06 towers | 32 | 0.5 s | 16,129 |
| S07 windows and doors | 44 | 0.4 s | 8,663 |
| S08 32 registers (Follow Me round the building) | 32 | 1.8 s | 40,682 |
| S08 blind arcade (72 niches, 17 arrayed cutters) | 17 | 1.8 s | (in the registers) |
| S08 the native openings' cutters in the registers | 7 | 1.1 s | (in the registers) |
| S08 median belt (3-strand rope, 79.6 m) | 1 | 9.7 s | 479,596 |
| S08 tower registers | 12 | 2.2 s | 3,688 |
| S09 iconostasis | 1 | 0.3 s | 981 |

- **Run all: 24 s; Run all again: 24 s, all 215 GlobalIds kept.** 215 elements, about 592,000 triangles (81 % of them the
  rope). The saved project is about 126 kB.
- The same notebook on the **Debug** engine took 318 s (the rope alone 174 s, and a slow stage's cost leaks into the next
  one's time until its bodies are asked for: the notebook now asks for each stage's bodies at its end).
- **Memory:** a new engine stood at about 0.4 GB, 1.4 GB after S06; the rope's stage adds 0.3–0.5 GB. Run after run in the same
  engine the working set kept growing (3.5–5 GB after ten runs, managed heap 2.5–2.8 GB): worth a look for a leak of
  replaced bodies.
- The app (Vite, Chrome, Metal) opens the saved project in 37–62 s (`openProjectBytes`): the rope's half-million
  triangles are most of it.

## What failed or lacked an option, and the workaround taken

1. **A Studio cutter does not cut a native wall.** The funerary niches could not be cut into the pronaos's native walls.
   Workaround: those two walls are Studio solids classed `IfcWall`. Repro: a native wall, a `studio.primitive` box
   through it, `studio.setCutter {cutOnly: [wall]}`, both in a group: the wall is whole.
2. **A native roof stands on its storey's top**: elevation + the storey's `height` (3 m when unset), not on the storey's
   level. The first roof on L02 had its eaves at 14.2 m. Workaround: every storey's height set to the gap to the next,
   the roof on L01. Not a bug, but nothing says so where `architecture.addRoof` is called.
3. **A roof's cut-out must lie on one slope** (`architecture.addRoofOpening {kind: "cutout"}` refuses: "does not fit on
   the slope"), so a tower standing across the ridge cannot open the roof. Repro: a hip roof 10 × 30 m, a cut-out 8 × 8 m
   on its ridge.
4. **`studio.fromElement` on a roof is not closed**: its deck and covering (each closed) become one soup of triangles
   (62 open edges for a plain 10 × 30 m roof), and a cutter on it then leaves the roof **whole without saying so**
   (`studio.cutters` lists the cutter as cutting it). Tried in the engine: an opt-in `union` joining the parts with
   manifold first, a test first; the union itself is not manifold (17–22 edges shared by four faces where the covering's
   edges lie on the deck's), so the change was reverted, nothing of it committed. The model keeps the native roof
   uncut: inside the towers' bases its deck crosses the vaults' void (seen in the longitudinal section).
5. **Follow Me along a closed path folds at a re-entrant corner when the profile crosses the path line.** A band whose
   section runs from 1 cm behind the wall's face to 6 cm in front, swept round the building, is not closed: a flap
   0.4 m long at each place where an apse's facet meets the body (36 open edges). Its section starting exactly on the line
   leaves 12 open edges at the altar apse's junction; 2 mm in front of it, closed. Workaround: every register stands 2 mm
   off the walls (invisible). The bands that a window's cutter cuts came out closed anyway (manifold mends them), which
   hid the bug in most registers. Repro: `studio.path3d` of the perimeter (the notebook's `PERIMETER`), a rectangle
   profile `[[0.01, 5.8], [-0.06, 5.8], [-0.06, 6.1], [0.01, 6.1]]` on a vertical plane at its start,
   `studio.followMe {upright: true}`.
6. **A polar array whose copies only touch along an edge is not closed** (the four oblique arches meeting at the square's
   corners: 19 open edges), nor are two arches whose intrados meet in one point (8). Workaround: each arch runs 2 cm past
   the corner into the next, and springs 5 cm in from it.
7. **A cutter's vertex lying exactly on a target's face leaves it open**: the pronaos windows' pointed apex at 9.70 m, on
   a register's top face, left 8 open edges. Workaround: the windows' sill 6.85 m (apex 9.65 m). Same family as decision
   4182 (near-needles).
8. **A braid along a long path is not quite closed.** The 79.6 m three-strand rope comes out with 32 open edges (and with
   `mergeStrands: false`, two of its three strands open: 13 and 4 edges), at a few places along its straight runs, with a
   closed path or an open one overlapping its start. Kept, reported by the check as a known engine limit. A braid also
   has no option for its tube's sides (they come from the one rule for curves): 480,000 triangles, 9.7 s on
   Release; a `rect` profile is 46,000 triangles and 1.9 s, but square. Repro: `studio.createPart` with one body
   `{op: "braid", points3d: <the perimeter, corners rounded 0.35 m, 0.2 m steps>, closedPath: true, pattern: "rope",
   strands: 3, pitch: 0.3, amplitude: 0.033, profile: "circle", profileWidth: 0.055}`, placed.
9. **A part body's hole may touch its outline**, and is not refused: the body is made, then any boolean on it fails with
   "Internal engine error: manifold: error 2 (the solid is not closed and orientable)". Repro: a `plane: "xz"` body
   `points: [[-1.5,0],[1.5,0],[1.5,4],[-1.5,4]], holes: [[[-1.3,0],[1.3,0],[1.3,3.8],[-1.3,3.8]]]` and any second body
   with `mode: "join"`. A U-shaped outline works.
10. **`architecture.addWallOpening {shape: "outline"}` takes its profile in the wall's coordinates** (x along the wall from
    its start, y from its base) and stores it relative to the opening; given relative (as the stored form reads, and as
    the code's comment for the stored `profile` says), it is refused "does not fit along the wall". A native door and a
    wall opening may not overlap either, so the porch's doors are parts (`IfcDoor`) in their portals' openings.
11. **Part bodies' inline `points` take no arcs**: the pointed windows, frames and portals are polygons (8 pieces an arc);
    true arcs need a part sketch.
12. **Unknown keys are not refused**: a braid's `closed: true` is silently ignored (the key is `closedPath`).

## What worked well

- Studio solids from sketches with arcs (the apses: polygon outside, semicircle inside, one closed polyline), revolves
  sliced by planes (the spherical pendentives), polar arrays (4 + 8 oblique arches, 8 drum windows, 3 windows per
  apse), stepped voids made of three cutters (two prisms and one revolve with its dome), lofts through three or four
  octagons (the spires), sketch constraints on the arcade's springing (every arch on its capital within 0.00 mm).
- Follow Me of 32 + 12 profiles round a 25-corner path and a 16-corner star: fast (the whole facade's registers 1.8 s).
- 72 blind-arcade niches as 17 linear arrays cutting one band, and every window and door cutting all 32 registers in
  one group: 3 s.
- The native hip roof over the whole outline with its three apses' polygons: right first time, apse hips included.
- `script.run` Run all twice: every GlobalId kept, including the parts, the cutters and the views.
