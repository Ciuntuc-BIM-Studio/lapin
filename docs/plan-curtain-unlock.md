# Curtain walls: generate, then unlock (plan)

Asked on the forum, topic 380 (Leo9idas, Part 2, features 1–5; ravk's and Leo9idas's replies), 05.12.2026. Decisions 1174 (reference line) and 1175 (this plan and its stage 1).

- **ravk:** keep today's workflow first (divisions generated from the type's settings), then let the user *unlock* the generated layout and freely move individual elements, change profile types, and merge or add divisions, as Revit does. The same editing could serve timber-framed walls and roof structures.
- **Leo9idas:** agreed, but without Revit's rigidity (pinned grids, panel swaps through families, nesting tricks). He wants ArchiCAD's fluidity: grab a mullion or transom and move it, in plan, elevation and 3D (his feature 3, live grid editing), and parts inside panels (feature 4). His design question: what happens to manual edits when the boundary or height changes? Ideally unlocked elements keep their edits and everything else regenerates.

**Status: stage 1 built (05.12.2026), stages 2–5 proposed.**

## What existed before

- `CurtainWalls.Layout(spec, length, height, top)` lays the grid from the type (`CurtainGrid` along and up: count, spacing, widest, offsets) into pieces with keys `mullion:i`, `transom:i:j`, `panel:i:j` (positional indices, the edges 0 and n + 1). Under a drawn boundary (`Profiled`) bend lines are inserted among them.
- **Per-cell panel types** (`panelTypes`, `setCurtainPanels`), **per-member profiles and places** (`memberStyles`, `setCurtainMembers`) and **doors in cells** (`CurtainCells`, `cell`) are stored by those keys. They are the "change a mullion's or panel's type" half of ravk's list and are reused unchanged.
- Each piece is an IFC part with `GlobalId = Gid(wall, key)`: a key that changes is a new GlobalId.

## The model (stage 1, built)

