/**
 * Linked DXFs in the plan (File → Link DXF…, forum topic 434, decisions 2400–2405). The engine reads the file once into
 * square tiles (DxfXrefs.cs); the plan asks only for the tiles it shows, at the detail its zoom needs (a coarser copy for
 * the screen is the first, longest, of a tile's segments), keeps them here, draws them on a canvas under its drawing, and
 * snaps to the segments near the cursor. None of it is in the plan's drawing, so an edit never sends it again.
 */

import { create } from 'zustand';
import { query } from '../engine/session';
import type { Vec2 } from '../platform/module';
import type { Shape } from './cad/shapes';
import { floatsOf } from './underlays3d';

/** The finest detail: every segment (DxfXrefs.MaxLod). */
export const MAX_LOD = 16;

/** A tile's segments are those at least this long at a detail level (DxfXrefs.Threshold). */
export const threshold = (cell: number, lod: number): number => (lod >= MAX_LOD ? 0 : cell * 2 ** -(lod + 4));

/** The detail a zoom needs (px per metre): its threshold under a pixel (DxfXrefs.Lod). */
export function lodFor(cell: number, pxPerMetre: number): number {
  if (!(pxPerMetre > 0) || !(cell > 0)) return MAX_LOD;
  return Math.min(MAX_LOD, Math.max(0, Math.ceil(Math.log2(cell * pxPerMetre)) - 4));
}

export interface XrefLayer { name: string; color: string; count: number }
export interface XrefTileBox { k: string; b: [number, number, number, number]; n: number }

/** A linked DXF's row from the engine (drafting.xrefs): its settings, its state, its index. */
export interface XrefIndex {
  id: string; name: string; storeyId: string; visible: boolean; halftone: boolean; print: boolean; layersOff: string[];
  path?: string | null; resolved?: string | null; state: 'ready' | 'missing'; error?: string;
  version?: string; cell?: number; origin?: [number, number]; bounds?: [number, number, number, number] | null;
  layers?: XrefLayer[]; colors?: string[]; tiles?: XrefTileBox[];
  segments?: number; texts?: number; fills?: number; entities?: number; skipped?: Record<string, number>; units?: string; unitsGuessed?: boolean;
}

/** A tile decoded: its runs' segments in the plan (absolute, metres), its texts and fills. */
export interface XrefTile {
  k: string; lod: number;
  runs: { l: number; c: number; s: Float64Array }[];
  texts: { l: number; c: number; x: number; y: number; h: number; a: number; t: string }[];
  fills: { l: number; c: number; loops: Float64Array[] }[];
}

interface TileJson {
  k: string; lod: number; o: [number, number];
  runs: { l: number; c: number; s: string }[];
  texts: [number, number, number, number, number, number, string][];
  fills: { l: number; c: number; n: number[]; s: string }[];
}

/** A tile as the engine sends it, made absolute (float32 offsets from its corner into float64 metres). */
export function decodeTile(t: TileJson): XrefTile {
  const [ox, oy] = t.o;
  const abs = (f: Float32Array) => { const o = new Float64Array(f.length); for (let i = 0; i < f.length; i += 2) { o[i] = f[i] + ox; o[i + 1] = f[i + 1] + oy; } return o; };
  return {
    k: t.k, lod: t.lod,
    runs: t.runs.map((r) => ({ l: r.l, c: r.c, s: abs(floatsOf(r.s)) })),
    texts: t.texts.map(([l, c, x, y, h, a, s]) => ({ l, c, x: x + ox, y: y + oy, h, a, t: s })),
    fills: t.fills.map((f) => {
      const all = abs(floatsOf(f.s));
      const loops: Float64Array[] = [];
      let at = 0;
      for (const n of f.n) { loops.push(all.slice(at * 2, (at + n) * 2)); at += n; }
      return { l: f.l, c: f.c, loops };
    }),
  };
}

/** The plan's box in its own coordinates (a turned plan's screen box, its corners taken). */
export type Box = [number, number, number, number];

/** The tiles a box meets. */
export function tilesIn(tiles: readonly XrefTileBox[], box: Box): XrefTileBox[] {
  return tiles.filter((t) => t.b[2] >= box[0] && t.b[0] <= box[2] && t.b[3] >= box[1] && t.b[1] <= box[3]);
}

// ─── The store: indexes by level, tiles by link and version ─────────────────

