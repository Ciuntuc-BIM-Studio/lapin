import { describe, expect, it } from 'vitest';
import { glaserPaths, interfaceLabel, parseSigned, type CondensationCheck } from './thermal';
import { caseChoice, fmtLambda, fmtMm, fmtMu, fmtPercent, fmtR, fmtSd, fmtShift, fmtU, fmtWhole, fmtYie, isIndicative, isMaterialData, parseResistance, type Thermal, type ThermalLayer } from './thermal';

describe('thermal formatting', () => {
  it('shows U and R to three decimals', () => {
    expect(fmtU(0.2134)).toBe('0.213');
    expect(fmtU(1)).toBe('1.000');
    expect(fmtR(4.6875)).toBe('4.688');
  });
  it('shows a stud fraction and the relative error as a percentage (forum topic 412)', () => {
    expect(fmtPercent(0.075)).toBe('7.5 %');
    expect(fmtPercent(0.016588)).toBe('1.7 %');
  });
  it('drops the zeros of λ and of millimetres', () => {
    expect(fmtLambda(0.04)).toBe('0.04');
    expect(fmtLambda(2.3)).toBe('2.3');
    expect(fmtLambda(0.1354)).toBe('0.135');
    expect(fmtMm(0.15)).toBe('150');
    expect(fmtMm(0.015)).toBe('15');
    expect(fmtMm(0.0075)).toBe('7.5');
  });
});

describe('a layer\'s ρ, c, μ and sd', () => {
  it('shows ρ and c as whole numbers, empty without one', () => {
    expect(fmtWhole(1800)).toBe('1800');
    expect(fmtWhole(1030.4)).toBe('1030');
    expect(fmtWhole(null)).toBe('');
  });
  it('shows one μ, or upper and lower when they differ, and an sd for each', () => {
    expect(fmtMu([1])).toBe('1');
    expect(fmtMu([5, 10])).toBe('5 / 10');
    expect(fmtMu([1.25])).toBe('1.25');
    expect(fmtMu([])).toBe('');
    expect(fmtSd([1.25, 2.5])).toBe('1.25 / 2.5');
    expect(fmtSd([0.15])).toBe('0.15');
    expect(fmtSd([])).toBe('');
    // A thin membrane's sd is never shown as 0 (PR #247's follow-up).
    expect(fmtSd([0.0001])).toBe('0.0001');
    expect(fmtSd([0.00025])).toBe('0.00025');
    expect(fmtSd([0.0000012])).toBe('0.0000012');
    expect(fmtSd([0.0004, 0.002])).toBe('0.0004 / 0.002');
  });
});

describe('parseResistance', () => {
  it('reads a number of 0 or more, with a comma or a point', () => {
    expect(parseResistance('0.13')).toBe(0.13);
    expect(parseResistance(' 0,04 ')).toBe(0.04);
    expect(parseResistance('0')).toBe(0);
    expect(parseResistance('.5')).toBe(0.5);
  });
  it('refuses what is not one', () => {
    for (const bad of ['', 'abc', '-0.1', '1.2.3', '0.1m', '10', '99']) expect(parseResistance(bad)).toBeNull();
  });
});

describe('the case and the layers', () => {
  it('chooses by kind when no own case is set', () => {
    expect(caseChoice({ caseOwn: null } as Thermal)).toBe('');
    expect(caseChoice({ caseOwn: 'wallGround' } as Thermal)).toBe('wallGround');
  });
  it('marks only the layers whose λ is by name', () => {
    expect(isIndicative({ source: 'indicative' } as ThermalLayer)).toBe(true);
    expect(isIndicative({ source: 'material' } as ThermalLayer)).toBe(false);
    expect(isIndicative({ source: 'declared' } as ThermalLayer)).toBe(false);
  });
});

describe('the Glaser check (issue #262)', () => {
  const c = {
    complete: true, pI: 1168, pE: 207,
    layers: [{ index: 3, name: 'Gypsum board' }, { index: 2, name: 'Mineral wool' }],
    interfaces: [
      { position: 0, inside: -1, outside: 3, s: 0, theta: 18.5, pSat: 2124, p: 1168, condenses: false, rate: null },
      { position: 1, inside: 3, outside: 2, s: 0.5, theta: 10, pSat: 1228, p: 600, condenses: true, rate: 1e-7 },
      { position: 2, inside: 2, outside: -1, s: 1, theta: -9, pSat: 284, p: 207, condenses: false, rate: null },
    ],
  } as unknown as CondensationCheck;

  it('reads typed temperatures with a minus sign of either kind and a decimal comma', () => {
    expect(parseSigned('−10')).toBe(-10);
    expect(parseSigned('-2,5')).toBe(-2.5);
    expect(parseSigned('20')).toBe(20);
    expect(parseSigned('abc')).toBeNull();
  });

  it('names an interface by its layers, the surfaces at the ends', () => {
    expect(interfaceLabel(c, c.interfaces[0])).toBe('Inner surface');
    expect(interfaceLabel(c, c.interfaces[1])).toBe('Gypsum board | Mineral wool');
    expect(interfaceLabel(c, c.interfaces[2])).toBe('Outer surface');
  });

  it('draws p and p_sat over sd, the plane where it condenses', () => {
    const g = glaserPaths(c, 100, 50);
    expect(g.top).toBeCloseTo(2124 * 1.05, 6);
    expect(g.bounds).toEqual([0, 50, 100]);
    expect(g.p.split(' ')).toHaveLength(3);
    expect(g.planes).toHaveLength(1);
    expect(g.planes[0].x).toBe(50);
  });
});

describe('the dynamic characteristics (issue #290)', () => {
  it('shows a time shift in hours and minutes, and never a small |Yie| as 0', () => {
    expect(fmtShift(12.218)).toBe('12 h 13 min');
    expect(fmtShift(5.999)).toBe('6 h 00 min');
    expect(fmtShift(0)).toBe('0 h 00 min');
    expect(fmtYie(0.02628)).toBe('0.026');
    expect(fmtYie(0.00049)).toBe('< 0.001');
    expect(fmtYie(0.0005)).toBe('0.001');
    expect(fmtYie(0.000004914)).toBe('< 0.001');
    expect(fmtYie(0)).toBe('< 0.001');
  });
  it('sends the user to the material\'s data for ρ, c and λ, not for studs', () => {
    expect(['Brick (ρ)', 'Brick (c)', 'Brick (λ)'].every(isMaterialData)).toBe(true);
    expect(isMaterialData('Wool (studs)')).toBe(false);
  });
});
