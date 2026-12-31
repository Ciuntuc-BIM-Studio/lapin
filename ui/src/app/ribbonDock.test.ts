import { describe, expect, it } from 'vitest';
import {
  DIVIDER, EMPTY_BAR, railPlaceOf, withRailPlace, activeItems, barHasTool, clampBar, dividerLabel, isDivider, namedDivider, placeOf, readDock, tabName, withActiveTab, withBar, withBarTool, withDivider,
  withNewTab, withPlace, withClosed, withTabName, withoutBarItemAt, withoutBarTool, withoutTab,
} from './ribbonDock';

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

  describe('dividers, groups and tabs (forum topic 454)', () => {
    it('a divider is an item of the list, named or not; tools never look like one', () => {
      expect(isDivider(DIVIDER)).toBe(true);
      expect(isDivider(namedDivider('Walls'))).toBe(true);
      expect(dividerLabel(namedDivider('Walls'))).toBe('Walls');
      expect(dividerLabel(DIVIDER)).toBe('');
      expect(isDivider('wall')).toBe(false);
      expect(namedDivider('  ')).toBe(DIVIDER);
    });
    it('puts a divider where asked (at the end by default), as many as wanted, between tools', () => {
      let b = withBarTool(withBarTool(EMPTY_BAR, 'wall'), 'door');
      b = withDivider(b);
      b = withBarTool(b, 'window');
      b = withDivider(b, 1, 'Openings');
      expect(b.tools).toEqual(['wall', namedDivider('Openings'), 'door', DIVIDER, 'window']);
      expect(withoutBarItemAt(b, 1).tools).toEqual(['wall', 'door', DIVIDER, 'window']);
      expect(withoutBarTool(b, 'door').tools).toEqual(['wall', namedDivider('Openings'), DIVIDER, 'window']);
    });
    it('a tool is once on a tab, but may be on several', () => {
      let b = withBarTool(EMPTY_BAR, 'wall');
      b = withNewTab(b, 'Openings');
      b = withBarTool(b, 'wall');
      b = withBarTool(b, 'wall');
      expect(b.tabs).toEqual([{ name: 'Openings', tools: ['wall'] }]);
      expect(b.tools).toEqual(['wall']);
      expect(barHasTool(b, 'wall')).toBe(true);
      expect(barHasTool(b, 'door')).toBe(false);
    });
    it('a new tab becomes the active one, tools go to the active tab, and tabs can be switched, renamed and removed', () => {
      let b = withBarTool(EMPTY_BAR, 'wall');
      b = withNewTab(b, 'Openings');
      expect(b.tab).toBe(1);
      b = withDivider(withBarTool(b, 'door'));
      expect(activeItems(b)).toEqual(['door', DIVIDER]);
      b = withActiveTab(b, 0);
      expect(activeItems(b)).toEqual(['wall']);
      expect(tabName(b, 0)).toBe('Tools');
      b = withTabName(b, 0, 'Main');
      b = withTabName(b, 1, 'Doors');
      expect(tabName(b, 0)).toBe('Main');
      expect(tabName(b, 1)).toBe('Doors');
      b = withActiveTab(b, 1);
      b = withoutTab(b, 1);
      expect(b.tabs).toBeUndefined();
      expect(b.tab ?? 0).toBe(0);
      expect(activeItems(b)).toEqual(['wall']);
    });
    it('removing the main tab with others makes the first other the main one', () => {
      let b = withBarTool(EMPTY_BAR, 'wall');
      b = withNewTab(b, 'Second');
      b = withBarTool(b, 'door');
      b = withoutTab(b, 0);
      expect(b.tools).toEqual(['door']);
      expect(b.tabs).toBeUndefined();
      expect(b.tab ?? 0).toBe(0);
    });
    it('an active tab that is gone reads as the first, and what was kept comes back', () => {
      const s = readDock({ bars: { a: { tools: ['x', '-', 'x', '-:G'], tabs: [{ name: 'T', tools: ['y', 'y', 7] }, { tools: ['z'] }, 3], tab: 9, mainName: 'Mine', x: 1, y: 2, collapsed: false } } });
      expect(s.bars.a.tools).toEqual(['x', '-', '-:G']);
      expect(s.bars.a.tabs).toEqual([{ name: 'T', tools: ['y'] }, { name: 'Tab 3', tools: ['z'] }]);
      expect(s.bars.a.tab).toBeUndefined();
      expect(s.bars.a.mainName).toBe('Mine');
      expect(activeItems(s.bars.a)).toEqual(['x', '-', '-:G']);
    });
  });

  it('keeps the general tools rail at the right unless a workspace moved it to the left', () => {
    const s = readDock(null);
    expect(railPlaceOf(s, 'architecture')).toBe('right');
    const left = withRailPlace(s, 'architecture', 'left');
    expect(railPlaceOf(left, 'architecture')).toBe('left');
    expect(railPlaceOf(left, 'mep')).toBe('right');
    expect(withRailPlace(left, 'architecture', 'right').railPlace).toEqual({});
  });
  it('reads the rail places kept, anything unreadable left out', () => {
    expect(readDock({ railPlace: { a: 'left', b: 'top', c: 7 } }).railPlace).toEqual({ a: 'left' });
  });
});

describe('closing the floating toolbar (forum topic 661)', () => {
  it('hides it with its tools kept, and is read back closed', () => {
    const b = withClosed(withBarTool(EMPTY_BAR, 'a.tool'), true);
    expect(b.closed).toBe(true);
    expect(b.tools).toEqual(['a.tool']);
    expect(readDock({ bars: { w: b } }).bars.w.closed).toBe(true);
    expect(readDock({ bars: { w: { ...b, closed: 'yes' } } }).bars.w.closed).toBeUndefined();
  });
  it('is shown again by opening it, or by adding a tool to it', () => {
    const closed = withClosed(EMPTY_BAR, true);
    expect(withClosed(closed, false).closed).toBeUndefined();
    expect(withBarTool(closed, 'b.tool').closed).toBeUndefined();
  });
});
