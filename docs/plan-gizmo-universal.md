# One gizmo for transforms in 3D (proposed 29.12.2026; stages 1 and 2 approved and built 29.12.2026, decisions 4945–4946; stage 2b built 01.01.2027, decision 5315)

The owner's request (29.12.2026): "a universal tool like Blender's or Rhino's: a widget with the three orthogonal axes and the
rotation rings, with numeric input for the Studio tools (move, rotate), so the user sees clearly and picks the direction of the
transform while editing in 3D."

## 0. What exists

The 3D view's gizmo was built on 16.12.2026 (decision 3726, `docs/plan-3d-modelling.md` stage D; in-app idea #322, forum topics
541 and 506): `ui/src/viewport/gizmoModel.ts` (its rules, tested), `ui/src/viewport/Gizmo3D.tsx` (the overlay),
`ui/src/modules/studio/SubGizmo3D.tsx` (arrows on picked edges and vertices). Arrows and plane squares move
(`element.transform` move), the upright ring turns any element, the red and green rings and the scale cubes are offered through
a module's `gizmo3d` hook (Studio adds `rotate` / `scale` steps). Values are typed while dragging or after a click on a handle;
Shift steps turns by 15° and scales by tenths; Ctrl at the release copies; the white dot sets the pivot; World / Local / Plane.

What keeps it from being the universal tool asked for:

