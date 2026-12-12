/**
 * The Marquee (forum topic 488, decision 3131), as Archicad's: a rectangle or a polygon drawn on a plan, a section, an
 * elevation or a drafting view that stays there, dashed, until it is cleared. What lies in it is selected when it is drawn
 * and again on asking (after its corners are dragged, or the model changed): wholly inside it (Inside, the default) or
 * touching it (Crossing), by the same rule as a selection window or lasso (selectBox.ts). Copy, Move, Erase and the
 * properties then work on that selection as on any other. One marquee at a time, in the view it was drawn in; it is the
 * interface's, never the model's (nothing is stored, no undo step).
 */

import { create } from 'zustand';
import type { Vec2 } from '../platform/module';
import { lassoTest, type RegionTest } from './selectBox';

export interface Marquee {
  /** The view it was drawn in (the command line's host's): shown and used there only. */
  viewId: string;
  /** Its corners, in the view's coordinates (m). */
  poly: Vec2[];
  /** Drawn as a rectangle: a dragged corner keeps it square to the axes. */
  rect: boolean;
}

interface MarqueeState {
  marquee: Marquee | null;
  /** Touching it, rather than wholly inside it; kept for the next marquee. */
  crossing: boolean;
}

export const useMarquee = create<MarqueeState>(() => ({ marquee: null, crossing: false }));

/** The rectangle from corner `a` to `b`, its corners anticlockwise from (min x, min y). */
export function rectPoly(a: Vec2, b: Vec2): Vec2[] {
  const [x0, x1, y0, y1] = [Math.min(a.x, b.x), Math.max(a.x, b.x), Math.min(a.y, b.y), Math.max(a.y, b.y)];
  return [{ x: x0, y: y0 }, { x: x1, y: y0 }, { x: x1, y: y1 }, { x: x0, y: y1 }];
}

/**
 * The marquee with corner `i` at `p`. A rectangle's two neighbours follow (one shares its x, the other its y), so it stays a
 * rectangle; a polygon's corner moves alone.
 */
export function movedCorner(m: Marquee, i: number, p: Vec2): Marquee {
  const poly = m.poly.map((q) => ({ ...q }));
  poly[i] = { ...p };
  if (m.rect && poly.length === 4) {
    // Corners 0–3 anticlockwise from (min x, min y): 0 and 3 share x, 1 and 2 share x; 0 and 1 share y, 2 and 3 share y.
    const sameX = [3, 2, 1, 0][i], sameY = [1, 0, 3, 2][i];
    poly[sameX].x = p.x;
    poly[sameY].y = p.y;
  }
  return { ...m, poly };
}

/** What takes what is in the marquee: wholly inside it, or (crossing) touching it. */
export const marqueeTest = (m: Marquee, crossing: boolean): RegionTest => lassoTest(m.poly, !crossing);

/** Whether a polygon has an area to select in (three corners not all on one line). */
export function hasArea(poly: Vec2[]): boolean {
  let a = 0;
  for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) a += poly[j].x * poly[i].y - poly[i].x * poly[j].y;
  return poly.length >= 3 && Math.abs(a) > 1e-12;
}

/** The marquee's ids in its view (`inRegion`: the view's region pick), or none when it has no area. */
export function idsInMarquee(m: Marquee, crossing: boolean, inRegion: (takes: RegionTest) => string[]): string[] {
  return hasArea(m.poly) ? inRegion(marqueeTest(m, crossing)) : [];
}

export const setMarquee = (marquee: Marquee | null) => useMarquee.setState({ marquee });
export const clearMarquee = () => useMarquee.setState({ marquee: null });
