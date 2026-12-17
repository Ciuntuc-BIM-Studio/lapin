/**
 * A script shows a shell (`Shell.show()` in Python, the host's `script.show`, decision 3776; docs/plan-shell-volume.md):
 * the window opens the shell's edit mode on the step and storey asked, as a *follow* presentation of the shell's stored spec.
 * While it follows, each change the script makes (an `architecture.editShell`, a storey or an axis changed) reads the shell again
 * from the project, so the plan, the 3D view and the panel show the script's steps as the cells run; nothing is applied when it
 * is left (Esc, Done) unless the user edited the draft. A draft with edits of the user's own is never replaced: it is kept, and
 * the panel says the script changed the shell. The pure decisions are here; tool.tsx acts on them.
 */

import type { StackStep } from './read';

/**
 * The steps a script may show: the old names Python and the host know (`body`, `knives`, `rooms`, `roles`, `style`, `roof`), mapped
 * onto the three steps by `stepOf` (decision 3845), and the three's own names (Adjust and Build are actions).
 */
export const SHOW_STEPS = ['body', 'knives', 'rooms', 'roles', 'style', 'roof', 'shape', 'look'] as const satisfies readonly (StackStep | string)[];
export type ShowStep = typeof SHOW_STEPS[number];

/** What the window is asked (the host's `script.output` event `{type: "show", what: "shell", id, step?, storey?}`). */
export interface ShowRequest { id: string; step: ShowStep | null; storey: string | null }

/** The request read from the event, or null when it is not one (another kind, no id, an unknown step is dropped). */
export function readShow(e: unknown): ShowRequest | null {
  const o = e as { type?: unknown; what?: unknown; id?: unknown; step?: unknown; storey?: unknown } | null;
  if (!o || o.type !== 'show' || o.what !== 'shell' || typeof o.id !== 'string' || !o.id) return null;
  const step = typeof o.step === 'string' && (SHOW_STEPS as readonly string[]).includes(o.step) ? o.step as ShowStep : null;
  return { id: o.id, step, storey: typeof o.storey === 'string' && o.storey ? o.storey : null };
}

/**
 * What a show does with what the window has open:
 * - `enter`: no edit mode is open: the shell's opens, following;
 * - `same`: that shell's edit mode is open: it follows (its step and storey set);
 * - `switch`: another shell's edit mode is open with nothing unapplied: left without applying, then this one's opens;
 * - `keep`: another shell's edit mode has edits the user has not applied: they are kept, nothing opens (the user is told);
 * - `busy`: another edit mode (a group's, a sketch's…) is open: left as it is (the user is told).
 */
export type ShowAction = 'enter' | 'same' | 'switch' | 'keep' | 'busy';

export function showAction(scopeKind: string | null, open: { shellId: string | null; dirty: boolean }, id: string): ShowAction {
  if (!scopeKind) return 'enter';
  if (scopeKind !== 'Shell') return 'busy';
  if (open.shellId === id) return 'same';
  return open.dirty ? 'keep' : 'switch';
}

/**
 * What following does when the project changes: `reload` the shell from its stored spec (the draft is the stored spec), `keep`
 * the user's unapplied draft (and say the script changed the shell; once), `leave` when the shell is gone, else nothing.
 */
export function followAction(follow: boolean, dirty: boolean, exists: boolean): 'reload' | 'keep' | 'leave' | null {
  if (!follow) return null;
  if (!exists) return 'leave';
  return dirty ? 'keep' : 'reload';
}

/** The storey index the shell shows: the one asked (by id or name) when the shell reaches it, else the one it had (clamped). */
export function storeyIndex(storeys: readonly { storeyId: string; name: string }[], asked: string | null, was: string | null, at: number): number {
  const find = (k: string | null) => (k ? storeys.findIndex((s) => s.storeyId === k || s.name === k) : -1);
  const i = find(asked);
  if (i >= 0) return i;
  const j = find(was);
  if (j >= 0) return j;
  return Math.min(Math.max(0, at), Math.max(0, storeys.length - 1));
}
