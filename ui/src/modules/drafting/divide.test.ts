import { describe, expect, it } from 'vitest';
import { divideMarks, markArgs, marksText, nextMade, partsCount } from './divide';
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
    const symbol = { sizeMm: 1, symbol: 'Tree', align: true, made: 'marks' as const };
    expect(markArgs(symbol, '0')).toEqual({ symbol: 'Tree', align: true, layer: '0' });
    expect(marksText(symbol)).toBe('symbol Tree, aligned');
  });

  it('make marks by default, and Segments goes to segments, to segments and marks, and back (forum topic 654)', () => {
    expect(divideMarks.made).toBe('marks');
    expect(nextMade('marks')).toBe('segments');
    expect(nextMade('segments')).toBe('both');
    expect(nextMade('both')).toBe('marks');
  });

  it('send split for segments, with the marks’ arguments only when marks are made too', () => {
    const segments = { sizeMm: 1, symbol: '', align: false, made: 'segments' as const };
    expect(markArgs(segments, '0')).toEqual({ split: true, marks: false });
    expect(marksText(segments)).toBe('segments');
    const both = { sizeMm: 2, symbol: '', align: false, made: 'both' as const };
    expect(markArgs(both, 'A')).toEqual({ size: 2, layer: 'A', split: true, marks: true });
    expect(marksText(both)).toBe('segments and circles of 2 mm');
    expect(markArgs({ ...both, made: 'marks' }, 'A')).toEqual({ size: 2, layer: 'A' });
  });

  it('take Segments, SEG and S as keywords while the shape is asked', async () => {
    const start = findCommand('DIVIDE')!.start;
    const step = await start() as { keywords?: Record<string, unknown>; prompt: string } | null;
    expect(step?.prompt).toContain('[Symbol/Size/Align/Segments]');
    expect(Object.keys(step?.keywords ?? {})).toEqual(expect.arrayContaining(['SEGMENTS', 'SEG', 'S']));
  });
});
