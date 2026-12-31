import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../../engine/protocol';
import { namedBy, unusedParts } from './removePart';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

/** Parts taken out of the Library (forum topic 451, item 4). */
describe('removePart', () => {
  const nodes = new Map([
    ['p1', node('p1', 'LapinSolidType')],
    ['p2', node('p2', 'LapinSolidType')],
    ['p3', node('p3', 'LapinSolidType')],
    ['t', node('t', 'LapinDeviceType', { spec: { kind: 'node', part: 'p2', ports: [{ key: 'p3x' }] } })],
  ]);

  it('knows what names a part by its whole id, not inside another word', () => {
    expect(namedBy(nodes, 'p2')?.id).toBe('t');
    expect(namedBy(nodes, 'p3')).toBeNull();
    expect(namedBy(nodes, 'p1')).toBeNull();
  });

  it('counts the parts a purge takes: none placed, none naming them', () => {
    expect(unusedParts([{ id: 'p1', uses: 0 }, { id: 'p2', uses: 0 }, { id: 'p3', uses: 2 }], nodes)).toBe(1);
  });
});
