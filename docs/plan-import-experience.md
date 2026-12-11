# Importing big files: progress, clear failures, choosing what comes in, and the memory it costs (proposed)

Asked for on 10–11.12.2026, after a forum user could not load a 708 MB IFC. Everything below was measured or read in the code that day; what was not verified says so. Nothing here is built yet except the idle-trim fix (§5, unmerged).

Standing rules that apply (CLAUDE.md): an import reproduces the file and never writes to it; simplification is the user's explicit choice, never a default; every command is one undo step; GlobalIds stay stable; new interface strings go in all languages of `ui/src/i18n`; a change users see updates the guide and its scene.

## 1. What a heavy file does today (measured)

The file: an IFC2X3 bridge model from a Revizto export, 708 MB, 10.3 M entities (3.95 M points, 1.26 M faces, 134,882 `IfcBuildingElementPart`, 39,008 mapped items), no storeys, one kind of element. Release engine, M1 Max with 64 GB, other work running (load 20–50), so times are noisy and only the memory figures are worth quoting.

| | |
|---|---|
| Import (`project.importIfc`, `asProject`) | 69–150 s; 39,008 references, nothing recognised as native; 33,909 elements share 2,669 repeated bodies (kept once); 95,874 parts left out (no body) |
| Engine memory | peak 6.6–11.6 GB, 3.3–6 GB left after, for a saved `.lapin` of 42 MB |
| Open in the 3D view (Chrome, GPU) | 50 s to show, 570 MB sent to the page; Drawing 52.8 fps, Medium 43 fps; page heap 1.6 GB, engine 4.2 GB |
| *Optimize IFC* on the file | 708 → 439 MB in 9 s, but 4.5 M of the 10.3 M entities were unused orphans and only 274 of 1,780 bodies simplified (1.21 M → 1.19 M triangles); importing the copy was not faster (118 s, 7.1 GB peak). The weight is not in orphans or reducible meshes. |

Where the memory goes (full heap dumps, `dotnet-dump`):
- The **live** managed heap is 2.5 GB, both when the import returns and after trimming. The rest of the 7–11 GB is garbage the collector has not collected: at the peak 8.5 GB of 11 GB is dead; ten server-GC heaps each keep ~700 MB reserved.
- Live: ~1.1 GB attribute JSON of the 39 k references (5 M string values, many repeated per element), ~650 MB B-rep solids of stored bodies, ~414 MB render meshes (`Session._meshes`).
- The file's bytes and STEP index (~860 MB) are held only during the import; `_surveyed` is cleared.
- The peak is a burst at the end: ~20 GB allocated in 5 s building solids, almost all dead afterwards.
- macOS `ps` RSS hides compressed pages; the reliable figure is `vmmap`'s "Physical footprint". An earlier "486 MB" reading was compression, not a small heap.

GC settings (same file, same machine, single runs): workstation GC, `GCConserveMemory`, a heap cap of 8 GB and 4 heaps all moved the figures by a few GB at most, none by an order. The import fits under an 8 GB heap cap (so a 16 GB computer can take it), not an 8 GB computer.

## 2. What the interface does today (read in the code)

