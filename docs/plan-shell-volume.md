# The shell (Anvelopă): a building's body, cut into rooms (analysis, proposed)

Asked by the user on 16.12.2026 (in Romanian), after the space layout's six stages (`docs/plan-space-layout.md`): a system like Bruno Postle's Homemaker. The user models a **volume** with Studio's tools. Its floors are the project's own storeys, with their levels and heights. A **knife** slices it into cells, and the cells become rooms and walls on the lines the space layout already uses. Beside the room there is a new object, the **shell**:

- it is modelled in plan;
- the knife lines change parametrically, and the axes are their references;
- its body changes simply from one storey to the next, for architectural reasons;
- a notebook imports it and derives the layouts from the body, where rooms and other needs are then set by hand or by code (styles, fine control).

This note analyses the idea against what is built. It proposes decisions 3668–3676; stages 1 and 2 are built (their status after §2.8). The user's answers of 16.12.2026 are in §4 and are folded into the decisions below; the interface name is **Anvelopă** (English: Shell).

## 0. In short

- **The idea fits what exists.** It is the space layout seen from the other side. Today the layout **derives** the shell, as the silhouette of the rooms (decision 3584). Here the shell **comes first** and the rooms fill it. The two are the same data read in two directions, so both stay.
- **The knife is the space layout's cut, carried in 3D.**
  - A vertical knife plane through the body is, on each storey it crosses, one line of the cut tree (`x@B`).
  - The storeys' levels are the horizontal knives, and the app already has them.
  - The engine of rooms, walls by role, Adjust, the checks, the build and the notebook stays as it is.
- **What is new:**
  1. the shell object (a body, by storeys);
  2. the knife as an object with its references (axis, offset, value from the notebook);
  3. editing the body storey by storey;
  4. the bridge from the shell to the layout's text.
- **Main risk: the geometry outside the grid.** The layout is rectilinear, and Studio can model anything. The proposal starts with orthogonal bodies on the axes. Diagonal, curved and sloped (attic) shapes come in stages, each with its own rule.

## 1. Homemaker: what it is and what we take

Homemaker is Bruno Postle's add-on for Blender (GPL; the ideas only, no code, MIT stays clean). It works like this:

