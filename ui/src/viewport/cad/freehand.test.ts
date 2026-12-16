/** FREEHAND (in-app idea #311): points recorded along the mouse at a segment length, smoothed, drawn as a polyline or a spline. */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, feedPoint, startCommand, submit, useCad } from './session';
import { addSample, closesOnStart, freehandShape, simplify, useFreehand } from './freehand';

const P = (x: number, y: number): Vec2 => ({ x, y });

describe('sampling along the mouse', () => {
  it('records a point only once the cursor is a segment length away from the last one', () => {
    const pts = [P(0, 0)];
    expect(addSample(pts, P(0.05, 0), 0.1)).toBe(false);
    expect(addSample(pts, P(0.1, 0), 0.1)).toBe(true);
    expect(addSample(pts, P(0.15, 0), 0.1)).toBe(false);
    expect(pts).toEqual([P(0, 0), P(0.1, 0)]);
  });
  it('a segment of nothing or less records every move', () => {
    const pts = [P(0, 0)];
    expect(addSample(pts, P(0.001, 0), 0)).toBe(true);
    expect(addSample(pts, P(0.001, 0), 0)).toBe(false);
  });
});

describe('simplify (Ramer-Douglas-Peucker)', () => {
  it('drops points within the tolerance of the line between the kept ones, keeps both ends', () => {
    const pts = [P(0, 0), P(1, 0.01), P(2, -0.01), P(3, 0), P(3, 2)];
    expect(simplify(pts, 0.05)).toEqual([P(0, 0), P(3, 0), P(3, 2)]);
  });
  it('keeps a point that sticks out by more than the tolerance', () => {
    expect(simplify([P(0, 0), P(1, 0.5), P(2, 0)], 0.1)).toHaveLength(3);
  });
  it('leaves two points alone', () => {
    expect(simplify([P(0, 0), P(1, 1)], 1)).toHaveLength(2);
  });
});

describe('closing', () => {
  const ring = [P(0, 0), P(1, 0), P(1, 1), P(0, 1), P(0.05, 0.02)];
  it('an end within a segment length and a half of the start closes the line (three points or more)', () => {
    expect(closesOnStart(ring, 0.1)).toBe(true);
    expect(closesOnStart([P(0, 0), P(1, 0), P(1, 1), P(0, 1)], 0.1)).toBe(false);
    expect(closesOnStart([P(0, 0), P(0.01, 0)], 0.1)).toBe(false);
  });
});

describe('the shape drawn', () => {
  const wavy = [P(0, 0), P(1, 0.02), P(2, 0), P(3, 0.02), P(4, 0), P(4, 3)];
  it('with no smoothing: the points as they are, a polyline', () => {
    expect(freehandShape(wavy, { segment: 1, smooth: 0, closed: false })).toEqual({ type: 'polyline', pts: wavy, closed: false });
  });
  it('with smoothing: a spline through the simplified points', () => {
    const s = freehandShape(wavy, { segment: 1, smooth: 2, closed: false });
    expect(s.type).toBe('spline');
    expect((s as { pts: Vec2[] }).pts.length).toBeLessThan(wavy.length);
    expect((s as { pts: Vec2[] }).pts[0]).toEqual(P(0, 0));
  });
  it('closed: the repeated end point is dropped', () => {
    const ring = [P(0, 0), P(2, 0), P(2, 2), P(0, 2), P(0.02, 0.01)];
    const s = freehandShape(ring, { segment: 0.1, smooth: 0, closed: true });
    expect(s).toEqual({ type: 'polyline', pts: ring.slice(0, 4), closed: true });
  });
});

describe('FREEHAND', () => {
  beforeEach(() => {
    engine.execute.mockReset();
    engine.execute.mockImplementation(() => Promise.resolve({ ids: ['x'] }));
    cancel(true);
    useFreehand.setState({ segment: 0.1, smooth: 0 });
    useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [], cursor: null });
  });
  afterEach(() => cancel(true));
  const move = (...pts: Vec2[]) => { for (const p of pts) useCad.setState({ cursor: p }); };
  const drawnShape = () => (engine.execute.mock.calls.find(([c]) => c === 'drafting.draw')?.[1] as { shapes: { type: string; pts: number[][]; closed?: boolean }[] }).shapes[0];

  it('click, move, click: the mouse path sampled at the segment length becomes a polyline', async () => {
    await startCommand('FREEHAND');
    await feedPoint(P(0, 0));
    move(P(0.04, 0), P(0.1, 0), P(0.15, 0.05), P(0.2, 0.1), P(0.3, 0.1));
    await feedPoint(P(0.4, 0.1));
    const s = drawnShape();
    expect(s.type).toBe('polyline');
    expect(s.pts.map((p) => p.join(','))).toEqual(['0,0', '0.1,0', '0.2,0.1', '0.3,0.1', '0.4,0.1']);
    expect(useCad.getState().command).toBeNull();
  });

  it('a typed length sets the segment while drawing, and S steps the smoothing', async () => {
    await startCommand('FH');
    await feedPoint(P(0, 0));
    await submit('500');
    expect(useFreehand.getState().segment).toBeCloseTo(0.5, 6);
    await submit('S');
    expect(useFreehand.getState().smooth).toBe(1);
  });

  it('an end that comes back to the start closes it; C closes it too', async () => {
    await startCommand('FREEHAND');
    await feedPoint(P(0, 0));
    move(P(1, 0), P(1, 1), P(0, 1));
    await feedPoint(P(0.02, 0.02));
    expect(drawnShape().closed).toBe(true);
  });

  it('Esc leaves nothing drawn and stops recording', async () => {
    await startCommand('FREEHAND');
    await feedPoint(P(0, 0));
    cancel(true);
    move(P(5, 5));
    expect(engine.execute).not.toHaveBeenCalledWith('drafting.draw', expect.anything());
  });
});
