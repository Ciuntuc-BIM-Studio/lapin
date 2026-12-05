# CAD drafting: specification from the old Lapin

Read from the old app (`apps/viewer/src/drafting/`, `components/viewer/drafting/`) on 24.10.2026. Lapin-pro ports the behaviour, not the code.

The old app did not have:
- revision clouds, splines, ellipses, SCALE, STRETCH or CHAMFER;
- polar tracking (coded but not wired);
- general alignment guides (it had them only between grid axes).

Ortho and guide lines from points are new in lapin-pro.

## Entities

- A draft entity: `{id, viewId, layerId, shape, params}`, in the view's coordinates (m). Angles are in radians, counter-clockwise.
- **Shapes:**
  - `line {a,b}`, `polyline {pts, closed, bulges?}` (a rectangle is a closed polyline; `bulges`, one a vertex, bend sides into arcs, see *Polylines with arc sides* below), `circle {c,r}`, `arc {c,r,start,end}` (counter-clockwise);
  - `text {p,text,height,rotation}`, `leader {pts,text,height}`;
  - `dimension {aligned|linear, pts[≥2], refs?, at, dir?, texts?}`: a string of points on one dimension line, one object (a two-point dimension is a string of one segment; an older `a`, `b`, `refA`, `refB` still reads), `radial {diameter}`, `angular {c,a,b,at}`;
  - `level {p,value,ref?}`;
  - `hatch {loops, pattern, scale, angle, color}`.
- **Layer:** `{name, color, visible, locked, lineWeight (0.25), lineType: continuous|dashed[3,1.5]|dotted[0.3,1]|dashdot[4,1,0.3,1], group}`. The default layer is "0", colour #18181b.
  - Line type and line weight come from the layer.
- **Drawing order:** hatches, then geometry, then annotations.
- **Undo:** every edit is one undo step.

## Commands

| Group | Commands |
|---|---|
| Draw | `LINE L`, `PLINE PL`, `RECTANGLE REC`, `CIRCLE C`, `ARC A` |
| Modify (on a selection) | `ERASE E`, `MOVE M`, `COPY CO`, `ROTATE RO`, `MIRROR MI` |
| Edit | `OFFSET O`, `TRIM TR`, `EXTEND EX`, `FILLET F` |
| Annotate | `TEXT T`, `LEADER LE`, `DIMALIGNED DAL`, `DIMLINEAR DLI`, `DIMADD DAP`, `DIMRADIUS DRA`, `DIMDIAMETER DDI`, `DIMANGULAR DAN`, `LEVEL LV`, `HATCH H` |

- **Draw:**
  - LINE and PLINE: `C` closes the shape, `U` undoes the last vertex; PLINE's `A` draws tangent arc sides, `L` straight ones again (decision 998).
  - CIRCLE: a typed number is the radius.
  - ARC: through three points.
- **Modify:**
  - COPY repeats.
  - ROTATE takes a typed angle in degrees.
  - MIRROR: `E` erases the source.
- **Edit:**
  - OFFSET: a distance, the pick, then the side.
  - TRIM and EXTEND cut or extend to the drafted shapes and to the model's lines.
  - FILLET takes a radius; 0 makes a sharp corner.
- **Annotate:**
  - Dimensions continue as a string by default, previewed until Enter makes the whole string one dimension (one object, one undo step; `U` takes the last point back); `S` makes a single one.
  - A string is selected, moved, copied, deleted and shown in the properties as one object; a double-click on a segment drives that segment's value, and what follows it moves along. The properties split a string into single dimensions, and join single ones that go on from one another on one dimension line.
  - A dimension's ends attach to model edges.

## Command line

- **Idle:**
  - A typed name starts a command.
  - `name.sub {json}` runs a JSON command.
  - Enter or Space repeats the last command.
- **Inputs while a command runs:**
  - free text;
  - a keyword (`^[A-Z][A-Z0-9_.-]*$`);
  - `x,y`, `@dx,dy`, `@d<deg`, `d<deg`, or `@` (the last point);
  - a bare number: a value, or a distance from the base point toward the cursor (with ortho).
- **Keys:**
  - F3 turns snaps on and off. F8 turns ortho on and off; holding Ctrl gives ortho while held.
  - Esc cancels; Delete erases.
  - Cmd+Z undoes; Shift+Cmd+Z redoes.

## Snaps and ortho

