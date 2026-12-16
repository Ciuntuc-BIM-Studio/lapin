import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../../engine/protocol';
import { changed, inheritance, outward, pushTo, segmentAt, shellOf, STACK, type ShellRead, type ShellSegment, type ShellStorey } from './read';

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
    const spec = { source: { def: {} } };
    expect(changed(spec, JSON.stringify(spec))).toBe(false);
    expect(changed({ ...spec, storeys: { e: { edits: [] } } }, JSON.stringify(spec))).toBe(true);
    expect(changed(null, '')).toBe(false);
  });

  it('lists the transformation stack in order, Body and Build live in this stage', () => {
    expect(STACK.map((s) => s.id)).toEqual(['body', 'knives', 'rooms', 'adjust', 'style', 'build', 'roof']);
    expect(STACK.filter((s) => s.live).map((s) => s.id)).toEqual(['body', 'build']);
  });
});
