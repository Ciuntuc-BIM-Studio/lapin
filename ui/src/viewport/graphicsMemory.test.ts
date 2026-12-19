import { describe, expect, it } from 'vitest';
import { BUDGET_MIB, BYTES_PER_PIXEL, memoryRatio } from './graphicsMemory';

describe('the 3D view\'s pixel ratio under the memory budget', () => {
  it('keeps the screen\'s density on a window that fits', () => {
    expect(memoryRatio(2, 800, 600, 'medium', 'auto')).toBe(2);
    expect(memoryRatio(2, 2000, 1200, 'realistic', 'auto')).toBe(2);
    expect(memoryRatio(2, 2800, 1600, 'drawing', 'auto')).toBe(2);
    expect(memoryRatio(1, 3000, 2000, 'realistic', 'auto')).toBe(1);
  });

  it('lowers it on a window too large for the budget, in the Medium view more than in the drawing', () => {
    const medium = memoryRatio(2, 3000, 1800, 'medium', 'auto');
    const drawing = memoryRatio(2, 3000, 1800, 'drawing', 'auto');
    expect(medium).toBeLessThan(2);
    expect(medium).toBeGreaterThan(1);
    expect(drawing).toBeGreaterThan(medium);
    // The buffers made at that ratio stay in the budget.
    const bytes = 3000 * 1800 * medium * medium * BYTES_PER_PIXEL.medium;
    expect(bytes).toBeLessThanOrEqual(BUDGET_MIB * 1024 * 1024);
  });

  it('never goes under one pixel to the point, and leaves a lower density as it is', () => {
    expect(memoryRatio(2, 6000, 4000, 'medium', 'auto')).toBe(1);
    expect(memoryRatio(0.75, 6000, 4000, 'medium', 'auto')).toBe(0.75);
  });

  it('draws at the screen\'s density when the setting is Full, and survives a bad density', () => {
    expect(memoryRatio(2, 3000, 2000, 'realistic', 'full')).toBe(2);
    expect(memoryRatio(Number.NaN, 800, 600, 'medium', 'auto')).toBe(1);
  });
});
