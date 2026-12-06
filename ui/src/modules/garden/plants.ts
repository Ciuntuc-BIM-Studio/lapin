/**
 * The garden's plants as the realistic view grows them (ui/src/viewport/vegetation.ts, `addPlantKind`):
 * three kinds, each a function of the plant's height `h`, its crown's radius `r`, the level (0 the plant itself, 1 a lighter
 * copy, 2 a far one) and a seeded random `rnd` (the same numbers at every level, so the copies are the same plant).
 *
 * - `garden-vegetable`: a rosette of arching leaves from its middle (lettuce, cabbage, a pepper plant, a herb), as wide as
 *   its spread, as high as its height; a plant taller than 90 cm (a tomato, a pole bean) a stem with leaves in tiers up it;
 *   its leaves in shades the species' colour tints.
 * - `garden-maize`: a stalk with strap leaves arching out from it in turn, a cob or two and the tassel at its top.
 * - `garden-flower`: stems with a few leaves and a head of petals each, in the species' colour (its bloom, given as `colour`),
 *   over a mound of leaves at its foot: one tall stem and a big head for a sunflower, a clump for a marigold or a tulip.
 *
 * The leaves are plain triangles in their vertex colours (`leaves: 'plain'`, drawn as the app draws grass), no wood. Pure (no
 * three.js, no DOM): tested in vitest, budgets held there.
 */

import type { MeshData } from '../../viewport/vegetation';

type V3 = [number, number, number];

/** A mesh built up: positions, normals, uvs, colours and triangles. */
class Mesh {
  p: number[] = []; n: number[] = []; uv: number[] = []; c: number[] = []; i: number[] = [];
  vert(p: V3, n: V3, col: V3): number {
    this.p.push(p[0], p[1], p[2]); this.n.push(n[0], n[1], n[2]); this.uv.push(0.5, 0.5); this.c.push(col[0], col[1], col[2]);
    return this.p.length / 3 - 1;
  }
  tri(a: number, b: number, c: number) { this.i.push(a, b, c); }
  build(): MeshData {
    return { positions: new Float32Array(this.p), normals: new Float32Array(this.n), uvs: new Float32Array(this.uv), colors: new Float32Array(this.c), indices: new Uint32Array(this.i) };
  }
}

const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));
const shade = (k: number, hue = 0): V3 => [k * (1 + hue), k, k * (1 - hue * 0.8)];

/** A colour #rrggbb as three numbers 0–1. */
export function rgb(hex: string): V3 {
  const m = /^#?([0-9a-f]{6})$/i.exec(hex);
  if (!m) return [0.35, 0.58, 0.25];
  const v = parseInt(m[1], 16);
  return [((v >> 16) & 255) / 255, ((v >> 8) & 255) / 255, (v & 255) / 255];
}

/** The plant's green for a kind grown in its bloom's colour (the stems and leaves of a flower). */
const GREEN: V3 = [0.3, 0.52, 0.22];

/**
 * A leaf as a strip from `base` out along `dir` (unit, in the ground's plane) rising to `rise` and drooping at its tip: `segs`
 * pieces, `w` wide at its widest; its normal up and out. Colour from `col0` at its foot to `col1` at its tip.
 */
function leaf(m: Mesh, base: V3, dir: V3, len: number, rise: number, w: number, segs: number, col0: V3, col1: V3, droop = 0.35) {
  const across: V3 = [-dir[1], dir[0], 0];
  const ids: number[] = [];
  for (let s = 0; s <= segs; s++) {
    const t = s / segs;
    // Up then over: its height a parabola that has fallen a little by its tip.
    const z = base[2] + rise * (t * (2 - t)) - rise * droop * t * t;
    const c: V3 = [base[0] + dir[0] * len * t, base[1] + dir[1] * len * t, z];
    const half = (w / 2) * Math.sin(Math.PI * Math.min(1, t * 0.95 + 0.05));
    const n: V3 = [dir[0] * -0.3, dir[1] * -0.3, 1];
    const col: V3 = [col0[0] + (col1[0] - col0[0]) * t, col0[1] + (col1[1] - col0[1]) * t, col0[2] + (col1[2] - col0[2]) * t];
    ids.push(m.vert([c[0] - across[0] * half, c[1] - across[1] * half, c[2]], n, col), m.vert([c[0] + across[0] * half, c[1] + across[1] * half, c[2]], n, col));
  }
  for (let s = 0; s < segs; s++) {
    const [a0, a1, b0, b1] = [ids[2 * s], ids[2 * s + 1], ids[2 * s + 2], ids[2 * s + 3]];
    m.tri(a0, a1, b1); m.tri(a0, b1, b0);
  }
}

