import { beforeEach, describe, expect, it, vi } from 'vitest';
import { useUi } from '../../app/store';
import { useSubPick } from '../../viewport/subPick';
import { beginSubMove, dropAfter, refusalShown, signedTarget, subTargetKey, useSubMove, type SubMoveAfter } from './subMoveStore';
import { useGizmoAxis } from '../../viewport/gizmoModel';
import type { SubPick } from '../../viewport/subPick';

// The engine's star never comes here: the move stays as begun, which is what is looked at.
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<object>()), query: () => new Promise(() => {}) }));

/** The hint after a sub-move and the refusal shown while one runs (a tutorial film's finds, 01.01.2027). */
const after: SubMoveAfter = { id: 'box', picks: [], by: [0, 0, 1], fold: 'auto', at: { x: 0, y: 0, z: 1 }, text: '', version: 3 };

describe('the hint after a sub-move (Type a distance to change it)', () => {
  beforeEach(() => {
    useSubMove.setState({ job: null, after: { ...after } });
    useSubPick.setState({ picked: null, also: [], hover: null });
    useUi.setState({ tool: null, view: '3d', selected: [], selection: null });
  });
  it('stays while nothing else happens, a value typed into it included', () => {
    useSubMove.setState((s) => ({ after: { ...s.after!, text: '2' } }));
    useSubPick.setState({ hover: null, also: [] });
    useUi.setState({ selected: [] });
    expect(useSubMove.getState().after?.text).toBe('2');
  });
  it('goes at the next pick', () => {
    useSubPick.setState({ picked: { kind: 'face', id: 'box', outline: [], normal: [0, 0, 1] } as never });
    expect(useSubMove.getState().after).toBeNull();
  });
  it('goes when a tool begins, the selection changes or the view does', () => {
    useUi.setState({ tool: 'studio.sketch.line' });
    expect(useSubMove.getState().after).toBeNull();
    useSubMove.setState({ after: { ...after } });
    useUi.setState({ selected: ['wall'] });
    expect(useSubMove.getState().after).toBeNull();
    useSubMove.setState({ after: { ...after } });
    useUi.setState({ view: 'plan' });
    expect(useSubMove.getState().after).toBeNull();
  });
  it('goes by dropAfter (a click in the view, Esc)', () => {
    dropAfter();
    expect(useSubMove.getState().after).toBeNull();
  });
});

describe('a refusal shown while moving', () => {
  const job = { lock: null, text: '', held: false, rested: null as string | null, fold: 'auto' as const };
  it('waits, in a free drag, for the pointer to rest on the move', () => {
    expect(refusalShown(job, [5, 9, -4])).toBe(false);
    expect(refusalShown({ ...job, rested: '1,0,0|auto' }, [5, 9, -4])).toBe(false);
    expect(refusalShown({ ...job, rested: '5,9,-4|auto' }, [5, 9, -4])).toBe(true);
  });
  it('is shown at once for a move held to an axis, typed or held', () => {
    expect(refusalShown({ ...job, lock: { axis: 'z' } as never }, [0, 0, -3])).toBe(true);
    expect(refusalShown({ ...job, text: '-3' }, [0, 0, -3])).toBe(true);
    expect(refusalShown({ ...job, held: true }, [0, 0, -3])).toBe(true);
  });
});

describe('a move held on a gizmo axis (Blender\'s way, the owner\'s request of 01.01.2027)', () => {
  const corner: SubPick = { kind: 'vertex', id: 'box', name: 'Box', point: [3, 0, 1.5], normal: [0, 0, 1], normals: [[0, 0, 1], [1, 0, 0], [0, -1, 0]] };
  const m = (t: string) => (/^-?\d+(\.\d+)?$/.test(t) ? Number(t) : null);
  beforeEach(() => { useSubMove.setState({ job: null, after: null }); useGizmoAxis.setState({ active: null }); useSubPick.setState({ picked: corner, also: [], hover: null }); });
  it('a typed distance goes along the axis, signed, from the base, whatever the pointer', () => {
    const base = { x: 3, y: 0, z: 1.5 };
    expect(signedTarget({ base, lock: { axis: 'blue' }, text: '0.5', signed: true }, m)).toEqual({ x: 3, y: 0, z: 2 });
    expect(signedTarget({ base, lock: { axis: 'red' }, text: '-1', signed: true }, m)).toEqual({ x: 2, y: 0, z: 1.5 });
    // Not held on the gizmo, nothing typed, or a vector typed: the drag's own reading.
    expect(signedTarget({ base, lock: { axis: 'blue' }, text: '0.5' }, m)).toBeNull();
    expect(signedTarget({ base, lock: { axis: 'blue' }, text: '', signed: true }, m)).toBeNull();
    expect(signedTarget({ base, lock: null, text: '0.5', signed: true }, m)).toBeNull();
    expect(signedTarget({ base, lock: { axis: 'blue' }, text: '0,0,1', signed: true }, m)).toBeNull();
  });
  it('Move begun with the arrow active is held on its axis, and the active axis is used up', () => {
    useGizmoAxis.setState({ active: { target: subTargetKey([corner]), handle: { kind: 'move', axis: 'z' }, local: false, text: '' } });
    void beginSubMove([corner]);
    expect(useSubMove.getState().job?.lock).toEqual({ axis: 'blue' });
    expect(useSubMove.getState().job?.signed).toBe(true);
    expect(useGizmoAxis.getState().active).toBeNull();
  });
  it('an active axis of another pick is not taken; an explicit lock wins; a typed value begins held', () => {
    useGizmoAxis.setState({ active: { target: 'sub:other', handle: { kind: 'move', axis: 'x' }, local: false, text: '' } });
    void beginSubMove([corner]);
    expect(useSubMove.getState().job?.lock).toBeNull();
    useSubMove.setState({ job: null });
    void beginSubMove([corner], { lock: { axis: 'green' }, text: '2', signed: true });
    expect(useSubMove.getState().job).toMatchObject({ lock: { axis: 'green' }, text: '2', held: true, signed: true });
  });
});
