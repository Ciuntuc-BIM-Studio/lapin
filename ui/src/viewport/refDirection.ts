/**
 * Parallel and Perpendicular to a picked edge (forum topic 358, decision 1085; Archicad's Parallel and Perpendicular in its
 * Pet Palette). While a line-based tool or a line command draws in a plan (a wall, a beam, a line, a polyline, a slab's outline…),
 * the drawing methods palette's two buttons, or their commands, arm a one-shot lock: the next click picks a straight edge (a
 * wall's side or axis, a drafted line, a polyline's side, a slab's edge, a side already drawn), and the segment being drawn
 * is then held parallel or perpendicular to it from its last point, its length clicked or typed. The lock lasts for that one
 * segment: once the next point is placed it lets go, so each segment of a chain can take its own reference, and the other
 * methods (an arc after it, tangent) go on as before. The rule here is pure; PlanView picks the edge and holds the cursor.
 */

import { create } from 'zustand';
import type { Vec2 } from '../platform/module';
import type { Shape } from './cad/shapes';
import { notify, useUi } from '../app/store';
import { findTool } from '../platform/modules';
import { useCad } from './cad/session';

export type RefKind = 'parallel' | 'perpendicular';

export interface RefLock { kind: RefKind; /** The unit direction the segment is held to. */ dir: Vec2; /** The edge picked, drawn while the lock holds. */ a: Vec2; b: Vec2 }

interface RefState { arming: RefKind | null; lock: RefLock | null }
export const useRefDirection = create<RefState>(() => ({ arming: null, lock: null }));

/** The gestures it serves: those that draw straight segments from a last point. */
export const takesRefDirection = (kind: string | undefined): boolean => kind === 'twoPoints' || kind === 'polyline' || kind === 'polygon';
/** The CAD commands it serves. */
export const REF_COMMANDS: readonly string[] = ['LINE', 'PLINE'];

/** Whether the tool or command on draws straight segments, so Parallel and Perpendicular are offered. */
export function servesRefDirection(tool: string | null, command: string | null): boolean {
  return takesRefDirection(findTool(tool)?.gesture?.kind) || (!!command && REF_COMMANDS.includes(command));
}

/** The palette button or its command: arms the pick (pressed again, or the other one's lock on: it lets go or swaps). */
export function armRefDirection(kind: RefKind): void {
  if (!servesRefDirection(useUi.getState().tool, useCad.getState().command)) {
    notify('Parallel and Perpendicular work while a tool or command draws straight segments in a plan (a wall, a beam, a line, a polyline, an outline).');
    return;
  }
  const s = useRefDirection.getState();
  if (s.arming === kind || s.lock?.kind === kind) { clearRefDirection(); return; }
  useRefDirection.setState({ arming: kind, lock: null });
  notify(kind === 'parallel' ? 'Parallel: click the edge to draw parallel to.' : 'Perpendicular: click the edge to draw perpendicular to.');
}

export function clearRefDirection(): void {
  const s = useRefDirection.getState();
  if (s.arming || s.lock) useRefDirection.setState({ arming: null, lock: null });
}

/** The unit direction a segment is held to by the edge a→b: along it, or square to it; null for an edge of no length. */
export function refDir(a: Vec2, b: Vec2, kind: RefKind): Vec2 | null {
  const dx = b.x - a.x, dy = b.y - a.y, d = Math.hypot(dx, dy);
  if (d < 1e-9) return null;
  return kind === 'parallel' ? { x: dx / d, y: dy / d } : { x: -dy / d, y: dx / d };
}

/** The straight sides of shapes (lines, polylines' sides, closed ones' closing side); points and curves are not edges. */
export function shapeSegments(shapes: readonly Shape[]): { a: Vec2; b: Vec2 }[] {
  const out: { a: Vec2; b: Vec2 }[] = [];
  for (const s of shapes) {
    if (s.type === 'line') { if (Math.hypot(s.b.x - s.a.x, s.b.y - s.a.y) > 1e-9) out.push({ a: s.a, b: s.b }); }
    else if (s.type === 'polyline') {
      const n = s.pts.length;
      for (let i = 0; i + 1 < n + (s.closed ? 1 : 0); i++) {
        const a = s.pts[i], b = s.pts[(i + 1) % n];
        // A side bulged into an arc is not straight.
        if (s.bulges?.[i]) continue;
        if (Math.hypot(b.x - a.x, b.y - a.y) > 1e-9) out.push({ a, b });
      }
    }
  }
  return out;
}

/** The segment nearest `at` within `reach` (metres), or null. */
export function nearestSegment(at: Vec2, segs: readonly { a: Vec2; b: Vec2 }[], reach: number): { a: Vec2; b: Vec2 } | null {
  let best: { s: { a: Vec2; b: Vec2 }; d: number } | null = null;
  for (const s of segs) {
    const dx = s.b.x - s.a.x, dy = s.b.y - s.a.y, l2 = dx * dx + dy * dy;
    if (l2 < 1e-18) continue;
    const t = Math.max(0, Math.min(1, ((at.x - s.a.x) * dx + (at.y - s.a.y) * dy) / l2));
    const d = Math.hypot(at.x - (s.a.x + dx * t), at.y - (s.a.y + dy * t));
    if (d <= reach && (!best || d < best.d)) best = { s, d };
  }
  return best?.s ?? null;
}

/**
 * A click while armed: the edge under it is taken and the lock is on (true), or nothing there (false: the pick waits on).
 */
export function pickRefEdge(at: Vec2, segs: readonly { a: Vec2; b: Vec2 }[], reach: number): boolean {
  const kind = useRefDirection.getState().arming;
  if (!kind) return false;
  const e = nearestSegment(at, segs, reach);
  const dir = e ? refDir(e.a, e.b, kind) : null;
  if (!e || !dir) { notify('No straight edge there: click a wall, a line or an outline\'s side (Esc: no reference).'); return false; }
  useRefDirection.setState({ arming: null, lock: { kind, dir, a: e.a, b: e.b } });
  return true;
}

/** Whether the segment's start moved on (a point was placed, or the gesture ended): the one-shot lock lets go then. */
export function baseMoved(before: Vec2 | null, now: Vec2 | null): boolean {
  if (!before) return false;
  return !now || Math.hypot(now.x - before.x, now.y - before.y) > 1e-9;
}
