/**
 * The chunks' batches drawn together (mergedPools.ts, decision 3593): one draw per material and kind over a pool cell, while an
 * edit still merges its chunk alone, an element still leaves and comes back by its range, the levels still decide per chunk.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { CHUNK_XY, CHUNK_Z, chunkOf, MergedLayer, type ChunkBatch } from './merged3d';
import { MergedPool, POOL_BANDS, POOL_CELLS, poolCell, setPoolWanted, type PartMember } from './mergedPools';
import type { MergedArrays } from './mergeArrays';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;

/** An element as meshOf builds one: a box's faces and its edges (the shared material). */
function element(id: string, x: number, z = 0, color = 0xcccccc, w = 1): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, 1, 1).translate(x, 0, z + 0.5), new THREE.MeshStandardMaterial({ color, roughness: 0.85 }));
  g.add(mesh);
  const e = new THREE.BufferGeometry();
  e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, 0, z, x + 1, 0, z, x, 0, z, x, 1, z]), 3));
  g.add(new THREE.LineSegments(e, EDGES));
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
const layerOf = () => new MergedLayer(() => undefined, () => clock);
const live = (...objects: THREE.Group[]) => new Map(objects.map((o) => [o.userData.nodeId as string, { object: o }]));
const faces = (layer: MergedLayer) => [...layer.batches.values()].filter((b) => !b.lines);
/** A part's index as it should be drawn: its own, moved to its slot; an element out of it drawn as nothing. */
const expected = (b: ChunkBatch) => {
  const out = Array.from(b.part.pristine, (v) => v + b.part.vStart);
  for (const m of b.part.members) if (!m.owner.in) out.fill(0, m.start, m.start + m.count);
  return b.part.shown ? out : out.map(() => 0);
};
/** The triangles a pool draws (not degenerate). */
const drawn = (layer: MergedLayer) => {
  let n = 0;
  for (const p of layer.pools.values()) {
    if (p.lines) continue;
    const a = p.object.geometry.index!.array;
    const end = p.object.geometry.drawRange.count;
    for (let i = 0; i + 2 < Math.min(a.length, end); i += 3) if (a[i] !== a[i + 1] || a[i] !== a[i + 2]) n++;
  }
  return n;
};

beforeEach(() => { vi.useFakeTimers(); clock = 0; setPoolWanted(null); });
afterEach(() => { vi.useRealTimers(); setPoolWanted(null); });

describe('pools', () => {
  it('a pool cell holds several chunks: one draw per material and kind for them, a draw per cell', () => {
    expect(poolCell('0:0:0')).toBe(poolCell(`${POOL_BANDS - 1}:${POOL_CELLS - 1}:0`));
    expect(poolCell('0:0:0')).not.toBe(poolCell(`${POOL_BANDS}:0:0`));
    expect(poolCell('-1:0:0')).not.toBe(poolCell('0:0:0'));
    const layer = layerOf();
    // Four chunks of one pool cell (two bands, two cells in plan), and one a cell further up.
    const els = [element('a', 0), element('b', CHUNK_XY + 1), element('c', 0, CHUNK_Z + 1), element('d', CHUNK_XY + 1, CHUNK_Z + 1), element('up', 0, CHUNK_Z * POOL_BANDS + 1)];
    expect(new Set(els.map(chunkOf)).size).toBe(5);
    layer.sync(live(...els));
    layer.tick(1e9);
    expect(layer.batches.size).toBe(10); // faces and edges per chunk
    expect(layer.pools.size).toBe(4); // faces and edges per pool cell
    expect(layer.draws()).toBe(4);
    expect(layer.stats).toMatchObject({ batches: 4, parts: 10, merged: 5 });
    for (const b of layer.batches.values()) expect(Array.from(layer.indexOf(b))).toEqual(expected(b));
    expect(drawn(layer)).toBe(5 * 12);
  });

  it('off for this browser (lapin.mergePool3d = 0): a pool per chunk, as before', () => {
    setPoolWanted(false);
    const layer = layerOf();
    layer.sync(live(element('a', 0), element('b', CHUNK_XY + 1)));
    layer.tick(1e9);
    expect(layer.pools.size).toBe(4);
    expect(layer.pools.size).toBe(layer.batches.size);
  });

  it('a pool is drawn round its parts: its sphere holds every part (three culls it by that sphere)', () => {
    const layer = layerOf();
    layer.sync(live(element('a', 0), element('b', CHUNK_XY + 30, CHUNK_Z + 3)));
    layer.tick(1e9);
    const pool = faces(layer)[0].part.pool;
    const sphere = pool.object.geometry.boundingSphere!;
    for (const b of faces(layer)) {
      expect(b.part.pool).toBe(pool);
      const c = new THREE.Vector3(b.centre[0], b.centre[1], b.centre[2]);
      expect(sphere.center.distanceTo(c) + b.radius).toBeLessThanOrEqual(sphere.radius + 1e-6);
    }
    // Never picked: the elements are.
    expect(pool.object.raycast(new THREE.Raycaster(), [])).toBeUndefined();
    expect([...layer.objects()]).toContain(pool.object);
  });
});

