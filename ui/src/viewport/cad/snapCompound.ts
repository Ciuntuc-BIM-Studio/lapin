/**
 * The rest of AutoCAD's Ctrl + right click menu (forum topics 154 and 538): the entries that take more than one point.
 * Temporary track point (the point is held for the guides, nothing is placed), From (a base point, then the offset typed or
 * clicked from it), Mid between 2 points (two points, the point placed is their middle) and the point filters .X and .Y (one
 * coordinate from a point, the other from the next). `Compound` is the state in the CAD store (`snapCompound`); the views pass
 * every click through `takeCompound` before the tool or command sees it, and the aim holds the cursor with `holdCompound`.
 */

import type { Vec2 } from '../../platform/module';
import { useCad } from './session';
import { useUi } from '../../app/store';
import type { Guide } from './tracking';

export type CompoundKind = 'track' | 'from' | 'mid2' | 'filterX' | 'filterY';
export interface Compound { kind: CompoundKind; pts: Vec2[] }

export const COMPOUND_KINDS: readonly CompoundKind[] = ['track', 'from', 'mid2', 'filterX', 'filterY'];

/** The codes typed at the command line while a point is asked (AutoCAD's TT, FROM, M2P and point filters). */
export const COMPOUND_CODES: Readonly<Record<string, CompoundKind>> = { TT: 'track', FROM: 'from', M2P: 'mid2', '.X': 'filterX', '.Y': 'filterY' };

export const compoundLabel = (k: CompoundKind): string => ({
  track: 'Temporary track point', from: 'From (offset from a point)', mid2: 'Mid between 2 points', filterX: 'Point filter .X', filterY: 'Point filter .Y',
}[k]);

/** What is asked next, in a short phrase for the note beside the cursor. */
export function compoundPrompt(c: Compound): string {
  switch (c.kind) {
    case 'track': return 'pick the tracking point';
    case 'from': return 'pick the base point';
    case 'mid2': return c.pts.length ? 'pick the second point' : 'pick the first point';
    case 'filterX': return c.pts.length ? 'pick the point to take Y from' : 'pick the point to take X from';
    case 'filterY': return c.pts.length ? 'pick the point to take X from' : 'pick the point to take Y from';
  }
}

export interface CompoundStep {
  next: Compound | null;
  /** The click was taken as one of the compound's points: nothing is placed. */
  consumed: boolean;
  /** Not consumed: the point the tool or command takes in place of the click. */
  point?: Vec2;
  /** A point to hold for the guide lines (the temporary track point). */
  track?: Vec2;
  /** From: the base point the offset is from. */
  base?: Vec2;
}

/** One click through a compound. */
export function stepCompound(c: Compound, p: Vec2): CompoundStep {
  switch (c.kind) {
    case 'track': return { next: null, consumed: true, track: p };
    case 'from': return { next: null, consumed: true, base: p };
    case 'mid2':
      if (!c.pts.length) return { next: { kind: c.kind, pts: [p] }, consumed: true };
      return { next: null, consumed: false, point: { x: (c.pts[0].x + p.x) / 2, y: (c.pts[0].y + p.y) / 2 } };
    case 'filterX':
    case 'filterY':
      if (!c.pts.length) return { next: { kind: c.kind, pts: [p] }, consumed: true };
      return { next: null, consumed: false, point: c.kind === 'filterX' ? { x: c.pts[0].x, y: p.y } : { x: p.x, y: c.pts[0].y } };
  }
}

/** The cursor point held by a compound waiting for its last point: a filter keeps one coordinate of the first point, and a guide shows it. */
export function holdCompound(c: Compound, p: Vec2): { point: Vec2; guides: Guide[]; moved: boolean } | null {
  const a = c.pts[0];
  if (!a) return null;
  if (c.kind === 'filterX') { const q = { x: a.x, y: p.y }; return { point: q, guides: [{ from: a, to: q, kind: 'v' }], moved: true }; }
  if (c.kind === 'filterY') { const q = { x: p.x, y: a.y }; return { point: q, guides: [{ from: a, to: q, kind: 'h' }], moved: true }; }
  if (c.kind === 'mid2') return { point: p, guides: [{ from: a, to: p, kind: 'polar' }], moved: false };
  return null;
}

/** The middle a Mid-between-2-points waiting for its second point would give, for the marker. */
export const compoundMiddle = (c: Compound, p: Vec2): Vec2 | null => (c.kind === 'mid2' && c.pts.length ? { x: (c.pts[0].x + p.x) / 2, y: (c.pts[0].y + p.y) / 2 } : null);

export const armCompound = (k: CompoundKind | null): void => useCad.setState({ snapCompound: k ? { kind: k, pts: [] } : null, snapOverride: null });
export const clearCompound = (): void => { if (useCad.getState().snapCompound) useCad.setState({ snapCompound: null }); };

/**
 * A click in a view, through the armed compound (none: the click goes on unchanged). Consumed: the click was one of its points
 * (`track`: acquire it for the guides; `base`: From's). Not consumed: `point` is what the tool takes in its place.
 */
export function takeCompound(p: Vec2): { consumed: boolean; point: Vec2; track?: Vec2; base?: Vec2 } {
  const s = useCad.getState();
  const c = s.snapCompound;
  if (!c) return { consumed: false, point: p };
  // No point is asked any more (the tool was left): the compound is forgotten and the click is an ordinary one.
  if (s.step ? s.step.want !== 'point' : !useUi.getState().tool) { useCad.setState({ snapCompound: null }); return { consumed: false, point: p }; }
  const r = stepCompound(c, p);
  useCad.setState({ snapCompound: r.next, snapOverride: null });
  // The base is what typed offsets (@dx,dy) are taken from; a tool takes it as its temporary reference point too (the views: datum.ts `fromBase`).
  if (r.base) useCad.setState({ lastPoint: r.base });
  return { consumed: r.consumed, point: r.point ?? p, track: r.track, base: r.base };
}
