import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { boxChoice, fitArgs, fitOptions, nextEquipmentMode } from './frames';
import { PICKABLE } from './network';

const kinds = [
  { key: 'socket', role: 'outlet', label: 'Socket outlet' },
  { key: 'switch', role: 'switch', label: 'One-way switch' },
  { key: 'box3', role: 'frame', label: 'Flush box, 3 modules' },
  { key: 'node', role: 'panel', label: 'Custom node' },
];

describe('a mounting box in Properties (forum topic 451)', () => {
  it('shows the MEP section for every class an engine role is made as, the box\'s IfcJunctionBox among them', () => {
    const roles = readFileSync(new URL('../../../../engine/src/Modules/Mep/Lapin.Mep/Roles.cs', import.meta.url), 'utf8');
    const classes = [...new Set([...roles.matchAll(/"(Ifc[A-Za-z]+)"/g)].map((m) => m[1]))];
    expect(classes).toContain('IfcJunctionBox');
    expect(classes.filter((c) => !PICKABLE.includes(c))).toEqual([]);
  });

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

describe('the Mounting box button (forum topic 451, decision 3268)', () => {
  it('keeps a box the Device tool already places', () => {
    expect(boxChoice('kind:box3', kinds, [])).toBe('kind:box3');
    expect(boxChoice('role:frame', kinds, [])).toBe('role:frame');
    expect(boxChoice('type:t2', kinds, [{ id: 't2', kind: 'box3' }])).toBe('type:t2');
  });
  it('else takes the project\'s box type, then Lapin\'s 3-module box, then a box with no type', () => {
    expect(boxChoice('kind:socket', kinds, [{ id: 't1', kind: 'socket' }, { id: 't2', kind: 'box3' }])).toBe('type:t2');
    expect(boxChoice('type:t1', kinds, [{ id: 't1', kind: 'socket' }])).toBe('kind:box3');
    expect(boxChoice('kind:socket', kinds.filter((k) => k.role !== 'frame'), [])).toBe('role:frame');
  });
});
