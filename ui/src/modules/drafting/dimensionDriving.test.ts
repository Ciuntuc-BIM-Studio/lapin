import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto } from '../../engine/protocol';

const engine = vi.hoisted(() => ({ execute: vi.fn(async () => ({})), query: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { drivingItems, eqItems, holdsOnDrafts } from './dimensionMenu';

const vertex = (element: string, index: number) => ({ kind: 'vertex', element, index });
const dim = (id: string, pts: number[][], refs: Record<string, string | number>[] | undefined, extra: Record<string, number | boolean> = {}): NodeDto => ({
  id, type: 'IfcAnnotation', name: id, parentId: null, px: 0, py: 0, editable: true, module: null, storeyId: null,
  props: { predefinedType: 'DIMENSION', pts, at: [0, -1], ...(refs ? { refs } : {}), ...extra },
});

/** Draft dimensions in a sketch (decision 3804, stage U6): Make driving, and EQ kept by the sketch. */
describe('a Draft dimension on drafted points', () => {
  beforeEach(() => engine.execute.mockClear());

  it('offers Make driving for two points both on drafted points, and runs studio.makeDriving', async () => {
    const d = dim('d', [[0, 0], [2.4, 0]], [vertex('p', 0), vertex('p', 1)]);
    expect(holdsOnDrafts(d)).toBe(true);
    const items = drivingItems([d], true);
    expect(items.map((i) => i.label)).toEqual(['Make driving']);
    items[0].onSelect?.();
    expect(engine.execute).toHaveBeenCalledWith('studio.makeDriving', { id: 'd' });
  });

  it('offers nothing on an element\'s dimension, a string, or without Studio', () => {
    expect(drivingItems([dim('w', [[0, 0], [2, 0]], [{ kind: 'edge', element: 'wall' }, vertex('p', 0)])], true)).toEqual([]);
    expect(drivingItems([dim('s', [[0, 0], [1, 0], [2, 0]], [vertex('p', 0), vertex('p', 1), vertex('p', 2)])], true)).toEqual([]);
    expect(drivingItems([dim('d', [[0, 0], [2, 0]], [vertex('p', 0), vertex('p', 1)])], false)).toEqual([]);
  });

  it('EQ on a string on drafted points is kept by the sketch; on elements it stays the one-off spacing', () => {
    const kept = dim('k', [[0, 0], [1, 0], [3, 0]], [vertex('p', 0), vertex('p', 1), vertex('p', 2)]);
    eqItems([kept], true)[0].onSelect?.();
    expect(engine.execute).toHaveBeenLastCalledWith('studio.dimensionEq', { id: 'k', on: true });
    const walls = dim('w', [[0, 0], [1, 0], [3, 0]], [{ kind: 'edge', element: 'a' }, { kind: 'edge', element: 'b' }, { kind: 'edge', element: 'c' }]);
    eqItems([walls], true)[0].onSelect?.();
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.setDimensionEq', { id: 'w', on: true });
    eqItems([kept], false)[0].onSelect?.();
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.setDimensionEq', { id: 'k', on: true });
  });
});
