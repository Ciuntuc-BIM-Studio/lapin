/**
 * The lines an element offers ALIGN to pick (report 390): a wall's axis, the reference line it keeps, its core's faces and its
 * faces; a column's or beam's axis and edges; a grid axis or a reference plane's line. The click takes the nearest of them, and
 * the hover lights them all, the one the click would take stronger. A curved wall offers no axis, reference line or core face
 * (Align moves along straight lines): only the straight pieces of its outline. Pure.
 */

import type { Vec2 } from '../../platform/module';
import { arcOf, isArc } from '../arc';
import { referenceArc } from '../wallReference';
import { segmentsOf, type Line, type Shape } from './shapes';

/** What a line Align takes is, as the cursor's label says it (decision 1791; 'Core face' report 390). */
export type AlignLineKind = 'Wall face' | 'Core face' | 'Wall axis' | 'Axis' | 'Reference line' | 'Grid axis' | 'Reference plane' | 'Edge' | 'Line';

export interface AlignCandidate { line: Line; kind: AlignLineKind }

/** What `view.dimLines` gives of the element: its axis's ends, how far left of it its core's faces lie, and its arc's rise. */
export interface DimLine { a: Vec2; b: Vec2; faces?: [number, number]; core?: [number, number]; arc?: number }

const same = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.y - b.y) < 1e-6;
const sameLine = (p: Line, q: Line) => (same(p[0], q[0]) && same(p[1], q[1])) || (same(p[0], q[1]) && same(p[1], q[0]));

/** The candidates of an element: `node` (its type and props), its plan outlines, and the engine's line for it when known. */
export function alignCandidates(node: { type: string; props: Record<string, unknown> } | undefined, outlines: readonly Shape[], dim?: DimLine | null): AlignCandidate[] {
  const edges = (kind: AlignLineKind): AlignCandidate[] => outlines.flatMap((s) => segmentsOf(s).filter((l) => !same(l[0], l[1])).map((line) => ({ line, kind })));
  if (!node) return edges('Edge');
  if (node.type === 'IfcGrid') return edges('Grid axis');
  if (node.type === 'LapinView' && node.props.kind === 'plane') return edges('Reference plane');
  const wall = node.type.startsWith('IfcWall');
  const out: AlignCandidate[] = [];
  const axis = arcOf(node.props);
  const straight = !!axis && !isArc(axis);
  if (axis && straight) out.push({ line: [axis.a, axis.b], kind: wall ? 'Wall axis' : 'Axis' });
  const ref = referenceArc(node.props);
  if (ref && !isArc(ref.arc) && !out.some((c) => sameLine(c.line, [ref.arc.a, ref.arc.b]))) out.push({ line: [ref.arc.a, ref.arc.b], kind: 'Reference line' });
  // The core's faces, left of the axis as the engine counts them, when the core is not the whole wall.
  if (wall && straight && dim && dim.core && Math.abs(dim.arc ?? 0) < 1e-6) {
    const dx = dim.b.x - dim.a.x, dx2 = dim.b.y - dim.a.y, l = Math.hypot(dx, dx2);
    const f = dim.faces;
    const distinct = !f || Math.abs(dim.core[0] - f[0]) > 1e-6 || Math.abs(dim.core[1] - f[1]) > 1e-6;
    if (l > 1e-9 && distinct) for (const t of dim.core) {
      const n = { x: -dx2 / l * t, y: dx / l * t };
      out.push({ line: [{ x: dim.a.x + n.x, y: dim.a.y + n.y }, { x: dim.b.x + n.x, y: dim.b.y + n.y }], kind: 'Core face' });
    }
  }
  return [...out, ...edges(wall ? 'Wall face' : 'Edge').filter((e) => !out.some((c) => sameLine(c.line, e.line)))];
}

const distToSegment = (p: Vec2, [a, b]: Line): number => {
  const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy;
  const t = l2 > 0 ? Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / l2)) : 0;
  return Math.hypot(a.x + dx * t - p.x, a.y + dy * t - p.y);
};

/** The candidate nearest `at` (the first of equals: the axis before the faces), and the others; null when there is none. */
export function pickCandidate(candidates: readonly AlignCandidate[], at: Vec2): { pick: AlignCandidate; others: AlignCandidate[] } | null {
  let best = -1, least = Infinity;
  candidates.forEach((c, i) => { const d = distToSegment(at, c.line); if (d < least - 1e-12) { least = d; best = i; } });
  return best < 0 ? null : { pick: candidates[best], others: candidates.filter((_, i) => i !== best) };
}
