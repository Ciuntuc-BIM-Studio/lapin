/**
 * A solid's edges, corners and lines across its faces moved in the 3D view (docs/plan-studio-move-edges.md S3, decisions
 * 4427–4438): the rules of the live preview. On the pick the 3D view asks `studio.subStar` once (the corners picked and every face
 * touching them); while the pointer moves, the faces are moved and folded here, as the kernel's SubMove does (Lapin.Geometry), so
 * the preview needs no engine per frame: a face that stays flat stays one face, one that cannot is folded minimally (the ear at a
 * single corner, a fan along a run, the other diagonal with `fold: "other"`), never warped. What would break the solid that the
 * star alone tells (a corner on another, a face closing up, turning over or crossing itself) is refused here; the crossings with
 * the rest of the body are the engine's dry run (§7), asked at most every 150 ms. The inference *In the plane of* a neighbouring
 * face keeps that face flat on purpose.
 */

export type V3 = [number, number, number];

export interface StarFace { outline: number[][]; holes: number[][][]; normal: number[]; curved: boolean; side: string }
export interface StarPlane { point: number[]; normal: number[]; side: string }
/** What `studio.subStar` answers. */
export interface Star { id: string; vertices: number[][]; faces: StarFace[]; planes: StarPlane[]; refused?: string | null }

export type Fold = 'auto' | 'other';

/** A face of the preview: its outline after the move, whether it was folded, and the fold lines drawn across it. */
export interface PreviewFace { loop: V3[]; holes: V3[][]; folded: boolean }
export interface Preview { faces: PreviewFace[]; folds: [V3, V3][]; folded: number; refused: string | null }

/** The kernel's tolerances (Lapin.Geometry/Tolerance.cs): a distance, how far a corner may lie off its face's plane. */
const DISTANCE = 1e-6;
const PLANAR = 1e-5;
/** How near a point must be to a corner of the star to be taken for it (the engine's SubReach). */
const REACH = 1e-3;

const sub = (a: V3, b: V3): V3 => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const add = (a: V3, b: V3): V3 => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
const mul = (a: V3, k: number): V3 => [a[0] * k, a[1] * k, a[2] * k];
const dot = (a: V3, b: V3) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a: V3, b: V3): V3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = (a: V3) => Math.hypot(a[0], a[1], a[2]);
const unit = (a: V3): V3 => { const l = len(a); return l > 0 ? mul(a, 1 / l) : [0, 0, 0]; };
const v3 = (p: number[]): V3 => [p[0] ?? 0, p[1] ?? 0, p[2] ?? 0];
const near = (a: V3, b: V3, r: number) => { const d = sub(a, b); return dot(d, d) <= r * r; };

/** A loop's Newell normal (its length twice the loop's area). */
export function newell(pts: readonly V3[]): V3 {
  let x = 0, y = 0, z = 0;
  for (let i = 0; i < pts.length; i++) {
    const a = pts[i]!, b = pts[(i + 1) % pts.length]!;
    x += (a[1] - b[1]) * (a[2] + b[2]); y += (a[2] - b[2]) * (a[0] + b[0]); z += (a[0] - b[0]) * (a[1] + b[1]);
  }
  return [x, y, z];
}

/** Two axes of a plane square to `n`. */
function basis(n: V3): [V3, V3] {
  const a: V3 = Math.abs(n[0]) < 0.9 ? [1, 0, 0] : [0, 1, 0];
  const u = unit(cross(a, n));
  return [u, cross(n, u)];
}

type P2 = [number, number];
const area2 = (q: readonly P2[]) => { let s = 0; for (let i = 0; i < q.length; i++) { const a = q[i]!, b = q[(i + 1) % q.length]!; s += a[0] * b[1] - b[0] * a[1]; } return s / 2; };

