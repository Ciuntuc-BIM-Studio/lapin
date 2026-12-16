/**
 * See-through parts merged in drawing order (mergedThrough.ts, merged3d.ts; decision 1210): the batch's index is the sequence
 * of triangles three draws one object at a time (back to front by each object's sphere centre, then by id; a two-sided
 * object's back faces, then its front faces), and the batch is drawn only in a frame where nothing else blended of its render
 * order is drawn.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { MergedLayer, mergeable, setMergeSeeThrough } from './merged3d';
import { centreOf, eyeOf, facing, sortMembers, trianglePlanes, writeOrder, type ThroughMember } from './mergedThrough';

const EDGES = new THREE.LineBasicMaterial({ color: 0x1e2a3a });
EDGES.userData.shared = true;
const glass = () => new THREE.MeshStandardMaterial({ color: 0x88aacc, transparent: true, opacity: 0.3, depthWrite: false, side: THREE.DoubleSide });

/** A window at (x, y): its frame (opaque), its glass (a thin box: faces both ways), one edge. */
function window3(id: string, x: number, y = 0, mat: THREE.Material = glass()): THREE.Group {
  const g = new THREE.Group();
  g.userData.nodeId = id;
  g.add(new THREE.Mesh(new THREE.BoxGeometry(1, 0.1, 1).translate(x, y, 0.5), new THREE.MeshStandardMaterial({ color: 0xffffff })));
  g.add(new THREE.Mesh(new THREE.BoxGeometry(0.8, 0.02, 0.8).translate(x, y, 0.5), mat));
  const e = new THREE.BufferGeometry();
  e.setAttribute('position', new THREE.BufferAttribute(new Float32Array([x, y, 0, x + 1, y, 0]), 3));
  g.add(new THREE.LineSegments(e, EDGES));
  g.updateMatrixWorld(true);
  return g;
}

let clock = 0;
const live = (...objects: THREE.Object3D[]) => new Map(objects.map((o) => [o.userData.nodeId as string, { object: o }]));

function layerWith(...objects: THREE.Object3D[]): { scene: THREE.Scene; layer: MergedLayer } {
  const scene = new THREE.Scene();
  const layer = new MergedLayer(() => undefined, () => clock);
  layer.attach(scene);
  scene.add(...objects);
  layer.sync(live(...objects));
  layer.tick(1e9);
  return { scene, layer };
}

const camera = (at: [number, number, number], ortho = false): THREE.Camera => {
  const c = ortho ? new THREE.OrthographicCamera(-10, 10, 10, -10, 0.1, 100) : new THREE.PerspectiveCamera(50, 1.5, 0.1, 100);
  c.up.set(0, 0, 1);
  c.position.set(...at);
  c.lookAt(0, 0, 0.5);
  c.updateMatrixWorld(true);
  return c;
};

/**
 * What three draws, one object at a time: the objects sorted as reversePainterSortStable sorts them (z of the sphere's centre
 * after the projection, farthest first, then id), each one's triangles that face away, then those that face the camera, as
 * world-space corner triples (so they compare with the batch's, whatever the numbering).
 */
function oneByOne(meshes: THREE.Mesh[], cam: THREE.Camera): string[] {
  const ps = new THREE.Matrix4().multiplyMatrices(cam.projectionMatrix, cam.matrixWorldInverse);
  const z = (m: THREE.Mesh) => {
    if (!m.geometry.boundingSphere) m.geometry.computeBoundingSphere();
    return new THREE.Vector4().copy(m.geometry.boundingSphere!.center as unknown as THREE.Vector4).applyMatrix4(m.matrixWorld).applyMatrix4(ps).z;
  };
  const sorted = [...meshes].sort((a, b) => (z(a) !== z(b) ? z(b) - z(a) : a.id - b.id));
  const eye = new THREE.Vector3().setFromMatrixPosition(cam.matrixWorld);
  const out: string[] = [];
  for (const m of sorted) {
    const pos = m.geometry.getAttribute('position');
    const idx = m.geometry.index!;
    const w = (i: number) => new THREE.Vector3().fromBufferAttribute(pos, i).applyMatrix4(m.matrixWorld);
    for (const front of [false, true]) {
      for (let t = 0; t < idx.count / 3; t++) {
        const [a, b, c] = [w(idx.getX(3 * t)), w(idx.getX(3 * t + 1)), w(idx.getX(3 * t + 2))];
        const n = new THREE.Vector3().subVectors(b, a).cross(new THREE.Vector3().subVectors(c, a));
        if ((n.dot(new THREE.Vector3().subVectors(eye, a)) > 0) !== front) continue;
        out.push(tri([a, b, c]));
      }
    }
  }
  return out;
}
const tri = (p: THREE.Vector3[]) => p.map((v) => `${v.x.toFixed(4)},${v.y.toFixed(4)},${v.z.toFixed(4)}`).join(' ');

