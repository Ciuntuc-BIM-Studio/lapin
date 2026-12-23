import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import { elementAt, LinkedModelsLayer, linksKey, matrixOf, placement, separateLinks, type LinkMeshes } from './linkedModels3d';
import { linkedGlobalId } from './linkedIds';

const b64 = (a: Float32Array | Uint32Array) => Buffer.from(new Uint8Array(a.buffer)).toString('base64');

const link = (id: string, options: Record<string, unknown>, props: Record<string, unknown> = {}): NodeDto =>
  ({ id, type: 'LapinLink', name: id, parentId: null, px: 0, py: 0, props: { kind: 'lapin', options, ...props } }) as unknown as NodeDto;

const meshes = (id: string): LinkMeshes => ({
  id, hash: 'h', visible: true, halftone: false, matrix: [],
  batches: [{
    color: '#cc8844', vertices: 3, triangles: 1,
    positions: b64(new Float32Array([0, 0, 0, 1, 0, 0, 0, 1, 0])), normals: b64(new Float32Array([0, 0, 1, 0, 0, 1, 0, 0, 1])),
    indices: b64(new Uint32Array([0, 1, 2])), edges: b64(new Float32Array([0, 0, 0, 1, 0, 0])), elements: [['w1', 0, 3]],
  }],
});

describe('linked models held apart in 3D', () => {
  it('finds only the links held apart, with their placement', () => {
    const nodes = new Map<string, NodeDto>([
      ['a', link('a', { separate: true, hash: 'h', x: 10, y: 5, rotation: 90 })],
      ['b', link('b', { x: 1 })],
    ]);
    const ls = separateLinks(nodes);
    expect(ls.map((l) => l.id)).toEqual(['a']);
    expect(ls[0].matrix.map((v) => Math.round(v * 1e9) / 1e9)).toEqual([0, 1, 0, -1, 0, 0, 0, 0, 1, 10, 5, 0]);
    expect(linksKey(ls)).toContain('"h"');
  });

  it('mirrors before turning, as the engine does', () => {
    const m = matrixOf(placement({ mirror: true, x: 2 }));
    const p = new THREE.Vector3(1, 0, 0).applyMatrix4(m);
    expect([p.x, p.y, p.z]).toEqual([1, 0, 0]);
  });

  it('asks once per source and shares its geometry between links', async () => {
    let asked = 0;
    const layer = new LinkedModelsLayer(async (id) => { asked++; return meshes(id); }, () => undefined);
    const nodes = new Map<string, NodeDto>([
      ['a', link('a', { separate: true, hash: 'h' })],
      ['b', link('b', { separate: true, hash: 'h', x: 30 }, { halftone: true })],
    ]);
    await layer.sync(separateLinks(nodes));
    expect(asked).toBe(1);
    expect(layer.group.children.length).toBe(2);
    const [a, b] = layer.group.children.map((c) => c.children[0] as THREE.Mesh);
    expect(a.geometry).toBe(b.geometry);
    expect((b.material as THREE.Material).opacity).toBe(0.35);
    expect(layer.group.children[1].matrix.elements[12]).toBe(30);
    layer.dispose();
  });

  it('hides or greys a link by the 3D view\'s own row, and keeps each link\'s seed', () => {
    const project = { id: 'p', type: 'IfcProject', name: 'P', parentId: null, px: 0, py: 0, props: { view3d: { graphics: { links: { a: { hidden: true }, b: { halftone: true } } } } } } as unknown as NodeDto;
    const nodes = new Map<string, NodeDto>([
      ['p', project],
      ['a', link('a', { separate: true, hash: 'h', seed: 's1' })],
      ['b', link('b', { separate: true, hash: 'h', seed: 's2' })],
    ]);
    const [a, b] = separateLinks(nodes);
    expect([a.visible, a.halftone, a.seed]).toEqual([false, false, 's1']);
    expect([b.visible, b.halftone, b.seed]).toEqual([true, true, 's2']);
  });

  it('finds the element a triangle belongs to by its batch\'s ranges', () => {
    const els: [string, number, number][] = [['w1', 0, 6], ['w2', 6, 3], ['d1', 9, 12]];
    expect([0, 1, 2, 3, 6, 7].map((f) => elementAt(els, f))).toEqual(['w1', 'w1', 'w2', 'd1', 'd1', null]);
  });

  it('takes a click on a link\'s face by its key, and lights the selected element', async () => {
    const layer = new LinkedModelsLayer(async (id) => meshes(id), () => undefined);
    await layer.sync(separateLinks(new Map<string, NodeDto>([['a', link('a', { separate: true, hash: 'h', seed: 'S' })]])));
    const faces = layer.pickables();
    expect(faces.length).toBe(1);
    const key = layer.keyOf({ object: faces[0], faceIndex: 0 } as unknown as THREE.Intersection);
    expect(key).toBe(`a#${linkedGlobalId('S', 'w1')}`);
    expect(layer.isKey(key!)).toBe(true);
    expect(layer.isKey('b#x')).toBe(false);
    layer.highlight([key!]);
    expect(layer.group.children[0].children.some((c) => c.userData.linkLit)).toBe(true);
    layer.highlight([]);
    expect(layer.group.children[0].children.some((c) => c.userData.linkLit)).toBe(false);
    layer.dispose();
  });
});
