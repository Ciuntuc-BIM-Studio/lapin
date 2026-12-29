/**
 * A part's derived dimension strings on its element view (a shop drawing's front, top, end; decision 582): worked out on every
 * draw, so they are no element to select, but each can be dragged off its place. The engine keeps the move by the string's key on
 * the view (`drawing.moveDimension`, one undo step), so the string stays where it was put as the part changes; a right-click on a
 * moved one puts it back.
 */

import type { NodeDto } from '../engine/protocol';
import { execute } from '../engine/session';
import type { MenuItem } from '../shell/ContextMenu';
import type { MarkDto, Vec2 } from '../platform/module';
import { distToSegment } from './snap';

/** The key of a mark that is one of a view's part dimensions (`viewId:partdim:key`), or null. The runs' labels do not move. */
export function partDimKey(viewId: string, markId: string): string | null {
  const prefix = `${viewId}:partdim:`;
  if (!markId.startsWith(prefix)) return null;
  const key = markId.slice(prefix.length);
  return key && key !== 'holes:tags' ? key : null;
}

/** The part dimension whose lines pass nearest to `p` (within `tol`, view metres) on an element view, or null. */
export function partDimAt(viewId: string, p: Vec2, tol: number, marks: readonly MarkDto[] | undefined): { key: string; mark: MarkDto } | null {
  let best: { key: string; mark: MarkDto; d: number } | null = null;
  for (const m of marks ?? []) {
    const key = partDimKey(viewId, m.id);
    if (!key) continue;
    const s = m.segments;
    let d = Infinity;
    for (let k = 0; k + 3 < s.length; k += 4) d = Math.min(d, distToSegment(p, { x: s[k], y: s[k + 1] }, { x: s[k + 2], y: s[k + 3] }));
    if (d < tol && (!best || d < best.d)) best = { key, mark: m, d };
  }
  return best && { key: best.key, mark: best.mark };
}

/** Whether a string was moved by the user (the view keeps its move). */
export function partDimMoved(view: NodeDto | undefined | null, key: string): boolean {
  const moves = view?.props.partDimMoves;
  return !!moves && typeof moves === 'object' && !Array.isArray(moves) && key in (moves as Record<string, unknown>);
}

/** The string moved by `by` (view metres), added to what it was moved before. Nothing when it did not move. */
export function movePartDim(viewId: string, key: string, by: Vec2): Promise<unknown> | null {
  if (Math.hypot(by.x, by.y) < 1e-9) return null;
  return execute('drawing.moveDimension', { viewId, key, by: [by.x, by.y] });
}

/** A right-click on a part dimension: back where the engine puts it, when it was moved. */
export function partDimItems(viewId: string, key: string, view: NodeDto | undefined | null): MenuItem[] {
  return partDimMoved(view, key)
    ? [{ label: 'Dimension back in its place', onSelect: () => void execute('drawing.moveDimension', { viewId, key, reset: true }) }]
    : [];
}
