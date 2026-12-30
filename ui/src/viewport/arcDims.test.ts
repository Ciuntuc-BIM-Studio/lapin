import { describe, expect, it } from 'vitest';
import { arcFrame, arcLength, type Arc } from './arc';
import { arcDims, arcPoint, commitArcLength, commitRadius, type ArcHost } from './arcDims';
import type { DimLineInfo } from './lineDims';

const r6 = (v: number) => Math.round(v * 1e6) / 1e6 + 0;
// A curved wall 300 thick: a quarter circle about (10, 0), radius 4, from (6, 0) up and round to (10, 4) (bulging to its
// chord's left, so its left face is the outer one, radius 4.15).
const axis: Arc = { a: { x: 6, y: 0 }, b: { x: 10, y: 4 }, rise: 4 - 2 * Math.SQRT2 };
const host = (more: Partial<ArcHost> = {}): ArcHost => ({ id: 'C', axis, ref: 0, faces: [-0.15, 0.15], joins: { start: [], end: [], path: [] }, ...more });
const by = <T extends { key: string }>(ds: T[]): Record<string, T> => Object.fromEntries(ds.map((d) => [d.key, d]));

describe('a curved wall\'s temporary dimensions (forum topic 399)', () => {
  it('its length along each face, end to end, and its radius to its reference line', () => {
    const d = by(arcDims(host(), [], {}, 'faces'));
    expect(r6(d['a:left'].value)).toBe(r6((Math.PI / 2) * 4.15));
    expect(r6(d['a:right'].value)).toBe(r6((Math.PI / 2) * 3.85));
    expect(d['r'].kind).toBe('radius');
    expect(r6(d['r'].value)).toBe(4);
    // Centrelines: one length along the axis.
    const ax = arcDims(host(), [], {}, 'axis');
    expect(ax.filter((x) => x.kind === 'arcLength').map((x) => r6(x.value))).toEqual([r6(arcLength(axis))]);
  });

  it('a wall keeping its exterior face measures the radius to it; the dot cycles to the faces and the axis', () => {
    const h = host({ ref: 0.15 });
    const r = by(arcDims(h, [], {}, 'reference'))['r'];
    expect(r.ownWhat).toBe('reference');
    expect(r6(r.value)).toBe(4.15);
    expect(r.ownOptions.map((o) => o.what)).toEqual(['reference', 'inner face', 'outer face', 'axis']);
    expect(r6(by(arcDims(h, [], { r: { own: 1 } }, 'reference'))['r'].value)).toBe(3.85);
  });

  it('a length runs to the faces of the straight wall joined at an end, inside to its near face, outside to its far one', () => {
    // A straight wall along y = 0 from x = 0 to 6, 300 thick, joined at its end to the curved wall's start.
    const s: DimLineInfo = { id: 'S', name: 'S', kind: 'wall', a: { x: 0, y: 0 }, b: { x: 6, y: 0 }, faces: [-0.15, 0.15], joins: { start: [], end: ['C'], path: [] } };
    const h = host({ joins: { start: ['S'], end: [], path: [] } });
    const d = by(arcDims(h, [s], {}, 'faces'));
    // The straight wall lies on the curved wall's left: its left face (radius 4.15) turns the inner corner, from the straight
    // wall's near face (y = 0.15); its right face (3.85) the outer, from the far face (y = −0.15), an angle asin(0.15 / 3.85) before its end.
    const left = (Math.PI / 2 - Math.asin(0.15 / 4.15)) * 4.15, right = (Math.PI / 2 + Math.asin(0.15 / 3.85)) * 3.85;
    expect(r6(d['a:left'].value)).toBe(r6(left));
    expect(r6(d['a:right'].value)).toBe(r6(right));
    expect(d['a:left'].options.map((o) => o.what)).toEqual(['near face', 'far face', 'axis']);
  });

  it('a length typed turns the free end about the centre; a radius typed keeps the centre and the angles', () => {
    const h = host({ joins: { start: ['S'], end: [], path: [] } });
    const len = by(arcDims(h, [], {}, 'axis'))['a:axis'];
    const longer = commitArcLength(h, len, len.value + 1)!;
    expect([r6(longer.a.x), r6(longer.a.y)]).toEqual([6, 0]);
    expect(r6(arcLength(longer))).toBe(r6(arcLength(axis) + 1));
    expect(r6(arcFrame(longer).r)).toBe(4);
    const r = by(arcDims(host(), [], {}, 'reference'))['r'];
    const wider = commitRadius(host(), r, 5)!;
    expect(r6(arcFrame(wider).r)).toBe(5);
    expect(r6(arcFrame(wider).centre.x)).toBe(10);
    expect(r6(arcFrame(wider).centre.y)).toBe(0);
    expect(r6(arcFrame(wider).sweep)).toBe(r6(Math.PI / 2));
    // Nothing when it already reads so; never a face through the centre.
    expect(commitRadius(host(), r, 4)).toBeNull();
    expect(commitRadius(host(), r, 0.1)).toBeNull();
  });

  it('places its points on the circles', () => {
    const p = arcPoint(host(), 0.15, Math.PI / 2);
    expect([r6(p.x), r6(p.y)]).toEqual([10, 4.15]);
  });
});

describe('a curved wall\'s angle (GitHub #387)', () => {
  it('reads the arc\'s sweep about the centre, from the start\'s direction round to the end\'s', () => {
    const d = by(arcDims(host(), [], {}, 'faces'))['angle'];
    expect(d.kind).toBe('angle');
    expect(r6(d.value)).toBe(90);
    // The quarter circle about (10, 0) runs from due west (π) clockwise to due north (π/2).
    expect(r6(d.a)).toBe(r6(Math.PI));
    expect(r6(d.b)).toBe(r6(Math.PI / 2));
  });

  it('turns its end, else its free start, and refuses a closed or empty arc', async () => {
    const { angleEndMoves, angleToCommit } = await import('./arcDims');
    const d = by(arcDims(host(), [], {}, 'faces'))['angle'];
    expect(angleEndMoves(host())).toBe('end');
    expect(angleEndMoves(host({ joins: { start: [], end: ['W'], path: [] } }))).toBe('start');
    expect(angleEndMoves(host({ joins: { start: ['V'], end: ['W'], path: [] } }))).toBe('end');
    expect(angleToCommit(d, 120)).toBe(120);
    expect(angleToCommit(d, 90)).toBeNull();
    expect(angleToCommit(d, 0)).toBeNull();
    expect(angleToCommit(d, 360)).toBeNull();
  });
});
