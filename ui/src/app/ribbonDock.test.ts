import { describe, expect, it } from 'vitest';
import { EMPTY_BAR, clampBar, placeOf, readDock, withBar, withBarTool, withPlace, withoutBarTool } from './ribbonDock';

describe('ribbon dock', () => {
  it('defaults to the top ribbon and no bar', () => {
    const s = readDock(null);
    expect(placeOf(s, 'architecture')).toBe('top');
    expect(s.bars).toEqual({});
  });
  it('keeps the place per workspace, and top removes it', () => {
    let s = withPlace(readDock(null), 'architecture', 'left');
    s = withPlace(s, 'mep', 'right');
    expect(placeOf(s, 'architecture')).toBe('left');
    expect(placeOf(s, 'mep')).toBe('right');
    expect(placeOf(s, 'all')).toBe('top');
    expect(withPlace(s, 'mep', 'top').place).toEqual({ architecture: 'left' });
  });
  it('reads what was kept and drops the unreadable', () => {
    const s = readDock({ place: { a: 'left', b: 'bottom', c: 'top' }, bars: { a: { tools: ['x', 'x', 3, 'y'], x: 10, y: 'no', collapsed: true }, b: 7 } });
    expect(s.place).toEqual({ a: 'left' });
    expect(s.bars.a).toEqual({ tools: ['x', 'y'], x: 10, y: EMPTY_BAR.y, collapsed: true });
    expect(s.bars.b).toBeUndefined();
  });
  it('adds a tool once and moves it when added again', () => {
    let b = withBarTool(EMPTY_BAR, 'wall');
    b = withBarTool(b, 'door');
    b = withBarTool(b, 'wall');
    expect(b.tools).toEqual(['door', 'wall']);
    expect(withBarTool(b, 'wall', 0).tools).toEqual(['wall', 'door']);
    expect(withoutBarTool(b, 'door').tools).toEqual(['wall']);
  });
  it('an added tool opens a collapsed bar; bars are per workspace', () => {
    const s = withBar(readDock(null), 'draft', (b) => withBarTool({ ...b, collapsed: true }, 'line'));
    expect(s.bars.draft.collapsed).toBe(false);
    expect(s.bars.architecture).toBeUndefined();
  });
  it('keeps the bar inside the window', () => {
    expect(clampBar(-20, 5000, { w: 1000, h: 700 })).toEqual({ x: 0, y: 660 });
    expect(clampBar(2000, 10, { w: 1000, h: 700 })).toEqual({ x: 940, y: 10 });
  });
});
