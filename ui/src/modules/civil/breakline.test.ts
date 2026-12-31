import { describe, expect, it } from 'vitest';
import { breaklinePoints } from './breakline';

describe('a breakline drawn on the terrain (civil.setBreakline)', () => {
  const pts = [{ x: 0, y: 0 }, { x: 3, y: 4 }, { x: 3, y: 9 }];
  it("takes the ground's height at each point, a point off the ground the nearest one's", () => {
    expect(breaklinePoints(pts, [100.2, 100.5, 101], 'ground')).toEqual([[0, 0, 100.2], [3, 4, 100.5], [3, 9, 101]]);
    expect(breaklinePoints(pts, [100.2, null, 101], 'ground')).toEqual([[0, 0, 100.2], [3, 4, 100.2], [3, 9, 101]]);
  });
  it('or a straight grade from its start to its end, by length along it', () => {
    // 5 m then 5 m: the middle point halfway between 100 and 99.
    expect(breaklinePoints(pts, [0, 0, 0], 'grade', 100, 99)).toEqual([[0, 0, 100], [3, 4, 99.5], [3, 9, 99]]);
  });
  it("is kept surveyed: model heights plus the terrain's datum", () => {
    expect(breaklinePoints(pts.slice(0, 2), [0.2, 0.5], 'ground', 0, 0, 100)).toEqual([[0, 0, 100.2], [3, 4, 100.5]]);
    expect(breaklinePoints(pts, [0, 0, 0], 'grade', 1, 0, 100)).toEqual([[0, 0, 101], [3, 4, 100.5], [3, 9, 100]]);
  });
});
