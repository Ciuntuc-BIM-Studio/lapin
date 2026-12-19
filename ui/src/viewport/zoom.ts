/**
 * Zoom in the 2D views (plans, sections, elevations, sheets): the commands
 * of the command line (Z window, ZE everything, ZS the selection, ZP the
 * zoom before, ZA the paper size), the + and − keys, the scale chip, the
 * views remembered for the session so a tab comes back as it was left.
 * Each view lends the active pane's host; the commands talk to it.
 */

import { create } from 'zustand';
import { useEffect, useRef } from 'react';
import type { Vec2 } from '../platform/module';
import { cadLog, registerCommand, shapesOf, type Step } from './cad/session';
import { bounds as shapeBounds, type Shape } from './cad/shapes';
import { tp } from './cad/prompts';

/** A 2D view: its centre (metres) and pixels per metre. */
export interface View2 { cx: number; cy: number; scale: number }
export type Bounds = [number, number, number, number];

/** CSS pixels per millimetre: a screen is taken at 96 dpi (what the browser calls a pixel). */
export const PX_PER_MM = 96 / 25.4;
/** Pixels per metre at which a drawing at 1:scale shows paper-sized. */
export const actualScale = (scale: number) => (PX_PER_MM * 1000) / scale;

/** How far a plan zooms in, as the scale chip reads it (forum chat, 06.12.2026: it stopped near 5000 % at 1:100). */
export const PLAN_MAX_PERCENT = 7000;
/** The plan's own limit in pixels per metre: at least the old 2000, at least PLAN_MAX_PERCENT of paper size at the view's scale, never more than the drawing views take (40000). */
export const planMaxScale = (viewScale: number) => Math.min(40000, Math.max(2000, (PLAN_MAX_PERCENT / 100) * actualScale(Number.isFinite(viewScale) && viewScale > 0 ? viewScale : 100)));
/** A plan's zoom (px per metre) kept between 0.02 and the limit. */
export const clampPlanScale = (s: number, viewScale: number) => Math.max(0.02, Math.min(s, planMaxScale(viewScale)));

export interface ZoomHost {
  /** Everything the view draws (ZE). */
  fitAll(): void;
  /** The model's main body, what stands far from it left out (the Fit button, the middle button twice, a plan opened); fitAll where a view has no such rule. */
  fitModel?(): void;
  /** False when nothing is selected in the view. */
  fitSelection(): boolean;
  /** Two corners (view coordinates). */
  zoomWindow(a: Vec2, b: Vec2): void;
  /** A view that draws the box on the screen itself (3D, where a plan's two model points mean nothing): waits for it. Zoom to area. */
  zoomArea?(): void;
  /** The drawing at its paper size. */
  actual(): void;
  /** About the view's centre. */
  zoomBy(factor: number): void;
  /** The zoom before the last one; false when there is none. */
  previous(): boolean;
  /** The view as it is and the pixels it fills, for the zooms that place the view box themselves (Left, Right, Dynamic); null where the view cannot (a turned plan, a sheet). */
  visible?(): { view: View2; w: number; h: number } | null;
  /** The view set as given (its scale kept within the view's limits), one step of the zoom history. */
  setView?(v: View2): void;
}

export const useZoom = create<{ host: ZoomHost | null }>(() => ({ host: null }));
export const zoomHost = () => useZoom.getState().host;

/** The view in front lends its zoom to the commands and keys while its pane is active. */
export function useZoomHost(active: boolean, host: ZoomHost): void {
  const ref = useRef(host);
  ref.current = host;
  useEffect(() => {
    if (!active) return;
    const proxy: ZoomHost = {
      fitAll: () => ref.current.fitAll(), fitModel: ref.current.fitModel ? () => ref.current.fitModel?.() : undefined, fitSelection: () => ref.current.fitSelection(), zoomWindow: (a, b) => ref.current.zoomWindow(a, b), zoomArea: ref.current.zoomArea ? () => ref.current.zoomArea?.() : undefined,
      visible: ref.current.visible ? () => ref.current.visible?.() ?? null : undefined, setView: ref.current.setView ? (v) => ref.current.setView?.(v) : undefined,
      actual: () => ref.current.actual(), zoomBy: (f) => ref.current.zoomBy(f), previous: () => ref.current.previous(),
    };
    useZoom.setState({ host: proxy });
    return () => { if (useZoom.getState().host === proxy) useZoom.setState({ host: null }); };
  }, [active]);
}

