import { describe, expect, it } from 'vitest';
import { catmullRom, durationOf, frameCount, fromStart, shotAt, sunAt, timeOfFrame, type Key } from './cameraPath';

const key = (time: number, x: number, y = 0, z = 0, fov = 50): Key => ({ time, position: [x, y, z], target: [x, y + 10, 0], fov });

describe('a camera path', () => {
  const keys = [key(0, 0, 0, 2, 40), key(2, 10, 5, 3, 60), key(5, 12, 20, 2.5, 45), key(6, 0, 25, 2, 40)];

  it('passes through its keys', () => {
    for (const k of keys) {
      const s = shotAt(keys, k.time);
      s.position.forEach((v, i) => expect(v).toBeCloseTo(k.position[i], 9));
      s.target.forEach((v, i) => expect(v).toBeCloseTo(k.target[i], 9));
      expect(s.fov).toBeCloseTo(k.fov, 9);
    }
  });

  it('stays on the first and last keys outside its time and takes a single key as it is', () => {
    expect(shotAt(keys, -3).position).toEqual(keys[0].position);
    expect(shotAt(keys, 99).position).toEqual(keys[3].position);
    expect(shotAt([keys[1]], 4).position).toEqual(keys[1].position);
  });

  it('runs straight along keys on a line, and in the order of their times whatever the order given', () => {
    const line = [key(0, 0), key(1, 1), key(2, 2)];
    expect(shotAt(line, 0.5).position[0]).toBeCloseTo(0.5, 9);
    expect(shotAt([line[2], line[0], line[1]], 1.5).position[0]).toBeCloseTo(1.5, 9);
    expect(catmullRom(0, 1, 2, 3, 0.25)).toBeCloseTo(1.25, 9);
    // Keys further apart in time are crossed at the same speed in each segment's own time.
    expect(catmullRom(0, 1, 3, 5, 0.5, 0, 1, 3, 5)).toBeCloseTo(2, 9);
  });

  it('is smooth where two segments meet (the same slope on both sides of a key)', () => {
    const e = 1e-4, at = (t: number) => shotAt(keys, t).position[1];
    const before = (at(2) - at(2 - e)) / e, after = (at(2 + e) - at(2)) / e;
    expect(Math.abs(before - after)).toBeLessThan(1e-2);
  });

  it('counts frames from the first instant to the last', () => {
    expect(frameCount(10, 30)).toBe(301);
    expect(frameCount(0, 30)).toBe(1);
    expect(timeOfFrame(0, 301, 10)).toBe(0);
    expect(timeOfFrame(300, 301, 10)).toBeCloseTo(10, 9);
    expect(durationOf(keys)).toBe(6);
    expect(fromStart([key(3, 0), key(5, 1)]).map((k) => k.time)).toEqual([0, 2]);
  });
});

describe("the sun's track", () => {
  it('sweeps the hours of one day', () => {
    const t = { from: { date: '2026-06-21', hour: 6 }, to: { date: '2026-06-21', hour: 20 } };
    expect(sunAt(t, 0)).toEqual({ date: '2026-06-21', hour: 6 });
    expect(sunAt(t, 0.5)).toEqual({ date: '2026-06-21', hour: 13 });
    expect(sunAt(t, 1)).toEqual({ date: '2026-06-21', hour: 20 });
  });
  it('sweeps the days between two dates at the hour given', () => {
    const t = { from: { date: '2026-03-21', hour: 14 }, to: { date: '2026-12-21', hour: 14 } };
    expect(sunAt(t, 0).date).toBe('2026-03-21');
    expect(sunAt(t, 1).date).toBe('2026-12-21');
    expect(sunAt(t, 0.5)).toEqual({ date: '2026-08-06', hour: 14 });
  });
});
