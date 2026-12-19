/** The command line's state machine, with the engine mocked: steps, keywords, and points fed faster than the engine replies. */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, edgePolygon, feedPoint, HISTORY_LINES, regularPolygon, startCommand, submit, useCad } from './session';
import { useStandards } from '../../engine/unitsStore';
import { useUi } from '../../app/store';

const P = (x: number, y: number): Vec2 => ({ x, y });
/** The segments drawn, as "x,y-x,y". */
const drawn = () => engine.execute.mock.calls
  .filter(([cmd]) => cmd === 'drafting.draw')
  .flatMap(([, args]) => (args as { shapes: { type: string; a?: number[]; b?: number[] }[] }).shapes)
  .map((s) => `${s.a?.join(',')}-${s.b?.join(',')}`);

beforeEach(() => {
  engine.execute.mockReset();
  engine.undo.mockReset();
  // The engine replies a few ticks later, as over the socket.
  engine.execute.mockImplementation(() => new Promise((r) => setTimeout(() => r({ ids: ['x'] }), 5)));
  engine.undo.mockImplementation(() => new Promise((r) => setTimeout(() => r(true), 5)));
  cancel(true);
  useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [] });
});

async function lineThrough(...pts: Vec2[]) {
  await startCommand('LINE');
  for (const p of pts) await feedPoint(p);
}

describe('LINE', () => {
  it('chains points fed in the same tick: a→b, b→c, not a→b twice', async () => {
    await startCommand('LINE');
    await feedPoint(P(0, 0));
    await Promise.all([feedPoint(P(1, 0)), feedPoint(P(1, 1))]);
    expect(drawn()).toEqual(['0,0-1,0', '1,0-1,1']);
    expect(useCad.getState().step?.base).toEqual(P(1, 1));
  });

  it('U takes back the last segment and continues from the point before', async () => {
    await lineThrough(P(0, 0), P(1, 0), P(1, 1));
    await submit('U');
    expect(engine.undo).toHaveBeenCalledTimes(1);
    expect(useCad.getState().step?.base).toEqual(P(1, 0));
    await feedPoint(P(2, 0));
    expect(drawn()).toEqual(['0,0-1,0', '1,0-1,1', '1,0-2,0']);
  });

  it('a refused segment is not taken: the line goes on from where it was and U undoes nothing of before', async () => {
    await lineThrough(P(0, 0));
    engine.execute.mockImplementationOnce(() => Promise.resolve(null));
    await feedPoint(P(1, 0));
    expect(useCad.getState().step?.base).toEqual(P(0, 0));
    await submit('U');
    expect(engine.undo).not.toHaveBeenCalled();
  });

  it('C closes back to the first point and ends', async () => {
    await lineThrough(P(0, 0), P(1, 0), P(1, 1));
    await submit('C');
    expect(drawn()).toEqual(['0,0-1,0', '1,0-1,1', '1,1-0,0']);
    expect(useCad.getState().command).toBeNull();
  });

  it('Enter ends the command; Enter again repeats it', async () => {
    await lineThrough(P(0, 0), P(1, 0));
    await submit('');
    expect(useCad.getState().command).toBeNull();
    expect(useCad.getState().step).toBeNull();
    await submit('');
    expect(useCad.getState().command).toBe('LINE');
    expect(useCad.getState().step?.prompt).toBe('First point');
  });

  it('a typed relative point continues from the last one', async () => {
    await lineThrough(P(0, 0));
    // In the project's unit (millimetres): 2 m along x.
    await submit('@2000,0');
    expect(drawn()).toEqual(['0,0-2,0']);
  });

  it('Escape while the engine works does not bring the command back', async () => {
    await lineThrough(P(0, 0));
    const pending = feedPoint(P(1, 0));
    cancel();
    await pending;
    expect(useCad.getState().command).toBeNull();
    expect(useCad.getState().step).toBeNull();
  });
});

describe('RECTANGLE (forum topic 353)', () => {
  const polys = () => engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw').map(([, a]) => (a as { shapes: { pts: number[][]; closed?: boolean }[] }).shapes[0]);
  afterEach(() => useCad.setState({ rectRotated: false }));

  it('draws by two opposite corners', async () => {
    await startCommand('RECTANGLE');
    await feedPoint(P(0, 0));
    await feedPoint(P(4, 3));
    expect(polys()).toEqual([{ type: 'polyline', pts: [[0, 0], [4, 0], [4, 3], [0, 3]], closed: true }]);
  });

  it('R draws a rotated one by three clicks: the start, the first side, then the width on the cursor\'s side; the way is kept', async () => {
    await startCommand('RECTANGLE');
    await submit('R');
    expect(useCad.getState().rectRotated).toBe(true);
    await feedPoint(P(0, 0));
    await feedPoint(P(3, 4));
    // 2 to the left of the side (0,0) → (3,4): its normal is (-0.8, 0.6).
    await feedPoint(P(-1.6 + 1.5, 1.2 + 2));
    const r = polys()[0];
    expect(r.closed).toBe(true);
    const want = [[0, 0], [3, 4], [1.4, 5.2], [-1.6, 1.2]];
    r.pts.forEach((p, i) => { expect(p[0]).toBeCloseTo(want[i][0]); expect(p[1]).toBeCloseTo(want[i][1]); });
    expect(useCad.getState().command).toBeNull();
    await startCommand('RECTANGLE');
    expect(useCad.getState().step?.prompt).toBe('Start of the first side [Corners]');
  });

  it('takes a typed width, signed by the cursor\'s side; a nought width asks again', async () => {
    useCad.setState({ rectRotated: true });
    await startCommand('RECTANGLE');
    await feedPoint(P(0, 0));
    await feedPoint(P(5, 0));
    await feedPoint(P(2, 0));
    expect(polys()).toEqual([]);
    expect(useCad.getState().step?.prompt).toMatch(/^Width/);
    useCad.setState({ cursor: P(2, -1) });
    await submit('2000');
    const r = polys()[0];
    expect(r.pts.map((p) => p.map((v) => Math.round(v * 1000) / 1000))).toEqual([[0, 0], [5, 0], [5, -2], [0, -2]]);
  });
});

