/** Direct input as a switch over the same commands (docs/plan-unified-modelling.md §4.1, stage U3, decision 3800). */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({
  nodes: new Map<string, unknown>(),
  execute: vi.fn(), undo: vi.fn(), query: vi.fn(),
  useSession: { getState: () => ({ nodes: engine.nodes, error: null }), setState: vi.fn() },
}));
vi.mock('../../engine/session', () => engine);

import { cancel, feedPoint, startCommand, submit, useCad } from '../cad/session';
import { useStandards } from '../../engine/unitsStore';
import { useUi } from '../../app/store';
import { readDisplay, setDisplay, useDisplay } from '../../app/display';
import { click, endDirect, offsetOutcome, typed, useDirect } from './direct';
import { parseVcb } from './vcb';
import { clearWorkPlane, setWorkPlane, useWorkPlane } from './sketch3d';
import { DIRECT_OF, directInputOn, directTyped, installDirectInput, namedPlane, routeOf, switchDirectInput } from './directInput';

const P = (x: number, y: number): Vec2 => ({ x, y });
const near = (a: Vec2, b: Vec2) => { expect(a.x).toBeCloseTo(b.x, 9); expect(a.y).toBeCloseTo(b.y, 9); };
/** The shapes the CAD commands drafted. */
const shapes = () => engine.execute.mock.calls.filter(([c]) => c === 'drafting.draw').flatMap(([, a]) => (a as { shapes: Record<string, unknown>[] }).shapes);

beforeEach(() => {
  engine.nodes = new Map();
  engine.execute.mockReset();
  engine.undo.mockReset();
  engine.execute.mockImplementation(() => Promise.resolve({ ids: ['x'] }));
  installDirectInput();
  cancel(true);
  endDirect();
  clearWorkPlane();
  useWorkPlane.setState({ plane: null, previous: null });
  useStandards.setState({ units: 'mm' });
  useUi.setState({ view: '3d', selection: null, selected: [] });
  setDisplay({ directInput3d: true, directInput2d: false });
  useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [], cursor: null });
});
afterEach(() => { cancel(true); endDirect(); });

describe('the switch: its state, kept per computer, and the view it belongs to', () => {
  it('is on in the 3D view and off in the 2D views until the user says otherwise', () => {
    expect(readDisplay(null)).toMatchObject({ directInput3d: true, directInput2d: false });
    expect(readDisplay({ directInput3d: false, directInput2d: true })).toMatchObject({ directInput3d: false, directInput2d: true });
    expect(readDisplay({ directInput3d: 'no', directInput2d: 1 })).toMatchObject({ directInput3d: true, directInput2d: false });
    expect(directInputOn('3d')).toBe(true);
    expect(directInputOn('plan')).toBe(false);
    expect(directInputOn('drawing')).toBe(false);
  });

  it('is switched for the view in front, each view type keeping its own, and a direct tool in hand is let go when it goes off', () => {
    expect(switchDirectInput('3d')).toBe(false);
    expect(useDisplay.getState()).toMatchObject({ directInput3d: false, directInput2d: false });
    expect(switchDirectInput('plan')).toBe(true);
    expect(useDisplay.getState()).toMatchObject({ directInput3d: false, directInput2d: true });
    switchDirectInput('3d');
    useDirect.setState({ tool: 'line' });
    expect(switchDirectInput('3d')).toBe(false);
    expect(useDirect.getState().tool).toBeNull();
  });

  it('is on the Studio tab as a lit button and in the 3D chips as a pressed one', async () => {
    const { renderToStaticMarkup } = await import('react-dom/server');
    const { createElement } = await import('react');
    const { DirectInputButton } = await import('./DirectInputSwitch');
    expect(renderToStaticMarkup(createElement(DirectInputButton, { on: true }))).toContain('aria-pressed="true"');
    expect(renderToStaticMarkup(createElement(DirectInputButton, { on: false }))).toContain('aria-pressed="false"');
    expect(renderToStaticMarkup(createElement(DirectInputButton, { on: false }))).toContain('data-directinput="switch"');
  });
});

