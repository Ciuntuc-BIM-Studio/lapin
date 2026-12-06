/** The 3D view's merged drawing (merged3d.ts, decision 1206): batches by material and chunk, kept in step with the elements. */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { buildBatch, chunkOf, materialKey, mergeable, MergedLayer, SETTLE_MS, stateOf } from './merged3d';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;

/** An element as meshOf builds one: a box's faces in its colour and its edges in the shared material. */
function element(id: string, x: number, z = 0, color = 0xcccccc): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  const box = new THREE.BoxGeometry(1, 1, 1).translate(x, 0, z + 0.5);
  const mesh = new THREE.Mesh(box, new THREE.MeshStandardMaterial({ color, roughness: 0.85, polygonOffset: true }));
  mesh.userData.nodeId = id;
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
/** The triangles a batch draws (not degenerate). */
const drawnTriangles = (layer: MergedLayer, kind: 'M' | 'L') => {
  let n = 0;
  for (const b of layer.batches.values()) {
    if (!b.key.includes(kind === 'M' ? '#M' : '#L#')) continue;
    const a = b.object.geometry.index!.array as Uint32Array;
    const step = kind === 'M' ? 3 : 2;
    for (let i = 0; i + step - 1 < a.length; i += step) if (step === 3 ? a[i] !== a[i + 1] || a[i] !== a[i + 2] : a[i] !== a[i + 1]) n++;
  }
  return n;
};

beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); });

describe('materialKey', () => {
  it('two materials made alike have one key; a colour, an opacity or a texture apart do not', () => {
    const a = new THREE.MeshStandardMaterial({ color: 0xff0000, roughness: 0.5 });
    const b = new THREE.MeshStandardMaterial({ color: 0xff0000, roughness: 0.5 });
    b.needsUpdate = true; // its version moved: the same look
    expect(materialKey(a)).toBe(materialKey(b));
    expect(materialKey(new THREE.MeshStandardMaterial({ color: 0x00ff00, roughness: 0.5 }))).not.toBe(materialKey(a));
    expect(materialKey(new THREE.MeshStandardMaterial({ color: 0xff0000, roughness: 0.5, transparent: true, opacity: 0.4 }))).not.toBe(materialKey(a));
    expect(materialKey(new THREE.MeshStandardMaterial({ color: 0xff0000, roughness: 0.5, map: new THREE.Texture() }))).not.toBe(materialKey(a));
    // A shared material is itself.
    expect(materialKey(EDGES)).toMatch(/^S\d+$/);
  });
});

describe('mergeable', () => {
  it('an element of plain meshes and lines: all its drawn objects; lit or with a hook of its own: none', () => {
    const e = element('a', 0);
    expect(mergeable(e)?.length).toBe(2);
    const lit = element('b', 0); lit.children[0].userData.lit = true;
    expect(mergeable(lit)).toBeNull();
    const hooked = element('d', 0); hooked.children[0].onBeforeRender = () => undefined;
    expect(mergeable(hooked)).toBeNull();
    const hidden = element('e', 0); hidden.visible = false;
    expect(mergeable(hidden)).toBeNull();
    // A hidden child (the faces in wireframe) is not drawn: only the edges.
    const wire = element('f', 0); wire.children[0].visible = false;
    expect(mergeable(wire)?.length).toBe(1);
    // What is picked but never drawn (an unseen material) is left out.
    const unseen = element('g', 0); (unseen.children[0] as THREE.Mesh).material = new THREE.MeshBasicMaterial({ visible: false });
    expect(mergeable(unseen)?.length).toBe(1);
  });
});

