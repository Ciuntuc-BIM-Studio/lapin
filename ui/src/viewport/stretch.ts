/**
 * Stretch (GitHub #130, decision 1370), as AutoCAD's STRETCH and Archicad's marquee stretch: a crossing window picks the points
 * of what it touches, and one vector moves them. What lies wholly inside the window moves whole; of what the window cuts,
 * the ends and corners inside it move and the rest stay (a wall's end, a floor's corners, a polyline's points), each element by
 * its own grips' commands; a circle or a symbol whose centre lies inside moves. All of it is one edit, one undo step.
 *
 * The grips say how: a grip of kind `end` or `vertex` is a point of its element; grips sharing a `stretch.set` move together
 * by one command (an outline's corners); one alone inside moves by its own `step`; `stretch: false` keeps a grip out.
 */

import type { Grip, GripStep, Vec2 } from '../platform/module';

export interface StretchElement { id: string; grips: Grip[]; whollyInside: boolean }
export interface StretchPlan {
  /** Moved whole (element.transform, all at once so their joins among them hold). */
  move: string[];
  /** One command each for what is stretched. */
  steps: GripStep[];
  /** Cut by the window but with no way to stretch it: left as it is. */
  skipped: string[];
  /** The points that move, where they are (for the preview). */
  points: Vec2[];
}

const isPoint = (g: Grip) => (g.kind === 'end' || g.kind === 'vertex') && g.stretch !== false && !!(g.step || g.stretch);
const plus = (p: Vec2, d: Vec2): Vec2 => ({ x: p.x + d.x, y: p.y + d.y });

/** What a stretch by `by` does to each element the window took (`within`: a point inside the window). */
export function stretchPlan(elements: readonly StretchElement[], within: (p: Vec2) => boolean, by: Vec2): StretchPlan {
  const plan: StretchPlan = { move: [], steps: [], skipped: [], points: [] };
  for (const e of elements) {
    const points = e.grips.filter(isPoint);
    const hit = points.filter((g) => within(g.at));
    if (e.whollyInside || (points.length > 0 && hit.length === points.length)) {
      plan.move.push(e.id);
      plan.points.push(...points.map((g) => g.at));
      continue;
    }
    if (points.length === 0) {
      // A circle, an ellipse, a symbol: moved when its centre is inside.
      const c = e.grips.find((g) => (g.kind === 'centre' || g.kind === 'move') && g.stretch !== false && within(g.at));
      if (c) { plan.move.push(e.id); plan.points.push(c.at); }
      continue;
    }
    if (hit.length === 0) continue;
    const sets = new Map<string, Grip[]>();
    const alone: Grip[] = [];
    for (const g of hit) {
      if (g.stretch) { const k = g.stretch.set; sets.set(k, [...(sets.get(k) ?? []), g]); } else alone.push(g);
    }
    const steps: GripStep[] = [];
    let ok = true;
    for (const gs of sets.values()) {
      const s = gs[0].stretch ? gs[0].stretch.move(gs.map((g) => g.key), by) : null;
      if (s) steps.push(s); else ok = false;
    }
    // Several lone grips of one element would each write it whole from how it is now: only one of them can go.
    if (alone.length === 1) {
      const s = alone[0].step?.(plus(alone[0].at, by));
      if (s) steps.push(s); else ok = false;
    } else if (alone.length > 1) ok = false;
    if (!ok) { plan.skipped.push(e.id); continue; }
    plan.steps.push(...steps);
    plan.points.push(...hit.map((g) => g.at));
  }
  return plan;
}

/** A point inside a closed polygon (the window's corners). */
export function insidePolygon(poly: readonly Vec2[], p: Vec2): boolean {
  let c = false;
  for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) {
    const a = poly[i], b = poly[j];
    if ((a.y > p.y) !== (b.y > p.y) && p.x < ((b.x - a.x) * (p.y - a.y)) / (b.y - a.y) + a.x) c = !c;
  }
  return c;
}

/** The plan's commands as one edit: the stretches, then the whole moves. */
export function stretchSteps(plan: StretchPlan, by: Vec2): GripStep[] {
  return [...plan.steps, ...(plan.move.length ? [{ command: 'element.transform', args: { ids: plan.move, op: 'move', by: [by.x, by.y] } }] : [])];
}
