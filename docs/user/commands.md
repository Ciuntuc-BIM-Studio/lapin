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
