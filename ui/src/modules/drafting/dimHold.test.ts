import { describe, expect, it } from 'vitest';
import { HOLD_CYCLE, holdAt, nextHold } from './dimHold';
import type { DimLineInfo } from '../../viewport/lineDims';

// A wall along +y at x = 0 (its left is −x): plaster 20 on the right (x 0.125..0.145), brick core 250, insulation 100 on the
// left (x −0.225..−0.125); its core centred on the axis. Another, one layer of 250, along +y at x = 5, and a column at (8, 2).
const layered: DimLineInfo = { id: 'w1', name: 'W1', kind: 'wall', a: { x: 0, y: 0 }, b: { x: 0, y: 5 }, faces: [-0.145, 0.225], core: [-0.125, 0.125], coreCentre: 0 };
const plain: DimLineInfo = { id: 'w2', name: 'W2', kind: 'wall', a: { x: 5, y: 0 }, b: { x: 5, y: 5 }, faces: [-0.125, 0.125], core: [-0.125, 0.125] };
const offCore: DimLineInfo = { id: 'w3', name: 'W3', kind: 'wall', a: { x: 0, y: 10 }, b: { x: 6, y: 10 }, faces: [-0.1, 0.3], core: [0, 0.2], coreCentre: 0.1 };
const columnX: DimLineInfo = { id: 'c', name: 'C', kind: 'column', part: 'x', a: { x: 7.8, y: 2 }, b: { x: 8.2, y: 2 }, faces: [-0.2, 0.2], core: [-0.2, 0.2] };
const columnY: DimLineInfo = { id: 'c', name: 'C', kind: 'column', part: 'y', a: { x: 8, y: 1.8 }, b: { x: 8, y: 2.2 }, faces: [-0.2, 0.2], core: [-0.2, 0.2] };
const lines = [layered, plain, offCore, columnX, columnY];
const tol = 0.05;
const x = (r: ReturnType<typeof holdAt>) => Math.round((r?.point.x ?? NaN) * 1e6) / 1e6;

describe('what a dimension point holds on (forum topic 432)', () => {
  it('cycles as snapped, the faces, the core faces, the centre of the core, the axis, and back', () => {
    expect(HOLD_CYCLE[0]).toBeNull();
    let h = HOLD_CYCLE[0];
    const seen = [];
    for (let i = 0; i < HOLD_CYCLE.length; i++) { h = nextHold(h, 1); seen.push(h); }
    expect(seen).toEqual(['near face', 'far face', 'near core face', 'far core face', 'core centre', 'axis', null]);
    expect(nextHold(null, -1)).toBe('axis');
  });

  it('puts the point on the reference chosen, square from the cursor, near and far toward the cursor', () => {
    const at = { x: 0.1, y: 2.3 };
    expect(x(holdAt(lines, at, 'near face', { tol }))).toBe(0.145);
    expect(x(holdAt(lines, at, 'far face', { tol }))).toBe(-0.225);
    expect(x(holdAt(lines, at, 'near core face', { tol }))).toBe(0.125);
    expect(x(holdAt(lines, at, 'far core face', { tol }))).toBe(-0.125);
    expect(x(holdAt(lines, at, 'axis', { tol }))).toBe(0);
    const r = holdAt(lines, at, 'near face', { tol })!;
    expect(r.element).toBe('w1');
    expect(r.point.y).toBeCloseTo(2.3, 9);
    expect(r.line[0].x).toBeCloseTo(0.145, 9);
    expect(r.line[1].y).toBeCloseTo(5, 9);
  });

  it('with a previous point beyond the element, near is the side toward it', () => {
    const base = { x: 0.145, y: 2 };
    // On the second wall's far side, near is still its face toward the first wall.
    expect(x(holdAt(lines, { x: 5.1, y: 2 }, 'near face', { tol, base }))).toBe(4.875);
    expect(x(holdAt(lines, { x: 5.1, y: 2 }, 'far face', { tol, base }))).toBe(5.125);
  });

  it('a place the element does not have stands for the nearest it has', () => {
    // One layer: its core faces are its faces; a core on the axis: its centre is the axis.
    expect(x(holdAt(lines, { x: 4.9, y: 1 }, 'near core face', { tol }))).toBe(4.875);
    expect(x(holdAt(lines, { x: 4.9, y: 1 }, 'core centre', { tol }))).toBe(5);
    // A core off the axis: its centre 0.1 left of it (y 10.1 for a wall along +x).
    expect(holdAt(lines, { x: 2, y: 10.05 }, 'core centre', { tol })!.point.y).toBeCloseTo(10.1, 9);
  });

  it('nothing is held away from the elements, and a column takes the line across the string', () => {
    expect(holdAt(lines, { x: 2.5, y: 2 }, 'near face', { tol })).toBeNull();
    expect(holdAt(lines, { x: 0, y: 5.2 }, 'near face', { tol })).toBeNull();
    // Measured along x from the west: the column's face toward it, x = 7.8; along y from the south: y = 1.8.
    expect(x(holdAt(lines, { x: 7.9, y: 2.05 }, 'near face', { tol, base: { x: 5, y: 2 }, along: { x: 1, y: 0 } }))).toBe(7.8);
    expect(holdAt(lines, { x: 7.95, y: 1.9 }, 'near face', { tol, base: { x: 8, y: 0 }, along: { x: 0, y: 1 } })!.point.y).toBeCloseTo(1.8, 9);
  });
});
