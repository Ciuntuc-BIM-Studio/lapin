import { describe, expect, it } from 'vitest';
import { axisOfPick, newAxisLabel } from './axisLabelEdit';
import type { NodeDto } from '../../engine/protocol';

const grid = (editable = true): NodeDto => ({ id: 'g', type: 'IfcGrid', name: 'g', parentId: null, px: 0, py: 0, props: { axes: [{ tag: 'A' }, { tag: '1' }] } as NodeDto['props'], editable, module: 'drafting', storeyId: 's' });

describe('a double click on an axis asks for its label (forum topic 540)', () => {
  it('reads an axis pick as its grid and tag', () => {
    const nodes = new Map([['g', grid()]]);
    expect(axisOfPick('g#A', nodes)).toEqual({ gridId: 'g', tag: 'A' });
    expect(axisOfPick('g#Z', nodes)).toBeNull();
    expect(axisOfPick('g', nodes)).toBeNull();
    expect(axisOfPick('h#A', nodes)).toBeNull();
    expect(axisOfPick(null, nodes)).toBeNull();
    expect(axisOfPick('g#A', new Map([['g', grid(false)]]))).toBeNull();
  });

  it('keeps only a changed, non-empty label', () => {
    expect(newAxisLabel(' B ', 'A')).toBe('B');
    expect(newAxisLabel('A', 'A')).toBeNull();
    expect(newAxisLabel('  ', 'A')).toBeNull();
    expect(newAxisLabel(null, 'A')).toBeNull();
  });
});
