/**
 * A room separation line's grips (forum topic 80): selected on its plan, it is edited where it is instead of being deleted and
 * drawn again. A line's ends; a polyline's corners (Ctrl/⌘-click takes one out) and its sides' middles (dragged: the side moves
 * parallel to itself; Ctrl/⌘-click: a corner there), a closed one's as an outline's; an arc's ends and middle (the arc through
 * them) and its centre; a circle's centre and radius. Each drag is one `architecture.updateRoomDivider` (one undo step), and the
 * rooms around it find their outlines again.
 */

import type { NodeDto } from '../../engine/protocol';
import type { Grip, GripStep, Vec2 } from '../../platform/module';
import { alongOf, alongOfChain, keepLine, outlineGrips } from '../../viewport/gripKit';
import { arcThrough, fromJson, toJson, type Shape } from '../../viewport/cad/shapes';

export const isRoomDivider = (n: NodeDto): boolean => n.type === 'IfcVirtualElement' && !!n.props.shape && typeof n.props.shape === 'object';

export function roomDividerGrips(node: NodeDto): Grip[] {
  if (!isRoomDivider(node) || !node.editable) return [];
  const s = fromJson(node.props.shape as Record<string, unknown>);
  if (!s) return [];
  const save = (next: Shape): GripStep => ({ command: 'architecture.updateRoomDivider', args: { id: node.id, shape: toJson(next) } });
  const on = (c: Vec2, r: number, t: number): Vec2 => ({ x: c.x + Math.cos(t) * r, y: c.y + Math.sin(t) * r });
  switch (s.type) {
    case 'line':
      return [
        { key: 'start', kind: 'end', at: s.a, step: (to) => save({ ...s, a: to }), ...keepLine(alongOf(s.b, s.a)) },
        { key: 'end', kind: 'end', at: s.b, step: (to) => save({ ...s, b: to }), ...keepLine(alongOf(s.a, s.b)) },
      ];
    case 'polyline': {
      // Bent sides (an imported line's arcs) keep their bends: only the corners move then.
      const bent = (s.bulges ?? []).some((b) => Math.abs(b) > 1e-12);
      if (s.closed && s.pts.length >= 3 && !bent) return outlineGrips({ pts: s.pts }, (o) => save({ ...s, pts: o.pts }));
      const min = s.closed ? 3 : 2;
      const out: Grip[] = s.pts.map((q, i) => ({
        key: `p${i}`, kind: 'vertex' as const, at: q,
        step: (p: Vec2) => save({ ...s, pts: s.pts.map((x, j) => (j === i ? p : x)) }),
        ...(s.closed || bent ? {} : keepLine(alongOfChain(s.pts, i))),
        remove: () => (s.pts.length > min ? save({ ...s, pts: s.pts.filter((_, j) => j !== i), ...(s.bulges ? { bulges: s.bulges.filter((_, j) => j !== i) } : {}) }) : null),
      }));
      if (bent) return out;
      for (let i = 0; i + 1 < s.pts.length; i++) {
        const a = s.pts[i], b = s.pts[i + 1], m = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
        out.push({
          key: `e${i}`, kind: 'edgeMid', at: m, title: 'Drag: the side moves parallel to itself · Ctrl/⌘-click: a corner here',
          step: (p: Vec2) => {
            const len = Math.hypot(b.x - a.x, b.y - a.y) || 1, n = { x: -(b.y - a.y) / len, y: (b.x - a.x) / len };
            const d = (p.x - m.x) * n.x + (p.y - m.y) * n.y;
            return save({ ...s, pts: s.pts.map((x, j) => (j === i || j === i + 1 ? { x: x.x + n.x * d, y: x.y + n.y * d } : x)) });
          },
          insert: () => save({ ...s, pts: [...s.pts.slice(0, i + 1), m, ...s.pts.slice(i + 1)] }),
        });
      }
      return out;
    }
    case 'circle':
      return [
        { key: 'c', kind: 'centre', at: s.c, title: 'Drag: the circle moves', step: (p) => save({ ...s, c: p }) },
        { key: 'r', kind: 'radius', at: on(s.c, s.r, Math.PI / 4), center: s.c, title: 'Drag: its radius', step: (p) => save({ ...s, r: Math.max(0.01, Math.hypot(p.x - s.c.x, p.y - s.c.y)) }) },
      ];
    case 'arc': {
      const sweep = (((s.end - s.start) % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
      const [a, m, b] = [on(s.c, s.r, s.start), on(s.c, s.r, s.start + sweep / 2), on(s.c, s.r, s.end)];
      // The arc through its three points, a line when they fall on one.
      const through = (p: Vec2, q: Vec2, r: Vec2): GripStep => save(arcThrough(p, q, r) ?? { type: 'line', a: p, b: r });
      return [
        { key: 'c', kind: 'centre', at: s.c, title: 'Drag: the arc moves', step: (p) => save({ ...s, c: p }) },
        { key: 's', kind: 'end', at: a, title: 'Drag: the arc through its other end and its middle', step: (p) => through(p, m, b) },
        { key: 'e', kind: 'end', at: b, title: 'Drag: the arc through its other end and its middle', step: (p) => through(a, m, p) },
        { key: 'm', kind: 'radius', at: m, title: 'Drag: the arc through the point, its ends staying', step: (p) => through(a, p, b) },
      ];
    }
    default:
      return [];
  }
}
