import { describe, expect, it } from 'vitest';
import { coordSystemOf, measured, pointLine, pointsSaid } from './measure';

describe('measure', () => {
  it('adds the legs and gives the area the points enclose', () => {
    const r = measured([{ x: 0, y: 0 }, { x: 8, y: 0 }, { x: 8, y: 6 }]);
    expect(r.legs).toEqual([8, 6]);
    expect(r.total).toBe(14);
    expect(r.area).toBe(24);
    expect(measured([{ x: 0, y: 0 }, { x: 3, y: 4 }]).area).toBeNull();
  });
});

describe('measure in 3D', () => {
  it('takes the true length of a leg between points at different heights', async () => {
    const { measured3d } = await import('./measure');
    const r = measured3d([{ x: 0, y: 0 }, { x: 3, y: 0 }], [0, 4]);
    expect(r.legs[0]).toBe(5);
    expect(r.rise).toBe(4);
    expect(measured3d([{ x: 0, y: 0 }, { x: 3, y: 4 }, { x: 3, y: 4 }], [0, 0, 12]).total).toBe(17);
  });
});

describe('measure an area in space (G2 of docs/plan-gaussian-splats.md)', () => {
  it('gives a closed outline its area and perimeter in the plane that best fits it, and that plane\'s tilt', async () => {
    const { outlineArea } = await import('./measure');
    // A wall's patch, 4 × 3 m, standing in the plane y = 2.
    const wall = outlineArea([{ x: 0, y: 2, z: 0 }, { x: 4, y: 2, z: 0 }, { x: 4, y: 2, z: 3 }, { x: 0, y: 2, z: 3 }]);
    expect(wall.area).toBeCloseTo(12, 9);
    expect(wall.perimeter).toBeCloseTo(14, 9);
    expect(wall.tilt).toBeCloseTo(90, 9);
    // A roof's slope at 45°: 4 m along x, √2 · 2 m up the slope.
    const roof = outlineArea([{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 0 }, { x: 4, y: 2, z: 2 }, { x: 0, y: 2, z: 2 }]);
    expect(roof.area).toBeCloseTo(4 * 2 * Math.SQRT2, 9);
    expect(roof.tilt).toBeCloseTo(45, 9);
    // A floor's, whichever way round it is clicked.
    expect(outlineArea([{ x: 0, y: 0, z: 1 }, { x: 0, y: 5, z: 1 }, { x: 2, y: 5, z: 1 }, { x: 2, y: 0, z: 1 }]).area).toBeCloseTo(10, 9);
    // Points picked on a scan are never quite flat: the plane that fits them carries nearly the whole area.
    const rough = outlineArea([{ x: 0, y: 0, z: 0.01 }, { x: 4, y: 0, z: -0.01 }, { x: 4, y: 3, z: 0.01 }, { x: 0, y: 3, z: -0.01 }]);
    expect(rough.area).toBeCloseTo(12, 3);
  });

  it('says the running total while a chain is drawn, and the area once there are three points', async () => {
    const { measureInfo } = await import('./measure');
    expect(measureInfo([{ x: 0, y: 0, z: 0 }], 'distance')).toBeNull();
    expect(measureInfo([{ x: 0, y: 0, z: 0 }, { x: 3, y: 0, z: 4 }, { x: 3, y: 2, z: 4 }], 'distance')).toMatch(/^Total 7/);
    expect(measureInfo([{ x: 0, y: 0, z: 0 }, { x: 2, y: 0, z: 0 }], 'area')).toBeNull();
    expect(measureInfo([{ x: 0, y: 0, z: 0 }, { x: 2, y: 0, z: 0 }, { x: 2, y: 2, z: 0 }], 'area')).toMatch(/^Area 2\.00 m² · perimeter /);
  });
});

