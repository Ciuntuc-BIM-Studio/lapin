import { describe, expect, it } from 'vitest';
import type { OpeningRefs, RefWall } from './openingDims';
import { junctionRow, withoutTwinLength } from './wallJunctionDims';

// A wall 8 m long along x, 0.3 thick, passing through two walls 0.2 thick (axes at x = 2 and x = 6, core 0.1 in the middle).
const cross = (id: string, x: number): RefWall => {
  const on = { faces: [x - 0.1, x + 0.1], core: [x - 0.05, x + 0.05], axis: x };
  return { id, name: id, sides: ['left', 'right'], left: on, right: on };
};
const refs = (walls: RefWall[], ends: { left: number[]; right: number[] } = { left: [0, 8], right: [0, 8] }): OpeningRefs => ({
  wallId: 'H', length: 8, start: [0, 0], end: [8, 0], dir: [1, 0], faces: { left: 0.15, right: -0.15 }, ends, walls, openings: [],
});
const vals = (r: ReturnType<typeof junctionRow>) => r?.segments.map((s) => Math.round(s.value * 1e6) / 1e6);

describe('a wall\'s junction row (forum topic 509)', () => {
  it('breaks at the faces of every wall the wall passes through: overhang, wall, clear width, wall, overhang', () => {
    const r = junctionRow(refs([cross('A', 2), cross('B', 6)]), 'faces');
    expect(r?.side).toBe('left');
    expect(vals(r)).toEqual([1.9, 0.2, 3.8, 0.2, 1.9]);
    expect(r?.breaks.filter((b) => b.wall).map((b) => b.wall)).toEqual(['A', 'A', 'B', 'B']);
  });

  it('follows the dimension reference: the core faces, the axes', () => {
    expect(vals(junctionRow(refs([cross('A', 2), cross('B', 6)]), 'core'))).toEqual([1.95, 0.1, 3.9, 0.1, 1.95]);
    expect(vals(junctionRow(refs([cross('A', 2), cross('B', 6)]), 'axis'))).toEqual([2, 4, 2]);
    expect(vals(junctionRow(refs([cross('A', 2), cross('B', 6)]), 'coreCentre'))).toEqual([2, 4, 2]);
  });

  it('goes on the face more walls meet, a T on its right', () => {
    const t: RefWall = { ...cross('T', 3), sides: ['right'] };
    const r = junctionRow(refs([t]), 'faces');
    expect(r?.side).toBe('right');
    expect(r?.y).toBe(-0.15);
    expect(vals(r)).toEqual([2.9, 0.2, 4.9]);
  });

  it('is left out when only the walls at its ends meet it: its length says it all', () => {
    // Corners at both ends: the inside face runs from 0.2 to 7.8, the other walls' far faces beyond it.
    const corner = (id: string, x: number): RefWall => cross(id, x);
    expect(junctionRow(refs([corner('W', 0.1), corner('E', 7.9)], { left: [0.2, 7.8], right: [0, 8] }), 'faces')).toBeNull();
    expect(junctionRow(refs([]), 'faces')).toBeNull();
    expect(junctionRow(null, 'faces')).toBeNull();
    expect(junctionRow({ ...refs([cross('A', 2)]), curved: true }, 'faces')).toBeNull();
  });

  it('keeps a corner wall at an end as the row\'s end and breaks at the walls between', () => {
    const r = junctionRow(refs([cross('W', 0.1), cross('A', 4)], { left: [0.2, 8], right: [0, 8] }), 'faces');
    expect(vals(r)).toEqual([3.7, 0.2, 3.9]);
  });

  // A wall 0.2 thick leaning 45 degrees: its axis at x = 4 on the left face, 4.3 on the right; faces 0.2/sin45 = 0.2828 apart.
  const angled = (lean: number): RefWall => ({
    id: 'D', name: 'D', sides: ['left', 'right'],
    left: { faces: [4 - 0.1414, 4 + 0.1414], axis: 4 }, right: { faces: [4 + lean - 0.1414, 4 + lean + 0.1414], axis: 4 + lean },
  });

  it('breaks once at an angled wall, on the obtuse side, not for its width along the face (post 4)', () => {
    const r = junctionRow(refs([angled(0.3)]), 'faces');
    // Its axis is at 4 on the row's (left) face and 4.3 on the other: going away from the host it moves toward -x, the acute side, so the obtuse face is the higher one.
    expect(r?.segments).toHaveLength(2);
    expect(r?.breaks.filter((b) => b.wall)).toHaveLength(1);
    expect(r?.breaks.find((b) => b.wall)?.s).toBeCloseTo(4 + 0.1414, 4);
    const r2 = junctionRow(refs([angled(-0.3)]), 'faces');
    expect(r2?.breaks.find((b) => b.wall)?.s).toBeCloseTo(4 - 0.1414, 4);
  });

  it('keeps both faces of a perpendicular wall beside an angled one', () => {
    const r = junctionRow(refs([cross('A', 2), angled(0.3)]), 'faces');
    expect(r?.breaks.filter((b) => b.wall).map((b) => b.wall)).toEqual(['A', 'A', 'D']);
  });
});

describe('the overall length of a wall free at both ends', () => {
  const len = (side: 1 | -1, value: number, a = 0, b = value) => ({ kind: 'length', side, a, b, value });
  it('is shown once when both faces read the same', () => {
    expect(withoutTwinLength([len(1, 8), len(-1, 8)])).toEqual([len(1, 8)]);
  });
  it('keeps both when the faces differ (a corner)', () => {
    expect(withoutTwinLength([len(1, 7.8, 0.2, 8), len(-1, 8)])).toHaveLength(2);
  });
  it('leaves other dimensions alone', () => {
    const e = { kind: 'end', a: 0, b: 1, value: 1 };
    expect(withoutTwinLength([e, len(1, 8), len(-1, 8)])).toEqual([e, len(1, 8)]);
  });
});
