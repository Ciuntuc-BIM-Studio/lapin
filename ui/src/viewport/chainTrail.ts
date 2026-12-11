/**
 * A chain tool's trail (forum topic 477, issue 206): each piece a running chain made, with where the reference point (the dot the
 * next piece is measured from) was before it, so that an Undo of that piece, or Backspace, puts the dot back at the piece's
 * start and the user goes on from there. Kept apart from the views so it is tested on its own.
 *
 * `seq` is the session's edit counter (engine/session.ts editSequence) after the piece's edit: an Undo that comes while the counter
 * still reads that was of that piece alone. Any other edit in between makes the entry stale, and the tool is left as it is.
 */

import { create } from 'zustand';
import type { Vec2 } from '../platform/module';
import type { ChainRun } from './chainClose';

/** One piece made by a running chain. */
export interface TrailEntry {
  /** The piece's start: where the reference point goes back to. */
  from: Vec2;
  /** The piece's end: where the reference point was after it. */
  to: Vec2;
  /** The start of the piece before this one (the angle is measured from it), null for the first piece. */
  prev: Vec2 | null;
  /** The chain's run before the piece (its first point and pieces made), for closing the perimeter. */
  run: ChainRun | null;
  /** The tangent the piece went on from before it (the tangent method's), when there was one. */
  dir?: Vec2 | null;
  /** The edit counter after the piece's edit. */
  seq: number;
}

/** The trail is capped: a chain longer than this forgets its oldest pieces (they stay in the undo history). */
export const TRAIL_MAX = 500;

export const trailPush = (trail: readonly TrailEntry[], e: TrailEntry): TrailEntry[] => [...trail, e].slice(-TRAIL_MAX);

/** The piece an edit counter reads as the last edit of (the trail's top, when nothing else was edited after it); null otherwise. */
export function trailTop(trail: readonly TrailEntry[], seq: number): TrailEntry | null {
  const top = trail[trail.length - 1];
  return top && top.seq === seq ? top : null;
}

/**
 * An Undo came with the counter at `seqBefore` (and reads `seqAfter` now): the trail without its top and that piece when the Undo was
 * of it, the piece before it now the top (the model stands as after that piece, so another Undo is of it too); else the trail as it
 * is and null (an Undo of something else leaves the tool as it is).
 */
export function trailUndone(trail: readonly TrailEntry[], seqBefore: number, seqAfter: number): { trail: TrailEntry[]; entry: TrailEntry | null } {
  const top = trailTop(trail, seqBefore);
  if (!top) return { trail: [...trail], entry: null };
  const rest = trail.slice(0, -1);
  const last = rest[rest.length - 1];
  if (last) rest[rest.length - 1] = { ...last, seq: seqAfter };
  return { trail: rest, entry: top };
}

/** What Backspace does to a chain tool: undo its last piece (`undo`), drop the start point it has no piece from (`drop`), or nothing. */
export type ChainBack = 'undo' | 'drop' | 'none';
export function chainBackAction(trail: readonly TrailEntry[], seq: number, held: number): ChainBack {
  if (trailTop(trail, seq)) return 'undo';
  return trail.length === 0 && held === 1 ? 'drop' : 'none';
}

/**
 * Backspace over the plan or drawing, for the keys (app/keys.ts): whether the view in front can take a point back now (the tool has
 * placed points and nothing typed is in the way), and a counter the view watches for Backspace pressed.
 */
export const useChainBack = create<{ available: boolean; asks: number }>(() => ({ available: false, asks: 0 }));

export function setChainBackAvailable(available: boolean): void {
  if (useChainBack.getState().available !== available) useChainBack.setState({ available });
}

/** Backspace pressed while a view can take a point back. */
export function askChainBack(): void {
  useChainBack.setState((s) => ({ asks: s.asks + 1 }));
}
