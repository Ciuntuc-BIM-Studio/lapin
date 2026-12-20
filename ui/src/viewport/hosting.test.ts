/** Hosted or free (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802): DISSOCIATE, REHOST and the Properties row. */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const call = vi.fn((_m: string, _p?: unknown): Promise<unknown> => Promise.resolve(null));
vi.mock('../engine/session', async (orig) => ({
  ...(await orig<typeof import('../engine/session')>()),
  execute: (command: string, args: Record<string, unknown> = {}) => call('doc.execute', { command, args }),
  query: (name: string, args: Record<string, unknown> = {}) => call('doc.query', { name, args }),
}));

import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { findCommand, type Step } from './cad/session';
import { hostingOf, isFreePlane, listedPlanes, rehostStep } from './hosting';
import { referencePlanes } from './cplane';
import { itemOf } from '../shell/browserSets';

const node = (id: string, type: string, name: string, props: Record<string, unknown>): NodeDto => ({ id, type, name, props } as unknown as NodeDto);
const nodes = new Map<string, NodeDto>([
  ['w1', node('w1', 'IfcWall', 'Wall 12', {})],
  ['face', node('face', 'LapinView', 'Wall 12, south face', { kind: 'plane', onFace: 'w1', host: { id: 'w1', face: 'Face.Right', label: 'Right face' } })],
  ['named', node('named', 'LapinView', 'Plane 2', { kind: 'plane' })],
  ['free', node('free', 'LapinView', 'Wall 12, south face, let go', { kind: 'plane', free: true })],
  ['d1', node('d1', 'IfcAnnotation', 'Polygon 1', { viewId: 'face' })],
  ['d2', node('d2', 'IfcAnnotation', 'Polygon 2', { viewId: 'free' })],
  ['d3', node('d3', 'IfcAnnotation', 'Line 1', { viewId: 'plan:s1' })],
  ['s1', node('s1', 'IfcBuildingElementProxy', 'Extrude 1', { operation: 'extrude', profile: 'd1' })],
  ['c1', node('c1', 'IfcColumn', 'Column 1', { lockedTo: { kind: 'plane', id: 'named' } })],
  ['c2', node('c2', 'IfcColumn', 'Column 2', { lockedTo: { kind: 'face', id: 'w1', face: 'Face.Left', label: 'Left face' } })],
]);
const sent = (command: string) => call.mock.calls.filter((c) => c[0] === 'doc.execute' && (c[1] as { command: string }).command === command).map((c) => (c[1] as { args: Record<string, unknown> }).args);

beforeEach(() => {
  useSession.setState({ nodes } as never);
  useUi.setState({ view: '3d', selection: null, selected: [] });
});
afterEach(() => { call.mockReset(); call.mockImplementation(() => Promise.resolve(null)); });

describe('where a node is hosted', () => {
  it('names a face plane\'s element and face, a sketch\'s and a solid\'s plane, a linked element\'s target', () => {
    expect(hostingOf(nodes.get('face')!, nodes)).toEqual({ kind: 'plane', host: { id: 'w1', name: 'Wall 12', face: 'Right face' }, lost: false });
    expect(hostingOf(nodes.get('named')!, nodes)).toEqual({ kind: 'plane', host: null, lost: false });
    expect(hostingOf(nodes.get('d1')!, nodes)).toEqual({ kind: 'sketch', plane: { id: 'face', name: 'Wall 12, south face' }, free: false, hosted: true });
    expect(hostingOf(nodes.get('s1')!, nodes)).toEqual({ kind: 'sketch', plane: { id: 'face', name: 'Wall 12, south face' }, free: false, hosted: true });
    expect(hostingOf(nodes.get('d2')!, nodes)).toMatchObject({ kind: 'sketch', free: true });
    expect(hostingOf(nodes.get('c1')!, nodes)).toEqual({ kind: 'element', target: 'Plane 2' });
    // Locked to a wall's side by Align in 3D (decision 4150).
    expect(hostingOf(nodes.get('c2')!, nodes)).toEqual({ kind: 'element', target: 'Wall 12 · Left face' });
    // A plan's drawing is the plan's own: no row.
    expect(hostingOf(nodes.get('d3')!, nodes)).toBeNull();
    expect(hostingOf(nodes.get('w1')!, nodes)).toBeNull();
  });

  it('leaves the free planes Dissociate makes out of every list of planes', () => {
    expect(isFreePlane(nodes.get('free'))).toBe(true);
    expect(listedPlanes(nodes).map((n) => n.id)).toEqual(['face', 'named']);
    expect(referencePlanes(nodes).map((n) => n.id)).toEqual(['face', 'named']);
    expect(itemOf(nodes.get('free')!)).toBeNull();
    expect(itemOf(nodes.get('named')!)?.kind).toBe('plane');
  });
});

describe('DISSOCIATE and REHOST', () => {
  it('are words of the command line, with Rhino-style names', () => {
    expect(findCommand('DISSOCIATE')?.names).toContain('DISSOCIATE');
    expect(findCommand('LetGo')).toBe(findCommand('DISSOCIATE'));
    expect(findCommand('REHOST')?.names).toContain('REHOST');
    expect(findCommand('hoston')).toBe(findCommand('REHOST'));
  });

  it('lets the selection go in one command', async () => {
    useUi.setState({ selected: ['s1', 'face'] });
    findCommand('DISSOCIATE')!.start();
    await Promise.resolve();
    expect(sent('studio.dissociate')).toEqual([{ ids: ['s1', 'face'] }]);
  });

  it('hosts on a plane typed by name, or projected with the keyword', async () => {
    const step = rehostStep(['d2']);
    await step.text!('plane 2');
    expect(sent('studio.rehost')).toEqual([{ ids: ['d2'], planeId: 'named' }]);
    const projected = step.keywords!.P() as Step;
    expect(projected.prompt).toContain('Project: on');
    await projected.text!('1');
    expect(sent('studio.rehost')[1]).toEqual({ ids: ['d2'], planeId: 'face', project: true });
  });

  it('hosts on a face clicked in 3D (its flat face found, the face\'s plane made there)', async () => {
    call.mockImplementation((m, p) => Promise.resolve(m === 'doc.query' && (p as { name: string }).name === 'studio.faceAt' ? { normal: [0, -1, 0], outline: [[0, -0.1, 0], [6, -0.1, 0], [6, -0.1, 3]] } : null));
    await rehostStep(['d2']).model!({ id: 'w1', point: { x: 1, y: -0.1, z: 1 }, normal: { x: 0, y: -1, z: 0 } });
    expect(sent('studio.rehost')).toEqual([{ ids: ['d2'], face: { id: 'w1', point: [1, -0.1, 1], normal: [0, -1, 0] } }]);
  });
});
