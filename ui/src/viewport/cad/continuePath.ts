/**
 * Continue path (forum topic 421, item 7, C1; docs/plan-modelling-workflow-421.md): an element along a polyline (a railing, an
 * MEP run, a path or a road, a retaining wall) carried on from one of its ends. Ctrl/⌘-click on an end's grip, or its right
 * click → Continue path, or CONTINUE on the command line with the element selected (the end nearer the click): the next clicks
 * add points beyond that end, straight or, in arc mode (A; L back to lines), as arcs going on tangent to the side before, with
 * typed lengths and angles as any point step takes them; U takes back the last point, Enter sends them all as one
 * `element.continue` (one undo step), Esc drops them.
 */

import type { Grip, GripView, Vec2 } from '../../platform/module';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { select, useUi } from '../../app/store';
import { cadLog, registerCommand, startCommand, type Step } from './session';
import { dist, sideHeading, tangentBulge, type Shape } from './shapes';

/** How the elements that continue give their line's points, in plan (null: not one of theirs). */
const LINES: ((node: NodeDto) => Vec2[] | null)[] = [];

/** Elements that continue (a module's railings, runs or paths): their line read from the node, null for any other. */
export function registerContinuable(line: (node: NodeDto) => Vec2[] | null): void { LINES.push(line); }

/** An element's line as the module that continues it reads it; null when none does. */
export function continuableLine(id: string): Vec2[] | null {
  const n = useSession.getState().nodes.get(id);
  if (!n) return null;
  for (const f of LINES) { const pts = f(n); if (pts && pts.length >= 2) return pts; }
  return null;
}

/** The arc's rise (m off its chord, left positive, as the engine keeps it) from a CAD bulge (positive anticlockwise). */
export const riseOfBulge = (a: Vec2, b: Vec2, bulge: number): number => (Math.abs(bulge) < 1e-12 ? 0 : -bulge * dist(a, b) / 2);

let pending: { id: string; end: 'start' | 'end' } | null = null;
let arc = false;

/** The steps from an end: its point, the way the line runs out of it, the points added so far. */
function from(id: string, end: 'start' | 'end', line: Vec2[]): Step {
  const origin = end === 'end' ? line[line.length - 1] : line[0];
  const inner = end === 'end' ? line[line.length - 2] : line[1];
  const pts: Vec2[] = [];
  const bulges: number[] = [];
  arc = false;
  const last = () => (pts.length ? pts[pts.length - 1] : origin);
  // The way it runs at its last point: the last side's (an arc's tangent there), else out of the element's end.
  const heading = (): Vec2 => {
    const n = pts.length;
    if (n >= 1) return sideHeading(n >= 2 ? pts[n - 2] : origin, pts[n - 1], bulges[n - 1] ?? 0);
    return { x: origin.x - inner.x, y: origin.y - inner.y };
  };
  const bend = (to: Vec2): number | null => (arc ? tangentBulge(last(), heading(), to) : 0);
  const shape = (more: Vec2[] = [], moreBulges: number[] = []): Shape => {
    const all = [...bulges, ...moreBulges];
    return { type: 'polyline', pts: [origin, ...pts, ...more], closed: false, ...(all.some((b) => Math.abs(b) > 1e-12) ? { bulges: [...all, 0] } : {}) };
  };
  const finish = async () => {
    if (!pts.length) return null;
    const corners = [origin, ...pts];
    const rises = bulges.map((b, i) => riseOfBulge(corners[i], corners[i + 1], b));
    await execute('element.continue', {
      id, end, points: pts.map((p) => [p.x, p.y]), ...(rises.some((r) => Math.abs(r) > 1e-12) ? { rises } : {}),
    });
    return null;
  };
  const next = (): Step => ({
    prompt: arc ? 'Next point of the arc [Line/Undo], Enter to finish' : 'Next point [Arc/Undo], Enter to finish',
    want: 'point', base: last(), angles: true, angleFrom: pts.length >= 2 ? pts[pts.length - 2] : pts.length ? origin : inner,
    hint: 'Continue path · A arcs, L lines · U takes back the last point · Enter finishes · Esc drops the new points',
    preview: (c) => { const b = bend(c); return [shape([c], [b ?? 0])]; },
    point: (p) => {
      if (dist(p, last()) < 1e-9) return next();
      const b = bend(p);
      if (b == null) return next();
      bulges.push(b);
      pts.push(p);
      return next();
    },
    keywords: {
      A: () => { arc = true; return next(); }, ARC: () => { arc = true; return next(); },
      L: () => { arc = false; return next(); }, LINE: () => { arc = false; return next(); },
      U: () => { pts.pop(); bulges.pop(); return next(); }, UNDO: () => { pts.pop(); bulges.pop(); return next(); },
    },
    enter: finish,
  });
  return next();
}

/** CONTINUE: the element and end it was started for (a grip), else the selected element, from the end nearer the click. */
function continueCommand(): Step | null {
  const asked = pending;
  pending = null;
  if (asked) {
    const line = continuableLine(asked.id);
    return line ? from(asked.id, asked.end, line) : null;
  }
  const sel = useUi.getState().selected;
  const id = sel.length === 1 && continuableLine(sel[0]) ? sel[0] : null;
  if (!id) { cadLog('Select a railing, an MEP run, a path or a road first, then continue it from an end.'); return null; }
  const line = continuableLine(id)!;
  return {
    prompt: 'Click near the end to continue from', want: 'point',
    point: (p) => from(id, dist(p, line[0]) < dist(p, line[line.length - 1]) ? 'start' : 'end', line),
    enter: () => null,
  };
}
registerCommand({ names: ['CONTINUE', 'CONT'], label: 'Continue path', start: continueCommand });

/** Starts Continue path on an element from one of its ends (a grip's Ctrl/⌘-click or its menu). */
export function continuePath(id: string, end: 'start' | 'end'): void {
  select(id);
  pending = { id, end };
  void startCommand('CONTINUE');
}

/** Whether grips are asked for a plan (C1 continues in plans; sections and 3D are a later stage). */
export const inPlan = (v?: GripView): boolean => !!v?.view && !v.frame;

/**
 * An element's grips with Continue path on its two end vertices: `extend` (Ctrl/⌘-click) and the grip's right-click menu. The
 * end vertices are the grips standing on the line's first and last points.
 */
export function withContinue(grips: Grip[], id: string, line: Vec2[], view?: GripView): Grip[] {
  if (line.length < 2 || !inPlan(view)) return grips;
  const ends: [Vec2, 'start' | 'end'][] = [[line[0], 'start'], [line[line.length - 1], 'end']];
  return grips.map((g) => {
    if (g.kind !== 'vertex') return g;
    const hit = ends.find(([p]) => dist(p, g.at) < 1e-9);
    if (!hit) return g;
    const run = () => { continuePath(id, hit[1]); return null; };
    return { ...g, extend: () => continuePath(id, hit[1]), menu: [...(g.menu ?? []), { label: 'Continue path', run }] };
  });
}
