import { describe, expect, it } from 'vitest';
import { roundSize } from './stairRound';

describe('roundSize (in-app report #323)', () => {
  it('takes the inner radius and the width as before', () => {
    expect(roundSize({ width: 0.8, innerRadius: 0.12 })).toEqual({ inner: 0.12, width: 0.8 });
  });
  it('keeps the outer radius given with the width', () => {
    const r = roundSize({ width: 0.8, innerRadius: 0.12, radiusBy: 'outer', outerRadius: 1 });
    expect(r.inner).toBeCloseTo(0.2, 9);
    expect(r.width).toBeCloseTo(0.8, 9);
  });
  it('puts the width between two radii', () => {
    const r = roundSize({ width: 0.6, innerRadius: 0.15, radiusBy: 'both', outerRadius: 1.05 });
    expect(r.inner).toBeCloseTo(0.15, 9);
    expect(r.width).toBeCloseTo(0.9, 9);
  });
  it('never makes the inner radius under 30 mm', () => {
    expect(roundSize({ width: 1.2, radiusBy: 'outer', outerRadius: 1 }).inner).toBe(0.03);
  });
});