describe('where a command goes', () => {
  const on = (command: string, over: Partial<Parameters<typeof routeOf>[0]> = {}) => routeOf({ command, view: '3d', on: true, sketchOpen: false, ...over });

  it('Line, Rectangle, Circle and Offset are drawn directly in 3D with the switch on, in any case of their word', () => {
    expect(Object.keys(DIRECT_OF)).toEqual(['LINE', 'RECTANGLE', 'CIRCLE', 'OFFSET']);
    for (const c of ['LINE', 'RECTANGLE', 'CIRCLE', 'OFFSET', 'line', 'Rectangle']) expect(on(c), c).toBe('direct');
  });

  it('are the CAD commands with it off, in a 2D view, or with a sketch board open (its constraints are recorded by the CAD commands)', () => {
    for (const c of ['LINE', 'RECTANGLE', 'CIRCLE', 'OFFSET']) {
      expect(on(c, { on: false }), c).toBe('cad');
      expect(on(c, { view: 'plan' }), c).toBe('cad');
      expect(on(c, { view: 'drawing' }), c).toBe('cad');
      expect(on(c, { sketchOpen: true }), c).toBe('cad');
    }
  });

  it('leaves every other command alone', () => {
    for (const c of ['PLINE', 'ARC', 'MOVE', 'TRIM', 'EXTRUDE', 'FILLET']) expect(on(c), c).toBe('cad');
  });

  it('starts the direct tool of that word through the command line\'s own word, with no CAD command running', async () => {
    for (const [word, tool] of [['LINE', 'line'], ['L', 'line'], ['RECTANGLE', 'rect'], ['REC', 'rect'], ['CIRCLE', 'circle'], ['C', 'circle'], ['OFFSET', 'offset'], ['O', 'offset']] as const) {
      cancel(true); endDirect();
      expect(await startCommand(word), word).toBe(true);
      expect(useDirect.getState().tool, word).toBe(tool);
      expect(useCad.getState().command, word).toBeNull();
    }
    // Enter with nothing typed and no command repeats the last one, still SketchUp's way.
    endDirect();
    await submit('');
    expect(useDirect.getState().tool).toBe('offset');
  });

  it('starts the CAD command of that word with the switch off, and in a 2D view with it on', async () => {
    setDisplay({ directInput3d: false });
    await startCommand('RECTANGLE');
    expect(useDirect.getState().tool).toBeNull();
    expect(useCad.getState().command).toBe('RECTANGLE');
    cancel(true);
    setDisplay({ directInput3d: true, directInput2d: true });
    useUi.setState({ view: 'plan' });
    await startCommand('CIRCLE');
    expect(useDirect.getState().tool).toBeNull();
    expect(useCad.getState().command).toBe('CIRCLE');
  });

  it('draws on a reference plane named as the work plane, found by CPLANE or Pick a face, else on the face under the cursor', async () => {
    engine.nodes.set('rp1', { id: 'rp1', type: 'LapinView', name: 'Wall 12, south face', props: { kind: 'plane', x: 1, y: 2, z: 3, bearing: 0, tilt: 0, spin: 0 } });
    await startCommand('LINE');
    expect(useDirect.getState().fixed).toBeNull();
    endDirect();
    setWorkPlane({ planeId: 'rp1', name: 'Wall 12, south face', cplane: true });
    expect(namedPlane(engine.nodes as never)?.id).toBe('rp1');
    await startCommand('LINE');
    const st = useDirect.getState();
    expect(st.tool).toBe('line');
    expect(st.fixed?.viewId).toBe('rp1');
    expect(st.plane?.frame.origin).toEqual({ x: 1, y: 2, z: 3 });
    expect(st.locked).toBe(true);
    // Offset takes a face under the cursor, which a named plane has none of: the CAD command there.
    endDirect();
    await startCommand('OFFSET');
    expect(useDirect.getState().tool).toBeNull();
    expect(useCad.getState().command).toBe('OFFSET');
  });

  it('keeps a sketch board\'s work plane for the CAD commands, as before', async () => {
    engine.nodes.set('rp1', { id: 'rp1', type: 'LapinView', name: 'Sketch', props: { kind: 'plane' } });
    setWorkPlane({ planeId: 'rp1', name: 'Sketch' });
    await startCommand('RECTANGLE');
    expect(useDirect.getState().tool).toBeNull();
    expect(useCad.getState().command).toBe('RECTANGLE');
  });
});

