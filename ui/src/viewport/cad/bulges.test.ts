import { describe, expect, it } from 'vitest';
import { bounds, fromJson, keyPoints, polylineAreaOf, polylineLengthOf, polylines, prims, segmentsOf, toJson, type Shape } from './shapes';

/** Polylines with arc sides (forum topic 344, decision 998): a bulge a vertex, as the engine stores them. */
describe('a polyline with arc sides', () => {
  // A 2 × 2 square, anticlockwise, its bottom side a half circle bending anticlockwise: out below it, to y = −1.
  const bent = fromJson({ type: 'polyline', pts: [[0, 0], [2, 0], [2, 2], [0, 2]], closed: true, bulges: [1, 0, 0, 0] }) as Extract<Shape, { type: 'polyline' }>;

  it('reads and writes its bulges, and a polyline without them as before', () => {
    expect(bent.bulges).toEqual([1, 0, 0, 0]);
    expect(toJson(bent).bulges).toEqual([1, 0, 0, 0]);
    const plain = fromJson({ type: 'polyline', pts: [[0, 0], [1, 0]], closed: false, bulges: [0, 0] })!;
    expect('bulges' in plain).toBe(false);
    expect('bulges' in toJson(plain)).toBe(false);
  });

  it('measures, bounds and snaps to its arc', () => {
    expect(polylineAreaOf(bent)).toBeCloseTo(4 + Math.PI / 2, 9);
    expect(polylineLengthOf(bent)).toBeCloseTo(6 + Math.PI, 9);
    expect(polylineAreaOf({ ...bent, bulges: [-1, 0, 0, 0] })).toBeCloseTo(4 - Math.PI / 2, 9);
    expect(bounds(bent).min.y).toBeCloseTo(-1, 3);
    const k = keyPoints(bent);
    expect(k.midpoints.some((m) => Math.hypot(m.x - 1, m.y + 1) < 1e-9)).toBe(true);
    expect(k.centers.some((c) => Math.hypot(c.x - 1, c.y) < 1e-9)).toBe(true);
    expect(prims(bent)[0]).toMatchObject({ kind: 'arc', r: expect.closeTo(1, 9) });
    // Its straight pieces are its straight sides only; drawn, the arc lies on its circle.
    expect(segmentsOf(bent)).toHaveLength(3);
    const drawn = polylines(bent)[0];
    expect(drawn.length).toBeGreaterThan(6);
    for (const q of drawn.filter((p) => p.y < -1e-9)) expect(Math.hypot(q.x - 1, q.y)).toBeCloseTo(1, 9);
  });
});
