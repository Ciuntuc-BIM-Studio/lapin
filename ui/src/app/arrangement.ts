/**
 * The two arrangements of the commands by the selection (docs/plan-ui-consistency.md, U7, principle 7: extend, never break): the new
 * one (a Modify tab, one selection toolbar with its suggestions) and the one from before (no Modify tab, the seven-button selection
 * toolbar, the suggestions on the floating toolbar). The old one stays a choice until the new one has been the default for a release;
 * the Tool column and Compact Properties stay settings of their own (View → Interface…), untouched by either.
 */

import { setPrefs, usePrefs, type Prefs } from './prefs';

type Mine = Pick<Prefs, 'classicBars' | 'modifyTab' | 'modifyTabGo'>;

export const NEW_ARRANGEMENT: Mine = { classicBars: false, modifyTab: true, modifyTabGo: false };
export const OLD_ARRANGEMENT: Mine = { classicBars: true, modifyTab: false, modifyTabGo: false };

export type Arrangement = 'new' | 'old' | 'custom';

/** Which arrangement the settings are (`custom` when they are mixed: a Modify tab with the classic bars, say). */
export function arrangementOf(p: Mine): Arrangement {
  if (p.classicBars === NEW_ARRANGEMENT.classicBars && p.modifyTab === NEW_ARRANGEMENT.modifyTab) return 'new';
  if (p.classicBars === OLD_ARRANGEMENT.classicBars && p.modifyTab === OLD_ARRANGEMENT.modifyTab) return 'old';
  return 'custom';
}

export const setArrangement = (a: 'new' | 'old'): void => setPrefs(a === 'new' ? NEW_ARRANGEMENT : OLD_ARRANGEMENT);

export const useArrangement = (): Arrangement => usePrefs((p) => arrangementOf(p));
