# Importing big files faster and lighter: the performance plan (proposed)

Asked for on 11.12.2026, after the experiments on a 708 MB IFC2X3 file (the figures and the file are in `docs/plan-import-experience.md` §1; that plan covers what the user sees, this one what the engine does). Everything below was measured or read in the code on 10–11.12.2026; what was not verified says so. Nothing here is built.

Standing rules (CLAUDE.md): an import reproduces the file, so every change here must give the same result as today (the same elements, GlobalIds, notes and bodies); a change that touches element builds passes `pnpm perf:guard` before and after; no search over every element for each element; engine changes are Opus work.

## 1. What the CPU profile says

One `dotnet-trace` run (sampled thread time) of `project.importIfc` on the bridge model, Release engine built from `main`, `LAPIN_IDLE_TRIM=0`. The run took 257 s, not the usual ~70 s, because the machine was loaded (load average 60–86 from other sessions) and tracing adds cost. Read the **proportions**, not the seconds.

| Where the import's time went (inclusive, main thread) | Share |
|---|---|
| `IfcImport.Run` → `Reader.Elements` | 98 % |
| `Reader.Reference` → `Reader.Prepare` (what a reference needs from the file) | 94 % |
| `Reader.OwnBody` (its own body) | 80 % |
| `IfcModel.Solid` → `FacesOf` (the faces of the faceted B-rep) | 73 % |

Inside `FacesOf`, over 167 thread-seconds on a single thread:
- about 109 s (65 %) is that thread **stopped at the collector's safe points** (`PollGCWorker`), i.e. waiting for garbage collections the work itself provokes;
- about 45 s is STEP parsing (`Parser.Number`, `Value`, `NextEntity`, `Id`), and 116 s inclusive passes through `OfType(...).ToList()`, the entity lists built again at each call.

Two honest limits: the GC-wait share is probably inflated by the load (the collector's threads compete with other processes), and it is one run.

## 2. The finding that matters: the parallel pre-pass skips this file

The import already has a pre-pass that reads references **on every core** (`IfcImport.cs`, `PrepareAll`, with `Parallel.ForEach`), and then puts them in the model in order. In the profile it ran for under a second (21 threads, 24 thread-seconds), and the 215 s of `Prepare` ran afterwards, **one reference at a time on the main thread** (`Reader.Reference` finds nothing in `prepared` and prepares it itself).

Why: the list handed to `PrepareAll` is filtered to leave out elements that have a parent in the file's aggregation (`o.ReferenceOnly || !parentOf.ContainsKey(e.Id) || fills.Contains(e.Id)`, in the call just before the loop that brings the references in). Every one of this file's 39,008 elements is a child part (`IfcRelAggregates`, 95,877 of them), so the pre-pass gets almost nothing, while the loop below it still reads those parts as references (it skips only the parts whose parent is native or carries Lapin's intent).

That is a reading of the code and of the profile that agree; the exact reason the filter was written (to avoid preparing parts the loop never reads) was not looked up in the history.

## 3. Stages

**P0: the measurement protocol, before any change.** Every stage is measured the same way, on a quiet machine (load below 10, written beside each figure), median of five runs, on: the bridge model (708 MB), the three models in `docs/plan-instancing.md` (Bloc-P-4, BURKWIL_DX_B, the 1.2 GB Revit export) and the scale guard's tower. Figures: wall time of `project.importIfc`; peak and resting memory by `vmmap`'s physical footprint (not `ps`, which hides compressed pages on macOS); the 3D view's opening for the bridge model. A stage that makes any of the five models slower or heavier is stopped. The runs before the first change are the baseline.

**P1: prepare in parallel what the loop reads** (engine, `IfcImport.cs`).
- Make the pre-pass cover the references the loop will read, by one shared rule (the pre-pass and the loop ask the same function, so they cannot drift apart again).
- The cost is memory: `prepared` holds every prepared reference until its turn. Preparing all 39,008 at once raises the peak. So prepare **ahead of the loop in a window** (for example a few thousand at a time, the consumer releasing as it goes), not all at once. The window size is set by measurement.
- Expected: the part that is 80 % of the time divided across the cores, less whatever the memory costs. Not measured; this is the largest single gain visible in the profile.
- Check: the result is identical to today's (same elements, GlobalIds, notes, bodies' hashes) on the existing IFC tests and on the bridge model's 39,008 references.

**P2: fewer allocations in the faces and the parser.**
- `FacesOf` rebuilds entity lists per call (`OfType(...).ToList()`); parsed entities are not kept (by design, for memory) and so are parsed again; numbers are read by the general `double` parser. Candidates: read the face loops from the bytes without materialising lists, a small cache for entities asked for repeatedly (bounded), a direct number reader for the STEP grammar.
- Profile again after P1: with the work spread over the cores the picture may change. P2 is chosen from that profile, not from this one.

**P3: the collector.**
- Re-profile on a quiet machine after P1 and P2 and see whether the GC waits remain. Options to measure, not to assume: the latency mode during an import, the amount of allocation avoided in P2.
- **Not `HeapCount=4`.** It cut the memory left after an import (4.5 GB instead of 7.4 GB) but the engine died with SIGBUS inside .NET's background GC in 3 of 12 imports with it and 0 of 24 without (same build with 10 heaps: 0 of 12; a clean `main` build: 0 of 12). This points at the setting, not at the idle-trim fix. It is worth a report to dotnet/runtime (the stack is in the crash reports; a search found a related .NET 10 macOS arm64 GC regression, dotnet/runtime PR 131708, with a different symptom) and a retest on a newer 10.0 servicing release (here 10.0.8).
- The idle-trim fix (the trim no longer runs while a call is in flight; once, about 22 s after the import) is separate and safe in those 12 trials; it is on its way to `main` on its own (decision 2700).

**P4: the memory the import leaves** (from the heap dumps, `docs/plan-import-experience.md` §1; separate decisions, each measured against P0).
- No B-rep solid kept for a reference's body: about 650 MB live and most of the ~20 GB burst at the end of the import (so the peak and, probably, time). Touches picking, drawings and booleans: a decision of its own.
- Interned strings and shared property sets in the attribute JSON (estimated 300–600 MB, not measured), `Session._meshes` freed once sent (~400 MB).

**P5: opening the project in the page.** 50 s and 570 MB sent to the page for the bridge model; not profiled. A profile of the page and of the diff's serialisation comes first.

## 4. Targets (to confirm)

Proposed, from what the profile suggests, to be revised after P1: the bridge model imported in under 40 s on the M1 Max when quiet; the engine's peak under 6 GB; the memory left under 3 GB a minute after. The three older models must not get slower or heavier. If P1 does not bring the time under 100 s on a quiet machine the profile above was wrong and the plan is redone.

## 5. Risks

- P1 trades memory for time unless windowed; the window must be a measured number, and a small computer's memory (`system_info`) can set it.
- Parallel preparation must not change the order in which references are put in the model (their ids and order are part of the result).
- A pre-pass that prepares parts the loop later skips wastes time and memory: the shared rule must say exactly what the loop reads.
- The profile came from one loaded run: P0 comes first so that the next decisions rest on quiet-machine numbers.

## 6. Questions for the user

1. Are the targets in §4 the right ones, or is a figure per computer size (8, 16, 32 GB) wanted?
2. P4's removal of B-rep solids for references touches picking and drawings: is it in scope now, or after P1–P3 are measured?
3. May the engine hold a window of prepared references, which raises the peak by its size, as the price of the speed?