describe('PLINE', () => {
  it('collects points and draws one polyline on Enter', async () => {
    await startCommand('PLINE');
    await Promise.all([feedPoint(P(0, 0)), feedPoint(P(1, 0)), feedPoint(P(1, 1))]);
    await submit('');
    const shapes = engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw').map(([, a]) => (a as { shapes: unknown[] }).shapes[0]);
    expect(shapes).toEqual([{ type: 'polyline', pts: [[0, 0], [1, 0], [1, 1]], closed: false }]);
  });

  const plines = () => engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw').map(([, a]) => (a as { shapes: { bulges?: number[]; closed?: boolean }[] }).shapes[0]);

  it('A draws arc sides tangent to the side before, L goes back to lines; the bulges go with the polyline (decision 998)', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await feedPoint(P(1, 0));
    await submit('A');
    expect(useCad.getState().plineArc).toBe(true);
    expect(useCad.getState().step?.prompt).toContain('Arc end point');
    // Leaving (1, 0) along x, ending at (1, 2): a half circle turning left.
    await feedPoint(P(1, 2));
    await submit('L');
    await feedPoint(P(0, 2));
    await submit('');
    const shapes = plines();
    expect(shapes).toHaveLength(1);
    expect(shapes[0]).toMatchObject({ type: 'polyline', pts: [[0, 0], [1, 0], [1, 2], [0, 2]], closed: false });
    expect(shapes[0].bulges?.[0]).toBe(0);
    expect(shapes[0].bulges?.[1]).toBeCloseTo(1, 12);
    expect(shapes[0].bulges?.[2]).toBe(0);
  });

  it('Close in arc mode closes with a tangent arc; a point behind the tangent is refused', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await feedPoint(P(2, 0));
    await submit('A');
    // A half circle up to (2, 2), round (2, 1): it arrives heading along −x, so (5, 2) lies behind it.
    await feedPoint(P(2, 2));
    await feedPoint(P(5, 2));
    expect(useCad.getState().history.at(-1)).toContain('behind');
    await submit('C');
    const shapes = plines();
    expect(shapes[0].closed).toBe(true);
    expect(shapes[0].bulges?.[1]).toBeCloseTo(1, 12);
    expect(shapes[0].bulges?.[2]).toBeCloseTo(Math.tan(Math.PI / 8), 12);
  });

  it('S, R and CE draw arc sides through a second point, of a radius and about a centre (decision 998, stage 3)', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await feedPoint(P(2, 0));
    await submit('A');
    expect(useCad.getState().step?.prompt).toContain('Second point');
    // Through (3, 1) to (2, 2): a half circle about (2, 1), turning left (anticlockwise).
    await submit('S');
    await feedPoint(P(3, 1));
    await feedPoint(P(2, 2));
    // Radius 1 to (0, 2): heading −x, the end straight ahead, so a half circle's chord is 2... the shorter way, turning left.
    await submit('R');
    await submit('1000');
    await feedPoint(P(0, 2));
    // About the centre (0, 3) to the ray toward (0, 10): a half turn round to (0, 4).
    await submit('CE');
    await feedPoint(P(0, 3));
    await feedPoint(P(0, 10));
    await submit('');
    const shapes = plines();
    const pts = (shapes[0] as unknown as { pts: number[][] }).pts;
    expect(pts.slice(0, 4)).toEqual([[0, 0], [2, 0], [2, 2], [0, 2]]);
    expect(pts[4][0]).toBeCloseTo(0, 12);
    expect(pts[4][1]).toBeCloseTo(4, 12);
    expect(shapes[0].bulges?.[1]).toBeCloseTo(1, 9);
    expect(Math.abs(shapes[0].bulges?.[2] ?? 0)).toBeCloseTo(1, 9);
    expect(Math.abs(shapes[0].bulges?.[3] ?? 0)).toBeCloseTo(1, 9);
  });

  it('A (Angle) and D (Direction) in arc mode take an included angle or a start direction, then the end (decision 998, stage 4)', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await feedPoint(P(2, 0));
    await submit('A');
    expect(useCad.getState().plineArc).toBe(true);
    expect(useCad.getState().step?.prompt).toContain('Angle');
    // A in arc mode is Angle: 90° anticlockwise to (2, 2), not tangent to the side before.
    await submit('A');
    expect(useCad.getState().step?.prompt).toContain('Included angle');
    await submit('90');
    await feedPoint(P(2, 2));
    // D: leaving (2, 2) along +y (typed 90°), ending at (0, 4): a quarter circle about (0, 2)... tangent +y at (2, 2).
    await submit('D');
    await submit('90');
    await feedPoint(P(0, 4));
    // D by a point: leaving (0, 4) toward (0, 5) (+y), ending at (-2, 4): a half circle turning left.
    await submit('D');
    await feedPoint(P(0, 5));
    await feedPoint(P(-2, 4));
    await submit('');
    const shapes = plines();
    expect((shapes[0] as unknown as { pts: number[][] }).pts).toEqual([[0, 0], [2, 0], [2, 2], [0, 4], [-2, 4]]);
    expect(useCad.getState().plineArc).toBe(true);
    expect(shapes[0].bulges?.[1]).toBeCloseTo(Math.tan(Math.PI / 8), 12);
    expect(shapes[0].bulges?.[2]).toBeCloseTo(Math.tan(Math.PI / 8), 12);
    expect(shapes[0].bulges?.[3]).toBeCloseTo(1, 12);
  });

  it('Angle refuses 0° and a whole turn; Direction an end behind it', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await submit('A');
    await submit('A');
    await submit('0');
    expect(useCad.getState().history.at(-1)).toContain('360');
    await submit('-90');
    await feedPoint(P(1, 0));
    await submit('D');
    await submit('0');
    await feedPoint(P(-3, 0));
    expect(useCad.getState().history.at(-1)).toContain('behind');
    await submit('');
    expect(plines()[0].bulges?.[0]).toBeCloseTo(-Math.tan(Math.PI / 8), 12);
  });

  it('R refuses an end farther than a diameter, S three points in a line', async () => {
    await startCommand('PLINE');
    await feedPoint(P(0, 0));
    await submit('A');
    await submit('R');
    await submit('1000');
    await feedPoint(P(5, 0));
    expect(useCad.getState().history.at(-1)).toContain('diameter');
    await submit('S');
    await feedPoint(P(1, 0));
    await feedPoint(P(2, 0));
    expect(useCad.getState().history.at(-1)).toContain('one line');
  });
});

