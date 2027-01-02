import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { isCover, throughCovers } from './coverPick';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, parentId: null, px: 0, py: 0, props, editable: true, module: null, storeyId: null }) as NodeDto;
const nodes = new Map<string, NodeDto>([
  ['trench', node('trench', 'LapinExcavation', { kind: 'auto' })],
  ['pit', node('pit', 'LapinExcavation', { kind: 'pit' })],
  ['strip', node('strip', 'LapinExcavation', { kind: 'topsoil' })],
  ['platform', node('platform', 'IfcEarthworksCut')],
  ['footing', node('footing', 'IfcFooting')],
  ['ground', node('ground', 'IfcGeographicElement')],
  ['wall', node('wall', 'IfcWall')],
]);

describe('a click through what covers a dig (the topsoil strip, a platform\'s unseen face)', () => {
  it('takes the trench or pit right behind the covers', () => {
    expect(throughCovers([{ id: 'strip' }, { id: 'trench' }, { id: 'ground' }], nodes)).toBe(1);
    expect(throughCovers([{ id: 'strip' }, { id: 'platform', over: true }, { id: 'trench' }, { id: 'ground' }], nodes)).toBe(2);
    expect(throughCovers([{ id: 'platform', over: true }, { id: 'pit' }], nodes)).toBe(1);
  });

  it('keeps the first hit when something else stands between (a footing in the trench, the ground) or nothing is dug behind', () => {
    expect(throughCovers([{ id: 'platform', over: true }, { id: 'strip' }, { id: 'footing' }, { id: 'trench' }], nodes)).toBe(0);
    expect(throughCovers([{ id: 'strip' }, { id: 'ground' }, { id: 'trench' }], nodes)).toBe(0);
    expect(throughCovers([{ id: 'strip' }], nodes)).toBe(0);
    expect(throughCovers([{ id: 'wall' }, { id: 'trench' }], nodes)).toBe(0);
    // A platform's own body (not its unseen face) is no cover.
    expect(throughCovers([{ id: 'platform' }, { id: 'trench' }], nodes)).toBe(0);
    expect(throughCovers([{ id: 'trench' }, { id: 'strip' }], nodes)).toBe(0);
  });

  it('tells a cover from a dig', () => {
    expect(isCover({ id: 'strip' }, nodes)).toBe(true);
    expect(isCover({ id: 'platform', over: true }, nodes)).toBe(true);
    expect(isCover({ id: 'trench' }, nodes)).toBe(false);
    expect(isCover({ id: null }, nodes)).toBe(false);
  });
});
