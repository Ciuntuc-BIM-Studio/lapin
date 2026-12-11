import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { newSheetEntries, numberingOn, typeIdFor, withDisciplineAdded, withTypeAdded, type SheetScheme } from './sheetNumbering';

const scheme: SheetScheme = {
  on: true, pattern: '{discipline}-{number}', width: 3, seqWidth: 2,
  disciplines: [{ name: 'Architecture', code: 'A' }, { name: 'Structure', code: 'S' }],
  types: [{ id: 'general', name: 'General', code: 'G', series: 0, step: 1 }, { id: 'plan', name: 'Plan', code: 'P', series: 100, step: 1 }, { id: 'section', name: 'Section', code: 'S', series: 400, step: 1 }],
};
const project = (props: Record<string, unknown>) => new Map([['p', { id: 'p', type: 'IfcProject', name: 'P', parentId: null, px: 0, py: 0, props } as unknown as NodeDto]]);

describe('sheet numbering (in-app report #289)', () => {
  it('is on only when the project keeps a scheme turned on', () => {
    expect(numberingOn(project({}))).toBe(false);
    expect(numberingOn(project({ sheetNumbering: { on: false } }))).toBe(false);
    expect(numberingOn(project({ sheetNumbering: { on: true } }))).toBe(true);
    expect(numberingOn(new Map())).toBe(false);
  });

  it('makes a kind\'s id from its name as the engine does, never one taken', () => {
    expect(typeIdFor('Fire strategy', [])).toBe('fire-strategy');
    expect(typeIdFor('  Détail / 1:5 ', [])).toBe('détail-1-5');
    expect(typeIdFor('Plan', ['plan', 'plan-2'])).toBe('plan-3');
    expect(typeIdFor('***', [])).toBe('type');
  });

  it('adds a kind in the next free hundred and a discipline with a name of its own', () => {
    const t = withTypeAdded(scheme).types.at(-1)!;
    expect(t).toEqual({ id: 'new-kind', name: 'New kind', code: '', series: 500, step: 1 });
    expect(withTypeAdded(withTypeAdded(scheme)).types.at(-1)!.id).toBe('new-kind-2');
    expect(withDisciplineAdded(scheme, 'Structure').disciplines.at(-1)).toEqual({ name: 'Structure 2', code: '' });
    expect(scheme.types).toHaveLength(3);
  });

  it('lists the New sheet menu\'s kinds in the table\'s order with their next numbers', () => {
    expect(newSheetEntries({ scheme, defaults: scheme, stored: true, next: { general: 'A-001', plan: 'A-102', section: 'A-401' } }))
      .toEqual([{ id: 'general', label: 'General', number: 'A-001' }, { id: 'plan', label: 'Plan', number: 'A-102' }, { id: 'section', label: 'Section', number: 'A-401' }]);
    expect(newSheetEntries({ scheme, defaults: scheme, stored: false })[1].number).toBeNull();
  });
});
