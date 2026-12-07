import { describe, expect, it, vi } from 'vitest';
import { currentDxfProfile, profileArg, profileItems, rememberDxfProfile, type DxfProfileDto } from './dxfProfiles';

vi.mock('../engine/session', () => ({ query: vi.fn() }));

const p = (id: string, builtIn = true): DxfProfileDto => ({ id, name: id, note: `${id} note`, layers: 'classic', colors: 'hybrid', hatches: 'lines', xdata: false, content: 'all', builtIn });

/** DXF export profiles in the plan's and the sheet's DXF menus (forum topic 361, decision 1512). */
describe('DXF profiles', () => {
  it('sends no profile for the classic DXF', () => {
    expect(profileArg('classic')).toEqual({});
    expect(profileArg('')).toEqual({});
    expect(profileArg('clean-plot')).toEqual({ profile: 'clean-plot' });
  });

  it('remembers the last one, classic when it is no longer listed', () => {
    const kept = new Map<string, string>();
    vi.stubGlobal('localStorage', { getItem: (k: string) => kept.get(k) ?? null, setItem: (k: string, v: string) => void kept.set(k, v) });
    expect(currentDxfProfile([p('classic'), p('clean-plot')])).toBe('classic');
    rememberDxfProfile('clean-plot');
    expect(currentDxfProfile([p('classic'), p('clean-plot')])).toBe('clean-plot');
    expect(currentDxfProfile([p('classic')])).toBe('classic');
    vi.unstubAllGlobals();
  });

  it('ticks the current one, translates built-in names only, hints only when asked', () => {
    const picked: string[] = [];
    const items = profileItems([p('classic'), p('office', false)], 'office', (id) => picked.push(id));
    expect(items.map((i) => [i.checked, i.raw, i.hint])).toEqual([[false, false, 'classic note'], [true, true, undefined]]);
    expect(profileItems([p('classic')], 'classic', () => {}, false)[0].hint).toBeUndefined();
    items[0].onSelect();
    expect(picked).toEqual(['classic']);
  });
});
