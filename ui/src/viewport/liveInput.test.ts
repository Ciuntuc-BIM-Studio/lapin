import { describe, expect, it } from 'vitest';
import { liveFields, liveBegin, liveClear, liveCoords, liveLock, liveCommit, liveEnd, liveMeasure, livePoint, liveSwitchCoord, liveToggleMode, parseAngle, parseLength, setDynamicInput, useLive } from './liveInput';
import { usePrefs } from '../app/prefs';

describe('live input', () => {
  it('measures the width of a rotated rectangle across its first side, with one field', () => {
    const a = { x: 0, y: 0 }, b = { x: 4, y: 0 };
    const across: [typeof a, typeof b] = [a, b];
    // The cursor is off the side's end: the width is its distance from the side's line, not from b.
    const m = liveMeasure({ base: b, cursor: { x: 1, y: -1.5 }, len: '', ang: '', across })!;
    expect(m.len).toBeCloseTo(1.5, 9);
    expect(m.end.x).toBeCloseTo(4, 9); expect(m.end.y).toBeCloseTo(-1.5, 9);
    // Typed: its length on the cursor's side.
    const t = livePoint({ base: b, cursor: { x: 1, y: -1.5 }, len: '2000', ang: '', across })!;
    expect(t.x).toBeCloseTo(4, 9); expect(t.y).toBeCloseTo(-2, 9);
    expect(livePoint({ base: b, cursor: { x: 9, y: 3 }, len: '2000', ang: '', across })!.y).toBeCloseTo(2, 9);
    expect(liveFields({ measure: false, mode: 'polar', ref: null, across })).toEqual(['len']);
  });

  it('reads lengths in mm unless they say, with sums', () => {
    expect(parseLength('2400')).toBeCloseTo(2.4, 12);
    expect(parseLength('240cm')).toBeCloseTo(2.4, 12);
    expect(parseLength('2.4m')).toBeCloseTo(2.4, 12);
    expect(parseLength('3000+250')).toBeCloseTo(3.25, 12);
    expect(parseLength('3m-25cm')).toBeCloseTo(2.75, 12);
    expect(parseLength('2,5m')).toBeCloseTo(2.5, 12);
    expect(parseLength('1,5m+2,5m')).toBeCloseTo(4, 12);
    expect(parseLength('abc')).toBeNull();
    expect(parseLength('')).toBeNull();
  });

  it('reads angles in degrees', () => {
    expect(parseAngle('30')).toBe(30);
    expect(parseAngle('90°')).toBe(90);
    expect(parseAngle('45+15')).toBe(60);
    expect(parseAngle('22,5+22,5')).toBe(45);
    expect(parseAngle('x')).toBeNull();
  });

  it('takes the typed length along the cursor, the typed angle with the cursor\'s reach, or both', () => {
    const base = { x: 1, y: 1 }, cursor = { x: 4, y: 5 };              // 5 m away at 53.13°
    expect(livePoint({ base, cursor, len: '', ang: '' })).toEqual(cursor);
    const l = livePoint({ base, cursor, len: '10000', ang: '' })!;
    expect(l.x).toBeCloseTo(7, 9); expect(l.y).toBeCloseTo(9, 9);
    const a = livePoint({ base, cursor, len: '', ang: '0' })!;
    expect(a.x).toBeCloseTo(4, 9); expect(a.y).toBeCloseTo(1, 9);
    const both = livePoint({ base, cursor, len: '2000', ang: '90' })!;
    expect(both.x).toBeCloseTo(1, 9); expect(both.y).toBeCloseTo(3, 9);
    const m = liveMeasure({ base, cursor, len: '', ang: '' })!;
    expect(m.len).toBeCloseTo(5, 9);
    expect(m.ang).toBeCloseTo(53.13, 2);
  });

  it('in width/height mode, takes the typed width and height signed, an empty one following the cursor', () => {
    const base = { x: 1, y: 1 }, cursor = { x: 4, y: 5 };
    expect(livePoint({ base, cursor, len: '', ang: '', mode: 'rect' })).toEqual(cursor);
    const both = livePoint({ base, cursor, len: '2000', ang: '1500', mode: 'rect' })!;
    expect(both.x).toBeCloseTo(3, 9); expect(both.y).toBeCloseTo(2.5, 9);
    const flipped = livePoint({ base, cursor, len: '-2000', ang: '1500', mode: 'rect' })!;
    expect(flipped.x).toBeCloseTo(-1, 9); expect(flipped.y).toBeCloseTo(2.5, 9);
    const wOnly = livePoint({ base, cursor, len: '2000', ang: '', mode: 'rect' })!;
    expect(wOnly.x).toBeCloseTo(3, 9); expect(wOnly.y).toBeCloseTo(5, 9);
    // The same fields in length/angle mode mean the segment.
    const polar = livePoint({ base, cursor, len: '2000', ang: '90', mode: 'polar' })!;
    expect(polar.x).toBeCloseTo(1, 9); expect(polar.y).toBeCloseTo(3, 9);
    const m = liveMeasure({ base, cursor, len: '2000', ang: '-1500', mode: 'rect' })!;
    expect(m.dx).toBeCloseTo(2, 9); expect(m.dy).toBeCloseTo(-1.5, 9);
  });

  it('switches the mode for a rectangle tool only, clears what was typed, and remembers the mode per tool', () => {
    liveBegin('tool', { x: 0, y: 0 }, () => {});
    liveToggleMode();
    expect(useLive.getState().mode).toBe('polar');          // not a rectangle: no switch
    liveEnd('tool');
    liveBegin('tool', { x: 0, y: 0 }, () => {}, { rect: 'draft.rect' });
    expect(useLive.getState().mode).toBe('rect');           // a rectangle opens on width and height (report #173)
    useLive.setState({ len: '12' });
    liveToggleMode();
    expect(useLive.getState()).toMatchObject({ mode: 'polar', len: '', ang: '', focus: 'len' });
    liveEnd('tool');
    liveBegin('tool', { x: 0, y: 0 }, () => {}, { rect: 'draft.rect' });
    expect(useLive.getState().mode).toBe('polar');          // remembered
    liveEnd('tool');
    liveBegin('tool', { x: 0, y: 0 }, () => {}, { rect: 'other.rect' });
    expect(useLive.getState().mode).toBe('rect');           // per tool
    liveEnd('tool');
    liveBegin('tool', { x: 0, y: 0 }, () => {}, { rect: 'draft.rect' });
    liveToggleMode();
    expect(useLive.getState().mode).toBe('rect');
    liveEnd('tool');
  });

  it('Enter takes the typed width and height as the corner', () => {
    const got: { x: number; y: number }[] = [];
    liveBegin('tool', { x: 0, y: 0 }, (p) => got.push(p), { rect: 'draft.rect2' });
    expect(useLive.getState().mode).toBe('rect');
    useLive.setState({ cursor: { x: 1, y: 1 }, len: '2000', ang: '-1500' });
    expect(liveCommit()).toBe(true);
    expect(got[0].x).toBeCloseTo(2, 9); expect(got[0].y).toBeCloseTo(-1.5, 9);
    liveEnd('tool');
  });

  it('places a first point from a reference point by distance/angle or X/Y offsets (forum #126)', () => {
    const got: { x: number; y: number }[] = [];
    liveBegin('tool', { x: 10, y: 5 }, (p) => got.push(p), { rect: 'ref:architecture.wall', delta: true });
    // Distance and direction from the reference point: 3 m at 90°.
    useLive.setState({ cursor: { x: 10, y: 8 }, len: '3000', ang: '90' });
    expect(liveCommit()).toBe(true);
    expect(got[0].x).toBeCloseTo(10, 9); expect(got[0].y).toBeCloseTo(8, 9);
    // Switch with Space to X/Y offsets from the reference point: dx = 1500 mm, dy = -500 mm.
    liveToggleMode();
    expect(useLive.getState().mode).toBe('rect');
    useLive.setState({ cursor: { x: 11, y: 4 }, len: '1500', ang: '-500' });
    expect(liveCommit()).toBe(true);
    expect(got[1].x).toBeCloseTo(11.5, 9); expect(got[1].y).toBeCloseTo(4.5, 9);
    liveEnd('tool');
  });
});

