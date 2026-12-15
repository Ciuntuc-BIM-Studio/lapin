# Space layout: a house from rough cuts and blocks (proposed)

Asked by the user on 15.12.2026 (in Romanian), after the notebook's second part (`docs/plan-python-notebook-2.md`): a notebook that builds a house, ground floor + one floor + roof (P+1E+Acoperiș), from AI prompts and scripts in several cells, starting from the axis distances, with rooms placed relative to each other, to the hall and to the stair. The user showed the classic space-planning picture: an adjacency graph and its rectangular dual (rooms as rectangles touching exactly where the graph has an edge; an extra node, a hall, added where the graph cannot be drawn). Decisions 3581–3589, 3591–3592 (3590 was taken) (`docs/decisions-pending.md`), approved by the user on 15.12.2026 with the answers of §4.

## 0. The debate, in short

- **Graphs are the mathematics, not the interface.** An adjacency graph is exact but unnatural to draw, and many graphs have no plan (a "separating triangle" needs a hall node: the `f`, `7`, `8` of the user's picture). The theory of rectangular and rectilinear duals is a reference only (no code taken from any tool).
- Five builders were compared: bubbles that touch, an adjacency matrix, cuts of the outline, blocks on the axis grid, stacking columns per floor. **The user chose rough cuts and touching shapes, as in Tetris** (15.12.2026).
- **The roles are inverted**: the user draws a rough plan; the graph is read from it and becomes a list of checks (✓/✗), never an input to draw.
- **Rooms are the source.** Doors and windows come from the rooms (Lapin's room configurator), slabs and finishes too; the lines between rooms are the walls.

## 1. Decisions proposed

### 1.1 One model: rooms made of module cells (3581)

The axis grid (the interaxes typed in a `[calc]` cell or a grid) carries the structure, and a **10 cm module** carries everything else (the user's answer): structural and shell lines lie on axes, partitions on the 10 cm module. A room is a set of module cells: a rectangle, an L or a T, never overlapping another. Cuts and blocks are two ways of editing the same cells, so the user moves freely between them.

| Gesture | What it does |
|---|---|
| **Cut** | A line drawn across a region snaps to the nearest axis or module line and splits it in two. |
| **Move a cut** | Dragging a line moves it like a shared wall: one room grows, its neighbour shrinks, who touches whom stays. |
| **Drop a block** | From the programme's palette ("Living 28 m²") a block sized to its target area falls onto the grid's free cells. |
| **Paint** | A brush adds or removes cells of a room: an L without thinking of geometry. |
| **Swap** | A room dragged onto another of similar size swaps places with it. |
| **Lock** | The stair or the hall locked: nothing after moves them. |

The drawing may be rough: **Adjust** (§1.8) straightens it.

### 1.2 Lines are the walls' reference lines; segments carry roles (3582)

The user's answer: **the layout's lines are the walls' reference lines** (on the structural core, as Lapin's layer rule puts the axis). Each room's outline breaks into **segments**: a shared one between two rooms, an outline one between a room and the outside. Each segment has a **role**:

| Role | Becomes | Drawn |
|---|---|---|
| Shell | exterior wall (the shell's type) | thick, black |
| Structural | interior load-bearing wall, on axes | thick, grey |
| Partition | partition wall | thin |
| Open | no wall (kitchen–living) | dotted |
| Glazed | curtain wall or shop front | double, blue |
| Railing | to a terrace, a void | line with ticks |

The default role comes from code (on the silhouette → shell; on an axis → structural; else → partition); a **segment brush** paints the exceptions, and a segment may be split into pieces (half wall, half open).

### 1.3 Wall thickness: a step in code (3583)

A code cell (`walls_from_layout(rules)`) gives each segment its wall type by role, so its thickness; the rooms' net outlines follow from the thicknesses (a room of 4.20 × 3.60 between axes is about 3.95 × 3.35 net). The thicknesses live in one place (a `[calc]` cell or the rules): the shell's type changed from 30 to 38 cm, Run all, the whole house follows. **Adjust** knows the thicknesses, so a room's target area is its **net** area.

### 1.4 The shell is the silhouette (3584)

The user's answer: the shell is **the silhouette: the lines that are not interior to the outer polygon the rooms' outlines make**. For each floor: the union of its rooms' cells, its boundary (the outer loop and the loops of any holes, a courtyard), collinear pieces joined, one loop of segments. Interior segments are never shell. From the loop:

- the exterior walls, the exterior face outside the line (insulation outward), corners joined; T-junctions where interior walls meet it;
- the floor's slab on the structure's outer outline, the stair's void from the stair's block;
- optional ring beams on the shell and structural segments.

Between floors, comparing the silhouettes of P and E: a part of P not covered by E is proposed as a **terrace** or flat roof (with its parapet); a part of E beyond P is a **cantilever**, flagged for the structure. An **outdoor space** (§1.11, a dedicated object) is left out of the union, so the shell goes round it; every room is inside.

### 1.5 Rooms configured from code through Lapin's own configurator (3585)

The user's answer: rooms configurable from code, **through Lapin's existing space configurator**. So the code writes what the configurator writes, and the configurator stays where the user edits by hand (extend, never break):

- each room is an `IfcSpace` placed in its walls (`RoomBounds`, it follows the walls), with its name, number, function and finishes;
- its doors and windows are its `roomOpenings` (`architecture.setRoomOpenings {id, items: [{key, kind, type, side, offset | at, sill}]}`, `docs/rooms.md`): rules in code choose them (a bedroom: a door toward the hall, windows on its shell sides with at least 1/8 of its floor area; an inner bathroom: none) and the user moves them on the wall as today, a move written back on the entry;
- the rules are plain Python in a cell, so an office keeps its own.

### 1.6 Floors (3586)

Tabs P / E / Roof space; the floor below shown as a ghost under the one being drawn, to stack bathrooms and walls; the **stair** is a block through every floor (moved on one, moved on all). Checks: the stair in the same place on every floor, wet rooms stacked.

### 1.7 The graph becomes checks; the AI writes the first layout (3587)

Requirements (kitchen next to living, stair next to hall, bedrooms not next to the kitchen, living on the south side…) are a short list shown beside the plan, each ✓/✗ after every gesture, read from the layout (who shares a segment, through which role, on which façade). The **cut tree** is a short text a small model writes well, for example:

```
P: x@B [ y@2 [living, kitchen], y@1.50,3.00 [hall, stair, wc] ]
```

The prompt ("a P+1E house for 4, three bedrooms upstairs") gives the programme, the requirements and the first cut tree; the user carries on with the mouse. The layout is kept as text in the `.py` (a `[layout]` cell, as `[calc]` and `[refs]` are), so the notebook stays Python and Run all rebuilds the house; the same data opens in the plan view's tool (§1.9).

### 1.8 Adjust: the numeric finish (3588)

A solver that keeps the topology (who touches whom) and moves the lines: onto axes and the module, toward the rooms' target net areas, minimum widths and proportions, locked rooms fixed. The proposal is shown as a ghost over the user's drawing before it is accepted. For a house (6–12 rooms a floor) the search is small; implemented in the engine (C#), own code.

### 1.9 Where the editor lives (3589)

The same layout data in two places: a **tool in the plan view** (Architecture → Space layout), where drawing is comfortable, and the notebook's **`[layout]` cell**, which shows it, holds its text and feeds the code cells and the prompts.

### 1.10 Roof (3592)

On the top floor's silhouette plus the eaves, through the existing roof engine: a rectangle gives a hipped roof unaided, an L its ridges and valleys.

### 1.11 The outdoor space, a dedicated object (3591)

The user's answer: wanted now, as **a dedicated object**, not a flag on a room. An *outdoor space* (terrace, loggia, balcony, porch) is drawn in the layout like a room (its own block colour and hatch) but is its own element:

- in IFC an `IfcSpace` with `PredefinedType = EXTERNAL`, its kind in `Lapin_Intent`, so a BubbleBIM or other reader sees an exterior space;
- left out of the silhouette: the shell walls go round it, its sides toward rooms become shell segments;
- its own configurator (stage 5): kind, covered or open (a loggia under the floor above, a terrace on top), its floor build-up with a slope to a drain, railing or parapet on its open sides (from the segment roles), and whether the slab under it is the building's (a loggia) or its own (a porch on the ground);
- counted apart in areas (not in the heated floor area), as norms ask.

## 2. The notebook

```
[calc]     axes and module, storey heights, thicknesses (shell 0.38, structural 0.25, partition 0.10)
[prompt]   the brief → programme + requirements + first cut tree
[layout]   P / E: cuts, blocks, the segment brush (drawn by the user)
[code]     shell = shell_from_layout(...)          ← the loop, terraces, cantilevers
[result]   the shell's plan, net areas against targets, ✓/✗
[code]     build: walls, slabs, rooms with their openings' rules, the stair, the roof
```

Every code cell replaces what it made last time (decision 3502), so a cut moved and Run all rebuild the house with the same GlobalIds.

## 3. Stages

| Stage | What | Model |
|---|---|---|
| **1. The model and its text** | module cells, the cut-tree text and its parser, segments and roles, the silhouette, walls / slabs / rooms built from a layout (no editor yet): the notebook works with an AI-written layout | Opus |
| **2. The editor** | cut, move a cut, blocks, paint, swap, lock, the segment brush, floors with the ghost; plan tool and `[layout]` cell | Sonnet (UI), Opus (engine) |
| **3. Adjust** | the solver, the ghost proposal | Opus |
| **4. Requirements and prompts** | the ✓/✗ list, the prompt that writes programme, requirements and cut tree | Sonnet, Opus for engine checks |
| **5. Rooms' rules, stair, terraces, roof** (built) | openings by rules through `roomOpenings`, the stair block, terraces and cantilevers, the roof | Opus |
| **6. The example and the guide** | the P+1E+roof notebook, the user guide pages in both languages, a scene | Sonnet |

**Status of stage 1 (15.12.2026): built** on branch `feat/space-layout-s1`. The text (`Lapin.Architecture/SpaceLayout/LayoutText.cs`): axis lines `x: A=0, B=+4.20`, `module:`, programme lines `id = room|stair|outdoor function area "name"`, per storey a cut tree `P (region)?: x@B [ … ]` (n−1 positions for n parts, west→east and south→north, `.` empty, several lines while a bracket is open), blocks `P + id: x1..x2, y1..y2`, clearing `P - …`, edges `P edge a|b: role` and `P edge x=A 1..2: role`; positions are axes, metres snapped to the module, the notebook's numbers or sums, `+`/`-` relative to the part; errors and warnings with their lines; written back the one way (tree) or as blocks, round trip tested. `LayoutPlan.cs`: cells on a compressed grid (mm), each space's rectangles, outline, area and a seed; pieces with default roles (silhouette → shell, axis → structural, else partition; outdoor/outside → none) and overrides; runs (a wall each) keyed by the spaces they lie between; the silhouette (loops with holes, collinear joined, T-junctions); each storey against the one below (terraces proposed with the outdoor spaces on them, cantilevers flagged, not built); a stair not in the same place is said. `architecture.readLayout`, `architecture.layoutText`, `architecture.buildLayout` (`LayoutBuild.cs`): one undo step through the module's own commands: walls by role (types by name or thickness, axis on the line, shell exterior out, structural ticked), curtain walls, room separation lines, railings, floors on the silhouette to the shell's core with the stair's void, rooms by a point in their walls, outdoor spaces as `IfcSpace` EXTERNAL with `outdoor` in Lapin_Intent (IFC `.EXTERNAL.`, `IsExternal`; out of the documents' usable area), doors and windows by `rules.openings` (`toward`, `facade`) through `architecture.setRoomOpenings`; rebuilt, every element keeps its GlobalId by its key. `lapinbim`: `lapin.layout` (`from_text`, `cell`, `shell`, `build`), the short API's `layout_from_text`, `shell`, `build`; the `# %% [layout]` cell (`layout.ts`, `LayoutCell.tsx`) kept as comments, drawn read-only with storey tabs, run as `lapin.layout.cell`; a context-pack recipe; the example `python/examples/house_p1e.py`, run against a real engine in `test_layout.py`. Left: the editor (stage 2), Adjust (3, built since: below), requirements (4), rules for openings beyond `toward`/`facade`, the stair element, terraces' slabs and parapets, the roof (5); doors and windows made by the rules get new ids when rebuilt outside a notebook; a user's door in a built wall goes with it on a rebuild; the Note view shows a layout cell as code; no guide scene.

**Status of stage 2 (15.12.2026): built** on branch `feat/space-layout-s2` (from stage 1, stage 3 merged in). The editor works on the layout's text, which stays the source: each gesture is a pure function (`ui/src/modules/architecture/spaceLayout/edit.ts`) from the text and what `architecture.readLayout` read of it to a new text; the storeys a gesture touches are rewritten as blocks (`P + kitchen: A..B, 1..2`, on the axes' names where a side lies on one, else metres on the module, negative positions as `0-1.2`), where their tree was; axes, programme, comments, edges and the other storeys stay as written. **Cut** (a stroke across a room, its longer side the direction, snapped to an axis within 12 px or the module; the room's runs the stroke crosses are cut; the smaller side becomes the programme entry chosen in the palette when it is not on the storey yet, else `room1`, `room2`… added to the programme), **move a cut** (the stretch of boundary between the same two spaces dragged; the side it moves into gives its cells, never past a third space or the outside's edge, a giving side never emptied; an outline line moves the room into or out of empty cells; `P edge x=… ` lines on the old line follow), **drop** (Place on a programme entry, then a click: a block about square for its target area, 12 m² without one, on the free cells of that rectangle only; a space already on the storey is moved), **paint / erase** (module squares of 0.30–1.20 m brushed into the selected room or out of every room; locked rooms' cells kept), **swap** (a room dragged onto another, within twice its area), **lock** (the word `locked` on the space's programme line, the same flag Adjust holds, decision 3588; `readLayout` now lists `locked` and each programme entry's `locked`), the **segment brush** (a piece's role written `P edge x=B 1..2: glazed`, Shift the whole boundary `P edge kitchen|living: open`, *From code* takes the line away), **floors** (storey tabs, `+ Storey` puts one on top with the stair where it is and the rest one room to cut; the storey below drawn as a ghost; the stair's cells changed on one storey are given to it on every storey that has it). Readouts: each room's area between the lines against its target (red beyond 15 %), the storey's rooms and outdoor areas and its silhouette, terraces proposed and cantilevers, the engine's warnings, what the last gesture said. Drawn in the plan's line styles (`ROLE_STYLE`): the silhouette thick, structural grey, partitions thin, open dotted, glazed double blue, railings with ticks, outdoor spaces green and hatched, a dot on a line whose role is written. **Where**: (1) the plan view's tool, Architecture → Room → Space layout (SY): an edit scope (the plan faded, nothing else picked, Done or Esc to leave), the controls in place of Properties, the drawing a plan overlay (`SpaceLayoutPlan`, `LayoutCanvas`) taking the pointer (the middle and right buttons still go to the plan: `PlanOverlays` lets them through), framed on the layout when it opens (Fit), the layout storey of the plan's storey by name. A layout drawn there is kept in the project as a `LapinSpaceLayout` resource holding its text (`architecture.saveLayout {id?, name?, text}`, `architecture.deleteLayout {id}`), so each gesture is one undo step and Undo / Redo bring the text back; New layout starts from three bays by two and a small house's programme. **Build** calls `architecture.buildLayout` with the layout's name (built again, its elements keep their GlobalIds); **Adjust** calls `architecture.adjustLayout` and draws the proposal dashed (`ghostLines`), Accept writes it as one more step. (2) The notebook's `[layout]` cell: the read-only drawing became the same editor (its own frame, the same panel with the gestures icon-only), each gesture rewriting the cell's text and read again; **Undo** (or Ctrl+Z in the editor) steps back through the cell's own edits, **Text** opens the text, Adjust as stage 3 made it. Tests: `edit.test.ts` (17: positions, statements, the storey rewritten, each gesture's text, the stair through the floors, a new storey), `SpaceLayoutTests` (+2: the project's layout resource and its undo, `locked` read). Tried in the app (a new project: cuts, a moved line, an L painted, glazed and open lines, a terrace dropped, the stair locked, a storey added with its ghost, the stair moved on E and so on P, Undo, Build twice, the plan after Done; a notebook cell: a moved line, a cut, Undo). Left: the area net of the walls' thicknesses (shown between the lines, labelled); a project layout's text cannot name a notebook's values (no inputs outside the notebook); a layout cell and a project layout are not linked (copy the text); no drag from the palette (Place, then click); no guide scene (stage 6); the cell's drawing keeps a fixed 640-unit frame, so its labels are small in a narrow notebook.

**Status of stage 3 (15.12.2026): built** on branch `feat/space-layout-s3` (from stage 1). `Lapin.Architecture/SpaceLayout/LayoutAdjust.cs`, the query `architecture.adjustLayout {text, inputs?, rules?, options?}` → `{text, spaces, unmet, moved, score, sameTopology, ms}`, not applied. The topology is kept by moving only the lines of each storey's cell grid, in order (who shares a segment with whom, through which role, checked identical on the proposal). Lines with shell or structural pieces stay on their axis (`allowAxisChange` for another; one on no axis to an axis when it can, else on the module, said); others on the 10 cm module; locked spaces' lines fixed (`locked` on the programme line or in options); the stair's lines tied through the storeys. Net areas as the build makes them (half the role's thickness along each piece, corners given back or taken; matched to the built rooms in a test). The score: squared error to each target, widths and ratios by function (indicative defaults, `width=`/`ratio=` on the programme line or options), a door's 0.90 m on a room's wall with a circulation space, how far lines moved; the search: candidates per line, coordinate descent and neighbouring pairs until nothing improves, deterministic; the P+1E example in about 50–100 ms (Debug). What is not met is reported with why. Python `lapin.layout.adjust` and the short `adjust`; the example notebook prints the proposal; the `[layout]` cell's **Adjust** shows the proposal dashed over the drawing with its report, Accept / Cancel. Left: the plan tool's Adjust button (stage 2's editor calls the same query); width and ratio are read on a space's largest rectangle (an L's narrow leg is not checked on its own); wall types named in the rules are taken at their total thickness, halved (a shell's layers on one side of the core are not placed); lines at the same coordinate on two storeys are not tied (walls stacked only where the stair ties them); the proposal is written without the text's comments.

**Status of stage 5 (15.12.2026): built** on branch `feat/space-layout-s5` (decisions 3584–3586, 3591, 3592). In `LayoutBuild` (partial files `LayoutBuild.Openings.cs`, `.Stair.cs`, `.Outdoor.cs`, `.Roof.cs`) and `OutdoorSpaces.cs`:

- **Doors and windows** (§1.5): by function in code, through `architecture.setRoomOpenings` (the room configurator shows and edits them): a bedroom (office, dining room) a door toward the hall and windows on its shell sides until their area is at least 1/8 of its net floor (`rules.glazing`, indicative; the result's `glazing` says needed, glazed, ok per room); a living room windows on its façades and a door to the hall unless open to it (else to the kitchen); a kitchen open to the living room or the hall none; a bath or WC a narrow door and a small high window only on the shell (an inner one none); a store a door; the lowest storey's hall the entrance on its side toward `rules.entrance`. `rules.openings` replaces them per room (`"E/bed1"`, `"bed1"`) or per function (`"bedroom"`): `toward` (a space, `outside`, a list), `facade` (N, S, E, W, any), `type` by name, `offset` from the middle or `from` an end, `count`, `glazing`; `openingDefaults: false`. Each checked against its wall first (left out and said when it does not fit). Built again outside a notebook, they keep their GlobalIds and marks (keyed by room and entry, renamed after the configurator makes them); a door moved, flipped, retyped or raised by hand keeps it (the configurator writes hand edits back on the entry only in component instances, so the build reads the door itself); an entry the user added in the configurator stays; a door or opening placed by hand in a built wall or floor is put back in the same element rebuilt (the same key, so the same id), or removed and said when the element is gone or it no longer fits.
- **The stair** (§1.6): the block made an `IfcStair` from its storey to the next, inside its walls' faces, straight (long side ≥ 2 × short) or dog-leg, the other or a narrower width when it does not fit, else said; the block's void is its opening (`noOpening`); one per storey the stair goes on from, all in the same place when the blocks are.
- **Outdoor spaces** (§1.4, §1.11): their configurator as the `IfcSpace`'s own attributes (Lapin_Intent): kind, covered, the floor under it (`building`, `own`, `roof`, `none`), the fall to a drain (the screed sculpted, `docs/plan-floor-slopes.md`), `railing` or `parapet` on the open sides and its height; defaults by kind and place, `rules.outdoor` by id or kind, the user's Properties edits kept across builds; changed in Properties (`element.update`), its floor and edges are made again in the same step with their ids. The storey comparison's terraces are listed in the result and built as outdoor terraces with `rules.terraces: "build"`.
- **The roof** (§1.10): `rules.roof` (`hipped`, `gable`, `shed`, `flat`, pitch, overhang, type, style) on each outer loop of the top storey's silhouette through `architecture.addRoof` / `updateRoof`; hips, ridges and valleys from the roof engine, gable walls rising to it (their `roofTop` auto); its id kept.
- Python: `lapin.layout.build` documents every rule with an example; `python/examples/house_p1e.py` builds the house with rules for doors and windows, the entrance, the stair, the terrace and a hipped roof, run by `test_layout.py` against a real engine. Tests: `SpaceLayoutRulesTests` (15).

Left: ring beams; cantilevers are flagged, not built; a terrace only partly drawn as an outdoor space builds only the drawn part; a roof over a courtyard covers it; glazed (curtain-wall) sides are not counted in the glazing; the build-ups, heights and the 1/8 share are indicative; in a notebook the notebook's own replacement runs before the build, so hand edits to doors are carried only by a build outside it; deleting an outdoor space leaves its floor and edges (as a room leaves its doors) until the layout is built again; not tried in the running app.

**Status of stage 4 (15.12.2026): built** on branch `feat/space-layout-s4`. Requirements are `need` lines in the layout's text (`LayoutNeed`, after the programme; written back the same; errors with their lines): `need kitchen ~ living` (they share a side), `need kitchen ~ living: open` (a side of that role), `need bed1 !~ kitchen` (none), `need wc door hall` (a wall, open or glazed side of at least 0.90 m, indicative), `need living facade S` (an outside side facing S within 45°, toward outside or an outdoor space; `S,W` either; the project's true north counted, north +y otherwise), `need bath over bath` (stacked on the storey below), `need hall width 1.20`, `need living area 25..30`, `need bed1 ratio 1.5`; a function word (`bedroom`, `bath`) stands for every such space. `LayoutChecks` (engine, pure) checks them from the pieces (who shares a side and through which role), the outside sides' bearings, the storeys in order and net sizes (each side's wall taking half its thickness, corners counted once: within 0.05 m² of the built rooms), then each programme target (within 10 %), the stair in one place, and the indicative minimums per function (warnings only, listed when missed, never a norm; a need line or a target replaces them). `architecture.readLayout {text, inputs?, north?, walls?}` answers `checks: [{need, kind, ok, why, spaces, storeys, line, level}]`; Python `lapin.layout.checks(...)`. The stage-2 editor lists them in its panel, in the `[layout]` cell and the plan tool alike (`architecture/spaceLayout/LayoutChecks.tsx`, `checks.ts`), hovering one lights its spaces. A `need a door b` is honoured by the build's default openings (stage 5): a room of `a` with no door toward `b` gets one on the longest wall it shares with it, where the door fits (rooms with stated `rules.openings` keep theirs). The prompt cell, for a brief, writes a `[layout]` cell (axes, programme, needs, a first cut tree per storey) and a build cell: the context pack carries the grammar, a worked example whose checks all pass and the failing checks of a layout above ("fix the failing checks" rewrites that cell in place, same id); the engine's parser reads each layout before it stays, with one repair round. Tried with local Ollama models (qwen2.5-coder 7B, gemma4 12B, qwen3-coder 30B): see `docs/history.md`. Left: Adjust aiming at the failing checks (its `access` pairs could come from the `door` needs), checks on the built model (not only the layout).

## 4. The user's answers (15.12.2026)

1. **Module:** the axes for the structure, 10 cm for partitions.
2. **Licence:** open, MIT.
3. **Outdoor spaces:** now, as a dedicated object (§1.11).
