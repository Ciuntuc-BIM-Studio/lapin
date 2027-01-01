/**
 * A solid's edge, corner or line across a face being moved in the 3D view (docs/plan-studio-move-edges.md S3): which solid and
 * what of it, the star the engine gave once (`studio.subStar`), the drag in hand (the base, what the cursor infers, the axis held,
 * the value typed, which way faces fold), the engine's answer to the last dry run, and the move just dropped that a distance typed
 * after the release changes. Begun from the pick's chip (Move), MOVE with a sub-selection, MOVEEDGE / MOVEVERTEX; each move is one
 * `studio.moveSub`, one undo step. SubMove3D.tsx draws it and takes the mouse; the preview's rules are in subMove.ts.
 */

import { create } from 'zustand';
import { execute, previewCommand, query, redo, undo, undoWorked, useSession } from '../../engine/session';
import { notify, useUi } from '../../app/store';
import type { Vec3 } from '../../viewport/camera';
import { AXIS_DIR, type Lock3, type Snapped3 } from '../../viewport/snap3d';
import { allPicked, arrowMovable, movable, subMoveHook, useSubPick, type SubPick } from '../../viewport/subPick';
import { moveArgs, type Fold, type MovePick, type Star, type V3 } from './subMove';
import { activeFor, LOCK_OF, useGizmoAxis } from '../../viewport/gizmoModel';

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
  /** S4: the lines met at a ridge's end picked (imprinted, only the corners picked move), and the closed loops raised as plateaus. */
  cuts: number[][][];
  loops: number[][][];
  /** What is moved: one corner, edge, line or face, or several picks (S4). */
  kind: 'vertex' | 'edge' | 'line' | 'face' | 'several';
  /** Begun from the gizmo's arrow (S4): the button let go ends it, as a drag. */
  drag?: boolean;
  /**
   * Begun from the gizmo's arrow (decision 5314): where on the screen it was pressed, and whether the pointer has since gone further
   * than a click's wobble (DRAG_PX) with the button down. Let go before that, it is a click: the move stays held on the arrow's axis
   * and a distance typed goes the arrow's way (a negative one the other way), wherever the pointer drifts.
   */
  arrow?: { x: number; y: number; dragged: boolean };
  /** Held on a gizmo axis (a drag on its arrow, Move with an active arrow): a distance typed goes along it, signed, as Blender's. */
  signed?: boolean;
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
  /** The move the pointer last rested on (`by|fold`): a free drag's refusal is shown there only, not while the pointer sweeps by. */
  rested?: string | null;
}

/**
 * Whether the preview's refusal of a move is shown now (the chip red, the faces red): for a move held to an axis, typed or held
 * (Tab), at once; for a free drag only once the pointer rests on it, so a far ray hit swept past says nothing (a film's find,
 * 01.01.2027). A click still refuses a move that would be refused, wherever the pointer is.
 */
export function refusalShown(job: Pick<SubMoveJob, 'lock' | 'text' | 'held' | 'rested' | 'fold'>, by: V3): boolean {
  return !!job.lock || !!job.text.trim() || !!job.held || job.rested === `${by.join(',')}|${job.fold}`;
}

/**
 * Where a move held on a gizmo axis goes for a distance typed (Blender's numeric input): the base plus that distance along the axis,
 * signed (a negative one goes the other way), whatever side the pointer is on; null when the text is no single length (dx,dy,dz and
 * the rest are the drag's own, subDrag.ts).
 */
export function signedTarget(job: Pick<SubMoveJob, 'base' | 'lock' | 'text' | 'signed'>, parse: (t: string) => number | null): Vec3 | null {
  if (!job.signed || !job.lock || !job.text.trim() || /[,;]/.test(job.text)) return null;
  const v = parse(job.text.trim());
  if (v == null || !Number.isFinite(v)) return null;
  const d = AXIS_DIR[job.lock.axis];
  return { x: job.base.x + d.x * v, y: job.base.y + d.y * v, z: job.base.z + d.z * v };
}

/** The move just dropped: its picks and vector, the model's version after it, and a value typed since. */
export interface SubMoveAfter { id: string; picks: MovePick[]; by: V3; fold: Fold; at: Vec3; text: string; version: number }

export const useSubMove = create<{ job: SubMoveJob | null; after: SubMoveAfter | null }>(() => ({ job: null, after: null }));

export const subMoving = (): boolean => !!useSubMove.getState().job;

