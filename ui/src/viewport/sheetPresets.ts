/**
 * Sheet layout presets (forum topic 211, `sheet.saveLayoutPreset` / `sheet.applyLayoutPreset` / `sheet.listLayoutPresets`): a
 * sheet's paper, orientation and the place and size of each of its views, saved under a name in the project and applied to
 * another sheet, in the order its views are placed. The sheet's Layout menu lists them; what the menu holds is here.
 */

import type { MenuItem } from '../shell/ContextMenu';
import { execute, query } from '../engine/session';

export interface LayoutPresetDto { name: string; paper: string; orientation: string; slots: number }

export async function layoutPresets(): Promise<LayoutPresetDto[]> {
  const r = await query<{ presets?: LayoutPresetDto[] }>('sheet.listLayoutPresets').catch(() => null);
  return r?.presets ?? [];
}

/** A preset as the menu hints it: its paper and how many views it places ("A1 · 3×"), the same in every language. */
export const presetHint = (p: LayoutPresetDto): string => `${p.paper} · ${p.slots}×`;

/** The menu: save this layout under a name, then each preset to apply (a preset with no places still sets the paper). */
export function presetItems(
  presets: LayoutPresetDto[],
  save: () => void,
  apply: (name: string) => void,
  editable = true,
): MenuItem[] {
  return [
    { label: 'Save layout as preset…', onSelect: save, disabled: !editable },
    ...presets.map((p) => ({ label: p.name, raw: true, hint: presetHint(p), disabled: !editable, onSelect: () => apply(p.name) })),
  ];
}

/** Saves the sheet's layout under `name`; true when the engine took it. */
export async function savePreset(sheetId: string, name: string): Promise<boolean> {
  const n = name.trim();
  if (!n) return false;
  await execute('sheet.saveLayoutPreset', { id: sheetId, name: n });
  return true;
}

/** Applies a preset to the sheet. */
export const applyPreset = (sheetId: string, name: string) => execute('sheet.applyLayoutPreset', { id: sheetId, name });
