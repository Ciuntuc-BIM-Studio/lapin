/**
 * An element's hatch origin (docs/plan-material-graphics.md, stage 1): where its surface hatches and cut bands start, `[u, v]`
 * metres in the element's own frame (u along its axis from the start, else right from its leftmost point; v up from its base in
 * elevations and sections, to the left of the axis in a plan). Stored as the attribute `hatchOrigin`; `element.setHatchOrigin`.
 */

import type { NodeDto } from '../../engine/protocol';

/**
 * The classes whose surfaces and cuts hatch with their materials, so a hatch origin means something. A room's (report #183) is
 * where its floor finish hatch starts in plan: right (x) and up (y), in the model's directions, from the lowest left corner of its
 * outline's bounds.
 */
export const HATCH_ORIGIN_TYPES = new Set([
  'IfcWall', 'IfcWallStandardCase', 'IfcCurtainWall', 'IfcSlab', 'IfcRoof', 'IfcCovering', 'IfcPlate', 'IfcColumn', 'IfcBeam', 'IfcMember', 'IfcFooting', 'IfcSpace',
]);

/** Classes whose hatch origin is a plan's only (a room's finish hatch): no grip in an elevation or a section. */
export const PLAN_ONLY_ORIGIN = new Set(['IfcSpace']);

export const hasHatchOrigin = (node: NodeDto): boolean => HATCH_ORIGIN_TYPES.has(node.type);

/** The origin an element carries, or null (none: the view's, or a real-size pattern's base). */
export function hatchOriginOf(node: NodeDto): [number, number] | null {
  const o = node.props.hatchOrigin;
  return Array.isArray(o) && o.length >= 2 && typeof o[0] === 'number' && typeof o[1] === 'number' ? [o[0], o[1]] : null;
}

/** One coordinate changed: the other stays (0 when the element has no origin yet); empty (null) counts as 0. */
export function withCoordinate(current: [number, number] | null, axis: 0 | 1, metres: number | null): [number, number] {
  const next: [number, number] = current ? [current[0], current[1]] : [0, 0];
  next[axis] = metres ?? 0;
  return next;
}

/** element.setHatchOrigin's arguments: many elements, one undo step; null clears. */
export function setOriginArgs(ids: readonly string[], origin: [number, number] | null): Record<string, unknown> {
  return { ...(ids.length === 1 ? { id: ids[0] } : { ids: [...ids] }), origin };
}

/**
 * architecture.roomHatchOriginAtCorner's arguments: the rooms, and the plan shown (its orientation decides which corner is the
 * lowest left on screen); none when the plan is not in front.
 */
export function cornerArgs(ids: readonly string[], pane: { view: string; planViewId: string | null; storeyId: string | null }): Record<string, unknown> {
  const view = pane.view === 'plan' ? pane.planViewId ?? (pane.storeyId ? `plan:${pane.storeyId}` : null) : null;
  return { ...(ids.length === 1 ? { id: ids[0] } : { ids: [...ids] }), ...(view ? { view } : {}) };
}

/**
 * Whether an element's texture starts at its hatch origin (forum topic 660, decision 5080): the part's `followHatch` in its
 * `textureMap`, else the element's, else yes (a project saved before is upgraded so its textures stay where they lay).
 */
export function textureFollowsHatch(node: NodeDto | undefined, part?: string): boolean {
  const map = node?.props.textureMap as { followHatch?: unknown; parts?: Record<string, { followHatch?: unknown } | undefined> } | undefined;
  const p = part ? map?.parts?.[part] : undefined;
  const v = p && 'followHatch' in p ? p.followHatch : map?.followHatch;
  return v !== false;
}

/** Whether any of an element's textures keeps an origin of its own, apart from the hatch's (Align texture to hatch has work to do). */
export function textureApart(node: NodeDto | undefined): boolean {
  const map = node?.props.textureMap as { followHatch?: unknown; origin?: unknown; parts?: Record<string, Record<string, unknown> | undefined> } | undefined;
  if (!map) return false;
  if (map.followHatch === false || map.origin != null) return true;
  return Object.values(map.parts ?? {}).some((p) => p != null && (p.followHatch === false || p.origin != null));
}