/** The batch's index as drawn: its non-empty triangles, as world-space corner triples. */
function drawn(mesh: THREE.Mesh): string[] {
  const pos = mesh.geometry.getAttribute('position');
  const idx = mesh.geometry.index!;
  const out: string[] = [];
  for (let t = 0; t < idx.count / 3; t++) {
    const [a, b, c] = [idx.getX(3 * t), idx.getX(3 * t + 1), idx.getX(3 * t + 2)];
    if (a === b && b === c) continue;
    out.push(tri([a, b, c].map((i) => new THREE.Vector3().fromBufferAttribute(pos, i))));
  }
  return out;
}

beforeEach(() => { vi.useFakeTimers(); clock = 0; });
afterEach(() => { vi.useRealTimers(); setMergeSeeThrough(null); });

describe('the order', () => {
  it('sorts as three sorts blended objects: farthest first by the projected z of the sphere centre, then by id', () => {
    const cam = camera([0, -10, 2]);
    const ps = new THREE.Matrix4().multiplyMatrices(cam.projectionMatrix, cam.matrixWorldInverse);
    const meshes = [0, 4, -3, 4].map((y, i) => { const m = new THREE.Mesh(new THREE.PlaneGeometry(1, 1).translate(i === 3 ? 0 : i, y, 0), glass()); m.updateMatrixWorld(true); return m; });
    // Two at the same depth (the second and the fourth): by id.
    meshes[3].position.x = 1; meshes[3].geometry.translate(0, 0, 0); meshes[3].updateMatrixWorld(true);
    const members: ThroughMember[] = meshes.map((m, i) => ({ rec: String(i), start: 0, count: 0, centre: centreOf(m), id: m.id }));
    expect(sortMembers(members, ps, () => true).map((i) => members[i].id)).toEqual([...meshes].sort((a, b) => {
      const za = new THREE.Vector4().copy(centreOf(a)).applyMatrix4(ps).z, zb = new THREE.Vector4().copy(centreOf(b)).applyMatrix4(ps).z;
      return za !== zb ? zb - za : a.id - b.id;
    }).map((m) => m.id));
    expect(sortMembers(members, ps, (m) => m.rec !== '1')).not.toContain(1);
  });

  it('puts a two-sided member’s back faces before its front faces, in perspective and orthographic views', () => {
    const geo = new THREE.BoxGeometry(1, 1, 1).toNonIndexed();
    const pos = geo.getAttribute('position').array as Float32Array;
    const index = Uint32Array.from({ length: pos.length / 3 }, (_, i) => i);
    const planes = trianglePlanes(pos, index);
    const members: ThroughMember[] = [{ rec: 'a', start: 0, count: index.length, centre: new THREE.Vector4(0, 0, 0, 1), id: 1 }];
    for (const cam of [camera([0, -10, 2]), camera([5, -10, 8], true)]) {
      const eye = eyeOf(cam);
      const out = new Uint32Array(index.length + 6);
      const n = writeOrder(out, index, members, [0], planes, eye, true);
      expect(n).toBe(index.length);
      const faces = Array.from({ length: n / 3 }, (_, k) => facing(planes, out[3 * k] / 3, eye));
      const firstFront = faces.indexOf(true);
      expect(firstFront).toBeGreaterThan(0);
      expect(faces.slice(firstFront).every(Boolean)).toBe(true);
      // The rest made empty.
      expect(out[n]).toBe(out[n + 1]);
      expect(out[n + 1]).toBe(out[n + 2]);
    }
  });
});

