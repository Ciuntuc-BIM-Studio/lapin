/**
 * The ribbon asks each tool's `enabled` again as the selection or the model changes; a module whose tools depend on state of
 * its own (the shell's *Reset to below*, decision 3751) calls `refreshRibbon` after it changes, so the greyed state follows.
 */

import { create } from 'zustand';

export const useRibbonTick = create<{ tick: number }>(() => ({ tick: 0 }));

/** Ask the ribbon's tools whether they are enabled again. */
export function refreshRibbon(): void {
  useRibbonTick.setState((s) => ({ tick: s.tick + 1 }));
}
