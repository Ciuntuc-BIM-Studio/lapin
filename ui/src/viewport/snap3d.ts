/**
 * The 3D view's snapping core (docs/plan-3d-modelling.md): what the cursor's
 * ray infers among the bodies drawn, in SketchUp's order. Shared by the 3D
 * move (stage A), the placing tools in 3D (stage B) and the grips (stage C);
 * the sketch's inference (sketch/inference.ts) is its counterpart on a plane.
 *
 * 1. An endpoint, then a midpoint, of the edges near the cursor on the screen
 *    (what lies behind the face under the cursor is not taken);
 * 2. a point on an edge (the edge's point nearest the ray);
 * 3. from a base point, the model's red, green and blue axes through it; a
 *    locked axis holds the point on its line, and an endpoint hovered then is
 *    brought onto the line ("from point");
 * 4. on the face under the cursor, else on the active level.
 */

import type { Vec3 } from './camera';

/** How far from the cursor, in screen pixels, a 3D overlay's snap and inference reach. */
export const SNAP_REACH_PX = 10;

export interface Pt { x: number; y: number }
export interface Seg3 { a: Vec3; b: Vec3 }
/** A ray: its origin and unit direction. */
export interface Ray3 { origin: Vec3; dir: Vec3 }
export type Axis3 = 'red' | 'green' | 'blue';
export type Snap3Kind = 'Endpoint' | 'Midpoint' | 'Intersection' | 'Extension' | 'On edge' | 'On guide' | 'On face' | 'On level' | 'On red axis' | 'On green axis' | 'On blue axis' | 'In the plane of' | 'Named point';
/** A held axis from the base (→ red, ← green, ↑ blue, or Shift on the one inferred). */
export type Lock3 = { axis: Axis3 } | null;

export const AXIS_DIR: Record<Axis3, Vec3> = { red: { x: 1, y: 0, z: 0 }, green: { x: 0, y: 1, z: 0 }, blue: { x: 0, y: 0, z: 1 } };
const AXIS_KIND: Record<Axis3, Snap3Kind> = { red: 'On red axis', green: 'On green axis', blue: 'On blue axis' };

export interface Snap3Input {
  /** The cursor on the screen (px), and its ray into the model. */
  cursor: Pt;
  ray: Ray3;
  /** A model point on the screen (px); null behind the camera. */
  project: (p: Vec3) => Pt | null;
  /** The edges near the cursor (the bodies' sharp edges). */
  segs: readonly Seg3[];
  /** Points to snap to besides the edges' ends. */
  points?: readonly Vec3[];
  /**
   * Where reference lines cross (the grid's axes, the tape measure's guide lines) each other or the bodies' edges: taken
   * after the midpoints, as Intersection (forum topic 362, decision 1081).
   */
  crossings?: readonly Vec3[];
  /**
   * The Extension snap's acquired continuations (issue #189, decision 1133): an edge's end rested on, and the way on past it; the
   * point on one nearest the cursor's ray is taken after the intersections, before the edges.
   */
  extensions?: readonly { from: Vec3; dir: Vec3 }[];
  /** Guide lines (the tape measure's): a point on one is taken as On guide, after the bodies' edges. */
  guides?: readonly Seg3[];
  /** Where the ray meets the body under the cursor; null over empty space. */
  face: Vec3 | null;
  /** Where the ray meets the active level; null when it runs away from it. */
  level: Vec3 | null;
  /** The point the move or the line goes from: the axes are inferred through it. */
  base?: Vec3 | null;
  lock?: Lock3;
  /** The axes inferred from the base (default all three; a plan tool's point only red and green). */
  axes?: readonly Axis3[];
  /** The reach on the screen, px (default 10). */
  tol?: number;
}

export interface Snapped3 {
  point: Vec3;
  kind: Snap3Kind;
  /** The axis it lies on from the base. */
  color?: Axis3;
  /** The guide drawn from the base along the axis (or, `extension`, from an acquired end along its continuation). */
  guide?: { from: Vec3; to: Vec3; color: Axis3 | 'extension' };
  /** A point hovered with an axis held: what the point was brought from onto the axis. */
  from?: Vec3;
  /** The edge it lies on. */
  seg?: Seg3;
  /** A tool's priority point (an MEP port, forum topic 451): the name its marker shows in place of the kind. */
  label?: string;
}

