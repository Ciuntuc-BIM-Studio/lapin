import { describe, expect, it } from 'vitest';
import { fromChoices, kindOf, labelArgs, offsetFrom, sketchPlaneChoices, type PartRefPlane } from './partPlanesModel';

const planes: PartRefPlane[] = [
  { id: 'rp1', name: 'Left', plane: 'yz', offset: 0.1, at: 0.1 },
  { id: 'rp2', name: 'Right', plane: 'yz', offset: 'W', from: 'Left', at: 0.9, label: 'W' },
  { id: 'rp3', name: 'Top', plane: 'xy', offset: 'H', at: 0.5, label: 'H' },
];

describe('the part\'s reference planes in the Parts editor (docs/plan-parts-editor-window.md §4.2)', () => {
  it('offers the origin planes, then the part\'s own, to sketch on', () => {
    expect(sketchPlaneChoices(planes).map((c) => c.value)).toEqual(['xy', 'xz', 'yz', 'Left', 'Right', 'Top']);
    expect(kindOf('Top', planes)).toBe('xy');
    expect(kindOf('right', planes)).toBe('yz');
    expect(kindOf('xz', planes)).toBe('xz');
  });
  it('measures a plane from a parallel one that does not stand on it', () => {
    expect(fromChoices(planes[0], planes).map((c) => c.value)).toEqual(['']);
    expect(fromChoices(planes[1], planes).map((c) => c.value)).toEqual(['', 'Left']);
    expect(fromChoices(planes[2], planes).map((c) => c.label)).toEqual(['Ref. Level']);
  });
  it('keeps a plane where it is when it is measured from another', () => {
    expect(offsetFrom(planes[1], '', planes)).toBe(0.9);
    expect(offsetFrom({ ...planes[1], offset: 0.8 }, 'Left', planes)).toBe(0.8);
  });
  it('labels the dimension from the plane it is measured from', () => {
    expect(labelArgs('P', planes[1], 'W', false)).toEqual({ partId: 'P', from: 'Left', to: 'Right', param: 'W' });
    expect(labelArgs('P', planes[0], 'X', true)).toEqual({ partId: 'P', from: 'yz', to: 'Left', param: 'X', create: true });
  });
});
