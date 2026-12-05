import { beforeEach, describe, expect, it } from 'vitest';
import { chainClick, chainCloseStep, chainLetters, closeTarget, isChain, setChainClosable, useChainClose, type ChainRun } from './chainClose';
import type { Gesture, Vec2 } from '../platform/module';
import { shownItems } from './cad/shown';
import type { DrawingDto } from './drawing';
import { gestureKey } from './gestureKeys';

/** Clicks a chain through `ps`, as a view does: the pieces made, and the run and points left. */
function draw(ps: Vec2[], tol = 0.1) {
  let run: ChainRun | null = null, pts: Vec2[] = [];
  const pieces: [Vec2, Vec2][] = [];
  let closed = false;
  for (const p of ps) {
    const s = chainClick(run, pts, p, tol);
    run = s.run; pts = s.pts; closed = s.closed;
    if (s.done) pieces.push(s.done);
  }
  return { run, pts, pieces, closed };
}

const A = { x: 0, y: 0 }, B = { x: 5, y: 0 }, C = { x: 5, y: 4 }, D = { x: 0, y: 4 };

describe('a chain closed on its first point (forum topic 373)', () => {
  it('a click back on the first point makes the last piece end there and ends the chain', () => {
    const r = draw([A, B, C, D, { x: 0.03, y: -0.02 }]);
    expect(r.pieces).toEqual([[A, B], [B, C], [C, D], [D, A]]);
    expect(r.closed).toBe(true);
    expect(r.pts).toEqual([]);
    expect(r.run).toBeNull();
  });

  it('closes only after two pieces: a click on the first point after one piece draws it back as a piece', () => {
    expect(closeTarget(draw([A, B]).run, [B])).toBeNull();
    const r = draw([A, B, A]);
    expect(r.closed).toBe(false);
    expect(r.pieces).toEqual([[A, B], [B, A]]);
    expect(closeTarget(draw([A, B, C]).run, [C])).toEqual(A);
  });

  it('a point away from the first one goes on with the chain', () => {
    const r = draw([A, B, C, { x: 1, y: 1 }]);
    expect(r.closed).toBe(false);
    expect(r.pts).toEqual([{ x: 1, y: 1 }]);
    expect(r.run).toEqual({ first: A, pieces: 3 });
  });

  it('C (or the close asked) draws the closing piece when the chain can close, and nothing before', () => {
    const r = draw([A, B, C]);
    expect(chainCloseStep(r.run, r.pts)).toEqual({ run: null, pts: [], done: [C, A], closed: true });
    const early = draw([A, B]);
    expect(chainCloseStep(early.run, early.pts)).toBeNull();
    expect(chainCloseStep(null, [])).toBeNull();
  });

  it('a chain started again (Enter, a right-click) starts a new run', () => {
    const r = draw([A, B, C]);
    // Enter ended it: no points held; the next click is a new first point.
    const s = chainClick(r.run, [], D, 0.1);
    expect(s.run).toEqual({ first: D, pieces: 0 });
  });
});

describe('C is the chain tool\'s letter while it can close', () => {
  const chain: Gesture = { kind: 'twoPoints', repeat: true };
  beforeEach(() => useChainClose.setState({ closable: false, asks: 0 }));

  it('is offered only when the view says the chain can close, and asks the view to close', () => {
    expect(chainLetters({ gesture: chain })).toBeNull();
    setChainClosable(true);
    const l = chainLetters({ gesture: chain })!;
    expect(l.keys).toBe('C');
    l.take('C');
    expect(useChainClose.getState().asks).toBe(1);
  });

  it('is not a polygon\'s or a single segment\'s, and a tool\'s own C wins', () => {
    setChainClosable(true);
    expect(isChain({ kind: 'twoPoints' })).toBe(false);
    expect(chainLetters({ gesture: { kind: 'twoPoints' } })).toBeNull();
    const taken: string[] = [];
    const own = chainLetters({ gesture: chain, letters: { keys: () => 'FCW', take: (k) => taken.push(k) } })!;
    expect(own.keys).toBe('FCW');
    own.take('C');
    expect(taken).toEqual(['C']);
    expect(useChainClose.getState().asks).toBe(0);
  });
});

describe('a right-click is Enter (forum topic 373)', () => {
  it('ends a chain, keeping its pieces; ends a polyline; closes an outline', () => {
    expect(gestureKey('Enter', { kind: 'twoPoints', repeat: true }, 1, false)).toBe('clear');
    expect(gestureKey('Enter', { kind: 'polyline' }, 2, false)).toBe('complete');
    expect(gestureKey('Enter', { kind: 'polygon' }, 3, false)).toBe('complete');
  });
});

describe('the wall just drawn snaps before the plan\'s drawing comes again (forum topic 373)', () => {
  const items = [{ nodeId: 'w1' }, { nodeId: 'w2' }, { nodeId: 'hidden' }];
  const drawing = { marks: [{ id: 'w1', segments: [] }] } as unknown as DrawingDto;

  it('an element made since the drawing was asked for is kept; one the drawing left out stays out', () => {
    const known = new Set(['w1', 'hidden']);
    const now = new Set(['w1', 'w2', 'hidden']);
    const kept = shownItems(items, drawing, undefined, (id) => now.has(id) && !known.has(id)).map((r) => r.nodeId);
    expect(kept).toEqual(['w1', 'w2']);
    expect(shownItems(items, drawing).map((r) => r.nodeId)).toEqual(['w1']);
  });
});

describe('a double-click ends a chain (in-app report #233, decision 1195)', () => {
  it('its second click, on the end the chain goes on from, makes no piece of no length; Enter then ends it', () => {
    const r = draw([A, B, C, { x: 5.02, y: 4.01 }]);
    expect(r.pieces).toEqual([[A, B], [B, C]]);
    expect(r.pts).toEqual([C]);
    expect(r.run).toEqual({ first: A, pieces: 2 });
    expect(gestureKey('Enter', { kind: 'twoPoints', repeat: true }, r.pts.length, false)).toBe('clear');
  });
});