- the building is a **non-manifold mesh of cells**: each closed cell is a space, and the faces between cells are shared;
- each cell has a **style** (a name); a library of styles says, for each face by its position (vertical outer, vertical inner, horizontal between storeys, top, sloped), what it becomes: an exterior wall, a partition, a floor, a ceiling, a roof, with windows and doors by rules (orientation, the cell's kind);
- what comes out is IFC, generated again whenever the mesh changes.

| Homemaker | Lapin today | Comment |
|---|---|---|
| Mesh of cells (3D) | Module cells per storey (2D) + the stack of storeys | Ours is simpler and deterministic. The storeys are already Lapin's own. |
| Shared face → wall/floor | Shared segment → wall by role (`LayoutPlan`) | Already the same idea. |
| Cell style | Function + programme + `rules` (types by role, openings by function) | `rules` already does styles' work. A name for a set of rules is missing. |
| Regenerate | Build keeps GlobalIds | Lapin is better here: ids stay stable. |
| Modelled freely in Blender | Not yet: the layout is drawn per storey | **This is what is missing**: the body. |

Lapin also has an example, `topologic_cells.py`, with topologicpy (LGPL, in the notebook's Python only, not shipped). It uses the same idea with `CellComplex`. It stays an example: the proposal is Lapin's own C# code, per storey, with no dependency.

## 2. Decisions proposed

### 2.1 The shell is an object of its own, made of storeys (3668)

A `LapinShell`, **kept in the project only** (the user's answer: not exported to IFC; what it builds is exported, as today), holds:

- **its body, as a stack of footprints, one per storey of the project**: a polygon (with holes for courtyards) between the storey's level and the level of the next one. A storey's height is the app's: change the storey's height and the shell follows. Nothing is copied.
- **a source: a parametric Studio part** (the user's answer), made as `docs/plan-studio-parametric.md` makes parts: a constrained sketch, steps (extrude, push/pull, booleans), published parameters (P1, `PartParams`). It is **cut at the storeys' levels** into footprints, each read at the storey's plan cut height, as a plan view reads it. A parameter changed (a width, a setback) or a step edited, and the shell updates. A footprint drawn straight in plan stays possible: it is a part with one extrusion.
- **the knives** (§2.3) and **the cells' assignment** to the programme (§2.4).

Why by storeys and not a free 3D mesh: the walls, slabs, rooms and the IFC structure are all per storey in Lapin. A body cut at the levels gives exactly what the layout already reads, so nothing has to be rewritten. An attic or a sloped roof needs more (§2.7).

### 2.2 The body changes storey by storey, simply (3669)

- **Storey tabs and ghost**, as in the layout's editor: the storey below drawn faintly under the one being edited.
- **"As below"** by default: a storey inherits the footprint of the one under it. An edit makes an **override**, and the inheritance is shown (a link icon on the tab; "Reset to below" takes the override away).
- **Push/pull a façade's segment on this storey only**: a setback (a terrace appears, proposed automatically, as today in 3584) or a cantilever (flagged for the structure). Shift applies it to this storey and every storey above.
- In 3D, the same push/pull on the body's faces, limited to a storey's band. A façade face pulled for one storey splits the face at the levels.
- When the source is a Studio solid, the overrides apply after the cut. The solid stays the source of the base shape, and the overrides refine it per storey.

### 2.3 The knife: lines with references, never loose coordinates (3670)

A knife is a **vertical plane** through the body, drawn in plan as a line. Each one keeps:

| Reference | Example | When the reference moves |
|---|---|---|
| An axis | on B | the knife follows the axis |
| An axis + offset | B + 1.20 | it follows the axis and keeps the distance |
| A value from the notebook | `B + hall_w` | Run all moves it |
| Free, on the module | 5.40 (10 cm) | it stays put; Adjust may move it |

Extent (the user's answer):
- **the current storey by default**, with an option *on every storey* (or P..E);
- **the axes cut through every storey automatically**: they are the structure, drawn once;
- **as far as another knife**: a T, like a partition that stops at the corridor.

UI: when selected, a knife shows its reference as a dimension to the axis ("B + 1.20"). Typing in the dimension changes the offset. Dragging with Alt detaches it from the axis, and dropping it onto an axis binds it again. The axes are `drafting.makeGrid`'s (IfcGrid) or the notebook's (`x: A=0, B=+bay_1`). The structural axes are themselves knives "through the whole body", so the structure is drawn once.

**Correspondence with what exists:** each knife on each storey is a line of the cut tree (`x@B`, `y@2.40`), and an offset knife is a position relative to the part (`+1.20`). The layout's text **already** says everything a knife needs, so the shell produces layout text. The knife does not need a new language.

### 2.4 From cells to rooms (3671)

The knives split each storey's footprint into **cells**. What happens to a cell:

- **assigned** to an entry of the programme: a click with the palette, as Place does today. A room may take several cells: an L of two cells has no wall between them (the line between them is `open` or simply not a wall);
- left **unassigned**, so the editor shows it hatched and the checks say it ("3.2 m² unassigned on E");
- **outdoor** (the terrace from a setback: the existing `outdoor`, 3591).

From there everything is the space layout as built: roles by default (on the silhouette → shell, on an axis → structural, otherwise partition), the segment brush, needs, Adjust (which moves only free knives; knives bound to an axis stay on their axis, as Adjust does today), Build, doors and windows from the room configurator, the stair through the storeys, and the roof on the top storey.

### 2.5 The notebook: the shell imported, the layout derived (3672)

- `lapin.shell.get("Body")` reads the shell from the project, and `layout_from_shell(shell)` gives the layout's text: axes, a cut tree per storey from the knives, the programme from the assignments.
- A `[layout]` cell may say `shell: Body`. Its outline then comes from the project's shell, and the cell holds only what is added on top: needs, roles, the cells' assignments. When the shell changes, Run all redraws it. This also solves one of the space layout's open items: **a project layout and a notebook cell are not linked**, and the shell becomes the link.
- **Styles** = named rules, **kept in the project and in code** (the user's answer): `style("Brick house")` gives a set of `rules` (types by role, slab, openings by function, roof). The project's styles are edited in a dialog, like the view styles; a notebook reads them, writes new ones, or overrides one locally (`style("Brick house", roof={...})`). A cell can carry a style (`living = room Living 25 style=glazed-south`). The rules stay Python, so control by code stays full.
- The reverse works too: code can make a shell (`shell(footprints, knives)`), for studies of variants or for the AI.

### 2.6 UI/UX: one clear path, in steps (3673)

One tool, **Shell** (Architecture → Room → Shell), with a step bar showing where the user is:

1. **Body**: the parametric Studio part (or a footprint drawn on axes, a part with one extrusion); its parameters in the panel. Storey tabs, "As below", push/pull.
2. **Knife**: draw lines that snap to axes and to the module. Each line shows its reference and has a choice "all storeys / this one / P..E".
3. **Rooms**: the programme's palette; click a cell or paint several. An area against its target, as today.
4. **Check & Adjust**: the needs list ✓/✗ and Adjust's proposal, as built.
5. **Build**: rules or a style, then one undo step.

A small 3D view beside it (an axonometric of the body cut by its knives, the current storey highlighted) shows the whole, while editing stays in plan, where it is precise. Each step can be reopened at any time; changes ripple forward (a moved knife moves the rooms, and the rooms keep their assignment).

### 2.6a Edit mode, as in Blender: the abstract model, then applied (3676)

The user's proposal (16.12.2026): a tool of its own with an **edit mode** distinct from what the model shows, as Blender separates Edit Mode from Object Mode, with transformations applied when edit mode ends. Analysis: **a good idea, and Lapin already does this three times**: Studio's part editor (the parametric part's edit mode, decision 517), the space layout's plan tool (an edit scope: the plan faded, Done or Esc), and group/component editing. The shell follows the same pattern, so users meet a mode they know.

- **Model mode (what the app shows):** the built walls, slabs, rooms, doors, windows and roof, ordinary elements, selectable and editable as any other. The shell itself is not drawn; a thin outline and its name in the project browser say it is there.
- **Edit mode (Tab on a selected shell element, or Edit shell):** the **abstract model**: the body by storeys, the axes, the knives with their references and dimensions, the cells with their assignment and target areas, the segments' roles, the needs ✓/✗. The built elements are faded (ghosts), not hidden, so the user sees what will change.
- **The transformations, a stack, as Blender's modifiers:** body → knives → rooms → Adjust (on or off) → style (rules) → Build → roof. Each one is a step in a panel, can be switched off, and shows its output as a ghost. Nothing in the model changes while editing.
- **Leaving edit mode applies them:** one undo step, built again with the same GlobalIds (as Build does today). Unchanged: nothing is rebuilt. *Cancel* leaves without applying. A long build shows its progress; it is the same `architecture.buildLayout`.
- **References before the transformations:** the abstract entities keep stable ids (cell, knife, segment) and map to what they built (`cell → IfcSpace`, `segment → IfcWall`), in both directions. A notebook reads `lapin.shell.get("Body").cells["bed1"]`, a knife's reference or a segment's wall; a schedule or a script can follow an element back to its knife.
- **A built element edited by hand** (a wall moved in model mode): on the next apply, the existing conflict question (Replace / Keep mine / Stop, as for notebook cells). Later, simple cases go back into the abstract model (a moved partition changes its knife's offset).

**A dedicated tab? A contextual one, not a permanent one.** A permanent ribbon tab for one tool is overkill. A **contextual tab, "Anvelopă"**, that appears only in edit mode (as Studio's editor and Revit's *Modify | …* tabs do) holds the steps: Body, Knife, Rooms, Roles, Needs, Adjust, Style, Apply, Cancel. The entry stays in Architecture → Room (*Anvelopă*), beside Space layout.

### 2.7 What does not fit the grid, in stages (3674)

- **Diagonal or curved façades.** The cells stay on the grid inside the body; the cells cut by the façade become polygons (the room takes the cut shape). The layout engine's rectilinear rectangles need cut cells, so this is a change to `LayoutPlan`, a stage of its own.
- **Diagonal knives**: later, after the cut cells.
- **A sloped top (attic, a roof modelled in Studio)**: the storey's cells keep their footprint; the room's clear height is read from the body (the area below 1.80 m or 2.20 m counted apart, Lapin's indicative values, user-editable). The sloped faces of the body can propose the roof's planes. A later stage.
- **Double heights, mezzanines**: a cell may cross a storey's level (a void in the slab, as the stair has). Later.

### 2.8 Stages (3675)

| Stage | What | Models |
|---|---|---|
| 1 | `LapinShell` (project only): a parametric Studio part as its source, cut at the project's storey levels into orthogonal footprints on the axes; "As below" + overrides; derived terraces | Opus (engine), Sonnet (UI) |
| 2 | Edit mode and the contextual tab *Anvelopă*: the abstract model, ghosts, the transformation stack, Apply on leaving (one undo step, same GlobalIds), Cancel | Opus + Sonnet |
| 3 | Knives with references (axis, offset, notebook value, free); current storey by default, *every storey* option, axes through every storey; the bridge to the layout's text (`layout_from_shell`) | Opus |
| 4 | The Rooms step: assigning cells, unassigned cells; Adjust and Build run on the shell; abstract ids mapped to built elements | Sonnet + Opus |
| 5 | The notebook: `shell:` in the `[layout]` cell, `lapin.shell`; styles in the project and in code (dialog, `style()`) | Sonnet |
| 6 | Cut cells (diagonal façades), then diagonal knives | Opus |
| 7 | Sloped tops (attic heights, roof from the body), double heights | Opus |

Each stage: tests first, the guide page (EN, RO) and its scene, translations, history and decisions.

**Status of stage 1 (16.12.2026): built** on branch `feat/shell-s1-s2`. `Lapin.Architecture/Shell/` (`ShellModel.cs`, `ShellFootprints.cs`, `Shells.cs`): a `LapinShell` resource (kept in the project, no geometry, never written to IFC) whose attributes are its spec: `source` (a part definition of Studio's schema kept in the shell, `{def, values, at, z}`, or a project part, `{partId, values, at, z}`), `storeys` (`{storeyId: {edits}}`, the overrides) and `rules` (passed to the build). The source's bodies come through `IPartBodies` (Studio's part builder, extended with `BodiesOf`, `Check`, `ValuesOf`; without Studio, bodies of corners on the plan are read in place), placed at `at` and `z` (±0.00 by default). A parameter `Top` is given the height to the top of the highest storey unless the shell sets it, so a body drawn "to the top" follows the storeys: a storey added or made higher or lower and the shell follows, nothing copied. Each project storey is read at its level plus its floor plan's cut height (1.20 m by default) with the plan's own section code (`HiddenLines.Section`), the bodies' sections joined (`RegionBooleans`), rings made canonical (outline counter-clockwise, courtyards clockwise, started at their lowest corner, collinear corners joined) so their sides are numbered the same at every read: a side's id is `l{ring}s{side}`, a storey's footprint `shellId/storeyId`. A leaning side is said ("not orthogonal (a side at 30°)") and such a storey is not built. **As below**: a storey without its own entry takes the edits of the one under it; an edit is a push (`{kind: push, segment, dir, at, by}`: a side moved along its outward normal, found again by its id when it still faces that way, else by its facing nearest to where it was, so a parameter change keeps it) or an outline drawn; a push on one storey writes the storey above as it was (so it does not inherit it), Shift (`above`) appends it to every storey above with edits of its own; Reset takes a storey back to "as below". A push that would turn a ring inside out or cross another side is refused, saying why. **Terraces and cantilevers** per storey against the one below (3584's rule, by region subtraction). Queries `architecture.shells`, `readShell {id | spec}` (storeys with rings, segments with facing and the grid axis they lie on, own/from, edits, terraces, cantilevers, problems; the source's parameters with their values; what the last build made of each storey and side; `upToDate`), `shellOp {spec, op}` (an edit made to a draft, nothing changed); commands, one undo step each: `createShell {name?, spec? | footprint? | rectangle?}` (else the grid's extent, else 12 × 9 m), `editShell {id, op}`, `applyShell {id, spec?, name?, build?}`, `buildShell {id}`, `deleteShell {id}`. Ops: `push`, `outline`, `reset`, `values`, `source`, `rules`. No guest restriction (ordinary editor commands), no project upgrade (a new class). Python: `lapin.shell` (`get`, `list`, `create`; a `Shell`'s `storeys`, `footprints`, `footprint`, `area`, `segments`, `walls`, `params`, `push`, `outline`, `reset`, `set`, `build`). Tests: `ShellTests` (7: a two-body part cut at two storeys with its terrace and a parameter followed; storeys added and lowered followed; as below, an override, Shift, reset, the source changed under the overrides; a push too far, a leaning footprint not built; a draft changing nothing, each edit and a delete undone; applied and built once, unchanged not rebuilt, a setback rebuilt with every GlobalId kept and P's sides mapped to the same walls, undo of the apply, a storey's height followed by the walls), `test_shell.py` (4, one against a real engine). Left: the bodies' sloped tops and double heights (stage 7); diagonal and curved sides are read but not built (stage 6); a push moves a whole side (a part of a side waits for the knives, stage 3); the 3D push/pull on the body's faces (§2.2) is not built.

**Status of stage 2 (16.12.2026): built** on branch `feat/shell-s1-s2`. `ui/src/modules/architecture/shell/` (`read.ts`, `tool.tsx`): **Architecture → Room → Building shell** (AV; the English word *Shell* was Studio's hollowing tool already, "Coajă" in Romanian, so the tool says *Building shell* and the contextual tab *Shell* with the translation context `envelope`, *Anvelopă* in Romanian). The tool opens the project's first shell (made over the grid's extent when there is none) in **edit mode**: an edit scope (the plan faded, nothing else picked; the built elements are the faded ghosts), the panel in place of Properties, and the abstract model drawn over the plan (`ShellPlan`): the storey's footprint, its sides (each a handle: drag it, snapped to the grid's axes within 12 px, else to 10 cm, the distance and the axis shown while dragging; Shift for this storey and above), the storey below as a dashed ghost, terraces green and cantilevers red. The panel: the transformation stack (Body live, Build live as "one room per storey", Knives 3, Rooms 4, Adjust 4, Style 5, Roof 7 shown as later steps), storey tabs with a link icon on those "as below", where the storey's footprint comes from, Reset to below, the selected side (id, facing, length, axis) with a typed distance (This storey / And above), the source's parameters (`Top` shown as given by the project), the problems, Build, Apply, Cancel. **A contextual ribbon tab** is new to the platform: `Scope.tab` (a `RibbonTabDef` with `contextual: true`), shown after the other tabs only while the scope is on, made current on entering and the tab before given back on leaving (`platform/scope.ts`, `shell/Ribbon.tsx`, `TabStrip`'s `.tab.contextual`). The shell's tab: Steps (Body; Knives, Rooms, Roles, Needs, Adjust, Style greyed), Storey (Reset to below), Edit mode (Build, Apply, Cancel). **Edits change a draft only** (`architecture.shellOp`, a query); **leaving applies** (Done, Esc, Tab, Apply: `architecture.applyShell`, one undo step: the spec written and built through the space layout's build with the same GlobalIds, nothing rebuilt when the footprints, the storeys' levels and heights and the rules are as last built); **Cancel** leaves without applying; **Build** applies and builds and stays. **Tab** on an element a shell built (its `spaceLayout.layout` is `shell:<id>`) enters that shell's edit mode. Model mode draws each shell as a thin dashed outline with its name on the plan's storey, nothing else. Decided here: until knives and rooms exist, Build makes each storey's footprint one room (the layout text of one space per storey made of rectangles covering it, `Shells.LayoutText`), with shell walls on its sides, its floor, no doors or windows and no stair by default (the shell's `rules` may say otherwise); the abstract ids map to what they built (`readShell`'s `built` per storey: its rooms, floors and each side's walls). Strings in all 19 languages. Tests: `read.test.ts` (5: the side under the pointer, a push snapped to an axis or the module, where a storey's footprint comes from, the shell of a built element and a changed draft, the stack), `scopeTab.test.ts` (1). **Tried in the app** (own engine and Vite on other ports, headless Chrome through `scripts/user-docs/run.mjs` with a scene of the trial's own, not kept): a new project with a grid of 12 × 9 and three storeys; the tool opened edit mode with the *Shell* tab current and the panel; the first floor's south side dragged in 2 m (84 m², the storey above kept as it was, nothing in the model changed); the storey above reset to below (84 m², its ghost under it); Apply built 18 elements (4 walls, a floor and a room per storey) and the tab went away; Tab on a built wall entered edit mode again; Width 14 then Cancel applied nothing; Width 14 then Tab applied and built again, all 18 ids kept; Undo brought 12 m back. Fixed on the way: the storey picked in the panel snapped back to the plan's storey after each edit (now only when the plan moves to another storey); the grid's axes were drawn a second time with their names over the plan's own bubbles (now the plan's grid alone). Left: knives, rooms, roles, needs, Adjust, style and roof steps (stages 3–7); the 3D view shows the built elements only (no shell body or faded ghosts in 3D, no push/pull on its faces); the ribbon's greyed state of *Reset to below* is asked when the selection changes, not after each edit; the body's own sketch is edited through its parameters only (the Parts editor's edit mode on a shell's source is not wired); a built element edited by hand is replaced on the next build without the conflict question of §2.6a; no guide scene (stage 4).

## 3. What it costs, what it risks

- **Two directions over the same data.** The layout drawn first (the shell derived) and the shell drawn first (the layout derived) must not fight. Rule: a layout with `shell:` takes its outline from the shell and cannot paint outside it (the brush stops at the body). A layout without `shell:` stays as today.
- **Adjust and bound knives.** Today Adjust keeps axis lines on axes; an offset knife (B + 1.20) needs a new kind of line: "moved only by changing the offset". This is a small extension, not a rewrite.
- **IFC.** The shell stays in the project (§4): its walls, slabs and rooms are exported as today, the shell is not. An IFC import does not produce a shell (imports reproduce the file).
- **Performance.** A house: tens of cells per storey, so negligible. A block of flats: hundreds of cells per storey. LayoutPlan is per storey and cached, so it stays fast; to measure in stage 3.

## 4. The user's answers (16.12.2026)

1. **The shell in IFC**: kept **in the project only**; not exported (what it builds is).
2. **The source**: **a parametric Studio solid** from the start (`docs/plan-studio-parametric.md`).
3. **A knife's extent**: **the current storey**, with an option for every storey; **the axes cut through every storey automatically**.
4. **Styles**: saved **in the project and in code**.
5. **Name**: **Anvelopă** (English: Shell).
6. **Edit mode** (the user's proposal): a separate tool with an edit mode as in Blender, the abstract model and its references visible before the transformations, applied on leaving edit mode; a dedicated tab if it is not overkill → §2.6a: edit mode yes, a **contextual** tab shown only in edit mode.
