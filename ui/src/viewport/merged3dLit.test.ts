/**
 * The merged drawing in the lit displays (Medium, Realistic: merged3d.ts, decision 1209), and what the render guard
 * (scripts/render-guard.mjs, decision 1208) needs of it: the light's captures leave out lines and the elements they skip
 * without the model leaving its batches, and the guard can tell when the merge has settled.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { MergedLayer } from './merged3d';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;

function element(id: string, x: number, material: THREE.Material = new THREE.MeshStandardMaterial({ color: 0xcccccc })): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  g.add(new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1).translate(x, 0, 0.5), material));
  const e = new THREE.BufferGeometry();
  e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, 0, 0, x + 1, 0, 0]), 3));
  g.add(new THREE.LineSegments(e, EDGES));
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
const live = (...objects: THREE.Group[]) => new Map(objects.map((o) => [o.userData.nodeId as string, { object: o }]));

beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); });

describe('the light’s captures (hold)', () => {
  it('leave out the line batches and the skipped elements’ batches, and no element leaves its batches for them', () => {
    const scene = new THREE.Scene();
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.captureSkip = (id) => id === 'room';
    layer.attach(scene);
    const wall = element('wall', 0), room = element('room', 2, new THREE.MeshStandardMaterial({ color: 0x00ff00 }));
    scene.add(wall, room);
    layer.sync(live(wall, room));
    layer.tick(1e9);
    const skipped = [...layer.batches.values()].filter((b) => b.skip);
    expect(skipped.length).toBeGreaterThan(0);
    expect(skipped.every((b) => b.key.includes('#k#'))).toBe(true);
    const lines = [...layer.batches.values()].filter((b) => b.lines && !b.skip);
    const faces = [...layer.batches.values()].filter((b) => !b.lines && !b.skip);
    // The capture's preparation, as Viewport3D's: lines hidden by hand, the skipped element hidden; the view stale.
    const release = layer.hold();
    wall.children[1].visible = false;
    room.visible = false;
    layer.stale();
    clock += 5000;
    layer.before();
    expect(lines.every((b) => !b.part.pool.object.visible)).toBe(true);
    expect(skipped.every((b) => !b.part.pool.object.visible)).toBe(true);
    expect(faces.every((b) => b.part.pool.object.visible)).toBe(true);
    expect(wall.visible).toBe(false); // drawn from its batch
    layer.after();
    release();
    wall.children[1].visible = true;
    room.visible = true;
    expect([...layer.batches.values()].every((b) => b.part.pool.object.visible)).toBe(true);
    // Back as it was: both still merged, nothing to merge again.
    layer.before();
    layer.after();
    vi.runOnlyPendingTimers();
    expect(layer.stats.merged).toBe(2);
    expect(layer.busy).toBe(false);
  });

  it('keep a batch the distance levels left out still left out', () => {
    const scene = new THREE.Scene();
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.attach(scene);
    const wall = element('wall', 0);
    scene.add(wall);
    layer.sync(live(wall));
    layer.tick(1e9);
    const line = [...layer.batches.values()].find((b) => b.lines)!;
    line.part.pool.show(line.part, false); // as relevel leaves it
    expect(line.part.pool.object.visible).toBe(false);
    const release = layer.hold();
    layer.before();
    layer.after();
    release();
    expect(line.part.pool.object.visible).toBe(false);
  });
});

describe('busy (the render guard waits on it)', () => {
  it('while chunks are to merge or a change is settling; never while off', () => {
    const layer = new MergedLayer(() => undefined, () => clock);
    const wall = element('wall', 0);
    layer.sync(live(wall));
    expect(layer.busy).toBe(true);
    vi.runOnlyPendingTimers();
    expect(layer.busy).toBe(false);
    layer.enabled = false;
    layer.sync(live(wall, element('other', 3)));
    expect(layer.busy).toBe(false);
  });
});
