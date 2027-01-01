/**
 * The direct way of sketching in 3D, SketchUp's (decision 374): the state of
 * Studio's Line, Rectangle and Circle drawn right on a face (or the storey's
 * level), and what a click, a typed value or Enter makes of it. Everything
 * here is on the plane locked by the first click, in its (x, y); the overlay
 * (Sketch3D.tsx) takes the mouse and the keys and stores what is done.
 */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import type { Vec3 } from '../camera';
import type { WorkFrame } from '../workPlane';
import type { FacePick } from './sketch3d';
import type { Inferred, Lock } from './inference';
import type { Vcb } from './vcb';

export type DirectTool = 'line' | 'rect' | 'circle' | 'arc' | 'offset' | 'tape';

/** The plane drawn on: a face's (its pick and outline) or the storey's level (no pick). */
export interface DirectPlane {
  frame: WorkFrame; pick?: FacePick; outline?: Vec3[]; storeyId?: string | null; name: string; /** The face's key in the overlay's cache. */ key?: string;
  /** A reference plane named as the work plane (Direct input, decision 3800): what is drawn is drafted on this view, not on a face or the level. */
  viewId?: string;
  /**
   * Stood up by ↑ or Z off a plane that holds no blue (in-app report #359): a vertical plane through the first point, on no face
   * and no view; what is drawn on it is drafted on a reference plane made there (found again, never made twice) when it is stored.
   */
  upright?: boolean;
}

/**
 * A module drawing with the direct tools for its own ends (the finish painter's splits, forum topic 83): what it does with a
 * shape done on a face instead of Studio's push/pull, and the query that names the face under the cursor (default
 * studio.faceAt: a body's flat face; it is given {id, point, normal} and answers {normal, outline}).
 */
export interface DirectOwner { store: (p: DirectPlane, o: Exclude<Outcome, { kind: 'none' } | { kind: 'more' }>) => void | Promise<void>; faceQuery?: string }

export interface DirectState {
  tool: DirectTool | null;
  /** A named work plane the tool draws on (Direct input on a CPLANE or Pick a face plane): the face under the cursor is not looked for. */
  fixed?: DirectPlane | null;
  /** Who the shapes drawn go to; null: Studio (a sketch on the face, the push/pull). */
  owner?: DirectOwner | null;
  /** The plane under the cursor before the first click; locked by it. */
  plane: DirectPlane | null;
  locked: boolean;
  pts: Vec2[];
  inferred: Inferred | null;
  text: string;
  lock: Lock;
  /** The lock was made by holding Shift (let go with it). */
  shiftLock: boolean;
  /** Offset: the loop clicked (the face's outline, or the region of it), on the plane. */
  loop: Vec2[] | null;
  /** Tape measure: the edge its first click was on (a guide line parallel to it follows), else null (a point measured from). */
  tapeEdge: { a: Vec2; b: Vec2 } | null;
  /**
   * The plane locked before the first click (forum topic 362, decision 1082): the face under the cursor whatever its slope
   * (↓ or Shift), or the storey's level (↑); null: a level face under the cursor, else the level.
   */
  planeLock: 'face' | 'level' | null;
  /** The plane and the first point before ↑ or Z stood the plane up (in-app report #359): the same key again goes back to them. */
  stood: { plane: DirectPlane; pts: Vec2[] } | null;
}

const idle = { plane: null, locked: false, pts: [], inferred: null, text: '', lock: null, shiftLock: false, loop: null, tapeEdge: null, planeLock: null, stood: null };
export const useDirect = create<DirectState>(() => ({ tool: null, ...idle }));

export const startDirect = (tool: DirectTool, owner: DirectOwner | null = null, fixed: DirectPlane | null = null) =>
  useDirect.setState({ tool, owner, fixed, ...idle, ...(fixed ? { plane: fixed, locked: true } : {}) });
export const endDirect = () => useDirect.setState({ tool: null, owner: null, fixed: null, ...idle });
/** The shape in hand dropped, the tool kept (SketchUp's: draw the next one). */
export const resetDirect = () => useDirect.setState({ ...idle, ...(useDirect.getState().fixed ? { plane: useDirect.getState().fixed, locked: true } : {}) });