// ─── Remembered views and the zoom history, per view key, for the session ──

const kept = new Map<string, unknown>();
export const recall = <T,>(key: string): T | undefined => kept.get(key) as T | undefined;
export const remember = (key: string, v: unknown): void => { kept.set(key, v); };

// ─── Lock view between plans (forum topic 561, decision 3869) ──

/** The last plan view seen that takes part in the lock: where the next plan opens (and where live Split View plans follow) when the switch is on. */
let lockSource: { key: string; view: { cx: number; cy: number; scale: number } } | null = null;
const lockListeners = new Set<(src: { key: string; view: { cx: number; cy: number; scale: number } }) => void>();

/** Subscribe to live plan-lock updates (used by Split View panes so panning/zooming one plan moves the other). */
export function subscribeLockSource(fn: (src: { key: string; view: { cx: number; cy: number; scale: number } }) => void): () => void {
  lockListeners.add(fn);
  return () => { lockListeners.delete(fn); };
}

/** A plan view's centre and zoom noted as the lock's source, unless this plan is opted out (it keeps its own). */
export function noteLockSource(key: string, view: { cx: number; cy: number; scale: number }, optOut: readonly string[]): void {
  if (optOut.includes(key)) return;
  if (lockSource && lockSource.key === key &&
      Math.abs(lockSource.view.cx - view.cx) < 1e-6 &&
      Math.abs(lockSource.view.cy - view.cy) < 1e-6 &&
      Math.abs(lockSource.view.scale - view.scale) < 1e-6) return;
  lockSource = { key, view: { ...view } };
  for (const fn of lockListeners) fn(lockSource);
}
/** Where a plan opens under the lock: the last plan's centre and screen scale, null when the switch is off, this plan is opted out, or there is no other plan yet. */
export function lockedView(on: boolean, key: string, optOut: readonly string[]): { cx: number; cy: number; scale: number } | null {
  if (!on || optOut.includes(key) || !lockSource || lockSource.key === key) return null;
  return { ...lockSource.view };
}
export const resetLockSource = (): void => { lockSource = null; lockListeners.clear(); };

const history = new Map<string, unknown[]>();
/** The view before a zoom, kept for ZP (ten deep). */
export function pushHistory(key: string, v: unknown): void {
  const h = history.get(key) ?? [];
  h.push(v);
  history.set(key, h.slice(-10));
}
export function popHistory<T>(key: string): T | undefined {
  return history.get(key)?.pop() as T | undefined;
}

/**
 * What a run of wheel events does, pan or zoom, decided once per run. A
 * mouse wheel zooms, as in every CAD program; so does a trackpad's pinch (the
 * browser reports it with Ctrl) and its two fingers moving up and down. Two
 * fingers moving sideways pan, and so does the wheel with Shift held. The
 * decision is taken on the run's first clear movement (2 px, the deltas
 * added up) and kept until the run pauses for `gap` ms: a Magic Mouse sends
 * both deltas at once, and deciding on each event made the view alternate
 * between zooming and panning. Null: too small to tell yet. (Telling a mouse
 * from a trackpad by whole-number deltas does not work: Chrome on macOS
 * reports a mouse wheel as 4.000244…, so the wheel used to pan instead of
 * zooming.)
 */
export function wheelGesture(gap = 250): (e: { deltaX: number; deltaY: number; deltaMode: number; ctrlKey: boolean; shiftKey: boolean }, now?: number) => 'pan' | 'zoom' | null {
  let last = -Infinity, mode: 'pan' | 'zoom' | null = null, ax = 0, ay = 0;
  return (e, now = performance.now()) => {
    if (now - last > gap) { mode = null; ax = ay = 0; }
    last = now;
    if (e.ctrlKey) return 'zoom';
    if (e.shiftKey) return 'pan';
    if (mode) return mode;
    ax += wheelPixels({ deltaY: e.deltaX, deltaMode: e.deltaMode }, 1000);
    ay += wheelPixels(e, 1000);
    if (Math.max(Math.abs(ax), Math.abs(ay)) < 2) return null;
    return (mode = ax !== 0 && Math.abs(ax) >= Math.abs(ay) ? 'pan' : 'zoom');
  };
}

