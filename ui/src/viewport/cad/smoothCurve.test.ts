import { describe, expect, it } from 'vitest';
import { SmoothCurve, splinePoints } from './smoothCurve';

describe('smooth curve (decision 1104)', () => {
  const ring = Array.from({ length: 8 }, (_, i) => ({ x: Math.cos((i * Math.PI) / 4), y: Math.sin((i * Math.PI) / 4) }));
  it('8 points of a circle, closed, stay within 0.002 of it', () => {
    const c = new SmoothCurve(ring, true);
    expect(c.spans).toBe(8);
    for (const q of c.points()) expect(Math.abs(Math.hypot(q.x, q.y) - 1)).toBeLessThan(0.002);
  });
  it('passes through its points', () => {
    const pts = [{ x: 0, y: 0 }, { x: 1, y: 2 }, { x: 3, y: 1 }, { x: 4, y: 4 }];
    const c = new SmoothCurve(pts, false);
    pts.forEach((p, i) => { const q = c.point(i); expect(q.x).toBeCloseTo(p.x, 9); expect(q.y).toBeCloseTo(p.y, 9); });
    expect(c.points().at(-1)).toEqual(pts[3]);
  });
  it('three points in line stay straight', () => {
    for (const q of splinePoints([{ x: 0, y: 0 }, { x: 1, y: 1 }, { x: 3, y: 3 }], false)) expect(Math.abs(q.x - q.y)).toBeLessThan(1e-9);
  });
  it('two points are a segment', () => {
    expect(splinePoints([{ x: 0, y: 0 }, { x: 2, y: 0 }], false)).toEqual([{ x: 0, y: 0 }, { x: 2, y: 0 }]);
  });
});
