/**
 * A solid's edge, corner or line across a face moved in the 3D view, its faces following (docs/plan-studio-move-edges.md S3,
 * decisions 4427–4438; forum topic 601): the move starts from the pick itself, the faces round it follow the pointer live (the
 * preview worked out here from the star the engine gave once, subMove.ts), folded where they cannot stay flat; a click, or a value
 * typed and Enter, ends it with ONE `studio.moveSub`. As the SubD cage's drag (viewport/subDrag.ts): the model's 3D snaps, the axis
 * keys (→ red, ← green, ↑ blue), a distance or dx,dy,dz typed, Tab to hold, a distance typed after the release that makes the same
 * move that long instead. Its own: *In the plane of* a neighbouring face (that face kept flat), Alt/⌥ to fold the other way, and the
 * preview red with the reason when the move would be refused: the star's own checks at once, the engine's dry run (crossings with
 * the rest of the body) at most every 150 ms while the pointer rests.
 */

import { useEffect, useRef } from 'react';
import type { Overlay3DProps } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { t } from '../../i18n';
import { AUTOHOLD_NOTICE } from '../../app/autohold';
import { claimValue } from '../../app/valueOwner';
import { useSession } from '../../engine/session';
import { useCameraWhile, poseKey, type Vec3 } from '../../viewport/camera';
import { formatLength, parseLength } from '../../viewport/liveInput';
import { moves } from '../../viewport/moveIn3d';
import { insideView, projector, rayAt, snapAt, type ViewRefs } from '../../viewport/scene3d';
import { arrowLock3, SNAP_REACH_PX, type Snapped3 } from '../../viewport/snap3d';
import { dragBy, dragTarget, redoneBy } from '../../viewport/subDrag';
import { keptFlat, lineMoves, planeSnap, planeUnderCursor, previewMove, type V3 } from './subMove';
import { checkSubMove, commitSubMove, dropAfter, pastClick, refusalShown, endSubMove, redoSubMoveAs, signedTarget, subTargetKey, useSubMove, type SubMoveJob } from './subMoveStore';
import { toggleActive, useGizmoAxis, type GizmoAxis } from '../../viewport/gizmoModel';
import type { Axis3 } from '../../viewport/snap3d';
import { Docked } from '../../shell/OverlayDock';
import { useSubPick } from '../../viewport/subPick';

/** How long the pointer rests before the engine is asked whether the move would cross the body (§7). */
const DRY_RUN_MS = 150;
/** The inferences the plane of a neighbouring face is stronger than (any point of an edge or an axis wins over it). */
const WEAK = new Set(['On face', 'On level']);

const toV = (p: Vec3): V3 => [p.x, p.y, p.z];

/**
 * A move begun by a click on the gizmo's arrow (not a drag, decision 5314): a single distance typed goes along the arrow (its axis'
 * positive way; a negative value the other way), not toward wherever the pointer drifted on the axis. A drag's typed distance keeps
 * Move's rule, along the drag.
 */
export function typedOnArrow<J extends Pick<SubMoveJob, 'arrow' | 'lock' | 'text' | 'at' | 'base'>>(j: J): J {
  return j.arrow && !j.arrow.dragged && j.lock && j.text.trim() && !/[,;]/.test(j.text) ? { ...j, at: null } : j;
}
const AXIS_KEY: Record<Axis3, GizmoAxis> = { red: 'x', green: 'y', blue: 'z' };
/** What is picked now (the arrow's click belongs to it). */
const pickedNow = () => { const s = useSubPick.getState(); return s.picked ? [s.picked, ...(s.also ?? [])] : []; };
const ofV = (p: V3): Vec3 => ({ x: p[0], y: p[1], z: p[2] });