/** A wheel's step in pixels, however the device reports it (pixels, lines or pages). */
export const wheelPixels = (e: { deltaY: number; deltaMode: number }, pageHeight: number) =>
  e.deltaMode === 1 ? e.deltaY * 16 : e.deltaMode === 2 ? e.deltaY * pageHeight : e.deltaY;

/**
 * The most one wheel event zooms without Ctrl, as the exponent: exp(0.2) is
 * 22%, about a notch. macOS accelerates a fast wheel to hundreds of pixels an
 * event, and a 3D mouse's push is emulated as a wheel with big steps: held to
 * a notch each, they zoom in several steps instead of one jump (report #50).
 */
export const WHEEL_STEP = 0.2;

/**
 * How much a wheel event zooms (the factor the view's scale is multiplied by),
 * in proportion to how far it turns, so a trackpad's many small events zoom
 * smoothly and a mouse's notch is one step, and no event more than WHEEL_STEP.
 * A pinch (Ctrl, as the browsers report it, Safari's gestures included:
 * pageGuards.ts) stands for a zoom by exp(−deltaY / 100), followed one to one
 * under the fingers; Ctrl with a mouse wheel (100 or 120 a notch) is held to
 * about a quarter a notch.
 */
export function wheelZoom(e: { deltaY: number; deltaMode: number; ctrlKey: boolean }, pageHeight: number): number {
  const px = wheelPixels(e, pageHeight);
  const k = e.ctrlKey ? Math.max(-0.25, Math.min(0.25, px * 0.01)) : Math.max(-WHEEL_STEP, Math.min(WHEEL_STEP, px * 0.0015));
  return Math.exp(-k);
}

/** The pixels at which three's orbit controls (0.95 to the hundredth of a pixel) zoom by WHEEL_STEP. */
const ORBIT_WHEEL_MAX = (WHEEL_STEP / -Math.log(0.95)) * 100;

/**
 * A wheel event held to WHEEL_STEP for three's orbit controls, which read it
 * next (a capturing listener on the canvas, added before them): its deltaY is
 * shadowed on the event when it says more. A pinch (Ctrl) is theirs to scale.
 */
export function clampWheel(e: WheelEvent): void {
  if (e.ctrlKey) return;
  const px = wheelPixels(e, (e.currentTarget as HTMLElement | null)?.clientHeight || 800);
  if (Math.abs(px) <= ORBIT_WHEEL_MAX) return;
  Object.defineProperty(e, 'deltaY', { value: Math.sign(px) * ORBIT_WHEEL_MAX, configurable: true });
  Object.defineProperty(e, 'deltaMode', { value: 0, configurable: true });
}

/** The view framing some bounds in a box of pixels. */
/**
 * The corners, in the model, of a plan's crop region when it is on (null otherwise): a cropped plan opens and fits framed on what it
 * shows, not on the whole model round it (filming, decision 1154: a plan from the section box's top opened on the whole site at 18 %,
 * its crop a small rectangle). The region is kept as the view shows it, turned by `turn` (radians, the view's orientation).
 */
export function cropCorners(crop: unknown, turn: number): { x: number; y: number }[] | null {
  const c = crop as { on?: unknown; min?: unknown; max?: unknown } | null | undefined;
  const pt = (v: unknown) => {
    const [x, y] = Array.isArray(v) ? v : v && typeof v === 'object' ? [(v as { x?: unknown }).x, (v as { y?: unknown }).y] : [];
    return typeof x === 'number' && typeof y === 'number' && Number.isFinite(x) && Number.isFinite(y) ? { x, y } : null;
  };
  const a = c?.on === true ? pt(c.min) : null, b = c?.on === true ? pt(c.max) : null;
  if (!a || !b || Math.abs(b.x - a.x) < 1e-6 || Math.abs(b.y - a.y) < 1e-6) return null;
  const cos = Math.cos(-turn), sin = Math.sin(-turn);
  const back = (x: number, y: number) => ({ x: x * cos - y * sin, y: x * sin + y * cos });
  return [back(a.x, a.y), back(b.x, a.y), back(b.x, b.y), back(a.x, b.y)];
}