const sub = (a: Vec3, b: Vec3): Vec3 => ({ x: a.x - b.x, y: a.y - b.y, z: a.z - b.z });
const add = (a: Vec3, b: Vec3, k = 1): Vec3 => ({ x: a.x + b.x * k, y: a.y + b.y * k, z: a.z + b.z * k });
const dot = (a: Vec3, b: Vec3) => a.x * b.x + a.y * b.y + a.z * b.z;
const mid = (s: Seg3): Vec3 => ({ x: (s.a.x + s.b.x) / 2, y: (s.a.y + s.b.y) / 2, z: (s.a.z + s.b.z) / 2 });
const px = (a: Pt, b: Pt) => Math.hypot(a.x - b.x, a.y - b.y);

/** How far along the ray a point lies (its depth from the camera). */
export const depthOf = (ray: Ray3, p: Vec3) => dot(sub(p, ray.origin), ray.dir);

/** The point of the line through `at` along `dir` nearest the ray (its parameter along the line); null when they run together. */
export function lineNearRay(at: Vec3, dir: Vec3, ray: Ray3): number | null {
  const w = sub(at, ray.origin);
  const a = dot(dir, dir), b = dot(dir, ray.dir), c = dot(ray.dir, ray.dir), d = dot(dir, w), e = dot(ray.dir, w);
  const den = a * c - b * b;
  if (Math.abs(den) < 1e-12 * a * c) return null;
  return (b * e - c * d) / den;
}

/** The point of a segment nearest the ray. */
export function segNearRay(s: Seg3, ray: Ray3): Vec3 {
  const d = sub(s.b, s.a);
  if (dot(d, d) < 1e-18) return s.a;
  const t = lineNearRay(s.a, d, ray);
  return t == null ? s.a : add(s.a, d, Math.max(0, Math.min(1, t)));
}

/** The point of the line through `at` along the unit `dir` nearest `p`. */
export const onLine = (at: Vec3, dir: Vec3, p: Vec3): Vec3 => add(at, dir, dot(sub(p, at), dir));

/** What the cursor infers (see the file's comment for the order). */
export function snap3(o: Snap3Input): Snapped3 | null {
  const tol = o.tol ?? SNAP_REACH_PX;
  const faceDepth = o.face ? depthOf(o.ray, o.face) : Infinity;
  // A point farther than the face under the cursor is behind it: hidden.
  const seen = (p: Vec3) => depthOf(o.ray, p) > 0 && depthOf(o.ray, p) <= faceDepth + Math.max(0.02, faceDepth * 0.002);
  const near = (list: Iterable<Vec3>): Vec3 | null => {
    let best: Vec3 | null = null, bd = tol;
    for (const p of list) {
      if (!seen(p)) continue;
      const s = o.project(p);
      if (!s) continue;
      const d = px(s, o.cursor);
      if (d < bd - 1e-9 || (best && Math.abs(d - bd) <= 1e-9 && depthOf(o.ray, p) < depthOf(o.ray, best))) { bd = d; best = p; }
    }
    return best;
  };
  const ends = function* () { for (const p of o.points ?? []) yield p; for (const s of o.segs) { yield s.a; yield s.b; } };
  const base = o.base ?? null;

  // An axis held from the base: the point stays on its line; an endpoint or midpoint hovered is brought onto it.
  const held = base && o.lock ? o.lock.axis : null;
  if (base && held) {
    const dir = AXIS_DIR[held];
    const p = near(ends()) ?? near(o.segs.map(mid)) ?? near(o.crossings ?? []);
    const q = p ? onLine(base, dir, p) : (() => { const t = lineNearRay(base, dir, o.ray); return t == null ? base : add(base, dir, t); })();
    return { point: q, kind: AXIS_KIND[held], color: held, guide: { from: base, to: q, color: held }, ...(p ? { from: p } : {}) };
  }

  const end = near(ends());
  if (end) return { point: end, kind: 'Endpoint' };
  const m = near(o.segs.map(mid));
  if (m) return { point: m, kind: 'Midpoint' };
  const x = near(o.crossings ?? []);
  if (x) return { point: x, kind: 'Intersection' };
  // On an acquired end's continuation, past the end (issue #189).
  let ext: { p: Vec3; from: Vec3; d: number } | null = null;
  for (const e of o.extensions ?? []) {
    const t = lineNearRay(e.from, e.dir, o.ray);
    if (t == null || t <= 1e-6) continue;
    const p = add(e.from, e.dir, t);
    if (depthOf(o.ray, p) <= 0) continue;
    const sp = o.project(p);
    if (!sp) continue;
    const d = px(sp, o.cursor);
    if (d <= tol && (!ext || d < ext.d)) ext = { p, from: e.from, d };
  }
  if (ext) return { point: ext.p, kind: 'Extension', guide: { from: ext.from, to: ext.p, color: 'extension' } };

  // On an edge: the edge's point nearest the ray, within the reach.
  let edge: { p: Vec3; s: Seg3; d: number } | null = null;
  for (const s of o.segs) {
    const p = segNearRay(s, o.ray);
    if (!seen(p)) continue;
    const sp = o.project(p);
    if (!sp) continue;
    const d = px(sp, o.cursor);
    if (d <= tol && (!edge || d < edge.d)) edge = { p, s, d };
  }

  // The axes through the base, when the cursor runs along one on the screen.
  let axis: { p: Vec3; name: Axis3; d: number } | null = null;
  if (base) {
    const sb = o.project(base);
    for (const name of o.axes ?? (['red', 'green', 'blue'] as Axis3[])) {
      const t = lineNearRay(base, AXIS_DIR[name], o.ray);
      if (t == null) continue;
      const p = add(base, AXIS_DIR[name], t);
      const sp = o.project(p);
      if (!sp || (sb && px(sb, o.cursor) < tol)) continue;
      const d = px(sp, o.cursor);
      if (d <= tol && (!axis || d < axis.d)) axis = { p, name, d };
    }
  }
  // An edge along the axis from the base (a floor's side drawn on from its corner) is a tie: the axis wins, as it says more.
  if (axis && (!edge || axis.d <= edge.d + 0.5)) return { point: axis.p, kind: AXIS_KIND[axis.name], color: axis.name, guide: { from: base!, to: axis.p, color: axis.name } };
  if (edge) return { point: edge.p, kind: 'On edge', seg: edge.s };
  let guide: { p: Vec3; s: Seg3; d: number } | null = null;
  for (const s of o.guides ?? []) {
    const p = segNearRay(s, o.ray);
    if (!seen(p)) continue;
    const sp = o.project(p);
    if (!sp) continue;
    const d = px(sp, o.cursor);
    if (d <= tol && (!guide || d < guide.d)) guide = { p, s, d };
  }
  if (guide) return { point: guide.p, kind: 'On guide', seg: guide.s };
  if (o.face) return { point: o.face, kind: 'On face' };
  if (o.level) return { point: o.level, kind: 'On level' };
  return null;
}