function segmentsMeet(a: P2, b: P2, c: P2, d: P2): boolean {
  const o = (p: P2, q: P2, r: P2) => (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0]);
  const d1 = o(c, d, a), d2 = o(c, d, b), d3 = o(a, b, c), d4 = o(a, b, d);
  const e = 1e-12;
  if (((d1 > e && d2 < -e) || (d1 < -e && d2 > e)) && ((d3 > e && d4 < -e) || (d3 < -e && d4 > e))) return true;
  const on = (p: P2, q: P2, r: P2) => Math.min(p[0], q[0]) - e <= r[0] && r[0] <= Math.max(p[0], q[0]) + e && Math.min(p[1], q[1]) - e <= r[1] && r[1] <= Math.max(p[1], q[1]) + e;
  return (Math.abs(d1) <= e && on(c, d, a)) || (Math.abs(d2) <= e && on(c, d, b)) || (Math.abs(d3) <= e && on(a, b, c)) || (Math.abs(d4) <= e && on(a, b, d));
}

/** Whether a loop, seen in its plane, is a simple polygon. */
function simple(p: readonly V3[], loop: readonly number[], n: V3): boolean {
  const [u, v] = basis(n);
  const q = loop.map((i): P2 => [dot(p[i]!, u), dot(p[i]!, v)]);
  const c = q.length;
  for (let i = 0; i < c; i++)
    for (let j = i + 1; j < c; j++) {
      if (j === i + 1 || (i === 0 && j === c - 1)) continue;
      if (segmentsMeet(q[i]!, q[(i + 1) % c]!, q[j]!, q[(j + 1) % c]!)) return false;
    }
  return true;
}

function flatOn(p: readonly V3[], ids: readonly number[], n: V3): boolean {
  const o = p[ids[0]!]!;
  return ids.every((i) => Math.abs(dot(sub(p[i]!, o), n)) <= PLANAR);
}
function flat(p: readonly V3[], loop: readonly number[]): boolean {
  const n = newell(loop.map((i) => p[i]!));
  if (len(n) < 1e-12) return false;
  return flatOn(p, loop, unit(n));
}

/** Triangles from `centre` to each side of the chain `rest`, merged while they stay in one plane (the kernel's Fan). */
function fan(centre: number, rest: number[], now: readonly V3[]): number[][] {
  const o: number[][] = [];
  let cur = [centre, rest[0]!, rest[1]!];
  for (let k = 2; k < rest.length; k++) {
    const next = [...cur, rest[k]!];
    if (flat(now, next)) cur = next;
    else { o.push(cur); cur = [centre, rest[k - 1]!, rest[k]!]; }
  }
  o.push(cur);
  return o;
}

/** The flat pieces a face that cannot stay flat is folded into (the kernel's Pieces), or null when no fold tiles it. */
function pieces(loop: number[], moved: Set<number>, old: readonly V3[], now: readonly V3[], normal: V3, fold: Fold): number[][] | null {
  const n = loop.length;
  const [u, v] = basis(normal);
  const area = (l: readonly number[]) => area2(l.map((i): P2 => [dot(old[i]!, u), dot(old[i]!, v)]));
  const whole = area(loop);
  const tiles = (ps: number[][]) => {
    let sum = 0;
    for (const p of ps) {
      if (p.length < 3) return false;
      const a = area(p);
      if (!(a > 1e-12 * Math.max(1, whole))) return false;
      sum += a;
      if (!flat(now, p)) return false;
    }
    return Math.abs(sum - whole) <= 1e-9 * Math.max(1, whole);
  };
  const fanAll = (at: number) => { const rest: number[] = []; for (let k = 1; k < n; k++) rest.push(loop[(at + k) % n]!); return fan(loop[at]!, rest, now); };
  const start = loop.findIndex((i) => !moved.has(i));
  const runs: number[][] = [];
  const remainder: number[] = [];
  for (let k = 0; k < n; k++) {
    const i = loop[(start + k) % n]!;
    if (!moved.has(i)) { remainder.push(i); continue; }
    const prev = loop[(start + k - 1 + n) % n]!, next = loop[(start + k + 1) % n]!;
    if (!runs.length || !moved.has(prev)) runs.push([prev]);
    runs[runs.length - 1]!.push(i);
    if (!moved.has(next)) runs[runs.length - 1]!.push(next);
  }
  for (const run of runs) if (run.length > 2 && run[0] === run[run.length - 1]) run.pop();
  const single = runs.length === 1 && runs[0]!.length === 3;
  const mAt = single ? loop.indexOf(runs[0]![1]!) : -1;
  if (fold === 'other' && single) { const f = fanAll(mAt); return tiles(f) ? f : null; }
  const out: number[][] = [];
  if (remainder.length >= 3) out.push(remainder);
  for (const run of runs) {
    if (flat(now, run)) { out.push(run); continue; }
    out.push(...(fold === 'auto' ? fan(run[0]!, run.slice(1), now) : fan(run[run.length - 1]!, run.slice(0, -1), now)));
  }
  if (tiles(out) && (remainder.length < 3 || simple(old, remainder, normal))) return out;
  if (single) { const f = fanAll(mAt); if (tiles(f)) return f; }
  return null;
}

