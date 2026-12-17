/**
 * The interface text size (View → Interface…, Ctrl+= / Ctrl+- / Ctrl+0): a per-user size, 90 % to 150 %, kept with the other
 * preferences. The interface's sizes are px everywhere, so the chrome (ribbon, panels, rails, tool column, dialogs, status bar)
 * is scaled by CSS `zoom` on those containers, set from one variable on the page's root (theme.css, "Interface text size"); the
 * drawing areas are not inside any of them, so canvas coordinates, picking and the viewport's size stay as they are. At 100 %
 * the variable is not set and nothing changes.
 */

import { useEffect } from 'react';
import { clampUiTextSize, setPrefs, usePrefs, UI_TEXT_DEFAULT, UI_TEXT_STEP } from './prefs';
import { notify } from './store';

/** Puts the size on the page's root: `--ui-zoom` and `data-ui-zoom`, both absent at 100 %. */
export function applyUiTextSize(size: number, root: HTMLElement = document.documentElement): void {
  const n = clampUiTextSize(size);
  if (n === UI_TEXT_DEFAULT) { root.style.removeProperty('--ui-zoom'); delete root.dataset.uiZoom; return; }
  root.style.setProperty('--ui-zoom', String(n / 100));
  root.dataset.uiZoom = String(n);
}

/** Sets the size (clamped to a step) and says so in the status line. */
export function setUiTextSize(size: number): number {
  const n = clampUiTextSize(size);
  setPrefs({ uiTextSize: n });
  notify(`Interface text size: ${n} %`);
  return n;
}

export const biggerUiText = (): number => setUiTextSize(usePrefs.getState().uiTextSize + UI_TEXT_STEP);
export const smallerUiText = (): number => setUiTextSize(usePrefs.getState().uiTextSize - UI_TEXT_STEP);
export const resetUiText = (): number => setUiTextSize(UI_TEXT_DEFAULT);

/** App's hook: the size kept, on the page. */
export function useUiTextSize(): void {
  const size = usePrefs((p) => p.uiTextSize);
  useEffect(() => { applyUiTextSize(size); }, [size]);
}
