# Rich text on views and sheets

Forum topic 409 (ravk, 07.12.2026): edit text in place on the plan or the sheet, resize its box there, and a small toolbar —
style, size, colour, bold, italic, underline, alignment, bulleted and numbered lists, indent, subscript, superscript,
symbols, clear formatting. The remaining items of GitHub issue #95 are the same list. Proposed in decision 1673; the bug
he reported (a text's own height not going back to its style's when cleared) is fixed separately.

## What a text has today

`Lapin.Drafting/Texts.cs` (decisions 1310, 620; forum topic 148, GitHub #95):

- a point, an angle, a text style (font, height, colour, bold/italic), its own height (`textHeight`);
- a **width**: the lines wrap in a box (Text box tool), aligned left, centre or right; nine **anchors**;
- formatting of the **whole** text: bold, italic, underline, overline, strike;
- a frame (colour, pen), a mask (opaque background) and a margin;
- a leader; live `{…}` tokens on sheets (`{sheet.number}`) and formulas;
- everything drawn by the engine (screen, sheets, PDF with embedded fonts, DXF as MTEXT);
- edited in the properties panel (a text tag also by a double-click on it).

What is missing: formatting a part of the text (one word bold), colour and size per run, lists and indents,
sub/superscript, a symbol picker, editing on the drawing itself, and dragging the box's width there.

## The model: runs, not markup

A text keeps `text` (plain, as today: search, tokens, schedules and old builds read it) and gains an optional `rich`:
paragraphs, each `{align?, list?: bullet|number, level?, indent?}` with runs `{t, b?, i?, u?, o?, s?, sub?, sup?, color?,
height?, font?}`. Without `rich`, a text is exactly what it is today (extend, never break). `text` is always the plain
concatenation, rewritten with `rich`, so an older build shows the words without their formatting.

- The engine lays out runs: each run measured with its own font, height and weight (`TextMeasure`, the PDF's metrics),
  wrapped across runs at the box's width; sub/superscript at 0.6 × height, raised or lowered by 0.33 / 0.25 × height;
  list markers (•, –, 1., a.) hanging at the indent; indent steps of 2 × height (a style value).
- PDF: one text object per run (fonts already embedded); SVG: `tspan`s; DXF: MTEXT inline codes (`\L…\l` underline, `\O`
  overline, `\K` strike, `\H` height, `\C`/`\c` colour, `\f…|b1|i1;` font weight, `\S^…;` stacking for sub/superscript,
  `\pxi…,l…;` paragraph indents for lists), which AutoCAD and BricsCAD read; DXF import reads them back into runs.
- Tokens `{…}` stay live inside runs; a token's value takes the run's formatting.

## The editor

- **In place**: double-click a text on the view or sheet (or Enter on a selected one) opens an editor over it, at its
  size and angle (turned texts edited level, then turned back), the drawing dimmed around; Esc cancels, Ctrl/⌘+Enter or a
  click outside commits as one undo step. An HTML `contenteditable` layer in the canvas, mapped to runs; the engine still
  draws the text once committed, so what prints is the engine's.
- **The box**: grips at the box's sides while editing or selected: drag to change the width (the lines rewrap live);
  Ctrl/⌘-click a side grip to take the width off (no wrapping).
- **The toolbar** (floating above the editor; the same buttons in the properties for a whole text): text style, height,
  colour; B, I, U, O, S; sub, sup; align left/centre/right; bullets, numbers, indent −/+; Symbols… (°, ±, Ø, ², ³, ‰, ≤,
  ≥, ×, µ, Ω, Δ, ∑, ←→, and the user's own list in the drafting standards); Clear formatting (the selection back to the
  style). Keyboard: Ctrl/⌘+B, I, U, Ctrl/⌘+= (subscript), Ctrl/⌘+Shift+= (superscript), Tab / Shift+Tab in a list.
- Selecting several texts and using the properties applies whole-text formatting as today.

## Stages

- **T1 — in-place editing and the box grips**, plain text: double-click to edit on the drawing, width grips.
- **T2 — runs**: bold, italic, lines, colour, height, sub/superscript per selection; the engine's layout by runs;
  PDF, SVG and DXF MTEXT codes; the floating toolbar.
- **T3 — paragraphs**: alignment per paragraph, bullets, numbering, indents; DXF paragraph codes.
- **T4 — symbols and clear formatting**: the symbol picker with the user's list; Clear formatting.
- **T5 — the same editor** in table cells (`docs/plan-drafting-tables.md`), title-block texts and text tags.

## What is built (09.12.2026, forum topic 409 post 3: ravk asked again for editing on the canvas, not in a small box)

- **T1** (decisions 2357–2358): in place on plans, sections, elevations, drafting views and a sheet's paper; double-click or
  Enter; the Text, Text box and Leader note tools open the same editor where the text goes (the "What it says" box is gone
  from them); side handles in the editor and side grips on a selected text (`drafting.setTextWidth`); turned texts edited
  level; a text too small on the screen shown larger while edited. On a sheet the paper is opened first (Annotate, or a
  double-click outside the views), then the text.
- **T2–T4** (decisions 2359–2362): `rich` as above; the engine's layout by runs; DXF MTEXT codes written and read back (lines
  along words stay lines in DXF; `\L \O \K` are read, not written); the toolbar with style, height, colour, B/I/U, alignment,
  lists, indent, sub/superscript, symbols and Clear formatting. Paste keeps bold, italic, underline and lists (recommendation 2).

What is left:

- **T5**: the same editor for text tags (they still ask in a box on a double-click), table cells (their own editor) and
  title-block texts; a tag's `{fields}` would need the editor to show fields as chips.
- The user's own symbol list in the drafting standards; per-run fonts (recommendation 1: not yet); overline and
  strikethrough per run are in the model and drawn, but not on the toolbar (whole-text ones are in the properties).
- A double-click on a text in the sheet view itself (not its paper) opening the paper and the editor in one go.
- Word-level wrapping in the editor is the browser's (Helvetica), the drawing's the engine's: a line may break one word
  differently until the text is kept.

## Open questions for the user

1. Fonts per run, or only the text style's font with weight, size and colour per run? Recommended: the style's font only
   at first (the PDF embeds only the faces Lapin ships); fonts per run with stage T5.
2. Paste from Word or the web: keep bold/italic/lists, or plain text? Recommended: keep bold, italic, underline and lists,
   drop the rest.
3. The editor on a turned text: edit it level (simpler, clearer) or turned? Recommended: level, as AutoCAD does.

## Proposed: forum topic 409 post 6 (Leo9idas, "Text & Annotation Object System", 10.12.2026; decision 2589)

What the proposal asks that Lapin has: the properties panel with the whole text, in-place editing, width grips, `{…}` tokens
and `{= …}` formulas, backgrounds and frames, visibility by view. Easy/Advanced modes are not needed (the small toolbar and
the panel are the two). Taken, after T5, as stage **T6 — associated text**:

- **Fields from an element**: a text can insert a value of a chosen element or the project (`{element.Name}`, a property set
  value, a quantity) shown as a chip in the editor, kept live; the same chips as T5's tag fields.
- **Number format on a field or formula**: unit, precision, rounding, prefix and suffix, defaults as today's output (local
  notation stays configurable).
- **A rotation grip** on a selected text, with the typed angle.
- **Not now (ideas)**: text on a 3D face (host face reference, billboard, extruded text). Today's texts are drawing
  annotations; extruded text is a Studio solid. A model annotation object would be its own plan.

