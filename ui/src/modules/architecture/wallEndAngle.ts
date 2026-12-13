/**
 * A wall's free end bevelled in plan (in-app report #307, decision 3340): the end cut at an angle from square, through its
 * point on the axis, every layer ending on the one line (the engine's `startAngle` / `endAngle`, degrees from square; positive
 * takes the left face, +Y of the axis, on past the end). Set in the Wall section (Cut angle at start / at end) or by the grip
 * on the end's cut line in plan, dragged round the end's axis point; a joined end is the join's, so its grip is not offered.
 */

import type { Grip, GripStep, Vec2 } from '../../platform/module';
import type { NodeDto, RelationDto } from '../../engine/protocol';
import type { Arc } from '../../viewport/arc';

/** The steepest an end may be cut, degrees from square (the engine's Joins.MaxEndAngle). */
export const END_ANGLE_MAX = 80;

export const END_ANGLE_TIP = 'The end cut at an angle in plan, in degrees from square (0 or empty: square). + takes the left face (L) on past the end, − the right face (R); the cut goes through the end of the axis and every layer ends on it. A free end only: a joined end is cut by its join. Its grip in plan drags it.';

type End = 'start' | 'end';

/** The wall's own angle at an end, degrees from square (0 when square). */
export function endAngleOf(props: Record<string, unknown>, end: End): number {
  const v = props[end === 'start' ? 'startAngle' : 'endAngle'];
  return typeof v === 'number' && Number.isFinite(v) ? v : 0;
}

const unit = (c: Arc): Vec2 | null => {
  const dx = c.b.x - c.a.x, dy = c.b.y - c.a.y, l = Math.hypot(dx, dy);
  return l < 1e-9 ? null : { x: dx / l, y: dy / l };
};

/** The end's axis point, the way out of the wall there, and the axis's left. */
function frame(c: Arc, end: End): { p: Vec2; out: Vec2; left: Vec2 } | null {
  const d = unit(c);
  if (!d) return null;
  return { p: end === 'start' ? c.a : c.b, out: end === 'start' ? { x: -d.x, y: -d.y } : d, left: { x: -d.y, y: d.x } };
}

/** The point of the end's cut line `y` left of the axis (negative: right), for an end at `angle` degrees from square. */
export function endCutPoint(c: Arc, end: End, angle: number, y: number): Vec2 | null {
  const f = frame(c, end);
  if (!f) return null;
  const reach = y * Math.tan((Math.max(-END_ANGLE_MAX, Math.min(END_ANGLE_MAX, angle)) * Math.PI) / 180);
  return { x: f.p.x + f.out.x * reach + f.left.x * y, y: f.p.y + f.out.y * reach + f.left.y * y };
}

/** The angle from square of the cut through the end's axis point and `to` (held within ±80°); null on the axis's own line. */
export function endAngleThrough(c: Arc, end: End, to: Vec2): number | null {
  const f = frame(c, end);
  if (!f) return null;
  const q = { x: to.x - f.p.x, y: to.y - f.p.y };
  const u = q.x * f.out.x + q.y * f.out.y, v = q.x * f.left.x + q.y * f.left.y;
  if (Math.abs(v) < 1e-6) return null;
  const deg = (Math.atan(u / v) * 180) / Math.PI;
  return Math.round(Math.max(-END_ANGLE_MAX, Math.min(END_ANGLE_MAX, deg)) * 1e6) / 1e6;
}

/**
 * Whether a wall's end is joined: a wall it is connected to (IfcRelConnectsPathElements) whose axis passes within both walls'
 * thicknesses of the end's point (an L meets it there, a T at the other's axis or face).
 */
export function endJoined(id: string, c: Arc, end: End, nodes: ReadonlyMap<string, NodeDto>, relations: Iterable<RelationDto>,
  thickness: (n: NodeDto) => number, axis: (n: NodeDto) => Arc | null): boolean {
  const p = end === 'start' ? c.a : c.b;
  const own = nodes.get(id);
  for (const r of relations) {
    if (r.class !== 'IfcRelConnectsPathElements' || (r.relating !== id && !r.related.includes(id))) continue;
    for (const otherId of [r.relating, ...r.related]) {
      if (otherId === id) continue;
      const other = nodes.get(otherId);
      const oc = other ? axis(other) : null;
      if (!other || !oc) continue;
      const reach = thickness(other) + (own ? thickness(own) : 0) + 0.01;
      if (distanceToSegment(p, oc) <= reach) return true;
    }
  }
  return false;
}

function distanceToSegment(p: Vec2, c: Arc): number {
  const dx = c.b.x - c.a.x, dy = c.b.y - c.a.y, l2 = dx * dx + dy * dy;
  const t = l2 < 1e-18 ? 0 : Math.max(0, Math.min(1, ((p.x - c.a.x) * dx + (p.y - c.a.y) * dy) / l2));
  return Math.hypot(p.x - (c.a.x + dx * t), p.y - (c.a.y + dy * t));
}

/**
 * The grips that bevel a straight wall's free ends: one on each free end's cut line, at its left face (its right one when
 * the left face is on the axis), dragged round the end's axis point; right-click squares the end again.
 */
export function endAngleGrips(id: string, c: Arc, props: Record<string, unknown>, faces: { left: number; right: number }, free: (end: End) => boolean): Grip[] {
  if (Math.abs(c.rise) > 1e-6) return [];
  const y = Math.abs(faces.left) > 1e-6 ? faces.left : faces.right;
  if (Math.abs(y) < 1e-6) return [];
  const set = (end: End, angle: number): GripStep => ({ command: 'architecture.setWallEndAngle', args: { ids: [id], end, angle } });
  const out: Grip[] = [];
  for (const end of ['start', 'end'] as const) {
    if (!free(end)) continue;
    const angle = endAngleOf(props, end);
    const at = endCutPoint(c, end, angle, y);
    if (!at) continue;
    out.push({
      key: `angle:${end}`, kind: 'rotate', at, stretch: false, yields: true,
      title: 'Drag to cut the end at an angle (bevel)',
      // Its cut line as the drag would make it, from face to face.
      trace: (to) => {
        const a = endAngleThrough(c, end, to);
        if (a == null) return null;
        const p = endCutPoint(c, end, a, faces.left), q = endCutPoint(c, end, a, faces.right);
        return p && q ? [p, q] : null;
      },
      step: (to) => { const a = endAngleThrough(c, end, to); return a == null ? null : set(end, a); },
      ...(Math.abs(angle) > 1e-9 ? { menu: [{ label: 'Square this end', run: () => set(end, 0) }] } : {}),
    });
  }
  return out;
}
