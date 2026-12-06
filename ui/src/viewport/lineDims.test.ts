import { describe, expect, it } from 'vitest';
import { hostOf, lineDims, refOfPlace, type DimLineInfo, type DimRef } from './lineDims';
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
    expect(val(by('reference')['x:left'])).toBe(2.8);
    expect(val(by(undefined)['x:left'])).toBe(2.8);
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
    expect(val(d)).toBe(1.7);
  });

  it('a dot\'s "make this the default" takes the reference its ends come to', () => {
    expect(refOfPlace('near core face', 'near core face')).toBe('core');
    expect(refOfPlace('far core face')).toBe('core');
    expect(refOfPlace('near face', 'near face')).toBe('faces');
    expect(refOfPlace('near face', 'reference')).toBe('reference');
    expect(refOfPlace('axis', 'axis')).toBe('axis');
  });

  it('is kept in the preferences, the reference line by default; anything else unreadable falls back on it', () => {
    expect(DEFAULT_PREFS.tempDimRef).toBe('core');
    expect(readPrefs(null).tempDimRef).toBe('core');
    expect(readPrefs({ tempDimRef: 'core' }).tempDimRef).toBe('core');
    expect(readPrefs({ tempDimRef: 'skin' }).tempDimRef).toBe('core');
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