describe('typed values and the project\'s unit', () => {
  const offsets = () => engine.execute.mock.calls.filter(([c]) => c === 'drafting.offset').map(([, a]) => a as Record<string, unknown>);
  const pickable = () => useCad.setState({ host: { viewId: 'v', pickDraft: () => ({ id: 'l1', shape: { type: 'line', a: P(0, 0), b: P(10, 0) } }), pickAny: () => null, shapeOf: () => null } });
  afterEach(() => { useStandards.setState({ units: 'mm' }); useUi.setState({ selected: [] }); });

  it('reads an OFFSET distance in millimetres (500 is half a metre), with its own unit or in feet and inches, and shows it so', async () => {
    useStandards.setState({ units: 'mm' });
    pickable();
    await startCommand('OFFSET');
    await submit('500');
    expect(useCad.getState().offset).toBeCloseTo(0.5, 9);
    expect(useCad.getState().step?.prompt).toContain('500 mm');
    await submit('2m');
    expect(useCad.getState().offset).toBeCloseTo(2, 9);
    await submit('1500+250');
    expect(useCad.getState().offset).toBeCloseTo(1.75, 9);
    useStandards.setState({ units: 'ft-in' });
    await submit('1\'6"');
    expect(useCad.getState().offset).toBeCloseTo(0.4572, 9);
    await feedPoint(P(1, 1));
    await feedPoint(P(2, 3));
    expect(offsets()[0]).toEqual({ id: 'l1', side: [2, 3], distance: useCad.getState().offset });
  });

  it('offsets Through a point picked, again until Enter', async () => {
    pickable();
    await startCommand('OFFSET');
    await submit('T');
    expect(useCad.getState().step?.prompt).toContain('through a point');
    await feedPoint(P(1, 0));
    await feedPoint(P(3, 0.75));
    await feedPoint(P(1, 0));
    await feedPoint(P(3, -2));
    expect(offsets()).toEqual([{ id: 'l1', side: [3, 0.75], through: true }, { id: 'l1', side: [3, -2], through: true }]);
    await submit('');
    expect(useCad.getState().step).toBeNull();
    useCad.setState({ offsetThrough: false });
  });

  it('never reads an angle or a factor in the project\'s unit: ROTATE 90 is 90°, SCALE 2 is twice, in millimetres too', async () => {
    useStandards.setState({ units: 'mm' });
    useUi.setState({ selected: ['a'] });
    await startCommand('ROTATE');
    await feedPoint(P(0, 0));
    await submit('90');
    await startCommand('SCALE');
    await feedPoint(P(0, 0));
    await submit('2,5');
    const calls = engine.execute.mock.calls.map(([c, a]) => [c, a] as [string, Record<string, unknown>]);
    expect(calls.find(([c]) => c === 'element.transform')?.[1].angle).toBe(90);
    expect(calls.find(([c]) => c === 'drafting.transform')?.[1].factor).toBe(2.5);
  });

  describe('ROTATE Reference and Copy', () => {
    const transforms = () => engine.execute.mock.calls.filter(([c]) => c === 'element.transform').map(([, a]) => a as Record<string, unknown>);
    beforeEach(() => { useUi.setState({ selected: ['a'] }); });

    it('Reference: hinge, reference point, new point; the turn is the difference', async () => {
      await startCommand('ROTATE');
      await feedPoint(P(0, 0));
      await submit('R');
      await feedPoint(P(1, 0));
      await feedPoint(P(0, 2));
      expect(transforms()).toHaveLength(1);
      expect(transforms()[0].angle).toBeCloseTo(90, 9);
      expect(transforms()[0].copy).toBeUndefined();
    });

    it('Reference with typed angles: 30 then 75 turns by 45', async () => {
      await startCommand('ROTATE');
      await feedPoint(P(0, 0));
      await submit('R');
      await submit('30');
      await submit('75');
      expect(transforms()[0].angle).toBeCloseTo(45, 9);
    });

    it('Reference: a reference point, then a typed new direction (mixed)', async () => {
      await startCommand('ROTATE');
      await feedPoint(P(1, 1));
      await submit('R');
      await feedPoint(P(2, 2));
      await submit('90');
      expect(transforms()[0].angle).toBeCloseTo(45, 9);
    });

    it('the ribbon\'s Rotate (ROTATEREF) goes hinge → reference point → target point', async () => {
      await startCommand('ROTATEREF');
      await feedPoint(P(0, 0));
      expect(useCad.getState().step?.prompt).toContain('Reference point');
      await feedPoint(P(2, 0));
      await feedPoint(P(0, 3));
      expect(transforms()).toHaveLength(1);
      expect(transforms()[0].angle).toBeCloseTo(90, 9);
    });

    it('ROTATEREF: an angle typed at the reference step is the turn itself, at the target step the new direction', async () => {
      await startCommand('ROTATEREF');
      await feedPoint(P(0, 0));
      await submit('30');
      expect(transforms()[0].angle).toBe(30);
      engine.execute.mockClear();
      await startCommand('ROTATEREF');
      await feedPoint(P(0, 0));
      await feedPoint(P(1, 1));          // reference 45°
      await submit('90');                // new direction 90°
      expect(transforms()[0].angle).toBeCloseTo(45, 9);
    });

    it('ROTATEREF keeps Copy', async () => {
      await startCommand('ROTATEREF');
      await feedPoint(P(0, 0));
      await submit('C');
      await submit('20');
      expect(transforms()[0]).toMatchObject({ angle: 20, copy: true });
    });

    it('Copy turns a copy', async () => {
      await startCommand('ROTATE');
      await feedPoint(P(0, 0));
      await submit('C');
      expect(useCad.getState().step?.prompt).toContain('Copy: yes');
      await submit('45');
      expect(transforms()[0]).toMatchObject({ op: 'rotate', angle: 45, copy: true });
    });

    it('the preview turns the selection with the cursor', async () => {
      useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => ({ type: 'line', a: P(1, 0), b: P(2, 0) }) } });
      await startCommand('ROTATE');
      await feedPoint(P(0, 0));
      const pv = useCad.getState().step!.preview!(P(0, 5));
      const l = pv.find((sh) => sh.type === 'line' && Math.abs((sh as { a: Vec2 }).a.x) < 1e-9 && (sh as { a: Vec2 }).a.y > 0.5);
      expect(l).toBeTruthy();
    });
  });
});

