/** Copies of a shared mesh drawn as instances in the merged drawing (mergedInstances.ts, copies3d.ts; decision 2407). */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { MergedLayer, SETTLE_MS } from './merged3d';
import { INSTANCE_FROM, setInstanceWanted } from './mergedInstances';
import { placeCopy, sharedGeometry } from './copies3d';
import { SILHOUETTES } from './silhouettes';
import type { LodCamera } from './lod';
import type { CameraPose, LodOptions } from './mergedLod';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;
const POSITIONS = new Float32Array(new THREE.BoxGeometry(1, 1, 1).toNonIndexed().getAttribute('position').array);

/** A copy as meshOf builds one: the mesh's geometry (shared), its own material, its group placed by the matrix. */
function copy(id: string, x: number, turn = 0, color = 0xcccccc): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  const faces = sharedGeometry(POSITIONS, 'faces', () => { const b = new THREE.BoxGeometry(1, 1, 1); b.deleteAttribute('uv'); return b; });
  g.add(new THREE.Mesh(faces, new THREE.MeshStandardMaterial({ color, roughness: 0.85 })));
  const edges = sharedGeometry(POSITIONS, 'edges', () => { const e = new THREE.BufferGeometry(); e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0]), 3)); return e; });
  g.add(new THREE.LineSegments(edges, EDGES));
  const c = Math.cos(turn), s = Math.sin(turn);
  placeCopy(g, [c, s, 0, -s, c, 0, 0, 0, 1, x, 0, 0]);
  g.updateMatrixWorld(true);
  return g;
}

/** An element built in place (its own geometry). */
function own(id: string, x: number): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  g.add(new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1).deleteAttribute('uv').translate(x, 0, 0), new THREE.MeshStandardMaterial({ color: 0xcccccc, roughness: 0.85 })));
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
const layerOf = () => new MergedLayer(() => undefined, () => clock);
const live = (...objects: THREE.Group[]) => new Map(objects.map((o) => [o.userData.nodeId as string, { object: o }]));
/** The instances the batches draw now (taken, in, shown), and what their instanced draws hold once a frame packed them. */
const drawn = (layer: MergedLayer) => {
  layer.inst.frame();
  let packed = 0;
  for (const m of layer.inst.objects()) if (m.visible) packed += m.count;
  expect(packed).toBe(layer.inst.shown());
  return packed;
};
/** The batches' groups (kept while their instances come and go). */
const groups = (layer: MergedLayer) => [...layer.inst.batches.values()].map((b) => b.object);

beforeEach(() => { vi.useFakeTimers(); clock = 0; setInstanceWanted(null); });
afterEach(() => { vi.useRealTimers(); setInstanceWanted(null); });

