// Linked elements picked near the cursor (decision 4490) and taken by the plain selection and the tag tool only (decision 4491).

import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import type { MarkDto } from '../platform/module';
import { covers, holdsLinks, isLinkedKey, mergeMarks, withLinked } from './linkedPicks';
import { pickAt, pickAllAt, type Mark } from './planPick';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);
const nodesOf = (...n: NodeDto[]) => new Map(n.map((x) => [x.id, x]));
const apart = node('L', 'LapinLink', { options: { separate: true, hash: 'h' } });
const imported = node('I', 'LapinLink', { options: { hash: 'h' } });
const grid = node('g', 'IfcGrid');

describe('a linked element\'s key', () => {
  it('is linkId#GlobalId of a link held apart, not a grid\'s axis nor an imported link\'s', () => {
    const nodes = nodesOf(apart, imported, grid);
    expect(isLinkedKey('L#0idgGvgk1fc_3BSa8NxSaE', nodes)).toBe(true);
    expect(isLinkedKey('I#0idgGvgk1fc_3BSa8NxSaE', nodes)).toBe(false);
    expect(isLinkedKey('g#A', nodes)).toBe(false);
    expect(isLinkedKey('L', nodes)).toBe(false);
    expect(isLinkedKey('L#', nodes)).toBe(false);
    expect(isLinkedKey(null, nodes)).toBe(false);
    expect(holdsLinks(nodes)).toBe(true);
    expect(holdsLinks(nodesOf(imported, grid))).toBe(false);
  });
});

describe('the ask near the cursor', () => {
  it('is asked again only when a pick would reach past what it covered', () => {
    const ask = { at: { x: 0, y: 0 }, radius: 1 };
    expect(covers(ask, { x: 0.5, y: 0 }, 0.1)).toBe(true);
    expect(covers(ask, { x: 0.95, y: 0 }, 0.1)).toBe(false);
    expect(covers(null, { x: 0, y: 0 }, 0.1)).toBe(false);
  });

  it('adds its marks beside the drawing\'s, each element once', () => {
    const own: MarkDto[] = [{ id: 'd1', segments: [0, 0, 1, 0] }];
    const near: MarkDto[] = [{ id: 'L#a', segments: [0, 0, 1, 0], pick: true }, { id: 'L#a', segments: [1, 0, 1, 1], pick: true }];
    const named: MarkDto[] = [{ id: 'L#a', segments: [0, 0, 1, 0], pick: true }, { id: 'L#b', segments: [5, 5, 6, 5], pick: true }];
    const merged = mergeMarks(near, named);
    // The element's two marks (its cut and seen lines) kept, the repeat of the named list dropped.
    expect(merged.map((m) => m.id)).toEqual(['L#a', 'L#a', 'L#b']);
    expect(withLinked(own, [])).toBe(own);
    expect(withLinked(own, merged)?.map((m) => m.id)).toEqual(['d1', 'L#a', 'L#a', 'L#b']);
  });
});

describe('who takes a linked element', () => {
  const linked: Mark = { id: 'L#GID', segments: [10, 0, 14, 0], pick: true, data: { linked: { type: 'IfcWall', name: 'Wall 1', link: 'L' } } };
  const nodes = nodesOf(apart);
  const P = (x: number, y: number) => ({ x, y });
  it('the plain selection does; a tool, whatever it takes, never', () => {
    expect(pickAt(P(12, 0.01), 0.05, [], nodes, [linked])?.id).toBe('L#GID');
    expect(pickAllAt(P(12, 0.01), 0.05, [], nodes, [linked])).toEqual(['L#GID']);
    for (const types of [['IfcWall'], ['*'], ['IfcSlab']]) expect(pickAt(P(12, 0.01), 0.05, [], nodes, [linked], types)).toBeNull();
  });
});
