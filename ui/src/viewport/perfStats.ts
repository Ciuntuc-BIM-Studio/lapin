/**
 * Performance status of the 3D view (forum topic: a 28-storey tower at 55-75 fps with the GPU idle, nowhere to see where the time
 * goes): the pure parts. A ring of the last frames (the time between two frames drawn, the main thread's time to draw one, the
 * GPU's where the browser offers its timer), their statistics, and the log a user attaches to a report. No GL and no three.js here
 * (perfProbe.ts and Viewport3D.tsx read them); nothing of the user or the project in the log: counts, sizes and times only, the
 * same line as diagnostics.ts.
 */

import { create } from 'zustand';
import type { Diagnostics } from '../app/diagnostics';

const KEY = 'lapin.perfStatus';

function stored(): boolean {
  try { return globalThis.localStorage?.getItem(KEY) === '1'; } catch { return false; }
}

/** View → Display quality → Performance status, kept on this computer (off by default; nothing is measured while off). */
export const usePerfStatus = create<{ on: boolean }>(() => ({ on: stored() }));

export function setPerfStatus(on: boolean): void {
  usePerfStatus.setState({ on });
  try { globalThis.localStorage?.setItem(KEY, on ? '1' : '0'); } catch { /* kept for the session */ }
}

/** Frames kept for the log, and for the overlay's smoothing. */
export const LOG_FRAMES = 300;
export const HUD_FRAMES = 120;
/** A gap longer than this between two frames drawn is the view at rest (it draws on demand), not a slow frame. */
export const IDLE_GAP_MS = 500;

export interface Stats { n: number; min: number; avg: number; p50: number; p95: number; p99: number; max: number }

/** The value at a percentile (0-100) of a sorted list, by linear interpolation; NaN of an empty list. */
export function percentile(sorted: ArrayLike<number>, p: number): number {
  const n = sorted.length;
  if (n === 0) return NaN;
  if (n === 1) return sorted[0];
  const at = (Math.min(100, Math.max(0, p)) / 100) * (n - 1);
  const lo = Math.floor(at);
  const hi = Math.min(n - 1, lo + 1);
  return sorted[lo] + (sorted[hi] - sorted[lo]) * (at - lo);
}

/** Statistics of some times; null of none. */
export function statsOf(values: ArrayLike<number>): Stats | null {
  const v = Array.from(values).filter((x) => Number.isFinite(x)).sort((a, b) => a - b);
  if (v.length === 0) return null;
  let sum = 0;
  for (const x of v) sum += x;
  return { n: v.length, min: v[0], avg: sum / v.length, p50: percentile(v, 50), p95: percentile(v, 95), p99: percentile(v, 99), max: v[v.length - 1] };
}

/** What the renderer drew in a frame (three's renderer.info, read once the frame is done). */
export interface RenderCounts { calls: number; triangles: number; lines: number; points: number; geometries: number; textures: number }

/** A fixed ring of the last frames: made only while the status is on. */
export class FrameSampler {
  private readonly gap: Float64Array;
  private readonly cpu: Float64Array;
  private readonly gpu: Float64Array;
  private head = 0;
  private count = 0;
  /** The last frame's counters. */
  counts: RenderCounts = { calls: 0, triangles: 0, lines: 0, points: 0, geometries: 0, textures: 0 };
  /** Whether a GPU time was ever read. */
  gpuSeen = false;

  constructor(private readonly cap = LOG_FRAMES) {
    this.gap = new Float64Array(cap).fill(NaN);
    this.cpu = new Float64Array(cap).fill(NaN);
    this.gpu = new Float64Array(cap).fill(NaN);
  }

  /**
   * One frame drawn: the time since the last one (null for the first, or after the view rested: not a frame time), the main
   * thread's time to draw it, and the GPU's (null when not known yet or not offered).
   */
  push(gapMs: number | null, cpuMs: number, gpuMs: number | null): void {
    const i = this.head;
    this.gap[i] = gapMs !== null && gapMs <= IDLE_GAP_MS ? gapMs : NaN;
    this.cpu[i] = cpuMs;
    this.gpu[i] = gpuMs ?? NaN;
    if (gpuMs !== null) this.gpuSeen = true;
    this.head = (i + 1) % this.cap;
    if (this.count < this.cap) this.count++;
  }

  /** A GPU time arriving a frame or two later (the query's result): put on the newest frame without one. */
  late(gpuMs: number): void {
    this.gpuSeen = true;
    for (let k = 1; k <= Math.min(this.count, 4); k++) {
      const i = (this.head - k + this.cap) % this.cap;
      if (Number.isNaN(this.gpu[i])) { this.gpu[i] = gpuMs; return; }
    }
  }

  reset(): void { this.gap.fill(NaN); this.cpu.fill(NaN); this.gpu.fill(NaN); this.head = 0; this.count = 0; this.gpuSeen = false; }

  /** The last `last` frames' values of one series, oldest first. */
  private tail(a: Float64Array, last: number): number[] {
    const n = Math.min(last, this.count);
    const out: number[] = [];
    for (let k = n; k >= 1; k--) out.push(a[(this.head - k + this.cap) % this.cap]);
    return out;
  }

