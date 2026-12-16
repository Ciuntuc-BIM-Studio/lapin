/**
 * What the render guard (scripts/render-guard.mjs, decision 1208) found in the merged drawing (merged3d.ts, decisions
 * 1206-1207), held here: see-through parts draw as themselves (sorted one by one, as before the merge), and a view drawn
 * again on every frame does not push the merge back for ever. Also its readouts: `busy`, and the switches set from code.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { MergedLayer, mergeable, mergeWanted, setMergeSeeThrough, setMergeWanted, SETTLE_MS } from './merged3d';
import { lodWanted, setLodWanted } from './mergedLod';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;

/** A window: its frame (opaque), its glass (see-through), one edge. */
function window3(id: string, x: number): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  g.add(new THREE.Mesh(new THREE.BoxGeometry(1, 0.1, 1).translate(x, 0, 0.5), new THREE.MeshStandardMaterial({ color: 0xffffff })));
  g.add(new THREE.Mesh(new THREE.PlaneGeometry(0.8, 0.8).translate(x, 0, 0.5), new THREE.MeshStandardMaterial({ color: 0x88aacc, transparent: true, opacity: 0.3 })));
  const e = new THREE.BufferGeometry();
  e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, 0, 0, x + 1, 0, 0]), 3));
  g.add(new THREE.LineSegments(e, EDGES));
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
const live = (...objects: THREE.Group[]) => new Map(objects.map((o) => [o.userData.nodeId as string, { object: o }]));

beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); setMergeSeeThrough(null); });

describe('see-through parts', () => {
  it('draw as themselves when asked for (lapin.merge3dTransparent = 0): the opaque parts merged, the glass not, hidden part by part while drawn', () => {
    setMergeSeeThrough(false);
    const w = window3('w', 0);
    const leaves = mergeable(w)!;
    expect(leaves).toHaveLength(2);
    expect(leaves.partial).toBe(true);
    const scene = new THREE.Scene();
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.attach(scene);
    scene.add(w);
    layer.sync(live(w));
    layer.tick(1e9);
    expect([...layer.batches.values()].some((b) => (b.part.pool.object.material as THREE.Material).transparent)).toBe(false);
    layer.before();
    expect(w.visible).toBe(true);
    expect(w.children[0].visible).toBe(false); // the frame: from its batch
    expect(w.children[1].visible).toBe(true); // the glass: itself
    expect(w.children[2].visible).toBe(false); // the edge: from its batch
    layer.after();
    expect(w.children.every((c) => c.visible)).toBe(true);
  });

  it('an element all see-through (X-ray) is drawn as itself but for its edges (one by one)', () => {
    setMergeSeeThrough(false);
    const g = window3('x', 0);
    ((g.children[0] as THREE.Mesh).material as THREE.Material).transparent = true;
    const leaves = mergeable(g)!;
    expect(leaves).toHaveLength(1);
    expect((leaves[0] as THREE.LineSegments).isLineSegments).toBe(true);
  });

  it('merged too when asked for on this browser (speed over the sorting)', () => {
    setMergeSeeThrough(true);
    const leaves = mergeable(window3('w', 0))!;
    expect(leaves).toHaveLength(3);
    expect(leaves.partial).toBeFalsy();
  });
});

describe('a view drawn on every frame', () => {
  it('does not push the merge back: a changed element merges again once settled though the view is stale every 100 ms', () => {
    const scene = new THREE.Scene();
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.attach(scene);
    const a = window3('a', 0), b = window3('b', 3);
    scene.add(a, b);
    layer.sync(live(a, b));
    layer.tick(1e9);
    expect(layer.stats.merged).toBe(2);
    const before = [...layer.batches.values()].map((x) => x.part);
    ((a.children[0] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.setHex(0xff0000);
    for (let t = 0; t < 4000; t += 100) {
      clock = t;
      layer.stale();
      layer.before();
      layer.after();
      vi.advanceTimersByTime(100);
    }
    expect(clock).toBeGreaterThan(SETTLE_MS);
    expect(layer.stats.merged).toBe(2);
    expect(layer.busy).toBe(false);
    expect([...layer.batches.values()].map((x) => x.part)).not.toEqual(before);
  });
});

describe('the switches set from code (the render guard)', () => {
  it('merge and levels follow what is set, and read localStorage again on null', () => {
    setMergeWanted(false);
    setLodWanted(false);
    expect(mergeWanted()).toBe(false);
    expect(lodWanted()).toBe(false);
    setMergeWanted(null);
    setLodWanted(null);
    expect(mergeWanted()).toBe(true);
    expect(lodWanted()).toBe(true);
  });
});

describe("a batch's material", () => {
  it('keeps the textures its userData holds (the diagram’s own map, the surface maps) as textures, never drawn into JSON', async () => {
    const { buildBatch, materialKey } = await import('./merged3d');
    const own = new THREE.Texture();
    const toJSON = vi.spyOn(own, 'toJSON');
    const m = new THREE.MeshStandardMaterial({ color: 0x808080 });
    m.userData.diagramMap = { map: own };
    m.userData.glass = { transmission: 0.9 };
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), m);
    mesh.updateMatrixWorld(true);
    const { batch } = buildBatch('k', 'c', [mesh]);
    const copy = batch.object.material as THREE.MeshStandardMaterial;
    expect(copy).not.toBe(m);
    expect(copy.userData.diagramMap.map).toBe(own);
    expect(copy.userData.glass).toEqual({ transmission: 0.9 });
    expect(copy.userData.merged).toBe(true);
    expect(m.userData.merged).toBeUndefined();
    // Keyed by the textures' identity.
    const other = new THREE.MeshStandardMaterial({ color: 0x808080 });
    other.userData.diagramMap = { map: new THREE.Texture() };
    other.userData.glass = { transmission: 0.9 };
    const same = new THREE.MeshStandardMaterial({ color: 0x808080 });
    same.userData.diagramMap = { map: own };
    same.userData.glass = { transmission: 0.9 };
    expect(materialKey(same)).toBe(materialKey(m));
    expect(materialKey(other)).not.toBe(materialKey(m));
    expect(toJSON).not.toHaveBeenCalled();
  });
});
