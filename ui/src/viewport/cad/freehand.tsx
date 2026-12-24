/**
 * FREEHAND (FH, SKETCH; in-app idea #311), Vectorworks' click-move-click with BricsCAD's SKETCH segment length: click to start,
 * move the mouse and a point is kept each time it is a segment length from the last one, click again to finish. No button is held.
 * Shorter segments follow the hand closely, longer ones make fewer vertices; the segment can be changed before and while drawing
 * (type a length, or the bar's − and +). Smoothing (S, or the bar) drops the points the hand did not mean (Ramer-Douglas-Peucker,
 * a tolerance of a fraction of the segment) and draws a spline through those left; with none, a polyline. A line that ends where
 * it began closes by itself (or C). The Fill bar's fill goes with it, on an open line too, as for any polyline or spline.
 */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import { lengthText } from '../../engine/unitsStore';
import { drawShapes, registerCommand, submit, useCad, type Step } from './session';
import type { Shape } from './shapes';

/** The segment length (metres) and the smoothing level (0 none, 1 low, 2 medium, 3 high), kept between runs. */
export const useFreehand = create<{ segment: number; smooth: 0 | 1 | 2 | 3 }>(() => ({ segment: 0.2, smooth: 0 }));

/** The tolerance, as a fraction of the segment length, each smoothing level simplifies by. */
const TOLERANCE = [0, 0.25, 0.6, 1.2] as const;
const SMOOTH_WORD = ['none', 'low', 'medium', 'high'] as const;

const gap = (a: Vec2, b: Vec2) => Math.hypot(b.x - a.x, b.y - a.y);

/** A point kept when the cursor is a segment away from the last one kept (a segment of nothing keeps every move). */
export function addSample(pts: Vec2[], p: Vec2, segment: number): boolean {
  const last = pts[pts.length - 1];
  if (last && gap(last, p) < Math.max(segment - 1e-9, 1e-9)) return false;
  pts.push(p);
  return true;
}

/** The points left after Ramer-Douglas-Peucker with `tol` (metres): both ends stay. */
export function simplify(pts: readonly Vec2[], tol: number): Vec2[] {
  if (pts.length < 3 || tol <= 0) return [...pts];
  const keep = new Array<boolean>(pts.length).fill(false);
  keep[0] = keep[pts.length - 1] = true;
  const stack: [number, number][] = [[0, pts.length - 1]];
  while (stack.length) {
    const [a, b] = stack.pop()!;
    const dx = pts[b].x - pts[a].x, dy = pts[b].y - pts[a].y, l = Math.hypot(dx, dy);
    let worst = -1, at = -1;
    for (let i = a + 1; i < b; i++) {
      const d = l < 1e-12 ? gap(pts[i], pts[a]) : Math.abs((pts[i].x - pts[a].x) * dy - (pts[i].y - pts[a].y) * dx) / l;
      if (d > worst) { worst = d; at = i; }
    }
    if (worst > tol) { keep[at] = true; stack.push([a, at], [at, b]); }
  }
  return pts.filter((_, i) => keep[i]);
}

/** Whether the line has come back to where it began: three points or more, the end within a segment length and a half of the start. */
export const closesOnStart = (pts: readonly Vec2[], segment: number): boolean => pts.length >= 3 && gap(pts[0], pts[pts.length - 1]) <= Math.max(segment, 1e-9) * 1.5;

/** What the points make: a polyline as drawn, or (with smoothing) a spline through the points that remain; the end that met the start is dropped when closed. */
export function freehandShape(points: readonly Vec2[], o: { segment: number; smooth: 0 | 1 | 2 | 3; closed: boolean }): Shape {
  let pts = o.closed && points.length > 3 ? points.slice(0, -1) : [...points];
  if (o.smooth > 0) {
    // A closed line is simplified round its start too: opened at the point farthest from it would move the seam, so it is kept.
    pts = simplify(pts, o.segment * TOLERANCE[o.smooth]);
    return { type: 'spline', pts, closed: o.closed && pts.length >= 3 };
  }
  return { type: 'polyline', pts, closed: o.closed };
}

