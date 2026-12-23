/**
 * A solid's edge, corner or line across a face being moved in the 3D view (docs/plan-studio-move-edges.md S3): which solid and
 * what of it, the star the engine gave once (`studio.subStar`), the drag in hand (the base, what the cursor infers, the axis held,
 * the value typed, which way faces fold), the engine's answer to the last dry run, and the move just dropped that a distance typed
 * after the release changes. Begun from the pick's chip (Move), MOVE with a sub-selection, MOVEEDGE / MOVEVERTEX; each move is one
 * `studio.moveSub`, one undo step. SubMove3D.tsx draws it and takes the mouse; the preview's rules are in subMove.ts.
 */

import { create } from 'zustand';
import { execute, previewCommand, query, undo, useSession } from '../../engine/session';
import { notify, useUi } from '../../app/store';
import type { Vec3 } from '../../viewport/camera';
import type { Lock3, Snapped3 } from '../../viewport/snap3d';
import { movable, subMoveHook, useSubPick, type SubPick } from '../../viewport/subPick';
import { moveArgs, type Fold, type MovePick, type Star, type V3 } from './subMove';

export interface SubMoveJob {
  id: string;
  name: string;
  /** What `studio.moveSub` is sent. */
  picks: MovePick[];
  /** The corners moved, in the model (an edge's two ends, a corner), and the lines imprinted first (a line across a face). */
  corners: number[][];
  lines: number[][][];
  /** A line picked: its face's normal (moved within that plane it slides). */
  lineNormal: number[] | null;
  kind: 'vertex' | 'edge' | 'line';
  star: Star | null;
  base: Vec3;
  at: Snapped3 | null;
  /** The planes the inference keeps (In the plane of a neighbouring face), when it is on: their normals. */
  inPlane: V3[] | null;
  lock: Lock3;
  text: string;
  fold: Fold;
  /** Tab, or a value typed: the move no longer waits for the button, a click or Enter ends it. */
  held?: boolean;
  /** The engine's refusal of the move as it stands now (its dry run), and the move it answered. */
  refused: string | null;
  checked: string | null;
}

/** The move just dropped: its picks and vector, the model's version after it, and a value typed since. */
export interface SubMoveAfter { id: string; picks: MovePick[]; by: V3; fold: Fold; at: Vec3; text: string; version: number }

export const useSubMove = create<{ job: SubMoveJob | null; after: SubMoveAfter | null }>(() => ({ job: null, after: null }));

export const subMoving = (): boolean => !!useSubMove.getState().job;
export const endSubMove = (): void => useSubMove.setState({ job: null });

/** The picks the engine takes for what the 3D view picked; the corners and lines that move. */
export function picksOf(p: Extract<SubPick, { kind: 'vertex' | 'edge' | 'line' }>): Pick<SubMoveJob, 'picks' | 'corners' | 'lines' | 'lineNormal' | 'kind'> {
  if (p.kind === 'vertex') return { picks: [{ kind: 'vertex', point: p.point }], corners: [p.point], lines: [], lineNormal: null, kind: 'vertex' };
  if (p.kind === 'edge') return { picks: [{ kind: 'edge', a: p.a, b: p.b }], corners: [p.a, p.b], lines: [], lineNormal: null, kind: 'edge' };
  return { picks: [{ kind: 'line', draftId: p.draftId }], corners: [], lines: [p.points], lineNormal: p.normal, kind: 'line' };
}

/** Where the move starts from: a corner itself, the edge's or line's point nearest the pick. */
function baseOf(p: Extract<SubPick, { kind: 'vertex' | 'edge' | 'line' }>): Vec3 {
  if (p.kind === 'vertex') return { x: p.point[0]!, y: p.point[1]!, z: p.point[2]! };
  const a = p.a, b = p.b, d = [b[0]! - a[0]!, b[1]! - a[1]!, b[2]! - a[2]!];
  const l2 = d[0]! ** 2 + d[1]! ** 2 + d[2]! ** 2;
  const t = l2 > 0 ? Math.max(0, Math.min(1, ((p.point[0]! - a[0]!) * d[0]! + (p.point[1]! - a[1]!) * d[1]! + (p.point[2]! - a[2]!) * d[2]!) / l2)) : 0;
  return { x: a[0]! + d[0]! * t, y: a[1]! + d[1]! * t, z: a[2]! + d[2]! * t };
}