interface WFace { outer: number[]; holes: number[][]; normal: V3 }

/** The star as one pool of corners and faces by index (corners at one place welded). */
function pool(star: Star): { pts: V3[]; faces: WFace[] } {
  const pts: V3[] = [];
  const at = (p: number[]) => {
    const q = v3(p);
    for (let i = 0; i < pts.length; i++) if (near(pts[i]!, q, 1e-7)) return i;
    pts.push(q);
    return pts.length - 1;
  };
  const faces = star.faces.map((f) => ({ outer: f.outline.map(at), holes: f.holes.map((h) => h.map(at)), normal: unit(v3(f.normal)) }));
  return { pts, faces };
}

/** Where a point lies on a loop: at a corner, or on an edge (its two corners), or nowhere. */
function onLoop(pts: readonly V3[], loop: readonly number[], p: V3): { a: number; b: number } | null {
  for (const i of loop) if (near(pts[i]!, p, REACH)) return { a: i, b: -1 };
  for (let k = 0; k < loop.length; k++) {
    const a = pts[loop[k]!]!, b = pts[loop[(k + 1) % loop.length]!]!;
    const d = sub(b, a);
    const t = dot(sub(p, a), d) / dot(d, d);
    if (t <= 0 || t >= 1) continue;
    if (len(sub(add(a, mul(d, t)), p)) <= REACH) return { a: loop[k]!, b: loop[(k + 1) % loop.length]! };
  }
  return null;
}

/** A line's end as a corner: the loop's own, or one made on an edge, in every loop of the star using that edge. */
function cornerAt(pts: V3[], faces: WFace[], at: { a: number; b: number }, p: V3): number {
  if (at.b < 0) return at.a;
  const a = pts[at.a]!, d = sub(pts[at.b]!, a);
  const w = pts.length;
  pts.push(add(a, mul(d, dot(sub(p, a), d) / dot(d, d))));
  for (const f of faces)
    for (const l of [f.outer, ...f.holes])
      for (let k = 0; k < l.length; k++) {
        const x = l[k]!, y = l[(k + 1) % l.length]!;
        if ((x === at.a && y === at.b) || (x === at.b && y === at.a)) { l.splice(k + 1, 0, w); break; }
      }
  return w;
}

/** Whether a point lies inside a face's outline (not in a hole), seen in its plane. */
function insideFace(pts: readonly V3[], f: WFace, p: V3): boolean {
  const [u, v] = basis(f.normal);
  const at = (q: V3): P2 => [dot(q, u), dot(q, v)];
  const q = at(p);
  const holds = (loop: readonly number[]) => {
    let inside = false;
    for (let i = 0, j = loop.length - 1; i < loop.length; j = i++) {
      const a = at(pts[loop[i]!]!), b = at(pts[loop[j]!]!);
      if ((a[1] > q[1]) !== (b[1] > q[1]) && q[0] < ((b[0] - a[0]) * (q[1] - a[1])) / (b[1] - a[1]) + a[0]) inside = !inside;
    }
    return inside;
  };
  return holds(f.outer) && !f.holes.some(holds);
}

