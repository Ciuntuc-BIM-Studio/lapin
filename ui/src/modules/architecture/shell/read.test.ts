import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../../engine/protocol';
import { bandsLine, cellAt, cellsAlong, insideRings, VOID_BRUSH, changed, paintOp, roomColour, inheritance, knifeAt, knifeDimension, knifeDrop, knifeFromStroke, outward, pushTo, segmentAt, shellGroupShell, shellOf, snapLine, STACK, stepOf, type ShellKnife, type ShellRead, type ShellSegment, type ShellStorey } from './read';

const seg = (id: string, a: [number, number], b: [number, number], facing: ShellSegment['facing']): ShellSegment =>
  ({ id, a, b, length: Math.hypot(b[0] - a[0], b[1] - a[1]), facing, hole: false, axis: null });

const SIDES = [seg('l0s0', [0, 0], [12, 0], 'S'), seg('l0s1', [12, 0], [12, 9], 'E'), seg('l0s2', [12, 9], [0, 9], 'N'), seg('l0s3', [0, 9], [0, 0], 'W')];
const storey = (name: string, own: boolean, from: string | null = null): ShellStorey => ({
  id: `s/${name}`, storeyId: name, name, elevation: 0, height: 3, cut: 1.2, own, from, edits: [], orthogonal: true, base: [], rings: [],
  area: 108, segments: SIDES, terraces: [], cantilevers: [], problems: [],
});
const AXES = { x: [{ name: 'A', at: 0 }, { name: 'B', at: 4.2 }, { name: 'C', at: 13.2 }], y: [{ name: '1', at: 0 }, { name: '2', at: 7.5 }] };

describe('the shell edit mode\'s helpers (decision 3676)', () => {
  it('finds the side under the pointer, the nearest within reach', () => {
    expect(segmentAt(storey('P', false), { x: 6, y: 0.1 }, 0.3)?.id).toBe('l0s0');
    expect(segmentAt(storey('P', false), { x: 11.8, y: 4 }, 0.3)?.id).toBe('l0s1');
    expect(segmentAt(storey('P', false), { x: 6, y: 4 }, 0.3)).toBeNull();
  });

  it('pushes a side along its outward normal, snapped to an axis near it, else to the module', () => {
    expect(outward(SIDES[0]!)).toEqual([0, -1]);
    expect(outward(SIDES[1]!)).toEqual([1, -0]);
    // The east side dragged to 13.1: axis C (13.2) is within reach, so +1.20 out onto C.
    expect(pushTo(SIDES[1]!, { x: 13.1, y: 4 }, AXES, 0.1, 0.3)).toEqual({ by: 1.2, at: 13.2, axis: 'C' });
    // The south side dragged in to 1.97: no axis near, the module's 2.00, a setback of 2 m (negative: in).
    expect(pushTo(SIDES[0]!, { x: 5, y: 1.97 }, AXES, 0.1, 0.3)).toEqual({ by: -2, at: 2, axis: null });
    // The north side dragged to 7.4: axis 2 (7.50), pushed in 1.50.
    expect(pushTo(SIDES[2]!, { x: 5, y: 7.4 }, AXES, 0.1, 0.3)).toEqual({ by: -1.5, at: 7.5, axis: '2' });
  });

  it('says where a storey\'s footprint comes from', () => {
    const read = { storeys: [storey('P', false), storey('E1', true), storey('E2', false, 'E1')] } as unknown as ShellRead;
    expect(inheritance(read, 0)).toEqual({ kind: 'body' });
    expect(inheritance(read, 1)).toEqual({ kind: 'own' });
    expect(inheritance(read, 2)).toEqual({ kind: 'below', from: 'E1' });
  });

  it('knows the shell an element was built by, and whether the draft changed', () => {
    const node = (props: Record<string, unknown>) => ({ id: 'w', type: 'IfcWall', name: 'W', props } as unknown as NodeDto);
    expect(shellOf(node({ spaceLayout: { layout: 'shell:abc', key: 'k' } }))).toBe('abc');
    expect(shellOf(node({ spaceLayout: { layout: 'House', key: 'k' } }))).toBeNull();
    expect(shellOf(undefined)).toBeNull();
    // Its group (decision 3811): the shell it holds the build of, so Tab on the group opens it.
    const group = (props: Record<string, unknown>) => ({ id: 'g', type: 'IfcGroup', name: 'House', props } as unknown as NodeDto);
    expect(shellOf(group({ shell: 'abc' }))).toBe('abc');
    expect(shellGroupShell(group({ shell: 'abc' }))).toBe('abc');
    expect(shellOf(group({}))).toBeNull();
    expect(shellGroupShell(node({ shell: 'abc' }))).toBeNull();
    const spec = { source: { def: {} } };
    expect(changed(spec, JSON.stringify(spec))).toBe(false);
    expect(changed({ ...spec, storeys: { e: { edits: [] } } }, JSON.stringify(spec))).toBe(true);
    expect(changed(null, '')).toBe(false);
  });

  it('lists the three steps in order (decision 3845)', () => {
    expect(STACK.map((s) => s.id)).toEqual(['shape', 'rooms', 'look']);
    expect(STACK.map((s) => s.label)).toEqual(['Shape', 'Rooms', 'Look']);
  });

  it('maps the eight old steps onto the three, so scripts and scenes naming them keep working', () => {
    expect(stepOf('body')).toEqual({ step: 'shape' });
    expect(stepOf('shape')).toEqual({ step: 'shape' });
    // Stage C (decision 3847): Cut and Assign are one Rooms; the knives' name opens it with the cells and lines shown.
    expect(stepOf('knives')).toEqual({ step: 'rooms', cells: true });
    expect(stepOf('rooms')).toEqual({ step: 'rooms' });
    expect(stepOf('roles')).toEqual({ step: 'rooms' });
    for (const s of ['style', 'roof', 'build', 'look']) expect(stepOf(s)).toEqual({ step: 'look' });
    // Adjust is the checks panel's Improve: no step of its own.
    expect(stepOf('adjust')).toEqual({ step: null, improve: true });
    expect(stepOf('nothing')).toBeNull();
    // Every old name is mapped.
    for (const old of ['body', 'knives', 'rooms', 'roles', 'adjust', 'style', 'build', 'roof']) expect(stepOf(old)).not.toBeNull();
  });
});

