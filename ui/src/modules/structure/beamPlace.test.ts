import { beforeEach, describe, expect, it } from 'vitest';
const store = new Map<string, string>();
(globalThis as { localStorage?: unknown }).localStorage = { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v), removeItem: (k: string) => void store.delete(k), clear: () => store.clear() };
import { beamEnds, beamGrips3d, beamPlaceArgs, beamSectionGrips, heightArgs, placesInSpace, setBeamPlace, useBeamPlace } from './beamPlace';
import { useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';

const node = (id: string, type: string, props: Record<string, unknown>, storeyId?: string): NodeDto => ({ id, type, name: id, props, storeyId, editable: true } as unknown as NodeDto);

describe('The Beam tool off the plan (slanted members S2)', () => {
  beforeEach(() => { store.clear(); useBeamPlace.setState({ insertion: 'top', underRoof: false, underOffset: 0 }); });

  it('sends nothing more by default, the reference line and Under the roof when set, and keeps them on this computer', () => {
    expect(beamPlaceArgs()).toEqual({});
    setBeamPlace({ insertion: 'bottom' });
    expect(beamPlaceArgs()).toEqual({ insertion: 'bottom' });
    setBeamPlace({ underRoof: true, underOffset: 0.05 });
    expect(beamPlaceArgs()).toEqual({ insertion: 'bottom', under: 'roof', underOffset: 0.05 });
    expect(JSON.parse(store.get('lapin.beam.place') ?? '{}')).toEqual({ insertion: 'bottom', underRoof: true, underOffset: 0.05 });
  });

  it('places by the view\'s plane on sections, elevations and reference planes only', () => {
    expect(placesInSpace(node('s', 'LapinView', { kind: 'section' }))).toBe(true);
    expect(placesInSpace(node('e', 'LapinView', { kind: 'elevation' }))).toBe(true);
    expect(placesInSpace(node('p', 'LapinView', { kind: 'plane' }))).toBe(true);
    expect(placesInSpace(node('q', 'LapinView', { kind: 'plan' }))).toBe(false);
    expect(placesInSpace(undefined)).toBe(false);
  });

  it('gives a 3D end its height when it was snapped off the level, and leaves an end on the level to the bar', () => {
    expect(heightArgs(undefined, 0)).toEqual({});
    expect(heightArgs([0, 0], 0)).toEqual({});
    expect(heightArgs([3.2, 0], 0)).toEqual({ z1: 3.2 });
    expect(heightArgs([3, 4.5], 0)).toEqual({ z1: 3, z2: 4.5 });
  });
});

describe('A beam\'s end height grips (slanted members S2)', () => {
  beforeEach(() => {
    useSession.setState({ nodes: new Map([['st', node('st', 'IfcBuildingStorey', { elevation: 0, height: 3 })]]) } as never);
  });
  const beam = node('b', 'IfcBeam', { start: [0, 0], end: [6, 0], topOffset: 0, topOffsetEnd: 1.5 }, 'st');

  it('stand on its reference line at each end, the level above plus each offset; none on a curved beam', () => {
    expect(beamEnds(beam)).toEqual({ a: { x: 0, y: 0, z: 3 }, b: { x: 6, y: 0, z: 4.5 } });
    expect(beamEnds(node('c', 'IfcBeam', { start: [0, 0], end: [6, 0], arc: 1 }, 'st'))).toBeNull();
  });

  it('in 3D: dragging the end up sets its height in the model, one step', () => {
    const [a, b] = beamGrips3d(beam);
    expect(a.at).toEqual({ x: 0, y: 0, z: 3 });
    expect(b.step(0.5)).toEqual({ command: 'structure.setBeamEnds', args: { ids: ['b'], z2: 5 } });
    expect(a.step(0)).toBeNull();
  });

  it('in a section seeing it along: each end on the drawing, kept upright, its drag the height; none end on', () => {
    const frame = { origin: [-1, -2, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] };
    const [a, b] = beamSectionGrips(beam, { frame, view: 'sec' });
    expect(a.at).toEqual({ x: 1, y: 3 });
    expect(b.at).toEqual({ x: 7, y: 4.5 });
    expect(a.view).toBe('sec');
    expect(a.constrain!({ x: 9, y: 3.4 }, false)).toEqual({ x: 1, y: 3.4 });
    const s = a.step!({ x: 1, y: 3.4 });
    expect(s?.command).toBe('structure.setBeamEnds');
    expect((s?.args as { z1: number }).z1).toBeCloseTo(3.4, 9);
    expect(beamSectionGrips(beam, { frame: { ...frame, right: [0, 1, 0], dir: [1, 0, 0] }, view: 'x' })).toEqual([]);
    expect(beamSectionGrips(beam, undefined)).toEqual([]);
  });
});
