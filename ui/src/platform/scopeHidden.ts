/**
 * What an edit scope hides while it is on (`Scope.hides`, decision 3815: the shell's edit mode hides the model the shell built, to
 * show its schema alone). Not saved, not undone, and apart from the user's own temporary hide and isolate: the 3D view takes it as
 * a look of its own (`setLooks('scope', …)`, hidden wins), a plan, section or elevation adds it to the `temp.hide` its drawing is
 * asked with (viewport/drawing.ts), so the engine's one resolver still draws it. Leaving the scope gives everything back.
 */

import { create } from 'zustand';
import { useSession } from '../engine/session';
import { setLooks, type Look } from './looks';
import { useScope } from './scope';

export const useScopeHidden = create<{ ids: string[] }>(() => ({ ids: [] }));

const NONE: string[] = [];

/** The ids the scope hides now (sorted, so the same set is the same list); none outside a scope or when it hides nothing. */
export function scopeHiddenIds(): string[] {
  const scope = useScope.getState().scope;
  if (!scope?.hides) return NONE;
  const { nodes, relations } = useSession.getState();
  const ids = scope.hides(nodes, relations);
  return ids.length ? [...new Set(ids)].sort() : NONE;
}

const same = (a: string[], b: string[]) => a === b || (a.length === b.length && a.every((x, i) => x === b[i]));

/** Read what the scope hides again (the model changed, a scope opened or closed, or the module's own choice did) and give it to the views. */
export function refreshScopeHidden(): void {
  const ids = scopeHiddenIds();
  if (same(ids, useScopeHidden.getState().ids)) return;
  useScopeHidden.setState({ ids });
  const looks: Record<string, Look> = {};
  for (const id of ids) looks[id] = { hidden: true };
  setLooks('scope', looks);
}

useScope.subscribe((s, was) => { if (s.scope !== was.scope) refreshScopeHidden(); });
useSession.subscribe((s, was) => { if ((s.nodes !== was.nodes || s.relations !== was.relations) && useScope.getState().scope?.hides) refreshScopeHidden(); });
