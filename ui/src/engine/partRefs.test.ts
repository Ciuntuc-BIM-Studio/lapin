/** Parts sent as another part's render placed (decision 3472): read as parts with arrays of their own, made only when read. */

import { describe, expect, it } from 'vitest';
import type { RenderItem, RenderPart, SharedMesh } from './protocol';
import { lazyPart, refBox, refCorners, withPartRefs } from './partRefs';

const f = (...v: number[]) => Float32Array.from(v);
/** A triangle at z = 0 with one edge, a coarser copy and one soft edge. */
const source = (): RenderPart => ({
  name: 'Bar 1', color: '#c00', positions: f(0, 0, 0, 1, 0, 0, 0, 2, 0), normals: f(0, 0, 1, 0, 0, 1, 0, 0, 1), indices: Int32Array.from([0, 1, 2]),
  edges: f(0, 0, 0, 1, 0, 0), lods: [{ error: 0.01, positions: f(0, 0, 0, 1, 0, 0, 0, 2, 0), normals: f(0, 0, 1, 0, 0, 1, 0, 0, 1), indices: Int32Array.from([0, 1, 2]), edges: f() }],
  soft: f(0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 1, 0),
});
const mesh = (): SharedMesh => ({ id: 'part:1', parts: [source()], box: f(0, 0, 0, 1, 2, 0) });
const MOVE = f(1, 0, 0, 0, 1, 0, 0, 0, 1, 10, 20, 30);
/** A quarter turn about z (X → Y, Y → −X), then a move. */
const TURN = f(0, 1, 0, -1, 0, 0, 0, 0, 1, 5, 0, 0);
const ref = (matrix: Float32Array, own: Partial<RenderPart> = {}): RenderPart => ({
  name: 'Bar 2', color: '#0c0', material: 'm', key: 'bar:1', positions: f(), normals: f(), indices: Int32Array.from([]), edges: f(),
  of: { mesh: 'part:1', part: 0, matrix }, ...own,
});

describe('a part sent as a reference', () => {
  it('reads as its mesh part moved: points placed, normals and triangles the mesh\'s own', () => {
    const m = mesh();
    const p = lazyPart(ref(MOVE), m.parts[0]);
    expect(Array.from(p.positions)).toEqual([10, 20, 30, 11, 20, 30, 10, 22, 30]);
    expect(p.normals).toBe(m.parts[0].normals);
    expect(p.indices).toBe(m.parts[0].indices);
    expect(Array.from(p.edges)).toEqual([10, 20, 30, 11, 20, 30]);
    expect(Array.from(p.lods![0].positions.slice(0, 3))).toEqual([10, 20, 30]);
    expect(p.lods![0].indices).toBe(m.parts[0].lods![0].indices);
    // A soft edge: its ends moved, its faces' normals as they were.
    expect(Array.from(p.soft!)).toEqual([10, 20, 30, 11, 20, 30, 0, 0, 1, 0, 1, 0]);
    // Its own name, colour, material and key.
    expect([p.name, p.color, p.material, p.key]).toEqual(['Bar 2', '#0c0', 'm', 'bar:1']);
  });

  it('turned: its points and normals turned too', () => {
    const p = lazyPart(ref(TURN), mesh().parts[0]);
    expect(Array.from(p.positions)).toEqual([5, 0, 0, 5, 1, 0, 3, 0, 0]);
    expect(Array.from(p.normals.slice(0, 3))).toEqual([0, 0, 1]);
    expect(Array.from(p.soft!.slice(6))).toEqual([0, 0, 1, -1, 0, 0]);
  });

  it('makes its arrays once while they are held, and none until read', () => {
    const p = lazyPart(ref(MOVE), mesh().parts[0]);
    const a = p.positions;
    expect(p.positions).toBe(a);
    // Spread (a copy of the part), its arrays come with it.
    expect(Array.from({ ...p }.edges)).toEqual([10, 20, 30, 11, 20, 30]);
  });

  it('without its mesh: empty, never an error', () => {
    const p = lazyPart(ref(MOVE), null);
    expect(p.positions.length).toBe(0);
    expect(p.indices.length).toBe(0);
    expect(p.lods).toBeNull();
  });

  it('an item: its references read through the meshes; one without any stays the same object', () => {
    const meshes = new Map([['part:1', mesh()]]);
    const plain = { nodeId: 'a', parts: [source()] } as unknown as RenderItem;
    expect(withPartRefs(plain, meshes)).toBe(plain);
    const item = { nodeId: 'b', parts: [source(), ref(MOVE)] } as unknown as RenderItem;
    const read = withPartRefs(item, meshes);
    expect(read.parts![0]).toBe(item.parts![0]);
    expect(read.parts![1].positions[0]).toBe(10);
    expect(read.parts![1].of?.mesh).toBe('part:1');
  });

  it('its box from its mesh part\'s box placed, without placing its points', () => {
    const meshes = new Map([['part:1', mesh()]]);
    expect(refBox(ref(MOVE), meshes)).toEqual([10, 20, 30, 11, 22, 30]);
    expect(refBox(ref(TURN), meshes)).toEqual([3, 0, 0, 5, 1, 0]);
    expect(refCorners(ref(MOVE), meshes)!.length).toBe(24);
    expect(refBox(source(), meshes)).toBeNull();
  });
});
