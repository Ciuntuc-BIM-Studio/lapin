/**
 * Trim, Extend and Fillet name, for the point under the cursor, the command their click sends (forum topic 421, decision 1792):
 * its result is previewed by the engine. The outcome and the click send the same command with the same arguments.
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, feedPoint, startCommand, submit, useCad } from './session';

const P = (x: number, y: number): Vec2 => ({ x, y });
const nodes = new Map<string, unknown>([
  ['w1', { id: 'w1', type: 'IfcWall', props: { start: [0, 0], end: [5, 0] } }],
  ['w2', { id: 'w2', type: 'IfcWall', props: { start: [5, 0], end: [5, 4] } }],
]);
const drafts: Record<string, { id: string; shape: unknown }> = {
  l1: { id: 'l1', shape: { type: 'line', a: P(0, 0), b: P(10, 0) } },
  l2: { id: 'l2', shape: { type: 'line', a: P(12, 1), b: P(12, 5) } },
};
let draft: string | null = null;
let element: string | null = null;

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockResolvedValue({});
  engine.useSession.getState.mockImplementation(() => ({ nodes, error: null }) as never);
  cancel(true);
  draft = null; element = null;
  useCad.setState({
    host: { viewId: 'v', isPlan: () => true, pickDraft: () => (draft ? drafts[draft] : null) as never, pickAny: () => element, shapeOf: () => null },
    history: [], radius: 1,
  });
});

const outcome = (at: Vec2) => useCad.getState().step!.outcome!(at);

describe('the outcome a click would send', () => {
  it('Trim: the drafted line under the cursor, or a wall; the click sends the same', async () => {
    await startCommand('TR');
    draft = 'l1';
    // Erase is on by default (forum topic 279): a piece nothing crosses goes whole.
    expect(outcome(P(8, 0))).toEqual({ command: 'drafting.trim', args: { id: 'l1', at: [8, 0], deleteIfNoCrossing: true } });
    draft = null; element = 'w1';
    expect(outcome(P(4, 0))).toEqual({ command: 'architecture.trimWall', args: { id: 'w1', at: [4, 0] } });
    element = null;
    expect(outcome(P(20, 20))).toBeNull();
    draft = 'l1';
    const o = outcome(P(8, 0))!;
    await feedPoint(P(8, 0));
    expect(engine.execute).toHaveBeenCalledWith(o.command, o.args);
  });

  it('Trim: E turns erasing an uncrossed piece off, and the click sends it off', async () => {
    await startCommand('TR');
    await submit('E');
    draft = 'l1';
    expect(outcome(P(8, 0))).toEqual({ command: 'drafting.trim', args: { id: 'l1', at: [8, 0], deleteIfNoCrossing: false } });
    await feedPoint(P(8, 0));
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.trim', { id: 'l1', at: [8, 0], deleteIfNoCrossing: false });
  });

  it('Extend on a wall, and Fillet\'s second line and second wall', async () => {
    await startCommand('EX');
    element = 'w1';
    expect(outcome(P(4.5, 0))).toEqual({ command: 'architecture.extendWall', args: { id: 'w1', at: [4.5, 0] } });
    cancel(true);

    await startCommand('F');
    draft = 'l1'; await feedPoint(P(9, 0));
    draft = 'l2';
    const o = outcome(P(12, 4))!;
    expect(o).toEqual({ command: 'drafting.fillet', args: { a: 'l1', atA: [9, 0], b: 'l2', atB: [12, 4], radius: 1 } });
    await feedPoint(P(12, 4));
    expect(engine.execute).toHaveBeenLastCalledWith(o.command, o.args);
    cancel(true);

    await startCommand('F');
    draft = null; element = 'w1'; await feedPoint(P(2, 0));
    element = 'w2';
    expect(outcome(P(5, 3))).toEqual({ command: 'architecture.filletWalls', args: { a: 'w1', b: 'w2', atA: [2, 0], atB: [5, 3], radius: 1, line: 'axis' } });
  });
});
