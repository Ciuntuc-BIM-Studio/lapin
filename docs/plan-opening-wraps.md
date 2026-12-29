# Opening closures: layers wrapped at doors and windows (forum topic 393)

Proposed (decision 1220, 06.12.2026); **stage 1 done (decision 1281, 07.12.2026)**: `OpeningClosures.cs`, the pieces in `Openings.Dressing`, the Opening closures dialog, Closure on wall types and doors and windows. Departures from §4's stage 1: the closure on a wall type and on a door or window is set by `architecture.setClosure` (one command for both); the pieces are keyed `reveal:outside`, `reveal:outside:2`… (one part per layer, so the detail quantities still read the first); no extra `Lapin_Details` volumes by material yet (the parts' own volumes are measured). **Stage 2 done (decision 1282, 07.12.2026)**: per-edge closures (`closureEdges`, `setClosure` with `edge`), the sill edge open until given one, the `under` rule under an exterior sill or a window board; bare wall openings and curved walls not yet. **The dialog's preview done (decision 1283)**: `architecture.closurePreview`, the jamb in plan, the head and the sill in section. **Stages 3 and 4 done (decision 1284)**: nothing of the wall is drawn inside an opening in plan, so there is nothing to mask under a sill (tested); the installation joint (`gap`) and the masonry rebate (`rebate`), the exterior returns not wrapping the rebate yet. **Volumes by material done (decision 1285)**: `Lapin_Details` gives `RevealVolume <material>` and `RevealVolume` for a door or window with a closure. **Stage 3 corrected with the tester's picture of a Lapin plan (decisions 1640–1642, 08.12.2026)**: the lines he saw were the parapet's layer edges seen under the cut (the wall's cut was never drawn there, but its top under the window is seen), which the sill, drawn by the window's symbol, did not hide; the sills now cover them (`CoversInPlan`, masked in the plan's drawing), the reveal's pieces are cut in plans (`CutInPlan`), so a reveal in the wall's face material joins the layer and a closure's returns show at the jambs, and a sill's depth may be measured from the frame (`JoinerySill.From`). A tester (benlungu, who also asked for layer extents, forum topic 89) asks for
construction-grade jambs, heads and sills from the model: each wall layer's own rule at an opening (a return thinner than the
layer, exterior insulation overlapping the frame, layers wrapping one over the other, which interior layers turn into the
reveal), the same rules in plan, section and 3D, named presets assignable per edge of a door or window, sill graphics that hide
the wall's lines under a sill in plan, and, as extras, an installation joint, a masonry rebate, quantities and a live preview
in the dialog. Revit's wrapping (on/off, the return as thick as the layer) is the comparison; Archicad and Allplan the aim.

This plan says what Lapin has today, maps the request onto it point by point, proposes stages (the first one small), states
what it means for IFC, and ends with open questions.

## 1. What exists today

**The reveal finish of a door or window** (decision 127, `docs/plan-views-and-joinery.md` §3; `JoineryReveal` in
`Joinery.cs`, `Openings.Dressing` in `Openings.cs`). On the joinery type, `details.reveal` has three modes:

- `wall` (the default): on each side (exterior, interior) the wall's outermost layer with a thickness, if it is not the core,
  lines the opening's jambs and head from the frame's face to the wall's face, in that layer's material, **as thick as the layer
  up to 25 mm** (`Dressing.Finishes`). One layer per side, never more; a layer of no thickness (paint, a membrane) is skipped.
- `material`: one named material, one thickness, both sides.
- `none`: nothing (recognised IFC doors and windows get this, decisions 360, 365).

