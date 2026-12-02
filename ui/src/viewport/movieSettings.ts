/**
 * The Panorama and video dialog's settings (docs/plan-render.md, S7), kept on this computer as the render settings are, and
 * the camera paths of the 3D views (each view's own keys). Nothing goes into the project.
 */

import { create } from 'zustand';
import { orderedKeys, type Key, type SunTrack, type V3 } from './cameraPath';

export type Engine = 'trace' | 'live';

export interface MovieSettings {
  tab: 'panorama' | 'video';
  engine: Engine;
  /** The panorama's width (px; its height is half). */
  panoramaWidth: 4096 | 8192;
  panoramaFormat: 'jpeg' | 'png8';
  /** Samples a picture (a panorama's face, a video's frame) when traced. */
  samples: number;
  /** What moves in the video: the camera along its keys, or the sun with the camera still. */
  track: 'path' | 'sun';
  fps: 24 | 30 | 60;
  /** The video's size (px wide); its height follows the 3D view's shape. */
  videoWidth: 1280 | 1920 | 3840;
  videoFormat: 'mp4' | 'png';
  /** Seconds the sun's time-lapse runs. */
  sunSeconds: number;
  sun: SunTrack;
}

export const DEFAULT_MOVIE: MovieSettings = {
  tab: 'panorama', engine: 'trace', panoramaWidth: 4096, panoramaFormat: 'jpeg', samples: 64, track: 'path', fps: 30, videoWidth: 1280, videoFormat: 'mp4', sunSeconds: 10,
  sun: { from: { date: '2026-06-21', hour: 6 }, to: { date: '2026-06-21', hour: 20 } },
};

const KEY = 'lapin.render.movie';
const PATHS = 'lapin.render.paths';

const isDate = (v: unknown): v is string => typeof v === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(v);
const num = (x: unknown, lo: number, hi: number, d: number) => (typeof x === 'number' && Number.isFinite(x) ? Math.min(hi, Math.max(lo, x)) : d);

/** The settings as kept, each field checked. */
export function readMovie(raw: unknown): MovieSettings {
  const v = (raw && typeof raw === 'object' ? raw : {}) as Partial<MovieSettings>;
  const d = DEFAULT_MOVIE;
  const stop = (s: unknown, fallback: { date: string; hour: number }) => {
    const o = (s && typeof s === 'object' ? s : {}) as { date?: unknown; hour?: unknown };
    return { date: isDate(o.date) ? o.date : fallback.date, hour: num(o.hour, 0, 24, fallback.hour) };
  };
  return {
    tab: v.tab === 'video' ? 'video' : 'panorama',
    engine: v.engine === 'live' ? 'live' : 'trace',
    panoramaWidth: v.panoramaWidth === 8192 ? 8192 : 4096,
    panoramaFormat: v.panoramaFormat === 'png8' ? 'png8' : 'jpeg',
    samples: Math.round(num(v.samples, 1, 4096, d.samples)),
    track: v.track === 'sun' ? 'sun' : 'path',
    fps: v.fps === 24 || v.fps === 60 ? v.fps : 30,
    videoWidth: v.videoWidth === 1920 || v.videoWidth === 3840 ? v.videoWidth : 1280,
    videoFormat: v.videoFormat === 'png' ? 'png' : 'mp4',
    sunSeconds: num(v.sunSeconds, 1, 600, d.sunSeconds),
    sun: { from: stop(v.sun?.from, d.sun.from), to: stop(v.sun?.to, d.sun.to) },
  };
}

function stored(): MovieSettings {
  try { return readMovie(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return { ...DEFAULT_MOVIE }; }
}

export const useMovie = create<MovieSettings>(() => stored());

export function setMovie(patch: Partial<MovieSettings>): void {
  useMovie.setState(readMovie({ ...useMovie.getState(), ...patch }));
  try { localStorage.setItem(KEY, JSON.stringify(useMovie.getState())); } catch { /* kept for the session */ }
}

// ─── The camera paths ───

const v3 = (a: unknown): V3 | null => (Array.isArray(a) && a.length === 3 && a.every((x) => typeof x === 'number' && Number.isFinite(x)) ? [a[0], a[1], a[2]] : null);

/** A key as kept, or null. */
export function readKey(raw: unknown): Key | null {
  const k = (raw && typeof raw === 'object' ? raw : null) as Partial<Key> | null;
  const position = v3(k?.position), target = v3(k?.target);
  if (!k || !position || !target) return null;
  return { time: num(k.time, 0, 36000, 0), position, target, fov: num(k.fov, 5, 140, 45) };
}

/** The paths of the views, by the view's key (a saved view's id, or "3d"). */
export const usePaths = create<{ paths: Record<string, Key[]> }>(() => {
  try {
    const raw = JSON.parse(localStorage.getItem(PATHS) ?? '{}') as Record<string, unknown>;
    const paths: Record<string, Key[]> = {};
    for (const [id, list] of Object.entries(raw)) if (Array.isArray(list)) paths[id] = orderedKeys(list.map(readKey).filter((k): k is Key => k !== null));
    return { paths };
  } catch { return { paths: {} }; }
});

export function setPath(viewKey: string, keys: Key[]): void {
  const paths = { ...usePaths.getState().paths, [viewKey]: orderedKeys(keys) };
  usePaths.setState({ paths });
  try { localStorage.setItem(PATHS, JSON.stringify(paths)); } catch { /* kept for the session */ }
}