describe('constraints recorded while drawing (decision 520, C2)', () => {
  const sketch = () => engine.useSession.getState.mockReturnValue({
    error: null,
    nodes: new Map([
      ['d1', { id: 'd1', props: { predefinedType: 'DRAFT', viewId: 'v', shape: { type: 'line', a: [0, 0], b: [4, 0] } } }],
      ['s1', { id: 's1', props: { operation: 'extrude', profile: 'd1' } }],
    ]),
  });
  const added = () => engine.execute.mock.calls.filter(([c]) => c === 'studio.drawConstrained').map(([, a]) => a as { shapes: unknown[]; constraints?: { kind: string; refs: ({ shape: string; part: string } | { new: number; part: string })[]; value?: number }[] });
  const aim = (p: Vec2, mode?: string, shapeId?: string, lock?: string) => useCad.setState({ aim: { point: p, kind: 'point', guides: [], ...(mode ? { mode } : {}), ...(shapeId ? { shapeId } : {}), ...(lock ? { lock } : {}) } as never });
  beforeEach(async () => {
    sketch();
    const { setPrefs } = await import('../../app/prefs');
    setPrefs({ constrainWhileDrawing: true });
  });

  it('an endpoint snap and a held ortho line become a coincidence and a horizontal side, sent with the line as one command', async () => {
    await startCommand('LINE');
    aim(P(4, 0), 'endpoint', 'd1');
    await feedPoint(P(4, 0));
    aim(P(9, 0), undefined, undefined, 'ortho');
    await feedPoint(P(9, 0));
    const [call] = added();
    expect(call.constraints?.map((c) => c.kind)).toEqual(['coincident', 'horizontal']);
    expect(call.constraints?.[0].refs).toEqual([{ new: 0, part: 'start' }, { shape: 'd1', part: 'end' }]);
    expect(call.shapes).toHaveLength(1);
    // Drawn once: not again by drafting.draw.
    expect(engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw')).toHaveLength(0);
  });

  it('a chain joins the next line to the one drawn before it by the id the engine gave it', async () => {
    await startCommand('LINE');
    aim(P(0, 5));
    await feedPoint(P(0, 5));
    aim(P(3, 5), undefined, undefined, 'ortho');
    await feedPoint(P(3, 5));
    aim(P(3, 8), undefined, undefined, 'ortho');
    await feedPoint(P(3, 8));
    const calls = added();
    expect(calls).toHaveLength(2);
    expect(calls[1].constraints?.[0]).toEqual({ kind: 'coincident', refs: [{ new: 0, part: 'start' }, { shape: 'x', part: 'end' }] });
  });

  it('a typed length is a driving dimension of the side', async () => {
    await startCommand('LINE');
    aim(P(0, 5));
    await feedPoint(P(0, 5));
    aim(P(0.5, 5.1));
    await feedPoint(P(3, 5), { length: 3 });
    expect(added()[0].constraints).toEqual([{ kind: 'distance', refs: [{ new: 0, part: 'whole' }], value: 3 }]);
  });

  it('a rectangle is two horizontal and two vertical sides; a typed radius a radius', async () => {
    await startCommand('RECTANGLE');
    await feedPoint(P(0, 0));
    await feedPoint(P(5, 2));
    expect(added()[0].constraints?.map((c) => c.kind)).toEqual(['horizontal', 'vertical', 'horizontal', 'vertical']);
    engine.execute.mockClear();
    await startCommand('CIRCLE');
    await feedPoint(P(10, 10));
    await submit('2');
    expect(added()[0].constraints).toEqual([{ kind: 'radius', refs: [{ new: 0, part: 'whole' }], value: 0.002 }]);
  });

  it('records nothing with the setting off, in a view that is no sketch, or with the point placed free', async () => {
    const { setPrefs } = await import('../../app/prefs');
    setPrefs({ constrainWhileDrawing: false });
    await startCommand('RECTANGLE');
    await feedPoint(P(0, 0)); await feedPoint(P(5, 2));
    expect(added()).toEqual([]);
    setPrefs({ constrainWhileDrawing: true });
    engine.useSession.getState.mockReturnValue({ nodes: new Map(), error: null });
    await startCommand('RECTANGLE');
    await feedPoint(P(0, 0)); await feedPoint(P(5, 2));
    expect(added()).toEqual([]);
  });

  // Record constraints (decision 3804, stage U6): plain Draft records only with its own switch on, off by default.
  it('Record constraints off on plain Draft: a rectangle on a plan that is no sketch records nothing, exactly as before', async () => {
    const { setPrefs, usePrefs } = await import('../../app/prefs');
    expect(usePrefs.getState().recordConstraintsDraft).toBe(false);
    setPrefs({ recordConstraintsDraft: false });
    engine.useSession.getState.mockReturnValue({ nodes: new Map(), error: null });
    await startCommand('RECTANGLE');
    await feedPoint(P(0, 0));
    await submit('@3,2');
    expect(added()).toEqual([]);
    expect(engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw')).toHaveLength(1);
  });

  it('Record constraints on in plain Draft: the rectangle keeps its four right angles and its driving 3 × 2 m, one command', async () => {
    const { setPrefs } = await import('../../app/prefs');
    setPrefs({ recordConstraintsDraft: true });
    engine.useSession.getState.mockReturnValue({ nodes: new Map(), error: null });
    try {
      await startCommand('RECTANGLE');
      await feedPoint(P(0, 0));
      await submit('@3000,2000'); // millimetres, the test project's unit
      const [call] = added();
      expect(call.constraints?.map((c) => c.kind)).toEqual(['horizontal', 'vertical', 'horizontal', 'vertical', 'distance', 'distance']);
      expect(call.constraints?.slice(4).map((c) => c.value)).toEqual([3, 2]);
      expect(engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw')).toHaveLength(0);
    } finally { setPrefs({ recordConstraintsDraft: false }); }
  });

  it('the switch turns the place it is read for: a sketch\'s own, or plain Draft\'s', async () => {
    const { usePrefs, setPrefs } = await import('../../app/prefs');
    const { recordPlace, recordsConstraints, switchRecordConstraints } = await import('./recordSwitch');
    expect(recordPlace('v')).toBe('sketch');
    expect(recordsConstraints('v')).toBe(true);
    engine.useSession.getState.mockReturnValue({ nodes: new Map(), error: null });
    expect(recordPlace('plain')).toBe('draft');
    expect(recordPlace('plain', 'profile')).toBe('sketch');
    expect(recordsConstraints('plain')).toBe(false);
    expect(switchRecordConstraints('plain')).toBe(true);
    expect(usePrefs.getState()).toMatchObject({ recordConstraintsDraft: true, constrainWhileDrawing: true });
    expect(switchRecordConstraints('plain')).toBe(false);
    setPrefs({ recordConstraintsDraft: false });
  });

  it('draws the shape alone when the constrained drawing cannot run (no Studio)', async () => {
    await startCommand('RECTANGLE');
    engine.execute.mockImplementation((cmd: string) => new Promise((r) => setTimeout(() => r(cmd === 'studio.drawConstrained' ? null : { ids: ['x'] }), 2)));
    await feedPoint(P(0, 0)); await feedPoint(P(5, 2));
    expect(engine.execute.mock.calls.map(([c]) => c)).toEqual(['studio.drawConstrained', 'drafting.draw']);
  });
});

describe('CONNECT (in-app idea #320)', () => {
  const nodes = new Map([['w1', { id: 'w1', type: 'IfcWall' }], ['w2', { id: 'w2', type: 'IfcWall' }], ['r1', { id: 'r1', type: 'LapinRailing' }]]);
  beforeEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes, error: null }) as never); });
  afterEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes: new Map(), error: null })); });

  it('two drafted lines go to their crossing: fillet with a radius of nothing, the remembered radius untouched', async () => {
    useCad.setState({ radius: 0.7 });
    let n = 0;
    useCad.getState().host!.pickDraft = () => ({ id: `d${++n}`, shape: { type: 'line', a: P(0, 0), b: P(1, 0) } });
    await startCommand('CONNECT');
    await feedPoint(P(0.5, 0));
    await feedPoint(P(2, 1));
    expect(engine.execute).toHaveBeenCalledWith('drafting.fillet', { a: 'd1', atA: [0.5, 0], b: 'd2', atB: [2, 1], radius: 0 });
    expect(useCad.getState().radius).toBe(0.7);
    expect(engine.execute).not.toHaveBeenCalledWith('drafting.join', expect.anything());
  });

  it('Combine then joins the two into one polyline', async () => {
    let n = 0;
    useCad.getState().host!.pickDraft = () => ({ id: `d${++n}`, shape: { type: 'line', a: P(0, 0), b: P(1, 0) } });
    engine.execute.mockImplementation(() => Promise.resolve({ joined: 1 }));
    await startCommand('CONNECT');
    await submit('C');
    await feedPoint(P(0.5, 0));
    await feedPoint(P(2, 1));
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.join', { ids: ['d1', 'd2'] });
    expect(useCad.getState().history.at(-1)).toContain('Combined');
  });

  it('two walls are connected on their axes with a radius of nothing; a railing is refused', async () => {
    const pickAt = (id: string) => (useCad.getState().host!.pickAny = () => id);
    useCad.setState({ filletLine: 'inside' });
    await startCommand('CORNER');
    pickAt('r1'); await feedPoint(P(1, 0));
    expect(engine.execute).not.toHaveBeenCalled();
    pickAt('w1'); await feedPoint(P(1, 0));
    pickAt('w2'); await feedPoint(P(5, 3));
    expect(engine.execute).toHaveBeenCalledWith('architecture.filletWalls', { a: 'w1', b: 'w2', atA: [1, 0], atB: [5, 3], radius: 0, line: 'axis' });
  });
});

