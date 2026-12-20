import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { clipAxis, clipToPlanes, planeSpan } from './axisClip';

/**
 * The Support tool's beam axes in the 3D view (review of the pull request): an axis with one end behind the camera or beyond its far
 * plane is drawn as far as it is seen, not dropped whole.
 */
function camera(at: number[], looksAt: number[], near = 0.1, far = 100): THREE.PerspectiveCamera {
  const cam = new THREE.PerspectiveCamera(60, 1.6, near, far);
  cam.position.set(at[0]!, at[1]!, at[2]!);
  cam.up.set(0, 0, 1);
  cam.lookAt(looksAt[0]!, looksAt[1]!, looksAt[2]!);
  cam.updateMatrixWorld();
  return cam;
}
const viewProjection = (cam: THREE.Camera) => new THREE.Matrix4().multiplyMatrices(cam.projectionMatrix, cam.matrixWorldInverse).elements;
const ndc = (cam: THREE.Camera, p: number[]) => { const v = new THREE.Vector3(p[0]!, p[1]!, p[2]!).project(cam); return [v.x, v.y]; };

describe('a beam axis seen from inside the view volume', () => {
  it('is drawn whole when both ends are in view', () => {
    const cam = camera([12, -8, 3], [12, 0, 3]);
    const runs = clipAxis([[0, 0, 3], [24, 0, 3]], viewProjection(cam));
    expect(runs).toHaveLength(1);
    expect(runs[0]![0]).toEqual([expect.closeTo(ndc(cam, [0, 0, 3])[0]!, 9), expect.closeTo(ndc(cam, [0, 0, 3])[1]!, 9)]);
    expect(runs[0]![1]).toEqual([expect.closeTo(ndc(cam, [24, 0, 3])[0]!, 9), expect.closeTo(ndc(cam, [24, 0, 3])[1]!, 9)]);
  });

  it('keeps the part in front of the camera when one end is behind it', () => {
    // The camera stands in the middle of the 24 m beam, a metre to its side, looking along it: the end at x = 0 is behind, the near plane is 10 cm ahead.
    const cam = camera([12, -1, 3], [30, -1, 3]);
    const runs = clipAxis([[0, 0, 3], [24, 0, 3]], viewProjection(cam));
    expect(runs).toHaveLength(1);
    expect(runs[0]).toHaveLength(2);
    expect(runs[0]![0]).toEqual([expect.closeTo(ndc(cam, [12.1, 0, 3])[0]!, 6), expect.closeTo(ndc(cam, [12.1, 0, 3])[1]!, 6)]);
    expect(runs[0]![1]).toEqual([expect.closeTo(ndc(cam, [24, 0, 3])[0]!, 9), expect.closeTo(ndc(cam, [24, 0, 3])[1]!, 9)]);
  });

  it('keeps the part this side of the far plane, and none of an axis wholly outside the volume', () => {
    const cam = camera([0, -1, 3], [300, -1, 3], 0.1, 100);
    const runs = clipAxis([[0, 0, 3], [300, 0, 3]], viewProjection(cam));
    expect(runs).toHaveLength(1);
    expect(runs[0]![1]).toEqual([expect.closeTo(ndc(cam, [100, 0, 3])[0]!, 6), expect.closeTo(ndc(cam, [100, 0, 3])[1]!, 6)]);
    expect(clipAxis([[-50, 0, 3], [-20, 0, 3]], viewProjection(cam))).toEqual([]);
    expect(clipAxis([[150, 0, 3], [250, 0, 3]], viewProjection(cam))).toEqual([]);
  });

  it('joins the chords of a curved axis into one run, and starts a new run where a hidden chord breaks it', () => {
    const cam = camera([12, -8, 3], [12, 0, 3], 0.1, 20);
    const curve = [[0, 0, 3], [8, 0, 3], [16, 0, 3], [24, 0, 3]];
    expect(clipAxis(curve, viewProjection(cam))).toHaveLength(1);
    expect(clipAxis(curve, viewProjection(cam))[0]).toHaveLength(4);
    // The axis leaves the view beyond the far plane and comes back: two runs.
    const out = [[0, 0, 3], [8, 0, 3], [8, 60, 3], [16, 60, 3], [16, 0, 3], [24, 0, 3]];
    expect(clipAxis(out, viewProjection(cam))).toHaveLength(2);
  });
});

describe('a beam axis cut by the 3D view\'s clipping planes (a section box, a section, the cut above the storeys)', () => {
  // three.js' planes: a point is kept where normal·p + constant ≥ 0. This one keeps x ≤ 10, and the next x ≥ 4.
  const upTo10 = { normal: [-1, 0, 0] as [number, number, number], constant: 10 };
  const from4 = { normal: [1, 0, 0] as [number, number, number], constant: -4 };
  // A cut lands on a plane to rounding: compared to nine places.
  const rounded = (runs: number[][][]) => runs.map((run) => run.map((p) => p.map((v) => Math.round(v * 1e9) / 1e9 + 0)));

  it('keeps the part of a long axis the planes keep, not the whole of it nor none of it', () => {
    expect(rounded(clipToPlanes([[0, 0, 3], [24, 0, 3]], [upTo10]))).toEqual([[[0, 0, 3], [10, 0, 3]]]);
    expect(rounded(clipToPlanes([[0, 0, 3], [24, 0, 3]], [upTo10, from4]))).toEqual([[[4, 0, 3], [10, 0, 3]]]);
    expect(clipToPlanes([[0, 0, 3], [24, 0, 3]], [])).toEqual([[[0, 0, 3], [24, 0, 3]]]);
  });

  it('drops an axis the planes take away wholly, and an end lying on a plane stays', () => {
    expect(clipToPlanes([[12, 0, 3], [24, 0, 3]], [upTo10])).toEqual([]);
    expect(clipToPlanes([[0, 0, 3], [10, 0, 3]], [upTo10])).toEqual([[[0, 0, 3], [10, 0, 3]]]);
  });

  it('joins the chords of a curved axis the planes keep, and starts a new run where one is cut away', () => {
    const curve = [[0, 0, 3], [8, 0, 3], [16, 0, 3], [24, 0, 3]];
    expect(rounded(clipToPlanes(curve, [upTo10]))).toEqual([[[0, 0, 3], [8, 0, 3], [10, 0, 3]]]);
    // A plane that keeps the band y ≤ 1 and the axis rises out of it and back.
    const band = { normal: [0, -1, 0] as [number, number, number], constant: 1 };
    const out = [[0, 0, 3], [8, 0, 3], [8, 5, 3], [16, 5, 3], [16, 0, 3], [24, 0, 3]];
    expect(clipToPlanes(out, [band])).toHaveLength(2);
  });

  it('tells where along a segment the planes keep it, for a pick on the same part', () => {
    expect(planeSpan([0, 0, 3], [24, 0, 3], [upTo10, from4])).toEqual([expect.closeTo(4 / 24, 9), expect.closeTo(10 / 24, 9)]);
    expect(planeSpan([12, 0, 3], [24, 0, 3], [upTo10])).toBeNull();
    expect(planeSpan([0, 0, 3], [24, 0, 3], [])).toEqual([0, 1]);
  });
});
