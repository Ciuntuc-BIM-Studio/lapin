# Adjust last operation

The owner's request of 28.12.2026, from Blender's *Adjust Last Operation* (F9) as Rust3D shows it: after a command, a small
panel at the view's bottom left shows the command's values; changing one does the command again, from where it started, in
place of what it did. Decisions 4801–4804. Built.

## How it works

- **The engine decides.** `Session.Execute` notes the step a command made when the command is adjustable and its arguments hold
  one of the values offered (`Session.AdjustLast.cs`, `NoteAdjustable`). The offer is live while that transaction is still the top
  of the history and its author is the caller (`LiveAdjustable`): anyone's edit after it (a guest's, a background delivery, a
  script's step), an undo, a redo, a new or opened project end it. Nothing is cleared by hand except on undo and redo (so a redo
  never offers again).
- **What is offered goes with every diff**: `DocState.Adjust` (`{command, label, seq, params: [{name, kind, value, min, max}], ids}`),
  computed per author (`StateFor`), so a shared session's guest sees only their own. `seq` is the step's sequence number, new
  at each adjustment; `ids` are the entities the step touched and those its arguments name (`id`, `ids`, `a`, `b`), at most 5000
  (else empty).
- **`doc.amendLast {args}`** (`Session.AmendLast`): each value checked against its kind and bounds (`AdjustParam.Check`: a count
  whole, a vector as many numbers as it had), merged over the arguments the step was made with, then `History.Amend`: the step's
  changes reverted, the command run again from that state through the same body as `Execute` (`CommandBody`: the handler, driven
  elements, follow-ups, type defaults, components), its new entities given the step's ids (`IdReuse.Of(step)`: by the same key as a
  notebook cell's re-run, decision 4330, else the n-th of their class, each put back at its place in the model), every reference to
  them in what the edit wrote rewritten (`TransactionBuilder.Reuse`). The new transaction takes the old one's place: one undo step,
  the same author. A throw, or new values that change nothing, put the step back as it was (model and history). The result's ids are
  rewritten through the renames, so a tool reading them gets the stable ids.
- **The journal** records an adjustment as the step's undo followed by the new transaction, which recovery replays as it replays
  any undo and edit (tested).
- **Shared sessions**: `doc.amendLast` is allowed to editors (`AllowedRemote`); the session itself refuses anything but the caller's
  own last step. The command adjusted is the one the caller already ran, so the host-only and extension checks made on it stand.
- **Large models**: an adjustment touches only what the step touched; `IdReuse.Of` reads the step's own changes, nothing searches
  the model. The diff is the fold of the step's undo and the new step (one diff, its elements rebuilt once).

## Which commands, which values

The declarative list is `engine/src/Platform/Lapin.Platform/AdjustLast.cs` (one `Adjust("command", Kind("arg", min, max), …)`
line each); `scripts/command-catalogue.mjs` reads it and writes each command's `adjust` into `catalogue.json`, which
`session.catalogue` serves (the MCP bridge and Python see it). A value is offered only when the command's arguments hold it.

| Command | Values |
| --- | --- |
| `drafting.offset` | distance (not an offset *through* a point, which has none) |
| `element.offset` | distance |
| `drafting.transform` | by (move, copy), angle (rotate), factor (scale); a mirror has none |
| `element.transform` | by (move, copy), angle (rotate) |
| `element.array` | count, step, fit, angle (polar), spacing (path), rows, rowStep, offset |
| `drafting.fillet` | radius |
| `drafting.chamfer` | d1, d2 (two lines), distance (every corner of a polyline) |
| `studio.pushPull` | distance |
| `studio.extrudeNew` | distance |
| `studio.lightString` | count, spacing, sag |

Kinds: length (metres, shown in the project's unit), angle (degrees), count (whole), factor, vector (lengths, X Y Z).

## The interface

`ui/src/shell/AdjustLastPanel.tsx` (docked `bl`, order 2), its logic in `ui/src/app/adjustLast.ts`: a value commits on Enter, on
leaving the field, or when a drag-to-scrub is let go (the shared `LengthField` / `NumberField`, one commit each); calls go one at
a time, values asked meanwhile merged into the next (`amendQueue`), so scrubbing never builds a backlog and the UI never waits.
The panel folds to its title (kept across steps), closes with its ×, and closes for that step when the selection names something the
step did not touch (an empty selection keeps it). **Shift+F9** (`app.adjustLast`) opens it with the cursor in its first field: F9
is the grid snap (AutoCAD's), so Blender's key could not be taken.

## Left for later

- An offset through a point offers no distance (its distance is worked out from the point); it could offer the distance it took.
- `element.transform`'s repeated copies (`repeat`: SketchUp's *N) offer the displacement, not the number of copies.
- More commands: wall and railing fillets and chamfers (`architecture.filletWalls`…), Studio's fillet/chamfer edge, the 3D array
  dialog's own commands, Divide/Measure counts. Each is one line in `AdjustLast.cs` once its arguments hold the value.
