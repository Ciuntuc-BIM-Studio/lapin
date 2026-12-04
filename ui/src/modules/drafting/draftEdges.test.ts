import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import type { Grip } from '../../platform/module';
import { edgeStep, hiddenEdgesOf, toggledEdges, withEdgeVisibility } from './draftEdges';
import { openFillArea, takesFill } from './draftHatch';

const square = { type: 'polyline', pts: [[0, 0], [2, 0], [2, 2], [0, 2]], closed: true };
const node = (props: Record<string, unknown>): NodeDto =>
  ({ id: 'd1', type: 'IfcAnnotation', name: 'X', storeyId: null, editable: true, props: { predefinedType: 'DRAFT', viewId: 'v1', ...props } }) as unknown as NodeDto;

describe('a polyline\'s hidden sides (in-app report #226, decision 1124)', () => {
  it('reads the sides it hides, within its sides, sorted; none for other shapes', () => {
    expect(hiddenEdgesOf({ shape: square, hiddenEdges: [3, 1, 1, 9, -1, 0.5] })).toEqual([1, 3]);
    expect(hiddenEdgesOf({ shape: { ...square, closed: false }, hiddenEdges: [3, 2] })).toEqual([2]);
    expect(hiddenEdgesOf({ shape: { type: 'circle', c: [0, 0], r: 1 }, hiddenEdges: [0] })).toEqual([]);
    expect(hiddenEdgesOf({ shape: square })).toEqual([]);
  });

  it('toggles a side and asks the engine in one step, none hidden as null', () => {
    expect(toggledEdges([1, 3], 2)).toEqual([1, 2, 3]);
    expect(toggledEdges([1, 3], 3)).toEqual([1]);
    expect(edgeStep('d1', [0, 2])).toEqual({ command: 'drafting.updateDraft', args: { ids: ['d1'], hiddenEdges: [0, 2] } });
    expect(edgeStep('d1', [])).toEqual({ command: 'drafting.updateDraft', args: { ids: ['d1'], hiddenEdges: null } });
  });

  it('puts Hide edge or Show edge on each side\'s middle grip, not on its corners', () => {
    const grips: Grip[] = [
      { key: 'v0', kind: 'vertex', at: { x: 0, y: 0 } },
      { key: 'e0', kind: 'edgeMid', at: { x: 1, y: 0 } },
      { key: 'e1', kind: 'edgeMid', at: { x: 2, y: 1 }, menu: [{ label: 'Other', run: () => null }] },
    ];
    const out = withEdgeVisibility(grips, node({ shape: square, hiddenEdges: [1] }));
    expect(out[0].menu).toBeUndefined();
    expect(out[1].menu!.map((m) => m.label)).toEqual(['Hide edge']);
    expect(out[1].menu![0].run()).toEqual({ command: 'drafting.updateDraft', args: { ids: ['d1'], hiddenEdges: [0, 1] } });
    expect(out[2].menu!.map((m) => m.label)).toEqual(['Other', 'Show edge']);
    expect(out[2].menu![1].run()).toEqual({ command: 'drafting.updateDraft', args: { ids: ['d1'], hiddenEdges: null } });
  });
});

describe('an open polyline\'s fill (in-app report #226, decision 1124)', () => {
  it('takes a fill with three points or an arc side, closed back to its start', () => {
    expect(takesFill({ type: 'polyline', pts: [[0, 0], [2, 0], [2, 2]], closed: false })).toBe(true);
    expect(takesFill({ type: 'polyline', pts: [[0, 0], [2, 0]], closed: false })).toBe(false);
    expect(takesFill({ type: 'polyline', pts: [[0, 0], [2, 0]], bulges: [1, 0], closed: false })).toBe(true);
    expect(takesFill({ type: 'line', a: [0, 0], b: [1, 0] })).toBe(false);
    expect(takesFill(square)).toBe(true);
  });

  it('measures the area it covers: the triangle, an arc side as an arc, the closing side straight', () => {
    expect(openFillArea({ type: 'polyline', pts: [[0, 0], [2, 0], [2, 2]], closed: false })).toBeCloseTo(2, 9);
    expect(openFillArea({ type: 'polyline', pts: [[0, 0], [2, 0]], bulges: [1, 0.5], closed: false })).toBeCloseTo(Math.PI / 2, 6);
    expect(openFillArea(square)).toBeNull();
  });
});
