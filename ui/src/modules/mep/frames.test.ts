import { describe, expect, it } from 'vitest';
import { fitArgs, fitOptions, nextEquipmentMode } from './frames';

const kinds = [
  { key: 'socket', role: 'outlet', label: 'Socket outlet' },
  { key: 'switch', role: 'switch', label: 'One-way switch' },
  { key: 'box3', role: 'frame', label: 'Flush box, 3 modules' },
  { key: 'node', role: 'panel', label: 'Custom node' },
];

describe('a mounting box in Properties (forum topic 451)', () => {
  it('offers the project types, then the kinds it has no type of, then the plain roles; never a box or a board', () => {
    const o = fitOptions(kinds, [{ id: 't1', name: 'Bticino socket', kind: 'socket' }, { id: 't2', name: 'Box 503', kind: 'box3' }, { id: 't3', name: 'Board', kind: 'node', role: 'panel' }]);
    expect(o.map((x) => x.value)).toEqual(['type:t1', 'kind:switch', 'role:outlet', 'role:switch', 'role:light']);
    expect(o[0].group).toBe('project');
  });

  it('turns a choice into mep.fitDevice arguments', () => {
    expect(fitArgs('type:t1')).toEqual({ typeId: 't1' });
    expect(fitArgs('kind:switch')).toEqual({ kind: 'switch' });
    expect(fitArgs('role:light')).toEqual({ role: 'light' });
  });

  it('turns a plan between frames and equipment', () => {
    expect(nextEquipmentMode(undefined)).toBe('equipment');
    expect(nextEquipmentMode('equipment')).toBe('frames');
  });
});
