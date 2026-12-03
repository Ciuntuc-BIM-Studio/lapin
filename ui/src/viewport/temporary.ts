/**
 * Temporary hide and isolate (Revit's HH, HI, HR): what is selected hidden, or everything else hidden, in the 3D
 * view until reset. Not saved, not undone: a way to reach what lies inside an imported model while cleaning it up
 * (docs/groups.md). A group selected is its members.
 */

import { create } from 'zustand';
import { setLooks, type Look } from '../platform/looks';
import { useSession } from '../engine/session';
import { notify, select, useUi } from '../app/store';
import { shownSelection } from '../platform/groups';

interface Temporary { hidden: Set<string>; isolated: Set<string> | null }

export const useTemporary = create<Temporary>(() => ({ hidden: new Set(), isolated: null }));

/** The looks the temporary state asks for: each hidden one, and everything outside the isolated set. */
export function temporaryLooks(t: Temporary, all: Iterable<string>): Record<string, Look> {
  const out: Record<string, Look> = {};
  for (const id of t.hidden) out[id] = { hidden: true };
  if (t.isolated) for (const id of all) if (!t.isolated.has(id)) out[id] = { hidden: true };
  return out;
}

function apply(): void {
  setLooks('temporary', temporaryLooks(useTemporary.getState(), useSession.getState().render.keys()));
}

const selection = (): Set<string> => {
  const { selected } = useUi.getState();
  return shownSelection(selected);
};

export function hideSelection(): void {
  const s = selection();
  if (!s.size) { notify('Select what to hide first.'); return; }
  useTemporary.setState((t) => ({ hidden: new Set([...t.hidden, ...s]) }));
  select(null);
  apply();
}

export function isolateSelection(): void {
  const s = selection();
  if (!s.size) { notify('Select what to isolate first.'); return; }
  useTemporary.setState({ isolated: s });
  apply();
}

export function resetTemporary(): void {
  useTemporary.setState({ hidden: new Set(), isolated: null });
  apply();
}

/** Whether anything is hidden for now (the 3D shows a chip to bring it back). */
export const temporaryOn = (t: Temporary): boolean => t.hidden.size > 0 || t.isolated !== null;

/** The ids in `next` that `prev` did not have: what an edit made (issue #179). */
export function addedIds(prev: ReadonlyMap<string, unknown>, next: ReadonlyMap<string, unknown>): string[] {
  const out: string[] = [];
  if (prev.size === 0) return out; // A project opened: nothing drawn.
  for (const id of next.keys()) if (!prev.has(id)) out.push(id);
  return out;
}

// Elements drawn anew while isolating are shown, taken into the isolated set (as Revit's and Archicad's temporary
// isolate, issue #179); the looks kept in step with the model.
useSession.subscribe((s, was) => {
  if (s.render === was.render && s.nodes === was.nodes) return;
  const t = useTemporary.getState();
  if (!temporaryOn(t)) return;
  if (t.isolated && s.nodes !== was.nodes) {
    const added = addedIds(was.nodes, s.nodes);
    if (added.length) useTemporary.setState({ isolated: new Set([...t.isolated, ...added]) });
  }
  apply();
});

/** Everything but these hidden for now (a clash report's item shown alone in 3D, decision 293). */
export function isolateIds(ids: string[]): void {
  useTemporary.setState({ isolated: new Set(ids) });
  apply();
}