1. It is **off by default** (`Display.gizmo3d`, View → Gizmo, Preferences → Mouse) and nothing on the 3D view shows it exists.
2. **Move and Rotate do not use it.** In 3D they take a base point and a second point by clicks; the gizmo is a separate way.
3. The red and green rings are only for **Studio solids**; other elements turn about the upright only (their placement is in plan).
4. Picked **edges and vertices** have arrows only: no rings, no planes, no scale about the pivot.
5. No **persistent numeric box** (Rhino's Gumball): the absolute position and angles, edited before and after.
6. The **pivot** is the selection's middle or a point dragged; no bounding-box choices, active element or typed point.

## 1. Stages

### Stage 1: on where it is wanted, and seen (built)

- `Display.gizmo3d: boolean` becomes `gizmoMode: 'off' | 'studio' | 'always'`, default **`'studio'`**: the gizmo shows when the
  Studio ribbon tab is active or when every selected element is a Studio solid (or a Studio sub-pick is active). A stored
  `gizmo3d: true` reads as `'always'`; a stored `false` reads as the new default `'studio'` (the old default was written with
  every display change, so an explicit "off" cannot be told from it; said in the release notes).
- View → Gizmo becomes a submenu or a three-way choice (Off / In Studio / Always); Preferences → Mouse the same select.
- A **gizmo button on the 3D view's bar** (beside Display) shows the mode and cycles it; its tooltip names the mode and the
  shortcut. The shortcut is assignable in the keyboard shortcuts (**Gizmo: next mode**), none by default unless free.
- Nothing else changes: grips, Move, Rotate and the existing handles behave as today.

### Stage 2: Move and Rotate through the gizmo in 3D (built)

When **MOVE** (M), **COPY** (CO) or **ROTATE** (RO) starts in the 3D view with a selection (or the selection is made at its first
prompt), the gizmo stands on the selection with only that command's handles: arrows and plane squares for Move and Copy, the
rings for Rotate (red and green only where the selection's module can turn it, as today). The prompt says so: *Pick an arrow,
a plane or a ring, or type X, Y or Z; or click a base point*.

- **Choosing the direction:** click an arrow, a square or a ring; or press **X**, **Y** or **Z** (Blender's keys) to hold that
  axis, **Shift+X/Y/Z** to hold the plane without it; pressing the same key again holds the gizmo's **Local** axis instead of
  the world's, a third time lets go. The held axis is drawn long and bright through the pivot, the others dimmed. The arrow
  keys keep their current meaning (→ red, ← green, ↑ blue).
- **The value:** move the mouse (the preview follows along the held axis or plane, with the model's snaps), or type a distance,
  `a, b` in a plane, or an angle, and press **Enter**. `dx,dy,dz` typed with nothing held is the move itself, as today.
- **The keys are taken only while the command's input box is empty** and the command is at its first or second prompt in the
  3D view, so a keyword (Copy's `M`ultiple, Move's `C`opy) or a typed coordinate never loses a letter; a command that already
  uses X, Y or Z as a keyword keeps it (checked command by command, listed in the tests).
- **Extend, never break:** clicking a base point instead runs the command exactly as today (two clicks, typed points, snaps).
  In plans, sections and sheets nothing changes.
- One undo step per command; **Adjust last operation** opens after it with the same values (distance along the axis, or the
  angle), as for the click-made command.
- Copy keeps its count (`*N`, `/N`) after the direction is chosen.

### Stage 2b: the arrows, Blender's way (built 01.01.2027, decision 5315)

The owner stopped a tutorial film at *move edges* (01.01.2027): "the widget with arrows does not work as I want: I should be able
to drag an arrow, or select the arrow and give the Move command with a numeric value, as in Blender." What was wrong, found in the
app (a scripted run on a box's corner, edge and face, a whole Studio solid and a coffee table):

- **The arrows were hard to hit.** `.grip3d`'s CSS stroke and fill overrode the SVG attributes of the transparent 10 px hit line
  (CSS beats presentation attributes), leaving a line 1.6 px wide to catch (measured: 2 px beside the arrow the press went to the
  model, or on a selection to a ring) and painting the tips the panel's colour; the rings' hit paths were filled the same way, so
  their whole disc took presses meant for the arrows or the model inside it. A press just off the line missed and, on a sub-pick,
  a digit typed next started a quick tool (5 → Opening).
- **A click on a sub-pick's arrow started a held move** that followed the mouse, the gizmo gone, nothing showing an axis was chosen;
  Move (M) then began again without it. On a selection, a click opened a box that took the focus: M typed an "m" into it, and
  leaving the box dropped the choice.
- **A value typed on a sub-pick's held axis** was read as a distance toward the pointer, not signed along the arrow (500 typed with
  the pointer below the corner moved it 0.5 m down); during a drag Esc first only cleared the value; a right click did nothing.
  Elements' drags already took a typed value exactly.

What is built (`gizmoModel.ts`: `useGizmoAxis`, `toggleActive`, `activeFor`, `holdOfActive`, `typedTaken`, `typedBy`;
`Gizmo3D.tsx`; `SubGizmo3D.tsx`, `SubMove3D.tsx`, `subMoveStore.ts`: `signedTarget`, `subTargetKey`; `SubPick3D.tsx`):

- **Drag an arrow** (or a square): the move follows live with the snaps and, on a sub-pick, Move's preview and refusals; let go,
  one undo step. `studio.moveSub` is now adjustable (**Adjust last operation** offers its displacement, `AdjustLast.Commands`), as
  `element.transform` already was.
- **Typed while dragging**: digits, `-`, decimal marks and units go to the drag (the value owner, decision 378), shown beside the
  gizmo (`500 → 0.50 m`); the distance is exact and signed along the arrow; Enter makes it, Backspace edits, Esc or a right click
  cancels everything.
- **Click an arrow** (no drag: within the hand's wobble, 5 px on a sub-pick as decision 5314 set it, 3 px on a selection): it becomes the **active axis** of that gizmo (the selection's ids, or the sub-pick's
  key), drawn bright with its axis dashed through the pivot, the others dimmed, the pick kept. A value typed then (begun with a
  digit, a sign or a decimal mark, so M or R stay shortcuts) moves along it: on a selection it shows beside the gizmo and Enter
  applies it; on a sub-pick the first digit begins the move held on the axis, so the faces follow as it is typed. **Move** (M, the
  ribbon's, the Picked bar's, MOVE) begins held on it (`holdOfActive`; `beginSubMove` takes the lock). The same arrow again, Esc,
  or another selection lets it go. A plane square works the same with `a, b`. Rings and scale cubes keep their click box.
- **Inside Move or Copy**, a click on an arrow or square holds that direction, as X, Y, Z do.
- **Easy to hit**: an 18 px screen-space band along each arrow and a 13 px round tip (`.gizmo3d-hit`, `.gizmo3d-tip`); over a gizmo
  handle the sub-pick lights nothing and a press never picks what is under it.
- Kept: the base-point click, X/Y/Z, the arrow keys, `dx,dy,dz` typed, Tab, Alt, the value typed after a drop; and decision 5314's
  faces moved by the arrows (a face's active axis takes a typed distance; Move on a face's chip stays Push/Pull's).

Not done: plane squares on a sub-pick (a move held to a plane is not in `Lock3` yet), the active axis on a ring (stage 4).

### Stage 3: tilting what is not a Studio solid (proposed)

The red and green rings for furniture, Studio parts placed in the model, columns and beams, where their IFC placement allows a
full 3D axis (`IfcAxis2Placement3D`). Engine work: `element.transform` rotate about any axis for the classes that keep a 3D
placement, refused with a reason for those whose geometry is built in plan (walls, slabs, roofs).

### Stage 4: rings and scale on edges and vertices (proposed)

`studio.moveSub` takes a transform (a turn about the pivot's axis, a scale about the pivot) as well as a vector; the gizmo on a
sub-pick shows rings and planes. The same refusals as a move (a face turned over, the solid crossing itself).

### Stage 5: the numeric box (proposed)

A small box beside the gizmo (Rhino's Gumball, Blender's N panel): the pivot's X, Y, Z and the selection's turn about each axis,
absolute, typed before a move or after it; each change one undo step, merged into Adjust last when it follows the step.

### Stage 6: pivot choices (proposed)

The pivot at the selection box's middle (today), its base middle, a corner of it, the active (first) element's own origin, or a
typed point; kept per session, shown under the gizmo with World / Local / Plane.

## 2. Tests

Stage 1: `display.test.ts` (the old key read both ways, the default), the Studio rule (tab or selection) in `gizmoModel.test.ts`.
Stage 2: the keys held and released (X, X again, X a third time, Shift+X), refused while the input box holds text, the commands'
keywords untouched, the click path unchanged, one undo step, Adjust last's values. Guide: views.md "The gizmo" and studio.md,
EN and RO, with their scenes; new strings in every language.
