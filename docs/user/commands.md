---
title: Commands and the command line's words
order: 81
summary: One set of drawing and modelling commands, typed with AutoCAD's or Rhino's names, started from Draft or from Studio, the same in every view.
---

## One set of commands

Drawing in Lapin is one set of commands, whether you draw a plan, sketch on a face in 3D or define a part. **Draft** and **Studio** start the same commands: the **Line** of the Draft tab, the **Line** of the Studio tab, <kbd>L</kbd>, **LINE** and Rhino's **Line** are one thing. Draw with the buttons, or type a word on the command line and press <kbd>Enter</kbd>.

Rhino's names are **aliases** beside AutoCAD's: they never replace a word you already type. <kbd>L</kbd> is still Line and <kbd>A</kbd> is still Arc, and the words you have given your own commands (**File → Preferences → Shortcuts**) are kept. The table below lists every command with its words; type any of them, in capitals or not.

<!-- commands -->

**Push/Pull** answers the word **PushPull** (and is the Studio tab's <kbd>PU</kbd>). **Booleans** take the selection: with Studio solids selected, **BooleanUnion**, **BooleanDifference** and **BooleanIntersection** (or **UNION**, **SUBTRACT**, **INTERSECT**) make the live boolean of Studio, with the first solid as the target; with drafted shapes selected, in a view, they add, subtract and intersect the shapes.

**MOVE** in the 3D view with an edge, a corner or a line across a face picked (**Select faces and edges**) moves it, the faces round it following; **MOVEEDGE** and **MOVEVERTEX** (Rhino's **MoveEdge** and **MoveVertex**) do the same, and with nothing picked they open the filter and move what you pick next ([Moving edges and vertices](studio.md#moving-edges-and-vertices)).

## Help on the command line

Type **HELP** and press <kbd>Enter</kbd>: it asks which command, and you type its word (any of its words, Rhino's too, such as `Sweep1`) and press <kbd>Enter</kbd>. It then writes the command's words, where it runs and what it asks, one prompt after the other. <kbd>Enter</kbd> with no word lists every command with its words. `?loft` does it in one go. The words are the same ones the command line suggests as you type: the suggestion for a command shows its other words, and the key of its button.

![HELP Sweep1 in the prompt history: the command's words, where it runs, what it asks](shots/commands-help.webp)

## The Studio tab and the Draft tab

The **Draw** group of the **Studio** tab starts the commands above:

- **Line**, **Rectangle**, **Circle**, **Offset** and **Polyline**, the **3-point arc**, and **Trim**, **Extend** and **Fillet** under **Sketch edits**, in the view in front of you: in a plan, a section or an elevation they are the commands of the Draft tab, drawing in that view; on a work plane in 3D they draw on it.
- **Direct input**, a button beside them, is the switch between drawing them SketchUp's way and as CAD commands ([below](#direct-input)). On in the 3D view, the Line, Rectangle, Circle and Offset buttons draw straight on the face under the cursor, as in SketchUp ([Sketching in 3D](studio.md#sketching-in-3d)).
- Their keys, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> and <kbd>KO</kbd>, stay as they were.

## Direct input

**Direct input** is a switch over the same commands, not other tools: **Studio → Draw → Direct input**, and a button on the work-plane chip and on the chip of a tool drawing in 3D. It is kept for this computer: on for the 3D view and off for the 2D views until you change it (the switch in front of you is the one of the view you are in).

- **On, in the 3D view**, Line, Rectangle, Circle and Offset (from either tab, typed as `L`, `REC`, `C`, `O` or `LINE`, or by <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) draw SketchUp's way: the cursor infers endpoints, midpoints, edges and the red, green and blue axes that lie in the plane (the arrows lock one), and a value is typed with no box clicked. A closed shape gets the push/pull arrow at once. Over a flat face the face is the plane; with a plane named as the work plane (**CPLANE**, **Pick a face**, a reference plane selected) they draw on it. Offset works on a face, so on a named plane it is the command's own OFFSET. While a sketch is open (Sketch on face, a part's or an outline's sketch) they stay the CAD commands, which keep its constraints.
- **Off**, they are the CAD commands alone: the snaps, ortho and tracking of a plan on the work plane, and the command line's own typed values. Only one of the two ways of snapping runs at a time.
- **Typed values** have two ways, and Direct input chooses which one reads what you type at a corner or a length:

| You type | Direct input off (the command line) | Direct input on |
|---|---|---|
| `1200,600` after a rectangle's first corner | the opposite corner at x 1200, y 600 | a rectangle 1200 wide and 600 high, toward the cursor |
| `@1200,600` | the size from the first corner | the same |
| `1200<30` after a line's first point | a point at 1200 and 30° from the origin | the next point, 1200 along 30° from the last |
| `r300` for a circle | not read | a radius of 300 |
| `1200` | a distance toward the cursor | the same |

`@` and `#` always mean the command line's, whatever the switch says.

![Direct input on: RECTANGLE with its first corner placed and its size typed as 3 m, 2 m; the chip shows the switch pressed](shots/commands-direct-input.webp)

## Work planes in 3D

In the 3D view a command draws on a **work plane**, and one chip at the top says which: *Work plane: Ground floor · Auto*.

- **Auto**, as Rhino's automatic construction plane and SketchUp's faces: with no plane named, a command's first point chooses the plane. Over a flat face of the model the chip already names the face's plane (*Wall 1, south face*); click, and the line, the rectangle or the circle is drawn on that face. In empty space it is the active storey's level. The plane chosen stays for that command and the ones after it; <kbd>Esc</kbd> with no command running goes back to auto. Hold <kbd>Shift</kbd> at the first click to keep the plane used before.
- A face's plane is made once. Picking the same face again (by the auto plane, **Pick a face** in the chip, Studio's **Plane on face** or **Sketch on face**) finds the plane already lying there instead of making another one.
- **CPLANE** (Rhino's word, or **WP**) names the plane, by its keywords: **Face** (click a flat face), **3Point** (the origin, a point on the x axis, a point on the plane), **View** (square to the camera in 3D; in a plan, a section or an elevation, the view's own plane), **Elevation** (the plane an elevation is drawn on: North, South, East or West), **Offset** (parallel to the plane drawn on now, at a distance), **World** (**Top**: the storey's level; **Front** and **Right**: through the origin), **Named** (a reference plane of the project, by its name or its number in the list), **Previous**, and **Auto** (<kbd>Enter</kbd>). A named plane stays until **×** in the chip. **Look at plane** turns the view square to it, **Open in 2D** opens it as a view. In a plan or a section, CPLANE opens the plane it makes. **UCS** keeps its meaning in plans.
- Studio → **Work planes** has **Work plane (CPLANE)** beside the other ways to make a plane.

![The auto work plane: the first point on the wall's face took its plane, and the chip names it](shots/commands-work-plane.webp)

### Purge unused planes

Before this version, picking a face made a new plane at every click. **Manage → Purge unused planes** (also under Studio → **Work planes**) lists the reference planes nothing is drawn on, hosted on or locked to, and that no sheet shows. Tick the ones to remove and press **Remove ticked**: one undo brings them back. Lapin never does it by itself.

![Purge unused planes: the planes nothing uses, ticked](shots/commands-purge-planes.webp)

## Hosted or free

What is drawn on a reference plane moves with it: move or turn the plane (its Properties, the gizmo) and its lines and the Studio solids sketched on it go too. A plane made on an element's face (by the auto work plane, **CPLANE Face**, **Pick a face** or **Sketch on face**) is **hosted** by that face: move or turn the wall, or make it thicker, and the plane follows its face, with everything on it, in the same undo step. If the face is gone (the wall deleted), the plane stays where it was and the solids on it say so.

Properties shows it in one row, for a drafted shape, a solid, a plane and an element linked to an axis or a plane: **Hosted on** *Brick wall 285, south face* (the plane it is drawn on), with two buttons.

- **Let go** (the command **DISSOCIATE**, or **LetGo**): it stays exactly where it is and stops following. Shapes and solids go onto a free plane of their own (not listed among the reference planes); a solid takes its whole sketch with it, its holes too. A plane let go stops following its face; an element is unlinked.
- **Host on…** (the command **REHOST**, or **HostOn**): click a flat face in the 3D view, or type a reference plane's name or number. What lies on that plane (within 1 mm, turned less than 0.1°) is hosted on it and follows it from then on. Further off, Lapin says how far and leaves it; type **P** (**Project**) at the prompt first and it is moved onto the plane along its normal.

Each is one undo step, and the shapes and solids keep their identity (their GlobalIds). Projects saved before this version keep their planes as they were: a face's plane made then stays free until you host it.

![Hosted or free: the sketch on the wall's face, Properties showing Hosted on with Let go and Host on…](shots/commands-hosted.webp)

## 3D commands in every place

**EXTRUDE**, **REVOLVE**, **SWEEP** and **LOFT** (and Rhino's **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft**) ask the same wherever you run them. Where you are decides what they make: in the model a Studio solid, in the Parts editor a body of the part, with **NEW**, **J** (Join), **CUT** and **INT** (Intersect) as keywords ([The Parts editor](studio-parts.md#the-parts-editor)). The Booleans do the same: Studio solids in the model, the part's bodies in the Parts editor. **SWEEP** also runs along edges of another element clicked in 3D, following it when it changes ([Making a solid](studio.md#making-a-solid)).

## Save as part and back

**SAVEPART** (Rhino's **Block**) makes the selection, made in place, one placed part; **EXPLODEPART** (**ExplodeBlock**) gives it back as plain solids and elements. **EXPLODE** with only placed parts selected does the same. Both are described in [Save as part and Explode part](studio-parts.md#save-as-part-and-explode-part).
