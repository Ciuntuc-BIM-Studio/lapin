/**
 * An end grip kept on its element's own line (decision 865, docs/plan-grip-angle-lock.md): what a drag asks of the aim.
 */

import type { Grip } from '../platform/module';

/**
 * The line a dragged grip may be kept on, and whether it is kept now (Ctrl/⌘ held): null for a grip with no line, a copy (Ctrl/⌘ on a
 * move grip) or an inserted point. Alt (one element only) does not change it.
 */
export function ownGuideOf(grip: Grip | undefined, o: { ctrl: boolean; alt: boolean; copy: boolean }): { from: { x: number; y: number }; dir: { x: number; y: number }; locked: boolean; round?: { c: { x: number; y: number }; r: number } } | null {
  if (!grip || o.copy) return null;
  // An arc's end (issue #189, decision 1132): Ctrl/⌘ keeps it on its circle; no soft guide otherwise.
  if (grip.round) return o.ctrl ? { from: grip.round.c, dir: { x: 1, y: 0 }, locked: true, round: grip.round } : null;
  if (!grip.along) return null;
  return { ...grip.along, locked: o.ctrl };
}
