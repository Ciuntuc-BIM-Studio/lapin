/**
 * A drawing's text on screen as the engine prints it (Lapin.Drawing.TextMeasure, PdfWriter, SvgWriter): a text's height is
 * its cap height, so its font size is the height over Helvetica's cap height; "times" prints in Times, every other font in
 * Helvetica. Every place the interface draws an engine text (plans, sections, sheets, tags, dimensions, title blocks,
 * symbols, previews) sizes and anchors it here, so its glyphs fill the box, underline and grips the engine measured.
 */

/** Helvetica's cap height (em): the engine's TextMeasure.CapHeight (drawingText.test.ts keeps the two the same). */
export const CAP_HEIGHT = 0.718;

/** A text's font size from its height (cap height), in the height's unit. */
export const fontSizeOf = (height: number) => height / CAP_HEIGHT;

/** Lapin's own fonts: "times" prints in Times, the others (sans, serif, mono) in Helvetica. */
const BUILTIN = new Set(['', 'sans', 'serif', 'mono', 'times']);

/** Whether a text style's font is one of Lapin's own (else an installed font named, decision 1601). */
export const isBuiltinFont = (font?: string | null) => BUILTIN.has(font ?? '');

/**
 * The font family a drawing's text prints in: Times for "times", Helvetica (Arial where it is missing) for Lapin's other
 * fonts, and an installed font by its name (decision 1601) before Helvetica. The engine sends "sans" for a font it cannot
 * print (missing here, or its licence keeps it out of a PDF), so the screen shows what the PDF prints.
 */
export const drawingFontFamily = (font?: string | null) =>
  font === 'times' ? '"Times New Roman", Times, serif' : isBuiltinFont(font) ? 'Helvetica, Arial, sans-serif' : `"${font!.replace(/["\\]/g, '')}", Helvetica, Arial, sans-serif`;

/**
 * How far below its point a text centred on it (baseline "middle") stands its baseline, in the height's unit: half its cap
 * height, as the PDF sets it (the em box's centre, SVG's "central", sits lower than the capitals' middle).
 */
export const middleDrop = (height: number, baseline?: string | null) => (baseline === 'middle' ? height / 2 : 0);
