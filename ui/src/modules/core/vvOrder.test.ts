import { describe, expect, it } from 'vitest';
import { inOrder, readAlphabetical, writeAlphabetical } from './vvOrder';

describe('Visibility / Graphics alphabetical order', () => {
  const cats = ['walls', 'slabs', 'roofs', 'columns', 'doors', 'furniture', 'topography', 'other'];
  const name = (c: string) => c[0].toUpperCase() + c.slice(1);
  it('keeps the engine order when off', () => {
    expect(inOrder(cats, name, 'en', false)).toEqual(cats);
  });
  it('sorts by the shown name when on, without touching the list given', () => {
    const copy = [...cats];
    expect(inOrder(copy, name, 'en', true)).toEqual(['columns', 'doors', 'furniture', 'other', 'roofs', 'slabs', 'topography', 'walls']);
    expect(copy).toEqual(cats);
  });
  it('sorts the translated names in the language, accents and case ignored', () => {
    const ro: Record<string, string> = { walls: 'Pereți', slabs: 'Planșee', stairs: 'Scări', roofs: 'Acoperișuri', other: 'Altele', spaces: 'Încăperi', columns: 'Stâlpi' };
    expect(inOrder(Object.keys(ro), (c) => ro[c], 'ro', true).map((c) => ro[c])).toEqual(['Acoperișuri', 'Altele', 'Încăperi', 'Pereți', 'Planșee', 'Scări', 'Stâlpi']);
    expect(inOrder(['b', 'A', 'a2'], (c) => c, 'en', true)).toEqual(['A', 'a2', 'b']);
  });
  it('is remembered, off when unset or the storage refuses', () => {
    const m = new Map<string, string>();
    const s = { getItem: (k: string) => m.get(k) ?? null, setItem: (k: string, v: string) => void m.set(k, v) };
    expect(readAlphabetical(s)).toBe(false);
    writeAlphabetical(s, true);
    expect(readAlphabetical(s)).toBe(true);
    expect(readAlphabetical({ getItem: () => { throw new Error('x'); } })).toBe(false);
    expect(readAlphabetical(null)).toBe(false);
  });
});
