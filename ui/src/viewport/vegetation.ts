/**
 * Detailed vegetation for the realistic view (docs/spec-site.md, "Detailed vegetation"): every plant of a planting grown
 * by the interface from its seed (the engine's civil.plantInstances says where each one stands, how big it is and its
 * seed), so the same plant always looks the same and its neighbours differ. The engine's coloured bodies
 * (Plantings.Body) stay what the model, its drawings, exports and quantities hold; this is only how the realistic view
 * draws them, as the maquette style (decision 818) is another.
 *
 * A plant is drawn by one of a few prototypes of its kind and size (VARIANTS of each, chosen by its seed), turned and
 * scaled by its seed and its size, tinted by its species' colour and a little of its own: so a site of hundreds of
 * plants is a few dozen instanced meshes.
 *
 * - A broadleaf tree: a tapered, slightly bent trunk with a root flare, 5–8 limbs into the crown, each with sub-branches;
 *   its crown an irregular union of lobes round the limbs' ends, filled with alpha-cut cards of leaf clusters, most in
 *   the outer shell. A fruit tree the same, lower, its 3–5 scaffold limbs spreading as a vase, its crown wider and flatter.
 * - A fir or spruce: a straight trunk, whorls of drooping boughs shorter towards the top, each laid with needle sprays.
 * - A pine: a tall, slightly leaning bare trunk, a few limbs ending in flat pads of needle tufts, with gaps between them.
 * - A shrub: stems fanning from the ground into a dome of lobes; a hedge plant a dense column (a thuja) or a rounded
 *   bush (a boxwood) of small foliage; grass a tuft of tapered, bent blades on a green base.
 *
 * The cards' normals lean out from the crown (a crown shades as a volume, the cards giving it its leafy edge), and their
 * vertex colours are darker deep inside and low down (the light that the leaves around let in). Three levels: the plant
 * itself, a lighter copy (a quarter of the cards, twice as large, no sub-branches) and a far one of a few large cards;
 * which one by the plant's size on screen (levelOf), within a budget of triangles for the whole view (chooseLevels).
 * Pure (no three.js, no DOM), so it is tested in vitest.
 *
 * Other kinds come from extensions (SDK 1.2, `addPlantKind`): a kind's name, the function that grows a prototype's level
 * (in the plant's own frame, its foot at the origin, z up), its budget of triangles and how it is drawn. The app's own
 * kinds cannot be replaced. Plants whose kind no one knows are drawn as broadleaves, as the engine draws them.
 */

/** The app's own kinds of plant. */
export type BuiltinPlantKind = 'broadleaf' | 'fruit' | 'fir' | 'pine' | 'shrub' | 'hedge' | 'ground';
/** A kind of plant: one of the app's (KINDS) or one an extension added (addPlantKind). */
export type PlantKind = BuiltinPlantKind | (string & {});
export const KINDS: readonly BuiltinPlantKind[] = ['broadleaf', 'fruit', 'fir', 'pine', 'shrub', 'hedge', 'ground'];

/**
 * A kind of plant an extension adds (SDK 1.2): `grow` makes one level (0 the plant itself, 1 a lighter copy, 2 a far one) of a
 * prototype `h` high and `r` round, from `rnd` (the same numbers for every level, so the copies are the same plant) and, for
 * a `coloured` kind, its species' colour (a flower's bloom). Its wood is drawn with the bark, its leaves with the foliage
 * atlas (`leaves: 'foliage'`, alpha-cut cards whose uvs name a cell, `cellRect`) or in their vertex colours alone (`'plain'`,
 * as grass is). A coloured kind's prototypes are kept per colour and its plants are not tinted by it again.
 */
export interface PlantKindDef {
  grow: (h: number, r: number, level: number, rnd: () => number, colour: string) => { wood: MeshData | null; leaves: MeshData };
  /** The most triangles a level 0 may have (its prototypes are held to it, as the app's are). */
  budget: number;
  leaves?: 'foliage' | 'plain';
  /** Its level chosen by its width on screen, as a tuft of grass is (small plants: a row of lettuce). */
  small?: boolean;
  coloured?: boolean;
  /** Its bark's colour (the bark picture is neutral). */
  bark?: string;
}

const ADDED = new Map<string, PlantKindDef>();

/** Adds a kind of plant (an extension's); returns what takes it out again. The app's own kinds are refused. */
export function addPlantKind(kind: string, def: PlantKindDef): () => void {
  if ((KINDS as readonly string[]).includes(kind)) throw new Error(`"${kind}" is one of Lapin's own kinds of plant.`);
  if (!/^[a-z][a-z0-9-]{1,40}$/.test(kind)) throw new Error(`"${kind}" is not a kind's name (lower case letters, digits and dashes).`);
  if (typeof def?.grow !== 'function' || !(def.budget > 0)) throw new Error(`The kind "${kind}" needs grow() and a budget.`);
  ADDED.set(kind, def);
  return () => { if (ADDED.get(kind) === def) ADDED.delete(kind); };
}

/** An added kind's definition; undefined for the app's own and unknown ones. */
export const addedKind = (kind: string): PlantKindDef | undefined => ADDED.get(kind);

/**
 * A species as civil.plantInstances sends it; its Latin name and its type (tree, bush, grass…, Plantings.Species.Type) when the
 * project has them, for a plant provider (plantProviders.ts) to choose its own plant by.
 */
/**
 * A species as the realistic view draws it; `provider` and `ref`: the extension catalogue it was chosen from and its name there
 * (docs/plan-plant-providers.md S5), which that extension's plant provider draws it by.
 */
export interface PlantSpecies { name: string; kind: PlantKind; color: string; height: number; crown: number; latin?: string; type?: string; provider?: string; ref?: string }

/** One plant: its planting (node), its species, where it stands, its height, its crown's radius and its seed. */
export interface PlantInstance { node: string; species: PlantSpecies; x: number; y: number; z: number; h: number; r: number; seed: number }

/** The reply of civil.plantInstances for one planting. */
export interface PlantingPlants { id: string; species: { name: string; kind: string; color: string; height: number; crown: number; latin?: string | null; type?: string | null; provider?: string | null; ref?: string | null }[]; plants: number[] }

/** A kind as sent, or the nearest the interface knows (an unknown one a broadleaf's, as the engine draws it). */
export function kindOf(k: string): PlantKind { return (KINDS as readonly string[]).includes(k) || ADDED.has(k) ? k : 'broadleaf'; }

