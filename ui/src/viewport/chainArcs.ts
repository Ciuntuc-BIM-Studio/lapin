/**
 * A mixed chain (forum topic 477): a chain tool (wall, beam, strip footing, room divider, curtain wall) goes on from the end of an arc
 * as it does from the end of a straight piece, so lines and arcs follow one another and C closes the loop. The rules, kept apart from
 * the view so they are tested on their own:
 *  - what a chain does after a piece (the run, the dot, the tangent the next piece goes on from, the point its angle is measured from);
 *  - when a change of method keeps the dot (between pieces), and what Backspace takes back in the middle of an arc.
 * The angle of the next piece is measured from the arc's end tangent (chainPrev is a point behind the dot on that tangent), for a
 * straight piece from its start, as before (decision 738). C closes with a straight piece, whatever the method then in the bar.
 */
import type { Gesture, Vec2 } from '../platform/module';
import { arcLength, tangentAt, riseThrough } from './arc';
import { type ChainRun, isMixedChain } from './chainClose';
export { isArcChain, isMixedChain } from './chainClose';

const unit = (v: Vec2): Vec2 | null => { const l = Math.hypot(v.x, v.y); return l < 1e-12 ? null : { x: v.x / l, y: v.y / l }; };

/** The direction a piece (`points`: its start and end, then the point an arc passes through) leaves its end in. */
export function endDirection(points: readonly Vec2[]): Vec2 | null {
  const [a, b, m] = points;
  if (!a || !b) return null;
  if (m) {
    const arc = { a, b, rise: riseThrough(a, b, m) };
    const d = tangentAt(arc, arcLength(arc));
    if (Number.isFinite(d.x) && Number.isFinite(d.y)) return unit(d);
  }
  return unit({ x: b.x - a.x, y: b.y - a.y });
}

/** What the chain holds once an arc piece (or a straight piece made under an arc method, as the closing one) is in. */
export interface PieceTail { run: ChainRun; held: Vec2; dir: Vec2 | null; prev: Vec2 }

/** `points`: the piece's start and end (and the point an arc passes through); `run`: the chain's run before it. */
export function pieceTail(run: ChainRun | null | undefined, points: readonly Vec2[]): PieceTail {
  const [a, b] = points;
  const base = run ?? { first: a, pieces: 0 };
  const dir = endDirection(points);
  // The point the next piece's angle is measured from: behind the end, on the tangent (the chord when there is none).
  const prev = dir ? { x: b.x - dir.x, y: b.y - dir.y } : a;
  return { run: { first: base.first, pieces: base.pieces + 1 }, held: b, dir, prev };
}

/** The run a trail entry stands for before a piece: the chain's own, or one that holds only the start (so an Undo leaves the dot a dot). */
export const runBefore = (run: ChainRun | null | undefined, start: Vec2): ChainRun => run ?? { first: start, pieces: 0 };

/**
 * A method was chosen (or changed) with `pts` placed: the dot stays when the chain is running, only its end is held and the new
 * method is one the chain goes on with; anything else starts over.
 */
export const keepsDot = (run: ChainRun | null | undefined, pts: readonly Vec2[], g: Gesture | undefined | null): boolean =>
  !!run && pts.length === 1 && isMixedChain(g);

/**
 * Backspace in the middle of a piece: the points left. In the Centre method of a running chain the points are the centre and the dot
 * (the dot is where the arc starts), so the centre goes and the dot stays; else the last point goes.
 */
export function pointsBack(pts: readonly Vec2[], running: boolean, centre: boolean): Vec2[] {
  if (running && centre && pts.length === 2) return [pts[1]];
  return pts.slice(0, -1);
}
