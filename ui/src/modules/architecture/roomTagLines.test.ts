import { describe, expect, it } from 'vitest';
import { autoLayer, readLines, showsAt, templateLines, writeLines } from './roomTagLines';

describe('room stamp lines (report #215)', () => {
  it('splits a template outside its fields', () => {
    expect(templateLines('{number}|{= area * 2 | 0.0}|')).toEqual(['{number}', '{= area * 2 | 0.0}', '']);
    expect(templateLines('{name}|{number}|{area}')).toEqual(['{name}', '{number}', '{area}']);
  });

  it('reads the lines with their options, blank lines out with theirs', () => {
    const lines = readLines('{number}||{name}|{area}', [null, { to: 50 }, { to: 200 }, { to: 100, layer: ' A-AREA ' }]);
    expect(lines).toEqual([
      { text: '{number}', from: null, to: null, layer: '' },
      { text: '{name}', from: null, to: 200, layer: '' },
      { text: '{area}', from: null, to: 100, layer: 'A-AREA' },
    ]);
  });

  it('writes the template and the options aligned, none when no line has any', () => {
    expect(writeLines(readLines('{name}|{number}|{area}'))).toEqual({ template: '{name}|{number}|{area}', lines: null });
    const lines = readLines('{number}|{name}|{area}');
    lines[1]!.to = 200;
    lines[2]!.layer = 'AREA';
    expect(writeLines(lines)).toEqual({ template: '{number}|{name}|{area}', lines: [null, { to: 200 }, { layer: 'AREA' }] });
  });

  it('shows a line within its scale range, as the engine does', () => {
    const l = { text: '{area}', from: null, to: 100, layer: '' };
    expect(showsAt(l, 50)).toBe(true);
    expect(showsAt(l, 100)).toBe(true);
    expect(showsAt(l, 200)).toBe(false);
    expect(showsAt({ ...l, from: 200, to: null }, 100)).toBe(false);
  });

  it('names a line\'s own layer after its field', () => {
    expect(autoLayer('{number}', 0)).toBe('ROOM-TAG-NUMBER');
    expect(autoLayer('{finish.floor}', 1)).toBe('ROOM-TAG-FINISH-FLOOR');
    expect(autoLayer('Floor tiles', 3)).toBe('ROOM-TAG-LINE4');
  });
});