/**
 * The hint after a drop ("Type a distance to change it") ends as the SubD cage's does: at the next click in the view or pick, Esc, a
 * selection or a tool begun, another view (and when the model changes, SubMove3D). A distance typed then no longer changes the move.
 */
export const dropAfter = (): void => { if (useSubMove.getState().after) useSubMove.setState({ after: null }); };
useSubPick.subscribe((s, p) => { if ((s.picked !== p.picked && s.picked) || (s.also !== p.also && s.also?.length)) dropAfter(); });
useUi.subscribe((s, p) => { if (s.tool !== p.tool || s.view !== p.view || s.selected.join('\n') !== p.selected.join('\n')) dropAfter(); });
export const endSubMove = (): void => useSubMove.setState({ job: null });

type Movable = Extract<SubPick, { kind: 'vertex' | 'edge' | 'line' | 'face' }>;

/** How far (px) the pointer may wobble on the gizmo's arrow and still be a click, not a drag (decision 5314). */
export const DRAG_PX = 5;

/** Whether the pointer at (x, y) has left a press at `at` by more than a click's wobble. */
export const pastClick = (at: { x: number; y: number }, x: number, y: number): boolean => Math.hypot(x - at.x, y - at.y) > DRAG_PX;

/** The picks the engine takes for what the 3D view picked (one, or several Shift-clicked, S4); the corners and lines that move. */
export function picksOf(given: Movable | readonly Movable[]): Pick<SubMoveJob, 'picks' | 'corners' | 'lines' | 'lineNormal' | 'kind' | 'cuts' | 'loops'> {
  const list = Array.isArray(given) ? given : [given as Movable];
  const o: Pick<SubMoveJob, 'picks' | 'corners' | 'lines' | 'lineNormal' | 'kind' | 'cuts' | 'loops'> = { picks: [], corners: [], lines: [], lineNormal: null, kind: list.length === 1 ? list[0]!.kind : 'several', cuts: [], loops: [] };
  const cut = new Set<string>();
  for (const p of list) {
    if (p.kind === 'vertex') {
      o.picks.push(p.draftId ? { kind: 'vertex', point: p.point, draftId: p.draftId } : { kind: 'vertex', point: p.point });
      o.corners.push(p.point);
      for (const l of p.lines ?? []) if (!cut.has(l.draftId)) { cut.add(l.draftId); o.cuts.push(l.points); }
    } else if (p.kind === 'edge') {
      o.picks.push({ kind: 'edge', a: p.a, b: p.b });
      o.corners.push(...(p.chain ?? [p.a, p.b]));
    } else if (p.kind === 'face') {
      // Its outline until the engine gives the face's corners, holes' too (`studio.subStar`, beginSubMove).
      o.picks.push({ kind: 'face', point: p.point, normal: p.normal });
      o.corners.push(...p.outline);
    } else {
      o.picks.push({ kind: 'line', draftId: p.draftId });
      (p.closed ? o.loops : o.lines).push(p.points);
      o.lineNormal ??= p.normal;
    }
  }
  return o;
}

/** Where the move starts from: a corner itself, the edge's or line's point nearest the pick. */
function baseOf(p: Movable): Vec3 {
  if (p.kind === 'vertex' || p.kind === 'face') return { x: p.point[0]!, y: p.point[1]!, z: p.point[2]! };
  const a = p.a, b = p.b, d = [b[0]! - a[0]!, b[1]! - a[1]!, b[2]! - a[2]!];
  const l2 = d[0]! ** 2 + d[1]! ** 2 + d[2]! ** 2;
  const t = l2 > 0 ? Math.max(0, Math.min(1, ((p.point[0]! - a[0]!) * d[0]! + (p.point[1]! - a[1]!) * d[1]! + (p.point[2]! - a[2]!) * d[2]!) / l2)) : 0;
  return { x: a[0]! + d[0]! * t, y: a[1]! + d[1]! * t, z: a[2]! + d[2]! * t };
}

/** Why a pick cannot be moved, in the words the chip shows; null when it can. */
export function refusedOf(p: Movable): string | null {
  if ('moveRefused' in p && p.moveRefused) return p.moveRefused;
  if (p.kind === 'line' && !p.across) return p.closed ? 'The loop does not lie inside a face of the solid: draw it within one, clear of its edges.' : 'The line does not reach the face\'s edges at both ends: draw it from edge to edge.';
  return null;
}

/** How a move begun from the gizmo starts (S4): the axis held, the point it starts from, the button let go ends it. */
export interface BeginOpts { lock?: Lock3; base?: Vec3; drag?: boolean; /** The screen point the arrow was pressed at (decision 5314). */ press?: { x: number; y: number }; text?: string; signed?: boolean }

