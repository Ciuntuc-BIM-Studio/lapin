/** The planes Align in 3D offers on a wall (report 390, follow-up): its centreline, reference line, core faces and faces as upright planes. */

import { describe, expect, it } from 'vitest';
import { ALIGN_PLANE_LOOK, pickWallPlane, wallPlanes } from './align3dLines';

const P = (x: number, y: number) => ({ x, y });
const wall = { type: 'IfcWall', props: { start: [0, 0], end: [6, 0] } };
const dim = { a: P(0, 0), b: P(6, 0), faces: [-0.15, 0.15] as [number, number], core: [-0.1, 0.1] as [number, number] };
const z = { base: 0, top: 3 };
const kinds = (c: { kind: string }[]) => c.map((x) => x.kind);

describe('wallPlanes', () => {
  it('a straight wall offers its axis, core faces and faces as upright planes from its base to its top', () => {
    const c = wallPlanes(wall, dim, z);
    expect(kinds(c)).toEqual(['Wall axis', 'Core face', 'Core face', 'Wall face', 'Wall face']);
    const axis = c[0];
    expect(axis.plane.normal).toEqual([0, 1, 0]);
    expect(axis.plane.point[1]).toBeCloseTo(0);
    expect(axis.outline).toEqual([[0, 0, 0], [6, 0, 0], [6, 0, 3], [0, 0, 3]]);
    expect(c[1].outline[0][1]).toBeCloseTo(-0.1);
    expect(c[4].outline[0][1]).toBeCloseTo(0.15);
  });

  it('adds the reference line the wall keeps when it is not the axis', () => {
    const n = { type: 'IfcWall', props: { ...wall.props, referenceAxis: { start: [0, 0.15], end: [6, 0.15], left: 0.15 } } };
    const c = wallPlanes(n, dim, z);
    expect(kinds(c).slice(0, 2)).toEqual(['Wall axis', 'Reference line']);
    // The reference line on a face is that face's: listed once.
    expect(c.filter((x) => Math.abs(x.plane.point[1] - 0.15) < 1e-9)).toHaveLength(1);
  });

  it('a curved wall offers none: Align moves along straight lines, its straight end faces are the named faces', () => {
    const arc = { type: 'IfcWall', props: { start: [0, 0], end: [6, 0], arc: 1 } };
    expect(wallPlanes(arc, { ...dim, arc: 1 }, z)).toEqual([]);
  });

  it('nothing without the engine\'s line yet, nor for another class', () => {
    expect(wallPlanes(wall, null, z)).toEqual([]);
    expect(wallPlanes({ type: 'IfcSlab', props: {} }, dim, z)).toEqual([]);
  });
});

describe('pickWallPlane', () => {
  const c = wallPlanes(wall, dim, z);
  it('on the wall\'s top, the plane nearest the pointer is taken, the others lit lightly', () => {
    const top = [0, 0, 1];
    expect(pickWallPlane(c, P(3, 0.01), top).pick!.kind).toBe('Wall axis');
    expect(pickWallPlane(c, P(3, 0.09), top).pick!.kind).toBe('Core face');
    expect(pickWallPlane(c, P(3, 0.14), top).pick!.kind).toBe('Wall face');
    expect(pickWallPlane(c, P(3, 0.01), top).others).toHaveLength(c.length - 1);
  });
  it('on a side face the named face is taken (none here), the planes beside it lit', () => {
    const r = pickWallPlane(c, P(3, 0.15), [0, 1, 0]);
    expect(r.pick).toBeNull();
    // The face the pointer is on is the named one: not among the others.
    expect(r.others.map((p) => p.plane.point[1].toFixed(2))).toEqual(['0.00', '-0.10', '0.10', '-0.15']);
  });
});

describe('the planes as drawn (decision 4911)', () => {
  it('the one a click takes is filled and drawn round stronger than the other candidates, which stay visible', () => {
    const { pick, other } = ALIGN_PLANE_LOOK;
    expect(pick.fill).toBeGreaterThan(2 * other.fill);
    expect(pick.linePx).toBeGreaterThan(other.linePx);
    expect(pick.line).toBe(1);
    expect(other.fill).toBeGreaterThan(0);
    expect(other.line).toBeGreaterThanOrEqual(0.5);
  });
});