describe('copies as instances', () => {
  it('from INSTANCE_FROM copies: one batch per material over the whole view, an instance per copy, none in the chunks', () => {
    const layer = layerOf();
    // Copies far apart (different chunks), turned: one batch for their faces, one for their edges.
    const els = Array.from({ length: INSTANCE_FROM + 2 }, (_, i) => copy(`c${i}`, i * 60, i * 0.4));
    layer.sync(live(...els, own('w', 1)));
    layer.tick(1e9);
    expect(layer.inst.batches.size).toBe(2);
    expect(drawn(layer)).toBe(2 * els.length);
    for (const e of els) expect(layer.records.get(e.userData.nodeId)!.inst.length).toBe(2);
    // The element built in place merges in its chunk as before.
    expect(layer.records.get('w')!.placed.length).toBe(1);
    expect(layer.stats.instanced).toBe(els.length);
    // Each instance where its copy stands: its matrix the copy's world matrix.
    const b = [...layer.inst.batches.values()].find((x) => !x.lines)!;
    const m = new THREE.Matrix4();
    const p = layer.records.get('c3')!.inst.find((x) => x.batch === b)!;
    layer.inst.matrixAt(p, m);
    // (Kept as 32-bit floats, as the graphics chip reads them.)
    m.elements.forEach((v, i) => expect(v).toBeCloseTo(els[3].children[0].matrixWorld.elements[i], 5));
    // The batch's geometry once: one shape, one instanced draw of the copies' own geometry (not a copy of it).
    expect(b.shapes.size).toBe(1);
    drawn(layer);
    const mesh = [...b.shapes.values()][0].mesh!;
    expect(mesh.isInstancedMesh).toBe(true);
    expect(mesh.geometry).toBe((els[0].children[0] as THREE.Mesh).geometry);
    expect(mesh.count).toBe(els.length);
  });

  it('a copy whose edges the seams trimmed (decision 2431): its faces still instanced, its own edges merged in its chunk', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM + 1 }, (_, i) => copy(`c${i}`, i * 60));
    // The last copy's edges its own (copies3d.ts copyOf: RenderInstance.edges), not the mesh's.
    const trimmed = els[els.length - 1];
    const line = trimmed.children.find((c) => (c as THREE.LineSegments).isLineSegments) as THREE.LineSegments;
    const ownEdges = new THREE.BufferGeometry();
    ownEdges.setAttribute('position', new THREE.BufferAttribute(new Float32Array([0, 0, 0, 1, 0, 0]), 3));
    line.geometry = ownEdges;
    layer.sync(live(...els));
    layer.tick(1e9);
    const r = layer.records.get(trimmed.userData.nodeId)!;
    expect(r.inst.length).toBe(1);
    expect(r.placed.length).toBe(1);
    expect(drawn(layer)).toBe(2 * els.length - 1);
    expect(layer.stats.instanced).toBe(els.length);
    expect(layer.stats.copies).toBe(els.length);
    expect(layer.stats.copiesFew).toBe(0);
  });

  it('under INSTANCE_FROM copies, or with instancing off: merged per chunk as any element', () => {
    const few = layerOf();
    few.sync(live(...Array.from({ length: INSTANCE_FROM - 1 }, (_, i) => copy(`c${i}`, i * 2))));
    few.tick(1e9);
    expect(few.inst.batches.size).toBe(0);
    expect(few.batches.size).toBeGreaterThan(0);
    // Counted as copies too few to instance (Help → About's 3D line).
    expect(few.stats.copies).toBe(INSTANCE_FROM - 1);
    expect(few.stats.copiesFew).toBe(INSTANCE_FROM - 1);
    setInstanceWanted(false);
    const off = layerOf();
    off.sync(live(...Array.from({ length: INSTANCE_FROM + 1 }, (_, i) => copy(`c${i}`, i * 2))));
    off.tick(1e9);
    expect(off.inst.batches.size).toBe(0);
  });

  it('a copy lit or moved leaves its instances at once; moved and settled, only its own come back, the batches kept', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM + 1 }, (_, i) => copy(`c${i}`, i * 2));
    layer.sync(live(...els));
    layer.tick(1e9);
    const objects = groups(layer);
    const others = els.slice(1).map((e) => layer.records.get(e.userData.nodeId)!.inst.map((p) => p.id));
    // Lit (the selection): drawn as itself, its instances hidden; unlit, back.
    els[0].children[0].userData.lit = true;
    (els[0].children[0] as THREE.Mesh<THREE.BufferGeometry, THREE.MeshStandardMaterial>).material.emissive.setHex(0xff0000);
    layer.check();
    expect(layer.records.get('c0')!.in).toBe(false);
    expect(drawn(layer)).toBe(2 * (els.length - 1));
    els[0].children[0].userData.lit = false;
    (els[0].children[0] as THREE.Mesh<THREE.BufferGeometry, THREE.MeshStandardMaterial>).material.emissive.setHex(0);
    layer.check();
    expect(layer.records.get('c0')!.in).toBe(true);
    expect(drawn(layer)).toBe(2 * els.length);
    // Carried (Move3D): out at once; settled where it is, its chunk merged again, its instances where it stands now.
    els[0].position.x += 0.5;
    els[0].updateMatrixWorld(true);
    layer.check();
    expect(drawn(layer)).toBe(2 * (els.length - 1));
    clock += SETTLE_MS + 1;
    layer.check();
    layer.tick(1e9);
    expect(layer.records.get('c0')!.in).toBe(true);
    expect(drawn(layer)).toBe(2 * els.length);
    // The same batches, and the other copies' instances untouched.
    expect(groups(layer)).toEqual(objects);
    expect(els.slice(1).map((e) => layer.records.get(e.userData.nodeId)!.inst.map((p) => p.id))).toEqual(others);
    const b = [...layer.inst.batches.values()].find((x) => !x.lines)!;
    const m = new THREE.Matrix4();
    layer.inst.matrixAt(layer.records.get('c0')!.inst.find((x) => x.batch === b)!, m);
    expect(new THREE.Vector3().setFromMatrixPosition(m).x).toBeCloseTo(0.5, 6);
  });

  it('a copy deleted takes its instances; the last one takes the batch', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM }, (_, i) => copy(`c${i}`, i * 2));
    layer.sync(live(...els));
    layer.tick(1e9);
    layer.sync(live(...els.slice(1)));
    expect(drawn(layer)).toBe(2 * (els.length - 1));
    layer.sync(live());
    expect(layer.inst.batches.size).toBe(0);
  });

  it('drawn into the frame: the copies hidden, the batches shown; the scene as it was after', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM }, (_, i) => copy(`c${i}`, i * 2));
    layer.sync(live(...els));
    layer.tick(1e9);
    layer.before();
    expect(els.every((e) => !e.visible)).toBe(true);
    expect(layer.group.visible).toBe(true);
    layer.after();
    expect(els.every((e) => e.visible)).toBe(true);
    // Each batch one instanced draw per shape (one shape each here).
    expect(layer.draws()).toBe(2);
  });
});

