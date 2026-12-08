import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { WALL_DATA, dataOf, uText } from './JoineryData';

const type = (params: unknown[]): NodeDto => ({ id: 't', type: 'IfcWindowType', name: 'W', props: { params } } as unknown as NodeDto);

describe('a door or window type’s data (report #76)', () => {
  it('reads the fixed fields and the extras from the type’s parameters', () => {
    const t = type([
      { name: 'U-value', kind: 'text', value: '0,9 W/m²K', pset: 'Lapin_Joinery' },
      { name: 'FireRating', kind: 'text', value: 'EI 30', pset: 'Pset_WindowCommon' },
      { name: 'Sauna window', kind: 'text', value: 'yes', pset: 'Lapin_Joinery' },
      { name: 'Manufacturer', kind: 'text', value: 'ACME' },
    ]);
    const { fixed, extras } = dataOf(t);
    expect(fixed.uValue).toBe('0,9 W/m²K');
    expect(fixed.fireRating).toBe('EI 30');
    expect(fixed.gValue).toBe('');
    // Only the data’s own set; the type’s other parameters are not data.
    expect(extras).toEqual([{ name: 'Sauna window', value: 'yes' }]);
  });

  it('is empty for nothing', () => {
    expect(dataOf(undefined)).toEqual({ fixed: { uValue: '', gValue: '', safetyGlass: '', fireRating: '', fittings: '' }, extras: [] });
  });
});

describe('a wall type’s data (forum topic 411)', () => {
  it('reads its fields from Lapin_Wall and its fire rating from Pset_WallCommon', () => {
    const t = { id: 't', type: 'IfcWallType', name: 'W', props: { params: [
      { name: 'Rw', kind: 'text', value: '52 dB', pset: 'Lapin_Wall' },
      { name: 'FireRating', kind: 'text', value: 'REI 90', pset: 'Pset_WallCommon' },
      { name: 'FireRating', kind: 'text', value: 'EI 30', pset: 'Pset_DoorCommon' },
      { name: 'Reaction to fire', kind: 'text', value: 'A1', pset: 'Lapin_Wall' },
    ] } } as unknown as NodeDto;
    const { fixed, extras } = dataOf(t, WALL_DATA);
    expect(fixed).toEqual({ uValue: '', rw: '52 dB', fireRating: 'REI 90', vapourControl: '' });
    expect(extras).toEqual([{ name: 'Reaction to fire', value: 'A1' }]);
  });

  it('shows a worked-out U-value to three decimals, nothing without one', () => {
    expect(uText(0.208466)).toBe('0.208');
    expect(uText(null)).toBe('');
  });
});
