/**
 * A drafted polyline's grips, stage 3 of decision 998 (forum topic 344): a straight side's middle offers "Make arc" on its
 * right-click (bent out by an eighth of its length, then its round grip drags it through any point, snapped as grips snap),
 * an arc side's "Make straight"; each corner "Fillet corner…" and "Chamfer corner…" (the radius or distance typed), through
 * drafting.fillet and drafting.chamfer on the two sides that meet there, so an arc side keeps its circle. One undo step each.
 */

import type { Grip, GripSide, GripStep, OutlineOffsetGrip, Vec2 } from '../../platform/module';
import { xy } from '../../platform/vec';
import { bulgeArc, bulgeOf, bulgeThrough, normAngle, sideCount, sideMiddle, type Shape } from '../../viewport/cad/shapes';
import { arcLength, pointAt, project, tangentAt, type Arc } from '../../viewport/arc';
import { nearestOnSegment } from '../../viewport/gripKit';

type Poly = Extract<Shape, { type: 'polyline' }>;

/** A side bent out of the polyline: an eighth of its length off its chord (bulge ¼), out of a closed one, to the right of an open one's way. */
export function bendBulge(s: Poly): number {
  if (!s.closed) return 0.25;
  let area = 0;
  s.pts.forEach((p, i) => { const q = s.pts[(i + 1) % s.pts.length]; area += p.x * q.y - q.x * p.y; });
  // A positive bulge stands off to the right: out of an anticlockwise ring.
  return area >= 0 ? 0.25 : -0.25;
}

/** The grips with each side's Make arc / Make straight and each corner's fillet and chamfer. */
export function withBendsAndCorners(grips: Grip[], s: Poly, id: string, save: (next: Shape) => GripStep): Grip[] {
  const n = s.pts.length, sides = sideCount(s);
  const bulges = s.pts.map((_, i) => bulgeOf(s, i));
  const setBulge = (i: number, b: number) => { const next = bulges.slice(); next[i] = b; return save({ ...s, bulges: next }); };
  const mid = (i: number) => sideMiddle(s.pts[i], s.pts[(i + 1) % n], bulges[i]);
  const palette = sidesOf(s, save);
  return grips.map((g) => {
    const edge = /^e(\d+)$/.exec(g.key), vertex = /^[pv](\d+)$/.exec(g.key);
    if (edge && g.kind === 'edgeMid') {
      const i = Number(edge[1]);
      if (i >= sides) return g;
      // The edge palette's (forum topic 375): the side, what bends it, a node put on it, and a closed one's whole outline offset.
      const more = { side: palette.sides[i], ...(palette.offsetAll ? { offsetAll: palette.offsetAll(i) } : {}) };
      return Math.abs(bulges[i]) > 1e-12 ? { ...g, ...more, straighten: () => setBulge(i, 0) } : { ...g, ...more, bend: () => setBulge(i, bendBulge(s)) };
    }
    if (vertex && g.kind === 'vertex') {
      const v = Number(vertex[1]);
      // A corner: two sides meet there (an open polyline's ends are none).
      if (!s.closed && (v === 0 || v === n - 1)) return g;
      const before = (v - 1 + n) % n, after = v;
      const picks = { a: id, atA: xy(mid(before)), b: id, atB: xy(mid(after)) };
      return {
        ...g,
        corner: {
          straight: true,
          fillet: (radius: number) => ({ command: 'drafting.fillet', args: { ...picks, radius } }),
          chamfer: (distance: number) => ({ command: 'drafting.chamfer', args: { ...picks, d1: distance, d2: distance } }),
        },
      };
    }
    return g;
  });
}

/** A side as an arc (its rise to the left of its way), from its bulge (tan(θ/4), the arc to the right when positive). */
export const sideArc = (a: Vec2, b: Vec2, bulge: number): Arc => ({ a, b, rise: (-bulge * Math.hypot(b.x - a.x, b.y - a.y)) / 2 });
/** A rise back as a bulge. */
const bulgeOfRise = (a: Vec2, b: Vec2, rise: number): number => { const c = Math.hypot(b.x - a.x, b.y - a.y); return c < 1e-12 ? 0 : (-2 * rise) / c; };

/**
 * A polyline's sides as the edge palette edits them (forum topic 375, decision 1135): each side's arc, the way its neighbours run
 * into and out of it (none at an open one's ends), bent to a rise, a node put on it at a point (an arc split into two of the same
 * circle), moved parallel to itself; and a closed one's whole outline offset (`outline.offset`, its arcs kept as bulges). One
 * `drafting.updateDraft` each, one undo step.
 */
