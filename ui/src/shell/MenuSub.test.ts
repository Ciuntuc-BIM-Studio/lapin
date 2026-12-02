import { describe, expect, it } from 'vitest';
import { subMenuPlace } from './MenuSub';

// Forum topic 327: Help → Language, at the window's right edge, opened at the far left (`.menu`'s left: 0 won over right).
describe('subMenuPlace', () => {
  const W = 1920, H = 1032;
  it('opens to the left of an item at the right edge, with left cleared', () => {
    const at = subMenuPlace({ left: 1705, right: 1910, top: 419 }, W, H, true);
    expect(at).toEqual({ left: 'auto', right: W - 1705 - 2, top: 413 });
  });
  it('opens to the right by default', () => {
    expect(subMenuPlace({ left: 10, right: 230, top: 100 }, W, H)).toEqual({ left: 228, right: 'auto', top: 94 });
  });
  it('turns to the other side when the side asked for has no room', () => {
    expect(subMenuPlace({ left: 1700, right: 1900, top: 100 }, W, H).left).toBe('auto');
    expect(subMenuPlace({ left: 20, right: 220, top: 100 }, W, H, true).right).toBe('auto');
  });
  it('keeps a submenu low on the window inside it', () => {
    expect(subMenuPlace({ left: 10, right: 230, top: 1000 }, W, H).top).toBe(H - 320);
  });
});
