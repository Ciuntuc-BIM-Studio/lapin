/**
 * The way back to a sheet (in-app idea #308): a double click on a view placed on a sheet opens that view; a small notice then offers
 * "Back to sheet" (the sheet it came from) or "Stay here" (clears the offer). The offer lasts only while the view it opened is the one
 * shown: any other view the user goes to ends it, and so does a project change.
 */

import { create } from 'zustand';
import { PANE_KEYS, type UiState } from '../app/store';

export interface SheetReturn {
  /** The sheet the view was opened from. */
  sheetId: string;
  /** What opening the view set: the offer lasts while the pane still shows it. */
  to: Partial<UiState>;
}

export const useSheetReturn = create<{ back: SheetReturn | null }>(() => ({ back: null }));

/** Offered after a view was opened from a sheet; `to` is what `openPlaced` returned. */
export const offerSheetReturn = (sheetId: string, to: Partial<UiState>): void => useSheetReturn.setState({ back: { sheetId, to } });

export const clearSheetReturn = (): void => useSheetReturn.setState({ back: null });

/** True while the pane still shows the view the offer was made for (its kind and the id of the view, not a selection). */
export function stillThere(back: SheetReturn, now: Partial<UiState>): boolean {
  const keys = PANE_KEYS.filter((k) => back.to[k] !== undefined);
  const level = back.to.storeyId === undefined || back.to.storeyId === now.storeyId;
  return keys.length > 0 && level && keys.every((k) => back.to[k] === now[k]);
}

/** What "Back to sheet" sets: the sheet's own view, and the offer is spent. */
export function backToSheet(back: SheetReturn): Partial<UiState> {
  return { view: 'sheet', sheetId: back.sheetId };
}
