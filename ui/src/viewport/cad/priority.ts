/**
 * A tool's priority points (ToolDef.priorityPoints, forum topic 451: an MEP run's ports): the one a plan's cursor is on, before
 * any other snap. Within `tolPx` screen pixels of the cursor, the nearest; a plan offers those of its storey and those of none.
 */

import type { PriorityPoint, Vec2 } from '../../platform/module';
import type { Aimed } from './aim';

/** How near (screen px) the cursor must come to a priority point to take it: a little more than an object snap's 10 px. */
export const PRIORITY_REACH_PX = 14;

export function priorityAt<P extends PriorityPoint>(points: readonly P[], raw: Vec2, storeyId: string | null, pxPerMetre: number, tolPx = PRIORITY_REACH_PX): P | null {
  let best: P | null = null, bd = tolPx;
  for (const p of points) {
    if (storeyId && p.storeyId && p.storeyId !== storeyId) continue;
    const d = Math.hypot(p.at.x - raw.x, p.at.y - raw.y) * pxPerMetre;
    if (d < bd - 1e-9) { bd = d; best = p; }
  }
  return best;
}

/**
 * The priority point nearest the cursor on the screen within `tol` px, or null; `project` puts a model point on the screen
 * (null when it cannot be shown). Nothing in front hides a point: what stands before a port does not stop it being taken.
 * Of two at the same place on the screen (a box's top and bottom ports seen from above), the nearer the camera is not known
 * here: the first listed wins, which the caller orders.
 */
export function nearestOnScreen<P extends PriorityPoint>(points: readonly P[], cursor: { x: number; y: number }, project: (p: PriorityPoint['at']) => { x: number; y: number } | null, tol: number): P | null {
  let best: P | null = null, bd = tol;
  for (const p of points) {
    const s = project(p.at);
    if (!s) continue;
    const d = Math.hypot(s.x - cursor.x, s.y - cursor.y);
    if (d < bd - 1e-9) { bd = d; best = p; }
  }
  return best;
}

/** The point aimed at a priority point: exactly there, named, with no guide. */
export const aimedAt = (p: PriorityPoint, raw: Vec2): Aimed => ({ point: { x: p.at.x, y: p.at.y }, raw, kind: 'point', guides: [], exact: true, named: p.label });