The skins are parts of the door or window (`Reveal (outside)`, `Reveal (inside)`, role `reveal:*`), built by
`Dressing.Parts`; the wall gives up their room (`Dressing.Cutters`: beside each jamb and over the head, the side's region
between the frame's face and the wall's face is cut back by the skin's thickness, so the core steps out behind the skin while
the frame stays in the opening of its own width). They show in 3D, plans and sections, are measured (`Lapin_Details`: the
reveal's area each side) and go to IFC as parts of the door or window. Curved walls have them too (decision 887,
`ArcReveal`). Shaped openings (arches, circles) keep the wall's own cut faces. The head skin overlaps a lintel's underside by its
thickness (a known limit).

**Around it, on the same type** (`JoineryDetails`): interior sill board (`sillInside`, glaf), exterior sill (`sillOutside`,
solbanc, sloped, with a drip, cutting the wall under it: decision 432), surround (ancadrament), threshold, lining (decision 972:
boards from the frame's faces to the wall's), architraves, frame wings (decision 1098). The sills are parts with their own
fields, tags and a schedule (decision 736).

**The frame's position across the wall** (decision 432, `JoineryPosition`): from the exterior finish, the core's exterior face,
the centre or the interior face, plus a distance; on the type and on the element. A frame set on the core's exterior face is
the usual ETICS case the tester describes.

**Wall openings without a door or window** (decision 392, `BareOpenings.cs`): their own reveal finish (plaster or lining, one
thickness, one material), part of the wall's body (`lining:<opening>`).