  get frames(): number { return this.count; }
  frameStats(last = this.cap): Stats | null { return statsOf(this.tail(this.gap, last)); }
  cpuStats(last = this.cap): Stats | null { return statsOf(this.tail(this.cpu, last)); }
  gpuStats(last = this.cap): Stats | null { return this.gpuSeen ? statsOf(this.tail(this.gpu, last)) : null; }
}

/** What the overlay shows. */
export interface PerfSnapshot {
  frames: number;
  /** Smoothed frames a second while the view is being drawn continuously; null at rest. */
  fps: number | null;
  frame: Stats | null;
  cpu: Stats | null;
  gpu: Stats | null;
  /** The browser offers the GPU timer. */
  gpuTimer: boolean;
  counts: RenderCounts;
  elements: number;
  merged: number;
  instanced: number;
}

export function snapshotOf(s: FrameSampler, model: { elements: number; merged: number; instanced: number }, gpuTimer: boolean): PerfSnapshot {
  const frame = s.frameStats(HUD_FRAMES);
  return { frames: s.frames, fps: frame && frame.avg > 0 ? 1000 / frame.avg : null, frame, cpu: s.cpuStats(HUD_FRAMES), gpu: s.gpuStats(HUD_FRAMES), gpuTimer, counts: { ...s.counts }, ...model };
}

/** What the view knows beyond the frames, for the log. */
export interface PerfContext {
  canvas: string;
  displayQuality: string;
  renderProfile: string;
  camera: 'perspective' | 'orthographic';
  shadows: boolean;
  /** Resolution and effects while moving: 'auto' or 'off'. */
  movingResolution: string;
  movingEffects: string;
  gpuTimer: boolean;
  pixelRatio: number;
  model: { elements: number; merged: number; alone: number; batches: number; instanced: number };
}

export interface PerfLogInput {
  appVersion: string;
  at: Date;
  diagnostics: Diagnostics;
  /** The 3D view's: absent when no 3D view is open. */
  view?: { sampler: FrameSampler; context: PerfContext } | null;
  hardwareConcurrency?: number;
  deviceMemoryGb?: number;
}

const r = (x: number | undefined) => (x === undefined || !Number.isFinite(x) ? null : Math.round(x * 100) / 100);
const roundStats = (s: Stats | null) => (s ? { n: s.n, min: r(s.min), avg: r(s.avg), p50: r(s.p50), p95: r(s.p95), p99: r(s.p99), max: r(s.max) } : null);

/**
 * The log a user attaches to a report. Counts, sizes and times only: no names, paths, GlobalIds or project text (the diagnostics
 * it carries are the About box's, already free of them).
 */
export function buildPerfLog(input: PerfLogInput): Record<string, unknown> {
  const d = input.diagnostics;
  const v = input.view;
  const frame = v?.sampler.frameStats() ?? null;
  return {
    schema: 'lapin-perf-log/1',
    app: input.appVersion,
    at: input.at.toISOString(),
    runsIn: d.where,
    hardware: { logicalCores: input.hardwareConcurrency ?? null, deviceMemoryGb: input.deviceMemoryGb ?? null, screen: d.screen, pixelRatio: d.devicePixelRatio },
    graphics: d.gl ? { renderer: d.gl.renderer, vendor: d.gl.vendor, api: d.gl.version, maxTextureSize: d.gl.maxTextureSize, software: d.gl.software, weak: d.gl.weak } : null,
    system: d.system,
    userAgent: d.userAgent,
    engine: d.engine ? { heapBytes: d.engine.heapBytes, workingSetBytes: d.engine.workingSetBytes, cores: d.engine.cores, collector: d.engine.collector } : null,
    view: v ? { canvas: v.context.canvas, displayQuality: v.context.displayQuality, renderProfile: v.context.renderProfile, camera: v.context.camera, shadows: v.context.shadows, movingResolution: v.context.movingResolution, movingEffects: v.context.movingEffects, renderPixelRatio: v.context.pixelRatio } : null,
    model: v ? v.context.model : null,
    frames: v
      ? {
          sampled: v.sampler.frames,
          continuous: frame?.n ?? 0,
          fps: frame && frame.avg > 0 ? r(1000 / frame.avg) : null,
          frameMs: roundStats(frame),
          cpuMs: roundStats(v.sampler.cpuStats()),
          gpuMs: roundStats(v.sampler.gpuStats()),
          gpuTimer: v.context.gpuTimer ? 'EXT_disjoint_timer_query_webgl2' : 'not offered by this webview or driver',
          note: 'frameMs is the time between two frames drawn while the view moved (it draws on demand: a gap over 500 ms is rest, left out); cpuMs the main thread time of the drawing call; gpuMs the graphics chip time, read a frame or two late.',
        }
      : null,
    renderer: v ? v.sampler.counts : null,
  };
}

/** A name for the file: no project name in it. */
export function perfLogName(at: Date): string {
  const p = (n: number) => String(n).padStart(2, '0');
  return `lapin-performance-${at.getFullYear()}${p(at.getMonth() + 1)}${p(at.getDate())}-${p(at.getHours())}${p(at.getMinutes())}.json`;
}

/** The open 3D view's sampler while the status is on (Viewport3D sets it; null otherwise). */
export interface PerfSource { sampler: FrameSampler; context(): PerfContext; snapshot(): PerfSnapshot }
let source: PerfSource | null = null;
export function setPerfSource(s: PerfSource | null): void { source = s; }
export const perfSource = (): PerfSource | null => source;
