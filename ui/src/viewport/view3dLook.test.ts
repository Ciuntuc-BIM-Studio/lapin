import { beforeEach, describe, expect, it, vi } from 'vitest';

// A computer that kept the whole Render dialog before T3 step 4b (decision 2632), and records what is written to it.
const stored = vi.hoisted(() => {
  const m = new Map<string, string>([
    ['lapin.render.settings', JSON.stringify({ resolution: '4k', format: 'jpeg', dof: true, fStop: 4, samples: 1024, denoise: false })],
  ]);
  (globalThis as { localStorage?: unknown }).localStorage = {
    getItem: (k: string) => m.get(k) ?? null, setItem: (k: string, v: string) => { m.set(k, v); }, removeItem: (k: string) => { m.delete(k); },
  };
  return m;
});

const execute = vi.fn((_c: string, _a?: unknown): Promise<unknown> => Promise.resolve(null));
vi.mock('../engine/session', async (orig) => ({ ...(await orig<typeof import('../engine/session')>()), execute: (c: string, a?: unknown) => execute(c, a) }));

import type { NodeDto } from '../engine/protocol';
import { DEFAULT_SETTINGS, flushRenderPreset, setRenderSettings, settingsFor, useRenderSettings } from './renderMode';
import { DEFAULT_SUN_HOUR, presetArgs, sunDefaultsOf, view3dProps, viewPresetOf, viewSunOf } from './view3dLook';
import { flushSun, setSun, useSun } from '../modules/core/sun';
import { hourOfTime } from '../modules/core/SunDialog';

beforeEach(() => execute.mockClear());

const node = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

describe("a 3D view's sun (decisions 2630, 2631)", () => {
  it('is off, today at 14:00, for a view and a project that keep none (a project saved before 4b)', () => {
    expect(viewSunOf(undefined, undefined, '2026-12-10')).toEqual({ on: false, date: '2026-12-10', hour: DEFAULT_SUN_HOUR });
    expect(sunDefaultsOf(undefined)).toEqual({ date: null, hour: null });
  });
  it("takes the view's own day and hour, else the project's default", () => {
    const project = { sunDefaults: { date: '2026-12-21', hour: 11 } };
    expect(viewSunOf({ sun: { on: true, hour: 16 } }, project, '2026-12-10')).toEqual({ on: true, date: '2026-12-21', hour: 16 });
    expect(viewSunOf({}, project, '2026-12-10')).toEqual({ on: false, date: '2026-12-21', hour: 11 });
    // Nonsense kept by hand reads as nothing.
    expect(viewSunOf({ sun: { on: 'yes', date: '21 June', hour: 30 } }, undefined, '2026-12-10')).toEqual({ on: false, date: '2026-12-10', hour: 14 });
  });
  it("reads {3D}'s from the project's view3d and a saved view's from itself", () => {
    const nodes = new Map([
      ['p', node('p', 'IfcProject', { view3d: { sun: { on: true } } })],
      ['v', node('v', 'LapinView', { kind: '3d', sun: { hour: 9 } })],
    ]);
    expect(view3dProps(nodes, '3d')).toEqual({ sun: { on: true } });
    expect(view3dProps(nodes, 'v')?.sun).toEqual({ hour: 9 });
  });
  it('is drawn at once and kept with the 3D view in front a moment after the last change, in one command; the day played is not kept', () => {
    vi.useFakeTimers();
    try {
      setSun({ on: true });
      setSun({ hour: 9.5 });
      setSun({ hour: 10 });
      expect(useSun.getState()).toMatchObject({ on: true, hour: 10 });
      expect(execute).not.toHaveBeenCalled();
      vi.advanceTimersByTime(500);
      expect(execute.mock.calls).toEqual([['view.setSun', { id: '3d', on: true, hour: 10 }]]);
      execute.mockClear();
      setSun({ hour: 10.25 }, { keep: false });
      vi.advanceTimersByTime(500);
      flushSun();
      expect(execute).not.toHaveBeenCalled();
    } finally { vi.useRealTimers(); }
  });
  it('reads a typed time to the quarter hour', () => {
    expect(hourOfTime('14:30')).toBe(14.5);
    expect(hourOfTime('09:08')).toBe(9.25);
    expect(hourOfTime('23:59')).toBe(23.75);
    expect(hourOfTime('')).toBeNull();
  });
});

describe("a 3D view's render preset (decision 2632)", () => {
  it("shows a view that keeps none as this computer had it before 4b, and a view's own preset over the defaults", () => {
    const computer = JSON.parse(stored.get('lapin.render.settings')!) as Record<string, unknown>;
    const before = settingsFor(null, computer);
    expect(before).toMatchObject({ resolution: '4k', format: 'jpeg', dof: true, fStop: 4, samples: 1024, denoise: false });
    const own = settingsFor({ resolution: '1080p' }, computer);
    // The preset is the view's (what it leaves out its default), when it is done and denoising this computer's.
    expect(own).toMatchObject({ resolution: '1080p', format: DEFAULT_SETTINGS.format, dof: false, samples: 1024, denoise: false });
    expect(viewPresetOf({ renderPreset: { dof: true } })).toEqual({ dof: true });
    expect(viewPresetOf({})).toBeNull();
  });
  it("adopts the whole preset shown at a view's first change, only the change after", () => {
    const shown = { ...DEFAULT_SETTINGS, resolution: '4k', samples: 512 } as unknown as Record<string, unknown>;
    const first = presetArgs('v', { dof: true }, shown, null);
    expect(first).toMatchObject({ id: 'v', resolution: '4k', dof: true, ev: null, wb: 'view' });
    expect(first).not.toHaveProperty('samples');
    expect(presetArgs('v', { dof: true }, shown, { resolution: '4k' })).toEqual({ id: 'v', dof: true });
  });
  it('keeps the quality on this computer at once and the preset with the view in one command', () => {
    vi.useFakeTimers();
    try {
      setRenderSettings({ samples: 2048 });
      expect(JSON.parse(stored.get('lapin.render.settings')!)).toMatchObject({ samples: 2048, resolution: '4k' });
      expect(execute).not.toHaveBeenCalled();
      setRenderSettings({ width: 2000, resolution: 'custom' });
      setRenderSettings({ height: 1000 });
      expect(useRenderSettings.getState()).toMatchObject({ resolution: 'custom', width: 2000, height: 1000, samples: 2048 });
      vi.advanceTimersByTime(500);
      expect(execute).toHaveBeenCalledTimes(1);
      const [command, args] = execute.mock.calls[0]!;
      expect(command).toBe('view.setRenderPreset');
      expect(args).toMatchObject({ id: '3d', resolution: 'custom', width: 2000, height: 1000, format: 'jpeg' });
      expect(args).not.toHaveProperty('samples');
      // The old preset fields on the computer are left as they were, never written again.
      expect(JSON.parse(stored.get('lapin.render.settings')!)).toMatchObject({ resolution: '4k' });
      flushRenderPreset();
      expect(execute).toHaveBeenCalledTimes(1);
    } finally { vi.useRealTimers(); }
  });
});
