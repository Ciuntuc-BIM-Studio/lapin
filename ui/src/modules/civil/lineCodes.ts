/**
 * Lines from the codes of a GNSS job (issue #293): `wall1 T` and `wall1 F` are wall 1, its top and its foot. What of each name
 * goes into the surface is asked once and kept with the project; what looks like a mistake made in the field is shown before
 * anything is made, for the user to correct (for the project only: the file stays as surveyed) or to vouch for. The rules are the
 * engine's (`civil.rw5Lines`).
 */

import { query } from '../../engine/session';
import type { Lang } from '../../i18n';
import { ask, choiceField, textField, type Field } from '../../shell/AskBox';
import { phrase } from '../../shell/prompts';

export type LineUse = 'both' | 'foot' | 'points' | 'ignore';
export interface Letters { top: string; foot: string }
export interface SurveyLineTable extends Letters { names: { name: string; use: LineUse }[] }
export interface JobLine { name: string; lines: number; points: number; use?: LineUse | null }
export interface LineDoubt { kind: 'near' | 'single' | 'unpaired' | 'upside' | 'long' | 'crosses' | 'form'; line: string; point: string; code: string; other?: string | null; top: boolean }
export interface JobLines extends Letters { known: boolean; names: JobLine[]; codes: string[]; held: string[]; doubts: LineDoubt[] }

/** What of a line goes into the surface, each with its words. */
export const LINE_USES: { value: LineUse; label: string }[] = [
  { value: 'both', label: 'Foot and top into the surface (a retaining wall, steps)' },
  { value: 'foot', label: 'Foot into the surface, top only drawn (a boundary wall)' },
  { value: 'points', label: 'No line: single points, drawn' },
  { value: 'ignore', label: 'Left out' },
];

/** The letters a project starts with: the words for top and foot in the user's language; T and F where none are set here. */
const LETTERS: Partial<Record<Lang, Letters>> = {
  it: { top: 'T', foot: 'P' }, fr: { top: 'H', foot: 'P' }, es: { top: 'C', foot: 'P' }, pt: { top: 'C', foot: 'P' }, 'pt-PT': { top: 'C', foot: 'P' },
  de: { top: 'O', foot: 'U' }, ro: { top: 'S', foot: 'J' },
};
export const lettersOf = (lang: Lang): Letters => LETTERS[lang] ?? { top: 'T', foot: 'F' };

/** Letters as the engine takes them: one to three each, not the same. */
export const lettersOk = ({ top, foot }: Letters) => [top, foot].every((s) => /^\p{L}{1,3}$/u.test(s)) && top.toUpperCase() !== foot.toUpperCase();

/** One choice per name of a job's lines, as the project has it; for one it does not have, the use that raises nothing: the foot alone. */
export const lineFields = (names: JobLine[]): Field[] => names.map((n, i) => choiceField(`l${i}`, `${n.name} (${phrase('Lines')}: ${n.lines})`, n.use ?? 'foot', LINE_USES.map((u) => ({ value: u.value, label: phrase(u.label) }))));

export const lineUses = (names: JobLine[], picked: Record<string, string | number>): Record<string, LineUse> =>
  Object.fromEntries(names.map((n, i) => [n.name, String(picked[`l${i}`]) as LineUse]));

/** A doubt in words. */
export function doubtText(d: LineDoubt): string {
  switch (d.kind) {
    case 'near': return phrase(`Line ${d.line}: is its name “${d.other}”?`);
    case 'single': return phrase(`Line ${d.line} has one point only: ${d.point}.`);
    case 'unpaired': return phrase(d.top ? `Line ${d.line} has no foot.` : `Line ${d.line} has no top.`);
    case 'upside': return phrase(`Point ${d.point} of line ${d.line} is higher than its top there.`);
    case 'long': return phrase(`Line ${d.line}: the segment to point ${d.point} is much longer than its others.`);
    case 'crosses': return phrase(`Line ${d.line} crosses line ${d.other} before point ${d.point}.`);
    case 'form': return phrase(`Point ${d.point}: “${d.code}” is not written as a line's code, like ${d.other}.`);
  }
}

/** How many doubts are shown at once, but for those of one line, which come together (the box scrolls); the rest come once these are settled. */
export const DOUBTS_SHOWN = 6;

