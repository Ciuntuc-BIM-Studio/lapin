import { beforeEach, describe, expect, it } from 'vitest';
import { useUi } from '../../app/store';
import { useSubPick } from '../../viewport/subPick';
import { dropAfter, refusalShown, useSubMove, type SubMoveAfter } from './subMoveStore';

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
