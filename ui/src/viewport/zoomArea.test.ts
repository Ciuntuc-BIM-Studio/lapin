import { beforeEach, describe, expect, it } from 'vitest';
import { ndcRect, startZoomArea, stopZoomArea, useZoomArea, zoomToArea, type AreaCamera } from './zoomArea';

const cam = (over: Partial<AreaCamera> = {}): AreaCamera => ({ position: { x: 0, y: -20, z: 0 }, target: { x: 0, y: 0, z: 0 }, fov: Math.PI / 2, aspect: 2, ortho: false, zoom: 1, ...over });
const dist = (a: { x: number; y: number; z: number }, b: { x: number; y: number; z: number }) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);

describe('ndcRect', () => {
  it('turns pixels into device coordinates, y up', () => {
    const r = ndcRect({ x: 750, y: 100 }, { x: 500, y: 300 }, 1000, 400)!;
    expect(r.x0).toBeCloseTo(0); expect(r.x1).toBeCloseTo(0.5);
    expect(r.y0).toBeCloseTo(-0.5); expect(r.y1).toBeCloseTo(0.5);
  });
  it('is nothing for a box that is a line or a dot', () => {
    expect(ndcRect({ x: 10, y: 10 }, { x: 12, y: 200 }, 1000, 400)).toBeNull();
    expect(ndcRect({ x: 10, y: 10 }, { x: 200, y: 11 }, 1000, 400)).toBeNull();
  });
});

describe('zoomToArea, perspective', () => {
  it('a centred box of a quarter of the view moves the camera to a quarter of the way to the hit', () => {
    const hit = { x: 0, y: 0, z: 0 };
    const out = zoomToArea(cam(), { x0: -0.25, x1: 0.25, y0: -0.25, y1: 0.25 }, hit);
    expect(out.target).toEqual(hit);
    expect(dist(out.position, hit)).toBeCloseTo(5);
    expect(out.position.x).toBeCloseTo(0); expect(out.position.y).toBeCloseTo(-5);
  });
  it('aims at the hit under an off-centre box: the camera looks along the ray through the box, toward the point', () => {
    // The ray through the box's centre (ndc 0.5, 0) at fov 90 and aspect 2 leans 1 to the right per 1 forward: it meets x = 20 at depth 20.
    const hit = { x: 20, y: 0, z: 0 };
    const out = zoomToArea(cam(), { x0: 0.4, x1: 0.6, y0: -0.1, y1: 0.1 }, hit);
    expect(out.target).toEqual(hit);
    // Looks from the new position at the hit, along the line from the old one.
    const d0 = dist(cam().position, hit);
    expect(dist(out.position, hit)).toBeCloseTo(d0 * 0.1);
    const t = (out.position.x - 0) / (hit.x - 0);
    expect(out.position.y - -20).toBeCloseTo(t * (hit.y + 20));
  });
  it('without a hit, takes the point on the plane through the target, across the view', () => {
    const out = zoomToArea(cam(), { x0: 0.4, x1: 0.6, y0: -0.1, y1: 0.1 }, null);
    expect(out.target.y).toBeCloseTo(0);
    expect(out.target.x).toBeCloseTo(20); // ndc 0.5 · tan 45° · aspect 2 · depth 20
    expect(out.target.z).toBeCloseTo(0);
  });
  it('never zooms out and never goes nearer than the least distance', () => {
    const hit = { x: 0, y: 0, z: 0 };
    const whole = zoomToArea(cam(), { x0: -1, x1: 1, y0: -1, y1: 1 }, hit);
    expect(dist(whole.position, hit)).toBeCloseTo(20);
    const tiny = zoomToArea(cam(), { x0: -0.0001, x1: 0.0001, y0: -0.0001, y1: 0.0001 }, hit);
    expect(dist(tiny.position, hit)).toBeCloseTo(0.25);
    const close = zoomToArea(cam({ position: { x: 0, y: -0.1, z: 0 } }), { x0: -0.5, x1: 0.5, y0: -0.5, y1: 0.5 }, hit);
    expect(dist(close.position, hit)).toBeCloseTo(0.1);
  });
  it('the wider side of the box decides', () => {
    const hit = { x: 0, y: 0, z: 0 };
    const out = zoomToArea(cam(), { x0: -0.5, x1: 0.5, y0: -0.1, y1: 0.1 }, hit);
    expect(dist(out.position, hit)).toBeCloseTo(10);
  });
  it('looks straight down without turning the view over', () => {
    const top = cam({ position: { x: 0, y: 0, z: 20 } });
    const out = zoomToArea(top, { x0: -0.5, x1: 0.5, y0: -0.5, y1: 0.5 }, { x: 0, y: 0, z: 0 });
    expect(out.position.z).toBeCloseTo(10);
    expect(Number.isFinite(out.position.x)).toBe(true);
  });
});

describe('zoomToArea, orthographic', () => {
  it('shifts across the view by the box centre and narrows the view to the box', () => {
    // fov 90°, distance 20, zoom 1: the view is 20 high and 40 wide. A box centred at ndc (0.5, 0.5) of a fifth of the view.
    const out = zoomToArea(cam({ ortho: true }), { x0: 0.4, x1: 0.6, y0: 0.4, y1: 0.6 }, null);
    expect(out.target.x).toBeCloseTo(20); expect(out.target.z).toBeCloseTo(10); expect(out.target.y).toBeCloseTo(0);
    expect(dist(out.position, out.target)).toBeCloseTo(20 * 0.1);
    expect(out.position.x).toBeCloseTo(20); expect(out.position.y).toBeLessThan(0);
  });
  it('counts the camera zoom when it measures the view', () => {
    const out = zoomToArea(cam({ ortho: true, zoom: 2 }), { x0: 0.8, x1: 1, y0: -0.1, y1: 0.1 }, null);
    expect(out.target.x).toBeCloseTo(0.9 * 20); // halfW = 20 · 2 / 2 at zoom 2 is 20: ndc 0.9 is 18 across
  });
});

describe('the tool\'s state', () => {
  beforeEach(() => stopZoomArea());
  it('starts waiting for a box and stops clean', () => {
    startZoomArea();
    expect(useZoomArea.getState()).toEqual({ on: true, a: null, b: null });
    useZoomArea.setState({ a: { x: 1, y: 2 } });
    stopZoomArea();
    expect(useZoomArea.getState()).toEqual({ on: false, a: null, b: null });
  });
});
