/**
 * The render queue (docs/plan-render.md, S5): saved 3D views ticked, each with its own size and quality, rendered one after
 * another, each saved as a PNG (8 or 16 bit) or a JPEG. The queue's rules are here, pure and tested (the order, an error
 * that stops one view and not the others, resuming, the time estimated); the 3D view does each picture (renderQueueRun.ts).
 */

import { create } from 'zustand';
import type { StillFormat } from './stillImage';
import { fitSize } from './stillTiles';

/** How long a picture is traced: samples per pixel (docs/plan-render.md §S4: 64–4096). */
export type Quality = 'draft' | 'normal' | 'high';
export const QUALITY_SAMPLES: Record<Quality, number> = { draft: 64, normal: 256, high: 1024 };
export const QUALITIES: readonly Quality[] = ['draft', 'normal', 'high'];

export type ItemStatus = 'waiting' | 'running' | 'done' | 'error';

/** What an item is: a still of a saved view (the queue's own), or a panorama or a video made in the Panorama and video dialog (S7), listed with its result. */
export type ItemKind = 'still' | 'panorama' | 'video';

export interface QueueItem {
  kind?: ItemKind;
  /** A saved 3D view's id (the project's), or null: the plain 3D view. */
  viewId: string | null;
  name: string;
  /** Ticked: taken when the queue runs. */
  on: boolean;
  width: number;
  height: number;
  /** Size set to Custom: its width and height boxes stay open, whatever size they hold. */
  custom?: boolean;
  quality: Quality;
  format: StillFormat;
  status: ItemStatus;
  /** Why the last try failed. */
  error?: string;
  /** What it was saved as, and how long it took (s). */
  file?: string;
  seconds?: number;
}

export const itemKey = (i: Pick<QueueItem, 'viewId'>): string => i.viewId ?? '3d';

export function newItem(viewId: string | null, name: string, init: Partial<QueueItem> = {}): QueueItem {
  return { viewId, name, on: true, width: 1920, height: 1080, quality: 'normal', format: 'png8', status: 'waiting', ...init };
}

/**
 * Seconds a picture takes: its sample-pixels over the speed this computer traces at (sample-pixels a second, measured on
 * the last picture rendered; until then the figure measured on an M1 Max, 1080p × 256 samples in about a minute), plus the
 * denoise and the writing.
 */
export const DEFAULT_RATE = 8_900_000;

export function estimateSeconds(i: Pick<QueueItem, 'width' | 'height' | 'quality'>, rate = DEFAULT_RATE): number {
  const px = i.width * i.height;
  return (px * QUALITY_SAMPLES[i.quality]) / Math.max(1, rate) + 1 + (px / 2_000_000) * 3;
}

/** The speed a finished picture shows (sample-pixels a second), for the next estimates. */
export function rateOf(i: Pick<QueueItem, 'width' | 'height' | 'quality'>, seconds: number): number {
  const px = i.width * i.height;
  const traced = Math.max(0.5, seconds - 1 - (px / 2_000_000) * 3);
  return (px * QUALITY_SAMPLES[i.quality]) / traced;
}

/** What is still to render: ticked and not done; `retry` takes the ones that failed too (else they wait for it). */
export function pending(items: readonly QueueItem[], retry = true): QueueItem[] {
  return items.filter((i) => i.on && i.status !== 'done' && (retry || i.status !== 'error'));
}

export function totalSeconds(items: readonly QueueItem[], rate = DEFAULT_RATE): number {
  return pending(items).reduce((s, i) => s + estimateSeconds(i, rate), 0);
}

/** "2 h 05 min", "4 min 10 s", "35 s". */
export function duration(seconds: number): string {
  const s = Math.max(0, Math.round(seconds));
  if (s >= 3600) return `${Math.floor(s / 3600)} h ${String(Math.floor((s % 3600) / 60)).padStart(2, '0')} min`;
  if (s >= 60) return `${Math.floor(s / 60)} min ${String(s % 60).padStart(2, '0')} s`;
  return `${s} s`;
}

export interface RunHooks {
  /** Renders and saves one picture; its file name. Throws to fail it; a thrown `Cancelled` stops the whole queue. */
  render(item: QueueItem): Promise<string>;
  /** An item changed (running, done, failed): the store shows it. */
  update(index: number, patch: Partial<QueueItem>): void;
  /** Seconds the picture took, for the speed estimate. */
  measured?(item: QueueItem, seconds: number): void;
  now?(): number;
}

export class Cancelled extends Error {
  constructor() { super('cancelled'); this.name = 'Cancelled'; }
}

export interface RunResult { done: number; failed: number; cancelled: boolean }

/**
 * Runs what is pending, in the list's order, one at a time. A picture that fails is marked and the queue goes on with the
 * next (a night's queue is not lost to one view); stopping leaves the rest waiting. Run again, it takes up where it was: the
 * ones done are not rendered again, the ones that failed are tried again.
 */
export async function runQueue(items: readonly QueueItem[], hooks: RunHooks): Promise<RunResult> {
  const now = hooks.now ?? (() => performance.now());
  const result: RunResult = { done: 0, failed: 0, cancelled: false };
  for (let index = 0; index < items.length; index++) {
    const item = items[index];
    if (!item.on || item.status === 'done') continue;
    hooks.update(index, { status: 'running', error: undefined });
    const t0 = now();
    try {
      const file = await hooks.render(item);
      const seconds = (now() - t0) / 1000;
      hooks.update(index, { status: 'done', file, seconds });
      hooks.measured?.(item, seconds);
      result.done++;
    } catch (e) {
      if (e instanceof Cancelled || (e instanceof Error && e.message === 'cancelled')) {
        hooks.update(index, { status: 'waiting' });
        result.cancelled = true;
        return result;
      }
      hooks.update(index, { status: 'error', error: e instanceof Error ? e.message : String(e) });
      result.failed++;
    }
  }
  return result;
}