/**
 * Whether the tool draws on a face under the cursor by itself (decision 1082): a level one (a slab's top, a box's), or any
 * when the tool works on faces (Offset) or draws for a module's own ends (the finish painter's splits); a wall's or a
 * column's side, or a sloping roof, only once ↓ or Shift locks it.
 */
export function takesFace(normal: Vec3, tool: DirectTool | null, owned: boolean): boolean {
  return owned || tool === 'offset' || Math.abs(normal.z) > 0.999;
}

/** The pixels round the cursor looked at when the face under it is one the tool does not take (takenNear), the nearest first. */
export const NEAR_FACE_PX: readonly (readonly [number, number])[] = [[0, -3], [0, 3], [-3, 0], [3, 0], [0, -6], [0, 6], [-6, 0], [6, 0], [-5, -5], [5, -5], [-5, 5], [5, 5]];

/**
 * The cursor on an edge where a face the tool does not take (a box's side) meets one it takes (its top): the hit a few pixels off
 * (`near`, in NEAR_FACE_PX's order) on a face it takes, at the same place (within `reach` of the first hit, so not a roof far
 * behind); else null, and the line goes on the level. Before, a line begun on a box's top edge, where the pointer hits the side
 * by a pixel, was drawn on the ground 3 m below and not on the top (a tutorial film's find, 01.01.2027).
 */
export function takenNear<T extends { point: Vec3; normal: Vec3 }>(first: { point: Vec3 }, near: readonly (T | null | undefined)[], takes: (normal: Vec3) => boolean, reach: number): T | null {
  for (const h of near) {
    if (!h || !takes(h.normal)) continue;
    if (Math.hypot(h.point.x - first.point.x, h.point.y - first.point.y, h.point.z - first.point.z) <= reach) return h;
  }
  return null;
}

/**
 * The cursor just beside a body (a box's top corner, where the ray passes by its silhouette and meets nothing): the nearest hit a
 * few pixels in (`near`, in NEAR_FACE_PX's order) on a face the tool takes; else null, and the line goes on the level. A hip line
 * begun on a box's top corner went on the ground below (a tutorial film's find, 01.01.2027).
 */
export function missedNear<T extends { normal: Vec3 }>(near: readonly (T | null | undefined)[], takes: (normal: Vec3) => boolean): T | null {
  for (const h of near) if (h && takes(h.normal)) return h;
  return null;
}

/** An arrow or Shift before the first click: the plane lock it makes (or lets go of: null); undefined when it is not one of those. */
export function planeKey(key: string, current: 'face' | 'level' | null): 'face' | 'level' | null | undefined {
  const want = key === 'ArrowDown' || key === 'Shift' ? 'face' : key === 'ArrowUp' ? 'level' : undefined;
  if (!want) return undefined;
  return current === want ? null : want;
}

export type Outcome =
  | { kind: 'more'; pts: Vec2[] }
  | { kind: 'arc'; start: Vec2; end: Vec2; through: Vec2 }
  | { kind: 'guideLine'; a: Vec2; b: Vec2; distance: number }
  | { kind: 'guidePoint'; from: Vec2; at: Vec2; distance: number }
  | { kind: 'closed'; outline: Vec2[]; circle?: { c: Vec2; r: number } }
  | { kind: 'open'; pts: Vec2[] }
  | { kind: 'none' };

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.y - b.y);
const EPS = 1e-6;

/**
 * What ↑ (or Z) does once a point is down (in-app report #359; SketchUp's ↑ draws along blue): `lock` blue where the plane holds
 * it (a wall's face, an upright plane); `stand` the plane up where it does not (the level, a slab's top, a sloping roof) while only
 * the first point is down, so a line, a rectangle, a circle or an arc is drawn upright; `back` to the plane before when it was
 * stood up and only that point is down; `none` where neither can be (a shape begun on the level with more points: they would
 * leave its plane, a module's or a named plane's own drawing). Before, ↑ did nothing at all off a plane holding blue, while the
 * prompt offered it.
 */
