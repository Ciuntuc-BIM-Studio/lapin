/**
 * The drag of picked points in the 3D view, shared by the SubD cage editor (modules/studio/SubDEdit3D.tsx) and a solid's own edges
 * and vertices moved (modules/studio/SubMove3D.tsx, docs/plan-studio-move-edges.md S3): where it goes from the base, the point the
 * cursor infers, the axis held (→ red, ← green, ↑ blue) and a distance or dx,dy,dz typed; and, once dropped, a distance typed after
 * the release that makes the same move that long instead (SketchUp's way, still one undo step).
 */

import type { Vec3 } from './camera';
import { moveTarget } from './moveIn3d';
import type { Lock3, Snapped3 } from './snap3d';

/** A drag in hand: where it began, what the cursor infers now, the axis held and the value typed. */
export interface PointDrag { base: Vec3; at: Snapped3 | null; lock: Lock3; text: string }

/**
 * Where the drag puts the base: the typed value, else the point inferred. A distance typed with an axis held goes along that axis
 * even when the cursor's inferred point lies on the base (the drag is then of no length, and the typed value would have no
 * direction and move nothing).
 */
export function dragTarget(d: PointDrag, parse: (s: string) => number | null): Vec3 | null {
  const { base, at, text, lock } = d;
  const flat = !at || Math.hypot(at.point.x - base.x, at.point.y - base.y, at.point.z - base.z) < 1e-9;
  const along = lock && text && flat
    ? { point: { x: base.x + (lock.axis === 'red' ? 1 : 0), y: base.y + (lock.axis === 'green' ? 1 : 0), z: base.z + (lock.axis === 'blue' ? 1 : 0) }, kind: at?.kind ?? 'On red axis' } as Snapped3
    : at;
  return moveTarget(base, along, text, lock, false, parse);
}

/** The translation from the base to the target. */
export const dragBy = (base: Vec3, to: Vec3): Vec3 => ({ x: to.x - base.x, y: to.y - base.y, z: to.z - base.z });

/**
 * A value typed after a drop: the move it asks instead of `by`, a distance along `by`'s direction or a dx,dy,dz; null while the
 * text means nothing.
 */
export function redoneBy(by: Vec3, text: string, parse: (s: string) => number | null): Vec3 | null {
  if (!text.trim()) return null;
  const along = { point: by, kind: 'On red axis' } as Snapped3;
  return moveTarget({ x: 0, y: 0, z: 0 }, along, text, null, false, parse);
}