function freehand(): Step {
  const pts: Vec2[] = [];
  let unsubscribe: (() => void) | null = null;
  const stop = () => { unsubscribe?.(); unsubscribe = null; };
  const settings = () => useFreehand.getState();
  const finish = async (last: Vec2 | null, close = false) => {
    stop();
    if (last && gap(pts[pts.length - 1], last) > 1e-9) pts.push(last);
    const { segment, smooth } = settings();
    const closed = pts.length >= 3 && (close || closesOnStart(pts, segment));
    if (pts.length >= 2) await drawShapes([freehandShape(pts, { segment, smooth, closed })]);
    return null;
  };
  const setSegment = (v: number) => { if (v > 0) useFreehand.setState({ segment: v }); return moving(); };
  const stepSmooth = () => { useFreehand.setState({ smooth: ((settings().smooth + 1) % 4) as 0 | 1 | 2 | 3 }); return moving(); };
  const moving = (): Step => {
    const me: Step = {
      prompt: `Move to draw, click to finish [Segment ${lengthText(settings().segment)}/Smooth: ${SMOOTH_WORD[settings().smooth]}/Close/Undo] (type a length to change the segment)`, want: 'point', base: pts[pts.length - 1],
      hint: 'Freehand: move the mouse, a point is kept every segment length · click or Enter finishes · S smoothing · C closes · U takes back the last point · Esc cancels',
      lengthIsValue: true,
      preview: (c) => [freehandShape([...pts, c], { segment: settings().segment, smooth: 0, closed: false })],
      point: (p) => finish(p),
      value: (v) => setSegment(v),
      keywords: {
        S: stepSmooth, SMOOTH: stepSmooth, SMOOTHING: stepSmooth,
        C: () => finish(null, true), CLOSE: () => finish(null, true),
        U: () => { if (pts.length > 1) pts.pop(); return moving(); }, UNDO: () => { if (pts.length > 1) pts.pop(); return moving(); },
      },
      enter: () => finish(null),
      escape: stop,
    };
    // The cursor's moves are the hand's: each one a segment from the last kept point is kept, for as long as this step runs.
    if (!unsubscribe) {
      unsubscribe = useCad.subscribe((s, prev) => {
        if (s.cursor && s.cursor !== prev.cursor && s.step && s.command === 'FREEHAND') addSample(pts, s.cursor, settings().segment);
        else if (!s.step || s.command !== 'FREEHAND') stop();
      });
    }
    return me;
  };
  return {
    prompt: `First point of the freehand line (segment ${lengthText(settings().segment)}; type a length to change it) [Smooth: ${SMOOTH_WORD[settings().smooth]}]`, want: 'point',
    lengthIsValue: true,
    value: (v) => { if (v > 0) useFreehand.setState({ segment: v }); return freehand(); },
    keywords: { S: () => { useFreehand.setState({ smooth: ((settings().smooth + 1) % 4) as 0 | 1 | 2 | 3 }); return freehand(); } },
    point: (p) => { pts.push(p); return moving(); },
  };
}

/** The command bar's segment length (− and +, halving and doubling it) and smoothing (None, Low, Medium, High). */
export function FreehandOptions() {
  const { segment, smooth } = useFreehand();
  const running = useCad((s) => s.step);
  const level = (n: 0 | 1 | 2 | 3) => { if (running?.keywords?.S) { for (let i = 0; i < 4 && useFreehand.getState().smooth !== n; i++) void submit('S'); } else useFreehand.setState({ smooth: n }); };
  return (
    <span className="align-bar" data-testid="freehand-bar">
      <button type="button" className="cad-toggle" data-action="freehand-shorter" title="A shorter segment: more points, closer to the hand" aria-label="A shorter segment: more points, closer to the hand" onClick={() => useFreehand.setState({ segment: segment / 2 })}>−</button>
      <span className="cad-toggle on" data-action="freehand-segment" title="Segment length: a point is kept each time the mouse has moved this far" data-no-i18n>{lengthText(segment)}</span>
      <button type="button" className="cad-toggle" data-action="freehand-longer" title="A longer segment: fewer points, a simpler line" aria-label="A longer segment: fewer points, a simpler line" onClick={() => useFreehand.setState({ segment: segment * 2 })}>+</button>
      {(['None', 'Low', 'Medium', 'High'] as const).map((w, i) => (
        <button key={w} type="button" className={`cad-toggle${smooth === i ? ' on' : ''}`} data-action={`freehand-smooth-${i}`} aria-pressed={smooth === i}
          title="Smoothing: how closely the line follows the mouse (none: a polyline as drawn; more: a spline through fewer points)" onClick={() => level(i as 0 | 1 | 2 | 3)}>{w}</button>
      ))}
    </span>
  );
}

registerCommand({ names: ['FREEHAND', 'FH', 'SKETCH'], label: 'Freehand', start: freehand, options: FreehandOptions });
