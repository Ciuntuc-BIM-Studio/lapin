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

## Help on the command line

Type **HELP** and press <kbd>Enter</kbd>: it asks which command, and you type its word (any of its words, Rhino's too, such as `Sweep1`) and press <kbd>Enter</kbd>. It then writes the command's words, where it runs and what it asks, one prompt after the other. <kbd>Enter</kbd> with no word lists every command with its words. `?loft` does it in one go. The words are the same ones the command line suggests as you type: the suggestion for a command shows its other words, and the key of its button.

![HELP Sweep1 in the prompt history: the command's words, where it runs, what it asks](shots/commands-help.webp)

## The Studio tab and the Draft tab

The **Sketch** group of the **Studio** tab starts the commands above:

- **Line**, **Rectangle**, **Circle**, **Offset** and **Polyline**, the **3-point arc**, and **Trim**, **Extend** and **Fillet** under **Sketch edits**, in the view in front of you: in a plan, a section or an elevation they are the commands of the Draft tab, drawing in that view; on a work plane in 3D they draw on it.
- In the 3D view with no work plane (no face sketched on, no reference plane active), the Line, Rectangle, Circle and Offset buttons draw straight on the face under the cursor, as in SketchUp ([Sketching in 3D](studio.md#sketching-in-3d)).
- Their keys, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> and <kbd>KO</kbd>, stay as they were.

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