export function upKey(o: { blueInPlane: boolean; tool: DirectTool; pts: number; stood: boolean; owned: boolean; fixed: boolean; tapeEdge: boolean }): 'lock' | 'stand' | 'back' | 'none' {
  if (o.stood && o.pts === 1) return 'back';
  if (o.blueInPlane) return 'lock';
  if (o.pts !== 1 || o.owned || o.fixed || o.tool === 'offset' || (o.tool === 'tape' && o.tapeEdge)) return 'none';
  return 'stand';
}

/**
 * The upright plane ↑ stands up at a point (in-app report #359): vertical, along red or green, whichever lies more across the
 * view (the plane faces the camera as much as it can), its x that axis (either way), its y blue, its normal toward the camera.
 */
export function uprightFrame(at: Vec3, view: Vec3): WorkFrame {
  const alongGreen = Math.abs(view.x) >= Math.abs(view.y);
  let right: Vec3 = alongGreen ? { x: 0, y: 1, z: 0 } : { x: 1, y: 0, z: 0 };
  const up: Vec3 = { x: 0, y: 0, z: 1 };
  const cross = (a: Vec3, b: Vec3): Vec3 => ({ x: a.y * b.z - a.z * b.y, y: a.z * b.x - a.x * b.z, z: a.x * b.y - a.y * b.x });
  let normal = cross(right, up);
  if (normal.x * view.x + normal.y * view.y + normal.z * view.z > 0) { right = { x: -right.x, y: -right.y, z: 0 }; normal = cross(right, up); }
  return { origin: { ...at }, right, up, normal };
}

/** A shape's points carried from one plane's (x, y) to another's (`map`): what is drawn on an upright plane, drafted on the reference plane made there. */
export function remapOutcome<T extends Outcome>(o: T, map: (p: Vec2) => Vec2): T {
  switch (o.kind) {
    case 'more': case 'open': return { ...o, pts: o.pts.map(map) };
    case 'arc': return { ...o, start: map(o.start), end: map(o.end), through: map(o.through) };
    case 'closed': return { ...o, outline: o.outline.map(map), ...(o.circle ? { circle: { c: map(o.circle.c), r: o.circle.r } } : {}) };
    case 'guideLine': return { ...o, a: map(o.a), b: map(o.b) };
    case 'guidePoint': return { ...o, from: map(o.from), at: map(o.at) };
    default: return o;
  }
}

/**
 * The arrow keys' hint once a point is down, as parts (each translated alone): only what the plane and the tool can do there
 * (in-app report #359: ↑ blue was offered on the level, where it did nothing).
 */
export function lockHints(o: { axes: readonly ('red' | 'green' | 'blue')[]; up: 'lock' | 'stand' | 'back' | 'none' }): string[] {
  const out: string[] = [];
  if (o.axes.includes('red')) out.push('→ or X red');
  if (o.axes.includes('green')) out.push('← or Y green');
  if (o.up === 'lock') out.push('↑ or Z blue');
  else if (o.up === 'stand') out.push('↑ or Z stands the plane up');
  else if (o.up === 'back') out.push('↑ or Z lays it back down');
  out.push('↓ along the edge', 'Shift holds');
  return out;
}

/** A rectangle from a corner to the opposite one, square to the plane's x and y. */
export const rect = (a: Vec2, b: Vec2): Vec2[] => [a, { x: b.x, y: a.y }, b, { x: a.x, y: b.y }];

/** A circle's outline in chords (the engine keeps it a circle). */
export const circlePts = (c: Vec2, r: number, n = 48): Vec2[] =>
  Array.from({ length: n }, (_, i) => ({ x: c.x + r * Math.cos((2 * Math.PI * i) / n), y: c.y + r * Math.sin((2 * Math.PI * i) / n) }));

