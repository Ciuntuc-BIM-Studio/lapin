/**
 * The horizontal and vertical hold (forum topic 421, decision 1790): a point drawn or dragged close to making its segment
 * horizontal or vertical is held there exactly, with an H or a V, ahead of a nearby point snap that lies off the line.
 */

import { describe, expect, it } from 'vitest';
import type { Vec2 } from '../../platform/module';
import { hvHold } from './tracking';
import { resolveAim, type AimInput } from './aim';

const P = (x: number, y: number): Vec2 => ({ x, y });
const tol = 0.1;

describe('hvHold', () => {
  it('holds the cursor on the horizontal or the vertical through the anchor, with its letter', () => {
    const h = hvHold(P(5, 0.04), [P(0, 0)], tol)!;
    expect(h.point).toEqual(P(5, 0));
    expect(h.guides[0]).toMatchObject({ kind: 'h', cue: 'H', from: P(0, 0) });
    const v = hvHold(P(-0.03, 4), [P(0, 0)], tol)!;
    expect(v.point).toEqual(P(0, 4));
    expect(v.guides[0].cue).toBe('V');
    // Far from both, or on the anchor itself: nothing.
    expect(hvHold(P(3, 2), [P(0, 0)], tol)).toBeNull();
    expect(hvHold(P(0.05, 0.02), [P(0, 0)], tol)).toBeNull();
  });

  it('wins over a point snap off the line unless the cursor is nearer the point, and takes that point\'s x on the line', () => {
    // An end 3 cm above the line, the cursor 1 cm off the line and 4 cm from the end: the line wins, at the end's x.
    const h = hvHold(P(5.03, 0.01), [P(0, 0)], tol, P(5, 0.03))!;
    expect(h.point).toEqual(P(5, 0));
    expect(h.guides).toHaveLength(2);
    // On the end itself: the snap.
    expect(hvHold(P(5, 0.03), [P(0, 0)], tol, P(5, 0.03))).toBeNull();
    // A snap that is on the line: it is exact and keeps it.
    expect(hvHold(P(5.02, 0.01), [P(0, 0)], tol, P(5, 0))).toBeNull();
  });

  it('takes the nearest of several anchors (an outline corner\'s two neighbours)', () => {
    const h = hvHold(P(4.02, 2), [P(0, 0), P(4, 6)], tol)!;
    expect(h.point).toEqual(P(4, 2));
    expect(h.anchor).toEqual(P(4, 6));
  });
});

describe('resolveAim with the H and V hold', () => {
  const base: AimInput = { base: P(0, 0), ortho: false, polar: false, snap: null, acquired: [], tol, hv: { tol } };

  it('lands a wall\'s end exactly horizontal where an endpoint snap would have pulled it off', () => {
    const a = resolveAim(P(5.02, 0.02), { ...base, snap: { point: P(5.01, 0.05), mode: 'endpoint' } });
    expect(a.point).toEqual(P(5.01, 0));
    expect(a.mode).toBeUndefined();
    expect(a.guides[0].cue).toBe('H');
    expect(a.lock).toBe('ortho');
    // Without the hold, the snap takes it as before.
    expect(resolveAim(P(5.02, 0.02), { ...base, hv: undefined, snap: { point: P(5.01, 0.05), mode: 'endpoint' } }).point).toEqual(P(5.01, 0.05));
  });

  it('is taken from a dragged end\'s other end, and follows a UCS\'s axes', () => {
    const a = resolveAim(P(3.01, 2.5), { ...base, base: P(3, 3), hv: { tol, anchors: [P(3, 0)] } });
    expect(a.point).toEqual(P(3, 2.5));
    expect(a.guides[0].cue).toBe('V');
    // A UCS turned 90°: its x runs up the world's y, so "horizontal" in it is the world's vertical.
    const f = resolveAim(P(0.02, 4), { ...base, frame: { origin: P(0, 0), angle: 90 } as never });
    expect(f.point.x).toBeCloseTo(0, 9);
    expect(f.point.y).toBeCloseTo(4, 9);
  });

  it('stays out of the way of ortho, which squares the point already', () => {
    const a = resolveAim(P(5, 0.04), { ...base, ortho: true });
    expect(a.point).toEqual(P(5, 0));
    expect(a.guides.some((g) => g.cue)).toBe(false);
  });
});
