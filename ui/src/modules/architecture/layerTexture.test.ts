import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import type { NodeDto } from '../../engine/protocol';
import { boxUvSized } from '../../viewport/textures';
import { projectionOf } from '../core/textureProjection';
import { hasPartTextureMap, layerKey, partTextureMap, setLayerTextureArgs, withOrigin } from './layerTexture';

const wall = (textureMap?: unknown) => ({ id: 'w', type: 'IfcWall', name: 'W', parentId: null, px: 0, py: 0, props: textureMap ? { textureMap } : {}, editable: true, module: 'architecture', storeyId: null }) as unknown as NodeDto;

describe('a wall layer\'s texture mapping (decision 3935)', () => {
  it('reads what the layer sets and nothing else', () => {
    const n = wall({ rotation: 30, parts: { 'layer:0': { projection: 'flat', origin: [0.6, 0.3], rotation: 90 }, 'layer:1': { projection: 'planar' } } });
    expect(partTextureMap(n, 'layer:0')).toEqual({ projection: 'flat', origin: [0.6, 0.3], rotation: 90 });
    expect(partTextureMap(n, 'layer:1')).toEqual({});
    expect(hasPartTextureMap(n, 'layer:0')).toBe(true);
    expect(hasPartTextureMap(wall(), 'layer:0')).toBe(false);
  });

  it('keeps the other coordinate when one is typed, and none when both are emptied', () => {
    expect(withOrigin(undefined, 0, 0.6)).toEqual([0.6, 0]);
    expect(withOrigin([0.6, 0.3], 1, null)).toEqual([0.6, 0]);
    expect(withOrigin([0.6, 0], 0, null)).toEqual([0, 0]);
    expect(withOrigin(undefined, 1, null)).toBeNull();
    expect(setLayerTextureArgs(['a', 'b'], 'layer:2', { rotation: 15 })).toEqual({ ids: ['a', 'b'], part: 'layer:2', rotation: 15 });
  });

  it('names the type\'s layer whichever way the wall lists them', () => {
    expect(layerKey(0, 3, false)).toBe('layer:0');
    expect(layerKey(0, 3, true)).toBe('layer:2');
  });

  it('reads a material\'s projection, the box when it sets none', () => {
    expect(projectionOf({ textureProjection: 'cylinder' })).toBe('cylinder');
    expect(projectionOf({ textureProjection: 'nonsense' })).toBe('box');
    expect(projectionOf(undefined)).toBe('box');
  });

  it('lays the engine\'s coordinates (metres) over the texture\'s size in place of the box', () => {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute([0, 0, 0, 1, 0, 0], 3));
    g.setAttribute('normal', new THREE.Float32BufferAttribute([0, -1, 0, 0, -1, 0], 3));
    boxUvSized(g, 2, 0.5, 0, null, false, Float32Array.from([1, 1, 3, -0.5]));
    expect(Array.from(g.getAttribute('uv').array)).toEqual([0.5, 2, 1.5, -1]);
    // Without them, the box as before: along X, x over the width, z over the height.
    boxUvSized(g, 2, 0.5);
    expect(Array.from(g.getAttribute('uv').array)).toEqual([0, 0, 0.5, 0]);
  });
});
