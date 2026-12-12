import * as THREE from 'three';
import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { boxUvSized, grainAxis, grainUv, imageGrainUp } from './textures';

/** A board's grain in 3D (decision 1573): the texture's width (a wood texture's grain) laid along it; its ends boxed as before. */
describe('grain texture coordinates', () => {
  it('runs u along the grain and v across it on a face along the grain, and leaves an end face to the box', () => {
    const g = grainAxis([0, 0, 2])!;
    expect(g).toEqual([0, 0, 1]);
    // A side standing in the yz plane, its grain up: u is the height, v runs across the face.
    const [u, v] = grainUv(g, 0.018, 0.3, 0.6, 1, 0, 0)!;
    expect(u).toBeCloseTo(0.6);
    expect(Math.abs(v)).toBeCloseTo(0.3);
    // Its top edge is end grain.
    expect(grainUv(g, 0, 0.3, 0.72, 0, 0, 1)).toBeNull();
    expect(grainAxis([0, 0, 0])).toBeNull();
    expect(grainAxis(null)).toBeNull();
  });

  it('lays the grain only where a board has one: without, the box projection it always had', () => {
    const geo = () => {
      const b = new THREE.BufferGeometry();
      b.setAttribute('position', new THREE.BufferAttribute(new Float32Array([0, 0.2, 0.5, 0, 0.4, 0.9]), 3));
      b.setAttribute('normal', new THREE.BufferAttribute(new Float32Array([1, 0, 0, 1, 0, 0]), 3));
      return b;
    };
    const plain = geo();
    boxUvSized(plain, 1, 1);
    // An x-facing face boxes as (y, z).
    expect(Array.from(plain.getAttribute('uv').array).map((x) => Math.round(x * 100) / 100)).toEqual([0.2, 0.5, 0.4, 0.9]);
    const along = geo();
    boxUvSized(along, 1, 1, 0, [0, 1, 0]);
    const uv = Array.from(along.getAttribute('uv').array);
    // The grain along y: u is y.
    expect(uv[0]).toBeCloseTo(0.2);
    expect(uv[2]).toBeCloseTo(0.4);
  });

  it('lays an image whose grain runs up the picture with its height along the grain (decision 2881)', () => {
    const geo = () => {
      const b = new THREE.BufferGeometry();
      b.setAttribute('position', new THREE.BufferAttribute(new Float32Array([0, 0.2, 0.5, 0, 0.4, 0.9]), 3));
      b.setAttribute('normal', new THREE.BufferAttribute(new Float32Array([1, 0, 0, 1, 0, 0]), 3));
      return b;
    };
    // A 2 × 1 m image, grain along y. Across (default): u (the width) along y.
    const across = geo();
    boxUvSized(across, 2, 1, 0, [0, 1, 0]);
    expect(across.getAttribute('uv').getX(1) - across.getAttribute('uv').getX(0)).toBeCloseTo(0.1);
    // Up the picture: v (the height) along y, u across.
    const up = geo();
    boxUvSized(up, 2, 1, 0, [0, 1, 0], true);
    const a = up.getAttribute('uv');
    expect(a.getY(1) - a.getY(0)).toBeCloseTo(0.2);
    // No grain set on the board: the box projection, whatever the image says.
    const plain = geo();
    boxUvSized(plain, 1, 1, 0, null, true);
    expect(Array.from(plain.getAttribute('uv').array).map((x) => Math.round(x * 100) / 100)).toEqual([0.2, 0.5, 0.4, 0.9]);
    const mat = (props: Record<string, unknown>) => ({ id: 'm', name: 'Oak', type: 'IfcMaterial', props } as unknown as NodeDto);
    expect(imageGrainUp(mat({ imageGrain: 'vertical' }))).toBe(true);
    expect(imageGrainUp(mat({}))).toBe(false);
    expect(imageGrainUp(undefined)).toBe(false);
  });
});