describe('measure a chain in a plan, and close it (forum topic 360, decision 1084)', () => {
  it('writes each leg at its middle, says the total, and a loop back on its start its area', async () => {
    const { legLabels, closedChain, measureInfo, measured } = await import('./measure');
    const sq = [{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 0 }, { x: 4, y: 3, z: 0 }, { x: 0, y: 3, z: 0 }, { x: 0, y: 0, z: 0 }];
    expect(legLabels(sq.slice(0, 3))).toEqual([{ at: { x: 2, y: 0, z: 0 }, length: 4 }, { at: { x: 4, y: 1.5, z: 0 }, length: 3 }]);
    expect(closedChain(sq)).toBe(true);
    expect(closedChain(sq.slice(0, 4))).toBe(false);
    // Three points back on the first is a there-and-back, not a loop.
    expect(closedChain([{ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 0, y: 0 }])).toBe(false);
    expect(measureInfo(sq, 'distance')).toMatch(/^Total 14.* · closed, area 12\.00 m²$/);
    expect(measureInfo(sq.slice(0, 4), 'distance')).not.toMatch(/area/);
    // The closing point repeated does not change the area the loop encloses.
    expect(measured(sq).area).toBe(12);
  });

  it('closes a chain that comes back to its first point in the 3D view too, and only there', async () => {
    const { clickStep } = await import('../../viewport/gesture3d');
    const g = { kind: 'polyline' as const, closes: true };
    const pts = [{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 4, y: 3 }];
    expect(clickStep(g, pts, { x: 0.01, y: 0 }, 0.05)).toEqual({ pts: [], done: [...pts, pts[0]] });
    expect(clickStep(g, pts, { x: 0, y: 3 }, 0.05)).toEqual({ pts: [...pts, { x: 0, y: 3 }], done: null });
    // Without `closes` the first point is just another point.
    expect(clickStep({ kind: 'polyline' }, pts, { x: 0.01, y: 0 }, 0.05).done).toBeNull();
  });
});

describe('calibrate a cloud\'s scale', () => {
  it('sends the two points with their heights (a plan\'s at the level) and the true distance', async () => {
    const { calibrateArgs } = await import('./cloudCalibrate');
    expect(calibrateArgs('c', { x: 1, y: 2 }, { x: 4, y: 6 }, [0.5, 1.5], 0, 10)).toEqual({ id: 'c', a: [1, 2, 0.5], b: [4, 6, 1.5], length: 10 });
    expect(calibrateArgs('c', { x: 1, y: 2 }, { x: 4, y: 6 }, undefined, 3, 10).a).toEqual([1, 2, 3]);
  });
});

describe('every corner\'s angle and a closed loop held (forum topic 360, post 3; decision 1166)', () => {
  it('writes the angle at every corner where two legs meet, and a loop\'s inside angles with a re-entrant one over 180°', async () => {
    const { cornerAngles } = await import('./measure');
    const open = cornerAngles([{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 0 }, { x: 4, y: 3, z: 0 }, { x: 8, y: 7, z: 0 }]);
    expect(open.map((c) => c.index)).toEqual([1, 2]);
    expect(open[0].degrees).toBeCloseTo(90, 9);
    expect(open[1].degrees).toBeCloseTo(135, 9);
    // An L-shaped room, clicked either way round: five corners of 90°, one of 270°.
    const l = [[0, 0], [6, 0], [6, 3], [3, 3], [3, 6], [0, 6], [0, 0]].map(([x, y]) => ({ x, y, z: 0 }));
    for (const loop of [l, [...l].reverse()]) {
      const a = cornerAngles(loop);
      expect(a).toHaveLength(6);
      expect(a.map((c) => Math.round(c.degrees)).sort((p, q) => p - q)).toEqual([90, 90, 90, 90, 90, 270]);
      expect(a.reduce((s, c) => s + c.degrees, 0)).toBeCloseTo(720, 6);
    }
    // In space, the angle the legs make (a roof's slope meeting its eave).
    const s = cornerAngles([{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 0 }, { x: 4, y: 0, z: 4 }]);
    expect(s[0].degrees).toBeCloseTo(90, 9);
    expect(cornerAngles([{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 0 }])).toEqual([]);
  });

  it('writes a loop\'s area at its centroid', async () => {
    const { loopCentre } = await import('./measure');
    expect(loopCentre([{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 0 }, { x: 4, y: 2, z: 0 }, { x: 0, y: 2, z: 0 }, { x: 0, y: 0, z: 0 }])).toEqual({ x: 2, y: 1, z: 0 });
    // An L: the centroid of its area, not the mean of its corners.
    const c = loopCentre([[0, 0], [6, 0], [6, 3], [3, 3], [3, 6], [0, 6], [0, 0]].map(([x, y]) => ({ x, y, z: 0 })));
    expect(c.x).toBeCloseTo(2.5, 9);
    expect(c.y).toBeCloseTo(2.5, 9);
  });

  it('holds a closed loop until a click or Esc lets it go, and lets it go with the tool', async () => {
    const { measure, useMeasureHeld, dismissHeldMeasure } = await import('./measure');
    const { useUi } = await import('../../app/store');
    useUi.setState({ tool: 'measure', view: 'plan' });
    const sq = [{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 4, y: 3 }, { x: 0, y: 3 }, { x: 0, y: 0 }];
    await measure.complete!({ points: sq }, { storeyId: 's', viewId: 'v', execute: async () => null });
    expect(useMeasureHeld.getState().held).toMatchObject({ where: 'plan' });
    expect(useMeasureHeld.getState().held!.points).toHaveLength(5);
    expect(dismissHeldMeasure()).toBe(true);
    expect(dismissHeldMeasure()).toBe(false);
    // An open chain is not held; a loop in 3D is held with its heights.
    await measure.complete!({ points: sq.slice(0, 3) }, { storeyId: 's', viewId: 'v', execute: async () => null });
    expect(useMeasureHeld.getState().held).toBeNull();
    await measure.complete!({ points: sq, heights: [1, 1, 1, 1, 1] }, { storeyId: 's', viewId: 'v', execute: async () => null });
    expect(useMeasureHeld.getState().held).toMatchObject({ where: '3d' });
    useUi.setState({ tool: null });
    expect(useMeasureHeld.getState().held).toBeNull();
  });

  it('puts a corner\'s angle inside the corner, outside it for a re-entrant one', async () => {
    const { cornerLabelAt } = await import('./MeasureMarks');
    const at = cornerLabelAt({ x: 0, y: 0 }, { x: 10, y: 0 }, { x: 0, y: 10 }, 90, Math.SQRT2);
    expect(at.x).toBeCloseTo(1, 9);
    expect(at.y).toBeCloseTo(1, 9);
    const re = cornerLabelAt({ x: 0, y: 0 }, { x: 10, y: 0 }, { x: 0, y: 10 }, 270, Math.SQRT2);
    expect(re.x).toBeCloseTo(-1, 9);
  });
});

