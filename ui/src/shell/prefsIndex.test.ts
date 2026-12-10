import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { PAGES, PREFS_INDEX, pageOf, searchPrefs } from './prefsIndex';

describe('Preferences pages and search', () => {
  it('keeps the old page ids working', () => {
    for (const id of ['general', 'grid', 'display', 'libraries', 'python']) expect(pageOf(id)).toBe(id);
    expect(pageOf('coords')).toBe('grid');
    expect(pageOf('colours')).toBe('display');
    expect(pageOf('profiles')).toBe('general');
    expect(pageOf('sharing')).toBe('libraries');
    expect(pageOf('nope')).toBeNull();
    expect(pageOf(null)).toBeNull();
  });
  it('lists unique places on existing pages, each marked in the dialog', () => {
    const src = readFileSync(new URL('./PreferencesDialog.tsx', import.meta.url), 'utf8');
    const ids = PREFS_INDEX.map((e) => e.id);
    expect(new Set(ids).size).toBe(ids.length);
    for (const e of PREFS_INDEX) {
      expect(PAGES.some((p) => p.id === e.page), e.id).toBe(true);
      expect(src.includes(`data-pref="${e.id}"`) || src.includes(`'${e.id}'`), e.id).toBe(true);
    }
  });
  it('finds every place a word appears, in any order and case', () => {
    const line = searchPrefs('line').map((e) => e.id);
    expect(line).toEqual(expect.arrayContaining(['grid', 'snap-markers', 'cursor', 'polar', 'edit-outline', 'thin-lines']));
    expect(searchPrefs('SNAP  markers').map((e) => e.id)).toContain('snap-markers');
    expect(searchPrefs('')).toEqual([]);
    expect(searchPrefs('zzzzzz')).toEqual([]);
  });
  it('searches the translation and ignores accents', () => {
    const tr = (s: string) => (s === 'Theme' ? 'Temă' : s);
    expect(searchPrefs('tema', tr).map((e) => e.id)).toContain('theme');
  });
});
