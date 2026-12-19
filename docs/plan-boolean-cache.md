# Large curved models: what a build works out again, kept (decision 3957, 19.12.2026)

Found while modelling Hagia Sophia with a notebook (`python/examples/hagia_sophia.py` on `feat/example-hagia-sophia`): 62
elements, Studio solids among them of 16,000 to 77,000 triangles (the dome revolved, the semi-domes, the conches, pendentives
cut by two slices), the rest native walls, columns and floors; about 274,000 triangles in the 3D view. Its full run took
about 230 s on the desktop, a run one command at a time made only partial progress in 30 minutes, and a snapshot or an open
took 15–17 s.

The rule held throughout: **no output changes**. The model, its GlobalIds, the geometry, the render (triangles, edges, plan
items) and the quantities come out bit for bit as before; every cache below is keyed so that a hit can only be what the
work would have made again, and each can be turned off for a run (`LAPIN_NOCACHE=seams,flush,step,memo,cand`).

## What was measured

Sampled with `dotnet-trace` (thread time, Speedscope, aggregated by inclusive CPU time) on the Release host while the notebook
ran, cell by cell (M1 Max):

| Where the CPU went (walls cell, 40 s of the run) | share |
|---|---|
| `Session.Trimmed` → `Seams.Edges`: the 3D view's edges less the seams, each part's faces tried against **every** face of every neighbour of the same material | 94 % |
| `CutPriorities.Apply` (booleans, `Flush.Proud`) and Studio builds | ~6 % |

In the cells with the curved parts (the rerun's exedrae, 45 s sampled): `Seams.Edges` 46 %, Studio builds 15 % (a revolved
solid and its steps built again, also as a neighbour's cutter at every revision, serially inside the cutters' list while the
other cores waited), booleans 6 %, `Flush.Move` 6 % (a cutter's faces tried against every face of the part it cuts),
`MeshSimplify.Levels` 10 %, `SolidFromMesh` 8 %.

And two that are not geometry:

- **Every model read of a script was a full rebuild.** `lapin.model.of(...)` and `lapin.model.all()` asked for `doc.snapshot`,
  which forgets every build and makes all of them again with their render (11–13 s on this model): the notebook's setup
  and summary cells took 12–13 s each for that alone, and every `column_type(...)`/`layered_type(...)` paid it again.
- The project file is 30 kB: the geometry is not stored, an open builds every element (9.7 s).

The manifold imports the earlier sampling pointed at are part of the booleans' 6 %: once the seams were fast they still
mattered for a snapshot or an open, which redo every cut (below).

## What was done

1. **Seams by a grid** (`Seams.PlaneIndex`). The neighbour faces are put in a grid of cells about twice a typical face; a face
   tries only those in the cells its box covers (within the seams' tolerance), in the plain loop's order, so the list each
   face goes on into is the same list. Fewer than 64 neighbour faces: the plain loop, as before.
2. **Seams kept with the part** (`Session.SeamEdges`). A part's trimmed edges are kept with its solid (a
   `ConditionalWeakTable`, gone with the solid) under the numbers of the neighbour solids they were worked out against
   (`SolidIds`: one number per solid for its life, never reused, so nothing keeps a neighbour alive). An element emitted again
   beside the same solids takes its edges back; `Seams.Edges` reads nothing but the solids, so they are the same edges.
3. **`Flush.Move` by normals** (`Flush.NormalIndex`). A cutter's face is tried only against the host's faces turned its way
   (normals bucketed by 1e-4; two unit normals whose dot passes the test differ by under 4.5e-5 per axis). Whether a face
   moves is an "any host face passes" over the same tests, so the moved tool is the same.
4. **Booleans kept by what went in** (`Lapin.Booleans.BooleanMemo`, in `ManifoldBooleans`). Difference, union, intersection and
   union-less are kept under the operation, the 128-bit content hash of every input in order (`SolidHash`: vertices' bits,
   loops, normals, tags) and the tag. A boolean that failed is kept as its failure and fails again with the same message.
   Least recently used out past 192 MB of results. This is what makes a snapshot, an open in the same session, an undo or a
   neighbour's rebuild cheap: the cut priorities' inputs are the same bodies, the result is taken back. (It also replaces
   "cache the manifold form of each mesh": a hit skips the import, the boolean and the reading back, and needs no native
   memory kept.)
5. **Studio steps kept** (`Lapin.Studio.StepMemo`). Each step (push/pull, fillet, shell, slice, array…) is kept under the
   content hash of the body it was done on and the step's JSON (a shell also its inner body, made first). Adding or changing
   step N does steps 1…N−1 from the memo; the envelope a neighbour's cut asks for at each revision is the same steps again.
   96 MB, least recently used out. A build made without the booleans at hand (an envelope asked for before any build with
   services) reads the key `studio:no-booleans`, which no stamp tells, so nothing it made is kept.
6. **Cutters kept across revisions** (`ModuleCatalog.CandidatesOf`). The cutters' list was made anew at each revision: every
   possible cutter's envelope built again (a Studio solid's whole build) on one core while the others waited. Now a candidate
   whose entity is the same object and whose reads all stamp as they did (`ModelStore.ReadStamp`, as the session's earlier
   builds are checked) is taken from the list before. Off with `SessionTuning.CacheCutters` (the reference tuning).