interface XrefState {
  /** The links of a level as the engine last said (index included). */
  byStorey: Record<string, XrefIndex[]>;
  /** Bumped when tiles come, for the views to draw again. */
  tick: number;
}

export const useXrefs = create<XrefState>(() => ({ byStorey: {}, tick: 0 }));

/** Tiles by `${id}|${version}|${k}`: the finest detail had so far. */
const tiles = new Map<string, XrefTile>();
const pending = new Set<string>();
/** The most tiles kept (oldest dropped): a big drawing at full detail is many megabytes. */
const KEPT = 6000;

const tileKey = (x: XrefIndex, k: string) => `${x.id}|${x.version}|${k}`;

/** The tile when it was had at this detail or finer, else what was had (coarser), else nothing. */
export function tileOf(x: XrefIndex, k: string): XrefTile | undefined { return tiles.get(tileKey(x, k)); }

/** The level's links asked again (a link changed, the window came back to the front: its file may have changed). */
export async function refreshXrefs(storeyId: string): Promise<void> {
  const rows = await query<XrefIndex[]>('drafting.xrefs', { storeyId });
  if (!rows) return;
  useXrefs.setState((s) => ({ byStorey: { ...s.byStorey, [storeyId]: rows } }));
}

/**
 * The tiles a view needs that are missing or coarser than its zoom asks, asked for (a few dozen a call), at the detail
 * the zoom needs: kept here, and the views told.
 */
export async function fetchTiles(x: XrefIndex, box: Box, pxPerMetre: number): Promise<void> {
  if (x.state !== 'ready' || !x.tiles || !x.cell || !x.version) return;
  const lod = lodFor(x.cell, pxPerMetre);
  const want = tilesIn(x.tiles, box).filter((t) => { const have = tiles.get(tileKey(x, t.k)); return (!have || have.lod < lod) && !pending.has(`${tileKey(x, t.k)}@${lod}`); });
  for (let i = 0; i < want.length; i += 48) {
    const part = want.slice(i, i + 48);
    for (const t of part) pending.add(`${tileKey(x, t.k)}@${lod}`);
    try {
      const r = await query<{ version: string; stale?: boolean; tiles: TileJson[] }>('drafting.xrefTiles', { id: x.id, version: x.version, lod, tiles: part.map((t) => t.k) });
      if (!r) continue;
      if (r.stale) { void refreshXrefs(x.storeyId); return; }
      for (const t of r.tiles) {
        const key = tileKey(x, t.k);
        const have = tiles.get(key);
        if (have && have.lod >= t.lod) continue;
        tiles.delete(key);
        tiles.set(key, decodeTile(t));
      }
      while (tiles.size > KEPT) { const first = tiles.keys().next().value; if (first === undefined) break; tiles.delete(first); }
      useXrefs.setState((s) => ({ tick: s.tick + 1 }));
    } finally {
      for (const t of part) pending.delete(`${tileKey(x, t.k)}@${lod}`);
    }
  }
}

/** Everything kept dropped (tests). */
export function clearXrefTiles(): void { tiles.clear(); pending.clear(); }

/** A tile put in by hand (tests). */
export function putXrefTile(x: XrefIndex, t: XrefTile): void { tiles.set(tileKey(x, t.k), t); }

// ─── Drawing ─────────────────────────────────────────────────────────────────

/** The plan's map to the screen: x' = a x + c y + e, y' = b x + d y + f (a canvas transform, the plan's turn in it). */
export interface ScreenMap { a: number; b: number; c: number; d: number; e: number; f: number }

/** A CAD drawing's white is dark on a light plan, its black light on a dark one, as CAD shows them (underlays3d.themed). */
export function inkOf(css: string, onDark: boolean): string {
  const m = /^#([0-9a-f]{6})$/i.exec(css.trim());
  if (!m) return css;
  const r = parseInt(m[1].slice(0, 2), 16), g = parseInt(m[1].slice(2, 4), 16), b = parseInt(m[1].slice(4, 6), 16);
  const lum = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255;
  if (onDark ? lum < 0.12 : lum > 0.9) return onDark ? '#d4d4d4' : '#272727';
  return css;
}

/** What is drawn, counted (tests and the status line). */
export interface Drawn { segments: number; texts: number; fills: number; tiles: number }

/**
 * The links' tiles on a 2D canvas, the box shown only: each run in one stroke, its segments shorter than half a pixel
 * left out (the screen's coarser copy), fills under the lines, texts over them when at least 3 px high; the layers off
 * and the hidden links left out, a halftone link grey. The canvas is in CSS pixels times `dpr`.
 */