/**
 * The move begun on what is picked (the chip's Move, M or MOVE with a sub-selection, MOVEEDGE / MOVEVERTEX): refused with the
 * engine's reason when the pick carries one; else the star asked once, the drag from the pick itself. Returns whether it began.
 */
export async function beginSubMove(p: SubPick | null = useSubPick.getState().picked): Promise<boolean> {
  if (!movable(p)) { notify('Pick an edge, a vertex or a line across a face first: Select faces and edges, Edges or Vertices on.'); return false; }
  if (p.moveRefused) { notify(p.moveRefused); return false; }
  if (p.kind === 'line' && !p.across) { notify('The line does not reach the face\'s edges at both ends: draw it from edge to edge.'); return false; }
  const what = picksOf(p);
  const job: SubMoveJob = { id: p.id, name: p.name, ...what, star: null, base: baseOf(p), at: null, inPlane: null, lock: null, text: '', fold: 'auto', refused: null, checked: null };
  useUi.setState({ view: '3d', tool: null });
  useSubMove.setState({ job, after: null });
  const star = await query<Star>('studio.subStar', { id: p.id, picks: what.picks });
  // Another move begun, or this one left, while the engine answered.
  if (useSubMove.getState().job?.picks !== job.picks) return false;
  if (!star || star.refused) {
    endSubMove();
    notify(star?.refused ?? useSession.getState().error ?? 'That cannot be moved.');
    return false;
  }
  useSubMove.setState((s) => (s.job ? { job: { ...s.job, star } } : {}));
  return true;
}

/** The engine's dry run of the move as it stands (§7: asked at most every 150 ms while the pointer rests): its refusal, or null. */
export async function checkSubMove(by: V3): Promise<void> {
  const job = useSubMove.getState().job;
  if (!job) return;
  const key = `${by.join(',')}|${job.fold}`;
  if (job.checked === key) return;
  const r = await previewCommand<{ problem?: string } | null>('studio.moveSub', moveArgs(job.id, job.picks, by, job.fold, true));
  const s = useSubMove.getState().job;
  if (!s || s.id !== job.id) return;
  useSubMove.setState({ job: { ...s, refused: r && typeof r.problem === 'string' ? r.problem : null, checked: key } });
}

/** The move made: ONE `studio.moveSub`. The pick is let go (the body changed under it); a value typed next changes this move. */
export async function commitSubMove(by: V3, typed: boolean): Promise<boolean> {
  const job = useSubMove.getState().job;
  if (!job) return false;
  endSubMove();
  useSubPick.setState({ picked: null, hover: null });
  const r = await execute('studio.moveSub', moveArgs(job.id, job.picks, by, job.fold));
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  if (!typed) {
    const at = { x: job.base.x + by[0], y: job.base.y + by[1], z: job.base.z + by[2] };
    useSubMove.setState({ after: { id: job.id, picks: job.picks, by, fold: job.fold, at, text: '', version: useSession.getState().version } });
  }
  return true;
}

/**
 * The move just dropped made `to` instead (a distance typed after the release): undone and made again, so the two stay ONE undo
 * step. When the model changed in between, nothing is redone (the picks may be gone).
 */
export async function redoSubMoveAs(to: V3): Promise<boolean> {
  const a = useSubMove.getState().after;
  useSubMove.setState({ after: null });
  if (!a || useSession.getState().version !== a.version) return false;
  await undo();
  const r = await execute('studio.moveSub', moveArgs(a.id, a.picks, to, a.fold));
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

// MOVE with a sub-selection and MOVEEDGE / MOVEVERTEX in the command line begin it (viewport/cad/session.ts).
subMoveHook.start = beginSubMove;
