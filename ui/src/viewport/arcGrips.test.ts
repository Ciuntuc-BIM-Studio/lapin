/**
 * Arc grips as CAD's three-point arc and the Extension snap (GitHub issue #189, decisions 1132 and 1133): an end moves alone, the
 * arc drawn again through the other end and its middle; Ctrl/⌘ (or the arc's own extension) keeps the radius; the middle draws
 * the arc through the point; the Extension snap holds on an acquired end's continuation, straight or round its circle.
 */

import { describe, expect, it } from 'vitest';
import type { GripStep } from '../platform/module';
import { arcFrame, arcWithEndThrough, arcWithMiddleThrough, middle, type Arc } from './arc';
import { pathGrips } from './gripKit';
import { moveVertex } from './contour';
import { movePolylineVertex, roundAt } from '../modules/drafting/polylineGrips';
import { bulgeArc, sideMiddle, type Shape } from './cad/shapes';
import { acquireExtensions, extensionAim, extensionsAt } from './cad/extension';
import { resolveAim } from './cad/aim';
import { ExtensionAcquirer, snap3, waysOn } from './snap3d';

const P = (x: number, y: number) => ({ x, y });
const d = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y);
/** A half circle of radius 5 round the origin, from (5, 0) to (−5, 0) over (0, 5): rising to the right of its way (−y is left). */
const half: Arc = { a: P(5, 0), b: P(-5, 0), rise: -5 };

describe('an arc\'s ends and middle as a three-point arc', () => {
  it('the half circle\'s frame', () => {
    const f = arcFrame(half);
    expect(f.r).toBeCloseTo(5, 12);
    expect(d(f.centre, P(0, 0))).toBeLessThan(1e-12);
    expect(d(middle(half), P(0, 5))).toBeLessThan(1e-9);
  });

  it('moves the start alone: the end and the middle stay, radius and length change', () => {
    const r = arcWithEndThrough(half, 'start', P(6, 0))!;
    expect(r.a).toEqual(P(6, 0));
    expect(r.b).toEqual(P(-5, 0));
    // The circle through (6, 0), (0, 5) and (−5, 0): centre (0.5, −0.5), radius √30.5.
    const f = arcFrame(r);
    expect(f.centre.x).toBeCloseTo(0.5, 9);
    expect(f.centre.y).toBeCloseTo(-0.5, 9);
    expect(f.r).toBeCloseTo(Math.sqrt(30.5), 9);
    expect(d(P(0, 5), f.centre)).toBeCloseTo(f.r, 9);
    // The end moved alone likewise.
    const e = arcWithEndThrough(half, 'end', P(-6, 0))!;
    expect(arcFrame(e).centre.x).toBeCloseTo(-0.5, 9);
    expect(e.a).toEqual(P(5, 0));
  });

  it('keeps the radius with Ctrl/⌘, or when the point is on its own circle (its Extension)', () => {
    // Ctrl/⌘: the end slides round the same circle to the cursor's angle (atan2(8, 6): (3, 4)).
    const k = arcWithEndThrough(half, 'start', P(6, 8), true)!;
    expect(arcFrame(k).r).toBeCloseTo(5, 9);
    expect(d(k.a, P(3, 4))).toBeLessThan(1e-9);
    // On the circle past the end (the Extension snap): the same circle, the arc longer.
    const x = arcWithEndThrough(half, 'start', P(4, -3))!;
    expect(arcFrame(x).r).toBeCloseTo(5, 9);
    expect(d(arcFrame(x).centre, P(0, 0))).toBeLessThan(1e-9);
    expect(arcFrame(x).sweep).toBeCloseTo(Math.PI + Math.atan2(3, 4), 9);
  });

  it('draws the arc through a dragged middle, its ends staying; Ctrl/⌘ keeps the centre', () => {
    const m = arcWithMiddleThrough(half, P(0, 6))!;
    expect(m.a).toEqual(half.a);
    expect(m.b).toEqual(half.b);
    expect(m.rise).toBeCloseTo(-6, 9);
    const c = arcWithMiddleThrough(half, P(0, 7), true)!;
    expect(d(c.a, P(7, 0))).toBeLessThan(1e-9);
    expect(d(c.b, P(-7, 0))).toBeLessThan(1e-9);
  });

  it('a curved wall\'s grips: its ends carry the circle, their step takes Ctrl/⌘', () => {
    const steps: GripStep[] = [];
    const g = pathGrips(half, (a, b, rise) => { const s = { command: 'x', args: { a, b, rise } }; steps.push(s); return s; });
    const start = g.find((x) => x.key === 'start')!;
    expect(start.round!.r).toBeCloseTo(5, 12);
    start.step!(P(6, 0));
    expect(arcFrame({ ...(steps[0].args as unknown as Arc) }).r).toBeCloseTo(Math.sqrt(30.5), 9);
    start.step!(P(6, 8), { ctrl: true });
    expect((steps[1].args as { a: { x: number; y: number } }).a.x).toBeCloseTo(3, 9);
    const mid = g.find((x) => x.key === 'arc')!;
    mid.step!(P(0, 6));
    expect((steps[2].args as { rise: number }).rise).toBeCloseTo(-6, 9);
    mid.step!(P(0, 7), { ctrl: true });
    expect((steps[3].args as { a: { x: number } }).a.x).toBeCloseTo(7, 9);
  });

  it('an outline\'s corner moved keeps a curved edge\'s middle', () => {
    // A 4 × 3 floor whose first edge bows 1 m down: its middle (2, −1).
    const o = { pts: [P(0, 0), P(4, 0), P(4, 3), P(0, 3)], arcs: [-1, 0, 0, 0] };
    const moved = moveVertex(o, 1, P(6, 0));
    // The circle through (0, 0), (6, 0) and (2, −1): centre (3, 3.5), radius √21.25; the rise its sagitta.
    expect(moved.arcs![0]).toBeCloseTo(-(Math.sqrt(21.25) - 3.5), 9);
    expect(moved.arcs!.slice(1)).toEqual([0, 0, 0]);
  });

  it('a polyline\'s vertex moved keeps its arc side\'s middle; Ctrl/⌘ keeps its circle', () => {
    // A quarter circle round (0, 0) from (5, 0) to (0, 5) (bulge tan(π/8)), then a line on to (−3, 5).
    const s: Extract<Shape, { type: 'polyline' }> = { type: 'polyline', pts: [P(5, 0), P(0, 5), P(-3, 5)], closed: false, bulges: [Math.tan(Math.PI / 8), 0, 0] };
    const m = sideMiddle(s.pts[0], s.pts[1], s.bulges![0]);
    const next = movePolylineVertex(s, 1, P(-1, 6)) as typeof s;
    const k = bulgeArc(next.pts[0], next.pts[1], next.bulges![0]);
    expect(d(m, k.c)).toBeCloseTo(k.r, 9);
    expect(next.bulges![1]).toBe(0);
    // Ctrl/⌘: on the circle of radius 5 still, the vertex where the cursor's angle meets it.
    expect(roundAt(s, 1)!.round.r).toBeCloseTo(5, 9);
    const kept = movePolylineVertex(s, 1, P(-3, 4), true) as typeof s;
    const kk = bulgeArc(kept.pts[0], kept.pts[1], kept.bulges![0]);
    expect(kk.r).toBeCloseTo(5, 9);
    expect(kk.sweep).toBeCloseTo(Math.atan2(4, -3), 9);
  });
});

