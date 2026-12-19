import { describe, expect, it } from 'vitest';
import { followAction, readShow, showAction, storeyIndex } from './show';
import { cellRings, ringTriangles } from './edit';

describe('a shell shown by a script (decision 3776)', () => {
  it('reads the host\'s show event, dropping a step that is not a view', () => {
    expect(readShow({ type: 'show', what: 'shell', id: 's1', step: 'knives', storey: 'E1' })).toEqual({ id: 's1', step: 'knives', storey: 'E1' });
    expect(readShow({ type: 'show', what: 'shell', id: 's1', step: 'build' })).toEqual({ id: 's1', step: null, storey: null });
    // The three steps' own names too (decision 3845); the old ones stay, mapped where edit mode opens.
    expect(readShow({ type: 'show', what: 'shell', id: 's1', step: 'shape' })?.step).toBe('shape');
    expect(readShow({ type: 'show', what: 'shell', id: 's1', step: 'look' })?.step).toBe('look');
    for (const old of ['body', 'knives', 'rooms', 'roles', 'style', 'roof']) expect(readShow({ type: 'show', what: 'shell', id: 's1', step: old })?.step).toBe(old);
    expect(readShow({ type: 'show', what: 'layout', id: 's1' })).toBeNull();
    expect(readShow({ type: 'ask', what: 'shell', id: 's1' })).toBeNull();
    expect(readShow({ type: 'show', what: 'shell' })).toBeNull();
    expect(readShow(null)).toBeNull();
  });

  it('opens edit mode, follows the one open, switches from another with nothing unapplied, and never takes the user\'s draft', () => {
    expect(showAction(null, { shellId: null, dirty: false }, 's1')).toBe('enter');
    expect(showAction('Shell', { shellId: 's1', dirty: true }, 's1')).toBe('same');
    expect(showAction('Shell', { shellId: 's2', dirty: false }, 's1')).toBe('switch');
    expect(showAction('Shell', { shellId: 's2', dirty: true }, 's1')).toBe('keep');
    expect(showAction('Group', { shellId: null, dirty: false }, 's1')).toBe('busy');
  });

  it('reads the stored shell again as the script edits it, but keeps a draft with the user\'s own edits', () => {
    expect(followAction(true, false, true)).toBe('reload');
    expect(followAction(true, true, true)).toBe('keep');
    expect(followAction(true, false, false)).toBe('leave');
    expect(followAction(false, false, true)).toBeNull();
  });

  it('shows the storey asked, by id or name, else keeps the one shown', () => {
    const storeys = [{ storeyId: 'p', name: 'P' }, { storeyId: 'e1', name: 'E1' }, { storeyId: 'e2', name: 'E2' }];
    expect(storeyIndex(storeys, 'E1', null, 0)).toBe(1);
    expect(storeyIndex(storeys, 'e2', 'p', 0)).toBe(2);
    expect(storeyIndex(storeys, null, 'e1', 0)).toBe(1);
    // A storey the shell no longer reaches: the index it had, within the storeys left.
    expect(storeyIndex(storeys.slice(0, 2), 'E2', 'e2', 2)).toBe(1);
    expect(storeyIndex([], null, null, 3)).toBe(0);
  });
});

describe('how the body is cut, in 3D (decision 3776)', () => {
  const area = (t: number[]) => {
    let a = 0;
    for (let i = 0; i < t.length; i += 9) a += Math.abs((t[i + 3]! - t[i]!) * (t[i + 7]! - t[i + 1]!) - (t[i + 6]! - t[i]!) * (t[i + 4]! - t[i + 1]!)) / 2;
    return a;
  };

  it('fills a slice with its courtyard left open, at the cut\'s height', () => {
    const tri = ringTriangles([
      { points: [[0, 0], [12, 0], [12, 9], [0, 9]], hole: false },
      { points: [[4, 3], [4, 6], [8, 6], [8, 3]], hole: true },
    ], 1.2);
    expect(area(tri)).toBeCloseTo(108 - 12, 6);
    for (let i = 2; i < tri.length; i += 3) expect(tri[i]).toBe(1.2);
  });

  it('gives a cell\'s floor from its rectangles, or its own rings on a cut storey', () => {
    const rect = cellRings({ id: 'A.1', area: 12, seed: [1, 1], space: 'living', rects: [[0, 0, 4, 3]] });
    expect(area(ringTriangles(rect, 0))).toBeCloseTo(12, 6);
    const cut = cellRings({ id: 'A.1', area: 6, seed: [1, 1], space: null, rects: [], rings: [[[0, 0], [4, 0], [0, 3]]] });
    expect(cut).toEqual([{ points: [[0, 0], [4, 0], [0, 3]], hole: false }]);
    expect(area(ringTriangles(cut, 0))).toBeCloseTo(6, 6);
  });
});
