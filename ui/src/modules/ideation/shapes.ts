/**
 * A room's outline edited on the board, worked out on the screen while a grip is dragged (decisions 4380–4389): the same rules
 * as the engine's `CellShapes` (Lapin.Ideation), which makes the gesture when the grip is let go, so what the drag shows is what
 * the board gets. Outlines run anticlockwise, with a rise per side (ArcOutline's: positive to the left of the way it runs, so
 * inwards); a side's sagitta is its bulge outwards, the rise turned round.
 */

import type { Pt } from './store';

export interface Outline { c: Pt[]; r: number[] }

const TOL = 1e-4;
const PARALLEL = 0.017;
const mod = (i: number, n: number) => ((i % n) + n) % n;
const sub = (a: Pt, b: Pt): Pt => [a[0] - b[0], a[1] - b[1]];
const add = (a: Pt, b: Pt): Pt => [a[0] + b[0], a[1] + b[1]];
const mul = (a: Pt, s: number): Pt => [a[0] * s, a[1] * s];
const dot = (a: Pt, b: Pt) => a[0] * b[0] + a[1] * b[1];
const cross = (a: Pt, b: Pt) => a[0] * b[1] - a[1] * b[0];
const len = (a: Pt) => Math.hypot(a[0], a[1]);

/** A refusal, said as the engine says it. */
export class ShapeError extends Error {}

export const corner = (o: Outline, i: number): Pt => o.c[mod(i, o.c.length)]!;
export const rise = (o: Outline, i: number): number => o.r[mod(i, o.c.length)] ?? 0;

/** Side i: its direction, its outward normal (to its right) and its length. */
export function side(o: Outline, i: number): { dir: Pt; out: Pt; length: number; a: Pt; b: Pt } {
  const a = corner(o, i), b = corner(o, i + 1);
  const d = sub(b, a), l = len(d);
  const dir: Pt = l > 0 ? [d[0] / l, d[1] / l] : [1, 0];
  return { dir, out: [dir[1], -dir[0]], length: l, a, b };
}

/** The polygon's signed area (anticlockwise positive). */
export function polygonArea(pts: readonly Pt[]): number {
  let a = 0;
  for (let i = 0; i < pts.length; i++) { const p = pts[i]!, q = pts[(i + 1) % pts.length]!; a += p[0] * q[1] - q[0] * p[1]; }
  return a / 2;
}

/** An arc's radius and sweep from its chord and rise. */
export function arcOf(chord: number, r: number): { radius: number; sweep: number } {
  const radius = (chord * chord / 4 + r * r) / (2 * Math.abs(r));
  return { radius, sweep: 4 * Math.atan((2 * Math.abs(r)) / chord) };
}

/** The area enclosed, exactly: the corners' polygon and, for each arc, its circular segment. */
export function area(o: Outline): number {
  let a = polygonArea(o.c);
  for (let i = 0; i < o.c.length; i++) {
    const r = rise(o, i);
    if (Math.abs(r) < 1e-9) continue;
    const { length } = side(o, i);
    const { radius, sweep } = arcOf(length, r);
    a -= Math.sign(r) * radius * radius / 2 * (sweep - Math.sin(sweep));
  }
  return Math.abs(a);
}

/** An outline as the engine reads it (polygon and arcs), anticlockwise. */
export function outlineOf(polygon: readonly Pt[], arcs?: readonly number[] | null): Outline {
  const c = polygon.map((p) => [p[0], p[1]] as Pt);
  const r = c.map((_, i) => arcs?.[i] ?? 0);
  if (polygonArea(c) >= 0) return { c, r };
  // Run the other way: corner order reversed, side j of the new one is side n-2-j of the old, its rise turned.
  const n = c.length;
  return { c: [...c].reverse(), r: c.map((_, j) => -(r[mod(n - 2 - j, n)] ?? 0)) };
}

function collinear(c: Pt[], r: number[], k: number): boolean {
  const n = c.length;
  if (Math.abs(r[mod(k - 1, n)]!) > 1e-9 || Math.abs(r[k]!) > 1e-9) return false;
  const a = sub(c[k]!, c[mod(k - 1, n)]!), b = sub(c[mod(k + 1, n)]!, c[k]!);
  const la = len(a), lb = len(b);
  if (la < TOL || lb < TOL) return false;
  return Math.abs(cross(a, b)) / (la * lb) < 1e-6;
}

const splits = (o: Outline): Pt[] => o.c.filter((_, k) => collinear(o.c, o.r, k));

