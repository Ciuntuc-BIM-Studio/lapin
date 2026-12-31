/**
 * A wall layer's own texture mapping (GitHub #265, #266, #245; decision 3935): the element's attribute `textureMap`, its `parts`
 * keyed by the layer (`layer:<n>`, the type's layer index), each `{projection?, origin?: [u, v], rotation?}`; set by
 * `element.setTextureMap`, one undo step for every selected wall. What a layer does not set is the element's, then the material's.
 */

import type { NodeDto } from '../../engine/protocol';
import { PROJECTIONS, type Projection } from '../core/textureProjection';

export interface PartTextureMap { projection?: Projection; origin?: [number, number]; rotation?: number; followHatch?: boolean }

/** The layer's own mapping as stored (nothing it does not set). */
export function partTextureMap(node: NodeDto | undefined, key: string): PartTextureMap {
  const map = node?.props.textureMap as { parts?: Record<string, unknown> } | undefined;
  const raw = map?.parts?.[key];
  if (!raw || typeof raw !== 'object') return {};
  const o = raw as Record<string, unknown>;
  const out: PartTextureMap = {};
  if (typeof o.projection === 'string' && (PROJECTIONS as string[]).includes(o.projection)) out.projection = o.projection as Projection;
  if (Array.isArray(o.origin) && o.origin.length >= 2 && o.origin.every((v) => typeof v === 'number')) out.origin = [o.origin[0] as number, o.origin[1] as number];
  if (typeof o.rotation === 'number') out.rotation = o.rotation;
  if (typeof o.followHatch === 'boolean') out.followHatch = o.followHatch;
  return out;
}

/** Whether the layer has a mapping of its own. */
export const hasPartTextureMap = (node: NodeDto | undefined, key: string): boolean => Object.keys(partTextureMap(node, key)).length > 0;

/** The origin with one coordinate typed (0 along, 1 up); null when both are then empty (back to none). */
export function withOrigin(origin: [number, number] | undefined, axis: 0 | 1, v: number | null): [number, number] | null {
  const o: [number | null, number | null] = origin ? [origin[0], origin[1]] : [null, null];
  o[axis] = v;
  if (o[0] == null && o[1] == null) return null;
  return [o[0] ?? 0, o[1] ?? 0];
}

/** element.setTextureMap's arguments for the layer `key` of the walls `ids`. */
export const setLayerTextureArgs = (ids: string[], key: string, fields: Record<string, unknown>) => ({ ids, part: key, ...fields });

/** The layer's key: the type's layer index (a flipped wall lists its layers the other way round). */
export const layerKey = (shownIndex: number, count: number, flipped: boolean) => `layer:${flipped ? count - 1 - shownIndex : shownIndex}`;
