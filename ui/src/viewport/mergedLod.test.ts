import { describe, expect, it } from 'vitest';
import type { LodCamera } from './lod';
import { batchPixels, batchShown, EDGE_PX, glows, FACE_PX, HYSTERESIS, MergedLod, poseMoved, sizeClassOf, type CameraPose, type LodBatch, type LodOptions } from './mergedLod';

const ON: LodOptions = { quality: 'balanced', edges: true, faces: true, protectFaces: false };
const persp = (z: number): LodCamera => ({ kind: 'perspective', eye: [0, 0, z], fovDeg: 60, heightPx: 1000 });
const batch = (o: Partial<LodBatch> = {}): LodBatch => ({ key: 'k', lines: true, sizeClass: 0, size: 1.2, centre: [0, 0, 0], radius: 1, ...o });
const pose = (o: Partial<CameraPose> = {}): CameraPose => ({ eye: [0, 0, 100], dir: [0, 0, -1], reach: 100, scale: 60, heightPx: 1000, ...o });

describe('size classes', () => {
  it('sorts elements by their largest dimension', () => {
    expect(sizeClassOf(1.2)).toBe(0); // a window
    expect(sizeClassOf(2.1)).toBe(0); // a door
    expect(sizeClassOf(2.5)).toBe(1);
    expect(sizeClassOf(7)).toBe(1); // a flat's wall
    expect(sizeClassOf(42)).toBe(2); // a facade, a slab
    expect(sizeClassOf(Number.NaN)).toBe(2);
  });
});

describe('a batch on screen', () => {
  it('measures its biggest element at the batch’s nearest point', () => {
    // 60° field, 1000 px high: at 10 m from the nearest point, a metre is 500 / (10 tan 30°) ≈ 86.6 px.
    const px = batchPixels(persp(11), batch({ size: 1, radius: 1 }));
    expect(px).toBeCloseTo(500 / (10 * Math.tan(Math.PI / 6)), 3);
    expect(batchPixels({ kind: 'ortho', metresHigh: 50, heightPx: 1000 }, batch({ size: 2 }))).toBeCloseTo(40);
  });

  it('thins the small elements’ edges first, the large ones’ last', () => {
    expect(batchShown(true, EDGE_PX[0] - 1, { lines: true, sizeClass: 0 }, ON)).toBe(false);
    expect(batchShown(true, EDGE_PX[0] - 1, { lines: true, sizeClass: 1 }, ON)).toBe(true);
    expect(batchShown(true, EDGE_PX[1] - 1, { lines: true, sizeClass: 2 }, ON)).toBe(true);
    expect(batchShown(true, 1, { lines: true, sizeClass: 2 }, ON)).toBe(false);
  });

  it('leaves out faces only when they are specks', () => {
    expect(batchShown(true, FACE_PX[0] + 0.5, { lines: false, sizeClass: 0 }, ON)).toBe(true);
    expect(batchShown(true, FACE_PX[0] - 0.5, { lines: false, sizeClass: 0 }, ON)).toBe(false);
    expect(batchShown(true, 3, { lines: false, sizeClass: 1 }, ON)).toBe(true);
  });

  it('never leaves out a glowing material’s faces, however small (decision 4498)', () => {
    // A string of bulbs far away is a line of lights: its batch stays, its lines still thin.
    expect(batchShown(true, 0.5, { lines: false, sizeClass: 0, glows: true }, ON)).toBe(true);
    expect(batchShown(true, 0.5, { lines: false, sizeClass: 0, glows: false }, ON)).toBe(false);
    expect(batchShown(true, 0.5, { lines: true, sizeClass: 0, glows: true }, ON)).toBe(false);
    expect(glows({ emissive: { r: 1, g: 0.6, b: 0.2 }, emissiveIntensity: 0.01 })).toBe(true);
    expect(glows({ emissive: { r: 0, g: 0, b: 0 }, emissiveIntensity: 1 })).toBe(false);
    expect(glows({ emissive: { r: 1, g: 1, b: 1 }, emissiveIntensity: 0 })).toBe(false);
    expect(glows(null)).toBe(false);
  });

  it('comes back only above the limit with its margin (no flicker)', () => {
    const limit = EDGE_PX[0];
    expect(batchShown(false, limit + 0.1, { lines: true, sizeClass: 0 }, ON)).toBe(false);
    expect(batchShown(false, limit * HYSTERESIS + 0.1, { lines: true, sizeClass: 0 }, ON)).toBe(true);
    expect(batchShown(true, limit + 0.1, { lines: true, sizeClass: 0 }, ON)).toBe(true);
  });

  it('draws everything in Precise, scales the limits in Fast', () => {
    expect(batchShown(true, 0.1, { lines: true, sizeClass: 0 }, { ...ON, quality: 'precise' })).toBe(true);
    expect(batchShown(true, 0.1, { lines: false, sizeClass: 0 }, { ...ON, quality: 'precise' })).toBe(true);
    expect(batchShown(true, EDGE_PX[0] * 1.2, { lines: true, sizeClass: 0 }, { ...ON, quality: 'fast' })).toBe(false);
  });

  it('never leaves out faces while elements are isolated or cut; edges still thin', () => {
    const o = { ...ON, protectFaces: true };
    expect(batchShown(true, 0.1, { lines: false, sizeClass: 0 }, o)).toBe(true);
    expect(batchShown(true, 0.1, { lines: true, sizeClass: 0 }, o)).toBe(false);
  });

  it('turned off, leaves nothing out', () => {
    expect(batchShown(true, 0.1, { lines: true, sizeClass: 0 }, { ...ON, edges: false })).toBe(true);
    expect(batchShown(true, 0.1, { lines: false, sizeClass: 0 }, { ...ON, faces: false })).toBe(true);
  });
});

