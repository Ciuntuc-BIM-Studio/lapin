# Fonts in drawings: installed fonts, the web, SHX

GitHub issue #195 (a studio's house font in text styles, dimensions and title blocks, embedded in the PDF, with a fallback) and
in-app report #247 (installed TTF/OTF fonts, and AutoCAD's single-stroke SHX fonts such as romans.shx and simplex.shx, also for
DWG drawings). Decisions 1600–1609; stage 1 done (decision 1601).

## What there was

- A text style's **Font** offered `sans`, `serif` and `mono`, but every one of them printed in Helvetica's shapes and widths
  (`TextMeasure`, `drawingText.ts`); only documents' "times" printed in Times. The three names were labels, not three fonts.
- Drawings are made by the engine: `TextMeasure` is the one measure of a text (boxes, columns, wraps, centred and end-anchored
  texts), from Adobe's AFM widths. A text's height is its cap height: the font size is the height over 0.718 everywhere (engine,
  screen, PDF, SVG, decision 1550).
- Since 07.12.2026 (decision 1571, report #243) the PDF embeds its fonts, Lapin Sans and Lapin Serif (cut from Liberation, SIL OFL,
  Helvetica's and Times' metric twins): no PDF names a font the reader must have. This covers every PDF Lapin writes through its
  one writer (`PdfWriter`): sheets exported from the Sheet view, views, publish sets, documents, reports.
- DXF wrote every text with the skeleton's one style, Standard (txt); DXF import ignores text styles.

## Stage 1: installed fonts on the desktop (decision 1601, done)