**Wall layers at the wall's edges, not at openings**: wrapping at free ends (decision 862, `WallEndWraps`, `wrapEnds`: the
outer layer of one face caps the end, the others stop short; Lapin's intent in `Lapin_Intent`, the IFC layer set untouched) and
layer extents (decisions 575 and 578, `docs/plan-layer-extents.md`: a layer past or short of an edge, the element's own). Neither
reaches an opening's edges.
Since decisions 1830–1831 (forum topic 426, 08.12.2026) a joined end is free, and shaped, above lower walls joined there
(`WallEndsAbove`), and `wrapTop` on a wall type or wall caps a free top with one face's outer layer (`WallTopWrap`).

**Plan graphics of an opening** (`Openings.Symbol`, `JoinerySymbols.Plan`, `SillsPlan`): the wall's cut bands stop at the
opening's gap (`Walls.cs`: "the band between the gaps the openings leave at the cut"); the wall below the cut inside the
opening (the parapet) is not drawn as layers; the symbol draws the two jamb lines across the wall, the frame, glass and
leaves, and at LOD 300 and up the detailed sills seen under the cut, from the frame's face past the wall's face (decision 895).

**Line weights**: Visibility / Graphics has a `reveals` subcategory (door and window reveals, `reveal:*`) with its own
projection and cut lines per view (`docs/plan-visibility-graphics.md`); material graphics (`docs/plan-material-graphics.md`)
give each material its hatch and pens. The detail level shows reveals, sills and linings only at LOD 300 and up.

**Previews**: the doors and windows configurator shows the engine's own plan, section and elevation of the type
(`architecture.joineryStyle`, decision 957), built by the same code as the element.

**Not there**: a return thinner or thicker than a rule allows per layer, more than one layer per side, insulation over the
frame, a choice of which interior layers turn, named closure presets, per-edge assignment (left jamb, right jamb, head, sill),
an installation joint, a masonry rebate.

## 2. The request, point by point

| # | Asked | Today | Missing |
|---|---|---|---|
| 1a | A wrapped layer's return of its own thickness (insulation 150, return 30) | One skin per side, the face layer's material, min(layer, 25 mm); or one material and thickness | Per-layer return thickness; insulation returns at all |
| 1b | Exterior insulation (and the layers over it) past the structural edge by a value, over the frame | Nothing; the frame's position exists | The overlap rule |
| 1c | Cascade: insulation over the frame, plaster wrapping the insulation's end to the frame | Nothing | Nested returns |
| 1d | Which interior layers wrap into the reveal | Only the interior face's outermost layer | A choice per layer |
| 1e | The same at heads (lintels) and sills, in plan, section and 3D | Jambs and head share the skin; a door's floor side; 3D, plan, section, quantities follow the parts | Head and sill rules of their own; the sill edge under an exterior sill |
| 2a | Named closure presets | No (the type's `reveal` only) | A project library of presets |
| 2b | A preset per edge of a placed door or window | No | Per-edge assignment on the element |
| 3a | Sill hides the wall's lines under it in plan | Done (decision 1640): the parapet's layer edges seen under the cut are masked in the sill's outline | — |
| 3b | Pens for wrapped edges apart from the wall's cut boundary | `reveals` subcategory in Visibility / Graphics; material pens | Returns made of wall layers need the same subcategory (stage 1 keeps them as reveal parts, so they have it) |
| 4a | Installation joint (10–15 mm, foam or tape), hatched at fine levels | No | The joint zone |
| 4b | Masonry rebate (spalet cu rabat) | No (the core steps behind a skin only) | A core step |
| 4c | Quantities follow; nominal opening sizes stay | Reveal areas per side; materials of the parts | Volumes per material of the returns and overlaps |
| 4d | A live schematic in the dialog | The configurator's engine preview (plan, section) | A jamb detail preview for a preset |

## 3. The model proposed

**A closure** (preset) is a project library item, Lapin's own design intent:

```jsonc
{
  "id": "…", "name": "ETICS, frame overlap + interior plaster return",
  "exterior": [ // from the wall's exterior face inwards, the layers outside the frame's face
    { "layer": 1, "rule": "return", "thickness": 0.01 },        // the plaster: wraps whatever is under it, to the frame
    { "layer": 2, "rule": "overlap", "distance": 0.03 }         // the insulation: 30 mm past the opening's edge, over the frame
  ],
  "interior": [
    { "layer": 1, "rule": "return", "thickness": 0.015 }        // interior plaster into the reveal, to the frame
  ],
  "gap": 0                                                     // stage 4: the installation joint
}
```

- **Layers are named by their place from the face** (1 = the outermost with a thickness on that side), not by index in the
  type, so one preset fits many wall types (ETICS on 25 or 30 cm masonry). Optionally a layer's function or material category
  (`"match": "insulation"`) narrows it (question 3). Layers a preset does not name are cut flush at the opening, as an
  `IfcMaterialLayerSetUsage` lays them. The core never wraps.
- **Rules**: `cut` (the default, flush), `return` {thickness}: the layer turns into the reveal and lines, to the frame's face,
  the ends of every layer between it and the frame, which are cut back by its thickness; `overlap` {distance}: the layer goes
  past the opening's edge over the frame's face (only a layer wholly outside the frame's face, else refused with a reason).
- **Cascade comes from the rule itself**: returns nest from the face inwards, so an outer layer's return wraps an inner
  layer's return or overlap end (the plaster wrapping the insulation's end up to the frame).
- **Values may be formulas** (the user-extensibility rule): `{= min(0.03, layer.thickness)}`, with `layer.thickness`,
  `wall.thickness`, `frame.depth`, `frame.offset`; a number stays a number.
- **Today's behaviour is the built-in preset** *Wall finish (Lapin)*: each side, layer 1 `return`
  `{= min(0.025, layer.thickness)}`. A door or window with no preset builds exactly as now; a test checks it bit for bit
  (the `CurvedRevealTests` fingerprint and the reference details' snapshot, `MaterialGraphicsReference.snap.txt`).

**Where a preset is assigned, and which wins** (question 1): the element's own (per edge from stage 2) > the wall type's
`closure` (its openings' default) > the joinery type's `details.reveal`. A wall type's closure only refines the joinery type's
`wall` mode, which already means "as the wall's layers say"; a type set to `material` or `none` keeps its say. Bare wall
openings take the wall type's closure in stage 2.

## 4. Stages

**Stage 1, the smallest useful: per-layer returns and the frame overlap on the existing reveal.**

- Engine: `OpeningClosure` (record, parse, validate, formulas through the platform's expression evaluator), the project's
  library (`architecture.closures`, `saveClosure`, `deleteClosure`; one undo step each), `closure` on the wall type and on the
  door or window (`architecture.setClosure {ids, closureId | null}`). `Dressing.Finishes` becomes a list per side; `Parts`
  builds one reveal piece per returning layer, nested, plus the overlap pieces, each in its layer's material and under the
  existing roles (`reveal:outside`, `reveal:inside`), so Visibility / Graphics, the detail level, plans, sections, 3D,
  quantities and IFC parts all follow with no new path; `Cutters` cuts back each layer by what lines it. Jambs and head
  alike, as today; straight walls first (curved walls keep today's skin until stage 2).
- Quantities: `Lapin_Details` gains the reveal's pieces by material (area and volume); the door's or window's nominal sizes,
  the opening's hole size and the frame are unchanged.
- Interface: Architecture → Types → **Opening closures…**: the list (built-in presets marked indicative: *Wall finish (Lapin)*,
  *ETICS, frame overlap*, *ETICS, insulation return*, *Masonry reveal, plaster only*), a preset's two side tables (layer,
  rule, value), Save as…; the wall types dialog and the door or window Properties get a **Closure** dropdown. All strings in
  every language of `ui/src/i18n`.
- Tests: the default builds bit for bit as before; each rule's pieces and the wall's cut-back measured on a 30 cm masonry +
  15 cm EPS wall (return 30 mm, overlap 30 mm, cascade 10 mm plaster), volumes per material, refusals (overlap on a layer the
  frame crosses, a return thicker than its layer's room), undo, IFC parts with materials, intent read back.
- Guide: the doors and windows page (both languages) and a scene with the ETICS jamb in plan and section.

**Stage 2, per edge and the sill.** On the element: `closure` per edge (`left`, `right`, `head`, `sill`), with "as the type"
by default; the Properties section shows four dropdowns and mirrors with the element (left and right follow the hand). The sill
edge's rules: the exterior insulation's thickness under the exterior sill (`under` {thickness}), whether the interior layer runs
under the window board. The dialog gets the engine's preview of a jamb, head and sill section, updated as values are typed
(the same code as the element). Bare wall openings and curved walls take closures.

**Stage 3, plan and section graphics.** First, on the reference detail (`ReferenceDetails`: a composite wall with a window and
its board), a picture at LOD 300 of what lies under a sill in plan; if any wall line shows there (the jamb lines run across the
whole wall), the sill's outline masks it (its region drawn as a mask over the jamb lines).
A pen of its own for the returns' outline against the wall's cut boundary, through the existing `reveals` subcategory (and a
`sills` one, the open question of decision 895).

**Stage 4, installation joint and masonry rebate.** `gap` {width, material?, hatch?}: the hole grows by the joint each side
and head (the frame keeps its size), the joint drawn and hatched from LOD 300, measured as a length for foam or tape. The rebate
`rebate` {depth, width} on the exterior side: the core steps in to shield the frame (spalet cu rabat), the frame's position read
from the rebate.

**Stage 5, drawn closures (the "configure by drawing" rule).** A jamb section drawn in a drafting view as regions per layer,
saved as a closure; Lapin reads the steps (return, overlap, gap, rebate) from the regions and writes the same preset, so a
drawn and a typed closure are one thing.

## 5. IFC: native and imported

- **Native elements** (drawn in Lapin): the returns and overlaps are parts of the door or window, as today's skins
  (`IfcBuildingElementPart` under the fill, with their materials), so the wall's body, its `IfcMaterialLayerSetUsage` and the
  `IfcOpeningElement`'s box do not change; the preset goes in `Lapin_Intent` (on the wall type, and the door's or window's own,
  as a copy of its rules as well as its id, so another project or BubbleBIM reads the intent without the library). A Lapin file
  imported again gets its closures back from the intent. An overlap piece lies in the opening's box, but it is a part of the
  door or window, which the opening does not void.
- **Imported elements** (recognised from a foreign IFC): an import reproduces the file. Recognised doors and windows keep
  `reveal: none` and the file's opening (decisions 360, 365); recognised wall types get no closure; the fidelity gate is
  unchanged. A user may assign a preset afterwards, explicitly, which then makes it Lapin's own; never automatically.
- Should the returns later move into the wall's body (question 2), the export must void the wall with a stepped opening (the
  union of the layers' holes, several extrusions in the opening's body), since an opening's box would void the overlap.

## 6. Open questions, with recommended answers

1. **Where presets are assigned and which wins?** Recommended: a project library; the wall type gives its openings' default,
   the element overrides (per edge from stage 2); the joinery type's `material` or `none` keeps its say, `wall` defers to the
   wall type's closure.
2. **Who owns the return and overlap pieces: the door or window (as today's skins) or the wall?** Recommended: the door or
   window in stage 1 (one code path, IFC unchanged, material quantities already count them); move them into the wall's body
   only if schedules by wall layer need it.
3. **Layers named by place from the face, or by function or material?** Recommended: by place from the face, with an optional
   function filter (insulation, finish), so one preset fits several wall types and a mismatch is reported, not guessed.
4. **Which presets ship, and are any assigned by default?** Recommended: four built-in presets, marked indicative; none assigned
   to the default wall types, so every project builds as now until a user chooses.
5. **An overlap that the frame's position no longer allows (the frame moved flush to the exterior face)?** Recommended: the
   command refuses it with a reason; a later change that makes it impossible builds the layer flush and lists a warning on the
   element, never a silent different geometry.
6. **The sill edge: does exterior insulation run under the exterior sill by default?** Recommended: no default change; in
   stage 2 a sill rule `under` {thickness} (for example XPS 30 mm under the sill), per preset.
7. **Per-edge assignment: dropdowns or picking edges in the view?** Recommended: four dropdowns in Properties and the opening's
   dialog first; grips on the plan's jambs later.
8. **Sill occlusion in plan: what does the tester see?** Lapin does not draw the wall's layers under the cut inside an opening.
   Recommended: ask for a picture of a Lapin plan (his attachment may show Revit), then mask only what the reference detail
   shows in stage 3.
9. **The installation joint: geometry or a drawn symbol?** Recommended: geometry (the hole grows, the frame keeps its size), so
   the joint is measured (length, foam volume) and hatched from LOD 300.
10. **Heads with a lintel or a roller-shutter box: does the head rule wrap them?** Recommended: yes, the head's returns line the
    lintel's underside (fixing today's overlap), and a roller-shutter box (decision 1199) takes the head's exterior rule over its
    front. Done for a monoblock box the wall covers in front (decision 1832, forum topic 388): the head's finish (the reveal's or a
    closure's) lines only the covering's underside, from the face to the box's front, never the box; the box type's **Finish
    returned under the box** (on by default) turns it off. A box with no wall in front of it has no head finish on its side.

## 7. Free tops and bottoms shaped as free ends (GitHub #381; proposed, decision 4939; stage 1 built, decisions 4993–4996)

**The request.** A wall type's **Free ends** offer straight, wrapped, layers returned (a number of layers, one face or both,
the layers marked **Wraps**, the layers' priorities since decision 4938), chamfered, bullnose, pointed, cased and a drawn
profile; **Wrap at top** offers only the outer layer of one face (decision 1831), and the bottom offers nothing. For precast
concrete and CLT panels the top and the bottom edges need the same vocabulary: a sandwich panel's outer wythe returning over
the insulation at its top and bottom, a chamfered or bullnosed precast edge, a CLT panel's edge cased by a board.

**What exists.** `WallEndShapes` builds an end's shape in plan, from the layers' bands across the wall: how far each band
stops short of the end, the turned bands' outlines round it (`Shaping.Corners`), half-planes and kept regions for the cut
shapes, a casing part. `WallTopWrap` caps a free top by lowering every layer but the cap by the cap's thickness and running
the cap over the whole width; it decides whether the top is free (no roof, attached body or own top planes; no floor sitting
on it, no wall standing on it).

**How.** One shape description for the three edges, `Spec` as today, read from `topShape` / `bottomShape` on the type and the
wall (`wrapTop` stays read as `wrap` with its face, as `wrapEnds` is under the end shapes):

1. *Top and bottom, wrap and return* (S1): the same `Side` reckoning as the ends (turns from the face, a number of layers that may
   take the core in, the marks, the priorities, both faces meeting between), applied in the wall's height instead of its length:
   each band's top (bottom) lowered (raised) by what turns outside it, the turned bands running on across to where their reach
   stops. The wall is still built as today, layer by layer, the turned band's cross-section in height given the extra leg. Where a
   shaped end meets a shaped top, the outer turned layer of the end and of the top is one body (as the wrap at top merges with
   the wrapped ends today), the inner ones mitred at the corner.
2. *Chamfer, bullnose, pointed* (S2): half-planes in the wall's vertical section, cutting every layer's extrusion along the axis
   (a clip of each layer's solid by a prism; straight walls first).
3. *Cased, custom profile* (S3): the casing as a part of its own (`top`, `bottom`), a drawn profile used for wall edges.
4. *Curved and leaning walls* (S4), as for the ends and the wrap at top today.

**When a bottom is free** (the user's answer, decision 4994). A top is shaped only when nothing covers it (today's rule). A
bottom is shaped only when nothing is under it: no floor whose thickness takes in the wall's base, no wall whose top is the
wall's base along it, no body its bottom follows (`WallBottoms`). For a precast panel on a mortar bed or a bearing pad, the bottom
shape's own `free: true` (**On a bearing pad**, off by default) shapes it whatever it stands on. A bottom following bodies under
it is never shaped (the Problems panel says why).

**The user's answers (29.12.2026).**

1. Stage 1 only: wrap and return at the top and the bottom (decision 4993); S2–S3 stay proposed.
2. A bottom shape applies only where the bottom is free, or where its shape says `free` (above; decision 4994).
3. Where a returned end meets a returned top, the outer layer runs round the corner as one piece and the inner layers mitre
   (decision 4995): each turned layer's pieces (its own body, its leg over the end, its leg over the top) are made one body
   (`MergeTouching` by layer), so the outer layer covers the end and the top together and each inner layer meets its own turn at
   the corner with no joint.
4. Stage 1 is enough for the panels in view for now.

**Stage 1, built (decisions 4993–4996).** `WallEdgeShapes` (`topShape`, `bottomShape` on a wall type and a wall:
`{shape: straight | wrap | return, face, layers?, free?}`; `wrapTop` read as a wrap of its face where no `topShape` is set, built as before
(the marks and the priorities not read, so a project made before keeps its walls), and a `wrapTop` set clears the `topShape`), the turns reckoned by `WallEndShapes.Turned`, the one function the ends use (the face or both, the number
of layers that may take the core in, the Wraps marks, the priorities of decision 4938). In `Walls` each band at a shaped edge
has one region (or two, where both faces' turns meet inside it, the band's footprint split on that line): its shortening and the
turned layers over it, each extruded over the band's footprint at its set-back; the band's body stops its deepest shortening
short, the rest of it on the other side of the meeting line added and merged. Curved and leaning walls not yet (as before); no
stored data changes, so no upgrade. Tests: `WallEdgeShapeTests`. Properties: **Shape at top** and **Shape at bottom** on a straight
wall (Advanced → Ends) and in Wall types (under **Free ends**). IFC stays as for the ends (Lapin_Intent carries the shapes, the IFC
layer set unchanged).
