/** The automatic work plane in 3D (docs/plan-unified-modelling.md §4.2, stage U2, decision 3801). */

import { afterEach, describe, expect, it, vi } from 'vitest';

const call = vi.fn((_m: string, _p?: unknown): Promise<unknown> => Promise.resolve(null));
// The edits and questions sent, as the engine would get them (doc.execute, doc.query).
vi.mock('../engine/session', async (orig) => ({
  ...(await orig<typeof import('../engine/session')>()),
  execute: (command: string, args: Record<string, unknown> = {}) => call('doc.execute', { command, args }),
  query: (name: string, args: Record<string, unknown> = {}) => call('doc.query', { name, args }),
}));

import { autoChoice, choosesPlane, draftNear, facePlaneArgs, flatFaceOf, hitKey, onFacePlane, planeOnFace, setAutoPlane, type FaceUnder } from './autoPlane';
import { clearWorkPlane, setWorkPlane, useWorkPlane } from './sketch/sketch3d';
import type { Step } from './cad/session';

const first: Step = { prompt: 'Specify first point', want: 'point' };
const next: Step = { prompt: 'Specify next point', want: 'point', base: { x: 0, y: 0 } };
const wallFace: FaceUnder = { id: 'wall-12', point: { x: 2, y: -0.12500003, z: 1.4 }, normal: { x: 0, y: -1, z: 0 }, outline: [{ x: 0, y: -0.125, z: 0 }, { x: 6, y: -0.125, z: 0 }, { x: 6, y: -0.125, z: 3 }, { x: 0, y: -0.125, z: 3 }] };

afterEach(() => { call.mockReset(); call.mockImplementation(() => Promise.resolve(null)); useWorkPlane.setState({ plane: null, previous: null }); });

describe('when a click chooses the plane', () => {
  it('is the first point of a command, with no plane named and none chosen yet', () => {
    expect(choosesPlane({ step: first, named: false, chosen: false })).toBe(true);
    // The next points stay on the plane the first took.
    expect(choosesPlane({ step: next, named: false, chosen: false })).toBe(false);
    // A reference plane named (CPLANE, Sketch on face, one selected) wins over the face under the cursor.
    expect(choosesPlane({ step: first, named: true, chosen: false })).toBe(false);
    // The commands chained after it stay on the plane chosen until Esc with no command.
    expect(choosesPlane({ step: first, named: false, chosen: true })).toBe(false);
    // A pick or a value is no point.
    expect(choosesPlane({ step: { prompt: 'Pick', want: 'pick' }, named: false, chosen: false })).toBe(false);
    expect(choosesPlane({ step: null, named: false, chosen: false })).toBe(false);
  });
});

describe('what the first point takes', () => {
  it('takes the face under it, the level in empty space, and the previous plane with Shift', () => {
    const previous = { planeId: 'rp-7', name: 'Wall 3, north face' };
    expect(autoChoice({ face: wallFace, shift: false, previous })).toEqual({ kind: 'face', face: wallFace });
    expect(autoChoice({ face: null, shift: false, previous })).toEqual({ kind: 'level' });
    expect(autoChoice({ face: wallFace, shift: true, previous })).toEqual({ kind: 'previous', planeId: 'rp-7', name: 'Wall 3, north face' });
    // Shift with no plane before: the face, as without it.
    expect(autoChoice({ face: wallFace, shift: true, previous: null })).toEqual({ kind: 'face', face: wallFace });
  });

  it('puts the point on the face\'s plane and asks the engine to reuse a plane lying there', () => {
    expect(onFacePlane(wallFace).y).toBeCloseTo(-0.125, 12);
    expect(facePlaneArgs(wallFace)).toEqual({ kind: 'plane', reuse: true, elementId: 'wall-12', point: [2, -0.125, 1.4], normal: [0, -1, 0] });
  });

  it('asks Studio for a body\'s flat face, then the named faces; a curved face or an edge is none', async () => {
    const hit = { nodeId: 'wall-12', point: wallFace.point, normal: { x: 0.001, y: -1, z: 0 } };
    call.mockImplementation((_m, p) => {
      const name = (p as { name: string }).name;
      return Promise.resolve(name === 'studio.faceAt' ? null : { normal: [0, -1, 0], outline: [[0, -0.125, 0], [6, -0.125, 0], [6, -0.125, 3]] });
    });
    const f = await flatFaceOf(hit);
    expect(f?.normal).toEqual({ x: 0, y: -1, z: 0 });
    expect(call.mock.calls.map((c) => (c[1] as { name: string }).name)).toEqual(['studio.faceAt', 'core.faceAt']);
    call.mockImplementation(() => Promise.resolve({ normal: [0, -1, 0], outline: [], curve: true }));
    call.mockImplementationOnce(() => Promise.resolve(null));
    expect(await flatFaceOf(hit)).toBeNull();
    expect(await flatFaceOf(null)).toBeNull();
  });

  it('picks the same face twice: the plane the engine answers the first time is the one answered again', async () => {
    const made = new Map<string, string>();
    call.mockImplementation((m, p) => {
      const args = (p as { command: string; args: { point: number[]; normal: number[] } }).args;
      // As the engine's reuse: the same plane (its normal and its offset along it) is one plane.
      const key = `${args.normal.join(',')}|${(args.point[0] * args.normal[0] + args.point[1] * args.normal[1] + args.point[2] * args.normal[2]).toFixed(4)}`;
      const reused = made.has(key);
      if (!reused) made.set(key, `rp-${made.size + 1}`);
      return Promise.resolve(m === 'doc.execute' ? { id: made.get(key), name: 'Wall 12, south face', ...(reused ? { reused: true } : {}) } : null);
    });
    const a = await planeOnFace(wallFace);
    const b = await planeOnFace({ ...wallFace, point: { x: 5, y: -0.12499998, z: 0.3 } });
    expect(a?.id).toBe('rp-1');
    expect(b?.id).toBe('rp-1');
    expect(made.size).toBe(1);
  });
});