describe('an end grip kept on its own line (decision 865)', () => {
  // A wall from (0,0) at 37 degrees, 5 m long; its end is the grip. dir points from the fixed end to the grip.
  const a = (37 * Math.PI) / 180;
  const dir = { x: Math.cos(a), y: Math.sin(a) };
  const from = { x: 0, y: 0 };
  const end = { x: 5 * dir.x, y: 5 * dir.y };
  const lock = { from, dir };
  const st = (cursor: { x: number; y: number }, len = '', ang = '') => ({ base: end, cursor, len, ang, lock });

  it('projects the cursor onto the line, on either side of the end', () => {
    const lengthen = livePoint(st({ x: 8, y: 1 }))!;
    const along = (lengthen.x - end.x) * dir.x + (lengthen.y - end.y) * dir.y;
    expect(Math.hypot(lengthen.x - end.x, lengthen.y - end.y)).toBeCloseTo(Math.abs(along), 9);
    expect(along).toBeGreaterThan(0);
    // The point is on the element's line: no cross component from the fixed end.
    expect(lengthen.x * dir.y - lengthen.y * dir.x).toBeCloseTo(0, 9);
    const shorten = livePoint(st({ x: 1, y: 3 }))!;
    expect(shorten.x * dir.y - shorten.y * dir.x).toBeCloseTo(0, 9);
    expect((shorten.x - end.x) * dir.x + (shorten.y - end.y) * dir.y).toBeLessThan(0);
  });

  it('takes a typed value as the change in length, signed by the cursor\'s side', () => {
    const out = livePoint(st({ x: 9, y: 9 }, '1500'))!;
    expect(Math.hypot(out.x, out.y)).toBeCloseTo(6.5, 9);
    const back = livePoint(st({ x: 0.5, y: 0.2 }, '1500'))!;
    expect(Math.hypot(back.x, back.y)).toBeCloseTo(3.5, 9);
    expect(Math.atan2(back.y, back.x)).toBeCloseTo(a, 9);
  });

  it('takes =value as the total length, and ignores a typed angle', () => {
    const total = livePoint(st({ x: 9, y: 9 }, '=3500'))!;
    expect(Math.hypot(total.x, total.y)).toBeCloseTo(3.5, 9);
    const same = livePoint(st({ x: 9, y: 9 }, '=3500', '90'))!;
    expect(same.x).toBeCloseTo(total.x, 9);
    expect(same.y).toBeCloseTo(total.y, 9);
  });

  it('shows the element\'s own angle and the change in length', () => {
    useLive.setState({ base: end, cursor: { x: 9, y: 9 }, len: '1500', ang: '', rel: '', mode: 'polar', measure: false, lock });
    const m = liveMeasure()!;
    expect(m.ang).toBeCloseTo(37, 6);
    expect(m.len).toBeCloseTo(1.5, 9);
    liveEnd();
    useLive.setState({ owner: null });
  });

  it('is set and cleared mid-drag without losing what is typed', () => {
    liveEnd();
    liveBegin('grip', end, () => undefined, { delta: true });
    useLive.setState({ len: '300' });
    liveLock(lock);
    expect(useLive.getState().lock).toEqual(lock);
    expect(useLive.getState().len).toBe('300');
    liveLock(null);
    expect(useLive.getState().lock).toBeNull();
    liveEnd();
    expect(useLive.getState().lock).toBeNull();
  });
});

