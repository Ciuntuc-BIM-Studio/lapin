/** The lines ALIGN offers on an element (report 390): a wall's axis, reference line, core faces and faces; the nearest is picked. */

import { describe, expect, it } from 'vitest';
import { alignCandidates, pickCandidate } from './alignLines';

const P = (x: number, y: number) => ({ x, y });
const box = (x0: number, y0: number, x1: number, y1: number) => ({ type: 'polyline' as const, pts: [P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)], closed: true });
// A wall along x from 0 to 6, 0.3 thick round its axis; its faces are what the plan cut shows.
const wall = { type: 'IfcWall', props: { start: [0, 0], end: [6, 0] } };
const kinds = (c: { kind: string }[]) => c.map((x) => x.kind);

describe('alignCandidates', () => {
  it('a straight wall offers its axis, its faces and its end lines', () => {
    const c = alignCandidates(wall, [box(0, -0.15, 6, 0.15)]);
    expect(kinds(c)).toEqual(['Wall axis', 'Wall face', 'Wall face', 'Wall face', 'Wall face']);
    expect(c[0].line).toEqual([P(0, 0), P(6, 0)]);
  });

  it('adds the reference line the wall keeps, when it is not the axis', () => {
    const n = { type: 'IfcWall', props: { ...wall.props, referenceAxis: { start: [0, 0.15], end: [6, 0.15], left: 0.15 } } };
    const c = alignCandidates(n, [box(0, -0.15, 6, 0.15)]);
    expect(kinds(c).slice(0, 2)).toEqual(['Wall axis', 'Reference line']);
    expect(c[1].line).toEqual([P(0, 0.15), P(6, 0.15)]);
    // The reference line on a face is that face's line too: listed once, as the reference line.
    expect(c.filter((x) => x.line[0].y === 0.15 && x.line[1].y === 0.15)).toHaveLength(1);
  });

  it('a reference line that is the axis is not listed twice', () => {
    const n = { type: 'IfcWall', props: { ...wall.props, referenceAxis: { start: [0, 0], end: [6, 0], left: 0 } } };
    expect(kinds(alignCandidates(n, [])).filter((k) => k === 'Reference line')).toEqual([]);
  });

  it('adds the core faces left of the axis when the core is not the whole wall', () => {
    const dim = { a: P(0, 0), b: P(6, 0), faces: [-0.15, 0.15] as [number, number], core: [-0.1, 0.1] as [number, number] };
    const c = alignCandidates(wall, [box(0, -0.15, 6, 0.15)], dim);
    const core = c.filter((x) => x.kind === 'Core face');
    expect(core.map((x) => x.line)).toEqual([[P(0, -0.1), P(6, -0.1)], [P(0, 0.1), P(6, 0.1)]]);
  });

  it('a core as thick as the wall adds nothing; nor does a wall running up the y axis misplace them', () => {
    expect(kinds(alignCandidates(wall, [], { a: P(0, 0), b: P(6, 0), faces: [-0.15, 0.15], core: [-0.15, 0.15] }))).toEqual(['Wall axis']);
    const up = { type: 'IfcWall', props: { start: [0, 0], end: [0, 6] } };
    const c = alignCandidates(up, [], { a: P(0, 0), b: P(0, 6), faces: [-0.15, 0.15], core: [-0.1, 0.1] });
    // Left of an axis running +y is -x.
    expect(c.filter((x) => x.kind === 'Core face').map((x) => x.line[0])).toEqual([P(0.1, 0), P(-0.1, 0)]);
  });

  it('a curved wall offers no axis, reference line or core face: only the straight pieces of its outline', () => {
    const arcWall = { type: 'IfcWall', props: { start: [0, 0], end: [6, 0], arc: 1, referenceAxis: { start: [0, 0.1], end: [6, 0.1], arc: 1, left: 0.1 } } };
    const c = alignCandidates(arcWall, [{ type: 'line', a: P(0, -0.15), b: P(0, 0.15) }], { a: P(0, 0), b: P(6, 0), faces: [-0.15, 0.15], core: [-0.1, 0.1], arc: 1 });
    expect(kinds(c)).toEqual(['Wall face']);
  });

  it('a column offers its axis (if it has one) and its edges; a grid, its axis line; a plane, its line', () => {
    const col = alignCandidates({ type: 'IfcColumn', props: {} }, [box(4.8, 4.8, 5.2, 5.2)]);
    expect(new Set(kinds(col))).toEqual(new Set(['Edge']));
    const beam = alignCandidates({ type: 'IfcBeam', props: { start: [0, 0], end: [4, 0] } }, [box(0, -0.1, 4, 0.1)]);
    expect(kinds(beam)[0]).toBe('Axis');
    expect(kinds(alignCandidates({ type: 'IfcGrid', props: {} }, [{ type: 'line', a: P(8, -1), b: P(8, 10) }]))).toEqual(['Grid axis']);
    expect(kinds(alignCandidates({ type: 'LapinView', props: { kind: 'plane' } }, [{ type: 'line', a: P(0, 1), b: P(5, 1) }]))).toEqual(['Reference plane']);
  });
});

describe('pickCandidate', () => {
  const c = alignCandidates(wall, [box(0, -0.15, 6, 0.15)], { a: P(0, 0), b: P(6, 0), faces: [-0.15, 0.15], core: [-0.1, 0.1] });
  it('takes the candidate nearest the cursor, and gives the others', () => {
    expect(pickCandidate(c, P(3, 0.01))!.pick.kind).toBe('Wall axis');
    expect(pickCandidate(c, P(3, 0.09))!.pick.kind).toBe('Core face');
    expect(pickCandidate(c, P(3, 0.14))!.pick.kind).toBe('Wall face');
    expect(pickCandidate(c, P(3, 0.14))!.others).toHaveLength(c.length - 1);
  });
  it('takes the axis before a face the cursor is as near', () => {
    expect(pickCandidate(c, P(3, 0))!.pick.kind).toBe('Wall axis');
  });
  it('gives null when there is nothing', () => { expect(pickCandidate([], P(0, 0))).toBeNull(); });
});
