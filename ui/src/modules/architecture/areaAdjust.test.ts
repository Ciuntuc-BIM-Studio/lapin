import { describe, expect, it } from 'vitest';

/**
 * Area plans, stage 3 (docs/plan-area-plans.md, forum topic 385): a region drawn over the selected area is added to it or taken
 * out of it, one command each; with no area selected nothing is sent.
 */
describe('area adjustments', () => {
  it('adds or subtracts the region drawn over the selected area, and sends nothing without one', async () => {
    const { areaAdd, areaSubtract } = await import('./areaTools');
    const { useUi } = await import('../../app/store');
    const { useSession } = await import('../../engine/session');
    const nodes = new Map(useSession.getState().nodes);
    nodes.set('a1', { id: 'a1', type: 'LapinArea', name: 'Gross', parentId: null, props: { auto: true } } as never);
    nodes.set('w1', { id: 'w1', type: 'IfcWall', name: 'Wall', parentId: null, props: {} } as never);
    useSession.setState({ nodes });
    const sent: [string, Record<string, unknown>][] = [];
    const ctx = { storeyId: 's', viewId: 'v', execute: async (c: string, a: Record<string, unknown>) => { sent.push([c, a]); return null; } };
    const square = [{ x: 0, y: 0 }, { x: 2, y: 0 }, { x: 2, y: 1 }, { x: 0, y: 1 }];

    useUi.setState({ selection: 'w1', selected: ['w1'] });
    await areaAdd.complete!({ points: square }, ctx as never);
    expect(sent).toEqual([]);

    useUi.setState({ selection: 'a1', selected: ['w1', 'a1'] });
    await areaAdd.complete!({ points: square }, ctx as never);
    await areaSubtract.complete!({ points: square }, ctx as never);
    expect(sent).toEqual([
      ['architecture.adjustArea', { id: 'a1', op: 'add', points: [[0, 0], [2, 0], [2, 1], [0, 1]] }],
      ['architecture.adjustArea', { id: 'a1', op: 'subtract', points: [[0, 0], [2, 0], [2, 1], [0, 1]] }],
    ]);
    // Two points are not a region.
    await areaAdd.complete!({ points: square.slice(0, 2) }, ctx as never);
    expect(sent).toHaveLength(2);
    useUi.setState({ selection: null, selected: [] });
  });
});
