import { beforeEach, describe, expect, it } from 'vitest';
import { armRefDirection, baseMoved, clearRefDirection, nearestSegment, pickRefEdge, refDir, shapeSegments, takesRefDirection, useRefDirection } from './refDirection';
import { resolveAim } from './cad/aim';
import { useCad } from './cad/session';

describe('Parallel and Perpendicular to a picked edge (forum topic 358, decision 1085)', () => {
  beforeEach(() => clearRefDirection());

  it('takes the edge\'s direction, or the one square to it', () => {
    expect(refDir({ x: 0, y: 0 }, { x: 3, y: 4 }, 'parallel')).toEqual({ x: 0.6, y: 0.8 });
    expect(refDir({ x: 0, y: 0 }, { x: 3, y: 4 }, 'perpendicular')).toEqual({ x: -0.8, y: 0.6 });
    expect(refDir({ x: 1, y: 1 }, { x: 1, y: 1 }, 'parallel')).toBeNull();
  });

  it('finds the straight edges of shapes and the one nearest the click', () => {
    const segs = shapeSegments([
      { type: 'line', a: { x: 0, y: 0 }, b: { x: 10, y: 0 } },
      { type: 'line', a: { x: 5, y: 5 }, b: { x: 5, y: 5 } },
      { type: 'polyline', pts: [{ x: 0, y: 2 }, { x: 4, y: 2 }, { x: 4, y: 6 }], closed: true, bulges: [0, 0.5, 0] },
      { type: 'circle', c: { x: 0, y: 0 }, r: 1 },
    ]);
    // The point is no edge, nor the circle, nor the bulged side: the line, the polyline's first side and its closing one.
    expect(segs).toHaveLength(3);
    expect(nearestSegment({ x: 3, y: 0.05 }, segs, 0.1)).toEqual({ a: { x: 0, y: 0 }, b: { x: 10, y: 0 } });
    expect(nearestSegment({ x: 3, y: 1 }, segs, 0.1)).toBeNull();
  });

  it('arms, picks the edge, and lets go once the segment\'s start moves on', () => {
    expect(pickRefEdge({ x: 0, y: 0 }, [], 1)).toBe(false);
    // Nothing drawing straight segments: nothing to arm.
    useCad.setState({ command: null });
    armRefDirection('perpendicular');
    expect(useRefDirection.getState().arming).toBeNull();
    useCad.setState({ command: 'LINE' });
    armRefDirection('perpendicular');
    expect(useRefDirection.getState().arming).toBe('perpendicular');
    expect(pickRefEdge({ x: 9, y: 9 }, [{ a: { x: 0, y: 0 }, b: { x: 10, y: 0 } }], 0.5)).toBe(false);
    expect(useRefDirection.getState().arming).toBe('perpendicular');
    expect(pickRefEdge({ x: 2, y: 0.1 }, [{ a: { x: 0, y: 0 }, b: { x: 10, y: 0 } }], 0.5)).toBe(true);
    expect(useRefDirection.getState()).toMatchObject({ arming: null, lock: { kind: 'perpendicular', dir: { x: -0, y: 1 } } });
    // The same button again lets go.
    armRefDirection('perpendicular');
    expect(useRefDirection.getState()).toMatchObject({ arming: null, lock: null });
    expect(baseMoved(null, { x: 1, y: 1 })).toBe(false);
    expect(baseMoved({ x: 1, y: 1 }, { x: 1, y: 1 })).toBe(false);
    expect(baseMoved({ x: 1, y: 1 }, { x: 2, y: 1 })).toBe(true);
    expect(baseMoved({ x: 1, y: 1 }, null)).toBe(true);
    useCad.setState({ command: null });
  });

  it('holds the cursor on the line from the last point, whatever ortho or a guide would do', () => {
    const dir = refDir({ x: 0, y: 0 }, { x: 1, y: 1 }, 'parallel')!;
    const a = resolveAim({ x: 3, y: 1 }, { base: { x: 0, y: 0 }, ortho: true, polar: false, snap: null, acquired: [], tol: 0.1, along: { from: { x: 0, y: 0 }, dir, locked: true } });
    expect(a.point.x).toBeCloseTo(2, 9);
    expect(a.point.y).toBeCloseTo(2, 9);
  });

  it('serves the tools that draw straight segments', () => {
    expect(['twoPoints', 'polyline', 'polygon'].every(takesRefDirection)).toBe(true);
    expect(['point', 'pick', 'threePoints', undefined].some(takesRefDirection)).toBe(false);
  });
});