describe('one instanced draw per shape (decision 3590)', () => {
  const faceMesh = (layer: MergedLayer) => { drawn(layer); return [...[...layer.inst.batches.values()].find((b) => !b.lines)!.shapes.values()][0].mesh!; };
  const lineMesh = (layer: MergedLayer) => { drawn(layer); return [...[...layer.inst.batches.values()].find((b) => b.lines)!.shapes.values()][0].mesh!; };

  it('a copy hidden (hide, isolate, a filter) leaves the instanced draw, which holds only the copies shown and is bounded by them', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM + 2 }, (_, i) => copy(`c${i}`, i * 10));
    layer.sync(live(...els));
    layer.tick(1e9);
    const mesh = faceMesh(layer);
    expect(mesh.count).toBe(els.length);
    const far = mesh.boundingSphere!.clone();
    // The farthest copy hidden: drawn by nobody (its element hidden, its instance out of the draw), the draw's sphere smaller.
    const last = els[els.length - 1];
    last.visible = false;
    layer.before();
    layer.after();
    expect(layer.records.get(last.userData.nodeId)!.in).toBe(false);
    expect(drawn(layer)).toBe(2 * (els.length - 1));
    expect(mesh.count).toBe(els.length - 1);
    expect(mesh.boundingSphere!.radius).toBeLessThan(far.radius - 4);
    // The others' matrices packed one after the other: the first slots still the first copies.
    const m = new THREE.Matrix4().fromArray(mesh.instanceMatrix.array as Float32Array, 16);
    expect(new THREE.Vector3().setFromMatrixPosition(m).x).toBeCloseTo(10, 5);
    // Shown again: back in the draw once settled.
    last.visible = true;
    layer.check();
    clock += SETTLE_MS + 1;
    layer.check();
    layer.tick(1e9);
    expect(drawn(layer)).toBe(2 * els.length);
    expect(mesh.count).toBe(els.length);
  });

  it('far away a copy’s lines leave their draw (its faces stay); near again they come back', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM + 1 }, (_, i) => copy(`c${i}`, i * 2));
    layer.sync(live(...els));
    layer.tick(1e9);
    const ON: LodOptions = { quality: 'balanced', edges: true, faces: true, protectFaces: false };
    const at = (z: number): [LodCamera, CameraPose] => [
      { kind: 'perspective', eye: [5, 0, z], fovDeg: 50, heightPx: 900 },
      { eye: [5, 0, z], dir: [0, 0, -1], reach: z, scale: 50, heightPx: 900 },
    ];
    expect(lineMesh(layer).count).toBe(els.length);
    layer.relevel(...at(2000), ON);
    expect(layer.stats.linesHidden).toBe(els.length);
    expect(faceMesh(layer).count).toBe(els.length);
    expect(lineMesh(layer).visible).toBe(false);
    layer.relevel(...at(6), ON);
    expect(layer.stats.linesHidden).toBe(0);
    expect(lineMesh(layer).visible).toBe(true);
    expect(lineMesh(layer).count).toBe(els.length);
  });

  it('never picked: a ray through the scene meets the copy itself, not its instanced draw', () => {
    const layer = layerOf();
    const scene = new THREE.Scene();
    const els = Array.from({ length: INSTANCE_FROM }, (_, i) => copy(`c${i}`, i * 3));
    for (const e of els) scene.add(e);
    layer.attach(scene);
    layer.sync(live(...els));
    layer.tick(1e9);
    drawn(layer);
    scene.updateMatrixWorld(true);
    const rc = new THREE.Raycaster(new THREE.Vector3(3, 0, 10), new THREE.Vector3(0, 0, -1));
    // While a frame is drawn (the batches shown, the copies hidden) the instanced draws give nothing.
    layer.before();
    expect(rc.intersectObject(layer.group, true)).toHaveLength(0);
    layer.after();
    const hit = rc.intersectObjects(els, true)[0];
    expect(hit.object.parent?.userData.nodeId).toBe('c1');
    expect(hit.instanceId).toBeUndefined();
  });

  it('cut by the view’s planes as the copies are: the faces and lines by three’s own instancing, the silhouettes by the instance matrix', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM }, (_, i) => copy(`c${i}`, i * 3));
    layer.sync(live(...els));
    layer.tick(1e9);
    // The view's planes are the renderer's (Viewport3D: renderer.clippingPlanes), and three cuts each vertex where the model
    // view placed it, the instance matrix included: an instanced draw (three's own materials) needs nothing of its own.
    expect(faceMesh(layer).isInstancedMesh).toBe(true);
    expect((lineMesh(layer) as unknown as { isInstancedMesh: boolean }).isInstancedMesh).toBe(true);
    // The silhouettes' own shader places its segment's other end and both normals by the instance matrix (no batching left).
    expect(SILHOUETTES.vertexShader).toContain('#ifdef USE_INSTANCING');
    expect(SILHOUETTES.vertexShader).toContain('instanceMatrix * vec4(other, 1.0)');
    expect(SILHOUETTES.vertexShader).not.toContain('getBatchingMatrix');
    expect(SILHOUETTES.clipping).toBe(true);
  });

  it('faces cast and take the sun’s shadows as the copies’ do; lines cast none; one group for every draw', () => {
    const layer = layerOf();
    const els = Array.from({ length: INSTANCE_FROM }, (_, i) => copy(`c${i}`, i * 3));
    for (const e of els) { e.children[0].castShadow = true; e.children[0].receiveShadow = true; }
    layer.sync(live(...els));
    layer.tick(1e9);
    expect(faceMesh(layer).castShadow).toBe(true);
    expect(faceMesh(layer).receiveShadow).toBe(true);
    expect(lineMesh(layer).castShadow).toBe(false);
    expect((lineMesh(layer) as unknown as THREE.LineSegments).isLineSegments).toBe(true);
    for (const m of layer.inst.objects()) expect(m.parent?.parent).toBe(layer.inst.root);
  });

  it('grows past its first room: the draw made again larger, every copy in it, the old one let go', () => {
    const layer = layerOf();
    const els = Array.from({ length: 40 }, (_, i) => copy(`c${i}`, i * 2));
    layer.sync(live(...els.slice(0, 8)));
    layer.tick(1e9);
    const first = faceMesh(layer);
    let disposed = false;
    first.addEventListener('dispose', () => { disposed = true; });
    layer.sync(live(...els));
    layer.tick(1e9);
    const grown = faceMesh(layer);
    expect(grown).not.toBe(first);
    expect(disposed).toBe(true);
    expect(grown.count).toBe(40);
    expect(grown.instanceMatrix.updateRanges).toEqual([{ start: 0, count: 40 * 16 }]);
  });
});
