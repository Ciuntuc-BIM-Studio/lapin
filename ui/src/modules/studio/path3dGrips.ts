/**
 * A 3D path's points as grips (forum topic 381, decisions 1177–1178): in plan, a point dragged where it goes, its height kept;
 * in 3D, up or down and across the path. Each drop one `studio.updatePath3d` (one undo step), and a solid swept along the
 * path follows it. Closed and Smooth are its Properties' own fields.
 */

import type { Grip, Grip3D, GripStep, Vec3 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';

export type P3 = [number, number, number];

/** A 3D path's points as it keeps them. */
export function pathPoints(node: NodeDto): P3[] {
  const v = node.props.points;
  return Array.isArray(v) ? v.filter((p): p is number[] => Array.isArray(p) && p.length >= 3).map((p) => [Number(p[0]), Number(p[1]), Number(p[2])]) : [];
}

/** The path with its point `i` put at `to`. */
export const withPoint = (pts: readonly P3[], i: number, to: P3): P3[] => pts.map((p, k) => (k === i ? to : p));

const step = (id: string, points: P3[]): GripStep => ({ command: 'studio.updatePath3d', args: { id, points } });

/** In plan: each point dragged across the plan, its height kept. */
export function path3dGrips(node: NodeDto): Grip[] {
  const pts = pathPoints(node);
  return pts.map((p, i) => ({
    key: `p${i}`, kind: i === 0 || i === pts.length - 1 ? 'end' : 'vertex', at: { x: p[0], y: p[1] },
    title: 'Drag: the point in plan, its height kept',
    step: (to) => step(node.id, withPoint(pts, i, [to.x, to.y, p[2]])),
  }));
}

/** Across the path at point `i`, level: square to the run through its neighbours seen in plan; along x when the run is upright. */
export function acrossAt(pts: readonly P3[], i: number): Vec3 {
  const a = pts[Math.max(i - 1, 0)]!, b = pts[Math.min(i + 1, pts.length - 1)]!;
  const dx = b[0] - a[0], dy = b[1] - a[1], l = Math.hypot(dx, dy);
  return l < 1e-9 ? { x: 1, y: 0, z: 0 } : { x: -dy / l || 0, y: dx / l || 0, z: 0 };
}

/** In 3D: each point dragged up or down, and across the path (Shift: across only, its height kept). */
export function path3dGrips3d(node: NodeDto): Grip3D[] {
  const pts = pathPoints(node);
  return pts.map((p, i): Grip3D => {
    const across = acrossAt(pts, i);
    return {
      key: `p${i}`, kind: 'height', bothSides: true, at: { x: p[0], y: p[1], z: p[2] }, dir: { x: 0, y: 0, z: 1 }, across,
      title: 'Drag: the point up or down, and across the path',
      step: (by, along = 0) => step(node.id, withPoint(pts, i, [p[0] + across.x * along, p[1] + across.y * along, p[2] + by])),
    };
  });
}
