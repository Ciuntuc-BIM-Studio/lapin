/**
 * The pure rules of the layer-stack row editor of the dialog frame (T2 of docs/plan-ui-consolidation.md): add, remove, move
 * and make-core on a list of layers, the total thickness and the one-line summary a collapsed group says. Plain data in, plain
 * data out; `FrameLayerStack.tsx` draws it. The wall, floor and other type dialogs keep their own row model (more fields than
 * these three) and hand it in.
 */

import { mmText, summaryLine } from './dialogFrameState';

/** What every layer has, whatever else its dialog keeps: a material, a thickness in metres, whether it carries the axis. */
export interface StackLayer { material: string; thickness: number; core: boolean }

/** A new layer after row `at` (at the end when `at` is not given or beyond the list). */
export function addLayer<T>(rows: readonly T[], layer: T, at?: number): T[] {
  const i = at === undefined || at < 0 || at >= rows.length ? rows.length : at + 1;
  return [...rows.slice(0, i), layer, ...rows.slice(i)];
}

/** The rows without the one at `i`; as they were when `i` is not a row. */
export function removeLayer<T>(rows: readonly T[], i: number): T[] {
  return i < 0 || i >= rows.length ? [...rows] : rows.filter((_, k) => k !== i);
}

/** The row at `i` one place up (`d` -1) or down (1); as they were when it cannot move. */
export function shiftLayer<T>(rows: readonly T[], i: number, d: number): T[] {
  const j = i + d;
  if (i < 0 || i >= rows.length || j < 0 || j >= rows.length) return [...rows];
  const next = [...rows];
  [next[i], next[j]] = [next[j], next[i]];
  return next;
}

/** Whether the row at `i` can move by `d`. */
export const canShift = (count: number, i: number, d: number): boolean => i + d >= 0 && i + d < count;

/** Only the row at `i` is the core (the radio of the table). */
export function setCore<T extends { core: boolean }>(rows: readonly T[], i: number): T[] {
  return rows.map((r, k) => (k === i ? { ...r, core: true } : r.core ? { ...r, core: false } : r));
}

/** The layers' thicknesses added, in metres. */
export const totalThickness = (rows: readonly { thickness: number }[]): number => rows.reduce((s, r) => s + (Number.isFinite(r.thickness) ? r.thickness : 0), 0);

/** The one line a collapsed layers group says: how many layers, the total in mm, the core's material (numbers and names only: the group's title says what they count). */
export function layerSummary(rows: readonly StackLayer[]): string[] {
  if (rows.length === 0) return [];
  const core = rows.find((r) => r.core);
  const total = mmText(totalThickness(rows));
  return [String(rows.length), total ? `${total} mm` : '', core?.material ?? ''].filter((p) => p !== '');
}

/** A group's summary as one string, for a place that has no room for the parts. */
export const layerSummaryText = (rows: readonly StackLayer[]): string => summaryLine(layerSummary(rows));
