import { describe, expect, it } from 'vitest';
import { fitItems } from './overflowFit';

describe('fitItems (audit P5)', () => {
  const w = [100, 40, 60, 80, 90];
  const rank = [6, 2, 3, 6, 1];
  it('keeps everything when it fits', () => {
    expect(fitItems(w, rank, 410, 8, 32)).toEqual([]);
    expect(fitItems(w, rank, 402, 8, 32)).toEqual([]); // 370 + 4 gaps of 8
  });
  it('drops the lowest rank first and counts the More button', () => {
    expect(fitItems(w, rank, 401, 8, 32)).toEqual([4]);
    expect(fitItems(w, rank, 300, 8, 32)).toEqual([1, 4]);
  });
  it('among equal ranks the later goes first', () => {
    expect(fitItems([50, 50, 50], [1, 1, 1], 150, 8, 32)).toEqual([2]);
  });
  it('can put everything in the menu when there is no room', () => {
    expect(fitItems([50, 50], [1, 2], 10, 8, 32)).toEqual([0, 1]);
  });
  it('is a no-op for an empty bar', () => { expect(fitItems([], [], 100, 8, 32)).toEqual([]); });
});