describe('levels of detail', () => {
  /** An element whose part has two levels (meshOf): the finest and a coarser copy, the camera showing one. */
  function levelled(triangles = 12) {
    const g = new THREE.Group();
    const fine = new THREE.Group(), coarse = new THREE.Group();
    fine.userData.lodLevel = coarse.userData.lodLevel = true;
    const geo = triangles > 12 ? new THREE.SphereGeometry(1, 200, 200) : new THREE.BoxGeometry(1, 1, 1);
    fine.add(new THREE.Mesh(geo, new THREE.MeshStandardMaterial()));
    coarse.add(new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshStandardMaterial()));
    g.add(fine, coarse);
    g.userData.lods = [{ levels: [fine, coarse] }];
    g.updateMatrixWorld(true);
    return { g, fine, coarse };
  }
  it('merges the finest level whichever the camera shows, and the switch is no change of state', () => {
    const { g, fine, coarse } = levelled();
    const s0 = stateOf(g).slice();
    expect(mergeable(g)).toEqual([fine.children[0]]);
    fine.visible = false; coarse.visible = true;
    expect(mergeable(g)).toEqual([fine.children[0]]);
    expect(stateOf(g)).toEqual(s0);
  });
  it('a heavy element with levels draws as itself (its coarser copies serve it better)', () => {
    expect(mergeable(levelled(80_000).g)).toBeNull();
  });
});

describe('buildBatch', () => {
  it('copies each object in world coordinates, its index offset, and keeps the index as built', () => {
    const a = element('a', 0), b = element('b', 0);
    b.position.set(10, 0, 0);
    b.updateMatrixWorld(true);
    const { batch, ranges } = buildBatch('k', '0:0:0', [a.children[0] as THREE.Mesh, b.children[0] as THREE.Mesh]);
    const pos = batch.object.geometry.getAttribute('position');
    expect(pos.count).toBe(48);
    expect(ranges).toEqual([{ start: 0, count: 36 }, { start: 36, count: 36 }]);
    // The second box moved 10 m by its group.
    const box = new THREE.Box3().setFromBufferAttribute(pos as THREE.BufferAttribute);
    expect(box.max.x).toBeCloseTo(10.5);
    expect((batch.object.geometry.index!.array as Uint32Array)[36]).toBeGreaterThanOrEqual(24);
    expect(batch.pristine).toEqual(batch.object.geometry.index!.array);
    expect(batch.object.raycast(new THREE.Raycaster(), [])).toBeUndefined();
  });
});

