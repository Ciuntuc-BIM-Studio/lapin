/**
 * Adjust last operation (docs/plan-adjust-last.md, decision 4801; Blender's, seen in Rust3D, the owner's request of 28.12.2026):
 * after an adjustable command, a small panel at the view's bottom left shows its values (Offset's distance, an array's count and
 * step, a rotation's angle…); a value changed sends `doc.amendLast`, which does the step again in its place, one undo step still.
 * The engine says what is offered (the document state's `adjust`): it goes when another edit, an undo or a redo comes. Here: the
 * panel's state (folded, dismissed for a step), when a selection makes it stale, and the calls, one at a time (the latest values
 * wait while one runs, so typing or scrubbing never queues a backlog).
 */

import { create } from 'zustand';
import type { AdjustState, AdjustValue } from '../engine/protocol';
import { useSession } from '../engine/session';

/** The panel's own state: folded (kept across steps, as Blender keeps it), and the step whose panel was closed by a stale selection. */
export const useAdjustPanel = create<{ folded: boolean; dismissed: number | null; focus: number }>(() => ({ folded: false, dismissed: null, focus: 0 }));

/** The words a value is shown by (English; translated as the interface is). */
const LABELS: Record<string, string> = {
  distance: 'Distance', by: 'Displacement', angle: 'Angle', factor: 'Factor', count: 'Count', step: 'Step', fit: 'Overall length',
  spacing: 'Spacing', rows: 'Rows', rowStep: 'Row step', offset: 'Offset', radius: 'Radius', d1: 'First distance', d2: 'Second distance', sag: 'Sag',
};

/** What a value is called in the panel: its word, else its argument's name. */
export const paramLabel = (name: string): string => LABELS[name] ?? name;

/**
 * Whether the selection makes the panel stale: it names something the step neither touched nor was given (another element picked).
 * An empty selection does not (a click in empty space keeps the panel, as in Blender); nor does any when the engine sent no ids.
 */
export function staleBy(adjust: AdjustState, selected: readonly string[]): boolean {
  if (!adjust.ids.length || !selected.length) return false;
  const ids = new Set(adjust.ids);
  return selected.some((id) => !ids.has(id));
}

/** Whether the panel shows for this state: something offered, not dismissed for this step. */
export const panelShown = (adjust: AdjustState | null | undefined, dismissed: number | null): adjust is AdjustState =>
  !!adjust && adjust.params.length > 0 && adjust.seq !== dismissed;

/**
 * One value changed, as the engine's argument: a scalar as it is (a count rounded), a vector with its component `axis` replaced.
 * Null when nothing changes (the same value) or the number is not finite.
 */
export function argOf(p: AdjustValue, next: number, axis = 0): number | number[] | null {
  if (!Number.isFinite(next)) return null;
  if (p.kind === 'vector') {
    if (axis < 0 || axis >= p.value.length || Math.abs(p.value[axis] - next) < 1e-12) return null;
    return p.value.map((v, i) => (i === axis ? next : v));
  }
  const v = p.kind === 'count' ? Math.round(next) : next;
  return Math.abs(p.value[0] - v) < 1e-12 ? null : v;
}

/**
 * A runner of amend calls, one at a time: values asked for while one runs are merged and sent when it ends (only the latest of
 * each kept). `send` makes the call; what it answers is not looked at.
 */
export function amendQueue(send: (args: Record<string, unknown>) => Promise<unknown>) {
  let running = false;
  let waiting: Record<string, unknown> | null = null;
  const pump = async (): Promise<void> => {
    running = true;
    try {
      while (waiting) {
        const args = waiting;
        waiting = null;
        await send(args);
      }
    } finally { running = false; }
  };
  return {
    ask(args: Record<string, unknown>): Promise<void> | void {
      waiting = { ...(waiting ?? {}), ...args };
      if (!running) return pump();
    },
    get busy() { return running; },
  };
}

/** Shift+F9: the panel of the last step opened, unfolded, its first field focused (a step closed by a selection comes back); false when nothing is offered. */
export function openAdjustLast(): boolean {
  const adjust = useSession.getState().doc?.adjust;
  if (!adjust?.params.length) return false;
  useAdjustPanel.setState((s) => ({ folded: false, dismissed: null, focus: s.focus + 1 }));
  return true;
}