describe('an edit', () => {
  it('merges its chunk alone again, in the slot it had: the other chunks and the pool\'s buffers untouched', () => {
    const layer = layerOf();
    const a = element('a', 0), b = element('b', 2), far = element('far', CHUNK_XY + 1);
    layer.sync(live(a, b, far));
    layer.tick(1e9);
    const pool = faces(layer)[0].part.pool;
    const farPart = faces(layer).find((x) => x.chunk === chunkOf(far))!.part;
    const near = faces(layer).find((x) => x.chunk === chunkOf(a))!;
    const geometry = pool.object.geometry;
    const grown = pool.grown;
    pool.object.geometry.index!.clearUpdateRanges();
    // 'b' rebuilt a little to the side (a new object): its chunk merged again.
    const b2 = element('b', 2.05);
    layer.sync(live(a, b2, far));
    layer.tick(1e9);
    const again = faces(layer).find((x) => x.chunk === chunkOf(a))!;
    expect(again).not.toBe(near);
    expect(again.part.vStart).toBe(near.part.vStart); // in place
    expect(again.part.iStart).toBe(near.part.iStart);
    expect(near.part.alive).toBe(false);
    expect(faces(layer).find((x) => x.chunk === chunkOf(far))!.part).toBe(farPart);
    expect(pool.object.geometry).toBe(geometry);
    expect(pool.grown).toBe(grown);
    // Only the chunk's slot uploaded.
    const ranges = pool.object.geometry.index!.updateRanges;
    expect(ranges.length).toBeGreaterThan(0);
    for (const r of ranges) expect(r.start >= again.part.iStart && r.start + r.count <= again.part.iStart + again.part.iCap).toBe(true);
    const pos = pool.object.geometry.getAttribute('position').array as Float32Array;
    expect(Math.max(...Array.from(pos.subarray(again.part.vStart * 3, (again.part.vStart + again.part.vCount) * 3)).filter((_, i) => i % 3 === 0))).toBeCloseTo(2.55, 5);
    for (const x of layer.batches.values()) expect(Array.from(layer.indexOf(x))).toEqual(expected(x));
    expect(drawn(layer)).toBe(36);
  });

  it('a chunk that outgrows its slot goes after the others; a full pool grows once, its parts written again where they now are', () => {
    const layer = layerOf();
    const els = Array.from({ length: 6 }, (_, i) => element(`e${i}`, i * 2));
    layer.sync(live(...els, element('far', CHUNK_XY + 1)));
    layer.tick(1e9);
    const pool = faces(layer)[0].part.pool;
    const grown = pool.grown;
    // Many more elements in the first chunk: it no longer fits its slot.
    const more = Array.from({ length: 40 }, (_, i) => element(`m${i}`, (i % 20) * 2, 0.1 * Math.floor(i / 20)));
    layer.sync(live(...els, ...more, element('far', CHUNK_XY + 1)));
    layer.tick(1e9);
    expect(pool.grown).toBeGreaterThan(grown);
    expect(faces(layer).every((b) => b.part.pool === pool && b.part.alive)).toBe(true);
    for (const b of layer.batches.values()) expect(Array.from(layer.indexOf(b))).toEqual(expected(b));
    expect(drawn(layer)).toBe(47 * 12);
  });

  it('a chunk emptied lets its parts go; a pool left with none is let go', () => {
    const layer = layerOf();
    const a = element('a', 0), far = element('far', 0, CHUNK_Z * POOL_BANDS + 1);
    layer.sync(live(a, far));
    layer.tick(1e9);
    expect(layer.pools.size).toBe(4);
    layer.sync(live(a));
    layer.tick(1e9);
    expect(layer.pools.size).toBe(2);
    expect(layer.batches.size).toBe(2);
    expect(layer.group.children.filter((c) => c.userData.pool)).toHaveLength(2);
  });
});