- **Choosing what comes in** exists: `ImportIfcDialog.tsx`, after `project.ifcSurvey`: elements by discipline (architecture, structure, MEP, furniture and equipment, site, other) and by kind with counts, storeys with counts (an empty one starts unticked), the import's rules (a repeated body kept once, flat bodies, far elements, duplicates, ports and openings as objects, **Simplify meshes within (mm)** off by default, numbers as text, property sets left out by name) and the mode (auto, editable, references only, link). Fragments and BOS have their own surveys. It is not offered for the other formats (DXF, meshes, point clouds, SDNF; not checked one by one).
- **Progress** exists: `ifcImport.ts` and `BusyOverlay.tsx` show a title, a stage, a bar, the elapsed time and Cancel where the call can be stopped, fed by the engine's `progress` events (`EngineDispatcher.ReportProgress`, 24 call sites, mostly IFC, publishing and CDE sync). The IFC import reports "Indexing the file" and "Reading the file" with `done = total = 0`, then "Building the model": 50–70 s on the big file with no number.
- **Errors**: a failed call is one `notify(message)` toast. When the engine process dies mid-call the user reads `The engine closed` (seen on 10.12: a SIGBUS inside .NET's background GC, §5).
- **Warnings** such as "95,874 × IfcBuildingElementPart left out" travel in the command's result `notes`; nothing shows them while the import runs.

## 3. Gaps, in the order they hurt

1. A long stage with no numbers, and a failure that is one disappearing line with no cause.
2. No estimate of what a file will cost before choosing: `survey.size` is there, memory and time are not, and nothing warns that this computer may not cope.
3. A file like the bridge has one kind and no storeys, so the filters have nothing to cut. What would: a name, a property set or an aggregation, and the heaviest bodies by triangles (a survey figure).
4. The rest of a file cannot be brought in later without importing it all again (unverified: a group keeps its file's path in `source`, so reopening the survey over a group may be possible).
5. The same choices and the same progress for the other formats.

## 4. The plan, in stages

**S1: progress and clear failures** (engine and interface; IFC first, then the other imports one by one).
- Finer stages with counts in the IFC import (index, elements built `n / total`, bodies, sending the model to the page), reported through the same `ReportProgress`; every other import command reports its own stages the same way. First an inventory: which import commands report nothing today.
- An import **summary** kept on screen at the end: what came in (elements, references, by class), what was left out and why (the `notes`, counted by reason), warnings; copyable.
- **Failures with a cause and a next step**, not a toast: the engine's message, a probable cause where the engine knows it (a file of an unknown schema, a damaged STEP entity with its number, out of memory), **Copy details** and **Report this**. The panel stays until closed.
- **A dead engine is said so**: when the connection drops during a call, the interface says the engine stopped (and, when the process reports it, why), offers to restart it, and keeps the project's recovery journal in view. Whether the engine can name an out-of-memory exit before it dies is not known; the interface can at least tell "stopped by itself" from "closed by the user".

**S2: choosing what comes in, better** (interface, with survey figures from the engine).
- A **cost line** in the dialog: the file's size, an estimate of the engine's peak and of the time, from a rule fitted on several real files (this one is one point: peak ≈ 9× the file; not a rule yet), and a warning when the computer's memory (`system_info`) is below it, with **Optimize IFC first** and **Import only part** next to it. Calibrate on at least five files of different makers before showing a number.
- Filters beyond kind and storey, shown when the file's kinds are few: by name pattern, by property set, by aggregate, and the N heaviest bodies by triangles with a tick each.
- The choices of a file remembered by its hash, and presets (Everything, Light: no MEP and no furniture, Structure only).
- The same dialog for the formats that have a survey today, and a short one (size, count, rules) for those that do not.

**S3: part now, the rest later** (engine and interface; needs a decision on what "later" means).
- A group made by an import offers **Add more from this file…**: the survey reopens over the file named in `source` with what is already in ticked and unavailable, and the import adds the rest to the same group. GlobalIds of what is already there stay (they come from the file). The file is not on disk any more: say so and offer to locate it.

**S4: memory** (engine, Opus; each change on its own with a measurement).
- Done on branch `fix/idle-trim-profile`, unmerged: the idle trim no longer runs while a call is in flight (it ran 17 full compacting collections inside one import); after the import it trims once, ~22 s later.
- Pending the crash check (§5): the server collector limited to 4 heaps (measured: 4.5 GB left instead of 7.4 GB, same import time), by one runtime option.
- Larger, to decide separately: no B-rep solids for reference bodies (about 650 MB live and most of the end burst, so the peak too; touches picking, drawings and booleans), interned strings and shared property sets in the attribute JSON (estimated 300–600 MB, not measured), `Session._meshes` freed once sent (~400 MB).

## 5. Open points that block parts of the plan

- **A crash in the runtime.** One of five imports on 11.12.2026 ended with the engine killed by SIGBUS in `SVR::gc_heap::background_mark_simple1` (.NET's background GC, not Lapin code), seconds after the import started; that run had both the idle-trim fix and `HeapCount=4`. Whether either causes it, or it is a .NET 10 fault, is being checked with 16 short trials (4 heaps against 10 heaps). Until then `HeapCount=4` is not merged, and the idle-trim fix waits with it. If the crash is the runtime's, S1's "the engine stopped" message matters more, not less.
- Whether the trim after an import always arrives: it came ~24 s after the import in two of three runs and not within 50 s in one; the criteria are in `IdleTrim.Wanted`.

## 6. Questions for the user

1. S2's estimate: show it always, or only above a size (say 100 MB)? A wrong number is worse than none, so it starts as a warning on size alone, and becomes a figure once calibrated.
2. Are the filters' choices remembered per file (by hash), or always reset to Everything?
3. S3: should "add more later" work when the file has moved, by asking for its place, or only when it is where it was?
4. Which imports besides IFC come first in S1 (Fragments, BOS, SDNF, DXF, meshes, point clouds, Archicad, Speckle)?

## 7. Testing

- A generated heavy IFC for the engine's tests, so the suite does not need the real file: many parts in one kind, no storeys, a repeated body, an unreadable entity (for the failure panel).
- The real file and the scale guard's tower (`pnpm perf:guard`) for the memory and the 3D figures, before and after each S4 change; the figures above are the baseline.
- Interface tests for the summary and the failure panel; a guide scene for the dialog's cost line and one for a failed import; pages in `docs/user` and `docs/user/ro`.
