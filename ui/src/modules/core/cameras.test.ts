import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { cameraGrips } from './cameras';
import { lensKey, poseKey, poseOfStored, projectionLens, projectionOf } from '../../viewport/storedCamera';

/** Cameras in plan and their stored camera (forum topic 660, decision 5040). */
const view = (props: Record<string, unknown>): NodeDto => ({ id: 'v1', type: 'LapinView', name: 'Camera 1', parentId: null, px: 0, py: 0, props: { kind: '3d', ...props }, editable: true, module: null, storeyId: null });

describe('a camera in plan', () => {
  it('has grips at its eye, its target and between them, each one view.setCamera or a move', () => {
    const mark = { data: { camera: true, eye: [0, 0], target: [10, 0], eyeHeight: 1.6, targetHeight: 1.2, level: 3 } };
    const grips = cameraGrips(view({ cameraStorey: 's1' }), { mark: mark as never });
    expect(grips.map((g) => g.key)).toEqual(['eye', 'target', 'move']);
    const eye = grips[0].step!({ x: 1, y: 2 }) as unknown as { command: string; args: { camera: { eye: number[] } } };
    expect(eye.command).toBe('view.setCamera');
    expect(eye.args.camera.eye).toEqual([1, 2, 4.6]);
    const target = grips[1].step!({ x: 5, y: 5 }) as unknown as { args: { camera: { target: number[] } } };
    expect(target.args.camera.target[2]).toBeCloseTo(4.2, 9);
    const move = grips[2].step!({ x: 6, y: 1 }) as unknown as { command: string; args: { by: number[] } };
    expect(move.command).toBe('element.transform');
    expect(move.args.by).toEqual([1, 1]);
  });

  it('has none without its mark, or on another view', () => {
    expect(cameraGrips(view({}))).toEqual([]);
    expect(cameraGrips({ ...view({}), props: { kind: 'section' } }, { mark: { data: { camera: true, eye: [0, 0], target: [1, 0] } } as never })).toEqual([]);
  });
});

describe('a stored camera', () => {
  it('reads its pose only when it keeps one ({3D} keeps its lens alone)', () => {
    expect(poseOfStored({ fov: 35 })).toBeNull();
    expect(poseOfStored({ azimuth: 1, pitch: -0.2, distance: 9, target: [1, 2, 3] })).toEqual({ azimuth: 1, pitch: -0.2, distance: 9, target: { x: 1, y: 2, z: 3 } });
  });

  it('tells a lens change from a pose change, so a new field of view keeps the orbit', () => {
    const a = { azimuth: 1, pitch: -0.2, distance: 9, target: [1, 2, 3], fov: 45 };
    expect(poseKey(a)).toBe(poseKey({ ...a, fov: 60 }));
    expect(lensKey(a)).not.toBe(lensKey({ ...a, fov: 60 }));
    expect(lensKey({})).toBe(lensKey({ fov: 45, ortho: false }));
  });

  it('names its projection and the lens a projection sets', () => {
    expect(projectionOf(null)).toBe('perspective');
    expect(projectionOf({ twoPoint: true })).toBe('twoPoint');
    expect(projectionOf({ ortho: true, twoPoint: true })).toBe('ortho');
    expect(projectionLens('twoPoint')).toEqual({ ortho: false, twoPoint: true });
  });
});
