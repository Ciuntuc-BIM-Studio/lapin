/**
 * Two drafting standards options (follow-ups of 23.11.2026): the smallest scale floors' slope marks (fall arrows, spot levels,
 * drains' levels) are drawn at, 1:50 by default (docs/plan-floor-slopes.md Q8), and the language of the words drawings write by
 * themselves (a channel's IL, a low point), English by default.
 */

/** Floors' slope marks drawn at 1:50 and larger unless the standards say otherwise (the engine's default). */
export const DEFAULT_FLOOR_SLOPE_MARKS = 50;

/** The choices offered: each a scale's denominator and its label, the project's own value added when it is none of them. */
export function floorSlopeMarkChoices(current?: number | null): { value: number; label: string }[] {
  const o = [20, 50, 100, 200].map((v) => ({ value: v, label: `at 1:${v} and larger` }));
  o.push({ value: 100000, label: 'at every scale' });
  if (current != null && !o.some((c) => c.value === current)) {
    o.push({ value: current, label: `at 1:${current} and larger` });
    o.sort((a, b) => a.value - b.value);
  }
  return o;
}

/** What standards.options is given for a choice: null for the default (so the project keeps no value of its own). */
export const floorSlopeMarksArg = (value: number): number | null => (value === DEFAULT_FLOOR_SLOPE_MARKS ? null : value);

/** What standards.options is given for a drawing language: null for English (as drawings were written before). */
export const drawingLangArg = (lang: string): string | null => (lang === 'en' ? null : lang);

/**
 * The languages drawings can be written in: the engine's (Lapin.Drawing.DrawingLanguage: the words drawings and schedules
 * write by themselves are there in these); the interface's other languages are not offered, the engine refuses them.
 */
export const DRAWING_LANGUAGES = ['en', 'ro', 'es', 'de', 'fr', 'da', 'it', 'pl', 'pt', 'lo', 'zh'];

/**
 * Whether a door's clear height ({clearHeight}) takes its threshold off (forum topic 204): ticked by default, as Lapin wrote it;
 * the Czech rule unticks it (the void less the frame only, 2050 − 50 = 2000). What standards.options is given: null for the default.
 */
export const clearHeightLessThreshold = (stored?: boolean | null): boolean => stored !== false;
export const clearHeightLessThresholdArg = (ticked: boolean): false | null => (ticked ? null : false);

/**
 * How roofs' pitches are written (decision 3867): the engine's notations (Lapin.Drawing.SlopeNotation), degrees by
 * default as roof plans always wrote them. The roof plan's slope arrows and the roof tag's {roofPitch} follow it.
 */
export const SLOPE_NOTATIONS: { value: string; label: string }[] = [
  { value: 'deg', label: 'Degrees (30°)' },
  { value: 'percent', label: 'Percent (57.7 %)' },
  { value: 'ratio', label: 'Ratio (1:1.73)' },
  { value: 'in12', label: 'Rise in 12 (6.9:12)' },
  { value: 'deg-percent', label: 'Degrees and percent (30° (57.7 %))' },
];

/**
 * The units roofs' pitches are typed in (forum topic 646): degrees by default, or percent; the roofs keep degrees, the fields
 * convert exactly. Its own choice beside the notation drawings write.
 */
export const SLOPE_INPUTS: { value: string; label: string }[] = [
  { value: 'deg', label: 'Degrees (30°)' },
  { value: 'percent', label: 'Percent (2 %, 30 %)' },
];

/** What standards.options is given for a slope notation: null for degrees (so the project keeps no value of its own). */
export const slopeNotationArg = (value: string): string | null => (value === 'deg' ? null : value);

/** The date writings offered by name (the engine's presets, Lapin.Drawing.DrawingDates); anything else is a custom pattern. */
export const DATE_PRESETS = ['dd.MM.yyyy', 'yyyy-MM-dd', 'dd/MM/yyyy', 'MM/dd/yyyy'];
export const DEFAULT_DATE_FORMAT = DATE_PRESETS[0];

/** The pattern the project writes dates in: its own, or dd.MM.yyyy as drawings always wrote them. */
export const dateFormatOf = (stored?: string | null): string => (stored && stored.trim() ? stored : DEFAULT_DATE_FORMAT);

/** The select's value for a pattern: the preset it is, else "custom". */
export const dateFormatChoice = (stored?: string | null): string => {
  const f = dateFormatOf(stored);
  return DATE_PRESETS.includes(f) ? f : 'custom';
};

/** What standards.options is given for a date pattern: null for the default (so the project keeps no value of its own). */
export const dateFormatArg = (pattern: string): string | null => {
  const p = pattern.trim();
  return !p || p === DEFAULT_DATE_FORMAT ? null : p;
};

/** What standards.options is given for "in capitals": true, or null to clear. */
export const dateUpperArg = (on: boolean): true | null => (on ? true : null);
