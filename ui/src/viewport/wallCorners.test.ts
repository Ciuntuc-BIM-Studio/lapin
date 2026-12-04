import { describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { axisCornerFor, cornerSnapLines, cornerStep, referenceCorner, wallCorners } from './wallCorners';

// Two 365 mm walls kept on their exterior face (0.225 right of the axis): A along +x from (0, 0.225) to (10, 0.225), B up from
// (10, 0.225)… joined at the axis corner. Their faces: A's at y = 0, B's at x = 10 + 0.225.
const wall = (id: string, start: number[], end: number[], left: number | null): NodeDto => ({
  id, type: 'IfcWall', name: id, storeyId: 's', editable: true,
  props: { start, end, ...(left == null ? {} : { referenceLine: { kind: 'exteriorFace' }, referenceAxis: { start, end, left } }) },
} as unknown as NodeDto);

describe('the corner of two walls where their reference lines meet (decision 1077)', () => {
  // Anticlockwise: A along +x, B along +y; the exterior to the right of each: A's below (−y), B's to the right (+x).
  const nodes = new Map<string, NodeDto>([
    ['a', wall('a', [0, 0.225], [9.775, 0.225], -0.225)],
    ['b', wall('b', [9.775, 0.225], [9.775, 8], -0.225)],
  ]);
  const relations = new Map<string, RelationDto>([['r', { id: 'r', class: 'IfcRelConnectsPathElements', relating: 'a', related: ['b'] }]]);

  it('finds the outer corner, on both reference lines', () => {
    const [c] = wallCorners(nodes, relations, 'a');
    expect(c.at.x).toBeCloseTo(10, 9);
    expect(c.at.y).toBeCloseTo(0, 9);
    expect(c.axis).toEqual({ x: 9.775, y: 0.225 });
    expect(wallCorners(nodes, relations, 'b')).toHaveLength(1);
    expect(wallCorners(nodes, relations, 'z')).toHaveLength(0);
  });

  it('puts the corner where it is dropped: the axis corner set so the reference lines cross there', () => {
    const [c] = wallCorners(nodes, relations);
    const axis = axisCornerFor(c, { x: 11, y: -1 })!;
    const r = referenceCorner({ ...c.a }, { ...c.b }, axis)!;
    expect(r.x).toBeCloseTo(11, 7);
    expect(r.y).toBeCloseTo(-1, 7);
    const step = cornerStep(c, { x: 11, y: -1 })!;
    expect(step.command).toBe('architecture.updateWall');
    expect(step.args).toMatchObject({ id: 'a', x1: 0, y1: 0.225 });
    expect(step.args.x2 as number).toBeCloseTo(axis.x, 9);
  });

  it('lends the Wall axis snap each reference line carried on to the corner', () => {
    const lines = cornerSnapLines(nodes, relations, new Set(['a', 'b']));
    expect(lines).toHaveLength(2);
    for (const l of lines) { expect(l.b.x).toBeCloseTo(10, 9); expect(l.b.y).toBeCloseTo(0, 9); }
    expect(cornerSnapLines(nodes, relations, new Set(['a']))).toHaveLength(0);
  });

  it('walls without reference lines: the corner is their axis corner', () => {
    const plain = new Map<string, NodeDto>([['a', wall('a', [0, 0], [10, 0], null)], ['b', wall('b', [10, 0], [10, 8], null)]]);
    const [c] = wallCorners(plain, relations);
    expect(c.at).toEqual({ x: 10, y: 0 });
    expect(axisCornerFor(c, { x: 12, y: 1 })).toEqual({ x: 12, y: 1 });
  });
});