describe('FILLET and CHAMFER on walls and railings', () => {
  const nodes = new Map([['w1', { id: 'w1', type: 'IfcWall' }], ['w2', { id: 'w2', type: 'IfcWall' }], ['r1', { id: 'r1', type: 'LapinRailing' }]]);
  const pickAt = (id: string) => (useCad.getState().host!.pickAny = () => id);
  beforeEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes, error: null }) as never); });
  afterEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes: new Map(), error: null })); });

  it('two walls picked in a plan are filleted by the engine with the radius, the line and where each was picked', async () => {
    await startCommand('FILLET');
    await submit('800');
    await submit('I');
    pickAt('w1'); await feedPoint(P(1, 0));
    pickAt('w2'); await feedPoint(P(5, 3));
    expect(engine.execute).toHaveBeenCalledWith('architecture.filletWalls', { a: 'w1', b: 'w2', atA: [1, 0], atB: [5, 3], radius: 0.8, line: 'inside' });
    expect(useCad.getState().command).toBeNull();
  });

  it('walls that differ: Yes takes the first one\'s', async () => {
    engine.execute.mockImplementationOnce(() => Promise.resolve(null));
    engine.useSession.getState.mockImplementation(() => ({ nodes, error: 'The walls differ (height): fillet them with the first wall\'s, or make them alike first.' }) as never);
    await startCommand('CHAMFER');
    pickAt('w1'); await feedPoint(P(1, 0));
    pickAt('w2'); await feedPoint(P(5, 3));
    expect(useCad.getState().step?.prompt).toMatch(/differ/);
    await submit('Y');
    expect(engine.execute).toHaveBeenLastCalledWith('architecture.chamferWalls', expect.objectContaining({ a: 'w1', b: 'w2', matchFirst: true }));
  });

  it('P (Polyline) rounds every corner of the polyline picked, and says how many were skipped (decision 998, stage 3)', async () => {
    engine.execute.mockImplementation(() => Promise.resolve({ id: 'd1', filleted: 3, skipped: 1 }));
    useCad.getState().host!.pickDraft = () => ({ id: 'd1', shape: { type: 'polyline', pts: [P(0, 0), P(2, 0), P(2, 2), P(0, 2)], closed: true } });
    await startCommand('FILLET');
    await submit('500');
    await submit('P');
    pickAt(null as unknown as string);
    await feedPoint(P(1, 0));
    expect(engine.execute).toHaveBeenCalledWith('drafting.fillet', { a: 'd1', polyline: true, radius: 0.5 });
    expect(useCad.getState().history.at(-1)).toContain('3 corners filleted, 1 skipped');
  });

  it('a railing picked twice rounds the corner between the segments picked; a wall after it is not taken', async () => {
    await startCommand('FILLET');
    pickAt('r1'); await feedPoint(P(1, 0));
    pickAt('w1'); await feedPoint(P(3, 0));
    expect(engine.execute).not.toHaveBeenCalled();
    pickAt('r1'); await feedPoint(P(4, 2));
    expect(engine.execute).toHaveBeenCalledWith('architecture.filletRailings', expect.objectContaining({ a: 'r1', b: 'r1', atA: [1, 0], atB: [4, 2] }));
  });
});

