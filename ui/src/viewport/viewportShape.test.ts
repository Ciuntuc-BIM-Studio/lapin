import { describe, expect, it } from 'vitest';
import { boxShape, insertedNode, movedNode, removedNode, shapeOf, sideMiddles } from './viewportShape';

describe("a view's shape on a sheet (GitHub issue 90, decision 1311)", () => {
  it('starts as its box, nodes moved, added in a side and taken off down to three', () => {
    const box = boxShape({ x0: 0, y0: 0, x1: 100, y1: 60 });
    expect(box).toEqual([[0, 0], [100, 0], [100, 60], [0, 60]]);
    expect(sideMiddles(box)[1]).toEqual([100, 30]);
    const l = insertedNode(box, 1, [100, 30]);
    expect(l).toHaveLength(5);
    expect(l[2]).toEqual([100, 30]);
    const cut = movedNode(l, 2, -40, 0);
    expect(cut[2]).toEqual([60, 30]);
    expect(box[1]).toEqual([100, 0]);
    expect(removedNode(cut, 2)).toHaveLength(4);
    expect(removedNode(box.slice(0, 3), 0)).toBeNull();
  });

  it('reads the shape the engine reports', () => {
    expect(shapeOf([[0, 0], [1, 0], [1, 1]])).toEqual([[0, 0], [1, 0], [1, 1]]);
    expect(shapeOf(null)).toBeNull();
    expect(shapeOf([[0, 0], [1, 0]])).toBeNull();
  });
});
