/**
 * A click on a dug excavation in the 3D view (decision 5333). A trench or a pit is seen through what lies over it: the topsoil
 * strip stripped above it (a thin translucent body over the whole dig) and a platform's unseen face laid over the ground. The
 * ray meets those first, so a click on the hole took the strip, the platform, or nothing of the dig at all. Here: when the first
 * hit is such a cover and the first hit behind the covers is a trench or pit, the click takes the dig; anything else met in
 * between (a footing standing in the trench, the terrain over it) keeps the first hit. Tab still reaches the strip.
 */

import type { NodeDto } from '../engine/protocol';

export const EXCAVATION = 'LapinExcavation';

/** One hit along the ray, nearest first: the element it is on, and whether it is a platform's unseen face. */
export interface RayHit { id: string | null | undefined; over?: boolean }

const isTopsoil = (n: NodeDto | undefined) => n?.type === EXCAVATION && n.props.kind === 'topsoil';
const isDig = (n: NodeDto | undefined) => n?.type === EXCAVATION && n.props.kind !== 'topsoil';

/** Whether a hit covers a dig without hiding it: a topsoil strip, or a platform's unseen face. */
export const isCover = (h: RayHit, nodes: ReadonlyMap<string, NodeDto>): boolean => !!h.over || (!!h.id && isTopsoil(nodes.get(h.id)));

/** The index of the hit a click takes: the trench or pit right behind the covers the ray met first, else 0 (the first hit). */
export function throughCovers(hits: readonly RayHit[], nodes: ReadonlyMap<string, NodeDto>): number {
  let i = 0;
  while (i < hits.length && isCover(hits[i], nodes)) i++;
  return i > 0 && i < hits.length && isDig(nodes.get(hits[i].id ?? '')) ? i : 0;
}
