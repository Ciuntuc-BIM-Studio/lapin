/**
 * The points a terrain was surveyed by (issue #293, step 3), as its table shows them, and the undulation typed at the import
 * (step 6): what the engine's `civil.surveyPoints` answers, which rows are on screen, and how a number typed is read.
 */

export interface SurveyedPoint {
  index: number; name: string; code: string;
  /** On the map, or in the project when it has no place there. */
  e: number; n: number; z: number;
  /** Precision in plan and in height (m), when the file gives it. */
  sigmaH?: number; sigmaZ?: number;
  float?: boolean;
  /** The line of codes it is on: it holds the surface and is changed with the line. */
  line?: string;
  on: boolean;
  /** Its height in the surface, when somebody changed it since. */
  edited?: number;
}

export interface SurveyTable { points: SurveyedPoint[]; map: boolean; undulation?: number }

/** The geoid lies between 107 m under the ellipsoid and 86 m over it; the engine takes no more than this (m). */
export const UNDULATION_MAX = 120;

/** A number typed with a point or a comma; null when it is not one (1e309 reads as Infinity, which JSON sends as null). */
export const typedNumber = (text: string): number | null => {
  const t = text.trim().replace(',', '.');
  const v = t === '' ? NaN : Number(t);
  return Number.isFinite(v) ? v : null;
};

/** The undulation typed: undefined when left empty (the heights stay as surveyed), null when it cannot be one. */
export const undulationOf = (text: string): number | null | undefined => {
  if (text.trim() === '') return undefined;
  const v = typedNumber(text);
  return v !== null && Math.abs(v) <= UNDULATION_MAX ? v : null;
};

/** How many points a limit in height turns off: those on, less precise, and on no line. */
export const pastLimit = (points: SurveyedPoint[], limit: number | null): number =>
  limit === null || limit <= 0 ? 0 : points.filter((p) => p.on && p.line === undefined && p.sigmaZ !== undefined && p.sigmaZ > limit).length;

/** The rows drawn of a long table: those in sight and a few round them (`from` up to `to`, without it). */
export const rowsInSight = (count: number, scrolled: number, tall: number, row: number, round = 8): { from: number; to: number } => {
  const from = Math.max(0, Math.min(count, Math.floor(scrolled / row)) - round);
  return { from, to: Math.min(count, from + Math.ceil(tall / row) + 2 * round) };
};
