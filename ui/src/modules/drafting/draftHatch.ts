/**
 * A drafted hatch's pattern fields and the closed shapes that carry one of their own (in-app reports #216 and #221, decisions
 * 1053–1054). A drafted hatch keeps its fields under `hatch` (with its loops); a closed polyline, rectangle, circle or whole
 * ellipse may carry the same fields under `infill`, laid inside its outline, so the two are one object: its grips move both, and
 * DXF writes the outline (LWPOLYLINE) and a HATCH on its layer. `origin` is where the pattern starts, in the view's coordinates;
 * none: the view's origin.
 */

import type { NodeDto } from '../../engine/protocol';
import type { Grip, Vec2 } from '../../platform/module';
import { ptStrict } from '../../platform/vec';
import { ellipseWhole, fromJson, hasArcs, polylineAreaOf } from '../../viewport/cad/shapes';

export type HatchField = 'hatch' | 'infill';

/** A shape that closes, so it can carry a fill: a closed polyline (a rectangle is one), a circle, a whole ellipse. */
export function closesShape(shape: Record<string, unknown> | null | undefined): boolean {
  const s = shape ? fromJson(shape) : null;
  if (!s) return false;
  if (s.type === 'circle') return true;
  if (s.type === 'polyline') return s.closed && (s.pts.length >= 3 || (s.pts.length >= 2 && hasArcs(s)));
  if (s.type === 'ellipse') return ellipseWhole(s);
  if (s.type === 'spline') return s.closed && s.pts.length >= 3;
  return false;
}

/**
 * A shape that can carry a fill (in-app report #226, decision 1124): one that closes, or an open polyline of three points or
 * more (or with an arc side), whose fill closes by a straight line from its end back to its start; the polyline stays open.
 * An open spline of three points or more too (decision 1262), so Enter fills it as C does.
 */
export function takesFill(shape: Record<string, unknown> | null | undefined): boolean {
  if (closesShape(shape)) return true;
  const s = shape ? fromJson(shape) : null;
  if (s && s.type === 'spline') return !s.closed && s.pts.length >= 3; // closed by a straight line too (report #226 follow-up, decision 1262)
  return !!s && s.type === 'polyline' && !s.closed && (s.pts.length >= 3 || (s.pts.length >= 2 && hasArcs(s)));
}

/** The area an open polyline's fill covers: the polyline closed by a straight side from its end to its start. */
export function openFillArea(shape: Record<string, unknown> | null | undefined): number | null {
  const s = shape ? fromJson(shape) : null;
  if (!s || s.type !== 'polyline' || s.closed || !takesFill(shape)) return null;
  const bulges = s.bulges ? s.bulges.map((b, i) => (i < s.pts.length - 1 ? b : 0)) : undefined;
  return polylineAreaOf({ ...s, closed: true, ...(bulges ? { bulges } : {}) });
}

/** The pattern fields a drafted entity holds: a hatch's, or a closed shape's own fill; null: none. */
export function hatchOf(node: NodeDto): { field: HatchField; spec: Record<string, unknown> } | null {
  const h = node.props.hatch;
  if (h && typeof h === 'object' && !Array.isArray(h)) return { field: 'hatch', spec: h as Record<string, unknown> };
  const f = node.props.infill;
  if (f && typeof f === 'object' && !Array.isArray(f)) return { field: 'infill', spec: f as Record<string, unknown> };
  return null;
}

/** drafting.updateDraft's arguments for a closed shape's fill: a pattern (SOLID a plain fill) put on, or null taken off. */
export function infillArgs(ids: readonly string[], pattern: string | null): Record<string, unknown> {
  return { ids: [...ids], infill: pattern ? { pattern } : null };
}

/** The middle of points' bounds. */
function middleOf(pts: readonly Vec2[]): Vec2 | null {
  if (!pts.length) return null;
  const xs = pts.map((p) => p.x), ys = pts.map((p) => p.y);
  return { x: (Math.min(...xs) + Math.max(...xs)) / 2, y: (Math.min(...ys) + Math.max(...ys)) / 2 };
}

/**
 * Where a grip of the pattern's origin stands: the origin, else the middle of the outline's bounds (the view's origin is far
 * away). Not its first corner (GitHub issue #241): the corner's own grip stood there and took every drag.
 */
export function originGripAt(node: NodeDto): Vec2 | null {
  const held = hatchOf(node);
  if (!held) return null;
  const own = ptStrict(held.spec.origin);
  if (own) return own;
  if (held.field === 'hatch') {
    const loops = Array.isArray(held.spec.loops) ? (held.spec.loops as unknown[][]) : [];
    const first = loops.length && Array.isArray(loops[0]) ? loops[0].map((p) => ptStrict(p)).filter((p): p is Vec2 => !!p) : [];
    return middleOf(first);
  }
  const s = node.props.shape ? fromJson(node.props.shape as Record<string, unknown>) : null;
  if (!s) return null;
  if (s.type === 'polyline' || s.type === 'spline') return middleOf(s.pts);
  if (s.type === 'circle' || s.type === 'ellipse') return s.c;
  return null;
}

/**
 * The grip of a drafted hatch's (or a filled shape's) pattern origin: dragged and dropped, the pattern starts there
 * (`drafting.updateDraft` with its `origin`, one undo step). It gives way to the outline's own grips under the pointer.
 */
export function hatchOriginGrip(node: NodeDto): Grip | null {
  if (node.props.predefinedType !== 'DRAFT') return null;
  const held = hatchOf(node);
  const at = originGripAt(node);
  if (!held || !at) return null;
  const pattern = String(held.spec.pattern ?? 'SOLID').toUpperCase();
  if (pattern === 'SOLID') return null;
  const view = typeof node.props.viewId === 'string' ? node.props.viewId : undefined;
  return {
    key: 'hatchOrigin', kind: 'anchor', at, yields: true, view,
    title: 'Hatch origin: drag to where the pattern starts',
    step: (to: Vec2) => ({ command: 'drafting.updateDraft', args: { ids: [node.id], [held.field]: { origin: [to.x, to.y] } } }),
  };
}
