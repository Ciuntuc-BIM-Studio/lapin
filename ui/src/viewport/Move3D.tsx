/**
 * Move and Copy in the 3D view (docs/plan-3d-modelling.md, stage A; testers'
 * report #104; the state and rules in moveIn3d.ts, the snaps in snap3d.ts):
 * the base point, then where it goes, each snapped to the bodies' endpoints,
 * midpoints, edges and faces, or the red, green and blue axes from the base;
 * the selection is carried on the screen as the cursor moves. A value typed at
 * any time (a length along the cursor's way, or dx,dy[,dz]), Enter applies it;
 * → ← ↑ lock an axis, Shift holds the one inferred; Esc cancels. Pressing on a
 * selected element, holding still for a moment, and dragging moves it the same
 * way (View → Drag to move in 3D), from the snapped point under the press; a
 * drag that starts at once orbits, as everywhere.
 */

import { keyIsForField } from './overlayKeys';
import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import { X } from 'lucide-react';
import { usePrefs } from '../app/prefs';
import { PrecisionPill } from './PrecisionPill';
import { notify, useUi } from '../app/store';
import { useDisplay } from '../app/display';
import { claimValue } from '../app/valueOwner';
import { activeStorey, execute, useSession } from '../engine/session';
import { num } from '../engine/model';
import { shownSelection } from '../platform/groups';
import { useCameraWhile, type Vec3 } from './camera';
import { useCad } from './cad/session';
import { formatLength, parseLength } from './liveInput';
import { beginMove3d, carriedWith, endMove3d, moveArgs, moves, moveTarget, rowRepeat, rowTyped, staysOnLevel, typedTarget, useMove3d, vertical } from './moveIn3d';
import { hitAt, insideView, projector, rayAt, snapAt, type ViewRefs } from './scene3d';
import { arrowLock3 } from './snap3d';
import { letterAxis } from './path3dModel';
import { GIZMO_PROMPT, gizmoUsable, useGizmoHold } from './gizmoModel';
import { Docked } from '../shell/OverlayDock';

/** How long a press stays still on the selection before a drag moves it (ms). */
const HOLD_MS = 350;

const sub = (a: Vec3, b: Vec3): Vec3 => ({ x: a.x - b.x, y: a.y - b.y, z: a.z - b.z });

