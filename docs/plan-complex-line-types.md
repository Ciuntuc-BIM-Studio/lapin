# Complex line types: texts, shapes and runs along a line

Forum topic 372 (ravk, 0.1.2557 web): AutoCAD's ZIGZAG, BATTING and GAS_LINE came into Lapin as dots or without their text, and
the line editor could only make dashes. Decision 1110.

## What a line type is now

A line type (`LineTypeDef`, kept in the drafting standards' `lineTypes`) is its dashes (paper mm, dash then gap) and, when it is a
complex one, its **elements** (`LineElement`) and a **repeat**:

```json
{ "name": "Gas main", "dashes": [12, 8], "elements": [{ "kind": "text", "text": "G", "at": 14, "size": 2.5, "y": -1.25 }] }
{ "name": "Membrane", "dashes": [], "elements": [{ "kind": "band", "size": 1.5, "length": 6 }] }
```

- **Marks** (`text`, `circle`, `cross`, `tick`, `box`): laid once per repeat of the pattern at `at` mm along it, moved `x` along and
  `y` to the left, turned `rotation`° `relative` (with the line, AutoCAD R=), `upright` (U=) or `absolute` (A=). A text is the
  project's drafting font at `size` mm; it is always kept readable unless absolute (Turning). `fill` fills a circle or a box.
  The repeat is the dashes' length, else `repeat`, else 20 mm; with no dashes the line under the marks is solid.
- **Runs** (`zigzag`, `wave`, `batting`, `band`): take the line's place along its whole length, `size` across, `length` a cycle.
  Batting is the BATT hatch's construction (`BattHatch.Strokes`) between faces `size` apart; the band is two edges and its cycles
  half filled. A run's cycle is stretched so a whole number fills the line: it ends cleanly at both ends.

Lapin ships three complex types beside its dashed ones (`LinePatterns.Builtin`): **batting**, **zigzag**, **waterproofing**. A
project's type of the same name is drawn instead (the narrower wins; a project that already had an imported ZIGZAG keeps it).

## One implementation

`Lapin.Drawing.LinePatterns.Lay(path, def, unitsPerMm, font)` lays a type along a polyline: the dashes as solid strokes (so a text
sits in its gap whatever the renderer), runs and marks as strokes, fills and texts. The path is a **mitred frame**: a point s along
and y across is mapped through each vertex's mitred normal (lengthened so an offset of a straight piece is the exact mitred
offset), strokes broken at the path's vertices, so runs turn a polyline's corners and follow an arc's chords (Chords). Along a side
the frame is square to it; it turns only in a short stretch either side of a corner (the pattern's half width · tan of half the
turn, at most half the side), so a run's loops and a band's stripes stay square to each side (forum topic 372 post 3, decision
2370: the corner's normal had been blended over the whole side, shearing them towards each corner). Used by:

- drafted shapes (`Drafts.Marks` → `ViewMark.Patterned`), their own line type or their layer's;
- elements' lines styled by object styles, Visibility / Graphics, linework, materials' lines (`Pens.Of`: `ResolvedLine.Complex`;
  the pen's segments chained through shared ends, `LinePatterns.Chain`, then laid by `LinePatterns.LayPen`);
- the editor's preview (`standards.lineTypePreview`).

Plans, sections, drafting views, sheets, PDF, SVG and the screen all draw these pens, so a line prints as it shows. DXF writes
the laid strokes, texts and fills (no dashes, no LTYPE of its own for a complex type). A type of dashes alone is unchanged: its
dashes still go to the renderers.

## .lin

`LinFile.Parse` keeps text elements (`["GAS",STANDARD,S=2.54,R=0.0,X=-2.54,Y=-1.27]`: S the height, R/A/U the turn in degrees,
radians `r` or grads `g`, X and Y the offsets, all in the file's unit) at their place along the pattern (shifted with Lapin's
normalised start). Shapes of AutoCAD's own `ltypeshp.shx`: ZIG → zigzag (a cycle per ZIG, S across: acadiso ZIGZAG → 5.08 across,
10.16 a cycle), BAT → batting (the pattern's length across: acadiso BATTING → 10.16 mm), BOX → box, CIRC1 → circle, TRACK1 →
tick. Any other shape is named (`unknown`, shown in the import list as *shapes left out*) and its type keeps its dashes.
`LinFile.Write` writes texts in AutoCAD's syntax and marks and runs as the nearest ltypeshp.shx shape (a wave as ZIG, a cross as
TRACK1); a waterproofing band, which AutoCAD has no shape for, as dashes of its filled half, with a comment. ZIGZAG and BATTING
written by Lapin are acadiso's own lines again.

## Stage 1 (built, decision 1110)

The model and its JSON (`elements`, `repeat`; `.lapinstandards`, libraries and extensions carry them as the standards do),
`LinePatterns`, drafting and element lines, the .lin import and export, the editor (Elements: add, remove, order, fields per
element; Solid line under the marks; Repeat mm; the engine's preview round a bend), the three built-in types, tests
(`ComplexLineTypeTests`), the guide (Drafting → Line types, EN and RO) and its scene `line-types-complex`.

## Sizes on paper or on the model (decision 2371)

A type's `sizing` is paper (none, the default: its millimetres printed the same at every scale, as AutoCAD through a layout
viewport) or `model` (millimetres of the model, growing and shrinking with the view's scale, as AutoCAD's model space and the BATT
hatch: a batting as wide as its insulation). `Lay(…, scale)` turns a model type's millimetres into drawing units with the view's
scale; a text's height on paper follows. Pens stay paper widths (ISO 128). A per-line scale (AutoCAD's CELTSCALE) is not built.

## Stage 2

1. **User-drawn shapes as elements**: a saved symbol (Symbols) laid as a mark, its size the symbol's at 1:1 paper (the standing
   rule: what users can draw, they configure by drawing).
2. **DXF with complex LTYPEs**: today DXF writes the laid geometry; AutoCAD users may prefer the line as one entity with a complex
   LTYPE (text elements, and ltypeshp.shx shapes by name) — an option in the DXF export.
3. **SHX reading**: AutoCAD's compiled shape files are a public format (SHP source documented, SHX compiled); reading the shapes of
   an office's own .shx would let any custom complex type come in drawn as in AutoCAD.
4. **Everywhere else a line type is named**: grid axes, dimension and extension lines, callout and inset frames, hatch lines, MEP
   systems' lines draw dashes only (a complex type there draws its dashes, or solid): lay them too where it makes sense.
5. **DXF/DWG import** of entities on a complex LTYPE: read the LTYPE's text and shapes as .lin does.

## Open questions, with recommended answers

1. *Text in "relative" mode drawn right to left: AutoCAD writes it upside down, Lapin turns it over.* Recommended: keep it readable
   (as every drawing text in Lapin); "absolute" stays exactly as given.
2. *How wide is AutoCAD's BATTING on import?* Its BAT shape has no public size; Lapin takes the pattern's length across (10.16 mm
   in acadiso). Recommended: keep, the user sets Size to the insulation's thickness at the view's scale (or uses Lapin's batting).
3. *Should a run's cycle scale with the line (whole cycles) or keep its length (cut at the end)?* Recommended: whole cycles (clean
   ends, as the BATT hatch fits whole loops); marks and dashes keep AutoCAD's behaviour (cut at the end).
4. *Lapin's built-in names (batting, zigzag, waterproofing) collide with AutoCAD's ZIGZAG and BATTING by name (case aside).*
   Recommended: a project's own of that name wins (no rename on import), as now.
5. *Complex types in model lines' hidden/overhead roles?* They are laid like the others. Recommended: keep; a style decides.