/** A planting's reply as plants: seven numbers each (species, x, y, z, height, crown radius, seed). */
export function plantsOf(reply: PlantingPlants): PlantInstance[] {
  const species: PlantSpecies[] = reply.species.map((s) => ({
    name: s.name, kind: kindOf(s.kind), color: s.color, height: Math.max(0.05, s.height), crown: Math.max(0.1, s.crown),
    ...(s.latin ? { latin: s.latin } : {}), ...(s.type ? { type: s.type } : {}),
    ...(s.provider ? { provider: s.provider } : {}), ...(s.ref ? { ref: s.ref } : {}),
  }));
  const out: PlantInstance[] = [];
  const f = reply.plants;
  for (let i = 0; i + 6 < f.length; i += 7) {
    const sp = species[f[i]];
    if (!sp || !(f[i + 4] > 0) || !(f[i + 5] > 0)) continue;
    out.push({ node: reply.id, species: sp, x: f[i + 1], y: f[i + 2], z: f[i + 3], h: f[i + 4], r: f[i + 5], seed: f[i + 6] | 0 });
  }
  return out;
}

// ─── Seeded randomness ──────────────────────────────────────────────────

/** A seed spread over its bits (the plants of a zone come one seed apart). */
export function mixSeed(seed: number, salt = 0): number {
  let h = (Math.imul((seed | 0) ^ 0x5bd1e995, 0x9e3779b1) + Math.imul(salt + 1, 0x85ebca6b)) | 0;
  h ^= h >>> 15; h = Math.imul(h, 0x2c1b3c6d); h ^= h >>> 12; h = Math.imul(h, 0x297a2d39); h ^= h >>> 15;
  return h >>> 0;
}

