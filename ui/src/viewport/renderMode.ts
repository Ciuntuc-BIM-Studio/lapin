/**
 * Rendering in the 3D view (docs/plan-render.md, S4): the path tracer's mode (on or off, how far it has got) and the
 * Render dialog's settings. Since T3 step 4b (decision 2632) they are of two kinds: the render preset (the picture's size and
 * file, depth of field, its own exposure and white balance) is kept with the 3D view in front, in the project; when a picture is
 * done (samples or time) and denoising depend on the graphics card, so they stay on this computer. `useRenderSettings` is both,
 * as the view in front shows them. The 3D view does the work (Viewport3D.tsx with pathTraceView.ts); this is what the button,
 * the corner readout and the dialog share.
 */

import { create } from 'zustand';
import { useUi } from '../app/store';
import { execute, useSession } from '../engine/session';
import { presetArgs, presetPart, qualityPart, VIEW_3D, view3dProps, viewPresetOf } from './view3dLook';
import type { ResolutionChoice, TraceStats } from './pathTrace';
import type { StillFormat, StillMeta } from './stillImage';
import type { Shot } from './cameraPath';

export interface RenderSettings {
  resolution: ResolutionChoice;
  /** The custom size, px. */
  width: number;
  height: number;
  /** When a picture is done: after so many samples per pixel, or after so many seconds. */
  limit: 'samples' | 'time';
  samples: number;
  seconds: number;
  denoise: boolean;
  /** Depth of field: the aperture (f-number) and the distance in focus (m, along the camera's axis). */
  dof: boolean;
  fStop: number;
  focus: number;
  /** The exposure (EV over the automatic one) and the white balance: the view's (null, 'view') or the picture's own. */
  ev: number | null;
  wb: 'view' | 'auto' | number;
  /** The file the picture is saved as (S5). */
  format: StillFormat;
}

export const DEFAULT_SETTINGS: RenderSettings = {
  resolution: 'window', width: 1920, height: 1080, limit: 'samples', samples: 256, seconds: 120,
  denoise: true, dof: false, fStop: 2.8, focus: 10, ev: null, wb: 'view', format: 'png8',
};

/** The sample counts the dialog offers (64–4096, plan §S4). */
export const SAMPLE_STEPS = [64, 128, 256, 512, 1024, 2048, 4096] as const;
export const F_STOPS = [1.4, 2, 2.8, 4, 5.6, 8, 11, 16] as const;

const KEY = 'lapin.render.settings';

/** The settings as kept, each field checked (a bad or old value falls back to its default). */
export function readSettings(raw: unknown): RenderSettings {
  const v = (raw && typeof raw === 'object' ? raw : {}) as Partial<RenderSettings>;
  const num = (x: unknown, lo: number, hi: number, d: number) => (typeof x === 'number' && Number.isFinite(x) ? Math.min(hi, Math.max(lo, x)) : d);
  const d = DEFAULT_SETTINGS;
  return {
    resolution: (['window', '1080p', '4k', '8k', '16k', 'custom'] as const).includes(v.resolution as ResolutionChoice) ? v.resolution as ResolutionChoice : d.resolution,
    width: Math.round(num(v.width, 16, 16384, d.width)),
    height: Math.round(num(v.height, 16, 16384, d.height)),
    limit: v.limit === 'time' ? 'time' : 'samples',
    samples: Math.round(num(v.samples, 1, 16384, d.samples)),
    seconds: num(v.seconds, 5, 3600, d.seconds),
    denoise: typeof v.denoise === 'boolean' ? v.denoise : d.denoise,
    dof: typeof v.dof === 'boolean' ? v.dof : d.dof,
    fStop: num(v.fStop, 0.5, 64, d.fStop),
    focus: num(v.focus, 0.05, 10000, d.focus),
    ev: v.ev === null || v.ev === undefined ? null : num(v.ev, -6, 6, 0),
    format: v.format === 'png16' || v.format === 'jpeg' ? v.format : 'png8',
    wb: v.wb === 'auto' ? 'auto' : typeof v.wb === 'number' && v.wb >= 1000 && v.wb <= 12000 ? v.wb : 'view',
  };
}

