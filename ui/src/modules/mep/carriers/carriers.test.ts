import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../../engine/protocol';
import { carrierEnd, fillText, sizeLabel, step45, typeArg } from './carriers';

const carrier = (id: string, points: number[][], storeyId = 's1'): NodeDto =>
  ({ id, type: 'IfcCableCarrierSegment', name: id, parentId: null, px: 0, py: 0, props: { points }, editable: true, module: 'mep', storeyId }) as unknown as NodeDto;

describe('a cable carrier drawn', () => {
  it('lays each leg at the nearest 45° step from the last point', () => {
    expect(step45([{ x: 0, y: 0 }], { x: 3, y: 0.4 })).toEqual({ x: 3, y: 0 });
    const d = step45([{ x: 1, y: 1 }], { x: 3, y: 3.3 });
    expect(d.x - 1).toBeCloseTo(d.y - 1, 6);
    expect(step45([{ x: 0, y: 0 }], { x: -0.2, y: 2 })).toEqual({ x: 0, y: 2 });
    expect(step45([], { x: 2, y: 1 })).toEqual({ x: 2, y: 1 });
  });

  it('joins the carrier its end lands on, on its own storey', () => {
    const cs = [carrier('a', [[0, 0], [4, 0]]), carrier('b', [[0, 1], [4, 1]], 's2')];
    expect(carrierEnd(cs, { x: 2, y: 0.1 }, 0.3, 's1')).toEqual({ carrierId: 'a', at: [2, 0.1] });
    expect(carrierEnd(cs, { x: 2, y: 0.9 }, 0.3, 's1')).toBeUndefined();
    expect(carrierEnd(cs, { x: 2, y: 0.9 }, 0.3, 's2')?.carrierId).toBe('b');
  });

  it('names its type, size and fill', () => {
    expect(typeArg('preset:trunking40x40')).toEqual({ preset: 'trunking40x40' });
    expect(typeArg('abc')).toEqual({ typeId: 'abc' });
    expect(sizeLabel('perforated', 0.2, 0.06, 0)).toBe('200×60');
    expect(sizeLabel('conduit', 0, 0, 0.02)).toBe('Ø20');
    expect(fillText(null)).toBe('no cables');
    expect(fillText({ percent: 38.24, limit: 45, over: false, count: 3, cableIds: [], size: '40×40', kind: 'trunking' })).toBe('38.2 % of 45 % · 3 cables');
  });
});

describe("a cable carrier's levels and ends in Properties and on its grips", () => {
  it('reads each point\'s own level, null where it takes the elevation, and changes one', async () => {
    const { carrierLevels, withLevel } = await import('./carriers');
    const n = { ...carrier('a', [[0, 0], [4, 0], [4, 3]]), props: { points: [[0, 0], [4, 0], [4, 3]], levels: [null, 3, 3] } } as unknown as NodeDto;
    expect(carrierLevels(n)).toEqual([null, 3, 3]);
    expect(carrierLevels(carrier('b', [[0, 0], [1, 0]]))).toEqual([null, null]);
    expect(withLevel([null, 3, 3], 2, null)).toEqual([null, 3, null]);
  });

  it('offers to join the carrier passing by its end, or to let go of the one it is joined to', async () => {
    const { endJoin } = await import('./carriers');
    const trunk = carrier('t', [[0, 0], [6, 0]]);
    const branch = carrier('b', [[2, -0.3], [2, -3]]);
    const nodes = new Map([[trunk.id, trunk], [branch.id, branch]]);
    expect(endJoin(branch, 'start', nodes, [])).toEqual({ near: 't' });
    expect(endJoin(branch, 'end', nodes, [])).toEqual({});
    expect(endJoin(branch, 'start', nodes, [{ class: 'IfcRelConnectsPorts', relating: 'b', related: ['t'] }])).toEqual({ joined: 't' });
  });
});
