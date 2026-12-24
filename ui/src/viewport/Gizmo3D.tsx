/**
 * The gizmo over the 3D view's selection (in-app idea #322, forum topics 541 and 506; the rules in gizmoModel.ts): View → Gizmo, or
 * Preferences → Mouse. Red, green and blue arrows move along an axis, the squares between them in a plane, the rings turn, the
 * small cubes scale (where the selection's module scales it: Studio solids). A drag carries the selection on the screen as it
 * goes and is one engine command when let go (one undo step); Ctrl held as it is let go makes a copy instead (moves and upright
 * turns). The model's corners, middles and crossings near the cursor give a move its point, else the grid's snap step rounds it;
 * Shift keeps a turn to 15° and a scale to tenths. A value can be typed while dragging, or after a click on a handle (a length,
 * `a,b` in a plane, degrees, a factor or a percentage): Enter applies, Esc drops it. The centre's dot moves the pivot alone,
 * snapped to the model (a double click puts it back in the middle); World, Local and Plane turn the gizmo to the world, the
 * first element's own run or the Studio work plane. Grips, Move and Rotate stay as they were.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import * as THREE from 'three';
import { useUi } from '../app/store';
import { useDisplay } from '../app/display';
import { gridSnapStep, useGridScale } from '../app/prefs';
import { claimValue } from '../app/valueOwner';
import { execute, activeStorey, useSession } from '../engine/session';
import { num } from '../engine/model';
import { gizmoOpsFor } from '../platform/modules';
import { shownSelection } from '../platform/groups';
import { useCameraWhile, type Vec3 } from './camera';
import { carriedWith, useMove3d } from './moveIn3d';
import { useAxisDrag } from './axisDrag';
import { formatLength, parseLength } from './liveInput';
import { projector, rayAt, snapAt, type ViewRefs } from './scene3d';
import { objectSnapsOn } from './Grips3D';
import { t } from '../i18n';
import { frameOfView } from './workPlane';
import { useWorkPlane } from './sketch/sketch3d';
import { movable, useSubPick } from './subPick';
import {
  AXIS_COLOR, alongAxis, angleAbout, frameFor, inFrame, middle, moveRequest, planeAxes, rayOnPlane, ringPoints, toStep, turnRequest,
  typedValue, upright, useGizmo, valueLabel, worthIt, type GizmoAxis, type GizmoFrame, type GizmoHandle,
} from './gizmoModel';


/** How long the arrows are on the screen (px). */
const SIZE = 84;
const POINT_SNAPS = new Set(['Endpoint', 'Midpoint', 'Intersection', 'Center', 'Centre']);
const AXES: GizmoAxis[] = ['x', 'y', 'z'];

const sub = (a: Vec3, b: Vec3): Vec3 => ({ x: a.x - b.x, y: a.y - b.y, z: a.z - b.z });
const addk = (a: Vec3, b: Vec3, k = 1): Vec3 => ({ x: a.x + b.x * k, y: a.y + b.y * k, z: a.z + b.z * k });
const dot = (a: Vec3, b: Vec3) => a.x * b.x + a.y * b.y + a.z * b.z;
const keyOf = (h: GizmoHandle) => h.kind === 'pivot' ? 'pivot' : h.kind === 'plane' ? `plane-${h.normal}` : `${h.kind}-${h.axis}`;

interface Drag {
  handle: GizmoHandle;
  /** Where the press took the handle (the model point it started from). */
  from: Vec3;
  start: { x: number; y: number };
  moved: boolean;
  /** The live value. */
  by: Vec3; along: number; plane: [number, number]; degrees: number; factor: number;
  text: string;
  snap: { x: number; y: number } | null;
}

