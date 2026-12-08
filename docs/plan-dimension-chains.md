# Automatic dimensions: one line per building side, room chains, dimension groups: plan

Asked on the forum, topic 415 (Rychlas, 07.12.2026), after Exterior dimensions and Room dimensions had been in use for a while. Topic 413 (Leo9idas) adds one point: generated dimensions that stay up to date when an opening is added. Decision 1660. This is a plan; nothing in `engine/` or `ui/` was changed for it. File references are to `main` at e86c0f5af.

## The requests

- **A.1** On a stepped building side, the exterior strings stay on one line instead of following each step (an option in Dimension rules).
- **A.2** On a stepped side the whole length is missing; each step has its own overall. A "building form" string: the side's total, and the steps' totals only when asked.
- **B.1** Room dimensions measure the walls between rooms (an option).
- **B.2** The exterior walls' thicknesses at the ends of a room chain (an option).
- **B.3** The rooms in a row dimensioned by one chain, not one string per room (an option).
- **B.4** No duplicate strings where two rooms share a wall.
- **C** Fewer exterior strings that only repeat what another string already says.
- **D** Dimension **chains** (one line of dimensions) and **groups** (chains stacked at set distances from the wall and from one another), with temporary dimensions between them when one is selected.
- **E** Move a whole chain or group off the wall by a distance, the measured points staying (AutoCAD's dimension stretch).
- **F** Link dimensions into a chain or group, and take one out.
- (413) Generated strings that follow the model, with a switch for large projects.

## 1. What exists (verified)

- **Exterior dimensions** (decision 570, `Lapin.Drafting/ExteriorDimensions.cs`): the plan's cut gives the facades (an outside wall face, rays escaping the building, openings' boxes closing the gaps); outside faces **on one line** one after another are one facade. Each facade gets parallel strings in the rules' order (details, openings, axes, rooms, overall), each point held on what it measures (wall faces, core, axes, openings, grid axes). Run again, it replaces its own strings (`exteriorString`, `facadeWalls`) and keeps the user's. A string that says no more than the facade's ends is left out (the overall says it).
- **Room dimensions** (decision 249, `RoomDimensions.cs`): one string per side of each room's outline, inside the room, points at corners and wherever the cut meets the side (wall ends, jambs); sides in line are one side; an optional overall per side further in. Run again for a room, its strings are made anew.
- **Dimension rules** (`DimensionRules`, Annotate → Dimension rules…): strings and their order, offset and spacing in paper mm, dimension style, measure to (faces, core, axes), narrowest opening; in `.lapinstandards`.
- **A string is already a chain:** one dimension object holds every point of one dimension line (`docs/spec-drafting-cad.md`). Properties split a string into single dimensions and join single ones in line (`drafting.splitDimension`, `drafting.joinDimensions`); Ctrl/⌘-click on an end grip continues the string, Alt-click on a point's grip takes it out (forum topics 73, 74).
- **Stacking** (forum topic 236): a dimension line dragged near a parallel one snaps at the rules' spacing from it, with a dashed guide (`ui/src/modules/drafting/dimStack.ts`).
- **Text placement** (decision 601): values that do not fit are moved clear of every string of the view; a value moved by hand (`textAt`) keeps its place.

**A.2 and B.4 are not faults of the code**, they are how it was designed: a facade is a run of faces on one line, so a stepped side is several facades, each with its own overall, and nothing measures the side as a whole; room dimensions measure every room on its own, so two rooms either side of a wall both measure it, and a plain rectangular room says each length twice (opposite sides). Both are fixed by the options below, not by changing what the commands make today.

## 2. Stages

### D1. Building sides (A.1, A.2, C)