One attribute on the IfcCurtainWall, `curtainGrid` (absent: the type's grid as it always was, so no project upgrade):

```json
{ "unlocked": true, "unlock": ["u:3", "panel:1:0"],
  "u": [{ "op": "move", "from": "start", "index": 1, "at": 1.2 },
        { "op": "add", "from": "end", "id": "a1", "at": 0.8 },
        { "op": "remove", "from": "start", "index": 3 }],
  "v": [ … "base" / "top" … ],
  "gaps": ["mullion:2:0", "transom:1:a2"], "next": 3 }
```

- **Unlock.** `unlocked` unlocks the whole wall; `unlock` lists lines (`u:3`, `v:a1`), members (`mullion:2`) and cells (`panel:1:0`) unlocked alone. Edits are refused while what they change is locked. Locking again keeps the edits: a lock protects them from a stray drag, it does not throw them away (**Reset grid** does).
- **Labels instead of positions.** A line the rule lays is labelled by its place among the rule's lines (1 … n, the edges 0 and n + 1), exactly as before, so a wall without edits keeps every key. A line the user adds is labelled by its own id (`a1`, `a2`…). A bay is named by its left line, a row by its bottom line: `panel:a1:0`, `transom:2:a2`. Adding a division therefore never renumbers anything: every piece the rule made keeps its key and its GlobalId.
- **Anchoring rule (the answer to Leo9idas's question).** Each edit is anchored to the edge it was nearer when made: along, the start or the end; up, the base or the top. A rule's line is named by its index counted from that edge, and a position is measured from it. When the length, height or boundary changes, the rule lays its lines again, then the edits go back on: line 1 from the start stays 1.2 m from the start; the last line, moved 1 m from the end, stays 1 m from the end however many bays the rule now lays.
- **When the line disappears.** An edit whose line the rule no longer lays (the wall shortened), whose place is now outside the wall, or which would come within a member's width (×1.01, the existing `Fit` rule) of another line **waits**: it is kept, the geometry lists it as a diagnostic ("A grid edit waits: …"), the grid board lists it, and it stands again as soon as it can. A moved line that cannot stand stays where its rule puts it. Nothing is ever deleted silently.
- **Merging.** A merge removes member segments (`gaps`): `mullion:<line>:<row>` and `transom:<bay>:<level>`. The cells they join must make whole rectangles with no member left inside; a merge that would not (asked now, or produced by a later change of the grid) is refused, or waits. The merged panel takes its first bay's and first row's key. A mullion with a gap is built in runs (`mullion:2` for the first, `mullion:2:<row>` after a gap; a run takes its line's style). A transom with no mullion crossing its end runs to the line and meets the next one.
- **Adding a division.** Through the whole wall, or in one cell: the new line's segments outside that cell are taken out (gaps), so the neighbouring cells stay whole. A bay or row split by a new line passes its merges to both parts.
- **Under a drawn boundary** (stage 1 limit): lines along are positional there (bend lines are inserted among them, `docs/plan-curtain-wall-attach.md`), so adding or removing a line along, or merging across a mullion, waits until the boundary is flat; moving lines along and every edit up (move, add, remove, merge in a bay) work.

### Commands (each one undo step) and query

`architecture.setCurtainGridLock {ids, unlocked?, keys?}`, `moveCurtainGridLine {id, dir, line, at}`, `addCurtainGridLine {id, dir, at, cell?}` → `{line}`, `removeCurtainGridLine {id, dir, line}`, `mergeCurtainCells {id, keys}` → `{key}`, `splitCurtainCells {id, keys}`, `resetCurtainGrid {ids, dir?, line?}`; query `architecture.curtainGrid {id}` (lines with label and kind `edge | rule | moved | added`, cells with their bays and rows, the lock, the edits that wait). The interface also gets `gridLines` in the wall's props for the grips.

### The interface

- Properties: **Unlock grid** / **Grid unlocked**, **Grid…**, **Reset grid**.
- Grips, once unlocked: plans (mullion lines along the axis), elevations and sections (mullion and transom lines, each kept to its way), 3D (along the wall and up). Right-click: remove the line, or give a moved line back to its rule.
- **Grid…**: the elevation board: handles to drag lines, cells to choose, Merge, Split, Divide side by side, Divide top and bottom, a mullion or transom line through the whole wall, Unlock the chosen, the waiting edits.

## Stages after stage 1 (proposed)

- **Stage 2: members as their own elements.** Move one mullion *segment* off its line (a staggered mullion), and give a single member a different type, not only a profile: today's `memberStyles` gives a profile and place; stage 2 adds a member type (IfcMemberType: profile, material, cap) assigned per key. Merging across a mullion under a boundary, and adding lines along under a boundary, once the bend keys of `plan-curtain-wall-attach.md` (`i.1`) are in.
- **Stage 3: live grid editing in 3D (Leo9idas's feature 3).** Today 3D has a grip per line at mid-height and mid-length. Stage 3: hovering a mullion or transom shows its own grip where the cursor is, with the neighbouring panels' widths as temporary dimensions (typed to change), snapping to the other walls' grid lines (his feature 5's first step: a shared grid origin between adjacent curtain walls).
- **Stage 4: parts inside panels (feature 4).** A cell hosts a placed part (a Parts editor family, `docs/plan-multiview-symbols.md`) or a nested curtain wall (a 3 × 3 lite): the hosted element is scaled to the cell (its box parameters bound to the cell's width and height), keyed by the cell so it follows merges and moves like a panel type does. It reuses the door-in-cell mechanism (`CurtainCells.SeatIn`: seat, fit, align) with a part instead of a door type.
- **Stage 5: the same pattern elsewhere (ravk).** "Generate, then unlock" as one platform service: a generator lays keyed pieces; an `edits` attribute holds moves, adds, removes and merges anchored to edges; the resolver above (`GridAxis.Resolve`, `Merges`) is generic over directions. Candidates: timber-framed walls (studs, noggins, openings' trimmers: `docs/plan-wood.md`), roof framing (rafters, purlins: `docs/plan-roof-framing.md`), and curtain systems (`docs/plan-curtain-systems.md`). Each keeps its coded generator as the default (the user-extensibility rule: extend, never break).

## Forum topic 401 (06.12.2026, decisions 1250–1253)

Leo9idas's feedback on stage 1. Built: with the object snaps off a 3D grip moves freely, the grid's snap step rounding a grid line's place from the start or the base (1250, 1251); a grid grip's right-click opens Lapin's menu in 3D and in elevations (1250); the Grid board draws a gable wall's outline, its top panels and its bend line (told as `bend`, with no handle; 1250); temporary dimensions to the lines either side while a line is dragged in 3D, kept after and typed to set it (1251); an anchor for each line, From Start / Middle / End (Bottom / Middle / Top), with its offset (1252). Proposed: named divisions with start and end offsets, `docs/plan-curtain-systems.md` § Rule-based grid divisions (1253).

## Open questions, with recommended answers

1. **Should moving a line by a grip unlock it implicitly when the wall is locked?** Recommended: no. The lock is the point of "generate, then unlock"; the grips appear only once unlocked, and the board's **Unlock the chosen** is one click.
2. **When the length changes, should an edited line keep its distance from its edge (built) or its proportion of the length?** Recommended: its distance, as built; a proportional option per edit can come in stage 2 if users ask (facade modules are usually fixed sizes).
3. **What should happen to an edit whose line disappears: wait (built), drop it, or move it to the nearest line?** Recommended: wait and say so, as doors whose cell is gone already do; dropping loses work, and moving to another line edits something the user did not touch.
4. **Should the type's grid changing (its spacing edited in Curtain walls…) re-anchor the edits?** Recommended: no; edits are anchored to the wall's edges, not to the type, so a new spacing lays new rule lines and the edits go back on where they were. A line whose index no longer exists waits.
5. **Merging across a mullion under a drawn boundary (stage 1 waits):** recommended to do it in stage 2 with the stable bend keys of `plan-curtain-wall-attach.md` (`i.1`), so the bays' keys under a boundary stop being positional first.
6. **Per-member type (stage 2): a new IfcMemberType per mullion style, or keep profiles?** Recommended: a member type (profile, material, end caps) shared between walls, `memberStyles` keeping its per-key place; profiles alone stay valid.
7. **Flip (decision 1174) mirrors across the axis and turns round a kept face; should a centre-line wall with members offset out of the building also move?** Recommended: no; a centre-line wall mirrors about its axis (built), only a wall that keeps a face turns round that face, as walls do.