/** A thin upright stem from `a` to `b`: `sides` faces round, `w` thick. */
function stem(m: Mesh, a: V3, b: V3, w: number, sides: number, col: V3) {
  const ring = (c: V3, k: number) => { const t = (k / sides) * Math.PI * 2; return [c[0] + Math.cos(t) * w, c[1] + Math.sin(t) * w, c[2]] as V3; };
  const lo: number[] = [], hi: number[] = [];
  for (let k = 0; k < sides; k++) {
    const t = (k / sides) * Math.PI * 2;
    const n: V3 = [Math.cos(t), Math.sin(t), 0];
    lo.push(m.vert(ring(a, k), n, mulc(col, 0.8)));
    hi.push(m.vert(ring(b, k), n, col));
  }
  for (let k = 0; k < sides; k++) { const k1 = (k + 1) % sides; m.tri(lo[k], lo[k1], hi[k1]); m.tri(lo[k], hi[k1], hi[k]); }
}

const mulc = (c: V3, k: number): V3 => [c[0] * k, c[1] * k, c[2] * k];

/** A far plant: a low pyramid of four faces as wide and high as it, in its shade. */
function far(m: Mesh, h: number, r: number, col: V3) {
  const top = m.vert([0, 0, h], [0, 0, 1], col);
  const base = [0, 1, 2, 3].map((k) => { const t = (k / 4) * Math.PI * 2 + Math.PI / 4; return m.vert([Math.cos(t) * r, Math.sin(t) * r, 0.01], [Math.cos(t), Math.sin(t), 0.5], mulc(col, 0.75)); });
  for (let k = 0; k < 4; k++) m.tri(base[k], base[(k + 1) % 4], top);
}

/** A rosette of leaves: lettuce, cabbage, a pepper plant, a herb, a root crop's tops; a staked plant when it is tall. */
export function vegetable(h: number, r: number, level: number, rnd: () => number): { wood: null; leaves: MeshData } {
  const m = new Mesh();
  if (level >= 2) { far(m, h, r, shade(0.85)); return { wood: null, leaves: m.build() }; }
  // A tall plant (a tomato or a pole bean on its stake): a stem with leaves all the way up, not a rosette of tall blades.
  if (h > 0.9) return { wood: null, leaves: staked(h, r, level, rnd).build() };
  // Tall and narrow (a leek, an onion): more upright leaves; wide and low (a pumpkin, a cabbage): flat ones.
  const upright = clamp(h / Math.max(0.05, 2 * r), 0.2, 4);
  const count = level === 0 ? clamp(Math.round(10 + 4 * upright), 10, 22) : 6;
  const segs = level === 0 ? 4 : 2;
  for (let k = 0; k < count; k++) {
    const a = (k / count) * Math.PI * 2 + rnd() * 0.6;
    const dir: V3 = [Math.cos(a), Math.sin(a), 0];
    // Inner leaves shorter and steeper, outer ones longer and flatter.
    const inner = k % 3 === 0;
    const len = r * (inner ? 0.55 : 0.8 + 0.15 * rnd());
    const rise = h * (inner ? 1 : 0.75 + 0.25 * rnd());
    const w = clamp(r * (upright > 1.5 ? 0.18 : 0.55), 0.01, 0.6) * (0.8 + 0.4 * rnd());
    const g = 0.7 + 0.3 * rnd();
    leaf(m, [dir[0] * r * 0.05, dir[1] * r * 0.05, 0], dir, len, rise, w, segs, shade(g * 0.7, (rnd() - 0.5) * 0.1), shade(g, (rnd() - 0.5) * 0.15), upright > 1.5 ? 0.15 : 0.5);
  }
  return { wood: null, leaves: m.build() };
}

