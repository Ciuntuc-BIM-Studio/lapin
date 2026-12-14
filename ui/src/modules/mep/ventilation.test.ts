import { describe, expect, it } from 'vitest';
import { ductSize, ductText, roomAirText } from './ventilation';

describe('ventilation in Properties (decisions 3410–3414)', () => {
  it('says a duct in one line', () => {
    const r = { flow: 60, terminals: 2, size: 0.125, height: null, velocity: 4.88924, limit: 5, gradient: 2.898351, rate: 1, length: 10, friction: 11.87, fittings: 10.04, suggested: 0.16, velocityOk: true, frictionOk: false, ok: false };
    expect(ductText(r)).toBe('60 L/s · 125 mm · 4.89 m/s ≤ 5 · R 2.9 Pa/m > 1 · 22 Pa');
    // By velocity alone (no rate), a rectangular duct.
    expect(ductText({ ...r, size: 0.2, height: 0.1, velocity: 3, gradient: 1.085479, rate: 0, frictionOk: true })).toBe('60 L/s · 200×100 mm · 3 m/s ≤ 5 · R 1.09 Pa/m · 22 Pa');
    expect(ductSize(0.16, null)).toBe('160');
  });

  it('says a room\'s air in one line', () => {
    expect(roomAirText({ needSupply: 14, supply: 30, needExtract: 0, extract: 0 })).toBe('supply 30 / 14 L/s · extract 0 / 0 L/s');
  });
});