describe('Measure writes each point picked on the command line (in-app report #261, decision 2191)', () => {
  const loc = { base: { x: 10, y: 5, elevation: 0, northAngle: 0 }, ucs: { x: 1, y: 1, angle: 90 } };
  it('says X and Y in a plan, X, Y and Z in space, and names the system', () => {
    // In the project's unit (millimetres by default).
    expect(pointLine(1, { x: 3.25, y: 1.2 }, loc, 'internal')).toBe('Point 1: X 3250  Y 1200 mm · Internal origin');
    expect(pointLine(2, { x: 3.25, y: 1.2, z: 2.8 }, loc, 'internal')).toBe('Point 2: X 3250  Y 1200  Z 2800 mm · Internal origin');
    expect(pointLine(1, { x: 13.25, y: 6.2 }, loc, 'project')).toBe('Point 1: X 3250  Y 1200 mm · Project base point');
    // A UCS at (1, 1) turned a quarter: the plan's +Y is its +X.
    expect(pointLine(1, { x: 1, y: 3 }, loc, 'ucs')).toBe('Point 1: X 2000  Y 0 mm · UCS');
    expect(pointLine(1, { x: 1, y: 2 }, loc, null)).toBe('Point 1: X 1000  Y 2000 mm');
  });
  it('falls back to the internal origin without a survey point or a UCS', () => {
    expect(coordSystemOf({}, 'survey')).toBe('internal');
    expect(coordSystemOf({}, 'ucs')).toBe('internal');
    expect(coordSystemOf(loc, 'ucs')).toBe('ucs');
  });
  it('writes only the points not written yet: a click adds one, Backspace takes one off, a new start writes from the first', () => {
    const a = { x: 0, y: 0 }, b = { x: 1, y: 0 }, c = { x: 1, y: 1 };
    expect(pointsSaid([], [a])).toBe(0);
    expect(pointsSaid([a], [a, b])).toBe(1);
    expect(pointsSaid([a, b], [a])).toBe(1);
    expect(pointsSaid([a, b], [c])).toBe(0);
    expect(pointsSaid([{ ...a, z: 0 }], [{ ...a, z: 3 }])).toBe(0);
  });
});

describe('Point coordinates on hover (forum topic 664)', () => {
  it('reads the snap under the cursor only in Point mode, and remembers Z only', async () => {
    const m = await import('./measure');
    const p = { x: 1, y: 2, z: 3 };
    m.setMeasureMode('distance');
    expect(m.hoverReadout(p)).toBeNull();
    m.setMeasureMode('point');
    expect(m.hoverReadout(null)).toBeNull();
    const ro = m.hoverReadout(p)!;
    expect(ro.lines.map((l) => l.label)).toContain('Z (from ±0.00)');
    expect(m.pointZOnly()).toBe(false);
    m.setPointZOnly(true);
    expect(m.pointZOnly()).toBe(true);
    m.setPointZOnly(false);
    m.setMeasureMode('distance');
  });
});
