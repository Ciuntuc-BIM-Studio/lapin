import { describe, expect, it } from 'vitest';
import { earthSummary, indicativeWallTypes, parseNumber, presetArgs, ruleText, ruleVerdict, type EarthWallDto } from './earth';

describe('the earth walls\' rules', () => {
  it('give a verdict only against a limit', () => {
    expect(ruleVerdict({ ok: true })).toBe('Pass');
    expect(ruleVerdict({ ok: false })).toBe('Fail');
    expect(ruleVerdict({ ok: null })).toBe('–');
  });

  it('write the measure against its limit, the bond beam as yes or no', () => {
    expect(ruleText({ key: 'ht', value: 6.1111, unit: '', limit: 6, kind: 'max' })).toBe('6.11 ≤ 6');
    expect(ruleText({ key: 'plinth', value: 0.5, unit: 'm', limit: 0.3, kind: 'min' })).toBe('0.5 m ≥ 0.3 m');
    expect(ruleText({ key: 'thickness', value: 0.45, unit: 'm', limit: null, kind: 'min' })).toBe('0.45 m');
    expect(ruleText({ key: 'pierWidth', value: null, unit: 'm', limit: 0.6, kind: 'min' })).toBe('–');
    expect(ruleText({ key: 'bondBeam', value: 1, unit: '', limit: 1, kind: 'min' })).toBe('yes');
  });

  it('count the failing walls and the worst utilisation', () => {
    const w = (ok: boolean, utilisation: number | null) => ({ ok, utilisation }) as EarthWallDto;
    expect(earthSummary([w(true, 0.4), w(false, 1.2), w(false, null)])).toEqual({ walls: 3, failing: 2, worst: 1.2 });
    expect(earthSummary([])).toEqual({ walls: 0, failing: 0, worst: null });
  });
});

describe('the earth materials and types', () => {
  it('read a number typed, empty as the default', () => {
    expect(parseNumber(' 1,3 ')).toBe(1.3);
    expect(parseNumber('')).toBeNull();
    expect(parseNumber('abc')).toBeUndefined();
  });

  it('fill a technique\'s indicative values, no fc for a non-structural one', () => {
    expect(presetArgs({ key: 'rammedEarth', label: 'Rammed earth', structural: true, fc: 0.9, fcSource: '', density: 1900, densitySource: '' }, 'm1'))
      .toEqual({ id: 'm1', technique: 'rammedEarth', fc: 0.9, density: 1900 });
    expect(presetArgs({ key: 'lightEarth', label: 'Light earth', structural: false, fc: null, fcSource: null, density: 1000, densitySource: '' }, 'm2'))
      .toEqual({ id: 'm2', technique: 'lightEarth', density: 1000 });
  });

  it('offer the four indicative wall types, the rammed earth one on a plinth under a bond beam', () => {
    const t = indicativeWallTypes();
    expect(t.map((x) => x.name)).toEqual(['Rammed earth 450 on concrete plinth', 'Adobe 400 + earth plaster 2 × 20', 'Cob 500', 'CSEB 300 + lime plaster']);
    expect((t[0]!.zones as { role: string }[]).map((z) => z.role)).toEqual(['concrete', 'masonry', 'ringBeam']);
  });
});
