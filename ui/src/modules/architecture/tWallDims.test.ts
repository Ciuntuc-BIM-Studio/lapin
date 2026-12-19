import { describe, expect, it } from 'vitest';
import type { DimLineInfo, Host } from '../../viewport/lineDims';
import { hostEndDims, hostEndMove, hostEndPoint } from './tWallDims';

// A host 6 m along x, 0.3 thick (faces ±0.15), free at both ends; a stem 0.2 thick (core ±0.05) standing on its left face at x = 2.
const host = (joins: DimLineInfo['joins'] = { start: [], end: [], path: ['T'] }): DimLineInfo => ({
  id: 'H', name: 'Host', kind: 'wall', a: { x: 0, y: 0 }, b: { x: 6, y: 0 }, faces: [-0.15, 0.15], joins,
});
const stem = (x = 2, top = 4, joins = { start: ['H'], end: [], path: [] }): Host => ({
  id: 'T', a: { x, y: 0 }, b: { x, y: top }, ref: 0, faces: [-0.1, 0.1], core: [-0.05, 0.05], joins,
});
const r6 = (v: number) => Math.round(v * 1e6) / 1e6;

describe('a T-wall placed by a dimension to its host\'s free end (forum topic 509)', () => {
  it('measures from the stem\'s near face to the host\'s nearer free end, on the stem\'s side', () => {
    const [d] = hostEndDims(stem(), [host()], {}, 'faces');
    expect(d.key).toBe('h:start');
    expect(d.host.id).toBe('H');
    expect(d.hostEnd).toBe('start');
    expect(d.side).toBe(1);
    expect(d.y).toBe(0.15);
    // The stem's axis runs up x = 2, its left (−x) face at 1.9: the near face to the host's start.
    expect(d.ownWhat).toBe('near face');
    expect(r6(d.value)).toBe(1.9);
  });

  it('follows the dimension reference, and the dot cycles the stem\'s places', () => {
    expect(r6(hostEndDims(stem(), [host()], {}, 'axis')[0].value)).toBe(2);
    expect(r6(hostEndDims(stem(), [host()], {}, 'core')[0].value)).toBe(1.95);
    const far = hostEndDims(stem(), [host()], { 'h:start': { own: 1 } }, 'faces')[0];
    expect(far.ownWhat).toBe('far face');
    expect(r6(far.value)).toBe(2.1);
  });

  it('measures to the free end when the other is joined, and to none when both are', () => {
    const d = hostEndDims(stem(), [host({ start: ['W'], end: [], path: ['T'] })], {}, 'faces')[0];
    expect(d.hostEnd).toBe('end');
    expect(r6(d.value)).toBe(3.9);
    expect(hostEndDims(stem(), [host({ start: ['W'], end: ['E'], path: ['T'] })], {}, 'faces')).toEqual([]);
  });

  it('stands on the host\'s right face for a stem below it', () => {
    const [d] = hostEndDims(stem(4, -3), [host()], {}, 'faces');
    expect(d.side).toBe(-1);
    expect(d.y).toBe(-0.15);
    expect(d.hostEnd).toBe('end');
    expect(r6(d.value)).toBe(1.9);
    // Drawn below the host, off its right face.
    expect(r6(hostEndPoint(d, 5, 0.2).y)).toBe(-0.35);
  });

  it('is left out for a corner (the stem\'s end at the host\'s end) and for a wall joined to nothing', () => {
    expect(hostEndDims(stem(0), [host()], {}, 'faces')).toEqual([]);
    expect(hostEndDims(stem(2, 4, { start: [], end: [], path: [] }), [host()], {}, 'faces')).toEqual([]);
  });

  it('an angled stem measures where its face meets the host\'s face', () => {
    // A stem from (2, 0) leaning to (4, 2): its faces meet the host's face y = 0.15 at x = 2.15 ± 0.1·√2.
    const s: Host = { id: 'T', a: { x: 2, y: 0 }, b: { x: 4, y: 2 }, ref: 0, faces: [-0.1, 0.1], joins: { start: ['H'], end: [], path: [] } };
    const [d] = hostEndDims(s, [host()], {}, 'faces');
    expect(r6(d.value)).toBe(r6(2.15 - 0.1 * Math.SQRT2));
  });

  it('a value typed moves the stem along the host, toward or away from the free end', () => {
    const [d] = hostEndDims(stem(), [host()], {}, 'faces');
    expect(hostEndMove(d, 1.9)).toBeNull();
    const by = hostEndMove(d, 2.4)!;
    expect(r6(by[0])).toBe(0.5);
    expect(r6(by[1])).toBe(0);
    const [e] = hostEndDims(stem(4, -3), [host()], {}, 'faces');
    expect(r6(hostEndMove(e, 1)![0])).toBe(0.9);
  });
});

describe('dimensions a drag leaves alone fade (forum topic 509, post 4)', () => {
  it('are those whose value is what it was before the drag; a new one is not', async () => {
    const { stillKeys } = await import('../../viewport/TempDimMarks');
    const before = new Map([['x:left', 1.2], ['len:1', 4], ['h:start', 1.9]]);
    const now = [{ key: 'x:left', value: 1.2 }, { key: 'len:1', value: 4.5 }, { key: 'h:start', value: 1.9 + 1e-9 }, { key: 'e:end', value: 3 }];
    expect([...stillKeys(before, now)].sort()).toEqual(['h:start', 'x:left']);
  });
});
