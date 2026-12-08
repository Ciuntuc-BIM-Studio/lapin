/**
 * A shop drawing's view turned on the paper (in-app report 244, decision 1630): an element view (`of: {element, role}`, not the
 * iso) keeps `of.turn`, degrees anticlockwise; the engine turns its drawing on screen, on its sheet, in the PDF and the DXF, and
 * lays the drawing's sheet out again round it (`elementView.turn`, one undo step). The view's toolbar and a right-click on its
 * viewport on a sheet offer the same turns.
 */

import type { NodeDto } from '../engine/protocol';
import { execute } from '../engine/session';
import { ask, numberField } from '../shell/AskBox';
import type { MenuItem } from '../shell/ContextMenu';
import { normalizeDeg } from './orientation';

const ofOf = (node: NodeDto | undefined | null): Record<string, unknown> | null => {
  const of = node?.props.of;
  return of && typeof of === 'object' && !Array.isArray(of) ? (of as Record<string, unknown>) : null;
};

/** Whether a view is an element view that turns: one of a part (a shop drawing's), not its iso. */
export function turnableElementView(node: NodeDto | undefined | null): boolean {
  const of = ofOf(node);
  return node?.type === 'LapinView' && !!of && typeof of.element === 'string' && typeof of.role === 'string' && of.role !== 'iso';
}

/** The turn (degrees anticlockwise, in (−180°, 180°]) an element view's drawing takes; 0 when it has none. */
export function elementViewTurn(node: NodeDto | undefined | null): number {
  const t = ofOf(node)?.turn;
  return typeof t === 'number' && Number.isFinite(t) ? normalizeDeg(t) : 0;
}

/** The view turned by some degrees (anticlockwise) more, or to an angle. */
export const turnBy = (viewId: string, by: number) => execute('elementView.turn', { viewId, by });
export const turnTo = (viewId: string, angle: number | null) => execute('elementView.turn', { viewId, angle });

/** The menu's turns: a quarter either way, a half, an angle typed, and back to not turned. */
export function turnItems(viewId: string, node: NodeDto | undefined | null): MenuItem[] {
  if (!turnableElementView(node)) return [];
  const turn = elementViewTurn(node);
  return [
    { label: 'Turn view 90° anticlockwise', onSelect: () => void turnBy(viewId, 90) },
    { label: 'Turn view 90° clockwise', onSelect: () => void turnBy(viewId, -90) },
    { label: 'Turn view 180°', onSelect: () => void turnBy(viewId, 180) },
    { label: 'Turn view by an angle…', onSelect: async () => {
      const v = await ask('Turn view', [numberField('angle', 'Turn (° anticlockwise)', Math.round(turn * 1e6) / 1e6)]);
      if (v && Number.isFinite(Number(v.angle))) void turnTo(viewId, Number(v.angle));
    } },
    ...(Math.abs(turn) > 1e-9 ? [{ label: 'View not turned', onSelect: () => void turnTo(viewId, null) }] : []),
  ];
}
