import { describe, expect, it } from 'vitest';
import { wheelAcrossBy } from './wheelAcross';

describe('the wheel across a band', () => {
  it('moves a band wider than its window by the wheel\'s turn', () => {
    expect(wheelAcrossBy(1200, 800, 0, 40)).toBe(40);
    expect(wheelAcrossBy(1200, 800, 0, -40)).toBe(-40);
  });
  it('leaves a band that fits, and a sideways swipe, alone', () => {
    expect(wheelAcrossBy(800, 800, 0, 40)).toBe(0);
    expect(wheelAcrossBy(801, 800, 0, 40)).toBe(0);
    expect(wheelAcrossBy(1200, 800, 30, 5)).toBe(0);
  });
});
