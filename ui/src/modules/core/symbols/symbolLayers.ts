/**
 * A symbol's layers in folders (GitHub #69, decision 1372): a layer marked `folder` holds the layers whose `parent` it is,
 * folders in folders. The engine works out what each placed copy shows (SymbolLayers.Of): a hidden folder hides all it holds.
 */

import type { SymLayer } from './symbolModel';

/** A new layer or folder, its id and name the next free. */
export function newLayer(layers: readonly SymLayer[], folder: boolean): SymLayer {
  let k = layers.length + 1;
  const base = folder ? 'folder' : 'layer';
  while (layers.some((l) => l.id === `${base}${k}`)) k++;
  return { id: `${base}${k}`, name: `${folder ? 'Folder' : 'Layer'} ${k}`, visible: true, opacity: 100, ...(folder ? { folder: true } : {}) };
}

/** Whether `folder` holds `id`, however deep (so a folder is never put inside what it holds). */
export function holds(layers: readonly SymLayer[], folder: string, id: string): boolean {
  const byId = new Map(layers.map((l) => [l.id, l]));
  const seen = new Set<string>();
  for (let up = byId.get(id)?.parent; up && !seen.has(up); up = byId.get(up)?.parent) {
    if (up === folder) return true;
    seen.add(up);
  }
  return false;
}

/** The layers in the order a tree lists them: each folder followed by what it holds, with how deep each sits. */
export function layerTree(layers: readonly SymLayer[]): { layer: SymLayer; depth: number }[] {
  const ids = new Set(layers.map((l) => l.id));
  const out: { layer: SymLayer; depth: number }[] = [];
  const done = new Set<string>();
  const walk = (parent: string | undefined, depth: number) => {
    for (const l of layers) {
      const p = l.parent && ids.has(l.parent) ? l.parent : undefined;
      if (p !== parent || done.has(l.id)) continue;
      done.add(l.id);
      out.push({ layer: l, depth });
      if (l.folder) walk(l.id, depth + 1);
    }
  };
  walk(undefined, 0);
  // What a loop of parents left out, at the top.
  for (const l of layers) if (!done.has(l.id)) out.push({ layer: l, depth: 0 });
  return out;
}