/** A generator of numbers in [0, 1) from a seed (mulberry32): the same seed, the same numbers. */
export function random(seed: number): () => number {
  let a = mixSeed(seed) | 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** How many prototypes each kind and size has; a plant takes one by its seed. */
export const VARIANTS = 4;

/** Where a plant is drawn from: its prototype, its turn about its axis, its scale over the prototype's, its own tint. */
export interface Placement { variant: number; turn: number; scale: number; tint: [number, number, number] }

/** A plant's prototype, turn, scale and tint, all from its seed (a tint quantised to a few steps, so the path tracer has few materials). */
export function placementOf(p: Pick<PlantInstance, 'seed' | 'h' | 'species'>): Placement {
  const rnd = random(mixSeed(p.seed, 7));
  const variant = Math.floor(rnd() * VARIANTS) % VARIANTS;
  const turn = rnd() * Math.PI * 2;
  const scale = p.h / Math.max(1e-6, p.species.height);
  // A little lighter or darker, warmer or cooler: four steps each.
  const light = 0.88 + 0.08 * Math.floor(rnd() * 4);
  const warm = (Math.floor(rnd() * 4) - 1.5) * 0.035;
  return { variant, turn, scale, tint: [light * (1 + warm), light, light * (1 - warm * 1.4)] };
}

// ─── Meshes ─────────────────────────────────────────────────────────────

/** A mesh as arrays: positions, normals, uvs, vertex colours (rgb) and triangles. */
export interface MeshData { positions: Float32Array; normals: Float32Array; uvs: Float32Array; colors: Float32Array; indices: Uint32Array }

export const triangles = (m: MeshData | null | undefined): number => (m ? m.indices.length / 3 : 0);

type V3 = [number, number, number];
const add = (a: V3, b: V3): V3 => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
const sub = (a: V3, b: V3): V3 => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const mul = (a: V3, k: number): V3 => [a[0] * k, a[1] * k, a[2] * k];
const dot = (a: V3, b: V3) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a: V3, b: V3): V3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = (a: V3) => Math.hypot(a[0], a[1], a[2]);
const norm = (a: V3): V3 => { const l = len(a); return l > 1e-12 ? mul(a, 1 / l) : [0, 0, 1]; };
const lerp3 = (a: V3, b: V3, t: number): V3 => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));
const smooth = (e0: number, e1: number, x: number) => { const t = clamp((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t); };

/** A direction at random, evenly over the sphere. */
function onSphere(rnd: () => number): V3 {
  const z = 2 * rnd() - 1, a = rnd() * Math.PI * 2, s = Math.sqrt(Math.max(0, 1 - z * z));
  return [s * Math.cos(a), s * Math.sin(a), z];
}

/** Any unit vector square to `n`. */
function square(n: V3): V3 { return norm(Math.abs(n[2]) < 0.9 ? cross(n, [0, 0, 1]) : cross(n, [1, 0, 0])); }

class Builder {
  p: number[] = []; n: number[] = []; uv: number[] = []; c: number[] = []; i: number[] = [];
  vert(p: V3, n: V3, u: number, v: number, col: V3): number {
    this.p.push(p[0], p[1], p[2]); this.n.push(n[0], n[1], n[2]); this.uv.push(u, v); this.c.push(col[0], col[1], col[2]);
    return this.p.length / 3 - 1;
  }
  tri(a: number, b: number, c: number) { this.i.push(a, b, c); }
  build(): MeshData {
    return { positions: new Float32Array(this.p), normals: new Float32Array(this.n), uvs: new Float32Array(this.uv), colors: new Float32Array(this.c), indices: new Uint32Array(this.i) };
  }
}

// ─── The foliage atlas ──────────────────────────────────────────────────

/** The atlas's cells (4 × 4, vegetationTextures.ts draws them): a near cluster and a far clump per kind, and second near ones. */
export const CELLS = {
  broadleaf: 0, broadleafFar: 1, fruit: 2, fruitFar: 3, fir: 4, firFar: 5, pine: 6, pineFar: 7,
  shrub: 8, shrubFar: 9, hedge: 10, hedgeFar: 11, broadleafB: 12, fruitB: 13, thuja: 14, grass: 15,
} as const;
export const ATLAS_GRID = 4;
/** The cells drawn long (a spray along its twig): their card is twice as long as wide, the cell's middle half taken. */
export const LONG_CELLS: ReadonlySet<number> = new Set([CELLS.fir, CELLS.firFar]);

/** A cell's uv rectangle [u0, v0, u1, v1] (a little inset so a mip level does not reach the next cell). */
export function cellRect(cell: number): [number, number, number, number] {
  const cx = cell % ATLAS_GRID, cy = Math.floor(cell / ATLAS_GRID), k = 1 / ATLAS_GRID, e = 2 / 1024;
  const [v0, v1] = LONG_CELLS.has(cell) ? [cy * k + k * 0.25, cy * k + k * 0.75] : [cy * k + e, (cy + 1) * k - e];
  return [cx * k + e, v0, (cx + 1) * k - e, v1];
}

// ─── Wood ───────────────────────────────────────────────────────────────

/**
 * A tube along a path (a trunk, a limb), its radius at each point, `sides` round, its frames carried along the path
 * so it does not twist; the bark's uv a tile round it, as long as it is round. `shade` colours each ring (0 its foot,
 * 1 its end): the pine's bark orange up high.
 */
function tube(b: Builder, path: V3[], radii: number[], sides: number, shade: (t: number) => V3 = () => [1, 1, 1]) {
  if (path.length < 2) return;
  let t0 = norm(sub(path[1], path[0]));
  let side = square(t0);
  const rings: number[] = [];
  let along = 0;
  const vScale = 1 / (2 * Math.PI * Math.max(0.02, radii[0]));
  for (let k = 0; k < path.length; k++) {
    const t = k === 0 ? t0 : k === path.length - 1 ? norm(sub(path[k], path[k - 1])) : norm(sub(path[k + 1], path[k - 1]));
    // Parallel transport: the side vector turned only as much as the tangent did.
    side = norm(sub(side, mul(t, dot(side, t))));
    const up = cross(t, side);
    t0 = t;
    if (k > 0) along += len(sub(path[k], path[k - 1]));
    const r = Math.max(0.004, radii[k]);
    const col = shade(k / (path.length - 1));
    rings.push(b.p.length / 3);
    for (let s = 0; s <= sides; s++) {
      const a = (s / sides) * Math.PI * 2;
      const d = add(mul(side, Math.cos(a)), mul(up, Math.sin(a)));
      b.vert(add(path[k], mul(d, r)), d, s / sides, along * vScale, col);
    }
  }
  for (let k = 0; k + 1 < rings.length; k++) {
    for (let s = 0; s < sides; s++) {
      const a = rings[k] + s, c = rings[k + 1] + s;
      b.tri(a, a + 1, c + 1); b.tri(a, c + 1, c);
    }
  }
}

/** Points along a quadratic Bézier from a to c, bent through ctrl: n + 1 of them. */
function bezier(a: V3, ctrl: V3, c: V3, n: number): V3[] {
  const o: V3[] = [];
  for (let k = 0; k <= n; k++) {
    const t = k / n;
    o.push(add(add(mul(a, (1 - t) * (1 - t)), mul(ctrl, 2 * t * (1 - t))), mul(c, t * t)));
  }
  return o;
}

/** Radii tapering from r0 to r1 over n + 1 points (a little faster at first, as a limb loses its branches). */
const taper = (r0: number, r1: number, n: number) => Array.from({ length: n + 1 }, (_, k) => r0 + (r1 - r0) * Math.pow(k / n, 0.8));

// ─── Foliage ────────────────────────────────────────────────────────────

/** A part of a crown: an ellipsoid at c, rx wide and rz high. */
interface Lobe { c: V3; rx: number; rz: number }

/** How far inside an ellipsoid a point is: 0 at its centre, 1 on its surface. */
const depthIn = (p: V3, l: Lobe) => Math.hypot((p[0] - l.c[0]) / l.rx, (p[1] - l.c[1]) / l.rx, (p[2] - l.c[2]) / l.rz);

/** An ellipsoid's outward direction at p. */
const gradient = (p: V3, l: Lobe): V3 => norm([(p[0] - l.c[0]) / (l.rx * l.rx), (p[1] - l.c[1]) / (l.rx * l.rx), (p[2] - l.c[2]) / (l.rz * l.rz)]);

/** A card's colour: darker deep in the crown and low in it, a little of its own hue. */
function leafShade(depth: number, height: number, rnd: () => number): V3 {
  const inner = 0.58 + 0.42 * smooth(0.25, 1.0, depth);
  const low = 0.82 + 0.22 * clamp(height, 0, 1);
  const k = inner * low * (0.92 + 0.16 * rnd());
  const hue = (rnd() - 0.5) * 0.16;
  return [k * (1 + hue), k, k * (1 - hue * 0.8)];
}

/**
 * A card of foliage: centred at c, facing n, `w` wide and `l` long along `axis`, a cell of the atlas; its normals
 * leaning to `out` (the crown's outward direction at each corner) by `lean`; its colour `col`.
 */
function card(b: Builder, c: V3, n: V3, axis: V3, w: number, l: number, cell: number, out: (p: V3) => V3, lean: number, col: V3) {
  const a = norm(sub(axis, mul(n, dot(axis, n))));
  const s = cross(n, a);
  const [u0, v0, u1, v1] = cellRect(cell);
  const corner = (ka: number, ks: number, u: number, v: number) => {
    const p = add(c, add(mul(a, ka * l / 2), mul(s, ks * w / 2)));
    const o = out(p);
    // Seen from either side, a card is lit as the crown there is: its normal the crown's, a little of its own.
    const nn = norm(add(mul(o, lean), mul(dot(n, o) >= 0 ? n : mul(n, -1), 1 - lean)));
    return b.vert(p, nn, u, v, col);
  };
  const i0 = corner(-1, -1, u0, v0), i1 = corner(1, -1, u1, v0), i2 = corner(1, 1, u1, v1), i3 = corner(-1, 1, u0, v1);
  b.tri(i0, i1, i2); b.tri(i0, i2, i3);
}

/** The cards a crown of lobes takes: their count, size and cell at each level. */
interface Fill { count: number; size: number; cell: number; altCell?: number; altShare?: number; lean: number; shell: number }

/**
 * A crown of lobes filled with cards: each in a lobe chosen by its volume, most in its outer shell (`shell` of them),
 * the rest deeper; a card deep inside another lobe is mostly left out (it would not be seen).
 */
function fillLobes(b: Builder, lobes: Lobe[], f: Fill, rnd: () => number, bounds: { zMin: number; zMax: number }) {
  if (!lobes.length || f.count <= 0) return;
  const weights = lobes.map((l) => l.rx * l.rx * l.rz);
  const total = weights.reduce((a, x) => a + x, 0);
  // The whole crown, for the light: the ellipsoid round all the lobes.
  const lo: V3 = [Infinity, Infinity, Infinity], hi: V3 = [-Infinity, -Infinity, -Infinity];
  for (const l of lobes) for (let a = 0; a < 3; a++) { const r = a === 2 ? l.rz : l.rx; lo[a] = Math.min(lo[a], l.c[a] - r); hi[a] = Math.max(hi[a], l.c[a] + r); }
  const whole: Lobe = { c: mul(add(lo, hi), 0.5), rx: Math.max(hi[0] - lo[0], hi[1] - lo[1]) / 2, rz: (hi[2] - lo[2]) / 2 };
  let made = 0, tries = 0;
  while (made < f.count && tries++ < f.count * 6) {
    let pick = rnd() * total, li = 0;
    for (; li < lobes.length - 1; li++) { pick -= weights[li]; if (pick <= 0) break; }
    const lobe = lobes[li];
    const d = onSphere(rnd);
    const outer = rnd() < f.shell;
    // The card's centre kept in by half its size, so the cards make the silhouette, not stick out of it.
    const reach = Math.max(0.2, 1 - (f.size * 0.45) / Math.min(lobe.rx, lobe.rz));
    const t = (outer ? 0.72 + 0.28 * Math.sqrt(rnd()) : 0.25 + 0.5 * Math.cbrt(rnd())) * reach;
    const p: V3 = [lobe.c[0] + d[0] * lobe.rx * t, lobe.c[1] + d[1] * lobe.rx * t, lobe.c[2] + d[2] * lobe.rz * t];
    // Above the ground by its own half (a tilted card's corner reaches that far), under the plant's top.
    if (p[2] < bounds.zMin + f.size * 0.55 || p[2] > bounds.zMax) continue;
    // Deep in another lobe: hidden by it, mostly not drawn.
    let hidden = false;
    for (let k = 0; k < lobes.length && !hidden; k++) if (k !== li && depthIn(p, lobes[k]) < 0.6 && rnd() < 0.85) hidden = true;
    if (hidden) continue;
    const out = (q: V3) => norm(add(gradient(q, whole), gradient(q, lobe)));
    const o = out(p);
    // Facing out and up a little more than at random, as leaves turn to the light.
    const n = norm(add(add(onSphere(rnd), mul(o, 0.7)), [0, 0, 0.35]));
    const size = f.size * (0.75 + 0.5 * rnd());
    const cell = f.altCell !== undefined && rnd() < (f.altShare ?? 0.5) ? f.altCell : f.cell;
    const long = LONG_CELLS.has(cell);
    const h = (p[2] - bounds.zMin) / Math.max(1e-6, bounds.zMax - bounds.zMin);
    card(b, p, n, onSphere(rnd), size, long ? size * 2 : size, cell, out, f.lean, leafShade(depthIn(p, whole), h, rnd));
    made++;
  }
}

// ─── The kinds ──────────────────────────────────────────────────────────

/** A plant's three levels: the plant itself, a lighter copy and a far one; each its wood (bark) and its foliage. */
export interface Prototype {
  key: string;
  kind: PlantKind;
  levels: { wood: MeshData | null; leaves: MeshData }[];
}

/** The most triangles a prototype's level 0 may have, by kind (the tests hold every prototype to it). */
export const BUDGET: Record<BuiltinPlantKind, number> = { broadleaf: 7000, fruit: 5600, fir: 8000, pine: 4800, shrub: 3200, hedge: 3000, ground: 1300 };

/** A kind's budget: the app's, or the one its extension gave. */
export const budgetOf = (kind: PlantKind): number => BUDGET[kind as BuiltinPlantKind] ?? ADDED.get(kind)?.budget ?? BUDGET.broadleaf;

/** How many levels there are, and the cards of each level against the first. */
export const LEVELS = 3;

/** A prototype's key: its kind, its nominal size and its variant. */
export const prototypeKey = (kind: PlantKind, height: number, crown: number, variant: number, colour?: string) =>
  `${kind}|${height.toFixed(2)}|${crown.toFixed(2)}|${variant}${ADDED.get(kind)?.coloured && colour ? `|${colour}` : ''}`;

/** A kind's index in the seeds: the app's own by their place, an added one by its name. */
function kindSalt(kind: PlantKind): number {
  const i = (KINDS as readonly string[]).indexOf(kind);
  if (i >= 0) return i;
  let h = 7;
  for (let k = 0; k < kind.length; k++) h = (Math.imul(h, 31) + kind.charCodeAt(k)) | 0;
  return 100 + (h >>> 0) % 100000;
}

/** A prototype: a plant of a kind at a species' nominal height and crown (its diameter), the variant's own. */
export function prototype(kind: PlantKind, height: number, crown: number, variant: number, colour = '#5a9440'): Prototype {
  const h = Math.max(0.05, height), r = Math.max(0.05, crown / 2);
  const levels: Prototype['levels'] = [];
  for (let level = 0; level < LEVELS; level++) {
    // The same seed for every level: the lighter copies are the same plant, its limbs where they were.
    const rnd = random(mixSeed(variant * 7919 + 101, kindSalt(kind)));
    levels.push(grow(kind, h, r, level, rnd, colour));
  }
  return { key: prototypeKey(kind, height, crown, variant, colour), kind, levels };
}

function grow(kind: PlantKind, h: number, r: number, level: number, rnd: () => number, colour: string): { wood: MeshData | null; leaves: MeshData } {
  const added = ADDED.get(kind);
  if (added) return added.grow(h, r, level, rnd, colour);
  switch (kind) {
    case 'fir': return fir(h, r, level, rnd);
    case 'pine': return pine(h, r, level, rnd);
    case 'shrub': return shrub(h, r, level, rnd);
    case 'hedge': return hedge(h, r, level, rnd);
    case 'ground': return grass(h, r, level, rnd);
    default: return broadleaf(h, r, level, rnd, kind === 'fruit');
  }
}

/** A trunk's radius at its foot by the tree's size (a lime 9 m high, 6 m across: about 15 cm). */
const trunkRadius = (h: number, r: number) => clamp(0.011 * h + 0.016 * r, 0.03, 0.6);

/** The cards a level takes: all at level 0, a quarter twice as large at 1, a few large at 2. */
function levelFill(level: number, count: number, size: number): { count: number; size: number } {
  if (level === 0) return { count, size };
  if (level === 1) return { count: Math.max(12, Math.round(count / 4)), size: size * 1.9 };
  return { count: Math.max(8, Math.round(count / 22)), size: size * 3.6 };
}

/** A broadleaf or fruit tree: trunk, limbs to the lobes of its crown, sub-branches, and the cards. */
function broadleaf(h: number, r: number, level: number, rnd: () => number, fruit: boolean) {
  const wood = new Builder(), leaves = new Builder();
  const cb = h * (fruit ? 0.24 + 0.06 * rnd() : 0.3 + 0.08 * rnd());
  const hc = (h - cb) / 2;
  const centre: V3 = [0, 0, cb + hc * (fruit ? 0.95 : 1)];
  const lean: V3 = [(rnd() - 0.5) * 0.08 * h, (rnd() - 0.5) * 0.08 * h, 0];
  const tr = trunkRadius(h, r) * (fruit ? 1.1 : 1);
  // The lobes: one at the centre, one over it, and 5–8 (a fruit tree 3–5, wide) round them.
  const lobes: Lobe[] = [
    { c: add(centre, [lean[0] * 0.5, lean[1] * 0.5, -hc * 0.05]), rx: r * (fruit ? 0.62 : 0.6), rz: hc * 0.72 },
    { c: add(centre, [lean[0] * 0.7, lean[1] * 0.7, hc * (fruit ? 0.32 : 0.42)]), rx: r * (fruit ? 0.5 : 0.48), rz: hc * 0.5 },
  ];
  const around = fruit ? 3 + Math.floor(rnd() * 3) : 5 + Math.floor(rnd() * 4);
  const turn0 = rnd() * Math.PI * 2;
  for (let k = 0; k < around; k++) {
    const a = turn0 + ((k + (rnd() - 0.5) * 0.5) / around) * Math.PI * 2;
    const rx = r * (fruit ? 0.42 + 0.12 * rnd() : 0.36 + 0.14 * rnd());
    const d = Math.min(r - rx * 0.9, r * (fruit ? 0.55 : 0.5) * (0.85 + 0.3 * rnd()));
    const rz = Math.min(hc * 0.7, rx * (fruit ? 0.75 : 0.95) * (0.85 + 0.3 * rnd()));
    const z = clamp(centre[2] + hc * (fruit ? 0.05 + 0.45 * (rnd() - 0.5) : (rnd() - 0.45) * 0.9), cb + rz * 0.85, h - rz);
    lobes.push({ c: [Math.cos(a) * d + lean[0] * 0.5, Math.sin(a) * d + lean[1] * 0.5, z], rx, rz });
  }
  // The trunk: from the ground (a flare at its foot) bending a little towards its lean, up into the crown.
  const top: V3 = add(lobes[1].c, [0, 0, -lobes[1].rz * 0.3]);
  const trunkTop = fruit ? add(lean, [0, 0, cb + hc * 0.15]) : top;
  const tn = level === 0 ? 8 : 4;
  const tpath = bezier([0, 0, 0], [lean[0] * 0.2, lean[1] * 0.2, trunkTop[2] * 0.5], trunkTop, tn);
  const tr0 = tr * 1.0;
  const tradii = tpath.map((_, k) => {
    const t = k / tn;
    return tr0 * (fruit ? 1 - 0.35 * t : 1 - 0.75 * Math.pow(t, 1.2)) * (k === 0 ? 1.45 : k === 1 && level === 0 ? 1.1 : 1);
  });
  tube(wood, tpath, tradii, level === 0 ? 9 : level === 1 ? 6 : 4);
  const trunkAt = (t: number): V3 => tpath[Math.round(clamp(t, 0, 1) * tn)];
  // The limbs: each from the trunk into a lobe round the centre, a little bent upwards; sub-branches to its lobe's edge.
  if (level < 2) {
    for (let k = 2; k < lobes.length; k++) {
      const lobe = lobes[k];
      const t0 = fruit ? 0.85 + 0.15 * rnd() : 0.35 + 0.5 * rnd();
      const from = trunkAt(t0);
      const to = add(lobe.c, [(lobe.c[0] - from[0]) * 0.25, (lobe.c[1] - from[1]) * 0.25, lobe.rz * 0.1]);
      const ctrl = add(lerp3(from, to, 0.5), [0, 0, -0.12 * len(sub(to, from))]);
      const n = level === 0 ? 5 : 3;
      const path = bezier(from, ctrl, to, n);
      const r0 = tr * (fruit ? 0.62 : 0.5) * (0.8 + 0.3 * rnd());
      tube(wood, path, taper(r0, r0 * 0.25, n), level === 0 ? 6 : 4);
      if (level > 0) continue;
      const subs = 2 + Math.floor(rnd() * 2);
      for (let s = 0; s < subs; s++) {
        const at = path[2 + Math.floor(rnd() * (n - 2))];
        const tip = add(lobe.c, mul(norm(add(onSphere(rnd), mul(norm(sub(lobe.c, from)), 0.6))), lobe.rx * 0.75));
        const sp = bezier(at, add(lerp3(at, tip, 0.5), [0, 0, 0.1 * lobe.rz]), tip, 2);
        tube(wood, sp, taper(r0 * 0.4, r0 * 0.12, 2), 4);
      }
    }
  }
  // The cards: about two and a half times the crown's surface over a card's, at least a few dozen.
  const shell = 4 * Math.PI * Math.pow(r * r * hc, 2 / 3);
  const size = clamp(0.22 * Math.sqrt(r * hc), 0.24, 1.1) * (fruit ? 0.85 : 1);
  const count = Math.round(clamp((5.5 * shell) / (size * size), 200, fruit ? 2400 : 3000));
  const lf = levelFill(level, count, size);
  const near = level === 0;
  fillLobes(leaves, lobes, {
    count: lf.count, size: lf.size,
    cell: fruit ? (near ? CELLS.fruit : CELLS.fruitFar) : (near ? CELLS.broadleaf : CELLS.broadleafFar),
    altCell: near ? (fruit ? CELLS.fruitB : CELLS.broadleafB) : undefined, altShare: 0.45,
    lean: 0.72, shell: 0.8,
  }, rnd, { zMin: cb + 0.05 * hc, zMax: h });
  return { wood: wood.build(), leaves: leaves.build() };
}

/** A fir or spruce: a straight trunk, whorls of drooping boughs, each laid with needle sprays. */
function fir(h: number, r: number, level: number, rnd: () => number) {
  const wood = new Builder(), leaves = new Builder();
  const tr = trunkRadius(h, r) * 0.9;
  const cb = h * (0.05 + 0.06 * rnd());
  const tn = level === 0 ? 6 : 2;
  const tpath = Array.from({ length: tn + 1 }, (_, k): V3 => [0, 0, (h * 0.97 * k) / tn]);
  tube(wood, tpath, tpath.map((_, k) => tr * (1 - 0.92 * (k / tn)) * (k === 0 ? 1.35 : 1)), level === 0 ? 8 : 5);
  // Whorls about every 2 % of the height (a spruce of 10 m: 22), fewer on the lighter copies.
  const dz = clamp(h / 32, 0.1, 0.9) * (level === 0 ? 1 : level === 1 ? 1.8 : 3.2);
  const size = clamp(0.13 * r + 0.02 * h, 0.14, 1.0) * (level === 0 ? 1 : level === 1 ? 1.8 : 3);
  const span = h - cb;
  const whole: Lobe = { c: [0, 0, cb + span * 0.4], rx: r, rz: span * 0.6 };
  for (let z = cb; z < h * 0.96; z += dz * (0.85 + 0.3 * rnd())) {
    const t = (z - cb) / span;
    // The cone, a little fuller than straight: shortest at the top.
    const reach = r * Math.pow(1 - t, 0.92) * (0.85 + 0.25 * rnd());
    if (reach < size * 0.3) break;
    const n = level === 2 ? 4 : 5 + Math.floor(rnd() * 3);
    const turn = rnd() * Math.PI * 2;
    for (let k = 0; k < n; k++) {
      const a = turn + ((k + (rnd() - 0.5) * 0.6) / n) * Math.PI * 2;
      const dir: V3 = [Math.cos(a), Math.sin(a), 0];
      const L = reach * (0.8 + 0.25 * rnd());
      // Lower boughs droop more, their tips turned up a little (a spruce's).
      const droop = L * (0.12 + 0.3 * (1 - t)) * (0.8 + 0.4 * rnd());
      const from: V3 = [0, 0, z];
      const tip = add(add(from, mul(dir, L)), [0, 0, -droop]);
      const ctrl = add(add(from, mul(dir, L * 0.55)), [0, 0, -droop * 0.15 + L * 0.05]);
      const path = bezier(from, ctrl, tip, level === 0 ? 3 : 1);
      if (level === 0 && t < 0.6 && k % 2 === 0) tube(wood, path, taper(tr * 0.22 * (1 - t), 0.006, path.length - 1), 3);
      // The sprays: along the bough, each flat (facing up, tilted with the droop), long along it, alternately turned out.
      const cards = Math.max(1, Math.round(L / (size * (level === 0 ? 0.42 : 0.6))));
      for (let c = 0; c < cards; c++) {
        const u = (c + 0.5) / cards;
        const q = 1 - u;
        const p = add(add(mul(from, q * q), mul(ctrl, 2 * u * q)), mul(tip, u * u));
        const tangent = norm(add(mul(sub(ctrl, from), 2 * q), mul(sub(tip, ctrl), 2 * u)));
        const sideTurn = (c % 2 ? 1 : -1) * (0.35 + 0.4 * rnd());
        const axis = norm(add(tangent, mul(cross([0, 0, 1], tangent), sideTurn)));
        const up = norm(add(cross(axis, norm(cross([0, 0, 1], axis))), mul(onSphere(rnd), 0.35)));
        const nrm: V3 = up[2] < 0 ? mul(up, -1) : up;
        const w = size * (0.75 + 0.35 * rnd()) * (1 - 0.35 * u);
        // A spray reaching the ground left out (the lowest boughs of a small tree).
        if (p[2] < w * 1.2) continue;
        const out = (pp: V3) => norm(add(mul(norm([pp[0], pp[1], 0]), 0.9), [0, 0, 0.45]));
        const shade = leafShade(depthIn(p, whole) * (0.5 + 0.5 * u), t, rnd);
        card(leaves, p, nrm, axis, w, w * 2, level === 0 ? CELLS.fir : CELLS.firFar, out, 0.55, shade);
        // A second spray over it, turned the other way and drooping: a bough's foliage is thick, not one layer.
        const axis2 = norm(add(tangent, mul(cross([0, 0, 1], tangent), -sideTurn * 1.2)));
        const p2 = add(p, [0, 0, -w * 0.18]);
        card(leaves, p2, norm(add(nrm, mul(onSphere(rnd), 0.5))), axis2, w * 0.9, w * 1.8, level === 0 ? CELLS.fir : CELLS.firFar, out, 0.55, mul(shade, 0.85));
      }
    }
  }
  // The leader: a few sprays standing up at the top.
  const tops = level === 2 ? 1 : 3;
  for (let k = 0; k < tops; k++) {
    const p: V3 = [0, 0, h * (0.93 + 0.02 * k)];
    const a = (k / tops) * Math.PI;
    card(leaves, p, [Math.cos(a), Math.sin(a), 0], [0, 0, 1], size * 0.7, size * 1.4, level === 0 ? CELLS.fir : CELLS.firFar, () => [0, 0, 1], 0.3, [1, 1, 1]);
  }
  return { wood: wood.build(), leaves: leaves.build() };
}

/** A pine: a leaning bare trunk, its bark orange high up, a few limbs ending in flat pads of needle tufts. */
function pine(h: number, r: number, level: number, rnd: () => number) {
  const wood = new Builder(), leaves = new Builder();
  const tr = trunkRadius(h, r) * 0.95;
  const cb = h * (0.52 + 0.1 * rnd());
  const lean: V3 = [(rnd() - 0.5) * 0.14 * h, (rnd() - 0.5) * 0.14 * h, 0];
  const tn = level === 0 ? 8 : 3;
  const tpath = bezier([0, 0, 0], [lean[0] * -0.3, lean[1] * -0.3, h * 0.45], [lean[0], lean[1], h * 0.9], tn);
  // The bark grey-brown below, orange in the crown.
  const bark = (t: number): V3 => lerp3([0.72, 0.7, 0.68], [1, 0.78, 0.6], smooth(0.5, 0.85, t));
  tube(wood, tpath, tpath.map((_, k) => tr * (1 - 0.8 * Math.pow(k / tn, 1.1)) * (k === 0 ? 1.3 : 1)), level === 0 ? 8 : 5, bark);
  const hc = (h - cb) / 2;
  const pads: Lobe[] = [];
  const top: V3 = [lean[0], lean[1], h - hc * 0.35];
  pads.push({ c: top, rx: r * 0.45, rz: hc * 0.38 });
  const n = 4 + Math.floor(rnd() * 4);
  const turn = rnd() * Math.PI * 2;
  for (let k = 0; k < n; k++) {
    const a = turn + ((k + (rnd() - 0.5) * 0.7) / n) * Math.PI * 2;
    const zt = cb + hc * 2 * (0.15 + 0.6 * rnd());
    const reach = r * (0.45 + 0.35 * rnd()) * (1 - 0.35 * (zt - cb) / (2 * hc));
    const rx = r * (0.24 + 0.14 * rnd());
    const c: V3 = [lean[0] * ((zt) / h) + Math.cos(a) * reach, lean[1] * (zt / h) + Math.sin(a) * reach, zt + hc * 0.12];
    pads.push({ c, rx, rz: rx * (0.45 + 0.2 * rnd()) });
    if (level < 2) {
      const tAt = clamp((zt - hc * 0.3) / (h * 0.9), 0, 1);
      const from = tpath[Math.round(tAt * tn)];
      const path = bezier(from, add(lerp3(from, c, 0.5), [0, 0, 0.15 * len(sub(c, from))]), add(c, [0, 0, -pads[pads.length - 1].rz * 0.4]), level === 0 ? 4 : 2);
      tube(wood, path, taper(tr * 0.38, tr * 0.08, level === 0 ? 4 : 2), level === 0 ? 5 : 3, () => [1, 0.78, 0.6]);
    }
  }
  const size = clamp(0.16 * r, 0.18, 0.9);
  const shell = pads.reduce((a, l) => a + 4 * Math.PI * Math.pow(l.rx * l.rx * l.rz, 2 / 3), 0);
  const count = Math.round(clamp((4.5 * shell) / (size * size), 120, 2000));
  const lf = levelFill(level, count, size);
  fillLobes(leaves, pads, { count: lf.count, size: lf.size, cell: level === 0 ? CELLS.pine : CELLS.pineFar, lean: 0.6, shell: 0.85 }, rnd, { zMin: cb, zMax: h });
  return { wood: wood.build(), leaves: leaves.build() };
}

/** A shrub: stems fanning out from the ground into a dome of lobes. */
function shrub(h: number, r: number, level: number, rnd: () => number) {
  const wood = new Builder(), leaves = new Builder();
  const lobes: Lobe[] = [{ c: [0, 0, h * 0.5], rx: r * 0.72, rz: h * 0.46 }];
  const n = 3 + Math.floor(rnd() * 3);
  const turn = rnd() * Math.PI * 2;
  for (let k = 0; k < n; k++) {
    const a = turn + ((k + (rnd() - 0.5) * 0.6) / n) * Math.PI * 2;
    const rx = r * (0.4 + 0.15 * rnd());
    const d = Math.min(r - rx, r * 0.45);
    const rz = Math.min(h * 0.42, rx * h / (2 * r) * 1.4);
    lobes.push({ c: [Math.cos(a) * d, Math.sin(a) * d, clamp(h * (0.35 + 0.3 * rnd()), rz, h - rz)], rx, rz });
  }
  if (level === 0) {
    const stems = 5 + Math.floor(rnd() * 4);
    for (let k = 0; k < stems; k++) {
      const l = lobes[k % lobes.length];
      const from: V3 = [(rnd() - 0.5) * r * 0.15, (rnd() - 0.5) * r * 0.15, 0];
      const to = add(l.c, [(rnd() - 0.5) * l.rx, (rnd() - 0.5) * l.rx, 0]);
      tube(wood, bezier(from, lerp3(from, to, 0.4), to, 3), taper(clamp(0.012 * h + 0.01, 0.008, 0.05), 0.005, 3), 3);
    }
  }
  const shell = 4 * Math.PI * Math.pow(r * r * h / 2, 2 / 3);
  const size = clamp(0.24 * Math.sqrt(r * h / 2), 0.12, 0.6);
  const count = Math.round(clamp((5.5 * shell) / (size * size), 100, 1500));
  const lf = levelFill(level, count, size);
  fillLobes(leaves, lobes, { count: lf.count, size: lf.size, cell: level === 0 ? CELLS.shrub : CELLS.shrubFar, lean: 0.7, shell: 0.8 }, rnd, { zMin: h * 0.02, zMax: h });
  return { wood: level === 0 ? wood.build() : null, leaves: leaves.build() };
}

/** A hedge plant: a thuja's dense column, or a boxwood's rounded bush, of small foliage. */
function hedge(h: number, r: number, level: number, rnd: () => number) {
  const wood = new Builder(), leaves = new Builder();
  const column = h > 3 * r;
  const lobes: Lobe[] = [];
  if (column) {
    // Stacked lobes narrowing to a point: a thuja.
    const n = Math.max(3, Math.round(h / (r * 1.1)));
    for (let k = 0; k < n; k++) {
      const t = (k + 0.5) / n;
      const rx = r * Math.max(0.18, Math.pow(1 - t, 0.55)) * (0.92 + 0.12 * rnd());
      lobes.push({ c: [(rnd() - 0.5) * r * 0.1, (rnd() - 0.5) * r * 0.1, h * t], rx, rz: (h / n) * 0.9 });
    }
  } else {
    lobes.push({ c: [0, 0, h * 0.5], rx: r * 0.9, rz: h * 0.5 });
    for (let k = 0; k < 3; k++) {
      const a = rnd() * Math.PI * 2;
      lobes.push({ c: [Math.cos(a) * r * 0.3, Math.sin(a) * r * 0.3, h * (0.45 + 0.15 * rnd())], rx: r * 0.62, rz: h * 0.42 });
    }
  }
  if (level === 0) tube(wood, [[0, 0, 0], [0, 0, h * 0.25]], [Math.min(0.06, r * 0.12), Math.min(0.04, r * 0.08)], 4);
  const shell = column ? 2 * Math.PI * r * 0.7 * h : 4 * Math.PI * Math.pow(r * r * h / 2, 2 / 3);
  const size = clamp(0.32 * r, 0.1, 0.38);
  const count = Math.round(clamp((5 * shell) / (size * size), 100, 1400));
  const lf = levelFill(level, count, size);
  fillLobes(leaves, lobes, {
    count: lf.count, size: lf.size, cell: level === 0 ? (column ? CELLS.thuja : CELLS.hedge) : CELLS.hedgeFar,
    lean: 0.78, shell: 0.88,
  }, rnd, { zMin: 0.02 * h, zMax: h });
  return { wood: level === 0 ? wood.build() : null, leaves: leaves.build() };
}

/**
 * A tuft of grass: tapered blades bending out from its middle (three segments, a point), each its own shade, on a
 * green base as round as the tuft (the coloured body's, so a lawn reads green between the blades and from afar).
 */
function grass(h: number, r: number, level: number, rnd: () => number) {
  const leaves = new Builder();
  const reach = r * 2.2;
  // The base: an octagon just over the ground, a little darker than the blades.
  if (level === 2) {
    const base: V3 = [0.8, 0.8, 0.8];
    const ring: number[] = [];
    const centre = leaves.vert([0, 0, 0.004], [0, 0, 1], 0.5, 0.5, base);
    for (let k = 0; k < 8; k++) {
      const a = (k / 8) * Math.PI * 2;
      ring.push(leaves.vert([Math.cos(a) * reach, Math.sin(a) * reach, 0.004], [0, 0, 1], 0.5, 0.5, base));
    }
    for (let k = 0; k < 8; k++) leaves.tri(centre, ring[k], ring[(k + 1) % 8]);
    return { wood: null, leaves: leaves.build() };
  }
  const blades = level === 0 ? 120 : 30;
  // A lawn's blades a little taller than it is mown to (they lean), so it reads as grass, not as the ground's colour.
  const tall = Math.max(0.07, h * 1.5);
  for (let k = 0; k < blades; k++) {
    const a = rnd() * Math.PI * 2, d = reach * Math.sqrt(rnd());
    const at: V3 = [Math.cos(a) * d, Math.sin(a) * d, 0];
    const bh = tall * (0.6 + 0.9 * rnd()) * (level === 0 ? 1 : 1.3);
    const w = clamp(tall * 0.09, 0.003, 0.012) * (level === 0 ? 1 : 2);
    const lean = 0.25 + 0.55 * rnd();
    const out: V3 = norm([Math.cos(a + (rnd() - 0.5)) + 0.01, Math.sin(a + (rnd() - 0.5)), 0]);
    const across = norm(cross([0, 0, 1], out));
    const g = 0.75 + 0.4 * rnd();
    const col: V3 = [g * (0.9 + 0.25 * rnd()), g, g * (0.75 + 0.2 * rnd())];
    const pts: V3[] = [];
    for (let s = 0; s <= 3; s++) {
      const t = s / 3;
      pts.push(add(at, add(mul(out, bh * lean * t * t), [0, 0, bh * t * (1 - 0.25 * lean * t)])));
    }
    const ids: number[] = [];
    for (let s = 0; s < 3; s++) {
      const t = s / 3;
      const half = w * (1 - 0.7 * t) / 2;
      // Its normal facing up and out, as a blade's broad side does.
      const n = norm(add([0, 0, 1], mul(out, -0.4)));
      const shade = lerp3(mul(col, 0.62), col, t);
      ids.push(leaves.vert(add(pts[s], mul(across, -half)), n, 0, t, shade), leaves.vert(add(pts[s], mul(across, half)), n, 1, t, shade));
    }
    const tip = leaves.vert(pts[3], norm(add([0, 0, 1], mul(out, -0.4))), 0.5, 1, col);
    for (let s = 0; s < 2; s++) { const [a0, a1, b0, b1] = [ids[2 * s], ids[2 * s + 1], ids[2 * s + 2], ids[2 * s + 3]]; leaves.tri(a0, a1, b1); leaves.tri(a0, b1, b0); }
    leaves.tri(ids[4], ids[5], tip);
  }
  return { wood: null, leaves: leaves.build() };
}

// ─── Levels of detail ───────────────────────────────────────────────────

/** A plant's size on screen in pixels (its height, or its width when wider), from which its level is chosen. */
export const LEVEL_PX: readonly number[] = [110, 26];
/** Grass by the size of its tuft on screen: blades from this many pixels across, a few from the second, else its base alone. */
export const GRASS_PX: readonly number[] = [9, 3];

/** The level a plant takes for its size on screen (pixels). */
export function levelOf(kind: PlantKind, px: number): number {
  const t = kind === 'ground' || ADDED.get(kind)?.small ? GRASS_PX : LEVEL_PX;
  return px >= t[0] ? 0 : px >= t[1] ? 1 : 2;
}

/** The plant's size that its level is chosen by: a tree's height or crown, a tuft's width. */
export const screenSize = (p: Pick<PlantInstance, 'h' | 'r' | 'species'>): number => (p.species.kind === 'ground' || ADDED.get(p.species.kind)?.small ? 2.7 * p.r : Math.max(p.h, 2 * p.r));

/** The triangles the live view gives its vegetation at most; past it the farthest plants step down a level. */
export const LIVE_TRIANGLES = 2_400_000;

/**
 * The live view's budget when a plant provider's prototypes are drawn (docs/plan-plant-providers.md S3), by profile: Mobile's
 * for a lighter computer, Game's Lapin's own. A provider's near level is far heavier than Lapin's (thousands of triangles where
 * Lapin's are hundreds), so the budget holds a large site to its nearest trees in detail and the rest on lighter levels.
 */
export const PROFILE_TRIANGLES: Readonly<Record<'mobile' | 'game', number>> = { mobile: 1_600_000, game: LIVE_TRIANGLES };

/**
 * A provider's plant's sizes on screen (pixels) at which it steps from its near level to its middle one, and from its middle
 * one to the far one (Lapin's cards unless it gave its own), by profile: Game's near level is heavier, so it is kept for
 * larger plants on screen.
 */
export const PROVIDER_PX: Readonly<Record<'mobile' | 'game', readonly number[]>> = { mobile: [110, 26], game: [180, 34] };

/**
 * Each plant's level: by its size on screen (`thresholds(i)`, a provider's plant's own, else its kind's), then, nearest first,
 * stepped down where the view's budget of triangles (`budget`) would be passed. `px[i]` is plant i's size on screen,
 * `cost(i, level)` its triangles at a level; a step that saves nothing (a provider's middle level that is its near one) is
 * passed over to the next.
 */
export function chooseLevels(px: ArrayLike<number>, kinds: ArrayLike<PlantKind>, cost: (i: number, level: number) => number, budget = LIVE_TRIANGLES, thresholds?: (i: number) => readonly number[] | null): Uint8Array {
  const n = px.length;
  const out = new Uint8Array(n);
  const order = Array.from({ length: n }, (_, i) => i).sort((a, b) => px[b] - px[a]);
  let used = 0;
  for (const i of order) {
    const t = thresholds?.(i);
    let level = t ? (px[i] >= t[0] ? 0 : px[i] >= t[1] ? 1 : 2) : levelOf(kinds[i], px[i]);
    while (level < LEVELS - 1 && used + cost(i, level) > budget) level++;
    out[i] = level;
    used += cost(i, level);
  }
  return out;
}