export function Gizmo3D({ camera, canvas, scene, invalidate }: ViewRefs & { invalidate: React.RefObject<() => void> }) {
  const on = useDisplay((d) => d.gizmo3d);
  const selected = useUi((s) => s.selected);
  const tool = useUi((s) => s.tool);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const moving = useMove3d((s) => s.ids.length > 0);
  const axisDrag = useAxisDrag((s) => !!s.spec);
  const { space, pivot: pivotSet, pivotFor } = useGizmo();
  const workPlane = useWorkPlane((s) => s.plane?.planeId ?? null);
  const refs: ViewRefs = { camera, canvas, scene };
  const refsRef = useRef(refs);
  refsRef.current = refs;
  const [drag, setDragState] = useState<Drag | null>(null);
  const dragRef = useRef<Drag | null>(null);
  const setDrag = (d: Drag | null) => { dragRef.current = d; setDragState(d); };
  const [armed, setArmed] = useState<{ handle: GizmoHandle; text: string } | null>(null);
  const [tick, setTick] = useState(0);

  const chosen = useMemo(() => selected.map((id) => nodes.get(id)).filter((n): n is NonNullable<typeof n> => !!n), [selected, nodes]);
  const usable = chosen.length > 0 && chosen.length === selected.length
    && chosen.every((n) => n.editable && n.props.pinned !== true && !['IfcBuildingStorey', 'IfcProject', 'IfcSite', 'IfcBuilding', 'LapinView'].includes(n.type));
  // Edges, corners or lines of a solid picked: their own gizmo stands there instead (modules/studio/SubGizmo3D.tsx).
  const subPicked = useSubPick((s) => movable(s.picked));
  const shown = on && usable && !tool && !moving && !axisDrag && !subPicked;
  useCameraWhile(shown);
  const ops = useMemo(() => (shown ? gizmoOpsFor(chosen) : null), [shown, chosen]);
  const selKey = selected.join(',');

  // What is carried on the screen (the selection, its openings and fills), and its box in the model.
  const carriedIds = useMemo(() => (shown ? carriedWith(shownSelection(selected, nodes, relations), relations.values()) : new Set<string>()), [shown, selected, nodes, relations]);
  const box = useMemo(() => {
    const s = scene.current;
    if (!shown || !s) return null;
    const b = new THREE.Box3();
    s.updateMatrixWorld();
    s.traverse((o) => {
      const id = o.userData?.nodeId as string | undefined;
      if (!id || !carriedIds.has(id)) return;
      for (let p = o.parent; p; p = p.parent) if (carriedIds.has(p.userData?.nodeId as string)) return;
      b.expandByObject(o);
    });
    return b.isEmpty() ? null : { min: { x: b.min.x, y: b.min.y, z: b.min.z }, max: { x: b.max.x, y: b.max.y, z: b.max.z } };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [shown, carriedIds, tick]);

  const plane = useMemo(() => {
    if (!workPlane) return null;
    const f = frameOfView(workPlane, nodes);
    return f ? { right: f.right, normal: f.normal } : null;
  }, [workPlane, nodes]);
  const frame: GizmoFrame = frameFor(space, chosen[0], plane);
  const pivot = pivotSet && pivotFor === selKey ? pivotSet : box ? middle(box.min, box.max) : null;

  // The carried objects and where they stood.
  const carried = useRef(new Map<THREE.Object3D, { p: THREE.Vector3; q: THREE.Quaternion; s: THREE.Vector3 }>());
  const restore = () => {
    for (const [o, w] of carried.current) { o.position.copy(w.p); o.quaternion.copy(w.q); o.scale.copy(w.s); }
    carried.current.clear();
    invalidate.current?.();
  };
  const carry = (m: THREE.Matrix4 | null) => {
    const s = scene.current;
    if (!s) return;
    if (!carried.current.size) {
      s.traverse((o) => {
        const id = (o.userData?.nodeId ?? o.userData?.gridAxis) as string | undefined;
        if (!id || !carriedIds.has(id)) return;
        for (let p = o.parent; p; p = p.parent) if (carriedIds.has(p.userData?.nodeId as string)) return;
        carried.current.set(o, { p: o.position.clone(), q: o.quaternion.clone(), s: o.scale.clone() });
      });
    }
    const local = new THREE.Matrix4();
    for (const [o, w] of carried.current) {
      local.compose(w.p, w.q, w.s);
      if (m) local.premultiply(m);
      local.decompose(o.position, o.quaternion, o.scale);
    }
    invalidate.current?.();
  };
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => () => restore(), []);
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => { restore(); setDrag(null); setArmed(null); }, [selKey, shown]);

  const level = () => num(activeStorey() ?? undefined, 'elevation');
  /** How long a metre is on the screen at the pivot (px). */
  const pxPerM = (() => {
    if (!shown || !pivot || !camera.current) return 0;
    const project = projector(refs);
    const c = camera.current;
    const right = new THREE.Vector3(1, 0, 0).applyQuaternion(c.quaternion);
    const a = project(pivot), b = project(addk(pivot, { x: right.x, y: right.y, z: right.z }));
    return a && b ? Math.hypot(a.x - b.x, a.y - b.y) : 0;
  })();
  const L = pxPerM > 0 ? SIZE / pxPerM : 1;

  /** The matrix the drag's value makes, about the pivot. */
  const matrixOf = (d: Drag): THREE.Matrix4 | null => {
    if (!pivot) return null;
    const h = d.handle;
    if (h.kind === 'move' || h.kind === 'plane') return new THREE.Matrix4().makeTranslation(d.by.x, d.by.y, d.by.z);
    const c = new THREE.Matrix4().makeTranslation(pivot.x, pivot.y, pivot.z), back = new THREE.Matrix4().makeTranslation(-pivot.x, -pivot.y, -pivot.z);
    if (h.kind === 'turn') {
      const a = frame[h.axis];
      return c.multiply(new THREE.Matrix4().makeRotationAxis(new THREE.Vector3(a.x, a.y, a.z), (d.degrees * Math.PI) / 180)).multiply(back);
    }
    if (h.kind === 'scale') {
      const k = d.factor;
      if (h.axis === 'all') return c.multiply(new THREE.Matrix4().makeScale(k, k, k)).multiply(back);
      const u = frame[h.axis];
      // I + (k − 1) u uᵀ: a stretch along u alone.
      const s = new THREE.Matrix4().set(
        1 + (k - 1) * u.x * u.x, (k - 1) * u.x * u.y, (k - 1) * u.x * u.z, 0,
        (k - 1) * u.y * u.x, 1 + (k - 1) * u.y * u.y, (k - 1) * u.y * u.z, 0,
        (k - 1) * u.z * u.x, (k - 1) * u.z * u.y, 1 + (k - 1) * u.z * u.z, 0,
        0, 0, 0, 1);
      return c.multiply(s).multiply(back);
    }
    return null;
  };

  /** The drag's value from the cursor (or the text typed). */
  const follow = (d: Drag, x: number, y: number, shift: boolean): Drag => {
    const r = refsRef.current;
    const ray = rayAt(r, x, y);
    if (!ray || !pivot) return d;
    const h = d.handle;
    const typed = d.text ? typedValue(h, d.text, (t) => parseLength(t)) : null;
    const point = (): Vec3 | null => {
      if (!objectSnapsOn()) return null;
      const s = snapAt(r, x, y, { level: level(), skip: carriedIds });
      return s && POINT_SNAPS.has(s.kind) ? s.point : null;
    };
    const stepOf = () => gridSnapStep(useGridScale.getState().scale);
    const project = projector(r);
    if (h.kind === 'move') {
      const dir = frame[h.axis];
      let along: number;
      let snap: Drag['snap'] = null;
      if (typeof typed === 'number') along = typed;
      else {
        const p = point();
        if (p) { along = dot(sub(p, d.from), dir); const q = project(p); snap = q ? { x: q.x, y: q.y } : null; }
        else { const t = alongAxis(d.from, dir, ray); if (t == null) return d; along = toStep(t, stepOf()); }
      }
      return { ...d, along, by: inFrame(frame, { [h.axis]: along }), snap };
    }
    if (h.kind === 'plane') {
      const [a, b] = planeAxes(h.normal);
      let pa: number, pb: number;
      let snap: Drag['snap'] = null;
      if (Array.isArray(typed)) [pa, pb] = typed;
      else {
        const snapped = point();
        const p = snapped ?? rayOnPlane(d.from, frame[h.normal], ray);
        if (!p) return d;
        const off = sub(p, d.from);
        pa = dot(off, frame[a]); pb = dot(off, frame[b]);
        if (snapped) { const q = project(p); snap = q ? { x: q.x, y: q.y } : null; }
        else { pa = toStep(pa, stepOf()); pb = toStep(pb, stepOf()); }
      }
      return { ...d, plane: [pa, pb], by: inFrame(frame, { [a]: pa, [b]: pb }), snap };
    }
    if (h.kind === 'turn') {
      if (typeof typed === 'number') return { ...d, degrees: typed };
      const n = frame[h.axis];
      const p = rayOnPlane(pivot, n, ray);
      if (!p) return d;
      const deg = angleAbout(pivot, n, d.from, p);
      return { ...d, degrees: shift ? toStep(deg, 15) : Math.round(deg * 10) / 10 };
    }
    if (h.kind === 'scale') {
      if (typeof typed === 'number') return { ...d, factor: typed };
      const p0 = project(pivot), ps = project(d.from);
      const rr = canvas.current?.getBoundingClientRect();
      if (!p0 || !ps || !rr) return d;
      const cx = x - rr.left, cy = y - rr.top;
      const start = Math.hypot(ps.x - p0.x, ps.y - p0.y);
      if (start < 1) return d;
      // Along the handle's way on the screen (its own axis, or out from the pivot for every way).
      const ux = (ps.x - p0.x) / start, uy = (ps.y - p0.y) / start;
      const k = Math.max(0.01, ((cx - p0.x) * ux + (cy - p0.y) * uy) / start);
      return { ...d, factor: shift ? Math.max(0.1, toStep(k, 0.1)) : Math.round(k * 1000) / 1000 };
    }
    return d;
  };

  const apply = async (d: Drag, copy: boolean) => {
    const h = d.handle;
    if (!pivot) return;
    const ids = [...selected];
    try {
      if (h.kind === 'move' || h.kind === 'plane') {
        if (!worthIt(h, { by: d.by })) return;
        const r = moveRequest(ids, d.by, copy);
        await execute(r.command, r.args);
      } else if (h.kind === 'turn') {
        if (!worthIt(h, { degrees: d.degrees })) return;
        const axis = frame[h.axis];
        const r = turnRequest(ids, pivot, axis, d.degrees, copy);
        if (r) await execute(r.command, r.args);
        else if (ops) await ops.turn(ids, pivot, axis, d.degrees);
      } else if (h.kind === 'scale') {
        if (!worthIt(h, { factor: d.factor }) || !ops?.scale) return;
        await ops.scale(ids, pivot, d.factor, h.axis === 'all' ? null : frame[h.axis]);
      }
      // The pivot goes with what moved.
      if (pivotSet && pivotFor === selKey && (h.kind === 'move' || h.kind === 'plane') && !copy) useGizmo.setState({ pivot: addk(pivotSet, d.by) });
    } finally {
      restore();
      setTick((n) => n + 1);
    }
  };

  // The window's mouse and keys while a handle is dragged.
  useEffect(() => {
    if (!drag) return;
    let frameReq = 0;
    let last: { x: number; y: number; shift: boolean } | null = null;
    const step = () => {
      frameReq = 0;
      const d = dragRef.current;
      if (!d || !last) return;
      if (d.handle.kind === 'pivot') {
        const s = snapAt(refsRef.current, last.x, last.y, { level: level(), skip: carriedIds });
        if (s) useGizmo.setState({ pivot: s.point, pivotFor: selKey });
        return;
      }
      const next = follow(d, last.x, last.y, last.shift);
      setDrag(next);
      carry(matrixOf(next));
    };
    const onMove = (e: PointerEvent) => {
      const d = dragRef.current;
      if (!d) return;
      e.stopPropagation();
      last = { x: e.clientX, y: e.clientY, shift: e.shiftKey };
      if (!d.moved && Math.hypot(e.clientX - d.start.x, e.clientY - d.start.y) > 3) setDrag({ ...d, moved: true });
      if (!frameReq) frameReq = requestAnimationFrame(step);
    };
    const onUp = (e: PointerEvent) => {
      const d = dragRef.current;
      if (!d || e.button !== 0) return;
      e.stopPropagation();
      setDrag(null);
      if (d.handle.kind === 'pivot') return;
      if (!d.moved && !d.text) { restore(); setArmed({ handle: d.handle, text: '' }); return; }
      void apply(d, e.ctrlKey || e.metaKey);
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return;
      e.preventDefault(); e.stopImmediatePropagation();
      setDrag(null); restore();
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerup', onUp, true);
    // A pointer the system cancelled (pen, touch, an OS gesture) drops the drag like Esc.
    const onCancel = () => { if (!dragRef.current) return; setDrag(null); restore(); };
    window.addEventListener('pointercancel', onCancel, true);
    window.addEventListener('keydown', onKey, true);
    const release = claimValue({
      text: () => dragRef.current?.text ?? '',
      set: (text) => {
        const d = dragRef.current;
        if (!d) return;
        const next = follow({ ...d, text }, last?.x ?? d.start.x, last?.y ?? d.start.y, false);
        setDrag(next);
        carry(matrixOf(next));
      },
      enter: () => { const d = dragRef.current; if (d?.text) { setDrag(null); void apply(d, false); } },
    });
    return () => {
      if (frameReq) cancelAnimationFrame(frameReq);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerup', onUp, true);
      window.removeEventListener('pointercancel', onCancel, true);
      window.removeEventListener('keydown', onKey, true);
      release();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [!!drag]);

  if (!shown || !pivot || pxPerM <= 0) return null;
  const project = projector(refs);
  const o = project(pivot);
  if (!o) return null;
  const free = !!ops;
  const canTurn = (a: GizmoAxis) => upright(frame[a]) || free;
  const end = (a: GizmoAxis, k: number) => project(addk(pivot, frame[a], L * k));

  const press = (h: GizmoHandle) => (e: React.PointerEvent) => {
    if (e.button !== 0) return;
    e.stopPropagation(); e.preventDefault();
    setArmed(null);
    const ray = rayAt(refs, e.clientX, e.clientY);
    let from = pivot;
    if (ray && h.kind === 'move') { const t = alongAxis(pivot, frame[h.axis], ray); if (t != null) from = addk(pivot, frame[h.axis], t); }
    else if (ray && h.kind === 'plane') from = rayOnPlane(pivot, frame[h.normal], ray) ?? pivot;
    else if (ray && h.kind === 'turn') from = rayOnPlane(pivot, frame[h.axis], ray) ?? addk(pivot, frame[planeAxes(h.axis)[0]], L);
    else if (h.kind === 'scale') from = h.axis === 'all' ? addk(addk(pivot, frame.x, L * 0.35), frame.y, L * 0.35) : addk(pivot, frame[h.axis], L * 0.62);
    setDrag({ handle: h, from, start: { x: e.clientX, y: e.clientY }, moved: false, by: { x: 0, y: 0, z: 0 }, along: 0, plane: [0, 0], degrees: 0, factor: 1, text: '', snap: null });
  };

  const active = drag?.handle ?? armed?.handle ?? null;
  const dim = (h: GizmoHandle) => (active && keyOf(active) !== keyOf(h) ? 0.25 : 1);
  const label = drag && (drag.moved || drag.text) ? valueLabel(drag.handle, { along: drag.along, by: drag.plane, degrees: drag.degrees, factor: drag.factor }, formatLength) : null;
  const armedAt = armed ? (armed.handle.kind === 'move' || armed.handle.kind === 'scale' && armed.handle.axis !== 'all' ? end(armed.handle.axis as GizmoAxis, 1.15) : armed.handle.kind === 'turn' ? end(planeAxes(armed.handle.axis)[0], 0.8) : { x: o.x + 18, y: o.y + 18 }) : null;
  const applyTyped = () => {
    if (!armed) return;
    const v = typedValue(armed.handle, armed.text, (t) => parseLength(t));
    if (v == null) return;
    const h = armed.handle;
    const d: Drag = { handle: h, from: pivot, start: { x: 0, y: 0 }, moved: true, by: { x: 0, y: 0, z: 0 }, along: 0, plane: [0, 0], degrees: 0, factor: 1, text: '', snap: null };
    if (h.kind === 'move' && typeof v === 'number') d.by = inFrame(frame, { [h.axis]: v });
    else if (h.kind === 'plane' && Array.isArray(v)) { const [a, b] = planeAxes(h.normal); d.by = inFrame(frame, { [a]: v[0], [b]: v[1] }); }
    else if (h.kind === 'turn' && typeof v === 'number') d.degrees = v;
    else if (h.kind === 'scale' && typeof v === 'number') d.factor = v;
    setArmed(null);
    void apply(d, false);
  };
  const placeholder = armed ? (armed.handle.kind === 'move' ? 'Distance' : armed.handle.kind === 'plane' ? 'a, b' : armed.handle.kind === 'turn' ? 'Angle (°)' : 'Factor') : '';

  return (
    <>
      <svg className="grip-overlay gizmo3d" data-testid="gizmo3d">
        {AXES.filter(canTurn).map((a) => {
          const pts = ringPoints(pivot, frame, a, L * 0.78).map(project);
          if (pts.some((p) => !p)) return null;
          const d = pts.map((p, i) => `${i ? 'L' : 'M'}${p!.x.toFixed(1)},${p!.y.toFixed(1)}`).join('');
          const h: GizmoHandle = { kind: 'turn', axis: a };
          return (
            <g key={`turn-${a}`} opacity={dim(h)}>
              <path d={d} fill="none" stroke={AXIS_COLOR[a]} strokeWidth={2} opacity={0.75} pointerEvents="none" />
              <path d={d} fill="none" stroke="transparent" strokeWidth={10} className="grip3d" data-gizmo={`turn-${a}`} style={{ cursor: 'grab' }} onPointerDown={press(h)}><title>{t(`Turn about ${a.toUpperCase()}`)}</title></path>
            </g>
          );
        })}
        {AXES.map((n) => {
          const [a, b] = planeAxes(n);
          const q = [addk(addk(pivot, frame[a], L * 0.22), frame[b], L * 0.22), addk(addk(pivot, frame[a], L * 0.4), frame[b], L * 0.22), addk(addk(pivot, frame[a], L * 0.4), frame[b], L * 0.4), addk(addk(pivot, frame[a], L * 0.22), frame[b], L * 0.4)].map(project);
          if (q.some((p) => !p)) return null;
          const h: GizmoHandle = { kind: 'plane', normal: n };
          return <polygon key={`plane-${n}`} points={q.map((p) => `${p!.x},${p!.y}`).join(' ')} fill={AXIS_COLOR[n]} fillOpacity={0.35} stroke={AXIS_COLOR[n]} className="grip3d" data-gizmo={`plane-${n}`} opacity={dim(h)} style={{ cursor: 'move' }} onPointerDown={press(h)}><title>{t('Move in the plane')}</title></polygon>;
        })}
        {AXES.map((a) => {
          const tip = end(a, 1);
          if (!tip) return null;
          const h: GizmoHandle = { kind: 'move', axis: a };
          const s = ops?.scale ? end(a, 0.62) : null;
          return (
            <g key={`move-${a}`} opacity={dim(h)}>
              <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} stroke={AXIS_COLOR[a]} strokeWidth={2.5} pointerEvents="none" />
              <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} stroke="transparent" strokeWidth={10} className="grip3d" data-gizmo={`move-${a}`} style={{ cursor: 'move' }} onPointerDown={press(h)}><title>{t(`Move along ${a.toUpperCase()}`)}</title></line>
              <circle cx={tip.x} cy={tip.y} r={6} fill={AXIS_COLOR[a]} stroke="#fff" className="grip3d" data-gizmo={`move-${a}-tip`} onPointerDown={press(h)} />
              {s && <rect x={s.x - 4.5} y={s.y - 4.5} width={9} height={9} fill="#fff" stroke={AXIS_COLOR[a]} strokeWidth={2} className="grip3d" data-gizmo={`scale-${a}`} opacity={dim({ kind: 'scale', axis: a })} style={{ cursor: 'nesw-resize' }} onPointerDown={press({ kind: 'scale', axis: a })}><title>{t(`Scale along ${a.toUpperCase()}`)}</title></rect>}
            </g>
          );
        })}
        {ops?.scale && (() => {
          const c = project(addk(addk(pivot, frame.x, L * 0.35), frame.y, L * 0.35));
          return c ? <rect x={c.x - 5} y={c.y - 5} width={10} height={10} fill="#fff" stroke="#777" strokeWidth={2} className="grip3d" data-gizmo="scale-all" opacity={dim({ kind: 'scale', axis: 'all' })} style={{ cursor: 'nwse-resize' }} onPointerDown={press({ kind: 'scale', axis: 'all' })}><title>{t('Scale every way')}</title></rect> : null;
        })()}
        <circle cx={o.x} cy={o.y} r={5} fill="#fff" stroke="#333" strokeWidth={1.5} className="grip3d" data-gizmo="pivot" style={{ cursor: 'crosshair' }}
          onPointerDown={press({ kind: 'pivot' })} onDoubleClick={() => useGizmo.setState({ pivot: null, pivotFor: '' })}><title>{t('The pivot: drag it to a point of the model; a double click puts it back')}</title></circle>
        {drag?.snap && <circle cx={drag.snap.x} cy={drag.snap.y} r={5} className="face-sketch-snap" fill="none" stroke="#e0a000" strokeWidth={2} pointerEvents="none" />}
      </svg>
      {label && <div className="axis-drag-value" style={{ left: o.x + 16, top: o.y - 34 }} data-gizmo="value" data-no-i18n><span>{label}</span></div>}
      {armed && armedAt && (
        <div className="axis-drag-value" style={{ left: armedAt.x + 10, top: armedAt.y - 12 }} data-gizmo="typed">
          <input autoFocus value={armed.text} placeholder={placeholder} aria-label={placeholder}
            onChange={(e) => setArmed({ ...armed, text: e.target.value })}
            onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') applyTyped(); else if (e.key === 'Escape') setArmed(null); }}
            onBlur={() => setArmed(null)} />
        </div>
      )}
      <div className="gizmo3d-space" style={{ left: o.x - 60, top: o.y + SIZE + 14 }} data-gizmo="space">
        {(['world', 'local', 'plane'] as const).filter((s) => s !== 'plane' || plane).map((s) => (
          <button key={s} type="button" aria-pressed={space === s} className={space === s ? 'active' : ''} onPointerDown={(e) => e.stopPropagation()}
            onClick={() => useGizmo.setState({ space: s })} title={s === 'world' ? 'The gizmo along the model\'s axes' : s === 'local' ? 'The gizmo along the first element\'s own run' : 'The gizmo on the Studio work plane'}>
            {s === 'world' ? 'World' : s === 'local' ? 'Local' : 'Plane'}
          </button>
        ))}
      </div>
    </>
  );
}
