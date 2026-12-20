import { describe, expect, it } from 'vitest';
import { climateDraft, climateMonths, fmtGrams, monthlyBars, parseClimatePaste, wetInterfaces, type MonthlyCheck } from './thermal';
import { elevationAngle, freeElevationArgs } from './freeElevation';
import { viewShowsField } from './planeFields';
import type { NodeDto } from '../../engine/protocol';

/** The monthly method's climate table in Thermal settings and its block in the Thermal section (decision PLACEHOLDER-UIB). */
describe('monthly climate', () => {
  it('reads rows pasted from a spreadsheet: tabs, a decimal comma, a header and the month names left out', () => {
    const text = 'Month\tθe\tφe\nJan\t-2,5\t85\nFeb\t-0.4\t82\t21\t45\t28\n';
    expect(parseClimatePaste(text)).toEqual([['-2.5', '85', '', '', ''], ['-0.4', '82', '21', '45', '28']]);
    expect(parseClimatePaste('1;80\n2;78')).toEqual([['1', '80', '', '', ''], ['2', '78', '', '', '']]);
    expect(parseClimatePaste('just words')).toEqual([]);
  });

  it('makes the twelve months the engine keeps, the empty inside and days left out, and names the first wrong month', () => {
    const rows = climateDraft(null).map((_, i) => [String(i - 3), '80', '', i === 5 ? '55' : '', i === 1 ? '29' : ''] as [string, string, string, string, string]);
    const made = climateMonths(rows);
    expect('months' in made && made.months.length).toBe(12);
    if (!('months' in made)) return;
    expect(made.months[0]).toEqual({ thetaE: -3, rhE: 80 });
    expect(made.months[1]).toEqual({ thetaE: -2, rhE: 80, days: 29 });
    expect(made.months[5]).toEqual({ thetaE: 2, rhE: 80, rhI: 55 });
    rows[6] = ['5', '', '', '', ''];
    expect(climateMonths(rows)).toEqual({ error: 'Each month needs θe and φe.', month: 7 });
    rows[6] = ['5', '120', '', '', ''];
    expect(climateMonths(rows)).toEqual({ error: 'A relative humidity is from 1 to 100 %.', month: 7 });
    rows[6] = ['5', 'x', '', '', ''];
    expect(climateMonths(rows)).toEqual({ error: 'A value is not a number.', month: 7 });
  });

  it('fills the table back from the project’s climate', () => {
    const months = Array.from({ length: 12 }, (_, i) => ({ thetaE: i, rhE: 70, ...(i === 0 ? { days: 30 } : {}) }));
    const d = climateDraft({ name: 'Station', months });
    expect(d[0]).toEqual(['0', '70', '', '', '30']);
    expect(d[11]).toEqual(['11', '70', '', '', '']);
  });

  const check = {
    id: 'w', startMonth: 11, condenses: true, driesOut: true, maxAmount: 4002.28, maxMonth: 12, complete: true, missing: [], indicative: true,
    months: Array.from({ length: 12 }, (_, i) => ({
      month: i + 1, conditions: { thetaI: 20, rhI: 50, thetaE: 0, rhE: 80, rsiSurface: 0.25 }, days: 30, rate: 0, change: 0,
      amount: i === 10 ? 1968.34 : i === 11 ? 4002.28 : i === 0 ? 809.88 : 0, perInterface: [0, 0, i === 10 ? 1968.34 : i === 11 ? 4002.28 : i === 0 ? 809.88 : 0, 0, 0],
      mouldRisk: false, fRsi: 0.9, fRsiMin: 0.7,
    })),
  } satisfies MonthlyCheck;

  it('lists the interfaces that hold condensate in some month, and scales the bars to the year’s most', () => {
    expect(wetInterfaces(check)).toEqual([2]);
    const g = monthlyBars(check, 240, 60);
    expect(g.top).toBe(4002.28);
    expect(g.bars[11].h).toBeCloseTo(60);
    expect(g.bars[11].y).toBeCloseTo(0);
    expect(g.bars[1].h).toBe(0);
    expect(g.bars[0].x).toBe(1);
    expect(g.bars[0].w).toBe(18);
    expect(fmtGrams(809.88)).toBe('810');
    expect(fmtGrams(2.345)).toBe('2.3');
  });
});

describe('free elevation', () => {
  const node = (props: Record<string, unknown>) => ({ id: 'e', type: 'LapinView', name: 'E', parentId: null, props: { kind: 'elevation', ...props } }) as unknown as NodeDto;

  it('looks left of its line, a third click on the right swapping the ends, its marker on the line', () => {
    expect(freeElevationArgs({ x: 0, y: -2 }, { x: 6, y: -2 }, { x: 3, y: 0 })).toEqual({ start: [0, -2], end: [6, -2], atLine: true });
    expect(freeElevationArgs({ x: 0, y: -2 }, { x: 6, y: -2 }, { x: 3, y: -5 })).toEqual({ start: [6, -2], end: [0, -2], atLine: true });
  });

  it('shows the angle it looks at: its own when custom, else its compass direction’s', () => {
    expect(elevationAngle(node({ direction: 'custom', lookAlong: [Math.SQRT1_2, Math.SQRT1_2] }))).toBe(45);
    expect(elevationAngle(node({ direction: 'custom', lookAlong: [0, -1] }))).toBe(270);
    expect(elevationAngle(node({ direction: 'south' }))).toBe(90);
    expect(elevationAngle(node({ direction: 'west' }))).toBe(0);
  });

  it('leaves the generic Looking field to the Direction section for elevations only', () => {
    expect(viewShowsField('elevation', 'direction')).toBe(false);
    expect(viewShowsField('plan', 'direction')).toBe(true);
  });
});
