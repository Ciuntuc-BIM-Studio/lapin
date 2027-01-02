import { describe, expect, it } from 'vitest';
import { pointReadout, shownReadout, storeyUnder } from './pointReadout';

const storeys = [{ name: 'Ground floor', elevation: 0 }, { name: 'First floor', elevation: 3.1 }];
const lines = (r: ReturnType<typeof pointReadout>) => Object.fromEntries(r.lines.map((l) => [l.label, l.value]));

describe('Measure, Point mode (forum topic 664)', () => {
  it('writes X, Y and Z from ±0.00, and Z from the storey the point stands on', () => {
    const r = pointReadout({ x: 12.345, y: 3.2, z: 3.25 }, {}, 'internal', { zero: 0, altitude: 0 }, storeys, 'm');
    const l = lines(r);
    expect(l.X).toContain('12.345');
    expect(l.Y).toContain('3.2');
    expect(l['Z (from ±0.00)']).toBe('+3.25');
    expect(l['On storey']).toContain('First floor');
    expect(l['On storey']).toContain('+0.15');
    expect(l.Altitude).toBeUndefined();
    expect(r.copy.split('\t')).toHaveLength(3);
  });
  it('counts Z from the project\'s ±0.00 and gives the altitude when the project has one', () => {
    const r = pointReadout({ x: 0, y: 0, z: 1 }, {}, 'internal', { zero: 0.5, altitude: 650 }, storeys, 'm');
    expect(lines(r)['Z (from ±0.00)']).toBe('+0.50');
    expect(lines(r).Altitude).toBe('+651.00');
  });
  it('writes the map\'s eastings and northings on the survey system and the base point\'s offsets on the project system', () => {
    const loc = { base: { x: 10, y: 20 }, survey: { x: 0, y: 0, easting: 500000, northing: 4000000 } };
    expect(lines(pointReadout({ x: 1, y: 2, z: 0 }, loc, 'survey', { zero: 0, altitude: 0 }, storeys, 'm')).E).toBe('500001.000');
    expect(lines(pointReadout({ x: 11, y: 22, z: 0 }, loc, 'project', { zero: 0, altitude: 0 }, storeys, 'm')).X).toContain('1');
  });
  it('puts a point under every storey on the lowest, and a point at a storey\'s level on it', () => {
    expect(storeyUnder(-1, storeys)?.name).toBe('Ground floor');
    expect(storeyUnder(3.1, storeys)?.name).toBe('First floor');
    expect(storeyUnder(1, [])).toBeNull();
  });
  it('shows all lines with Z bold, or with Z only just the heights and a copy of Z alone', () => {
    const r = pointReadout({ x: 1, y: 2, z: 3.25 }, {}, 'internal', { zero: 0, altitude: 0 }, storeys, 'm');
    const all = shownReadout(r, false);
    expect(all.lines.map((l) => l.label)).toEqual(['X', 'Y', 'Z (from ±0.00)', 'On storey']);
    expect(all.lines.filter((l) => l.bold).map((l) => l.label)).toEqual(['Z (from ±0.00)']);
    expect(all.copy.split('\t')).toHaveLength(3);
    const z = shownReadout(r, true);
    expect(z.lines.map((l) => l.label)).toEqual(['Z (from ±0.00)', 'On storey']);
    expect(z.copy).toBe(r.copyZ);
    expect(z.copy).not.toContain('\t');
  });
});
