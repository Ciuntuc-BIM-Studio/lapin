import { describe, expect, it } from 'vitest';
import { aimingAt, cssZoomOf, openDelay, rivalsOf, subMenuPlace, type OpenSub } from './MenuSub';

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
  // Report 387: at 125 % interface size (CSS zoom on the bars) the submenu was placed in screen pixels and drawn in zoomed ones,
  // a quarter further off: a gap between Design and Architecture's submenu, which the pointer crossed and lost the menu.
  it('under a CSS zoom gives its place in the zoomed pixels, so it is drawn beside its item', () => {
    const z = 1.25, item = { left: 12, right: 387, top: 150 };
    const at = subMenuPlace(item, W, H, false, z);
    expect((at.left as number) * z).toBeCloseTo(item.right - 2 * z);
    expect((at.top as number) * z).toBeCloseTo(item.top - 6 * z);
    const left = subMenuPlace({ left: 1500, right: 1880, top: 150 }, W, H, true, z);
    expect(W - (left.right as number) * z).toBeCloseTo(1500 + 2 * z);
  });
  it('at no zoom places it as before', () => {
    expect(subMenuPlace({ left: 10, right: 230, top: 100 }, W, H, false, 1)).toEqual(subMenuPlace({ left: 10, right: 230, top: 100 }, W, H));
  });
  it('reads the zoom an element is drawn at, 1 where the browser does not say', () => {
    expect(cssZoomOf({ currentCSSZoom: 1.25 } as unknown as Element)).toBe(1.25);
    expect(cssZoomOf({} as Element)).toBe(1);
    expect(cssZoomOf(null)).toBe(1);
    expect(cssZoomOf({ currentCSSZoom: 0 } as unknown as Element)).toBe(1);
  });
});

// Filming (decision 1154): File → Export's submenu lost on a diagonal that crossed Collaborate below it.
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

// Report 387: a quick diagonal from Design → Architecture into its submenu crossed Interior, which opened at once and closed it.
describe('openDelay', () => {
  it('opens at once when no other submenu is open', () => expect(openDelay(false, false)).toBe(0));
  it('waits a moment when another is open, so a pointer crossing on its way there does not switch it', () => {
    expect(openDelay(true, false)).toBeGreaterThanOrEqual(150);
    expect(openDelay(true, true)).toBeGreaterThan(openDelay(true, false));
  });
});

// Report 387: a submenu inside a submenu (Design → Architecture → a tool's own ▸) closed its parent, and so itself.
describe('rivalsOf', () => {
  const node = (name: string, inside: string[] = []) => ({ name, contains: (n: unknown) => n === null ? false : inside.includes((n as { name: string }).name) || n === node });
  const sub = (id: object, host: ReturnType<typeof node>): OpenSub => ({ id, close: () => undefined, box: () => null, host: () => host });
  const design = { name: 'architecture' }, roof = { name: 'roof' }, interior = { name: 'interior' };
  const archHost = node('architecture', ['roof']);
  const a = sub(design, archHost);
  it('keeps the submenus a new one lies inside', () => {
    expect(rivalsOf([a], roof, roof as unknown as Node)).toEqual([]);
  });
  it('closes the others at the same depth', () => {
    expect(rivalsOf([a], interior, interior as unknown as Node)).toEqual([a]);
  });
  it('never counts itself', () => {
    expect(rivalsOf([a], design, archHost as unknown as Node)).toEqual([]);
  });
});
