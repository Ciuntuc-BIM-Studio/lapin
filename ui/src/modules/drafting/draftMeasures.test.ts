import { describe, expect, it } from 'vitest';
import { measuresArgs, measuresOf, toggledSide, writesAny } from './draftMeasures';

const rect = { type: 'polyline', pts: [[0, 0], [4, 0], [4, 3], [0, 3]], closed: true };
const open = { type: 'polyline', pts: [[0, 0], [6, 0], [6, 2]], closed: false };

describe('a polyline\'s measures written on the drawing (forum topic 490, decisions 3170–3173)', () => {
  it('writes nothing by default', () => {
    const m = measuresOf({ shape: rect });
    expect(writesAny(m)).toBe(false);
    expect(m).toEqual({ length: false, area: false, sides: [], dimStyle: null, lengthText: null, areaText: null });
  });

  it('reads what it writes: sides within its sides, sorted; the area only when closed; none for other shapes', () => {
    const m = measuresOf({ shape: rect, measures: { length: true, area: true, sides: [3, 1, 9, 1, 'x'], dimStyle: 'cm', lengthText: 'Perimetro {value}', areaText: ' ' } });
    expect(m).toEqual({ length: true, area: true, sides: [1, 3], dimStyle: 'cm', lengthText: 'Perimetro {value}', areaText: null });
    expect(measuresOf({ shape: open, measures: { area: true, sides: [2] } })).toMatchObject({ area: false, sides: [] });
    expect(writesAny(measuresOf({ shape: { type: 'line', a: [0, 0], b: [1, 0] }, measures: { length: true } }))).toBe(false);
  });

  it('toggles a side and asks the engine in one step, no side as null', () => {
    expect(toggledSide([0, 2], 1)).toEqual([0, 1, 2]);
    expect(toggledSide([0, 2], 2)).toEqual([0]);
    expect(measuresArgs(['a'], { sides: [] })).toEqual({ ids: ['a'], measures: { sides: null } });
    expect(measuresArgs(['a', 'b'], { length: true })).toEqual({ ids: ['a', 'b'], measures: { length: true } });
  });
});
