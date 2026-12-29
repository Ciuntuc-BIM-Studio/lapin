import { describe, expect, it } from 'vitest';
import { commitAcross, commitEnd, dropTarget, hostOf, lineDims, refOfPlace, type DimLineInfo, type DimRef } from './lineDims';
import { readPrefs, DEFAULT_PREFS } from '../app/prefs';

const L = (id: string, a: [number, number], b: [number, number], faces: [number, number], core?: [number, number], kind = 'wall'): DimLineInfo =>
  ({ id, name: id, kind, a: { x: a[0], y: a[1] }, b: { x: b[0], y: b[1] }, faces, core, joins: { start: [], end: [], path: [] } });

// Layered walls 400 thick, their brick core 250: the south one along y = 0, the north one at y = 5 drawn the other way, the
// west one at x = 0. The host at y = 2, x from 1 to 4: 200 thick, its core 100.
const south = L('S', [0, 0], [6, 0], [-0.2, 0.2], [-0.125, 0.125]);
const north = L('N', [6, 5], [0, 5], [-0.2, 0.2], [-0.125, 0.125]);
const west = L('W', [0, 0], [0, 5], [-0.2, 0.2], [-0.125, 0.125]);
const host = L('H', [1, 2], [4, 2], [-0.1, 0.1], [-0.05, 0.05]);
const lines = [south, north, west, host];
const val = (d: { value: number }) => Math.round(d.value * 1e6) / 1e6;
const by = (mode: DimRef | undefined, picks = {}) => Object.fromEntries(lineDims(hostOf(host), lines, [], picks, { mode }).map((d) => [d.key, d]));

