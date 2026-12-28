/** Folding the engine's diffs into the session, with the socket client mocked. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Diff, NodeDto, RelationDto, RenderItem } from './protocol';

vi.mock('./client', () => ({
  EngineClient: class { onDiff() {} onStatus() {} start() {} call() { return Promise.resolve(null); } },
  engineUrl: () => Promise.resolve('ws://test'),
  LONG_TIMEOUT_MS: 1,
}));

import { applyDiff, useSession } from './session';
import { useUi } from '../app/store';

const node = (id: string, type = 'IfcWall', name = id): NodeDto => ({ id, type, name, parentId: null, px: 0, py: 0 } as unknown as NodeDto);
const rel = (id: string): RelationDto => ({ id, class: 'IfcRelAggregates', relating: 'a', related: ['b'] });
const item = (nodeId: string): RenderItem => ({ nodeId } as unknown as RenderItem);
const diff = (d: Partial<Diff>): Diff => ({
  version: 1, reset: false, nodes: [], removedNodes: [], render: [], renderRemoved: [], relations: [], removedRelations: [],
  state: { canUndo: false, canRedo: false, undoLabel: null, redoLabel: null, dirty: false, path: null, nodeCount: 0, edgeCount: 0 },
  ...d,
});
const ids = (m: Map<string, unknown>) => [...m.keys()].sort();

beforeEach(() => {
  useSession.setState({ nodes: new Map(), relations: new Map(), render: new Map(), meshes: new Map(), doc: null, version: -1 });
  useUi.setState({ selection: null, selected: [], storeyId: null, wallTypeId: null, slabTypeId: null, doorTypeId: null, windowTypeId: null });
});

describe('applyDiff', () => {
  it('a reset replaces everything; an incremental diff adds, replaces and removes', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('a'), node('b')], relations: [rel('r1')], render: [item('a'), item('b')] }));
    expect(ids(useSession.getState().nodes)).toEqual(['a', 'b']);
    applyDiff(diff({ version: 2, nodes: [node('b', 'IfcWall', 'renamed'), node('c')], removedNodes: ['a'], removedRelations: ['r1'], relations: [rel('r2')], render: [item('c')], renderRemoved: ['a'] }));
    const s = useSession.getState();
    expect(ids(s.nodes)).toEqual(['b', 'c']);
    expect(s.nodes.get('b')!.name).toBe('renamed');
    expect(ids(s.relations)).toEqual(['r2']);
    expect(ids(s.render)).toEqual(['b', 'c']);
    expect(s.version).toBe(2);
    applyDiff(diff({ version: 3, reset: true, nodes: [node('z')] }));
    expect(ids(useSession.getState().nodes)).toEqual(['z']);
    expect(useSession.getState().render.size).toBe(0);
  });

  it('makes new maps but keeps the nodes it does not touch as they were', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('a'), node('b')] }));
    const before = useSession.getState().nodes;
    applyDiff(diff({ version: 2, nodes: [node('b', 'IfcWall', 'x')] }));
    const after = useSession.getState().nodes;
    expect(after).not.toBe(before);
    expect(after.get('a')).toBe(before.get('a'));
  });

  it('skips a diff no newer than what is shown, but never a reset', () => {
    applyDiff(diff({ version: 5, reset: true, nodes: [node('a')] }));
    applyDiff(diff({ version: 5, nodes: [node('late')] }));
    applyDiff(diff({ version: 3, removedNodes: ['a'] }));
    expect(ids(useSession.getState().nodes)).toEqual(['a']);
    expect(useSession.getState().version).toBe(5);
    applyDiff(diff({ version: 2, reset: true, nodes: [node('b')] }));
    expect(ids(useSession.getState().nodes)).toEqual(['b']);
    expect(useSession.getState().version).toBe(2);
  });

  it('prunes a selection the edit took away, keeping a grid axis while its grid lives', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('a'), node('b'), node('g', 'IfcGrid')] }));
    useUi.setState({ selection: 'a', selected: ['a', 'b', 'g#A', 'h#1'] });
    applyDiff(diff({ version: 2, removedNodes: ['a'] }));
    expect(useUi.getState().selection).toBeNull();
    expect(useUi.getState().selected).toEqual(['b', 'g#A']);
    useUi.setState({ selection: 'g#A' });
    applyDiff(diff({ version: 3, nodes: [node('c')] }));
    expect(useUi.getState().selection).toBe('g#A');
    applyDiff(diff({ version: 4, removedNodes: ['g'] }));
    expect(useUi.getState().selection).toBeNull();
    expect(useUi.getState().selected).toEqual(['b']);
  });

  it('forgets a storey and the tools\' types that went', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('s', 'IfcBuildingStorey'), node('wt', 'IfcWallType'), node('st', 'IfcSlabType'), node('dt', 'IfcDoorType'), node('wn', 'IfcWindowType')] }));
    useUi.setState({ storeyId: 's', wallTypeId: 'wt', slabTypeId: 'st', doorTypeId: 'dt', windowTypeId: 'wn' });
    applyDiff(diff({ version: 2, removedNodes: ['wt', 'dt'] }));
    let ui = useUi.getState();
    expect([ui.storeyId, ui.wallTypeId, ui.slabTypeId, ui.doorTypeId, ui.windowTypeId]).toEqual(['s', null, 'st', null, 'wn']);
    applyDiff(diff({ version: 3, removedNodes: ['s', 'st', 'wn'] }));
    ui = useUi.getState();
    expect([ui.storeyId, ui.slabTypeId, ui.windowTypeId]).toEqual([null, null, null]);
  });

  it('forgets the stair, ceiling and curtain wall types, the roof being configured and an inset\'s view that went', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('sa', 'IfcStairType'), node('ce', 'IfcCoveringType'), node('cw', 'IfcCurtainWallType'), node('r', 'IfcRoof'), node('v', 'IfcAnnotation')] }));
    useUi.setState({ stairTypeId: 'sa', ceilingTypeId: 'ce', curtainTypeId: 'cw', roofId: 'r', insetAt: { viewId: 'v', x: 0, y: 0 } });
    applyDiff(diff({ version: 2, removedNodes: ['sa', 'ce', 'cw', 'r', 'v'] }));
    const ui = useUi.getState();
    expect([ui.stairTypeId, ui.ceilingTypeId, ui.curtainTypeId, ui.roofId, ui.insetAt]).toEqual([null, null, null, null, null]);
  });
});

describe('the tools\' types that went (audit 28.12.2026)', () => {
  it('forgets the curtain system type the tool draws with when it is deleted or its making undone', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('cs', 'LapinCurtainSystemType')] }));
    useUi.setState({ curtainSystemTypeId: 'cs' });
    applyDiff(diff({ version: 2, removedNodes: ['cs'] }));
    // Kept, the Curtain system tool sent the dead id with every system drawn, and the engine refused each.
    expect(useUi.getState().curtainSystemTypeId).toBeNull();
  });
});

describe('applyDiff over parts and shared meshes (docs/plan-instancing.md)', () => {
  const mesh = (id: string) => ({ id, parts: [], box: new Float32Array(6) });
  const inst = (nodeId: string, m: string): RenderItem => ({ nodeId, instance: { mesh: m, matrix: new Float32Array(12) } } as unknown as RenderItem);
  it('a big snapshot in parts: the first resets, the next ones add, in order', () => {
    applyDiff(diff({ version: 1, reset: true, nodes: [node('old')], render: [item('old')] }));
    applyDiff(diff({ version: 5, reset: true, nodes: [node('a')], render: [inst('a', 'm')], meshes: [mesh('m')] }));
    applyDiff(diff({ version: 6, nodes: [node('b')], render: [inst('b', 'm')] }));
    applyDiff(diff({ version: 7, nodes: [node('c')], render: [inst('c', 'm')] }));
    const s = useSession.getState();
    expect(ids(s.nodes)).toEqual(['a', 'b', 'c']);
    expect(ids(s.render)).toEqual(['a', 'b', 'c']);
    expect(ids(s.meshes)).toEqual(['m']);
    expect(s.version).toBe(7);
    // A part arriving late (an older version) is skipped.
    applyDiff(diff({ version: 6, nodes: [node('late')] }));
    expect(useSession.getState().nodes.has('late')).toBe(false);
  });
  it('meshes come and go with their diffs; a diff without them keeps the map as it is', () => {
    applyDiff(diff({ version: 1, reset: true, meshes: [mesh('m'), mesh('n')] }));
    const before = useSession.getState().meshes;
    applyDiff(diff({ version: 2, nodes: [node('a')] }));
    expect(useSession.getState().meshes).toBe(before);
    applyDiff(diff({ version: 3, meshesRemoved: ['n'] }));
    expect(ids(useSession.getState().meshes)).toEqual(['m']);
    applyDiff(diff({ version: 4, reset: true }));
    expect(useSession.getState().meshes.size).toBe(0);
  });
  it('a part sent as a reference (decision 3472) reads its mesh, sent in an earlier part of the same snapshot', () => {
    const f = (...v: number[]) => Float32Array.from(v);
    const shared = { id: 'part:7', box: f(0, 0, 0, 1, 1, 0), parts: [{ name: 'Bar 1', color: '#c00', positions: f(0, 0, 0, 1, 0, 0, 0, 1, 0), normals: f(0, 0, 1, 0, 0, 1, 0, 0, 1), indices: Int32Array.from([0, 1, 2]), edges: f() }] };
    const bar = { nodeId: 'b', parts: [{ name: 'Bar 2', color: '#0c0', positions: f(), normals: f(), indices: Int32Array.from([]), edges: f(), of: { mesh: 'part:7', part: 0, matrix: f(1, 0, 0, 0, 1, 0, 0, 0, 1, 2, 0, 0) } }] } as unknown as RenderItem;
    applyDiff(diff({ version: 10, reset: true, meshes: [shared] }));
    applyDiff(diff({ version: 11, nodes: [node('b', 'IfcReinforcingBar')], render: [bar] }));
    const p = useSession.getState().render.get('b')!.parts![0];
    expect(Array.from(p.positions)).toEqual([2, 0, 0, 3, 0, 0, 2, 1, 0]);
    expect(p.indices).toBe(shared.parts[0].indices);
    expect(p.name).toBe('Bar 2');
  });
});

/** A refused edit's banner (the film findings of 06.12.2026): it does not stay on screen through later work. */
describe('the error banner', () => {
  it('clears after a while, on another selection, and a newer error starts its own time', async () => {
    const { ERROR_SHOWN_MS } = await import('./session');
    vi.useFakeTimers();
    try {
      useSession.setState({ error: 'A new parameter needs its kind' });
      vi.advanceTimersByTime(ERROR_SHOWN_MS - 1);
      expect(useSession.getState().error).toBe('A new parameter needs its kind');
      useSession.setState({ error: 'Another refusal' });
      vi.advanceTimersByTime(ERROR_SHOWN_MS - 1);
      expect(useSession.getState().error).toBe('Another refusal');
      vi.advanceTimersByTime(1);
      expect(useSession.getState().error).toBeNull();
      useSession.setState({ error: 'Refused' });
      useUi.setState({ selection: 'w1', selected: ['w1'] });
      expect(useSession.getState().error).toBeNull();
    } finally { vi.useRealTimers(); }
  });

  it('a second refusal with the same words is a refusal too: its banner gets its own time, and the cells hear of it (audit 28.12.2026)', async () => {
    const { ERROR_SHOWN_MS, failed } = await import('./session');
    vi.useFakeTimers();
    try {
      failed(new Error('The height is more than zero.'));
      const first = useSession.getState().refusals;
      vi.advanceTimersByTime(ERROR_SHOWN_MS - 1000);
      // Another value typed, refused with the same sentence a second before the first banner would go.
      failed(new Error('The height is more than zero.'));
      expect(useSession.getState().refusals).not.toBe(first);
      vi.advanceTimersByTime(2000);
      expect(useSession.getState().error).toBe('The height is more than zero.');
      vi.advanceTimersByTime(ERROR_SHOWN_MS);
      expect(useSession.getState().error).toBeNull();
    } finally { vi.useRealTimers(); }
  });
});