describe('edits on elements: TRIM/EXTEND on walls, TRIMEXTEND, SPLITELEMENT, OFFSET', () => {
  const nodes = new Map<string, unknown>([
    ['w1', { id: 'w1', type: 'IfcWall', props: { start: [0, 0], end: [6, 0] } }],
    ['w2', { id: 'w2', type: 'IfcWall', props: { start: [4, -2], end: [4, 2] } }],
    ['b1', { id: 'b1', type: 'IfcBeam', props: { start: [0, 5], end: [8, 5] } }],
    ['s1', { id: 's1', type: 'IfcSlab', props: {} }],
    ['r1', { id: 'r1', type: 'LapinRailing', props: { points: [[0, 0], [4, 0]] } }],
    ['p1', { id: 'p1', type: 'IfcPavement', props: { path: [[0, 0], [20, 0]] } }],
    ['roof1', { id: 'roof1', type: 'IfcRoof', props: { contour: [[0, 0], [10, 0], [10, 6], [0, 6]] } }],
  ]);
  const pickAt = (id: string | null) => (useCad.getState().host!.pickAny = () => id);
  const draftAt = (shape: unknown) => (useCad.getState().host!.pickDraft = () => (shape ? { id: 'd1', shape: shape as never } : null));
  beforeEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes, error: null }) as never); draftAt(null); });
  afterEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes: new Map(), error: null })); });

  it('TRIM takes a wall picked in a plan, which the old click never reached', async () => {
    await startCommand('TRIM');
    pickAt('w1'); await feedPoint(P(5, 0));
    expect(engine.execute).toHaveBeenCalledWith('architecture.trimWall', { id: 'w1', at: [5, 0] });
    expect(useCad.getState().command).toBe('TRIM');
  });

  it('TRIMEXTEND brings elements to a boundary element by the face asked, and floors to its straight axis', async () => {
    await startCommand('TRIMEXTEND');
    await submit('N');
    pickAt('w2'); await feedPoint(P(4, 1));
    pickAt('w1'); await feedPoint(P(1, 0));
    expect(engine.execute).toHaveBeenCalledWith('element.trimExtend', { id: 'w1', at: [1, 0], boundary: 'w2', face: 'near' });
    pickAt('s1'); await feedPoint(P(2, 1));
    expect(engine.execute).toHaveBeenCalledWith('architecture.trimOutline', { id: 's1', a: [4, -2], b: [4, 2], keep: [2, 1] });
    await submit('');
    expect(useCad.getState().command).toBeNull();
  });

  it('TRIMEXTEND to a drafted polyline takes the segment nearest the pick', async () => {
    await startCommand('TRIMEXTEND');
    draftAt({ type: 'polyline', pts: [P(0, 0), P(10, 0), P(10, 10)], closed: false });
    await feedPoint(P(10, 4));
    draftAt(null);
    pickAt('b1'); await feedPoint(P(2, 5));
    expect(engine.execute).toHaveBeenCalledWith('element.trimExtend', { id: 'b1', at: [2, 5], line: [[10, 0], [10, 10]] });
  });

  it('TRIMEXTEND brings a drafted line to a wall, its face asked (forum topic 235)', async () => {
    await startCommand('TRIMEXTEND');
    await submit('N');
    pickAt('w2'); await feedPoint(P(4, 1));
    pickAt(null); draftAt({ type: 'line', a: P(0, 3), b: P(2, 3) });
    await feedPoint(P(1, 3));
    expect(engine.execute).toHaveBeenCalledWith('drafting.trimExtend', { id: 'd1', at: [1, 3], boundary: 'w2', face: 'near' });
  });

  it('TRIMEXTEND takes a grid axis or a railing\'s segment as the boundary, by its line (forum topic 235)', async () => {
    const host = useCad.getState().host!;
    host.outlinesOf = (id: string) => (id === 'g#A' ? [{ type: 'line', a: P(9, -10), b: P(9, 10) }] : []) as never;
    await startCommand('TRIMEXTEND');
    pickAt('g#A'); await feedPoint(P(9, 1));
    pickAt('w1'); await feedPoint(P(1, 0));
    expect(engine.execute).toHaveBeenCalledWith('element.trimExtend', { id: 'w1', at: [1, 0], line: [[9, -10], [9, 10]] });
    pickAt(null); draftAt({ type: 'line', a: P(0, 3), b: P(2, 3) });
    await feedPoint(P(1, 3));
    expect(engine.execute).toHaveBeenCalledWith('drafting.trimExtend', { id: 'd1', at: [1, 3], line: [[9, -10], [9, 10]] });
    await submit('');
    draftAt(null);
    await startCommand('TRIMEXTEND');
    pickAt('r1'); await feedPoint(P(3, 0));
    pickAt('b1'); await feedPoint(P(2, 5));
    expect(engine.execute).toHaveBeenCalledWith('element.trimExtend', { id: 'b1', at: [2, 5], line: [[0, 0], [4, 0]] });
    delete host.outlinesOf;
  });

  it('EXTEND\'s Boundary option asks for a boundary first, then lines or elements to bring to it', async () => {
    await startCommand('EXTEND');
    expect(useCad.getState().step?.prompt).toMatch(/Boundary/);
    await submit('B');
    expect(useCad.getState().step?.prompt).toMatch(/Pick the boundary/);
    pickAt('w2'); await feedPoint(P(4, 1));
    pickAt(null); draftAt({ type: 'line', a: P(0, 3), b: P(2, 3) });
    await feedPoint(P(1, 3));
    expect(engine.execute).toHaveBeenCalledWith('drafting.trimExtend', { id: 'd1', at: [1, 3], boundary: 'w2', face: expect.any(String) });
  });

  it('SPLITELEMENT splits an axis element where clicked, at an intersection, and a floor along two points', async () => {
    await startCommand('SPLITELEMENT');
    pickAt('w1'); await feedPoint(P(3, 0));
    expect(engine.execute).toHaveBeenCalledWith('element.split', { id: 'w1', at: [3, 0] });
    await submit('I');
    pickAt('w1'); await feedPoint(P(3, 0));
    pickAt('w2'); await feedPoint(P(4, 1));
    expect(engine.execute).toHaveBeenCalledWith('element.split', { id: 'w1', at: [3, 0], with: 'w2' });
    pickAt('s1'); await feedPoint(P(1, 1));
    await feedPoint(P(2, -1)); await feedPoint(P(2, 5));
    expect(engine.execute).toHaveBeenCalledWith('architecture.splitOutline', { id: 's1', a: [2, -1], b: [2, 5], keep: [1, 1] });
  });

  it('SPLITELEMENT cuts at the snapped point, the element being the one under the raw cursor (forum topic 150)', async () => {
    await startCommand('SPLITELEMENT');
    expect(useCad.getState().step?.snap).toBe(true);
    pickAt('w1'); await feedPoint(P(3.02, 0.01), undefined, P(3, 0));
    expect(engine.execute).toHaveBeenCalledWith('element.split', { id: 'w1', at: [3, 0] });
  });

  it('SPLITELEMENT takes the wall under an imported drawing\'s line on its face (forum topic 248)', async () => {
    await startCommand('SPLITELEMENT');
    draftAt({ type: 'line', a: P(0, 0.15), b: P(6, 0.15) });
    pickAt('d1');
    useCad.getState().host!.pickModel = () => 'w1';
    await feedPoint(P(3.02, 0.15), undefined, P(3, 0.15));
    expect(engine.execute).toHaveBeenCalledWith('element.split', { id: 'w1', at: [3, 0.15] });
    // nothing it splits under the line: the drawing's line is picked as before, and refused
    engine.execute.mockClear();
    useCad.getState().host!.pickModel = () => null;
    await feedPoint(P(3.02, 0.15), undefined, P(3, 0.15));
    expect(engine.execute).not.toHaveBeenCalled();
    delete useCad.getState().host!.pickModel;
  });

  it('SPLITELEMENT, TRIMEXTEND and OFFSET take railings and paths along their lines', async () => {
    await startCommand('SPLITELEMENT');
    pickAt('r1'); await feedPoint(P(2, 0));
    expect(engine.execute).toHaveBeenCalledWith('element.split', { id: 'r1', at: [2, 0] });
    await submit('');
    await startCommand('TRIMEXTEND');
    draftAt({ type: 'line', a: P(5, -1), b: P(5, 1) });
    await feedPoint(P(5, 0));
    draftAt(null);
    pickAt('p1'); await feedPoint(P(2, 0));
    expect(engine.execute).toHaveBeenCalledWith('element.trimExtend', { id: 'p1', at: [2, 0], line: [[5, -1], [5, 1]] });
    pickAt('roof1'); await feedPoint(P(2, 2));
    expect(engine.execute).toHaveBeenCalledWith('element.trimOutline', { id: 'roof1', a: [5, -1], b: [5, 1], keep: [2, 2] });
  });

  it('OFFSET copies an element parallel, by its axis or between its faces', async () => {
    await startCommand('OFFSET');
    await submit('2000');
    await submit('F');
    pickAt('w1'); await feedPoint(P(3, 0));
    await feedPoint(P(3, 1));
    expect(engine.execute).toHaveBeenCalledWith('element.offset', { id: 'w1', side: [3, 1], distance: 2, from: 'face' });
    useCad.setState({ offsetFrom: 'axis' });
  });
});