/** A staked plant (a tomato, a pole bean): its stem up to its height, broad drooping leaves out from it in tiers, as wide as its spread. */
function staked(h: number, r: number, level: number, rnd: () => number): Mesh {
  const m = new Mesh();
  stem(m, [0, 0, 0], [0, 0, h * 0.97], clamp(h * 0.008, 0.006, 0.015), level === 0 ? 4 : 3, shade(0.7));
  const tiers = level === 0 ? 8 : 4;
  const per = level === 0 ? 3 : 2;
  for (let k = 0; k < tiers; k++) {
    const t = (k + 0.5) / tiers;
    const z = h * (0.08 + 0.85 * t);
    for (let j = 0; j < per; j++) {
      const a = ((j + rnd() * 0.6) / per) * Math.PI * 2 + k * 1.1;
      // Longer low down, shorter towards the top, as the plant is wider at its middle.
      const len = r * (1.05 - 0.55 * t) * (0.8 + 0.4 * rnd());
      const g = 0.65 + 0.3 * rnd();
      leaf(m, [0, 0, z], [Math.cos(a), Math.sin(a), 0], len, len * 0.35, len * 0.55, level === 0 ? 3 : 2, shade(g * 0.75), shade(g, (rnd() - 0.5) * 0.1), 0.9);
    }
  }
  return m;
}

/** Maize: a stalk, strap leaves arching out from it in turn, a cob or two, the tassel at the top. */
export function maize(h: number, r: number, level: number, rnd: () => number): { wood: null; leaves: MeshData } {
  const m = new Mesh();
  if (level >= 2) { far(m, h, r * 0.6, shade(0.85)); return { wood: null, leaves: m.build() }; }
  const w = clamp(h * 0.01, 0.008, 0.03);
  stem(m, [0, 0, 0], [0, 0, h * 0.92], w, level === 0 ? 5 : 3, shade(0.8));
  const leaves = level === 0 ? 10 + Math.floor(rnd() * 4) : 6;
  const turn0 = rnd() * Math.PI * 2;
  for (let k = 0; k < leaves; k++) {
    const t = (k + 0.5) / leaves;
    const z = h * (0.12 + 0.68 * t);
    // Alternate sides, a little off each time.
    const a = turn0 + (k % 2) * Math.PI + (rnd() - 0.5) * 0.7;
    const dir: V3 = [Math.cos(a), Math.sin(a), 0];
    const len = r * (1.2 - 0.6 * Math.abs(t - 0.45)) * (0.85 + 0.3 * rnd());
    leaf(m, [0, 0, z], dir, len, len * 0.45, clamp(h * 0.035, 0.03, 0.1), level === 0 ? 5 : 2, shade(0.75), shade(1.0, 0.04), 1.1);
  }
  if (level === 0) {
    // A cob halfway up, held against the stalk: a spindle of six faces, lighter (its husk).
    const cz = h * (0.45 + 0.1 * rnd());
    const ca = rnd() * Math.PI * 2;
    stem(m, [Math.cos(ca) * w * 2, Math.sin(ca) * w * 2, cz], [Math.cos(ca) * w * 5, Math.sin(ca) * w * 5, cz + h * 0.09], w * 2.2, 5, shade(1.15, 0.12));
    // The tassel: a few spikes fanning from the top.
    for (let k = 0; k < 6; k++) {
      const a = (k / 6) * Math.PI * 2 + rnd();
      leaf(m, [0, 0, h * 0.9], [Math.cos(a), Math.sin(a), 0], h * 0.07, h * 0.08, 0.008, 2, shade(1.0, 0.25), shade(1.05, 0.3), 0.6);
    }
  }
  return { wood: null, leaves: m.build() };
}

/** A head of petals facing up and out at `c`, `rad` round: `petals` of them in `col`, a darker middle. */
function head(m: Mesh, c: V3, rad: number, petals: number, col: V3, middle: V3, tilt: number) {
  const ctr = m.vert([c[0], c[1], c[2] + rad * 0.15], [0, 0, 1], middle);
  const ring: number[] = [];
  for (let k = 0; k < petals; k++) {
    const a = (k / petals) * Math.PI * 2;
    const o: V3 = [Math.cos(a), Math.sin(a), 0];
    const tip: V3 = [c[0] + o[0] * rad, c[1] + o[1] * rad, c[2] + rad * tilt];
    const a1 = a + Math.PI / petals, a0 = a - Math.PI / petals;
    const l = m.vert([c[0] + Math.cos(a0) * rad * 0.35, c[1] + Math.sin(a0) * rad * 0.35, c[2] + rad * 0.05], [0, 0, 1], col);
    const t = m.vert(tip, [o[0] * 0.3, o[1] * 0.3, 1], col);
    const rr = m.vert([c[0] + Math.cos(a1) * rad * 0.35, c[1] + Math.sin(a1) * rad * 0.35, c[2] + rad * 0.05], [0, 0, 1], col);
    m.tri(l, t, rr);
    ring.push(l);
  }
  for (let k = 0; k < ring.length; k++) m.tri(ctr, ring[k], ring[(k + 1) % ring.length]);
}

