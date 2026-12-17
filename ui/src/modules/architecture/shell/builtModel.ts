/**
 * The model a shell built, seen from its edit mode (decision 3815): hidden by default so the schema (body, cells, knives) shows
 * alone over the rest of the model drawn faded; the ribbon's "Built model" shows it faded behind the schema instead. The choice is
 * kept for the session, not saved.
 */

import { create } from 'zustand';
import type { NodeDto, RelationDto } from '../../../engine/protocol';
import { membersOf } from '../../../platform/groups';
import { shellGroupShell, shellOf } from './read';

export type BuiltModel = 'hidden' | 'faded';

export const useBuiltModel = create<{ mode: BuiltModel }>(() => ({ mode: 'hidden' }));

/** The elements a shell built: its group's members (decision 3811) and, from before the group, the elements marked with its layout. */
export function builtIds(shellId: string, nodes: ReadonlyMap<string, NodeDto>, relations: ReadonlyMap<string, RelationDto>): string[] {
  const out = new Set<string>();
  for (const n of nodes.values()) {
    if (shellOf(n) !== shellId) continue;
    if (n.type === 'IfcGroup' && shellGroupShell(n) === shellId) for (const m of membersOf(n.id, relations)) out.add(m);
    else if (n.type !== 'IfcGroup') out.add(n.id);
  }
  return [...out];
}