const onPlane = (pts: readonly V3[], f: WFace, p: V3) => Math.abs(dot(sub(p, pts[f.outer[0]!]!), f.normal)) <= REACH;

/** A line across a face (its points on the face, its ends on its edges) imprinted: the face split in two along it. Null: it is not. */
function imprint(pts: V3[], faces: WFace[], chain: V3[]): number[] | null {
  if (chain.length < 2) return null;
  for (let fi = 0; fi < faces.length; fi++) {
    const f = faces[fi]!;
    if (chain.some((p) => !onPlane(pts, f, p))) continue;
    const a = onLoop(pts, f.outer, chain[0]!), b0 = onLoop(pts, f.outer, chain[chain.length - 1]!);
    // The face that holds the line: both its ends on its edge, its first side's middle inside it.
    if (!a || !b0 || !insideFace(pts, f, mul(add(chain[0]!, chain[1]!), 0.5))) continue;
    const ia = cornerAt(pts, faces, a, chain[0]!);
    const b = onLoop(pts, f.outer, chain[chain.length - 1]!);
    if (!b) return null;
    const ib = cornerAt(pts, faces, b, chain[chain.length - 1]!);
    if (ia === ib) return null;
    const inner: number[] = [];
    for (let k = 1; k + 1 < chain.length; k++) { inner.push(pts.length); pts.push(chain[k]!); }
    const loop = f.outer, n = loop.length;
    const pa = loop.indexOf(ia), pb = loop.indexOf(ib);
    if (!inner.length && ((pa + 1) % n === pb || (pb + 1) % n === pa)) return null;
    const one: number[] = [];
    for (let k = pa; ; k = (k + 1) % n) { one.push(loop[k]!); if (k === pb) break; }
    for (let k = inner.length - 1; k >= 0; k--) one.push(inner[k]!);
    const two: number[] = [];
    for (let k = pb; ; k = (k + 1) % n) { two.push(loop[k]!); if (k === pa) break; }
    two.push(...inner);
    faces.splice(fi, 1, { outer: one, holes: [], normal: f.normal }, { outer: two, holes: f.holes, normal: f.normal });
    return [ia, ...inner, ib];
  }
  return null;
}

/**
 * Lines imprinted together (the kernel's Imprint, S4): lines meeting inside a face (a ridge and its hips drawn one by one) are taken
 * as the paths they make from edge to edge, each path then edges of the face for the next. False: some line reaches no edge.
 */
function imprintAll(pts: V3[], faces: WFace[], chains: readonly V3[][]): boolean {
  const nodes: V3[] = [];
  const node = (p: V3) => { const i = nodes.findIndex((q) => near(q, p, REACH)); if (i >= 0) return i; nodes.push(p); return nodes.length - 1; };
  const sides: [number, number][] = [];
  for (const chain of chains)
    for (let k = 0; k + 1 < chain.length; k++) {
      const a = node(chain[k]!), b = node(chain[k + 1]!);
      if (a !== b && !sides.some(([x, y]) => (x === a && y === b) || (x === b && y === a))) sides.push([a, b]);
    }
  const edge = nodes.map((p) => faces.some((f) => onPlane(pts, f, p) && !!onLoop(pts, f.outer, p)));
  const used = sides.map(() => false);
  const pathFrom = (start: number): number[] | null => {
    const path = [start], taken: number[] = [];
    const walk = (at: number): boolean => {
      for (let i = 0; i < sides.length; i++) {
        if (used[i] || taken.includes(i)) continue;
        const [x, y] = sides[i]!;
        const next = x === at ? y : y === at ? x : -1;
        if (next < 0 || path.includes(next)) continue;
        path.push(next); taken.push(i);
        if (edge[next] || walk(next)) return true;
        path.pop(); taken.pop();
      }
      return false;
    };
    if (!walk(start)) return null;
    for (const i of taken) used[i] = true;
    return path;
  };
  while (used.some((u) => !u)) {
    let path: number[] | null = null;
    for (let s = 0; s < nodes.length && !path; s++) if (edge[s]) path = pathFrom(s);
    if (!path || !imprint(pts, faces, path.map((i) => nodes[i]!))) return false;
    for (const i of path) edge[i] = true;
  }
  return true;
}