describe('an element out of the batches, and the levels', () => {
  it('hidden or lit: its range drawn as nothing in the pool, given back as it was', () => {
    const layer = layerOf();
    const els = [element('a', 0), element('b', 2), element('c', CHUNK_XY + 1)];
    layer.sync(live(...els));
    layer.tick(1e9);
    els[1].visible = false;
    layer.stale();
    layer.check();
    expect(layer.records.get('b')!.in).toBe(false);
    expect(drawn(layer)).toBe(24);
    for (const b of layer.batches.values()) expect(Array.from(layer.indexOf(b))).toEqual(expected(b));
    els[1].visible = true;
    layer.check();
    expect(layer.records.get('b')!.in).toBe(true);
    expect(drawn(layer)).toBe(36);
  });

  it('a part the levels leave out draws nothing and comes back with its element that is out still out; a pool with nothing shown is not drawn', () => {
    const layer = layerOf();
    const els = [element('a', 0), element('b', 2)];
    layer.sync(live(...els));
    layer.tick(1e9);
    const part = faces(layer)[0].part;
    part.pool.show(part, false);
    expect(drawn(layer)).toBe(0);
    expect(part.pool.object.visible).toBe(false);
    // Leaving while the part is out changes nothing drawn; shown again, it stays out.
    els[0].visible = false;
    layer.stale();
    layer.check();
    expect(drawn(layer)).toBe(0);
    part.pool.show(part, true);
    expect(part.pool.object.visible).toBe(true);
    expect(drawn(layer)).toBe(12);
    expect(Array.from(layer.indexOf(faces(layer)[0]))).toEqual(expected(faces(layer)[0]));
    els[0].visible = true;
    layer.check();
    expect(drawn(layer)).toBe(24);
  });

  it('a capture leaves out the pools of lines and of skipped elements, as it left out their batches', () => {
    const scene = new THREE.Scene();
    const layer = layerOf();
    layer.captureSkip = (id) => id === 'room';
    layer.attach(scene);
    const wall = element('wall', 0), room = element('room', 2, 0, 0x00ff00);
    scene.add(wall, room);
    layer.sync(live(wall, room));
    layer.tick(1e9);
    const release = layer.hold();
    layer.before();
    for (const p of layer.pools.values()) expect(p.object.visible).toBe(!p.lines && !p.skip);
    layer.after();
    release();
    for (const p of layer.pools.values()) expect(p.object.visible).toBe(true);
  });
});

/** A chunk's arrays for the pool alone: `boxes` boxes of 24 corners, each corner's x its part's tag (a wrong offset shows). */
function arrays(tag: number, boxes: number): MergedArrays {
  const n = boxes * 24, ni = boxes * 36;
  const position = new Float32Array(n * 3), normal = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) position[i * 3] = tag;
  const index = n <= 65536 ? new Uint16Array(ni) : new Uint32Array(ni);
  for (let b = 0; b < boxes; b++) for (let k = 0; k < 36; k++) index[b * 36 + k] = b * 24 + ((k * 7) % 24);
  const ranges = new Uint32Array(boxes * 2);
  for (let b = 0; b < boxes; b++) { ranges[b * 2] = b * 36; ranges[b * 2 + 1] = 36; }
  return { position, normal, uv: null, index, ranges, box: new Float64Array([0, 0, 0, 1, 1, 1]), sphere: new Float64Array([0.5, 0.5, 0.5, 1]) };
}

/** A seeded random (the same runs every time). */
const random = (seed: number) => () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };

describe('a pool through many edits (seeded)', () => {
  it('each slot starts on a whole triangle, each drawn index points into its own part, nothing else is drawn', () => {
    const pool = new MergedPool('k', new THREE.MeshBasicMaterial(), { lines: false, uv: false, sil: false }, { castShadow: false, receiveShadow: false, renderOrder: 0 }, true, false);
    const parts = new Map<number, ReturnType<MergedPool['place']>>();
    const rnd = random(7);
    for (let step = 0; step < 300; step++) {
      const tag = 1 + Math.floor(rnd() * 12);
      if (rnd() < 0.15 && parts.has(tag)) { pool.free(parts.get(tag)!); parts.delete(tag); continue; }
      const boxes = 1 + Math.floor(rnd() * (rnd() < 0.1 ? 900 : 60));
      const members: PartMember[] = Array.from({ length: boxes }, (_, b) => ({ start: b * 36, count: 36, owner: { in: rnd() > 0.1 } }));
      parts.set(tag, pool.place(arrays(tag, boxes), parts.get(tag) ?? null, rnd() > 0.1, members));
      const g = pool.object.geometry;
      const idx = g.index!.array, pos = g.getAttribute('position').array, end = g.drawRange.count;
      const inPart = new Uint8Array(end);
      for (const [t, p] of parts) {
        if (!p.alive || p.iStart % 6 !== 0) throw new Error(`step ${step}: part ${t} at ${p.iStart}, alive ${p.alive}`);
        inPart.fill(1, p.iStart, Math.min(end, p.iStart + p.iCount));
        for (let i = 0; i < p.iCount; i++) {
          const v = idx[p.iStart + i];
          if (v !== 0 && (v < p.vStart || v >= p.vStart + p.vCount || pos[v * 3] !== t)) throw new Error(`step ${step}: part ${t} entry ${i} = ${v}`);
        }
      }
      for (let i = 0; i < end; i++) if (!inPart[i] && idx[i] !== 0) throw new Error(`step ${step}: ${idx[i]} drawn at ${i}, in no part`);
    }
    expect(pool.grown).toBeGreaterThan(1);
  });
});

