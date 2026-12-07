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

/** The font family a drawing's text prints in: Times for "times", Helvetica (Arial where it is missing) for the rest. */
export const drawingFontFamily = (font?: string | null) => (font === 'times' ? '"Times New Roman", Times, serif' : 'Helvetica, Arial, sans-serif');

/**
 * How far below its point a text centred on it (baseline "middle") stands its baseline, in the height's unit: half its cap
 * height, as the PDF sets it (the em box's centre, SVG's "central", sits lower than the capitals' middle).
 */
export const middleDrop = (height: number, baseline?: string | null) => (baseline === 'middle' ? height / 2 : 0);
