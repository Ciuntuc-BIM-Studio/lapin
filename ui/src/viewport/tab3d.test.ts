/**
 * Working in the 3D tab alone (forum topic 362, decisions 1080–1082): the grid's axes and the guide lines snapped to and
 * their crossings, a row typed after a copy, the plane a sketch takes before its first click, Push/Pull's distance
 * taken from a point of the model.
 */
import { describe, expect, it } from 'vitest';
import type { Vec3 } from './camera';
import { closest, crossings3, segsNearCursor, snap3, type Ray3, type Seg3 } from './snap3d';
import { rowRepeat, rowTyped } from './moveIn3d';
import { planeKey, takesFace } from './sketch/direct';
import { gridInPlane, nearPoint } from './sketch/edges';
import { infer, axesInPlane } from './sketch/inference';
import { levelFrame } from './workPlane';
import { distanceTo } from './axisDrag';

// Seen from above, 100 px a metre.
const project = (p: Vec3) => ({ x: p.x * 100, y: -p.y * 100 });
const ray = (cx: number, cy: number): Ray3 => ({ origin: { x: cx / 100, y: -cy / 100, z: 10 }, dir: { x: 0, y: 0, z: -1 } });
const at = (x: number, y: number, o: Partial<Parameters<typeof snap3>[0]> = {}) => {
  const cursor = project({ x, y, z: 0 });
  return snap3({ cursor, ray: ray(cursor.x, cursor.y), project, segs: [], face: null, level: { x, y, z: 0 }, ...o });
};
const seg = (ax: number, ay: number, bx: number, by: number, z = 0): Seg3 => ({ a: { x: ax, y: ay, z }, b: { x: bx, y: by, z } });

describe('the grid and the guide lines in 3D (decision 1081)', () => {
  const axisA = seg(0, -5, 0, 6), axis1 = seg(-5, 2, 7, 2);
  const guide = seg(-500, 1, 500, 1, 0);
  const boxEdge = seg(3, -1, 3, 4);

  it('finds where reference lines cross one another and the bodies\' edges, not along each other', () => {
    const xs = crossings3([axisA, axis1, guide], [boxEdge]);
    const has = (x: number, y: number) => xs.some((p) => Math.abs(p.x - x) < 1e-9 && Math.abs(p.y - y) < 1e-9);
    expect(has(0, 2)).toBe(true);
    expect(has(0, 1)).toBe(true);
    expect(has(3, 1)).toBe(true);
    expect(has(3, 2)).toBe(true);
    // Two lines lying along each other give no point; lines apart in height none either.
    expect(crossings3([seg(0, 0, 4, 0)], [seg(1, 0, 6, 0)])).toEqual([]);
    expect(crossings3([seg(0, -1, 0, 1)], [seg(-1, 0, 1, 0, 0.5)])).toEqual([]);
    expect(closest(seg(0, -1, 0, 1), seg(-1, 0, 1, 0, 0.5)).d).toBeCloseTo(0.5, 9);
  });

  it('snap a grid axis as an edge, a crossing as Intersection and a guide line as On guide', () => {
    const crossings = crossings3([axisA, axis1, guide], [boxEdge]);
    expect(at(0.04, 2.03, { segs: [axisA, axis1], crossings })).toMatchObject({ kind: 'Intersection', point: { x: 0, y: 2 } });
    expect(at(3.02, 0.97, { segs: [boxEdge], crossings, guides: [guide] })).toMatchObject({ kind: 'Intersection', point: { x: 3, y: 1 } });
    expect(at(0.03, -3, { segs: [axisA] })).toMatchObject({ kind: 'On edge' });
    const g = at(1.5, 1.04, { guides: [guide] })!;
    expect(g.kind).toBe('On guide');
    expect(g.point.y).toBeCloseTo(1, 6);
    // An endpoint still comes first.
    expect(at(3.02, -0.98, { segs: [boxEdge], crossings, guides: [guide] })).toMatchObject({ kind: 'Endpoint' });
  });

  it('keeps the edges near the cursor on the screen', () => {
    expect(segsNearCursor([axisA, axis1, boxEdge], project, { x: 300, y: 0 }, 20)).toEqual([boxEdge]);
  });

  it('takes the grid on a level plane at its height, and none on a wall\'s', () => {
    const f = levelFrame(3);
    const [a] = gridInPlane([axisA], f);
    expect(a.a.x).toBeCloseTo(0, 9);
    expect(Math.abs(a.b.y - a.a.y)).toBeCloseTo(11, 9);
    expect(gridInPlane([axisA], { origin: { x: 0, y: 0, z: 0 }, normal: { x: 1, y: 0, z: 0 }, right: { x: 0, y: 1, z: 0 }, up: { x: 0, y: 0, z: 1 } })).toEqual([]);
  });

  it('infers the first point of a rectangle on a crossing of two axes', () => {
    const f = levelFrame(0);
    const edges = gridInPlane([axisA, axis1], f);
    const near = nearPoint(edges, [], { x: 0.05, y: 2.04 }, 0.4);
    expect(near.edges).toHaveLength(2);
    expect(nearPoint(edges, [], { x: 4, y: 4 }, 0.4).edges).toHaveLength(0);
    const i = infer({ raw: { x: 0.05, y: 2.04 }, base: null, edges: near.edges, axes: axesInPlane(f.right, f.up), tol: 0.1 });
    expect(i.kind).toBe('Intersection');
    expect(i.point.x).toBeCloseTo(0, 9);
    expect(i.point.y).toBeCloseTo(2, 9);
  });
});

