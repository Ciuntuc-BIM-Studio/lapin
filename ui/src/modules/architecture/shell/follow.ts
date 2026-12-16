/**
 * The question an apply or a build asks about walls moved by hand (docs/plan-shell-volume.md, decisions 3756 and 3764): the engine
 * answers `{conflict, axes, follows, offModule}` with `conflict: "ask"`; the ask box asks, in one box,
 * - per axis a moved wall stands on: *Move the axis* (what is on the axis follows) or *Keep the wall* (kept as it was put, for good);
 * - whether free knives moved off the 10 cm module stay exactly where their walls were put (decision 3763);
 * - Replace / Keep mine for what else was changed by hand;
 * and its message lists the walls that will follow their knives or push their side by themselves, so the user sees what changes.
 */

import type { Field } from '../../../shell/AskBox';
import { t } from '../../../i18n';
import { lengthText } from '../../../engine/unitsStore';

/** A wall moved by hand, as the engine says it (`ShellFollow.ToJson`). */
export interface ShellMove {
  wall: string;
  storeyId: string;
  /** free, offset, diagonal, axis, or side (a wall on the footprint's side). */
  kind: string;
  by: number;
  knife?: string | null;
  axis?: string | null;
  side?: string | null;
  facing?: 'N' | 'S' | 'E' | 'W' | null;
}

export interface ShellAsked {
  conflict?: { id: string; class: string; name: string }[];
  axes?: ShellMove[];
  follows?: ShellMove[];
  offModule?: boolean;
}

/** Whether the engine's answer is a question (something to ask before applying). */
export const asks = (r: ShellAsked | null | undefined): boolean =>
  !!r && ((r.conflict?.length ?? 0) > 0 || (r.axes?.length ?? 0) > 0 || !!r.offModule);

const signed = (m: number) => `${m > 0 ? '+' : m < 0 ? '−' : ''}${lengthText(Math.abs(m))}`;

/** One move said in words: "k1 +0.50 m", "the south side +1.00 m". */
export function moveText(m: ShellMove, storeyName: (id: string) => string = (id) => id): string {
  const where = m.kind === 'side'
    ? t(({ N: 'the north side', S: 'the south side', E: 'the east side', W: 'the west side' } as const)[m.facing ?? 'S'])
    : m.kind === 'axis' ? `${t('Axis')} ${m.axis ?? m.knife ?? ''}` : `${t('Knife')} ${m.knife ?? ''}`;
  return `${where} ${signed(m.by)} (${storeyName(m.storeyId)})`;
}

/** The fields the question asks: an axis's (one per axis, however many of its walls moved), exactness, the conflict's. */
export function followFields(r: ShellAsked): Field[] {
  const fields: Field[] = [];
  const seen = new Set<string>();
  for (const m of r.axes ?? []) {
    const axis = m.axis ?? '';
    if (!axis || seen.has(axis)) continue;
    seen.add(axis);
    fields.push({
      key: `axis:${axis}`, label: `${t('Wall on axis')} ${axis} ${signed(m.by)}`, value: 'move',
      choices: [{ value: 'move', label: t('Move the axis') }, { value: 'keep', label: t('Keep the wall') }],
    });
  }
  if (r.offModule) {
    fields.push({
      key: 'exact', label: t('Knives moved off the 10 cm module'), value: 'round',
      choices: [{ value: 'round', label: t('Round to 10 cm') }, { value: 'exact', label: t('Exactly where the walls are') }],
    });
  }
  if (r.conflict?.length) {
    fields.push({
      key: 'answer', label: t('Changed by hand since the last build'), value: 'replace',
      choices: [{ value: 'replace', label: t('Replace (build them again)') }, { value: 'keep', label: t('Keep mine (as they are)') }],
    });
  }
  return fields;
}

/** The box's message: what else was changed by hand (named), and the walls that follow their knives or sides by themselves. */
export function followMessage(r: ShellAsked, storeyName?: (id: string) => string): string {
  const lines: string[] = [];
  if (r.conflict?.length) {
    const names = r.conflict.slice(0, 6).map((x) => x.name).join(', ') + (r.conflict.length > 6 ? '…' : '');
    lines.push(`${t('Changed by hand')}: ${r.conflict.length} · ${names}`);
  }
  const follows = r.follows ?? [];
  if (follows.length) {
    // One line per knife or side, however many of its walls moved.
    const once = new Map<string, ShellMove>();
    for (const m of follows) once.set(`${m.storeyId}|${m.kind === 'side' ? `side:${m.side}` : m.knife}`, m);
    lines.push(`${t('Will follow by themselves')}: ${[...once.values()].map((m) => moveText(m, storeyName)).join('; ')}`);
  }
  return lines.join('\n');
}

/** The answers sent back with the apply or build: `{axes, exact?, conflict}`. */
export function followAnswers(a: Record<string, string | number>): { axes: Record<string, 'move' | 'keep'>; exact?: boolean; conflict: string } {
  const axes: Record<string, 'move' | 'keep'> = {};
  for (const [k, v] of Object.entries(a)) if (k.startsWith('axis:')) axes[k.slice(5)] = v === 'keep' ? 'keep' : 'move';
  const out: { axes: Record<string, 'move' | 'keep'>; exact?: boolean; conflict: string } = { axes, conflict: a.answer ? String(a.answer) : 'replace' };
  if (a.exact != null) out.exact = a.exact === 'exact';
  return out;
}
