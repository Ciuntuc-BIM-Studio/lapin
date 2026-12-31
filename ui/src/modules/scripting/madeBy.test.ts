import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { madeIds, sourceKind } from './MadeBySection';

describe('Made by a notebook (scripting.madeBy)', () => {
  it("reads the notebooks' records once per model for the section's test", () => {
    const nodes = new Map<string, NodeDto>([
      ['r', { id: 'r', type: 'LapinScriptOutputs', name: 'r', props: { source: 'project:Walls', cell: 'c1', created: [['w1', 'IfcWall', 'x'], ['w2', 'IfcWall', 'y']] } } as unknown as NodeDto],
      ['w1', { id: 'w1', type: 'IfcWall', name: 'w1', props: {} } as unknown as NodeDto],
    ]);
    const ids = madeIds(nodes);
    expect([...ids]).toEqual(['w1', 'w2']);
    expect(madeIds(nodes)).toBe(ids);
  });
  it('tells a project script from a file of the user\'s, and a notebook never saved', () => {
    expect(sourceKind('project:Walls')).toEqual({ kind: 'project', name: 'Walls' });
    expect(sourceKind('mine:a.py')).toEqual({ kind: 'mine', name: 'a.py' });
    expect(sourceKind('new:')).toBeNull();
  });
});
