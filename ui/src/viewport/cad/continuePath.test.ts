/** Continue path (forum topic 421, item 7, C1): the next clicks beyond an end of a railing, a run or a path, sent as one element.continue. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Grip, Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, feedPoint, startCommand, submit, useCad } from './session';
import { continuePath, registerContinuable, riseOfBulge, withContinue } from './continuePath';
import { useUi } from '../../app/store';

const P = (x: number, y: number): Vec2 => ({ x, y });
const nodes = new Map<string, unknown>([
  ['r1', { id: 'r1', type: 'LapinRailing', props: { points: [[0, 0], [4, 0]] } }],
  ['w1', { id: 'w1', type: 'IfcWall', props: { start: [0, 0], end: [0, 6] } }],
]);
registerContinuable((n) => (n.type === 'LapinRailing' ? (n.props.points as number[][]).map((p) => P(p[0], p[1])) : null));

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockImplementation(() => Promise.resolve({ id: 'r1' }));
  engine.useSession.getState.mockImplementation(() => ({ nodes, error: null }) as never);
  cancel(true);
  useCad.setState({ host: { viewId: 'v', isPlan: () => true, pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [] });
});

describe('Continue path', () => {
  it('from the end grip: two points beyond the end, Enter sends them as one command', async () => {
    continuePath('r1', 'end');
    await vi.waitFor(() => expect(useCad.getState().step?.prompt).toMatch(/Next point/));
    await feedPoint(P(4, 3));
    await feedPoint(P(8, 3));
    await submit('');
    expect(engine.execute).toHaveBeenCalledTimes(1);
    expect(engine.execute).toHaveBeenCalledWith('element.continue', { id: 'r1', end: 'end', points: [[4, 3], [8, 3]] });
    expect(useUi.getState().selected).toEqual(['r1']);
  });

  it('an arc (A) goes on tangent to the line and is sent as its rise; U takes back a point', async () => {
    continuePath('r1', 'end');
    await vi.waitFor(() => expect(useCad.getState().step).toBeTruthy());
    await submit('A');
    // Tangent to +x at (4, 0), ending at (5, 1): a quarter circle of radius 1 turning left, its rise to the chord's right.
    await feedPoint(P(5, 1));
    await submit('L');
    await feedPoint(P(5, 3));
    await submit('U');
    await submit('');
    const args = engine.execute.mock.calls[0][1] as { points: number[][]; rises: number[] };
    expect(args.points).toEqual([[5, 1]]);
    expect(args.rises[0]).toBeCloseTo(-(1 - Math.SQRT1_2), 9);
  });

  it('from the selection, the end nearer the click; nothing added, nothing sent; a wall does not continue this way', async () => {
    useUi.setState({ selected: ['r1'] });
    await startCommand('CONTINUE');
    await feedPoint(P(0.2, 0.1));
    await feedPoint(P(-2, 0));
    await submit('');
    expect(engine.execute).toHaveBeenCalledWith('element.continue', { id: 'r1', end: 'start', points: [[-2, 0]] });
    engine.execute.mockClear();
    continuePath('r1', 'start');
    await vi.waitFor(() => expect(useCad.getState().step).toBeTruthy());
    await submit('');
    expect(engine.execute).not.toHaveBeenCalled();
    useUi.setState({ selected: ['w1'] });
    await startCommand('CONTINUE');
    expect(useCad.getState().step).toBeFalsy();
  });

  it('puts Continue path in the end vertices\' menu only, their Ctrl/⌘-click left as it was', () => {
    const line = [P(0, 0), P(2, 0), P(4, 0)];
    const grips: Grip[] = line.map((p, i) => ({ key: `v${i}`, kind: 'vertex', at: p, step: () => null }));
    grips.push({ key: 'e0', kind: 'edgeMid', at: P(1, 0), step: () => null });
    const out = withContinue(grips, 'r1', line, { view: 'plan:s' });
    expect(withContinue(grips, 'r1', line, { view: 's1', frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] } })[0].menu).toBeUndefined();
    expect(out.map((g) => !!g.menu?.some((m) => m.label === 'Continue path'))).toEqual([true, false, true, false]);
    expect(out.some((g) => g.extend)).toBe(false);
    expect(out[0].menu?.map((m) => m.label)).toEqual(['Continue path']);
  });

  it('a CAD bulge is the engine\'s rise: a half circle to the left of its chord is a negative bulge', () => {
    expect(riseOfBulge(P(0, 0), P(2, 0), -1)).toBeCloseTo(1, 12);
    expect(riseOfBulge(P(0, 0), P(2, 0), 0)).toBe(0);
  });
});