export function SubMove3D({ camera, canvas, scene, invalidate }: Overlay3DProps) {
  void poseKey();
  const job = useSubMove((s) => s.job);
  const after = useSubMove((s) => s.after);
  const view = useUi((s) => s.view);
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const active = !!job && view === '3d';
  useCameraWhile(active || !!after);
  const refs: ViewRefs = { camera, canvas, scene: scene ?? { current: null } };
  const refsRef = useRef(refs);
  refsRef.current = refs;

  // Left when the view is not 3D or the solid is gone; the move just dropped forgotten when the model changes otherwise.
  useEffect(() => { if (job && (view !== '3d' || !nodes.get(job.id))) endSubMove(); }, [job, view, nodes]);
  // The model stepped (Ctrl+Z, a guest's edit) while a move is on: its star and picks belong to the old geometry, so the move ends.
  const jobVersion = useRef<number | null>(null);
  useEffect(() => {
    if (!job) { jobVersion.current = null; return; }
    if (jobVersion.current === null) { jobVersion.current = version; return; }
    if (version !== jobVersion.current) { jobVersion.current = null; endSubMove(); }
  }, [!!job, version]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => { const a = useSubMove.getState().after; if (a && a.version !== version) useSubMove.setState({ after: null }); }, [version]);
  useEffect(() => { invalidate?.current?.(); }, [job?.id, invalidate]);

  const targetOf = (): Vec3 | null => {
    const j = useSubMove.getState().job;
    return j ? signedTarget(j, (x) => parseLength(x)) ?? dragTarget(typedOnArrow(j), (x) => parseLength(x)) : null;
  };
  const byOf = (): V3 => { const j = useSubMove.getState().job, to = targetOf(); return j && to ? toV(dragBy(j.base, to)) : [0, 0, 0]; };
  const finishing = useRef(false);
  const finish = async () => {
    const j = useSubMove.getState().job;
    if (!j || finishing.current) return;
    finishing.current = true;
    try {
      const by = byOf();
      if (!moves(ofV(by))) { notify('Move the pointer, or type a distance, to move it.'); return; }
      const slides = j.kind === 'line' && lineMoves(j.lineNormal ?? [0, 0, 1], by) === 'slide';
      const p = j.star && !slides ? previewMove(j.star, j.corners, by, j.fold, j.lines, { cuts: j.cuts, loops: j.loops }) : null;
      // Refused here or by the engine's last answer: said, and the move goes on.
      const why = p?.refused ?? (j.checked === `${by.join(',')}|${j.fold}` ? j.refused : null);
      if (why) { notify(why); return; }
      await commitSubMove(by, !!j.text.trim());
    } finally { finishing.current = false; }
  };
  const finishRef = useRef(finish);
  finishRef.current = finish;

  // The value typed is the move's while it runs (decision 378): digits and Enter go to it.
  useEffect(() => {
    if (!active) return;
    return claimValue({
      text: () => useSubMove.getState().job?.text ?? '',
      set: (text) => useSubMove.setState((s) => (s.job ? { job: { ...s.job, text, held: true } } : {})),
      enter: () => { if (useSubMove.getState().job?.text.trim()) void finishRef.current(); },
    });
  }, [active]);

  // After a drop: a distance (or dx,dy,dz) typed makes the same move that long instead; Enter applies it (one undo step).
  const afterOn = !!after && !active;
  useEffect(() => {
    if (!afterOn) return;
    return claimValue({
      text: () => useSubMove.getState().after?.text ?? '',
      set: (text) => useSubMove.setState((s) => (s.after ? { after: { ...s.after, text } } : {})),
      enter: () => {
        const a = useSubMove.getState().after;
        const to = a ? redoneBy(ofV(a.by), a.text, (x) => parseLength(x)) : null;
        if (to && moves(to)) void redoSubMoveAs(toV(to));
      },
    });
  }, [afterOn]);
  // The hint goes at the next click in the view (a pick, a turn of the view) and with Esc, as the SubD cage's.
  useEffect(() => {
    if (!afterOn) return;
    const onDown = (e: PointerEvent) => { if (insideView(canvas.current, e.clientX, e.clientY)) dropAfter(); };
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') dropAfter(); };
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('keydown', onKey, true);
    return () => { window.removeEventListener('pointerdown', onDown, true); window.removeEventListener('keydown', onKey, true); };
  }, [afterOn, canvas]);

  useEffect(() => {
    if (!active) return;
    let frame = 0;
    let last: { x: number; y: number } | null = null;
    let rest = 0;
    let swallowUp = false;
    let swallowMenu = false;
    const follow = () => {
      frame = 0;
      const j = useSubMove.getState().job;
      if (!last || !j) return;
      let at: Snapped3 | null = snapAt(refsRef.current, last.x, last.y, { level: j.base.z, base: j.base, lock: j.lock, skip: new Set([j.id]) });
      let inPlane: V3[] | null = null;
      // In the plane of a neighbouring face: offered where nothing stronger is inferred and no axis is held. A side the cursor sees
      // more face-on than the level is dragged on, as on it; else a point near a side's plane is brought into it.
      if ((!at || (!at.color && WEAK.has(at.kind))) && !j.lock && j.star) {
        const ray = rayAt(refsRef.current, last.x, last.y);
        const on = ray ? planeUnderCursor(toV(j.base), { origin: toV(ray.origin), dir: toV(ray.dir) }, j.star.planes) : null;
        if (on) { at = { point: ofV(on.point), kind: 'In the plane of' }; inPlane = [on.normal]; }
        else if (at) {
          const project = projector(refsRef.current);
          const near = planeSnap(toV(j.base), toV(at.point), j.star.planes, (p) => project(ofV(p)), SNAP_REACH_PX);
          if (near) { at = { point: ofV(near.point), kind: 'In the plane of' }; inPlane = near.normals; }
        }
      }
      useSubMove.setState({ job: { ...j, at, inPlane } });
      // The engine asked once the pointer rests, never per frame.
      clearTimeout(rest);
      rest = window.setTimeout(() => {
        const by = byOf(), k = useSubMove.getState().job;
        if (k && k.id === j.id) useSubMove.setState({ job: { ...k, rested: `${by.join(',')}|${k.fold}` } });
        if (moves(ofV(by))) void checkSubMove(by);
      }, DRY_RUN_MS);
    };
    const queue = (e: { clientX: number; clientY: number }) => { last = { x: e.clientX, y: e.clientY }; if (!frame) frame = requestAnimationFrame(follow); };
    const onUi = (e: Event) => !!(e.target as Element | null)?.closest?.('.sketch-bar, .mode-chip, input, button, select, textarea');
    const onMove = (e: PointerEvent) => {
      // The right button pressed while the arrow is held (a chorded button comes as a move): cancelled, as Blender's.
      if (e.button === 2 && useSubMove.getState().job?.drag) { e.stopPropagation(); swallowMenu = true; endSubMove(); return; }
      // The gizmo's arrow held down: a drag once the pointer leaves the click's wobble (decision 5314).
      const j = useSubMove.getState().job;
      if (j?.drag && j.arrow && !j.arrow.dragged && (e.buttons & 1) && pastClick(j.arrow, e.clientX, e.clientY)) useSubMove.setState({ job: { ...j, arrow: { ...j.arrow, dragged: true } } });
      if (insideView(canvas.current, e.clientX, e.clientY)) queue(e);
    };
    const onDown = (e: PointerEvent) => {
      // A right click while an arrow is dragged cancels, as Blender's: nothing moves.
      if (e.button === 2 && useSubMove.getState().job?.drag) { e.stopPropagation(); e.preventDefault(); swallowMenu = true; endSubMove(); return; }
      if (e.button !== 0 || !insideView(canvas.current, e.clientX, e.clientY) || onUi(e)) return;
      e.stopPropagation(); e.preventDefault();
      swallowUp = true;
      queue(e);
      void finishRef.current();
    };
    // The click that ends the move selects nothing under it. A move begun from the gizmo's arrow ends when the button is let go
    // after a drag; let go where it was pressed, it goes on as a click move along that axis (a distance can be typed).
    const onUp = (e: PointerEvent) => {
      if (swallowUp && e.button === 0) { swallowUp = false; e.stopPropagation(); return; }
      const j = useSubMove.getState().job;
      if (!j?.drag || e.button !== 0) return;
      e.stopPropagation();
      // Let go where it was pressed, nothing typed: a click on the arrow, which makes it the active axis (Blender's way).
      if (j.arrow && !j.arrow.dragged && !pastClick(j.arrow, e.clientX, e.clientY) && !j.text.trim()) {
        endSubMove();
        const axis = j.lock ? AXIS_KEY[j.lock.axis] : null;
        if (axis) useGizmoAxis.setState((g) => ({ active: toggleActive(g.active, subTargetKey(pickedNow()), { kind: 'move', axis }, false) }));
        return;
      }
      queue(e);
      // Let go within the click's wobble of where the arrow was pressed: a click, the move held on the axis for a typed distance
      // (a pixel or two of the hand no longer makes a move of a few millimetres at once, decision 5314).
      const dragged = j.arrow ? j.arrow.dragged || pastClick(j.arrow, e.clientX, e.clientY) : true;
      if (dragged && moves(ofV(byOf()))) void finishRef.current();
      else useSubMove.setState({ job: { ...j, drag: false, ...(j.arrow ? { arrow: { ...j.arrow, dragged: false } } : {}) } });
    };
    const onKey = (e: KeyboardEvent) => {
      const j = useSubMove.getState().job;
      if (!j) return;
      if (e.target && (e.target as HTMLElement).closest?.('input, textarea, select, [contenteditable], [role="dialog"]')) return;
      if (e.key === 'Escape') {
        e.preventDefault(); e.stopImmediatePropagation();
        // An arrow dragged: Esc cancels it all, the typed value with it (Blender's); a held move lets the typed value go first.
        if (j.text && !j.drag) useSubMove.setState({ job: { ...j, text: '' } }); else endSubMove();
        return;
      }
      // Alt/⌥: the faces that fold take the other diagonal (SketchUp's modifier, decision 4428's Q5).
      if (e.key === 'Alt' && !e.repeat) {
        e.preventDefault(); e.stopImmediatePropagation();
        useSubMove.setState({ job: { ...j, fold: j.fold === 'auto' ? 'other' : 'auto', refused: null, checked: null } });
        if (last && !frame) frame = requestAnimationFrame(follow);
        return;
      }
      if (e.ctrlKey || e.metaKey || e.altKey) return;
      if (e.key === 'Tab' && !j.held) { e.preventDefault(); e.stopImmediatePropagation(); useSubMove.setState({ job: { ...j, held: true } }); notify(AUTOHOLD_NOTICE); return; }
      const l = arrowLock3(e.key, j.lock);
      if (l !== undefined) { e.preventDefault(); e.stopImmediatePropagation(); useSubMove.setState({ job: { ...j, lock: l } }); if (last && !frame) frame = requestAnimationFrame(follow); }
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointerup', onUp, true);
    // A pointer the system cancelled (pen, touch, an OS gesture) drops a drag from the arrow like Esc.
    const onCancel = () => { swallowUp = false; if (useSubMove.getState().job?.drag) endSubMove(); };
    window.addEventListener('pointercancel', onCancel, true);
    const onMenu = (e: MouseEvent) => { if (swallowMenu || useSubMove.getState().job?.drag) { swallowMenu = false; e.preventDefault(); e.stopPropagation(); } };
    window.addEventListener('contextmenu', onMenu, true);
    window.addEventListener('keydown', onKey, true);
    return () => {
      cancelAnimationFrame(frame);
      clearTimeout(rest);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointerup', onUp, true);
      window.removeEventListener('pointercancel', onCancel, true);
      window.removeEventListener('keydown', onKey, true);
      // The menu a right click that cancelled opens comes after the move ended: still swallowed once.
      if (swallowMenu) setTimeout(() => window.removeEventListener('contextmenu', onMenu, true), 400);
      else window.removeEventListener('contextmenu', onMenu, true);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [active, canvas, camera]);

  const cam = camera.current, rect = canvas.current?.getBoundingClientRect();
  if (!cam || !rect || view !== '3d') return null;
  const project = projector(refs);
  const afterAt = after && !active ? project(after.at) : null;
  if (!active || !job) {
    return afterAt && after ? (
      <div className="face-sketch-snap-name" style={{ left: afterAt.x + 10, top: afterAt.y + 8 }} data-submove="after">
        {after.text ? after.text : <><span>Type a distance to change it</span> · {formatLength(Math.hypot(...after.by))}</>}
      </div>
    ) : null;
  }
  const by = byOf();
  const slides = job.kind === 'line' && lineMoves(job.lineNormal ?? [0, 0, 1], by) === 'slide';
  const preview = job.star && !slides ? previewMove(job.star, job.corners, by, job.fold, job.lines, { cuts: job.cuts, loops: job.loops }) : null;
  const engineSays = job.checked === `${by.join(',')}|${job.fold}` ? job.refused : null;
  // A free drag's refusal waits for the pointer to rest there (refusalShown); the engine's answers are for a rested move already.
  const refused = (preview?.refused && refusalShown(job, by) ? preview.refused : null) ?? engineSays;
  const loopD = (l: V3[]) => {
    const s = l.map((p) => project(ofV(p)));
    if (s.some((q) => !q)) return '';
    return s.map((q, i) => `${i ? 'L' : 'M'}${q!.x.toFixed(1)} ${q!.y.toFixed(1)}`).join('') + 'Z';
  };
  // The line slid on its face: drawn where it goes.
  const slid = slides ? [...job.lines, ...job.loops].map((l) => l.map((p) => project({ x: p[0]! + by[0], y: p[1]! + by[1], z: p[2]! + by[2] }))) : [];
  const to = targetOf();
  const tag = to ? project(to) : null;
  const baseAt = project(job.base);
  const len = Math.hypot(...by);
  const what = slides ? <span>Slides the line on the face</span>
    : <><span>{job.kind === 'vertex' ? 'Moves the vertex of' : job.kind === 'face' ? 'Moves the face of' : job.kind === 'several' ? 'Moves what is picked of' : job.loops.length ? 'Raises the loop of' : 'Moves the edge of'}</span> <span data-no-i18n>{job.name}</span>{job.kind === 'several' ? <> · <span data-no-i18n>{t('{n} picks').replace('{n}', String(job.picks.length))}</span></> : null}</>;
  return (
    <>
      <svg className="grip-overlay submove-overlay" data-submove="preview" style={{ pointerEvents: 'none' }}>
        {preview?.faces.map((f, i) => {
          const d = [f.loop, ...f.holes].map(loopD).join('');
          const kept = !!job.inPlane && keptFlat(f, job.inPlane);
          return d ? <path key={i} d={d} fillRule="evenodd" className={`submove-face${f.folded ? ' folded' : ''}${kept ? ' kept' : ''}${refused ? ' refused' : ''}`} data-submove={kept ? 'kept' : undefined} /> : null;
        })}
        {preview?.folds.map(([a, b], i) => {
          const s = project(ofV(a)), e = project(ofV(b));
          return s && e ? <line key={`f${i}`} x1={s.x} y1={s.y} x2={e.x} y2={e.y} className="submove-fold" data-submove="fold" /> : null;
        })}
        {slid.map((l, i) => {
          if (l.some((q) => !q)) return null;
          return <path key={`l${i}`} d={l.map((q, k) => `${k ? 'L' : 'M'}${q!.x.toFixed(1)} ${q!.y.toFixed(1)}`).join('')} className="subpick-edge picked" />;
        })}
        {baseAt && tag && len > 1e-9 && <line x1={baseAt.x} y1={baseAt.y} x2={tag.x} y2={tag.y} className="grip3d-guide" />}
        {tag && <circle cx={tag.x} cy={tag.y} r={4} className="face-sketch-cursor" data-submove="mark" />}
      </svg>
      {tag && (
        <div className={`face-sketch-snap-name ${job.at?.color ?? ''}${job.inPlane ? ' magenta' : ''}`} style={tag.x > rect.width * 0.6 ? { right: rect.width - tag.x + 10, top: tag.y + 8 } : { left: tag.x + 10, top: tag.y + 8 }} data-submove="inference">
          {job.held && <><span data-submove="held">Autohold</span>{' · '}</>}
          {job.inPlane ? <span data-submove="in-plane">{job.inPlane.length > 1 ? 'Where the two lit faces meet: both stay flat' : 'In the plane of the lit face: it stays flat'}</span>
            : job.at ? <span>{job.at.kind}</span> : null}
          {len > 1e-6 || job.text ? ` · ${job.text || formatLength(len)}` : ''}
        </div>
      )}
      <Docked at="bc" order={4}>
        <div className={`subpick-chip mode-chip submove-chip${refused ? ' refused' : ''}`} data-submove="chip">
          <span>{what}</span>
          {refused ? <span className="error-text" data-submove="refused">{refused}</span>
            : <span className="mode-hint">{preview?.folded ? <><span>Folds</span> {preview.folded}</> : null}{job.fold === 'other' ? <> · <span>the other diagonal</span></> : null}</span>}
          <span className="mode-hint">Click where it goes, or type a distance · ↑ → ← hold an axis · Alt folds the other way · Esc</span>
        </div>
      </Docked>
    </>
  );
}
