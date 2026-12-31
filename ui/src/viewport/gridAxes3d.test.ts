import { describe, expect, it } from 'vitest';
import { axesLevel, readGridAxes3d } from './gridAxes3d';

describe('the grid axes in 3D (forum topic 663)', () => {
  it('lie on the lowest storey unless asked to follow the working one', () => {
    expect(axesLevel(false, -0.5, 3.1)).toBe(-0.5);
    expect(axesLevel(true, -0.5, 3.1)).toBe(3.1);
    expect(axesLevel(true, -0.5, null)).toBe(-0.5);
  });
  it('read what was kept, the old behaviour for anything else', () => {
    expect(readGridAxes3d(null)).toEqual({ atStorey: false, bubble: 'flat' });
    expect(readGridAxes3d({ atStorey: true, bubble: 'sphere' })).toEqual({ atStorey: true, bubble: 'sphere' });
    expect(readGridAxes3d({ atStorey: 'yes', bubble: 'cube' })).toEqual({ atStorey: false, bubble: 'flat' });
  });
});
