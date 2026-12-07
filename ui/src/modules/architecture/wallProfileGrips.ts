/**
 * A wall's top edited in place (forum topic 392, Leo9idas; decision 1219, docs/plan-wall-profile-3d.md §3): grips on the top's
 * points and edges of a selected straight wall, in 3D and in an elevation or section that sees the wall square on. The wall's
 * own top (`topProfile`: [[u, v], …], u from its start, v over its base; a step is two points at one u), else its flat top
 * at its height, which the first drag turns into a profile.
 *
 * - a point: dragged on the wall's plane (Shift keeps its height), kept between its neighbours along the wall; the two end
 *   points only up and down; 10 mm steps;
 * - an edge's middle: the edge up or down (both its points);
 * - Ctrl/⌘-click on an edge's middle (in 3D its right-click) adds a point there; Ctrl/⌘-click (or the right-click) on a point
 *   takes it out.
 *
 * While a grip moves in 3D the engine builds the wall as the top would make it (`architecture.previewWallProfile`, drawn as a
 * ghost), in an elevation the top is drawn as it would be; letting go is one `architecture.setWallProfile`, one undo step.
 *
 * A wall with a bottom of its own (`bottomProfile`, forum topic 407, decision 1562: drawn on its profile's board) has the same
 * grips on its bottom's points and edges (keys `bottom:…`), which may go under the base; the engine keeps the top 50 mm over it.
 */