const knife = (id: string, dir: 'x' | 'y', at: number, extra: Partial<ShellKnife> = {}): ShellKnife => ({
  id, dir, at, kind: 'free', axis: null, offset: null, value: null, ref: String(at), label: at.toFixed(2), auto: false, every: false,
  from: 0, to: dir === 'x' ? 9 : 12, fromKnife: null, toKnife: null, a: [0, 0], b: [0, 0], ...extra,
});

describe('the shell\'s knives in edit mode (stage 3, decision 3670)', () => {
  const st: ShellStorey = {
    ...storey('P', false),
    knives: [knife('ax.B', 'x', 4.2, { kind: 'axis', axis: 'B', auto: true, label: 'B' }), knife('k1', 'y', 5, { label: '5.00' })],
    cells: [{ id: 'A.1', area: 21, seed: [2, 2.5], space: null, rects: [[0, 0, 4.2, 5]] }, { id: 'B.1', area: 39, seed: [8, 2.5], space: 'living', rects: [[4.2, 0, 12, 5]] }],
  };

  it('snaps a line to an axis within reach, else to the module', () => {
    expect(snapLine('x', 4.1, AXES, 0.1, 0.3)).toEqual({ at: 4.2, axis: 'B' });
    expect(snapLine('x', 6.04, AXES, 0.1, 0.3)).toEqual({ at: 6, axis: null });
  });

  it('draws a knife from a stroke: its direction, its reference and the knives its ends stop at', () => {
    // A stroke north–south near axis B: a knife on B, across x, running to the footprint.
    expect(knifeFromStroke({ x: 4.15, y: -1 }, { x: 4.25, y: 10 }, st, AXES)).toEqual({ dir: 'x', axis: 'B' });
    // An east–west stroke from axis B to the façade at 2.53: free at 2.5, a T from B.
    expect(knifeFromStroke({ x: 4.25, y: 2.53 }, { x: 13, y: 2.53 }, st, AXES)).toEqual({ dir: 'y', at: 2.5, from: 'ax.B' });
    // North–south from the south side up to k1 (y = 5): to k1.
    expect(knifeFromStroke({ x: 8, y: -0.5 }, { x: 8, y: 5.1 }, st, AXES)).toEqual({ dir: 'x', at: 8, to: 'k1' });
    expect(knifeFromStroke({ x: 8, y: 1 }, { x: 8.1, y: 1.2 }, st, AXES)).toBeNull();
  });

  it('finds the knife under the pointer, the user\'s before the axes', () => {
    expect(knifeAt(st, { x: 6, y: 5.1 }, 0.3)?.id).toBe('k1');
    expect(knifeAt(st, { x: 4.3, y: 2 }, 0.3)?.id).toBe('ax.B');
    expect(knifeAt(st, { x: 6, y: 2 }, 0.3)).toBeNull();
  });

  it('moves a knife as its reference allows: bound when dropped on an axis, detached with Alt, else by its offset', () => {
    const k1 = knife('k2', 'x', 7, { kind: 'offset', axis: 'B', offset: 2.8, label: 'B + 2.80' });
    expect(knifeDrop(k1, { x: 4.25, y: 2 }, AXES, false)).toEqual({ op: 'moveKnife', id: 'k2', bind: 'B' });
    expect(knifeDrop(k1, { x: 8.013, y: 2 }, AXES, false)).toEqual({ op: 'moveKnife', id: 'k2', to: 8 });
    expect(knifeDrop(k1, { x: 8.013, y: 2 }, AXES, true)).toEqual({ op: 'moveKnife', id: 'k2', to: 8, detach: true });
    expect(knifeDrop(knife('k3', 'x', 7), { x: 7.02, y: 2 }, AXES, false)).toBeNull();
  });

  it('shows the dimension to the reference, and to the nearest axis for a free knife', () => {
    expect(knifeDimension(knife('k2', 'x', 7, { kind: 'offset', axis: 'B', label: 'B + 2.80' }), AXES)).toEqual({ from: 4.2, to: 7, text: 'B + 2.80', bound: true });
    expect(knifeDimension(knife('k3', 'x', 3.5), AXES)).toEqual({ from: 4.2, to: 3.5, text: 'B − 0.70', bound: false });
  });

  it('finds the cell under a point', () => {
    expect(cellAt(st, { x: 1, y: 1 })?.id).toBe('A.1');
    expect(cellAt(st, { x: 9, y: 1 })?.space).toBe('living');
    expect(cellAt(st, { x: 9, y: 7 })).toBeNull();
  });
});

