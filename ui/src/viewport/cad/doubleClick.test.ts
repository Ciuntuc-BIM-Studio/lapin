/**
 * Double-click finishes drawing (in-app report #233, decision 1195): the second click of a double-click places nothing, and the
 * double-click ends the command's polyline, spline or chain as Enter does. Create similar's pen (decision 1196) goes with the shapes.
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, doubleClickStep, feedPoint, finishesOnDoubleClick, isSecondClick, penArgs, startCommand, startSimilar, useCad } from './session';

const P = (x: number, y: number): Vec2 => ({ x, y });
const draws = () => engine.execute.mock.calls.filter(([cmd]) => cmd === 'drafting.draw').map(([, a]) => a as { shapes: { type: string; pts?: number[][] }[]; color?: string; weight?: number; lineType?: string; layer?: string });

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockImplementation(() => Promise.resolve({ ids: ['x'] }));
  cancel(true);
  // 100 px a metre: 6 px are 6 cm.
  useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null, pxPerMetre: () => 100 }, history: [], pen: null, layer: '0', fill: null, role: '' });
});

describe('the second click of a double-click', () => {
  it('is one within a few pixels and half a second of the one before', () => {
    const prev = { p: P(0, 0), t: 1000 };
    expect(isSecondClick(prev, P(0.05, 0), 1200, 100)).toBe(true); // 5 px
    expect(isSecondClick(prev, P(0.1, 0), 1200, 100)).toBe(false); // 10 px
    expect(isSecondClick(prev, P(0, 0), 1600, 100)).toBe(false); // too late
    expect(isSecondClick(null, P(0, 0), 1200, 100)).toBe(false);
    // A view that cannot say its scale: the very same point only.
    expect(isSecondClick(prev, P(0, 0), 1100, undefined)).toBe(true);
    expect(isSecondClick(prev, P(0.001, 0), 1100, undefined)).toBe(false);
  });

  it('only finishes a step asking for a next point that Enter finishes', () => {
    expect(finishesOnDoubleClick({ prompt: '', want: 'point', base: P(0, 0), enter: () => null })).toBe(true);
    expect(finishesOnDoubleClick({ prompt: '', want: 'point', enter: () => null })).toBe(false);
    expect(finishesOnDoubleClick({ prompt: '', want: 'point', base: P(0, 0) })).toBe(false);
    expect(finishesOnDoubleClick({ prompt: '', want: 'pick', base: P(0, 0), enter: () => null })).toBe(false);
  });
});

describe('double-click finishes', () => {
  it('a polyline, its last corner placed once', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await feedPoint(P(2, 0));
    await feedPoint(P(2, 1));
    await feedPoint(P(2.01, 1)); // the double-click's second click, 1 px off
    expect(await doubleClickStep()).toBe(true);
    const d = draws();
    expect(d).toHaveLength(1);
    expect(d[0].shapes[0].pts).toEqual([[0, 0], [2, 0], [2, 1]]);
    expect(useCad.getState().command).toBeNull();
  });

  it('a spline, and does nothing with no command or before a first point', async () => {
    expect(await doubleClickStep()).toBe(false);
    await startCommand('SPLINE');
    expect(await doubleClickStep()).toBe(false);
    await feedPoint(P(0, 0));
    await feedPoint(P(1, 1));
    await feedPoint(P(2, 0));
    await feedPoint(P(2, 0));
    await doubleClickStep();
    expect(draws()[0].shapes[0]).toMatchObject({ type: 'spline', pts: [[0, 0], [1, 1], [2, 0]] });
  });
});

describe('Create similar on a drafted shape', () => {
  it('starts its command on its layer and fill, its own pen going with what is drawn, and not with another command', async () => {
    await startSimilar({ command: 'PLINE', layer: 'A-WALL', fill: { pattern: 'SOLID', background: '#ff0000' }, pen: { color: '#123456', weight: 0.5, lineType: 'dashed' } });
    expect(useCad.getState().command).toBe('PLINE');
    await feedPoint(P(0, 0));
    await feedPoint(P(1, 0));
    await feedPoint(P(1, 1));
    await doubleClickStep();
    expect(draws()[0]).toMatchObject({ layer: 'A-WALL', color: '#123456', weight: 0.5, lineType: 'dashed', infill: { pattern: 'SOLID', background: '#ff0000' } });
    await startCommand('LINE');
    expect(useCad.getState().pen).toBeNull();
    expect(penArgs({ color: '#000000', for: 'PLINE' }, 'LINE')).toEqual({});
  });
});