7. **`doc.nodes`**: the entities and relationships as a snapshot gives them, nothing built (`Session.Nodes`); lapinbim's
   `lapin.model` reads by it (an engine without it: by a snapshot, as before). `doc.snapshot` itself is unchanged.
8. `LAPIN_SEED_IDS=n` on the host: its new ids from a seed (as a recovered import's), so two engines given the same commands
   make the same model, ids and all, for a comparison bit for bit. Never set by Lapin.

Not changed: what a command rebuilds (the session's reads already limit it to what an edit reached), a batch already builds
once at its end, and a script's step builds after each of its commands as before (a `lapin.batch` is the way to defer).

## Measured after (Release, M1 Max, the notebook as written: one batch per cell)

| | before | after |
|---|---|---|
| Full build on a fresh project | 137 s | 19 s (13.7 s seeded) |
| Run again (the previous run removed first) | 149 s | 11 s (8.3 s seeded) |
| `doc.snapshot` of the built model | 11.7 s | 0.44 s |
| Save, then open in the same engine | 9.7 s | 0.67 s |
| Snapshot after the open | 11.8 s | 0.32 s |
| A column moved (`structure.updateColumn`) | 9.9 s | 0.46 s |
| Its undo | 9.8 s | 0.39 s |
| Engine RSS at the end | 2.8 GB | 2.5–2.7 GB |
| One command at a time (`--single`: every batch's commands sent alone, seeded) | over 30 min, unfinished (the earlier report) | 95 s |
| Open in a new engine (cold) | 12.9 s, snapshot 20.8 s | 3.4 s, snapshot 0.35 s |

The machine was shared with other sessions' builds and tests while these were taken (load averages of 45 to 200 on 10
cores), so the times are a few runs each, before and after taken alternately; the ratios held from run to run. The one
command at a time run gives the same model as the batched one (same render hashes).

**The stress tower (`pnpm perf:guard`)** passes every budget (engine open 10.4 s ≤ 20 s, heap 515 MB, reads within limits,
every display). Its cost is the walls' and floors' own builds and `MeshSimplify.Levels` (31 % of an open), few of its booleans
repeat, so it neither gains nor loses much: a cold open alternately with the old engine took 25–43 s before and 16–47 s after
wall time (57–124 s of CPU each way, the load swinging), its second snapshot 9–18 s both. Sampled, the caches' own costs in
an open of the tower are about 3 % of the CPU (hashing the solids, the memos' tables); small parts' seams are not kept (a
part's faces times its neighbours' under 50,000: worked out each time), as keeping them cost more than working them out.

**The same output.** With `LAPIN_SEED_IDS=7`, the run with every cache off (`LAPIN_NOCACHE=…` and reads by snapshot, the old
path) and the run with them on give the same render for all 96 items (positions, normals, indices, edges, plan, by hash),
after the build and after a save and open. Without seeded ids two runs of the *old* engine differ from each other in 34
native elements (walls at the narthexes' corners, the galleries' floors, the piers' edges): their geometry depends on the
GlobalIds' order (which join or cut wins between equals), so a comparison needs the same ids. That dependence is older than
this work and is left as found.

Tests: `BooleanCacheTests` — a small massing (a revolved dome with a polar array of windows as its cutter, a pendentive cut by
two slices, a ring, piers and walls cutting into them, a floor) built with every cache and without, then a pier moved, a
step turned off, two undos, a redo and a snapshot: the render as the interface holds it and every element's solids are the
same at each step, and the caches were used; the boolean memo against the boolean (a copy of the same content hits, order
matters, a failure fails again); the seams' grid against the plain loop on two drums of 400 facets; `Flush.Proud` by normals
against the plain loop.

## Memory

Bounded: booleans 192 MB, Studio steps 96 MB (estimated as `SolidHash.Bytes`), the seams' memo holds only the edges the render
already holds (shared arrays) and dies with the part's solid, the cutters' list of the revision before holds one envelope per
cutter (as the list itself did during a build). On this model the engine's resident memory at the end went from 2.8 GB to
2.5–2.7 GB (the snapshots no longer rebuild everything).

## What is left

- A cold open (a new process) still builds every element: nothing is kept in the `.lapin`. Keeping the booleans' results in
  the package (by their content hashes) would make it as quick as an open in the same session; format 3 would need a part
  for it.
- A notebook cell that runs its commands one by one (not in a batch) still has each command's diff made after it: within a
  script's step, building once at the commit would need the diffs the script reads in between to wait.
- A batch step cannot name an earlier step's result (secondary in the request; not done).
- The geometry's dependence on GlobalIds' order above.

## Stage 2: the exedrae (decision 3993, 19.12.2026)

The Hagia Sophia notebook's stage 2 (`feat/example-hagia-sophia`, 320 render items, 382,000 triangles) put arched cutters arrayed
round revolved arcades, conches with windows and voids opening the semi-domes, each host with its cutters in one group: the
exedrae cell took 55–65 % of a 67–203 s run. Sampled (thread time, the cell alone): **31 % was `Solids.Revolve` → `Loft` →
`SolidFromMesh.Build`**, the same revolved bodies made again from the same profiles at every build of the solid and of its
envelope for a neighbour's cut (another 14 % reached it through `ModuleCatalog.CandidatesOf`); then `Flush.Move` (7 %, 19 % once
the revolutions were kept) and the seams' planes of the curved neighbours (`Seams.CurvedFaces`, 10 %).

Done, no output changed:

- **Revolutions kept by their numbers** (`MadeMemo`, `Solids.Made`, 64 MB): the profile, holes, axis, angle and steps hashed bit
  for bit; the function reads nothing else, so the same numbers are the same body.
- **Tools made proud kept** (`Flush.Moved`, 32 MB): by the content of the tool and the host (`SolidHash`) and the numbers; a tool
  that does not move comes back itself, as before. Pairs under 4,096 face pairs are done again (quicker than a lookup).
- **A solid's chords of a curve kept by its content** (`Seams.CurvedFaces`, 16 MB of face indices): the neighbours' planes are
  let go after each diff, and finding their chords was the dearer half of making them again.
- All three off with `LAPIN_NOCACHE=made`.

Measured on the stage-2 notebook (Release, seeded `LAPIN_SEED_IDS=7`, load 90–240 on 10 cores, before and after taken
alternately):

| cell | before (two runs) | after (two runs) |
|---|---|---|
| exedrae, build | 87 / 48 s | 17 / 11 s |
| exedrae, run again | 76 / 31 s | 8.8 / 7.7 s |
| colonnades, build | 21 / 6.1 s | 1.7 / 2.1 s |
| semi-domes, run again | 10 / 2.4 s | 0.8 / 0.9 s |
| whole build | 140 / 80 s | 35 / 28 s |
| whole run again | 114 / 46 s | 14 / 12 s |
| open in the same engine, snapshot after | 3.8 / 1.1 s, 2.2 / 0.6 s | 0.7 / 0.2 s, 0.65 / 0.15 s |

The render of all 320 items is the same before and after (hashes of positions, normals, indices, edges, joints, plan), after
the build and the run again and after a save and open. (Both engines' render after an open differs from their render after the
build in 96 items, the doors and windows drawn as copies: that is older than this and the same before and after.)

`pnpm perf:guard` passes (engine open 12.9 s at a load of 75–95; a first run at a load of 115–145 gave 30.7 s, over the 20 s
budget, where the old engine took 20–32 s too). Opening the stress tower alternately with the old engine: 54–60 s of CPU after,
60 s before.
