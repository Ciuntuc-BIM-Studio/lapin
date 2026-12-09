import { describe, expect, it } from 'vitest';
import { divideMarks, markArgs, marksText, partsCount } from './divide';
import { findCommand } from '../../viewport/cad/session';

describe('DIVIDE and MEASUREALONG (in-app report #258)', () => {
  it('are commands under their CAD names, MEASURE and ME staying the Measure tool’s', () => {
    expect(findCommand('DIVIDE')?.label).toBe('Divide');
    expect(findCommand('div')?.label).toBe('Divide');
    expect(findCommand('MEASUREALONG')?.label).toBe('Measure along');
    expect(findCommand('MEASUREOUT')?.label).toBe('Measure along');
    expect(findCommand('MEASURE')).toBeUndefined();
    expect(findCommand('ME')).toBeUndefined();
  });

  it('take a whole count of 2 parts or more', () => {
    expect(partsCount(5)).toBe(5);
    expect(partsCount(1)).toBeNull();
    expect(partsCount(2.5)).toBeNull();
    expect(partsCount(40000)).toBeNull();
  });

  it('send small circles by their paper size, or a symbol by its name, turned along when aligned', () => {
    const circles = { ...divideMarks, sizeMm: 1.5, symbol: '' };
    expect(markArgs(circles, 'A-MARKS')).toEqual({ size: 1.5, layer: 'A-MARKS' });
    expect(marksText(circles)).toBe('circles of 1.5 mm');
    const symbol = { sizeMm: 1, symbol: 'Tree', align: true };
    expect(markArgs(symbol, '0')).toEqual({ symbol: 'Tree', align: true, layer: '0' });
    expect(marksText(symbol)).toBe('symbol Tree, aligned');
  });
});
