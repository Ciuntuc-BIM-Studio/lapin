/** WIPEOUT and WIPEOUTFRAME (in-app report #310): a polygon or a closed shape made a wipeout; the project's frames 0, 1 or 2. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), query: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, feedPoint, startCommand, submit, useCad } from './session';
import { frameValue, makesWipeout, wipeoutDrawArgs } from './wipeout';

const P = (x: number, y: number): Vec2 => ({ x, y });
let under: { id: string; shape: never } | null = null;

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockImplementation(() => Promise.resolve({ ids: ['w1'] }));
  engine.query.mockReset();
  engine.query.mockImplementation(() => Promise.resolve({ value: 1 }));
  cancel(true);
  under = null;
  useCad.setState({ layer: 'A-MASK', host: { viewId: 'v', pickDraft: () => under, pickAny: () => null, shapeOf: () => null }, history: [] });
});

describe('the WIPEOUT helpers', () => {
  it('reads WIPEOUTFRAME as AutoCAD does: 0 off, 1 on, 2 display only', () => {
    expect(frameValue('0')).toBe(0);
    expect(frameValue('off')).toBe(0);
    expect(frameValue(1)).toBe(1);
    expect(frameValue('ON')).toBe(1);
    expect(frameValue('2')).toBe(2);
    expect(frameValue('d')).toBe(2);
    expect(frameValue('3')).toBeNull();
    expect(frameValue('maybe')).toBeNull();
  });
  it('draws a closed polygon with the wipeout fill, on the current layer; none for fewer than three points or no area', () => {
    expect(wipeoutDrawArgs('v', 'A', [P(0, 0), P(2, 0), P(2, 1)])).toEqual({ viewId: 'v', layer: 'A', shapes: [{ type: 'polyline', pts: [[0, 0], [2, 0], [2, 1]], closed: true }], infill: { wipeout: true } });
    expect(wipeoutDrawArgs('v', 'A', [P(0, 0), P(2, 0)])).toBeNull();
    expect(wipeoutDrawArgs('v', 'A', [P(0, 0), P(1, 0), P(2, 0)])).toBeNull();
  });
  it('makes a wipeout of a closed shape only', () => {
    expect(makesWipeout({ type: 'polyline', pts: [[0, 0], [1, 0], [1, 1]], closed: true })).toBe(true);
    expect(makesWipeout({ type: 'circle', c: [0, 0], r: 1 })).toBe(true);
    expect(makesWipeout({ type: 'polyline', pts: [[0, 0], [1, 0], [1, 1]], closed: false })).toBe(false);
    expect(makesWipeout({ type: 'line', a: [0, 0], b: [1, 0] })).toBe(false);
  });
});

describe('WIPEOUT', () => {
  it('takes points and Enter draws the wipeout', async () => {
    await startCommand('WIPEOUT');
    await feedPoint(P(0, 0));
    await feedPoint(P(3, 0));
    await feedPoint(P(3, 2));
    await submit('');
    expect(engine.execute).toHaveBeenCalledWith('drafting.draw', { viewId: 'v', layer: 'A-MASK', shapes: [{ type: 'polyline', pts: [[0, 0], [3, 0], [3, 2]], closed: true }], infill: { wipeout: true } });
    expect(useCad.getState().step).toBeNull();
  });

  it('P makes a clicked closed shape a wipeout, and refuses an open one', async () => {
    await startCommand('WIPEOUT');
    await submit('P');
    under = { id: 'open', shape: { type: 'polyline', pts: [P(0, 0), P(1, 0), P(1, 1)], closed: false } as never };
    await feedPoint(P(0.5, 0));
    expect(engine.execute).not.toHaveBeenCalled();
    under = { id: 'sq', shape: { type: 'polyline', pts: [P(0, 0), P(1, 0), P(1, 1), P(0, 1)], closed: true } as never };
    await feedPoint(P(0.5, 0));
    expect(engine.execute).toHaveBeenCalledWith('drafting.updateDraft', { ids: ['sq'], infill: { wipeout: true } });
  });

  it('F and WIPEOUTFRAME set the project\'s frames', async () => {
    await startCommand('WIPEOUT');
    await submit('F');
    expect(useCad.getState().step?.prompt).toContain('<1>');
    await submit('OFF');
    expect(engine.execute).toHaveBeenCalledWith('drafting.setWipeoutFrame', { value: 0 });
    engine.execute.mockClear();
    await startCommand('WIPEOUTFRAME');
    await submit('2');
    expect(engine.execute).toHaveBeenCalledWith('drafting.setWipeoutFrame', { value: 2 });
    expect(useCad.getState().step).toBeNull();
  });
});
