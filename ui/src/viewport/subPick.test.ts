import { beforeEach, describe, expect, it } from 'vitest';
import { FILTER_OFF, allPicked, closeFilter, edgeReach, movable, pickOf, withPick, readFilter, samePick, setFilter, subLabel, useSubPick, vertexReach, wanted, type SubPick } from './subPick';

/** The 3D view's selection filter: faces, edges and boundaries (in-app idea #297, decision 3222). */
describe('the selection filter', () => {
  beforeEach(() => useSubPick.setState({ filter: { ...FILTER_OFF }, hover: null, picked: null }));

  it('reads what this computer kept, anything else all off', () => {
    expect(readFilter({ faces: true, edges: 'yes', ctrl: true })).toEqual({ faces: true, edges: false, vertices: false, boundaries: false, ctrl: true, open: false });
    expect(readFilter({ vertices: true }).vertices).toBe(true);
    expect(readFilter(null)).toEqual(FILTER_OFF);
    expect(readFilter('garbage')).toEqual(FILTER_OFF);
  });

  it('looks for the modes switched on, each by itself; with none, Ctrl held only when the user chose it', () => {
    expect(wanted(FILTER_OFF, false)).toBeNull();
    // Ctrl-click keeps adding to the selection unless Ctrl's hover is chosen.
    expect(wanted(FILTER_OFF, true)).toBeNull();
    expect(wanted({ ...FILTER_OFF, ctrl: true }, false)).toBeNull();
    expect(wanted({ ...FILTER_OFF, ctrl: true }, true)).toEqual({ faces: true, edges: true, vertices: true, boundaries: false });
    expect(wanted({ ...FILTER_OFF, edges: true }, false)).toEqual({ faces: false, edges: true, vertices: false, boundaries: false });
    expect(wanted({ ...FILTER_OFF, vertices: true }, false)).toEqual({ faces: false, edges: false, vertices: true, boundaries: false });
    expect(wanted({ ...FILTER_OFF, faces: true, boundaries: true }, true)).toEqual({ faces: true, edges: false, vertices: false, boundaries: true });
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

/** Corners and lines across a face (docs/plan-studio-move-edges.md S3). */
describe('corners and lines picked', () => {
  const node = { id: 'b', name: 'Box 1' };
  const hit = { point: [1.01, 0.5, 1], normal: [0, 0, 1] };

  it('takes corners a few pixels further than edges, so a corner wins where both are near', () => {
    expect(vertexReach(200)).toBeCloseTo(0.06, 9);
    expect(vertexReach(200)).toBeGreaterThan(edgeReach(200));
  });

  it('makes a vertex of the engine\'s corner and a line of a line drawn across the face, each named', () => {
    const v = pickOf({ kind: 'vertex', point: [2, 1, 1], normals: [[0, 0, 1], [1, 0, 0], [0, 1, 0]], normal: [0, 0, 1] }, node, hit);
    expect(v).toMatchObject({ kind: 'vertex', point: [2, 1, 1], name: 'Box 1' });
    expect(movable(v)).toBe(true);
    const l = pickOf({ kind: 'line', draftId: 'd1', a: [1, 0, 1], b: [1, 1, 1], points: [[1, 0, 1], [1, 1, 1]], across: true, normal: [0, 0, 1], length: 1 }, node, hit);
    expect(l).toMatchObject({ kind: 'line', draftId: 'd1', across: true });
    expect(subLabel(l!, undefined, (m) => `${m} m`)).toBe('Box 1 · 1 m');
    expect(samePick(v, l)).toBe(false);
    expect(samePick(l, { ...l!, point: [1, 0.2, 1] } as SubPick)).toBe(true);
    // A face is no move's; a corner the engine refuses carries why.
    expect(movable(pickOf({ kind: 'face', outline: [[0, 0, 1]], normal: [0, 0, 1] }, node, hit))).toBe(false);
    expect(pickOf({ kind: 'edge', a: [0, 0, 1], b: [2, 0, 1], normal: [0, 0, 1], moveRefused: 'a wall' }, node, hit)).toMatchObject({ moveRefused: 'a wall' });
  });
});

/** Several picks moved together (docs/plan-studio-move-edges.md S4): Shift-click adds an edge, a corner or a line, or takes it off. */
describe('several picks', () => {
  const edge = (id: string, x: number): SubPick => ({ kind: 'edge', id, name: 'Box', point: [x, 0, 1], normal: [0, 0, 1], a: [x, 0, 1], b: [x, 1, 1], length: 1 });
  const vertex: SubPick = { kind: 'vertex', id: 'box', name: 'Box', point: [2, 1, 1], normal: [0, 0, 1], normals: [] };

  it('adds what Shift-click picks on the same solid, takes it off when picked again, and starts again on another solid', () => {
    let s = withPick({ picked: edge('box', 0), also: [] }, edge('box', 2));
    expect(allPicked(s)).toHaveLength(2);
    s = withPick(s, vertex);
    expect(allPicked(s).map((p) => p.kind)).toEqual(['edge', 'edge', 'vertex']);
    // Picked again: taken off; the first one taken off, the next one leads.
    s = withPick(s, edge('box', 2));
    expect(allPicked(s)).toHaveLength(2);
    s = withPick(s, edge('box', 0));
    expect(allPicked(s)).toEqual([vertex]);
    // Another solid, or a face: that alone.
    expect(allPicked(withPick(s, edge('other', 0)))).toHaveLength(1);
    const face: SubPick = { kind: 'face', id: 'box', name: 'Box', point: [1, 0.5, 1], normal: [0, 0, 1], outline: [], side: 'top' };
    expect(withPick(s, face)).toEqual({ picked: face, also: [] });
  });

  it('adds faces and regions on one plane, takes one off when picked again, and starts again on another plane (R1)', () => {
    const region = (x: number, z = 0): SubPick => ({ kind: 'boundary', viewId: 'v', outline: [[x, 0, z], [x + 1, 0, z], [x + 1, 1, z]], holes: [], normal: [0, 0, 1], area: 0.5, point: [x + 0.7, 0.2, z] });
    let s = withPick({ picked: region(0), also: [] }, region(2));
    expect(allPicked(s)).toHaveLength(2);
    s = withPick(s, region(0));
    expect(allPicked(s)).toEqual([region(2)]);
    expect(allPicked(withPick(s, region(0, 3)))).toEqual([region(0, 3)]);
  });

  it('reads a curved edge whole, a ridge\'s end on drawn lines and a closed loop from studio.subAt', () => {
    const node = { id: 'cyl', name: 'Cylinder' }, hit = { point: [1, 0, 1], normal: [0, 0, 1] };
    const rim = pickOf({ kind: 'edge', a: [1, 0, 1], b: [0.9, 0.4, 1], normal: [0, 0, 1], chain: [[1, 0, 1], [0.9, 0.4, 1], [0.5, 0.9, 1]], closed: true, length: 6.2 }, node, hit);
    expect(rim?.kind === 'edge' && rim.chain).toHaveLength(3);
    const ridge = pickOf({ kind: 'vertex', point: [0.5, 0.5, 1], normal: [0, 0, 1], draftId: 'l1', lines: [{ draftId: 'l1', points: [[0, 0, 1], [0.5, 0.5, 1]] }] }, node, hit);
    expect(ridge?.kind === 'vertex' && ridge.draftId).toBe('l1');
    expect(ridge?.kind === 'vertex' && ridge.lines).toHaveLength(1);
    const loop = pickOf({ kind: 'line', draftId: 'c', a: [1, 0, 1], b: [0.9, 0.4, 1], points: [[1, 0, 1], [0.9, 0.4, 1], [0.5, 0.9, 1]], normal: [0, 0, 1], across: true, closed: true }, node, hit);
    expect(loop?.kind === 'line' && loop.closed).toBe(true);
  });
});