/** A click at a point: the next corner, or the shape done (a line closed on its first point, a rectangle, a circle). */
export function click(tool: DirectTool, pts: readonly Vec2[], p: Vec2): Outcome {
  if (!pts.length) return { kind: 'more', pts: [p] };
  const first = pts[0], last = pts[pts.length - 1];
  if (tool === 'rect') {
    if (Math.abs(p.x - first.x) < EPS || Math.abs(p.y - first.y) < EPS) return { kind: 'none' };
    return { kind: 'closed', outline: rect(first, p) };
  }
  if (tool === 'circle') {
    const r = dist(first, p);
    return r < 1e-4 ? { kind: 'none' } : { kind: 'closed', outline: circlePts(first, r), circle: { c: first, r } };
  }
  if (tool === 'arc') {
    if (pts.length === 1) return dist(p, first) < 1e-4 ? { kind: 'none' } : { kind: 'more', pts: [first, p] };
    return Math.abs(bulgeOf(first, pts[1], p)) < 1e-6 ? { kind: 'none' } : { kind: 'arc', start: first, end: pts[1], through: arcMiddle(first, pts[1], bulgeOf(first, pts[1], p)) };
  }
  if (dist(p, last) < EPS) return { kind: 'none' };
  if (pts.length >= 3 && dist(p, first) < EPS) return { kind: 'closed', outline: [...pts] };
  return { kind: 'more', pts: [...pts, p] };
}

/** The point a length (and maybe an angle, degrees from the plane's x) puts from the last one, the way the cursor points. */
export function along(from: Vec2, toward: Vec2 | null, length: number, deg?: number): Vec2 {
  if (deg != null) { const a = (deg * Math.PI) / 180; return { x: from.x + Math.cos(a) * length, y: from.y + Math.sin(a) * length }; }
  const d = toward ? dist(from, toward) : 0;
  const u = d > 1e-9 ? { x: (toward!.x - from.x) / d, y: (toward!.y - from.y) / d } : { x: 1, y: 0 };
  return { x: from.x + u.x * length, y: from.y + u.y * length };
}

/** A typed value, applied (Enter): the next point at a length, a rectangle's width and height, a circle's radius. */
export function typed(tool: DirectTool, pts: readonly Vec2[], v: Vcb, cursor: Vec2 | null): Outcome {
  if (!pts.length) return { kind: 'none' };
  const first = pts[0], last = pts[pts.length - 1];
  if (tool === 'rect') {
    if (v.kind !== 'pair') return { kind: 'none' };
    const sx = cursor && cursor.x < first.x ? -1 : 1, sy = cursor && cursor.y < first.y ? -1 : 1;
    return click('rect', pts, { x: first.x + sx * Math.abs(v.a), y: first.y + sy * Math.abs(v.b) });
  }
  if (tool === 'circle') {
    const r = v.kind === 'radius' || v.kind === 'length' ? Math.abs(v.value) : null;
    return r ? { kind: 'closed', outline: circlePts(first, r), circle: { c: first, r } } : { kind: 'none' };
  }
  if (tool === 'arc') {
    if (v.kind !== 'length') return { kind: 'none' };
    // Two points: the chord typed along the mouse's way; the chord placed: the bulge, on the mouse's side.
    if (pts.length === 1) return click('arc', pts, along(first, cursor, v.value));
    const side = cursor ? Math.sign(bulgeOf(first, pts[1], cursor)) || 1 : 1;
    return { kind: 'arc', start: first, end: pts[1], through: arcMiddle(first, pts[1], side * Math.abs(v.value)) };
  }
  if (v.kind === 'length') return click('line', pts, along(last, cursor, v.value));
  if (v.kind === 'lengthAngle') return click('line', pts, along(last, cursor, v.value, v.deg));
  return { kind: 'none' };
}

/** Enter with nothing typed, or Esc: a line of two points or more stays an open sketch; anything else is dropped. */
export function finishOpen(tool: DirectTool, pts: readonly Vec2[]): Outcome {
  return tool === 'line' && pts.length >= 2 ? { kind: 'open', pts: [...pts] } : { kind: 'none' };
}

/**
 * What Esc does with a direct tool in hand (forum topic 583, decision 4140): with nothing down it lets the tool go; with an
 * Offset loop or a shape begun it drops the shape and keeps the tool (SketchUp's, so a second Esc lets go); an open line of two
 * points or more is kept as it is. Before, Esc after a rectangle's, a circle's or an arc's first click did nothing at all.
 */