/** The points of two segments nearest each other, and how far apart they are. */
export function closest(s: Seg3, t: Seg3): { p: Vec3; q: Vec3; d: number } {
  const d1 = sub(s.b, s.a), d2 = sub(t.b, t.a), r = sub(s.a, t.a);
  const a = dot(d1, d1), e = dot(d2, d2), f = dot(d2, r);
  let u = 0, v = 0;
  if (a < 1e-18 && e < 1e-18) { /* two points */ }
  else if (a < 1e-18) v = Math.max(0, Math.min(1, f / e));
  else {
    const c = dot(d1, r);
    if (e < 1e-18) u = Math.max(0, Math.min(1, -c / a));
    else {
      const b = dot(d1, d2), den = a * e - b * b;
      u = den > 1e-18 * a * e ? Math.max(0, Math.min(1, (b * f - c * e) / den)) : 0;
      v = (b * u + f) / e;
      if (v < 0) { v = 0; u = Math.max(0, Math.min(1, -c / a)); }
      else if (v > 1) { v = 1; u = Math.max(0, Math.min(1, (b - c) / a)); }
    }
  }
  const p = add(s.a, d1, u), q = add(t.a, d2, v);
  return { p, q, d: Math.hypot(p.x - q.x, p.y - q.y, p.z - q.z) };
}

/**
 * Where reference lines (`refs`: the grid's axes, guide lines) cross one another or other lines (`others`: the bodies'
 * edges), within `tol` metres in space: the Intersection snaps (decision 1081).
 */
export function crossings3(refs: readonly Seg3[], others: readonly Seg3[], tol = 1e-3): Vec3[] {
  const out: Vec3[] = [];
  const all = [...refs, ...others];
  for (let i = 0; i < refs.length; i++)
    for (let j = i + 1; j < all.length; j++) {
      const c = closest(refs[i], all[j]);
      if (c.d > tol) continue;
      // Lines lying along each other meet everywhere: no one point.
      const d1 = sub(refs[i].b, refs[i].a), d2 = sub(all[j].b, all[j].a);
      const cr = { x: d1.y * d2.z - d1.z * d2.y, y: d1.z * d2.x - d1.x * d2.z, z: d1.x * d2.y - d1.y * d2.x };
      if (Math.hypot(cr.x, cr.y, cr.z) < 1e-9 * Math.hypot(d1.x, d1.y, d1.z) * Math.hypot(d2.x, d2.y, d2.z)) continue;
      out.push({ x: (c.p.x + c.q.x) / 2, y: (c.p.y + c.q.y) / 2, z: (c.p.z + c.q.z) / 2 });
    }
  return out;
}