/** Flowers: stems with a leaf or two and a head each, in `colour` (the bloom's). */
export function flower(h: number, r: number, level: number, rnd: () => number, colour: string): { wood: null; leaves: MeshData } {
  const m = new Mesh();
  const bloom = rgb(colour);
  if (level >= 2) {
    // Far: a green pyramid and a cap of the bloom's colour on it.
    far(m, h * 0.8, r, GREEN);
    const top = m.vert([0, 0, h], [0, 0, 1], bloom);
    const cap = [0, 1, 2].map((k) => { const t = (k / 3) * Math.PI * 2; return m.vert([Math.cos(t) * r * 0.8, Math.sin(t) * r * 0.8, h * 0.75], [0, 0, 1], bloom); });
    for (let k = 0; k < 3; k++) m.tri(cap[k], cap[(k + 1) % 3], top);
    return { wood: null, leaves: m.build() };
  }
  const tall = h > 1.4 && r < h * 0.3;
  const stems = tall ? 1 : level === 0 ? clamp(Math.round(r * 30), 4, 14) : clamp(Math.round(r * 10), 3, 6);
  const middle: V3 = tall ? [0.35, 0.22, 0.1] : mulc(bloom, 0.6);
  // The foliage at its foot (a marigold's or a zinnia's mound of leaves): a low rosette a little narrower than its spread.
  if (!tall) {
    const n = level === 0 ? 12 : 6;
    for (let k = 0; k < n; k++) {
      const a = (k / n) * Math.PI * 2 + rnd() * 0.5;
      const len = r * (0.7 + 0.25 * rnd());
      leaf(m, [0, 0, 0], [Math.cos(a), Math.sin(a), 0], len, h * (0.3 + 0.15 * rnd()), clamp(r * 0.35, 0.02, 0.12), level === 0 ? 3 : 2, mulc(GREEN, 0.75), mulc(GREEN, 1.1), 0.6);
    }
  }
  for (let k = 0; k < stems; k++) {
    const a = rnd() * Math.PI * 2, d = tall ? 0 : r * 0.55 * Math.sqrt(rnd());
    const top: V3 = [Math.cos(a) * d, Math.sin(a) * d, h * (tall ? 0.95 : 0.7 + 0.3 * rnd())];
    stem(m, [Math.cos(a) * d * 0.3, Math.sin(a) * d * 0.3, 0], top, tall ? clamp(h * 0.012, 0.01, 0.03) : 0.006, 3, GREEN);
    // A few leaves on the stem (big ones on a sunflower).
    const leaves = tall ? 6 : level === 0 ? 3 : 1;
    for (let j = 0; j < leaves; j++) {
      const la = a + j * 2.3 + rnd();
      const lz = top[2] * (0.2 + 0.6 * ((j + 0.5) / leaves));
      const len = tall ? h * 0.16 : r * 0.5;
      leaf(m, [top[0] * lz / top[2], top[1] * lz / top[2], lz], [Math.cos(la), Math.sin(la), 0], len, len * 0.3, len * 0.5, level === 0 ? 3 : 1, mulc(GREEN, 0.85), GREEN, 0.8);
    }
    const rad = tall ? clamp(h * 0.1, 0.1, 0.25) : clamp(r * 0.32, 0.025, 0.08);
    head(m, top, rad, level === 0 ? (tall ? 16 : 8) : 5, bloom, middle, tall ? 0.1 : 0.45);
  }
  return { wood: null, leaves: m.build() };
}

/** The most triangles a plant of each kind may have at its finest (the tests hold every size to it). */
export const BUDGETS = { 'garden-vegetable': 600, 'garden-maize': 900, 'garden-flower': 1500 } as const;