export function sidesOf(s: Poly, save: (next: Shape) => GripStep): { sides: GripSide[]; offsetAll?: (i: number) => OutlineOffsetGrip } {
  const n = s.pts.length, count = sideCount(s);
  const bulges = s.pts.map((_, i) => bulgeOf(s, i));
  const arc = (i: number) => sideArc(s.pts[i], s.pts[(i + 1) % n], bulges[i]);
  const sides = Array.from({ length: count }, (_, i): GripSide => {
    const a = s.pts[i], b = s.pts[(i + 1) % n], c = arc(i);
    const prev = i > 0 ? i - 1 : s.closed ? count - 1 : -1;
    const next = i + 1 < count ? i + 1 : s.closed ? 0 : -1;
    return {
      arc: c,
      ...(prev >= 0 ? { before: tangentAt(arc(prev), arcLength(arc(prev))) } : {}),
      ...(next >= 0 ? { after: tangentAt(arc(next), 0) } : {}),
      bendTo: (rise) => { const k = bulges.slice(); k[i] = Math.abs(rise) < 1e-12 ? 0 : bulgeOfRise(a, b, rise); return save({ ...s, bulges: k }); },
      insertAt: (to) => {
        const k = bulges.slice();
        let p = nearestOnSegment(a, b, to).at;
        if (Math.abs(bulges[i]) > 1e-12) {
          // On an arc: the point on it, each part turning its share of the arc's angle.
          const len = arcLength(c), along = project(c, to);
          p = pointAt(c, along);
          const theta = 4 * Math.atan(bulges[i]);
          k.splice(i, 1, Math.tan((theta * (along / len)) / 4), Math.tan((theta * (1 - along / len)) / 4));
        } else k.splice(i + 1, 0, 0);
        return save({ ...s, pts: [...s.pts.slice(0, i + 1), p, ...s.pts.slice(i + 1)], bulges: k });
      },
      offsetTo: (to) => {
        const dx = b.x - a.x, dy = b.y - a.y, l = Math.hypot(dx, dy) || 1, nn = { x: -dy / l, y: dx / l };
        const m = sideMiddle(a, b, bulges[i]);
        const d = (to.x - m.x) * nn.x + (to.y - m.y) * nn.y;
        const j = (i + 1) % n;
        return save({ ...s, pts: s.pts.map((x, k) => (k === i || k === j ? { x: x.x + nn.x * d, y: x.y + nn.y * d } : x)) });
      },
    };
  });
  if (!s.closed || n < 3) return { sides };
  // Outward is to the right of the sides of an anticlockwise ring.
  let area = 0;
  s.pts.forEach((p, i) => { const q = s.pts[(i + 1) % n]; area += p.x * q.y - q.x * p.y; });
  const out = area >= 0 ? 1 : -1;
  const outline = { pts: s.pts, arcs: s.pts.map((_, i) => arc(i).rise) };
  const offsetAll = (i: number): OutlineOffsetGrip => {
    const a = s.pts[i], b = s.pts[(i + 1) % n], l = Math.hypot(b.x - a.x, b.y - a.y) || 1;
    return {
      outline, normal: { x: (out * (b.y - a.y)) / l, y: (-out * (b.x - a.x)) / l },
      save: (next) => save({ ...s, pts: next.pts, bulges: next.pts.map((p, k) => bulgeOfRise(p, next.pts[(k + 1) % next.pts.length], next.arcs?.[k] ?? 0)) }),
    };
  };
  return { sides, offsetAll };
}

/** The arc side a vertex's Ctrl/⌘ drag keeps on its circle: the side before it when that is an arc, else the side after; none when neither is. */
function roundSide(s: Poly, i: number): number | null {
  const n = s.pts.length, sides = sideCount(s);
  const before = s.closed || i > 0 ? (i - 1 + n) % n : -1;
  if (before >= 0 && before < sides && Math.abs(bulgeOf(s, before)) > 1e-12) return before;
  if (i < sides && Math.abs(bulgeOf(s, i)) > 1e-12) return i;
  return null;
}

/** A vertex's grip's circle (issue #189, decision 1132): Ctrl/⌘ keeps the vertex on the arc side's circle (`roundSide`). */
export function roundAt(s: Poly, i: number): { round: { c: Vec2; r: number } } | null {
  const k = roundSide(s, i);
  if (k == null) return null;
  const arc = bulgeArc(s.pts[k], s.pts[(k + 1) % s.pts.length], bulgeOf(s, k));
  return { round: { c: arc.c, r: arc.r } };
}

/**
 * A vertex of a polyline moved as CAD moves a three-point arc's end (GitHub issue #189, decision 1132): an arc side either side
 * keeps its other end and its middle, drawn again through the three (its radius and length change; straight when they fall on a
 * line). With `keepRadius` (Ctrl/⌘ held) the arc side `roundSide` names stays on its circle, as does any arc side whose circle
 * the point lies on (the Extension snap): only how far it turns changes, its other end staying.
 */
export function movePolylineVertex(s: Poly, i: number, p: Vec2, keepRadius = false): Shape {
  const n = s.pts.length, sides = sideCount(s);
  const pts = s.pts.map((x, j) => (j === i ? p : x));
  if (!s.bulges?.some((b) => Math.abs(b) > 1e-12)) return { ...s, pts };
  const bulges = s.pts.map((_, k) => bulgeOf(s, k));
  const kept = keepRadius ? roundSide(s, i) : null;
  for (const k of [(i - 1 + n) % n, i]) {
    if (k >= sides || (k === (i - 1 + n) % n && !s.closed && i === 0) || Math.abs(bulges[k]) <= 1e-12) continue;
    const a = s.pts[k], b = s.pts[(k + 1) % n], moved = k === i ? 'start' : 'end';
    const arc = bulgeArc(a, b, bulges[k]);
    const onCircle = Math.abs(Math.hypot(p.x - arc.c.x, p.y - arc.c.y) - arc.r) <= 1e-6 * Math.max(1, arc.r);
    if (k === kept || onCircle) {
      // Round the same centre, the way it turned: the angle from its fixed end to the point.
      const sense = arc.sweep >= 0 ? 1 : -1, ang = Math.atan2(p.y - arc.c.y, p.x - arc.c.x);
      const sweep = moved === 'end' ? sense * normAngle(sense * (ang - arc.from)) : sense * normAngle(sense * (arc.from + arc.sweep - ang));
      if (Math.abs(sweep) > 1e-9) bulges[k] = Math.tan(sweep / 4);
      continue;
    }
    const m = sideMiddle(a, b, bulges[k]);
    bulges[k] = (moved === 'end' ? bulgeThrough(a, m, p) : bulgeThrough(p, m, b)) ?? 0;
  }
  return { ...s, pts, bulges };
}