export function drawXrefs(ctx: CanvasRenderingContext2D, links: readonly XrefIndex[], box: Box, map: ScreenMap, pxPerMetre: number, onDark: boolean, opacity = 1): Drawn {
  const drawn: Drawn = { segments: 0, texts: 0, fills: 0, tiles: 0 };
  const { a, b, c, d, e, f } = map;
  const min = 0.5 / pxPerMetre;
  const min2 = min * min;
  ctx.save();
  ctx.globalAlpha = opacity;
  ctx.lineWidth = 1;
  for (const x of links) {
    if (!x.visible || x.state !== 'ready' || !x.tiles || !x.layers || !x.colors) continue;
    const off = new Set(x.layersOff.map((n) => n.toLowerCase()));
    const on = x.layers.map((l) => !off.has(l.name.toLowerCase()));
    const color = (i: number) => (x.halftone ? (onDark ? '#6b7280' : '#9ca3af') : inkOf(x.colors![i] ?? '#808080', onDark));
    const shown = tilesIn(x.tiles, box).map((t) => tileOf(x, t.k)).filter((t): t is XrefTile => !!t);
    drawn.tiles += shown.length;
    for (const t of shown) for (const fl of t.fills) {
      if (!on[fl.l]) continue;
      ctx.beginPath();
      for (const loop of fl.loops) for (let i = 0; i + 1 < loop.length; i += 2) {
        const X = a * loop[i] + c * loop[i + 1] + e, Y = b * loop[i] + d * loop[i + 1] + f;
        if (i === 0) ctx.moveTo(X, Y); else ctx.lineTo(X, Y);
      }
      ctx.globalAlpha = opacity * 0.35;
      ctx.fillStyle = color(fl.c);
      ctx.fill('evenodd');
      ctx.globalAlpha = opacity;
      drawn.fills++;
    }
    // One stroke a colour over every tile shown.
    const byColor = new Map<number, Float64Array[]>();
    for (const t of shown) for (const r of t.runs) { if (!on[r.l]) continue; const l = byColor.get(r.c); if (l) l.push(r.s); else byColor.set(r.c, [r.s]); }
    for (const [ci, list] of byColor) {
      ctx.beginPath();
      for (const s of list) for (let i = 0; i + 3 < s.length; i += 4) {
        const x0 = s[i], y0 = s[i + 1], x1 = s[i + 2], y1 = s[i + 3];
        const dx = x1 - x0, dy = y1 - y0;
        // Longest first: past the first under half a pixel, the rest of the run is too.
        if (dx * dx + dy * dy < min2) break;
        if ((x0 < box[0] && x1 < box[0]) || (x0 > box[2] && x1 > box[2]) || (y0 < box[1] && y1 < box[1]) || (y0 > box[3] && y1 > box[3])) continue;
        ctx.moveTo(a * x0 + c * y0 + e, b * x0 + d * y0 + f);
        ctx.lineTo(a * x1 + c * y1 + e, b * x1 + d * y1 + f);
        drawn.segments++;
      }
      ctx.strokeStyle = color(ci);
      ctx.stroke();
    }
    // Texts, when they can be read.
    const scale = Math.hypot(a, b);
    for (const t of shown) for (const tx of t.texts) {
      if (!on[tx.l]) continue;
      const px = tx.h * scale;
      if (px < 3) continue;
      if (tx.x < box[0] - 50 * tx.h || tx.x > box[2] || tx.y < box[1] - 2 * tx.h || tx.y > box[3]) continue;
      ctx.save();
      ctx.setTransform(a, b, c, d, a * tx.x + c * tx.y + e, b * tx.x + d * tx.y + f);
      ctx.rotate((tx.a * Math.PI) / 180);
      ctx.scale(1, -1);
      ctx.font = `${tx.h}px sans-serif`;
      ctx.fillStyle = color(tx.c);
      ctx.fillText(tx.t, 0, 0);
      ctx.restore();
      drawn.texts++;
    }
  }
  ctx.restore();
  return drawn;
}

// ─── Snapping ────────────────────────────────────────────────────────────────

/**
 * The linked lines near a point (within `tol`), as line shapes the object snaps take: from the tiles the plan was sent
 * (so what is snapped to is what is shown), at most `max`.
 */
