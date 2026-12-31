import { describe, expect, it } from 'vitest';
import { degreesToPercent, parseSlope, percentToDegrees, slopeFrom, slopeText, slopeUnitOf } from './slopeInput';

describe('slope input (forum topic 646)', () => {
  it('converts percent to degrees exactly, so shallow falls come back as typed', () => {
    for (const p of [2, 5, 10, 30, 40, 100]) {
      const deg = percentToDegrees(p);
      expect(degreesToPercent(deg)).toBeCloseTo(p, 9);
      expect(slopeText(deg, 'percent')).toBe(String(p));
    }
    expect(percentToDegrees(100)).toBeCloseTo(45, 12);
    expect(percentToDegrees(2)).toBeCloseTo(1.1457628381751, 12);
  });

  it('shows degrees as before and percent to a millionth', () => {
    expect(slopeText(30, 'deg')).toBe('30');
    expect(slopeText(30, 'percent')).toBe('57.735027');
    expect(slopeText(null, 'percent')).toBe('');
  });

  it('reads a value in the field unit, or in the unit its own mark names', () => {
    expect(parseSlope('2', 'percent')).toBe(2);
    expect(parseSlope('2,5', 'percent')).toBe(2.5);
    expect(parseSlope('45°', 'percent')).toBeCloseTo(100, 9);
    expect(parseSlope('100 %', 'deg')).toBeCloseTo(45, 9);
    expect(parseSlope('30', 'deg')).toBe(30);
    expect(parseSlope('abc', 'deg')).toBeNull();
    expect(slopeFrom(parseSlope('2%', 'deg')!, 'deg')).toBeCloseTo(percentToDegrees(2), 12);
  });

  it('takes percent from the standards, else degrees', () => {
    expect(slopeUnitOf('percent')).toBe('percent');
    expect(slopeUnitOf(undefined)).toBe('deg');
    expect(slopeUnitOf('deg')).toBe('deg');
  });
});
