/** The box asking for values stays whole inside the window, by its measured size (filming, decision 1148). */

import { describe, expect, it } from 'vitest';
import { askBoxPlace } from './AskBox';

const win = { w: 1280, h: 720 };

describe('askBoxPlace', () => {
  it('opens beside the pointer when there is room', () => {
    expect(askBoxPlace(100, 100, { w: 320, h: 140 }, 1, win)).toEqual({ left: 114, top: 114 });
  });
  it('near the bottom edge, rises by the measured height so OK is not cut off', () => {
    // The Save as box opened from the Export button low in the window: one field, 140 px tall.
    const { top } = askBoxPlace(600, 700, { w: 320, h: 140 }, 1, win);
    expect(top + 140).toBeLessThanOrEqual(win.h);
  });
  it('near the right edge, moves left by the measured width', () => {
    const { left } = askBoxPlace(1270, 100, { w: 420, h: 140 }, 1, win);
    expect(left + 420).toBeLessThanOrEqual(win.w);
  });
  it('before it is measured, an estimate keeps a box of a few fields inside', () => {
    const { top } = askBoxPlace(600, 710, null, 3, win);
    expect(top + 90 + 3 * 34).toBeLessThanOrEqual(win.h);
  });
  it('never goes above or left of the window', () => {
    expect(askBoxPlace(0, 0, { w: 2000, h: 2000 }, 9, win)).toEqual({ left: 4, top: 4 });
  });
});
