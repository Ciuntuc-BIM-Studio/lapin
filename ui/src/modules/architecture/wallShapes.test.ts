import { describe, expect, it } from 'vitest';
import { betweenLines, outlineShape, pickedPiece, splineShape, straightPiece, WALL_SHAPE_METHODS } from './wallShapes';
import { circleOutline, rectangleOutline } from '../../viewport/outlineShape';

describe('the Wall tool\'s shapes (GitHub #68)', () => {
  it('offers its shapes and picks beside Line and the arcs', () => {
    expect(WALL_SHAPE_METHODS.map((m) => m.id)).toEqual(['rectangle', 'rotated', 'circle', 'ellipse', 'spline', 'pickLine', 'pickShape', 'between']);
  });

  it('sends a rectangle as a closed polyline and a circle with its quarter arcs as bulges', () => {
    expect(outlineShape(rectangleOutline({ x: 0, y: 0 }, { x: 4, y: 3 }))).toEqual({ type: 'polyline', pts: [[0, 0], [4, 0], [4, 3], [0, 3]], closed: true });
    const c = circleOutline({ x: 0, y: 0 }, { x: 2, y: 0 })!;
    const s = outlineShape(c.pts, c.arcs) as { bulges: number[] };
    // A quarter arc turning anticlockwise: tan(90° / 4).
    for (const b of s.bulges) expect(b).toBeCloseTo(Math.tan(Math.PI / 8), 9);
  });

  it('sends a spline open, or closed when its first point came again last', () => {
    expect(splineShape([{ x: 0, y: 0 }, { x: 1, y: 1 }, { x: 2, y: 0 }])).toEqual({ type: 'spline', pts: [[0, 0], [1, 1], [2, 0]] });
    expect(splineShape([{ x: 0, y: 0 }, { x: 1, y: 1 }, { x: 2, y: 0 }, { x: 0, y: 0 }])).toEqual({ type: 'spline', pts: [[0, 0], [1, 1], [2, 0]], closed: true });
    expect(splineShape([{ x: 0, y: 0 }])).toBeNull();
  });

  it('picks a polyline\'s side nearest the click, its bulge kept, and a line whole', () => {
    const poly = { type: 'polyline', pts: [[0, 0], [4, 0], [4, 3]], closed: false, bulges: [0, 0.5, 0] };
    expect(pickedPiece(poly, { x: 2, y: 0.1 })).toEqual({ shape: { type: 'polyline', pts: [[0, 0], [4, 0]], closed: false }, whole: false });
    expect(pickedPiece(poly, { x: 4.2, y: 2 })).toEqual({ shape: { type: 'polyline', pts: [[4, 0], [4, 3]], closed: false, bulges: [0.5, 0] }, whole: false });
    const line = { type: 'line', a: [0, 0], b: [3, 0] };
    expect(pickedPiece(line, { x: 1, y: 0 })).toEqual({ shape: line, whole: true });
    expect(straightPiece(poly, { x: 4.2, y: 2 })).toBeNull();
  });

  it('centres a wall between two parallel lines over the length where both run', () => {
    const r = betweenLines({ a: { x: 0, y: 0 }, b: { x: 10, y: 0 } }, { a: { x: 12, y: 0.3 }, b: { x: 2, y: 0.3 } });
    expect(typeof r).toBe('object');
    if (typeof r === 'string') return;
    expect(r.a.x).toBeCloseTo(2, 9);
    expect(r.b.x).toBeCloseTo(10, 9);
    expect(r.a.y).toBeCloseTo(0.15, 9);
    expect(r.gap).toBeCloseTo(0.3, 9);
    expect(betweenLines({ a: { x: 0, y: 0 }, b: { x: 10, y: 0 } }, { a: { x: 0, y: 1 }, b: { x: 10, y: 2 } })).toMatch(/not parallel/);
    expect(betweenLines({ a: { x: 0, y: 0 }, b: { x: 10, y: 0 } }, { a: { x: 11, y: 0.3 }, b: { x: 15, y: 0.3 } })).toMatch(/side by side/);
  });
});