/** What a gizmo on these picks is known by (its active axis belongs to them alone, gizmoModel.ts `ActiveAxis.target`). */
export const subTargetKey = (picks: readonly SubPick[]): string =>
  'sub:' + picks.map((p) => `${p.kind}|${'id' in p ? p.id : ''}|${(p.point ?? []).join(',')}`).join(';');

/**
 * The move begun on what is picked (the chip's Move, M or MOVE with a sub-selection, MOVEEDGE / MOVEVERTEX, the gizmo): refused with
 * the engine's reason when a pick carries one; else the star asked once, the drag from the (first) pick itself. Several picks
 * (Shift-click, S4) move together, one `studio.moveSub`. Returns whether it began.
 */
export async function beginSubMove(given: SubPick | readonly SubPick[] | null = allPicked(useSubPick.getState()), opts: BeginOpts = {}): Promise<boolean> {
  const list = (Array.isArray(given) ? given : given ? [given as SubPick] : []) as SubPick[];
  // A face is moved by the gizmo's arrows only (decision 5314); Move on its chip stays Push/Pull's and DME's.
  if (!list.length || !list.every((p) => movable(p) || ((!!opts.drag || !!opts.signed) && arrowMovable(p)))) { notify('Pick an edge, a vertex or a line across a face first: Select faces and edges, Edges or Vertices on.'); return false; }
  const ms = list as Movable[];
  for (const p of ms) { const why = refusedOf(p); if (why) { notify(why); return false; } }
  const p = ms[0]!;
  const what = picksOf(ms);
  // The gizmo's arrow clicked before (the active axis): Move begun now is held on it (the chip's Move, M, MOVE).
  let lock = opts.lock;
  let signed = opts.signed;
  if (lock === undefined) {
    const active = activeFor(useGizmoAxis.getState().active, subTargetKey(ms));
    if (active?.handle.kind === 'move') { lock = { axis: LOCK_OF[active.handle.axis] }; signed = true; }
  }
  if (useGizmoAxis.getState().active?.target.startsWith('sub:')) useGizmoAxis.setState({ active: null });
  const job: SubMoveJob = {
    id: p.id, name: p.name, ...what, star: null, base: opts.base ?? baseOf(p), at: null, inPlane: null, lock: lock ?? null, text: opts.text ?? '', fold: 'auto', refused: null, checked: null,
    ...(opts.drag ? { drag: true } : {}), ...(opts.press ? { arrow: { ...opts.press, dragged: false } } : {}), ...(signed ? { signed: true } : {}), ...(opts.text ? { held: true } : {}),
  };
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
  // A face moves by the corners the engine gives (its outline and holes, a curved rim's every point, the other picks' with them).
  const faces = what.picks.some((k) => k.kind === 'face');
  useSubMove.setState((s) => (s.job ? { job: { ...s.job, star, ...(faces ? { corners: star.vertices } : {}) } } : {}));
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
  const pick = useSubPick.getState();
  const kept = { picked: pick.picked, also: pick.also };
  endSubMove();
  useSubPick.setState({ picked: null, also: [], hover: null });
  const r = await execute('studio.moveSub', moveArgs(job.id, job.picks, by, job.fold));
  if (r === null) {
    const e = useSession.getState().error;
    if (e) notify(e);
    // The move stays as it was (its pick, its typed value) unless another began meanwhile: refused, it is tried again, not thrown away.
    if (!useSubMove.getState().job && !useSubPick.getState().picked) { useSubPick.setState(kept); useSubMove.setState({ job: { ...job, drag: false } }); }
    return false;
  }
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
  // An undo the engine refused leaves the first move in place: no second move on top of it.
  if (!(await undoWorked(undo))) { const e = useSession.getState().error; notify(e ?? 'The move could not be undone, so the typed distance was not applied.'); return false; }
  const r = await execute('studio.moveSub', moveArgs(a.id, a.picks, to, a.fold));
  if (r === null) {
    const e = useSession.getState().error;
    // The typed move failed after a good undo: the first move comes back, not lost.
    await redo();
    if (e) notify(e);
    return false;
  }
  return true;
}

// MOVE with a sub-selection and MOVEEDGE / MOVEVERTEX in the command line begin it (viewport/cad/session.ts).
subMoveHook.start = (p) => beginSubMove(p === useSubPick.getState().picked ? allPicked(useSubPick.getState()) : p);