export function Move3D({ camera, canvas, scene, invalidate }: ViewRefs & { invalidate: React.RefObject<() => void> }) {
  const st = useMove3d();
  const active = st.ids.length > 0;
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(active);
  const tool = useUi((s) => s.tool);
  const command = useCad((s) => s.command);
  const dragOn = useDisplay((d) => d.dragMove3d);
  const refs: ViewRefs = { camera, canvas, scene };
  const refsRef = useRef(refs);
  refsRef.current = refs;
  const level = () => num(activeStorey() ?? undefined, 'elevation');
  /** Shift held the lock: letting Shift go lets it go. */
  const shiftLock = useRef(false);
  /** Visual 350 ms progress ring at the cursor while holding to grab & move in 3D. */
  const [holdRing, setHoldRing] = useState<{ x: number; y: number } | null>(null);

  // What is carried on the screen: the elements moved, their openings and fills, with where they stood.
  const carried = useRef(new Map<THREE.Object3D, THREE.Vector3>());
  const carriedIds = useRef<Set<string>>(new Set());
  /** What moves keeps its level unless the move goes up or down on purpose (decision 399). */
  const onLevel = useRef(false);
  const restore = () => {
    for (const [o, p] of carried.current) o.position.copy(p);
    carried.current.clear();
    invalidate.current?.();
  };
  const carry = (by: Vec3 | null) => {
    const s = scene.current;
    if (!s) return;
    if (!carried.current.size) {
      s.traverse((o) => {
        // A grid's axis (grid#tag) is carried by its line and its bubbles (decision 1082).
        const id = (o.userData?.nodeId ?? o.userData?.gridAxis) as string | undefined;
        if (!id || !carriedIds.current.has(id)) return;
        // The outermost of the element's objects only: its parts and levels of detail ride on it.
        for (let p = o.parent; p; p = p.parent) if (carriedIds.current.has(p.userData?.nodeId as string)) return;
        carried.current.set(o, o.position.clone());
      });
    }
    for (const [o, p] of carried.current) o.position.set(p.x + (by?.x ?? 0), p.y + (by?.y ?? 0), p.z + (by?.z ?? 0));
    invalidate.current?.();
  };

  useEffect(() => {
    if (!active) { restore(); return; }
    const { nodes, relations } = useSession.getState();
    carriedIds.current = carriedWith(shownSelection(st.ids, nodes, relations), relations.values());
    onLevel.current = staysOnLevel(st.ids.map((id) => nodes.get(id)?.type));
    return () => restore();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [active, st.ids]);
  // Another tool or a command of the command line ends it.
  // (The MOVE that began it is still the command for a moment: only another one ends it.)
  const began = useRef<string | null>(null);
  useEffect(() => { began.current = active ? useCad.getState().command : null; }, [active]);
  useEffect(() => { if (active && (tool || (command && command !== began.current))) endMove3d(); }, [tool, command, active]);
  useEffect(() => () => endMove3d(), []);

  /** Where it would go now: the typed value, else the cursor. */
  const target = (): Vec3 | null => {
    const s = useMove3d.getState();
    if (!s.base) return null;
    return moveTarget(s.base, s.at, s.text, s.lock, onLevel.current, (x) => parseLength(x));
  };
  const apply = async (to: Vec3 | null) => {
    const s = useMove3d.getState();
    if (!s.base || !to) return;
    const by = sub(to, s.base);
    if (!moves(by)) { if (!s.copy) endMove3d(); return; }
    const ids = s.ids, copy = s.copy;
    if (copy) useMove3d.setState({ text: '', last: by }); else endMove3d();
    const r = await execute('element.transform', moveArgs(ids, copy, by)) as { kept?: string[] } | null;
    restore();
    if (r?.kept?.length) notify('Moved in plan only: what has no height of its own keeps it.');
  };
  const applyRef = useRef(apply);
  applyRef.current = apply;

  // The value's keys are the move's once the base is down (decision 378).
  const waiting = active && !!st.base;
  useEffect(() => {
    if (!waiting) return;
    return claimValue({ text: () => useMove3d.getState().text, set: (text) => useMove3d.setState({ text }), enter: () => void enterRef.current() });
  }, [waiting]);
  const enterRef = useRef<() => void>(() => undefined);
  enterRef.current = () => {
    const s = useMove3d.getState();
    // After a copy, *N or /N: the row in one step (decision 1082).
    const row = s.copy && s.last ? rowTyped(s.text) : null;
    if (row && s.last) {
      const ids = s.ids, by = s.last;
      endMove3d();
      void execute('element.transform', { ...moveArgs(ids, true, by), repeat: rowRepeat(row) }).then((r) => { restore(); if (r) notify('Copied in a row.'); });
      return;
    }
    if (s.text.trim()) { void applyRef.current(target()); return; }
    if (s.copy) endMove3d();
  };

  useEffect(() => {
    if (!active) return;
    let frame = 0;
    let last: { x: number; y: number } | null = null;
    const follow = () => {
      frame = 0;
      if (!last) return;
      const s = useMove3d.getState();
      const at = snapAt(refsRef.current, last.x, last.y, { level: level(), base: s.base, lock: s.lock, skip: s.base ? carriedIds.current : undefined });
      useMove3d.setState({ at });
      const to = target();
      carry(s.base && to ? sub(to, s.base) : null);
    };
    const onMove = (e: PointerEvent) => {
      if (!insideView(canvas.current, e.clientX, e.clientY)) return;
      const s = useMove3d.getState();
      if (e.buttons !== 0 && !s.drag) return;
      last = { x: e.clientX, y: e.clientY };
      if (s.drag) e.stopPropagation();
      if (!frame) frame = requestAnimationFrame(follow);
    };
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !insideView(canvas.current, e.clientX, e.clientY)) return;
      if ((e.target as Element | null)?.closest?.('.mode-chip, .axis-drag-value, .grip3d, .gizmo3d-space, input, button')) return;
      // A direction held by key (X, Y, Z) on the gizmo: the click applies it, the gizmo's (docs/plan-gizmo-universal.md).
      if (useGizmoHold.getState().hold) return;
      e.stopPropagation(); e.preventDefault();
      const s = useMove3d.getState();
      if (s.drag) return;
      if (!s.base) {
        const at = snapAt(refsRef.current, e.clientX, e.clientY, { level: level() });
        if (at) useMove3d.setState({ base: at.point, at, lock: null, text: '' });
        return;
      }
      void applyRef.current(target());
    };
    const onUp = (e: PointerEvent) => {
      if (e.button !== 0) return;
      const s = useMove3d.getState();
      if (!s.drag) { if (insideView(canvas.current, e.clientX, e.clientY)) e.stopPropagation(); return; }
      e.stopPropagation();
      void applyRef.current(target());
    };
    // Ctrl pressed and let go alone switches between moving and copying, as SketchUp's (decision 1082).
    let ctrlAlone = false;
    const onKey = (e: KeyboardEvent) => {
      ctrlAlone = e.key === 'Control' && !e.repeat;
      if (keyIsForField(e, '[data-move3d]')) return;
      const s = useMove3d.getState();
      if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); if (s.text) useMove3d.setState({ text: '' }); else endMove3d(); return; }
      if (e.key === 'Shift' && !e.repeat && s.base && !s.lock && s.at?.color) { shiftLock.current = true; useMove3d.setState({ lock: { axis: s.at.color } }); return; }
      if (s.base) {
        // X, Y, Z as → ← ↑ (forum topic 381, decision 1178), only while nothing is typed: 5x stays a value.
        const letter = letterAxis(e.key, s.text, e);
        const l = letter ? (s.lock?.axis === letter ? null : { axis: letter }) : arrowLock3(e.key, s.lock);
        if (l !== undefined) { e.preventDefault(); e.stopImmediatePropagation(); shiftLock.current = false; useMove3d.setState({ lock: l }); if (!frame && last) frame = requestAnimationFrame(follow); }
      }
    };
    const onKeyUp = (e: KeyboardEvent) => {
      if (e.key === 'Shift' && shiftLock.current) { shiftLock.current = false; useMove3d.setState({ lock: null }); }
      if (e.key === 'Control' && ctrlAlone && !useMove3d.getState().drag) { ctrlAlone = false; useMove3d.setState((s) => ({ copy: !s.copy, last: null })); }
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointerup', onUp, true);
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('keyup', onKeyUp, true);
    return () => {
      cancelAnimationFrame(frame);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointerup', onUp, true);
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('keyup', onKeyUp, true);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [active, canvas]);

  // Dragging a selected element by its body: pressed on it and held still for a moment (the cursor turns to a move cursor),
  // then moved past a few pixels, it moves (letting go applies). A press that moves at once is the orbit's: the press
  // reaches the orbit controls untouched, and the hold, when it completes, cancels the orbit it began.
  useEffect(() => {
    if (active || !dragOn) return;
    let press: { x: number; y: number; id: string; pointer: number; held: boolean } | null = null;
    let timer = 0;
    /** The cancel the hold sends the orbit, which must not end the press it was sent for. */
    let cancelling = false;
    const glass = () => canvas.current?.querySelector('canvas') ?? null;
    const end = () => {
      clearTimeout(timer);
      press = null;
      setHoldRing(null);
      const c = glass();
      if (c) c.style.cursor = '';
    };
    const hold = () => {
      if (!press) return;
      press.held = true;
      setHoldRing(null);
      const c = glass();
      if (!c) return;
      c.style.cursor = 'move';
      // The orbit began with the press (the controls' and the orbit about the selection's): it ends here, unmoved.
      cancelling = true;
      try { c.dispatchEvent(new PointerEvent('pointercancel', { pointerId: press.pointer, bubbles: true })); } catch { /* no PointerEvent: nothing to end */ }
      finally { cancelling = false; }
    };
    const onDown = (e: PointerEvent) => {
      end();
      if (e.button !== 0 || e.shiftKey || e.altKey || e.pointerType === 'touch') return;
      if (e.target !== glass()) return;
      const ui = useUi.getState();
      if (ui.tool || useCad.getState().step || !ui.selected.length) return;
      const ray = rayAt(refsRef.current, e.clientX, e.clientY);
      const hit = ray ? hitAt(scene.current, ray) : null;
      const { nodes, relations } = useSession.getState();
      if (!hit || !shownSelection(ui.selected, nodes, relations).has(hit.nodeId)) return;
      // The press goes on to the orbit (and to the click that picks); only the hold makes it a move's.
      press = { x: e.clientX, y: e.clientY, id: hit.nodeId, pointer: e.pointerId, held: false };
      const rect = canvas.current?.getBoundingClientRect();
      if (rect && usePrefs.getState().precisionTools) setHoldRing({ x: e.clientX - rect.left, y: e.clientY - rect.top });
      timer = window.setTimeout(hold, HOLD_MS);
    };
    const onMove = (e: PointerEvent) => {
      if (!press || e.pointerId !== press.pointer) return;
      if (Math.hypot(e.clientX - press.x, e.clientY - press.y) < 5) return;
      // Moved before the hold completed: an orbit, which is already turning.
      if (!press.held) { end(); return; }
      const at = snapAt(refsRef.current, press.x, press.y, { level: level() });
      end();
      if (!at) return;
      e.stopPropagation();
      beginMove3d(useUi.getState().selected, false, at.point, true);
    };
    // Let go without moving, held or not: a click, which the view picks as it picks any.
    const onUp = (e: PointerEvent) => { if (!cancelling && press && e.pointerId === press.pointer) end(); };
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerup', onUp, true);
    window.addEventListener('pointercancel', onUp, true);
    return () => {
      end();
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerup', onUp, true);
      window.removeEventListener('pointercancel', onUp, true);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [active, dragOn, canvas, scene]);

  if (!active) return (
    holdRing ? (
      <svg className="grip-overlay hold-ring-overlay" aria-hidden="true">
        <circle cx={holdRing.x} cy={holdRing.y} r={14} className="hold-ring-track" />
        <circle cx={holdRing.x} cy={holdRing.y} r={14} className="hold-ring-progress" />
      </svg>
    ) : null
  );
  const project = projector(refs);
  const to = target();
  const at = st.at;
  const cur = at ? project(at.point) : null;
  const base = st.base ? project(st.base) : null;
  const end = to ? project(to) : null;
  const guide = at?.guide ? [project(at.guide.from), project(at.guide.to)] : null;
  const from = at?.from && at.point ? [project(at.from), project(at.point)] : null;
  const by = st.base && to ? sub(to, st.base) : null;
  const label = by ? formatLength(Math.hypot(by.x, by.y, by.z)) : '';
  const markClass = at?.kind === 'Endpoint' ? 'sketch-end' : at?.kind === 'Midpoint' ? 'sketch-mid' : at?.kind === 'On edge' ? 'sketch-edge' : 'face-sketch-cursor';
  const title = st.copy ? 'Copy' : 'Move';
  const gizmoOffered = (() => { const ns = useSession.getState().nodes; return gizmoUsable(st.ids.map((id) => ns.get(id)).filter((n): n is NonNullable<typeof n> => !!n), st.ids.length); })();
  const hint = !st.base ? (gizmoOffered ? GIZMO_PROMPT : 'Click the base point: a corner, an edge, a face') : st.drag ? 'Let go where it goes · → ← ↑ lock an axis · Esc cancels'
    : st.copy ? 'Click where each copy goes, or type a length or dx,dy,dz · Enter or Esc ends' : 'Click where it goes, or type a length or dx,dy,dz · Esc cancels';
  const rowHint = st.copy && st.last ? 'After a copy: *5 makes five in a row, /5 five evenly up to it' : !st.drag ? 'Ctrl: copy or move' : null;

  return (
    <>
      <svg className="grip-overlay axis-drag face-sketch" data-move3d="overlay">
        {guide?.[0] && guide[1] && <line x1={guide[0].x} y1={guide[0].y} x2={guide[1].x} y2={guide[1].y} className={`sketch-guide ${at!.guide!.color}`} />}
        {from?.[0] && from[1] && <line x1={from[0].x} y1={from[0].y} x2={from[1].x} y2={from[1].y} className="sketch-guide magenta" strokeDasharray="3 3" />}
        {base && end && <line x1={base.x} y1={base.y} x2={end.x} y2={end.y} className="axis-dim" />}
        {base && <circle cx={base.x} cy={base.y} r={4} className="axis-origin" />}
        {cur && <circle cx={cur.x} cy={cur.y} r={at && at.kind !== 'On face' && at.kind !== 'On level' ? 5 : 3} className={markClass} />}
      </svg>
      {cur && at && <div className={`face-sketch-snap-name ${at.color ?? ''}`} style={{ left: cur.x + 10, top: cur.y + 8 }} data-move3d="inference">{at.kind}</div>}
      {cur && st.base && (
        <PrecisionPill
          x={cur.x + 18}
          y={cur.y - 30}
          text={st.text}
          placeholder={label || '…'}
          bad={Boolean(st.text && !typedTarget(st.text, st.base, at?.point ?? null, (x) => parseLength(x)) && !(st.copy && st.last && rowTyped(st.text)))}
          badge={st.lock ? st.lock.axis.toUpperCase() : at?.kind ?? null}
          badgeColor={st.lock?.axis ?? at?.color ?? null}
          ariaLabel="Measurements"
          dataContainerAttr={{ 'data-move3d': 'value' }}
          dataTestAttr={{ 'data-move3d': 'vcb' }}
          onChange={(v) => useMove3d.setState({ text: v })}
          onEnter={() => enterRef.current()}
        />
      )}
      <Docked at="bc" order={3}>
        <div className="axis-drag-chip mode-chip" data-move3d="chip">
          <span>{title}</span>
          <span className="mode-hint">{hint}</span>
          {st.base && <span className="mode-hint">{st.lock ? 'Locked: the same key again or Shift lets go' : '→ or X red · ← or Y green · ↑ or Z blue · Shift holds'}</span>}
          {rowHint && <span className="mode-hint" data-move3d="row">{rowHint}</span>}
          {st.base && onLevel.current && !vertical(st.lock, at, st.text) && <span className="mode-hint" data-move3d="level">Kept on its level: ↑ (blue) or dx,dy,dz moves it up or down</span>}
          <button type="button" className="mode-close" title="Cancel (Esc)" aria-label="Cancel" onClick={endMove3d}><X size={12} /></button>
        </div>
      </Docked>
    </>
  );
}
