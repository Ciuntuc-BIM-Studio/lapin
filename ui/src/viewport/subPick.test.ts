import { beforeEach, describe, expect, it } from 'vitest';
import { FILTER_OFF, closeFilter, edgeReach, readFilter, samePick, setFilter, subLabel, useSubPick, wanted, type SubPick } from './subPick';

/** The 3D view's selection filter: faces, edges and boundaries (in-app idea #297, decision 3222). */
describe('the selection filter', () => {
  beforeEach(() => useSubPick.setState({ filter: { ...FILTER_OFF }, hover: null, picked: null }));

  it('reads what this computer kept, anything else all off', () => {
    expect(readFilter({ faces: true, edges: 'yes', ctrl: true })).toEqual({ faces: true, edges: false, boundaries: false, ctrl: true, open: false });
    expect(readFilter(null)).toEqual(FILTER_OFF);
    expect(readFilter('garbage')).toEqual(FILTER_OFF);
  });

  it('looks for the modes switched on, each by itself; with none, Ctrl held only when the user chose it', () => {
    expect(wanted(FILTER_OFF, false)).toBeNull();
    // Ctrl-click keeps adding to the selection unless Ctrl's hover is chosen.
    expect(wanted(FILTER_OFF, true)).toBeNull();
    expect(wanted({ ...FILTER_OFF, ctrl: true }, false)).toBeNull();
    expect(wanted({ ...FILTER_OFF, ctrl: true }, true)).toEqual({ faces: true, edges: true, boundaries: false });
    expect(wanted({ ...FILTER_OFF, edges: true }, false)).toEqual({ faces: false, edges: true, boundaries: false });
    expect(wanted({ ...FILTER_OFF, faces: true, boundaries: true }, true)).toEqual({ faces: true, edges: false, boundaries: true });
  });

  it('closed, every mode goes off with what was picked, Ctrl\'s choice kept', () => {
    setFilter({ faces: true, ctrl: true, open: true });
    useSubPick.setState({ picked: { kind: 'boundary', viewId: 'plan:s', outline: [], holes: [], normal: [0, 0, 1], area: 6 } });
    closeFilter();
    expect(useSubPick.getState().filter).toEqual({ ...FILTER_OFF, ctrl: true });
    expect(useSubPick.getState().picked).toBeNull();
  });

  it('takes an edge within a few pixels, and names what it picked', () => {
    // 200 px a metre: 8 px is 4 cm.
    expect(edgeReach(200)).toBeCloseTo(0.04, 9);
    expect(edgeReach(0)).toBe(0.05);
    const face: SubPick = { kind: 'face', id: 'b', name: 'Block', point: [0, 0, 1], normal: [0, 0, 1], outline: [[0, 0, 1], [1, 0, 1], [1, 1, 1]], side: 'top face' };
    expect(subLabel(face)).toBe('Block');
    const edge: SubPick = { kind: 'edge', id: 'b', name: 'Block', point: [0, 0, 1], normal: [0, 0, 1], a: [0, 0, 1], b: [3, 0, 1], length: 3 };
    expect(subLabel(edge, undefined, (m) => `${m} m`)).toBe('Block · 3 m');
    expect(subLabel({ kind: 'boundary', viewId: 'plan:s', outline: [], holes: [], normal: [0, 0, 1], area: 6 }, (a) => `${a} m²`)).toBe('6 m²');
    expect(samePick(face, { ...face, point: [0.5, 0.5, 1] })).toBe(true);
    expect(samePick(face, edge)).toBe(false);
    expect(samePick(null, null)).toBe(true);
  });
});