/** Of segments, those passing within `reach` px of the cursor on the screen (both ends seen). */
export function segsNearCursor(segs: readonly Seg3[], project: (p: Vec3) => Pt | null, cursor: Pt, reach: number): Seg3[] {
  return segs.filter((s) => {
    const a = project(s.a), b = project(s.b);
    if (!a || !b) return false;
    const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy;
    const t = l2 > 1e-9 ? Math.max(0, Math.min(1, ((cursor.x - a.x) * dx + (cursor.y - a.y) * dy) / l2)) : 0;
    return Math.hypot(a.x + dx * t - cursor.x, a.y + dy * t - cursor.y) <= reach;
  });
}

/** The arrow keys' locks in 3D, as SketchUp's: → red, ← green, ↑ blue; the same key again lets go. Undefined: not a lock key. */
export function arrowLock3(key: string, current: Lock3): Lock3 | undefined {
  const axis: Axis3 | null = key === 'ArrowRight' ? 'red' : key === 'ArrowLeft' ? 'green' : key === 'ArrowUp' ? 'blue' : null;
  if (!axis) return undefined;
  return current?.axis === axis ? null : { axis };
}

/** The inferences a grip dragged in 3D takes (decision 399): the level under the cursor is not one (the grip's own plane is). */
const GRIP_TAKES = new Set<Snap3Kind>(['Endpoint', 'Midpoint', 'Intersection', 'Extension', 'On edge', 'On guide', 'On red axis', 'On green axis', 'On face']);

/** Where a grip goes from what the cursor infers: the point's place in plan, or null when it infers nothing a grip takes. */
export function gripTarget(s: Snapped3 | null): Pt | null {
  return s && GRIP_TAKES.has(s.kind) ? { x: s.point.x, y: s.point.y } : null;
}

/**
 * The ends the Extension snap has acquired in 3D (issue #189, decision 1133): an Endpoint rested on for a moment (350 ms, as in
 * plan) gives the edges that end there, each continued past it; the newest four kept.
 */
export class ExtensionAcquirer {
  private hover: { p: Vec3; since: number; ways: { from: Vec3; dir: Vec3 }[] } | null = null;
  list: { from: Vec3; dir: Vec3 }[] = [];

  /** What the cursor took now (`now` in ms): an endpoint held long enough is acquired once the cursor moves on, or rests on. */
  take(s: Snapped3 | null, segs: readonly Seg3[], now: number): void {
    const h = this.hover;
    if (h && now - h.since >= 350) this.add(h.ways);
    if (s?.kind !== 'Endpoint') { this.hover = null; return; }
    if (h && Math.hypot(h.p.x - s.point.x, h.p.y - s.point.y, h.p.z - s.point.z) < 1e-9) { if (now - h.since >= 350) this.hover = { ...h, since: Infinity }; return; }
    this.hover = { p: s.point, since: now, ways: waysOn(s.point, segs) };
  }

  private add(ways: { from: Vec3; dir: Vec3 }[]): void {
    for (const w of ways) {
      this.list = this.list.filter((x) => Math.hypot(x.from.x - w.from.x, x.from.y - w.from.y, x.from.z - w.from.z) > 1e-9 || Math.hypot(x.dir.x - w.dir.x, x.dir.y - w.dir.y, x.dir.z - w.dir.z) > 1e-9);
      this.list.push(w);
    }
    this.list = this.list.slice(-4);
  }
}

/** The edges ending at `p`, each as the way on past it (a unit vector away from its other end). */
export function waysOn(p: Vec3, segs: readonly Seg3[]): { from: Vec3; dir: Vec3 }[] {
  const out: { from: Vec3; dir: Vec3 }[] = [];
  const same = (a: Vec3) => Math.hypot(a.x - p.x, a.y - p.y, a.z - p.z) < 1e-9;
  for (const s of segs) {
    const other = same(s.a) ? s.b : same(s.b) ? s.a : null;
    if (!other) continue;
    const d = sub(p, other), l = Math.hypot(d.x, d.y, d.z);
    if (l > 1e-9) out.push({ from: p, dir: { x: d.x / l, y: d.y / l, z: d.z / l } });
  }
  return out;
}