// Filming (decision 1154): with dynamic input on, the other semi-axis typed (180) came as a point 180 along the cursor from the
// centre; the cursor near the first axis made a flat ellipse, nothing drawn. A length typed alone is the semi-axis itself.
describe('ELLIPSE with dynamic input', () => {
  const ellipses = () => engine.execute.mock.calls
    .filter(([cmd]) => cmd === 'drafting.draw')
    .flatMap(([, args]) => (args as { shapes: { type: string; ratio?: number; m?: number[] }[] }).shapes)
    .filter((s) => s.type === 'ellipse');
  it('a length typed alone at the cursor is the other semi-axis, wherever the cursor is', async () => {
    await startCommand('ELLIPSE');
    await feedPoint(P(0, 0));
    await feedPoint(P(0.3, 0));
    // The cursor on the first axis: the typed point lies on it too.
    await feedPoint(P(0.18, 0), { length: 0.18 });
    const e = ellipses();
    expect(e).toHaveLength(1);
    expect(e[0].ratio).toBeCloseTo(0.6);
    expect(useCad.getState().command).toBeNull();
  });
  it('a point clicked still measures across the first axis', async () => {
    await startCommand('ELLIPSE');
    await feedPoint(P(0, 0));
    await feedPoint(P(0.3, 0));
    await feedPoint(P(0.1, 0.15));
    expect(ellipses()[0].ratio).toBeCloseTo(0.5);
  });
});

