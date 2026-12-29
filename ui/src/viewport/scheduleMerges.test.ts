import { describe, expect, it } from 'vitest';
import { mergeLayout, spannedKeys } from './scheduleMerges';

describe('the table editor\'s merged cells (forum topic 121)', () => {
  it('spans a merged cell over its rows and leaves out the cells under it', () => {
    const m = mergeLayout([{ row: 0, column: 0, rows: 3 }, { row: 1, column: 1, rows: 2 }, { row: 4, column: 0, rows: 1 }]);
    expect(m.span(0, 0)).toBe(3);
    expect(m.covered(1, 0)).toBe(true);
    expect(m.covered(2, 0)).toBe(true);
    expect(m.covered(3, 0)).toBe(false);
    expect(m.span(1, 1)).toBe(2);
    expect(m.covered(2, 1)).toBe(true);
    expect(m.span(4, 0)).toBe(1);
    expect(mergeLayout(undefined).span(0, 0)).toBe(1);
  });

  it('types a merged cell into every row it spans', () => {
    const rows = [{ key: 'a' }, { key: 'b' }, { key: 'c' }, { key: 'd' }];
    expect(spannedKeys(rows, 1, 2)).toEqual(['b', 'c']);
    expect(spannedKeys(rows, 3, 1)).toEqual(['d']);
  });
});
