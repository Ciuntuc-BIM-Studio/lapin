# The Parts editor

Decision 1068 (04.12.2026). The user's request: repair what the analysis of the part edit mode found, and turn it into a family editor, called the **Parts editor**, familiar to whoever comes from Revit or Inventor, driven from the object's parameters, with formulas in the parameters controlling the geometry, and a library of parts to reuse, reached from the Library section. It builds on `docs/plan-studio-parametric.md` (decisions 517, 520, 632, 633): one class of part, sketches with constraints, the parameter table.

## 1. What was wrong

Measured on a new project (04.12.2026):

1. A step (fillet, push/pull…) done in the edit mode stayed on the one placed object: other objects, new ones and the `.lapinpart` did not have it.
2. A step lost its edge when a parameter changed the part ("its edge is gone").
3. A body from a sketch with a circle inside a rectangle came out solid: the interface never asked for holes.
4. New sketches lay only on the origin planes (no offset in the interface).
5. The part's IFC class, changed, did not reach the objects already placed.
6. A body could only be an extrusion; there was no cut between bodies, no material per body, no duplicate.
7. Editing a part nobody placed left an object at the origin.

## 2. The model

A part's definition (`def`) gains, every field optional, so saved parts read as before:

- `bodies[]`: `op` (`extrude` by default, `revolve`, `sweep`, `loft`), `mode` (`new` by default; `join` unites it with the body before it, or the one named by `of`; `cut` takes it away from every body before it, or from `of`), `symmetric`, `angle` and `axis` (revolve), `path` (sweep), `profiles` (loft), `holes: "auto"` (every closed outline inside the body's own is a hole, also one drawn later), `material`.
- `features[]`: the part's own steps, in the part's frame, with what Studio's steps hold; any number may be a formula. `on` names the body. A picked face or edge is kept with **anchors** on the corners of the body it was picked on, so it follows the parameters.
- `sizes[]`: `{name, values}`, named sets of instance values (Revit's family types, Inventor's iPart rows). A placed part may name one (`size`); its own `values` go over it, it goes over the defaults.

Steps a placed object already has of its own stay on it. Outside the Parts editor a step is still the object's own.

## 3. Commands

`partId` is the part or a placed part. Each command is one undo step and refuses what would not build.

| Command or query | Arguments |
|---|---|
| `studio.addPartBody` | `{partId, sketchId, op?, mode?, of?, depth?, symmetric?, angle?, axis?, path?, profiles?, shape?, holes?, material?, name?, when?}` → `{name}`. `axis`: `"u"`, `"v"` (the sketch's own axes) or a line's id in the sketch. `path`: `{sketch, shape?}`. `profiles`: sketch ids after `sketchId` |
| `studio.updatePartBody` | `{partId, name, …the same fields, newName?}`; null clears |
| `studio.movePartBody` | `{partId, name, to}` |
| `studio.updatePartSketch` | `{partId, sketchId, name?, plane?, offset?: [x, y, z]}`, numbers or formulas; null clears the offset |
| `studio.addPartStep` | `{partId: a placed part, feature}`, the feature as `studio.addFeature` takes it, in world coordinates |
| `studio.updatePartStep`, `movePartStep`, `removePartStep` | `{partId, index, set}`, `{partId, index, to}`, `{partId, index}` |
| `studio.addPartSize`, `updatePartSize`, `removePartSize` | `{partId, name, values?}`, `{partId, name, newName?, values?}` (a value null goes), `{partId, name}` |
| `studio.setPartSize` | `{ids, size: name or null}`: the objects take it, their own values for what it sets dropped |
| `studio.duplicatePart` | `{id, name?}` → `{id}` |
| `studio.openPartEditor` | `{typeId, storeyId}` → `{id, temporary}`: a placed part to edit on; with none, a temporary one |
| `studio.closePartEditor` | `{id}`: a temporary one removed (others left). One left in a saved project goes when it opens |
| `studio.partTree` | body steps also carry `body: {name, op, mode, of, depth, symmetric, angle, axis, path, profiles, holes, material, when}`; the part's own steps `partFeature: index` and `data` (the step as stored), the object's own `feature` as before; sketches carry `offset`; the tree carries `sizes`, `size` and `temporary` |

## 4. The interface

- **Parts editor** is the name everywhere (the Studio ribbon, the Library, Properties, Tab, a double click).
- A bar over the view: the part's name, its **size**, **Show model** (off for a part opened from the library), **Save to library**, **Finish**.
- The tools in the order Inventor has them: Sketch; Extrude, Revolve, Sweep, Loft; Fillet, Chamfer, Push/pull, Shell, Mirror, Array; Parameters.
- On the left the **browser**: origin, then the bodies with their sketches under them, the steps, the elements.
- On the right **Parameters**, always there: name, value, formula, as Revit's Family Types, with sizes as rows to choose, and a live change of the geometry on every value.
- In a sketch's dimension, `Width = 1200` makes the parameter and binds the dimension to it.
- **Library**: the Catalog tab of the browser becomes **Library**; its parts, the project's and the kept ones, have pictures, *Place*, *Edit*, *Duplicate*, *Save to library*.

## 5. Not in this stage

Model links (P2) and parts in parts (P4) of `docs/plan-studio-parametric.md`.
