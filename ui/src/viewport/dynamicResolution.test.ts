import { beforeEach, describe, expect, it } from 'vitest';
import { DynamicResolution, dynResWanted, IDLE_MS, SCALES, setDynResForced, setDynResMode, TUNING } from './dynamicResolution';

/** Moving frames of `ms` each, the camera moved before each, from `t`; returns the time after them. */
const run = (d: DynamicResolution, ms: number, n: number, t: number): number => {
  for (let i = 0; i < n; i++) { d.moved(t); d.drawn(); d.frame(ms, t); t += ms; }
  return t;
};

describe('DynamicResolution', () => {
  it('changes nothing when the frames are quick', () => {
    const d = new DynamicResolution();
    run(d, 16.7, 200, 0);
    expect(d.level).toBe(0);
    expect(d.scaleAt(3000)).toBe(1);
  });

  it('waits for a full window before deciding, or less when the frames are very slow', () => {
    const d = new DynamicResolution();
    run(d, 60, TUNING.window - 1, 0);
    expect(d.level).toBe(0);
    run(d, 60, 1, 1000);
    expect(d.level).toBe(1);
    const slow = new DynamicResolution();
    run(slow, 300, 2, 0);
    expect(slow.level).toBe(0);
    run(slow, 300, 1, 600);
    expect(slow.level).toBe(1);
  });

  it('sees the gain of a step however slow the frames (no ceiling on a frame\'s time)', () => {
    const d = new DynamicResolution();
    let t = run(d, 2600, 3, 0);
    expect(d.level).toBe(1);
    t = run(d, 1700, 3, t);
    expect(d.level).toBe(2);
  });

  it('steps down while the frames stay slow, and never below the floor', () => {
    const d = new DynamicResolution();
    let ms = 80;
    let t = 0;
    // Each step helps a little (frames 15 % quicker) but they stay slow.
    for (let k = 0; k < 10; k++) { t = run(d, ms, TUNING.window, t); ms *= 0.85; }
    expect(d.level).toBe(SCALES.length - 1);
    expect(SCALES[d.level]).toBe(0.5);
    t = run(d, 200, TUNING.window * 5, t);
    expect(d.level).toBe(SCALES.length - 1);
  });

  it('draws at full resolution once the camera has been still for IDLE_MS, and keeps the step for the next move', () => {
    const d = new DynamicResolution();
    const t = run(d, 60, TUNING.window, 0);
    expect(d.level).toBe(1);
    expect(d.scaleAt(t)).toBe(SCALES[1]);
    expect(d.restoreAt()).toBe(t - 60 + IDLE_MS);
    expect(d.scaleAt(t - 60 + IDLE_MS + 1)).toBe(1);
    // The next move starts at the step found.
    d.moved(t + 1000);
    expect(d.scaleAt(t + 1000)).toBe(SCALES[1]);
  });

  it('steps back up when quick, but not to a step found slow a moment ago (hysteresis)', () => {
    const d = new DynamicResolution();
    let t = run(d, 40, TUNING.window, 0);
    expect(d.level).toBe(1);
    // At 0.8 the frames come at the screen's rate: not back to 1 while 1 is held as slow.
    t = run(d, 16.7, TUNING.window * 3, t);
    expect(d.level).toBe(1);
    // Once the hold is over, tried again.
    t += TUNING.slowHoldMs;
    run(d, 16.7, TUNING.window, t);
    expect(d.level).toBe(0);
  });

  it('undoes a step down that made the frames no quicker (a view held back by its draws, not its pixels)', () => {
    const d = new DynamicResolution();
    let t = run(d, 50, TUNING.window, 0);
    expect(d.level).toBe(1);
    t = run(d, 49, TUNING.window, t);
    expect(d.level).toBe(0);
    // Not tried again for a while, however slow.
    t = run(d, 50, TUNING.window * 4, t);
    expect(d.level).toBe(0);
    t += TUNING.noGainHoldMs;
    run(d, 50, TUNING.window, t);
    expect(d.level).toBe(1);
  });

  it('keeps a step down that helped', () => {
    const d = new DynamicResolution();
    let t = run(d, 40, TUNING.window, 0);
    t = run(d, 22, TUNING.window, t);
    expect(d.level).toBe(1);
  });

  it('leaves the slowest frame out, so a single long one cannot decide alone', () => {
    const d = new DynamicResolution();
    d.moved(0); d.drawn(); d.frame(400, 0);
    run(d, 10, TUNING.window - 1, 1);
    expect(d.level).toBe(0);
  });

  it('a move not drawn yet counts as moving however long the frame takes, then the next frame is full', () => {
    const d = new DynamicResolution();
    const t = run(d, 60, TUNING.window, 0);
    d.moved(t);
    expect(d.scaleAt(t + 400)).toBe(SCALES[1]);
    d.drawn();
    expect(d.scaleAt(t + 400)).toBe(1);
  });

  it('waits longer for the camera to be still when the frames are slow, up to a second', () => {
    const d = new DynamicResolution();
    const t = run(d, 300, 3, 0);
    expect(d.level).toBe(1);
    // 2.5 frames of 300 ms after the last move: still moving at 600 ms, still at 760.
    expect(d.scaleAt(t - 300 + 600)).toBe(SCALES[1]);
    expect(d.scaleAt(t - 300 + 760)).toBe(1);
    const slow = new DynamicResolution();
    run(slow, 2000, 3, 0);
    expect(slow.idleMs()).toBe(1000);
  });

  it('reset goes back to full resolution and forgets', () => {
    const d = new DynamicResolution();
    run(d, 60, TUNING.window, 0);
    expect(d.level).toBeGreaterThan(0);
    d.reset();
    expect(d.level).toBe(0);
    expect(d.restoreAt()).toBeNull();
  });
});

describe('the setting and the test switch', () => {
  beforeEach(() => { try { localStorage.clear(); } catch { /* none */ } setDynResForced(undefined); setDynResMode('auto'); });

  it('is on by default and follows the setting', () => {
    expect(dynResWanted()).toBe(true);
    setDynResMode('off');
    expect(dynResWanted()).toBe(false);
  });

  it('the test switch wins over the setting', () => {
    setDynResForced(false);
    expect(dynResWanted()).toBe(false);
    setDynResForced(true);
    setDynResMode('off');
    expect(dynResWanted()).toBe(true);
  });
});
