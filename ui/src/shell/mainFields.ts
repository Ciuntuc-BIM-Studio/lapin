/**
 * A selection's main fields: its class's first editable fields that apply to it (a wall's height, a slab's thickness),
 * in the class's order. One list for every place that shows them in short: the Focus mode's selection card and the Info
 * bar (shell/InfoBar.tsx), so neither keeps rules of its own.
 */

import { fieldShown, type FieldDescriptor } from '../engine/protocol';

/** How many the selection card shows; the Info bar, with a whole row, may show more of the same list. */
export const MAIN_FIELDS = 3;

export function mainFields(fields: readonly FieldDescriptor[] | undefined, props: Record<string, unknown>, max = MAIN_FIELDS): FieldDescriptor[] {
  return (fields ?? []).filter((f) => !f.readOnly && fieldShown(f, props)).slice(0, max);
}
