/**
 * A chain tool's run (a wall, a beam, a strip footing drawn piece after piece; forum topic 373, decision 1121): where it began and
 * how many pieces it made, so that a click back on its first point, the C letter or the snap marker's "Close" closes the perimeter
 * (the last piece ends on the first point and the chain ends there), and a right-click ends it as Enter does. One rule for the
 * plan, the drawings and the 3D view; kept apart from the views so it is tested on its own.
 */

import { create } from 'zustand';
import type { Gesture, Vec2 } from '../platform/module';

/** A chain in progress: its first point and the pieces made since. */
export interface ChainRun { first: Vec2; pieces: number }

/** A twoPoints gesture that goes on from each end (a chain tool). */
export const isChain = (g: Gesture | undefined | null): boolean => !!g && g.kind === 'twoPoints' && !!g.repeat;

/** A chain tool's arc gesture whose end the chain goes on from (3-point, centre, tangent; not 2 tangents + point). */
export const isArcChain = (g: Gesture | undefined | null): boolean =>
  !!g && g.kind === 'threePoints' && !!g.arc && !!g.chain && g.arcMode !== 'tanTanPt';

/** A gesture of a chain tool that goes on from its last piece, a straight piece or an arc. */
export const isMixedChain = (g: Gesture | undefined | null): boolean => isChain(g) || isArcChain(g);

const near = (a: Vec2, b: Vec2, tol: number) => Math.hypot(a.x - b.x, a.y - b.y) < tol;

/** The point the chain would close on now: its first point, once two pieces are made (a third closes the outline), else null. */
export function closeTarget(run: ChainRun | null | undefined, pts: readonly Vec2[]): Vec2 | null {
  return run && run.pieces >= 2 && pts.length === 1 && !near(run.first, pts[0], 1e-9) ? run.first : null;
}

/** What a click does to a chain: the run after it, the points held, the piece made (null: none yet) and whether it closed the chain. */
export interface ChainStep { run: ChainRun | null; pts: Vec2[]; done: [Vec2, Vec2] | null; closed: boolean }

/** A click at `p` (`tol`: how near the first point closes, m). */
export function chainClick(run: ChainRun | null | undefined, pts: readonly Vec2[], p: Vec2, tol: number): ChainStep {
  if (!pts.length) return { run: { first: p, pieces: 0 }, pts: [p], done: null, closed: false };
  const first = closeTarget(run, pts);
  if (first && near(first, p, tol)) return { run: null, pts: [], done: [pts[0], first], closed: true };
  // A click on the end it goes on from makes no piece of no length: a double-click's second click (it then ends the chain, decision 1195).
  if (near(pts[pts.length - 1], p, tol)) return { run: run ?? { first: pts[0], pieces: 0 }, pts: [...pts], done: null, closed: false };
  return { run: { first: run?.first ?? pts[0], pieces: (run?.pieces ?? 0) + 1 }, pts: [p], done: [pts[0], p], closed: false };
}

/** Closing asked (C, or the context of a right-click): the last piece to the first point; null when the chain cannot close yet. */
export function chainCloseStep(run: ChainRun | null | undefined, pts: readonly Vec2[]): ChainStep | null {
  const first = closeTarget(run, pts);
  return first ? { run: null, pts: [], done: [pts[0], first], closed: true } : null;
}

/**
 * The view in front's chain, for the keys: whether it can close now (the C letter is the tool's then), and a counter the view
 * watches for C pressed.
 */
export const useChainClose = create<{ closable: boolean; asks: number }>(() => ({ closable: false, asks: 0 }));

export function setChainClosable(closable: boolean): void {
  if (useChainClose.getState().closable !== closable) useChainClose.setState({ closable });
}

/** C pressed while a chain can close. */
export function askChainClose(): void {
  useChainClose.setState((s) => ({ asks: s.asks + 1 }));
}

/**
 * The letters a tool takes as options now (keys.ts): its own, and C for a chain that can close (a tool's own C wins).
 * `take` says what one does.
 */
export function chainLetters(tool: { gesture?: Gesture; letters?: { keys: () => string; take: (key: string) => void } } | null | undefined): { keys: string; take: (key: string) => void } | null {
  if (!tool) return null;
  const own = tool.letters?.keys() ?? '';
  const close = isMixedChain(tool.gesture) && useChainClose.getState().closable && !own.includes('C');
  const keys = own + (close ? 'C' : '');
  if (!keys) return null;
  return { keys, take: (k) => { if (close && k === 'C') askChainClose(); else tool.letters?.take(k); } };
}
