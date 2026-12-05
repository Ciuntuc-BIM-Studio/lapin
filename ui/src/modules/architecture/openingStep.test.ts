import { describe, expect, it } from 'vitest';
import { steppedAlong, tempDims, type OpeningRefs } from './openingDims';
import { placeAlongStepped, snapAlong } from '../../platform/anchor';

// GitHub issue #191 (decision 1164): a wall whose reference line is not in the middle of what is built. Its axis runs along +X
// from 0; a partition meets its left face at its start, its finish faces at -0.1225 and 0.1775 along the axis (its core faces
// -0.1075 and 0.1625, its axis 0.0275), so the face a door is measured from is 0.1775 from the reference line's start.
const refs = (): OpeningRefs => ({
  wallId: 'w', length: 6, start: [0, 0], dir: [1, 0], faces: { left: 0.15, right: -0.15 },
  ends: { left: [-0.1225, 6], right: [-0.1225, 6] },
  walls: [{ id: 'p', name: 'Partition', sides: ['left'], left: { faces: [-0.1225, 0.1775], core: [-0.1075, 0.1625], axis: 0.0275 }, right: { faces: [-0.1225, 0.1775], core: [-0.1075, 0.1625], axis: 0.0275 } }],
});
const wall = { a: { x: 0, y: 0 }, b: { x: 6, y: 0 }, rise: 0 };
const W = 0.9;

describe('the step snap along a wall counts from where the temporary dimension measures (issue #191)', () => {
  it('before: a 0.05 step from the reference line reads 0.0725 from the finish face, off the step', () => {
    // The door's left edge on 0.25 from the axis's start (its centre at 0.70): five steps from the reference line.
    const p = snapAlong(wall, { x: 0.71, y: 0.3 }, 0.05);
    expect(p.x - W / 2).toBeCloseTo(0.25, 9);
    const d = tempDims(refs(), 'left', p.x, W, {}, { walls: 'faces' }).find((x) => x.way === -1)!;
    expect(d.value).toBeCloseTo(0.0725, 9);
  });

  it('Faces: the dimension reads whole steps from the finish face (0.05, 0.10, 0.15)', () => {
    for (const [centre, read] of [[0.68, 0.05], [0.73, 0.1], [0.78, 0.15]] as const) {
      const along = steppedAlong(refs(), 'left', centre, W, 0.05, { walls: 'faces' })!;
      const d = tempDims(refs(), 'left', along, W, {}, { walls: 'faces' }).find((x) => x.way === -1)!;
      expect(d.value).toBeCloseTo(read, 9);
      expect(d.refS).toBeCloseTo(0.1775, 9);
    }
  });

  it('Faces of core, Centre of core, Reference line (axis): each counts from its own line', () => {
    for (const [walls, from] of [['core', 0.1625], ['coreCentre', 0.0275], ['axis', 0.0275]] as const) {
      const along = steppedAlong(refs(), 'left', 0.81, W, 0.05, { walls })!;
      const d = tempDims(refs(), 'left', along, W, {}, { walls }).find((x) => x.way === -1)!;
      expect(d.refS).toBeCloseTo(from, 9);
      expect(Math.abs(d.value / 0.05 - Math.round(d.value / 0.05))).toBeLessThan(1e-9);
    }
  });

  it("Centrelines of openings: the door's centre in whole steps from the face", () => {
    const along = steppedAlong(refs(), 'left', 0.83, W, 0.05, { walls: 'faces', opening: 'centre' })!;
    expect(along - 0.1775).toBeCloseTo(0.65, 9);
  });

  it('moves the cursor along the wall by what the rule says; an object snap still wins; no rule: from the start as before', () => {
    const rule = (c: number, w: number, s: number) => steppedAlong(refs(), 'left', c, w, s, { walls: 'faces' });
    const p = placeAlongStepped(wall, { x: 0.71, y: 0.3 }, 0.05, null, { width: W }, rule);
    expect(p.x - W / 2 - 0.1775).toBeCloseTo(0.1, 9);
    expect(p.y).toBeCloseTo(0.3, 9);
    // The left edge at the cursor (an anchor's shift of half the width): the edge is what reads whole steps.
    const q = placeAlongStepped(wall, { x: 0.27, y: 0 }, 0.05, null, { width: W, shift: W / 2 }, rule);
    expect(q.x - 0.1775).toBeCloseTo(0.1, 9);
    expect(placeAlongStepped(wall, { x: 0.71, y: 0 }, 0.05, { point: { x: 0.4, y: 0 }, exact: true }, { width: W }, rule)).toEqual({ x: 0.4, y: 0 });
    expect(placeAlongStepped(wall, { x: 0.71, y: 0 }, 0.05, null, { width: W }, null).x).toBeCloseTo(0.7, 9);
  });
});