describe('a row typed after a copy (decision 1082)', () => {
  it('reads *N, Nx and /N', () => {
    expect(rowTyped('*5')).toEqual({ kind: 'times', n: 5 });
    expect(rowTyped('5x')).toEqual({ kind: 'times', n: 5 });
    expect(rowTyped(' /4 ')).toEqual({ kind: 'divide', n: 4 });
    expect(rowTyped('4/')).toEqual({ kind: 'divide', n: 4 });
    expect(rowTyped('*1')).toBeNull();
    expect(rowTyped('1200')).toBeNull();
    expect(rowTyped('1200,300')).toBeNull();
  });

  it('gives the multiples of the copy the rest of the row goes by', () => {
    expect(rowRepeat({ kind: 'times', n: 4 })).toEqual([2, 3, 4]);
    expect(rowRepeat({ kind: 'divide', n: 4 })).toEqual([0.25, 0.5, 0.75]);
  });
});

describe('the plane a 3D sketch takes (decision 1082)', () => {
  const up = { x: 0, y: 0, z: 1 }, side = { x: 1, y: 0, z: 0 };
  it('takes a level face by itself, a wall\'s only for Offset or a module\'s own drawing', () => {
    expect(takesFace(up, 'rect', false)).toBe(true);
    expect(takesFace({ x: 0, y: 0, z: -1 }, 'line', false)).toBe(true);
    expect(takesFace(side, 'rect', false)).toBe(false);
    expect(takesFace(side, 'tape', false)).toBe(false);
    expect(takesFace(side, 'offset', false)).toBe(true);
    expect(takesFace(side, 'line', true)).toBe(true);
  });

  it('locks the face under the cursor with ↓ or Shift, the level with ↑, and lets go with the same key', () => {
    expect(planeKey('ArrowDown', null)).toBe('face');
    expect(planeKey('Shift', null)).toBe('face');
    expect(planeKey('ArrowUp', null)).toBe('level');
    expect(planeKey('ArrowDown', 'face')).toBeNull();
    expect(planeKey('ArrowUp', 'face')).toBe('level');
    expect(planeKey('ArrowRight', null)).toBeUndefined();
  });
});

describe('Push/Pull\'s distance from a point of the model (decision 1080)', () => {
  it('is how far the point\'s foot lies along the axis, down as well', () => {
    const top = { x: 0, y: 0, z: 3 };
    expect(distanceTo(top, { x: 0, y: 0, z: 1 }, { x: 2, y: 5, z: 0.4 })).toBeCloseTo(-2.6, 9);
    expect(distanceTo(top, { x: 0, y: 0, z: 1 }, { x: 0, y: 0, z: 3.25 })).toBeCloseTo(0.25, 9);
  });
});
