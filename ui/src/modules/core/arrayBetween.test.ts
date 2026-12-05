import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { arrayFieldShown, betweenArgs, betweenOffsets, checkArray } from './arrayDialog';
import { arrayGrips, placeOf } from './arrayGrips';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

/** Forum topic 381 (decision 1176): a row between two points, and an array's start and end grips. */
describe('a row between two points', () => {
  it('shows the count and a spacing, not the typed step', () => {
    const v = { kind: 'row', by: 'ends' };
    expect(arrayFieldShown('count', v)).toBe(true);
    expect(arrayFieldShown('spacing', v)).toBe(true);
    expect(arrayFieldShown('dx', v)).toBe(false);
    expect(arrayFieldShown('dz', v)).toBe(false);
    expect(arrayFieldShown('spacing', { kind: 'row', by: 'typed' })).toBe(false);
  });

  it('checks the count only when no spacing is given', () => {
    expect(checkArray({ kind: 'row', by: 'ends', count: 0, spacing: 2.5 })).toBeNull();
    expect(checkArray({ kind: 'row', by: 'ends', count: 1, spacing: 0 })?.key).toBe('count');
    expect(checkArray({ kind: 'row', by: 'ends', count: 5, spacing: -1 })?.key).toBe('spacing');
  });

  it('puts the last copy on the end by a count, or as many as a spacing fits', () => {
    const a = { x: 1, y: 2 }, b = { x: 13, y: 2 };
    expect(betweenArgs(['w'], { count: 5, spacing: 0 }, a, b)).toEqual({ ids: ['w'], kind: 'row', fit: [12, 0, 0], base: [1, 2], count: 5 });
    expect(betweenArgs(['w'], { count: 5, spacing: 2.5 }, a, b)).toEqual({ ids: ['w'], kind: 'row', fit: [12, 0, 0], base: [1, 2], spacing: 2.5 });
    expect(betweenOffsets(5, 0, a, b).map((p) => p.x)).toEqual([0, 3, 6, 9, 12]);
    // 12 m at 5 m: 0, 5, 10 (the last short of the end).
    expect(betweenOffsets(5, 5, a, b).map((p) => p.x)).toEqual([0, 5, 10]);
    expect(betweenOffsets(5, 0, a, a)).toEqual([]);
  });
});

describe('an array\'s grips', () => {
  it('places an item\'s base point by its pose', () => {
    const p = placeOf([10, 0, 90, 0], { x: 1, y: 0 });
    expect(p.x).toBeCloseTo(10); expect(p.y).toBeCloseTo(1);
  });

  it('along a path: start and end on the first item only, dragged as points', () => {
    const arr = node('A', 'LapinArray', { kind: 'path', base: [0, 0], items: [{ ids: ['w1'], at: [2, 0, 0, 0] }, { ids: ['w2'], at: [6, 0, 0, 0] }, { ids: ['w3'], at: [10, 4, 0, 0] }] });
    const nodes = new Map([['A', arr], ['w1', node('w1', 'IfcWall')], ['w2', node('w2', 'IfcWall')], ['w3', node('w3', 'IfcWall')]]);
    const g = arrayGrips(nodes.get('w1')!, nodes);
    expect(g.map((x) => [x.key, x.at.x, x.at.y])).toEqual([['array-start', 2, 0], ['array-end', 10, 4]]);
    expect(g[1].step!({ x: 9, y: 3 })).toEqual({ command: 'array.update', args: { id: 'A', endAt: [9, 3] } });
    expect(arrayGrips(nodes.get('w2')!, nodes)).toEqual([]);
  });

  it('a row between two points: its end where the last copy goes; a typed row has none', () => {
    const arr = node('A', 'LapinArray', { kind: 'row', base: [1, 1], fit: [8, 4, 0], items: [{ ids: ['w1'], at: [0, 0, 0, 0] }, { ids: ['w2'], at: [8, 4, 0, 0] }] });
    const nodes = new Map([['A', arr], ['w1', node('w1', 'IfcWall')], ['w2', node('w2', 'IfcWall')]]);
    const g = arrayGrips(nodes.get('w1')!, nodes);
    expect(g.map((x) => [x.key, x.at.x, x.at.y])).toEqual([['array-end', 9, 5]]);
    const typed = new Map([['A', node('A', 'LapinArray', { kind: 'row', step: [2, 0, 0], items: [{ ids: ['w1'] }] })], ['w1', node('w1', 'IfcWall')]]);
    expect(arrayGrips(typed.get('w1')!, typed)).toEqual([]);
  });
});
