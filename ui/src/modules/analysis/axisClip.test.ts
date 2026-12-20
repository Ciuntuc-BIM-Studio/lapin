import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { clipAxis } from './axisClip';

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