describe('temporary dimensions by the dimension reference (decision 733)', () => {
  it('core faces: from the host\'s core face nearest the other to the other\'s core face nearest it', () => {
    const d = by('core');
    expect(val(d['x:left'])).toBe(2.825);   // 4.875 − 2.05
    expect(val(d['x:right'])).toBe(1.825);  // 1.95 − 0.125
    expect(d['x:left'].ownWhat).toBe('near core face');
    expect(d['x:left'].options[d['x:left'].opt].what).toBe('near core face');
    // Along: the west wall's core face, 0.125 from its axis, from the host's start at x = 1.
    expect(val(d['e:start'])).toBe(0.875);
  });

  it('faces, axis, and the reference line (the default, decision 693\'s way: own reference to the other\'s near face)', () => {
    expect(val(by('faces')['x:left'])).toBe(2.7);
    expect(val(by('faces')['x:right'])).toBe(1.7);
    expect(val(by('axis')['x:left'])).toBe(3);
    expect(val(by('axis')['x:right'])).toBe(2);
    // The reference line measures to the other's reference line too (its axis when it keeps none): 5 − 2, not to its near face.
    expect(val(by('reference')['x:left'])).toBe(3);
    expect(val(by(undefined)['x:left'])).toBe(3);
    expect(by('reference')['x:left'].options[by('reference')['x:left'].opt].what).toBe('axis');
    expect(val(by('axis')['e:start'])).toBe(1);
  });

  it('a wall without a distinct core falls back on its faces; a dot clicked still chooses for that one dimension', () => {
    const plain = L('P', [0, 4], [6, 4], [-0.15, 0.15], [-0.15, 0.15]);
    const d = Object.fromEntries(lineDims(hostOf(host), [south, plain, host], [], {}, { mode: 'core' }).map((x) => [x.key, x]));
    expect(d['x:left'].target.id).toBe('P');
    expect(val(d['x:left'])).toBe(1.8);      // 3.85 − 2.05: its face, the host's core
    expect(val(by('core', { 'x:left': { opt: 0 } })['x:left'])).toBe(2.75); // north's near face, the host's core face
    expect(val(by('core', { 'x:left': { own: 0 } })['x:left'])).toBe(2.875); // from the host's axis
  });

  it('the host\'s kept reference line is the reference line\'s own end', () => {
    const d = lineDims(hostOf({ ...host, reference: -0.1 }), lines, [], {}, { mode: 'reference' }).find((x) => x.key === 'x:right')!;
    expect(d.ownWhat).toBe('reference');
    expect(val(d)).toBe(1.9); // to the south wall's axis, which keeps no reference line
  });

  it('the other wall\'s end measures to its kept reference line, a click on the dot still switching it (GitHub #379 follow-up)', () => {
    // The north wall keeps its reference 0.1 left of its axis; it runs the other way, so that is 0.1 toward the host's side.
    const kept = { ...north, reference: 0.1 };
    const d = lineDims(hostOf(host), [south, kept, west, host], [], {}, { mode: 'reference' }).find((x) => x.key === 'x:left')!;
    expect(d.options[d.opt].what).toBe('reference');
    expect(d.ownWhat).toBe('axis');
    expect(val(d)).toBe(2.9);
    // A click on the dot goes on to the near face.
    const next = lineDims(hostOf(host), [south, kept, west, host], [], { 'x:left': { opt: 0 } }, { mode: 'reference' }).find((x) => x.key === 'x:left')!;
    expect(next.options[next.opt].what).toBe('near face');
    expect(val(next)).toBe(2.8);
    // The along dimension from a free end follows it as well (the west wall's left is -x, so its reference is 0.1 toward +x).
    const westKept = { ...west, reference: -0.1 };
    const e = lineDims(hostOf(host), [south, north, westKept, host], [], {}, { mode: 'reference' }).find((x) => x.key === 'e:start')!;
    expect(e.options[e.opt].what).toBe('reference');
    expect(val(e)).toBe(0.9);
    // The other modes do not change.
    expect(val(lineDims(hostOf(host), [south, kept, west, host], [], {}, { mode: 'faces' }).find((x) => x.key === 'x:left')!)).toBe(2.7);
  });

  it('a dot\'s "make this the default" takes the reference its ends come to', () => {
    expect(refOfPlace('near core face', 'near core face')).toBe('core');
    expect(refOfPlace('far core face')).toBe('core');
    expect(refOfPlace('near face', 'near face')).toBe('faces');
    expect(refOfPlace('reference', 'reference')).toBe('reference');
    expect(refOfPlace('axis', 'reference')).toBe('reference');
    expect(refOfPlace('near face', 'reference')).toBe('faces');
    expect(refOfPlace('axis', 'axis')).toBe('axis');
  });

  it('is kept in the preferences, the reference line by default; anything else unreadable falls back on it', () => {
    expect(DEFAULT_PREFS.tempDimRef).toBe('reference');
    expect(readPrefs(null).tempDimRef).toBe('reference');
    expect(readPrefs({ tempDimRef: 'core', tempDimRefChosen: true }).tempDimRef).toBe('core');
    expect(readPrefs({ tempDimRef: 'skin' }).tempDimRef).toBe('reference');
  });
});

describe('a straight wall joined to a curved one (forum topic 398)', () => {
  // A wall 300 thick along y = 0 to x = 6, joined at its end to a curved wall (300 thick) that leaves it square, up from
  // (6, 0), and bends round its centre (10, 0) to (10, 4): a quarter circle of radius 4, rising 4 − 2√2 to its chord's left.
  const rise = 4 - 2 * Math.SQRT2;
  const straight = { ...L('S', [0, 0], [6, 0], [-0.15, 0.15]), joins: { start: [], end: ['C'], path: [] } };
  const curved = { ...L('C', [6, 0], [10, 4], [-0.15, 0.15]), arc: rise, joins: { start: ['S'], end: [], path: [] } };
  const len = (mode: DimRef) => Object.fromEntries(lineDims(hostOf(straight), [straight, curved], [], {}, { mode, length: true })
    .filter((d) => d.kind === 'length').map((d) => [d.key, val(d)]));

  it('its length runs to the curved wall\'s faces, as at a straight corner: the inner face inside, the outer outside', () => {
    // The left face (y = 0.15) meets the curved wall's face toward it, radius 4.15: x = 10 − √(4.15² − 0.15²).
    const inner = 10 - Math.sqrt(4.15 ** 2 - 0.15 ** 2), outer = 10 - Math.sqrt(3.85 ** 2 - 0.15 ** 2);
    expect(len('faces')).toEqual({ 'l:left': val({ value: inner }), 'l:right': val({ value: outer }) });
    // Axes: to its axis, radius 4.
    expect(len('axis')).toEqual({ 'l:axis': 6 });
  });

  it('the curved wall is never measured across or along to, nor its chord taken for a line', () => {
    const free = { ...L('F', [6.5, 1], [6.5, 3], [-0.1, 0.1]) };
    const ds = lineDims(hostOf(free), [free, curved], [], {}, { mode: 'faces', along: true });
    expect(ds.some((d) => d.target.id === 'C')).toBe(false);
  });
});

