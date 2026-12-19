/**
 * The shell's checks panel (docs/plan-shell-simple.md §2.6, decision 3845): always shown under the three steps, the needs said as
 * sentences with their ✓ / ✗, the other checks (targets, the stair, Lapin's indicative minimums when missed), and the line *Add a
 * need…* writes. The needs stay the space layout's requirement lines (`kitchen ~ living`), kept in the shell's spec; their text
 * box is under Advanced. Pure: tool.tsx draws it.
 */

import { t } from '../../../i18n';
import type { ShellCheck, ShellRoom } from './read';

/** The relations *Add a need…* offers, each as the line the space layout reads (`facade` takes a compass point, the others a room). */
export const NEED_RELATIONS = [
  { id: 'next', label: 'next to' },
  { id: 'open', label: 'open to' },
  { id: 'apart', label: 'apart from' },
  { id: 'door', label: 'has a door to' },
  { id: 'over', label: 'above' },
  { id: 'facade', label: 'faces' },
] as const;
export type NeedRelation = typeof NEED_RELATIONS[number]['id'];

/** The compass points a façade need names. */
export const COMPASS = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'] as const;

/** The line a need makes (`a`, a relation, `b`: a room's id, a function, `outside`, or a compass point), or null when it names nothing. */
export function needLine(a: string, rel: NeedRelation, b: string): string | null {
  const x = a.trim(), y = b.trim();
  if (!x || !y || x === y) return null;
  switch (rel) {
    case 'next': return `${x} ~ ${y}`;
    case 'open': return `${x} ~ ${y}: open`;
    case 'apart': return `${x} !~ ${y}`;
    case 'door': return `${x} door ${y}`;
    case 'over': return `${x} over ${y}`;
    case 'facade': return `${x} facade ${y}`;
  }
}

const num = (v: number, d = 2) => (Number.isInteger(v) ? String(v) : v.toFixed(d));

/** A need line said as a sentence, the rooms by their names (a function or `outside` as written); a line it cannot read as it is. */
export function needSentence(line: string, programme: readonly ShellRoom[]): string {
  const name = (id: string) => programme.find((p) => p.id === id)?.name ?? (id === 'outside' ? t('outside') : id.charAt(0).toUpperCase() + id.slice(1));
  const raw = (id: string) => programme.find((p) => p.id === id)?.name ?? id;
  const s = line.trim();
  let m: RegExpMatchArray | null;
  if ((m = s.match(/^([\w.-]+)\s*(!~|~)\s*([\w.-]+)\s*(?::\s*(\w+))?$/))) {
    const rel = m[2] === '!~' ? 'apart from' : m[4]?.toLowerCase() === 'open' ? 'open to' : 'next to';
    return `${name(m[1]!)} ${t(rel)} ${m[3] === 'outside' ? t('outside') : raw(m[3]!)}${m[4] && m[4].toLowerCase() !== 'open' ? ` (${m[4]})` : ''}`;
  }
  if ((m = s.match(/^([\w.-]+)\s+(door|over)\s+([\w.-]+)$/i))) return `${name(m[1]!)} ${t(m[2]!.toLowerCase() === 'door' ? 'has a door to' : 'above')} ${raw(m[3]!)}`;
  if ((m = s.match(/^([\w.-]+)\s+facade\s+(.+)$/i))) return `${name(m[1]!)} ${t('faces')} ${m[2]!.split(/[\s,]+/).filter(Boolean).map((x) => x.toUpperCase()).join(', ')}`;
  if ((m = s.match(/^([\w.-]+)\s+width\s+([\d.]+)$/i))) return `${name(m[1]!)} ${t('at least {w} m wide').replace('{w}', Number(m[2]).toFixed(2))}`;
  if ((m = s.match(/^([\w.-]+)\s+ratio\s+([\d.]+)$/i))) return `${name(m[1]!)} ${t('proportion at most')} ${m[2]}`;
  if ((m = s.match(/^([\w.-]+)\s+area\s+(\d+(?:\.\d+)?)?(\.\.)?(\d+(?:\.\d+)?)?$/i)) && (m[2] || m[4])) {
    const lo = m[2] ? num(Number(m[2])) : '', hi = m[4] ? num(Number(m[4])) : '';
    return `${name(m[1]!)} ${lo && hi ? `${lo}–${hi}` : lo ? `≥ ${lo}` : `≤ ${hi}`} m²`;
  }
  return line;
}

