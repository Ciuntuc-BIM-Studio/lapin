import { afterEach, describe, expect, it } from 'vitest';
import { useUi } from '../../app/store';
import { planRegionFromRoomTool, setShiftHeldForTest, usePlanRegionTool } from './planRegions';

/** From room with several rooms (decision 4126): Shift-clicks gather rooms, the click without Shift makes one region of all. */
describe('plan region from rooms', () => {
  afterEach(() => { setShiftHeldForTest(false); usePlanRegionTool.setState({ rooms: [], face: 'outside' }); });

  it('gathers Shift-clicked rooms and makes one region of them all with the last plain click', async () => {
    useUi.setState({ view: 'plan' });
    const calls: [string, Record<string, unknown> | undefined][] = [];
    const ctx = { storeyId: 's', viewId: 'v', execute: async (c: string, a?: Record<string, unknown>) => { calls.push([c, a]); return { ids: ['r'] }; } };
    setShiftHeldForTest(true);
    await planRegionFromRoomTool.complete!({ points: [{ x: 1, y: 1 }] }, ctx);
    await planRegionFromRoomTool.complete!({ points: [{ x: 5, y: 1 }] }, ctx);
    expect(calls).toHaveLength(0);
    expect(usePlanRegionTool.getState().rooms).toHaveLength(2);
    // The picked rooms show on the plan as crosses.
    const g = planRegionFromRoomTool.gesture;
    expect(g?.kind === 'point' && g.ghost ? g.ghost({ x: 0, y: 0 }).length : 0).toBe(4);
    setShiftHeldForTest(false);
    usePlanRegionTool.setState({ face: 'centre' });
    await planRegionFromRoomTool.complete!({ points: [{ x: 9, y: 1 }] }, ctx);
    expect(calls).toEqual([['architecture.planRegionFromRooms', { viewId: 'v', at: [[1, 1], [5, 1], [9, 1]], face: 'centre' }]]);
    expect(usePlanRegionTool.getState().rooms).toHaveLength(0);
  });

  it('makes a region of one room with a plain click, as before', async () => {
    useUi.setState({ view: 'plan' });
    const calls: unknown[] = [];
    await planRegionFromRoomTool.complete!({ points: [{ x: 2, y: 3 }] }, { storeyId: 's', viewId: 'v', execute: async (c, a) => { calls.push([c, a]); return null; } });
    expect(calls).toEqual([['architecture.planRegionFromRooms', { viewId: 'v', at: [[2, 3]], face: 'outside' }]]);
  });
});
