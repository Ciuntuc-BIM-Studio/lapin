import { describe, expect, it } from 'vitest';
import { chainCloseStep, chainLetters, closeTarget, setChainClosable, type ChainRun } from './chainClose';
import { endDirection, isArcChain, isMixedChain, keepsDot, pieceTail, pointsBack, runBefore } from './chainArcs';
import { trailPush, trailUndone, type TrailEntry } from './chainTrail';
import { gestureDoubleClick, gestureKey } from './gestureKeys';
import type { Gesture } from '../platform/module';

const A = { x: 0, y: 0 }, B = { x: 4, y: 0 }, M = { x: 2, y: -2 }, C = { x: 4, y: 4 };
const line: Gesture = { kind: 'twoPoints', repeat: true };
const arc3: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: '3pt' };
const centre: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: 'center' };
const tangent: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: 'tangent' };
const tanTan: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: 'tanTanPt' };
const plainArc: Gesture = { kind: 'threePoints', arc: true, arcMode: '3pt' };

describe('which gestures chain (forum topic 477)', () => {
  it('a chain tool\'s 3-point, centre and tangent arcs go on; 2 tangents + point, a drafted arc and other gestures do not', () => {
    for (const g of [line, arc3, centre, tangent]) expect(isMixedChain(g)).toBe(true);
    for (const g of [tanTan, plainArc, { kind: 'twoPoints' } as Gesture, { kind: 'polyline' } as Gesture]) expect(isMixedChain(g)).toBe(false);
    expect(isArcChain(line)).toBe(false);
    expect(isArcChain(arc3)).toBe(true);
  });
});

describe('what a chain holds after an arc piece', () => {
  it('the arc counts as a piece and the dot is its end', () => {
    const t = pieceTail(null, [A, B, M]);
    expect(t.held).toEqual(B);
    expect(t.run).toEqual({ first: A, pieces: 1 });
    const t2 = pieceTail(t.run, [B, C, { x: 6, y: 2 }]);
    expect(t2.run).toEqual({ first: A, pieces: 2 });
  });

  it('the next piece\'s angle is measured from the arc\'s end tangent (a point behind the end on it)', () => {
    // An arc from (0,0) to (4,0) through (2,-2) is a half circle: it arrives going +y.
    const d = endDirection([A, B, M])!;
    expect(d.x).toBeCloseTo(0, 6);
    expect(d.y).toBeCloseTo(1, 6);
    const t = pieceTail(null, [A, B, M]);
    expect(t.prev.x).toBeCloseTo(4, 6);
    expect(t.prev.y).toBeCloseTo(-1, 6);
  });

  it('a straight piece (the closing one under an arc method) goes on along its chord', () => {
    const d = endDirection([A, B])!;
    expect(d).toEqual({ x: 1, y: 0 });
    expect(pieceTail(null, [A, B]).prev).toEqual({ x: 3, y: 0 });
  });

  it('three points on a line make a straight piece with no arc', () => {
    const d = endDirection([A, B, { x: 2, y: 0 }])!;
    expect(d.x).toBeCloseTo(1, 6);
    expect(d.y).toBeCloseTo(0, 6);
  });
});

describe('closing a mixed chain', () => {
  it('after a line, an arc and a line, C closes with a straight piece from the dot to the first point', () => {
    let run: ChainRun | null = { first: A, pieces: 1 }; // A -> B drawn as a line
    const t = pieceTail(run, [B, C, { x: 6, y: 2 }]); // an arc B -> C
    run = t.run;
    expect(run.pieces).toBe(2);
    expect(closeTarget(run, [t.held])).toEqual(A);
    const step = chainCloseStep(run, [t.held])!;
    expect(step.done).toEqual([C, A]);
    expect(step.closed).toBe(true);
  });

  it('an arc then a line is not yet closable (two pieces are needed), but an arc, an arc and a line is', () => {
    const one = pieceTail(null, [A, B, M]);
    expect(chainCloseStep(one.run, [one.held])).toBeNull();
    const two = pieceTail(one.run, [B, C, { x: 6, y: 2 }]);
    expect(chainCloseStep(two.run, [two.held])).not.toBeNull();
  });

  it('C is the tool\'s while an arc method can close, and the Enter key ends the chain from an arc', () => {
    setChainClosable(true);
    expect(chainLetters({ gesture: arc3 })?.keys).toBe('C');
    expect(chainLetters({ gesture: tanTan })).toBeNull();
    setChainClosable(false);
    for (const g of [arc3, centre, tangent]) expect(gestureKey('Enter', g, 1, false)).toBe('clear');
    expect(gestureKey('Enter', tanTan, 1, false)).toBeNull();
    expect(gestureKey('Enter', plainArc, 1, false)).toBeNull();
    expect(gestureKey('Escape', arc3, 1, false)).toBe('clear');
    // A double-click on an arc's point does not end the chain.
    expect(gestureDoubleClick(arc3, 1, false)).toBeNull();
    expect(gestureDoubleClick(line, 1, false)).toBe('clear');
  });
});

describe('the method changed between pieces', () => {
  const run: ChainRun = { first: A, pieces: 1 };
  it('keeps the dot of a running chain for another chaining method', () => {
    expect(keepsDot(run, [B], arc3)).toBe(true);
    expect(keepsDot(run, [B], centre)).toBe(true);
    expect(keepsDot(run, [B], line)).toBe(true);
  });
  it('starts over for a method that does not chain, with no run or in the middle of a piece', () => {
    expect(keepsDot(run, [B], tanTan)).toBe(false);
    expect(keepsDot(null, [B], arc3)).toBe(false);
    expect(keepsDot(run, [A, B], arc3)).toBe(false);
  });
});

describe('Backspace in the middle of an arc', () => {
  it('takes the end back in the 3-point method, and the centre in the Centre method of a running chain', () => {
    expect(pointsBack([B, M], true, false)).toEqual([B]);
    expect(pointsBack([M, B], true, true)).toEqual([B]);
    // A Centre arc not from a chain: the centre and its start; the start goes.
    expect(pointsBack([M, B], false, true)).toEqual([M]);
  });
});

describe('Undo of an arc piece (the trail)', () => {
  it('goes back to the arc\'s start with the run, the angle point and the tangent from before it', () => {
    const before = runBefore(null, A);
    expect(before).toEqual({ first: A, pieces: 0 });
    const t = pieceTail(before, [A, B, M]);
    const entry: TrailEntry = { from: A, to: B, prev: null, dir: null, run: before, seq: 5 };
    const trail = trailPush([], entry);
    const r = trailUndone(trail, 5, 4);
    expect(r.entry?.from).toEqual(A);
    expect(r.entry?.run).toEqual({ first: A, pieces: 0 });
    expect(r.trail).toEqual([]);
    expect(t.run.pieces).toBe(1);
  });

  it('a piece after an arc is undone to the point it started from (the arc\'s end), the arc stays', () => {
    const t = pieceTail(null, [A, B, M]);
    const arcEntry: TrailEntry = { from: A, to: B, prev: null, dir: null, run: { first: A, pieces: 0 }, seq: 3 };
    const lineEntry: TrailEntry = { from: t.held, to: C, prev: t.prev, dir: t.dir, run: t.run, seq: 4 };
    const r = trailUndone(trailPush(trailPush([], arcEntry), lineEntry), 4, 3);
    expect(r.entry?.from).toEqual(B);
    expect(r.entry?.prev).toEqual(t.prev);
    expect(r.entry?.run).toEqual(t.run);
    expect(r.trail).toEqual([{ ...arcEntry, seq: 3 }]);
  });
});

