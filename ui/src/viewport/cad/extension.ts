/**
 * The Extension object snap (GitHub issue #189, decision 1133), as AutoCAD's: an end of a line or an arc is acquired by resting
 * the cursor on it (its Endpoint snap held for a moment), and from then on the cursor holds on the end's continuation, a
 * dotted path: straight on for a line (a polyline's end side, a wall's axis), round the same circle for an arc (an arc side),
 * past its end and as far as the rest of the circle. It is how an arc is lengthened at its radius: drag its end grip onto
 * its own extension. The point it gives is the path's point nearest the cursor, within the snaps' reach.
 */

import type { Vec2 } from '../../platform/module';
import { bulgeArc, bulgeOf, normAngle, sideCount, sweepOf, type Shape } from './shapes';

/** An acquired end's continuation: a ray from `from` along `dir`, or the circle round `c` from the angle `at` the way `sense` turns, `free` radians long. */
export type ExtSource =
  | { kind: 'line'; from: Vec2; dir: Vec2 }
  | { kind: 'arc'; from: Vec2; c: Vec2; r: number; at: number; sense: 1 | -1; free: number };

const near = (p: Vec2, q: Vec2, tol: number) => Math.hypot(p.x - q.x, p.y - q.y) <= tol;
const unit = (d: Vec2): Vec2 | null => { const l = Math.hypot(d.x, d.y); return l < 1e-12 ? null : { x: d.x / l, y: d.y / l }; };
const at = (c: Vec2, r: number, a: number): Vec2 => ({ x: c.x + r * Math.cos(a), y: c.y + r * Math.sin(a) });

/** The continuation of a straight piece from its end `b` (coming from `a`). */
function lineFrom(a: Vec2, b: Vec2): ExtSource[] {
  const dir = unit({ x: b.x - a.x, y: b.y - a.y });
  return dir ? [{ kind: 'line', from: b, dir }] : [];
}

/** The continuation of an arc past its end at angle `end`, having turned `sweep` (signed) to get there round `c`. */
function arcFrom(c: Vec2, r: number, end: number, sweep: number): ExtSource[] {
  const free = 2 * Math.PI - Math.abs(sweep);
  if (!(r > 1e-9) || free < 1e-6) return [];
  return [{ kind: 'arc', from: at(c, r, end), c, r, at: end, sense: sweep >= 0 ? 1 : -1, free }];
}

/** The continuations a shape offers at its end `p` (none when `p` is not one of its ends, or the shape has none: a circle, a closed polyline). */
export function extensionsAt(s: Shape, p: Vec2, tol = 1e-6): ExtSource[] {
  switch (s.type) {
    case 'line':
      if (near(p, s.b, tol)) return lineFrom(s.a, s.b);
      if (near(p, s.a, tol)) return lineFrom(s.b, s.a);
      return [];
    case 'arc': {
      const sweep = sweepOf(s.start, s.end);
      if (near(p, at(s.c, s.r, s.end), tol)) return arcFrom(s.c, s.r, s.end, sweep);
      if (near(p, at(s.c, s.r, s.start), tol)) return arcFrom(s.c, s.r, s.start, -sweep);
      return [];
    }
    case 'polyline': {
      if (s.closed || s.pts.length < 2) return [];
      const n = s.pts.length, last = sideCount(s) - 1;
      const side = (i: number, fromEnd: boolean): ExtSource[] => {
        const a = s.pts[i], b = s.pts[i + 1], bulge = bulgeOf(s, i);
        if (Math.abs(bulge) <= 1e-12) return fromEnd ? lineFrom(a, b) : lineFrom(b, a);
        const k = bulgeArc(a, b, bulge);
        return fromEnd ? arcFrom(k.c, k.r, k.from + k.sweep, k.sweep) : arcFrom(k.c, k.r, k.from, -k.sweep);
      };
      if (near(p, s.pts[n - 1], tol)) return side(last, true);
      if (near(p, s.pts[0], tol)) return side(0, false);
      return [];
    }
    default:
      return [];
  }
}

/** Where the cursor holds on an acquired continuation (the nearest within `tol`), and the dotted path from the end to it. */
export function extensionAim(raw: Vec2, sources: readonly ExtSource[], tol: number): { point: Vec2; path: Vec2[] } | null {
  let best: { point: Vec2; path: Vec2[]; d: number } | null = null;
  for (const e of sources) {
    if (e.kind === 'line') {
      const t = (raw.x - e.from.x) * e.dir.x + (raw.y - e.from.y) * e.dir.y;
      if (t <= tol) continue;
      const q = { x: e.from.x + e.dir.x * t, y: e.from.y + e.dir.y * t };
      const d = Math.hypot(q.x - raw.x, q.y - raw.y);
      if (d <= tol && (!best || d < best.d)) best = { point: q, path: [e.from, q], d };
      continue;
    }
    const rc = Math.hypot(raw.x - e.c.x, raw.y - e.c.y);
    const d = Math.abs(rc - e.r);
    if (d > tol || (best && d >= best.d)) continue;
    // How far round from the end, the way the arc turned: past the end, short of coming back onto the arc.
    const u = normAngle(e.sense * (Math.atan2(raw.y - e.c.y, raw.x - e.c.x) - e.at));
    if (u * e.r <= tol || u >= e.free) continue;
    const q = at(e.c, e.r, e.at + e.sense * u);
    const steps = Math.max(2, Math.ceil(u / (Math.PI / 36)));
    best = { point: q, path: Array.from({ length: steps + 1 }, (_, k) => (k === steps ? q : at(e.c, e.r, e.at + (e.sense * u * k) / steps))), d };
  }
  return best ? { point: best.point, path: best.path } : null;
}

/** Acquired continuations kept, the newest last (at most `max`); one already there (the same end and way) moves to the end. */
export function acquireExtensions(list: readonly ExtSource[], add: readonly ExtSource[], max = 4): ExtSource[] {
  const same = (a: ExtSource, b: ExtSource) => a.kind === b.kind && near(a.from, b.from, 1e-9)
    && (a.kind === 'line' ? near(a.dir, (b as typeof a).dir, 1e-9) : a.sense === (b as typeof a).sense && near(a.c, (b as typeof a).c, 1e-9));
  const kept = list.filter((x) => !add.some((y) => same(x, y)));
  return [...kept, ...add].slice(-max);
}
