/**
 * Roof slopes typed in the project's slope input unit (forum topic 646): degrees, as before, or percent (the rise over the
 * run, as Spanish practice writes a pitch or a fall). A roof keeps its pitch in degrees; a field shows it in the unit and
 * converts what is typed exactly (atan / tan, never rounded on the way), so 2 % comes back as 2 %. A value typed with its
 * own mark (30°, 2 %) is read in that unit whatever the project's.
 */

import { parseAngle } from '../viewport/liveInput';

export type SlopeUnit = 'deg' | 'percent';

/** The unit the engine's standards name (`slopeInput`: percent, else degrees). */
export const slopeUnitOf = (v: unknown): SlopeUnit => (v === 'percent' ? 'percent' : 'deg');

/** A slope in percent as the degrees a roof keeps. */
export const percentToDegrees = (percent: number): number => Math.atan(percent / 100) * 180 / Math.PI;
/** A pitch in degrees as its percent. */
export const degreesToPercent = (degrees: number): number => Math.tan(degrees * Math.PI / 180) * 100;

/** Degrees in a unit, unrounded. */
export const slopeIn = (degrees: number, unit: SlopeUnit): number => (unit === 'percent' ? degreesToPercent(degrees) : degrees);
/** A value in a unit as degrees, unrounded. */
export const slopeFrom = (value: number, unit: SlopeUnit): number => (unit === 'percent' ? percentToDegrees(value) : value);

/** What a field shows: the value in the unit to a millionth, trailing zeros dropped (30, 57.735027, 2). */
export function slopeText(degrees: number | null | undefined, unit: SlopeUnit): string {
  if (typeof degrees !== 'number' || !Number.isFinite(degrees)) return '';
  const v = Math.round(slopeIn(degrees, unit) * 1e6) / 1e6;
  return String(v || 0);
}

/** A field's mark for the unit. */
export const slopeMark = (unit: SlopeUnit): string => (unit === 'percent' ? '%' : '°');

/**
 * Typed text as a value in `unit`: a number or a sum (as angle fields read them), with a decimal comma; with its own mark
 * (% or °) read in that unit and converted. Null when it does not read.
 */
export function parseSlope(text: string, unit: SlopeUnit): number | null {
  const t = text.trim();
  if (!t) return null;
  const typed: SlopeUnit | null = /%\s*$/.test(t) ? 'percent' : /°\s*$/.test(t) ? 'deg' : null;
  const n = parseAngle(t.replace(/%\s*$/, ''));
  if (n == null || !Number.isFinite(n)) return null;
  if (typed == null || typed === unit) return n;
  return slopeIn(slopeFrom(n, typed), unit);
}
