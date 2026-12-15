import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { chainDim, offsetStep, type GroupAnswer } from './dimGroups';
import { groupItems } from './dimensionMenu';

const answer: GroupAnswer = {
  group: 'g', u: [1, 0], n: [0, -1],
  chains: [
    { id: 'a', line: 1.15, ref: 0.15, lo: -0.15, hi: 10.15, distance: 1 },
    { id: 'b', line: 1.85, ref: 0.15, lo: 2.4, hi: 3.6, distance: 0.7 },
  ],
};

describe('a chain\'s temporary dimension (forum topic 415)', () => {
  it('measures the first chain from its reference and another from the chain before, past its end', () => {
    const a = chainDim(answer, 'a', 0.3)!;
    expect([a.from, a.to, a.first]).toEqual([0.15, 1.15, true]);
    expect(a.at).toBeCloseTo(10.45, 9);
    expect(a.value).toBeCloseTo(1, 9);
    const b = chainDim(answer, 'b')!;
    expect(b.from).toBe(1.15);
    expect(b.value).toBeCloseTo(0.7, 9);
    expect(b.first).toBe(false);
    expect(chainDim(answer, 'x')).toBeNull();
  });
  it('moves the chain by what was typed less what it measures, and not at all when they agree', () => {
    expect(offsetStep('b', 0.7, 1.2)).toEqual({ command: 'drafting.offsetDimensions', args: { ids: ['b'], distance: 0.5 } });
    expect(offsetStep('b', 0.7, 0.7)).toBeNull();
  });
});

const dim = (id: string, extra: Record<string, unknown> = {}): NodeDto => ({
  id, type: 'IfcAnnotation', name: id, parentId: null, px: 0, py: 0, editable: true, module: null, storeyId: null,
  props: { predefinedType: 'DIMENSION', pts: [[0, 0], [4, 0]], at: [2, 1], viewId: 'v', ...extra },
});

describe('the right-click menu of grouped strings', () => {
  it('groups several, takes one out, and selects its whole group', () => {
    const nodes = new Map([dim('a', { dimGroup: 'g' }), dim('b', { dimGroup: 'g' }), dim('c')].map((n) => [n.id, n]));
    expect(groupItems([nodes.get('a')!, nodes.get('c')!], nodes).map((i) => i.label)).toEqual(['Group selected dimensions', 'Take out of group']);
    expect(groupItems([nodes.get('a')!], nodes).map((i) => i.label)).toEqual(['Take out of group', 'Select the group']);
    // The whole group selected: nothing to group, nothing more to select.
    expect(groupItems([nodes.get('a')!, nodes.get('b')!], nodes).map((i) => i.label)).toEqual(['Take out of group']);
    expect(groupItems([nodes.get('c')!], nodes)).toEqual([]);
  });
});