describe('the shell\'s Rooms step (stage 4, decision 3671)', () => {
  const st: ShellStorey = {
    ...storey('P', false),
    cells: [
      { id: 'A.1', area: 21, seed: [2, 2.5], space: null, rects: [[0, 0, 4.2, 5]] },
      { id: 'B.1', area: 39, seed: [8, 2.5], space: 'living', rects: [[4.2, 0, 12, 5]] },
      { id: 'A.k1', area: 48, seed: [6, 7], space: null, rects: [[0, 5, 12, 9]] },
    ],
  };

  it('collects the cells a stroke crosses, each once', () => {
    expect(cellsAlong(st, [{ x: 1, y: 1 }, { x: 2, y: 1 }, { x: 6, y: 1 }, { x: 6, y: 6 }, { x: 13, y: 6 }])).toEqual(['A.1', 'B.1', 'A.k1']);
  });

  it('gives cells to the palette\'s entry, toggles a single click, frees with the eraser', () => {
    expect(paintOp(st, ['A.1', 'B.1'], 'living')).toEqual({ op: 'assign', storeyId: 'P', cells: ['A.1'], space: 'living' });
    expect(paintOp(st, ['B.1'], 'living')).toEqual({ op: 'assign', storeyId: 'P', cells: ['B.1'], space: null });
    expect(paintOp(st, ['B.1', 'A.k1'], null)).toEqual({ op: 'assign', storeyId: 'P', cells: ['B.1'], space: null });
    expect(paintOp(st, ['A.1'], null)).toBeNull();
  });

  it('colours a room steadily by its id, outdoor spaces green', () => {
    expect(roomColour('living')).toBe(roomColour('living'));
    expect(roomColour('living')).not.toBe(roomColour('kitchen'));
    expect(roomColour('t', 'outdoor')).toBe('hsl(120 35% 62%)');
  });
});