describe('a temporary dimension\'s end dragged onto another element (forum topic 421, item 10)', () => {
  // Beyond the north wall, two bays up, a far wall at y = 9 (200 thick); a grid axis at y = 7; east of the host, a cross wall
  // at x = 5.5 and a farther one at x = 8.
  const far = L('F', [0, 9], [6, 9], [-0.1, 0.1]);
  const cross1 = L('E1', [5.5, 0], [5.5, 5], [-0.1, 0.1]);
  const cross2 = L('E2', [8, 0], [8, 5], [-0.1, 0.1]);
  const all = [...lines, far, cross1, cross2];
  const axes = [{ id: 'g#7', name: '7', a: { x: -1, y: 7 }, b: { x: 10, y: 7 } }];
  const dims = (picks = {}) => Object.fromEntries(lineDims(hostOf(host), all, axes, picks, { mode: 'faces' }).map((d) => [d.key, d]));

  it('dragged from the nearest wall to one two bays away, it measures to that one; typed, the host moves from it', () => {
    const before = dims();
    expect(before['x:left'].target.id).toBe('N');
    // Dropped on the far wall's near face (y = 8.9).
    const drop = dropTarget(hostOf(host), before['x:left'], all, axes, { x: 3, y: 8.92 }, 0.1)!;
    expect(drop.target).toBe('F');
    const after = dims({ 'x:left': { target: drop.target, opt: drop.opt } })['x:left'];
    expect(after.target.id).toBe('F');
    expect(after.options[after.opt].what).toBe('near face');
    expect(val(after)).toBe(6.8); // 8.9 − 2.1, from the host's near face
    // The highlight runs along the far wall's face.
    expect(Math.round(drop.line.a.y * 1e6) / 1e6).toBe(8.9);
    // Typed 5: the host's near face 5 from the far wall's, so its axis at 3.8.
    const moved = commitAcross(hostOf(host), after, 5)!;
    expect(Math.round(moved.a.y * 1e6) / 1e6).toBe(3.8);
    // Without the pick (the host deselected: picks are per element), the nearest again.
    expect(dims()['x:left'].target.id).toBe('N');
  });

  it('a grid axis takes it too, and nothing there or on the other side gives no target', () => {
    const d = dims()['x:left'];
    const onAxis = dropTarget(hostOf(host), d, all, axes, { x: 3, y: 7.03 }, 0.1)!;
    expect(onAxis.target).toBe('g#7');
    expect(val(dims({ 'x:left': { target: 'g#7', opt: onAxis.opt } })['x:left'])).toBe(4.9);
    expect(dropTarget(hostOf(host), d, all, axes, { x: 3, y: 6.5 }, 0.1)).toBeNull();
    // The south wall is on the host's right: not for the left dimension.
    expect(dropTarget(hostOf(host), d, all, axes, { x: 3, y: 0.1 }, 0.1)).toBeNull();
  });

  it('an end dragged past the wall it ran to measures to the next, and typed moves the end from it', () => {
    const e = dims()['e:end'];
    expect(e.target.id).toBe('E1');
    const drop = dropTarget(hostOf(host), e, all, axes, { x: 7.95, y: 2.3 }, 0.1)!;
    expect(drop.target).toBe('E2');
    const after = dims({ 'e:end': { target: 'E2', opt: drop.opt } })['e:end'];
    expect(after.options[after.opt].what).toBe('near face');
    expect(val(after)).toBe(3.9); // 7.9 − 4
    expect(Math.round(commitEnd(hostOf(host), after, 1)!.b.x * 1e6) / 1e6).toBe(6.9);
  });
});
