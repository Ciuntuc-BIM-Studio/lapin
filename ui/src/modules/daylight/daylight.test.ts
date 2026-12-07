import { describe, expect, it } from 'vitest';
import { cellColour, clock, FAIL, figure, LADYBUG, legendRows, parseClock, PASS, step, type ResultsDto } from './daylight';

const base = { id: 's', name: 'Sun hours', settings: {} as ResultsDto['settings'], unit: 'h', legendMax: 7, notice: '', ran: true } satisfies Partial<ResultsDto>;

describe('daylight', () => {
  it('steps a value into the legend as the engine plans fill cells', () => {
    expect(step(0, 7)).toBe(0);
    expect(step(6.99, 7)).toBe(9);
    expect(step(7, 7)).toBe(9);
    expect(step(20, 7)).toBe(9);
    expect(step(Number.NaN, 7)).toBe(0);
    expect(step(2.5, 5)).toBe(5);
  });

  it('colours cells by the legend, or pass and fail with a target', () => {
    const r: ResultsDto = { ...base, values: [0, 7] };
    expect(cellColour(r, 0)).toEqual(LADYBUG[0]);
    expect(cellColour(r, 1)).toEqual(LADYBUG[9]);
    const t: ResultsDto = { ...base, values: [0, 7], reach: [0, 1] };
    expect(cellColour(t, 0)).toEqual(FAIL);
    expect(cellColour(t, 1)).toEqual(PASS);
  });

  it('lists the legend high first', () => {
    const rows = legendRows({ legendMax: 5, unit: '%' });
    expect(rows).toHaveLength(10);
    expect(rows[0]!.label).toBe('≥ 4.5 %');
    expect(rows[9]!.label).toBe('0–0.5 %');
    expect(legendRows({ legendMax: 5, unit: '%', reach: [1] }).map((r) => r.label)).toEqual(['Reaches the target', 'Below the target']);
  });

  it('reads and writes the hours of a day', () => {
    expect(clock(9.5)).toBe('09:30');
    expect(clock(24)).toBe('24:00');
    expect(parseClock('7:15')).toBe(7.25);
    expect(parseClock('13.30')).toBe(13.5);
    expect(parseClock('8')).toBe(8);
    expect(parseClock('soon')).toBeNull();
    expect(figure(312.6, 'lx')).toBe('313 lx');
    expect(figure(2.456, '%')).toBe('2.46 %');
    expect(figure(undefined, 'h')).toBe('–');
  });
});