describe('cut cells and diagonal knives (stage 6, decision 3674)', () => {
  it('draws a diagonal knife from a stroke far from both axes, its ends on the module', () => {
    const st: ShellStorey = { ...storey('P', false), knives: [] };
    expect(knifeFromStroke({ x: 0.04, y: 0.02 }, { x: 12.03, y: 8.96 }, st, AXES)).toEqual({ dir: 'd', a: [0, 0], b: [12, 9] });
    // Within 15° of x: still a knife across y.
    expect(knifeFromStroke({ x: 1, y: 3 }, { x: 11, y: 4 }, st, AXES)?.dir).toBe('y');
    // Ending on a knife across x at 5: a T.
    const withK: ShellStorey = { ...storey('P', false), knives: [knife('k1', 'x', 5)] };
    expect(knifeFromStroke({ x: 0.3, y: 4.6 }, { x: 5.1, y: 8.6 }, withK, AXES)).toEqual({ dir: 'd', a: [0.3, 4.6], b: [5.1, 8.6], to: 'k1' });
  });

  it('finds a point in a cut cell, and a diagonal knife under the pointer', () => {
    const tri: [number, number][] = [[0, 0], [12, 0], [12, 9]];
    expect(insideRings([tri], { x: 10, y: 2 })).toBe(true);
    expect(insideRings([tri], { x: 2, y: 8 })).toBe(false);
    const st: ShellStorey = {
      ...storey('P', false),
      cells: [{ id: 'k1.l0s0', area: 54, seed: [8, 3], space: null, rects: [], rings: [tri] }],
      knives: [knife('k1', 'd' as never, 0, { a: [0, 0], b: [12, 9] })],
    };
    expect(cellAt(st, { x: 10, y: 2 })?.id).toBe('k1.l0s0');
    expect(knifeAt(st, { x: 6.05, y: 4.5 }, 0.3)?.id).toBe('k1');
    expect(knifeDrop(st.knives![0]!, { x: 7, y: 4 }, AXES, false)).toBeNull();
  });
});

describe('double heights (stage 7)', () => {
  it('opens cells to the room below with the void brush, and closes them when they all are', () => {
    const st: ShellStorey = { ...storey('E', false), cells: [
      { id: 'A.1', area: 21, seed: [2, 2], space: null, rects: [[0, 0, 4, 5]], void: true },
      { id: 'B.1', area: 21, seed: [6, 2], space: null, rects: [[4, 0, 8, 5]], void: false },
    ] };
    expect(paintOp(st, ['A.1', 'B.1'], VOID_BRUSH)).toEqual({ op: 'void', storeyId: 'E', cells: ['A.1', 'B.1'], on: true });
    expect(paintOp(st, ['A.1'], VOID_BRUSH)).toEqual({ op: 'void', storeyId: 'E', cells: ['A.1'], on: false });
  });
});

describe('an attic room by clear height (decision 3772)', () => {
  it('says its bands with the limits, leaving out the empty ones', () => {
    const lim = { low: 1.8, high: 2.2 };
    expect(bandsLine({ full: 12.96, reduced: 17.28, low: 25.92 }, lim)).toBe('13.0 m² ≥ 2.20 · 17.3 m² 1.80–2.20 · 25.9 m² < 1.80');
    expect(bandsLine({ full: 20, reduced: 0, low: 0 }, lim)).toBe('20.0 m² ≥ 2.20');
  });
});
