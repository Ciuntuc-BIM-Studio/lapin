/**
 * How each segment of a dimension string is drawn (forum topic 415, decision 1780): left out, half of its dimension line
 * left out (its value kept), its arrows inside or outside its extension lines. The engine draws it (`segs` on the
 * dimension, one entry per segment), so the plan, sheets and the PDF match; each change is one command
 * (`drafting.setDimensionSegment`), one undo step. A segment's grip (the diamond in its middle) offers them on a
 * right-click, and Properties on each segment's row.
 */

import type { GripStep } from '../../platform/module';

export interface SegLook { hide?: boolean; line?: 'first' | 'second' | 'both'; arrows?: 'inside' | 'outside' }

/** Each segment's look, as the dimension keeps it (`segs`), for a string of `segments` segments. */
export function segLooks(segs: unknown, segments: number): SegLook[] {
  const list = Array.isArray(segs) ? segs : [];
  return Array.from({ length: segments }, (_, i) => {
    const o = list[i];
    if (!o || typeof o !== 'object') return {};
    const r = o as Record<string, unknown>;
    const look: SegLook = {};
    if (r.hide === true) look.hide = true;
    if (r.line === 'first' || r.line === 'second' || r.line === 'both') look.line = r.line;
    if (r.arrows === 'inside' || r.arrows === 'outside') look.arrows = r.arrows;
    return look;
  });
}

/** What a segment draws, as one choice: whole, hidden, or a half (or all) of its line left out. */
export type SegDrawn = 'whole' | 'hide' | 'first' | 'second' | 'both';
export const SEG_DRAWN: SegDrawn[] = ['whole', 'hide', 'first', 'second', 'both'];
export const SEG_DRAWN_LABELS: Record<SegDrawn, string> = {
  whole: 'Drawn', hide: 'Hidden', first: 'Line off: first half', second: 'Line off: second half', both: 'Line off, value kept',
};
export const drawnOf = (l: SegLook): SegDrawn => (l.hide ? 'hide' : l.line ?? 'whole');

/** The command's arguments for a segment drawn as `d` (what it changes: hidden or not, and its line). */
export const drawnArgs = (d: SegDrawn): Record<string, unknown> =>
  d === 'hide' ? { hide: true } : { hide: false, line: d === 'whole' ? '' : d };

export const SEG_ARROWS = ['', 'inside', 'outside'] as const;
export const SEG_ARROW_LABELS: Record<(typeof SEG_ARROWS)[number], string> = { '': 'Arrows as the style', inside: 'Arrows inside', outside: 'Arrows outside' };

/** The command that draws segment `segment` of dimension `id` as `args` say. */
export const segStep = (id: string, segment: number, args: Record<string, unknown>): GripStep =>
  ({ command: 'drafting.setDimensionSegment', args: { id, segment, ...args } });

/**
 * A segment's right-click menu on its grip: hide or show it, its line's halves, its arrows. Hiding the last segment drawn is
 * not offered (a string keeps one: delete it instead).
 */
export function segmentMenu(id: string, segment: number, looks: SegLook[]): { label: string; run: () => GripStep | null }[] {
  const l = looks[segment] ?? {};
  const drawn = looks.filter((x) => !x.hide).length;
  const items: { label: string; run: () => GripStep | null }[] = [];
  if (l.hide) items.push({ label: 'Show segment', run: () => segStep(id, segment, { hide: false }) });
  else if (drawn > 1) items.push({ label: 'Hide segment', run: () => segStep(id, segment, { hide: true }) });
  if (!l.hide) {
    for (const d of ['first', 'second', 'both'] as const)
      if (l.line !== d) items.push({ label: SEG_DRAWN_LABELS[d], run: () => segStep(id, segment, { line: d }) });
    if (l.line) items.push({ label: 'Whole dimension line', run: () => segStep(id, segment, { line: '' }) });
    for (const a of SEG_ARROWS)
      if ((l.arrows ?? '') !== a) items.push({ label: SEG_ARROW_LABELS[a], run: () => segStep(id, segment, { arrows: a }) });
  }
  return items;
}