describe('the same clicks and values give the same shapes, direct or CAD', () => {
  const A = P(1, 1), B = P(3.5, 2.5);

  it('Rectangle: two corners', async () => {
    const d = click('rect', [A], B);
    setDisplay({ directInput3d: false });
    await startCommand('RECTANGLE');
    await feedPoint(A); await feedPoint(B);
    const cad = shapes()[0] as { pts: number[][]; closed: boolean };
    expect(d.kind).toBe('closed');
    if (d.kind === 'closed') {
      expect(cad.closed).toBe(true);
      d.outline.forEach((p, i) => near(p, P(cad.pts[i][0], cad.pts[i][1])));
    }
  });

  it('Line: each click a segment from the one before; Circle: its centre and a point on it', async () => {
    const seg = click('line', [A], B);
    expect(seg).toEqual({ kind: 'more', pts: [A, B] });
    setDisplay({ directInput3d: false });
    await startCommand('LINE');
    await feedPoint(A); await feedPoint(B);
    expect(shapes()[0]).toMatchObject({ type: 'line', a: [1, 1], b: [3.5, 2.5] });
    cancel(true); engine.execute.mockClear();
    const c = click('circle', [P(0, 0)], P(3, 4));
    expect(c.kind === 'closed' && c.circle).toEqual({ c: P(0, 0), r: 5 });
    await startCommand('CIRCLE');
    await feedPoint(P(0, 0)); await feedPoint(P(3, 4));
    expect(shapes()[0]).toMatchObject({ type: 'circle', c: [0, 0], r: 5 });
  });

  it('Offset: the direct tool offsets a face\'s loop inward by the typed distance, the cursor\'s side deciding', () => {
    const loop = [P(0, 0), P(4, 0), P(4, 4), P(0, 4)];
    const o = offsetOutcome(loop, P(0.5, 2), 1);
    expect(o.kind === 'closed' && o.outline.map((p) => [p.x, p.y])).toEqual([[1, 1], [3, 1], [3, 3], [1, 3]]);
    expect(offsetOutcome(loop, null, 0).kind).toBe('none');
  });
});

