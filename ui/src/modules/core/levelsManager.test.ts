import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { DEFAULT_RANGE, levelRows, nameCommit, rangeEditArgs, sharedNames, storeyEditArgs } from './levelsManager';

const node = (id: string, type: string, name: string, props: Record<string, unknown>): NodeDto => ({ id, type, name, props } as unknown as NodeDto);

describe('levelRows', () => {
  it('lists the levels highest first with their top and own plan', () => {
    const nodes = new Map<string, NodeDto>([
      ['a', node('a', 'IfcBuildingStorey', 'Ground', { elevation: 0, height: 3 })],
      ['b', node('b', 'IfcBuildingStorey', 'First', { elevation: 3, height: 2.8 })],
      ['p', node('p', 'LapinView', 'Plan', { kind: 'plan', storeyId: 'a' })],
    ]);
    const rows = levelRows(nodes, new Map());
    expect(rows.map((r) => r.name)).toEqual(['First', 'Ground']);
    expect(rows[0]).toMatchObject({ elevation: 3, height: 2.8, top: 5.8, planId: null });
    expect(rows[1].planId).toBe('p');
  });
});

describe('names', () => {
  it('commits trimmed text, nothing for empty or unchanged', () => {
    expect(nameCommit('Ground', ' Parter ')).toBe('Parter');
    expect(nameCommit('Ground', '  ')).toBeNull();
    expect(nameCommit('Ground', 'Ground ')).toBeNull();
  });
  it('flags levels sharing a name, ignoring case', () => {
    const s = sharedNames([{ id: 'a', name: 'Level 1' }, { id: 'b', name: 'level 1 ' }, { id: 'c', name: 'Roof' }]);
    expect([...s].sort()).toEqual(['a', 'b']);
  });
});

describe('storeyEditArgs', () => {
  const row = { id: 's', elevation: 3, height: 2.8 };
  it('moves the base keeping the top, as Properties does', () => {
    expect(storeyEditArgs(row, 'elevation', 3.2)).toEqual({ id: 's', elevation: 3.2, keepTop: true });
  });
  it('sets the height; nothing for no change', () => {
    expect(storeyEditArgs(row, 'height', 3)).toEqual({ id: 's', height: 3 });
    expect(storeyEditArgs(row, 'height', 2.8)).toBeNull();
    expect(storeyEditArgs(row, 'elevation', NaN)).toBeNull();
  });
});

describe('rangeEditArgs', () => {
  it('sends the cut plane alone, an edge with its level kept', () => {
    expect(rangeEditArgs('v', DEFAULT_RANGE, 'cut', 1.5)).toEqual({ id: 'v', cutHeight: 1.5 });
    expect(rangeEditArgs('v', DEFAULT_RANGE, 'depth', -0.5)).toEqual({ id: 'v', depth: { level: 'self', offset: -0.5 } });
    expect(rangeEditArgs('v', DEFAULT_RANGE, 'top', 0.3)).toEqual({ id: 'v', top: { level: 'above', offset: 0.3 } });
  });
  it('sends nothing for no change or an unlimited edge', () => {
    expect(rangeEditArgs('v', DEFAULT_RANGE, 'cut', 1.2)).toBeNull();
    const open = { ...DEFAULT_RANGE, depth: { level: 'unlimited', offset: 0 } };
    expect(rangeEditArgs('v', open, 'depth', 1)).toBeNull();
  });
});
