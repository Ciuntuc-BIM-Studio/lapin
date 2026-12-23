# One modelling layer: Draft, Studio and the Parts editor as one set of commands

Decisions 3800–3808 (17.12.2026). Forum topic 548 "Draft + Solids + Part = powerful modeling tools":

- **darlie** (post 1): "Right now, having Draft, in-place 3D drawing, and part drawing—three different drawing methods—all in
  the same project feels a bit confusing. … You could take inspiration from Rhino 3D's approach, where a command line is used to
  draw both 2D and 3D. In the early stages of development, having around 20 to 30 commands is already enough to handle general
  2D and 3D modeling. As development continues, it's also very easy to expand by adding new commands one by one—which actually
  fits in really well with the current command system. Workplanes could also follow Rhino 3D's approach, supporting either an
  auto workplane or adding a new workplane. From there, we could build parts using drawing role, dimension, EQ, and lock
  constraints. Once you finish working in-place, you could simply select all and save it as a part—making the whole workflow
  completely consistent."
- **Ionuț** (post 2): has Rhino installed, will "check this issue and compact everything"; Lapin has a Grasshopper-like engine
  (visual graphs).
- **benlungu** (post 3): Revit's work planes are easy to make, and moving a plane updates what is on it; referencing existing
  3D geometry (a sweep along picked edges of another object) is practical; but strict constraints and hosting are rigid while
  iterating. Rhino lets you dissociate from a reference plane and move freely. He wants a hybrid: parametric work planes and
  constraints, with elements dissociated on the fly.

The user asked for a plan only. **Status: approved 17.12.2026 (Ionuț accepted every proposed answer of §10); U1 built 17.12.2026 (decisions 3800, 3813); U2 built 17.12.2026 (decisions 3801, 3822, 3823); U3 built 18.12.2026 (decisions 3800, 3880); U4 built 18.12.2026 (decisions 3802, 3901); U5 built 18.12.2026 (decisions 3803, 3917); U6 built 19.12.2026 (decisions 3804, 3955); U7 built 19.12.2026 (decisions 3805, 3982); U8 not built.**

## 1. The capability

One drawing layer, whatever is being made:

- **One vocabulary of commands**, typed on the command line with AutoCAD and Rhino names and aliases or started from the ribbon,
  the same in a plan, a section, an elevation, on a reference plane, in the 3D view and inside the Parts editor: Line, Polyline,
  Arc, Circle, Rectangle, Offset, Trim, Extend, Fillet, Join, Move, Copy, Rotate, Mirror; then Extrude, Revolve, Sweep, Loft,
  Push/pull and the booleans on what those lines enclose.
- **One work plane**, either automatic (the face or the view under the cursor) or named (a reference plane), shown in one chip.
- **Hosted or free**: what is drawn on a plane moves with it, and can be let go of it (dissociated) and put back (re-hosted) at
  any time, as benlungu asks.
- **Constraints where the sketch can keep them**: dimensions, EQ, locks and roles, the same tools in every place that supports
  them.
- **Select and save as part**: work done in place (solids, their sketches, native elements) becomes a part in one command, and a
  part placed in the model can be edited in place (it already can) or exploded back into plain work.