function finish(c: Pt[], r: number[], keep: Pt[], merge = true): Outline {
  for (let changed = true; changed && c.length > 2;) {
    changed = false;
    for (let k = 0; k < c.length && c.length > 2; k++) {
      const next = mod(k + 1, c.length);
      if (len(sub(c[next]!, c[k]!)) < TOL) { r[k] = r[next]!; c.splice(next, 1); r.splice(next, 1); changed = true; break; }
      if (merge && collinear(c, r, k) && !keep.some((p) => len(sub(p, c[k]!)) < TOL)) {
        c.splice(k, 1); r.splice(k, 1); r[mod(k - 1, c.length)] = 0; changed = true; break;
      }
    }
  }
  if (c.length < 3) throw new ShapeError('The room would have no area.');
  const o = outlineOf(c, r);
  if (area(o) < 0.01 || polygonArea(o.c) <= 0) throw new ShapeError('The room would have no area.');
  return o;
}

/** Side i pushed `by` outwards (or only its part from `from` to `to`, metres along it): see CellShapes.Push. */
export function push(o: Outline, i: number, by: number, from?: number, to?: number): Outline {
  const before = splits(o);
  if (from != null || to != null) {
    const { dir, length, a } = side(o, i);
    let t0 = Math.min(Math.max(from ?? 0, 0), length), t1 = Math.min(Math.max(to ?? length, 0), length);
    if (t0 > t1) [t0, t1] = [t1, t0];
    if (t1 - t0 < 0.01) throw new ShapeError('The part of the side to push is at least a centimetre long.');
    if (Math.abs(rise(o, i)) > 1e-9 && (t0 > TOL || t1 < length - TOL)) throw new ShapeError('An arc side is pushed whole: make it straight first to push a part of it.');
    const c = [...o.c], r = [...o.r];
    let at = i + 1;
    if (t0 > TOL) { c.splice(at, 0, add(a, mul(dir, t0))); r.splice(at, 0, 0); at++; }
    if (t1 < length - TOL) { c.splice(at, 0, add(a, mul(dir, t1))); r.splice(at, 0, 0); }
    o = { c, r };
    if (t0 > TOL) i++;
  }
  if (Math.abs(by) < 1e-9) return o;
  const s0 = side(o, i);
  const shift = mul(s0.out, by);
  const n = o.c.length;
  const c: Pt[] = [], r: number[] = [];
  for (let k = 0; k < n; k++) {
    if (k === mod(i, n)) {
      const p = side(o, i - 1), d = dot(p.dir, s0.out);
      if (Math.abs(rise(o, i - 1)) < 1e-9 && Math.abs(cross(p.dir, s0.dir)) > PARALLEL && Math.abs(d) > 1e-9) {
        const s = by / d;
        if (p.length + s < -TOL) throw new ShapeError('Too far: a side next to it would turn back on itself.');
        c.push(add(s0.a, mul(p.dir, s))); r.push(rise(o, i));
      } else { c.push(s0.a); r.push(0); c.push(add(s0.a, shift)); r.push(rise(o, i)); }
      continue;
    }
    if (k === mod(i + 1, n)) {
      const q = side(o, i + 1), d = dot(q.dir, s0.out);
      if (Math.abs(rise(o, i + 1)) < 1e-9 && Math.abs(cross(q.dir, s0.dir)) > PARALLEL && Math.abs(d) > 1e-9) {
        const s = by / d;
        if (q.length - s < -TOL) throw new ShapeError('Too far: a side next to it would turn back on itself.');
        c.push(add(s0.b, mul(q.dir, s))); r.push(rise(o, i + 1));
      } else { c.push(add(s0.b, shift)); r.push(0); c.push(s0.b); r.push(rise(o, i + 1)); }
      continue;
    }
    c.push(o.c[k]!); r.push(o.r[k]!);
  }
  return finish(c, r, before);
}

/** Side i split at `at` metres from its start. */
export function split(o: Outline, i: number, at: number): Outline {
  const { dir, length, a } = side(o, i);
  if (Math.abs(rise(o, i)) > 1e-9) throw new ShapeError('An arc side is not split: make it straight first.');
  if (!(at > 0.01 && at < length - 0.01)) throw new ShapeError('A side is split between its ends.');
  const c = [...o.c], r = [...o.r];
  c.splice(i + 1, 0, add(a, mul(dir, at)));
  r.splice(i + 1, 0, 0);
  return { c, r };
}

/** Whether corner k is square between two straight sides (dragged, it stays square unless free). */
export function squareCorner(o: Outline, k: number): boolean {
  return Math.abs(rise(o, k - 1)) < 1e-9 && Math.abs(rise(o, k)) < 1e-9 && Math.abs(dot(side(o, k - 1).dir, side(o, k).dir)) < PARALLEL;
}

