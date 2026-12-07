/**
 * Free-form bars in the model (decision 928, GitHub #169, docs/plan-rebar-free.md): an IfcReinforcingBar with an editable 3D
 * centreline. What the interface works out of one without asking the engine: its control points, the points a tool's clicks
 * make (at their heights in 3D, over the storey's level in a plan), a point inserted or removed, and its grips: in a plan each
 * point moved across the plan (its height kept), in a section or an elevation across the view's plane, and in 3D out of the
 * bar's plane and up (or across, for a bar lying flat). Every edit is one `rebar.updateBar` with the whole polygon.
 */

import { create } from 'zustand';
import type { Grip, Grip3D, GripStep, GripView, Vec2, Vec3 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';

export type P3 = [number, number, number];

/** A free bar is an IfcReinforcingBar with points of its own (an imported one, a reference, has none). */
export const isFreeBar = (n: NodeDto | null | undefined): boolean => !!n && n.type === 'IfcReinforcingBar' && Array.isArray(n.props.points);

/** A bar's control points, as kept. */
export function pointsOf(props: Record<string, unknown>): P3[] {
  const raw = Array.isArray(props.points) ? props.points : [];
  return raw.filter((p): p is number[] => Array.isArray(p) && p.length >= 3 && p.every((x) => typeof x === 'number')).map((p) => [p[0], p[1], p[2]]);
}

/** The points a tool's clicks make: at the heights they were snapped at in 3D; in a plan at the storey's level and the height asked. */
export function clickedPoints(points: Vec2[], heights: number[] | undefined, level: number, height: number): P3[] {
  const inSpace = !!heights && heights.length === points.length;
  return points.map((p, i) => [p.x, p.y, inSpace ? heights![i] : level + height]);
}

/** The polygon with a point added halfway along segment i (between points i and i + 1). */
export function insertPoint(pts: P3[], i: number): P3[] {
  if (i < 0 || i >= pts.length - 1) return pts;
  const [a, b] = [pts[i], pts[i + 1]];
  return [...pts.slice(0, i + 1), [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2], ...pts.slice(i + 1)];
}

/** The polygon without point i; a bar keeps two at least. */
export function removePoint(pts: P3[], i: number): P3[] {
  if (pts.length <= 2 || i < 0 || i >= pts.length) return pts;
  return pts.filter((_, k) => k !== i);
}

/** The polygon with point i moved by d. */
export function movePoint(pts: P3[], i: number, d: P3): P3[] {
  return pts.map((p, k) => (k === i ? [round(p[0] + d[0]), round(p[1] + d[1]), round(p[2] + d[2])] : p));
}

const round = (v: number) => Math.round(v * 1e6) / 1e6 + 0;
const sub = (a: P3, b: P3): P3 => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const cross = (a: P3, b: P3): P3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = (a: P3) => Math.hypot(a[0], a[1], a[2]);
const unit = (a: P3): P3 => { const l = len(a); return l > 1e-12 ? [a[0] / l, a[1] / l, a[2] / l] : [0, 0, 0]; };

/** The normal of the plane the bar lies in (the widest triangle from its first point), up or towards +y, +x; for a straight bar the horizontal square to it. */
export function planeNormal(pts: P3[]): P3 {
  if (pts.length < 2) return [0, 0, 1];
  const p0 = pts[0];
  let far = pts[1];
  for (const p of pts) if (len(sub(p, p0)) > len(sub(far, p0))) far = p;
  const axis = sub(far, p0);
  let best: P3 | null = null;
  for (const p of pts) { const c = cross(axis, sub(p, p0)); if (len(c) > 1e-9 && (!best || len(c) > len(best))) best = c; }
  if (!best) {
    const h = cross(unit(axis), [0, 0, 1]);
    return len(h) > 1e-6 ? unit(h) : [1, 0, 0];
  }
  let n = unit(best);
  if (n[2] < -1e-9 || (Math.abs(n[2]) <= 1e-9 && (n[1] < -1e-9 || (Math.abs(n[1]) <= 1e-9 && n[0] < 0)))) n = [-n[0], -n[1], -n[2]];
  // No −0: a normal reads the same however the bar was drawn.
  return [n[0] + 0, n[1] + 0, n[2] + 0];
}

const step = (id: string, pts: P3[]): GripStep => ({ command: 'rebar.updateBar', args: { id, points: pts } });

/**
 * The bar's grips in a 2D view: each control point, and a point halfway along each segment that a drag inserts there. In a plan
 * (no frame) moved across the plan, its height kept; in a section or an elevation across the view's plane (right and up).
 */
export function freeBarGrips(node: NodeDto, view?: GripView): Grip[] {
  // In a 2D view only (it names one): in 3D these would stand on the storey's level; there the bar has its 3D grips.
  if (!isFreeBar(node) || !view?.view) return [];
  const pts = pointsOf(node.props);
  const f = view?.frame;
  const o: P3 = f ? [f.origin[0], f.origin[1], f.origin[2] ?? 0] : [0, 0, 0];
  const right: P3 = f ? [f.right[0], f.right[1], f.right[2] ?? 0] : [1, 0, 0];
  const up: P3 = f ? [f.up[0], f.up[1], f.up[2] ?? 0] : [0, 1, 0];
  const dot = (a: P3, b: P3) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  const at = (p: P3): Vec2 => (f ? { x: dot(sub(p, o), right), y: dot(sub(p, o), up) } : { x: p[0], y: p[1] });
  const by = (from: Vec2, to: Vec2): P3 => {
    const dx = to.x - from.x, dy = to.y - from.y;
    return [right[0] * dx + up[0] * dy, right[1] * dx + up[1] * dy, right[2] * dx + up[2] * dy];
  };
  const grips: Grip[] = pts.map((p, i) => {
    const from = at(p);
    return {
      key: `p${i}`, kind: 'vertex', at: from, title: 'Drag: move the bar\'s point',
      step: (to: Vec2) => step(node.id, movePoint(pts, i, by(from, to))),
      remove: pts.length > 2 ? () => step(node.id, removePoint(pts, i)) : undefined,
    } as Grip;
  });
  for (let i = 0; i + 1 < pts.length; i++) {
    const mid = insertPoint(pts, i)[i + 1];
    const from = at(mid);
    grips.push({ key: `m${i}`, kind: 'edgeMid', at: from, title: 'Drag: a new point here', step: (to: Vec2) => step(node.id, movePoint(insertPoint(pts, i), i + 1, by(from, to))) } as Grip);
  }
  return grips.map((g) => ({ ...g, view: view?.view }));
}

/**
 * The bar's grips in 3D: each control point dragged out of the bar's plane (its normal) and, on the plane of the two, up (a bar
 * standing in a vertical plane) or across its run (a bar lying flat).
 */
export function freeBarGrips3d(node: NodeDto): Grip3D[] {
  if (!isFreeBar(node)) return [];
  const pts = pointsOf(node.props);
  const n = planeNormal(pts);
  return pts.map((p, i): Grip3D => {
    const next = pts[Math.min(i + 1, pts.length - 1)], prev = pts[Math.max(i - 1, 0)];
    const run = unit(sub(next, prev));
    const flat = Math.abs(n[2]) > 0.9;
    const acrossV: P3 = flat ? unit(cross(n, run)) : [0, 0, 1];
    const dir: Vec3 = { x: n[0], y: n[1], z: n[2] };
    const across: Vec3 | undefined = len(acrossV) > 1e-9 ? { x: acrossV[0], y: acrossV[1], z: acrossV[2] } : undefined;
    return {
      // Seen from either side of the bar's plane: a point is dragged out of it both ways.
      key: `p${i}`, kind: 'face', bothSides: true, at: { x: p[0], y: p[1], z: p[2] }, dir, across,
      title: flat ? 'Drag: the point up or down, and across the bar' : 'Drag: the point out of the bar\'s plane, and up or down',
      step: (by: number, along = 0) => step(node.id, movePoint(pts, i, [n[0] * by + acrossV[0] * along, n[1] * by + acrossV[1] * along, n[2] * by + acrossV[2] * along])),
    };
  });
}

/** What the Free bar tool lays: its diameter, the set (count and spacing), and the height over the storey's level a plan's clicks stand at. */
export interface FreeBarPrefs { diameter: number; count: number; spacing: number; height: number; /** Hosted in the element its first point lies in, which it then follows (decision 1424). */ inHost: boolean }
export const useFreeBarPrefs = create<FreeBarPrefs>(() => ({ diameter: 0.012, count: 1, spacing: 0.15, height: 0.05, inHost: true }));

/** The command a tool's points make: the bar, with its set when there is more than one. */
export function addBarArgs(points: P3[], prefs: FreeBarPrefs, extra: Record<string, unknown> = {}): Record<string, unknown> {
  const args: Record<string, unknown> = { points, diameter: prefs.diameter, ...(prefs.inHost ? { host: 'auto' } : {}), ...extra };
  if (prefs.count > 1) { args.count = prefs.count; args.spacing = prefs.spacing; }
  return args;
}
