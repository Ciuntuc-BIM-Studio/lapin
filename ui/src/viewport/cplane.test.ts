/** CPLANE, the work plane by one command (docs/plan-unified-modelling.md §4.2, stage U2, decision 3801). */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const call = vi.fn((_m: string, _p?: unknown): Promise<unknown> => Promise.resolve(null));
// The edits and questions sent, as the engine would get them (doc.execute, doc.query).
vi.mock('../engine/session', async (orig) => ({
  ...(await orig<typeof import('../engine/session')>()),
  execute: (command: string, args: Record<string, unknown> = {}) => call('doc.execute', { command, args }),
  query: (name: string, args: Record<string, unknown> = {}) => call('doc.query', { name, args }),
}));

import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { findCommand, type Step } from './cad/session';
import { cplane } from './cplane';
import { useCamera } from './camera';
import { useWorkPlane } from './sketch/sketch3d';

const node = (id: string, type: string, name: string, props: Record<string, unknown>): NodeDto => ({ id, type, name, props } as unknown as NodeDto);
const nodes = new Map<string, NodeDto>([
  ['s1', node('s1', 'IfcBuildingStorey', 'Ground floor', { elevation: 0 })],
  ['south', node('south', 'LapinView', 'South elevation', { kind: 'elevation', direction: 'south' })],
  ['rp-a', node('rp-a', 'LapinView', 'Plane A', { kind: 'plane', x: 0, y: 0, z: 1, bearing: 0, tilt: 90, spin: 0 })],
  ['rp-b', node('rp-b', 'LapinView', 'Front', { kind: 'plane', x: 0, y: 0, z: 0, bearing: -90, tilt: 0, spin: 0 })],
]);

/** The `view.create` arguments sent, in order. */
const created = () => call.mock.calls.filter((c) => c[0] === 'doc.execute' && (c[1] as { command: string }).command === 'view.create').map((c) => (c[1] as { args: Record<string, unknown> }).args);
const answer = (id: string, name: string, reused = false) => call.mockImplementation((m) => Promise.resolve(m === 'doc.execute' ? { id, name, ...(reused ? { reused } : {}) } : null));
const kw = (s: unknown, k: string) => (s as Step).keywords![k]();

beforeEach(() => {
  useSession.setState({ nodes, info: null } as never);
  useUi.setState({ view: '3d', selection: null, selected: [], storeyId: 's1', planViewId: null });
  useWorkPlane.setState({ plane: null, previous: null });
});
afterEach(() => { call.mockReset(); call.mockImplementation(() => Promise.resolve(null)); });

