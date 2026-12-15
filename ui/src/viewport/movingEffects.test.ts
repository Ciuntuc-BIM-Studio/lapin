/** The effects while moving (dynamicResolution.ts, decision 2347): their own steps, fed with a moving frame's main-thread time. */

import { describe, expect, it } from 'vitest';
import { DynamicResolution, EFFECTS_TUNING, effectsIndex, MOVING_EFFECTS, MOVING_STEPS, movingFxWanted, setMovingFxForced, setMovingFxMode, useMovingFx } from './dynamicResolution';
import { diagnosticsText, type Diagnostics } from '../app/diagnostics';

describe('the effects while moving', () => {
  it('step down while a moving frame takes over 20 ms of the main thread, never past the last', () => {
    const fx = new DynamicResolution(EFFECTS_TUNING, MOVING_STEPS);
    let t = 0;
    // Each step leaves out more: its frames quicker, but still slow.
    for (let i = 0; i < 60; i++) { t += 40; fx.moved(t); fx.frame(60 - 15 * fx.level, t); }
    expect(fx.level).toBe(MOVING_STEPS - 1);
    // Still: everything. Moving (decision 3552): never the shade in corners nor the glow, then far small elements left out too.
    expect(MOVING_EFFECTS[0]).toEqual({ ao: true, glow: true, fastLod: false });
    expect(MOVING_EFFECTS[1]).toEqual({ ao: false, glow: false, fastLod: false });
    expect(MOVING_EFFECTS[2]).toEqual({ ao: false, glow: false, fastLod: true });
  });

  it('leave out the shade in corners and the glow on every moving frame, and nothing when still or turned off', () => {
    // Moving with the setting on: the first step at least, whatever the controller learnt.
    expect(MOVING_EFFECTS[effectsIndex(true, 0)]).toMatchObject({ ao: false, glow: false });
    expect(effectsIndex(true, 0)).toBe(1);
    expect(effectsIndex(true, MOVING_STEPS - 1)).toBe(MOVING_EFFECTS.length - 1);
    // A step past the last (the render guard forces one) is the last.
    expect(effectsIndex(true, 9)).toBe(MOVING_EFFECTS.length - 1);
    // Still, or the setting off (not moving for the effects): everything.
    expect(effectsIndex(false, 1)).toBe(0);
  });

  it('come back up when the frames are quick, and a still view is not moving', () => {
    const fx = new DynamicResolution(EFFECTS_TUNING, MOVING_STEPS);
    fx.level = MOVING_STEPS - 1;
    let t = 0;
    for (let i = 0; i < 40; i++) { t += 6000; fx.moved(t); fx.drawn(); fx.frame(5, t); }
    expect(fx.level).toBe(0);
    expect(fx.moving(t + 5000)).toBe(false);
  });

  it('are Automatic by default, Off on request, and the test switch wins over the setting', () => {
    setMovingFxForced(null);
    expect(useMovingFx.getState().mode).toBe('auto');
    expect(movingFxWanted()).toBe(true);
    setMovingFxMode('off');
    expect(movingFxWanted()).toBe(false);
    setMovingFxForced(true);
    expect(movingFxWanted()).toBe(true);
    setMovingFxForced(null);
    setMovingFxMode('auto');
  });
});

describe('the diagnostics', () => {
  it('say what the engine holds and what the 3D view draws alone and why', () => {
    const d: Diagnostics = {
      where: 'desktop', userAgent: 'x', devicePixelRatio: 2, screen: '1×1', gl: null, system: null,
      engine: { heapBytes: 1.5 * 2 ** 30, committedBytes: 2 * 2 ** 30, workingSetBytes: 2.25 * 2 ** 30, collector: 'server, adaptive heaps', cores: 10, builds: 18883, buildBytes: 0.5 * 2 ** 30, reads: 2_300_000, sharedReads: 880_000, sharedGroups: 67 },
      view3d: { merged: 13584, alone: 2769, why: { empty: 2423, hidden: 346, lit: 0 }, batches: 1010, frameMs: 15.25 },
    };
    const text = diagnosticsText(d);
    expect(text).toContain('Engine memory: heap 1.50 GB, committed 2.00 GB, working set 2.25 GB (server, adaptive heaps, 10 cores)');
    expect(text).toContain('Engine builds: 18,883 (0.50 GB), reads 2.3 M own, 880,000 shared in 67 groups');
    expect(text).toContain('3D view: 13,584 merged, 2,769 alone (empty 2,423, hidden 346), 1,010 batches, frame 15.3 ms');
  });
});
