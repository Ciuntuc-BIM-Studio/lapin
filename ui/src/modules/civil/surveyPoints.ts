/**
 * Survey points read as the engine reads them (`Tin.ParseSurveyPoints`, docs/spec-terrain.md), for what the interface says
 * before the terrain is made: how many points, and the lowest (the ±0.00 it suggests). One point a line, the fields split on
 * spaces, commas, semicolons or tabs (with ';' or tabs between them, the commas are decimals); lines starting with # or //
 * skipped. Four leading numbers, or a point's name and three numbers (P1, ST12: as total stations export them), are PENZD
 * (number, northing, easting, elevation, description): x is the easting. Otherwise three numbers are x, y, z.
 */

import { parseLevel } from '../../engine/unitsStore';

export interface SurveyPoint { x: number; y: number; z: number }

export function surveyPoints(text: string): SurveyPoint[] {
  const out: SurveyPoint[] = [];
  for (const raw of text.split('\n')) {
    const line = raw.replace(/^﻿/, '').trim();
    if (!line || line.startsWith('#') || line.startsWith('//')) continue;
    const f = /[;\t]/.test(line)
      ? line.split(/[;\t]+/).map((x) => x.trim().replace(',', '.')).filter((x) => x.length > 0)
      : line.split(/[ ,;\t]+/).filter((x) => x.length > 0);
    const n = (i: number): number | null => {
      if (i >= f.length || !/^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$/.test(f[i])) return null;
      const v = Number(f[i]);
      return Number.isFinite(v) ? v : null;
    };
    const [n0, n1, n2, n3] = [n(0), n(1), n(2), n(3)];
    if ((n0 != null || (f.length > 0 && /\p{L}/u.test(f[0]))) && n1 != null && n2 != null && n3 != null) out.push({ x: n2, y: n1, z: n3 });
    else if (n0 != null && n1 != null && n2 != null) out.push({ x: n0, y: n1, z: n2 });
  }
  return out;
}

/**
 * Whether a line looks like a decimal comma between spaces ("0 0 100,50"): with no ';' or tab the engine (and surveyPoints) splits
 * "100,50" into two numbers, so the line is misread without a word (audit 24.12.2026, finding 11). Said in the dialog.
 */
export function hasSpacedDecimalComma(text: string): boolean {
  for (const raw of text.split('\n')) {
    const line = raw.replace(/^﻿/, '').trim();
    if (!line || line.startsWith('#') || line.startsWith('//') || /[;\t]/.test(line) || line.includes('.')) continue;
    const f = line.split(/ +/);
    if (f.length >= 2 && f.some((x) => /^[+-]?\d+,\d+$/.test(x))) return true;
  }
  return false;
}

/** The lowest surveyed elevation rounded down to the metre (what ±0.00 defaults to), or null with no point. */
export function lowestElevation(points: SurveyPoint[]): number | null {
  let min = Infinity;
  // A loop, not Math.min(...): a survey of a hundred thousand points would pass the arguments' limit.
  for (const p of points) if (p.z < min) min = p.z;
  return Number.isFinite(min) ? Math.floor(min) : null;
}

/**
 * The datum typed: empty takes the default, a value that does not read is refused (null) rather than replaced by a guess.
 * Both survey imports go through it.
 */
export function datumOf(answer: string, dflt: number): number | null {
  if (answer.trim() === '') return dflt;
  const v = parseLevel(answer);
  return v != null && Number.isFinite(v) ? v : null;
}
