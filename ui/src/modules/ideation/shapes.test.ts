import { describe, expect, it } from 'vitest';
import { area, moveCorner, outlineOf, partToNearerEnd, push, setArc, setLength, side, split, type Outline } from './shapes';
import { rectCorners, type Pt } from './store';
import { liveBegin, liveEnd, liveLock, livePoint, useLive } from '../../viewport/liveInput';

const rect = (x: number, y: number, w: number, d: number): Outline => outlineOf(rectCorners([x, y], [x + w, y + d]));
const sideWhere = (o: Outline, f: (a: Pt, b: Pt) => boolean) => o.c.findIndex((_, i) => f(side(o, i).a, side(o, i).b));
const orthogonal = (o: Outline) => o.c.every((_, i) => { const s = side(o, i); return Math.abs(s.dir[0]) < 1e-9 || Math.abs(s.dir[1]) < 1e-9; });

describe('a room\'s outline edited on the board (the engine\'s CellShapes, worked out while dragging)', () => {
  it('draws a rectangle 4 × 3 of 12 m² anticlockwise, whichever corners are clicked', () => {
    const o = outlineOf(rectCorners([4, 3], [0, 0]));
    expect(o.c).toHaveLength(4);
    expect(area(o)).toBeCloseTo(12, 9);
  });

  it('pushes a side 1 m: 4 × 4, still 4 corners; 1250 mm typed makes a side exactly 5.250 m', () => {
    const o = rect(0, 0, 4, 3);
    const top = sideWhere(o, (a, b) => a[1] === 3 && b[1] === 3);
    const p = push(o, top, 1);
    expect(p.c).toHaveLength(4);
    expect(area(p)).toBeCloseTo(16, 9);
    const right = sideWhere(o, (a, b) => a[0] === 4 && b[0] === 4);
    const q = push(o, right, 1.25);
    expect(Math.max(...q.c.map((c) => c[0]))).toBe(5.25);
  });

  it('makes an L, a bump and a notch from a part of a 6 × 4 rectangle\'s side, orthogonal and closed', () => {
    const o = rect(0, 0, 6, 4);
    const top = sideWhere(o, (a, b) => a[1] === 4 && b[1] === 4);
    const bump = push(o, top, 1, 2, 4);
    expect(bump.c).toHaveLength(8);
    expect(orthogonal(bump)).toBe(true);
    expect(area(bump)).toBeCloseTo(26, 9);
    const l = push(o, top, 1, ...partToNearerEnd(o, top, 4));
    expect(l.c).toHaveLength(6);
    expect(area(l)).toBeCloseTo(26, 9);
    expect(area(push(o, top, -1, 2, 4))).toBeCloseTo(22, 9);
  });

  it('keeps a split until its part is dragged, then merges the corners left on one line', () => {
    const o = rect(0, 0, 6, 4);
    const top = sideWhere(o, (a, b) => a[1] === 4 && b[1] === 4);
    const s = split(o, top, 4);
    expect(s.c).toHaveLength(5);
    const part = sideWhere(s, (a, b) => a[0] === 2 && b[0] === 0);
    const l = push(s, part, 1);
    expect(l.c).toHaveLength(6);
    const up = sideWhere(l, (a, b) => a[1] === 5 && b[1] === 5);
    expect(push(l, up, -1).c).toHaveLength(4);
  });

  it('keeps a square corner square when dragged, free when asked', () => {
    const o = rect(0, 0, 4, 3);
    const k = o.c.findIndex((c) => c[0] === 4 && c[1] === 3);
    const p = moveCorner(o, k, [5, 4]);
    expect(orthogonal(p)).toBe(true);
    expect(area(p)).toBeCloseTo(20, 9);
    expect(orthogonal(moveCorner(o, k, [5, 4], true))).toBe(false);
  });

  it('adds an arc\'s segment exactly: sagitta 1 m on a 4 m side', () => {
    const o = rect(0, 0, 4, 3);
    const bottom = sideWhere(o, (a, b) => a[1] === 0 && b[1] === 0);
    const r = 2.5, th = 2 * Math.asin(2 / 2.5);
    expect(area(setArc(o, bottom, 1))).toBeCloseTo(12 + (r * r / 2) * (th - Math.sin(th)), 9);
    expect(() => setArc(o, bottom, 2.5)).toThrow();
  });

  it('gives a side its typed length by moving its end', () => {
    const o = rect(0, 0, 4, 3);
    const bottom = sideWhere(o, (a, b) => a[1] === 0 && b[1] === 0);
    expect(area(setLength(o, bottom, 6))).toBeCloseTo(18, 9);
  });

  it('reads a clockwise polygon of an older board anticlockwise, its arcs turned with it', () => {
    const o = outlineOf([[0, 0], [0, 3], [4, 3], [4, 0]], [0, 0, 0, 1]);
    expect(area(o)).toBeGreaterThan(12);
    expect(o.r.filter((x) => x !== 0)).toEqual([-1]);
  });

  it('takes a value typed in the live box exactly: 1250 (mm) pushes a 4 m side out to 5.250 m, the cursor giving only the side', () => {
    const o = rect(0, 0, 4, 3);
    const right = sideWhere(o, (a, b) => a[0] === 4 && b[0] === 4);
    const s0 = side(o, right);
    liveBegin('ideation', { x: 4, y: 1.5 }, () => {});
    liveLock({ from: { x: 4, y: 1.5 }, dir: { x: s0.out[0], y: s0.out[1] } }, true, 'Side, along its normal');
    useLive.setState({ cursor: { x: 4.37, y: 1.9 }, len: '1250' });
    const p = livePoint()!;
    const by = (p.x - 4) * s0.out[0] + (p.y - 1.5) * s0.out[1];
    expect(by).toBe(1.25);
    expect(Math.max(...push(o, right, by).c.map((c) => c[0]))).toBe(5.25);
    // Typed in metres too; the cursor inside the room pulls it in.
    useLive.setState({ cursor: { x: 3.5, y: 1.5 }, len: '0.5m' });
    expect(livePoint()!.x).toBeCloseTo(3.5, 12);
    liveEnd('ideation');
  });
});
