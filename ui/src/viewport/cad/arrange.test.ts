/** Align and distribute (forum topic 395, decision 1270): the selection's boxes lined up or spread, one edit. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), query: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, startCommand, submit, useCad } from './session';
import { arrangeMoves, boxOfShapes, type ArrangeBox } from './arrange';
import { hostArrangeMoves, type HostedItem } from './hostArrange';
import { useUi } from '../../app/store';

const P = (x: number, y: number): Vec2 => ({ x, y });
const box = (id: string, x0: number, y0: number, x1: number, y1: number): ArrangeBox => ({ id, x0, y0, x1, y1 });
const rect = (x0: number, y0: number, x1: number, y1: number) => [{ type: 'polyline', pts: [P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)], closed: true }];

describe('arrangeMoves', () => {
  const three = [box('a', 0, 0, 1, 1), box('b', 3, 2, 5, 3), box('c', 10, -1, 11, 4)];
  it('aligns the edges to the selection\'s box', () => {
    expect(arrangeMoves(three, 'left')).toEqual([{ id: 'b', dx: -3, dy: 0 }, { id: 'c', dx: -10, dy: 0 }]);
    expect(arrangeMoves(three, 'right')).toEqual([{ id: 'a', dx: 10, dy: 0 }, { id: 'b', dx: 6, dy: 0 }]);
    expect(arrangeMoves(three, 'top')).toEqual([{ id: 'a', dx: 0, dy: 3 }, { id: 'b', dx: 0, dy: 1 }]);
    expect(arrangeMoves(three, 'bottom')).toEqual([{ id: 'a', dx: 0, dy: -1 }, { id: 'b', dx: 0, dy: -3 }]);
  });
  it('puts the middles on the middle of the selection', () => {
    // The box runs 0 to 11 across (middle 5.5) and -1 to 4 up (middle 1.5).
    expect(arrangeMoves(three, 'centreX')).toEqual([{ id: 'a', dx: 5, dy: 0 }, { id: 'b', dx: 1.5, dy: 0 }, { id: 'c', dx: -5, dy: 0 }]);
    expect(arrangeMoves(three, 'centreY')).toEqual([{ id: 'a', dx: 0, dy: 1 }, { id: 'b', dx: 0, dy: -1 }]);
  });
  it('spreads them with even gaps, the outer two staying, in the order of their middles', () => {
    // Widths 1, 2, 1 between 0 and 11: 7 left over, gaps of 3.5; b starts at 4.5.
    expect(arrangeMoves([three[2], three[0], three[1]], 'distributeX')).toEqual([{ id: 'b', dx: 1.5, dy: 0 }]);
    // Heights 1 each from 0 to 10: gaps of 3.5, q starts at 4.5.
    expect(arrangeMoves([box('r', 0, 9, 1, 10), box('q', 0, 1.5, 1, 2.5), box('p', 0, 0, 1, 1)], 'distributeY')).toEqual([{ id: 'q', dx: 0, dy: 3 }]);
  });
  it('spreads them a typed gap apart from the first, two being enough', () => {
    expect(arrangeMoves([box('a', 0, 0, 1, 1), box('b', 5, 0, 7, 1)], 'distributeX', 0.5)).toEqual([{ id: 'b', dx: -3.5, dy: 0 }]);
  });
  it('wants two to align and three to spread evenly', () => {
    expect(arrangeMoves([three[0]], 'left')).toEqual([]);
    expect(arrangeMoves(three.slice(0, 2), 'distributeX')).toEqual([]);
  });
});

describe('boxOfShapes', () => {
  it('takes a circle by its radius and a polyline by its corners', () => {
    expect(boxOfShapes('x', [{ type: 'circle', c: P(2, 2), r: 1 }, ...rect(0, 0, 1, 5)] as never)).toEqual(box('x', 0, 0, 3, 5));
    expect(boxOfShapes('x', [])).toBeNull();
  });
});

describe('ARRANGE', () => {
  const outlines: Record<string, unknown[]> = { a: rect(0, 0, 1, 1), b: rect(3, 2, 5, 3), c: rect(10, -1, 11, 4) };
  beforeEach(() => {
    engine.execute.mockReset();
    engine.execute.mockResolvedValue(null);
    cancel(true);
    useCad.setState({ host: { viewId: 'v', isPlan: () => true, pickDraft: () => null, pickAny: () => null, shapeOf: () => null, outlinesOf: (id: string) => (outlines[id] ?? []) as never }, history: [] });
    useUi.setState({ selected: ['a', 'b', 'c'], selection: 'c' });
  });
  it('moves the selection in one edit (one undo step)', async () => {
    await startCommand('ARRANGE');
    await submit('L');
    expect(engine.execute).toHaveBeenCalledTimes(1);
    const [name, args] = engine.execute.mock.calls[0];
    expect(name).toBe('edit.batch');
    expect(args.label).toBe('Align to the left');
    expect(args.steps).toEqual([
      { command: 'element.transform', args: { ids: ['b'], op: 'move', by: [-3, 0] } },
      { command: 'element.transform', args: { ids: ['c'], op: 'move', by: [-10, 0] } },
    ]);
    expect(useCad.getState().step).toBeNull();
  });
  it('asks the gap for GX and spreads them by it', async () => {
    await startCommand('ARRANGE');
    await submit('GX');
    await submit('1m');
    const [, args] = engine.execute.mock.calls[0];
    // a at 0–1, b moved to 2–4, c to 5–6.
    expect(args.steps.map((s: { args: { ids: string[]; by: number[] } }) => [s.args.ids[0], s.args.by])).toEqual([['b', [-1, 0]], ['c', [-5, 0]]]);
  });
});

describe('host modes (docs/plan-hosting.md H2)', () => {
  // Three windows on one wall: 1.2 m wide at 1, 0.9 m at 2.5, 1.2 m at 6; sills 0.9, 0.8, 1.0; heads 2.1, 2.0, 2.2.
  const w = (id: string, along: number, width: number, height: number, tall: number, host = 'W1'): HostedItem => ({ id, host, along, width, height, tall, mountAt: 'bottom', face: 'inside' });
  const three = [w('a', 1, 1.2, 0.9, 1.2), w('b', 2.5, 0.9, 0.8, 1.2), w('c', 6, 1.2, 1.0, 1.2)];
  it('aligns sills, heads and centres to the first selected', () => {
    expect(hostArrangeMoves(three, 'alignSills')).toEqual([{ id: 'b', height: 0.9 }, { id: 'c', height: 0.9 }]);
    const tall = [w('a', 1, 1.2, 0.9, 1.2), w('d', 4, 0.6, 1.0, 0.6)];
    expect(hostArrangeMoves(tall, 'alignHeads')).toEqual([{ id: 'd', height: 1.5 }]);
    expect(hostArrangeMoves(tall, 'alignCentres')).toEqual([{ id: 'd', height: 1.2 }]);
    // A device mounted to its centre keeps its mount's meaning: its bottom goes to the sill.
    const dev: HostedItem = { id: 'e', host: 'W1', along: 3, width: 0.1, height: 1.1, tall: 0.1, mountAt: 'centre', face: 'left' };
    expect(hostArrangeMoves([three[0], dev], 'alignSills')).toEqual([{ id: 'e', height: 0.95 }]);
  });
  it('distributes centres and spaces edges evenly along one host, the outer two staying', () => {
    expect(hostArrangeMoves(three, 'distributeCentres')).toEqual([{ id: 'b', along: 3.5 }]);
    // Edges 0.4 to 6.6, 3.3 m of windows: gaps of (6.2 − 3.3) / 2 = 1.45.
    expect(hostArrangeMoves(three, 'spaceEvenly')).toEqual([{ id: 'b', along: 3.5 }]);
    const uneven = [w('a', 1, 1.2, 0.9, 1.2), w('b', 2.5, 0.6, 0.9, 1.2), w('c', 6, 1.2, 0.9, 1.2)];
    expect(hostArrangeMoves(uneven, 'spaceEvenly')).toEqual([{ id: 'b', along: 3.5 }]);
    expect(hostArrangeMoves([three[0], three[1], w('x', 5, 1, 1, 1, 'W2')], 'spaceEvenly')).toEqual([]);
  });
  it('matches the first one\'s offset from its clear span and its sill on the others', () => {
    const a = w('a', 1, 1.2, 0.9, 1.2), b = w('b', 7, 0.9, 0.8, 1.2, 'W2');
    // W1's span starts at 0 (a's left edge 0.4 from it); W2's span where b is starts at 5.
    const spans = new Map([['W1', [[0, 8]] as [number, number][]], ['W2', [[0, 4.9], [5, 9]] as [number, number][]]]);
    expect(hostArrangeMoves([a, b], 'matchOffset', spans)).toEqual([{ id: 'b', along: 5.85, height: 0.9 }]);
  });
});