/** Corner k moved to `to`: a square corner stays square (two pushes) unless `free`. */
export function moveCorner(o: Outline, k: number, to: Pt, free = false): Outline {
  const delta = sub(to, o.c[k]!);
  if (len(delta) < 1e-9) return o;
  if (free || !squareCorner(o, k)) {
    const c = [...o.c];
    c[k] = to;
    return finish(c, [...o.r], splits(o));
  }
  const n1 = side(o, k - 1).out, n2 = side(o, k).out;
  const p = push(o, k, dot(delta, n2));
  const a = corner(o, k - 1), b = add(o.c[k]!, mul(n2, dot(delta, n2)));
  let j = -1;
  for (let i = 0; i < p.c.length && j < 0; i++) if (len(sub(corner(p, i), a)) < 1e-6 && len(sub(corner(p, i + 1), b)) < 1e-6) j = i;
  for (let i = 0; i < p.c.length && j < 0; i++) if (len(sub(corner(p, i + 1), b)) < 1e-6) j = i;
  return j < 0 ? p : push(p, j, dot(delta, n1));
}

/** Side i made an arc bulging `sagitta` outwards (0: straight), at most a half circle. */
export function setArc(o: Outline, i: number, sagitta: number): Outline {
  const { length } = side(o, i);
  if (Math.abs(sagitta) > length / 2 + 1e-9) throw new ShapeError('A side\'s arc is at most a half circle.');
  const r = [...o.r];
  r[i] = Math.abs(sagitta) < 1e-6 ? 0 : -sagitta;
  return finish([...o.c], r, splits(o), false);
}

/** Side i given a new length: its end moves along it, the side after it pushed. */
export function setLength(o: Outline, i: number, length: number): Outline {
  const s = side(o, i), next = side(o, i + 1);
  const d = dot(s.dir, next.out);
  if (Math.abs(rise(o, i)) > 1e-9 || d < 0.1) throw new ShapeError('The side after it runs along it: drag a corner instead.');
  return push(o, mod(i + 1, o.c.length), (length - s.length) * d);
}

/** Where the pointer is along side i (metres from its start), and how far off it (outwards positive). */
export function along(o: Outline, i: number, p: Pt): { t: number; off: number } {
  const s = side(o, i), v = sub(p, s.a);
  return { t: dot(v, s.dir), off: dot(v, s.out) };
}

/** The part of side i an Alt-drag from `t` pushes: from the pointer to the nearer end of the side (an L). */
export function partToNearerEnd(o: Outline, i: number, t: number): [number, number] {
  const { length } = side(o, i);
  return t < length / 2 ? [0, Math.max(t, 0.01)] : [Math.min(t, length - 0.01), length];
}

/** Side i's SVG segment after its start: a line, or an arc (`S` maps metres to the screen, y down). */
function segment(o: Outline, i: number, S: (p: Pt) => Pt): string {
  const [x, y] = S(corner(o, i + 1));
  const r = rise(o, i);
  if (Math.abs(r) < 1e-9) return ` L${x.toFixed(1)},${y.toFixed(1)}`;
  const { length } = side(o, i);
  const { radius, sweep } = arcOf(length, r);
  const [sa] = S([0, 0]), [sb] = S([1, 0]);
  const rpx = radius * Math.abs(sb - sa);
  // A rise to the left bulges over the chord: seen on the screen (y down) the arc turns clockwise, SVG's sweep flag 1.
  return ` A${rpx.toFixed(1)},${rpx.toFixed(1)} 0 ${sweep > Math.PI ? 1 : 0} ${r > 0 ? 1 : 0} ${x.toFixed(1)},${y.toFixed(1)}`;
}

const move = (p: Pt, S: (p: Pt) => Pt) => { const [x, y] = S(p); return `M${x.toFixed(1)},${y.toFixed(1)}`; };

/** The SVG path of an outline on the screen, its arcs as arcs. */
export function outlinePath(o: Outline, S: (p: Pt) => Pt): string {
  if (o.c.length === 0) return '';
  let d = move(o.c[0]!, S);
  for (let i = 0; i < o.c.length; i++) d += segment(o, i, S);
  return `${d} Z`;
}

/** The SVG path of side i alone. */
export const sidePath = (o: Outline, i: number, S: (p: Pt) => Pt): string => move(corner(o, i), S) + segment(o, i, S);

/** The point at the middle of side i (on its arc when it is one). */
export function sideMiddle(o: Outline, i: number): Pt {
  const s = side(o, i);
  const m = mul(add(s.a, s.b), 0.5);
  const r = rise(o, i);
  return add(m, mul([-s.dir[1], s.dir[0]], r));
}
