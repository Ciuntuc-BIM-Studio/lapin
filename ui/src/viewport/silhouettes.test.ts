import * as THREE from 'three';
import { describe, expect, it } from 'vitest';
import { buildBatch, mergeable } from './merged3d';
import { isSilhouette, SILHOUETTES, silhouetteGeometry, SOFT_STRIDE } from './silhouettes';

// A seam between two flats of a vertical cylinder at x = 1: the faces' normals turn ±10° about +x.
const c = Math.cos(Math.PI / 18), s = Math.sin(Math.PI / 18);
const na = { x: c, y: s, z: 0 }, nb = { x: c, y: -s, z: 0 };
const mid = { x: 1, y: 0, z: 1.5 };

describe('silhouettes (decision 1773)', () => {
  it('keeps a seam seen across it, in an orthographic view', () => {
    // Looking along y: one face turned to the eye, the other away.
    expect(isSilhouette(na, nb, mid, { ortho: true, dir: { x: 0, y: 1, z: 0 } })).toBe(true);
    // Looking at it face on (along -x): both turned to the eye, no outline.
    expect(isSilhouette(na, nb, mid, { ortho: true, dir: { x: -1, y: 0, z: 0 } })).toBe(false);
    // From behind: both turned away.
    expect(isSilhouette(na, nb, mid, { ortho: true, dir: { x: 1, y: 0, z: 0 } })).toBe(false);
  });

  it('looks from the eye to the seam in perspective', () => {
    // An eye straight in front sees the seam face on; one far to the side, level with the seam, sees across it.
    expect(isSilhouette(na, nb, mid, { ortho: false, eye: { x: 10, y: 0, z: 1.5 } })).toBe(false);
    expect(isSilhouette(na, nb, mid, { ortho: false, eye: { x: 1, y: -10, z: 1.5 } })).toBe(true);
    // The same direction from the origin's side would not be: the look is to this seam's middle.
    expect(isSilhouette(na, nb, mid, { ortho: false, eye: { x: 30, y: -10, z: 1.5 } })).toBe(false);
  });

  it('lays each segment out with its other end and both normals, on a shared material', () => {
    const soft = new Float32Array([1, 0, 0, 1, 0, 3, na.x, na.y, na.z, nb.x, nb.y, nb.z]);
    const g = silhouetteGeometry(soft)!;
    expect(soft.length).toBe(SOFT_STRIDE);
    expect(Array.from(g.getAttribute('position').array)).toEqual([1, 0, 0, 1, 0, 3]);
    expect(Array.from(g.getAttribute('other').array)).toEqual([1, 0, 3, 1, 0, 0]);
    expect(g.getAttribute('nA').getX(1)).toBeCloseTo(c);
    expect(g.getAttribute('nB').getY(0)).toBeCloseTo(-s);
    expect(silhouetteGeometry(new Float32Array(0))).toBeNull();
    expect(silhouetteGeometry(null)).toBeNull();
    expect(SILHOUETTES.userData.shared).toBe(true);
  });

  it('merges an element with silhouettes, its lines in a batch of their own that keeps the shader\'s test (forum topic 391, decision 2270)', () => {
    const g = new THREE.Group();
    const face = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial());
    const lines = new THREE.LineSegments(silhouetteGeometry(new Float32Array([1, 0, 0, 1, 0, 3, na.x, na.y, na.z, nb.x, nb.y, nb.z]))!, SILHOUETTES);
    lines.userData.silhouette = true;
    g.add(face, lines);
    // Turned 90° about z and moved: the merged batch holds the seam in world space.
    g.rotation.z = Math.PI / 2;
    g.position.set(5, 0, 0);
    g.updateMatrixWorld(true);
    const leaves = mergeable(g)!;
    expect(leaves).not.toBeNull();
    expect(leaves).toContain(lines);
    const { batch } = buildBatch('c#z0#LS#000#S1', 'c', [lines]);
    expect(batch.object.userData.silhouette).toBe(true);
    expect(batch.object.material).toBe(SILHOUETTES);
    const geo = batch.object.geometry;
    const p0 = new THREE.Vector3().fromBufferAttribute(geo.getAttribute('position') as THREE.BufferAttribute, 0);
    const o0 = new THREE.Vector3().fromBufferAttribute(geo.getAttribute('other') as THREE.BufferAttribute, 0);
    const a0 = new THREE.Vector3().fromBufferAttribute(geo.getAttribute('nA') as THREE.BufferAttribute, 0);
    const b0 = new THREE.Vector3().fromBufferAttribute(geo.getAttribute('nB') as THREE.BufferAttribute, 0);
    expect(p0.x).toBeCloseTo(5); expect(p0.y).toBeCloseTo(1); expect(o0.z).toBeCloseTo(3);
    // The faces' normals turned as the element: the seam faces +y now, and the test in world space gives what it gave before.
    expect(a0.y).toBeCloseTo(c); expect(b0.y).toBeCloseTo(c);
    const midW = { x: 5, y: 1, z: 1.5 };
    expect(isSilhouette(a0, b0, midW, { ortho: true, dir: { x: -1, y: 0, z: 0 } })).toBe(true);
    expect(isSilhouette(a0, b0, midW, { ortho: true, dir: { x: 0, y: -1, z: 0 } })).toBe(false);
  });
});
