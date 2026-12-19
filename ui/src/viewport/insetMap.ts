/**
 * Inset views (decision 576): how the host view of an inset maps to its source. The engine draws each inset's source
 * at its point (`at`), its middle (`centre`) there, by `factor` host metres per source metre; what the source has of its
 * own (a bar, a drafted line, a dimension) comes through as its own mark with the mapping it came by (`via`). So:
 *
 * - what a tool draws over an inset goes on the source view, in its own coordinates (`insetUnder`);
 * - an element seen through an inset shows its grips where the inset shows it, and a drag moves it on its source
 *   (`throughInset`), whatever module made the grips; a module that maps its grips itself (rebar's bars) gives them
 *   the host's view, and they are left as they are.
 */

import type { Grip, MarkDto, Vec2 } from '../platform/module';
import type { Shape } from './cad/shapes';
import { toolFrameAt, type ViewFrame } from './viewFrame';

/** The tools that place an inset: clicked over one, they stay on the host (the others draw on the inset's source). */
export const PLACES_INSETS: ReadonlySet<string> = new Set(['view.inset', 'rebar.inset']);

/**
 * Whether a plan's tool draws on an inset's source when clicked over the inset: the annotations' and rebar's (a dimension, a
 * text, a bar); the model's (a wall, a slab) stay on the plan. In a section or an elevation every tool does, as rebar's always have.
 */
export const drawsThroughInsets = (toolId: string): boolean => !PLACES_INSETS.has(toolId) && /^(drafting|rebar|annotate)\./.test(toolId);

/** How a mark seen through an inset view maps between its source's coordinates and the host's. */
export interface Via { inset: string; host: string; source: string; at: number[]; centre: number[]; factor: number }

/** The mapping a mark came by, when it is seen through an inset. */
export function viaOf(mark?: MarkDto): Via | null {
  const v = (mark?.data as { via?: Via } | undefined)?.via;
  return v && v.host && v.source && Array.isArray(v.at) && Array.isArray(v.centre) && typeof v.factor === 'number' && v.factor > 0 ? v : null;
}

/** Source → host and host → source points of a mapping. */
export function mapper(via: Pick<Via, 'at' | 'centre' | 'factor'>): { show: (p: Vec2) => Vec2; back: (p: Vec2) => Vec2 } {
  const { at, centre, factor } = via;
  return {
    show: (p) => ({ x: at[0] + (p.x - centre[0]) * factor, y: at[1] + (p.y - centre[1]) * factor }),
    back: (p) => ({ x: centre[0] + (p.x - at[0]) / factor, y: centre[1] + (p.y - at[1]) / factor }),
  };
}

export type InsetClip = { from: number; to: number | null };
export interface InsetFrame { origin: number[]; right: number[]; up: number[]; dir?: number[]; depth?: number; clip?: InsetClip | null }
export interface InsetFramePiece extends InsetFrame { dir: number[]; x0: number; x1: number; clip?: InsetClip | null }

/** An inset under the points, with its source and the host → source mapping, and the source view's own context (kind, storey, plane and depth bounds). */
export interface InsetHit {
  inset: string; source: string; map: (p: Vec2) => Vec2;
  kind: string; storeyId: string | null; depth?: number;
  frame?: InsetFrame; clip?: InsetClip; frames?: InsetFramePiece[];
}

/** A clip as the engine writes it: from a near cut to a far limit, or an open far end (null). */
function clipOf(raw: unknown): InsetClip | undefined {
  const c = raw as { from?: unknown; to?: unknown } | null | undefined;
  if (!c || typeof c.from !== 'number' || (c.to !== null && typeof c.to !== 'number')) return undefined;
  return { from: c.from, to: c.to as number | null };
}

function frameOf(raw: unknown): InsetFrame | undefined {
  if (!raw || typeof raw !== 'object') return undefined;
  const f = raw as Partial<InsetFrame>;
  if (!Array.isArray(f.origin) || !Array.isArray(f.right) || !Array.isArray(f.up)) return undefined;
  const clip = clipOf(f.clip);
  return {
    origin: f.origin, right: f.right, up: f.up,
    ...(Array.isArray(f.dir) ? { dir: f.dir } : {}),
    ...(typeof f.depth === 'number' ? { depth: f.depth } : {}),
    ...(clip ? { clip } : {}),
  };
}