describe('when to look again', () => {
  it('after a move of 16 m or a tenth of the distance, a turn of 8°, a zoom or a resize', () => {
    expect(poseMoved(null, pose())).toBe(true);
    expect(poseMoved(pose(), pose({ eye: [0, 0, 95] }))).toBe(false);
    expect(poseMoved(pose(), pose({ eye: [0, 0, 83] }))).toBe(true);
    // Near: a tenth of the distance.
    expect(poseMoved(pose({ reach: 20 }), pose({ eye: [0, 0, 97], reach: 17 }))).toBe(true);
    const a = (deg: number) => [Math.sin((deg * Math.PI) / 180), 0, -Math.cos((deg * Math.PI) / 180)] as const;
    expect(poseMoved(pose(), pose({ dir: a(5) }))).toBe(false);
    expect(poseMoved(pose(), pose({ dir: a(9) }))).toBe(true);
    expect(poseMoved(pose(), pose({ scale: 63.5 }))).toBe(true);
    expect(poseMoved(pose(), pose({ heightPx: 900 }))).toBe(true);
  });
});

describe('MergedLod', () => {
  const window = batch({ key: 'win', size: 1.2, radius: 2, centre: [0, 0, 0] });
  const wall = batch({ key: 'wall', sizeClass: 2, size: 42, radius: 25, centre: [0, 0, 0] });

  it('drops the windows’ edges far away, keeps the facade’s, and only looks again when the camera moved', () => {
    const lod = new MergedLod();
    const far = persp(300);
    expect(lod.update(far, pose({ eye: [0, 0, 300], reach: 300 }), [window, wall], ON)).toBe(true);
    expect(lod.isShown('win')).toBe(false);
    expect(lod.isShown('wall')).toBe(true);
    expect(lod.stats.lines).toBe(1);
    // Barely moved: not looked at.
    const passes = lod.stats.passes;
    expect(lod.update(persp(10), pose({ eye: [0, 0, 299], reach: 300 }), [window, wall], ON)).toBe(false);
    expect(lod.stats.passes).toBe(passes);
    // Near: back.
    expect(lod.update(persp(10), pose({ eye: [0, 0, 10], reach: 10 }), [window, wall], ON)).toBe(true);
    expect(lod.isShown('win')).toBe(true);
  });

  it('looks again when the batches or the options change, and forgets batches gone', () => {
    const lod = new MergedLod();
    const p = pose({ eye: [0, 0, 300], reach: 300 });
    lod.update(persp(300), p, [window], ON);
    expect(lod.isShown('win')).toBe(false);
    expect(lod.update(persp(300), p, [window], { ...ON, quality: 'precise' })).toBe(true);
    expect(lod.isShown('win')).toBe(true);
    lod.invalidate();
    lod.update(persp(300), p, [], ON);
    expect(lod.isShown('win')).toBe(true); // unknown: drawn
  });

  it('after the Fast step of a move, the still frame decides afresh: what the move left out comes back (decision 3552)', () => {
    // A distance where the window's edges are above the Balanced limit but under its margin, and under the Fast limit.
    const limit = EDGE_PX[window.sizeClass];
    let z = 10;
    while (batchPixels(persp(z), window) >= limit * 1.1) z *= 1.02;
    const cam = persp(z), p = pose({ eye: [0, 0, z], reach: z });
    expect(batchPixels(cam, window)).toBeGreaterThanOrEqual(limit);
    expect(batchPixels(cam, window)).toBeLessThan(limit * HYSTERESIS);
    const lod = new MergedLod();
    lod.update(cam, p, [window], ON);
    expect(lod.isShown('win')).toBe(true);
    // Moving at the Fast step: left out.
    lod.update(cam, p, [window], { ...ON, quality: 'fast' });
    expect(lod.isShown('win')).toBe(false);
    // Still again: the picture before the move, not the margin's (which would keep it out).
    expect(lod.update(cam, p, [window], ON)).toBe(true);
    expect(lod.isShown('win')).toBe(true);
  });
});
