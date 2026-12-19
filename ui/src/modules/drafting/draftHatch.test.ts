import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { closesShape, hatchOf, hatchOriginGrip, infillArgs, originGripAt, takesFill } from './draftHatch';

const node = (props: Record<string, unknown>): NodeDto =>
  ({ id: 'd1', type: 'IfcAnnotation', name: 'X', storeyId: null, editable: true, props: { predefinedType: 'DRAFT', viewId: 'v1', ...props } }) as unknown as NodeDto;

const square = { type: 'polyline', pts: [[0, 0], [2, 0], [2, 2], [0, 2]], closed: true };

describe('a closed shape that carries a fill (report #216, decision 1054)', () => {
  it('takes closed polylines, circles and whole ellipses, not lines or open polylines', () => {
    expect(closesShape(square)).toBe(true);
    expect(closesShape({ type: 'circle', c: [0, 0], r: 1 })).toBe(true);
    expect(closesShape({ type: 'ellipse', c: [0, 0], m: [2, 0], ratio: 0.5 })).toBe(true);
    expect(closesShape({ type: 'ellipse', c: [0, 0], m: [2, 0], ratio: 0.5, start: 0, end: 1 })).toBe(false);
    expect(closesShape({ ...square, closed: false })).toBe(false);
    expect(closesShape({ type: 'line', a: [0, 0], b: [1, 0] })).toBe(false);
    // Two points close only with an arc side between them.
    expect(closesShape({ type: 'polyline', pts: [[0, 0], [2, 0]], closed: true })).toBe(false);
    expect(closesShape({ type: 'polyline', pts: [[0, 0], [2, 0]], bulges: [1, 1], closed: true })).toBe(true);
  });

  it('reads a hatch\'s fields or a shape\'s own, and puts one on or takes it off', () => {
    expect(hatchOf(node({ hatch: { pattern: 'LINES45', loops: [] } }))?.field).toBe('hatch');
    expect(hatchOf(node({ shape: square, infill: { pattern: 'SOLID' } }))?.field).toBe('infill');
    expect(hatchOf(node({ shape: square }))).toBeNull();
    expect(infillArgs(['a', 'b'], 'SOLID')).toEqual({ ids: ['a', 'b'], infill: { pattern: 'SOLID' } });
    expect(infillArgs(['a'], null)).toEqual({ ids: ['a'], infill: null });
  });
});

describe('the hatch origin grip (report #221, decision 1053)', () => {
  it('stands on the origin, else on the outline\'s first point, and drops the origin there', () => {
    expect(originGripAt(node({ hatch: { pattern: 'LINES45', origin: [0.5, 0.25], loops: [[[1, 1], [3, 1], [3, 3]]] } }))).toEqual({ x: 0.5, y: 0.25 });
    // None of its own (GitHub issue #241): in the middle of its outline's bounds, not on a corner, whose grip took every drag.
    expect(originGripAt(node({ hatch: { pattern: 'LINES45', loops: [[[1, 1], [3, 1], [3, 3]]] } }))).toEqual({ x: 2, y: 2 });
    expect(originGripAt(node({ shape: square, infill: { pattern: 'LINES45' } }))).toEqual({ x: 1, y: 1 });
    expect(originGripAt(node({ shape: { type: 'spline', pts: [[0, 0], [4, 0], [4, 2]], closed: true }, infill: { pattern: 'LINES45' } }))).toEqual({ x: 2, y: 1 });
    expect(originGripAt(node({ shape: { type: 'circle', c: [4, 5], r: 1 }, infill: { pattern: 'LINES45' } }))).toEqual({ x: 4, y: 5 });
    const g = hatchOriginGrip(node({ shape: square, infill: { pattern: 'LINES45' } }))!;
    expect(g.key).toBe('hatchOrigin');
    expect(g.yields).toBe(true);
    expect(g.view).toBe('v1');
    expect(g.step!({ x: 0.3, y: 0.7 })).toEqual({ command: 'drafting.updateDraft', args: { ids: ['d1'], infill: { origin: [0.3, 0.7] } } });
    const h = hatchOriginGrip(node({ hatch: { pattern: 'LINES45', loops: [[[1, 1], [3, 1], [3, 3]]] } }))!;
    expect(h.step!({ x: 2, y: 2 })).toEqual({ command: 'drafting.updateDraft', args: { ids: ['d1'], hatch: { origin: [2, 2] } } });
  });

  it('has none on a solid fill or a shape without one', () => {
    expect(hatchOriginGrip(node({ shape: square, infill: { pattern: 'SOLID' } }))).toBeNull();
    expect(hatchOriginGrip(node({ shape: square }))).toBeNull();
  });
});

describe('an open spline takes a fill (report #226 follow-up, decision 1262)', () => {
  it('of three points or more, as Enter finishes it; two close no area', () => {
    expect(takesFill({ type: 'spline', pts: [[0, 0], [2, 1], [4, 0]], closed: false })).toBe(true);
    expect(takesFill({ type: 'spline', pts: [[0, 0], [2, 1]], closed: false })).toBe(false);
    expect(takesFill({ type: 'spline', pts: [[0, 0], [2, 1], [4, 0]], closed: true })).toBe(true);
  });
});
