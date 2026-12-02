import { describe, expect, it } from 'vitest';
import { parseDecimal } from './decimal';

describe('parseDecimal', () => {
  it('takes both marks as the decimal mark', () => {
    expect(parseDecimal('0.5')).toBe(0.5);
    expect(parseDecimal('0,5')).toBe(0.5);
    expect(parseDecimal(' 12,25 ')).toBe(12.25);
    expect(parseDecimal('.5')).toBe(0.5);
    expect(parseDecimal('3')).toBe(3);
    expect(parseDecimal('-1.5')).toBe(-1.5);
  });
  it('never reads a thousands separator', () => {
    expect(parseDecimal('1,000.5')).toBeNull();
    expect(parseDecimal('1.000,5')).toBeNull();
  });
  it('is null for what is not a number', () => {
    for (const t of ['', ' ', 'abc', '1e3', '.', '1.2.3', '0.5s']) expect(parseDecimal(t), t).toBeNull();
  });
});
