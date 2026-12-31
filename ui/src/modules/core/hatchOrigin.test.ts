import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { cornerArgs, hasHatchOrigin, hatchOriginOf, setOriginArgs, textureApart, textureFollowsHatch, withCoordinate } from './hatchOrigin';

const node = (type: string, props: Record<string, unknown> = {}) => ({ id: 'a', type, props } as unknown as NodeDto);

describe('hatch origin', () => {
  it('reads whether the textures follow it (forum 660): yes unless a layer or the element says no', () => {
    expect(textureFollowsHatch(node('IfcWall'))).toBe(true);
    const apart = node('IfcWall', { textureMap: { followHatch: false, parts: { 'layer:1': { followHatch: true } } } });
    expect(textureFollowsHatch(apart)).toBe(false);
    expect(textureFollowsHatch(apart, 'layer:0')).toBe(false);
    expect(textureFollowsHatch(apart, 'layer:1')).toBe(true);
    expect(textureApart(apart)).toBe(true);
    expect(textureApart(node('IfcWall', { textureMap: { parts: { 'layer:0': { origin: [1, 0] } } } }))).toBe(true);
    expect(textureApart(node('IfcWall', { textureMap: { rotation: 30 } }))).toBe(false);
    expect(textureApart(node('IfcWall'))).toBe(false);
  });
  it('reads the attribute', () => {
    expect(hatchOriginOf(node('IfcWall', { hatchOrigin: [0.5, 0.25] }))).toEqual([0.5, 0.25]);
    expect(hatchOriginOf(node('IfcWall'))).toBeNull();
    expect(hatchOriginOf(node('IfcWall', { hatchOrigin: ['x'] }))).toBeNull();
  });
  it('changes one coordinate and keeps the other', () => {
    expect(withCoordinate([1, 2], 1, 3)).toEqual([1, 3]);
    expect(withCoordinate(null, 0, 0.4)).toEqual([0.4, 0]);
    expect(withCoordinate([1, 2], 0, null)).toEqual([0, 2]);
  });
  it('sends one step for one or many elements, null clears', () => {
    expect(setOriginArgs(['a'], [0, 1])).toEqual({ id: 'a', origin: [0, 1] });
    expect(setOriginArgs(['a', 'b'], null)).toEqual({ ids: ['a', 'b'], origin: null });
  });
  it('offers walls and rooms (their floor finish hatch, report #183), not doors', () => {
    expect(hasHatchOrigin(node('IfcWall'))).toBe(true);
    expect(hasHatchOrigin(node('IfcSpace'))).toBe(true);
    expect(hasHatchOrigin(node('IfcDoor'))).toBe(false);
  });
  it('puts a room\'s at its corner as the plan in front shows it', () => {
    expect(cornerArgs(['r'], { view: 'plan', planViewId: 'v1', storeyId: 's' })).toEqual({ id: 'r', view: 'v1' });
    expect(cornerArgs(['r', 'q'], { view: 'plan', planViewId: null, storeyId: 's' })).toEqual({ ids: ['r', 'q'], view: 'plan:s' });
    expect(cornerArgs(['r'], { view: '3d', planViewId: 'v1', storeyId: 's' })).toEqual({ id: 'r' });
  });
});
