import { describe, expect, it } from 'vitest';
import { categories, definition, forUse, kindFits, search, USE_LABELS, USES, rankForUse, type LibraryEntry, type ProfileJson } from './model';

const lib = (key: string, name: string, profiles: ProfileJson[], origin: LibraryEntry['origin'] = 'computer'): LibraryEntry => ({ key, origin, name, library: { name, profiles } });

describe('the profile manager (docs/plan-profile-manager.md, P1)', () => {
  const chs = { name: 'CHS 42.4×2.6', kind: 'CHS', b: 0.0424, tw: 0.0026 };
  const ipe = { name: 'IPE 200', kind: 'I', h: 0.2, b: 0.1, tw: 0.0056, tf: 0.0085 };
  const rail = { name: 'Oval handrail', kind: 'outline', uses: ['handrail'] };
  const shoe = { name: 'Glass shoe 60', kind: 'outline', uses: ['baseShoe'] };

  it('lists a profile flagged handrail first in the handrail picker, then those that fit, the rest only with Show all', () => {
    const found = search([lib('a', 'Mine', [chs, ipe, shoe, rail])], '');
    expect(forUse(found, 'handrail', false).map((f) => f.profile.name)).toEqual(['Oval handrail', 'CHS 42.4×2.6']);
    expect(forUse(found, 'handrail', true).map((f) => f.profile.name)).toEqual(['Oval handrail', 'CHS 42.4×2.6', 'IPE 200', 'Glass shoe 60']);
    // No use: the list as it was.
    expect(forUse(found, undefined, false).map((f) => f.profile.name)).toEqual(['CHS 42.4×2.6', 'IPE 200', 'Glass shoe 60', 'Oval handrail']);
  });

  it('ranks by flags, then by kind, as the engine does', () => {
    expect(rankForUse(rail, 'handrail')).toBe(0);
    expect(rankForUse(chs, 'handrail')).toBe(1);
    expect(rankForUse(ipe, 'handrail')).toBe(2);
    expect(rankForUse(ipe, 'beam')).toBe(1);
    expect(rankForUse(shoe, 'handrail')).toBe(2);
    expect(kindFits('outline', 'skirting')).toBe(true);
    expect(kindFits('I', 'skirting')).toBe(false);
  });

  it('finds a profile by its uses, names every use, and leaves the flags out of what tells two versions apart', () => {
    expect(search([lib('a', 'Mine', [chs, rail])], 'handrail').map((f) => f.profile.name)).toEqual(['Oval handrail']);
    expect(USES.every((u) => !!USE_LABELS[u])).toBe(true);
    expect(definition({ ...chs, uses: ['handrail'] })).toBe(definition(chs));
  });

  it('lists the categories and filters by one', () => {
    const a = { ...chs, category: 'railing' }, b = { ...ipe, category: 'hot rolled' };
    expect(categories([a, b, rail])).toEqual([{ category: '', count: 1 }, { category: 'hot rolled', count: 1 }, { category: 'railing', count: 1 }]);
    expect(search([lib('a', 'Mine', [a, b, rail])], '', { category: 'railing' }).map((f) => f.profile.name)).toEqual(['CHS 42.4×2.6']);
    expect(search([lib('a', 'Mine', [a, b, rail])], '', { category: '' }).map((f) => f.profile.name)).toEqual(['Oval handrail']);
  });
});
