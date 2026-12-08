import { describe, expect, it } from 'vitest';
import { applySnapLook, DEFAULT_SNAP_LOOK, readSnapLook, snapLookVars, withOpacity } from './snapLook';
import { readPrefs } from '../../app/prefs';

/** The snap markers' look (forum topic 403): kept as set, read back safely, the defaults the look there was. */
describe('snap markers look', () => {
  it('reads what was kept, clamped, and anything unreadable at its default', () => {
    expect(readSnapLook(null)).toEqual(DEFAULT_SNAP_LOOK);
    expect(readPrefs({}).snapLook).toEqual(DEFAULT_SNAP_LOOK);
    const l = readSnapLook({ textSize: 99, textColor: '#FF0000', bold: true, outline: 2, outlineColor: 'white', outlineOpacity: 0.5, markerSize: 0.1, lineWidth: 3, markerColor: '#00ff00' });
    expect(l).toEqual({ textSize: 40, textColor: '#ff0000', bold: true, outline: 2, outlineColor: '#ffffff', outlineOpacity: 0.5, markerSize: 0.5, lineWidth: 3, markerColor: '#00ff00' });
  });

  it('sets only what differs from the usual look, so each callout keeps its own size until a size is chosen', () => {
    expect(Object.values(snapLookVars(DEFAULT_SNAP_LOOK)).every((v) => v == null)).toBe(true);
    const v = snapLookVars({ ...DEFAULT_SNAP_LOOK, textSize: 14, bold: true, outline: 2, outlineOpacity: 0.5, markerColor: '#0000ff' });
    expect(v['--snap-text-size']).toBe('14px');
    expect(v['--snap-text-weight']).toBe('700');
    // The outline straddles the letters' edge: twice as wide a stroke, under the fill.
    expect(v['--snap-outline-width']).toBe('4px');
    expect(v['--snap-outline-color']).toBe(withOpacity('#ffffff', 0.5));
    // A marker colour of its own colours the text too, until the text has one.
    expect(v['--snap-text-color']).toBe('#0000ff');
    const set = new Map<string, string>();
    applySnapLook({ ...DEFAULT_SNAP_LOOK, textSize: 12 }, { style: { setProperty: (k, x) => set.set(k, x), removeProperty: (k) => set.delete(k) } });
    expect([...set]).toEqual([['--snap-text-size', '12px']]);
    expect(withOpacity('#1f9d55', 1)).toBe('rgba(31, 157, 85, 1)');
  });
});