describe('CPLANE', () => {
  it('is a command, by its words and Rhino\'s', () => {
    expect(findCommand('CPLANE')?.label).toBe('Work plane');
    expect(findCommand('wp')).toBe(findCommand('CPLANE'));
    expect(findCommand('CPlane')).toBe(findCommand('CPLANE'));
    // UCS keeps its meaning in plans.
    expect(findCommand('UCS')).not.toBe(findCommand('CPLANE'));
  });

  it('by 3 points: the three clicks in 3D make (or find) the plane, which becomes the work plane', async () => {
    answer('rp-9', 'Plane 9');
    let s = await kw(cplane(), '3') as Step;
    expect(s.prompt).toMatch(/^Origin of the plane/);
    s = await s.model!({ id: 'w1', point: { x: 0, y: 0, z: 1 }, normal: { x: 0, y: 0, z: 1 } }) as Step;
    s = await s.model!({ id: null, point: { x: 2, y: 0, z: 1 }, normal: null }) as Step;
    expect(await s.model!({ id: null, point: { x: 0, y: 3, z: 1 }, normal: null })).toBeNull();
    expect(created()).toEqual([{ kind: 'plane', reuse: true, points: [[0, 0, 1], [2, 0, 1], [0, 3, 1]] }]);
    expect(useWorkPlane.getState().plane).toMatchObject({ planeId: 'rp-9', name: 'Plane 9', cplane: true });
  });

  it('by face: a flat face clicked gives its plane, found again if made before', async () => {
    call.mockImplementation((m, p) => {
      if (m === 'doc.query') return Promise.resolve((p as { name: string }).name === 'studio.faceAt' ? { normal: [1, 0, 0], outline: [[2, 0, 0], [2, 2, 0], [2, 2, 2]] } : null);
      return Promise.resolve({ id: 'rp-a', name: 'Cube, east face', reused: true });
    });
    const s = kw(cplane(), 'F') as Step;
    expect(s.prompt).toBe('Click a flat face in the 3D view');
    expect(await s.model!({ id: 'cube', point: { x: 2.00001, y: 1, z: 1 }, normal: { x: 1, y: 0, z: 0 } })).toBeNull();
    expect(created()).toEqual([{ kind: 'plane', reuse: true, elementId: 'cube', point: [2, 1, 1], normal: [1, 0, 0] }]);
    expect(useWorkPlane.getState().plane).toMatchObject({ planeId: 'rp-a', cplane: true });
    // Empty space: no face, asked again.
    call.mockReset();
    const again = await s.model!({ id: null, point: { x: 9, y: 9, z: 0 }, normal: null }) as Step;
    expect(again.prompt).toBe('Click a flat face in the 3D view');
    expect(created()).toEqual([]);
  });

  it('by view: in 3D a plane square to the camera through its target; in a 2D view the view\'s own plane, opened', async () => {
    answer('rp-v', 'Plane 5');
    useCamera.setState({ azimuth: Math.PI / 2, pitch: 0, target: { x: 1, y: 2, z: 3 } });
    await kw(cplane(), 'V');
    const [a] = created();
    expect(a.point).toEqual([1, 2, 3]);
    expect((a.normal as number[])[1]).toBeCloseTo(-1, 9);
    expect(useWorkPlane.getState().plane?.planeId).toBe('rp-v');
    call.mockClear();
    useUi.setState({ view: 'drawing', drawingViewId: 'south' });
    await kw(cplane(), 'V');
    expect(created()).toEqual([{ kind: 'plane', reuse: true, fromView: 'south' }]);
    expect(useUi.getState().drawingViewId).toBe('rp-v');
  });

  it('by elevation: the elevation looking that way, its plane read where it is drawn', async () => {
    answer('rp-e', 'Plane 6');
    await kw(kw(cplane(), 'E'), 'S');
    expect(created()).toEqual([{ kind: 'plane', reuse: true, fromView: 'south' }]);
    call.mockClear();
    expect(await kw(kw(cplane(), 'E'), 'N')).toBeNull();
    expect(created()).toEqual([]);
  });

  it('world: Top is the storey\'s level, Front and Right planes through the origin', async () => {
    await kw(kw(cplane(), 'W'), 'T');
    expect(useWorkPlane.getState().plane).toMatchObject({ planeId: 'plan:s1', name: 'Ground floor', cplane: true });
    answer('rp-b', 'Front', true);
    await kw(kw(cplane(), 'W'), 'F');
    answer('rp-r', 'Right');
    await kw(kw(cplane(), 'W'), 'R');
    expect(created()).toEqual([
      { kind: 'plane', reuse: true, name: 'Front', point: [0, 0, 0], normal: [0, -1, 0] },
      { kind: 'plane', reuse: true, name: 'Right', point: [0, 0, 0], normal: [1, 0, 0] },
    ]);
  });

  it('named, previous and auto: a plane of the project by name or number, the one before, none', async () => {
    const n = kw(cplane(), 'N') as Step;
    expect(n.want).toBe('text');
    n.text!('2');
    expect(useWorkPlane.getState().plane).toMatchObject({ planeId: 'rp-b', name: 'Front' });
    (kw(cplane(), 'N') as Step).text!('plane a');
    expect(useWorkPlane.getState().plane?.planeId).toBe('rp-a');
    kw(cplane(), 'P');
    expect(useWorkPlane.getState().plane?.planeId).toBe('rp-b');
    // Enter (Auto): no plane named; the next first point chooses.
    cplane().enter!();
    expect(useWorkPlane.getState().plane).toBeNull();
    expect(created()).toEqual([]);
  });

  it('offset: parallel to the plane drawn on now', async () => {
    answer('rp-o', 'Plane 7');
    useWorkPlane.setState({ plane: { planeId: 'rp-a', name: 'Plane A', before: [], cplane: true }, previous: null });
    await (kw(cplane(), 'O') as Step).value!(0.6);
    expect(created()).toEqual([{ kind: 'plane', reuse: true, fromView: 'rp-a', offset: 0.6 }]);
  });
});
