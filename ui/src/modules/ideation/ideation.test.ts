import { describe, expect, it } from 'vitest';
import { fit, snapPoint, toModel, toScreen } from './store';

describe('the ideation board canvas', () => {
  it('snaps a corner to a nearby corner first, else to the 10 cm grid', () => {
    expect(snapPoint([4.03, 3.98], [[4, 4]], 0.1)).toEqual([4, 4]);
    expect(snapPoint([4.03, 3.94], [[9, 9]], 0.1)).toEqual([4, 3.9]);
  });

  it('maps metres to the screen with y up, and back', () => {
    const f = { scale: 50, ox: 100, oy: 400 };
    expect(toScreen(f, [2, 3])).toEqual([200, 250]);
    expect(toModel(f, 200, 250)).toEqual([2, 3]);
  });

  it('fits the points in the box', () => {
    const f = fit([[0, 0], [10, 5]], 1120, 620);
    const [x1, y1] = toScreen(f, [0, 0]);
    const [x2, y2] = toScreen(f, [10, 5]);
    expect(x1).toBeGreaterThanOrEqual(0);
    expect(x2).toBeLessThanOrEqual(1120);
    expect(y2).toBeGreaterThanOrEqual(0);
    expect(y1).toBeLessThanOrEqual(620);
  });
});
