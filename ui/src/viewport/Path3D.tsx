/**
 * Lines and polylines in space (forum topic 381, decision 1178), and the edges picked for a path (decision 1177), in the 3D
 * view. `points`: one click a point, each snapped as Move's are (the bodies' ends, middles, edges and faces, the axes from the
 * last point); → ← ↑ or X Y Z lock an axis, Shift holds the one inferred; a length typed goes along the cursor's way, or
 * dx,dy,dz; Ctrl+click an edge adds it whole; Backspace takes the last point off; Enter or Esc ends (two points at least),
 * a click back on the first closes it. `edges`: each edge clicked is picked (again: unpicked), Enter ends. What it makes is
 * given to `done` (a 3D path by default: studio.path3d).
 */
import { useEffect, useRef } from 'react';
import { create } from 'zustand';
import { X } from 'lucide-react';
import { notify } from '../app/store';
import { preselectionColour, selectionColour } from '../app/highlight';
import { claimValue } from '../app/valueOwner';
import { activeStorey, execute } from '../engine/session';
import { num } from '../engine/model';
import { useCameraWhile, type Vec3 } from './camera';
import { keyIsForField } from './overlayKeys';
import { formatLength, parseLength } from './liveInput';
import { moveTarget } from './moveIn3d';
import { insideView, projector, snapAt, type ViewRefs } from './scene3d';
import { arrowLock3, type Lock3, type Snapped3 } from './snap3d';
import { PrecisionPill } from './PrecisionPill';
import { letterAxis, path3dArgs, toggleEdge, withEdge } from './path3dModel';
import { Docked } from '../shell/OverlayDock';

export type Path3DDone = (made: { pts: Vec3[]; edges: [Vec3, Vec3][]; args: Record<string, unknown> }) => void | Promise<void>;

interface Path3DState {
  mode: 'points' | 'edges' | null;
  title: string;
  pts: Vec3[];
  edges: [Vec3, Vec3][];
  at: Snapped3 | null;
  lock: Lock3;
  text: string;
  smooth: boolean;
  done: Path3DDone | null;
}

const idle: Path3DState = { mode: null, title: '', pts: [], edges: [], at: null, lock: null, text: '', smooth: false, done: null };
export const usePath3d = create<Path3DState>(() => ({ ...idle }));

/** Starts drawing a polyline in space (`points`) or picking edges (`edges`); `done` takes what was made (default: a 3D path). */
export function beginPath3d(mode: 'points' | 'edges', o: { title?: string; smooth?: boolean; done?: Path3DDone } = {}): void {
  usePath3d.setState({ ...idle, mode, title: o.title ?? (mode === 'edges' ? 'Pick edges' : '3D polyline'), smooth: !!o.smooth, done: o.done ?? null });
}
export const endPath3d = () => usePath3d.setState({ ...idle });

async function finish(): Promise<void> {
  const s = usePath3d.getState();
  const args = path3dArgs({ pts: s.pts, edges: s.mode === 'edges' ? s.edges : undefined, smooth: s.smooth });
  if (!args) { notify(s.mode === 'edges' ? 'Pick one edge at least.' : 'A path needs two points.'); return; }
  const done = s.done;
  endPath3d();
  if (done) { await done({ pts: s.pts, edges: s.edges, args }); return; }
  const r = await execute('studio.path3d', args);
  if (r) notify('A 3D path: Follow Me sweeps a profile along it; X, Y, Z or the arrows lock an axis while drawing.');
}

