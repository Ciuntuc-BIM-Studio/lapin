/**
 * Opening Material standards on a tab of choice (apart from the dialog, so a caller does not load it), and the way back to the
 * dialog it was opened from (issue #171, decision 999): Materials, on the material and tab it showed, or Drafting standards.
 */

import { useUi } from '../../app/store';

export type MaterialStandardsTab = 'project' | 'store';
/** The dialog Material standards was opened from, to go back to; null: opened on its own. */
export type MaterialStandardsFrom = { dialog: 'materials'; material?: string | null; tab?: 'appearance' | 'graphics' | 'data' } | { dialog: 'standards' } | null;
let next: MaterialStandardsTab | null = null;
let from: MaterialStandardsFrom = null;

/** Opens the dialog, on the tab asked for, remembering the dialog it came from. */
export function openMaterialStandards(tab?: MaterialStandardsTab, origin: MaterialStandardsFrom = null): void {
  next = tab ?? null;
  from = origin;
  useUi.setState({ dialog: 'materialStandards' });
}

/** The tab the dialog was opened on, read once while it first renders. */
export function takeMaterialStandardsTab(): MaterialStandardsTab | null {
  const t = next;
  next = null;
  return t;
}

/** The dialog it was opened from (read while it first renders, which may happen twice; forgotten by `clearMaterialStandardsFrom`). */
export const materialStandardsFrom = (): MaterialStandardsFrom => from;

/** Forgets it once the dialog is up, so the next opening on its own has no way back. */
export function clearMaterialStandardsFrom(): void { from = null; }

/** Back to the dialog Material standards came from: Materials opens again on the material and tab it showed. */
export function backFromMaterialStandards(origin: NonNullable<MaterialStandardsFrom>): void {
  if (origin.dialog === 'materials') useUi.setState({ dialog: 'materials', materialFocus: origin.material ? { name: origin.material, tab: origin.tab ?? 'appearance' } : null });
  else useUi.setState({ dialog: origin.dialog });
}

/** The way back's label. */
export const backLabel = (origin: NonNullable<MaterialStandardsFrom>): string => (origin.dialog === 'materials' ? 'Back to Materials' : 'Back to Drafting standards');
