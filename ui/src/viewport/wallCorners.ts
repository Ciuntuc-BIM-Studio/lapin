/**
 * A corner of two joined walls as the user sees it (forum topic 366, point 1; decision 1077): where their reference lines meet (the
 * faces they were drawn on, decision 685; their axes when they keep none), not where their axes do. Two straight walls joined end to
 * end (an L, their axis ends at one point) have one: the corner grip sits there and the Wall axis snap offers it. Dragging the grip
 * puts the corner where it is dropped: the axis corner is found so that the two reference lines, each set off its axis as the wall
 * keeps it, cross at that point (a few fixed-point steps: each line is its axis moved across), and the walls turn about their far ends.
 */

import type { NodeDto, RelationDto } from '../engine/protocol';
import type { Vec2 } from '../platform/module';
import { arcOf, isArc } from './arc';
import { referenceArc } from './wallReference';

/** One wall at a corner: its id, which of its ends is there, its far end (axis), and how far left of its axis its reference line lies. */
export interface CornerSide { id: string; end: 'start' | 'end'; far: Vec2; left: number }

/** A corner of two walls: where their reference lines meet, the axis corner, and the two walls. */
export interface WallCorner { at: Vec2; axis: Vec2; a: CornerSide; b: CornerSide }

const sub = (p: Vec2, q: Vec2): Vec2 => ({ x: p.x - q.x, y: p.y - q.y });
const cross = (p: Vec2, q: Vec2): number => p.x * q.y - p.y * q.x;

/** A wall's reference line when its axis runs to `corner` from its far end (or from the corner to it): a point on it and its direction. */
function lineOf(side: CornerSide, corner: Vec2): { p: Vec2; d: Vec2 } | null {
  // The axis as drawn: start → end.
  const [s, e] = side.end === 'end' ? [side.far, corner] : [corner, side.far];
  const d = sub(e, s);
  const l = Math.hypot(d.x, d.y);
  if (l < 1e-9) return null;
  const u = { x: d.x / l, y: d.y / l };
  return { p: { x: s.x - u.y * side.left, y: s.y + u.x * side.left }, d: u };
}

/** Where the two walls' reference lines cross, with the axis corner at `corner`; null when they run parallel. */
export function referenceCorner(a: CornerSide, b: CornerSide, corner: Vec2): Vec2 | null {
  const la = lineOf(a, corner), lb = lineOf(b, corner);
  if (!la || !lb) return null;
  const sin = cross(la.d, lb.d);
  if (Math.abs(sin) < 1e-6) return null;
  const t = cross(sub(lb.p, la.p), lb.d) / sin;
  return { x: la.p.x + la.d.x * t, y: la.p.y + la.d.y * t };
}

/** The axis corner that puts the reference lines' crossing at `target` (from the corner as it is); null when it does not settle. */
export function axisCornerFor(c: WallCorner, target: Vec2): Vec2 | null {
  let axis = { x: c.axis.x + target.x - c.at.x, y: c.axis.y + target.y - c.at.y };
  for (let i = 0; i < 30; i++) {
    const r = referenceCorner(c.a, c.b, axis);
    if (!r) return null;
    const miss = sub(target, r);
    if (Math.hypot(miss.x, miss.y) < 1e-9) return axis;
    axis = { x: axis.x + miss.x, y: axis.y + miss.y };
  }
  const r = referenceCorner(c.a, c.b, axis);
  return r && Math.hypot(r.x - target.x, r.y - target.y) < 1e-6 ? axis : null;
}

function sideOf(n: NodeDto, corner: Vec2): CornerSide | null {
  const c = arcOf(n.props);
  if (!c || isArc(c)) return null;
  const left = referenceArc(n.props)?.left ?? 0;
  if (Math.hypot(c.a.x - corner.x, c.a.y - corner.y) < 1e-6) return { id: n.id, end: 'start', far: c.b, left };
  if (Math.hypot(c.b.x - corner.x, c.b.y - corner.y) < 1e-6) return { id: n.id, end: 'end', far: c.a, left };
  return null;
}

/** The L corners of the walls joined to `id` (or of every joined pair, without it): two straight walls whose axis ends meet. */
export function wallCorners(nodes: ReadonlyMap<string, NodeDto>, relations: ReadonlyMap<string, RelationDto> | Iterable<RelationDto>, id?: string): WallCorner[] {
  const out: WallCorner[] = [];
  const rels = 'values' in relations && typeof (relations as Map<string, RelationDto>).values === 'function' ? (relations as Map<string, RelationDto>).values() : relations as Iterable<RelationDto>;
  for (const r of rels) {
    if (r.class !== 'IfcRelConnectsPathElements' || r.related.length !== 1) continue;
    if (id && r.relating !== id && r.related[0] !== id) continue;
    const a = nodes.get(r.relating), b = nodes.get(r.related[0]);
    if (a?.type !== 'IfcWall' || b?.type !== 'IfcWall') continue;
    const ca = arcOf(a.props);
    if (!ca) continue;
    for (const end of [ca.a, ca.b]) {
      const sa = sideOf(a, end), sb = sideOf(b, end);
      if (!sa || !sb) continue;
      const at = referenceCorner(sa, sb, end);
      if (at) out.push({ at, axis: end, a: sa, b: sb });
    }
  }
  return out;
}

/** What dragging a corner to `to` asks of the engine: the first wall's end put at the axis corner, the other's joined end carried with it. */
export function cornerStep(c: WallCorner, to: Vec2): { command: string; args: Record<string, unknown> } | null {
  const axis = axisCornerFor(c, to);
  if (!axis) return null;
  const s = c.a;
  const [p1, p2] = s.end === 'start' ? [axis, s.far] : [s.far, axis];
  return { command: 'architecture.updateWall', args: { id: s.id, x1: p1.x, y1: p1.y, x2: p2.x, y2: p2.y, arc: 0 } };
}

/**
 * The Wall axis snap's lines to the corners (decision 1077): each wall's reference line carried on from its end to where it meets
 * the other's, so the corner is a snap point (the line's end) and the stretch to it is on the line. Only corners of the walls shown.
 */
export function cornerSnapLines(nodes: ReadonlyMap<string, NodeDto>, relations: ReadonlyMap<string, RelationDto>, shown: ReadonlySet<string>): { a: Vec2; b: Vec2 }[] {
  const out: { a: Vec2; b: Vec2 }[] = [];
  for (const c of wallCorners(nodes, relations)) {
    if (!shown.has(c.a.id) || !shown.has(c.b.id)) continue;
    for (const s of [c.a, c.b]) {
      const n = nodes.get(s.id)!;
      const line = referenceArc(n.props)?.arc ?? arcOf(n.props)!;
      const tip = s.end === 'start' ? line.a : line.b;
      if (Math.hypot(tip.x - c.at.x, tip.y - c.at.y) > 1e-6) out.push({ a: tip, b: c.at });
    }
  }
  return out;
}
