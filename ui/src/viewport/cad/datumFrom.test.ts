/** Forum topic 538: From (the override menu) works for a command (L, PL, REC, MOVE…) as for a tool: base marked, ΔX and ΔY typed at the cursor, @dx,dy, Esc. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);
const tools = vi.hoisted(() => ({ gesture: null as null | { kind: string } }));
vi.mock('../../platform/modules', () => ({ findTool: () => (tools.gesture ? { gesture: tools.gesture } : undefined) }));

import { cancel, dropCommandDatum, startCommand, submit, useCad } from './session';
import { armCompound, takeCompound } from './snapCompound';
import { fromBase, setDatum, useDatum } from '../datum';
import { liveCommit, useLive } from '../liveInput';
import { useUi } from '../../app/store';

const P = (x: number, y: number): Vec2 => ({ x, y });
const near = (a: Vec2 | null | undefined, b: Vec2) => { expect(a).toBeTruthy(); expect(a!.x).toBeCloseTo(b.x, 9); expect(a!.y).toBeCloseTo(b.y, 9); };

/** What PlanView does with a click when From is armed: the compound takes it, and the view hands the base on. */
function clickFrom(base: Vec2): void {
  armCompound('from');
  const c = takeCompound(base);
  expect(c.consumed).toBe(true);
  if (c.base) fromBase(c.base);
}

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockResolvedValue({ ids: ['x'] });
  cancel(true);
  setDatum(null);
  tools.gesture = null;
  useUi.setState({ tool: null });
  useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [], snapOverride: null, snapCompound: null, lastPoint: null, cursor: null });
});

describe('From for a command', () => {
  it('L: the base becomes the reference point and the cursor box asks for ΔX and ΔY', async () => {
    await startCommand('LINE');
    clickFrom(P(3, 4));
    near(useDatum.getState().pt, P(3, 4));
    expect(useLive.getState()).toMatchObject({ owner: 'cad', rect: 'datum:LINE' });
    near(useLive.getState().base, P(3, 4));
  });

  it('L: ΔX=1000 ΔY=500 typed at the cursor gives the first point at base+(1, 0.5) m', async () => {
    await startCommand('LINE');
    clickFrom(P(3, 4));
    useLive.setState({ cursor: P(9, 9), len: '1000', ang: '500' });
    expect(liveCommit()).toBe(true);
    await vi.waitFor(() => expect(useCad.getState().step?.base).toBeTruthy());
    near(useCad.getState().step!.base, P(4, 4.5));
    expect(useDatum.getState().pt).toBeNull();
  });

  it('L: @1000,500 on the command line is measured from the From base', async () => {
    await startCommand('LINE');
    clickFrom(P(3, 4));
    await submit('@1000,500');
    near(useCad.getState().step?.base, P(4, 4.5));
    expect(useDatum.getState().pt).toBeNull();
  });

  it('a click takes the point and drops the reference', async () => {
    await startCommand('LINE');
    clickFrom(P(3, 4));
    const { feedPoint } = await import('./session');
    await feedPoint(P(7, 7));
    near(useCad.getState().step?.base, P(7, 7));
    expect(useDatum.getState().pt).toBeNull();
  });

  it('Esc drops From only: the command goes on asking for its point', async () => {
    await startCommand('LINE');
    clickFrom(P(3, 4));
    expect(dropCommandDatum()).toBe(true);
    expect(useDatum.getState().pt).toBeNull();
    expect(useCad.getState().command).toBe('LINE');
    expect(useCad.getState().step?.want).toBe('point');
    expect(useLive.getState().owner).toBeNull();
    expect(dropCommandDatum()).toBe(false);
  });

  it('cancelling the command drops the reference too', async () => {
    await startCommand('LINE');
    clickFrom(P(3, 4));
    cancel(true);
    expect(useDatum.getState().pt).toBeNull();
  });

  it('with a base already (L second point) the offsets are from the From point', async () => {
    await startCommand('LINE');
    const { feedPoint } = await import('./session');
    await feedPoint(P(0, 0));
    clickFrom(P(3, 4));
    useLive.setState({ cursor: P(9, 9), len: '1000', ang: '500' });
    expect(liveCommit()).toBe(true);
    await vi.waitFor(() => expect(engine.execute).toHaveBeenCalled());
    near(useCad.getState().step?.base, P(4, 4.5));
  });
});

describe('From for a tool is as it was', () => {
  it('sets the reference point and leaves the command box alone', () => {
    tools.gesture = { kind: 'twoPoints' };
    useUi.setState({ tool: 't' });
    fromBase(P(3, 4));
    near(useDatum.getState().pt, P(3, 4));
    expect(useDatum.getState().mode).toBe('xy');
    expect(useLive.getState().owner).toBeNull();
  });
  it('does nothing where neither a tool nor a command waits for a point', () => {
    fromBase(P(3, 4));
    expect(useDatum.getState().pt).toBeNull();
  });
});