/** Lines the move imprints besides those it moves (S4): `cuts`, the lines met at a ridge's end picked (only the corners picked move); `loops`, closed loops inside a face raised as plateaus. */
export interface PreviewExtra { cuts?: readonly number[][][]; loops?: readonly number[][][] }

/**
 * The faces of the star after `corners` (and the lines `lines`, imprinted first) are moved by `by`: each face flat, folded or the
 * reason the move is refused, in the kernel's words (Lapin.Geometry/SubMove.cs). The faces not touched are left out.
 */
export function previewMove(star: Star, corners: readonly number[][], by: V3, fold: Fold = 'auto', lines: readonly number[][][] = [], extra: PreviewExtra = {}): Preview {
  const { pts, faces } = pool(star);
  const none: Preview = { faces: [], folds: [], folded: 0, refused: null };
  const moved = new Set<number>();
  if ((lines.length || extra.cuts?.length) && !imprintAll(pts, faces, [...lines, ...(extra.cuts ?? [])].map((c) => c.map(v3))))
    return { ...none, refused: 'The line does not reach the face\'s edges at both ends: draw it from edge to edge.' };
  for (const c of [...corners, ...lines.flat()]) {
    const q = v3(c);
    const i = pts.findIndex((p) => near(p, q, REACH));
    if (i >= 0) moved.add(i);
  }
  const loops = extra.loops ?? [];
  if ((!moved.size && !loops.length) || len(by) < DISTANCE) return none;
  if (!moved.size) return raised(pts, faces, loops, by, { faces: [], folds: [], folded: 0, refused: null });
  const now = pts.map((p, i) => (moved.has(i) ? add(p, by) : p));
  // Refused: the faces touched drawn where the move takes them, unfolded, for the red preview.
  const refuse = (why: string): Preview => ({
    faces: faces.filter((f) => [f.outer, ...f.holes].some((l) => l.some((i) => moved.has(i))))
      .map((f) => ({ loop: f.outer.map((i) => now[i]!), holes: f.holes.map((h) => h.map((i) => now[i]!)), folded: false })),
    folds: [], folded: 0, refused: why,
  });
  for (const i of moved)
    for (let j = 0; j < now.length; j++)
      if (j !== i && near(now[i]!, now[j]!, DISTANCE)) return refuse('The move would bring a corner onto another corner: move it less, or elsewhere.');
  const out: PreviewFace[] = [];
  const folds: [V3, V3][] = [];
  let folded = 0;
  for (const f of faces) {
    const loops = [f.outer, ...f.holes];
    if (!loops.some((l) => l.some((i) => moved.has(i)))) continue;
    const raw = newell(f.outer.map((i) => now[i]!));
    if (len(raw) < 1e-10) return refuse('The move would close a face up: move it less.');
    const n = unit(raw);
    if (flatOn(now, loops.flat(), n)) {
      if (dot(n, f.normal) <= 0) return refuse('The move would turn a face over: move it less.');
      if (loops.some((l) => !simple(now, l, n))) return refuse('The move would make a face cross itself: move it less.');
      out.push({ loop: f.outer.map((i) => now[i]!), holes: f.holes.map((h) => h.map((i) => now[i]!)), folded: false });
      continue;
    }
    if (f.holes.length) return refuse('A face with a hole in it would have to fold, which is not done yet: move the corners within its plane, or split it with a line first.');
    const ps = pieces(f.outer, moved, pts, now, f.normal, fold);
    if (!ps) return refuse('A face would fold over itself: move it less, or split it with a line first.');
    const edges = new Set<string>();
    for (let k = 0; k < f.outer.length; k++) { const a = f.outer[k]!, b = f.outer[(k + 1) % f.outer.length]!; edges.add(`${a}|${b}`); edges.add(`${b}|${a}`); }
    const drawn = new Set<string>();
    for (const p of ps) {
      const pn = newell(p.map((i) => now[i]!));
      if (len(pn) < 1e-10) return refuse('The move would close a face up: move it less.');
      if (dot(pn, f.normal) <= 0) return refuse('The move would turn a face over: move it less.');
      out.push({ loop: p.map((i) => now[i]!), holes: [], folded: true });
      // Its sides that are no side of the face: the fold lines, each drawn once.
      for (let k = 0; k < p.length; k++) {
        const a = p[k]!, b = p[(k + 1) % p.length]!;
        if (edges.has(`${a}|${b}`) || drawn.has(`${a}|${b}`)) continue;
        drawn.add(`${a}|${b}`); drawn.add(`${b}|${a}`);
        folds.push([now[a]!, now[b]!]);
      }
    }
    folded++;
  }
  const done: Preview = { faces: out, folds, folded, refused: null };
  return loops.length ? raised(pts, faces, loops, by, done) : done;
}

