/**
 * A drafted polyline's grips, stage 3 of decision 998 (forum topic 344): a straight side's middle offers "Make arc" on its
 * right-click (bent out by an eighth of its length, then its round grip drags it through any point, snapped as grips snap),
 * an arc side's "Make straight"; each corner "Fillet corner…" and "Chamfer corner…" (the radius or distance typed), through
 * drafting.fillet and drafting.chamfer on the two sides that meet there, so an arc side keeps its circle. One undo step each.
 */

import type { Grip, GripStep } from '../../platform/module';
import { xy } from '../../platform/vec';
import { bulgeOf, sideCount, sideMiddle, type Shape } from '../../viewport/cad/shapes';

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
  return grips.map((g) => {
    const edge = /^e(\d+)$/.exec(g.key), vertex = /^[pv](\d+)$/.exec(g.key);
    if (edge && g.kind === 'edgeMid') {
      const i = Number(edge[1]);
      if (i >= sides) return g;
      return Math.abs(bulges[i]) > 1e-12 ? { ...g, straighten: () => setBulge(i, 0) } : { ...g, bend: () => setBulge(i, bendBulge(s)) };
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
