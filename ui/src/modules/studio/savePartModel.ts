/**
 * Save as part and Explode part (docs/plan-unified-modelling.md §4.6, stage U7, decision 3805): what the right-click offers, the
 * request each command sends, and the sentences said afterwards. Pure: the dialog, the commands and the menu read these.
 */

import type { NodeDto } from '../../engine/protocol';
import { isClosedOutline } from './families/familyModel';

type Nodes = ReadonlyMap<string, NodeDto>;

/** A placed part: a Studio solid of operation `part`. */
export const isPlaced = (n?: NodeDto): boolean => !!n && n.props.operation === 'part';

/** What the engine's studio.savePartInfo says of a selection (the dialog's list). */
export interface SavePartInfo {
  name?: string;
  ifcClass?: string;
  storeyId?: string | null;
  origin?: number[];
  items?: { id: string; name: string; as: 'body' | 'cut' | 'member' }[];
  refused?: string;
}

/** What a selection holds that can go into a part: a Studio solid, a closed draft or an element of a storey (never a placed part). */
export function savableIds(selected: readonly string[], nodes: Nodes): string[] {
  return selected.filter((id) => {
    const n = nodes.get(id);
    if (!n || !n.editable || isPlaced(n)) return false;
    return isClosedOutline(n as never) || (n.type !== 'IfcAnnotation' && !!n.storeyId);
  });
}

/** Whether the right-click offers Save as part…: something savable is selected (not only placed parts). */
export const savePartOffered = (selected: readonly string[], nodes: Nodes): boolean => savableIds(selected, nodes).length > 0;

/** The placed parts of the selection. */
export const placedPartsOf = (selected: readonly string[], nodes: Nodes): string[] => selected.filter((id) => isPlaced(nodes.get(id)));

/** Whether the right-click offers Explode part: the selection holds a placed part. */
export const explodeOffered = (selected: readonly string[], nodes: Nodes): boolean => placedPartsOf(selected, nodes).length > 0;

/** Whether EXPLODE means Explode part: a selection of placed parts and nothing else. */
export const explodeMeansPart = (selected: readonly string[], nodes: Nodes): boolean => selected.length > 0 && selected.every((id) => isPlaced(nodes.get(id)));

export interface SavePartForm { ids: readonly string[]; name: string; ifcClass: string; keep: boolean; origin: readonly number[] | null }

/** The arguments of studio.partFromSelection: the origin only when one was picked, `keep` only when set. */
export function partFromSelectionArgs(f: SavePartForm): Record<string, unknown> {
  return {
    ids: [...f.ids],
    name: f.name.trim() || 'Part',
    ...(f.ifcClass ? { ifcClass: f.ifcClass } : {}),
    ...(f.origin && f.origin.length >= 2 ? { origin: f.origin.slice(0, 3).map((v) => Math.round(v * 1e6) / 1e6) } : {}),
    ...(f.keep ? { keep: true } : {}),
  };
}

/** The arguments of studio.savePartInfo for the dialog. */
export function savePartInfoArgs(f: Pick<SavePartForm, 'ids' | 'name' | 'ifcClass' | 'origin'>): Record<string, unknown> {
  const { keep: _k, ...rest } = partFromSelectionArgs({ ...f, keep: false });
  return rest;
}

export interface SavedPart { id?: string; typeId?: string; bodies?: string[]; members?: string[]; fixed?: string[]; notes?: string[] }
export interface ExplodedPart { ids?: string[]; members?: string[]; fixed?: string[]; notes?: string[] }

/** What the command's result adds to the confirmation: the bodies kept as fixed triangles, and the engine's notes. */
export const extras = (r: { fixed?: string[]; notes?: string[] }): { fixed: string[]; notes: string[] } => ({ fixed: r.fixed ?? [], notes: r.notes ?? [] });

/** What to select after Explode part: the solids made and the members set free. */
export const explodedSelection = (r: ExplodedPart): string[] => [...(r.ids ?? []), ...(r.members ?? [])];
