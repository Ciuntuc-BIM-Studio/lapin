import { describe, expect, it } from 'vitest';
import { ownCount, ownRulesOf, withRule } from './stairRulesOwn';

describe('a stair\'s own rules', () => {
  it('reads only the numbers it may override', () => {
    expect(ownRulesOf({})).toEqual({});
    expect(ownRulesOf({ rules: null })).toEqual({});
    expect(ownRulesOf({ rules: { riserMax: 0.18, set: 'public', treadMin: 'x', innerTreadMin: 0.1 } })).toEqual({ riserMax: 0.18 });
    expect(ownRulesOf({ rules: [1] })).toEqual({});
  });

  it('sets a field, takes one back, and gives null when none is left', () => {
    expect(withRule({}, 'treadMin', 0.24)).toEqual({ treadMin: 0.24 });
    expect(withRule({ treadMin: 0.24 }, 'riserMax', 0.17)).toEqual({ treadMin: 0.24, riserMax: 0.17 });
    expect(withRule({ treadMin: 0.24, riserMax: 0.17 }, 'treadMin', null)).toEqual({ riserMax: 0.17 });
    expect(withRule({ treadMin: 0.24 }, 'treadMin', null)).toBeNull();
    expect(ownCount({ treadMin: 0.24, riserMax: 0.17 })).toBe(2);
  });
});