/**
 * Closed loops inside faces raised by `by` (the kernel's Raise, S4): the loop moved is a face of its own, each of its sides a flat
 * side down to the face it was drawn on (a plateau standing on it; sunk, a pocket). Refused for a loop inside no face of the star.
 */
function raised(pts: readonly V3[], faces: readonly WFace[], loops: readonly number[][][], by: V3, done: Preview): Preview {
  const out = [...done.faces];
  for (const given of loops) {
    const loop = given.map(v3);
    if (loop.length > 1 && near(loop[0]!, loop[loop.length - 1]!, REACH)) loop.pop();
    const host = faces.find((f) => loop.every((p) => onPlane(pts, f, p) && insideFace(pts, f, p) && !onLoop(pts, f.outer, p)));
    if (loop.length < 3 || !host) return { faces: [], folds: [], folded: 0, refused: 'The loop does not lie inside a face of the solid: draw it within one, clear of its edges.' };
    if (dot(newell(loop), host.normal) < 0) loop.reverse();
    const top = loop.map((p) => add(p, by));
    out.push({ loop: top, holes: [], folded: false });
    for (let k = 0; k < loop.length; k++) {
      const j = (k + 1) % loop.length;
      out.push({ loop: [loop[k]!, loop[j]!, top[j]!, top[k]!], holes: [], folded: false });
    }
  }
  return { ...done, faces: out };
}

/** A point on the screen. */
export interface Px { x: number; y: number }

/** The inference *In the plane of* a face: the planes kept flat, their names, and where the moved corner goes. */
export interface PlaneSnap { point: V3; sides: string[]; normals: V3[] }

/**
 * *In the plane of* a neighbouring face (§2): where the moved point `target` is brought so that the face's plane through the corner
 * keeps it, when that is within `reach` pixels of the pointer's own target on the screen; two such planes at once: the line where
 * they meet (an edge's way between its two neighbours). `planes` are the faces at the corner; one the move already lies in is no
 * inference. Null when none is near, or an axis is held (the axis rules).
 */
export function planeSnap(base: V3, target: V3, planes: readonly StarPlane[], project: (p: V3) => Px | null, reach = 10): PlaneSnap | null {
  const d = sub(target, base);
  if (len(d) < 1e-9) return null;
  const at = project(target);
  if (!at) return null;
  const close: { n: V3; side: string; off: number; point: V3 }[] = [];
  for (const pl of planes) {
    const n = unit(v3(pl.normal));
    const off = dot(d, n);
    // Through the corner (a plane of a face meeting there), not one far off.
    if (Math.abs(dot(sub(base, v3(pl.point)), n)) > 1e-4) continue;
    if (Math.abs(off) < 1e-9) continue;
    const point = sub(target, mul(n, off));
    const s = project(point);
    if (!s || Math.hypot(s.x - at.x, s.y - at.y) > reach) continue;
    if (close.some((c) => Math.abs(Math.abs(dot(c.n, n)) - 1) < 1e-9)) continue;
    close.push({ n, side: pl.side, off: Math.abs(off), point });
  }
  if (!close.length) return null;
  close.sort((a, b) => a.off - b.off);
  if (close.length >= 2) {
    const way = cross(close[0]!.n, close[1]!.n);
    if (len(way) > 1e-6) {
      const w = unit(way);
      const point = add(base, mul(w, dot(d, w)));
      const s = project(point);
      if (s && Math.hypot(s.x - at.x, s.y - at.y) <= reach) return { point, sides: [close[0]!.side, close[1]!.side], normals: [close[0]!.n, close[1]!.n] };
    }
  }
  return { point: close[0]!.point, sides: [close[0]!.side], normals: [close[0]!.n] };
}

