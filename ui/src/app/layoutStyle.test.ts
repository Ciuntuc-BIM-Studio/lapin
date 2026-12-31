import { describe, expect, it } from 'vitest';
import { PRESETS } from './interface';
import { columnVisible } from '../shell/toolColumnState';
import { LAYOUT_PARTS, LAYOUT_STYLE_DEFAULT, layoutPartOn, readLayoutStyle } from './layoutStyle';

describe('the optional interface layout', () => {
  it('is off by default and from anything unreadable: the Lapin interface as it is', () => {
    for (const stored of [null, undefined, 'garbage', 12, {}, { style: 'archicad' }]) {
      const s = readLayoutStyle(stored);
      expect(s.style).toBeNull();
      for (const p of LAYOUT_PARTS) expect(layoutPartOn(s, p.id)).toBe(false);
    }
    expect(readLayoutStyle(null)).toEqual(LAYOUT_STYLE_DEFAULT);
  });

  it('turns its parts on by their default, and the user\'s own choice wins', () => {
    const on = readLayoutStyle({ style: 'infoBar' });
    expect(layoutPartOn(on, 'infoBar')).toBe(true);
    expect(layoutPartOn(on, 'classicMenus')).toBe(false);
    const mine = readLayoutStyle({ style: 'infoBar', parts: { infoBar: false, classicMenus: true } });
    expect(layoutPartOn(mine, 'infoBar')).toBe(false);
    expect(layoutPartOn(mine, 'classicMenus')).toBe(true);
  });

  it('keeps the parts\' choices while off, and leaves out unknown parts and non-booleans', () => {
    const s = readLayoutStyle({ style: null, parts: { infoBar: false, nope: true, toolColumn: 'yes' }, infoBarFolded: true });
    expect(s).toEqual({ style: null, parts: { infoBar: false }, infoBarFolded: true });
    expect(layoutPartOn(s, 'infoBar')).toBe(false);
  });

  it('says where each part mounts, each once', () => {
    expect(new Set(LAYOUT_PARTS.map((p) => p.id)).size).toBe(LAYOUT_PARTS.length);
    expect(Object.fromEntries(LAYOUT_PARTS.map((p) => [p.id, p.mount]))).toEqual({ infoBar: 'underRibbon', toolColumn: 'leftEdge', projectMap: 'sidePanel', classicMenus: 'aboveRibbon' });
  });

  it('shows no tool column on a first start, whatever the interface preset (decision 4544): only the user\'s own choice or the optional layout puts it there', () => {
    const fresh = readLayoutStyle(null);
    expect(layoutPartOn(fresh, 'toolColumn')).toBe(false);
    expect(columnVisible(null, layoutPartOn(fresh, 'toolColumn'))).toBe(false);
    // the presets say nothing of the column: it is not one of their parts
    for (const p of Object.values(PRESETS)) expect(Object.keys(p)).not.toContain('toolColumn');
    // a user who turned it on (or chose the layout) keeps it
    expect(columnVisible(true, false)).toBe(true);
    expect(columnVisible(null, layoutPartOn(readLayoutStyle({ style: 'infoBar' }), 'toolColumn'))).toBe(true);
    expect(columnVisible(false, true)).toBe(false);
  });
});