export function Path3D({ camera, canvas, scene: sceneRef }: Pick<ViewRefs, 'camera' | 'canvas'> & { scene?: ViewRefs['scene'] }) {
  const noScene = useRef(null);
  const scene = sceneRef ?? noScene;
  const st = usePath3d();
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(!!st.mode);
  const refs: ViewRefs = { camera, canvas, scene };
  const refsRef = useRef(refs);
  refsRef.current = refs;
  const level = () => num(activeStorey() ?? undefined, 'elevation');
  const shiftLock = useRef(false);
  const last = () => { const p = usePath3d.getState().pts; return p.length ? p[p.length - 1] : null; };
  const target = (): Vec3 | null => {
    const s = usePath3d.getState();
    const base = last();
    if (!base) return s.at?.point ?? null;
    return moveTarget(base, s.at, s.text, s.lock, false, (x) => parseLength(x));
  };

  useEffect(() => {
    if (!st.mode) return;
    return claimValue({ text: () => usePath3d.getState().text, set: (text) => usePath3d.setState({ text }), enter: () => void enter() });
  }, [st.mode]);

  const enter = async () => {
    const s = usePath3d.getState();
    if (s.mode === 'points' && s.text.trim()) {
      const to = target();
      if (to) usePath3d.setState({ pts: [...s.pts, to], text: '', lock: shiftLock.current ? s.lock : null });
      return;
    }
    await finish();
  };

  useEffect(() => {
    if (!st.mode) return;
    let frame = 0;
    let at: { x: number; y: number } | null = null;
    const follow = () => {
      frame = 0;
      if (!at) return;
      const s = usePath3d.getState();
      usePath3d.setState({ at: snapAt(refsRef.current, at.x, at.y, { level: level(), base: last(), lock: s.lock, points: s.pts.slice(0, 1) }) });
    };
    const onMove = (e: PointerEvent) => {
      if (e.buttons !== 0 || !insideView(canvas.current, e.clientX, e.clientY)) return;
      at = { x: e.clientX, y: e.clientY };
      if (!frame) frame = requestAnimationFrame(follow);
    };
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !insideView(canvas.current, e.clientX, e.clientY)) return;
      if ((e.target as Element | null)?.closest?.('.mode-chip, .axis-drag-value, input, button')) return;
      e.stopPropagation(); e.preventDefault();
      const s = usePath3d.getState();
      const snapped = snapAt(refsRef.current, e.clientX, e.clientY, { level: level(), base: last(), lock: s.lock, points: s.pts.slice(0, 1) });
      if (s.mode === 'edges') {
        if (!snapped?.seg) { notify('Click on an edge: a body\'s, a line\'s or a path\'s.'); return; }
        usePath3d.setState({ edges: toggleEdge(s.edges, snapped.seg.a, snapped.seg.b), at: snapped });
        return;
      }
      // Ctrl+click an edge: the whole edge, nearest end first.
      if ((e.ctrlKey || e.metaKey) && snapped?.seg) { usePath3d.setState({ pts: withEdge(s.pts, snapped.seg.a, snapped.seg.b), text: '', at: snapped }); return; }
      usePath3d.setState({ at: snapped });
      const to = target();
      if (!to) return;
      const first = s.pts[0];
      const pts = [...s.pts, to];
      usePath3d.setState({ pts, text: '', lock: shiftLock.current ? s.lock : null });
      // Back on the first point: closed, done.
      if (first && s.pts.length >= 3 && Math.hypot(to.x - first.x, to.y - first.y, to.z - first.z) < 1e-6) void finish();
    };
    const onUp = (e: PointerEvent) => { if (e.button === 0 && insideView(canvas.current, e.clientX, e.clientY)) e.stopPropagation(); };
    const onKey = (e: KeyboardEvent) => {
      if (keyIsForField(e, '[data-path3d]')) return;
      const s = usePath3d.getState();
      if (e.key === 'Escape') {
        e.preventDefault(); e.stopImmediatePropagation();
        if (s.text) usePath3d.setState({ text: '' });
        else if ((s.mode === 'points' && s.pts.length >= 2) || (s.mode === 'edges' && s.edges.length)) void finish();
        else endPath3d();
        return;
      }
      if (e.key === 'Backspace' && !s.text && s.mode === 'points' && s.pts.length) { e.preventDefault(); e.stopImmediatePropagation(); usePath3d.setState({ pts: s.pts.slice(0, -1) }); return; }
      if (e.key === 'Shift' && !e.repeat && last() && !s.lock && s.at?.color) { shiftLock.current = true; usePath3d.setState({ lock: { axis: s.at.color } }); return; }
      if (!last()) return;
      const letter = letterAxis(e.key, s.text, e);
      const l = letter ? (s.lock?.axis === letter ? null : { axis: letter }) : arrowLock3(e.key, s.lock);
      if (l !== undefined) { e.preventDefault(); e.stopImmediatePropagation(); shiftLock.current = false; usePath3d.setState({ lock: l }); if (!frame && at) frame = requestAnimationFrame(follow); }
    };
    const onKeyUp = (e: KeyboardEvent) => { if (e.key === 'Shift' && shiftLock.current) { shiftLock.current = false; usePath3d.setState({ lock: null }); } };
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
  }, [st.mode, canvas]);

  if (!st.mode) return null;
  const project = projector(refs);
  const to = st.mode === 'points' ? target() : null;
  const at = st.at;
  const cur = at ? project(at.point) : null;
  const line = [...st.pts, ...(to ? [to] : [])].map(project).filter((p): p is { x: number; y: number } => !!p);
  const d = line.map((p, i) => `${i ? 'L' : 'M'}${p.x},${p.y}`).join(' ');
  const guide = at?.guide ? [project(at.guide.from), project(at.guide.to)] : null;
  const base = last();
  const leg = base && to ? Math.hypot(to.x - base.x, to.y - base.y, to.z - base.z) : 0;
  const markClass = at?.kind === 'Endpoint' ? 'sketch-end' : at?.kind === 'Midpoint' ? 'sketch-mid' : at?.kind === 'On edge' ? 'sketch-edge' : 'face-sketch-cursor';
  const hint = st.mode === 'edges' ? 'Click the edges one after another (again: unpicked) · Enter ends · Esc cancels'
    : !base ? 'Click the first point: a corner, an edge, a face' : 'Click the next point, or type a length or dx,dy,dz · Ctrl+click an edge: all of it · Enter or Esc ends';
  return (
    <>
      <svg className="grip-overlay axis-drag face-sketch" data-path3d="overlay">
        {guide?.[0] && guide[1] && <line x1={guide[0].x} y1={guide[0].y} x2={guide[1].x} y2={guide[1].y} className={`sketch-guide ${at!.guide!.color}`} />}
        {d && <path d={d} className="face-sketch-line" />}
        {/* The edges picked strong in the selection's colour, the one a click would take lit under the cursor (forum topic 613). */}
        {st.edges.map(([a, b], i) => { const p = project(a), q = project(b); return p && q && <line key={i} data-path3d-edge={i + 1} x1={p.x} y1={p.y} x2={q.x} y2={q.y} stroke={selectionColour()} strokeWidth={5} strokeLinecap="round" />; })}
        {st.mode === 'edges' && at?.seg && (() => { const p = project(at.seg.a), q = project(at.seg.b); return p && q && <line data-path3d-hover x1={p.x} y1={p.y} x2={q.x} y2={q.y} stroke={preselectionColour()} strokeWidth={4} strokeLinecap="round" strokeDasharray="10 5" />; })()}
        {st.pts.map((p, i) => { const s = project(p); return s && <circle key={i} cx={s.x} cy={s.y} r={3.5} className="axis-origin" />; })}
        {cur && <circle cx={cur.x} cy={cur.y} r={at && at.kind !== 'On face' && at.kind !== 'On level' ? 5 : 3} className={markClass} />}
      </svg>
      {cur && at && <div className={`face-sketch-snap-name ${at.color ?? ''}`} style={{ left: cur.x + 10, top: cur.y + 8 }} data-path3d="inference">{at.kind}</div>}
      {cur && base && st.mode === 'points' && (
        <PrecisionPill x={cur.x + 18} y={cur.y - 30} text={st.text} placeholder={leg ? formatLength(leg) : '…'} bad={false}
          badge={st.lock ? st.lock.axis.toUpperCase() : at?.kind ?? null} badgeColor={st.lock?.axis ?? at?.color ?? null} ariaLabel="Measurements"
          dataContainerAttr={{ 'data-path3d': 'value' }} dataTestAttr={{ 'data-path3d': 'vcb' }}
          onChange={(v) => usePath3d.setState({ text: v })} onEnter={() => void enter()} />
      )}
      <Docked at="bc" order={3}>
        <div className="axis-drag-chip mode-chip" data-path3d="chip">
          <span>{st.title}</span>
          <span className="mode-hint">{hint}</span>
          {base && st.mode === 'points' && <span className="mode-hint">{st.lock ? 'Locked: the same key again or Shift lets go' : '→ or X red · ← or Y green · ↑ or Z blue · Shift holds'}</span>}
          {st.mode === 'points' && <label className="mode-hint"><input type="checkbox" checked={st.smooth} onChange={(e) => usePath3d.setState({ smooth: e.target.checked })} />Smooth curve</label>}
          <button type="button" className="mode-close" title="Cancel (Esc)" aria-label="Cancel" onClick={endPath3d}><X size={12} /></button>
        </div>
      </Docked>
    </>
  );
}