/**
 * What this computer keeps (`lapin.render.settings`): when a picture is done and denoising. Builds before 4b kept the whole
 * dialog there; its preset fields are read as the preset of a 3D view that keeps none, never written again.
 */
function storedRaw(): Record<string, unknown> {
  try { const v = JSON.parse(localStorage.getItem(KEY) ?? 'null') as unknown; return v && typeof v === 'object' ? v as Record<string, unknown> : {}; } catch { return {}; }
}

/** The settings a 3D view shows: its preset (else what this computer kept before 4b), with this computer's quality. */
export function settingsFor(preset: Record<string, unknown> | null, computer: Record<string, unknown>): RenderSettings {
  return readSettings({ ...computer, ...(preset ? { ...presetPart(DEFAULT_SETTINGS as unknown as Record<string, unknown>), ...preset } : {}), ...qualityPart(computer) });
}

const activeView = (): string => useUi.getState().view3dId ?? VIEW_3D;

export const useRenderSettings = create<RenderSettings>(() => settingsFor(null, storedRaw()));

// The preset's changes, kept with their view a moment after the last (a drag, a typed size: one undo step, not one a pixel).
let pending: { id: string; change: Record<string, unknown>; shown: Record<string, unknown>; kept: Record<string, unknown> | null } | null = null;
let timer: ReturnType<typeof setTimeout> | null = null;
const KEEP_MS = 400;

/** Sends what is waiting to its view now (a view changed, the dialog closed). */
export function flushRenderPreset(): void {
  if (timer) { clearTimeout(timer); timer = null; }
  const p = pending;
  pending = null;
  if (p) void execute('view.setRenderPreset', presetArgs(p.id, p.change, p.shown, p.kept)).catch(() => null);
}

export function setRenderSettings(patch: Partial<RenderSettings>): void {
  const shownBefore = useRenderSettings.getState();
  useRenderSettings.setState(readSettings({ ...shownBefore, ...patch }));
  const now = useRenderSettings.getState() as unknown as Record<string, unknown>;
  const quality = qualityPart(patch as Record<string, unknown>);
  if (Object.keys(quality).length > 0) {
    try { localStorage.setItem(KEY, JSON.stringify({ ...storedRaw(), ...qualityPart(now) })); } catch { /* kept for the session */ }
  }
  const preset = presetPart(patch as Record<string, unknown>);
  if (Object.keys(preset).length === 0) return;
  // The value as read back (clamped), so the view keeps what the dialog shows.
  const change = presetPart(Object.fromEntries(Object.keys(preset).map((k) => [k, now[k]])));
  const id = activeView();
  if (pending && pending.id !== id) flushRenderPreset();
  const kept = viewPresetOf(view3dProps(useSession.getState().nodes, id));
  pending = pending ? { ...pending, change: { ...pending.change, ...change } } : { id, change, shown: now, kept };
  if (timer) clearTimeout(timer);
  timer = setTimeout(flushRenderPreset, KEEP_MS);
}

// The 3D view in front changed, or its preset did (undone, a guest's change, another project): the dialog shows its own.
let shownSig = '';
function syncPreset(): void {
  const id = activeView();
  const kept = viewPresetOf(view3dProps(useSession.getState().nodes, id));
  const sig = `${id}|${JSON.stringify(kept)}`;
  if (sig === shownSig) return;
  shownSig = sig;
  if (pending && pending.id === id) return; // a change of ours is on its way: what is shown is already it
  useRenderSettings.setState(settingsFor(kept, storedRaw()));
}
useSession.subscribe((s, before) => { if (s.nodes !== before.nodes) syncPreset(); });
useUi.subscribe((s, before) => { if (s.view3dId !== before.view3dId) { flushRenderPreset(); syncPreset(); } });

export type RenderPhase = 'off' | 'loading' | 'building' | 'tracing' | 'done' | 'still' | 'denoising';

