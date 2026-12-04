import { describe, expect, it } from 'vitest';
import { formulaResult, formulaSuggest, readable } from './formulas';
import type { DocFieldsInfo } from './fields';

const info: DocFieldsInfo = {
  fields: [
    { key: 'project.name', label: 'Project name', value: 'Casa Popescu' },
    { key: 'areas.usable', label: 'Usable area', value: '120,50 m²' },
    { key: 'areas.built', label: 'Built area', value: '86,40 m²' },
    { key: 'param.Cota teren', label: 'Cota teren', value: '1' },
  ],
  collections: [
    { key: 'storeys', label: 'Storeys', itemPrefix: 'storey', fields: ['id', 'name', 'area'], count: 3 },
    { key: 'rooms', label: 'Rooms', itemPrefix: 'room', fields: ['id', 'storeyId', 'name', 'area'], count: 5 },
  ],
  tables: [],
  functions: [{ name: 'sum', signature: 'sum(A1:A9; …)' }, { name: 'round', signature: 'round(x; decimals)' }],
};

const inserts = (text: string, caret = text.length, scopes = [] as { collection: string; prefix: string }[]) =>
  formulaSuggest(info, scopes, text, caret).items.map((i) => i.insert);

describe('a document formula\'s suggestions', () => {
  it('offers the fields, collections, their items\' fields and the functions the word starts', () => {
    expect(inserts('areas.u')).toEqual(['areas.usable']);
    // Those the word starts first, then those holding it.
    expect(inserts('areas.usable / ar')).toEqual(['areas.usable', 'areas.built', 'storeys.area', 'rooms.area']);
    expect(inserts('su')).toEqual(['sum(']);
    expect(inserts('sum(rooms.')).toEqual(['rooms.name', 'rooms.area']);
    expect(inserts('count(roo')).toEqual(['rooms', 'rooms.name', 'rooms.area']);
    const r = formulaSuggest(info, [], 'x + areas.u', 11);
    expect([r.from, r.to, r.word]).toEqual([4, 11, 'areas.u']);
    expect(r.items[0]).toMatchObject({ kind: 'field', detail: '120,50 m²' });
  });

  it('offers the item\'s fields of the repeats around first, with their values', () => {
    const r = formulaSuggest(info, [{ collection: 'rooms', prefix: 'room' }], 'room.', 5, { 'room.area': '12,00 m²' });
    expect(r.items.map((i) => i.insert)).toEqual(['room.index', 'room.id', 'room.storeyId', 'room.name', 'room.area']);
    expect(r.items.find((i) => i.insert === 'room.area')?.detail).toBe('12,00 m²');
  });

  it('then those holding the word, and nothing a formula cannot read', () => {
    expect(inserts('usable')).toEqual(['areas.usable']);
    expect(inserts('param')).toEqual([]);
    expect(readable('param.Cota teren')).toBe(false);
    expect(readable('room.area')).toBe(true);
  });

  it('says nothing in a quoted text, after the bar or in a number', () => {
    expect(inserts('concat("are')).toEqual([]);
    expect(inserts('a / b | 0.')).toEqual([]);
    expect(inserts('1.5')).toEqual([]);
    expect(formulaSuggest(null, [], 'x', 1).items).toEqual([]);
  });
});

describe('a formula\'s value', () => {
  it('is its paragraph\'s text, or why it does not read', () => {
    expect(formulaResult([{ kind: 'paragraph', style: 'normal', runs: [{ text: '0,72' }] }])).toEqual({ value: '0,72', error: null });
    expect(formulaResult([{ kind: 'paragraph', style: 'normal', runs: [{ text: '= a / 0', missing: true, note: 'A formula divides by zero.' }] }]))
      .toEqual({ value: null, error: 'A formula divides by zero.' });
    expect(formulaResult([{ kind: 'paragraph', style: 'normal', runs: [{ text: '= x', missing: true }] }]).error).toBe('= x');
    expect(formulaResult(undefined)).toEqual({ value: '', error: null });
  });
});