const MATS = [0xcccccc, 0xff0000, 0x00ff00].map((c) => new THREE.MeshStandardMaterial({ color: c }));
/** An element of a box or a ball (many triangles: slots of uneven lengths), indexed or not. */
function solid(id: string, x: number, y: number, z: number, w: number, mat: number, kind: number): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  let geo: THREE.BufferGeometry = kind === 2 ? new THREE.SphereGeometry(w, 5 + (id.length * 7) % 30, 4 + (id.length * 3) % 20) : new THREE.BoxGeometry(w, 1, 1);
  if (kind === 1) geo = geo.toNonIndexed();
  const mesh = new THREE.Mesh(geo, MATS[mat].clone());
  mesh.position.set(x, y, z + 0.5);
  g.add(mesh);
  g.updateMatrixWorld(true);
  return g;
}
const corner = (x: number, y: number, z: number) => `${Math.fround(x)},${Math.fround(y)},${Math.fround(z)}`;
/** The elements' triangles in the world, as the GPU reads a draw: three entries at a time from its start. */
function elementTriangles(objects: Iterable<THREE.Object3D>): string[] {
  const out: string[] = [];
  const v = new THREE.Vector3();
  for (const o of objects) o.traverse((c) => {
    const m = c as THREE.Mesh;
    if (!m.isMesh) return;
    const pos = m.geometry.getAttribute('position') as THREE.BufferAttribute, idx = m.geometry.index;
    const n = idx ? idx.count : pos.count;
    for (let i = 0; i < n; i += 3) {
      const t: string[] = [];
      for (let k = 0; k < 3; k++) { v.fromBufferAttribute(pos, idx ? idx.getX(i + k) : i + k).applyMatrix4(m.matrixWorld); t.push(corner(v.x, v.y, v.z)); }
      if (t[0] !== t[1] && t[1] !== t[2] && t[0] !== t[2]) out.push(t.sort().join('|'));
    }
  });
  return out.sort();
}
function poolTriangles(layer: MergedLayer): string[] {
  const out: string[] = [];
  for (const p of layer.pools.values()) {
    if (p.lines || !p.object.visible) continue;
    const g = p.object.geometry, pos = g.getAttribute('position').array, idx = g.index!.array, end = g.drawRange.count;
    for (let i = 0; i + 2 < end; i += 3) {
      const t = [idx[i], idx[i + 1], idx[i + 2]].map((j) => corner(pos[j * 3], pos[j * 3 + 1], pos[j * 3 + 2]));
      if (t[0] !== t[1] && t[1] !== t[2] && t[0] !== t[2]) out.push(t.sort().join('|'));
    }
  }
  return out.sort();
}

describe('the pools against the elements (seeded)', () => {
  // 30 s, not vitest's 5: both sides' triangles are written as text after every edit, which a loaded CI runner does not always finish in 5.
  it('draw exactly the triangles of the elements in the batches, read three at a time from each draw\'s start, through rebuilds, deletions and hides', () => {
    const layer = layerOf();
    const rnd = random(11);
    const els = new Map<string, THREE.Group>();
    const make = (id: string) => solid(id, Math.floor(rnd() * 4) * 30 + rnd() * 5, rnd() * 60, Math.floor(rnd() * 10) * 3, 0.5 + rnd() * 2, Math.floor(rnd() * 3), Math.floor(rnd() * 3));
    for (let i = 0; i < 60; i++) els.set(`e${i}`, make(`e${i}`));
    const live2 = () => new Map([...els].map(([id, o]) => [id, { object: o }]));
    layer.sync(live2());
    layer.tick(1e9);
    for (let step = 0; step < 80; step++) {
      const r = rnd();
      const id = `e${Math.floor(rnd() * 80)}`;
      if (r < 0.5) els.set(id, make(id));
      else if (r < 0.6) els.delete(id);
      else if (els.has(id)) els.get(id)!.visible = !els.get(id)!.visible;
      layer.sync(live2());
      for (let k = 0; k < 2; k++) { clock += 2000; layer.stale(); layer.check(); layer.tick(1e9); }
      const want = elementTriangles([...layer.records.values()].filter((x) => x.in).map((x) => x.object));
      const got = poolTriangles(layer);
      const i = got.findIndex((t, k) => t !== want[k]);
      if (got.length !== want.length || i >= 0) throw new Error(`step ${step}: the pools draw ${got.length} triangles, the elements in them have ${want.length}; first apart: ${got[i]} / ${want[i]}`);
    }
    expect(layer.pools.size).toBeGreaterThan(0);
  }, 30_000);
});