import type { Grip, Grip3D, GripStep, GripView, Vec2, Vec3 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { arcOf, isArc } from '../../viewport/arc';

export type Pt = [number, number];

/** The profile's points in millimetres, as the engine keeps them. */
const mm = (x: number) => Math.round(x * 1000) / 1000;
/** A drag's points go in 10 mm steps. */
export const STEP = 0.01;
const stepped = (x: number) => Math.round(x / STEP) * STEP;
/** The least a profile stands over the wall's base (WallProfileEdits.Parse). */
export const MIN_V = 0.05;

/** The wall's top as points along it: its own profile, else its flat top at `height`; `own` says which. */
export function profileOf(n: NodeDto, length: number, height: number): { pts: Pt[]; own: boolean } {
  const raw = n.props.topProfile;
  if (Array.isArray(raw) && raw.length >= 2) {
    const pts = raw.filter((q): q is [number, number] => Array.isArray(q) && typeof q[0] === 'number' && typeof q[1] === 'number').map(([u, v]): Pt => [u, v]);
    if (pts.length >= 2) return { pts, own: true };
  }
  return { pts: [[0, height], [length, height]], own: false };
}

/** The lowest a bottom goes (WallProfileEdits.ParseBottom): within 100 m of the base. */
const BOTTOM_MIN = -100;

/** The wall's own bottom as points along it, or null when it stands flat on its base (forum topic 407). */
export function bottomOf(n: NodeDto): Pt[] | null {
  const raw = n.props.bottomProfile;
  if (!Array.isArray(raw)) return null;
  const pts = raw.filter((q): q is [number, number] => Array.isArray(q) && typeof q[0] === 'number' && typeof q[1] === 'number').map(([u, v]): Pt => [u, v]);
  return pts.length >= 2 ? pts : null;
}

/** Point `i` moved to (u, v): kept between its neighbours along the wall (an end point keeps its place), over `min` (the base for a top), to the 10 mm. */
export function pointMoved(pts: Pt[], i: number, u: number, v: number, min = MIN_V): Pt[] {
  const end = i === 0 || i === pts.length - 1;
  const lo = i > 0 ? pts[i - 1][0] : 0, hi = i < pts.length - 1 ? pts[i + 1][0] : pts[i][0];
  const nu = end ? pts[i][0] : Math.min(hi, Math.max(lo, stepped(u)));
  const nv = Math.max(min, stepped(v));
  return pts.map((p, j): Pt => (j === i ? [mm(nu), mm(nv)] : p));
}

/** Edge `i` (from point i to i + 1) moved up or down by `dv`, both its points, over the base. */
export function edgeMoved(pts: Pt[], i: number, dv: number, min = MIN_V): Pt[] {
  const d = stepped(dv);
  return pts.map((p, j): Pt => (j === i || j === i + 1 ? [p[0], mm(Math.max(min, p[1] + d))] : p));
}

/** A point put on edge `i` at `u` along the wall (on the edge's line, or at `v` when given). */
export function pointAdded(pts: Pt[], i: number, u: number, v?: number, min = MIN_V): Pt[] {
  const [a, b] = [pts[i], pts[i + 1]];
  const cu = Math.min(Math.max(u, a[0]), b[0]);
  const t = b[0] - a[0] > 1e-9 ? (cu - a[0]) / (b[0] - a[0]) : 0.5;
  const nv = v ?? a[1] + (b[1] - a[1]) * t;
  return [...pts.slice(0, i + 1), [mm(cu), mm(Math.max(min, nv))], ...pts.slice(i + 1)];
}

/** Point `i` taken out: an inner one only (the ends hold the wall's ends), two points kept. */
export function pointRemoved(pts: Pt[], i: number): Pt[] | null {
  if (i <= 0 || i >= pts.length - 1 || pts.length <= 2) return null;
  return pts.filter((_, j) => j !== i);
}

const setStep = (id: string, pts: Pt[]): GripStep => ({ command: 'architecture.setWallProfile', args: { id, top: pts } });
const setBottom = (id: string, pts: Pt[]): GripStep => ({ command: 'architecture.setWallProfile', args: { id, bottom: pts } });

/** A straight wall's line, its length and unit direction; null for a curved one (it keeps a flat top) or one too short. */
export function wallLine(n: NodeDto): { a: Vec2; dir: Vec2; length: number } | null {
  const c = arcOf(n.props);
  if (!c || isArc(c) || n.props.reference) return null;
  const length = Math.hypot(c.b.x - c.a.x, c.b.y - c.a.y);
  if (length < 1e-6) return null;
  return { a: c.a, dir: { x: (c.b.x - c.a.x) / length, y: (c.b.y - c.a.y) / length }, length };
}

/** How the wall's top stands: its line, its base's height, the profile, and the model point of (u, v) at `across` from the axis. */
export interface ProfileFrame { id: string; line: { a: Vec2; dir: Vec2; length: number }; base: number; pts: Pt[]; own: boolean; bottom?: Pt[] | null }

export function profileFrame(n: NodeDto, base: number, height: number): ProfileFrame | null {
  const line = wallLine(n);
  if (!line) return null;
  const { pts, own } = profileOf(n, line.length, height);
  return { id: n.id, line, base, pts, own, bottom: bottomOf(n) };
}

export const modelPoint = (f: ProfileFrame, u: number, v: number, across: Vec2 = { x: 0, y: 0 }): Vec3 =>
  ({ x: f.line.a.x + f.line.dir.x * u + across.x, y: f.line.a.y + f.line.dir.y * u + across.y, z: f.base + v });

/** The wall's preview while its top is dragged: the engine's (one query), drawn as a ghost. */
const previewOf = (id: string, pts: Pt[]) => ({ query: 'architecture.previewWallProfile', args: { id, top: pts } });
const previewBottom = (id: string, pts: Pt[]) => ({ query: 'architecture.previewWallProfile', args: { id, bottom: pts } });

/** A wall's own bottom's grips in 3D (forum topic 407): its points (the ends up and down) and its edges' middles, as the top's. */
function bottomGrips3d(f: ProfileFrame, mid: Vec2): Grip3D[] {
  const pts = f.bottom;
  if (!pts) return [];
  const { id } = f;
  const UP: Vec3 = { x: 0, y: 0, z: 1 };
  const along: Vec3 = { x: f.line.dir.x, y: f.line.dir.y, z: 0 };
  const out: Grip3D[] = [];
  pts.forEach(([u, v], i) => {
    const end = i === 0 || i === pts.length - 1;
    const removed = pointRemoved(pts, i);
    const next = (by: number, by2 = 0) => pointMoved(pts, i, u + by2, v + by, BOTTOM_MIN);
    out.push({
      key: `bottom:p${i}`, kind: 'height', at: modelPoint(f, u, v, mid), dir: UP, ...(end ? {} : { across: along }),
      title: end ? 'Drag up or down: the wall\'s bottom at this end' : 'Drag: this point of the wall\'s bottom (Shift keeps its height)',
      step: (by, by2) => setBottom(id, next(by, by2)),
      preview: (by, by2) => previewBottom(id, next(by, by2)),
      ...(removed ? { menu: [{ label: 'Remove point', run: () => setBottom(id, removed) }] } : {}),
    });
  });
  for (let i = 0; i + 1 < pts.length; i++) {
    const [a, b] = [pts[i], pts[i + 1]];
    if (Math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-6) continue;
    const um = (a[0] + b[0]) / 2, vm = (a[1] + b[1]) / 2;
    out.push({
      key: `bottom:e${i}`, kind: 'height', at: modelPoint(f, um, vm, mid), dir: UP,
      title: 'Drag up or down: this edge of the wall\'s bottom',
      step: (by) => setBottom(id, edgeMoved(pts, i, by, BOTTOM_MIN)),
      preview: (by) => previewBottom(id, edgeMoved(pts, i, by, BOTTOM_MIN)),
      ...(b[0] - a[0] > 1e-6 ? { menu: [{ label: 'Add point here', run: () => setBottom(id, pointAdded(pts, i, um, undefined, BOTTOM_MIN)) }] } : {}),
    });
  }
  return out;
}

/**
 * The top's grips in 3D: each point (an inner one on the wall's plane, the ends up and down), each edge's middle up and down;
 * `mid` is the offset across the axis they stand at (the wall's middle between its faces). A flat top without a profile has
 * only its end points here: its middle keeps the wall's own top grip (its height, or its offset from the storey it goes to).
 */
export function profileGrips3d(f: ProfileFrame, mid: Vec2): Grip3D[] {
  const { pts, id } = f;
  const UP: Vec3 = { x: 0, y: 0, z: 1 };
  const along: Vec3 = { x: f.line.dir.x, y: f.line.dir.y, z: 0 };
  const out: Grip3D[] = [];
  pts.forEach(([u, v], i) => {
    const end = i === 0 || i === pts.length - 1;
    const removed = pointRemoved(pts, i);
    const next = (by: number, by2 = 0) => pointMoved(pts, i, u + by2, v + by);
    out.push({
      key: `profile:p${i}`, kind: 'height', at: modelPoint(f, u, v, mid), dir: UP, ...(end ? {} : { across: along }),
      title: end ? 'Drag up or down: the wall\'s top at this end' : 'Drag: this point of the wall\'s top (Shift keeps its height)',
      step: (by, by2) => setStep(id, next(by, by2)),
      preview: (by, by2) => previewOf(id, next(by, by2)),
      ...(removed ? { menu: [{ label: 'Remove point', run: () => setStep(id, removed) }] } : {}),
    });
  });
  out.push(...bottomGrips3d(f, mid));
  if (!f.own) return out;
  for (let i = 0; i + 1 < pts.length; i++) {
    const [a, b] = [pts[i], pts[i + 1]];
    if (Math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-6) continue;
    const um = (a[0] + b[0]) / 2, vm = (a[1] + b[1]) / 2;
    out.push({
      key: `profile:e${i}`, kind: 'height', at: modelPoint(f, um, vm, mid), dir: UP,
      title: 'Drag up or down: this edge of the wall\'s top',
      step: (by) => setStep(id, edgeMoved(pts, i, by)),
      preview: (by) => previewOf(id, edgeMoved(pts, i, by)),
      ...(b[0] - a[0] > 1e-6 ? { menu: [{ label: 'Add point here', run: () => setStep(id, pointAdded(pts, i, um)) }] } : {}),
    });
  }
  return out;
}

type Frame = NonNullable<GripView['frame']>;
const dot3 = (a: number[], b: number[]) => a[0] * b[0] + a[1] * b[1] + (a[2] ?? 0) * (b[2] ?? 0);

/**
 * How an elevation or section draws the wall's plane: the drawing point of (u, v) and back; null when it does not see the wall
 * square on (its line within 5° of the view's right, upright) or is developed.
 */
export function viewOfProfile(f: ProfileFrame, frame: Frame | null | undefined, developed?: boolean): { at: (u: number, v: number) => Vec2; uv: (p: Vec2) => [number, number] } | null {
  if (!frame || developed) return null;
  const up = frame.up[2] ?? 0;
  if (up < 0.99) return null;
  const k = dot3([f.line.dir.x, f.line.dir.y, 0], frame.right);
  if (Math.abs(k) < Math.cos((5 * Math.PI) / 180)) return null;
  const o = [f.line.a.x - frame.origin[0], f.line.a.y - frame.origin[1], f.base - (frame.origin[2] ?? 0)];
  const x0 = dot3(o, frame.right), y0 = dot3(o, frame.up);
  return {
    at: (u, v) => ({ x: x0 + k * u, y: y0 + up * v }),
    uv: (p) => [(p.x - x0) / k, (p.y - y0) / up],
  };
}

/**
 * The top's grips in an elevation or section that sees the wall square on: each point (Shift keeps its height; the ends up and
 * down), Ctrl/⌘-click takes an inner one out; each edge's middle up and down, Ctrl/⌘-click adds a point there, Ctrl/⌘-drag adds
 * one where it is dropped. While dragged, the top as it would be is drawn (`trace`). `flatTop` is what a flat top's edge does (the
 * wall's height, or its top's offset from its storey), so a wall without a profile is raised as its 3D grip raises it.
 */
export function profileGrips2d(f: ProfileFrame, view: GripView, flatTop: (by: number) => GripStep | null): Grip[] {
  const map = viewOfProfile(f, view.frame, view.developed);
  if (!map) return [];
  const { pts, id } = f;
  const viewOpt = view.view ? { view: view.view } : {};
  const outline = (next: Pt[]): Vec2[] => [map.at(0, 0), ...next.map(([u, v]) => map.at(u, v)), map.at(f.line.length, 0)];
  const out: Grip[] = [];
  pts.forEach(([u, v], i) => {
    const at = map.at(u, v);
    const end = i === 0 || i === pts.length - 1;
    const removed = pointRemoved(pts, i);
    const to = (p: Vec2) => { const [nu, nv] = map.uv(p); return pointMoved(pts, i, nu, nv); };
    out.push({
      key: `profile:p${i}`, kind: 'vertex', at, ...viewOpt,
      title: end ? 'Drag up or down: the wall\'s top at this end' : 'Drag: this point of the wall\'s top (Shift keeps its height; Ctrl/⌘-click takes it out)',
      // Shift keeps the height; an end point only goes up and down.
      constrain: (p, shift) => (end ? { x: at.x, y: p.y } : shift ? { x: p.x, y: at.y } : p),
      step: (p) => setStep(id, to(p)),
      trace: (p) => outline(to(p)),
      ...(removed ? { remove: () => setStep(id, removed), removeLabel: 'Remove point' } : {}),
    });
  });
  for (let i = 0; i + 1 < pts.length; i++) {
    const [a, b] = [pts[i], pts[i + 1]];
    if (Math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-6) continue;
    const um = (a[0] + b[0]) / 2, vm = (a[1] + b[1]) / 2;
    const at = map.at(um, vm);
    const dv = (p: Vec2) => map.uv(p)[1] - vm;
    const flat = !f.own;
    out.push({
      key: `profile:e${i}`, kind: 'edgeMid', at, ...viewOpt,
      title: flat ? 'Drag up or down: the wall\'s top (Ctrl/⌘-click adds a point)' : 'Drag up or down: this edge of the wall\'s top (Ctrl/⌘-click adds a point)',
      constrain: (p) => ({ x: at.x, y: p.y }),
      step: (p) => (flat ? flatTop(dv(p)) : setStep(id, edgeMoved(pts, i, dv(p)))),
      trace: (p) => outline(edgeMoved(pts, i, dv(p))),
      ...(b[0] - a[0] > 1e-6 ? {
        insert: () => setStep(id, pointAdded(pts, i, um)),
        insertAt: (p: Vec2) => { const [nu, nv] = map.uv(p); return setStep(id, pointAdded(pts, i, nu, nv)); },
      } : {}),
    });
  }
  // A wall's own bottom (forum topic 407): the same grips on its points and edges, the bottom drawn as it would be while dragged.
  const bottom = f.bottom;
  if (bottom) {
    const line = (next: Pt[]): Vec2[] => next.map(([u, v]) => map.at(u, v));
    bottom.forEach(([u, v], i) => {
      const at = map.at(u, v);
      const end = i === 0 || i === bottom.length - 1;
      const removed = pointRemoved(bottom, i);
      const to = (p: Vec2) => { const [nu, nv] = map.uv(p); return pointMoved(bottom, i, nu, nv, BOTTOM_MIN); };
      out.push({
        key: `bottom:p${i}`, kind: 'vertex', at, ...viewOpt,
        title: end ? 'Drag up or down: the wall\'s bottom at this end' : 'Drag: this point of the wall\'s bottom (Shift keeps its height; Ctrl/⌘-click takes it out)',
        constrain: (p, shift) => (end ? { x: at.x, y: p.y } : shift ? { x: p.x, y: at.y } : p),
        step: (p) => setBottom(id, to(p)),
        trace: (p) => line(to(p)),
        ...(removed ? { remove: () => setBottom(id, removed), removeLabel: 'Remove point' } : {}),
      });
    });
    for (let i = 0; i + 1 < bottom.length; i++) {
      const [a, b] = [bottom[i], bottom[i + 1]];
      if (Math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-6) continue;
      const um = (a[0] + b[0]) / 2, vm = (a[1] + b[1]) / 2;
      const at = map.at(um, vm);
      const dv = (p: Vec2) => map.uv(p)[1] - vm;
      out.push({
        key: `bottom:e${i}`, kind: 'edgeMid', at, ...viewOpt,
        title: 'Drag up or down: this edge of the wall\'s bottom (Ctrl/⌘-click adds a point)',
        constrain: (p) => ({ x: at.x, y: p.y }),
        step: (p) => setBottom(id, edgeMoved(bottom, i, dv(p), BOTTOM_MIN)),
        trace: (p) => line(edgeMoved(bottom, i, dv(p), BOTTOM_MIN)),
        ...(b[0] - a[0] > 1e-6 ? {
          insert: () => setBottom(id, pointAdded(bottom, i, um, undefined, BOTTOM_MIN)),
          insertAt: (p: Vec2) => { const [nu, nv] = map.uv(p); return setBottom(id, pointAdded(bottom, i, nu, nv, BOTTOM_MIN)); },
        } : {}),
      });
    }
  }
  return out;
}
