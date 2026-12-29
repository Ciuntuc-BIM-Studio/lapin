/**
 * Edits on their way (audit P19, report 348: "when the app takes longer I get the impression that it did not register the input").
 * `execute` counts them here; the status bar says "Updating…" once one has run for `UPDATING_AFTER_MS`, so a slow edit is seen
 * to have been taken, long before the "Still working on…" notice names it.
 */

import { create } from 'zustand';

export const UPDATING_AFTER_MS = 150;

export const usePending = create<{ n: number }>(() => ({ n: 0 }));

/** An edit was sent: returns what to call when it lands (once). */
export function trackPending(): () => void {
  usePending.setState((s) => ({ n: s.n + 1 }));
  let done = false;
  return () => { if (done) return; done = true; usePending.setState((s) => ({ n: Math.max(0, s.n - 1) })); };
}
