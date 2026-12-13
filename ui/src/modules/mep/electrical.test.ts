import { describe, expect, it } from 'vitest';
import { cableText, checkText, diversityText, fmt, parseCapacity, parseDiversity } from './electrical';

describe('the electrical calculation in Properties (decisions 3258–3260)', () => {
  it('says a circuit\'s check in one line', () => {
    expect(checkText({ dropPercent: 0.785978, limit: 5, ok: true })).toBe('ΔU 0.79 % ≤ 5 %');
    expect(checkText({ dropPercent: 3.411436, limit: 3, ok: false })).toBe('ΔU 3.41 % > 3 %');
    expect(fmt(11.111, 1)).toBe('11.1');
  });

  it('reads and writes a board diversity table as circuits:factor', () => {
    const rows: [number, number][] = [[1, 1], [2, 0.9], [4, 0.8]];
    expect(diversityText(rows)).toBe('1:1, 2:0.9, 4:0.8');
    expect(parseDiversity('1:1, 2:0.9, 4:0.8')).toEqual(rows);
    expect(parseDiversity('1:1, 2:1.2')).toBeNull();
    expect(parseDiversity('two:0.9')).toBeNull();
    expect(parseDiversity('')).toBeNull();
  });
});

describe('the cables against their current (decision 3270)', () => {
  it('says a cable\'s check and what would do in one line', () => {
    expect(cableText({ current: 10, capacity: 20, suggested: 1.5, cableOk: true })).toBe('10 A ≤ 20 A · 1.5 mm² would do');
    expect(cableText({ current: 30.434783, capacity: 20, suggested: 6, cableOk: false })).toBe('30.4 A > 20 A · 6 mm² needed');
    expect(cableText({ current: 39.1, capacity: 32, suggested: null, cableOk: false })).toBe('39.1 A > 32 A · over the table');
    expect(cableText({ current: 0, capacity: null, suggested: null, cableOk: true })).toBe('');
  });

  it('reads a cable table as section:current', () => {
    expect(parseCapacity('1.5:16, 2.5:20')).toEqual([[1.5, 16], [2.5, 20]]);
    expect(parseCapacity('0.2:5')).toBeNull();
    expect(parseCapacity('1.5:x')).toBeNull();
  });
});
