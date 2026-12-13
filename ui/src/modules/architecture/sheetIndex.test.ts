import { describe, expect, it } from 'vitest';
import { groupedByDiscipline, orderText, parseOrder, shownColumns, toggleColumn, toggleKind } from './sheetIndex';

const DEFAULTS = ['number', 'title', 'scale', 'revision', 'date'];

describe('the sheet index settings (in-app idea #300)', () => {
  it('shows the defaults until columns are chosen', () => {
    expect(shownColumns(undefined, DEFAULTS)).toEqual(DEFAULTS);
    expect(shownColumns(['number', 'title'], DEFAULTS)).toEqual(['number', 'title']);
  });

  it('adds a column at the end, takes one out, and goes back to the defaults when they are what is left', () => {
    expect(toggleColumn(undefined, 'discipline', DEFAULTS)).toEqual([...DEFAULTS, 'discipline']);
    expect(toggleColumn(undefined, 'scale', DEFAULTS)).toEqual(['number', 'title', 'revision', 'date']);
    expect(toggleColumn([...DEFAULTS, 'discipline'], 'discipline', DEFAULTS)).toBeNull();
    // The last column stays.
    expect(toggleColumn(['title'], 'title', DEFAULTS)).toEqual(['title']);
  });

  it('reads the discipline order as typed, codes or names', () => {
    expect(parseOrder('A, P, M ,E,G')).toEqual(['A', 'P', 'M', 'E', 'G']);
    expect(parseOrder('Structure; Architecture')).toEqual(['Structure', 'Architecture']);
    expect(parseOrder('  ,  ')).toBeNull();
    expect(orderText(['A', 'P'])).toBe('A, P');
    expect(orderText(undefined)).toBe('');
  });

  it('leaves kinds out and puts them back', () => {
    expect(toggleKind(undefined, 'detail')).toEqual(['detail']);
    expect(toggleKind(['detail', 'plan'], 'detail')).toEqual(['plan']);
    expect(toggleKind(['detail'], 'detail')).toBeNull();
  });

  it('is grouped by discipline unless told not to be', () => {
    expect(groupedByDiscipline(undefined)).toBe(true);
    expect(groupedByDiscipline([])).toBe(false);
    expect(groupedByDiscipline(['discipline'])).toBe(true);
  });
});
