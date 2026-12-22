/** HATCH's click inside an area takes the pointer's own point, not a snapped one (forum topic 608). */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), query: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, clickPoint, feedPoint, startCommand, submit, useCad } from './session';

const P = (x: number, y: number): Vec2 => ({ x, y });

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockImplementation(() => Promise.resolve({ id: 'h1', loops: 1 }));
  engine.query.mockReset();
  cancel(true);
  useCad.setState({ layer: '0', host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [] });
});

describe('clickPoint', () => {
  it('gives a pick, a selection or a raw step the pointer, any other step the aimed point', () => {
    const raw = P(1, 1), aimed = P(1.2, 1);
    expect(clickPoint({ want: 'point' }, raw, aimed)).toBe(aimed);
    expect(clickPoint({ want: 'point', raw: true }, raw, aimed)).toBe(raw);
    expect(clickPoint({ want: 'pick' }, raw, aimed)).toBe(raw);
    expect(clickPoint({ want: 'select' }, raw, aimed)).toBe(raw);
  });
});

describe('HATCH', () => {
  it('asks for the click inside an area raw, and fills at that point', async () => {
    await startCommand('HATCH');
    const step = useCad.getState().step!;
    expect(step.want).toBe('point');
    expect(step.raw).toBe(true);
    await feedPoint(clickPoint(step, P(5.3, 5.1), P(7, 5)));
    expect(engine.execute).toHaveBeenCalledWith('drafting.hatch', expect.objectContaining({ viewId: 'v', at: [5.3, 5.1] }));
    // The step comes back for the next area, raw still.
    expect(useCad.getState().step?.raw).toBe(true);
  });

  it('draws by points (D) with the snapped points, as before', async () => {
    await startCommand('HATCH');
    await submit('D');
    expect(useCad.getState().step?.raw).toBeFalsy();
    await startCommand('HATCHDRAW');
    expect(useCad.getState().step?.raw).toBeFalsy();
  });
});
