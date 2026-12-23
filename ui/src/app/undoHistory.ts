/**
 * The Undo and Redo lists (forum topic 555, decision 3872): the arrow beside the quick-access Undo and Redo, and
 * Edit → Undo history…, list the steps by name, most recent first; a click undoes (or does again) every step down to the one
 * picked, in one call. Preferences → General → Undo sets how many steps the engine keeps (every one by default).
 */

import { create } from 'zustand';
import { UNDO_MEMORY_DEFAULT, undoMemoryOf, usePrefs } from './prefs';

/** One step as the engine lists it (doc.history). */
export interface HistoryStep { label: string; at?: string }

/** The caller's own steps: undo's most recent first, redo's next first, and how many there are in all. */
export interface UndoHistory { undo: HistoryStep[]; redo: HistoryStep[]; undoCount: number; redoCount: number; limit: number }

export type UndoDir = 'undo' | 'redo';

/** The engine's reply read safely: anything missing is empty. */
export function readHistory(v: unknown): UndoHistory {
  const o = (v && typeof v === 'object' ? v : {}) as Record<string, unknown>;
  const steps = (x: unknown): HistoryStep[] => (Array.isArray(x) ? x : [])
    .map((s) => (s && typeof s === 'object' ? s as Record<string, unknown> : {}))
    .filter((s) => typeof s.label === 'string')
    .map((s) => ({ label: s.label as string, ...(typeof s.at === 'string' ? { at: s.at } : {}) }));
  const undo = steps(o.undo);
  const redo = steps(o.redo);
  const num = (x: unknown, d: number) => (typeof x === 'number' && Number.isFinite(x) ? x : d);
  return { undo, redo, undoCount: num(o.undoCount, undo.length), redoCount: num(o.redoCount, redo.length), limit: num(o.limit, 0) };
}

/** What the list's footer says with the pointer on a row, before the number of steps a click takes (`row index + 1`). */
export const stepsText = (dir: UndoDir): string => (dir === 'undo' ? 'Steps to undo' : 'Steps to redo');

/** How many rows the list shows at most. */
export const LISTED_STEPS = 50;

/** Where the list is open: which one, and the point under which it drops. */
export interface UndoMenuState { open: { dir: UndoDir; x: number; y: number } | null }

export const useUndoMenu = create<UndoMenuState>(() => ({ open: null }));

/** Opens a list under `anchor` (an arrow), or under the quick-access button when it is on screen, else at the top left. */
export function openUndoMenu(dir: UndoDir, anchor?: Element | null): void {
  const at = anchor ?? document.querySelector(`[data-undo-arrow="${dir}"]`);
  const r = at?.getBoundingClientRect();
  useUndoMenu.setState({ open: { dir, x: r ? r.left : 8, y: r ? r.bottom + 2 : 40 } });
}

export const closeUndoMenu = () => useUndoMenu.setState({ open: null });

/** The limit to send the engine: the preference, as a whole number of steps (0: none). */
export const undoLimitOf = (steps: unknown): number => (typeof steps === 'number' && Number.isInteger(steps) && steps > 0 ? steps : 0);

/** The memory to send the engine: the preference, whole MB (0: no limit). */
export const undoBudgetOf = (mb: unknown): number => (mb === undefined ? UNDO_MEMORY_DEFAULT : undoMemoryOf(mb));

let started = false;

/**
 * Keeps this computer's engine on the preferences (the steps and the memory undo keeps): sent once connected (and again after a reconnect) and whenever it changes.
 * Not for a guest of a shared session (the host's engine is the host's) nor a detached view window (the main one sends it).
 */
export function startUndoLimit(): void {
  if (started) return;
  started = true;
  void import('../engine/session').then(({ engine, useSession }) => {
    let sent: string | null = null;
    const send = () => {
      if (!useSession.getState().connected) { sent = null; return; }
      const limit = undoLimitOf(usePrefs.getState().undoSteps);
      const budgetMb = undoBudgetOf(usePrefs.getState().undoMemoryMb);
      const key = `${limit}/${budgetMb}`;
      if (key === sent) return;
      sent = key;
      engine.call('doc.undoLimit', { limit, budgetMb }).catch(() => { sent = null; });
    };
    useSession.subscribe((s, was) => { if (s.connected !== was.connected) send(); });
    usePrefs.subscribe((p, was) => { if (p.undoSteps !== was.undoSteps || p.undoMemoryMb !== was.undoMemoryMb) send(); });
    send();
  });
}
