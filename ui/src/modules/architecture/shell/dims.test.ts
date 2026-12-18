import { describe, expect, it } from 'vitest';
import { knifeDims, lockOp, parentLine, setDimOp, shellLines, sideDims } from './dims';
import type { ShellKnife, ShellRead, ShellSegment, ShellStorey } from './read';

const seg = (id: string, a: [number, number], b: [number, number], facing: ShellSegment['facing']): ShellSegment =>
  ({ id, a, b, length: Math.hypot(b[0] - a[0], b[1] - a[1]), facing, hole: false, axis: null });
const knife = (id: string, dir: 'x' | 'y', at: number, extra: Partial<ShellKnife> = {}): ShellKnife => ({
  id, dir, at, kind: 'free', axis: null, offset: null, value: null, ref: String(at), label: at.toFixed(2), auto: false, every: true,
  from: 0, to: dir === 'x' ? 9 : 12, fromKnife: null, toKnife: null, a: dir === 'x' ? [at, 0] : [0, at], b: dir === 'x' ? [at, 9] : [12, at], ...extra,
});

// A 12 × 9 storey over the grid's axes 1 (x 0), 2 (x 6), 3 (x 12) and A (y 0), B (y 9); its sides counter-clockwise from the south.
const SEGMENTS = [seg('l0s0', [0, 0], [12, 0], 'S'), seg('l0s1', [12, 0], [12, 9], 'E'), seg('l0s2', [12, 9], [0, 9], 'N'), seg('l0s3', [0, 9], [0, 0], 'W')];
const storey = (knives: ShellKnife[]): ShellStorey => ({
  id: 's/P', storeyId: 'P', name: 'Ground floor', elevation: 0, height: 3, cut: 1.2, own: false, from: null, edits: [], orthogonal: true, base: [],
  rings: [{ points: [[0, 0], [12, 0], [12, 9], [0, 9]], hole: false, area: 108 }], area: 108, segments: SEGMENTS, terraces: [], cantilevers: [], problems: [],
  knives: [knife('ax.2', 'x', 6, { kind: 'axis', axis: '2', auto: true }), ...knives],
});
const READ = { axes: { x: [{ name: '1', at: 0 }, { name: '2', at: 6 }, { name: '3', at: 12 }], y: [{ name: 'A', at: 0 }, { name: 'B', at: 9 }] } } as unknown as ShellRead;

describe('the shell\'s temporary dimensions (decision 3848): the nearest line on each side, the reference chosen for the user', () => {
  it('feeds lineDims with the storey\'s knives, sides and axes, the host left out and the grid\'s own knives taken as axes', () => {
    const st = storey([knife('k1', 'x', 2.4), knife('k2', 'y', 4)]);
    const { lines, axes } = shellLines(st, READ, 'k1');
    expect(lines.map((l) => l.id)).toEqual(['k2', 'side:l0s0', 'side:l0s1', 'side:l0s2', 'side:l0s3']);
    expect(axes.map((a) => a.id)).toEqual(['ax.1', 'ax.2', 'ax.3', 'ax.A', 'ax.B']);
  });

  it('measures a free knife to the façade on one side and the axis on the other, neither its own reference', () => {
    const dims = knifeDims(knife('k1', 'x', 2.4), storey([knife('k1', 'x', 2.4)]), READ);
    const byTo = Object.fromEntries(dims.map((d) => [d.to, d]));
    // The west façade lies on axis 1: the side is taken (a line before an axis at the same distance), 2.40; the middle axis 3.60.
    expect(Object.keys(byTo).sort()).toEqual(['ax.2', 'side:l0s3']);
    expect(byTo['side:l0s3']!.value).toBeCloseTo(2.4, 9);
    expect(byTo['ax.2']!.value).toBeCloseTo(3.6, 9);
    expect(dims.every((d) => !d.parent && !d.locked)).toBe(true);
  });

  it('always shows a knife\'s own reference, pinned on its side however near the others are, its padlock shut when kept', () => {
    // k2 is 1.50 from k1 (locked), with k3 nearer on k1's side.
    const k2 = knife('k2', 'x', 3.5, { kind: 'ref', parent: 'k1', parentAt: 2, locked: true, offset: 1.5 });
    const st = storey([knife('k1', 'x', 2), knife('k3', 'x', 3), k2]);
    const toK1 = knifeDims(k2, st, READ).find((d) => d.parent)!;
    expect(toK1.to).toBe('k1');
    expect(toK1.value).toBeCloseTo(1.5, 9);
    expect(toK1.locked).toBe(true);
    // A face reference is the side it is on this storey.
    const k4 = knife('k4', 'y', 8.1, { kind: 'ref', parent: 'face:N', parentAt: 9, locked: true, offset: -0.9 });
    expect(parentLine(k4, storey([k4]))).toBe('side:l0s2');
    expect(knifeDims(k4, storey([k4]), READ).find((d) => d.parent)?.to).toBe('side:l0s2');
    // On an axis by an offset: its axis is its reference, the padlock open until clicked.
    const k5 = knife('k5', 'x', 10.8, { kind: 'offset', axis: '3', parent: 'ax.3', parentAt: 12, offset: -1.2 });
    const toAxis = knifeDims(k5, storey([k5]), READ).find((d) => d.parent)!;
    expect(toAxis.to).toBe('ax.3');
    expect(toAxis.locked).toBe(false);
  });

  it('turns a value typed into setDim and the padlock into lock or unlock', () => {
    const k1 = knife('k1', 'x', 2.4);
    const d = knifeDims(k1, storey([k1]), READ).find((x) => x.to === 'ax.2')!;
    expect(setDimOp({ knife: 'k1' }, d, 2.37, 'P')).toEqual({ op: 'setDim', id: 'k1', to: 'ax.2', value: 2.37, storeyId: 'P' });
    expect(setDimOp({ knife: 'k1' }, d, d.value, 'P')).toBeNull();
    expect(setDimOp({ knife: 'k1' }, d, -1, 'P')).toBeNull();
    expect(lockOp(k1, d, 'P')).toEqual({ op: 'lock', id: 'k1', to: 'ax.2', storeyId: 'P' });
    expect(lockOp(k1, { ...d, locked: true }, 'P')).toEqual({ op: 'unlock', id: 'k1', storeyId: 'P' });
  });

  it('measures a façade to the nearest axis or line inside and pushes it when a value is typed', () => {
    const st = storey([knife('k1', 'x', 9)]);
    const east = SEGMENTS[1]!;
    const dims = sideDims(east, st, READ);
    // Inside: k1 at 9 (3.00), nearer than the axis at 6; outside: nothing beyond (the axis 3 lies on it).
    expect(dims.map((d) => [d.to, Number(d.value.toFixed(6))])).toEqual([['k1', 3]]);
    expect(setDimOp({ side: 'l0s1' }, dims[0]!, 3.5, 'P')).toEqual({ op: 'setDim', side: 'l0s1', to: 'k1', value: 3.5, storeyId: 'P' });
  });
});