describe('TEXT (in-app report #249)', () => {
  const added = () => engine.execute.mock.calls.filter(([cmd]) => cmd === 'drafting.addText').map(([, a]) => a as Record<string, unknown>);

  it('places a text at a point as before, and keeps a justification typed at its first prompt for the next one', async () => {
    await startCommand('TEXT');
    await feedPoint(P(1, 2));
    await submit('Note');
    expect(added()[0]).toEqual({ viewId: 'v', at: [1, 2], text: 'Note' });
    await startCommand('TEXT');
    await submit('MC');
    expect(useCad.getState().step?.prompt).toContain('<MC, Standard>');
    await feedPoint(P(0, 0));
    await submit('Centred');
    expect(added()[1]).toMatchObject({ at: [0, 0], text: 'Centred', anchor: 'middle-center' });
    // J, then Right: the baseline's end on the point; kept for the next TEXT, as AutoCAD keeps it.
    await startCommand('TEXT');
    await submit('J');
    await submit('right');
    await feedPoint(P(3, 3));
    await submit('End');
    expect(added()[2]).toMatchObject({ align: 'right' });
    expect(added()[2].anchor).toBeUndefined();
    await startCommand('TEXT');
    expect(useCad.getState().step?.prompt).toContain('<Right,');
    await submit('L');
  });

  it('chooses a text style by its name (? lists them) and lays Align and Fit between two points', async () => {
    engine.query.mockResolvedValue({ textStyles: [{ id: 'standard', name: 'Standard', height: 2.5 }, { id: 'big', name: 'Titles', height: 5 }] });
    await startCommand('TEXT');
    await submit('S');
    await submit('?');
    expect(useCad.getState().history.at(-1)).toContain('Titles (5 mm)');
    await submit('titles');
    expect(useCad.getState().step?.prompt).toContain('Titles>');
    await submit('A');
    await feedPoint(P(0, 0));
    await feedPoint(P(4, 0));
    await submit('Along');
    expect(added().at(-1)).toMatchObject({ at: [0, 0], to: [4, 0], between: 'align', textStyle: 'big', text: 'Along' });
    await startCommand('TEXT');
    await submit('F');
    await feedPoint(P(0, 0));
    await feedPoint(P(4, 0));
    await submit('3');
    await submit('Fitted');
    expect(added().at(-1)).toMatchObject({ to: [4, 0], between: 'fit', textHeight: 3 });
    await startCommand('TEXT');
    await submit('S');
    await submit('Standard');
    await submit('L');
  });
});

describe('the prompt history (in-app report #248)', () => {
  it('keeps each command, each prompt with what was typed or clicked, and what the commands answered', async () => {
    await startCommand('LINE');
    await submit('0,0');
    await feedPoint(P(1, 0));
    await submit('');
    const h = useCad.getState().history;
    expect(h[0]).toBe('> LINE');
    expect(h[1]).toMatch(/^LINE: .+ 0,0$/);
    expect(h[2]).toMatch(/^LINE: /);
    expect(h.length).toBeGreaterThanOrEqual(4);
    expect(HISTORY_LINES).toBeGreaterThanOrEqual(1000);
  });
});

// Forum topic 497: a regular polygon is a plain closed polyline.
describe('POLYGON (forum topic 497)', () => {
  const polys = () => engine.execute.mock.calls
    .filter(([cmd]) => cmd === 'drafting.draw')
    .flatMap(([, args]) => (args as { shapes: { type: string; pts?: number[][]; closed?: boolean }[] }).shapes);
  const sideLengths = (pts: number[][]) => pts.map((p, i) => Math.hypot(pts[(i + 1) % pts.length][0] - p[0], pts[(i + 1) % pts.length][1] - p[1]));

  it('inscribed: a vertex lands at the cursor, the others on the circle', () => {
    const s = regularPolygon(P(1, 1), 6, 2, 0, false) as { pts: Vec2[] };
    expect(s.pts).toHaveLength(6);
    expect(s.pts[0].x).toBeCloseTo(3);
    expect(s.pts[0].y).toBeCloseTo(1);
    for (const p of s.pts) expect(Math.hypot(p.x - 1, p.y - 1)).toBeCloseTo(2);
  });

  it('circumscribed: the middle of a side lands at the cursor, the sides touch the circle', () => {
    const s = regularPolygon(P(0, 0), 4, 1, 0, true) as { pts: Vec2[] };
    // A square about the unit circle, a side's middle on +X: its corners at (1, ±1) and (-1, ±1).
    expect(s.pts.map((p) => [Math.round(p.x * 1e6) / 1e6, Math.round(p.y * 1e6) / 1e6])).toEqual([[1, -1], [1, 1], [-1, 1], [-1, -1]]);
  });

  it('by edge: anticlockwise from the first end to the second, to the left of the edge', () => {
    const s = edgePolygon(P(0, 0), P(2, 0), 4) as { pts: Vec2[] };
    expect(s.pts.map((p) => [Math.round(p.x * 1e6) / 1e6, Math.round(p.y * 1e6) / 1e6])).toEqual([[0, 0], [2, 0], [2, 2], [0, 2]]);
    const t = edgePolygon(P(0, 0), P(2, 0), 6) as { pts: Vec2[] };
    expect(t.pts).toHaveLength(6);
    expect(t.pts.every((p) => p.y > -1e-9)).toBe(true);
  });

  it('draws the default hexagon with the centre and a point, the side count kept for the next one', async () => {
    await startCommand('POLYGON');
    await submit('8');
    await feedPoint(P(0, 0));
    await feedPoint(P(3, 0));
    let d = polys();
    expect(d).toHaveLength(1);
    expect(d[0]).toMatchObject({ type: 'polyline', closed: true });
    expect(d[0].pts).toHaveLength(8);
    expect(useCad.getState().command).toBeNull();
    await startCommand('POL');
    await feedPoint(P(0, 0));
    await feedPoint(P(0, 2));
    d = polys();
    expect(d[1].pts).toHaveLength(8);
    sideLengths(d[1].pts!).forEach((l) => expect(l).toBeCloseTo(sideLengths(d[1].pts!)[0]));
  });

  it('refuses a side count below 3 and keeps asking', async () => {
    await startCommand('POLYGON');
    await submit('2');
    expect(useCad.getState().polySides).toBe(8);
    expect(useCad.getState().step?.prompt).toContain('Number of sides');
  });

  it('C switches to circumscribed, remembered', async () => {
    useCad.setState({ polySides: 4, polyCircum: false });
    await startCommand('POLYGON');
    await feedPoint(P(0, 0));
    await submit('C');
    expect(useCad.getState().polyCircum).toBe(true);
    await feedPoint(P(1, 0));
    const d = polys();
    expect(d[0].pts).toHaveLength(4);
    // Apothem 1: a square of side 2.
    expect(sideLengths(d[0].pts!)[0]).toBeCloseTo(2);
    useCad.setState({ polyCircum: false });
  });

  it('E builds a polygon on an edge', async () => {
    useCad.setState({ polySides: 3 });
    await startCommand('POLYGON');
    await submit('E');
    await feedPoint(P(0, 0));
    await feedPoint(P(2, 0));
    const d = polys();
    expect(d[0].pts).toHaveLength(3);
    expect(d[0].pts![2][1]).toBeCloseTo(Math.sqrt(3));
  });
});