/** The fields for the doubts shown: each point's code, to correct, and each line kept out of the surface, to vouch for. */
export function doubtFields(doubts: LineDoubt[], held: string[]): Field[] {
  const points = [...new Map(doubts.map((d) => [d.point, d.code])).entries()];
  const lines = held.filter((l) => doubts.some((d) => d.line === l || d.other === l));
  return [
    ...points.map(([p, code]) => textField(`p:${p}`, `${phrase('Point')} ${p}`, code)),
    ...lines.map((l) => choiceField(`t:${l}`, l, '0', [{ value: '0', label: phrase('Draw it only') }, { value: '1', label: phrase('It is right: into the surface') }])),
  ];
}

/** The codes changed and the lines vouched for, from the answers. */
export function doubtAnswers(doubts: LineDoubt[], picked: Record<string, string | number>): { recode: Record<string, string>; trust: string[] } {
  const recode: [string, string][] = [];
  for (const [p, code] of new Map(doubts.map((d) => [d.point, d.code]))) {
    const typed = String(picked[`p:${p}`] ?? code).trim();
    if (typed !== code.trim()) recode.push([p, typed]);
  }
  return { recode: Object.fromEntries(recode), trust: Object.entries(picked).filter(([k, v]) => k.startsWith('t:') && String(v) === '1').map(([k]) => k.slice(2)) };
}

export interface LineArgs { lineUses: Record<string, LineUse>; letters: Letters; recode?: Record<string, string>; trust?: string[]; maxSigmaZ?: number }

/** The job's lines, read with the project's letters; in a project with none, with the language's, or with T and F when those read more of its points. */
export async function readLines(text: string, lang: Lang): Promise<JobLines | null> {
  const first = await query<JobLines>('civil.rw5Lines', { text });
  if (!first || first.known) return first ?? null;
  const own = lettersOf(lang);
  if (own.top === first.top && own.foot === first.foot) return first;
  const r = await query<JobLines>('civil.rw5Lines', { text, letters: own });
  const read = (x: JobLines) => x.names.reduce((n, l) => n + l.points, 0);
  return r && read(r) >= read(first) && read(r) > 0 ? r : first;
}

/**
 * Shows what looks like a coding mistake until nothing new does: a code corrected is read again, with the use of a name it
 * brings in; a doubt left as it is stays one, and its line out of the surface. Null when the user drops the import.
 */
export async function settleLines(text: string, title: string, start: LineArgs): Promise<LineArgs | null> {
  let args = start;
  const seen = new Set<string>();
  for (;;) {
    const r = await query<JobLines>('civil.rw5Lines', { text, ...args });
    if (!r) return null;
    const unsaid = r.names.filter((n) => !n.use);
    if (unsaid.length > 0) {
      const picked = await ask(title, lineFields(unsaid), { message: phrase('What of each line goes into the surface?') });
      if (!picked) return null;
      args = { ...args, lineUses: { ...args.lineUses, ...lineUses(unsaid, picked) } };
      continue;
    }
    const key = (d: LineDoubt) => JSON.stringify([d.kind, d.line, d.point, d.other]);
    const fresh = r.doubts.filter((d) => !seen.has(key(d)));
    if (fresh.length === 0) return args;
    // All the doubts of a line together, so that it is vouched for knowing them all.
    const shown = fresh.slice(0, DOUBTS_SHOWN);
    for (const d of fresh.slice(DOUBTS_SHOWN)) if (shown.some((s) => s.line !== '' && s.line === d.line)) shown.push(d);
    const more = fresh.length - shown.length;
    const message = [
      phrase("Some codes look mistaken. Correct a point's code, or say that its line is right; a line left in doubt is drawn, out of the surface."),
      ...shown.map(doubtText), ...(more > 0 ? [phrase(`And ${more} more after these.`)] : []),
    ].join('\n');
    const picked = await ask(title, doubtFields(shown, r.held), { message });
    if (!picked) return null;
    shown.forEach((d) => seen.add(key(d)));
    const said = doubtAnswers(shown, picked);
    args = { ...args, recode: { ...args.recode, ...said.recode }, trust: [...new Set([...(args.trust ?? []), ...said.trust])] };
  }
}
