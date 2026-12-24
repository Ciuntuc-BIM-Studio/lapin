import { describe, expect, it } from 'vitest';
import { chipsToHide } from './statusFit';

describe('chipsToHide (audit P29)', () => {
  const keep = [true, false, false, false, false];
  it('hides nothing when all fit', () => { expect(chipsToHide([50, 40, 40, 40, 40], 10, 400, keep)).toEqual([false, false, false, false, false]); });
  it('hides from the end, whole chips, until the rest fits', () => {
    expect(chipsToHide([50, 40, 40, 40, 40], 10, 190, keep)).toEqual([false, false, false, true, true]);
  });
  it('never hides a kept chip, even when nothing else is left', () => {
    expect(chipsToHide([50, 40], 10, 20, [true, true])).toEqual([false, false]);
  });
});