describe('the auto plane in the work plane store', () => {
  it('is set as auto, keeps the plane before it, and Esc (clear) goes back to auto keeping it as the previous one', () => {
    setWorkPlane({ planeId: 'rp-1', name: 'Plane 1', cplane: true });
    setAutoPlane({ planeId: 'rp-2', name: 'Wall 12, south face' });
    expect(useWorkPlane.getState().plane).toMatchObject({ planeId: 'rp-2', auto: true });
    expect(useWorkPlane.getState().previous).toEqual({ planeId: 'rp-1', name: 'Plane 1' });
    clearWorkPlane();
    expect(useWorkPlane.getState().plane).toBeNull();
    expect(useWorkPlane.getState().previous).toEqual({ planeId: 'rp-2', name: 'Wall 12, south face' });
  });

  it('keys the cursor\'s face by its element and the way it faces', () => {
    expect(hitKey({ nodeId: 'w', point: { x: 0, y: 0, z: 0 }, normal: { x: 0, y: -1, z: 0 } })).toBe(hitKey({ nodeId: 'w', point: { x: 3, y: 0, z: 1 }, normal: { x: 0.001, y: -1, z: 0 } }));
    expect(hitKey({ nodeId: 'w', point: { x: 0, y: 0, z: 0 }, normal: { x: 1, y: 0, z: 0 } })).not.toBe(hitKey({ nodeId: 'w', point: { x: 0, y: 0, z: 0 }, normal: { x: 0, y: -1, z: 0 } }));
    expect(hitKey(null)).toBe('');
  });
});

/** In-app report #372: a line Studio's direct tools left on a face could not be constrained in 3D (picked on the level only). */
describe('a pick over a face takes the sketch on its plane', () => {
  it('finds a shape drafted on the face\'s plane within reach of the point, and nothing on another view or out of reach', () => {
    const node = (id: string, viewId: string, shape: Record<string, unknown>) => [id, { id, type: 'IfcAnnotation', name: id, props: { viewId, shape } }] as const;
    const nodes = new Map([
      node('a', 'top', { type: 'line', a: [-1.5, -1], b: [1.5, -0.7] }),
      node('b', 'plan:s', { type: 'line', a: [0, 0], b: [3, 0] }),
    ]) as unknown as Parameters<typeof draftNear>[3];
    expect(draftNear('top', { x: 0, y: -0.85 }, 0.05, nodes)).toBe(true);
    expect(draftNear('top', { x: 0, y: -0.5 }, 0.05, nodes)).toBe(false);
    expect(draftNear('top', { x: 1, y: 0 }, 0.05, nodes)).toBe(false);
    expect(draftNear('plan:s', { x: 1, y: 0.01 }, 0.05, nodes)).toBe(true);
  });
});
