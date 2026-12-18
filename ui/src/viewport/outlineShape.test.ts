import { describe, expect, it } from 'vitest';
import { arrivingDir, circleOutline, ellipseOutline, inLoop, loopOf, outlineOfDraft, rectangleOutline, rotatedRectangleOutline, rotatedWidth, tangentRise } from './outlineShape';

describe('outline tools\' shapes (forum topic 97, stage 2)', () => {
  it('draws a rectangle anticlockwise whichever corners are clicked', () => {
    expect(rectangleOutline({ x: 0, y: 0 }, { x: 4, y: 3 })).toEqual([{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 4, y: 3 }, { x: 0, y: 3 }]);
    const back = rectangleOutline({ x: 4, y: 0 }, { x: 0, y: 3 });
    let a = 0;
    back.forEach((p, i) => { const q = back[(i + 1) % 4]; a += p.x * q.y - q.x * p.y; });
    expect(a).toBeGreaterThan(0);
  });

  it('draws a rotated rectangle by its first side and a width, anticlockwise on either side (forum topic 353)', () => {
    const a = { x: 0, y: 0 }, b = { x: 3, y: 4 };
    // A point 2 to the left of a → b (its normal is (-0.8, 0.6)), wherever along it.
    const c = { x: -1.6 + 6, y: 1.2 + 8 };
    expect(rotatedWidth(a, b, c)).toBeCloseTo(2);
    expect(rotatedWidth(a, b, { x: 1.6, y: -1.2 })).toBeCloseTo(-2);
    // A typed width keeps the cursor's side.
    expect(rotatedWidth(a, b, { x: 1.6, y: -1.2 }, 0.5)).toBe(-0.5);
    expect(rotatedWidth(a, a, c)).toBe(0);
    const left = rotatedRectangleOutline(a, b, 2)!;
    [[0, 0], [3, 4], [1.4, 5.2], [-1.6, 1.2]].forEach(([x, y], i) => { expect(left[i].x).toBeCloseTo(x); expect(left[i].y).toBeCloseTo(y); });
    for (const w of [2, -2]) {
      const r = rotatedRectangleOutline(a, b, w)!;
      let s2 = 0;
      r.forEach((p, i) => { const q = r[(i + 1) % 4]; s2 += p.x * q.y - q.x * p.y; });
      expect(s2 / 2).toBeCloseTo(10);
    }
    expect(rotatedRectangleOutline(a, b, 0)).toBeNull();
    expect(rotatedRectangleOutline(a, a, 1)).toBeNull();
  });

  it('makes a circle of four quarter arcs bulging out, from its centre and a point on it', () => {
    const c = circleOutline({ x: 1, y: 1 }, { x: 3, y: 1 })!;
    expect(c.pts).toHaveLength(4);
    expect(c.pts[1].x).toBeCloseTo(1);
    expect(c.pts[1].y).toBeCloseTo(3);
    c.arcs.forEach((r) => expect(r).toBeCloseTo(-2 * (1 - Math.SQRT1_2)));
    expect(circleOutline({ x: 1, y: 1 }, { x: 1, y: 1 })).toBeNull();
  });

  it('goes on from the edge before with a tangent arc', () => {
    // Along +x, then to (1, 1): a quarter circle turning left, bulging to the right of its chord (a negative rise).
    expect(tangentRise({ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 1, y: 1 })).toBeCloseTo(-(Math.SQRT2 / 2) * Math.tan(Math.PI / 8));
    expect(tangentRise({ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 1, y: -1 })).toBeCloseTo((Math.SQRT2 / 2) * Math.tan(Math.PI / 8));
    expect(tangentRise({ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 3, y: 0 })).toBe(0);
    // Arriving along its last edge, or its arc's end tangent.
    expect(arrivingDir([{ x: 0, y: 0 }], [])).toBeNull();
    const d = arrivingDir([{ x: 0, y: 0 }, { x: 2, y: 0 }], [-1])!;
    expect(d.x).toBeCloseTo(0);
    expect(d.y).toBeCloseTo(1);
  });
});

describe('an outline taken from a source (audit S4)', () => {
  it('takes a closed polyline and a circle as outlines, not an open line', () => {
    expect(outlineOfDraft({ type: 'polyline', pts: [[0, 0], [2, 0], [2, 1]], closed: true })!.pts).toHaveLength(3);
    expect(outlineOfDraft({ type: 'polyline', pts: [[0, 0], [2, 0], [2, 1]], closed: false })).toBeNull();
    const c = outlineOfDraft({ type: 'circle', c: [1, 1], r: 2 })!;
    expect(c.pts).toHaveLength(4);
    expect(c.arcs).toHaveLength(4);
  });
  it('keeps a closed polyline\'s arc sides as arcs (in-app report #349)', () => {
    // A 4 × 2 rectangle anticlockwise, its right side (4,0)→(4,2) a half circle out to x 5 (bulge 1: anticlockwise, bulging right).
    const o = outlineOfDraft({ type: 'polyline', pts: [[0, 0], [4, 0], [4, 2], [0, 2]], closed: true, bulges: [0, 1, 0, 0] })!;
    expect(o.pts).toHaveLength(4);
    // The engine's rise: 1 m off the 2 m chord, to the right of the way it runs (negative: left is positive).
    expect(o.arcs).toEqual([0, -1, 0, 0]);
    // A click in the half circle is inside the outline; straight sides keep no arcs.
    expect(inLoop(loopOf(o), { x: 4.8, y: 1 })).toBe(true);
    expect(outlineOfDraft({ type: 'polyline', pts: [[0, 0], [2, 0], [2, 1]], closed: true, bulges: [0, 0, 0] })!.arcs).toBeUndefined();
  });
  it('knows a point inside a loop', () => {
    const sq = [{ x: 0, y: 0 }, { x: 2, y: 0 }, { x: 2, y: 2 }, { x: 0, y: 2 }];
    expect(inLoop(sq, { x: 1, y: 1 })).toBe(true);
    expect(inLoop(sq, { x: 3, y: 1 })).toBe(false);
  });
});

describe('an elliptical outline (audit S4)', () => {
  it('keeps the longer semi-axis as the major one, its four corners on the ellipse', () => {
    const e = ellipseOutline({ x: 0, y: 0 }, { x: 0, y: 1 }, { x: 3, y: 0 })!;
    expect(e.pts).toHaveLength(4);
    expect(Math.hypot(...e.ellipses[0].m)).toBeCloseTo(3, 9);
    expect(e.ellipses[0].ratio).toBeCloseTo(1 / 3, 9);
    for (const p of e.pts) expect((p.x / 3) ** 2 + p.y ** 2).toBeCloseTo(1, 9);
    expect(outlineOfDraft({ type: 'ellipse', c: [0, 0], m: [2, 0], ratio: 0.5 })!.ellipses).toHaveLength(4);
    expect(outlineOfDraft({ type: 'ellipse', c: [0, 0], m: [2, 0], ratio: 0.5, start: 0, end: 1 })).toBeNull();
    // Its loop for the screen goes round the ellipse.
    expect(inLoop(loopOf(e), { x: 2.5, y: 0.1 })).toBe(true);
    expect(inLoop(loopOf(e), { x: 2.5, y: 0.9 })).toBe(false);
  });
});
