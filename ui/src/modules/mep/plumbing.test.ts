import { describe, expect, it } from 'vitest';
import { drainText, parsePlumbing, plumbingText, sizeText, waterText } from './plumbing';

describe('the plumbing calculation in Properties (decisions 3374–3378)', () => {
  it('says a water run in one line', () => {
    const r = { units: 3, fixtures: 2, flow: 0.3, size: 0.02, velocity: 0.95493, gradient: 652.47, length: 10, friction: 3.19, fittings: 0.684, suggested: 0.016, ok: true };
    expect(waterText(r)).toBe('3 LU · 0.3 L/s · 20 mm · 0.95 m/s · R 652 Pa/m · 3.9 kPa');
    expect(waterText({ ...r, velocity: 2.65, ok: false }, 2)).toBe('3 LU · 0.3 L/s · 20 mm · 2.65 m/s > 2 · R 652 Pa/m · 3.9 kPa');
    expect(sizeText(0.016, true, 0.3)).toBe('16 mm would do');
    expect(sizeText(null, false, 9)).toBe('over the list');
  });

  it('says a drain run in one line', () => {
    const d = { units: 3, fixtures: 2, flow: 2.5, size: 0.11, slope: 0.02, minSlope: 0.01, fall: 0.02, capacity: 6.122311, largestWaste: 0.11, suggested: 0.11, slopeOk: true, capacityOk: true, sizeOk: true, ok: true };
    expect(drainText(d)).toBe('3 DU · 2.5 L/s ≤ 6.12 L/s · 110 mm · 2 % ≥ 1 %');
    expect(drainText({ ...d, slope: 0.005, slopeOk: false })).toBe('3 DU · 2.5 L/s ≤ 6.12 L/s · 110 mm · 0.5 % < 1 %');
  });

  it('reads and writes tables of rows and lists of sizes', () => {
    expect(plumbingText([[1, 0.1], [4, 0.4]])).toBe('1:0.1, 4:0.4');
    expect(plumbingText([12, 16])).toBe('12, 16');
    expect(parsePlumbing('1:0.1, 4:0.4', 'rows')).toEqual([[1, 0.1], [4, 0.4]]);
    expect(parsePlumbing('12, 16', 'list')).toEqual([12, 16]);
    expect(parsePlumbing('1:x', 'rows')).toBeNull();
    expect(parsePlumbing('0, 16', 'list')).toBeNull();
  });
});