describe('two grammars for a typed value', () => {
  const mm = (s: string) => { const m = /^(-?\d+(?:\.\d+)?)\s*(mm|m)?$/.exec(s.trim()); return m ? Number(m[1]) / (m[2] === 'm' ? 1 : 1000) : null; };

  it('Direct input reads 1200,600 as a size, 1200<30 and r300 as the value box does; the command line reads 1200,600 as a point', () => {
    expect(parseVcb('1200,600', mm)).toEqual({ kind: 'pair', a: 1.2, b: 0.6 });
    expect(parseVcb('1200<30', mm)).toEqual({ kind: 'lengthAngle', value: 1.2, deg: 30 });
    expect(parseVcb('r300', mm)).toEqual({ kind: 'radius', value: 0.3 });
    const rect = { want: 'point', base: P(1, 1), rect: 'RECTANGLE' };
    expect(directTyped({ command: 'RECTANGLE', step: rect, text: '1200,600', cursor: P(5, 5) })).toMatchObject({ point: P(2.2, 1.6), size: { w: 1.2, h: 0.6 } });
    // The cursor's side signs it, as the direct tool does.
    const t = typed('rect', [P(1, 1)], { kind: 'pair', a: 1.2, b: 0.6 }, P(0, 0));
    expect(directTyped({ command: 'RECTANGLE', step: rect, text: '1200,600', cursor: P(0, 0) })).toMatchObject({ point: t.kind === 'closed' ? t.outline[2] : null });
    // @ is the command line's, whatever the switch says.
    expect(directTyped({ command: 'RECTANGLE', step: rect, text: '@1200,600', cursor: null })).toBeNull();
    expect(directTyped({ command: 'RECTANGLE', step: rect, text: '#1200,600', cursor: null })).toBeNull();
    // A step with no base: 1200,600 is an absolute point, the command line's.
    expect(directTyped({ command: 'RECTANGLE', step: { want: 'point', rect: 'RECTANGLE' }, text: '1200,600', cursor: null })).toBeNull();
  });

  it('a line takes length<angle from its last point, a circle a radius with r; a plain length and keywords stay the command line\'s', () => {
    const line = { want: 'point', base: P(1, 1) };
    const a = directTyped({ command: 'LINE', step: line, text: '2000<90', cursor: null });
    expect(a && 'point' in a && a.point.x).toBeCloseTo(1, 9);
    expect(a && 'point' in a && a.point.y).toBeCloseTo(3, 9);
    expect(directTyped({ command: 'LINE', step: line, text: '2000', cursor: null })).toBeNull();
    expect(directTyped({ command: 'LINE', step: line, text: 'C', cursor: null })).toBeNull();
    expect(directTyped({ command: 'CIRCLE', step: { want: 'point', base: P(0, 0), value: () => null }, text: 'r300', cursor: null })).toEqual({ value: 0.3 });
    expect(directTyped({ command: 'CIRCLE', step: { want: 'point', base: P(0, 0), value: () => null }, text: '300', cursor: null })).toBeNull();
    // Other commands are none of its business.
    expect(directTyped({ command: 'PLINE', step: line, text: '2000<90', cursor: null })).toBeNull();
  });

  it('with Direct input on, the command line\'s RECTANGLE takes 1200,600 as the size from the corner, as the direct tool does; off, as the point it is', async () => {
    useUi.setState({ view: 'plan' });
    setDisplay({ directInput2d: true });
    await startCommand('RECTANGLE');
    await feedPoint(P(1, 1));
    useCad.setState({ cursor: P(5, 5) });
    await submit('1200,600');
    const on = shapes()[0] as { pts: number[][] };
    on.pts.forEach((p, i) => near(P(p[0], p[1]), [P(1, 1), P(2.2, 1), P(2.2, 1.6), P(1, 1.6)][i]));
    // The @ form is the same rectangle, switch on or off.
    engine.execute.mockClear(); cancel(true);
    setDisplay({ directInput2d: false });
    await startCommand('RECTANGLE');
    await feedPoint(P(1, 1));
    useCad.setState({ cursor: P(5, 5) });
    await submit('@1200,600');
    const rel = shapes()[0] as { pts: number[][] };
    expect(rel.pts).toEqual(on.pts);
    // Off, 1200,600 is the opposite corner at 1.2 m, 0.6 m from the origin.
    engine.execute.mockClear(); cancel(true);
    await startCommand('RECTANGLE');
    await feedPoint(P(1, 1));
    await submit('1200,600');
    expect((shapes()[0] as { pts: number[][] }).pts[2]).toEqual([1.2, 0.6]);
  });

  it('with it on, LINE takes 2000<90 from the last point and CIRCLE r300 as a radius', async () => {
    useUi.setState({ view: 'plan' });
    setDisplay({ directInput2d: true });
    await startCommand('LINE');
    await feedPoint(P(0, 0));
    await submit('2000<90');
    const l = shapes()[0] as { a: number[]; b: number[] };
    expect(l.a).toEqual([0, 0]);
    expect(l.b[0]).toBeCloseTo(0, 9);
    expect(l.b[1]).toBeCloseTo(2, 9);
    cancel(true); engine.execute.mockClear();
    await startCommand('CIRCLE');
    await feedPoint(P(0, 0));
    await submit('r300');
    expect(shapes()[0]).toMatchObject({ type: 'circle', r: 0.3 });
  });
});