describe('MergedLayer', () => {
  it('merges by material and chunk: one draw for each colour and one for all the edges, the elements hidden only while drawn', () => {
    const layer = layerOf();
    const scene = new THREE.Scene();
    layer.attach(scene);
    const els = [element('a', 0), element('b', 2), element('c', 4, 0, 0xff0000)];
    for (const e of els) scene.add(e);
    layer.sync(live(...els));
    layer.tick(1e9);
    expect(layer.stats).toMatchObject({ merged: 3, alone: 0 });
    expect(layer.batches.size).toBe(3);
    expect(drawnTriangles(layer, 'M')).toBe(36);
    expect(drawnTriangles(layer, 'L')).toBe(6);
    // The edges' batch draws with the shared material itself.
    expect([...layer.batches.values()].find((b) => b.key.includes('#L#'))!.object.material).toBe(EDGES);
    expect(layer.group.visible).toBe(false);
    layer.before();
    expect(els.every((e) => !e.visible)).toBe(true);
    expect(layer.group.visible).toBe(true);
    layer.after();
    expect(els.every((e) => e.visible)).toBe(true);
    expect(layer.group.visible).toBe(false);
  });

  it('an element lit leaves its batches at once and returns as it was when its light goes', () => {
    const layer = layerOf();
    const els = [element('a', 0), element('b', 2)];
    layer.sync(live(...els));
    layer.tick(1e9);
    const mat = (els[0].children[0] as THREE.Mesh).material as THREE.MeshStandardMaterial;
    mat.emissive.setHex(0x3355ff);
    layer.stale();
    layer.check();
    expect(layer.records.get('a')!.in).toBe(false);
    expect(drawnTriangles(layer, 'M')).toBe(12);
    expect(drawnTriangles(layer, 'L')).toBe(2);
    // Drawn as itself while out.
    layer.before();
    expect(els[0].visible).toBe(true);
    expect(els[1].visible).toBe(false);
    layer.after();
    mat.emissive.setHex(0);
    layer.check();
    expect(layer.records.get('a')!.in).toBe(true);
    expect(drawnTriangles(layer, 'M')).toBe(24);
    for (const b of layer.batches.values()) expect(b.object.geometry.index!.array).toEqual(b.pristine);
  });

  it('an element that stays changed is merged again with its chunk once it settles', () => {
    const layer = layerOf();
    const els = [element('a', 0), element('b', 2)];
    layer.sync(live(...els));
    layer.tick(1e9);
    ((els[0].children[0] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.setHex(0x00ff00);
    layer.check();
    expect(layer.records.get('a')!.in).toBe(false);
    clock += 10;
    layer.check();
    expect(layer.records.get('a')!.in).toBe(false);
    clock += SETTLE_MS + 1;
    layer.tick(1e9);
    expect(layer.records.get('a')!.in).toBe(true);
    // Two colours now: two face batches and the edges'.
    expect(layer.batches.size).toBe(3);
    expect(drawnTriangles(layer, 'M')).toBe(24);
  });

  it('a lit element that stays lit is not merged again: it draws as itself', () => {
    const layer = layerOf();
    const els = [element('a', 0), element('b', 2)];
    layer.sync(live(...els));
    layer.tick(1e9);
    els[0].traverse((c) => { c.userData.lit = true; });
    layer.check();
    clock += SETTLE_MS + 1;
    layer.tick(1e9);
    expect(layer.records.get('a')!.in).toBe(false);
    expect(layer.stats.alone).toBe(1);
  });

  it('hidden, carried by a tool, or hidden for one drawing: out of the merged meshes', () => {
    const layer = layerOf();
    const els = [element('a', 0), element('b', 2), element('c', 4)];
    layer.sync(live(...els));
    layer.tick(1e9);
    els[0].visible = false;
    els[1].position.x = 3;
    els[1].updateMatrixWorld(true);
    layer.check();
    expect(layer.records.get('a')!.in).toBe(false);
    expect(layer.records.get('b')!.in).toBe(false);
    expect(layer.records.get('c')!.in).toBe(true);
    // Hidden between a check and a drawing (a capture): left out of that drawing too.
    els[2].visible = false;
    layer.before();
    expect(layer.records.get('c')!.in).toBe(false);
    expect(drawnTriangles(layer, 'M')).toBe(0);
    layer.after();
    expect(els[2].visible).toBe(false);
  });

  it('an element rebuilt or deleted: its chunk merged again, the other chunks left as they are', () => {
    const layer = layerOf();
    const low = [element('a', 0), element('b', 2)];
    const high = element('h', 0, 30);
    layer.sync(live(...low, high));
    layer.tick(1e9);
    expect(chunkOf(high)).not.toBe(chunkOf(low[0]));
    const highBatches = [...layer.batches.values()].filter((b) => b.chunk === chunkOf(high)).map((b) => b.object);
    expect(highBatches.length).toBe(2);
    // 'b' rebuilt (a new object), 'a' deleted.
    const b2 = element('b', 2, 0, 0x123456);
    layer.sync(live(b2, high));
    expect(layer.records.has('a')).toBe(false);
    layer.tick(1e9);
    expect(layer.records.get('b')!.object).toBe(b2);
    expect(layer.records.get('b')!.in).toBe(true);
    expect([...layer.batches.values()].filter((b) => b.chunk === chunkOf(high)).map((b) => b.object)).toEqual(highBatches);
    expect(drawnTriangles(layer, 'M')).toBe(24);
  });

  it('off: nothing hidden, nothing merged anew; on again: as it was', () => {
    const layer = layerOf();
    const els = [element('a', 0)];
    layer.sync(live(...els));
    layer.tick(1e9);
    layer.enabled = false;
    layer.before();
    expect(els[0].visible).toBe(true);
    expect(layer.group.visible).toBe(false);
    layer.after();
    layer.enabled = true;
    layer.before();
    expect(els[0].visible).toBe(false);
    layer.after();
  });

  it("an element's state follows its visibility, colours, glow, opacity and place", () => {
    const e = element('a', 0);
    const s0 = stateOf(e).slice();
    const m = (e.children[0] as THREE.Mesh).material as THREE.MeshStandardMaterial;
    for (const change of [() => { m.opacity = 0.5; }, () => { m.emissiveIntensity = 0.3; }, () => { e.children[1].visible = false; }, () => { e.position.z = 1; e.updateMatrixWorld(true); }]) {
      const back = e.clone();
      change();
      expect(stateOf(e)).not.toEqual(s0);
      void back;
    }
  });
});
