import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { fadesDrawing, inScope, pickableMarks, useScope } from '../../platform/scope';
import { pickAt } from '../planPick';
import { frameOfView, workPlaneView } from '../workPlane';
import { useWorkPlane } from './sketch3d';
import { enterSketchMode, flatView, leaveSketchMode, showsBoard, sketchScope, sketchScopeId } from './sketchMode';

const node = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

// A floor's outline sketch on a plan of its own (sketch mode), a wall beside it, the sketch's line, a wall profile's plane.
const nodes = new Map<string, NodeDto>([
  ['L1', node('L1', 'IfcBuildingStorey', { elevation: 3 })],
  ['board', node('board', 'LapinView', { kind: 'plan', storeyId: 'L1', sketch: true, outlineSketchOf: 'slab' })],
  ['plain', node('plain', 'LapinView', { kind: 'plan', storeyId: 'L1' })],
  ['plane', node('plane', 'LapinView', { kind: 'plane', sketch: true })],
  ['slab', node('slab', 'IfcSlab', {})],
  ['wall', node('wall', 'IfcWall', {})],
  ['line', node('line', 'IfcAnnotation', { viewId: 'board', shape: { type: 'line' } })],
]);

describe('every sketch board\'s sketch mode (forum topic 392)', () => {
  it('picks only what the board edits, its view and its drafts; the rest is snapped to only', () => {
    const s = sketchScope({ viewId: 'board', board: 'outline', subject: ['slab'], name: 'Floor', kind: 'Sketch' });
    expect(s.id).toBe(sketchScopeId('board'));
    expect(['slab', 'board', 'line'].map((id) => s.includes(nodes.get(id)!))).toEqual([true, true, true]);
    expect(s.includes(nodes.get('wall')!)).toBe(false);
    expect(s.holdsEsc?.()).toBe(true);
    enterSketchMode({ viewId: 'board', board: 'outline', subject: ['slab'], name: 'Floor', kind: 'Sketch' });
    expect(inScope('wall', nodes)).toBe(false);
    expect(inScope('line', nodes)).toBe(true);
    // Left (Finish or Cancel): the scope and the board's work plane go; another board's scope is left alone.
    useWorkPlane.setState({ plane: { planeId: 'board', name: 'board', before: [] } });
    leaveSketchMode('other');
    expect(useScope.getState().scope?.id).toBe('sketch:board');
    leaveSketchMode('board');
    expect(useScope.getState().scope).toBeNull();
    expect(useWorkPlane.getState().plane).toBeNull();
  });

  it('shows a plan\'s board flat on the plan, a plane\'s as a drawing; its own bar wherever it is shown', () => {
    expect(flatView('board', nodes)).toEqual({ view: 'plan', planViewId: 'board' });
    expect(flatView('plane', nodes)).toEqual({ view: 'drawing', drawingViewId: 'plane' });
    expect(showsBoard('board', { view: 'plan', planViewId: 'board', drawingViewId: null, plane: undefined })).toBe(true);
    expect(showsBoard('board', { view: '3d', planViewId: 'board', drawingViewId: null, plane: 'board' })).toBe(true);
    expect(showsBoard('board', { view: '3d', planViewId: 'board', drawingViewId: null, plane: undefined })).toBe(false);
    expect(showsBoard('plane', { view: 'plan', planViewId: 'plain', drawingViewId: 'plane', plane: undefined })).toBe(false);
  });

  it('draws in 3D on the level of a plan\'s board made the work plane, never on a plain plan made so', () => {
    const o = { selection: null, planViewId: 'plain', storeyId: 'L1' };
    expect(workPlaneView({ ...o, sketch: 'board' }, nodes)?.id).toBe('board');
    expect(frameOfView('board', nodes)?.origin.z).toBe(3);
    // A plain plan is not a sketch's work plane: the active storey's plan as before.
    expect(workPlaneView({ ...o, sketch: 'plain' }, nodes)?.id).toBe('plain');
  });
  it('draws the board\'s own lines at full ink and picks them on a plan\'s board (forum topic 430)', () => {
    // A new stair's sketch: nothing placed is its subject, its lines are the board's drafts, drawn by the engine as marks.
    const marks = [
      { id: 'line', segments: [0, 0, 5, 0] },
      { id: 'wall', segments: [0, 2, 5, 2] },
    ];
    expect(pickAt({ x: 2, y: 0.01 }, 0.1, [], nodes, pickableMarks(marks, nodes))?.id).toBe('line');
    enterSketchMode({ viewId: 'board', board: 'stair-sketch', subject: [], name: 'New stair', kind: 'Sketch' });
    const scope = useScope.getState().scope;
    // The board's line is picked; the rest (the wall) stays to snap to only.
    expect(pickableMarks(marks, nodes)?.map((m) => m.id)).toEqual(['line']);
    expect(pickAt({ x: 2, y: 0.01 }, 0.1, [], nodes, pickableMarks(marks, nodes))?.id).toBe('line');
    expect(pickAt({ x: 2, y: 2.01 }, 0.1, [], nodes, pickableMarks(marks, nodes))).toBeNull();
    // The engine draws the board's view with the rest halftone: not faded again there; another plan is faded by the scope.
    expect(fadesDrawing(scope, 'board')).toBe(false);
    expect(fadesDrawing(scope, 'plain')).toBe(true);
    expect(fadesDrawing(null, 'board')).toBe(false);
    leaveSketchMode('board');
    expect(pickableMarks(marks, nodes)?.length).toBe(2);
  });
});
