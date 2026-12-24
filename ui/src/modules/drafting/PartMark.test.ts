import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { markEntries, markOf } from './PartMark';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

describe("a part's mark in its Properties (decision 583)", () => {
  const project = node('p', 'IfcProject', { marks: { entries: [{ mark: 'P1', prefix: 'P', number: 1, ids: ['a', 'b', 'gone'], turn: 1 }, { mark: 'P2', prefix: 'P', number: 2, ids: ['c'] }] } });
  const nodes = new Map([project, node('a', 'IfcBeam'), node('b', 'IfcBeam'), node('c', 'IfcPlate')].map((n) => [n.id, n]));

  it('reads the register from the project', () => {
    expect(markEntries(nodes).map((e) => e.mark)).toEqual(['P1', 'P2']);
    expect(markEntries(new Map())).toEqual([]);
  });

  it('finds an element\'s mark, the parts of it still in the model and its turn', () => {
    expect(markOf(nodes, 'b')).toMatchObject({ mark: 'P1', count: 2, turn: 1 });
    expect(markOf(nodes, 'c')).toMatchObject({ mark: 'P2', count: 1 });
    expect(markOf(nodes, 'x')).toBeNull();
  });
});
