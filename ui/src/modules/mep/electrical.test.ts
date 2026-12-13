import { describe, expect, it } from 'vitest';
import { checkText, diversityText, fmt, parseDiversity } from './electrical';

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