/** The frame at a point of an inset's source view (a section's or elevation's, or a developed section's piece), or null for a plan source or an unmapped view. */
export function insetFrameOf(hit: InsetHit, at: Vec2 | null): ViewFrame | null {
  if (hit.kind === 'plan') return null;
  const f = hit.frame;
  const frame = f?.dir
    ? { origin: f.origin, right: f.right, up: f.up, dir: f.dir, ...(f.clip ? { clip: f.clip } : {}) }
    : undefined;
  if (!frame && !hit.frames?.length) return null;
  return toolFrameAt({ kind: hit.kind, frame, frames: hit.frames, clip: hit.clip, depth: hit.depth ?? f?.depth }, at);
}

export function insetUnder(marks: MarkDto[] | undefined, points: Vec2[]): InsetHit | null {
  for (const m of marks ?? []) {
    const d = m.data as {
      source?: string; at?: number[]; centre?: number[]; factor?: number; bounds?: number[];
      kind?: string; storeyId?: string | null; depth?: number; frame?: unknown; clip?: unknown;
      frames?: InsetFramePiece[];
    } | undefined;
    if (!d?.source || !d.bounds || !d.at || !d.centre || !d.factor) continue;
    const [x0, y0, x1, y1] = d.bounds;
    if (points.length > 0 && points.every((p) => p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1)) {
      const { back } = mapper({ at: d.at, centre: d.centre, factor: d.factor });
      const clip = clipOf(d.clip);
      return {
        inset: m.id, source: d.source, map: back,
        kind: typeof d.kind === 'string' ? d.kind : 'plan',
        storeyId: typeof d.storeyId === 'string' ? d.storeyId : null,
        ...(typeof d.depth === 'number' ? { depth: d.depth } : {}),
        ...(frameOf(d.frame) ? { frame: frameOf(d.frame) } : {}),
        ...(clip ? { clip } : {}),
        ...(Array.isArray(d.frames) && d.frames.length ? { frames: d.frames } : {}),
      };
    }
  }
  return null;
}

/**
 * A grip made for the source view, shown in the host through an inset: at the point the inset shows, its drag taken back
 * to the source's coordinates; a grip already on the host (its module mapped it) is kept, one on any other view (or on
 * every view: a wall's in plan) dropped.
 */
export function throughInset(g: Grip, via: Via): Grip | null {
  if (g.view !== via.source) return g.view === via.host ? g : null;
  const { show, back } = mapper(via);
  return {
    ...g,
    at: show(g.at),
    view: via.host,
    step: g.step ? (to) => g.step!(back(to)) : undefined,
    move: g.move ? (to) => g.move!(back(to)) : undefined,
    insertAt: g.insertAt ? (to) => g.insertAt!(back(to)) : undefined,
    constrain: g.constrain ? (to, free) => show(g.constrain!(back(to), free)) : undefined,
    // A constrained sketch's live drag is the source view's own: through an inset, a plain drag.
    sketch: undefined,
  };
}

/** A drafted shape taken through a mapping (host → source): its points mapped, its radius by the mapping's scale. */
export function mapShape(s: Shape, map: (p: Vec2) => Vec2): Shape {
  const o = map({ x: 0, y: 0 }), u = map({ x: 1, y: 0 });
  const k = Math.hypot(u.x - o.x, u.y - o.y);
  switch (s.type) {
    case 'line': return { type: 'line', a: map(s.a), b: map(s.b) };
    case 'polyline': case 'spline': return { ...s, pts: s.pts.map(map) };
    case 'circle': return { type: 'circle', c: map(s.c), r: s.r * k };
    case 'arc': return { type: 'arc', c: map(s.c), r: s.r * k, start: s.start, end: s.end };
    case 'ellipse': { const mm = map({ x: s.c.x + s.m.x, y: s.c.y + s.m.y }), c = map(s.c); return { ...s, c, m: { x: mm.x - c.x, y: mm.y - c.y } }; }
  }
}