/** The file's name: the project, the view and the size, with what a file system will not take left out. */
export function stillFileName(project: string, view: string, width: number, height: number, ext: string): string {
  // eslint-disable-next-line no-control-regex -- control characters are exactly what a file name must not hold
  const clean = (s: string) => s.replace(/[\\/:*?"<>|\u0000-\u001f]+/g, ' ').replace(/\s+/g, ' ').trim();
  return `${[clean(project), clean(view)].filter(Boolean).join(' - ') || 'render'} ${width}x${height}.${ext}`;
}

// ─── The queue as kept on this computer ───

const KEY = 'lapin.render.queue';

export interface QueueState {
  items: QueueItem[];
  running: boolean;
  /** The speed measured (sample-pixels a second), 0: not yet. */
  rate: number;
  /** The item being rendered, or -1. */
  index: number;
}

/** An item as kept: each field checked, what ran or failed started over. */
export function readItem(raw: unknown): QueueItem | null {
  const v = (raw && typeof raw === 'object' ? raw : null) as Partial<QueueItem> | null;
  if (!v || typeof v.name !== 'string') return null;
  const size = fitSize(Math.round(Number(v.width) || 1920), Math.round(Number(v.height) || 1080));
  return newItem(typeof v.viewId === 'string' ? v.viewId : null, v.name, {
    on: v.on !== false,
    width: Math.max(16, size.width),
    height: Math.max(16, size.height),
    quality: QUALITIES.includes(v.quality as Quality) ? v.quality as Quality : 'normal',
    format: v.format === 'png16' || v.format === 'jpeg' ? v.format : 'png8',
  });
}

function stored(): QueueItem[] {
  try {
    const raw = JSON.parse(localStorage.getItem(KEY) ?? '[]');
    return Array.isArray(raw) ? raw.map(readItem).filter((i): i is QueueItem => i !== null) : [];
  } catch { return []; }
}

export const useRenderQueue = create<QueueState>(() => ({ items: stored(), running: false, rate: 0, index: -1 }));

function keep(): void {
  try { localStorage.setItem(KEY, JSON.stringify(useRenderQueue.getState().items.filter((i) => !i.kind || i.kind === 'still').map(({ viewId, name, on, width, height, quality, format }) => ({ viewId, name, on, width, height, quality, format })))); } catch { /* kept for the session */ }
}

export function setItems(items: QueueItem[]): void { useRenderQueue.setState({ items }); keep(); }

/** The sizes the Size list offers besides Custom. */
export const SIZE_PRESETS: [string, number, number][] = [['1080p', 1920, 1080], ['4K', 3840, 2160], ['8K', 7680, 4320]];

/** What the Size list shows for an item: its preset, or 'custom' (chosen, or a size no preset has). */
export const sizeChoice = (it: Pick<QueueItem, 'width' | 'height' | 'custom'>): string =>
  it.custom ? 'custom' : SIZE_PRESETS.find(([, w, h]) => w === it.width && h === it.height)?.[0] ?? 'custom';

/** The patch for choosing `key` in the Size list: a preset sets its size; Custom keeps the row's size and opens the boxes. */
export function sizePatch(it: Pick<QueueItem, 'width' | 'height' | 'status'>, key: string): Partial<QueueItem> | null {
  const status = it.status === 'done' ? 'waiting' : it.status;
  if (key === 'custom') return { custom: true, width: it.width, height: it.height, status };
  const s = SIZE_PRESETS.find(([k]) => k === key);
  return s ? { custom: false, width: s[1], height: s[2], status } : null;
}

export function patchItem(index: number, patch: Partial<QueueItem>): void {
  const items = useRenderQueue.getState().items.map((x, i) => (i === index ? { ...x, ...patch } : x));
  useRenderQueue.setState({ items, index: patch.status === 'running' ? index : useRenderQueue.getState().index });
  keep();
}

/**
 * The saved 3D views as queue items: the ones already listed keep their settings, new views are added (unticked), a view
 * that is gone from the project leaves the list.
 */
export function syncViews(items: readonly QueueItem[], views: readonly { id: string | null; name: string }[]): QueueItem[] {
  const stills = items.filter((i) => !i.kind || i.kind === 'still');
  const known = new Map(stills.map((i) => [itemKey(i), i]));
  // The panoramas and videos made stay below the views (this session's: they are not kept).
  return [...views.map((v) => {
    const old = known.get(v.id ?? '3d');
    return old ? { ...old, name: v.name } : newItem(v.id, v.name, { on: false });
  }), ...items.filter((i) => i.kind === 'panorama' || i.kind === 'video')];
}

/** A panorama or a video made: listed in the queue with what it was saved as (or why it failed). */
export function addResult(kind: 'panorama' | 'video', name: string, width: number, height: number, outcome: { file?: string; error?: string; seconds?: number }): void {
  const item: QueueItem = { ...newItem(null, name, { width, height, on: false }), kind, status: outcome.error ? 'error' : 'done', ...outcome };
  setItems([...useRenderQueue.getState().items, item]);
}
