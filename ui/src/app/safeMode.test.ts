/** Break the glass (report 172, decision 1273): safe mode and Reset preferences. */

import { describe, expect, it } from 'vitest';
import { FAILED_STARTS, clearPreferences, isResetKey, safeReason, shieldStorage } from './safeMode';

/** A storage of its own (its own prototype, so the shield patches only it). */
class FakeStorage {
  private m = new Map<string, string>();
  get length() { return this.m.size; }
  key(i: number) { return [...this.m.keys()][i] ?? null; }
  getItem(k: string) { return this.m.get(k) ?? null; }
  setItem(k: string, v: string) { this.m.set(k, String(v)); }
  removeItem(k: string) { this.m.delete(k); }
  clear() { this.m.clear(); }
  raw(k: string) { return this.m.get(k); }
}

describe('safe mode', () => {
  it('comes from the address, the ask, the desktop\'s flag or starts that did not finish', () => {
    expect(safeReason({ search: '?safe=1', safeNext: null, starting: null })).toBe('address');
    expect(safeReason({ search: '?a=2&safe=true', safeNext: null, starting: null })).toBe('address');
    expect(safeReason({ search: '', safeNext: '1', starting: null })).toBe('asked');
    expect(safeReason({ search: '', safeNext: null, starting: null, desktopFlag: true })).toBe('desktop');
    expect(safeReason({ search: '', safeNext: null, starting: String(FAILED_STARTS) })).toBe('failedStarts');
    expect(safeReason({ search: '', safeNext: null, starting: '1' })).toBeNull();
    expect(safeReason({ search: '?safety=1', safeNext: null, starting: null })).toBeNull();
  });
  it('reads the workspace\'s settings as absent and keeps their changes in memory, the user\'s own untouched', () => {
    const s = new FakeStorage();
    s.setItem('lapin.prefs', '{"theme":"graphite"}');
    s.setItem('lapin.titleBlocks', '[1]');
    shieldStorage(s as unknown as Storage);
    expect(s.getItem('lapin.prefs')).toBeNull();
    expect(s.getItem('lapin.titleBlocks')).toBe('[1]');
    s.setItem('lapin.prefs', '{"theme":"paper"}');
    expect(s.getItem('lapin.prefs')).toBe('{"theme":"paper"}');
    expect(s.raw('lapin.prefs')).toBe('{"theme":"graphite"}');
    s.removeItem('lapin.prefs');
    expect(s.raw('lapin.prefs')).toBe('{"theme":"graphite"}');
  });
});

describe('Reset preferences', () => {
  it('takes the workspace and the preferences, and keeps the libraries, the recent projects, the language and the extensions', () => {
    const s = new FakeStorage();
    for (const k of ['lapin.prefs', 'lapin.panels', 'lapin.interface', 'lapin.shortcuts', 'lapin.graphPalette.g1', 'lapin.titleBlocks', 'lapin.symbols', 'lapin.recent', 'lapin.lang', 'lapin.extensions', 'lapin.priceLists', 'other']) s.setItem(k, 'x');
    expect(clearPreferences(s as unknown as Storage)).toBe(5);
    expect([...Array(s.length).keys()].map((i) => s.key(i)).sort()).toEqual(['lapin.extensions', 'lapin.lang', 'lapin.priceLists', 'lapin.recent', 'lapin.symbols', 'lapin.titleBlocks', 'other']);
  });
  it('knows the keys it resets', () => {
    expect(isResetKey('lapin.prefs')).toBe(true);
    expect(isResetKey('lapin.scriptPalette.x')).toBe(true);
    expect(isResetKey('lapin.myTools')).toBe(false);
  });
});
