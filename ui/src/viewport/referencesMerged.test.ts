/**
 * References too few to pool (forum topic 391, post 11): an IFC file's shared shape or a placed Studio part that one to three
 * elements draw goes through the merged drawing as a copy (engine/instances.ts POOL_FROM, copies3d.ts), so a tower's 300
 * railings of 16 parts each, every one its own mesh, are a draw per material and kind, not two draws a part.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { MergedLayer } from './merged3d';
import { InstanceLayer } from './instancing';
import { copyOf, copyShown, isCopy, placeCopy, sharedGeometry } from './copies3d';
import { drawnAsCopy, POOL_FROM, pooled, referenceUses } from '../engine/instances';
import type { RenderItem, SharedMesh } from '../engine/protocol';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;

const at = (x: number, y = 0) => new Float32Array([1, 0, 0, 0, 1, 0, 0, 0, 1, x, y, 0]);
const meshOf = (id: string, parts = 1): SharedMesh => ({
  id,
  box: new Float32Array([0, 0, 0, 1, 1, 1]),
  parts: Array.from({ length: parts }, (_, k) => ({
    name: `p${k}`, color: '#8a8f96', positions: new Float32Array([0, 0, k, 1, 0, k, 0, 1, k]), normals: new Float32Array([0, 0, 1, 0, 0, 1, 0, 0, 1]),
    indices: new Int32Array([0, 1, 2]), edges: new Float32Array([0, 0, k, 1, 0, k]),
  })),
});
const ref = (id: string, mesh: string, x: number, element = false): RenderItem => ({
  nodeId: id, type: 'IfcRailing', storeyId: null, editable: true, color: '#ccc', positions: new Float32Array(0), normals: new Float32Array(0),
  indices: new Int32Array(0), edges: new Float32Array(0), plan: [], snaps: [], diagnostics: [], parts: [],
  instance: { mesh, matrix: at(x), element },
} as unknown as RenderItem);
const renderOf = (...items: RenderItem[]) => new Map(items.map((i) => [i.nodeId, i]));

/** A copy's group as Viewport3D's meshOf builds it: each part's faces and edges from the mesh's geometries (shared), its own materials, placed. */
function copyGroup(item: RenderItem, mesh: SharedMesh): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = item.nodeId;
  for (const p of mesh.parts) {
    const faces = sharedGeometry(p.positions, 'faces', () => {
      const b = new THREE.BufferGeometry();
      b.setAttribute('position', new THREE.BufferAttribute(p.positions, 3));
      b.setAttribute('normal', new THREE.BufferAttribute(p.normals, 3));
      b.setIndex(Array.from(p.indices));
      return b;
    });
    g.add(new THREE.Mesh(faces, new THREE.MeshStandardMaterial({ color: p.color, roughness: 0.85 })));
    const edges = sharedGeometry(p.edges, 'edges', () => { const e = new THREE.BufferGeometry(); e.setAttribute('position', new THREE.BufferAttribute(p.edges, 3)); return e; });
    g.add(new THREE.LineSegments(edges, EDGES));
  }
  placeCopy(g, item.instance!.matrix);
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); });

describe('references too few to pool', () => {
  it('counts each mesh\'s references (not its copies) once per render map; pooled from POOL_FROM, a copy below', () => {
    const lone = ref('a', 'one', 0);
    const many = Array.from({ length: POOL_FROM }, (_, i) => ref(`m${i}`, 'many', i));
    const copies = Array.from({ length: POOL_FROM }, (_, i) => ref(`c${i}`, 'one', i, true));
    const render = renderOf(lone, ...many, ...copies);
    const uses = referenceUses(render);
    expect(uses.get('one')).toBe(1);
    expect(uses.get('many')).toBe(POOL_FROM);
    expect(referenceUses(render)).toBe(uses);
    expect(pooled(lone, render)).toBe(false);
    expect(drawnAsCopy(lone, render)).toBe(true);
    expect(pooled(many[0], render)).toBe(true);
    expect(drawnAsCopy(many[0], render)).toBe(false);
    // A copy (decision 2407) is a copy whatever its mesh's count; an element built in place is neither.
    expect(drawnAsCopy(copies[0], render)).toBe(true);
    expect(pooled(copies[0], render)).toBe(false);
    const own = { nodeId: 'w', parts: [] } as unknown as RenderItem;
    expect(drawnAsCopy(own, render)).toBe(false);
    expect(pooled(own, render)).toBe(false);
  });

  it('the instance layer takes a mesh\'s references once POOL_FROM share it, and lets them go when fewer do', () => {
    const layer = new InstanceLayer(EDGES);
    const meshes = new Map([['m', meshOf('m', 2)]]);
    const items = Array.from({ length: POOL_FROM }, (_, i) => ref(`e${i}`, 'm', i));
    layer.sync(renderOf(...items.slice(0, POOL_FROM - 1)), meshes);
    expect(layer.batches.size).toBe(0);
    expect(layer.sync(renderOf(...items), meshes)).toBe(true);
    expect(layer.count()).toBe(POOL_FROM);
    // One gone: the others (the same items) leave the layer for the merged drawing.
    expect(layer.sync(renderOf(...items.slice(1)), meshes)).toBe(true);
    expect(layer.count()).toBe(0);
    expect(layer.batches.size).toBe(0);
  });

  it('a reference shown as a copy is marked one, its parts its mesh\'s', () => {
    const mesh = meshOf('r', 3);
    const whole = ref('a', 'r', 5);
    const item = copyShown(whole, new Map([['r', mesh]]), 'all')!;
    expect(isCopy(item)).toBe(true);
    expect(whole.instance!.element).toBe(false);
    expect(copyOf(item)!.parts).toBe(mesh.parts);
    expect(copyShown(whole, new Map([['r', mesh]]), 'all')).toBe(item);
  });

  it('merged by material: forty railings, each its own mesh of eight parts, are one draw of faces and one of edges', () => {
    const meshes = Array.from({ length: 40 }, (_, i) => meshOf(`rail${i}`, 8));
    const items = meshes.map((m, i) => ref(`r${i}`, m.id, (i % 10) * 3, false));
    const render = renderOf(...items);
    expect(items.every((i) => drawnAsCopy(i, render))).toBe(true);
    const groups = items.map((it, i) => copyGroup(copyShown(it, new Map([[meshes[i].id, meshes[i]]]), 'all')!, meshes[i]));
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.sync(new Map(groups.map((g) => [g.userData.nodeId as string, { object: g }])));
    layer.tick(1e9);
    expect(layer.stats.merged).toBe(40);
    expect(layer.stats.alone).toBe(0);
    // One draw for every railing's faces and one for their edges, where the instance layer drew 2 × 8 × 40.
    expect(layer.draws()).toBe(2);
    expect(layer.inst.batches.size).toBe(0);
    // One railing lit (a selection's colour): out of the batches, drawn as itself; the others stay merged.
    ((groups[7].children[0] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.set(0xff8800);
    layer.stale();
    layer.begin();
    layer.end();
    expect(layer.records.get('r7')!.in).toBe(false);
    expect(layer.records.get('r8')!.in).toBe(true);
    expect(layer.draws()).toBe(2);
  });
});