const squash = (s: string) => s.replace(/\s+/g, '').toLowerCase();

/** Each need line with its check: the check whose need reads the same (spaces aside), else the need check in the same place. */
export function needRows(lines: readonly string[], checks: readonly ShellCheck[]): { line: string; check: ShellCheck | null }[] {
  const needs = checks.filter((c) => c.level === 'need');
  const used = new Set<ShellCheck>();
  const rows = lines.map((line) => {
    const c = needs.find((x) => !used.has(x) && squash(x.need) === squash(line)) ?? null;
    if (c) used.add(c);
    return { line, check: c };
  });
  // Lines the engine reads in another form (a role's case, a façade list): the need checks left, in order.
  const left = needs.filter((x) => !used.has(x));
  for (const r of rows) if (!r.check && left.length && lines.length === needs.length) r.check = left.shift()!;
  return rows;
}

/** The checks that are not need lines: targets, the stair, the brief, and Lapin's indicative minimums only when missed. */
export const otherChecks = (checks: readonly ShellCheck[]): ShellCheck[] => checks.filter((c) => c.level !== 'need' && (c.level !== 'indicative' || !c.ok));

/**
 * A check as the panel says it (decision 3847): the engine's check of the cells no room is given names them by id (`2.A, k1.k2`);
 * the panel leaves the ids out (they stay in notebooks and under Advanced) and says the storey's areas not named yet.
 */
export function shownCheck(c: ShellCheck, programme: readonly ShellRoom[] = []): ShellCheck & { unnamed: boolean; text: string } {
  if (c.kind !== 'assigned') return { ...c, unnamed: false, text: checkText(c, programme) };
  return { ...c, unnamed: true, text: c.need, why: c.why.replace(/\s*\([^()]*\)(?=\.?\s*$)/, '') };
}

/**
 * The room a check's id names, as the user knows it: the programme entry's display name; else the room(s) of that function
 * (`circulation`, `kitchen`), joined; else the word itself, capitalised.
 */
export function checkRoomName(id: string, programme: readonly ShellRoom[]): string {
  const byId = programme.find((p) => p.id === id);
  if (byId) return byId.name || byId.id;
  const same = programme.filter((p) => (p.function ?? '').toLowerCase() === id.toLowerCase());
  if (same.length) return same.map((p) => p.name || p.id).join(' / ');
  return id.charAt(0).toUpperCase() + id.slice(1);
}

/** A check's line with the room named by its display name: "Living room ≈ 48 m²", "Kitchen width ≥ 1.80 m". Other lines as the engine says them. */
export function checkText(c: Pick<ShellCheck, 'need' | 'spaces'>, programme: readonly ShellRoom[]): string {
  const s = c.need.trim();
  let m: RegExpMatchArray | null;
  if ((m = s.match(/^([\w.-]+)\s+width\s+([\d.]+)$/i))) return t('{name} width ≥ {w} m').replace('{name}', checkRoomName(c.spaces[0] ?? m[1]!, programme)).replace('{w}', Number(m[2]).toFixed(2));
  if ((m = s.match(/^([\w.-]+)\s+(≈\s*.+)$/))) return `${checkRoomName(c.spaces[0] ?? m[1]!, programme)} ${m[2]}`;
  return s;
}

/** How many of the checks shown are met and how many are not. */
export function checksCount(checks: readonly ShellCheck[]): { ok: number; bad: number } {
  const shown = checks.filter((c) => c.level !== 'indicative' || !c.ok);
  return { ok: shown.filter((c) => c.ok).length, bad: shown.filter((c) => !c.ok).length };
}