export interface RenderMode {
  on: boolean;
  phase: RenderPhase;
  samples: number;
  /** Seconds since the picture last started over. */
  seconds: number;
  stats: TraceStats | null;
  /** How long the last scene took to build (its BVH), ms. */
  buildMs: number;
  /** A click in the view sets the distance in focus. */
  pickingFocus: boolean;
  /** A still image being rendered: its size and how far (0–1). */
  still: { width: number; height: number; progress: number } | null;
  error: string | null;
}

export const useRenderMode = create<RenderMode>(() => ({ on: false, phase: 'off', samples: 0, seconds: 0, stats: null, buildMs: 0, pickingFocus: false, still: null, error: null }));

/** One still image to render (the dialog's, or a queue item's). */
export interface StillJob {
  width: number;
  height: number;
  limit: 'samples' | 'time';
  samples: number;
  seconds: number;
  denoise: boolean;
  format: StillFormat;
  /** The view's name, for the file's metadata. */
  view: string;
  /** Not the picture the live view has already traced (a queue has changed the view). */
  fresh?: boolean;
  /** The side of a piece (px, margin included), for the tests: smaller than the GPU's, so a small picture is cut too. */
  tileSide?: number;
  /** Not the view's camera: this one (a panorama's face, a frame of a video; S7). */
  shot?: Shot;
  /** The sun's direction (towards it, a unit vector) instead of the view's, null for no sun; undefined: the view's. */
  sun?: [number, number, number] | null;
  /** The pixels (RGB, 8 bit, top row first) instead of a file: what a panorama and a video put together. */
  raw?: boolean;
  /** The same scene as the last picture (only the camera and the sun changed): the model is not built again. */
  same?: boolean;
}

export interface StillResult {
  bytes: Uint8Array;
  width: number;
  height: number;
  format: StillFormat;
  meta: StillMeta;
  /** With `raw`: the picture's RGB pixels, top row first (and `bytes` is empty). */
  raw?: Uint8Array;
}

/** What the 3D view does for the dialog and the queue (set while a 3D view is open). */
export interface RenderApi {
  /** Which 3D view this is (a saved view's id, else "3d"), so a queue knows the view it asked for is the one in front. */
  readonly viewKey: string;
  /** A still image at the settings' size, saved; the file's name, or null (cancelled, failed). */
  saveImage(): Promise<string | null>;
  /** A still image rendered and written, not saved; null when stopped. */
  render(job: StillJob): Promise<StillResult | null>;
  cancel(): void;
  /** The view as it is drawn live from a camera, a size and a sun, read back (S7: a panorama's faces and a video's frames in the medium and realistic views). */
  live(shot: Shot, options?: { sun?: [number, number, number] | null; square?: boolean }): { width: number; height: number; rgba: Uint8Array } | null;
  /** A still image rendered into memory (the PNG's bytes), not saved: the guide's scenes and the tests take it. */
  still(): Promise<Uint8Array | null>;
}

export const useRenderApi = create<{ api: RenderApi | null; denoiser: 'oidn' | 'shader' }>(() => ({ api: null, denoiser: 'shader' }));

export function setRendering(on: boolean): void {
  useRenderMode.setState(on ? { on: true, phase: 'loading', samples: 0, seconds: 0, error: null } : { on: false, phase: 'off', samples: 0, seconds: 0, pickingFocus: false, still: null });
}

export const toggleRendering = (): void => setRendering(!useRenderMode.getState().on);

/** Whether a picture of so many samples, so long, is done by the settings. */
export function finished(s: Pick<RenderSettings, 'limit' | 'samples' | 'seconds'>, samples: number, seconds: number): boolean {
  return s.limit === 'time' ? seconds >= s.seconds : samples >= s.samples;
}

/** A picture's progress, 0–1, by the settings' limit. */
export function progressOf(s: Pick<RenderSettings, 'limit' | 'samples' | 'seconds'>, samples: number, seconds: number): number {
  return Math.min(1, s.limit === 'time' ? seconds / s.seconds : samples / Math.max(1, s.samples));
}

/** The readout: "128 samples · 0:42". */
export function readout(samples: number, seconds: number): string {
  const m = Math.floor(seconds / 60), s = Math.floor(seconds % 60);
  return `${Math.floor(samples)} samples · ${m}:${String(s).padStart(2, '0')}`;
}
