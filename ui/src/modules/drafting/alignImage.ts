/**
 * Align image (forum topic 676): an image to trace, or an imported PDF's group, laid onto the drawing by points picked on the
 * screen. A first point on it, then where it must go; a second point on it, then where that must go: it is moved, turned and
 * scaled alike both ways (no stretch) so that both points land on their places, one undo step (drafting.alignImage). The
 * picture follows the cursor: moved after the first pair, turned and scaled while the second place is picked. Snaps take the
 * image's corners and the drawing's points; Esc leaves it as it was. Beside Scale image, in the ribbon, the right-click menu
 * and the image's properties.
 */

import type { Vec2 } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { GROUP, membersOf } from '../../platform/groups';
import { cadLog, registerCommand, shapesOf, startCommand, type Step } from '../../viewport/cad/session';
import type { Shape } from '../../viewport/cad/shapes';
import { scaleTarget } from './scaleImage';

export const ALIGN_IMAGE_COMMAND = 'ALIGNIMAGE';
export const ALIGN_IMAGE_TOOL = 'drafting.alignImage';

/** Closer than this (m), two points are one. */
const SAME = 1e-6;

/** The similarity of two pairs: the scale, the turn (degrees, anticlockwise) and where a point goes. */
export interface Alignment { scale: number; angle: number; apply: (p: Vec2) => Vec2 }

/**
 * What takes `s1` to `t1` and `s2` to `t2` by a move, a turn and one scale (no stretch): null, with why, when the two points on
 * the image are one, or their two places are.
 */
export function alignment(s1: Vec2, t1: Vec2, s2: Vec2, t2: Vec2): Alignment | { refused: string } {
  const ds = { x: s2.x - s1.x, y: s2.y - s1.y };
  const dt = { x: t2.x - t1.x, y: t2.y - t1.y };
  const ls = Math.hypot(ds.x, ds.y), lt = Math.hypot(dt.x, dt.y);
  if (ls < SAME) return { refused: 'The two points on the image are the same point: pick two points apart.' };
  if (lt < SAME) return { refused: 'The two places they go to are the same point: pick two places apart.' };
  const scale = lt / ls;
  const turn = Math.atan2(dt.y, dt.x) - Math.atan2(ds.y, ds.x);
  const c = Math.cos(turn) * scale, s = Math.sin(turn) * scale;
  let angle = (turn * 180) / Math.PI;
  if (angle > 180) angle -= 360;
  if (angle <= -180) angle += 360;
  return { scale, angle, apply: (p) => { const x = p.x - s1.x, y = p.y - s1.y; return { x: t1.x + c * x - s * y, y: t1.y + s * x + c * y }; } };
}

/** A shape carried by an alignment (the preview of what is aligned). */
export function alignedShape(sh: Shape, a: Alignment): Shape {
  const f = a.apply;
  const turn = (a.angle * Math.PI) / 180;
  switch (sh.type) {
    case 'line': return { ...sh, a: f(sh.a), b: f(sh.b) };
    case 'polyline': case 'spline': return { ...sh, pts: sh.pts.map(f) };
    case 'circle': return { ...sh, c: f(sh.c), r: sh.r * a.scale };
    case 'arc': return { ...sh, c: f(sh.c), r: sh.r * a.scale, start: sh.start + turn, end: sh.end + turn };
    case 'ellipse': {
      const o = f({ x: 0, y: 0 }), m = f(sh.m);
      return { ...sh, c: f(sh.c), m: { x: m.x - o.x, y: m.y - o.y } };
    }
  }
}

/** A move alone (after the first pair): the same alignment with no turn and no scale. */
const moveOnly = (s1: Vec2, t1: Vec2): Alignment => ({ scale: 1, angle: 0, apply: (p) => ({ x: p.x + t1.x - s1.x, y: p.y + t1.y - s1.y }) });

/** What the preview draws of the target: the image's frame, or every member of a PDF's group. */
function ghostOf(id: string): Shape[] {
  const { nodes, relations } = useSession.getState();
  const ids = nodes.get(id)?.type === GROUP ? [id, ...membersOf(id, relations)] : [id];
  return shapesOf(ids);
}

/** The command's steps on the image or PDF `id`: two pairs of points, then drafting.alignImage. */
export function alignSteps(id: string, run: (args: Record<string, unknown>) => Promise<unknown> = (a) => execute('drafting.alignImage', a)): Step {
  const ghost = ghostOf(id);
  const hint = 'Align image: a point on the image, then where it goes; a second point, then where that goes · Esc cancels';
  const line = (a: Vec2, b: Vec2): Shape => ({ type: 'line', a, b });
  const secondTarget = (s1: Vec2, t1: Vec2, s2: Vec2): Step => ({
    prompt: 'Where the second point goes', want: 'point', base: t1, hint,
    preview: (c) => {
      const a = alignment(s1, t1, s2, c);
      return 'refused' in a ? ghost.map((g) => alignedShape(g, moveOnly(s1, t1))) : [line(t1, c), ...ghost.map((g) => alignedShape(g, a))];
    },
    point: async (t2) => {
      const a = alignment(s1, t1, s2, t2);
      if ('refused' in a) { cadLog(a.refused); notify(a.refused); return secondTarget(s1, t1, s2); }
      await run({ id, from: [[s1.x, s1.y], [s2.x, s2.y]], to: [[t1.x, t1.y], [t2.x, t2.y]] });
      return null;
    },
  });
  const secondSource = (s1: Vec2, t1: Vec2): Step => ({
    prompt: 'Second point on the image', want: 'point', base: s1, hint,
    preview: () => [line(s1, t1), ...ghost.map((g) => alignedShape(g, moveOnly(s1, t1)))],
    point: (s2) => {
      if (Math.hypot(s2.x - s1.x, s2.y - s1.y) < SAME) {
        const why = 'The two points on the image are the same point: pick two points apart.';
        cadLog(why); notify(why); return secondSource(s1, t1);
      }
      return secondTarget(s1, t1, s2);
    },
  });
  return {
    prompt: 'First point on the image', want: 'point', hint,
    point: (s1) => ({
      prompt: 'Where the first point goes', want: 'point', base: s1, hint,
      preview: (c) => [line(s1, c), ...ghost.map((g) => alignedShape(g, moveOnly(s1, c)))],
      point: (t1) => secondSource(s1, t1),
    }),
  };
}

/** ALIGNIMAGE: on the image or PDF selected; with none, it says so. */
function alignImage(): Step | null {
  const { nodes, relations } = useSession.getState();
  const id = scaleTarget(useUi.getState().selected, nodes, relations);
  if (!id) { const why = 'Select the image to align first.'; cadLog(why); notify(why); return null; }
  return alignSteps(id);
}

registerCommand({ names: [ALIGN_IMAGE_COMMAND, 'ALIGNIMG'], label: 'Align image', start: alignImage });

/** The command started on `id` (selected). */
export function startAlignImage(id: string): void {
  useUi.setState({ selected: [id], selection: id, tool: null });
  void startCommand(ALIGN_IMAGE_COMMAND);
}
