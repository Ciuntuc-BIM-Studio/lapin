import { describe, expect, it } from 'vitest';
import { readFolded, toggleGroup, writeFolded } from './typeGroupFolds';

const store = () => { const m = new Map<string, string>(); return { getItem: (k: string) => m.get(k) ?? null, setItem: (k: string, v: string) => void m.set(k, v) }; };

describe('furniture type groups folds', () => {
  it('folds and unfolds one group, leaving the others', () => {
    const a = toggleGroup(new Set(['Beds']), 'Seating');
    expect([...a].sort()).toEqual(['Beds', 'Seating']);
    expect([...toggleGroup(a, 'Beds')]).toEqual(['Seating']);
  });
  it('is remembered in the storage it is given', () => {
    const s = store();
    writeFolded(s, new Set(['Storage', 'Tables']));
    expect([...readFolded(s)].sort()).toEqual(['Storage', 'Tables']);
  });
  it('starts unfolded when nothing, rubbish or no storage is there', () => {
    expect(readFolded(null).size).toBe(0);
    expect(readFolded({ getItem: () => '{not json' }).size).toBe(0);
    expect(readFolded({ getItem: () => '{"a":1}' }).size).toBe(0);
    expect(readFolded({ getItem: () => { throw new Error('blocked'); } }).size).toBe(0);
  });
});
