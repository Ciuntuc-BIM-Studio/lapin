/**
 * Panning makes no garbage per frame where it need not (forum topic 391, decision 4250): after a minute of continuous panning
 * the page's heap had grown by hundreds of MB of short-lived objects and the collector's pauses stretched frames to 200-430 ms.
 * Three sources were most of it: the merged drawing's sweep read each element's state into an array emptied and grown again
 * (and its walk's stack), the frame's list of hidden objects was emptied by its length (a new array of thousands of slots each
 * frame), and the 3D overlays that place themselves from the camera were drawn again on every moving frame while idle.
 */

import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { MergedLayer, StateReader, stateOf } from './merged3d';

/** An element with a few levels of children, materials of several kinds. */
function element(id: string, x: number, parts = 3): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  for (let i = 0; i < parts; i++) {
    const sub = new THREE.Group();
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1).translate(x + i, 0, 0.5), new THREE.MeshStandardMaterial({ color: 0x808080 + i, emissive: 0x000000, opacity: 0.5 + i / 10 }));
    mesh.userData.nodeId = id;
    sub.add(mesh);
    const e = new THREE.BufferGeometry();
    e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, 0, 0, x + 1, 0, 0]), 3));
    sub.add(new THREE.LineSegments(e, new THREE.LineBasicMaterial({ color: 0x111111 })));
    g.add(sub);
  }
  g.updateMatrixWorld(true);
  return g;
}

describe('StateReader (the sweep reads states into buffers it keeps)', () => {
  it('reads what stateOf reads, and compares it with a kept state as the arrays were compared', () => {
    const r = new StateReader();
    for (const parts of [1, 3, 40]) {
      const e = element('a', 0, parts);
      const s = stateOf(e);
      r.read(e);
      expect(r.length).toBe(s.length);
      expect(r.copy()).toEqual(s);
      expect(r.same(s)).toBe(true);
      expect(r.same(s.slice(0, -1))).toBe(false);
      expect(r.same(null)).toBe(false);
      // A change of colour, visibility or place shows.
      ((e.children[0].children[0] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.setHex(0xff0000);
      expect(r.read(e).same(s)).toBe(false);
    }
  });

  it('keeps its buffer from one read to the next once it is big enough (no array per look)', () => {
    const r = new StateReader();
    const big = element('big', 0, 60), small = element('small', 0, 2);
    r.read(big);
    const buffer = r.values;
    for (let i = 0; i < 50; i++) { r.read(small); r.read(big); }
    expect(r.values).toBe(buffer);
    expect(r.length).toBe(stateOf(big).length);
  });

  it('holds no object of the walk after it', () => {
    const r = new StateReader();
    r.read(element('a', 0, 5));
    const stack = (r as unknown as { stack: unknown[] }).stack;
    expect(stack.length).toBeGreaterThan(0);
    expect(stack.every((x) => x === undefined)).toBe(true);
  });
});

describe('MergedLayer frames', () => {
  it('hides and shows the merged elements with one list kept from frame to frame, holding nothing between frames', () => {
    const scene = new THREE.Scene();
    let clock = 0;
    const layer = new MergedLayer(() => undefined, () => clock);
    layer.attach(scene);
    const els = Array.from({ length: 50 }, (_, i) => element(`e${i}`, i * 4));
    scene.add(...els);
    layer.sync(new Map(els.map((o) => [o.userData.nodeId as string, { object: o }])));
    layer.tick(1e9);
    layer.before(); layer.after();
    const hidden = (layer as unknown as { hidden: (THREE.Object3D | null)[] }).hidden;
    for (let f = 0; f < 20; f++) {
      clock += 16;
      layer.moving = true;
      layer.before();
      // Every merged element hidden for the drawing, shown again after it.
      expect(els.every((e) => !e.visible)).toBe(true);
      layer.after();
      expect(els.every((e) => e.visible)).toBe(true);
    }
    const now = (layer as unknown as { hidden: (THREE.Object3D | null)[] }).hidden;
    expect(now).toBe(hidden);
    expect(now.length).toBeGreaterThanOrEqual(50);
    expect(now.every((x) => x === null)).toBe(true);
  });
});

describe('3D overlays follow the camera only while they show something', () => {
  /** The interface's sources, but the tests. */
  const files = (dir: string): string[] => readdirSync(dir).flatMap((f) => {
    const p = join(dir, f);
    if (statSync(p).isDirectory()) return files(p);
    return /\.tsx?$/.test(f) && !/\.test\.tsx?$/.test(f) ? [p] : [];
  });
  it('no component subscribes to the whole camera (useCamera() without a selector): useCameraWhile(showing) instead', () => {
    const root = join(__dirname, '..');
    // Code lines only (a comment may name it).
    const code = (p: string) => readFileSync(p, 'utf8').split('\n').filter((l) => !/^\s*(\*|\/\/|\/\*)/.test(l)).join('\n');
    const bare = files(root).filter((p) => /\buseCamera\(\s*\)/.test(code(p))).map((p) => p.slice(root.length + 1));
    expect(bare).toEqual([]);
  });
});