/**
 * *In the plane of* a neighbouring face under the cursor: the plane through the corner of a face meeting there that the cursor's ray
 * meets most face-on, when it is more face-on than the level through the corner (the drag's own plane), so a corner is dragged up or
 * down a side as on it, the side kept flat. Null: the level is the better plane (or none is met in front of the camera).
 */
export function planeUnderCursor(base: V3, ray: { origin: V3; dir: V3 }, planes: readonly StarPlane[]): { point: V3; normal: V3 } | null {
  const dir = unit(ray.dir);
  let best: { point: V3; normal: V3; facing: number } | null = null;
  for (const pl of planes) {
    const n = unit(v3(pl.normal));
    if (Math.abs(dot(sub(base, v3(pl.point)), n)) > 1e-4) continue;
    const facing = Math.abs(dot(dir, n));
    // The level's own plane (a top or a bottom face) is the drag's already.
    if (Math.abs(n[2]) > 1 - 1e-9 || facing < 0.2) continue;
    const t = dot(sub(base, ray.origin), n) / dot(dir, n);
    if (!(t > 0)) continue;
    if (!best || facing > best.facing) best = { point: add(ray.origin, mul(dir, t)), normal: n, facing };
  }
  return best && best.facing > Math.abs(dir[2]) ? { point: best.point, normal: best.normal } : null;
}

/** Whether a face of the preview lies in one of the planes the inference keeps (drawn lit, so the user sees which face stays flat). */
export function keptFlat(face: PreviewFace, normals: readonly V3[]): boolean {
  const n = unit(newell(face.loop));
  return normals.some((m) => dot(n, m) > 1 - 1e-9);
}

/** What a line picked will do when moved by `by`: slide on its face (within the face's plane) or rise as an edge of the solid. */
export function lineMoves(normal: number[], by: V3): 'slide' | 'edge' {
  return Math.abs(dot(unit(v3(normal)), by)) < 1e-6 ? 'slide' : 'edge';
}

/** The picks `studio.moveSub` and `studio.subStar` take, from what the 3D view picked. */
export type MovePick = { kind: 'vertex'; point: number[]; draftId?: string } | { kind: 'edge'; a: number[]; b: number[] } | { kind: 'line'; draftId: string }
  /** A flat face by a point on it and its normal: its outline and holes move whole (decision 5314). */
  | { kind: 'face'; point: number[]; normal: number[] };

/** The engine's words for a fold: auto (default) or the other diagonal. */
export const foldArg = (fold: Fold): Record<string, unknown> => (fold === 'other' ? { fold: 'other' } : {});

/** A vector rounded to the micron, as the engine is sent it. */
export const r6 = (v: V3): V3 => v.map((x) => Math.round(x * 1e6) / 1e6) as V3;

/** The arguments of a move (or its dry run). */
export function moveArgs(id: string, picks: readonly MovePick[], by: V3, fold: Fold, dry = false): Record<string, unknown> {
  return { id, picks: [...picks], by: r6(by), ...foldArg(fold), ...(dry ? { dryRun: true } : {}) };
}

/** The middle of the points a sub-selection moves: the gizmo's pivot. */
export function subPivot(points: readonly number[][]): { x: number; y: number; z: number } | null {
  if (!points.length) return null;
  const s = points.reduce((a, p) => [a[0]! + p[0]!, a[1]! + p[1]!, a[2]! + p[2]!], [0, 0, 0]);
  return { x: s[0]! / points.length, y: s[1]! / points.length, z: s[2]! / points.length };
}