Draft, Studio and the Parts editor stay; they become three places where the same layer is used (2D documentation, free solids
in the model, a part's definition), not three ways of drawing.

## 2. What exists, and what is reused

All checked in the code on 17.12.2026. Much of the unification is already done underneath: the sketch canvas (decision 643,
docs/plan-sketch-canvas.md) put Draft, the Studio sketch and the part sketch on one CAD session; the duplication left is mostly
at the surface (ribbon homes, shortcuts, planes, and what a command does in each place).

| Existing | Where | What it does now | Used as |
|---|---|---|---|
| The command table | `ui/src/viewport/cad/session.ts:1564` (`COMMANDS`), `:1616` (`registerCommand`), `:1777` (`submit`) | ~35 built-in commands with AutoCAD names and aliases (`LINE L`, `PLINE PL`, `OFFSET O`, `FILLET F`, `TRIM TR`…); modules add theirs: Studio's `EXTRUDE EXT`, `SWEEP SW`, `REVOLVE REV` (`modules/studio/index.tsx:324-326`), `LOFT LO` (`:307`), `REFPLANE` (`:158`), the constraint words (`constraintTools.ts:202-204`), Drafting's dimension words (`modules/drafting/index.tsx:333-518`), `ALIGN AL` (`viewport/cad/align.tsx:179`, decision 708), `UCS` (`cad/ucs.ts:44`), zoom words (`viewport/zoom.ts:365-371`) | **The vocabulary.** It grows Rhino's names (§3.1), and becomes data the catalogue, Python and MCP can read (§3.8). |
| Words for tools | `session.ts:1600` (`TOOL_WORDS`), `:1604-1611` (fallback, label fallback, the user's aliases, decision 473) | A typed word may start a ribbon tool, a two-letter shortcut, a translated label or the user's own alias | Kept in this order; the vocabulary sits before them. |
| Typed input | `session.ts:1777-1828`; docs/spec-drafting-cad.md "Command line" | Points `x,y`, `@dx,dy`, `@d<a`, a bare distance, keywords, AutoCAD snap codes (`MID`, `END`), lengths with units | Unchanged; in 3D it already reads in the work plane's x, y. |
| Draft in 3D | `ui/src/viewport/Draft3D.tsx` (decision 312) | Every command runs in the 3D view on a work plane: the active level, or the selected reference plane; **Pick a face** (`Draft3D.tsx:188-198`, button `:287`) makes a **new** reference plane (`view.create {kind: plane}`) on every face clicked | Becomes the one 3D host; Pick a face folds into the auto work plane (§3.2). |
| Studio's sketch group | `modules/studio/index.tsx:895-906`, `sketchTool` `:488-496`; docs/plan-studio-sketch.md (decisions 374–377) | **Line, Rectangle, Circle, Offset (KL, KR, KC, KO)**: with a work plane active they start `LINE`, `RECTANGLE`…; without, the **direct (SketchUp) tools** of `Sketch3D.tsx`/`sketch/direct.ts`, with their own inference (`sketch/inference.ts`), typed value (`vcb.ts`) and push/pull. Two arcs (KA 2-point direct, ARC 3-point). Sketch on face (KF, `:528`), Sketch on plane (`:545`), Finish sketch (KE, `:565`), Look at plane (KP, `:575`); Work planes pulldown: Plane from view, Plane on face (`:162`), Plane by 3 points (`:173`) | The direct way becomes an input style of the same commands (§3.1); the plane tools gather under one work-plane command (§3.2). |
| Face planes | `engine/src/Modules/Studio/Lapin.Studio/StudioModule.OnFace.cs:20`, `:137` | `studio.onFace` finds or makes **one** plane per element face, marked `onFace: <element id>`; the plane does not follow the element when it moves | The auto plane's store; gains hosting (§3.3). |
| Reference planes | `engine/src/Platform/Lapin.Platform/RefPlanes.cs:33` (origin + bearing, tilt, spin), `Views.cs:2119` (`view.movePlane`) | A view of kind `plane`; drafts on it are in its own x, y, so **moving the plane moves what is drawn on it** (hosted by construction), and solids sketched on it follow | The named work plane; dissociation is new (§3.3). |
| Planes of views | `Views.cs:382` (`Views.PlaneOf`), `:338` (`ElevationPlaneNow`, decision 3777), `:299` and `:2111` (`FixElevationPlane`, `view.fixPlane`); `Lapin.Studio/Sketches.cs:23` | A plan's level, a section's line, a reference plane's; an elevation's only once fixed (Studio fixes it at the first solid; Convert to… now reads it without fixing) | One rule for the auto plane in every view (§3.2). |
| The UI's frame | `ui/src/viewport/workPlane.ts:31` (`frameOfView`), `:44` (`workPlaneView`); `useWorkPlane` in `viewport/sketch/sketch3d.ts` | The active plane's frame for 3D drawing | Kept: the chip reads it. |
| The sketch canvas | `viewport/sketch/board.ts`, `modules/studio/SketchBar.tsx`, `viewport/sketch/sketchMode.tsx`; docs/plan-sketch-canvas.md (decisions 643, 646, 647, 1217, 1561) | Every board (outline sketch, part sketch, wall profile, profiles, symbols, title blocks, window outline) is a view drawn on with the CAD session; one bar, one Enter/Esc rule, one undo rule | **The shared base.** Nothing in it changes. |
| Constraints | `Lapin.Geometry/Constraints` (solver, C1), `Lapin.Studio/SketchConstraints*.cs` (C0, a `LapinSketch` per view), `ui/src/viewport/cad/constraints.ts`, `recorded.ts`; docs/plan-studio-parametric.md §4 | FreeCAD's set on **any view's drafts**, driving or driven dimensions, formulas in a part; recorded while drawing only on sketch boards. The ribbon's Constraints group is on the Studio tab only | One set, shown wherever a sketch takes it (§3.5). |
| EQ, locks | `drafting.setDimensionEq` (decision 3715, not a kept constraint), `element.lockTo` (`CoreModule.cs:475`, axis or reference plane), `Pins`, the `fix` constraint | Three ideas of "held": EQ on a dimension string, an element locked to an axis or plane, a sketch point fixed | Named together in §3.5; the host system of docs/plan-hosting.md stays the home of element hosting. |
| Drawing roles | `session.ts:1558` (`ROLES`: draft/construction, profile, hole, path, rail, axis, endProfile, boundary, riser) | What a drafted shape is for; Studio's operations find their parts by it | darlie's "drawing role": one Role picker on the bar (§3.5). |
| 3D solids | docs/spec-studio.md, docs/plan-studio-editor.md (196–202), docs/plan-direct-3d-modelling.md (3220–3223) | Extrude, Sweep, Revolve, Loft from sketches on any view; push/pull; steps (`features`); live booleans; Follow Me along model edges (decision 376); Ctrl + Push/Pull and DME make a new solid | The 3D commands of the layer (§3.4). |
| The Parts editor | docs/plan-parts-editor.md (decision 1068), docs/plan-studio-parametric.md §9–10 (520, 632, 633), docs/plan-part-shapes.md (1104) | A part's definition: `sketches` on xy/xz/yz planes with an offset in the part's frame, `bodies[]` (extrude, revolve, sweep, loft; new/join/cut), `features`, `sizes`, `members` (native elements); edited **in place** on a placed part, the model dimmed; its own Sketch, Extrude… tools in Inventor's order | The third place of the layer; its body commands are the same words (§3.4). |
| Parts from drawing | `Lapin.Studio/Parts.cs:587` (`FromSketch`), `:1022` (`studio.partFromSketch`; Draft tab → Part, `modules/studio/index.tsx:887`); Add to part (`studio.addPartMembers`); `studio.fromElement` (a built body) | Closed drafted outlines → a part with an extruded body; elements → a part's members; any body → a dumb solid | The pieces of "select and save as part" (§3.6). |
| Convert to… | `Lapin.Drafting/Cad/LineworkConvert.cs:163-193` (`drafting.converters`, `convertPreview`, `convert`), each module's `LineworkConverters.cs`; docs/plan-user-extensibility.md §7.4 | Drafted lines → walls, floors, beams, openings… on plans (and elevations for openings, 3777) | Unchanged; it is the layer's way from lines to native elements, beside Extrude's way to free solids. |
| 3D placing and moving | docs/plan-3d-modelling.md (383–385, the gizmo of 16.12.2026) | `snap3d.ts` (endpoints, midpoints, edges, axes, faces, level), every gesture hosted in 3D, Move/Copy in 3D | The snaps of the auto plane (§3.2). The gizmo's "detaching a sketch from its work plane" (its *Not yet*) is §3.3. |
| Visual graphs | docs/plan-visual-graphs.md (decision 527) | Nodes are the catalogue's engine commands | Gain the work-plane and part commands (§3.8). |
| Command catalogue | `scripts/command-catalogue.mjs` → `engine/src/Platform/Lapin.Protocol/catalogue.json` (1753 entries; 151 `studio.*`, 109 `drafting.*`) | Engine commands and queries with their arguments, shared by Python, MCP and graphs | Gains the typed vocabulary (§3.8). |

## 3. Where the three methods duplicate each other, and where users get lost

Measured on the ribbon and in the code on 17.12.2026.

1. **Three Line buttons, three behaviours in 3D.** Draft → Line (`L`) in the 3D view draws on the active level, or on a plane
   made by Draft3D's *Pick a face*; Studio → Sketch → Line (`KL`) draws on the face under the cursor (the direct tool), unless a
   work plane is active, when it is `LINE`; in the Parts editor the Sketch tool opens the part's board and draws with `LINE`
   there. The same word does three things depending on hidden state (is a work plane active?).
2. **Two inference systems in 3D.** The CAD aim (object snaps, ortho, polar, tracking) and SketchUp's inference (axes in the
   plane, parallel, perpendicular, arrow locks) both run; which comes first depends on the tool started (docs/plan-studio-sketch.md
   "The shared core"). Two typed-value grammars too: the command line's `@dx,dy` and the direct tools' `1200,600`.
3. **Five ways to make a work plane, two of them duplicating planes.** Draft3D's *Pick a face* (`view.create` every click: a new
   plane each time, never found again), Studio's *Plane on face*, *Sketch on face* (KF: `studio.onFace`, one plane per face,
   found again), *Plane by 3 points*, *Plane from view* (`REFPLANE`); plus the Parts editor's sketch planes (xy, xz, yz with an
   offset), the plan's UCS (`UCS`) and an elevation's fixed plane (`view.fixPlane`, set only by Studio's first solid). Nothing
   names "the plane I am drawing on" in one place: a chip *Sketching on …* in Studio, *Drafting on Ground floor* in Draft3D, the
   part's bar in the Parts editor.
4. **Two ribbon homes for the same constraints and dimensions.** Driving dimensions and geometric constraints are on Studio's
   Constraints group; Draft's dimensions (`DIMALIGNED`, `DIMLINEAR`) measure only; EQ is a Draft dimension string's (3715), not a
   constraint; Lock is a constraint (`fix`) in a sketch and `element.lockTo` for an element. They read as four unrelated tools.
5. **Two solid models.** A Studio solid keeps its sketch on a view of the model and its steps (`features`); a part body keeps its
   sketch inside the part's definition, in the part's frame. The commands that make them differ (`studio.extrude` vs
   `studio.addPartBody`) and so do their ribbon buttons (Studio → Solids vs the Parts editor's tools), though the user sees "make
   a solid from this closed shape" both times.
6. **Saving as a part is three commands, none of them "this".** *Part from sketch* (Draft tab) takes closed outlines only, *Add to
   part* takes native elements into an existing part, `studio.fromElement` makes a dumb body. Studio solids with their sketches
   and steps cannot become a part's bodies; darlie's "select all and save it as a part" has no command.
7. **Hosting is implicit and one-way.** What is drawn on a reference plane always follows it (good, benlungu's Revit case), but
   cannot be let go; a face plane (`onFace`) does not follow its element, so a sketch on a wall's face stays behind when the wall
   moves; an element locked with `element.lockTo` is the only thing that can be unlocked.
8. **Shortcuts.** `L`/`LINE` (command line), `KL` (Studio's Line), `L` again in the SketchUp key set (a setting), the Parts
   editor's own keys. Decision 473 already lets two-letter shortcuts be switched off so letters go to the command line.

## 4. Decisions

### 4.1 One vocabulary of commands (decision 3800)

- **The command table is the vocabulary.** Every drawing and modelling act a user can name is one command word with its aliases
  in `COMMANDS` (built-in and `registerCommand`), and every ribbon button that draws starts that command. A ribbon button and its
  typed word are the same thing, in every view.
- **Rhino's names join AutoCAD's** as aliases, never replacing a word users have:

  | Command | AutoCAD words (kept) | Rhino words (added) | Where it runs |
  |---|---|---|---|
  | Line | LINE, L | Line, Lines | every view, 3D, part board |
  | Polyline | PLINE, PL | Polyline | same |
  | Rectangle | RECTANGLE, REC | Rectangle | same |
  | Circle | CIRCLE, C | Circle | same |
  | Arc | ARC, A | Arc | same (Rhino's Arc options as keywords: Center, Start, Tangent) |
  | Ellipse, Spline, Polygon | ELLIPSE, SPLINE, POLYGON | Ellipse, Curve (interpolated: `InterpCrv`), Polygon | same |
  | Offset, Trim, Extend, Fillet, Chamfer | as today | Offset, Trim, Extend, Fillet, Chamfer | same |
  | Join, Explode | JOIN J, EXPLODE X (`modules/drafting/index.tsx:740`, `:752`) | Join, Explode | same |
  | Move, Copy, Rotate, Mirror, Scale | as today | Move, Copy, Rotate, Mirror, Scale | 2D and 3D (Rotate3D, Scale1D later) |
  | Array, Polar array | ARRAY (`modules/core/arrayTool.ts:324`), Studio's Arrays | Array, ArrayPolar | 2D drafts and 3D solids |
  | Work plane | UCS (plans) | CPlane | every view (§4.2) |
  | Extrude | EXTRUDE, EXT | ExtrudeCrv | 3D, part board (§4.4) |
  | Revolve | REVOLVE, REV | Revolve | same |
  | Sweep | SWEEP, SW | Sweep1, Sweep2 | same |
  | Loft | LOFT, LO | Loft | same |
  | Push/pull | the tool `studio.pushPull` (PU), no word yet | PushPull (SketchUp's; Rhino has none) | 3D, part edit mode |
  | Booleans | UNION, SUBTRACT, INTERSECT (drafting's regions, `modules/drafting/shapeBooleans.ts:73`) | BooleanUnion, BooleanDifference, BooleanIntersection | 2D regions on a view; 3D solids |
  | Constraints | CDIM… (today) | (none) | where §4.5 allows |
  | Save as part | — | (Rhino's Block: `Block`) | the model (§4.6) |

  About 30 commands, darlie's "20 to 30", every one already built except Work plane (one command over existing tools), Save as
  part and Dissociate. A Rhino word that clashes with an existing alias keeps the existing meaning (`A` stays Arc).
- **One behaviour per word.** In 3D, `LINE` behaves the same whether started from Draft, from Studio, by `L` or by `KL`: it draws
  on the auto work plane (§4.2) unless a named one is active. The direct (SketchUp) tools become an **input style** of the same
  commands, not other tools: with **Direct input** on (Studio → Sketch, kept per computer, default on in 3D, off in 2D views) the
  command takes SketchUp's inference and typed value as well as the command line's, and a closed shape drawn in 3D ends in the
  push/pull arrow. Off, the command is the CAD command alone. Both styles run the same steps and store the same drafts.
- **Extend, never break.** The tool ids `studio.sketch.line`, `.rect`, `.circle`, `.arc`, `.offset` and their shortcuts KL, KR,
  KC, KA, KO stay (shortcuts, quick slots and saved interfaces name them); they start the same command. The 2-point arc (KA) stays
  as an option of ARC (`2P`, Rhino's *Arc → Start → End → Direction*). The SketchUp one-letter set stays a setting.
- **The command line shows the vocabulary.** Typing shows the command's other words and where it runs (the suggester,
  `viewport/cad/suggest.ts`); `?` or `HELP <word>` lists a command's prompts and keywords; a **Commands** reference page in the
  guide is generated from the table (§6).

### 4.2 One work plane, automatic or named (decision 3801)

- **The active work plane** is one thing, shown in one chip over every view that draws in 3D (the 3D view, a part's edit mode):
  *Work plane: <name> · Auto | Named · [Look at] [Open in 2D] [×]*. In a 2D view the view's own plane is the work plane, as now.
- **Auto** (Rhino's auto CPlane, SketchUp's face): with no named plane active, a command's **first point** in 3D chooses the
  plane: the flat face under the cursor (found by `studio.faceAt`, lit as the cursor passes), else the active storey's level. The
  face's plane is the one `studio.onFace` keeps for that face (found again, never duplicated). The rest of that command, and of
  the commands chained after it until Esc with no command, stay on it. Shift held at the first click keeps the previous plane.
- **Named**: a reference plane made active (Sketch on plane, a double-click on it, or `CPLANE Named`). It stays active until ×.
- **`CPLANE`** (Rhino's, alias `WP`, `UCS` in a plan keeps its meaning): one command for every way a plane is made today, its
  options as keywords: `Face` (Plane on face), `3Point` (Plane by 3 points), `View` (Plane from view), `Elevation` (the plane an
  elevation is drawn on: `Views.ElevationPlaneNow`, fixed on the first solid as now), `Offset` (a distance from the active one),
  `World` (`Top`, `Front`, `Right`: the level, a plane through the origin facing −y, facing +x), `Named` (a list), `Previous`,
  `Auto`. Every option makes or picks a reference plane (`view.create {kind: plane}`), so a plane made is a plane listed.
- **Draft3D's Pick a face** goes through `studio.onFace` (one plane per face) instead of `view.create` each click. Planes it made
  before stay (no upgrade); Manage → **Purge unused planes** offers to remove reference planes nothing is drawn on, hosted on or
  locked to (a list, the user ticks).
- **In the Parts editor** the planes are the part's (origin planes and offsets, in the part's frame) and the auto plane picks
  among them and the faces of the part's bodies (a new sketch on a body face is placed by `studio.updatePartSketch {offset}`).
- One reading of a view's plane: `Views.PlaneOf` with `ElevationPlaneNow` for elevations everywhere the layer asks (decision 3777
  did it for Convert to…), so drawing on an elevation never says "no plane".

### 4.3 Hosted or free (decision 3802)

- **A sketch is hosted by its plane.** Drafts are stored in their plane's x, y (unchanged), so moving or turning a named plane
  (`view.movePlane`, Properties, the gizmo) moves its drafts and the Studio solids sketched on them, in one undo step, as today.
- **A plane may be hosted by a face.** A reference plane gains an optional `host: {id, face}` (the element and its named face,
  `core.faceAt`'s role, or a flat face found again geometrically as Studio's steps find theirs, docs/plan-studio-editor.md §5).
  Face planes made by the auto plane are hosted by their face. When the host element moves, turns or changes so its face moves,
  the plane follows (its origin and angles derived again after the command, in the same undo step), and its sketches and solids
  with it. A face that can no longer be found leaves the plane where it was, with a Problem. Absent `host` is today's free plane.
- **Dissociate** (`DISSOCIATE`, Properties → Hosted on: <plane> → **Let go**): the selected drafts, solids or planes stop
  following. Drafts and solids move to a free plane of their own at the same place in the world (a reference plane, unlisted,
  `free: true`, made once per set let go together), so moving the old plane leaves them; a plane let go loses its `host`. The
  world geometry does not move. Rhino's "move freely".
- **Re-host** (`REHOST`, **Host on…**): pick a plane (or a face: its plane); drafts and solids lying on it within 1 mm and 0.1°
  are moved onto it (their x, y taken again in its frame). Off the plane: refused, naming the distance, or with `Project`, projected
  onto it (a sketch's points along the plane's normal; a solid moved along it).
- **Elements** keep docs/plan-hosting.md's host system and `element.lockTo`: Lock is their re-host, Unlock their dissociate; the
  Properties row reads the same (*Hosted on*, *Let go*, *Host on…*), so benlungu's hybrid works for drafts, solids and elements
  alike. A wall drawn on a sloped plane is not part of this plan.
- Every command one undo step; GlobalIds kept (drafts, solids and planes are updated in place).

### 4.4 3D commands from the same lines (decision 3803)

- **Extrude, Revolve, Sweep, Loft, Push/pull, the booleans** take what the 2D commands drew, in every place, with the same
  prompts: a closed shape or a region (`studio.regionAt`, decision 3221) or lines meeting end to end (`Sketches.Closed`), then a
  depth typed or dragged; Revolve an axis line; Sweep a path; Loft profiles in order.
- **The place decides what is made**, never the user's choice of tool: in the model the result is a Studio solid (`studio.extrude`
  …); inside the Parts editor it is a body of the part (`studio.addPartBody` with the same `op`, `mode` from a `New | Join | Cut`
  keyword, default New; the sketch drawn on the part's board). One word, one prompt, two stores, chosen by the edit scope.
- **Sweep along picked edges** (benlungu): SWEEP's path may be a chain of edges of any element, picked in 3D (as Follow Me does,
  decision 376), and the sweep keeps a reference to them (`pathRef: [{id, a, b}]`, the edges found again geometrically after each
  build), so the sweep follows the object it runs along; `Copy` at the prompt (or Dissociate later) takes the path as a 3D
  polyline of its own instead. A reference lost keeps the last path, with a Problem.
- **Booleans** keep their two worlds: on a 2D view, `UNION`/`SUBTRACT`/`INTERSECT` of drafted regions (decision 1194); in 3D the
  live booleans of Studio (`studio.union` …). The Rhino words (`BooleanUnion` …) start the one that fits the selection.
- **Native elements from lines** stay Convert to… (`drafting.convert`): the layer's lines become walls, floors, beams by their
  module's rules. Extrude never makes an IfcWall's native wall; its class word (`WALL`) keeps making a Studio solid exported as
  IfcWall, as today, and **BIM it** (decision 1193) stays the way to native.

Moving a solid's own edges and vertices (MOVE with a sub-selection, MOVEEDGE and MOVEVERTEX, Rhino's MoveEdge) is planned in `docs/plan-studio-move-edges.md` (forum topic 601, decisions 4427–4438, proposed).

### 4.5 Constraints, EQ, locks and roles where the sketch supports them (decision 3804)

- **One set of tools.** The constraint and dimension tools (Studio's Constraints group, `CDIM` …) appear on the shared sketch bar
  and on the Draft tab too, so a constraint is added the same way on a plan's drafts, a face sketch, an outline's board and a part's
  sketch. What each place keeps:

  | Where | Constraints | Driving dimensions | Formulas | EQ | Lock |
  |---|---|---|---|---|---|
  | A plan's, section's, elevation's drafts; a reference plane's | kept (`LapinSketch` per view, C0) | yes | numbers only (no parameters) | a constraint (`equal` on a string's segments) | `fix` |
  | A face sketch in 3D | kept (its plane's `LapinSketch`) | yes | numbers only | as above | `fix` |
  | A part's sketch | kept in the definition | yes | the part's parameters (`Expr`) | as above | `fix` |
  | Outline, stair, wall profile boards | working aids while drawing, dropped at Finish (as now) | yes | no | yes | yes |
  | Symbol, title block, profile, window boards | working aids, dropped at Finish | yes | no | no | no |
  | Elements | — (docs/plan-hosting.md, docs/plan-dimension-chains.md) | temporary dimensions | — | EQ on a dimension string (3715, later kept by H2) | `element.lockTo`, pins |

- **A drafted dimension may drive.** A Draft dimension (`DIMALIGNED`, `DIMLINEAR`) whose ends lie on a sketch's shapes gets
  **Make driving** (right-click): it becomes a `distance` constraint with that value, its place kept; **Make driven** turns it back
  into a measuring dimension. A dimension on an element stays the element's (temporary dimensions, plan-hosting).
- **EQ** on a sketch's dimension string is an `equal` constraint on its segments (kept, solved), beside today's EQ on elements
  (3715, a one-off move until docs/plan-hosting.md H2 keeps it).
- **Roles** (`ROLES`) are chosen on the shared bar for what is drawn next and in Properties for what is selected (as today), named
  in the user's words: Construction, Profile, Hole, Path, Rail, Axis, End profile, Boundary, Riser. Construction lines are never
  printed and never closed into a profile.
- **Recorded while drawing** (coincident, horizontal… from the inference) only where constraints are kept, and only with
  **Record constraints** on (a switch on the bar, default on in a part's sketch and on boards, off in plain Draft so a CAD
  drawing does not fill with constraints). Strict constraints never block a move of a whole sketch: Move, Rotate and Mirror carry
  the constraints (as `SketchConstraints.Place` already does); a drag that would break one is solved, and when it cannot be,
  **Drag free** (Alt held) drops the constraints in the way and says which (benlungu's "not rigid while iterating").

### 4.6 Select and save as part, and back (decision 3805)

- **`SAVEPART`** (Rhino's `Block`; Studio → Parts → **Save as part**; the right-click menu with a selection): the selection made in
  place becomes a part, its definition built from:
  - each Studio solid → a body: its operation (`extrude`, `revolve`, `sweep`, `loft`) and options, its sketch copied into a part
    sketch in the part's frame with its constraints (dimension values kept as numbers; a dimension named `W = 1200` makes the
    parameter, as the Parts editor does), its steps (`features`) as part features, its live booleans as `mode: join | cut`
    (`of` the target's body); a primitive → a body of its sketch (a box an extruded rectangle, a cylinder an extruded circle, a
    sphere a revolved half circle…); a solid of operation `body` (a mesh), SubD (decision 1104 brings SubD into parts) kept as such;
  - closed drafts with the role Profile or Hole → bodies and holes as *Part from sketch* does now (`Parts.FromSketch`);
  - native elements → members (decision 633, `studio.addPartMembers`);
  - the part's origin: a point picked (default: the selection's lowest corner at its storey's level); its axes the active work
    plane's (or the world's).
- Asks only for a name and the IFC class (the first solid's), then **replaces the selection by one placed part** (`Keep the
  originals` to leave them). One undo step. Refused, naming the element, when something cannot be a part (an element on another
  storey, a door without its wall).
- **GlobalIds**: the placed part takes the first solid's GlobalId when one solid is converted (it is the same object to the user);
  members keep theirs (633); the other solids are gone, as shapes merged by Add (1194) are.
- **Back**: *Edit part* in place already exists (the Parts editor on a placed part, the model dimmed: docs/plan-parts-editor.md);
  **`EXPLODEPART`** (Explode on a placed part) gives plain Studio solids, their sketches on reference planes where the part puts
  them, and its members as plain elements (`studio.removePartMembers`), the part type left in the project. One undo step.
- *Part from sketch* and *Add to part* stay (scripts and habits); on the ribbon they move under Save as part's pulldown.

### 4.7 Draft, Studio and the Parts editor become places of one layer (decision 3806)

- **Draft** (tab): 2D drawing and annotation on views and sheets: the drawing commands, dimensions, texts, hatches, Convert to….
  Its Draw group is the vocabulary's 2D half. Unchanged except the Constraints group (§4.5) and Save as part.
- **Studio** (tab): the same Draw group (the same buttons, the same ids as Draft's: Line, Polyline, Rectangle, Circle, Arc,
  Offset, Trim, Extend, Fillet) plus **Work plane** (CPLANE and its options as a pulldown, Look at plane, Purge unused planes),
  **Solids**, **Modify**, **Boolean**, **Parts** (Save as part, Parts editor, Place part, Parts…). The Sketch group's eight buttons
  become the Draw group and the Work plane group; the direct/CAD split disappears from the ribbon (Direct input is a switch).
- **The Parts editor** keeps its bar (name, size, Show model, Save to library, Finish) and its browser and parameters; its tool row
  is the same Draw, Work plane, Solids and Modify groups, so drawing a part feels like drawing in the model, and what it makes is
  stored in the part (§4.4).
- **One mode chip** says where the user is: *Model · Work plane: Ground floor (auto)*, *Part: Chair 450 · Work plane: xz + 120*,
  *Sketch: Floor 3 outline*. Enter, Esc and undo follow the canvas's rules (docs/plan-sketch-canvas.md §2.2–2.3), unchanged.
- **Interface strings** (the new words, keywords, the chip, Dissociate, Host on…, Save as part, Purge unused planes, Record
  constraints, Direct input, Drag free) go into every language of `ui/src/i18n` (21 files today).

### 4.8 What the catalogue, Python, MCP and graphs gain (decision 3807)

- **The vocabulary as data.** `scripts/command-catalogue.mjs` also writes the typed commands (`words`: the command, its aliases,
  where it runs, its prompts and keywords, the engine commands it ends in) into `catalogue.json`, served as `session.catalogue`;
  `node scripts/command-catalogue.mjs --check` covers it. The guide's Commands page and the suggester read the same table.
- **New engine commands**, each one undo step, each checked against `EngineDispatcher.AllowedRemote` (all allowed to a guest
  editor, as drawing is): `view.hostPlane {id, host: {id, face} | null}`, `studio.dissociate {ids}`, `studio.rehost {ids, planeId,
  project?}`, `studio.partFromSelection {ids, name, ifcClass?, origin?, axes?, keep?}`, `studio.explodePart {id}`,
  `view.purgePlanes {ids}`; queries `view.planeAt {point, normal?}` (the auto plane a point would take) and `view.unusedPlanes`;
  `studio.sweep` gains `pathRef`.
- **Python** (`lapinbim`): `Plane.at(face)`, `plane.host(face)`, `drafts.dissociate()`, `Part.from_selection(…)`,
  `part.explode()`, and the typed words as `lapin.cmd("LINE", "0,0", "@3,0", "")` for users who think in commands; the recorder
  records the engine calls as now.
- **MCP**: the vocabulary listed as one resource, so a model can say "draw a 3 × 2 rectangle on the face of that wall and extrude
  it 200" in the same words a user types (docs/plan-mcp-small-models.md's command graph gains the words).
- **Visual graphs**: nodes for Work plane (face, three points, offset), Save as part and Explode come from the catalogue as every
  command node does.

### 4.9 IFC, large models, upgrades and stages (decision 3808)

- **IFC.** Nothing new is exported. Drafts stay `IfcAnnotation`; Studio solids and parts are written as today (bodies, the part's
  type with an `IfcRepresentationMap` and its placed parts as `IfcMappedItem`, the recipe in `Lapin_Intent`, never a `Pset_`
  name). A plane's host and a sweep's `pathRef` are Lapin's design intent and ride in `Lapin_Intent` of the solid they shape; the
  reference planes themselves are not IFC objects (as now). An import reproduces the file: nothing of this is added to imported
  elements.
- **Large models.** No new element kind. A hosted plane follows its host through a reverse index (planes by host id, built once
  per command), never a scan of every plane per element; the auto plane's face under the cursor uses the 3D view's existing
  pick (one ray, throttled to the frame) and asks `studio.faceAt` only when the face changes. `pnpm perf:guard` before U2 and U4.
- **Upgrades.** None needed: new attributes are optional (absent `host` is a free plane, absent `pathRef` a copied path), tool ids
  stay, saved interfaces keep working. The duplicated planes of Pick a face are cleaned by the user (Purge), never automatically.
- **Curves.** Arcs, circles and bulges stay exact in drafts, sketches and part sketches; chords only where drawn or built, by
  `Lapin.Geometry/Chords` (the one rule).
- **User-configurable.** The vocabulary's aliases are the user's too (decision 473's own aliases, now listed beside Lapin's in the
  Commands page, exportable with the shortcuts); a user's word for a command never removes Lapin's.

## 5. Interface, step by step

**Drawing in 3D (U1–U3).** Studio → Line (or `L`, `LINE`, `Line`, `KL`): the chip says *Work plane: auto*. The cursor passes over a
wall's face: the face lights, the chip says *Wall 12, right face*. First click: the plane is that face's (made or found). The
cursor shows the CAD snap and, with Direct input on, the inference (red/green axes in the plane); `3` Enter draws 3 m along the
cursor; `C` closes. The closed loop gets the push/pull arrow; `0.2` Enter makes a 200 mm solid. Esc with no command: the plane goes
back to auto.

**A named plane (U2, U4).** `CPLANE` → `Face` on a wall → the plane is named *Wall 12 right face* and hosted by it. Drawing
on it, then moving the wall 1 m: the sketch and its solid move with it. Selecting the solid, Properties → Hosted on: *Wall 12 right
face* → **Let go**: the next move of the wall leaves it. **Host on…** a slab's top: refused (3.2 m off), or `Project`.

**Saving as a part (U7).** Select two solids and a drafted hole, `SAVEPART`, name *Bracket*, origin picked at a corner: one placed
part stands where they were. Tab: the Parts editor, the same Draw and Solids buttons; Finish. `EXPLODEPART` gives the solids back.

## 6. User guide and scenes

- New page **Commands and work planes** (`docs/user/commands.md`, `docs/user/ro/commands.md`): the vocabulary table generated from
  the catalogue, typed input, the auto and named work planes, hosted and free, Direct input. Scene `commands-work-plane`: a line on
  a wall's face by the auto plane, a named plane moved and its sketch following, Let go.
- Updated: `drafting.md` (Rhino words, Constraints group on Draft, Make driving), `studio.md` (the Draw and Work plane groups,
  Direct input, Sweep along edges), `studio-parts.md` (Save as part, Explode part, the same tools in the editor),
  `sketch-constraints.md` (where each place keeps constraints, Record constraints, Drag free), each in Romanian too. Scenes
  `studio`, `studio-part`, `sketch-constraints` retaken; new `save-as-part`.
- A scene that drives a button removed from the ribbon fails (the guide's rule), so each stage updates its scenes in the same
  commit.

## 7. Tests

- UI (vitest): `vocabulary.test.ts` (every word, Rhino and AutoCAD, starts its command; a clash keeps the older meaning; the old
  tool ids start the same command), `autoPlane.test.ts` (the first point's face chooses the plane; Shift keeps the last; the level
  in empty space; Esc returns to auto), `direct.test.ts` extended (Direct input on and off give the same drafts for the same clicks).
- Engine (xUnit): `PlaneHostTests` (a plane on a wall's face follows a move, a turn and a thickness change; a face lost keeps the
  plane with a Problem; one undo step), `DissociateTests` (let go, the plane moved, the drafts stay; re-host within 1 mm; refused
  3.2 m off; projected), `SweepPathRefTests` (a sweep along a slab's edges follows the slab's outline change), `PartFromSelectionTests`
  (an extrusion with a fillet step and a subtracted cylinder becomes a part of two bodies, join and cut, with the same volume
  within 1 mm³; a wall and its window become members; the GlobalId kept; explode gives the same volumes back; undo),
  `PurgePlanesTests` (a plane with drafts, a host or a lock is never listed).

## 8. Stages

Smallest useful first; each on its own branch, merged when its tests (and `pnpm perf:guard` where marked) pass.

- **U1. One vocabulary.** Rhino words as aliases; the Studio Sketch buttons and their shortcuts start the same commands as
  Draft's in every view; the suggester shows a command's other words; `HELP <word>`; the Commands guide page from the table; the
  vocabulary in the catalogue. Interface only. Answers darlie's command line.
- **U2. The auto work plane and CPLANE.** The first point's face chooses the plane for every drawing command in 3D; Draft3D's
  Pick a face through `studio.onFace` (no new planes per click); `CPLANE` with its options; one chip; `view.planeAt`; Purge
  unused planes; `ElevationPlaneNow` everywhere. `perf:guard`. Answers darlie's work planes.
- **U3. Direct input as a style.** SketchUp's inference and typed value as a switch over the same commands; the push/pull arrow
  after a closed shape in 3D; the Studio ribbon's Draw and Work plane groups. The direct tools' code becomes the style's.
- **U4. Hosted and free.** Planes hosted by faces, following their element; Dissociate, Re-host, Project; the Properties row for
  drafts, solids, planes and (through `element.lockTo`) elements. `perf:guard`. Answers benlungu.
- **U5. 3D commands everywhere.** Extrude, Revolve, Sweep, Loft with the same prompts in the model and the Parts editor (bodies
  with New/Join/Cut there); Sweep along picked edges with `pathRef` or a copy.
- **U6. Constraints where supported.** The Constraints group on Draft and on the shared bar; Make driving / driven; EQ as an
  `equal` constraint in sketches; Record constraints; Drag free.
- **U7. Save as part and Explode part.** `studio.partFromSelection`, `studio.explodePart`, the dialog, the guide page and scene.
  Answers darlie's "select all and save it as a part".
- **U8 (later).** A rollback bar in the Parts editor shared with Studio solids' steps; Rotate3D and Scale1D; Rhino's `Project`
  and `Pull` of curves onto faces; history-driven graphs (a graph node per command run, as Rhino's history).

Models (CLAUDE.md): every engine stage (U2's queries, U4, U5, U7) on Opus; the interface, the guide, scenes and translations on
Sonnet; inventories (which tools start which command, which scenes press the Sketch buttons) on Haiku.

## 9. Answer to the forum (after U1, again after U2 and U4)

After U1: the command words the three places share, with Rhino's names. After U2: the auto work plane and CPLANE. After U4: the
hosted/free choice, for benlungu. Drafted for Ionuț's approval, in English.

## 10. Questions for Ionuț: answered 17.12.2026

Ionuț approved **every proposed answer** (the first option of each, marked "proposed") on 17.12.2026 and asked to start U1. Each question below keeps its text; the answer is the proposed one.

1. **Rhino's words**: added as aliases beside AutoCAD's (proposed), or a switchable "Rhino set" of words as the SketchUp keys are?
2. **Direct input** in 3D: on by default (proposed: SketchUp users arrive in 3D), or off so 3D behaves as plans do?
3. **The auto plane**: the face under the first point (proposed), or under the cursor at each point (SketchUp's, which can climb
   faces mid-line)?
4. **Face planes hosted by default** (proposed: a sketch on a wall's face moves with the wall), or free unless the user hosts them?
5. **Dissociate**: drafts and solids move to an unlisted free plane (proposed), or to a listed plane the user can name?
6. **Purge unused planes**: the user's choice only (proposed), or also offered once when a project with many of Pick a face's
   planes opens?
7. **Save as part's origin and axes**: a picked point and the active work plane (proposed), or always the world's axes at the
   selection's lowest corner?
8. **One Draw group on both tabs** (proposed), or should Studio keep only 3D buttons and send drawing to the Draft tab?
9. **Record constraints in plain Draft**: off by default (proposed), or on as in sketches?
10. **Sweep along picked edges**: live by default (proposed, Revit's), or a copy by default (Rhino's), the other a keyword?
11. **Visual graphs**: should a command typed on the command line be recordable as a graph node (Rhino's history), or stay in
    Python's recorder only?

**The answers, as taken:** (1) Rhino's words are aliases beside AutoCAD's, not a switchable set. (2) Direct input in 3D is on by default. (3) The auto plane is the face under the command's first point. (4) Face planes are hosted by default. (5) Dissociate moves drafts and solids to an unlisted free plane. (6) Purge unused planes is the user's choice only. (7) Save as part takes a picked origin and the active work plane's axes. (8) One Draw group on both tabs. (9) Record constraints is off by default in plain Draft. (10) Sweep along picked edges is live by default, a copy by keyword. (11) A command typed on the command line is not recordable as a graph node (Python's recorder only) until asked.

## 11. U1 as built (17.12.2026, decision 3813)

- The table is `ui/src/viewport/cad/vocabulary.json` (29 commands), read by `vocabulary.ts`; `findCommand` resolves a Rhino word after a command's own names; the suggestions list the Rhino words; `HELP`, `HELP <word>`, `? <word>`.
- Studio's Sketch buttons start the same commands as Draft's in the view in front; in 3D with no work plane the four direct tools still draw SketchUp's way until U3 makes Direct input a switch. A Polyline button was added.
- The boolean words take Studio's solids when they are selected, else drafted shapes.
- `scripts/command-catalogue.mjs` writes the table as `words` into `catalogue.json`; **serving it in `session.catalogue` is a one-line engine change (`CommandCatalogue.cs`), left for the next engine stage.**
- Guide: `docs/user/commands.md` (and `ro/`), table generated from the same JSON; scene `commands`.
- CPlane, Block (Save as part) and Dissociate are not words yet: their commands come with U2, U7 and U4.

## 12. U2 as built (17.12.2026, decisions 3822, 3823)

- **One rule for a face's plane.** `RefPlanes.Find` (a reference plane lying in that plane, facing its way) and `RefPlanes.OnFacePlane` (found, else made, named *<element>, <side> face* and marked `onFace`) moved from Studio into the platform; `studio.onFace` uses them, and `view.create {kind: plane, reuse: true}` answers an equal plane (`{id, name, reused: true}`, no undo step) for every way of making one (a face, three points, a view's plane with an offset, a point and a normal). A pick on an element's named face takes the face's own normal and is put on its plane (`Views.OnNamedFace`), so a mesh's rounding gives the same plane. Without `reuse`, `view.create` makes a plane each time, as scripts expect.
- **`Views.PlaneNow`**: `PlaneOf`, and an elevation's plane where it is drawn even before it is fixed (`ElevationPlaneNow`); `view.create {fromView}` reads it, so CPLANE View or Elevation on an unfixed elevation works without fixing it.
- **Queries and a command** (`WorkPlanes.cs`): `view.planeAt {point, normal?, elementId?, storeyId?}` (the plane a first point would take: the face's, existing or to be made, else the storey's level), `view.unusedPlanes` (reference planes no field of any entity or relation names: nothing drawn on, locked to, hosted on, or placed on a sheet), `view.purgePlanes {ids}` (the unused ones among them removed through `element.delete`, one undo step; those in use kept and said; refused when all are in use). Guests who edit may run it (every `doc.execute` command is theirs).
- **The auto plane** (`ui/src/viewport/autoPlane.ts`, Draft3D.tsx): a command's first point (a point step with no base) with no named plane and none chosen takes the flat face under it (`studio.faceAt`, else `core.faceAt`'s named face; a curved face or an edge: the level), its plane made or found by `view.create {reuse}`, set as the work plane with `auto: true`, and the point fed on it once the command line's host is that plane. Shift keeps the previous plane. It stays for the commands after it until Esc with no command. While the command waits for its first point, the chip names the face's plane under the cursor (`view.planeAt`, asked only when the face under the cursor changes, one raycast per frame).
- **CPLANE / WP / CPlane** (`ui/src/viewport/cplane.ts`, word in `vocabulary.json`): Face, 3Point (clicks on the model in 3D, a new `Step.model` input), View (3D: square to the camera through its target; 2D: the view's own plane), Elevation (North/South/East/West), Offset (from the plane drawn on now), World (Top: the storey's level; Front, Right: through the origin, named so), Named (by name or number), Previous, Auto (Enter). In 3D the plane becomes the named work plane (`cplane: true`, kept until ×); in a 2D view the plane made is opened, as REFPLANE does.
- **One chip** in 3D (`data-workplane` auto | named | sketch): *Work plane: <name> · Auto | Named | Sketch*, with Pick a face (now naming the face's plane, found again), Finish sketch for a Studio sketch, Look at plane, Open in 2D, and × (let go). Studio's own sketch bar stays for its Sketch on face and Sketch on plane boards; the auto and CPLANE planes are not boards, and a move in 3D stays the 3D move while one is active (`sketchPlaneOpen`).
- Studio's **Plane on face** and **Plane by 3 points** pass `reuse`; Studio → Work planes gains **Work plane (CPLANE)** and **Purge unused planes**, also in Manage → Settings (a dialog with a tick per plane, the plane drawn on now and the view in front left unticked).
- `session.catalogue` serves the vocabulary (`words`) from the embedded `catalogue.json` (decision 3823; the engine change U1 left).
- No upgrade: nothing stored changes shape (an `onFace` field was already Studio's). The planes Pick a face duplicated before stay until the user purges them.

## 13. U3 as built (18.12.2026, decision 3880)

Interface only; no engine change.

- **The switch.** `Display.directInput3d` (default on) and `directInput2d` (default off), kept per computer (`app/display.ts`, §10 answer 2). **Studio → Draw → Direct input** (`studio.directInput`, lit as the view in front has it) and a button on the 3D work-plane chip and on the direct tools' chip (`sketch/DirectInputSwitch.tsx`, `data-directinput="switch"`); turning it off lets a direct tool in hand go.
- **One word, one behaviour.** `sketch/directInput.ts` decides on the word: with the switch on in the 3D view, LINE, RECTANGLE, CIRCLE and OFFSET (typed as any alias or Rhino word, from either tab, by the Studio buttons, by KL/KR/KC/KO or SketchUp's one-letter keys, repeated by Enter) start the direct tool of that word (`setRouteHook` in `cad/session.ts`, called by `runCommand`); off, or in a 2D view, they are the CAD command. Studio's four buttons (`studio.sketch.line|rect|circle|offset`, shortcuts unchanged) now only start the command of their word. The direct tools' code (`sketch/direct.ts`, `inference.ts`, `vcb.ts`, `Sketch3D.tsx`) is unchanged: it is the style. One snapping system runs at a time: the inference with the switch on, the CAD aim with it off.
- **A named plane.** With a plane named as the work plane (CPLANE, Pick a face, a reference plane selected) and the switch on, the direct tool draws on it (`DirectState.fixed`, `DirectPlane.viewId`: shapes drafted on the plane's view, a closed one given the push/pull arrow through `studio.extrude`), the face under the cursor not looked for and ↓/↑/Shift's plane lock off. Offset takes a face, so on a named plane OFFSET is the CAD command. While a sketch board is open (Sketch on face, a part's, an outline's sketch) the four words stay the CAD commands, whatever the switch says: they record its constraints.
- **Two typed grammars, one rule.** The command line's grammar is unchanged: `x,y` a point, `@dx,dy` relative, `d<a` absolute polar, `#` absolute. With the switch on (`setTypedHook` in `submit`), the value box's grammar is read first where it differs, and only at a step with a base: `1200,600` after a rectangle's first corner is its width and height toward the cursor (the direct tool's `typed`), `1200<30` after a line's last point is the next point at that length and angle from it, `r300` a circle's radius. A text starting `@` or `#` is always the command line's; a plain length and the keywords are the same in both. The 3D direct tool reads only its own grammar (as before).
- **The ribbon.** Studio's Sketch group became **Draw** (Line, Rectangle, Circle, Arcs, Offset; Direct input, Polyline, Sketch edits) and **Work plane** (Sketch on face, Sketch on plane, Finish sketch, Look at plane, Work planes, On face), every tool keeping its id and letters.
- Strings in all 19 languages; guide: `commands.md` (Direct input, the two grammars as a table, a picture), `studio.md` (and `ro/`); scene `commands` switches it off for the auto-plane CAD part and on again for a typed rectangle ending in the arrow.

## 14. U4 as built (18.12.2026, decision 3901)

- **The host.** A reference plane may keep `host` (`PlaneHosts`, platform): `{id, face, label, frame}` for an element's named face (`ElementFaces`: a wall's Face.Left/Right, Top, End.Start/End; a slab's, a beam's…), found again by its role, the plane kept in the face's own frame (its first corner; x level along it, or along its first side on a level face; its normal), the frame stored with the host and taken again after each follow; `{id, normal, offset}` for any other flat face of the body (a Studio solid's, a mesh's). A plane made on a face by `view.create {reuse}` (the auto work plane, CPLANE Face, Pick a face) or by `RefPlanes.OnFacePlane` (`studio.onFace`: Sketch on face, draw on face) is hosted (§10 answer 4; `host: false` keeps it free). A plane picked on one element's face never takes a plane hosted by another element lying in the same plane (two walls in line): a plane hosted by that element first, else a free one there.
- **Following.** After every command (`ICommandFollowUp`), in its undo step, the planes hosted by what it touched (the host's entity, a relation it is in, its type's or its storey's change) are placed again through an index of planes by host built once per command: a named face's plane mapped from the stored frame to the face's frame now (a move, a turn, a thicker type carry it exactly); a flat face's plane put back on the nearest flat face facing its way, at its offset (a solid made deeper lifts the plane on its top), element.transform carrying it by the move or turn first (`ITransformFollowers`). No element build reads a plane. A solid sketched on a plane whose host the same move carries keeps its own placement (it moves once). A face that cannot be found leaves the plane where it was, marked `hostLost`, named in the result (`planesLost`); the Studio solids on it add a diagnostic. `view.movePlane` keeps the host (a flat face's offset grows by the move along its normal; turned off its direction, it is let go).
- **Commands**, one undo step each, ids kept, open to a guest who edits: `view.hostPlane {id, host: {id, point, normal} | {id, face} | null, project?}` (a plane on a face within 1 mm and 0.1°, else refused with the distance, or put onto it with `project`; `null` lets it go); `studio.dissociate {ids}` (drafts and solids on a reference plane onto a free plane of their own at the same place, `free: true`, named *<plane>, let go*, one per plane let go together; a solid takes its whole sketch, a shape of a solid's sketch takes the solid's; planes lose their host; linked elements are unlinked; a plan's, a section's or an elevation's drawing is refused: it is that view's own); `studio.rehost {ids, planeId | face: {id, point, normal}, project?}` (onto a plane, or a face's plane found or made and hosted; facing the same way within 0.1°, lying on it within 1 mm, else refused or with `project` moved along its normal; a sketch is never turned; a free plane left empty goes). The sketch's constraints among the shapes moved go with them; one tying a moved shape to one that stays is dropped and said, and so are those measured in the old plane's axes when the shapes' x, y change.
- **Interface.** DISSOCIATE (Rhino style: LetGo) and REHOST (HostOn; a face clicked in 3D or a plane by name or number, `P` toggles Project) in `vocabulary.json` and `viewport/hosting.ts`; Properties → **Hosted on** (`modules/studio/HostedSection.tsx`) for drafted shapes, Studio solids, planes and linked elements, with **Let go** and **Host on…** (an element's Host on stays its Linked to row). Free planes are unlisted: the browser, the Linked to lists, CPLANE Named, the 3D view's planes. 9 strings in 19 languages.
- **Purge unused planes** never lists a hosted plane (§7): Let go first.
- **No upgrade.** Planes made before (U2's face planes too) have no host and stay free until hosted; what was drawn on a plane follows it as before.
- **Left:** chains (a plane on a solid sketched on another hosted plane does not follow the outer host), a storey moved under a host only when the storey entity changes, a hosted mark in the work-plane chip, Python's `plane.host`/`drafts.dissociate`.

## 15. U5 as built (18.12.2026, decision 3917)

- **One word, two stores.** `studio.extrude`, `studio.revolve`, `studio.sweep` and `studio.loft` decide by the place (`StudioModule.InPart.cs`): a profile drafted on a part's sketch board (`partSketchOf`), or a command naming `partId` and `sketchId`, makes a body of the part through `studio.addPartBody` with the same operation and numbers, `mode` New, Join, Cut or Intersect (default New), `of`, holes from inner outlines (`auto`, as a model extrusion's inner outlines are holes); any other profile makes a Studio solid exactly as before. On a board the sketch is written back first (`studio.finishPartSketch`, the shapes keeping their ids), the profile's, the axis's and the path's drafts mapped to the shapes they became, and the board closed; both are one undo step, which brings the board back with its lines. A revolution turns about a line of the sketch or its own `u`/`v` axis; a sweep runs along a line of the same sketch or another sketch of the part (`pathSketchId`, `pathShape`, `pathMore`); a loft goes through the part's other sketches (`profileSketchIds`). The volumes are the same either way (tests: extrusion with a hole 0.184 m³, revolution, half revolution, frustum loft 0.5833 m³).
- **Intersect** is a fourth body mode (`PartBodies.Intersect`, Inventor's): only what the body shares with the one before it (or `of`) is left of that one; the Parts editor's form offers it (*Intersect with*).
- **Booleans on bodies.** `studio.boolean` with the target and tools given as bodies of a part (`partId#part:Name`, the selection the Parts editor gives a body clicked in 3D) makes each tool a Cut (subtract), Join (union) or Intersect of the target, which must come before it (else refused, said); the same volumes as the live booleans between two Studio solids (0.9375, 1.1875, 0.0625 m³ for a 1 m cube and a 0.5 m one over its corner). UNION, SUBTRACT, INTERSECT and Rhino's Boolean words in the Parts editor take the bodies selected (the first the target), or one body and the one before it.
- **Sweep along picked edges** (`StudioModule.EdgePaths.cs`): `studio.sweep {profileId, pathRef: [{id, a, b} | {id, point, normal}], copy?, upright?}` makes a Follow Me solid (the profile swept from where it stands) keeping `pathRef: [{id, a, b, faces}]`: each edge's element, its ends as last found and the normals of the two faces it lies between; the edges must join end to end. After every command that changes one of those elements (its entity, its type, its storey; an `ICommandFollowUp` with an index of sweeps by element, built once per command) the edges are found again on its body as built now (`FindAgain`: the same direction, faces facing the same ways, the nearest), in the same undo step; element.transform carries the ends exactly first (`ITransformFollowers`). The build reads only the sweep's own fields, never another element's body. The profile follows the path: the sweep keeps the path's start and first direction when made (`pathStart`, `pathDir`, and `pathReversed` so an open path runs from the end its profile stood at), and the profile is carried by the start's move and the change of its heading about the vertical, so a lengthened, moved, raised, turned or taller slab or wall carries the nosing or coping with it. A lost edge (its element deleted) keeps the last path, marked `pathLost`, with a Problem. `copy` (Rhino's way, the keyword) is the same sweep let go at once: a 3D path of its own made from the edges, which nothing moves; **Let go** (`studio.dissociate`) does the same to a live sweep later (`paths` in its result). Query `studio.edgeAt {id, point, normal}` names the edge a click takes (the command line says it, with its length).
- **Interface** (`modules/studio/solidPlace.ts`, `partSolidCommands.ts`): in the Parts editor EXTRUDE, REVOLVE, SWEEP and LOFT (any word, Rhino's too, from the ribbon or typed) ask for the profile on the part's open sketch, or with none open for one of the part's sketches by a keyword made of its id (`S1`, `BASE`), with `NEW`, `J`/`JOIN`, `CUT`, `INT`/`INTERSECT` at every prompt; REVOLVE takes `U`/`V`, SWEEP another sketch by its keyword, LOFT the other sketches in order then Enter or Smooth. In the model SWEEP's path prompt gains **Edges** (`E`): clicks on the faces of elements in 3D (a `model` step), each named with its length, `U` takes one back, Enter ends, then the profile with **Copy** (`C`). The Parts editor's tool forms are unchanged (formulas stay there). `vocabulary.json` says where the four run and their new prompts. 10 strings in 19 languages.
- **IFC, upgrades, large models.** `pathRef` and the anchor ride in `Lapin_Intent` with the solid's other fields; nothing new is exported. No upgrade: every field is optional (absent `pathRef` is a Follow Me of before), and solids and part bodies made before build as they did (the existing suites pass unchanged). No new element kind; `pnpm perf:guard` passes.
- **Left:** a sweep along edges of a part's own bodies inside the Parts editor (its path is a sketch there), the planar SWEEP's Place, Rail and End profile in the Parts editor, a lit preview of the edges picked, chains (a sweep along the edges of another sweep that follows edges is not carried in the same step), the Parts editor's tool strip as the same Draw and Solids groups (§4.7).

## 16. U6 as built (19.12.2026, decision 3955)

- **One group.** The Constraints group (Geometric ▾, Dimensions ▾, Make driving, Make driven, EQ, Record constraints) is on the Draft tab and on Studio's, the same tool ids (`studio.constrain.*`, `studio.makeDriving`, `studio.makeDriven`, `studio.eq`, `studio.recordConstraints`); the constraints were already kept on any view's drafts (C0), so the table of §4.5 holds as written: views' and face sketches' drafts kept with numbers, a part's sketch with its parameters, boards as working aids.
- **Make driving / driven** (`SketchConstraints.Driving.cs`). `studio.makeDriving {id, value?, formula?}`: a drafted linear or aligned dimension of two points, both held on drafted points (`vertex` ends: a line's ends, a polyline's corners), becomes the sketch's `distance` (aligned), `distanceX` or `distanceY` (a horizontal or vertical one; another direction refused), at what it measures or the value given (its sign the measure's), drawn where it stood (`place.offset` from the dimension's `at`), solved in the same step; the annotation is removed and kept inside the constraint (`dimension: {id, name, predefinedType, attrs}`). On a driven sketch dimension it makes it driving at its measure. `studio.makeDriven {id}`: a constraint born of a Draft dimension gives it back (the same id, so the same GlobalId; its points where the shapes are now, its line at the constraint's place); any other dimension becomes a reference (`driving: false`). A string is refused (split it first); a dimension on an element stays the element's. Interface: the dimension menu's **Make driving**, the DRIVING and DRIVEN words (a pick, then a value or Enter), the overlay's **D** badge and **D** key on selected dimensions (a part's sketch through its own update).
- **EQ as a constraint.** `studio.dimensionEq {id, on}` on a drafted string whose every point holds on a drafted point: an `equal` constraint for each three points in a row, `[P, P, P]` with `dir` (the string's direction) and `eqOf` (the string), solved with the string's ends held as drag goals, and the string's `eq` set so it writes EQ; off removes them. The store's `equal` takes that pattern (and `dir` only there); the solver has `EqualSpacing` (u·(P1 + P3)/2 = u·P2, or |P2 − P1| = |P3 − P2| with no direction); `dir` turns and mirrors with a transform of its shapes, and a spacing with a direction is dropped when let go onto a plane in other axes. A string on elements keeps `drafting.setDimensionEq` (3715, a one-off move); the menu, the EQ button and the EQ word choose by what the string holds on; with no string selected EQ is the Equal tool.
- **Record constraints** (`viewport/cad/recordSwitch.ts`): read for the view drawn on. A sketch (a board, a view whose drafts build a solid, a view with constraints, drawing with a role) keeps `constrainWhileDrawing` (on); plain Draft has `recordConstraintsDraft` (off, §10 answer 9), so plain Draft with it off records exactly what it did before (nothing). The CNSTR switch, the group's button and the sketch bar's switch are the same.
- **Drag free** (Alt on a sketch point's grip): `studio.dragSketch {…, free: true}` and `studio.dragPreview {…, free: true}`. The drag goal held hard, the stored constraints the solver names as conflicting are dropped, a round at a time, until the point gets there (when it cannot name them, those of the dragged shape); the rest still hold. Dropped ones are listed (`dropped`, reason „Drag free”, the usual notice), the preview names them (`drops`, *Drag free drops: …*). One undo step brings them back.
- **Vocabulary**: CDIM, DRIVING, DRIVEN and EQ in `vocabulary.json` (Rhino keeps no sketch constraints: no Rhino words), in the catalogue's `words` and the Commands page. 22 strings in 19 languages.
- **No upgrade**: every new field is optional, plain Draft and Studio's and parts' sketches solve as before (the sketch, part and dimension suites pass unchanged).
- **Left:** a string of three points or more made driving segment by segment, EQ's constraints left behind when the string is deleted (they stay the sketch's), the Roles picker on the shared bar in the user's words (the command line's role list is there already), Drag free for whole-shape moves (only point grips take Alt), Python's `sketch.make_driving`.

## 17. U7 as built (19.12.2026, decision 3982)

- **Save as part** (`Lapin.Studio/StudioModule.SavePart.cs`): `studio.partFromSelection {ids, name?, ifcClass?, origin?: [x, y] | [x, y, z], rotation?, keep?, depth?}`, one undo step. Each Studio solid becomes a body in the order its booleans need (a target before its tools).
  - An extrusion or a revolution (not an Up to) has its profile, its holes and its axis copied into a sketch of the part (shapes `p1`, `p2`…) on the part plane its own lies on: `xy`, `xz` or `yz`, with the offset along it. A sketch on a sloping plane, or upright across the part's axes, has no such plane.
  - The depth keeps its sign along the part plane's normal; symmetric and taper are kept.
  - Constraints come when the sketch only moves. Those measured along its axes when it turns, and those from its origin (`fix`, a point's distanceX/Y), are left out and said.
  - A box or a cylinder becomes a rectangle or a circle sketch of its own.
  - Its steps become the part's steps `on` that body, their points and directions moved into the part's frame.
  - Every recipe is built once and kept only when it gives the solid's own volume (steps done, booleans not) within 1 mm³; once more without constraints; else the solid is a fixed body.
- **Fixed bodies** (`PartMesh.cs`): `{name, op: "mesh", mesh: {parts}}`, the triangles in the part's frame, in StoredBodies' format. A mesh, a sweep, a loft, Follow Me, a sphere, a cone or a solid on a sloping plane is kept so. It joins, cuts, intersects and takes steps like any body; no parameter moves it. Its volume comes back within a few parts in a million (a merged face that is not quite flat is two triangles again).
- **Booleans** among the chosen solids become `mode` Cut, Join or Intersect with `of` the target's body. A tool of two targets is one body per target. A void with no target chosen cuts everything before it. A boolean with anything not chosen is refused, naming both.
- **Drafts**: those a chosen solid is made from come with it. A closed one with the role Hole becomes a Cut through the chosen bodies along its plane's normal, a hair past each side. Any other closed one becomes a body pushed by `depth` (0.5 m), its inner outlines holes. An open one, or the sketch of a solid not chosen, is refused. Construction lines and view annotations are left where they are.
- **Elements** become members (`PartMembers.Add` after the part is placed: ids kept). A door, a window or an opening whose wall is chosen comes with it. `PartMembers.Refusal` names the rest. Everything stands on one storey.
- **Origin and axes**: the point given, else the selection's lowest corner (x, y) at its storey's level. `rotation` turns the part's x about the vertical. The placed part takes the first body's solid's GlobalId and the originals go, solids and their sketches, unless `keep`. The class is the one given, else the first solid's as it goes to IFC.
- `studio.savePartInfo {ids, …}` returns the name, class, storey, origin and what each item becomes (`body`, `cut`, `member`), or `{refused}`.
- **Explode part**: `studio.explodePart {id | ids}`, one undo step.
  - The members become plain elements where they stand (`PartMembers.Detach`); the definition is untouched.
  - Each extrusion or revolution body of a sketch (one piece, not mirrored) is drafted on a new reference plane where the part puts its sketch, *<part>, <sketch>*, one per sketch. It is made a Studio solid with the same numbers (`Create`).
  - Every other body becomes a body solid of its piece's triangles.
  - Cut becomes Subtract with the tool a void, Join becomes Union, Intersect becomes Intersection, on the solids of `of` (or, for a cut, every solid before it).
  - The part's steps go on the solids of their body, their anchors put where the values put them. The placed part's own steps go on all.
  - Cutter and driving bodies are left out and said. The first solid takes the placed part's GlobalId, and the part type stays.
- **Interface**:
  - SAVEPART (Rhino `Block`) asks "Specify the part's origin <lowest corner>" (a click, or Enter), then opens the **Save as part** dialog (`SavePartDialog.tsx`: name, IFC class, Keep the originals, the items and what each becomes, the refusal).
  - EXPLODEPART (Rhino `ExplodeBlock`) explodes the selected placed parts. EXPLODE/X does so too when only placed parts are selected (drafts unchanged).
  - Studio → Parts: **Save as part** is a pulldown (`studio.more.savePart`: Save as part, Part from sketch, Add to part; every old id works), plus **Explode part**.
  - The right-click menu offers both. 20 strings in 19 languages.
- **Guide**: `studio-parts.md` (and `ro/`) has a section "Save as part and Explode part"; `commands.md` lists the words. The scene `save-as-part` makes a bracket and saves it through the button and the dialog, then explodes it.
- **Catalogue**: the two commands and the query; no new `AllowedRemote` entry (every `doc.execute` command is an editing guest's).
- **No upgrade**: `mesh` bodies are new; parts and solids made before build as they did.
- **Left**:
  - the part's axes from the active work plane (the command takes `rotation`, the dialog does not pass it yet);
  - a depth field in the dialog;
  - a dimension named `W = …` made the part's parameter;
  - a mirrored placed part exploded into body solids only;
  - a sweep or a loft kept as its recipe (the part has the operations, but their paths and profiles lie on other views);
  - Python's `part.from_selection`.


## 18. Sweep along edges, made usable (forum topic 613, 23.12.2026; built: decisions 4448–4451, proposed: 4452–4454)

benlungu (topic 613) found SWEEP → Edges hard to use: no sign of the edge about to be picked or of those picked, the profile not pickable in 3D, and the solid often not made or made beside the edges when the profile was drawn in a 2D view. Paths are mostly not planar (roof edges, wall caps).

**Built.**

- **Feedback while picking edges (4448).** At *Click an edge of the path*, the edge the click would take is lit under the cursor, dashed in the preselection colour, as the engine finds it (`studio.edgeAt` on the face under the cursor, asked again only when the cursor moves on the face). Each edge picked is drawn strong in the selection colour and numbered, while the edges are picked and while the profile is picked (`modules/studio/edgePick3d.tsx`). Undo takes the last one off the drawing too; the drawing goes when the command ends. Follow Me's *Edges of the model* (Path3D's `edges`) draws its picked edges in the selection colour and the edge under the cursor dashed.
- **Profiles picked in 3D (4449).** A pick step marked `draftsIn3d` (SWEEP's path, profile, end profile and rail; REVOLVE's profile and axis) takes a drafted shape clicked in the 3D view on whatever plane it was drawn: a section's, a reference plane's, a plan's (`scene3d.lineworkAt`: the shapes' lines within 8 px on the screen, the nearest), lit under the cursor first. No work plane need be chosen before. Before, the click went to the work plane only, so a profile on another plane could be picked in a 2D view only.
- **The profile on its path (4450).** A Follow Me solid sweeps its profile from where it stands (decision 376): a profile drawn in a section across a wall, away from its end, made a sweep that started at the section; drawn elsewhere, it was made beside the edges; drawn in a plan along a level path, it was refused. A sweep along edges (and Follow Me with a sketch picked) whose profile does not stand at an end of the path now keeps `profileAt`: **slid** when the path's line runs through the profile (within its size), along the path to its start, its shape and place across the path as drawn; else **square**, placed square to the path at its start by its lower left corner (u across the path to its left, v up), as a library profile is. Worked out on every build, so a sweep that follows its element keeps its profile where it was put. **drawn** keeps the old behaviour; a profile standing at an end has none (as before). Keywords D, SL, SQ at the prompt; *Profile at the path's start* in Properties. Saved projects build as they did (absent: as drawn).
- **Library profiles and the profile's turn, mirror and move (4451).** SWEEP → Edges takes a ready-made profile: **PR** and a project profile's name (Manage → Profiles) or a steel section's (`IPE 200`), then Enter; `studio.sweep {profile: {profileId} | {section} | {catalog, params} | {rings}, pathRef}` makes a Follow Me solid of it that keeps and follows the edges (Copy and Let go as for a drafted one). Follow Me's bar already offered *From the profile library* with a Turn. A drafted or library profile placed at the start can be turned (**T**, `profileTurn`), mirrored (**MI**, `profileMirror`) and moved across and up (**AC**, **UP**, `profileShiftX`, `profileShiftY`); the same five are a Follow Me solid's properties.
- Tests: `SweepProfileAtTests` (slid from a section at x = 3: 0.12 m³ over 0–6 m, following the slab made 8 m long; square from a plane far off, then mirrored, moved up and turned; a plan's profile along a level edge made, not refused; one standing at the start unchanged, `drawn` kept, `slid` refused when the line misses it; a library profile along edges, following and copied; Follow Me with a sketch far off placed square); `solidPlace.test.ts` (the arguments). Scene `unified-solids`: the edge lit and picked, the profile clicked in 3D with no work plane set, and a coping drawn across the middle slid along the north edge.

**Proposed (not built).**

- **4452: the path drawn, not only picked.** SWEEP's first prompt gains **Draw**: a path drawn in 3D with Path3D's points (snapping to bodies' ends, middles, edges and faces, X/Y/Z locks, typed lengths; already Follow Me's *Drawn in 3D* and the 3D polyline K3), or on the work plane when one is named (a reference plane: Studio → Work planes). The drawn path is a 3D path (`LapinPath3D`), the sweep a Follow Me solid along it, the profile put on it by 4450.
- **4453: the profile drawn on the path.** At the profile prompt, **SKetch** makes a reference plane square to the path at its start (`view.create {kind: plane, point, normal}`, found again if made before), makes it the work plane and looks at it; the user draws the profile with Line, Rectangle, Circle; Finish sketch (Enter) comes back to SWEEP, which takes the closed shape drawn there. Needs the command line to hold SWEEP while the sketch's drawing commands run (a nested command), which it does not today.
- **4454: a preview of the profile on the path, and pick feedback as a rule.** Before the solid is made, the profile drawn as a ghost where it will stand at the path's start (built by the engine's own placement, `ProfileOnPath`), changing as T, MI, AC, UP and D/SL/SQ are typed; Enter makes it. And every pick step in 3D lights what it would take (an edge, a face, a shape, an element) and draws what it took, through one shared layer instead of each tool's own (Match properties, SUBTRACT, the edges here), as benlungu asks: "it should be very clear what the user is about to select and when something is selected".