- **Order:** endpoint > intersection > midpoint > center > quadrant > perpendicular (from the base point) > nearest.
- **Tolerances:** snap 10 px, pick 6 px, grip 7 px.
- **Sources:** drafting, dimension lines and axes, and the lines of the generated drawing.
- **Ortho:** from the base point, on the dominant axis. A point that snapped is not moved by ortho.

## Grips and selection

- **Grips:**
  - line: its ends;
  - polyline: its vertices, plus a grip in the middle of each side that pushes the side square to itself;
  - circle and arc: the centre;
  - text: its point;
  - dimension: like a polyline: each measured point (drag: re-placed and re-associated; Ctrl/⌘: taken out, two stay), each segment's middle on the dimension line (drag: a new point there; Ctrl/⌘: one halfway), and the dimension line's ends (drag: the line's offset).
- **Selection:**
  - A click picks; Shift adds or toggles.
  - A drag to the right is a window (fully inside); to the left, crossing (touching).

## Polylines with arc sides (forum topic 344, decision 998)

Asked on the forum (topic 344, Leo9idas): JOIN cut an arc into many lines, losing its centre and radius, its editing and a clean DXF; a manufacturer's frame or jamb profile (lines and arcs) could not become one clean outline.

- **Storage.** `polyline {pts, closed, bulges?}`: `bulges[i]` bends the side from vertex i to the next (a closed one's last: back to the first) into an arc, as DXF's LWPOLYLINE group 42: tan(θ/4), θ the angle it turns, positive anticlockwise; 0 straight, 1 a half circle. Absent when every side is straight, so a project saved before reads and writes the same (no upgrade). The engine's `Polyline(Pts, Closed, Bulges)` and `Bulge` (centre, radius, points, length, segment area) in `Lapin.Drafting/Cad/Shapes.cs`; the interface's `shapes.ts` mirrors them.
- **Exact until drawn.** The arcs stay exact; they are laid in chords only to be drawn, hatched or handed to a reader of points, by the one rule (`Chords`, `Polyline.Flat()`).

**Stage 1 (done, 03.12.2026):**

- Snaps, picking and crossings see each arc side as an arc (`Geo.Prims`: an `ArcP` a bent side); key points: an arc side's middle and centre; bounds, length and area with the arcs (the vertices' polygon plus each side's circular segment, signed).
- Move, rotate, scale keep the bulges; mirror turns them round; a DXF import through a similarity keeps them (mirrored: turned round), through any other map lays them in chords.
- **JOIN** takes lines, arcs and open polylines; an arc is a side of two points and its bulge; a piece taken backwards turns its bulges round; two sides close a ring when one is bent. The tolerance: given, or 0.5 mm, or a hundredth of the shortest piece when less (a profile of a few millimetres read in other units still joins).
- **EXPLODE** gives lines and arcs (an arc side its anticlockwise arc).
- **OFFSET** of a polyline with arc sides: straight sides square to themselves, arcs about their centres (null when one shrinks to nothing); corners that no longer meet are met where the two sides' lines or circles cross nearest the old corner, else bridged by a straight piece.
- **HATCH** and drafting's loops read the outline in chords; Studio's exact profiles take arc sides as arcs (`ExactProfiles`); its sketches, part sketches and converters (Convert to…) take the chords (symbols and title blocks keep the arcs since stage 4); a stair sketch's side its rise from the bulge; the sketch solve and Studio's push-pull keep the bulges.
- **DXF in:** an LWPOLYLINE (or POLYLINE) with bulges is one polyline with its arcs (it was lines and arcs apart). **DXF out:** the arc sides are written as ARCs (drawing exports write lines and arcs, not polylines); `DxfWriter.Polyline` writes group 42 for a writer that keeps polylines.
- **Interface:** grips (a vertex moves and its arcs follow; an arc side's middle bends it; Ctrl/⌘ adds a vertex, halving an arc, or takes one out), properties (Arc sides, length, area), snaps and previews.
- **Refused in stage 1** (stage 2 does them): TRIM, EXTEND and trim-or-extend-to-a-boundary on arc sides.

**Stage 2 (done, 03.12.2026):**

- **TRIM** and **EXTEND** on arc sides. A polyline's parameter runs over its sides, an arc side by the part of its turn (`Ops.PathParam`, `SubPath`), so a piece of an arc side is an arc of the same circle, its bulge `tan(θ'/4)` of the turn kept. EXTEND carries an arc end round its circle to the nearest crossing ahead (less than the rest of the circle); a straight end runs on as before, the other sides' bulges kept. **Trim or extend to a boundary** (`drafting.trimExtend`) takes an arc end either way round its circle (on past its end, or back along it), the end that moves less going.
- **FILLET** and **CHAMFER** beyond two lines (`Cad/Corners.cs`): each piece is taken by its support (a line or a circle, `PathEdits.Curve`). The fillet's centre lies where the supports' offsets by r cross, on the side of each support the other's pick is on, the one touching nearest the picks; each piece is cut or carried on to its touching point. Two sides of one polyline that meet (both picks on it): an arc side is put in between, bent by its bulge (tangent to the side it leaves), the sides' own arcs kept on their circles; chamfer puts a straight side (straight sides only). Between lines, arcs and an open polyline's end side (straight or bent): the pieces moved, the fillet a separate arc. Two lines alone and a line with an ellipse keep their older code. One undo step each.
- **PLINE's arc mode:** `A` (or **Arc** in the command bar) and each point ends an arc tangent to the side before (its bulge `tan(α/2)`, α the angle from the heading to the chord); `L` (**Line**) back to straight sides; `C` in arc mode closes with a tangent arc; the first side's heading is the last drawn line's or arc's when the polyline starts at its end, else +x. A point straight behind the tangent is refused.
- **DXF out:** a drafted polyline is written as one LWPOLYLINE with group 42 (its bulges; turned round under a mirror, such as the page's y flip). The mark carries the polyline (`ViewMark.Paths` → `Pen.Paths`, `PenPath`, mapped through the same similarities as its chords, a non-similar map dropping it); `DxfWriter.Paths` finds all its chords among the pen's segments and writes it instead of them; one cut by a sheet's viewport keeps its chords (lines and arcs, as before). DXF import reads it back as the same polyline.
- **$INSUNITS** was already read on import (`DxfReader`); a JOIN tolerance is taken by `drafting.join` (`tolerance`, metres).

**Stage 3 (done, 03.12.2026):**

- **JOIN's tolerance typed:** a **Tolerance** field in JOIN's command bar (empty: the engine's default, said in it), or a length typed at the selection prompt (0: the default again); kept for the next JOIN (`joinTolerance.tsx`); the log says the tolerance used.
- **DXF units proposed:** `drafting.dxfInfo`'s `units` also gives `insunits` and `declared` ($INSUNITS's unit, null when unitless); the dialog's first Units choice says *the file says mm*, *unitless ($INSUNITS 0): guessed mm* or *the file says mm, its size reads as m*, and a **Size** row gives the drawing's size in metres in the units chosen. Left on the file's choice, the import is unchanged.
- **Grips:** a straight side's middle offers **Make arc** on its right-click (bulge ¼, out of a closed ring, to the right of an open one; then its middle drags through any point, snapped as grips snap), an arc side's **Make straight**; each corner **Fillet corner…** and **Chamfer corner…**, through `drafting.fillet`/`chamfer` on its two sides (`polylineGrips.ts`). No modifier-drag: the right-click and the drag that follows do it.
- **FILLET's and CHAMFER's Polyline option** (`P`; `{a, polyline: true, radius | d1, d2}` → `{filleted | chamfered, skipped}`, `Corners.AllCorners`): every corner at once, in order on the polyline as it is; a corner whose cut would reach past what the corners before it left of a side is skipped and counted; corners where the sides already run on tangent are no corners; none done: refused with how many were too short. **Chamfer along arc sides** (one polyline's two sides, or a line and an arc apart): each distance measured round the arc from the corner (`Corners.Back`); longer than the arc: refused.
- **PLINE's other arc options:** `S` (through a second point, then the end), `R` (a radius typed or clicked, then the end: the shorter way, turning the way the heading turns; past a diameter refused), `CE` (a centre, then a point the end lies toward; the way the heading leaves round it) (`bulgeThrough`, `bulgeOfRadius`, `bulgeAboutCentre` in `shapes.ts`). Stage 4 adds `A` (**Angle**, in arc mode only, as AutoCAD's PLINE: arc mode is entered by A, so there A is the angle; an included angle in degrees, anticlockwise when positive, 0° and 360° refused, then the end: bulge tan(θ/4)) and `D` (**Direction**: a point, or degrees from the UCS's X, then the end of the arc tangent to that direction, `tangentBulge`); the command bar shows Angle, Direction, Second point, Radius and Centre as buttons in arc mode (`PlineOptions.tsx`).
- **Converters along arc sides:** `LineworkShape.ArcCorners`/`ArcRises` (a bent polyline's vertices and each side's rise, `ArcOutline`'s sign) beside its chords. **Walls** read the bulges themselves (`WallsAlong.Bent`): a straight side one wall, an arc side curved walls of a quarter turn at most, moved left or right about their centres, corners met again where the moved lines or circles cross; a closed one's bottom and top floors keep the arcs. **Floor**, **Ceiling**, **Floor opening**, **Wall opening** (through `Outline()`), **Room**, **Railing** and **Curtain walls** (an arc past a half turn in two) keep them as arcs. **Roof**, **Balcony**, **Stair**, **Skirting** (straight edges only) and structure's and steel's members take the chords (`Polyline.Flat()`, the one rule `Chords`).
- **Sketch constraints on arc sides:** a bent side is a solver arc (its centre a point `center:i` after the vertices; its ends taken the other way when it bends clockwise), classified a curve (`C`): tangent, equal, point on, radius, diameter and fix take it; the solve gives each its bulge back from its centre and ends. The constraint tools pick it as a curve and light it alone.

**Stage 4** (decision 998):
- **Symbols and title blocks keep arc sides.** A symbol's or title block's `polyline` item takes `bulges` (one a point, as a drafted polyline's; checked: finite, at most 1000 either way, no more than its points; `ItemArcs` in `Lapin.Platform`). Save as symbol and the boards (`ItemBoards`) write and read them (a filled or hatched one too, its hatch loop the chords); an item without `bulges` reads and draws as before, so no upgrade. Drawn, the arc sides are chorded where the item lands, by the one rule at the metres a symbol mm is there (`ItemArcs.Chorded`; a title block's paper mm as a sheet's symbol's), and each stroke carries its polyline (`SymStroke.Bent`) so the mark or pen gets a `PenPath` (DXF's LWPOLYLINE with group 42, turned round through a mirror or the page's y down) and the arc sides as `PenCurve`s (arcs when a viewport cuts it). Exploding a placed symbol gives the polyline with its arcs (turned round when the symbol is turned over). PDF and the screen draw the chords.
- **Heights on arc sides.** `heights` stay one a vertex; on an arc side the height goes from its start's to its end's in proportion to the length along the arc (equal turns, equal steps: `ItemArcs.ChordedWithHeights`, `Polyline.FlatWith`). The 3D view (`Drafts.Geometry3d`, and graphs' `Drafts.Runs`), converters (`LineworkConvert`: one height a chord point, so Terrain reads them) and civil linework (`LineworkElements.Points`: roads, tracks, breaklines) honour it; a DXF polyline with bulges keeps its heights or elevation (it used to stay flat). Explode gives a straight piece its two heights; an arc piece is flat (Lapin's arcs have no heights) and has none.
- **Part sketches' constraints on arc sides.** The local solve shares the view's solver translation, so a part sketch's arc side is a solver arc with its formulas (a radius of `W` holds for every placed part's W); its resolved references give the arc side's centre, radius and ends (`ResolveLocal`, as a view's), and the part board keeps the bulges and the constraint on `edge:i`.

## Shape booleans, double-click finishing, Create similar (in-app reports #233–#235, decisions 1194–1196)

**Add, Subtract, Intersect, Merge** (`drafting.union`, `.subtract`, `.intersect`, `.merge`: `{ids, keep?}` → `{ids, removed}`; command line `UNION`/`UNI`/`ADDSHAPES`, `SUBTRACT`/`SU`, `INTERSECT`/`IN`, `MERGESHAPES`/`MERGE`; Draft → Shapes; the right-click menu with two drafted shapes selected). One undo step each.
- **Operands:** polylines (arc sides too), rectangles, circles, whole ellipses, splines; an open polyline or spline closes by a straight line back to its start, as its fill does (decision 1124). A fill is never needed. Merge also takes lines, arcs, elliptical arcs and open shapes as they are. Hatches, texts and dimensions are refused (a hatch: give the shape a fill of its own). All on one view; locked layers refuse what they would change.
- **Geometry:** `Lapin.Geometry.RegionBooleans` (new, no dependency): the outlines as chords by the one rule (`Chords`), each chord tagged with its source side/arc/curve; one planar arrangement (segments split where they cross or touch, ends within 1e-7 m one point, dangling ends pruned); faces traced; each face kept by a probe just inside it, even-odd against each operand (Union any, Intersect all, Subtract first and no other, Merge every bounded face); islands (a piece of the arrangement not joined to the rest) are holes of the smallest face of another piece round them; the faces kept joined by dropping the sides two of them share, rings chained (the first side clockwise at a corner rings touch at, so they stay apart).
- **Rebuild** (`Lapin.Drafting.Cad.DraftBooleans`): a run of chords of one arc is one arc side again (bulge from the true angle, the turn nearest the chords'; cut at a chord corner past 270° so a side never goes back to where it started); corners where an arc meets a line or another arc moved onto the true intersection (within 1 cm, else projected onto the arc); straight sides in line one side; an ellipse's or a spline's piece stays chords; an outline that is an operand untouched is that shape (a circle stays a circle). A hole is joined to its outline by a cut from its rightmost corner straight to the right (as earcut does); the cut's two sides are hidden (`hiddenEdges`, decision 1124), so the result is one editable polyline whose fill leaves the hole out.
- **Result entity:** the first shape's attributes (layer, colour, pen, line type, fill, role); heights dropped. Add and Merge replace the shapes (the first keeps its entity), Subtract replaces the first and keeps the cutters, Intersect adds new shapes and keeps them all (as Vectorworks's Add / Clip / Intersect Surface); `keep` says otherwise. More rings than one: the first keeps the entity, the others are new ones in the first's group. Refused: nothing left, nothing in common, shapes that neither overlap nor touch (Add).

**Double-click finishes** (decision 1195). A command-line step asking for a next point from a base that Enter finishes (`finishesOnDoubleClick`: PLINE, SPLINE, LINE's chain, a dimension string, COPY's next copies) takes a double-click as Enter (`doubleClickStep`, from the plan, the drawings and the 3D view). Its second click, within 6 px and 500 ms of the first (`isSecondClick`; a view without a scale: the same point only), is fed as that very point, which PLINE, SPLINE and LINE take as nothing (a dimension string ends on it, as before). Tools' gestures: a polygon (an outline) takes no corner on its last corner again (`repeatsLastPoint`), a chain no piece on its own end (`chainClick`), and the double-click is Enter (`gestureDoubleClick`: an outline closed, a polyline or a chain ended; never a pick alone). A double-click with nothing being drawn still opens the edit mode (decision 1167).

**Create similar on drafting** (decision 1196). The drafting module's `similarFor`: a drafted line LINE, a polyline PLINE, a rectangle RECTANGLE (rotated or not), a spline SPLINE, a circle CIRCLE, an arc ARC, an ellipse ELLIPSE, each on the shape's layer, role and fill, with its own colour, pen and line type (`useCad.pen`, kept while that command runs and repeats, dropped by another; `drafting.draw` takes `color`, `weight`, `lineType`); a hatch HATCH with its pattern and scale; a text the Text tool (Text box when it has a width) in its text style; a dimension the Dimension tool at its kind. CS, Modify → Create similar and the right-click menu's **Create similar** (new: for any selected element a module has one for, BIM elements included).

## Tests (to port)

- **`snaps-input`:** lines (0,0)-(10,0) and (5,-5)-(5,5), a circle (20,0) r3:
  - (9.8,0.1) → endpoint (10,0); nearest only → (9.8,0);
  - (5.1,0.1) → intersection (5,0); (2.6,0.1) → nearest;
  - (23.1,0), tolerance 0.2 → center (20,0);
  - (20.05,3.05) → center wins; quadrant only → (20,3);
  - perpendicular from (3,7) at (3.1,0.05) → (3,0);
  - (50,50) → null.
- **The parser:**
  - `3,4`; `" -1.5 , 2. "`; `@2,-3` from (1,1) → (3,-2); `@` → (1,1);
  - `@2<90` → (1,3); `2 < 180` → (-2,0);
  - `2.5` and `-.5` are distances;
  - refused: `"" abc 1,2,3 1;2 "1," <5 1<2<3 @5 "1 2" 1e 0x10`, and relative input with no last point.
- **Ortho:** (5,1) → (5,0); from (1,1), (0,-4) → (1,-4).
- **`edit-ops`:**
  - **Offset:** a line ±1; a circle r2 by 0.5 → 2.5; an L shape mitred to (0,1),(3,1),(3,4).
  - **Trim:** (0,0)-(10,0) with cutters at x = 2 and 6, picked at 4 → two pieces; a circle → an arc from π/2 to 3π/2.
  - **Extend:** to x = 10.
  - **Fillet:** r1 at the corner (5,0) → arc centre (4,1); r0 makes a sharp corner; parallel lines or r50 → null.
- **`session`:**
  - LINE + `c` makes 3 lines.
  - PL `1,2`, `@3,0`, `@2<90` on a plan → (1,-2),(4,-2),(4,-4) (on a plan, user y = −drawing y).
  - Ortho + `5` toward (10,1) → (5,0).
  - ROTATE 90 → b = (0,-2).
- **`annotation`:**
  - aligned (0,0)-(3,4) at (-4,3) → 5.00, with its line from (-4,3) to (-1,7);
  - a linear chain: 3.00 / 4.00 / 5.00;
  - `R 1.50`, `Ø 3.00`, `90.0°`;
  - formatLevel: `±0.00`, `+3.06`, `−3.98`.
- **`styles`:** readableDeg: 0→0, 180→0, 90→-90, -90→-90, 135→-45, -135→45. formatDimension of 3.2456: `3.25` m, `3246` mm, `324.6` cm.
- **`measure`:** a line's length 5; a rectangle's length 10 and area 6; a circle's area π; an arc's length π and angle 90.
- **Arc sides** (`PolylineArcTests`, `bulges.test.ts`): a 2 × 2 square whose bottom bends out by bulge 1: area 4 + π/2, length 6 + π, bottom at y = −1, middle snap (1, −1), centre (1, 0); bent in: area 4 − π/2. Three lines and a half-circle arc joined: one closed polyline, area 2 + π/2; exploded: the arc again, r 1, centre (1, 1); offset 0.1 out: 2.2 × 1.1 + π·1.1²/2. A 0.2 mm square joins with no tolerance given. **Stage 2** (`PolylineArcStage2Tests`, `session.test.ts`): a straight side (−1, 0)→(0, 0) and a half circle bulging down to (2, 0) trimmed by x = 1 on the right ends at (1, −1) with bulge tan(π/8), length 1 + π/2; the square bent out at its bottom, cut by y = −0.5 and picked at (1, −1), opens with length 6 + π/3. A quarter arc about (0, 1) from (0, 0) to (1, 1) extended to y = 1.5 ends at (cos 30°, 1.5), bulge tan(π/6). (0, 0), (2, 0), (2, 2) filleted r 0.5: (1.5, 0), (2, 0.5), bulge tan(π/8), length 3 + π/4; a closed 2 × 2 square at its first corner: area 4 − 0.25 + π/16; chamfer 0.5: length 3 + √0.5. A line along y = 0 and an arc side over a circle (0, 2) r 1 filleted r 1: the fillet about (√3, 1) from 150° to 270°, the arc side carried on to −30° (bulge −tan(7π/24)). PLINE (0, 0), (1, 0), A, (1, 2): bulge 1. **Stage 3** (`PolylineArcStage3Tests`, `polylineGrips.test.ts`, `bulges.test.ts`, `session.test.ts`, `dxfInfo.test.ts`): a 2 × 2 square filleted P r 0.5: 8 vertices, area 3 + π/4, length 4 + π, again refused (no corner); a step (0, 0), (4, 0), (4, 0.8), (8, 0.8) r 0.5: one filleted, one skipped; chamfer P 0.5: area 3.5; the square bent 0.5 at its bottom (about (1, 0.75), r 1.25): its arc side 1.25·4·atan 0.5 − 1 long after; (5, 2), (1, 2), half circle to (−1, 2) chamfered 0.5: (1.5, 2) and (cos 0.5, 2 + sin 0.5), bulge tan((π − 0.5)/4). Walls along (0, 0), (4, 0), half circle to (4, 4): three walls, two curved about (4, 2). The bent square as a floor: area 4 + π/2, rise −1. PLINE S (3, 1) to (2, 2) after (0, 0), (2, 0): bulge 1. A radius constraint 1.5 on an arc side holds, tangent to the side before.
- **DXF:** ACI #000 → 7, rgb(224,80,80) → 1. Line weights: 0.25 → 25, 0.7 → 70, 0.33 → 35.