describe('the Extension snap', () => {
  it('a line\'s end continues straight on; a point short of the end or off the path is not taken', () => {
    const line: Shape = { type: 'line', a: P(0, 0), b: P(4, 0) };
    const ext = extensionsAt(line, P(4, 0));
    expect(ext).toHaveLength(1);
    expect(extensionAim(P(7, 0.05), ext, 0.1)!.point).toEqual(P(7, 0));
    expect(extensionAim(P(3, 0.05), ext, 0.1)).toBeNull();
    expect(extensionAim(P(7, 0.5), ext, 0.1)).toBeNull();
    expect(extensionsAt(line, P(2, 0))).toEqual([]);
  });

  it('an arc\'s end continues round its circle, as far as the rest of the circle', () => {
    // A quarter arc round the origin, R 5, from 0° to 90°: its end (0, 5) goes on anticlockwise.
    const arc: Shape = { type: 'arc', c: P(0, 0), r: 5, start: 0, end: Math.PI / 2 };
    const ext = extensionsAt(arc, P(0, 5));
    const hit = extensionAim(P(-3.5, 3.6), ext, 0.1)!;
    expect(Math.hypot(hit.point.x, hit.point.y)).toBeCloseTo(5, 12);
    expect(Math.atan2(hit.point.y, hit.point.x)).toBeCloseTo(Math.atan2(3.6, -3.5), 12);
    // The dotted path runs round the circle from the end to the point.
    expect(hit.path[0]).toEqual(P(5 * Math.cos(Math.PI / 2), 5 * Math.sin(Math.PI / 2)));
    expect(hit.path.length).toBeGreaterThan(2);
    // On the arc itself: not its extension.
    expect(extensionAim(P(3.54, 3.54), ext, 0.1)).toBeNull();
    // Its start goes on clockwise.
    const back = extensionAim(P(4, -3), extensionsAt(arc, P(5, 0)), 0.1)!;
    expect(back.point.x).toBeCloseTo(4, 9);
    expect(back.point.y).toBeCloseTo(-3, 9);
  });

  it('a polyline\'s end side, straight or an arc; the aim names the snap and draws the path', () => {
    const s: Shape = { type: 'polyline', pts: [P(5, 0), P(0, 5), P(-3, 5)], closed: false, bulges: [Math.tan(Math.PI / 8), 0, 0] };
    expect(extensionsAt(s, P(-3, 5))[0]).toMatchObject({ kind: 'line', dir: P(-1, 0) });
    expect(extensionsAt(s, P(5, 0))[0]).toMatchObject({ kind: 'arc', sense: -1 });
    const a = resolveAim(P(-6, 5.05), { base: null, ortho: false, polar: false, snap: null, acquired: [], tol: 0.1, extensions: extensionsAt(s, P(-3, 5)) });
    expect(a.mode).toBe('extension');
    expect(a.point).toEqual(P(-6, 5));
    expect(a.guides[0]).toMatchObject({ from: P(-3, 5), to: P(-6, 5), kind: 'extension' });
    // An object snap's own point wins.
    const b = resolveAim(P(-6, 5.05), { base: null, ortho: false, polar: false, snap: { point: P(-6.01, 5.04), mode: 'endpoint' }, acquired: [], tol: 0.1, extensions: extensionsAt(s, P(-3, 5)) });
    expect(b.mode).toBe('endpoint');
    // Acquired once each, the newest last, four at most.
    const many = [1, 2, 3, 4, 5].flatMap((x) => extensionsAt({ type: 'line', a: P(0, x), b: P(1, x) }, P(1, x)));
    const kept = acquireExtensions([], many);
    expect(kept).toHaveLength(4);
    expect(acquireExtensions(kept, [many[1]])).toHaveLength(4);
  });

  it('an arc\'s end grip held on its circle (Ctrl/⌘) lands on the circle', () => {
    const a = resolveAim(P(7, 7), { base: null, ortho: false, polar: false, snap: null, acquired: [], tol: 0.1, along: { from: P(0, 0), dir: P(1, 0), locked: true, round: { c: P(0, 0), r: 5 } } });
    expect(a.point.x).toBeCloseTo(5 / Math.SQRT2, 12);
    expect(a.point.y).toBeCloseTo(5 / Math.SQRT2, 12);
    expect(a.lock).toBe('own');
  });

  it('in 3D: an edge\'s end acquired by resting on it, then its continuation past the end', () => {
    // Looking straight down at the edge from (0, 0, 0) to (2, 0, 0); the screen is the plan at 100 px per metre.
    const project = (p: { x: number; y: number; z: number }) => ({ x: p.x * 100, y: -p.y * 100 });
    const ray = (x: number, y: number) => ({ origin: { x, y, z: 10 }, dir: { x: 0, y: 0, z: -1 } });
    const seg = { a: { x: 0, y: 0, z: 0 }, b: { x: 2, y: 0, z: 0 } };
    const acq = new ExtensionAcquirer();
    const at = (x: number, y: number, now: number) => {
      const s = snap3({ cursor: project({ x, y, z: 0 }), ray: ray(x, y), project, segs: [seg], extensions: acq.list, face: null, level: { x, y, z: 0 } });
      acq.take(s, [seg], now);
      return s;
    };
    expect(at(2, 0, 0)!.kind).toBe('Endpoint');
    // Moved on before resting: nothing acquired.
    expect(at(3, 0.01, 100)!.kind).toBe('On level');
    expect(at(2, 0, 200)!.kind).toBe('Endpoint');
    // Rested 400 ms: acquired as the cursor moves on; then it holds on the line past the end.
    at(2.5, 0.3, 600);
    expect(acq.list).toHaveLength(1);
    const s = at(3, 0.02, 650)!;
    expect(s.kind).toBe('Extension');
    expect(s.point.x).toBeCloseTo(3, 9);
    expect(s.point.y).toBeCloseTo(0, 9);
    expect(s.guide).toMatchObject({ from: { x: 2, y: 0, z: 0 }, color: 'extension' });
    expect(waysOn({ x: 0, y: 0, z: 0 }, [seg])[0].dir).toEqual({ x: -1, y: 0, z: 0 });
  });
});
