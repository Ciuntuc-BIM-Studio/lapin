/**
 * What a click would make, shown in halftone before it (forum topic 421, decision 1792): Trim, Extend, Fillet (and Trim/Extend
 * elements) name the command their click would send; the engine runs it on a copy of the model (`doc.preview`, its own handler:
 * no approximation drawn here) and answers the entities as they would be. Each changed entity is drawn from what it would be:
 * a drafted shape, an element's axis (a wall's two faces about it, which its module gives), a run's points, an outline. What it
 * was is drawn under it, dashed, so the piece a trim takes away reads as going.
 *
 * One request at a time: while one is out, only the newest asked waits, and the answer kept is the one for the last asked.
 */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { previewCommand, useSession } from '../../engine/session';
import { arcOf, arcShape, axisLine, isArc, type Arc } from '../arc';
import { pt } from '../../platform/vec';
import { fromJson, type Shape } from './shapes';

/** The command a click would send, as the step says it for the point under the cursor. */
export interface Outcome { command: string; args: Record<string, unknown> }

/** What the engine answered: the entities as they would be, those that would go, or why it refuses. */
export interface PreviewAnswer { changed?: { id: string; type: string; props: Record<string, unknown>; created?: boolean }[]; removed?: string[]; problem?: string }

/** The halftone: what would be (`after`), and what is now of what changes (`before`). */
export interface PreviewShapes { after: Shape[]; before: Shape[] }

/**
 * An element's outline as a module draws it in a preview (a wall's faces about its axis); `like`: an element of the same kind the
 * command changes too, whose make a new one takes (a fillet's curved wall is the first wall's type). Registered by the modules.
 */
export type PreviewOutline = (n: NodeDto, like: NodeDto | null) => Shape[] | null;
const outlines = new Map<string, PreviewOutline>();
export function registerPreviewOutline(type: string, f: PreviewOutline): void { outlines.set(type, f); }

/** A band `left` to `right` of an axis (left positive), closed: a wall's faces in a preview. */
export function bandAbout(c: Arc, left: number, right: number): Shape {
  const pts = axisLine(c);
  const side = (off: number) => pts.map((p, i) => {
    const a = pts[Math.max(0, i - 1)], b = pts[Math.min(pts.length - 1, i + 1)];
    const dx = b.x - a.x, dy = b.y - a.y, l = Math.hypot(dx, dy) || 1;
    return { x: p.x - (dy / l) * off, y: p.y + (dx / l) * off };
  });
  return { type: 'polyline', pts: [...side(left), ...side(right).reverse()], closed: true };
}

/** What an entity's props draw in a preview, without its module's outline: a drafted shape, an axis, a run's points, an outline. */
export function propShapes(props: Record<string, unknown>): Shape[] {
  if (props.shape && typeof props.shape === 'object') { const s = fromJson(props.shape as Record<string, unknown>); return s ? [s] : []; }
  const out: Shape[] = [];
  const axis = arcOf(props);
  if (axis) out.push(isArc(axis) ? arcShape(axis) : { type: 'line', a: axis.a, b: axis.b });
  const run = Array.isArray(props.points) ? props.points : Array.isArray(props.path) ? props.path : null;
  const pts = (run ?? []).map(pt).filter((p): p is Vec2 => !!p);
  if (pts.length >= 2) out.push({ type: 'polyline', pts, closed: false });
  const loop = (Array.isArray(props.contour) ? props.contour : []).map(pt).filter((p): p is Vec2 => !!p);
  if (loop.length >= 3) out.push({ type: 'polyline', pts: loop, closed: true });
  return out;
}

/** The shapes of a node: its module's outline and axis, else what its props draw. */
function nodeShapes(n: NodeDto, like: NodeDto | null): Shape[] {
  const own = outlines.get(n.type)?.(n, like);
  return own ? [...own, ...propShapes(n.props).filter((s) => s.type !== 'polyline' || !s.closed)] : propShapes(n.props);
}

/** The answer drawn: each changed entity as it would be over what it is, and what would go. */
export function previewShapes(answer: PreviewAnswer | null, nodes: ReadonlyMap<string, NodeDto>): PreviewShapes | null {
  if (!answer || answer.problem || !answer.changed) return null;
  const after: Shape[] = [], before: Shape[] = [];
  for (const c of answer.changed) {
    const was = nodes.get(c.id) ?? null;
    const like = was ?? (answer.changed.map((x) => nodes.get(x.id)).find((x) => x && x.type === c.type) ?? null);
    const now: NodeDto = { ...(was ?? { id: c.id, name: '', parentId: null, px: 0, py: 0, editable: true, module: null, storeyId: null }), type: c.type, props: c.props as NodeDto['props'] };
    after.push(...nodeShapes(now, was ? null : like));
    if (was) before.push(...nodeShapes(was, null));
  }
  for (const id of answer.removed ?? []) { const was = nodes.get(id); if (was) before.push(...nodeShapes(was, null)); }
  return after.length || before.length ? { after, before } : null;
}

interface State { key: string | null; shapes: PreviewShapes | null; problem: string | null }
export const useCommandPreview = create<State>(() => ({ key: null, shapes: null, problem: null }));

const keyOf = (o: Outcome) => JSON.stringify([o.command, o.args]);
let out: string | null = null;
let waiting: Outcome | null = null;
let wanted: string | null = null;

/** Ask for the halftone of `o` (null: none); the overlay draws `useCommandPreview` when it is the one last asked. */
export function askPreview(o: Outcome | null): void {
  const key = o ? keyOf(o) : null;
  if (key === wanted) return;
  wanted = key;
  if (!o) { waiting = null; useCommandPreview.setState({ key: null, shapes: null, problem: null }); return; }
  if (useCommandPreview.getState().key === key) return;
  waiting = o;
  void pump();
}

async function pump(): Promise<void> {
  if (out || !waiting) return;
  const job = waiting;
  waiting = null;
  const key = keyOf(job);
  out = key;
  try {
    const answer = await previewCommand<PreviewAnswer>(job.command, job.args);
    if (key === wanted) useCommandPreview.setState({ key, shapes: previewShapes(answer, useSession.getState().nodes), problem: answer?.problem ?? null });
  } finally {
    out = null;
    void pump();
  }
}

/** The halftone shown now: the answer to what was last asked, none while it is still out. */
export const shownPreview = (s: State): PreviewShapes | null => (s.key !== null && s.key === wanted ? s.shapes : null);

/** For tests: forget what was asked. */
export function resetPreview(): void { out = null; waiting = null; wanted = null; useCommandPreview.setState({ key: null, shapes: null, problem: null }); }
