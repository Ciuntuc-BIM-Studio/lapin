/**
 * Workspace UI Pack export/import (forum topics 539 & 454):
 * serializes user UI preferences, shortcuts, ribbon customizations, and panel layout
 * into a portable JSON pack so teams or machines can share an identical workspace setup.
 */

export interface WorkspaceUiPack {
  format: 'lapin-workspace-pack';
  version: 1;
  name: string;
  exportedAt: string;
  entries: Record<string, string>;
}

const DEFAULT_PREFIXES = ['lapin.prefs', 'lapin.workspace', 'lapin.ribbon', 'lapin.shortcuts', 'lapin.quad', 'lapin.panels'];

export function exportWorkspacePack(
  name: string,
  storage: Pick<Storage, 'length' | 'key' | 'getItem'> = localStorage,
  prefixes: readonly string[] = DEFAULT_PREFIXES,
): WorkspaceUiPack {
  const entries: Record<string, string> = {};
  for (let i = 0; i < storage.length; i++) {
    const k = storage.key(i);
    if (!k) continue;
    if (!prefixes.some((p) => k === p || k.startsWith(p + '.') || k.startsWith(p + ':'))) continue;
    const v = storage.getItem(k);
    if (v !== null) entries[k] = v;
  }
  return {
    format: 'lapin-workspace-pack',
    version: 1,
    name: name.trim() || 'Lapin Workspace',
    exportedAt: new Date().toISOString(),
    entries,
  };
}

export function parseWorkspacePack(raw: string): WorkspaceUiPack {
  let parsed: unknown;
  try {
    parsed = JSON.parse(raw);
  } catch {
    throw new Error('Workspace pack is not valid JSON.');
  }
  if (!parsed || typeof parsed !== 'object') throw new Error('Workspace pack must be a JSON object.');
  const obj = parsed as Record<string, unknown>;
  if (obj.format !== 'lapin-workspace-pack' || obj.version !== 1)
    throw new Error('Unsupported workspace pack format or version.');
  if (!obj.entries || typeof obj.entries !== 'object' || Array.isArray(obj.entries))
    throw new Error('Workspace pack is missing its entries map.');
  const clean: Record<string, string> = {};
  for (const [k, v] of Object.entries(obj.entries as Record<string, unknown>)) {
    if (typeof v === 'string') clean[k] = v;
  }
  return {
    format: 'lapin-workspace-pack',
    version: 1,
    name: typeof obj.name === 'string' && obj.name.trim() ? obj.name.trim() : 'Imported Workspace',
    exportedAt: typeof obj.exportedAt === 'string' ? obj.exportedAt : new Date().toISOString(),
    entries: clean,
  };
}

export function applyWorkspacePack(
  pack: WorkspaceUiPack,
  storage: Pick<Storage, 'setItem'> = localStorage,
): { applied: number } {
  let applied = 0;
  for (const [k, v] of Object.entries(pack.entries)) {
    storage.setItem(k, v);
    applied++;
  }
  return { applied };
}