export function xrefShapesNear(links: readonly XrefIndex[], p: Vec2, tol: number, max = 400): Shape[] {
  const out: Shape[] = [];
  const box: Box = [p.x - tol, p.y - tol, p.x + tol, p.y + tol];
  for (const x of links) {
    if (!x.visible || x.state !== 'ready' || !x.tiles || !x.layers) continue;
    const off = new Set(x.layersOff.map((n) => n.toLowerCase()));
    const on = x.layers.map((l) => !off.has(l.name.toLowerCase()));
    for (const tb of tilesIn(x.tiles, box)) {
      const t = tileOf(x, tb.k);
      if (!t) continue;
      for (const r of t.runs) {
        if (!on[r.l]) continue;
        const s = r.s;
        for (let i = 0; i + 3 < s.length; i += 4) {
          const x0 = s[i], y0 = s[i + 1], x1 = s[i + 2], y1 = s[i + 3];
          if (Math.max(x0, x1) < box[0] || Math.min(x0, x1) > box[2] || Math.max(y0, y1) < box[1] || Math.min(y0, y1) > box[3]) continue;
          // Its distance to the point: the segment within reach.
          const dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy;
          const u = l2 > 0 ? Math.max(0, Math.min(1, ((p.x - x0) * dx + (p.y - y0) * dy) / l2)) : 0;
          if (Math.hypot(x0 + dx * u - p.x, y0 + dy * u - p.y) > tol) continue;
          out.push({ type: 'line', a: { x: x0, y: y0 }, b: { x: x1, y: y1 } });
          if (out.length >= max) return out;
        }
      }
    }
  }
  return out;
}

/**
 * The linked DXF whose line is nearest a point, within `tol` (in-app report #274: a linked DXF is picked as one object, its
 * placement and layers then in Properties): from the tiles the plan was sent, the visible links and their layers on only.
 */
export function xrefAt(links: readonly XrefIndex[], p: Vec2, tol: number): string | null {
  let best: string | null = null;
  let bestD = tol;
  const box: Box = [p.x - tol, p.y - tol, p.x + tol, p.y + tol];
  for (const x of links) {
    if (!x.visible || x.state !== 'ready' || !x.tiles || !x.layers) continue;
    const off = new Set(x.layersOff.map((n) => n.toLowerCase()));
    const on = x.layers.map((l) => !off.has(l.name.toLowerCase()));
    for (const tb of tilesIn(x.tiles, box)) {
      const t = tileOf(x, tb.k);
      if (!t) continue;
      for (const r of t.runs) {
        if (!on[r.l]) continue;
        const s = r.s;
        for (let i = 0; i + 3 < s.length; i += 4) {
          const x0 = s[i], y0 = s[i + 1], x1 = s[i + 2], y1 = s[i + 3];
          if (Math.max(x0, x1) < box[0] || Math.min(x0, x1) > box[2] || Math.max(y0, y1) < box[1] || Math.min(y0, y1) > box[3]) continue;
          const dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy;
          const u = l2 > 0 ? Math.max(0, Math.min(1, ((p.x - x0) * dx + (p.y - y0) * dy) / l2)) : 0;
          const d = Math.hypot(x0 + dx * u - p.x, y0 + dy * u - p.y);
          if (d <= bestD) { bestD = d; best = x.id; }
        }
      }
    }
  }
  return best;
}

/** The links' extent (for Zoom all), null when none is read. */
export function xrefBounds(links: readonly XrefIndex[]): Box | null {
  let o: Box | null = null;
  for (const x of links) {
    if (!x.visible || !x.bounds) continue;
    const b = x.bounds;
    o = o ? [Math.min(o[0], b[0]), Math.min(o[1], b[1]), Math.max(o[2], b[2]), Math.max(o[3], b[3])] : [b[0], b[1], b[2], b[3]];
  }
  return o;
}

/** A number of read-only CAD objects said short: 230,104 → „230k”. */
export const countText = (n: number): string => (n >= 10000 ? `${Math.round(n / 1000)}k` : String(n));

/** Fetching kept to one at a time per link and view box (a pan makes many requests otherwise). */
export function debounce<T extends unknown[]>(fn: (...a: T) => void, ms: number): (...a: T) => void {
  let timer: ReturnType<typeof setTimeout> | null = null;
  return (...a: T) => { if (timer) clearTimeout(timer); timer = setTimeout(() => { timer = null; fn(...a); }, ms); };
}
