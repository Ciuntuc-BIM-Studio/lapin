import { describe, expect, it } from 'vitest';
import { bounds, bulgeAboutCentre, bulgeOfRadius, bulgeThrough, fromJson, keyPoints, polylineAreaOf, polylineLengthOf, polylines, prims, segmentsOf, toJson, type Shape } from './shapes';
import { candidatesAt, classify, curveOf, measure, segmentOf } from './constraints';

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

/** PLINE's other arc options and constraints on arc sides (decision 998, stage 3). */
describe('arc sides: PLINE\'s S, R and CE; sketch constraints', () => {
  const P = (x: number, y: number) => ({ x, y });
  it('gives the bulge through a second point, of a radius, about a centre', () => {
    // Through (1, −1) from (0, 0) to (2, 0): a half circle below, anticlockwise.
    expect(bulgeThrough(P(0, 0), P(1, -1), P(2, 0))).toBeCloseTo(1, 12);
    expect(bulgeThrough(P(0, 0), P(1, 1), P(2, 0))).toBeCloseTo(-1, 12);
    // A quarter circle: through the point at 45° of the circle about (1, 1)... bulge tan(π/8).
    const q = 1 - Math.SQRT1_2;
    expect(bulgeThrough(P(0, 1), P(q, q), P(1, 0))).toBeCloseTo(Math.tan(Math.PI / 8), 12);
    expect(bulgeThrough(P(0, 0), P(1, 0), P(2, 0))).toBeNull();
    // Radius 1, chord 2: a half circle, turning the way the heading turns toward the end.
    expect(bulgeOfRadius(P(0, 0), P(0, 1), P(2, 0), 1)).toBeCloseTo(-1, 12);
    expect(bulgeOfRadius(P(0, 0), P(0, -1), P(2, 0), 1)).toBeCloseTo(1, 12);
    expect(bulgeOfRadius(P(0, 0), P(1, 0), P(3, 0), 1)).toBeNull();
    // About (1, 0) from (0, 0), heading down: anticlockwise, a quarter turn to the ray toward (1, −5).
    const k = bulgeAboutCentre(P(0, 0), P(0, -1), P(1, 0), P(1, -5))!;
    expect(k.bulge).toBeCloseTo(Math.tan(Math.PI / 8), 12);
    expect(k.end.x).toBeCloseTo(1, 12);
    expect(k.end.y).toBeCloseTo(-1, 12);
  });

  it('takes an arc side as a curve for the constraint tools, with its radius', () => {
    const s = fromJson({ type: 'polyline', pts: [[5, 2], [1, 2], [-1, 2]], closed: false, bulges: [0, 1, 0] })!;
    expect(classify(s, 'edge:1')).toEqual({ kind: 'curve', part: 'edge:1' });
    expect(classify(s, 'edge:0')).toEqual({ kind: 'line', part: 'edge:0' });
    expect(segmentOf(s, 'edge:1')).toBeNull();
    const c = curveOf(s, 'edge:1');
    expect(c).toMatchObject({ type: 'arc', r: 1 });
    expect(measure('radius', [{ shape: s, part: 'edge:1' }])).toBeCloseTo(1, 12);
    // A click on the arc's top picks it as a curve.
    expect(candidatesAt(s, P(0, 3), 0.05).find((x) => x.part === 'edge:1')?.kind).toBe('curve');
  });
});