export function escapeAction(tool: DirectTool, pts: readonly Vec2[], loop: readonly Vec2[] | null): { kind: 'end' } | { kind: 'reset' } | { kind: 'finish'; outcome: Outcome } {
  if (!pts.length && !loop) return { kind: 'end' };
  if (loop) return { kind: 'reset' };
  const o = finishOpen(tool, pts);
  return o.kind === 'none' ? { kind: 'reset' } : { kind: 'finish', outcome: o };
}

/** How far a point stands off the chord a→b, left of it positive (an arc's bulge, SketchUp's). */
export function bulgeOf(a: Vec2, b: Vec2, p: Vec2): number {
  const d = dist(a, b);
  if (d < 1e-12) return 0;
  return ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x)) / d;
}

/** The middle of the arc on the chord a→b with a bulge (left positive). */
export function arcMiddle(a: Vec2, b: Vec2, bulge: number): Vec2 {
  const d = dist(a, b) || 1;
  return { x: (a.x + b.x) / 2 - ((b.y - a.y) / d) * bulge, y: (a.y + b.y) / 2 + ((b.x - a.x) / d) * bulge };
}

/** An arc through three points as the preview draws it (its chords), or the straight line when they lie on one. */
export function arcPts(a: Vec2, m: Vec2, b: Vec2, n = 32): Vec2[] {
  const d = 2 * (a.x * (m.y - b.y) + m.x * (b.y - a.y) + b.x * (a.y - m.y));
  if (Math.abs(d) < 1e-12) return [a, b];
  const s = (q: Vec2) => q.x * q.x + q.y * q.y;
  const c = { x: (s(a) * (m.y - b.y) + s(m) * (b.y - a.y) + s(b) * (a.y - m.y)) / d, y: (s(a) * (b.x - m.x) + s(m) * (a.x - b.x) + s(b) * (m.x - a.x)) / d };
  const r = dist(c, a);
  const ang = (q: Vec2) => Math.atan2(q.y - c.y, q.x - c.x);
  const a0 = ang(a), am = ang(m), a1 = ang(b);
  const norm = (x: number) => ((x % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
  // The way round from a to b that passes m.
  let sweep = norm(a1 - a0);
  if (norm(am - a0) > sweep) sweep -= 2 * Math.PI;
  return Array.from({ length: n + 1 }, (_, i) => { const t = a0 + (sweep * i) / n; return { x: c.x + r * Math.cos(t), y: c.y + r * Math.sin(t) }; });
}

/** A loop's signed area (counter-clockwise positive). */
export const areaOf = (pts: readonly Vec2[]) => pts.reduce((s, p, i) => { const q = pts[(i + 1) % pts.length]; return s + p.x * q.y - q.x * p.y; }, 0) / 2;

/**
 * A closed loop offset by a distance, inward when positive (SketchUp's Offset of a face), corners mitred; null when it
 * folds (an inward offset past the loop's narrowest place).
 */
export function offsetLoop(loop: readonly Vec2[], d: number): Vec2[] | null {
  if (loop.length < 3) return null;
  const pts = areaOf(loop) >= 0 ? [...loop] : [...loop].reverse();
  const n = pts.length;
  const out: Vec2[] = [];
  for (let i = 0; i < n; i++) {
    const p = pts[(i - 1 + n) % n], q = pts[i], r = pts[(i + 1) % n];
    const e1 = norm2(q.x - p.x, q.y - p.y), e2 = norm2(r.x - q.x, r.y - q.y);
    // Inward is the left of a counter-clockwise loop.
    const n1 = { x: -e1.y, y: e1.x }, n2 = { x: -e2.y, y: e2.x };
    const b = norm2(n1.x + n2.x, n1.y + n2.y);
    const c = b.x * n1.x + b.y * n1.y;
    if (Math.abs(c) < 1e-6) return null;
    out.push({ x: q.x + (b.x * d) / c, y: q.y + (b.y * d) / c });
  }
  const a0 = areaOf(pts), a1 = areaOf(out);
  return a1 > 1e-12 && (d <= 0 || a1 < a0) ? out : null;
}
const norm2 = (x: number, y: number) => { const l = Math.hypot(x, y) || 1; return { x: x / l, y: y / l }; };

/** How far a point lies inside a loop's outline (negative outside): the distance an offset through it takes. */
export function insideDistance(loop: readonly Vec2[], p: Vec2): number {
  let best = Infinity;
  loop.forEach((a, i) => {
    const b = loop[(i + 1) % loop.length];
    const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy;
    const t = l2 > 0 ? Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / l2)) : 0;
    best = Math.min(best, Math.hypot(a.x + dx * t - p.x, a.y + dy * t - p.y));
  });
  let inside = false;
  for (let i = 0, j = loop.length - 1; i < loop.length; j = i++) {
    const a = loop[i], b = loop[j];
    if ((a.y > p.y) !== (b.y > p.y) && p.x < ((b.x - a.x) * (p.y - a.y)) / (b.y - a.y) + a.x) inside = !inside;
  }
  return inside ? best : -best;
}