export function framing(b: Bounds, size: { w: number; h: number }, pad = 0.85, min = 2, max = 4000): View2 {
  const w = Math.max(b[2] - b[0], 1e-3), h = Math.max(b[3] - b[1], 1e-3);
  const scale = Math.min(size.w / w, size.h / h) * pad;
  return { cx: (b[0] + b[2]) / 2, cy: (b[1] + b[3]) / 2, scale: Math.max(min, Math.min(scale, max)) };
}

/**
 * The frame of the model's main body (decision 446): the boxes whose middles lie near the bulk of them, leaving out
 * what stands far away (a survey point 2 km off, a text an imported DXF left at its origin, a stray line), so the
 * building fills the view instead of a dot. Near: within `k` times the median distance of the middles from their
 * median, and never less than `floor` metres; a plan whose boxes all lie near keeps them all. `left` counts the boxes
 * left out, for the view to say so (ZE still frames everything).
 */
export function coreBounds(boxes: readonly Bounds[], o: { k?: number; floor?: number } = {}): { bounds: Bounds; left: number } | null {
  if (!boxes.length) return null;
  const k = o.k ?? 8, floor = o.floor ?? 60;
  const median = (v: number[]) => { const a = [...v].sort((x, y) => x - y); const m = a.length >> 1; return a.length % 2 ? a[m] : (a[m - 1] + a[m]) / 2; };
  const mids = boxes.map((b) => ({ x: (b[0] + b[2]) / 2, y: (b[1] + b[3]) / 2 }));
  const c = { x: median(mids.map((m) => m.x)), y: median(mids.map((m) => m.y)) };
  const d = mids.map((m) => Math.hypot(m.x - c.x, m.y - c.y));
  const reach = Math.max(floor, k * median(d));
  let bounds: Bounds | null = null, left = 0;
  boxes.forEach((b, i) => {
    if (d[i] > reach) { left++; return; }
    bounds = bounds ? [Math.min(bounds[0], b[0]), Math.min(bounds[1], b[1]), Math.max(bounds[2], b[2]), Math.max(bounds[3], b[3])] : [...b] as Bounds;
  });
  return bounds ? { bounds, left } : null;
}

export const boundsOf = (pts: Iterable<Vec2>): Bounds | null => {
  let b: Bounds | null = null;
  for (const p of pts) b = b ? [Math.min(b[0], p.x), Math.min(b[1], p.y), Math.max(b[2], p.x), Math.max(b[3], p.y)] : [p.x, p.y, p.x, p.y];
  return b;
};

/** A middle button pressed twice quickly: fit everything (as in CAD). */
export function middleDouble(): (e: { button: number }) => boolean {
  let last = -Infinity;
  return (e) => {
    if (e.button !== 1) return false;
    const now = performance.now();
    const twice = now - last < 350;
    last = twice ? -Infinity : now;
    return twice;
  };
}

// ─── Commands ──────────────────────────────────────────────────────────────

function withHost(f: (h: ZoomHost) => void): null {
  const h = zoomHost();
  if (!h) cadLog('Open a plan, section, elevation or sheet to zoom.');
  else f(h);
  return null;
}

/**
 * What ZOOM Scale takes: `2` is twice the whole drawing, `2X` twice the view as it is now (`relative`), as in CAD; a comma may be the
 * decimal mark. Null when it is no number above 0.
 */
export function parseZoomScale(text: string): { factor: number; relative: boolean } | null {
  const m = /^\s*(\d+(?:[.,]\d+)?|[.,]\d+)\s*(x)?\s*$/i.exec(text);
  if (!m) return null;
  const factor = Number(m[1].replace(',', '.'));
  return factor > 0 && Number.isFinite(factor) ? { factor, relative: !!m[2] } : null;
}

/** The view that shows exactly `b` in `w` × `h` pixels (Left, Right, Dynamic). */
export const viewOfBox = (b: Bounds, w: number, h: number): View2 => ({ cx: (b[0] + b[2]) / 2, cy: (b[1] + b[3]) / 2, scale: Math.min(w / Math.max(b[2] - b[0], 1e-9), h / Math.max(b[3] - b[1], 1e-9)) });