describe('glass merged in drawing order', () => {
  it('draws the same triangles in the same order as the windows one by one, from any side', () => {
    const ws = [window3('a', 0, 0), window3('b', 0, 3), window3('c', 2, 1.5), window3('d', -2, 6)];
    const { layer } = layerWith(...ws);
    expect(layer.through.size).toBe(1);
    const tb = [...layer.through.values()][0];
    expect(tb.members).toHaveLength(4);
    // Its copy draws in one pass; the elements' own material is untouched.
    expect((tb.object.material as THREE.Material).forceSinglePass).toBe(true);
    expect(((ws[0].children[1] as THREE.Mesh).material as THREE.Material).forceSinglePass).toBe(false);
    const glassMeshes = ws.map((w) => w.children[1] as THREE.Mesh);
    for (const cam of [camera([0, -12, 2]), camera([1, 20, 3]), camera([-15, 2, 9]), camera([8, 8, 4], true)]) {
      tb.order(cam);
      expect(drawn(tb.object)).toEqual(oneByOne(glassMeshes, cam));
    }
  });

  it('keeps its order while the camera moves a little, writes it again after a large turn and when still (decision 3552)', () => {
    const ws = [window3('a', 0, 0), window3('b', 0, 3), window3('c', 2, 1.5), window3('d', -2, 6)];
    const { layer } = layerWith(...ws);
    const tb = [...layer.through.values()][0];
    const glassMeshes = ws.map((w) => w.children[1] as THREE.Mesh);
    tb.order(camera([0, -12, 2]));
    const orders = tb.orders;
    layer.moving = true;
    // A small turn while moving: the last order kept (no upload), the still frame owed.
    tb.order(camera([0.5, -12, 2]));
    expect(tb.orders).toBe(orders);
    expect(tb.deferred).toBe(true);
    // A large turn: written again for it, even while moving.
    const far = camera([12, 2, 3]);
    tb.order(far);
    expect(tb.orders).toBe(orders + 1);
    expect(drawn(tb.object)).toEqual(oneByOne(glassMeshes, far));
    // Still again: exact for its camera, whatever the last turn was.
    tb.order(camera([11.5, 2.5, 3]));
    expect(tb.orders).toBe(orders + 1);
    layer.moving = false;
    const still = camera([11.5, 2.5, 3]);
    tb.order(still);
    expect(tb.orders).toBe(orders + 2);
    expect(tb.deferred).toBe(false);
    expect(drawn(tb.object)).toEqual(oneByOne(glassMeshes, still));
  });

  it('hides each window whole and draws the batch, while nothing else blended of its render order is drawn', () => {
    const a = window3('a', 0), b = window3('b', 0, 3);
    const { scene, layer } = layerWith(a, b);
    layer.before();
    expect(layer.stats.throughOn).toBe(1);
    expect(a.visible).toBe(false);
    expect(b.visible).toBe(false);
    layer.after();
    // An overlay blended at the same render order (a face lit up, a reference plane): the glass draws one by one.
    const overlay = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.4 }));
    scene.add(overlay);
    layer.before();
    expect(layer.stats.throughOn).toBe(0);
    expect(a.visible).toBe(true);
    expect(a.children[0].visible).toBe(false); // the frame: from its batch
    expect(a.children[1].visible).toBe(true); // the glass: itself
    layer.after();
    // At another render order it is sorted apart from them: the batch draws.
    overlay.renderOrder = 5;
    layer.before();
    expect(layer.stats.throughOn).toBe(1);
    layer.after();
    // Hidden, it does not count.
    overlay.renderOrder = 0;
    overlay.visible = false;
    layer.before();
    expect(layer.stats.throughOn).toBe(1);
    layer.after();
    expect(a.visible && b.visible && a.children.every((c) => c.visible)).toBe(true);
  });

  it('is switched off by its draw range, leaving its visibility to others (the occlusion pass hides see-through meshes)', () => {
    const a = window3('a', 0);
    const { scene, layer } = layerWith(a);
    const tb = [...layer.through.values()][0];
    // The occlusion pass hides it before drawing its depth: the frame's decision does not show it again.
    tb.object.visible = false;
    layer.before();
    expect(tb.on).toBe(true);
    expect(tb.object.visible).toBe(false);
    layer.after();
    tb.object.visible = true;
    scene.add(new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.4 })));
    layer.before();
    expect(tb.object.geometry.drawRange.count).toBe(0);
    expect(tb.object.visible).toBe(true);
    layer.after();
  });

  it('turns the shadow lookup’s normal of back faces in its shader, as three’s back pass does', () => {
    const { layer } = layerWith(window3('a', 0));
    const mat = [...layer.through.values()][0].object.material as THREE.Material;
    const shader = { vertexShader: 'void main() {\n#include <shadowmap_vertex>\n}', fragmentShader: '', uniforms: {} } as unknown as THREE.WebGLProgramParametersWithUniforms;
    mat.onBeforeCompile(shader, {} as THREE.WebGLRenderer);
    expect(shader.vertexShader).toContain('transformedNormal = - transformedNormal');
    expect(shader.vertexShader).toContain('#include <shadowmap_vertex>');
    expect(mat.customProgramCacheKey()).toContain('lapin-through');
  });

  it('a window that changes (lit, selected) draws as itself, and with it every glass of its render order', () => {
    const a = window3('a', 0), b = window3('b', 0, 3);
    const { layer } = layerWith(a, b);
    const tb = [...layer.through.values()][0];
    ((a.children[1] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.setHex(0xff0000);
    layer.stale();
    layer.before();
    expect(layer.stats.throughOn).toBe(0);
    expect(a.visible).toBe(true);
    expect(b.children[1].visible).toBe(true);
    layer.after();
    // Back as it was: the batch again, its order written without the window while it was away.
    ((a.children[1] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.setHex(0x88aacc);
    layer.stale();
    layer.before();
    expect(layer.stats.throughOn).toBe(1);
    layer.after();
    tb.order(camera([0, -12, 2]));
    expect(drawn(tb.object)).toHaveLength(2 * 12);
  });

  it('glass in two tints shares one batch, each pane\'s colour on its corners (forum topic 391, decision 2271)', () => {
    const tinted = new THREE.MeshStandardMaterial({ color: 0x336655, transparent: true, opacity: 0.3, depthWrite: false, side: THREE.DoubleSide });
    const a = window3('a', 0), b = window3('b', 0, 3, tinted);
    const { layer } = layerWith(a, b);
    expect(layer.through.size).toBe(1);
    const tb = [...layer.through.values()][0];
    const mat = tb.object.material as THREE.MeshStandardMaterial;
    // The batch's material is white, its opacity the panes' own; three multiplies its colour by the corners'.
    expect(mat.vertexColors).toBe(true);
    expect(mat.color.getHex()).toBe(0xffffff);
    expect(mat.opacity).toBe(0.3);
    const col = tb.object.geometry.getAttribute('color') as THREE.BufferAttribute;
    expect(col.itemSize).toBe(3);
    const own = (a.children[1] as THREE.Mesh).material as THREE.MeshStandardMaterial;
    const seen = new Set<string>();
    for (let i = 0; i < col.count; i++) seen.add([col.getX(i), col.getY(i), col.getZ(i)].map((v) => v.toFixed(5)).join(','));
    expect(seen).toEqual(new Set([[own.color.r, own.color.g, own.color.b], [tinted.color.r, tinted.color.g, tinted.color.b]].map((x) => x.map((v) => v.toFixed(5)).join(','))));
    // The panes' own materials are untouched.
    expect(own.color.getHex()).toBe(0x88aacc);
  });

  it('glass of another opacity keeps its own batch, so neither is merged at one render order', () => {
    const a = window3('a', 0), b = window3('b', 0, 3, new THREE.MeshStandardMaterial({ color: 0x336655, transparent: true, opacity: 0.5, depthWrite: false, side: THREE.DoubleSide }));
    const { layer } = layerWith(a, b);
    expect(layer.through.size).toBe(0);
  });

  it('two see-through materials that differ by more than tint at one render order (X-ray\'s look, a rougher glass) are not merged', () => {
    const a = window3('a', 0), b = window3('b', 0, 3, new THREE.MeshStandardMaterial({ color: 0x336655, roughness: 0.2, transparent: true, opacity: 0.5, depthWrite: false, side: THREE.DoubleSide }));
    const { layer } = layerWith(a, b);
    expect(layer.through.size).toBe(0);
    layer.before();
    expect(a.visible).toBe(true);
    expect(a.children[1].visible).toBe(true);
    expect(b.children[1].visible).toBe(true);
    layer.after();
  });

  it('an element all glass (a panel) merges into the batch', () => {
    const g = new THREE.Group();
    g.userData.nodeId = 'p';
    g.add(new THREE.Mesh(new THREE.BoxGeometry(1, 0.02, 1), glass()));
    g.updateMatrixWorld(true);
    const m = mergeable(g)!;
    expect(m).toHaveLength(0);
    expect(m.through).toHaveLength(1);
    const { layer } = layerWith(g);
    expect(layer.stats.merged).toBe(1);
    layer.before();
    expect(g.visible).toBe(false);
    layer.after();
  });

  it('a mirrored glass, and see-through lines, draw as themselves', () => {
    const w = window3('m', 0);
    w.scale.set(-1, 1, 1);
    w.updateMatrixWorld(true);
    expect(mergeable(w)!.through ?? []).toHaveLength(0);
    expect(mergeable(w)!.partial).toBe(true);
    const l = window3('l', 0);
    (l.children[2] as THREE.LineSegments).material = new THREE.LineBasicMaterial({ transparent: true, opacity: 0.5 });
    expect(mergeable(l)!.partial).toBe(true);
  });

  it('the switch: one by one (0) and merged per chunk (1)', () => {
    setMergeSeeThrough(false);
    expect(mergeable(window3('w', 0))!.through).toBeUndefined();
    expect(mergeable(window3('w', 0))!.partial).toBe(true);
    setMergeSeeThrough(true);
    expect(mergeable(window3('w', 0))!).toHaveLength(3);
    setMergeSeeThrough('sorted');
    expect(mergeable(window3('w', 0))!.through).toHaveLength(1);
    const { layer } = layerWith(window3('a', 0));
    expect(layer.through.size).toBe(1);
  });

  it('is made again when a chunk merges again, the members it held left to themselves meanwhile', () => {
    const a = window3('a', 0), b = window3('b', 0, 3);
    const { layer } = layerWith(a, b);
    const first = [...layer.through.values()][0];
    const c = window3('c', 2, 1.5);
    first.object.parent!.parent!.add(c);
    layer.sync(live(a, b, c));
    expect(layer.busy).toBe(true);
    vi.advanceTimersByTime(1000);
    expect(layer.busy).toBe(false);
    const now = [...layer.through.values()][0];
    expect(now).not.toBe(first);
    expect(now.members).toHaveLength(3);
    expect(first.object.parent).toBeNull();
  });
});

describe('the glass\'s blockers kept while only the camera moves (orbiting, step 4)', () => {
  it('walks the scene on a still frame, keeps what it found while moving, and walks again after any change', () => {
    const a = window3('a', 0), b = window3('b', 0, 3);
    const { scene, layer } = layerWith(a, b);
    const overlay = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.4 }));
    overlay.visible = false;
    scene.add(overlay);
    layer.stale();
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(1);
    // Moving, nothing else changed: the walk is not made again (an overlay shown without a word is not seen yet)…
    layer.moving = true;
    overlay.visible = true;
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(1);
    // …a still frame walks again and finds it,
    layer.moving = false;
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(0);
    // and while moving after a change (stale) the walk is made too.
    overlay.visible = false;
    layer.moving = true;
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(0);
    layer.stale();
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(1);
    // A child added to the scene while moving is looked at at once.
    const another = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.4 }));
    scene.add(another);
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(0);
  });

  it('an element leaving its batches while moving (a highlight) has the scene walked again', () => {
    const a = window3('a', 0), b = window3('b', 0, 3);
    const { layer } = layerWith(a, b);
    layer.before(); layer.after();
    layer.moving = true;
    layer.before(); layer.after();
    expect(layer.stats.throughOn).toBe(1);
    ((a.children[1] as THREE.Mesh).material as THREE.MeshStandardMaterial).color.setHex(0xff0000);
    layer.stale();
    layer.before();
    // a's glass is drawn as itself: it blocks the batch of its render order.
    expect(layer.stats.throughOn).toBe(0);
    layer.after();
  });
});
