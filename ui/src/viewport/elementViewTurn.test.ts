import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { elementViewTurn, turnableElementView, turnItems } from './elementViewTurn';

const view = (props: Record<string, unknown>): NodeDto => ({ id: 'v', type: 'LapinView', name: 'Part · Front', props } as unknown as NodeDto);

describe('a shop drawing view turned on the paper (decision 1630)', () => {
  it('turns an element view of a part, not its iso nor a view of its own', () => {
    expect(turnableElementView(view({ kind: 'section', of: { element: 'e', role: 'front' } }))).toBe(true);
    expect(turnableElementView(view({ kind: '3d', of: { element: 'e', role: 'iso' } }))).toBe(false);
    expect(turnableElementView(view({ kind: 'section', start: [0, 0], end: [1, 0] }))).toBe(false);
    expect(turnableElementView(view({ kind: 'plan', of: 'cut' }))).toBe(false);
  });

  it('reads its turn and offers "not turned" only when it is turned', () => {
    const plain = view({ kind: 'section', of: { element: 'e', role: 'top' } });
    const turned = view({ kind: 'section', of: { element: 'e', role: 'top', turn: 270 } });
    expect(elementViewTurn(plain)).toBe(0);
    expect(elementViewTurn(turned)).toBe(-90);
    expect(turnItems('v', plain).map((i) => i.label)).toEqual(['Turn view 90° anticlockwise', 'Turn view 90° clockwise', 'Turn view 180°', 'Turn view by an angle…']);
    expect(turnItems('v', turned).at(-1)?.label).toBe('View not turned');
    expect(turnItems('v', view({ kind: 'plan' }))).toEqual([]);
  });
});
