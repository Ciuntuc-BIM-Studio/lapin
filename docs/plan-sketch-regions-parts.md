# Several regions at once, and parts that follow a master sketch (proposed 29.12.2026)

The owner's request (29.12.2026): "In Inventor I could draw a complex sketch, then make parts using only some of its regions,
picking with Shift or Ctrl the zones to add to the extrusion, and choose what to do with them: add volume to a solid, or make
separate, independent parts or components, with parametric values." And: "take into account deselecting a region, too."

## 0. What exists

- **Regions.** `Lapin.Geometry/SketchRegions` (decision 375) splits a face, or the level, by the lines drawn on it into a planar
  graph; `RegionAt` gives the smallest region round a point, `Regions` all of them, islands included. `studio.regionAt` answers
  it to the interface (`RegionDto`: outline, holes, normal, view, storey, area); Push/Pull and DME click inside one region and make
  it a new solid or a cut (`ui/src/modules/studio/directModel.ts`, `extrudeRegionArgs`).
- **Operations.** In the Parts editor, Extrude, Revolve, Sweep and Loft carry **Operation** New / Join / Cut / Intersect (keywords
  NEW, J, CUT, INT; Join to the body before it or one picked), Booleans and a Union step; *Holes from inner outlines*. In the model,
  Push/Pull adds or cuts, Ctrl+Push/Pull or DME makes a new solid.
- **Profiles.** EXTRUDE, REVOLVE, SWEEP, LOFT take **one** closed profile per pick (`partSolidCommands.ts`, `firstProfile`).
- **Parts from a sketch.** *Make part from sketch…* (`studio.partFromSketch`, `Lapin.Studio/Parts.cs`) copies selected closed
  outlines into a new part (depth, IFC class, optional W/H/D): the part no longer follows the drafting it came from.
- **Constraints and dimensions** drive sketches and the solids built on them (`docs/user/sketch-constraints.md`).

## 1. Picking several regions, and letting one go

One picking rule for every command that takes a profile or a region (EXTRUDE, REVOLVE, Push/Pull, DME in the model; EXTRUDE,
REVOLVE in the Parts editor; Make parts from regions below):

- **Click** a region: it alone is picked (as today).
- **Shift+click** (or **Ctrl+click**, ⌘ on a Mac; both, as Inventor and Fusion accept either) a region **adds** it; on a region
  already picked it **takes it off** (deselects it). **Ctrl+Shift+click** only takes off (never adds), for a dense sketch.
- **A drag box** with Shift adds every region wholly inside it; with Ctrl+Shift takes them off.
- **Picked regions are filled** in the selection colour with their outlines drawn strong; the region under the cursor lights
  lighter, with a **+** or **−** beside the cursor saying what a click would do. A chip says *3 regions, 12.40 m²* and offers
  **Clear**. **Backspace** takes off the last one picked; **Esc** clears the picks, a second Esc ends the command.
- **Neighbouring regions picked together are merged** into one profile before the solid is made (their shared edges dropped), so
  two halves of a rectangle extrude as one body, not two touching ones; regions apart stay separate profiles of the same step.
  A region inside a picked one (an island) stays a **hole** unless it is picked too, then it fills.
- **Enter** (or a right click, as Inventor's *Continue*) accepts the picks and goes on to the distance, axis or path.
- The picks are kept by **a point inside each region and the sketch's ids**, so a step remade after its sketch changes finds its
  regions again (the stable-reference idea of the Studio steps, `SubSteps`); a region no longer found is a Problem naming it,
  never a silent change.

## 2. What the picked regions become

The command's bar (and its keywords) says what to do with the picks, the same words in the model and the Parts editor:

| Choice | Keyword | Result |
|---|---|---|
| **Join** | J | added to the solid or body picked (or the one the sketch lies on) |
| **Cut** | CUT | taken away from it |
| **Intersect** | INT | only what it shares with it is kept |
| **New solid** | NEW | one new solid (or body) of all the picks |
| **A solid each** | EACH | one new solid (or body) for each separate profile |

One command, one undo step; Adjust last opens after it with the distance (and the choice).

## 3. Parts that follow a master sketch

**Make parts from regions** (Studio → Parts, MPR): pick a sketch's regions (the rule of §1), then choose:

- **One part, a body each:** a new part whose bodies are the profiles picked (merged where they touch), each with its operation;
- **A part each:** a separate part (a family of its own) for each profile or for each group the user names in the chip
  (Shift-picks gathered as *Group 1*, *Group 2*: **New group** in the chip, or G);
- **Into a part:** the profiles added as bodies of an existing part.

Each part made this way **stays linked to the master sketch** (Inventor's skeleton modelling and *Make Components*, FreeCAD's
shape binders): its body's profile is not a copy but a reference to the master's regions (their points and sketch ids, §1). Changing
the master sketch (a line moved, a dimension changed) rebuilds every linked part, in the same undo step as the change, their
GlobalIds kept. The master's **dimensions** can be published as the linked parts' parameters (a dimension named `W` in the master
becomes `W` of each part, read from it), so a change in one place resizes all of them.

- **Breaking the link:** *Unlink from master* on a part copies the profile in, as *Make part from sketch* does today.
- **A region lost** (the master changed so a picked region no longer exists): the part keeps its last body, is marked as such in
  Problems, and *Re-pick regions* opens the master with its old picks shown dashed.
- **Where a master may be:** a drafting sketch on a plan, section, elevation or reference plane (as *Make part from sketch*), a
  Studio sketch, or a sketch of a part (a part whose own sketch is the master of its bodies: the in-part case, §1 and §2 only).
- Placed instances follow their part as any family's do; the master can live in the project or in a library file with the parts.

## 4. Stages

| Stage | What |
|---|---|
| **R1** (built 29.12.2026, decisions 5022–5025) | §1 in the model: several regions for Push/Pull, DME and EXTRUDE on the level and on faces; Shift/Ctrl add or take off, Ctrl+Shift takes off, Backspace, Clear, the fill and the +/− cursor; neighbours merged, islands as holes unless picked; New, Join, Cut and EACH |
| **R2** (built 29.12.2026, decisions 5026–5028) | §1 and §2 in the Parts editor: EXTRUDE and REVOLVE on a part's sketch with several regions, the five choices, the picks kept by point and sketch ids and found again when the sketch changes |
| **R3** (built 29.12.2026, decisions 5029–5032) | §3: Make parts from regions (one part, a part each, groups, into a part), the link to the master, rebuild on change with GlobalIds kept, published dimensions as parameters, Unlink, Re-pick |
| **R4** (built 29.12.2026, decision 5033) | REVOLVE, SWEEP and LOFT taking several regions as profiles where it makes sense; the guide's pages and scenes (EN, RO) at every stage |

## 5. Tests

R1: a rectangle split by a line, both halves Shift-picked → one body of the whole area; the same with one taken off → half;
Ctrl+Shift never adds; an island left out is a hole, picked it fills; EACH gives as many solids as separate profiles; one undo
step. R2: the picks found again after a dimension change; a lost region is a Problem. R3: three parts from one master, a master
dimension changed → each part's volume follows, GlobalIds unchanged; Unlink stops following; a parameter published from the
master read by each part. Guide scenes drive Shift-pick, take-off and the master change.
