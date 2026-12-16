/** The merged drawing's size classes, distance levels and worker (merged3d.ts with mergedLod.ts and mergeArrays.ts, decision 1207). */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { MergedLayer } from './merged3d';
import { handleMerge, type MergeReply, type MergeRequest } from './mergeArrays';
import type { LodCamera } from './lod';
import type { CameraPose, LodOptions } from './mergedLod';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;
const GREY = new THREE.MeshStandardMaterial({ color: 0xcccccc });

/** An element: a box of the size given, its faces and one edge. */
function element(id: string, x: number, size: number): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  g.add(new THREE.Mesh(new THREE.BoxGeometry(size, 0.2, 1).translate(x + size / 2, 0, 0.5), GREY));
  const e = new THREE.BufferGeometry();
  e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, 0, 0, x + size, 0, 0]), 3));
  g.add(new THREE.LineSegments(e, EDGES));
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
const live = (...objects: THREE.Group[]) => new Map(objects.map((o) => [o.userData.nodeId as string, { object: o }]));
const ON: LodOptions = { quality: 'balanced', edges: true, faces: true, protectFaces: false };
const cam = (z: number): [LodCamera, CameraPose] => [
  { kind: 'perspective', eye: [5, 0, z], fovDeg: 50, heightPx: 900 },
  { eye: [5, 0, z], dir: [0, 0, -1], reach: z, scale: 50, heightPx: 900 },
];

beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); });

describe('size classes', () => {
  it('a window and a wall of one chunk and material go to batches of their own class', () => {
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.sync(live(element('win', 0, 1.2), element('wall', 2, 7), element('facade', 0, 40)));
    layer.tick(1e9);
    const keys = [...layer.batches.keys()];
    expect(keys.filter((k) => k.includes('#z0#'))).toHaveLength(2); // faces and edges
    expect(keys.filter((k) => k.includes('#z1#'))).toHaveLength(2);
    expect(keys.filter((k) => k.includes('#z2#'))).toHaveLength(2);
    const win = [...layer.batches.values()].find((b) => b.key.includes('#z0#') && b.lines)!;
    expect(win.size).toBeCloseTo(1.2);
    expect(win.part.pool.object.geometry.index!.array).toBeInstanceOf(Uint16Array);
  });
});

describe('relevel', () => {
  it('far away leaves out the small elements’ edges, keeps the large ones’, and brings them back near', () => {
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.sync(live(element('win', 0, 1.2), element('facade', 0, 40)));
    layer.tick(1e9);
    const winLines = [...layer.batches.values()].find((b) => b.key.includes('#z0#') && b.lines)!;
    const winFaces = [...layer.batches.values()].find((b) => b.key.includes('#z0#') && !b.lines)!;
    const facadeLines = [...layer.batches.values()].find((b) => b.key.includes('#z2#') && b.lines)!;
    expect(layer.relevel(...cam(200), ON)).toBe(true);
    expect(winLines.part.shown).toBe(false);
    expect(Array.from(layer.indexOf(winLines)).every((i) => i === 0)).toBe(true); // drawn as nothing in its pool
    expect(winFaces.part.shown).toBe(true);
    expect(facadeLines.part.shown).toBe(true);
    expect(facadeLines.part.pool).toBe(winLines.part.pool); // one draw for both classes' edges
    expect(facadeLines.part.pool.object.visible).toBe(true);
    expect(layer.stats.linesHidden).toBe(1);
    expect(layer.relevel(...cam(8), ON)).toBe(true);
    expect(winLines.part.shown).toBe(true);
    expect(Array.from(layer.indexOf(winLines))).toEqual(Array.from(winLines.part.pristine, (v) => v + winLines.part.vStart));
  });

  it('a selected (lit) element is drawn as itself with all its edges, whatever the distance', () => {
    const layer = new MergedLayer(() => undefined, () => clock);
    const scene = new THREE.Scene();
    layer.attach(scene);
    const win = element('win', 0, 1.2), other = element('other', 2, 1.2);
    scene.add(win, other);
    layer.sync(live(win, other));
    layer.tick(1e9);
    win.traverse((c) => { c.userData.lit = true; });
    layer.stale();
    layer.relevel(...cam(2000), ON);
    layer.before();
    // Out of the merged meshes, drawn by itself: its own edges visible.
    expect(win.visible).toBe(true);
    expect(win.children.every((c) => c.visible)).toBe(true);
    expect(other.visible).toBe(false);
    layer.after();
  });
});

describe('the merge in a worker', () => {
  class FakeWorker {
    onmessage: ((e: MessageEvent<MergeReply>) => void) | null = null;
    onerror: (() => void) | null = null;
    jobs: MergeRequest[] = [];
    postMessage(m: MergeRequest): void { this.jobs.push(structuredClone(m)); }
    answer(): void { for (const j of this.jobs.splice(0)) this.onmessage?.({ data: handleMerge(j).reply } as MessageEvent<MergeReply>); }
    terminate(): void { /* gone */ }
  }

  it('sends a chunk, keeps drawing the old batches until the answer, then makes the batches from it', async () => {
    const w = new FakeWorker();
    let drawn = 0;
    const layer = new MergedLayer(() => { drawn++; }, () => clock, () => w as unknown as Worker);
    expect(layer.threaded).toBe(true);
    layer.sync(live(element('a', 0, 1), element('b', 3, 1)));
    layer.tick(1e9);
    expect(w.jobs).toHaveLength(1);
    expect(layer.batches.size).toBe(0);
    w.answer();
    await Promise.resolve(); await Promise.resolve();
    expect(layer.batches.size).toBe(2);
    expect(layer.stats.merged).toBe(2);
    expect(drawn).toBe(1);
  });

  it('lets an answer go when the chunk changed while it was away', async () => {
    const w = new FakeWorker();
    const layer = new MergedLayer(() => undefined, () => clock, () => w as unknown as Worker);
    const a = element('a', 0, 1);
    layer.sync(live(a));
    layer.tick(1e9);
    // Rebuilt before the answer: a new object for 'a'.
    layer.sync(live(element('a', 0, 1)));
    w.answer();
    await Promise.resolve(); await Promise.resolve();
    expect(layer.batches.size).toBe(0);
    layer.tick(1e9);
    w.answer();
    await Promise.resolve(); await Promise.resolve();
    expect(layer.batches.size).toBe(2);
    expect([...layer.records.values()][0].object).not.toBe(a);
  });

  it('sends only the parts’ own bytes, not the buffers they are views of', () => {
    const w = new FakeWorker();
    const layer = new MergedLayer(() => undefined, () => clock, () => w as unknown as Worker);
    const big = new Float32Array(1_000_000);
    const g = new THREE.Group();
    const geo = new THREE.BufferGeometry();
    big.set([0, 0, 0, 1, 0, 0], 500);
    geo.setAttribute('position', new THREE.BufferAttribute(big.subarray(500, 506), 3));
    g.add(new THREE.LineSegments(geo, EDGES));
    g.userData.nodeId = 'v';
    g.updateMatrixWorld(true);
    layer.sync(live(g));
    layer.tick(1e9);
    const sent = w.jobs[0].batches[0].parts[0].position;
    expect(sent.buffer.byteLength).toBe(6 * 4);
  });
});