/** Offset: the loop's offset through the cursor or by the typed distance (on the cursor's side). */
export function offsetOutcome(loop: readonly Vec2[], cursor: Vec2 | null, typedD: number | null): Outcome {
  const at = cursor ? insideDistance(loop, cursor) : 0;
  const d = typedD != null ? (at < 0 ? -Math.abs(typedD) : Math.abs(typedD)) : at;
  if (Math.abs(d) < 1e-4) return { kind: 'none' };
  const o = offsetLoop(loop, d);
  return o ? { kind: 'closed', outline: o } : { kind: 'none' };
}

/**
 * The tape measure (stage C, decision 376): from an edge, a guide line parallel to it through the cursor (or at the typed
 * distance, on the cursor's side); from a point, the distance to the cursor and a guide point there (or at the typed
 * distance the way the cursor points).
 */
export function tapeOutcome(start: Vec2, edge: { a: Vec2; b: Vec2 } | null, cursor: Vec2 | null, typedD: number | null): Outcome {
  if (edge) {
    const len = dist(edge.a, edge.b);
    if (len < 1e-9 || (!cursor && typedD == null)) return { kind: 'none' };
    const n = { x: -(edge.b.y - edge.a.y) / len, y: (edge.b.x - edge.a.x) / len };
    const at = cursor ? (cursor.x - edge.a.x) * n.x + (cursor.y - edge.a.y) * n.y : 1;
    const d = typedD != null ? (at < 0 ? -Math.abs(typedD) : Math.abs(typedD)) : at;
    if (Math.abs(d) < 1e-6) return { kind: 'none' };
    return { kind: 'guideLine', a: { x: edge.a.x + n.x * d, y: edge.a.y + n.y * d }, b: { x: edge.b.x + n.x * d, y: edge.b.y + n.y * d }, distance: Math.abs(d) };
  }
  const at = typedD != null ? along(start, cursor, Math.abs(typedD)) : cursor;
  if (!at || dist(start, at) < 1e-6) return { kind: 'none' };
  return { kind: 'guidePoint', from: start, at, distance: dist(start, at) };
}

/** The shape as it stands with the cursor (for the preview), and whether it is closed. */
export function preview(tool: DirectTool, pts: readonly Vec2[], cursor: Vec2 | null): { pts: Vec2[]; closed: boolean } {
  if (!pts.length || !cursor) return { pts: [...pts], closed: false };
  if (tool === 'arc') return pts.length === 1 ? { pts: [pts[0], cursor], closed: false } : { pts: arcPts(pts[0], arcMiddle(pts[0], pts[1], bulgeOf(pts[0], pts[1], cursor)), pts[1]), closed: false };
  if (tool === 'rect') return { pts: rect(pts[0], cursor), closed: true };
  if (tool === 'circle') { const r = dist(pts[0], cursor); return r > 1e-6 ? { pts: circlePts(pts[0], r), closed: true } : { pts: [], closed: false }; }
  return { pts: [...pts, cursor], closed: false };
}
