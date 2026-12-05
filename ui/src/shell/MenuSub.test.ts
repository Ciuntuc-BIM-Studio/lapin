import { describe, expect, it } from 'vitest';
import { aimingAt, subMenuPlace } from './MenuSub';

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

// Filming (decision 1148): File → Export's submenu lost on a diagonal that crossed Collaborate below it.
describe('aimingAt', () => {
  // Export's submenu opened to the right of a menu 240 px wide, from y 200 to 420.
  const sub = { left: 240, right: 500, top: 200, bottom: 420 };
  it('a diagonal down and right from the item towards the submenu is aiming at it', () => {
    expect(aimingAt({ x: 180, y: 210 }, { x: 196, y: 226 }, sub)).toBe(true);
  });
  it('a move straight down the menu (to Collaborate) is not', () => {
    expect(aimingAt({ x: 180, y: 210 }, { x: 180, y: 240 }, sub)).toBe(false);
  });
  it('a move to the left, away from the submenu, is not', () => {
    expect(aimingAt({ x: 180, y: 210 }, { x: 160, y: 230 }, sub)).toBe(false);
  });
  it('a steep move that leaves the triangle is not', () => {
    expect(aimingAt({ x: 180, y: 210 }, { x: 182, y: 300 }, sub)).toBe(false);
  });
  it('standing still is not', () => {
    expect(aimingAt({ x: 180, y: 210 }, { x: 180, y: 210 }, sub)).toBe(false);
  });
  it('works for a submenu opened to the left', () => {
    const left = { left: 0, right: 200, top: 100, bottom: 300 };
    expect(aimingAt({ x: 260, y: 110 }, { x: 245, y: 125 }, left)).toBe(true);
    expect(aimingAt({ x: 260, y: 110 }, { x: 275, y: 125 }, left)).toBe(false);
  });
});
