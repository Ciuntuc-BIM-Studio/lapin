/**
 * Why an element is not merged (merged3d.ts MergeWhy, decision 2344), one merged round a frame (MergedLayer.begin, decision
 * 2343) and the occlusion pass's walk over what is drawn (render3d.ts hideFromOcclusion): forum topic 391.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { mergeable, MergedLayer, type MergeWhy } from './merged3d';
import { hideFromOcclusion } from './render3d';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;

function element(id: string, x: number): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  g.add(new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1).translate(x, 0, 0.5), new THREE.MeshStandardMaterial({ color: 0xcccccc })));
  const e = new THREE.BufferGeometry();
  e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, 0, 0, x + 1, 0, 0]), 3));
  g.add(new THREE.LineSegments(e, EDGES));
  g.updateMatrixWorld(true);
  return g;
}

const why = (o: THREE.Object3D): MergeWhy | undefined => { const w: { reason?: MergeWhy } = {}; mergeable(o, w); return w.reason; };

let clock = 0;
beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); });

describe('why an element draws alone', () => {
  it('names the reason mergeable refused it, and nothing for one it merges', () => {
    expect(why(element('a', 0))).toBeUndefined();
    const hidden = element('b', 0); hidden.visible = false;
    expect(why(hidden)).toBe('hidden');
    const lit = element('c', 0); lit.children[0].userData.lit = true;
    expect(why(lit)).toBe('lit');
    const hooked = element('d', 0); hooked.children[0].onBeforeRender = () => undefined;
    expect(why(hooked)).toBe('hook');
    // A billboard (in-app idea #312) turns to the camera as it draws: its own reason, not a bare hook.
    const card = element('d2', 0); card.children[0].userData.billboard = 'upright'; card.children[0].onBeforeRender = () => undefined;
    expect(why(card)).toBe('billboard');
    const points = element('e', 0); points.add(new THREE.Points(new THREE.BufferGeometry(), new THREE.PointsMaterial()));
    expect(why(points)).toBe('points');
    const multi = element('f', 0); (multi.children[0] as THREE.Mesh).material = [new THREE.MeshBasicMaterial(), new THREE.MeshBasicMaterial()];
    expect(why(multi)).toBe('multi-material');
    const strip = element('g', 0); strip.add(new THREE.Line(new THREE.BufferGeometry(), EDGES));
    expect(why(strip)).toBe('line-strip');
    const empty = new THREE.Group();
    expect(why(empty)).toBe('empty');
  });

  it('counts the elements drawn alone by reason and their share of those with something to draw', () => {
    const layer = new MergedLayer(() => undefined, () => clock);
    const lit = element('lit', 3); lit.children[0].userData.lit = true;
    const hidden = element('hidden', 6); hidden.visible = false;
    const els = [element('a', 0), element('b', 1.5), lit, hidden, new THREE.Group()];
    els[4].userData.nodeId = 'empty';
    layer.sync(new Map(els.map((o) => [o.userData.nodeId as string, { object: o }])));
    layer.tick(1e9);
    expect(layer.stats.why).toEqual({ lit: 1, hidden: 1, empty: 1 });
    // Three have something to draw (the hidden and the empty one do not): one of them alone.
    expect(layer.stats.aloneShare).toBeCloseTo(1 / 3, 6);
    layer.enabled = false;
    layer.tick(1e9);
    layer.before();
    layer.dispose();
  });
});

describe('one merged round a frame', () => {
  it('hides the merged elements once for nested drawings, and shows them again only when the outermost ends', () => {
    const layer = new MergedLayer(() => undefined, () => clock);
    const a = element('a', 0);
    layer.sync(new Map([['a', { object: a }]]));
    layer.tick(1e9);
    expect(layer.records.get('a')!.in).toBe(true);
    layer.begin();
    expect(a.visible).toBe(false);
    // A pass inside the frame (the occlusion's normals) hides the lines: the states are not compared again meanwhile.
    a.children[1].visible = false;
    layer.begin();
    layer.end();
    expect(a.visible).toBe(false);
    a.children[1].visible = true;
    layer.end();
    expect(a.visible).toBe(true);
    // Nothing left its batch.
    expect(layer.records.get('a')!.in).toBe(true);
    expect(layer.stats.left).toBe(0);
    layer.dispose();
  });
});

describe('what the occlusion leaves out', () => {
  it('hides lines, points, see-through and alpha-cut meshes that are drawn, and passes a hidden subtree by', () => {
    const scene = new THREE.Scene();
    const shown = element('a', 0);
    const glass = new THREE.Mesh(new THREE.BoxGeometry(), new THREE.MeshStandardMaterial({ transparent: true, opacity: 0.4 }));
    const leaves = new THREE.Mesh(new THREE.BoxGeometry(), new THREE.MeshStandardMaterial());
    leaves.userData.noAo = true;
    const off = element('b', 2);
    off.visible = false;
    scene.add(shown, glass, leaves, off);
    const hidden: THREE.Object3D[] = [];
    hideFromOcclusion(scene, hidden);
    expect(new Set(hidden)).toEqual(new Set([shown.children[1], glass, leaves]));
    for (const o of hidden) expect(o.visible).toBe(false);
    // The hidden element's own lines are not touched (they are not drawn anyway).
    expect(off.children[1].visible).toBe(true);
    expect(shown.children[0].visible).toBe(true);
  });
});

describe('the occlusion\'s normals draw the instanced draws last (orbiting, step 4)', () => {
  it('gives the groups of instances a later order for the pass, and puts the orders back after it', async () => {
    const { INSTANCED_AO_ORDER, restoreOrder } = await import('./render3d');
    const scene = new THREE.Scene();
    const plain = new THREE.Mesh(new THREE.BoxGeometry(), new THREE.MeshStandardMaterial());
    const batch = new THREE.Group();
    batch.userData.instances = true;
    const inst = new THREE.InstancedMesh(new THREE.BoxGeometry(), new THREE.MeshStandardMaterial(), 2);
    batch.add(inst);
    const hiddenBatch = new THREE.Group();
    hiddenBatch.userData.instances = true;
    hiddenBatch.visible = false;
    scene.add(plain, batch, hiddenBatch);
    const hidden: THREE.Object3D[] = [];
    const ordered: [THREE.Object3D, number][] = [];
    hideFromOcclusion(scene, hidden, ordered);
    expect(batch.renderOrder).toBe(INSTANCED_AO_ORDER);
    expect(hiddenBatch.renderOrder).toBe(0);
    // As three gives each draw its group order (the nearest group's render order) and sorts by it first: the plain draws first,
    // the instanced ones after (one program change for the pass's one material).
    const items: { object: THREE.Object3D; groupOrder: number }[] = [];
    const walk = (o: THREE.Object3D, go: number) => { if (!o.visible) return; const g = (o as THREE.Group).isGroup ? o.renderOrder : go; if ((o as THREE.Mesh).isMesh) items.push({ object: o, groupOrder: g }); for (const c of o.children) walk(c, g); };
    scene.add(plain); // added last: drawn after the instances but for the order
    walk(scene, 0);
    items.sort((a, b) => a.groupOrder - b.groupOrder);
    expect(items.map((x) => x.object)).toEqual([plain, inst]);
    restoreOrder(ordered);
    expect(batch.renderOrder).toBe(0);
    expect(ordered.length).toBe(0);
  });
});