/** The box of the view's shape, `height` high with its lower-left (`side` left) or lower-right (right) corner at `a`; `aspect` is width over height. */
export function boxFromCorner(a: Vec2, height: number, aspect: number, side: 'left' | 'right'): Bounds {
  const w = height * aspect;
  return side === 'left' ? [a.x, a.y, a.x + w, a.y + height] : [a.x - w, a.y, a.x, a.y + height];
}

/** Dynamic's box: centred on `c`, the view's shape, as big as the pointer `p` makes it (its distance across or up, whichever asks more). */
export function dynamicBox(c: Vec2, p: Vec2, aspect: number): Bounds {
  const hw = Math.max(Math.abs(p.x - c.x), Math.abs(p.y - c.y) * aspect, 1e-9), hh = hw / aspect;
  return [c.x - hw, c.y - hh, c.x + hw, c.y + hh];
}

const boxShape = (b: Bounds): Shape => ({ type: 'polyline', pts: [{ x: b[0], y: b[1] }, { x: b[2], y: b[1] }, { x: b[2], y: b[3] }, { x: b[0], y: b[3] }], closed: true });

/** What the host's view is, or why it cannot say (logged). */
function placing(): { host: ZoomHost; vis: { view: View2; w: number; h: number }; aspect: number } | null {
  const host = zoomHost();
  if (!host) { cadLog('Open a plan, section, elevation or sheet to zoom.'); return null; }
  const vis = host.visible?.() ?? null;
  if (!host.setView || !vis || !(vis.w > 0) || !(vis.h > 0)) { cadLog('This view cannot be zoomed that way (a turned plan or a sheet).'); return null; }
  return { host, vis, aspect: vis.w / vis.h };
}

/** ZOOM Left or Right: the view's lower corner, then its height (a point or a value; Enter keeps the height it has). */
function zoomCorner(side: 'left' | 'right'): Step | null {
  const p = placing();
  if (!p) return null;
  const { vis, aspect } = p;
  const now = vis.h / vis.view.scale;
  const put = (a: Vec2, height: number): null => { withHost((h) => h.setView?.(viewOfBox(boxFromCorner(a, height, aspect, side), vis.w, vis.h))); return null; };
  return {
    prompt: side === 'left' ? 'Lower-left corner of the new view' : 'Lower-right corner of the new view', want: 'point',
    point: (a) => ({
      prompt: tp('Height of the new view (a point or a value; Enter keeps {0})', String(Math.round(now * 1000) / 1000)), want: 'point', base: a, lengthIsValue: true,
      preview: (c) => [boxShape(boxFromCorner(a, Math.max(Math.abs(c.y - a.y), 1e-6), aspect, side))],
      point: (c) => (Math.abs(c.y - a.y) > 1e-9 ? put(a, Math.abs(c.y - a.y)) : null),
      value: (v) => (v > 0 ? put(a, v) : null),
      enter: () => put(a, now),
    }),
  };
}

/** ZOOM Dynamic: the view box's centre (shown at the view's size), then its size; Enter keeps the size. */
function zoomDynamic(): Step | null {
  const p = placing();
  if (!p) return null;
  const { vis, aspect } = p;
  const hw = vis.w / vis.view.scale / 2, hh = vis.h / vis.view.scale / 2;
  const put = (b: Bounds): null => { withHost((h) => h.setView?.(viewOfBox(b, vis.w, vis.h))); return null; };
  return {
    prompt: 'Centre of the view box', want: 'point',
    preview: (c) => [boxShape([c.x - hw, c.y - hh, c.x + hw, c.y + hh])],
    point: (c) => ({
      prompt: 'Size of the view box (a point; Enter keeps its size)', want: 'point', base: c,
      preview: (q) => [boxShape(dynamicBox(c, q, aspect))],
      point: (q) => (Math.hypot(q.x - c.x, q.y - c.y) > 1e-9 ? put(dynamicBox(c, q, aspect)) : null),
      enter: () => put([c.x - hw, c.y - hh, c.x + hw, c.y + hh]),
    }),
  };
}