- **A text style may name any installed font** (Drafting standards → Text → Font: type it, or pick it from the list of the
  computer's families; sans, serif and mono stay first and stay the default, with the same output as before). A style keeps the
  family name only (`font`, trimmed, at most 64 characters). Dimension, axis and tag styles, title blocks and symbols already take
  their text style's font, and an annotation's own font override takes a name too.
- **Discovery** (`Lapin.Drawing.Fonts.InstalledFonts`): the system's and the user's folders (macOS: /System/Library/Fonts,
  /Library/Fonts, ~/Library/Fonts; Windows: %WINDIR%\Fonts and the user's %LOCALAPPDATA%\Microsoft\Windows\Fonts; Linux:
  /usr/share/fonts, /usr/local/share/fonts, ~/.local/share/fonts, ~/.fonts; plus LAPIN_FONT_DIRS), read once on the first text
  that names a font of its own, never for Lapin's three. Only each file's table directory and its name, OS/2 and head tables are
  read (a collection's faces too). The face used is the family's one nearest the text's weight (bold 700, else 400) and slant.
- **Measure** (`OpenTypeFont`, no library): the Unicode cmap (formats 4 and 12) and the advances (hmtx). `TextMeasure` measures
  a text in an installed font by its own advances; a letter the font lacks by Helvetica's, as before.
- **PDF**: the font is embedded as a Type0 font with Identity-H codes (glyph ids), /W the font's advances, and a ToUnicode for
  copying and searching. A TrueType face is cut to the glyphs used (glyph ids kept, the others emptied, composite glyphs' parts
  kept); a CFF face (.otf with PostScript outlines) is embedded whole as an OpenType FontFile3 (the PDF says 1.6 then). A face of
  a collection (.ttc) becomes a font of its own. Letters the font lacks print in Lapin Sans beside it.
- **Licence**: OpenType's fsType is read. "Restricted licence embedding" (2) and "bitmap only" (0x0200) are not embedded: the text
  prints in Lapin Sans. "No subsetting" (0x0100) embeds the face whole. Installable, preview and print, and editable embed.
- **Fallback**: a font not installed on this computer (a project opened elsewhere) or not embeddable prints in Lapin Sans with
  Helvetica's widths, exactly as a "sans" text: the project keeps the name, and the text comes back in its font on a computer
  that has it. The engine sends the screen the font each text prints in (`PenText.ToJson`: "sans" for such a font), so the screen
  shows what the PDF prints. The Text tab marks such a font (a warning sign with the reason) and says the rule under the table.
- **Screen**: the interface draws a text in its font by family name before Helvetica (`drawingFontFamily`); the desktop's webview
  sees the installed fonts.
- **DXF**: a text in an installed font gets a STYLE of its own, named after the family, whose font file is the face's file name
  (`Inter-Regular.ttf`; the family with .ttf when the font is missing here) and whose ACAD XDATA names the family, so AutoCAD,
  BricsCAD or LibreCAD finds the same font; MTEXT's bold and italic name the family too. Texts in Lapin's fonts stay Standard.
- **SVG**: the family first in font-family.
- Command: `standards.fonts` (query) lists the installed families (with whether they are embeddable and their styles) and the
  state of each font the project's text styles name (installed, restricted, missing).
- Tests: `InstalledFontTests` (a fonts folder of the test's own with Lapin Sans in it, and a copy with fsType 2).

What is the same: projects that name sans, serif or mono measure, draw, print and export byte for byte as before.

## Stage 2: the font travels with the project (proposed)

- **What the project stores** today: the family name in the text style. Proposed: optionally the font file itself, in the
  `.lapin` package as a part (`fonts/<family>/<style>.ttf`, SHA-256 like every part), only when its fsType is installable (0) or
  editable (8) — the licences that allow carrying a font inside an editable document — and only when the user ticks "Keep the
  font in the project" on the style. Preview-and-print fonts are embedded in PDFs only, never in the project.
- On opening, a font kept in the project is used when the computer has none of that family (engine registry: project fonts
  before installed ones), so the drawing measures the same on every computer.
- The Text tab's warning offers "Use Lapin Sans" (rewrite the styles) or "Choose another font".
- A warning at PDF export when a style's font is missing or restricted (today: only in the Text tab).

## Stage 3: the browser (proposed)

- The web engine runs in a Web Worker and cannot read the computer's fonts: today every installed font is Lapin Sans there.
- **Uploaded fonts** (Manage → Drafting standards → Text → Add a font file…): the file goes into the project (stage 2's part),
  the engine reads it from there, and the interface registers it with the FontFace API so the screen draws it. Works in every
  browser and on the desktop too.
- **Local Font Access API** (`window.queryLocalFonts()`, Chromium only, after a permission prompt): lists the computer's fonts
  and hands their bytes (`FontData.blob()`); the interface passes the chosen faces' bytes to the engine for the session (not
  stored unless the user keeps them in the project). Safari and Firefox do not have it: they get the upload.

## Stage 4: SHX fonts (proposed)

- AutoCAD's compiled shape fonts (.shx) are single-stroke: each letter a run of vectors and arcs coded in bytes (the SHP source
  format is documented in AutoCAD's Customization Guide; the compiled .shx is its tokenised form, read by LibreCAD and others).
  Lapin would read them clean-room from that description: the header ("AutoCAD-86 shapes 1.0/1.1", unifont "AutoCAD-86
  unifont 1.0"), each shape's bytes, and the codes (pen up/down, vectors by length and direction, octant arcs, fractional arcs,
  bulge arcs, scale, push/pop, subshapes, the vertical-only flag).
- **Single-stroke text**: a text in an SHX font is drawn as lines, not as a font: its strokes go through the pen's width, so it
  looks as in AutoCAD (lighter than a TrueType font). The PDF draws strokes (searchable text added as invisible text over them,
  render mode 3, so the PDF can still be searched and copied); DXF writes TEXT with a STYLE whose font file is the .shx (the CAD
  program draws it itself); the screen draws the strokes.
- Measure: the shapes' advances (each shape's pen movement), at the cap height the font's "above" value gives.
- **Which fonts**: AutoCAD's own .shx files are Autodesk's and are not shipped; a user points Lapin at the folder that holds
  theirs (an AutoCAD or BricsCAD install, or files they have the right to use). Lapin would ship open single-stroke fonts of its
  own in the same spirit (for example Hershey's fonts, public domain) as "Lapin Simplex", so a project has a single-stroke font
  on every computer, as the fallback for a .shx that is missing.
- **DWG/DXF import**: a STYLE's font file (group 3, its bigfont group 4) is kept on the imported texts as their font: a TrueType
  file's family (from the ACAD XDATA, else the file name looked up among the installed fonts), an .shx by its name (drawn as SHX
  when found, else in the single-stroke fallback). The import list says which fonts were not found. Today imported texts take
  Lapin's sans.

## Open questions for the user

1. Cap height: a text in an installed font is sized as Lapin's own (the font size is the height over Helvetica's 0.718), so a
   2.5 mm text in another font has capitals near but not exactly 2.5 mm. Should the height be the font's own cap height instead
   (the PDF, the screen and DXF would all follow; DXF's TEXT height is close to the cap height in CAD programs)? Recommendation:
   yes, in stage 2, since it changes nothing for Lapin's own fonts.
2. Stage 2: keep fonts in the project only for installable/editable licences, and only when the user ticks it? Recommendation: yes.
3. SHX: ship a public-domain single-stroke font (Hershey) as Lapin's own? Recommendation: yes; it is the fallback that makes
   SHX projects portable.
4. Should sans, serif and mono become three real fonts (Lapin Sans, Lapin Serif, and a monospace one) instead of three names for
   Lapin Sans? It would change the output of projects that chose serif or mono. Recommendation: offer Lapin Serif as a fourth
   choice ("Lapin Serif") and leave the three as they are.
