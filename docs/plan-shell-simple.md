# The shell made simple: rooms first, three steps, a live house (stages A, B, C and D built; Add storey above, §5e)

Asked by the user on 17.12.2026 (in Romanian), after reading the shell's guide (`docs/user/shell.md`: about 4,800 words, eight steps in edit mode, some twenty concepts): *the workflow is too complicated.* The analysis proposed eight simplifications; the user approved all eight as a direction and the build order **5 and 6 first, then 2 + 3, then 1, then 4 and 7** (8 is the frame round all of them). This note turns that direction into decisions **3840–3851** (`docs/decisions-pending.md`), grounded in the code on main (950f95652c):

- the engine: `engine/src/Modules/Architecture/Lapin.Architecture/Shell/` (`Shells.cs` the commands and queries, `ShellModel.cs` the spec and its ops, `ShellKnives.cs` / `ShellPolygons.cs` the cells, `ShellLayout.cs` / `ShellRaw.cs` the layout text, `ShellFollow.cs` the hand edits taken back, `ShellGroups.cs` the group, `ShellAdjust.cs`) and `SpaceLayout/` (`LayoutBuild*.cs` the build, `LayoutChecks.cs`, `LayoutAdjust*.cs`, `LayoutStyles.cs`, `ModernStyle.cs`);
- the interface: `ui/src/modules/architecture/shell/` (`tool.tsx` the edit mode, panel and plan overlay, `read.ts` / `edit.ts` the pure helpers, `follow.ts` the old question box, `show.ts` a script's follow mode, `builtModel.ts` Hide/Fade, `Shell3D.tsx`, `StylesDialog.tsx`);
- Python: `python/lapinbim/_shell.py`;
- the plans before it: `docs/plan-shell-volume.md` (decisions 3668–3676 and the stages built), `docs/plan-shell-engine.md` (the knife engine, 3825–3837).

**Nothing is deleted outright** (the standing rule *extend, never break*): Python and the notebook stay the full road; the notebook's references, text needs, cell ids and the Parts editor's body stay reachable under **Advanced**; projects saved before open and build the same.

## 0. In short

| # | Item | What the user sees | Stage |
|---|---|---|---|
| 5 | No more "moved by hand" (3841, 3842) | What the shell built is its group and is changed only through the shell: a move, a type, a rename or a delete on one of its elements is refused with one line that says *double-click the house to edit the shell, or Explode it*. The Replace / Keep mine, Move the axis / Keep the wall and Round / Exact questions are gone. | **A (built)** |
| 6 | A live house instead of Build / Apply (3843, 3844) | In edit mode the house is rebuilt behind the schema about 350 ms after each gesture (faded or hidden as *Built model* says). The *Edit mode* group keeps **Done** (one undo step for the whole session) and **Cancel** (the model as before, its GlobalIds too). Ctrl+Z steps back the draft. | **A (built)** |
| 2 | Three steps (3845) | **Shape** (body, storeys, setbacks, cantilevers), **Rooms** (split, name, double height), **Look** (style and roof). Needs, checks and Adjust become a panel always shown: live ✓ / ✗ and one **Improve** button. | **B (built)** |
| 3 | Roles from context (3846) | No Roles step: a click on the boundary between two rooms opens a small menu *Wall · Open · Glass · Railing*; shell, structural and partition are worked out. | **B (built)** |
| 1 | Rooms first (3847) | A line drawn across a room splits it; a click on an area names it (a room and its function). Knives and cells stay inside; ids such as `2.A` leave the interface. | **C (built)** |
| 4 | Precision by temporary dimensions (3848) | Select a wall line or a façade: its distances to the nearest axis, façade or wall are shown; type a value and it moves; the padlock keeps the distance. The knife engine's S1 + S2 become this item; its S3–S7 wait for a concrete need. | **D (built, §5d)** |
| 7 | Styles as cards (3849) | Modern, Traditional, Brick as cards with a picture and three fields (wall thickness, roof kind, frame colour); the JSON under **Advanced**. | **D (built, §5d)** |
| 8 | One system (3850) | The shell is the only interface for "a house from a body"; the space layout's text stays the format under it, for notebooks and Python. | frame |

Stages: **A** = 5 + 6 (built), **B** = 2 + 3 (built, §5b), **C** = 1 (built, §5c), **D** = 4 + 7 (built, §5d; 3851).

## 1. What exists, and why it reads as complicated

- **Eight steps** in `STACK` (`read.ts`): Body, Knives, Rooms, Roles, Adjust, Style, Build, Roof; each with its own tools in the plan and its own part of the panel, and the ribbon's *Shell* tab repeating them.
- **Three ways to make the model change**: *Build* (apply and stay), *Apply* / *Done* / Tab / Esc (apply and leave), and a notebook's layout cell; plus *Cancel*.
- **Two copies of the truth**: the draft and the built elements. Every element the build made could be edited like any other, so the next build had to reconcile: `Shells.Follow` and `ShellFollow` (decisions 3756, 3770, 3771) sort hand edits into five cases (a free knife's wall, an offset knife's wall, a diagonal knife's wall, a footprint side's wall, an axis wall), and the rest falls to the notebook's question (Replace / Keep mine / Stop). Off-module moves ask Round / Exact. The guide spends some 900 words on it.
- **Internal names in the interface**: knives, cells, `2.A`, `k1.k2`, roles by six names, references (`B + 1.20`).

## 2. Decisions proposed

### 2.1 One simple path for the shell (3840)

The shell keeps its engine (body, knives, cells, roles, needs, Adjust, styles, the layout build, the group) and gets a simpler surface: rooms are what the user handles, three steps, a house that follows live, edits only through the shell. Each item below says what the user sees, what changes in code, what stays reachable, and its risks. **Extend, never break**: every op of `ShellModel.Apply`, every command and query, every Python call stays; what leaves the main path goes under **Advanced** in the panel.

### 2.2 Item 5: the built house is the shell's (3841)

**What the user sees.** A click on what the shell built selects the group (as today, decision 3811). A double-click (or Tab) opens the shell's edit mode. If they reach a member anyway (right-click → *Edit group*, a schedule, the project browser, a script) and try to change it, the edit is refused with one line: *„Wall 3” is built by the shell „Casa”: change it in the shell (double-click the house), or Explode its group to edit its elements as plain ones.* Copies of a member stay plain elements of the user's (today's rule). **Explode** is the only way out and is unchanged.

**Why refuse rather than redirect.** Two other designs were weighed:

- *A drag of a built wall in plan opens edit mode on its knife.* Attractive for walls on knives, but the same gesture on a door, a slab, a room's name or a wall type has no knife to open, so the rule would differ by element; and the knife's drag already exists in edit mode, one double-click away.
- *Selecting a member selects the group* already holds for a click (decision 3811); it does not cover the other roads (the properties of a member in *Edit group*, a schedule cell, a script, the assistant).

One refusal at the engine covers every road, whatever command it takes, and says where to go. It is also what lets item 6 drop the reconciliation: nothing can diverge, so nothing needs asking.

**In code.** `ShellGroups.Drive.After` (the shell's `IDrivenElements`, run after every command in its undo step, decision 3811) refuses the command when it changed or deleted an element that a **guarded** shell built (2.3), that element's id is named in the command's arguments (`id`, `ids`, or any string value in them: the command was aimed at it), and the shell's own build did not make the change in this command (`builtNow`). Changes that follow from another edit (a neighbour's wall join, a room boundary recomputed, an axis moved in Draft) are not aimed at the element and go through; the next build of the shell rebuilds them from the shell, as it always did. The refusal throws a `CommandException`, so the whole command is taken back and the window shows the message, as a pinned element's refusal does. Previews (`doc.preview`) get the same answer as a problem.

**What stays reachable.** Explode (Ungroup) and *Delete shell*, both unchanged; *Edit group* to look at a member's properties; copies; Python's `Shell.explode()`.

**Risks.** Data the shell does not make (a mark on a door, a finish on a room, a property set value) cannot be set on a built element until the shell carries it; today such an edit was asked about and usually lost at the next build anyway. Proposed later (not in this plan): a short list of keys that are the user's own (marks, finishes, user property sets), carried over by the build and allowed by the guard. A command that names a built element without aiming at it (a join tool given both walls) is refused when it changes the built one; the message says what to do.

### 2.3 Old hand edits read once, exactly, then guarded (3842)

**Compatibility.** A project saved before this change may hold shells whose elements were moved or changed by hand since their last build, and shells with *Keep mine* answers (`built.kept`).

- Every build now marks the shell's build record **guarded** (`built.guard: true`). The guard of 2.2 applies only to guarded shells, so an older project opens exactly as it was and its elements behave as they did until the shell is built again.
- The first build of an unguarded shell from the interface (edit mode's live preview or Done: `applyShell` with `conflict: "auto"`) takes the old hand edits in **without a question, so that it builds the same**: walls moved on free, offset or diagonal knives move their knives **exactly** where the walls are (`exact: true`, decision 3770's choice made for the user), walls moved on footprint sides push the sides, a wall moved off an axis is **kept where it is** (the old *Keep the wall*), and anything else changed by hand is **kept** (the old *Keep mine*). Edit mode opened on such a shell takes the moves into the draft at once (`shellOp {op: "follow", exact: true}`), so the schema shows the knives where the walls are.
- `built.kept` (the old *Keep mine* answers) is honoured as before: those elements stay as they are at every build.
- On a guarded shell, `conflict: "auto"` builds with nothing taken back (`follow: false`) and replaces what changed by cascade (`replace`).
- No `IProjectUpgrade` is needed: reading a moved wall back needs the shell's read (the body's part, built by Studio's code through services), which an upgrade does not have, and the first build does it at the moment it matters.

**Python stays.** `Shell.build(on_conflict=..., axes=..., follow=..., exact=...)` and the command's `conflict: "ask" | "replace" | "keep"` work as before (they name what to do, so `auto` is not involved). `Shell.moved()` and `Shell.edited()` keep answering; on a guarded shell nothing can be moved by hand, so `moved()` answers nothing moved, and the docstring says it is kept for older projects.

### 2.4 Item 6: a live house, Done and Cancel (3843)

**What the user sees.** Edit mode opens as today. After each gesture (a side pushed, a knife drawn or moved, a cell painted, a role, a style, a typed value), about 350 ms later, the house behind the schema is rebuilt from the draft: hidden or faded as the ribbon's *Built model* says (decision 3815; the default stays *Hide built*: with *Fade built* the house follows each gesture). The panel says *Updating…* while it builds. The *Edit mode* group of the ribbon keeps **Done** (Tab, Esc: leave, keeping everything as one undo step, named *Apply shell*) and **Cancel** (leave, the model as it was before edit mode, GlobalIds and all). *Build* and *Apply* leave the interface; `architecture.buildShell` / `applyShell` and Python's `build()` stay.

**How undo works (the engine's open step).** The engine already has what this needs: a **step held open** for one connection (`doc.begin` / `doc.commit` / `doc.rollback`, `Session.Step.cs`, decision 489), which a script's run uses. Its commands join it and their diffs go out as they are made, so the views follow; commit keeps them as **one** undo step (none when nothing changed); rollback reverts every change, so every element and GlobalId is as it was.

- The first preview of an edit-mode session opens the step (`doc.begin {label: "Apply shell"}`); each preview is `architecture.applyShell {spec, conflict: "auto"}` inside it, built with the same keys, so the house keeps its GlobalIds from one preview to the next.
- **Done** waits for a pending preview, applies the draft once more if it is newer than the last preview (nothing is rebuilt when it is the same: the build's hash), then `doc.commit`. Without a step (nothing changed, or the step could not open) Done applies as before, one command.
- **Cancel** drops the pending preview and `doc.rollback`s. Without a step, nothing to take back.
- Leaving edit mode another way (another edit scope opened, the Parts editor's *Edit body…*) commits, as Done.
- A build that fails in a preview (a footprint the build refuses) is taken back by itself (the command's own transaction) and said in the panel; the draft stays, and the previous preview stays standing.

**What the step costs.** While it is open, edits from **other** connections are refused (a running script's commands, a shared session's guests), and Undo / Redo / opening another project are refused to this connection too. So:

- The step opens **lazily**, at the first gesture, not when edit mode opens: a script's `Shell.show()` follow mode (decision 3776) opens edit mode without a step, and the script's own edits and builds go on as today.
- If a step cannot open (a script is editing), the preview waits and the panel says so; Done applies as one command, as before.
- **Ctrl+Z / Ctrl+Y in edit mode** act on the draft (3844), not on the engine's history.

**Measured** (this branch, the notebook `anvelopa-casa.py`'s house: 74 elements, two storeys, eleven rooms, a stair, the Modern style): see §5. A full build per gesture is fast enough at this size; the incremental path (rebuild only the storeys whose layout text changed) is proposed for larger shells in §6.

**Risks.** A long step means a crash or a lost connection rolls the session's previews back (the host rolls a lost connection's step back): the draft is lost with it, as an unapplied draft is today. Autosave while a step is open saves the previews too (they are in the model); an autosaved file reopened after a crash shows the last preview built, which is what the user saw.

### 2.5 The draft's own undo in edit mode (3844)

Ctrl+Z inside edit mode steps back through the **draft's** history (each gesture's spec, kept in the panel's store, at most 100), and the house follows by the next preview; Ctrl+Y steps forward again. Leaving edit mode drops that history; Done is then one undo step of the project's. This is the knife engine's §2.1 promise ("Ctrl+Z inside edit mode steps back through the draft"), brought forward because the open step refuses the project's own undo.

### 2.6 Item 2: three steps and an always-visible checks panel (3845)

**What the user sees.** The step bar holds **Shape**, **Rooms**, **Look**. Shape is today's Body (sides, setbacks, *As below*, terraces and cantilevers, parameters, *Edit body…*). Rooms is today's Knives + Rooms + double height, recast by item 1. Look is Style + Roof (the style cards of item 7, the roof the body proposes, *Use the body's roof*). Under the steps, always shown: **Checks** (the needs ✓ / ✗, unassigned area, the attic bands' totals), the needs as sentences with *Add a need…*, and **Improve** (today's Adjust: a proposal drawn dashed, Accept / Discard).

**In code.** `STACK` becomes three entries (`shape`, `rooms`, `look`) with the old step ids mapped (`body → shape`; `knives`, `roles` → `rooms`; `style`, `roof`, `build` → `look`; `adjust` → the panel's Improve), so `Shell.show("knives")` and the scenes' `data-step` keep working (`show.ts`). The ribbon's *Shell* tab: Shape, Rooms, Look; Storey (*Reset to below*); Built model; Edit mode (Done, Cancel). The checks list moves out of `RoomsPanel` into a `ShellChecks` part of `ShellPanel`, read from `read.checks` (already computed per draft by `LayoutChecks`).

**Stays reachable.** The needs' text box (the space layout's requirements syntax) under **Advanced** in the checks panel; Adjust's options in Python (`adjust(**options)`).

**Risks.** Users of the eight steps lose their landmarks: the guide is rewritten in one go with this stage, and `show()`'s old names keep working.

### 2.7 Item 3: wall roles from context (3846)

**What the user sees.** No Roles step. In Rooms, a click on the boundary between two rooms (or a room and the outside) opens a small menu: **Wall** (the default: shell on the outline, structural on an axis, partition elsewhere, as `ShellRooms` works them out today), **Open** (no wall, a separation line), **Glass** (a curtain wall), **Railing**. Shift applies it to the whole boundary between the two rooms. A boundary with a choice of its own is drawn in its style, as the Roles step draws it.

**In code.** The menu sets today's role op (`roleOp` in `edit.ts` → `{op: "role"}`), with *Wall* mapped to `default` (back to the role from code) and the other three to `open`, `glazed`, `railing`. `shell` / `structural` / `partition` as explicit roles stay in the spec, in Python (`Shell.edge(role=…)`) and under **Advanced** (*Wall kind*: shell, structural, partition), so a project that set them keeps them.

**Risks.** A user who wants a partition on an axis (not structural) needs Advanced; the structural engineer's rule (on an axis means structural) is the right default for most houses.

### 2.8 Item 1: rooms first (3847)

**What the user sees.** In Rooms, the storey shows rooms, not cells: each with its colour, name and area against its target. **Draw a line** across a room: it is split in two (a T where the line ends on another wall line). **Click an area**: a small box names it (a function from the list, a name, a target area); two areas named the same make one room (an L), with no wall between. *Double height* is a choice in that box on an upper storey. A line dragged moves (snapped to axes, else the module); a line selected shows its temporary dimensions (item 4). The words *knife*, *cell* and ids like `2.A` leave the interface.

**In code.** A line drawn is today's knife (`knifeFromStroke`, `{op: "knife"}`), with its ends T-ed (`from` / `to`) and kept on this storey by default. A click on an area is `paintOp` on the cells under it, with the room made first when it is new (`{op: "room"}` then `{op: "assign"}` in one draft step). The room's label and the line's tooltip are drawn from `read.programme` and the knife's reference. The cells stay the engine's (`ShellKnives.Cells`, `ShellPolygons`), their ids stable as today (decision 3743), because notebooks' `assign` lines name them.

**Stays reachable.** Under **Advanced** in Rooms: *Show cells and lines* (the ids, the knives' list with their references, *The grid's axes cut every storey*, a knife's notebook value), which is today's Knives panel.

**Risks.** A line that crosses a room already split by another line makes several areas at once; the click-to-name box then names one area, and the panel lists areas not named yet (today's *Unassigned*). Cell ids change meaning for nobody: they stay where notebooks see them.

### 2.9 Item 4: precision by temporary dimensions (3848)

**What the user sees.** Select a line (a wall between rooms) or a façade in Shape or Rooms: its distances to the nearest axis, façade or other line on each side are shown, Revit's way. Type a value in one: it moves there exactly (a typed value is never rounded). The padlock on a dimension keeps that distance: when the reference moves, the line follows. A mouse drag still snaps to axes and the 10 cm module.

**In code.** This is the knife engine's **S1** (references to another knife or a body side, `docs/plan-shell-engine.md` §2.3) and **S2** (temporary dimensions and Lock, §2.8) merged into one item: the dimensions from `viewport/lineDims.ts` fed with the knives, sides and axes; a typed value sets the knife's offset from its own reference, or moves it (free knives with `exact: true`); the lock makes the dimension the knife's reference. The engine plan's **S3–S7** (oblique knives with references, polylines and the arrangement, the solver, the sketcher, Adjust with constraints) are **postponed** until a concrete need; that plan stays the design for them.

**Risks.** None new beyond the engine plan's §4 for S1–S2; the Exact checkbox and the module question disappear because a typed value is exact and a drag snaps.

### 2.10 Item 7: styles as cards (3849)

**What the user sees.** In Look, the styles are cards with a picture: **Modern** (built-in, decision 3812), **Traditional** and **Brick** (two new built-in styles, indicative), and the project's own styles. Under the chosen card, three fields: **Wall thickness** (the shell walls'), **Roof** (flat with a parapet, gable, hipped, the body's), **Frame colour**. They write the shell's own rules (`rules.types.shell`, `rules.roof`, `rules.frame`), which win over the style key by key, as today. *Edit styles…* (the JSON dialog) goes under **Advanced**.

**In code.** `LayoutStyles` gains the two built-in styles beside `ModernStyle`; a style's picture is a small static image per built-in style (and a plain swatch for the project's own); `StylesDialog` stays as the Advanced editor.

**Risks.** The pictures must match what the style builds: they are taken by the guide's runner from a reference house (a scene), so they are retaken when a style changes.

### 2.11 Item 8: one system, two roads (3850)

The space layout (`docs/plan-space-layout.md`) and the shell already build through the same `LayoutBuild`; the shell writes the layout's text (`ShellLayout.Text`, `lapin.layout_from_shell`). From now on **the shell is the only interface** for making a house from a body: the space layout's plan tool stays for layouts made as text (a notebook's `[layout]` cell, Python), and its interface points to the shell for new work. The layout's text stays the format underneath, for notebooks, Python and the assistant. Nothing is removed; the space layout's ribbon entry gets the tooltip *For a new house, start from the shell*.

### 2.12 Stages and order (3851)

| Stage | Items | Contents | Models |
|---|---|---|---|
| **A** (this branch) | 5, 6 | The guard and its message; `built.guard`; `conflict: "auto"` with the old edits read once exactly; the reconciliation question box, *Build* and *Apply* out of the interface; the live preview in an open engine step; Done and Cancel; the draft's own undo; the guide shorter; tests first. | Opus (engine), Sonnet (UI) |
| **B** | 2, 3 | Three steps with the old ids mapped; the checks panel with Improve; the boundary menu; the guide's steps rewritten. | Sonnet (UI), Opus where the engine changes |
| **C** | 1 | Rooms first: split by a line, name by a click, Advanced *Show cells and lines*; the guide and scenes. | Sonnet, Opus for any engine op |
| **D** | 4, 7 | The engine plan's S1 + S2 as temporary dimensions with a padlock; the style cards and the two new built-in styles. | Opus (engine), Sonnet (UI) |

Each stage comes with its tests first, the guide pages (EN, RO) **shorter, not longer**, their scenes, translations in every language of `ui/src/i18n`, `docs/history.md` and the decisions' status.

## 3. What is kept for compatibility, in one list

- Every `architecture.*Shell*` command and query; `applyShell` / `buildShell` with `conflict`, `axes`, `follow`, `exact` as before; `conflict: "auto"` is new.
- Python: every `Shell` method; `build()`, `moved()`, `edited()`, `explode()`, `show()` (its step names mapped in stage B).
- The notebook's `shell:` layout cells, `assign` lines and cell ids.
- `built.kept` (old *Keep mine* answers) honoured at every build.
- The Parts editor's body (*Edit body…*), the needs' text, the knives' references, notebook values, exact knives.

## 4. Risks, in one list

- Edits refused that users expect to make on a built element (marks, finishes): said by the message; the user's own keys carried over by the build are proposed for later (2.2).
- The open step blocks other connections while edit mode has previews: lazy opening, follow mode without a step, a message when a script is editing (2.4).
- A full build per gesture on a large shell: measured in §5; the incremental build in §6.

## 5. Measured (stage A, 17.12.2026)

The notebook's house (`anvelopa-casa.py`: two storeys, 74 elements built, eleven rooms, the stair, the Modern style), one knife moved and one `architecture.applyShell {conflict: "auto"}` inside the open step, Debug engine on an M1 Max: **170–205 ms** per preview build (four builds); a small house of 29 elements: about 40 ms. With the 350 ms debounce, the house follows a gesture in about half a second, and the plan and 3D views stay responsive meanwhile (the build runs on the engine; the window only receives the diff). A Cancel after four previews gave back the same 74 GlobalIds. A full build per gesture is therefore enough for a house; §6 is for larger shells.

## 5b. Stage B as built (17.12.2026)

- **Three steps** in `STACK` (`read.ts`): `shape`, `rooms`, `look`; `stepOf()` maps every old name (`body → shape`; `knives → rooms` with Cut; `rooms`, `roles → rooms` with Assign; `style`, `roof`, `build → look`; `adjust →` Improve). `Shell.show()` and the host keep their old names (`ScriptHost.ShellSteps`, Python's `SHOW_STEPS` unchanged); the window also takes `shape` and `look`. The ribbon's *Shell* tab: Shape, Rooms, Look; Storey; Built model; Edit mode.
- **Rooms, until stage C:** two tools at the top of the panel, **Cut** (today's knives, their panel as it was) and **Assign** (the palette, double height, the boundary menu). Stage C (item 1) merges them into *a line splits, a click names*.
- **The checks panel** (`ShellChecks` in `tool.tsx`, helpers in `checks.ts`): ✓ / ✗ count, **Improve** (Adjust's proposal with Accept / Discard, as before), the needs as sentences (`needSentence`) paired with their checks (`needRows`), the other checks, the storey's unassigned area and its attic bands (moved from the Rooms panel), *Add a need…* (two rooms and a relation: next to, open to, apart from, has a door to, above, faces), and the needs' text under **Advanced**.
- **The boundary menu** (`RoleMenu`, helpers `ROLE_MENU`, `roleMenuCurrent`, `roleMenuOp` in `edit.ts`): in Rooms → Assign, a click on a boundary in plan opens *Wall · Open (no wall) · Glass · Railing* at the pointer; Shift: the whole boundary between the two rooms; *Wall* shows the kind worked out (*as default*) and sets `default`; *Wall kind* (shell, structural, partition) under its Advanced. With Cut, only the boundaries given a role by hand are drawn. The menu is in plan only: in 3D the boundaries are not picked (not cheap: the 3D view draws the knives as planes, not the boundary pieces).
- **Unchanged:** the engine, the stored spec (`edges`, `needs`), the build's output, the Python API, the live preview, Done / Cancel and the draft's Ctrl+Z. No engine change.

## 5c. Stage C as built (18.12.2026)

- **One Rooms step, no tools to choose** (`rooms.ts`, pure, with `rooms.test.ts`; the gestures in `tool.tsx`). A press on the storey is followed until it is let go and read by `roomsGesture`: shorter than about 20 px, a **click** (the name box on the area under it); from inside one area into another with both ends clear of every line, a **join**; any other stroke a **line** (`knifeFromStroke` as before: near an axis it takes the axis, else free on the 10 cm module, an end on another line a T, more than 15° off the axes a diagonal; this storey, or every storey with Advanced's switch). A stroke from outside the footprint (the pad round it) or from a line is always a line.
- **The name box** (`NamePicker`) at the pointer: function (the programme's `FUNCTIONS`, *Stair*, *Outdoor space*), name, target area; *Name it* makes the room with its id made in the window as the engine makes one (`nextRoomId`) and gives it the area's cells, both ops in **one draft step** (`shellOps`: the ops applied in turn, one history record, one preview). A named area: its room changed (only what differs), *Unname* (`assign` to null), or given to another room of the programme from the list; on an upper storey *Double height (void)* (`void` op). The eraser and the void brush of stage B are gone from the main path; `paintOp` and `VOID_BRUSH` stay exported.
- **A join** (`joinOps`): every area crossed becomes the first named one's room (where the drag started when it is named); the other rooms' cells on this storey go to it and those rooms stay in the programme with no area here. Two unnamed areas joined open the name box for both.
- **Lines.** A click on a line between two rooms selects the knife under it (`knifeAt` at the piece's middle) and opens stage B's boundary menu, which also offers *Delete line* on a drawn line; the line selected, a drag moves it (as Cut's drag did: offset kept on an axis, Alt detaches, dropped on an axis binds); a stroke from a line not selected draws a new line, a T. The panel shows the line selected with *Delete line*.
- **Labels** (`roomLabels`, `labelLines`): one per room at its largest cell, its name, its area on the storey and its target with ✓ / ✗ from the target check (`LayoutChecks`, 10 %); an area with no room *unnamed* and its area; a void *Double height*. No cell id on the plan, in the boundary menu (an unnamed side is *unnamed*), in the checks (*Areas not named yet: count · m²*) or in Improve's list.
- **Advanced** in Rooms: *Show cells and lines* (the cells labelled by id, and stage B's knives panel: references, offsets, notebook values, from / to, *The grid's axes cut every storey*, *New knives on every storey*) and *Add a room to the programme*. `stepOf("knives")` opens Rooms with it on; `rooms` and `roles` open Rooms; `Shell.show()` and the host keep their names.
- **Esc** with the boundary menu or the name box open closes it, not edit mode (the scope's `holdsEsc`; in stage B an Esc on the menu left edit mode). The engine's check of unassigned cells is said *Areas not named yet · storey*, its ids dropped (`shownCheck`); the target checks name a storey by the layout's label (`L1`…), matched with `layoutLabel`.
- **Done shown twice, not three times.** The panel's own Done / Cancel pair is gone: the ribbon's *Edit mode* group (Done, Cancel) and the edit bar's Done over the plan stay, with Tab and Esc. Nothing else depended on the panel's pair (the scenes press the ribbon's).
- **Polish (18.12.2026).** Labels fit their area (`fitLabel`, `spanAt`: the area's free width and height at the label point in px; shrink to 8 px, then the area line wrapped onto two, then the target dropped, then turned along a tall narrow area, else no label; estimated from the characters, no DOM measuring). Checks name rooms by their display names (`checkText`, `checkRoomName`: id, else the function's rooms, so *Living room ≈ 48 m²*, *Kitchen width ≥ 1.80 m*, *Hall ≈ 9 m²*). A join is read from where the drag starts (clear of every line) and where it ends (inside another area by more than a third of the reach, even within reach of a line, `insideBy`); the preview lights both areas with *Join areas*, a line shows the line.
- **Unchanged:** the engine (no op added: `room` already took an id and a name), the stored spec, the build's output, the Python API, the live preview, the draft's Ctrl+Z (a named room is one step back), the checks panel.

## 5d. Stage D as built (18.12.2026)

**Item 4, precision by temporary dimensions (decision 3848; the knife engine's S1 + S2, no solver, no constraints, no polylines).**

- **The data model** (`Shell/ShellRefs.cs`). A knife across x or y keeps one reference: its older fields (`axis` + `offset`, `value`, `at`) are already the graph's axis and origin parents, and a new `ref` names another knife (`"k1"`) or a side of the body (`"face:N"`: the storey's own outermost side facing north; `"side:l0s2"`: that side), with the same signed `offset` (toward +x / +y). `lock: true` marks a reference the padlock made (Adjust holds it). A knife with a `ref` reads as kind `ref`, labelled `k1 + 1.50` or `N face − 0.90`, and its layout text position is the number it lands on. Nothing stored changes for a shell saved before: `ShellKnives.Check` writes the same keys in the same order, `On` evaluates the old kinds with the same code moved into one `Place` function, so the read, the layout text, the build hash and every GlobalId are as before (decision 3878: no `IProjectUpgrade` and no rewrite, because the old fields are the reference graph already). The read adds `parent`, `parentAt` and `locked` to each knife.
- **The graph.** Knives follow knives; axes and sides are roots. On each storey every knife is placed in closed form, its parent first (whatever the parent's storeys), so a knife referenced to a face follows each storey's own face (the user's answer 1: a setback on E moves it on E only). A reference that closes a loop is refused at `Check` (every op and `applyShell`), naming it: `k1 → k3 → k2 → k1: a line cannot follow what follows it.` A parent deleted leaves its children where they are, measured from its own parent (`B + 1.20` then `k1 + 1.50` gives `B + 2.70`), or free and exact when it followed nothing. A parent that cannot be placed on a storey (gone, across the other way, a face the storey lacks) is said and the child left out there.
- **Ops and the query** (`Shell/ShellDims.cs`): `setDim {id | side, to, value}` (a value typed: the line moved so that it is that far from `to`, on the side where it is, exactly: a knife with a reference keeps it and its offset changes, a free knife goes there with `exact` when off the module, a side is pushed); `lock {id, to}` (the dimension made the knife's reference at the distance it is: an axis as `axis` + `offset`, a knife as `ref`, a side as `face:N` when it is the storey's outermost that way, else `side:l0s2`); `unlock {id}` (an axis reference keeps its axis and becomes adjustable again; a knife or side reference is set free where it stands). `moveKnife` on a `ref` knife changes its offset (the parent stays); Alt-detach and binding to an axis drop the `ref`. `architecture.shellDims {id, storeyId, knife | side}` answers the temporary dimensions as data. Positions a reference derives are exact; the checks list them as information (`offModule`, ✓), the user's answer 2.
- **The interface** (`dims.ts`, `ShellDims.tsx`): the line selected in Rooms and the façade selected in Shape are fed to the walls' `lineDims` (knives, sides and axes as `DimLineInfo` / `AxisLine` with no thickness, mode `axis`, no along dimensions) and drawn with `TempDimMarks`; the knife's own reference is pinned on its side, so its padlock is always there. `Marks` gained `locked` / `lockTitle` (a shut or open padlock; without them it is the drafting dimension's *make permanent*, unchanged). No witness cycling or dragging to another reference: the nearest is chosen for the user. A drag still snaps to the axes and the module (`knifeDrop` measures a `ref` knife's offset from its `parentAt`). The old single dimension under the plan (`knifeDimension`) stays exported but is no longer drawn.
- **Not done:** a padlock on a façade's dimensions (the body is the source: a side is pushed, never referenced to a line); the S3–S7 items (oblique references, polylines, the solver and constraints, the sketcher, Adjust's `held` list), as decided.

**Item 7, styles as cards (decision 3849).**

- **Two built-in styles** (`SpaceLayout/HouseStyles.cs`) beside Modern: **Traditional** (shell walls *Rendered clay block 435*: lime render, 10 cm mineral wool, 30 cm clay block, plaster; a gable roof of 40° with 0.60 eaves; white frames `#f4f1ea`) and **Brick** (*Facing brick wall 460*: 11.5 cm facing brick, 8 cm mineral wool, 25 cm clay block, plaster; a hipped roof of 35° with 0.50 eaves; dark brown frames `#4a3728`); everything else Lapin's defaults; indicative.
- **A frames' colour rule** (`rules.frame`, `LayoutBuild.Openings.Framed`): a window or an outside door whose type's frames are another colour is built as a copy of its type in that colour (`Tall window 1000×2300 · #f4f1ea`, made once); inside doors keep theirs; without the key the types and the output are as before. `layoutStyles` answers each style's `frame` (its rule, else the built-in style's of that name, Modern's anthracite, else Lapin's `#f2f2f2`).
- **The cards** (`StyleCards.tsx`, `styleRules.ts`): *Lapin's defaults*, Modern, Traditional, Brick, then the project's own; a click sets the shell's style. Each picture is **drawn from the style's rules** (its outer layer's finish, its roof, its frames' colour), not rendered: it follows every change on the card at once, needs no image files or retakes, and works the same on the desktop and the web (decision 3879). Under the chosen card: **Wall thickness** (a layered type keeps its layers, its core takes the difference and the type is named by its new thickness so the build makes it anew), **Roof** (flat with a parapet, gable, hipped, none; a sloped roof keeps its pitch and eaves) and **Frames' colour** (saved 0.4 s after the picker stops). A change saves the project's copy of the style through `saveLayoutStyle` (as *Edit styles…* does; a built-in one becomes the project's own of the same name, which wins), instead of the shell's own rules the plan first proposed, so the card shows what the style is (decision 3879). A roof chosen on the card takes away the shell's own roof (the body's), which would win over it. *Edit styles…* is under **Advanced**.

**Measured.** The notebook's house (`anvelopa-casa.py`): 74 GlobalIds kept over two Run all, a Cancel gives the same 74 back; preview builds 166–201 ms (Debug, M1 Max).

## 5e. Add storey above (18.12.2026, decision 3885)

Asked for the shell's tutorial (a house drawn on the ground floor, then extended in height): until now a storey was added in the project browser (the body follows the project's storeys) and the new storey started with no lines, rooms or roles. **Add storey above** (Shape step's panel, `data-testid=shell-add-storey`; the Shell tab's *Storey* group, `architecture.shell.addStorey`) makes the storey from edit mode and copies the top storey's plan onto it, as the user asked on 18.12.2026: a full copy, not only the hall and the stair.

- **The command** `architecture.shellAddStorey {id, spec?, height?, name?, carry?: true}` (`Shells.cs`): a storey at the top of the shell's highest, as high as it (unless `height`), made by `storey.create` and named `name`, else after the storey below (`StoreyNames.Above`: *First floor* over *Ground floor*, *Etaj 1* over *Parter*, a number counted up: *Level 2* over *Level 1*, *E2* over *E1*), else as *New level above* names one (`Level N`); a project storey already at that level is taken instead. A body whose `Top` the shell's own values set is raised to reach it; a body that still does not reach it is refused (*make it taller (Edit body…)*). With `spec` (edit mode's draft) the shell is not written: the new draft comes back. Without (Python), the shell is written.
- **The copy** (`ShellAddStorey.Carry`, pure): the footprint is not written (the new storey is "as below", still linked; *And above* edits go up as before); each knife on that storey alone is copied with a new id and storey, its reference unchanged (axis + offset, value, place, `ref`/`lock`), the `ref`, `from` and `to` between copied knives pointing at the copies, so moving a line on one storey moves it there only; each room with cells there becomes a room of its own (`hall` → `hall_2`, the number the new storey's place from the shell's lowest; same kind, function, name, target, widths; `locked` dropped), given the new storey's cells by the cell under each one's seed; the stair keeps its id, so `LayoutBuild.Stair` (`HasSpace(nextLabel…)`) puts a stair between the storeys and turns it to arrive where the upper stair cell opens (decision 3814); the boundaries' roles of the storey are copied (a whole boundary between the copies, a piece of a line as it is). Not copied: double heights (on the copy they would open over a room) and needs. Shells that never use it build as before.
- **Inside the held step.** `preview.hold()` opens the live preview's engine step before the command, so the storey is part of the draft's step: **Cancel** rolls it back with the builds, **Done** keeps it in the one *Apply shell* undo step. **Remove top storey** (`shell-remove-storey`, `architecture.shell.removeStorey`; only for the top storey this session made): the copy leaves the draft (`{op: "dropStorey"}`: its knives, cells given, roles, voids, overrides, and the rooms that were on it only), the step is taken back (`preview.restart()`), the storeys this session made under it are made again (their new ids through the draft and its history, `remapIds`), and the house is built again. Ctrl+Z in edit mode steps the draft back, not the storey (it stays, "as below", until removed or Cancel).
- **Python:** `Shell.add_storey(height=None, carry=True, name=None)`, one undo step. **Edit mode lists each storey's rooms** (`roomsOnStorey`): the Rooms panel and the name box show the rooms with cells on the storey shown and those with none anywhere (the name box the stair too), so a copied storey does not list `hall` beside `hall_2`. **Tests:** `ShellAddStoreyTests` (the tutorial's house: copy, stair arrival `ahead`, ground floor ids kept, the void, Cancel and Undo; a line moved on the copy; drop, `carry: false`, a storey already there), vitest `preview.test.ts`, `edit.test.ts`, `storeyAbove.test.ts`, Python live and fake, the guide scene `shell-add-storey`.

**Measured** (the tutorial's house, headless: axes at x 0/4/8/12, y 0/9; a 12 × 9 shell on the ground floor only; a hall between y 3.70 and 5.20 with living room and kitchen south, bedroom, bath and the stair north, the stair open to the hall): built, 27 elements on one storey (9 walls); Add storey above makes *Level 1* at +3.00, 3.00 high, with six rooms (`hall_2`, `living_2`, `kitchen_2`, `bed1_2`, `bath_2`, `stair`) and the knives `k3`, `k4` (`k4` 1.50 from `k3`); the upper rooms renamed and Done: 55 elements, 9 walls on each storey, a dog-leg stair from the ground floor to Level 1 (`start: ahead`, `arrival: ahead`, onto the upper hall), one void in Level 1's floor over the stair, all 27 ground floor GlobalIds kept, no warnings.

## 6. Later: an incremental preview

For shells much larger than a house (a block of flats by storeys), a preview could rebuild only the storeys whose layout text, rules or heights changed: the build already keys its elements by storey (`LayoutBuild`'s keys and `rules.storeys`), so a per-storey hash beside today's whole-shell hash (`Shells.Hash`) would let a preview skip unchanged storeys. Proposed when a measured shell needs it.