/** ZOOM Scale: a factor, `2` of the whole drawing or `2X` of the view as it is. */
function zoomScale(): Step {
  const apply = (text: string): Step | null => {
    const f = parseZoomScale(text);
    if (!f) { cadLog('The scale factor is a number above 0, as 2 or 0.5X.'); return zoomScale(); }
    return withHost((h) => { if (!f.relative) h.fitAll(); h.zoomBy(f.factor); });
  };
  return { prompt: 'Scale factor (2 is twice the whole drawing, 2X twice the view as it is)', want: 'text', text: apply, enter: () => null };
}

/** ZOOM Entity: the view takes the one thing picked, in the plan or the drawing. */
function zoomEntity(): Step {
  const to = (shapes: Shape[]): Step | null => {
    if (!shapes.length) { cadLog('Nothing to zoom to there.'); return zoomEntity(); }
    const bs = shapes.map(shapeBounds);
    const a = { x: Math.min(...bs.map((b) => b.min.x)), y: Math.min(...bs.map((b) => b.min.y)) }, b = { x: Math.max(...bs.map((q) => q.max.x)), y: Math.max(...bs.map((q) => q.max.y)) };
    // A point-like entity (a text, a column's dot) gets a little room to be seen in.
    const pad = Math.max(b.x - a.x, b.y - a.y) < 1e-6 ? 0.5 : 0;
    return withHost((h) => h.zoomWindow({ x: a.x - pad, y: a.y - pad }, { x: b.x + pad, y: b.y + pad }));
  };
  return {
    prompt: 'Entity to zoom to', want: 'pick', pickInViews: true,
    pick: (hit) => to([hit.shape]),
    pickElement: (id) => to(shapesOf([id])),
  };
}

function zoomWindow(): Step | null {
  // In 3D the box is drawn over the screen (zoomArea.ts), the same ZOOM and ZW: the window's keywords have their own commands there (ZE, ZS, ZP).
  const host = zoomHost();
  if (host?.zoomArea) { host.zoomArea(); return null; }
  return {
    prompt: 'Zoom: first corner [All/Extents/Selection/Previous/Actual size/Scale/Left/Right/Dynamic/Entity]', want: 'point',
    keywords: {
      ALL: () => withHost((h) => h.fitAll()),
      E: () => withHost((h) => h.fitAll()),
      S: () => withHost((h) => { if (!h.fitSelection()) cadLog('Nothing is selected in this view.'); }),
      P: () => withHost((h) => { if (!h.previous()) cadLog('No zoom before this one.'); }),
      A: () => withHost((h) => h.actual()),
      SC: zoomScale, SCALE: zoomScale,
      L: () => zoomCorner('left'), LEFT: () => zoomCorner('left'),
      R: () => zoomCorner('right'), RIGHT: () => zoomCorner('right'),
      D: zoomDynamic, DYNAMIC: zoomDynamic,
      EN: zoomEntity, ENTITY: zoomEntity,
    },
    point: (a) => ({
      prompt: 'Other corner', want: 'point', base: a,
      preview: (c) => [{ type: 'polyline', pts: [a, { x: c.x, y: a.y }, c, { x: a.x, y: c.y }], closed: true }],
      point: (b) => withHost((h) => h.zoomWindow(a, b)),
    }),
  };
}

registerCommand({ names: ['ZOOM', 'Z', 'ZW'], label: 'Zoom window', start: zoomWindow });
registerCommand({ names: ['ZE', 'ZOOMEXTENTS', 'ZOOMALL'], label: 'Zoom everything', start: () => withHost((h) => h.fitAll()) });
registerCommand({ names: ['ZS', 'ZOOMSELECTION'], label: 'Zoom to the selection', start: () => withHost((h) => { if (!h.fitSelection()) cadLog('Nothing is selected in this view.'); }) });
registerCommand({ names: ['ZP', 'ZOOMPREVIOUS'], label: 'Zoom before', start: () => withHost((h) => { if (!h.previous()) cadLog('No zoom before this one.'); }) });
registerCommand({ names: ['ZA', 'ZOOMACTUAL', 'ZOOMPAPER'], label: 'Paper size', start: () => withHost((h) => h.actual()) });
registerCommand({ names: ['ZI', 'ZOOMIN'], label: 'Zoom in', start: () => withHost((h) => h.zoomBy(1.25)) });
registerCommand({ names: ['ZO', 'ZOOMOUT'], label: 'Zoom out', start: () => withHost((h) => h.zoomBy(0.8)) });
