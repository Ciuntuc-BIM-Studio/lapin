/**
 * DXF export profiles (forum topic 361, decisions 1510–1514): Lapin's (Lapin (classic), Clean plot, Consultant coordination,
 * Fabrication, BIM round-trip) and the project's own, as the engine lists them (`export.dxfProfiles`). The one last chosen is
 * remembered on this computer; `classic` writes the DXF Lapin always wrote.
 */

import type { MenuItem } from '../shell/ContextMenu';
import { query } from '../engine/session';

export interface DxfProfileDto {
  id: string;
  name: string;
  note?: string;
  layers: string;
  colors: string;
  hatches: string;
  xdata: boolean;
  content: string;
  builtIn: boolean;
}

const KEY = 'lapin.dxfProfile';
export const CLASSIC = 'classic';

export async function dxfProfiles(): Promise<DxfProfileDto[]> {
  const r = await query<{ profiles?: DxfProfileDto[] }>('export.dxfProfiles').catch(() => null);
  return r?.profiles ?? [];
}

/** The profile last chosen here (classic when none, or when it is no longer listed). */
export function currentDxfProfile(profiles: DxfProfileDto[] = []): string {
  let id = CLASSIC;
  try { id = localStorage.getItem(KEY) || CLASSIC; } catch { /* none kept */ }
  return profiles.length === 0 || profiles.some((p) => p.id === id) ? id : CLASSIC;
}

export function rememberDxfProfile(id: string): void {
  try { localStorage.setItem(KEY, id); } catch { /* kept for this session */ }
}

/** The export's argument: none for the classic DXF, so a project without profiles writes what it always did. */
export function profileArg(id: string): { profile?: string } {
  return id && id !== CLASSIC ? { profile: id } : {};
}

/** The profiles as menu entries, the current one ticked, each saying what it does (`hints`: a submenu's are not translated, so none there); a built-in name is translated, the project's is its own. */
export function profileItems(profiles: DxfProfileDto[], current: string, pick: (id: string) => void, hints = true): MenuItem[] {
  return profiles.map((p) => ({
    label: p.name,
    raw: !p.builtIn,
    hint: hints && p.builtIn ? p.note : undefined,
    checked: p.id === current,
    onSelect: () => { rememberDxfProfile(p.id); pick(p.id); },
  }));
}
