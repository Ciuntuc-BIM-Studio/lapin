/**
 * The survey codes of the project (issue #293, step 2): what a point surveyed under a code is, asked once and kept
 * (`civil.surveyCodes`, `civil.setSurveyCodes`). The rules (capitals aside, each code once) are the engine's.
 */

import { choiceField, type Field } from '../../shell/AskBox';
import { phrase } from '../../shell/prompts';

export type CodeUse = 'ground' | 'feature' | 'ignore';
export interface SurveyCode { code: string; use: CodeUse }

/** The largest preset file read, in characters: the engine's `SurveyCodes.MaxPresetChars`. */
export const PRESET_MAX_CHARS = 1_000_000;

/** The three uses, each with its words. */
export const CODE_USES: { value: CodeUse; label: string }[] = [
  { value: 'ground', label: 'Into the surface' },
  { value: 'feature', label: 'Drawn, not in the surface' },
  { value: 'ignore', label: 'Left out' },
];

/** A code as it is shown: a point without one says so. */
export const codeLabel = (code: string) => (code.trim() === '' ? phrase('(no code)') : code);

/** A code of a job, with how many points have it and what the project's table says of it (null: not in it). */
export interface JobCode { code: string; points: number; use?: CodeUse | null }

/** One choice per code of a job, as the project's table has it (the surface for one it does not have), and whether to keep them. */
export function codeFields(codes: JobCode[]): Field[] {
  const uses = CODE_USES.map((u) => ({ value: u.value, label: phrase(u.label) }));
  return [
    ...codes.map((c, i) => choiceField(`c${i}`, `${codeLabel(c.code)} (${c.points})`, c.use ?? 'ground', uses)),
    choiceField('keep', phrase('Keep these for the project'), '1', [{ value: '1', label: phrase('Yes') }, { value: '0', label: phrase('No') }]),
  ];
}

/** The answers as the import takes them: each code's use, never rebuilt from typed text; capitals or spaces apart, a code is one. */
export function codeUses(codes: JobCode[], picked: Record<string, string | number>): { uses: Record<string, CodeUse>; remember: boolean } {
  // fromEntries makes each code a key of its own, whatever it is called (`__proto__` too).
  const uses = Object.fromEntries(codes.map((c, i) => [c.code.trim(), String(picked[`c${i}`]) as CodeUse]));
  return { uses, remember: String(picked.keep) === '1' };
}

/** What a code is matched by: its capitals aside one character at a time, as the engine compares them (ß is not SS there). */
export const codeKey = (code: string) => [...code.trim()].map((ch) => { const up = ch.toUpperCase(); return up.length === ch.length ? up : ch; }).join('');

/** Codes that differ only in capitals or in the spaces around them are one, as the engine reads them: their points together. */
export function sameCodes(codes: JobCode[]): JobCode[] {
  const out = new Map<string, JobCode>();
  for (const c of codes) {
    const key = codeKey(c.code);
    const one = out.get(key);
    if (one) one.points += c.points; else out.set(key, { ...c, code: c.code.trim() });
  }
  return [...out.values()];
}
