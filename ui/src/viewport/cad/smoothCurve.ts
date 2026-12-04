/**
 * The smooth curve through points (decision 1104), a port of the engine's Lapin.Geometry/SmoothCurve: the natural cubic spline
 * parametrised by its chords' lengths, periodic when closed; laid in chords by the engine's rule (none strays more than a
 * millimetre, none turns more than 15°).
 */

import type { Vec2 } from '../../platform/module';

const TOLERANCE = 0.001, MAX_STEP = Math.PI / 12;
type V = { x: number; y: number };
const add = (a: V, b: V): V => ({ x: a.x + b.x, y: a.y + b.y });
const sub = (a: V, b: V): V => ({ x: a.x - b.x, y: a.y - b.y });
const mul = (a: V, k: number): V => ({ x: a.x * k, y: a.y * k });
const len = (a: V) => Math.hypot(a.x, a.y);
const ZERO: V = { x: 0, y: 0 };

export class SmoothCurve {
  private readonly p: V[];
  private readonly m: V[];
  private readonly h: number[];
  private readonly closed: boolean;
  /** How many spans there are: one between each two points, and the one back to the first when closed. */
  readonly spans: number;

  constructor(points: readonly Vec2[], closed: boolean) {
    this.p = points.map((q) => ({ x: q.x, y: q.y }));
    const n = this.p.length;
    this.closed = closed && n >= 3;
    this.spans = Math.max(0, this.closed ? n : n - 1);
    this.h = Array.from({ length: this.spans }, (_, i) => Math.max(len(sub(this.at(i + 1), this.p[i])), 1e-9));
    this.m = Array.from({ length: n }, () => ZERO);
    if (n >= 3) this.solve();
  }

  private at(i: number): V { return this.p[i % this.p.length]; }
  private M(i: number): V { return this.m[i % this.m.length]; }

  /** h₋·M₋ + 2(h₋ + h)·M + h·M₊ = 6·(slope after − slope before), cyclic when closed, M = 0 at open ends. */
  private solve() {
    const { p, h, m } = this, n = p.length, spans = this.spans;
    const right = (i: number): V => {
      const hb = h[(i - 1 + spans) % spans], ha = h[i];
      return mul(sub(mul(sub(this.at(i + 1), p[i]), 1 / ha), mul(sub(p[i], p[(i - 1 + n) % n]), 1 / hb)), 6);
    };
    if (!this.closed) {
      const k = n - 2, c = new Array<number>(k).fill(0), d = new Array<V>(k).fill(ZERO);
      for (let i = 0; i < k; i++) {
        const a = h[i], b = 2 * (h[i] + h[i + 1]), up = h[i + 1];
        const w = b - (i > 0 ? a * c[i - 1] : 0);
        c[i] = up / w;
        d[i] = mul(sub(right(i + 1), i > 0 ? mul(d[i - 1], a) : ZERO), 1 / w);
      }
      for (let i = k - 1; i >= 0; i--) m[i + 1] = sub(d[i], i < k - 1 ? mul(m[i + 2], c[i]) : ZERO);
      return;
    }
    // Cyclic: Sherman–Morrison over the same elimination.
    const A = (i: number) => h[(i - 1 + n) % n], B = (i: number) => 2 * (A(i) + h[i]);
    const gamma = -B(0), alpha = h[n - 1], beta = A(0);
    const cp = new Array<number>(n).fill(0), x = new Array<V>(n).fill(ZERO), z = new Array<number>(n).fill(0);
    for (let i = 0; i < n; i++) {
      const b = i === 0 ? B(0) - gamma : i === n - 1 ? B(i) - (alpha * beta) / gamma : B(i);
      const w = b - (i > 0 ? A(i) * cp[i - 1] : 0);
      cp[i] = h[i] / w;
      x[i] = mul(sub(right(i), i > 0 ? mul(x[i - 1], A(i)) : ZERO), 1 / w);
      const u = i === 0 ? gamma : i === n - 1 ? alpha : 0;
      z[i] = (u - (i > 0 ? z[i - 1] * A(i) : 0)) / w;
    }
    for (let i = n - 2; i >= 0; i--) { x[i] = sub(x[i], mul(x[i + 1], cp[i])); z[i] -= z[i + 1] * cp[i]; }
    const f = mul(add(x[0], mul(x[n - 1], beta / gamma)), 1 / (1 + z[0] + (z[n - 1] * beta) / gamma));
    for (let i = 0; i < n; i++) m[i] = sub(x[i], mul(f, z[i]));
  }

  private span(t: number): [number, number] {
    if (this.closed) t = ((t % this.spans) + this.spans) % this.spans;
    const i = Math.min(Math.max(Math.floor(t), 0), this.spans - 1);
    return [i, t - i];
  }

  /** The point at t: span i runs from i to i + 1. */
  point(t: number): Vec2 {
    const [i, s] = this.span(t), a = 1 - s, b = s, h = this.h[i];
    const bend = add(mul(this.M(i), a * a * a - a), mul(this.M(i + 1), b * b * b - b));
    return add(add(mul(this.p[i], a), mul(this.at(i + 1), b)), mul(bend, (h * h) / 6));
  }

  /** The way the curve runs at t (per length of parameter). */
  tangent(t: number): Vec2 {
    const [i, s] = this.span(t), a = 1 - s, b = s, h = this.h[i];
    return add(mul(sub(this.at(i + 1), this.p[i]), 1 / h), mul(sub(mul(this.M(i + 1), 3 * b * b - 1), mul(this.M(i), 3 * a * a - 1)), h / 6));
  }

  /** In how many chords a span is laid. */
  pieces(span: number): number {
    const h = this.h[span], bend = Math.max(len(this.M(span)), len(this.M(span + 1)));
    const bySag = Math.sqrt((h * h * bend) / (8 * TOLERANCE));
    let turn = 0, last = this.tangent(span);
    for (let k = 1; k <= 8; k++) {
      const next = this.tangent(Math.min(span + k / 8, span + 1 - 1e-9));
      turn += Math.abs(Math.atan2(last.x * next.y - last.y * next.x, last.x * next.x + last.y * next.y));
      last = next;
    }
    return Math.min(Math.max(Math.ceil(Math.max(bySag, turn / MAX_STEP) - 1e-9), 1), 256);
  }

  /** The curve in chords from its first point to its last (a closed one's first again at the end), with the parameter of each. */
  walk(): { p: Vec2; t: number }[] {
    if (!this.p.length) return [];
    const o = [{ p: this.p[0] as Vec2, t: 0 }];
    for (let i = 0; i < this.spans; i++) {
      const n = this.pieces(i);
      for (let k = 1; k < n; k++) { const t = i + k / n; o.push({ p: this.point(t), t }); }
      o.push({ p: this.at(i + 1), t: i + 1 });
    }
    return o;
  }

  points(): Vec2[] { return this.walk().map((w) => w.p); }
}

/** A spline's chords. */
export const splinePoints = (pts: readonly Vec2[], closed: boolean): Vec2[] => (pts.length < 2 ? [...pts] : new SmoothCurve(pts, closed).points());