- A **building side** is every facade facing the same way (normals within 0.5°). `ExteriorDimensions.Sides` groups them; the strings of one side are made once for the side, not per facade.
- New rule **Strings on one line per side** (`alignSides`, default off): every string of the side lies at the outermost facade's offset plus spacing, its points projected from each facade (the extension lines get longer for the recessed parts). Off: today's strings.
- New string kind **building** (the whole side: from the outermost corner at one end to the outermost at the other, held on those corners), placed outermost. The present per-facade overall becomes **steps** (the facades' own lengths, one chain along the side), shown only when asked. The default order stays today's list, so a project's rules give the same strings until the user adds `building`.
- **C, the redundant strings:** a string whose points are all already in the string inside it is left out (today only a string with two points is); a step chain with one step is left out when `building` is on. Each rule is tested on the reported shapes.

### D2. Room chains (B.1–B.4)

- **Chain rooms in a row** (`roomChains`, default off): the room strings that lie on one line (within 2 mm, the same way in) become one chain crossing the walls between them; the walls' thicknesses are then segments of it (B.1, B.3). Rooms whose sides are not in line keep their own strings.
- **Wall thickness at the ends** (`roomChainEnds`, default off): the chain is carried through the exterior wall at each end, measured to its outside face or core, as the rules' measure to (B.2).
- **No duplicates** (`roomDedupe`, default on for new projects, off in existing ones): a side is left out when the same points along the same line are already in a string of the same run (the other room across a shared wall, the opposite side of the same room) and it belongs to no other chain. Which one stays: the one to the left or below on the sheet (the reading convention), unless it is in a chain.
- Room overall strings follow the same rule.

### D3. Chains and groups (D, E, F)

- **Chain** = today's string (no new object). **Group** = strings that share a `dimGroup` id, ordered from the reference outward, each with its distance (`groupOffset` for the first, from the reference: the wall face or line the strings measure; `groupGap` for the others, from the chain before). Exterior and room dimensions make a group per side; hand-placed strings can be grouped.
- **Selected chain:** temporary dimensions show the distance to the reference (the first chain) or to the chain before; typed, the chain moves (and the chains beyond it, as Move the axes beyond does for grids). The group's offset and gap are also fields in Properties.
- **Move a chain or group off the wall** (E, AutoCAD's dimension stretch): `drafting.offsetDimensions {ids, distance}` moves only the dimension lines (`at`), never the measured points, in one undo step; with a group selected, the whole group; a typed distance in the Move tool when only dimensions are selected does the same, perpendicular to their line.
- **Link and unlink** (F): **Group dimensions** (`drafting.groupDimensions {ids}`), **Take out of group**; joining strings into one chain is the existing Join. A string taken out of a generated group is no longer replaced when the group is generated again (it becomes the user's).

### D4. Generated strings that follow the model (topic 413)

- A generated group remembers what made it (`generator: exterior|room`, the walls or the room, the rules' id).
- **Keep generated dimensions up to date** (`liveGenerated` in Dimension rules, default off; off keeps today's run-again behaviour): an `ICommandFollowUp` regenerates, in the same undo step, the groups whose walls, openings or rooms the command changed.
- What the user did to a generated string survives: a value moved by hand (`textAt`) stays on the segment with the same two references; a point taken out stays out; a string taken out of the group is left alone.
- Big models: only the touched groups are made again; a project measured slow turns it off.

## 3. Open questions (with recommendations)

1. **Default for the new options in existing projects.** Recommended: everything off, so a project's drawings do not change by themselves (extend, never break); on in the built-in standards for new projects only where marked above.
2. **Which duplicate stays (B.4)?** Recommended: left/below on the sheet; a string in a chain always wins.
3. **Live by default (D4)?** Recommended: off; one tick in Dimension rules turns it on.
4. **Order of stages.** Recommended: D1 and D2 first (they make cleanup unnecessary), then D3, then D4.

## 4. Tests

`ExteriorDimensionTests` (a stepped L and U side: one line, building total, no repeated string), `RoomDimensionTests` (three rooms in a row: one chain with the walls; shared wall: one string; rectangular room: two strings), group offset/gap and `offsetDimensions` (anchors unchanged, one undo step), the live follow-up (an opening added gains its points; a moved value stays). Guide: drafting (Exterior dimensions and dimension rules), rooms; the scene of Dimension rules.
