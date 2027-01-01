/**
 * The ground over an excavation in the 3D view (decision 5289): the terrain keeps the earth an excavation took as a part of its
 * own (key `backfill:<excavation id>`), drawn only while the excavation is not, so the hole shows while the trench is dug (its
 * phase shown, the 4D's days it is open) and the ground is whole before and after. The engine's drawings decide the same
 * (ExcavationBackfill); here it is worked out from the views' looks, the other sources' (a phase, the 4D, a storey, a hide).
 */

import type { RenderItem } from '../../engine/protocol';
import type { Look } from '../../platform/looks';

export const SOURCE = 'groundCuts';
export const PREFIX = 'backfill:';

/** The terrains' parts standing for excavations: [terrain id, part key, excavation id]. */
export function backfillParts(render: ReadonlyMap<string, RenderItem>): [string, string, string][] {
  const out: [string, string, string][] = [];
  for (const r of render.values())
    for (const p of r.parts ?? []) if (p.key?.startsWith(PREFIX)) out.push([r.nodeId, p.key, p.key.slice(PREFIX.length)]);
  return out;
}

/** The looks hiding each such part whose excavation is drawn: not hidden by any other source's look, and in the render. */
export function backfillLooks(parts: [string, string, string][], render: ReadonlyMap<string, RenderItem>, bySource: Record<string, Record<string, Look>>): Record<string, Look> {
  const looks: Record<string, Look> = {};
  const hidden = (id: string) => Object.entries(bySource).some(([source, map]) => source !== SOURCE && !!map[id]?.hidden);
  for (const [terrain, key, excavation] of parts) {
    if (!render.has(excavation) || hidden(excavation)) continue;
    const l = looks[terrain] ?? (looks[terrain] = { parts: {} });
    l.parts![key] = { hidden: true };
  }
  return looks;
}

/** What the looks say, as a string: set again only when it changes (a look set wakes every other source's listener). */
export const signature = (looks: Record<string, Look>): string =>
  Object.entries(looks).map(([id, l]) => `${id}:${Object.keys(l.parts ?? {}).sort().join(',')}`).sort().join(';');
