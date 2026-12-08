import * as THREE from 'three';
import { describe, expect, it } from 'vitest';
import { mergeable } from './merged3d';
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

  it('leaves an element with silhouettes out of the merged drawing (the batches carry no normals for its lines)', () => {
    const g = new THREE.Group();
    const lines = new THREE.LineSegments(silhouetteGeometry(new Float32Array([0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 1, 0]))!, SILHOUETTES);
    lines.userData.silhouette = true;
    g.add(lines);
    expect(mergeable(g)).toBeNull();
  });
});
