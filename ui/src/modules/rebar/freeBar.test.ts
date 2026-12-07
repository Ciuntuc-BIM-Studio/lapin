import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { addBarArgs, clickedPoints, freeBarGrips, freeBarGrips3d, insertPoint, isFreeBar, planeNormal, pointsOf, removePoint, type P3 } from './freeBar';

/** Free-form bars (decision 928, GitHub #169): the tool's points, a point inserted or removed, and the grips in plan, section and 3D. */
const bar = (points: P3[]): NodeDto => ({ id: 'b', type: 'IfcReinforcingBar', name: 'Bar', props: { points } } as unknown as NodeDto);
const arch: P3[] = [[0, 0, 1], [1, 0, 1.4], [2, 0, 1.5], [3, 0, 1.4], [4, 0, 1]];

describe('a free bar', () => {
  it('is an IfcReinforcingBar with points of its own; an imported one is not', () => {
    expect(isFreeBar(bar(arch))).toBe(true);
    expect(isFreeBar({ id: 'r', type: 'IfcReinforcingBar', name: 'R', props: {} } as unknown as NodeDto)).toBe(false);
    expect(pointsOf({ points: [[1, 2, 3], [4, 5], 'x'] })).toEqual([[1, 2, 3]]);
  });

  it('takes the clicks at their heights in 3D, and over the level in a plan', () => {
    const pts = [{ x: 0, y: 0 }, { x: 2, y: 1 }];
    expect(clickedPoints(pts, [1.2, 1.7], 3, 0.05)).toEqual([[0, 0, 1.2], [2, 1, 1.7]]);
    expect(clickedPoints(pts, undefined, 3, 0.05)).toEqual([[0, 0, 3.05], [2, 1, 3.05]]);
  });

  it('gets a point halfway along a segment and loses one, keeping two', () => {
    expect(insertPoint([[0, 0, 0], [2, 2, 2]], 0)).toEqual([[0, 0, 0], [1, 1, 1], [2, 2, 2]]);
    expect(removePoint([[0, 0, 0], [1, 1, 1], [2, 2, 2]], 1)).toEqual([[0, 0, 0], [2, 2, 2]]);
    expect(removePoint([[0, 0, 0], [2, 2, 2]], 0)).toEqual([[0, 0, 0], [2, 2, 2]]);
  });

  it('lies in a plane whose normal points up, or towards +y', () => {
    expect(planeNormal(arch)).toEqual([0, 1, 0]);
    expect(planeNormal([[0, 0, 0], [1, 0, 0], [1, 1, 0]])).toEqual([0, 0, 1]);
    // A straight bar: the horizontal square to it.
    const n = planeNormal([[0, 0, 0], [1, 0, 0]]);
    expect(n[0]).toBeCloseTo(0, 9); expect(Math.abs(n[1])).toBeCloseTo(1, 9);
  });

  it('is laid as a set when the tool asks for more than one bar', () => {
    expect(addBarArgs(arch, { diameter: 0.016, count: 1, spacing: 0.12, height: 0, inHost: false })).toEqual({ points: arch, diameter: 0.016 });
    expect(addBarArgs(arch, { diameter: 0.016, count: 4, spacing: 0.12, height: 0, inHost: true })).toMatchObject({ count: 4, spacing: 0.12, host: 'auto' });
  });
});

describe('a free bar\'s grips', () => {
  it('in a plan move a point across the plan, its height kept, and a middle grip inserts one', () => {
    // None in 3D (no view named): there the bar has its 3D grips.
    expect(freeBarGrips(bar(arch))).toEqual([]);
    const g = freeBarGrips(bar(arch), { view: 'plan:s1' });
    expect(g.filter((x) => x.kind === 'vertex')).toHaveLength(5);
    expect(g.filter((x) => x.kind === 'edgeMid')).toHaveLength(4);
    const p2 = g.find((x) => x.key === 'p2')!;
    expect(p2.at).toEqual({ x: 2, y: 0 });
    expect((p2.step!({ x: 2, y: 0.15 })!.args.points as P3[])[2]).toEqual([2, 0.15, 1.5]);
    const m0 = g.find((x) => x.key === 'm0')!;
    expect((m0.step!({ x: 0.5, y: 0.3 })!.args.points as P3[])).toHaveLength(6);
    expect(p2.remove!()!.args.points).toHaveLength(4);
  });

  it('in a section move a point across the section\'s plane', () => {
    // A section along x looking north: its right is +x, its up +z.
    const g = freeBarGrips(bar(arch), { view: 'sec', frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] } });
    const p2 = g.find((x) => x.key === 'p2')!;
    expect(p2.at).toEqual({ x: 2, y: 1.5 });
    expect((p2.step!({ x: 2.1, y: 1.6 })!.args.points as P3[])[2]).toEqual([2.1, 0, 1.6]);
  });

  it('in 3D move a point out of the bar\'s plane and up: the issue\'s point moved 0.15 m', () => {
    const g = freeBarGrips3d(bar(arch));
    expect(g).toHaveLength(5);
    expect(g[2].dir).toEqual({ x: 0, y: 1, z: 0 });
    expect(g[2].across).toEqual({ x: 0, y: 0, z: 1 });
    const s = g[2].step(0.15, 0)!;
    expect(s.command).toBe('rebar.updateBar');
    expect((s.args.points as P3[])[2]).toEqual([2, 0.15, 1.5]);
    // A bar lying flat: up, and across its run.
    const flat = freeBarGrips3d(bar([[0, 0, 1], [1, 0, 1], [1, 1, 1]]));
    expect(flat[0].dir).toEqual({ x: 0, y: 0, z: 1 });
  });
});