describe('absolute and relative coordinates in the cursor box (forum topic 295)', () => {
  it('evaluates abs mode in world coordinates regardless of base, and rel mode as offsets from base', () => {
    const base = { x: 2, y: 3 }, cursor = { x: 4, y: 5 };
    const abs = livePoint({ base, cursor, len: '10000', ang: '10000', mode: 'abs', frame: null })!;
    expect(abs.x).toBeCloseTo(10, 9);
    expect(abs.y).toBeCloseTo(10, 9);
    const absNeg = livePoint({ base, cursor, len: '-5000', ang: '2500', mode: 'abs', frame: null })!;
    expect(absNeg.x).toBeCloseTo(-5, 9);
    expect(absNeg.y).toBeCloseTo(2.5, 9);
    const rel = livePoint({ base, cursor, len: '1000', ang: '-500', mode: 'rel', frame: null })!;
    expect(rel.x).toBeCloseTo(3, 9);
    expect(rel.y).toBeCloseTo(2.5, 9);
  });

  it('switches to abs keeping len on comma and resets mode on commit or clear', () => {
    const got: { x: number; y: number }[] = [];
    liveBegin('cad', { x: 2, y: 3 }, (p) => got.push(p));
    useLive.setState({ cursor: { x: 4, y: 5 }, len: '10000' });
    liveSwitchCoord('abs', true);
    expect(useLive.getState()).toMatchObject({ mode: 'abs', len: '10000', ang: '', focus: 'ang' });
    useLive.setState({ ang: '10000' });
    expect(liveCommit()).toBe(true);
    expect(got[0].x).toBeCloseTo(10, 9);
    expect(got[0].y).toBeCloseTo(10, 9);
    expect(useLive.getState().mode).toBe('polar');
    liveSwitchCoord('rel');
    expect(useLive.getState()).toMatchObject({ mode: 'rel', len: '', ang: '', focus: 'len' });
    liveClear();
    expect(useLive.getState().mode).toBe('polar');
    liveEnd('cad');
  });

  it('shows X,Y and ΔX,ΔY in the UCS they are typed in', () => {
    // A UCS at (10, 20) turned 90°: the world point (14, 25) is (5, -4) in it; the offset (4, 5) from (10, 20) is (5, -4).
    const frame = { origin: { x: 10, y: 20 }, angle: 90 };
    const c = liveCoords({ x: 10, y: 20 }, { x: 14, y: 25 }, frame);
    expect(c.x).toBeCloseTo(5, 9);
    expect(c.y).toBeCloseTo(-4, 9);
    expect(c.dx).toBeCloseTo(5, 9);
    expect(c.dy).toBeCloseTo(-4, 9);
    // What is shown, typed back, gives the same point.
    const back = livePoint({ base: { x: 10, y: 20 }, cursor: { x: 0, y: 0 }, len: '5000', ang: '-4000', mode: 'abs', frame })!;
    expect(back.x).toBeCloseTo(14, 9);
    expect(back.y).toBeCloseTo(25, 9);
    expect(liveCoords({ x: 1, y: 1 }, { x: 3, y: 4 }, null)).toEqual({ x: 3, y: 4, dx: 2, dy: 3 });
  });

  it('drops what was typed when dynamic input is turned off', () => {
    liveBegin('cad', { x: 0, y: 0 }, () => {});
    useLive.setState({ cursor: { x: 1, y: 0 }, len: '5000', mode: 'abs' });
    setDynamicInput(false);
    expect(usePrefs.getState().dynamicInput).toBe(false);
    expect(useLive.getState()).toMatchObject({ len: '', ang: '', mode: 'polar' });
    setDynamicInput(true);
    expect(usePrefs.getState().dynamicInput).toBe(true);
    liveEnd('cad');
  });
});
